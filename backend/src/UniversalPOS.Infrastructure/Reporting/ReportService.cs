using Microsoft.EntityFrameworkCore;
using UniversalPOS.Application.Abstractions;
using UniversalPOS.Application.Contracts;
using UniversalPOS.Application.Security;
using UniversalPOS.Infrastructure.Organization;
using UniversalPOS.Infrastructure.Persistence;
using UniversalPOS.Infrastructure.Security;

namespace UniversalPOS.Infrastructure.Reporting;

public sealed class ReportService : IReportService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public ReportService(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<DashboardToday> TodayAsync(CancellationToken cancellationToken)
    {
        Access.Require(_tenant, Permissions.ReportView);
        var business = await _db.Businesses.AsNoTracking().FirstAsync(cancellationToken);
        var range = BusinessClock.Range(business.TimeZone, null, null);
        var start = range.StartUtc;
        var end = range.EndUtc;
        var sales = (await _db.Sales.AsNoTracking().Select(sale => new { sale.CreatedAt, sale.GrandTotal }).ToListAsync(cancellationToken))
            .Where(sale => sale.CreatedAt >= start && sale.CreatedAt < end)
            .Select(sale => sale.GrandTotal)
            .ToList();
        var refunds = (await _db.SaleReturns.AsNoTracking().Select(item => new { item.CreatedAt, item.RefundAmount }).ToListAsync(cancellationToken))
            .Where(item => item.CreatedAt >= start && item.CreatedAt < end)
            .Select(item => item.RefundAmount)
            .ToList();
        var tracked = await _db.Products.AsNoTracking().CountAsync(product => product.TrackStock && product.Status == Domain.Catalog.ProductStatus.Active, cancellationToken);
        var quantities = await _db.StockBalances.AsNoTracking()
            .Select(row => new { row.ProductId, row.Quantity })
            .ToListAsync(cancellationToken);

        return new DashboardToday(
            business.CurrencyCode,
            sales.Sum(),
            sales.Count,
            refunds.Sum(),
            tracked,
            quantities.GroupBy(row => row.ProductId).Count(group => group.Sum(row => row.Quantity) <= 5));
    }

    public async Task<SalesReport> SalesAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        Access.Require(_tenant, Permissions.ReportView);
        var business = await _db.Businesses.AsNoTracking().FirstAsync(cancellationToken);
        var range = BusinessClock.Range(business.TimeZone, from, to);
        var start = range.StartUtc;
        var end = range.EndUtc;
        var sales = (await _db.Sales.AsNoTracking()
            .Select(sale => new { sale.Id, sale.CreatedAt, sale.Subtotal, sale.DiscountTotal, sale.TaxTotal, sale.GrandTotal })
            .ToListAsync(cancellationToken))
            .Where(sale => sale.CreatedAt >= start && sale.CreatedAt < end)
            .ToList();
        var saleIds = sales.Select(sale => sale.Id).ToArray();
        var lines = await _db.SaleLines.AsNoTracking().Where(line => saleIds.Contains(line.SaleId))
            .Select(line => new { line.Sku, line.ProductName, line.Quantity, line.LineTotal })
            .ToListAsync(cancellationToken);
        var products = lines
            .GroupBy(line => new { line.Sku, line.ProductName })
            .Select(group => new ProductSalesRow(group.Key.Sku, group.Key.ProductName, group.Sum(line => line.Quantity), group.Sum(line => line.LineTotal)))
            .OrderByDescending(row => row.Total)
            .Take(20)
            .ToArray();
        var paymentRows = await _db.Payments.AsNoTracking().Where(payment => saleIds.Contains(payment.SaleId))
            .Select(payment => new { payment.Method, payment.Amount })
            .ToListAsync(cancellationToken);
        var payments = paymentRows
            .GroupBy(payment => payment.Method)
            .Select(group => new PaymentTotal(group.Key.ToString(), group.Sum(payment => payment.Amount)))
            .ToArray();
        var refunds = (await _db.SaleReturns.AsNoTracking().Select(item => new { item.CreatedAt, item.RefundAmount }).ToListAsync(cancellationToken))
            .Where(item => item.CreatedAt >= start && item.CreatedAt < end)
            .Select(item => item.RefundAmount)
            .ToList();

        return new SalesReport(
            range.From,
            range.To,
            business.CurrencyCode,
            sales.Count,
            sales.Sum(sale => sale.Subtotal),
            sales.Sum(sale => sale.DiscountTotal),
            sales.Sum(sale => sale.TaxTotal),
            sales.Sum(sale => sale.GrandTotal),
            refunds.Sum(),
            payments,
            products);
    }
}
