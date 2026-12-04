using System.Security.Cryptography;

namespace UniversalPOS.Domain.Barcode;

public static class Gtin
{
    public static bool IsStandardLength(string value) =>
        value.Length is 8 or 12 or 13 && value.All(char.IsDigit);

    public static bool HasValidCheckDigit(string value)
    {
        if (!IsStandardLength(value))
            return false;

        var sum = 0;
        var positionFromRight = 0;
        for (var i = value.Length - 2; i >= 0; i--)
        {
            var digit = value[i] - '0';
            sum += positionFromRight % 2 == 0 ? digit * 3 : digit;
            positionFromRight++;
        }

        var check = (10 - (sum % 10)) % 10;
        return check == value[^1] - '0';
    }

    public static string NewInternalEan13()
    {
        Span<byte> bytes = stackalloc byte[8];
        RandomNumberGenerator.Fill(bytes);
        var raw = BitConverter.ToUInt64(bytes) % 1_000_000_000UL;
        var number = (long)raw;
        var body = "200" + number.ToString("000000000");
        return body + CheckDigit(body);
    }

    public static char CheckDigit(string bodyWithoutCheck)
    {
        var sum = 0;
        var positionFromRight = 0;
        for (var i = bodyWithoutCheck.Length - 1; i >= 0; i--)
        {
            var digit = bodyWithoutCheck[i] - '0';
            sum += positionFromRight % 2 == 0 ? digit * 3 : digit;
            positionFromRight++;
        }

        return (char)('0' + ((10 - (sum % 10)) % 10));
    }
}
