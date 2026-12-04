using UniversalPOS.Application.Contracts;

namespace UniversalPOS.Application.Abstractions;

public interface IAuthService
{
    Task<AuthSession> RegisterAsync(RegisterBusinessRequest request, CancellationToken cancellationToken);
    Task<AuthSession> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
    Task<AuthSession> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken);
    Task<UserProfile> MeAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<StaffMember>> ListStaffAsync(CancellationToken cancellationToken);
    Task<StaffMember> CreateStaffAsync(CreateStaffRequest request, CancellationToken cancellationToken);
    Task<StaffMember> UpdateStaffAsync(Guid id, UpdateStaffRequest request, CancellationToken cancellationToken);
}

public interface IBusinessService
{
    Task<BusinessProfile> GetAsync(CancellationToken cancellationToken);
    Task<BusinessProfile> UpdateAsync(UpdateBusinessRequest request, CancellationToken cancellationToken);
}

public interface IShiftService
{
    Task<CurrentRegister> CurrentAsync(CancellationToken cancellationToken);
    Task<CashSessionSnapshot> OpenAsync(OpenShiftRequest request, CancellationToken cancellationToken);
    Task<ShiftCloseResult> CloseAsync(CloseShiftRequest request, CancellationToken cancellationToken);
    Task RecordMovementAsync(CashMovementRequest request, CancellationToken cancellationToken);
}

public interface ICatalogService
{
    Task<PageResult<ProductSummary>> SearchAsync(string? term, bool includeArchived, int page, int pageSize, CancellationToken cancellationToken);
    Task<ProductSummary> CreateAsync(UpsertProductRequest request, CancellationToken cancellationToken);
    Task<ProductSummary> UpdateAsync(Guid id, UpsertProductRequest request, CancellationToken cancellationToken);
    Task ArchiveAsync(Guid id, CancellationToken cancellationToken);
    Task<ProductSummary> LookupBarcodeAsync(string code, CancellationToken cancellationToken);
}

public interface IInventoryService
{
    Task<IReadOnlyList<StockRow>> ListAsync(CancellationToken cancellationToken);
    Task<StockRow> AdjustAsync(StockAdjustmentRequest request, CancellationToken cancellationToken);
}

public interface ICheckoutService
{
    Task<CheckoutReceipt> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken);
    Task<PageResult<SaleSummary>> ListSalesAsync(DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken cancellationToken);
    Task<SaleDetail> GetSaleAsync(Guid id, CancellationToken cancellationToken);
    Task<ReturnReceipt> ReturnAsync(Guid saleId, CreateReturnRequest request, CancellationToken cancellationToken);
}

public interface IReportService
{
    Task<DashboardToday> TodayAsync(CancellationToken cancellationToken);
    Task<SalesReport> SalesAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken);
}
