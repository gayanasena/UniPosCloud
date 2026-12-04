namespace UniversalPOS.Application.Common;

public sealed class AppException : Exception
{
    public AppException(string code, string message, int status = 400) : base(message)
    {
        Code = code;
        Status = status;
    }

    public string Code { get; }
    public int Status { get; }
}
