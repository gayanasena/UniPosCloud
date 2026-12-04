using UniversalPOS.Domain.Barcode;
using UniversalPOS.Domain.Billing;

namespace UniversalPOS.Domain.Tests;

public class SaleCalculatorTests
{
    [Fact]
    public void Exclusive_tax_is_added_to_the_net_amount()
    {
        var line = SaleCalculator.CalculateLine(Guid.NewGuid(), "SKU", "Rice", 1, 100, 80, 0, 18, false, 2);
        Assert.Equal(100m, line.Net);
        Assert.Equal(18m, line.TaxAmount);
        Assert.Equal(118m, line.LineTotal);
    }

    [Fact]
    public void Inclusive_tax_is_extracted_from_the_shelf_price()
    {
        var line = SaleCalculator.CalculateLine(Guid.NewGuid(), "SKU", "Milk", 1, 1000, 700, 0, 18, true, 2);
        Assert.Equal(152.54m, line.TaxAmount);
        Assert.Equal(847.46m, line.TaxableAmount);
        Assert.Equal(1000m, line.LineTotal);
    }

    [Fact]
    public void Invoice_discount_reduces_the_taxable_amount_and_lands_on_the_last_line()
    {
        var first = SaleCalculator.CalculateLine(Guid.NewGuid(), "A", "A", 1, 100, 0, 0, 10, false, 2);
        var second = SaleCalculator.CalculateLine(Guid.NewGuid(), "B", "B", 1, 100, 0, 0, 10, false, 2);
        var third = SaleCalculator.CalculateLine(Guid.NewGuid(), "C", "C", 1, 100, 0, 0, 10, false, 2);
        var lines = SaleCalculator.ApplyInvoiceDiscount([first, second, third], 0.01m, 2);

        Assert.Equal(0m, lines[0].InvoiceDiscount);
        Assert.Equal(0m, lines[1].InvoiceDiscount);
        Assert.Equal(0.01m, lines[2].InvoiceDiscount);
        Assert.Equal(109.99m, lines[2].LineTotal);
        Assert.Equal(0.01m, lines.Sum(line => line.InvoiceDiscount));
    }

    [Fact]
    public void Discount_above_the_line_is_rejected()
    {
        var error = Assert.Throws<Domain.Common.DomainException>(() =>
            SaleCalculator.CalculateLine(Guid.NewGuid(), "SKU", "Item", 1, 10, 0, 11, 0, false, 2));
        Assert.Equal("DISCOUNT_EXCEEDS_LINE", error.Code);
    }

    [Fact]
    public void Zero_rate_tax_keeps_the_net_amount()
    {
        var line = SaleCalculator.CalculateLine(Guid.NewGuid(), "SKU", "Service", 2, 50, 0, 0, 0, false, 0);
        Assert.Equal(100m, line.LineTotal);
        Assert.Equal(0m, line.TaxAmount);
    }
}

public class GtinTests
{
    [Fact]
    public void Internal_ean13_has_a_valid_check_digit()
    {
        var code = Gtin.NewInternalEan13();
        Assert.Equal(13, code.Length);
        Assert.StartsWith("200", code);
        Assert.True(Gtin.HasValidCheckDigit(code));
    }

    [Fact]
    public void A_changed_check_digit_is_rejected()
    {
        var code = Gtin.NewInternalEan13();
        var broken = code[..12] + (code[12] == '0' ? '1' : '0');
        Assert.False(Gtin.HasValidCheckDigit(broken));
    }
}
