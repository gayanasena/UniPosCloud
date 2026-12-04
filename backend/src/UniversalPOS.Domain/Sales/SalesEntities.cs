using UniversalPOS.Domain.Common;

namespace UniversalPOS.Domain.Sales;

public enum SaleStatus
{
    Finalized
}

public enum PaymentMethod
{
    Cash,
    BankTransfer
}

public enum PaymentStatus
{
    Captured,
    Refunded
}

public enum StockDisposition
{
    Sellable,
    Damaged
}

public sealed class Sale : AuditableEntity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid RegisterId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid CashSessionId { get; set; }
    public Guid CashierUserId { get; set; }
    public string TransactionNumber { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = "LKR";
    public string? CustomerName { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public SaleStatus Status { get; set; } = SaleStatus.Finalized;
    public List<SaleLine> Lines { get; set; } = [];
    public List<Payment> Payments { get; set; } = [];
    public Invoice? Invoice { get; set; }
}

public sealed class SaleLine : Entity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid SaleId { get; set; }
    public Guid ProductId { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal UnitCost { get; set; }
    public decimal Gross { get; set; }
    public decimal LineDiscount { get; set; }
    public decimal InvoiceDiscount { get; set; }
    public decimal TaxRatePercent { get; set; }
    public bool TaxInclusive { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    public Sale Sale { get; set; } = null!;
}

public sealed class Payment : Entity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid SaleId { get; set; }
    public PaymentMethod Method { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Captured;
    public decimal Amount { get; set; }
    public decimal Tendered { get; set; }
    public string? Reference { get; set; }
    public Sale Sale { get; set; } = null!;
}

public sealed class Invoice : Entity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid SaleId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string CountryCode { get; set; } = "LK";
    public string CurrencyCode { get; set; } = "LKR";
    public string JurisdictionRuleVersion { get; set; } = "unspecified-v1";
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public DateTimeOffset IssuedAt { get; set; }
    public Sale Sale { get; set; } = null!;
}

public sealed class DocumentSequence : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public int Year { get; set; }
    public int NextNumber { get; set; } = 1;
    public long Version { get; set; }
}

public sealed class SaleReturn : AuditableEntity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid SaleId { get; set; }
    public Guid CashSessionId { get; set; }
    public Guid UserId { get; set; }
    public string ReturnNumber { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public PaymentMethod RefundMethod { get; set; } = PaymentMethod.Cash;
    public decimal RefundAmount { get; set; }
    public List<SaleReturnLine> Lines { get; set; } = [];
}

public sealed class SaleReturnLine : Entity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid SaleReturnId { get; set; }
    public Guid SaleLineId { get; set; }
    public decimal Quantity { get; set; }
    public decimal Amount { get; set; }
    public StockDisposition Disposition { get; set; }
    public SaleReturn SaleReturn { get; set; } = null!;
}
