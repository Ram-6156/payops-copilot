namespace PayOps.Infrastructure;

/// <summary>An expected failure, such as "not found" or "key already used". The API sends it as ProblemDetails.</summary>
public sealed record ServiceError(int StatusCode, string Message);

/// <summary>
/// What a service returns instead of throwing for expected failures: either a value or an error.
/// Both convert implicitly, so a service writes <c>return payment;</c> or <c>return new ServiceError(404, "...");</c>.
/// </summary>
public sealed record Result<T>(T? Value, ServiceError? Error)
{
    public static implicit operator Result<T>(T value) => new(value, null);
    public static implicit operator Result<T>(ServiceError error) => new(default, error);
}
