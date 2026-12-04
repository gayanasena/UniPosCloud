using Microsoft.EntityFrameworkCore;
using UniversalPOS.Application.Abstractions;
using UniversalPOS.Application.Common;
using UniversalPOS.Application.Contracts;
using UniversalPOS.Application.Security;
using UniversalPOS.Domain.Billing;
using UniversalPOS.Domain.Organization;
using UniversalPOS.Infrastructure.Persistence;
using UniversalPOS.Infrastructure.Security;

namespace UniversalPOS.Infrastructure.Organization;

public sealed class BusinessService : IBusinessService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public BusinessService(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<BusinessProfile> GetAsync(CancellationToken cancellationToken)
    {
        Access.RequireOwner(_tenant, Permissions.BusinessSettings);
        return Map(await _db.Businesses.AsNoTracking().FirstAsync(cancellationToken));
    }

    public async Task<BusinessProfile> UpdateAsync(UpdateBusinessRequest request, CancellationToken cancellationToken)
    {
        Access.RequireOwner(_tenant, Permissions.BusinessSettings);
        var business = await _db.Businesses.FirstAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(request.TradingName))
            business.TradingName = request.TradingName.Trim();
        if (request.Phone is not null)
            business.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        if (request.Email is not null)
            business.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        if (request.TaxId is not null)
            business.TaxId = string.IsNullOrWhiteSpace(request.TaxId) ? null : request.TaxId.Trim();
        if (request.AllowNegativeStock is not null)
            business.AllowNegativeStock = request.AllowNegativeStock.Value;
        await _db.SaveChangesAsync(cancellationToken);
        return Map(business);
    }

    private static BusinessProfile Map(Business business) =>
        new(business.Id, business.LegalName, business.TradingName, business.CountryCode, business.CurrencyCode,
            business.TimeZone, business.Category, business.Phone, business.Email, business.TaxId, business.AllowNegativeStock);
}

