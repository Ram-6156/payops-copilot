using System.ComponentModel;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using PayOps.Api.Contracts;
using PayOps.Api.ErrorHandling;
using PayOps.Api.Startup;
using PayOps.Domain;
using PayOps.Infrastructure.Payments;

namespace PayOps.Api.Endpoints;

public static class RefundEndpoints
{
    public static IEndpointRouteBuilder MapRefundEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/refunds").WithTags("Refunds")
            .MapPost("/", Create).WithName("CreateRefund")
            .WithSummary("Refund a payment")
            .WithDescription("Refunds part or all of a `Succeeded` payment from the merchant's balance. If the balance is too low the refund " +
                             "is saved as `Failed` with `INSUFFICIENT_BALANCE` (still `200`), so it can be seen and retried. " +
                             "Needs an `Idempotency-Key` header. Errors: `404` unknown payment, `409` key reused, " +
                             "`422` payment not succeeded or refund larger than what is left to refund.");
        return app;
    }

    private static async Task<Results<Ok<Refund>, ProblemHttpResult>> Create(
        CreateRefundRequest request, [FromHeader(Name = "Idempotency-Key"), Description(OpenApiDocs.IdempotencyKey)] string? idempotencyKey, RefundService refunds) =>
        (await refunds.CreateAsync(request.TransactionId, request.Amount, idempotencyKey)).ToHttp(TypedResults.Ok);
}
