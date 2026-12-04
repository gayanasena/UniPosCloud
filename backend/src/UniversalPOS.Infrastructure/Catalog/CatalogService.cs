using Microsoft.EntityFrameworkCore;
using UniversalPOS.Application.Abstractions;
using UniversalPOS.Application.Common;
using UniversalPOS.Application.Contracts;
using UniversalPOS.Application.Security;
using UniversalPOS.Domain.Audit;
using UniversalPOS.Domain.Barcode;
using UniversalPOS.Domain.Catalog;
using UniversalPOS.Domain.Inventory;
using UniversalPOS.Infrastructure.Inventory;
using UniversalPOS.Infrastructure.Persistence;
using UniversalPOS.Infrastructure.Security;

namespace UniversalPOS.Infrastructure.Catalog;

public sealed class CatalogService : ICatalogService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public CatalogService(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<PageResult<ProductSummary>> SearchAsync(string? term, bool includeArchived, int page, int pageSize, CancellationToken cancellationToken)
    {
        Access.Require(_tenant, Permissions.ProductView);
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _db.Products.AsNoTracking().Include(product => product.Category).Include(product => product.Barcodes).AsQueryable();
        if (!includeArchived)
            query = query.Where(product => product.Status == ProductStatus.Active);
        if (!string.IsNullOrWhiteSpace(term))
        {
            var text = term.Trim().ToLowerInvariant();
            query = query.Where(product =>
                product.Name.ToLower().Contains(text) ||
                product.Sku.ToLower().Contains(text) ||
                product.Barcodes.Any(barcode => barcode.Value.ToLower().Contains(text)));
        }

        var total = await query.CountAsync(cancellationToken);
        var products = await query.OrderBy(product => product.Name).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var stock = await StockMapAsync(products.Select(product => product.Id).ToArray(), cancellationToken);
        return new PageResult<ProductSummary>(products.Select(product => Map(product, stock)).ToArray(), total, page, pageSize);
    }

    public async Task<ProductSummary> CreateAsync(UpsertProductRequest request, CancellationToken cancellationToken)
    {
        var (tenantId, userId) = Access.Require(_tenant, Permissions.ProductCreate);
        var product = new Product { TenantId = tenantId };
        await ApplyAsync(product, request, creating: true, cancellationToken);
        _db.Products.Add(product);

        var opening = request.OpeningQuantity ?? 0;
        if (product.TrackStock && opening > 0)
        {
            var warehouseId = await DefaultWarehouseIdAsync(cancellationToken);
            await StockBook.ApplyAsync(_db, tenantId, userId, product.Id, warehouseId, opening, true, StockSourceType.Opening, product.Id, "Opening stock", cancellationToken);
        }

        _db.AuditLogs.Add(Audit(tenantId, userId, "PRODUCT_CREATED", product.Id, product.Sku));
        await _db.SaveChangesAsync(cancellationToken);
        return Map(product, new Dictionary<Guid, decimal> { [product.Id] = product.TrackStock ? opening : 0 });
    }

    public async Task<ProductSummary> UpdateAsync(Guid id, UpsertProductRequest request, CancellationToken cancellationToken)
    {
        var (tenantId, userId) = Access.Require(_tenant, Permissions.ProductEdit);
        var product = await _db.Products.Include(item => item.Category).Include(item => item.Barcodes)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new AppException("PRODUCT_NOT_FOUND", "Product was not found.", 404);
        await ApplyAsync(product, request, creating: false, cancellationToken);
        _db.AuditLogs.Add(Audit(tenantId, userId, "PRODUCT_UPDATED", product.Id, product.Sku));
        await _db.SaveChangesAsync(cancellationToken);
        var stock = await StockMapAsync([product.Id], cancellationToken);
        return Map(product, stock);
    }

    public async Task ArchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        var (tenantId, userId) = Access.Require(_tenant, Permissions.ProductEdit);
        var product = await _db.Products.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new AppException("PRODUCT_NOT_FOUND", "Product was not found.", 404);
        product.Status = ProductStatus.Archived;
        _db.AuditLogs.Add(Audit(tenantId, userId, "PRODUCT_ARCHIVED", product.Id, product.Sku));
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ProductSummary> LookupBarcodeAsync(string code, CancellationToken cancellationToken)
    {
        Access.Require(_tenant, Permissions.ProductView);
        var normalized = NormalizeBarcode(code);
        var barcode = await _db.ProductBarcodes.AsNoTracking().FirstOrDefaultAsync(item => item.Value == normalized, cancellationToken)
            ?? throw new AppException("UNKNOWN_BARCODE", "No product is assigned to this barcode.", 404);
        var product = await _db.Products.AsNoTracking().Include(item => item.Category).Include(item => item.Barcodes)
            .FirstAsync(item => item.Id == barcode.ProductId, cancellationToken);
        if (product.Status != ProductStatus.Active)
            throw new AppException("PRODUCT_ARCHIVED", "This product is archived.", 409);
        var stock = await StockMapAsync([product.Id], cancellationToken);
        return Map(product, stock);
    }

    private async Task ApplyAsync(Product product, UpsertProductRequest request, bool creating, CancellationToken cancellationToken)
    {
        var name = (request.Name ?? string.Empty).Trim();
        if (name.Length < 2)
            throw new AppException("INVALID_PRODUCT", "Enter a product name.");
        if (request.SellingPrice < 0 || request.CostPrice < 0 || request.TaxRatePercent < 0 || request.TaxRatePercent > 100)
            throw new AppException("INVALID_PRODUCT", "Check the price and tax rate.");

        product.Name = name;
        product.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        product.SellingPrice = request.SellingPrice;
        product.CostPrice = request.CostPrice;
        product.TaxRatePercent = request.TaxRatePercent;
        product.TaxInclusive = request.TaxInclusive;
        product.TrackStock = request.TrackStock;
        product.Sku = await SkuAsync(product, request.Sku, cancellationToken);
        product.CategoryId = await CategoryIdAsync(product.TenantId, request.CategoryName, cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.Barcode))
            await AddBarcodeAsync(product, request.Barcode, cancellationToken);
        else if (creating)
            await AddBarcodeAsync(product, Gtin.NewInternalEan13(), cancellationToken);
    }

    private async Task<string> SkuAsync(Product product, string? requested, CancellationToken cancellationToken)
    {
        var sku = string.IsNullOrWhiteSpace(requested)
            ? "SKU-" + product.Id.ToString("N")[..8].ToUpperInvariant()
            : requested.Trim().ToUpperInvariant();
        var clash = await _db.Products.AnyAsync(item => item.Sku == sku && item.Id != product.Id, cancellationToken);
        if (clash)
            throw new AppException("DUPLICATE_SKU", "This SKU is already used.");
        return sku;
    }

    private async Task<Guid?> CategoryIdAsync(Guid tenantId, string? name, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        var trimmed = name.Trim();
        var existing = await _db.Categories.FirstOrDefaultAsync(category => category.Name.ToLower() == trimmed.ToLower(), cancellationToken);
        if (existing is not null)
            return existing.Id;
        var category = new Category { TenantId = tenantId, Name = trimmed };
        _db.Categories.Add(category);
        return category.Id;
    }

    private async Task AddBarcodeAsync(Product product, string raw, CancellationToken cancellationToken)
    {
        var value = NormalizeBarcode(raw);
        if (product.Barcodes.Any(barcode => barcode.Value == value))
            return;
        var clash = await _db.ProductBarcodes.AnyAsync(barcode => barcode.Value == value && barcode.ProductId != product.Id, cancellationToken);
        if (clash)
            throw new AppException("DUPLICATE_BARCODE", "This barcode is already assigned.");
        product.Barcodes.Add(new ProductBarcode
        {
            TenantId = product.TenantId,
            ProductId = product.Id,
            Value = value,
            Symbology = Symbology(value)
        });
    }

    private async Task<Guid> DefaultWarehouseIdAsync(CancellationToken cancellationToken) =>
        await _db.Warehouses.Select(warehouse => warehouse.Id).FirstOrDefaultAsync(cancellationToken) is var id && id != Guid.Empty
            ? id
            : throw new AppException("WAREHOUSE_MISSING", "No warehouse is configured.", 409);

    private async Task<Dictionary<Guid, decimal>> StockMapAsync(Guid[] productIds, CancellationToken cancellationToken)
    {
        if (productIds.Length == 0)
            return [];
        var rows = await _db.StockBalances.AsNoTracking()
            .Where(row => productIds.Contains(row.ProductId))
            .Select(row => new { row.ProductId, row.Quantity })
            .ToListAsync(cancellationToken);
        return rows.GroupBy(row => row.ProductId).ToDictionary(group => group.Key, group => group.Sum(row => row.Quantity));
    }

    private static ProductSummary Map(Product product, IReadOnlyDictionary<Guid, decimal> stock) =>
        new(
            product.Id,
            product.Sku,
            product.Name,
            product.Description,
            product.Category?.Name,
            product.SellingPrice,
            product.CostPrice,
            product.TaxRatePercent,
            product.TaxInclusive,
            product.TrackStock,
            product.Status.ToString(),
            stock.GetValueOrDefault(product.Id),
            product.Barcodes.Select(barcode => barcode.Value).ToArray());

    public static string NormalizeBarcode(string raw)
    {
        var value = new string((raw ?? string.Empty).Where(character => !char.IsWhiteSpace(character)).ToArray());
        if (value.Length is < 1 or > 80)
            throw new AppException("INVALID_BARCODE", "Enter a barcode.");
        if (Gtin.IsStandardLength(value) && !Gtin.HasValidCheckDigit(value))
            throw new AppException("INVALID_BARCODE", "The barcode check digit is invalid.");
        return value;
    }

    private static BarcodeSymbology Symbology(string value) => value.Length switch
    {
        8 when Gtin.IsStandardLength(value) => BarcodeSymbology.Ean8,
        12 when Gtin.IsStandardLength(value) => BarcodeSymbology.UpcA,
        13 when Gtin.IsStandardLength(value) => BarcodeSymbology.Ean13,
        _ => BarcodeSymbology.Code128
    };

    private static AuditLog Audit(Guid tenantId, Guid userId, string action, Guid entityId, string detail) =>
        new()
        {
            TenantId = tenantId,
            UserId = userId,
            Action = action,
            EntityType = "Product",
            EntityId = entityId,
            Detail = detail
        };
}