public sealed class ShiftService : IShiftService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public ShiftService(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<CurrentRegister> CurrentAsync(CancellationToken cancellationToken)
    {
        Access.RequireAny(_tenant, Permissions.SaleCreate, Permissions.ShiftManage);
        var register = await RegisterAsync(cancellationToken);
        var branch = await _db.Branches.AsNoTracking().FirstAsync(item => item.Id == register.BranchId, cancellationToken);
        var session = await OpenSessionAsync(register.Id, cancellationToken);
        return new CurrentRegister(
            new RegisterSnapshot(register.Id, register.Name, register.Code, branch.Id, branch.Name, register.WarehouseId),
            session is null ? null : new CashSessionSnapshot(session.Id, session.OpeningAmount, session.CreatedAt));
    }

    public async Task<CashSessionSnapshot> OpenAsync(OpenShiftRequest request, CancellationToken cancellationToken)
    {
        var (_, userId) = Access.Require(_tenant, Permissions.ShiftManage);
        if (request.OpeningAmount < 0)
            throw new AppException("INVALID_AMOUNT", "Opening cash cannot be negative.");
        var register = await RegisterAsync(cancellationToken);
        if (await OpenSessionAsync(register.Id, cancellationToken) is not null)
            throw new AppException("REGISTER_ALREADY_OPEN", "This register already has an open shift.", 409);

        var session = new CashSession
        {
            TenantId = register.TenantId,
            RegisterId = register.Id,
            OpenedByUserId = userId,
            OpeningAmount = MoneyMath.Round(request.OpeningAmount, Currencies.Scale(await CurrencyAsync(cancellationToken))),
            Status = CashSessionStatus.Open
        };
        _db.CashSessions.Add(session);
        await _db.SaveChangesAsync(cancellationToken);
        return new CashSessionSnapshot(session.Id, session.OpeningAmount, session.CreatedAt);
    }

    public async Task<ShiftCloseResult> CloseAsync(CloseShiftRequest request, CancellationToken cancellationToken)
    {
        var (_, userId) = Access.Require(_tenant, Permissions.ShiftManage);
        var register = await RegisterAsync(cancellationToken);
        var session = await OpenSessionAsync(register.Id, cancellationToken)
            ?? throw new AppException("REGISTER_CLOSED", "There is no open shift to close.", 409);
        var currency = await CurrencyAsync(cancellationToken);
        var scale = Currencies.Scale(currency);
        var counted = MoneyMath.Round(request.CountedCash, scale);
        if (counted < 0)
            throw new AppException("INVALID_AMOUNT", "Counted cash cannot be negative.");

        var cashSales = (await _db.Payments.Where(payment => payment.Method == Domain.Sales.PaymentMethod.Cash && payment.Sale.CashSessionId == session.Id)
            .Select(payment => payment.Amount).ToListAsync(cancellationToken)).Sum();
        var cashRefunds = (await _db.SaleReturns.Where(item => item.CashSessionId == session.Id && item.RefundMethod == Domain.Sales.PaymentMethod.Cash)
            .Select(item => item.RefundAmount).ToListAsync(cancellationToken)).Sum();
        var cashIn = (await _db.CashMovements.Where(item => item.CashSessionId == session.Id && item.Type == CashMovementType.In)
            .Select(item => item.Amount).ToListAsync(cancellationToken)).Sum();
        var cashOut = (await _db.CashMovements.Where(item => item.CashSessionId == session.Id && item.Type == CashMovementType.Out)
            .Select(item => item.Amount).ToListAsync(cancellationToken)).Sum();
        var expected = MoneyMath.Round(session.OpeningAmount + cashSales - cashRefunds + cashIn - cashOut, scale);
        var discrepancy = MoneyMath.Round(counted - expected, scale);
        if (discrepancy != 0 && string.IsNullOrWhiteSpace(request.DiscrepancyReason))
            throw new AppException("REASON_REQUIRED", "Enter a reason for the cash difference.");

        session.Status = CashSessionStatus.Closed;
        session.ClosedAt = DateTimeOffset.UtcNow;
        session.ClosedByUserId = userId;
        session.ClosingAmount = counted;
        session.ExpectedAmount = expected;
        session.Discrepancy = discrepancy;
        session.DiscrepancyReason = string.IsNullOrWhiteSpace(request.DiscrepancyReason) ? null : request.DiscrepancyReason.Trim();
        await _db.SaveChangesAsync(cancellationToken);
        return new ShiftCloseResult(session.Id, session.OpeningAmount, cashSales, cashRefunds, cashIn, cashOut, expected, counted, discrepancy);
    }

    public async Task RecordMovementAsync(CashMovementRequest request, CancellationToken cancellationToken)
    {
        var (_, userId) = Access.Require(_tenant, Permissions.ShiftManage);
        if (!Enum.TryParse<CashMovementType>(request.Type, true, out var type))
            throw new AppException("INVALID_MOVEMENT", "Type must be In or Out.");
        if (request.Amount <= 0)
            throw new AppException("INVALID_AMOUNT", "Enter an amount greater than zero.");
        var reason = (request.Reason ?? string.Empty).Trim();
        if (reason.Length < 3)
            throw new AppException("REASON_REQUIRED", "Enter a reason.");

        var register = await RegisterAsync(cancellationToken);
        var session = await OpenSessionAsync(register.Id, cancellationToken)
            ?? throw new AppException("REGISTER_CLOSED", "Open the register first.", 409);
        var scale = Currencies.Scale(await CurrencyAsync(cancellationToken));
        _db.CashMovements.Add(new CashMovement
        {
            TenantId = register.TenantId,
            CashSessionId = session.Id,
            Type = type,
            Amount = MoneyMath.Round(request.Amount, scale),
            Reason = reason,
            UserId = userId
        });
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Register> RegisterAsync(CancellationToken cancellationToken) =>
        await _db.Registers.FirstOrDefaultAsync(cancellationToken)
        ?? throw new AppException("REGISTER_MISSING", "No register is configured.", 409);

    private Task<CashSession?> OpenSessionAsync(Guid registerId, CancellationToken cancellationToken) =>
        _db.CashSessions.FirstOrDefaultAsync(session => session.RegisterId == registerId && session.Status == CashSessionStatus.Open, cancellationToken);

    private Task<string> CurrencyAsync(CancellationToken cancellationToken) =>
        _db.Businesses.Select(business => business.CurrencyCode).FirstAsync(cancellationToken);
}
