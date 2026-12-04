using Microsoft.EntityFrameworkCore;
using UniversalPOS.Application.Security;
using UniversalPOS.Domain.Identity;
using UniversalPOS.Infrastructure.Persistence;

namespace UniversalPOS.Infrastructure.Identity;

internal static class RoleSeeder
{
    public static async Task EnsureAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var known = await db.Permissions.ToListAsync(cancellationToken);
        var missing = Permissions.All.Where(definition => known.All(permission => permission.Code != definition.Code)).ToList();
        if (missing.Count > 0)
        {
            db.Permissions.AddRange(missing.Select(definition => new Permission
            {
                Code = definition.Code,
                Name = definition.Name,
                Module = definition.Module
            }));
            await db.SaveChangesAsync(cancellationToken);
            known = await db.Permissions.ToListAsync(cancellationToken);
        }

        var tenantIds = await db.Tenants.Select(tenant => tenant.Id).ToListAsync(cancellationToken);
        foreach (var tenantId in tenantIds)
            await SyncTenantAsync(db, tenantId, known, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public static Role AddForNewTenant(AppDbContext db, Guid tenantId, IReadOnlyList<Permission> permissions)
    {
        Role? owner = null;
        foreach (var spec in AccessRoles.All)
        {
            var role = new Role { TenantId = tenantId, Name = spec.Name };
            db.Roles.Add(role);
            foreach (var code in spec.Permissions)
            {
                var permission = permissions.First(item => item.Code == code);
                db.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permission.Id });
            }

            if (spec.Name == AccessRoles.Owner)
                owner = role;
        }

        return owner ?? throw new InvalidOperationException("Owner role was not created.");
    }

    private static async Task SyncTenantAsync(AppDbContext db, Guid tenantId, IReadOnlyList<Permission> permissions, CancellationToken cancellationToken)
    {
        var roles = await db.Roles.IgnoreQueryFilters().Where(role => role.TenantId == tenantId).ToListAsync(cancellationToken);
        var roleIds = roles.Select(role => role.Id).ToArray();
        var links = roleIds.Length == 0
            ? []
            : await db.RolePermissions.Where(link => roleIds.Contains(link.RoleId)).ToListAsync(cancellationToken);

        foreach (var spec in AccessRoles.All)
        {
            var role = roles.FirstOrDefault(item => item.Name == spec.Name);
            if (role is null)
            {
                role = new Role { TenantId = tenantId, Name = spec.Name };
                db.Roles.Add(role);
                roles.Add(role);
            }

            var wanted = spec.Permissions.Select(code => permissions.First(permission => permission.Code == code).Id).ToHashSet();
            var current = links.Where(link => link.RoleId == role.Id).ToList();
            foreach (var extra in current.Where(link => !wanted.Contains(link.PermissionId)))
                db.RolePermissions.Remove(extra);

            var have = current.Select(link => link.PermissionId).ToHashSet();
            foreach (var permissionId in wanted.Where(id => !have.Contains(id)))
            {
                var link = new RolePermission { RoleId = role.Id, PermissionId = permissionId };
                db.RolePermissions.Add(link);
                links.Add(link);
            }
        }
    }
}
