namespace UniversalPOS.Application.Localization;

public static class TimeZones
{
    public static TimeZoneInfo Resolve(string id)
    {
        if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
            return zone;

        if (TimeZoneInfo.TryConvertIanaIdToWindowsId(id, out var windowsId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(windowsId, out zone))
            return zone;

        throw new Common.AppException("INVALID_TIME_ZONE", $"Time zone '{id}' is not recognized.");
    }
}
