using UniversalPOS.Domain.Common;

namespace UniversalPOS.Domain.Tenancy;

public enum TenantStatus
{
    Active,
    Suspended,
    Deactivated
}

public enum SubscriptionStatus
{
    Trial,
    Active,
    PastDue,
    Cancelled
}

public sealed class Tenant : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public TenantStatus Status { get; set; } = TenantStatus.Active;
}

public sealed class Subscription : AuditableEntity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public string PlanCode { get; set; } = "TRIAL";
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Trial;
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
}
