using System.Security.Claims;
using UniversalPOS.Application.Abstractions;

namespace UniversalPOS.Api.Security;

public sealed class HttpTenantContext : ITenantContext
{
    private readonly IHttpContextAccessor _http;

    public HttpTenantContext(IHttpContextAccessor http)
    {
        _http = http;
    }

    private ClaimsPrincipal? User => _http.HttpContext?.User;

    public Guid? TenantId => ReadGuid("tenant_id");
    public Guid? UserId => ReadGuid("sub");
    public IReadOnlyCollection<string> Permissions =>
        User?.FindAll("permission").Select(claim => claim.Value).Distinct().ToArray() ?? [];

    public IReadOnlyCollection<string> Roles =>
        User?.FindAll("role").Select(claim => claim.Value).Distinct().ToArray() ?? [];

    public bool Has(string permission) => Permissions.Contains(permission);
    public bool IsOwner => Roles.Contains("Owner");

    private Guid? ReadGuid(string claimType)
    {
        var value = User?.FindFirst(claimType)?.Value;
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
