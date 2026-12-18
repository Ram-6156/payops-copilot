namespace PayOps.Infrastructure;

/// <summary>A request the caller got wrong; the API maps StatusCode to the HTTP response.</summary>
public class AppException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
