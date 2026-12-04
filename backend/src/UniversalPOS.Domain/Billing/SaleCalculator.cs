using UniversalPOS.Domain.Common;

namespace UniversalPOS.Domain.Billing;

public sealed record CalculatedLine(
    Guid ProductId,
    string Sku,
    string Name,
    decimal Quantity,
    decimal UnitPrice,
    decimal UnitCost,
    decimal LineDiscount,
    decimal InvoiceDiscount,
    decimal TaxRatePercent,
    bool TaxInclusive,
    decimal Gross,
    decimal Net,
    decimal TaxableAmount,
    decimal TaxAmount,
    decimal LineTotal);

public sealed record SaleTotals(decimal Subtotal, decimal DiscountTotal, decimal TaxTotal, decimal GrandTotal);

public static class SaleCalculator
{
    public static CalculatedLine CalculateLine(
        Guid productId,
        string sku,
        string name,
        decimal quantity,
        decimal unitPrice,
        decimal unitCost,
        decimal lineDiscount,
        decimal taxRatePercent,
        bool taxInclusive,
        int scale)
    {
        if (quantity <= 0)
            throw new DomainException("INVALID_QUANTITY", "Quantity must be greater than zero.");
        if (unitPrice < 0 || unitCost < 0)
            throw new DomainException("INVALID_PRICE", "Prices cannot be negative.");
        if (lineDiscount < 0 || taxRatePercent < 0)
            throw new DomainException("INVALID_AMOUNT", "Discount and tax rate cannot be negative.");

        var gross = MoneyMath.Round(quantity * unitPrice, scale);
        var discount = MoneyMath.Round(lineDiscount, scale);
        if (discount > gross)
            throw new DomainException("DISCOUNT_EXCEEDS_LINE", "Line discount cannot exceed the line total.");

        var net = gross - discount;
        var (taxable, tax, total) = ApplyTax(net, taxRatePercent, taxInclusive, scale);

        return new CalculatedLine(
            productId, sku, name, quantity, unitPrice, unitCost,
            discount, 0m, taxRatePercent, taxInclusive,
            gross, net, taxable, tax, total);
    }

    public static IReadOnlyList<CalculatedLine> ApplyInvoiceDiscount(
        IReadOnlyList<CalculatedLine> lines,
        decimal invoiceDiscount,
        int scale)
    {
        if (lines.Count == 0)
            throw new DomainException("EMPTY_SALE", "A sale must contain at least one item.");

        var discount = MoneyMath.Round(invoiceDiscount, scale);
        if (discount < 0)
            throw new DomainException("INVALID_DISCOUNT", "Discount cannot be negative.");
        if (discount == 0)
            return lines;

        var baseSum = lines.Sum(line => line.Net);
        if (discount > baseSum)
            throw new DomainException("DISCOUNT_EXCEEDS_SALE", "Invoice discount cannot exceed the sale net total.");

        var lastIndex = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Net > 0)
                lastIndex = i;
        }

        var allocated = 0m;
        var shares = new decimal[lines.Count];
        for (var i = 0; i < lines.Count; i++)
        {
            if (i == lastIndex || lines[i].Net == 0)
                continue;

            var share = MoneyMath.Round(discount * lines[i].Net / baseSum, scale);
            if (share > lines[i].Net)
                share = lines[i].Net;
            if (allocated + share > discount)
                share = discount - allocated;

            shares[i] = share;
            allocated += share;
        }

        shares[lastIndex] = discount - allocated;
        if (shares[lastIndex] > lines[lastIndex].Net)
            throw new DomainException("DISCOUNT_EXCEEDS_LINE", "Invoice discount could not be allocated across the lines.");

        var result = new List<CalculatedLine>(lines.Count);
        for (var i = 0; i < lines.Count; i++)
        {
            var reducedNet = lines[i].Net - shares[i];
            var (taxable, tax, total) = ApplyTax(reducedNet, lines[i].TaxRatePercent, lines[i].TaxInclusive, scale);
            result.Add(lines[i] with
            {
                InvoiceDiscount = shares[i],
                Net = reducedNet,
                TaxableAmount = taxable,
                TaxAmount = tax,
                LineTotal = total
            });
        }

        return result;
    }

    public static SaleTotals Sum(IReadOnlyList<CalculatedLine> lines, int scale) =>
        new(
            MoneyMath.Round(lines.Sum(line => line.Gross), scale),
            MoneyMath.Round(lines.Sum(line => line.LineDiscount + line.InvoiceDiscount), scale),
            MoneyMath.Round(lines.Sum(line => line.TaxAmount), scale),
            MoneyMath.Round(lines.Sum(line => line.LineTotal), scale));

    public static (decimal Taxable, decimal Tax, decimal Total) ApplyTax(
        decimal net,
        decimal ratePercent,
        bool taxInclusive,
        int scale)
    {
        if (ratePercent == 0)
            return (net, 0m, net);

        if (taxInclusive)
        {
            var tax = MoneyMath.Round(net * ratePercent / (100m + ratePercent), scale);
            return (net - tax, tax, net);
        }

        var exclusiveTax = MoneyMath.Round(net * ratePercent / 100m, scale);
        return (net, exclusiveTax, net + exclusiveTax);
    }
}
