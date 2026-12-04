namespace UniversalPOS.Api.Http;

public static class ApiResponse
{
    public static object Success(object? data, HttpContext http) => new
    {
        success = true,
        data,
        error = (object?)null,
        metadata = Meta(http)
    };

    public static object Failure(string code, string message, HttpContext http) => new
    {
        success = false,
        data = (object?)null,
        error = new { code, message },
        metadata = Meta(http)
    };

    private static object Meta(HttpContext http) => new
    {
        correlationId = http.Items["correlationId"]?.ToString(),
        timestamp = DateTimeOffset.UtcNow
    };
}
