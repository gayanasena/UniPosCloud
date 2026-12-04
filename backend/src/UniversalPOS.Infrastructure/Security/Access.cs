using UniversalPOS.Application.Abstractions;
using UniversalPOS.Application.Common;

namespace UniversalPOS.Infrastructure.Security;

internal static class Access
{
    public static (Guid TenantId, Guid UserId) Require(ITenantContext tenant, string permission)
    {
        if (tenant.TenantId is null || tenant.UserId is null)
            throw new AppException("UNAUTHORIZED", "Authentication is required.", 401);
        if (!tenant.Has(permission))
            throw new AppException("FORBIDDEN", "You do not have permission for this action.", 403);
        return (tenant.TenantId.Value, tenant.UserId.Value);
    }

    public static (Guid TenantId, Guid UserId) RequireAny(ITenantContext tenant, params string[] permissions)
    {
        if (tenant.TenantId is null || tenant.UserId is null)
            throw new AppException("UNAUTHORIZED", "Authentication is required.", 401);
        if (!permissions.Any(tenant.Has))
            throw new AppException("FORBIDDEN", "You do not have permission for this action.", 403);
        return (tenant.TenantId.Value, tenant.UserId.Value);
    }

    public static (Guid TenantId, Guid UserId) RequireOwner(ITenantContext tenant, string permission)
    {
        var access = Require(tenant, permission);
        if (!tenant.IsOwner)
            throw new AppException("FORBIDDEN", "Only an owner can do this.", 403);
        return access;
    }
}
