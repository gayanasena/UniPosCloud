using UniversalPOS.Domain.Common;

namespace UniversalPOS.Domain.Catalog;

public enum ProductStatus
{
    Active,
    Archived
}

public enum BarcodeSymbology
{
    Ean8,
    Ean13,
    UpcA,
    Code128,
    Qr
}

public sealed class Category : AuditableEntity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class Product : AuditableEntity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid? CategoryId { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal CostPrice { get; set; }
    public decimal TaxRatePercent { get; set; }
    public bool TaxInclusive { get; set; }
    public bool TrackStock { get; set; } = true;
    public ProductStatus Status { get; set; } = ProductStatus.Active;
    public Category? Category { get; set; }
    public List<ProductBarcode> Barcodes { get; set; } = [];
}

public sealed class ProductBarcode : Entity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ProductId { get; set; }
    public string Value { get; set; } = string.Empty;
    public BarcodeSymbology Symbology { get; set; }
    public Product Product { get; set; } = null!;
}
