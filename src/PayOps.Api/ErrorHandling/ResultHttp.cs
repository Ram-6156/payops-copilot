using Microsoft.AspNetCore.Http.HttpResults;
using PayOps.Infrastructure;

namespace PayOps.Api.ErrorHandling;

public static class ResultHttp
{
    /// <summary>A value goes through <paramref name="ok"/>; a <see cref="ServiceError"/> becomes ProblemDetails with its status code.</summary>
    public static Results<TOk, ProblemHttpResult> ToHttp<T, TOk>(this Result<T> result, Func<T, TOk> ok) where TOk : IResult
    {
        if (result.Error is { } error) return TypedResults.Problem(detail: error.Message, statusCode: error.StatusCode);
        return ok(result.Value!);
    }
}
