using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using PayOps.Api.Contracts;
using PayOps.Domain;
using PayOps.Infrastructure.Payments;

namespace PayOps.Api.Endpoints;

public static class RefundEndpoints
{
    public static IEndpointRouteBuilder MapRefundEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/refunds").WithTags("Refunds")
            .MapPost("/", Create).WithName("CreateRefund");
        return app;
    }

    private static async Task<Ok<Refund>> Create(
        CreateRefundRequest request, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, RefundService refunds) =>
        TypedResults.Ok(await refunds.CreateAsync(request.TransactionId, request.Amount, idempotencyKey!));
}
