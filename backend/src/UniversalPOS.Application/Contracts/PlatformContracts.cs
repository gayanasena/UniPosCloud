namespace UniversalPOS.Application.Contracts;

public sealed record RegisterBusinessRequest(
    string BusinessName,
    string OwnerName,
    string Email,
    string Password,
    string? CountryCode,
    string? CurrencyCode,
    string? TimeZone,
    string? Category,
    string? Phone);

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record UserProfile(
    Guid Id,
    Guid TenantId,
    string FullName,
    string Email,
    string BusinessName,
    string CurrencyCode,
    string TimeZone,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> Roles);

public sealed record StaffMember(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    string Status);

public sealed record CreateStaffRequest(
    string FullName,
    string Email,
    string Password,
    string Role);

public sealed record UpdateStaffRequest(
    string? Role,
    string? Status);

public sealed record AuthSession(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAt,
    UserProfile User);

public sealed record BusinessProfile(
    Guid Id,
    string LegalName,
    string TradingName,
    string CountryCode,
    string CurrencyCode,
    string TimeZone,
    string Category,
    string? Phone,
    string? Email,
    string? TaxId,
    bool AllowNegativeStock);

public sealed record UpdateBusinessRequest(
    string? TradingName,
    string? Phone,
    string? Email,
    string? TaxId,
    bool? AllowNegativeStock);

public sealed record RegisterSnapshot(
    Guid Id,
    string Name,
    string Code,
    Guid BranchId,
    string BranchName,
    Guid WarehouseId);

public sealed record CashSessionSnapshot(
    Guid Id,
    decimal OpeningAmount,
    DateTimeOffset OpenedAt);

public sealed record CurrentRegister(
    RegisterSnapshot Register,
    CashSessionSnapshot? OpenSession);

public sealed record OpenShiftRequest(decimal OpeningAmount);

public sealed record CloseShiftRequest(decimal CountedCash, string? DiscrepancyReason);

public sealed record ShiftCloseResult(
    Guid SessionId,
    decimal OpeningAmount,
    decimal CashSales,
    decimal CashRefunds,
    decimal CashIn,
    decimal CashOut,
    decimal ExpectedCash,
    decimal CountedCash,
    decimal Discrepancy);

public sealed record CashMovementRequest(string Type, decimal Amount, string Reason);

public sealed record PageResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
