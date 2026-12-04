namespace UniversalPOS.Application.Contracts;

public sealed record UpsertProductRequest(
    string Name,
    string? Sku,
    string? Description,
    string? CategoryName,
    decimal SellingPrice,
    decimal CostPrice,
    decimal TaxRatePercent,
    bool TaxInclusive,
    bool TrackStock,
    decimal? OpeningQuantity,
    string? Barcode);

public sealed record ProductSummary(
    Guid Id,
    string Sku,
    string Name,
    string? Description,
    string? CategoryName,
    decimal SellingPrice,
    decimal CostPrice,
    decimal TaxRatePercent,
    bool TaxInclusive,
    bool TrackStock,
    string Status,
    decimal OnHand,
    IReadOnlyList<string> Barcodes);

public sealed record StockAdjustmentRequest(Guid ProductId, decimal QuantityDelta, string Reason);

public sealed record StockRow(Guid ProductId, string Sku, string Name, decimal Quantity, bool TrackStock);

public sealed record CheckoutLineRequest(Guid? ProductId, string? Barcode, decimal Quantity, decimal LineDiscount);

public sealed record CheckoutPaymentRequest(string Method, decimal Amount, decimal? Tendered, string? Reference);

public sealed record CheckoutRequest(
    string IdempotencyKey,
    string? CustomerName,
    decimal InvoiceDiscount,
    IReadOnlyList<CheckoutLineRequest> Lines,
    IReadOnlyList<CheckoutPaymentRequest> Payments);

public sealed record ReceiptLine(
    string Sku,
    string Name,
    decimal Quantity,
    decimal UnitPrice,
    decimal Discount,
    decimal TaxAmount,
    decimal LineTotal);

public sealed record ReceiptPayment(string Method, decimal Amount, decimal Tendered, string? Reference);

public sealed record TaxSummary(decimal RatePercent, decimal TaxableAmount, decimal TaxAmount);

public sealed record CheckoutReceipt(
    Guid SaleId,
    string InvoiceNumber,
    string CurrencyCode,
    string BusinessName,
    string? BusinessPhone,
    string? TaxId,
    string BranchName,
    string RegisterCode,
    string? CustomerName,
    decimal Subtotal,
    decimal DiscountTotal,
    decimal TaxTotal,
    decimal GrandTotal,
    decimal Tendered,
    decimal ChangeDue,
    bool Replayed,
    DateTimeOffset IssuedAt,
    IReadOnlyList<ReceiptLine> Lines,
    IReadOnlyList<ReceiptPayment> Payments,
    IReadOnlyList<TaxSummary> Taxes);

public sealed record SaleSummary(
    Guid Id,
    string InvoiceNumber,
    DateTimeOffset IssuedAt,
    string? CustomerName,
    decimal GrandTotal,
    decimal TaxTotal,
    string CurrencyCode,
    decimal RefundedAmount);

public sealed record SaleDetail(
    CheckoutReceipt Receipt,
    IReadOnlyList<ReturnableLine> ReturnableLines);

public sealed record ReturnableLine(
    Guid SaleLineId,
    string Name,
    decimal SoldQuantity,
    decimal ReturnedQuantity,
    decimal RemainingQuantity,
    decimal LineTotal);

public sealed record ReturnLineRequest(Guid SaleLineId, decimal Quantity, string Disposition);

public sealed record CreateReturnRequest(string IdempotencyKey, string Reason, string RefundMethod, IReadOnlyList<ReturnLineRequest> Lines);

public sealed record ReturnReceipt(
    Guid ReturnId,
    string ReturnNumber,
    Guid SaleId,
    string InvoiceNumber,
    decimal RefundAmount,
    string RefundMethod,
    DateTimeOffset CreatedAt);

public sealed record SalesReport(
    DateOnly From,
    DateOnly To,
    string CurrencyCode,
    int SaleCount,
    decimal GrossSales,
    decimal Discounts,
    decimal Tax,
    decimal NetSales,
    decimal Refunds,
    IReadOnlyList<PaymentTotal> Payments,
    IReadOnlyList<ProductSalesRow> Products);

public sealed record PaymentTotal(string Method, decimal Amount);

public sealed record ProductSalesRow(string Sku, string Name, decimal Quantity, decimal Total);

public sealed record DashboardToday(
    string CurrencyCode,
    decimal SalesTotal,
    int SaleCount,
    decimal RefundTotal,
    int ProductCount,
    int LowStockCount);
