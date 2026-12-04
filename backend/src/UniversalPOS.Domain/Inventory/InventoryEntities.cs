using UniversalPOS.Domain.Common;

namespace UniversalPOS.Domain.Inventory;

public enum StockSourceType
{
    Opening,
    Adjustment,
    Sale,
    Return
}

public sealed class StockBalance : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ProductId { get; set; }
    public Guid WarehouseId { get; set; }
    public decimal Quantity { get; set; }
    public long Version { get; set; }
}

public sealed class StockMovement : AuditableEntity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ProductId { get; set; }
    public Guid WarehouseId { get; set; }
    public decimal Quantity { get; set; }
    public StockSourceType SourceType { get; set; }
    public Guid SourceId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid UserId { get; set; }
}
