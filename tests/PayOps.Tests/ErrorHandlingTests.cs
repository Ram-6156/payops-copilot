using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using PayOps.Api.ErrorHandling;
using PayOps.Infrastructure;

namespace PayOps.Tests;

public class ErrorHandlingTests
{
    [Fact]
    public void Service_errors_become_problem_details_and_values_pass_through()
    {
        Result<string> failed = new ServiceError(409, "Idempotency-Key was already used with a different request.");
        var problem = Assert.IsType<ProblemHttpResult>(failed.ToHttp(TypedResults.Ok).Result);
        Assert.Equal(409, problem.StatusCode);
        Assert.Equal("Idempotency-Key was already used with a different request.", problem.ProblemDetails.Detail);

        Result<string> ok = "payment";
        Assert.Equal("payment", Assert.IsType<Ok<string>>(ok.ToHttp(TypedResults.Ok).Result).Value);
    }

    [Fact]
    public async Task Framework_bad_requests_get_400_and_other_exceptions_stay_500()
    {
        var handler = new BadRequestExceptionHandler(new AcceptingProblemDetails());

        var context = new DefaultHttpContext();
        Assert.True(await handler.TryHandleAsync(context, new BadHttpRequestException("unknown enum value", 400), default));
        Assert.Equal(400, context.Response.StatusCode);

        Assert.False(await handler.TryHandleAsync(new DefaultHttpContext(), new InvalidOperationException("bug"), default));
    }

    private sealed class AcceptingProblemDetails : IProblemDetailsService
    {
        public ValueTask WriteAsync(ProblemDetailsContext context) => ValueTask.CompletedTask;
        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context) => ValueTask.FromResult(true);
    }
}
