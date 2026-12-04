using Microsoft.EntityFrameworkCore;
using UniversalPOS.Application.Common;
using UniversalPOS.Domain.Inventory;
using UniversalPOS.Infrastructure.Persistence;

namespace UniversalPOS.Infrastructure.Inventory;

internal static class StockBook
{
    public static async Task ApplyAsync(
        AppDbContext db,
        Guid tenantId,
        Guid userId,
        Guid productId,
        Guid warehouseId,
        decimal delta,
        bool allowNegative,
        StockSourceType sourceType,
        Guid sourceId,
        string reason,
        CancellationToken cancellationToken)
    {
        var balance = await db.StockBalances.FirstOrDefaultAsync(
            row => row.ProductId == productId && row.WarehouseId == warehouseId,
            cancellationToken);

        if (balance is null)
        {
            balance = new StockBalance
            {
                TenantId = tenantId,
                ProductId = productId,
                WarehouseId = warehouseId
            };
            db.StockBalances.Add(balance);
        }

        var next = balance.Quantity + delta;
        if (delta < 0 && next < 0 && !allowNegative)
            throw new AppException("INSUFFICIENT_STOCK", "The requested quantity is unavailable.");

        balance.Quantity = next;
        balance.Version++;
        db.StockMovements.Add(new StockMovement
        {
            TenantId = tenantId,
            ProductId = productId,
            WarehouseId = warehouseId,
            Quantity = delta,
            SourceType = sourceType,
            SourceId = sourceId,
            Reason = reason,
            UserId = userId
        });
    }
}
