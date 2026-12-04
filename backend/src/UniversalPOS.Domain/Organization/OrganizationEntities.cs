using UniversalPOS.Domain.Common;

namespace UniversalPOS.Domain.Organization;

public static class BusinessCategories
{
    public static readonly string[] All =
    [
        "GeneralRetail",
        "Supermarket",
        "Restaurant",
        "Pharmacy",
        "Fashion",
        "Electronics",
        "Wholesale",
        "Hardware",
        "Beauty",
        "Services",
        "Online",
        "Enterprise"
    ];
}

public enum CashSessionStatus
{
    Open,
    Closed
}

public enum CashMovementType
{
    In,
    Out
}

public sealed class Business : AuditableEntity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public string LegalName { get; set; } = string.Empty;
    public string TradingName { get; set; } = string.Empty;
    public string CountryCode { get; set; } = "LK";
    public string CurrencyCode { get; set; } = "LKR";
    public string TimeZone { get; set; } = "Asia/Colombo";
    public string Category { get; set; } = "GeneralRetail";
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? TaxId { get; set; }
    public bool AllowNegativeStock { get; set; }
}

public sealed class Branch : AuditableEntity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid BusinessId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

public sealed class Warehouse : AuditableEntity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public sealed class Register : AuditableEntity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid WarehouseId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public sealed class CashSession : AuditableEntity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid RegisterId { get; set; }
    public Guid OpenedByUserId { get; set; }
    public Guid? ClosedByUserId { get; set; }
    public decimal OpeningAmount { get; set; }
    public decimal? ClosingAmount { get; set; }
    public decimal? ExpectedAmount { get; set; }
    public decimal? Discrepancy { get; set; }
    public string? DiscrepancyReason { get; set; }
    public CashSessionStatus Status { get; set; } = CashSessionStatus.Open;
    public DateTimeOffset? ClosedAt { get; set; }
}

public sealed class CashMovement : AuditableEntity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid CashSessionId { get; set; }
    public CashMovementType Type { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid UserId { get; set; }
}
