using Microsoft.EntityFrameworkCore;
using UniversalPOS.Application.Abstractions;
using UniversalPOS.Application.Common;
using UniversalPOS.Application.Contracts;
using UniversalPOS.Application.Security;
using UniversalPOS.Domain.Audit;
using UniversalPOS.Domain.Billing;
using UniversalPOS.Domain.Catalog;
using UniversalPOS.Domain.Inventory;
using UniversalPOS.Domain.Organization;
using UniversalPOS.Domain.Sales;
using UniversalPOS.Infrastructure.Catalog;
using UniversalPOS.Infrastructure.Inventory;
using UniversalPOS.Infrastructure.Organization;
using UniversalPOS.Infrastructure.Persistence;
using UniversalPOS.Infrastructure.Security;

namespace UniversalPOS.Infrastructure.Sales;

public sealed class CheckoutService : ICheckoutService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public CheckoutService(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<CheckoutReceipt> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken)
    {
        var (tenantId, userId) = Access.Require(_tenant, Permissions.SaleCreate);
        var key = (request.IdempotencyKey ?? string.Empty).Trim();
        if (key.Length is < 8 or > 80)
            throw new AppException("IDEMPOTENCY_KEY_REQUIRED", "Send a stable idempotency key for this checkout.");
        if (request.Lines is null || request.Lines.Count == 0)
            throw new AppException("EMPTY_SALE", "Add at least one item.");

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var existing = await FindSaleAsync(key, cancellationToken);
                if (existing is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                    return await MapReceiptAsync(existing, replayed: true, cancellationToken);
                }

                var receipt = await CreateSaleAsync(request, key, tenantId, userId, cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return receipt;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 3)
            {
                await transaction.RollbackAsync(cancellationToken);
                _db.ChangeTracker.Clear();
            }
            catch (DbUpdateException exception) when (IsUniqueViolation(exception))
            {
                await transaction.RollbackAsync(cancellationToken);
                _db.ChangeTracker.Clear();
                var existing = await FindSaleAsync(key, cancellationToken);
                if (existing is not null)
                    return await MapReceiptAsync(existing, replayed: true, cancellationToken);
                if (attempt == 3)
                    throw;
            }
        }

        throw new AppException("SALE_CONFLICT", "The sale could not be saved. Try again.", 409);
    }

    public async Task<PageResult<SaleSummary>> ListSalesAsync(DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken cancellationToken)
    {
        Access.RequireAny(_tenant, Permissions.SaleCreate, Permissions.ReportView);
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var business = await _db.Businesses.AsNoTracking().FirstAsync(cancellationToken);
        var range = BusinessClock.Range(business.TimeZone, from, to);
        var start = range.StartUtc;
        var end = range.EndUtc;
        var sales = (await _db.Sales.AsNoTracking().ToListAsync(cancellationToken))
            .Where(sale => sale.CreatedAt >= start && sale.CreatedAt < end)
            .OrderByDescending(sale => sale.CreatedAt)
            .ToList();
        var total = sales.Count;
        sales = sales.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        var ids = sales.Select(sale => sale.Id).ToArray();
        var refundRows = await _db.SaleReturns.AsNoTracking().Where(item => ids.Contains(item.SaleId))
            .Select(item => new { item.SaleId, item.RefundAmount })
            .ToListAsync(cancellationToken);
        var refunds = refundRows.GroupBy(item => item.SaleId).ToDictionary(group => group.Key, group => group.Sum(item => item.RefundAmount));

        var items = sales.Select(sale => new SaleSummary(
            sale.Id, sale.TransactionNumber, sale.CreatedAt, sale.CustomerName, sale.GrandTotal, sale.TaxTotal, sale.CurrencyCode,
            refunds.GetValueOrDefault(sale.Id))).ToArray();
        return new PageResult<SaleSummary>(items, total, page, pageSize);
    }

    public async Task<SaleDetail> GetSaleAsync(Guid id, CancellationToken cancellationToken)
    {
        Access.RequireAny(_tenant, Permissions.SaleCreate, Permissions.ReportView);
        var sale = await FindSaleAsync(id, cancellationToken) ?? throw new AppException("SALE_NOT_FOUND", "Sale was not found.", 404);
        var returned = await ReturnedQuantitiesAsync(sale.Id, cancellationToken);
        var lines = sale.Lines.Select(line =>
        {
            var already = returned.GetValueOrDefault(line.Id);
            return new ReturnableLine(line.Id, line.ProductName, line.Quantity, already, line.Quantity - already, line.LineTotal);
        }).ToArray();
        return new SaleDetail(await MapReceiptAsync(sale, false, cancellationToken), lines);
    }

    public async Task<ReturnReceipt> ReturnAsync(Guid saleId, CreateReturnRequest request, CancellationToken cancellationToken)
    {
        var (tenantId, userId) = Access.Require(_tenant, Permissions.SaleRefund);
        var key = (request.IdempotencyKey ?? string.Empty).Trim();
        if (key.Length is < 8 or > 80)
            throw new AppException("IDEMPOTENCY_KEY_REQUIRED", "Send a stable idempotency key for this return.");
        var reason = (request.Reason ?? string.Empty).Trim();
        if (reason.Length < 3)
            throw new AppException("REASON_REQUIRED", "Enter a return reason.");
        if (!Enum.TryParse<PaymentMethod>(request.RefundMethod, true, out var refundMethod))
            throw new AppException("INVALID_PAYMENT", "Refund method must be Cash or BankTransfer.");
        if (request.Lines is null || request.Lines.Count == 0)
            throw new AppException("EMPTY_RETURN", "Select at least one item to return.");

        var existing = await _db.SaleReturns.AsNoTracking().FirstOrDefaultAsync(item => item.IdempotencyKey == key, cancellationToken);
        if (existing is not null)
        {
            var originalNumber = await _db.Sales.Where(sale => sale.Id == existing.SaleId).Select(sale => sale.TransactionNumber).FirstAsync(cancellationToken);
            return new ReturnReceipt(existing.Id, existing.ReturnNumber, existing.SaleId, originalNumber, existing.RefundAmount, existing.RefundMethod.ToString(), existing.CreatedAt);
        }

        var sale = await _db.Sales.Include(item => item.Lines).FirstOrDefaultAsync(item => item.Id == saleId, cancellationToken)
            ?? throw new AppException("SALE_NOT_FOUND", "Sale was not found.", 404);
        var register = await _db.Registers.FirstAsync(item => item.Id == sale.RegisterId, cancellationToken);
        var session = await _db.CashSessions.FirstOrDefaultAsync(item => item.RegisterId == register.Id && item.Status == CashSessionStatus.Open, cancellationToken)
            ?? throw new AppException("REGISTER_CLOSED", "Open the register before processing a return.", 409);
        var business = await _db.Businesses.FirstAsync(cancellationToken);
        var branch = await _db.Branches.FirstAsync(item => item.Id == sale.BranchId, cancellationToken);
        var scale = Currencies.Scale(business.CurrencyCode);
        var returned = await ReturnedQuantitiesAsync(sale.Id, cancellationToken);
        var refund = 0m;
        var returnId = Guid.NewGuid();
        var lines = new List<SaleReturnLine>();

        foreach (var requested in request.Lines)
        {
            var line = sale.Lines.FirstOrDefault(item => item.Id == requested.SaleLineId)
                ?? throw new AppException("LINE_NOT_FOUND", "A selected item is not on this sale.");
            if (requested.Quantity <= 0)
                throw new AppException("INVALID_QUANTITY", "Return quantity must be greater than zero.");
            var already = returned.GetValueOrDefault(line.Id);
            var remaining = line.Quantity - already;
            if (requested.Quantity > remaining)
                throw new AppException("RETURN_EXCEEDS_SALE", "Return quantity exceeds the quantity still eligible.");
            if (!Enum.TryParse<StockDisposition>(requested.Disposition, true, out var disposition))
                throw new AppException("INVALID_DISPOSITION", "Disposition must be Sellable or Damaged.");

            var amount = requested.Quantity == remaining
                ? MoneyMath.Round(line.LineTotal - Proportional(line.LineTotal, already, line.Quantity, scale), scale)
                : MoneyMath.Round(line.LineTotal * requested.Quantity / line.Quantity, scale);
            refund += amount;
            lines.Add(new SaleReturnLine
            {
                TenantId = tenantId,
                SaleReturnId = returnId,
                SaleLineId = line.Id,
                Quantity = requested.Quantity,
                Amount = amount,
                Disposition = disposition
            });

            if (disposition == StockDisposition.Sellable)
            {
                var product = await _db.Products.AsNoTracking().FirstAsync(item => item.Id == line.ProductId, cancellationToken);
                if (product.TrackStock)
                {
                    await StockBook.ApplyAsync(_db, tenantId, userId, product.Id, sale.WarehouseId, requested.Quantity, true,
                        StockSourceType.Return, returnId, "Return " + reason, cancellationToken);
                }
            }
        }

        var number = await DocumentNumbers.NextAsync(_db, tenantId, branch.Id, branch.Code, "CN", business.TimeZone, cancellationToken);
        var saleReturn = new SaleReturn
        {
            Id = returnId,
            TenantId = tenantId,
            SaleId = sale.Id,
            CashSessionId = session.Id,
            UserId = userId,
            ReturnNumber = number,
            IdempotencyKey = key,
            Reason = reason,
            RefundMethod = refundMethod,
            RefundAmount = MoneyMath.Round(refund, scale),
            Lines = lines
        };
        _db.SaleReturns.Add(saleReturn);
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = tenantId,
            UserId = userId,
            Action = "SALE_RETURNED",
            EntityType = "SaleReturn",
            EntityId = returnId,
            Detail = number
        });
        await _db.SaveChangesAsync(cancellationToken);
        return new ReturnReceipt(saleReturn.Id, number, sale.Id, sale.TransactionNumber, saleReturn.RefundAmount, refundMethod.ToString(), saleReturn.CreatedAt == default ? DateTimeOffset.UtcNow : saleReturn.CreatedAt);
    }

    private async Task<CheckoutReceipt> CreateSaleAsync(CheckoutRequest request, string key, Guid tenantId, Guid userId, CancellationToken cancellationToken)
    {
        var business = await _db.Businesses.FirstAsync(cancellationToken);
        var register = await _db.Registers.FirstAsync(cancellationToken);
        var branch = await _db.Branches.FirstAsync(item => item.Id == register.BranchId, cancellationToken);
        var session = await _db.CashSessions.FirstOrDefaultAsync(item => item.RegisterId == register.Id && item.Status == CashSessionStatus.Open, cancellationToken)
            ?? throw new AppException("REGISTER_CLOSED", "Open the register before selling.", 409);
        var scale = Currencies.Scale(business.CurrencyCode);

        var resolved = new List<(Product Product, decimal Quantity, decimal Discount)>();
        foreach (var line in request.Lines)
        {
            var product = await ResolveProductAsync(line, cancellationToken);
            if (product.Status != ProductStatus.Active)
                throw new AppException("PRODUCT_ARCHIVED", $"{product.Name} is archived.");
            if (line.Quantity <= 0)
                throw new AppException("INVALID_QUANTITY", "Quantity must be greater than zero.");
            if (line.LineDiscount < 0)
                throw new AppException("INVALID_DISCOUNT", "Discount cannot be negative.");
            resolved.Add((product, line.Quantity, line.LineDiscount));
        }

        if ((request.InvoiceDiscount > 0 || resolved.Any(line => line.Discount > 0)) && !_tenant.Has(Permissions.DiscountApply))
            throw new AppException("FORBIDDEN", "You do not have permission to apply discounts.", 403);

        var calculated = SaleCalculator.ApplyInvoiceDiscount(
            resolved.Select(line => SaleCalculator.CalculateLine(
                line.Product.Id, line.Product.Sku, line.Product.Name, line.Quantity, line.Product.SellingPrice, line.Product.CostPrice,
                line.Discount, line.Product.TaxRatePercent, line.Product.TaxInclusive, scale)).ToArray(),
            request.InvoiceDiscount,
            scale);
        var totals = SaleCalculator.Sum(calculated, scale);
        var payments = BuildPayments(request.Payments, totals.GrandTotal, scale);

        var saleId = Guid.NewGuid();
        var number = await DocumentNumbers.NextAsync(_db, tenantId, branch.Id, branch.Code, "INV", business.TimeZone, cancellationToken);
        var sale = new Sale
        {
            Id = saleId,
            TenantId = tenantId,
            BranchId = branch.Id,
            RegisterId = register.Id,
            WarehouseId = register.WarehouseId,
            CashSessionId = session.Id,
            CashierUserId = userId,
            TransactionNumber = number,
            IdempotencyKey = key,
            CurrencyCode = business.CurrencyCode,
            CustomerName = string.IsNullOrWhiteSpace(request.CustomerName) ? null : request.CustomerName.Trim(),
            Subtotal = totals.Subtotal,
            DiscountTotal = totals.DiscountTotal,
            TaxTotal = totals.TaxTotal,
            GrandTotal = totals.GrandTotal,
            Lines = calculated.Select(line => new SaleLine
            {
                TenantId = tenantId,
                SaleId = saleId,
                ProductId = line.ProductId,
                Sku = line.Sku,
                ProductName = line.Name,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                UnitCost = line.UnitCost,
                Gross = line.Gross,
                LineDiscount = line.LineDiscount,
                InvoiceDiscount = line.InvoiceDiscount,
                TaxRatePercent = line.TaxRatePercent,
                TaxInclusive = line.TaxInclusive,
                TaxableAmount = line.TaxableAmount,
                TaxAmount = line.TaxAmount,
                LineTotal = line.LineTotal
            }).ToList(),
            Payments = payments.Select(payment => new Payment
            {
                TenantId = tenantId,
                SaleId = saleId,
                Method = payment.Method,
                Status = PaymentStatus.Captured,
                Amount = payment.Amount,
                Tendered = payment.Tendered,
                Reference = payment.Reference
            }).ToList(),
            Invoice = new Invoice
            {
                TenantId = tenantId,
                SaleId = saleId,
                InvoiceNumber = number,
                CountryCode = business.CountryCode,
                CurrencyCode = business.CurrencyCode,
                JurisdictionRuleVersion = "unspecified-v1",
                TaxTotal = totals.TaxTotal,
                GrandTotal = totals.GrandTotal,
                IssuedAt = DateTimeOffset.UtcNow
            }
        };

        foreach (var line in calculated)
        {
            var product = resolved.First(item => item.Product.Id == line.ProductId).Product;
            if (!product.TrackStock)
                continue;
            await StockBook.ApplyAsync(_db, tenantId, userId, product.Id, register.WarehouseId, -line.Quantity, business.AllowNegativeStock,
                StockSourceType.Sale, saleId, "Sale " + number, cancellationToken);
        }

        _db.Sales.Add(sale);
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = tenantId,
            UserId = userId,
            Action = "SALE_FINALIZED",
            EntityType = "Sale",
            EntityId = saleId,
            Detail = number
        });

        return ReceiptFrom(sale, business, branch.Name, register.Code, replayed: false);
    }

    private async Task<Product> ResolveProductAsync(CheckoutLineRequest line, CancellationToken cancellationToken)
    {
        if (line.ProductId is Guid productId)
        {
            return await _db.Products.FirstOrDefaultAsync(product => product.Id == productId, cancellationToken)
                ?? throw new AppException("PRODUCT_NOT_FOUND", "A selected product was not found.", 404);
        }

        if (!string.IsNullOrWhiteSpace(line.Barcode))
        {
            var code = CatalogService.NormalizeBarcode(line.Barcode);
            var barcode = await _db.ProductBarcodes.FirstOrDefaultAsync(item => item.Value == code, cancellationToken)
                ?? throw new AppException("UNKNOWN_BARCODE", "No product is assigned to this barcode.", 404);
            return await _db.Products.FirstAsync(product => product.Id == barcode.ProductId, cancellationToken);
        }

        throw new AppException("INVALID_LINE", "Each line needs a product or a barcode.");
    }

    private static IReadOnlyList<(PaymentMethod Method, decimal Amount, decimal Tendered, string? Reference)> BuildPayments(
        IReadOnlyList<CheckoutPaymentRequest>? requested,
        decimal grandTotal,
        int scale)
    {
        if (grandTotal == 0)
            return [(PaymentMethod.Cash, 0, 0, null)];
        if (requested is null || requested.Count == 0)
            throw new AppException("PAYMENT_REQUIRED", "Add a payment.");

        var payments = new List<(PaymentMethod Method, decimal Amount, decimal Tendered, string? Reference)>();
        foreach (var payment in requested)
        {
            if (!Enum.TryParse<PaymentMethod>(payment.Method, true, out var method))
                throw new AppException("INVALID_PAYMENT", "Use Cash or BankTransfer.");
            var amount = MoneyMath.Round(payment.Amount, scale);
            var tendered = MoneyMath.Round(payment.Tendered ?? amount, scale);
            if (method == PaymentMethod.BankTransfer && (amount <= 0 || tendered != amount))
                throw new AppException("INVALID_PAYMENT", "A bank transfer must match the amount applied.");
            payments.Add((method, amount, tendered, string.IsNullOrWhiteSpace(payment.Reference) ? null : payment.Reference.Trim()));
        }

        var cashPayments = payments.Where(payment => payment.Method == PaymentMethod.Cash).ToArray();
        if (cashPayments.Length == 1)
        {
            var others = payments.Where(payment => payment.Method != PaymentMethod.Cash).Sum(payment => payment.Amount);
            var due = MoneyMath.Round(grandTotal - others, scale);
            if (due < 0)
                throw new AppException("PAYMENT_MISMATCH", "Payments are greater than the sale total.");
            if (cashPayments[0].Tendered < due)
                throw new AppException("TENDER_SHORT", "The cash received does not cover the amount due.");
            return payments.Select(payment => payment.Method == PaymentMethod.Cash
                ? (PaymentMethod.Cash, due, cashPayments[0].Tendered, payment.Reference)
                : payment).ToArray();
        }

        if (MoneyMath.Round(payments.Sum(payment => payment.Amount), scale) != grandTotal)
            throw new AppException("PAYMENT_MISMATCH", "Payments must equal the sale total.");
        if (payments.Any(payment => payment.Amount <= 0 || payment.Tendered < payment.Amount))
            throw new AppException("TENDER_SHORT", "The tendered amount does not cover the payment.");
        return payments;
    }

    private async Task<Sale?> FindSaleAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        await _db.Sales.Include(sale => sale.Lines).Include(sale => sale.Payments).Include(sale => sale.Invoice)
            .FirstOrDefaultAsync(sale => sale.IdempotencyKey == idempotencyKey, cancellationToken);

    private async Task<Sale?> FindSaleAsync(Guid id, CancellationToken cancellationToken) =>
        await _db.Sales.Include(sale => sale.Lines).Include(sale => sale.Payments).Include(sale => sale.Invoice)
            .FirstOrDefaultAsync(sale => sale.Id == id, cancellationToken);

    private async Task<CheckoutReceipt> MapReceiptAsync(Sale sale, bool replayed, CancellationToken cancellationToken)
    {
        var business = await _db.Businesses.AsNoTracking().FirstAsync(cancellationToken);
        var register = await _db.Registers.AsNoTracking().FirstAsync(item => item.Id == sale.RegisterId, cancellationToken);
        var branch = await _db.Branches.AsNoTracking().FirstAsync(item => item.Id == sale.BranchId, cancellationToken);
        return ReceiptFrom(sale, business, branch.Name, register.Code, replayed);
    }

    private static CheckoutReceipt ReceiptFrom(Sale sale, Business business, string branchName, string registerCode, bool replayed)
    {
        var tendered = sale.Payments.Sum(payment => payment.Tendered);
        var change = sale.Payments.Where(payment => payment.Method == PaymentMethod.Cash).Sum(payment => payment.Tendered - payment.Amount);
        return new CheckoutReceipt(
            sale.Id,
            sale.Invoice?.InvoiceNumber ?? sale.TransactionNumber,
            sale.CurrencyCode,
            business.TradingName,
            business.Phone,
            business.TaxId,
            branchName,
            registerCode,
            sale.CustomerName,
            sale.Subtotal,
            sale.DiscountTotal,
            sale.TaxTotal,
            sale.GrandTotal,
            tendered,
            change,
            replayed,
            sale.Invoice?.IssuedAt ?? sale.CreatedAt,
            sale.Lines.Select(line => new ReceiptLine(line.Sku, line.ProductName, line.Quantity, line.UnitPrice, line.LineDiscount + line.InvoiceDiscount, line.TaxAmount, line.LineTotal)).ToArray(),
            sale.Payments.Select(payment => new ReceiptPayment(payment.Method.ToString(), payment.Amount, payment.Tendered, payment.Reference)).ToArray(),
            sale.Lines.GroupBy(line => line.TaxRatePercent)
                .Select(group => new TaxSummary(group.Key, group.Sum(line => line.TaxableAmount), group.Sum(line => line.TaxAmount)))
                .ToArray());
    }

    private async Task<Dictionary<Guid, decimal>> ReturnedQuantitiesAsync(Guid saleId, CancellationToken cancellationToken) =>
        (await _db.SaleReturnLines.Where(line => line.SaleReturn.SaleId == saleId)
            .Select(line => new { line.SaleLineId, line.Quantity })
            .ToListAsync(cancellationToken))
            .GroupBy(line => line.SaleLineId)
            .ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity));

    private static decimal Proportional(decimal total, decimal quantity, decimal sold, int scale) =>
        sold == 0 ? 0 : MoneyMath.Round(total * quantity / sold, scale);

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current.GetType().GetProperty("SqlState")?.GetValue(current) as string == "23505")
                return true;
            if (current.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
