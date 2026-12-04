using Microsoft.EntityFrameworkCore;
using UniversalPOS.Application.Abstractions;
using UniversalPOS.Application.Common;
using UniversalPOS.Application.Contracts;
using UniversalPOS.Application.Security;
using UniversalPOS.Domain.Billing;
using UniversalPOS.Domain.Inventory;
using UniversalPOS.Infrastructure.Persistence;
using UniversalPOS.Infrastructure.Security;

namespace UniversalPOS.Infrastructure.Inventory;

public sealed class InventoryService : IInventoryService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public InventoryService(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IReadOnlyList<StockRow>> ListAsync(CancellationToken cancellationToken)
    {
        Access.Require(_tenant, Permissions.StockAdjust);
        var products = await _db.Products.AsNoTracking().Where(product => product.TrackStock).OrderBy(product => product.Name).ToListAsync(cancellationToken);
        var stockRows = await _db.StockBalances.AsNoTracking()
            .Select(row => new { row.ProductId, row.Quantity })
            .ToListAsync(cancellationToken);
        var stock = stockRows.GroupBy(row => row.ProductId).ToDictionary(group => group.Key, group => group.Sum(row => row.Quantity));
        return products.Select(product => new StockRow(product.Id, product.Sku, product.Name, stock.GetValueOrDefault(product.Id), product.TrackStock)).ToArray();
    }

    public async Task<StockRow> AdjustAsync(StockAdjustmentRequest request, CancellationToken cancellationToken)
    {
        var (tenantId, userId) = Access.Require(_tenant, Permissions.StockAdjust);
        if (request.QuantityDelta == 0)
            throw new AppException("INVALID_ADJUSTMENT", "Enter a quantity change.");
        var reason = (request.Reason ?? string.Empty).Trim();
        if (reason.Length < 3)
            throw new AppException("REASON_REQUIRED", "Enter a reason for the adjustment.");

        var product = await _db.Products.FirstOrDefaultAsync(item => item.Id == request.ProductId, cancellationToken)
            ?? throw new AppException("PRODUCT_NOT_FOUND", "Product was not found.", 404);
        if (!product.TrackStock)
            throw new AppException("STOCK_NOT_TRACKED", "This product does not track stock.");

        var business = await _db.Businesses.FirstAsync(cancellationToken);
        var warehouseId = await _db.Warehouses.Select(warehouse => warehouse.Id).FirstAsync(cancellationToken);
        var delta = MoneyMath.Round(request.QuantityDelta, 3);
        await StockBook.ApplyAsync(
            _db, tenantId, userId, product.Id, warehouseId, delta, business.AllowNegativeStock,
            StockSourceType.Adjustment, Guid.NewGuid(), reason, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        var quantity = (await _db.StockBalances.Where(row => row.ProductId == product.Id).Select(row => row.Quantity).ToListAsync(cancellationToken)).Sum();
        return new StockRow(product.Id, product.Sku, product.Name, quantity, true);
    }
}
