using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace PayOps.Api.ErrorHandling;

/// <summary>
/// Expected failures are returned by the services as <see cref="PayOps.Infrastructure.ServiceError"/>, not thrown.
/// The one exception still handled here is the framework's own: malformed JSON or an unknown enum value, which
/// Development throws instead of answering 400. Anything else is a bug: it stays a 500 and is logged.
/// </summary>
public sealed class BadRequestExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not BadHttpRequestException bad) return false;

        context.Response.StatusCode = bad.StatusCode;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = bad.StatusCode, Detail = bad.Message }
        });
    }
}
