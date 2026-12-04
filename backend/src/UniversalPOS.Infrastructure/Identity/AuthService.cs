using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UniversalPOS.Application.Abstractions;
using UniversalPOS.Application.Common;
using UniversalPOS.Application.Contracts;
using UniversalPOS.Application.Localization;
using UniversalPOS.Application.Security;
using UniversalPOS.Domain.Identity;
using UniversalPOS.Domain.Organization;
using UniversalPOS.Domain.Tenancy;
using UniversalPOS.Infrastructure.Persistence;
using UniversalPOS.Infrastructure.Security;

namespace UniversalPOS.Infrastructure.Identity;

public sealed class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IAccessTokenFactory _tokens;
    private readonly PasswordHasher<AppUser> _passwords = new();

    public AuthService(AppDbContext db, ITenantContext tenant, IAccessTokenFactory tokens)
    {
        _db = db;
        _tenant = tenant;
        _tokens = tokens;
    }

    public async Task<AuthSession> RegisterAsync(RegisterBusinessRequest request, CancellationToken cancellationToken)
    {
        var businessName = Required(request.BusinessName, "BUSINESS_NAME_REQUIRED", "Enter the business name.");
        var ownerName = Required(request.OwnerName, "OWNER_NAME_REQUIRED", "Enter the owner name.");
        var email = Required(request.Email, "EMAIL_REQUIRED", "Enter an email address.").ToLowerInvariant();
        if (!email.Contains('@') || email.Length > 200)
            throw new AppException("INVALID_EMAIL", "Enter a valid email address.");
        var password = request.Password ?? string.Empty;
        if (password.Length < 8)
            throw new AppException("WEAK_PASSWORD", "Use a password of at least 8 characters.");

        var country = string.IsNullOrWhiteSpace(request.CountryCode) ? "LK" : request.CountryCode.Trim().ToUpperInvariant();
        if (country.Length != 2)
            throw new AppException("INVALID_COUNTRY", "Use a two-letter country code.");

        var currency = string.IsNullOrWhiteSpace(request.CurrencyCode)
            ? (country == "LK" ? "LKR" : "USD")
            : request.CurrencyCode.Trim().ToUpperInvariant();
        if (currency.Length != 3)
            throw new AppException("INVALID_CURRENCY", "Use a three-letter currency code.");

        var timeZone = string.IsNullOrWhiteSpace(request.TimeZone)
            ? (country == "LK" ? "Asia/Colombo" : "UTC")
            : request.TimeZone.Trim();
        TimeZones.Resolve(timeZone);

        var category = string.IsNullOrWhiteSpace(request.Category) ? "GeneralRetail" : request.Category.Trim();
        if (!BusinessCategories.All.Contains(category))
            throw new AppException("INVALID_CATEGORY", "Choose a supported business category.");

        var normalized = email.ToUpperInvariant();
        if (await _db.Users.IgnoreQueryFilters().AnyAsync(user => user.NormalizedEmail == normalized, cancellationToken))
            throw new AppException("EMAIL_IN_USE", "An account with this email already exists.", 409);

        var permissions = await _db.Permissions.ToListAsync(cancellationToken);
        if (permissions.Count == 0)
            throw new AppException("SETUP_INCOMPLETE", "Permission catalog is not initialized.", 500);

        var now = DateTimeOffset.UtcNow;
        var tenant = new Tenant { Name = businessName, Status = TenantStatus.Active };
        var business = new Business
        {
            TenantId = tenant.Id,
            LegalName = businessName,
            TradingName = businessName,
            CountryCode = country,
            CurrencyCode = currency,
            TimeZone = timeZone,
            Category = category,
            Phone = Clean(request.Phone),
            Email = email
        };
        var branch = new Branch
        {
            TenantId = tenant.Id,
            BusinessId = business.Id,
            Name = "Main",
            Code = "MAIN",
            IsDefault = true
        };
        var warehouse = new Warehouse
        {
            TenantId = tenant.Id,
            BranchId = branch.Id,
            Name = "Main",
            Code = "MAIN"
        };
        var register = new Register
        {
            TenantId = tenant.Id,
            BranchId = branch.Id,
            WarehouseId = warehouse.Id,
            Name = "Front counter",
            Code = "FRONT"
        };
        var ownerRole = RoleSeeder.AddForNewTenant(_db, tenant.Id, permissions);
        var user = new AppUser
        {
            TenantId = tenant.Id,
            FullName = ownerName,
            Email = email,
            NormalizedEmail = normalized,
            Status = UserStatus.Active
        };
        user.PasswordHash = _passwords.HashPassword(user, password);

        _db.AddRange(tenant, business, branch, warehouse, register, user);
        _db.Subscriptions.Add(new Subscription
        {
            TenantId = tenant.Id,
            PlanCode = "TRIAL",
            Status = SubscriptionStatus.Trial,
            StartsAt = now,
            EndsAt = now.AddDays(14)
        });
        _db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = ownerRole.Id });

        var codes = AccessRoles.Require(AccessRoles.Owner).Permissions.Distinct().OrderBy(code => code).ToArray();
        var session = CreateSession(user, business.TradingName, business.CurrencyCode, business.TimeZone, codes, [AccessRoles.Owner]);
        await _db.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task<AuthSession> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = Required(request.Email, "EMAIL_REQUIRED", "Enter an email address.").ToUpperInvariant();
        var user = await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(candidate => candidate.NormalizedEmail == email, cancellationToken);
        if (user is null || _passwords.VerifyHashedPassword(user, user.PasswordHash, request.Password ?? string.Empty) == PasswordVerificationResult.Failed)
            throw new AppException("INVALID_CREDENTIALS", "Email or password is incorrect.", 401);
        if (user.Status != UserStatus.Active)
            throw new AppException("USER_DISABLED", "This account is disabled.", 403);

        var tenant = await _db.Tenants.FirstAsync(item => item.Id == user.TenantId, cancellationToken);
        if (tenant.Status != TenantStatus.Active)
            throw new AppException("TENANT_SUSPENDED", "This business is not active.", 403);

        var business = await _db.Businesses.IgnoreQueryFilters().FirstAsync(item => item.TenantId == user.TenantId, cancellationToken);
        var access = await AccessForAsync(user.Id, cancellationToken);
        var session = CreateSession(user, business.TradingName, business.CurrencyCode, business.TimeZone, access.Codes, access.Roles);
        await _db.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task<AuthSession> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var existing = await FindTokenAsync(refreshToken, cancellationToken);
        if (existing.RevokedAt is not null || existing.ExpiresAt <= DateTimeOffset.UtcNow)
            throw new AppException("INVALID_REFRESH", "The refresh token is no longer valid.", 401);

        existing.RevokedAt = DateTimeOffset.UtcNow;
        var user = await _db.Users.IgnoreQueryFilters().FirstAsync(item => item.Id == existing.UserId, cancellationToken);
        var business = await _db.Businesses.IgnoreQueryFilters().FirstAsync(item => item.TenantId == user.TenantId, cancellationToken);
        var access = await AccessForAsync(user.Id, cancellationToken);
        var session = CreateSession(user, business.TradingName, business.CurrencyCode, business.TimeZone, access.Codes, access.Roles);
        await _db.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return;
        var hash = Hash(refreshToken.Trim());
        var existing = await _db.RefreshTokens.IgnoreQueryFilters().FirstOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);
        if (existing is not null && existing.RevokedAt is null)
        {
            existing.RevokedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<UserProfile> MeAsync(CancellationToken cancellationToken)
    {
        var (tenantId, userId) = AccessGuard();
        var user = await _db.Users.FirstAsync(item => item.Id == userId, cancellationToken);
        var business = await _db.Businesses.FirstAsync(item => item.TenantId == tenantId, cancellationToken);
        var access = await AccessForAsync(userId, cancellationToken);
        return Profile(user, business.TradingName, business.CurrencyCode, business.TimeZone, access.Codes, access.Roles);
    }

    public async Task<IReadOnlyList<StaffMember>> ListStaffAsync(CancellationToken cancellationToken)
    {
        Access.RequireOwner(_tenant, Permissions.UserManage);
        var users = await _db.Users.AsNoTracking().OrderBy(user => user.FullName).ToListAsync(cancellationToken);
        var roles = await RoleNamesAsync(users.Select(user => user.Id).ToArray(), cancellationToken);
        return users.Select(user => Member(user, roles)).ToArray();
    }

    public async Task<StaffMember> CreateStaffAsync(CreateStaffRequest request, CancellationToken cancellationToken)
    {
        var (tenantId, _) = Access.RequireOwner(_tenant, Permissions.UserManage);
        var name = Required(request.FullName, "NAME_REQUIRED", "Enter the person's name.");
        var email = Required(request.Email, "EMAIL_REQUIRED", "Enter an email address.").ToLowerInvariant();
        if (!email.Contains('@') || email.Length > 200)
            throw new AppException("INVALID_EMAIL", "Enter a valid email address.");
        var password = request.Password ?? string.Empty;
        if (password.Length < 8)
            throw new AppException("WEAK_PASSWORD", "Use a password of at least 8 characters.");

        var spec = AccessRoles.Require(request.Role);
        var normalized = email.ToUpperInvariant();
        if (await _db.Users.IgnoreQueryFilters().AnyAsync(user => user.NormalizedEmail == normalized, cancellationToken))
            throw new AppException("EMAIL_IN_USE", "An account with this email already exists.", 409);

        var role = await _db.Roles.FirstOrDefaultAsync(item => item.Name == spec.Name, cancellationToken)
            ?? throw new AppException("ROLE_MISSING", "That access level is not set up for this business.", 500);
        var user = new AppUser
        {
            TenantId = tenantId,
            FullName = name,
            Email = email,
            NormalizedEmail = normalized,
            Status = UserStatus.Active
        };
        user.PasswordHash = _passwords.HashPassword(user, password);
        _db.Users.Add(user);
        _db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
        await _db.SaveChangesAsync(cancellationToken);
        return new StaffMember(user.Id, user.FullName, user.Email, spec.Name, user.Status.ToString());
    }

    public async Task<StaffMember> UpdateStaffAsync(Guid id, UpdateStaffRequest request, CancellationToken cancellationToken)
    {
        var (_, actorId) = Access.RequireOwner(_tenant, Permissions.UserManage);
        var user = await _db.Users.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new AppException("USER_NOT_FOUND", "That person was not found.", 404);
        var currentRole = await CurrentRoleNameAsync(user.Id, cancellationToken);
        var nextRole = string.IsNullOrWhiteSpace(request.Role) ? currentRole : AccessRoles.Require(request.Role).Name;
        var nextStatus = user.Status;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<UserStatus>(request.Status.Trim(), true, out var parsed))
                throw new AppException("INVALID_STATUS", "Status must be Active or Disabled.");
            nextStatus = parsed;
        }

        var changingRole = !string.Equals(nextRole, currentRole, StringComparison.OrdinalIgnoreCase);
        var disabling = user.Status == UserStatus.Active && nextStatus != UserStatus.Active;
        if (user.Id == actorId && (changingRole || disabling))
            throw new AppException("SELF_UPDATE", "Ask another owner to change your own access.");
        if (string.Equals(currentRole, AccessRoles.Owner, StringComparison.OrdinalIgnoreCase)
            && user.Status == UserStatus.Active
            && (!string.Equals(nextRole, AccessRoles.Owner, StringComparison.OrdinalIgnoreCase) || nextStatus != UserStatus.Active)
            && await ActiveOwnerCountAsync(user.Id, cancellationToken) == 0)
            throw new AppException("LAST_OWNER", "Keep at least one active owner.");

        user.Status = nextStatus;
        if (changingRole)
        {
            var role = await _db.Roles.FirstAsync(item => item.Name == nextRole, cancellationToken);
            var links = await _db.UserRoles.Where(link => link.UserId == user.Id).ToListAsync(cancellationToken);
            _db.UserRoles.RemoveRange(links);
            _db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new StaffMember(user.Id, user.FullName, user.Email, nextRole, user.Status.ToString());
    }

    private AuthSession CreateSession(AppUser user, string businessName, string currency, string timeZone, IReadOnlyList<string> permissions, IReadOnlyList<string> roles)
    {
        var (accessToken, expiresAt) = _tokens.Create(user.Id, user.TenantId, user.Email, user.FullName, permissions, roles);
        var refresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        _db.RefreshTokens.Add(new RefreshToken
        {
            TenantId = user.TenantId,
            UserId = user.Id,
            TokenHash = Hash(refresh),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(14),
            CreatedAt = DateTimeOffset.UtcNow
        });
        return new AuthSession(accessToken, refresh, expiresAt, Profile(user, businessName, currency, timeZone, permissions, roles));
    }

    private async Task<RefreshToken> FindTokenAsync(string refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new AppException("INVALID_REFRESH", "The refresh token is missing.", 401);
        var hash = Hash(refreshToken.Trim());
        return await _db.RefreshTokens.IgnoreQueryFilters().FirstOrDefaultAsync(token => token.TokenHash == hash, cancellationToken)
            ?? throw new AppException("INVALID_REFRESH", "The refresh token is no longer valid.", 401);
    }

    private async Task<(string[] Codes, string[] Roles)> AccessForAsync(Guid userId, CancellationToken cancellationToken)
    {
        var rows = await _db.UserRoles.IgnoreQueryFilters()
            .Where(link => link.UserId == userId)
            .Select(link => new
            {
                Role = link.Role.Name,
                Codes = link.Role.RolePermissions.Select(permission => permission.Permission.Code)
            })
            .ToListAsync(cancellationToken);
        var codes = rows.SelectMany(row => row.Codes).Distinct().OrderBy(code => code).ToArray();
        var roles = rows.Select(row => row.Role).Distinct().OrderBy(role => role).ToArray();
        return (codes, roles);
    }

    private async Task<Dictionary<Guid, string>> RoleNamesAsync(Guid[] userIds, CancellationToken cancellationToken)
    {
        var rows = await _db.UserRoles.AsNoTracking()
            .Where(link => userIds.Contains(link.UserId))
            .Select(link => new { link.UserId, link.Role.Name })
            .ToListAsync(cancellationToken);
        return rows.GroupBy(row => row.UserId).ToDictionary(group => group.Key, group => group.Select(row => row.Name).OrderBy(name => name).First());
    }

    private async Task<string> CurrentRoleNameAsync(Guid userId, CancellationToken cancellationToken)
    {
        var names = await RoleNamesAsync([userId], cancellationToken);
        return names.GetValueOrDefault(userId) ?? AccessRoles.Sales;
    }

    private async Task<int> ActiveOwnerCountAsync(Guid exceptUserId, CancellationToken cancellationToken)
    {
        var ownerRoleId = await _db.Roles.Where(role => role.Name == AccessRoles.Owner).Select(role => role.Id).FirstAsync(cancellationToken);
        var ownerIds = await _db.UserRoles.Where(link => link.RoleId == ownerRoleId && link.UserId != exceptUserId).Select(link => link.UserId).ToListAsync(cancellationToken);
        return await _db.Users.CountAsync(user => ownerIds.Contains(user.Id) && user.Status == UserStatus.Active, cancellationToken);
    }

    private static StaffMember Member(AppUser user, IReadOnlyDictionary<Guid, string> roles) =>
        new(user.Id, user.FullName, user.Email, roles.GetValueOrDefault(user.Id) ?? "Staff", user.Status.ToString());

    private (Guid TenantId, Guid UserId) AccessGuard()
    {
        if (_tenant.TenantId is null || _tenant.UserId is null)
            throw new AppException("UNAUTHORIZED", "Authentication is required.", 401);
        return (_tenant.TenantId.Value, _tenant.UserId.Value);
    }

    private static UserProfile Profile(AppUser user, string businessName, string currency, string timeZone, IReadOnlyList<string> permissions, IReadOnlyList<string> roles) =>
        new(user.Id, user.TenantId, user.FullName, user.Email, businessName, currency, timeZone, permissions, roles);

    private static string Required(string? value, string code, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new AppException(code, message);
        return value.Trim();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
