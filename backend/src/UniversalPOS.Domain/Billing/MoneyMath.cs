namespace UniversalPOS.Domain.Billing;

public static class Currencies
{
    private static readonly Dictionary<string, int> Scales = new(StringComparer.OrdinalIgnoreCase)
    {
        ["LKR"] = 2,
        ["USD"] = 2,
        ["EUR"] = 2,
        ["GBP"] = 2,
        ["INR"] = 2,
        ["AUD"] = 2,
        ["CAD"] = 2,
        ["JPY"] = 0,
        ["KRW"] = 0,
        ["KWD"] = 3,
        ["BHD"] = 3,
        ["OMR"] = 3
    };

    public static int Scale(string code) =>
        Scales.TryGetValue(code, out var scale) ? scale : 2;
}

public static class MoneyMath
{
    public static decimal Round(decimal value, int scale) =>
        Math.Round(value, scale, MidpointRounding.AwayFromZero);
}
