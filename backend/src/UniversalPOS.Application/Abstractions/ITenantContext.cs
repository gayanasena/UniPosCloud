namespace UniversalPOS.Application.Abstractions;

public interface ITenantContext
{
    Guid? TenantId { get; }
    Guid? UserId { get; }
    IReadOnlyCollection<string> Permissions { get; }
    IReadOnlyCollection<string> Roles { get; }
    bool Has(string permission);
    bool IsOwner { get; }
}

public interface IAccessTokenFactory
{
    (string Token, DateTimeOffset ExpiresAt) Create(
        Guid userId,
        Guid tenantId,
        string email,
        string fullName,
        IReadOnlyList<string> permissions,
        IReadOnlyList<string> roles);
}
