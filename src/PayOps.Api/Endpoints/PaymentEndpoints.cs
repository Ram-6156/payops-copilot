using System.ComponentModel;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayOps.Api.Contracts;
using PayOps.Api.ErrorHandling;
using PayOps.Api.Startup;
using PayOps.Domain;
using PayOps.Infrastructure;
using PayOps.Infrastructure.Payments;

namespace PayOps.Api.Endpoints;

public static class PaymentEndpoints
{
    public static IEndpointRouteBuilder MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/payments").WithTags("Payments");
        group.MapPost("/", Create).WithName("CreatePayment")
            .WithSummary("Create a payment")
            .WithDescription("Starts a payment and returns it as `Pending` with `202 Accepted`. The mock gateway sends a signed webhook " +
                             "2 to 15 seconds later that moves it to `Succeeded` or `Failed`; poll *Get a payment* to see the change. " +
                             "Needs an `Idempotency-Key` header. Errors: `400` invalid amount or missing key, `404` unknown merchant, " +
                             "`409` key reused with a different body.");
        group.MapGet("/{id:guid}", GetById).WithName("GetPayment")
            .WithSummary("Get a payment")
            .WithDescription("Returns one payment by id, including its current status and error code if it failed. `404` if no payment has that id.");
        group.MapGet("/", List).WithName("ListPayments")
            .WithSummary("Search payments")
            .WithDescription("""
                Lists payments, newest first. Every filter is optional and they can be combined,
                for example all failed Razorpay payments for one merchant in a time range.

                - `Status`: `Pending`, `Succeeded` or `Failed`
                - `Provider`: `Razorpay`, `Stripe` or `Cashfree`
                - `MerchantId`: one merchant's payments
                - `From` / `To`: created at or after / before this time (ISO 8601, for example `2026-12-15T00:00:00Z`)
                - `Take`: how many to return, 1 to 500 (default 50)
                """);
        return app;
    }

    private static async Task<Results<Accepted<Transaction>, ProblemHttpResult>> Create(
        CreatePaymentRequest request, [FromHeader(Name = "Idempotency-Key"), Description(OpenApiDocs.IdempotencyKey)] string? idempotencyKey, PaymentService payments) =>
        (await payments.CreateAsync(request.MerchantId, request.Amount, request.Provider, idempotencyKey))
            .ToHttp(txn => TypedResults.Accepted($"/api/payments/{txn.Id}", txn));

    private static async Task<Results<Ok<Transaction>, NotFound>> GetById([Description("The payment id returned when it was created.")] Guid id, PayOpsDbContext db) =>
        await db.Transactions.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id) is { } txn
            ? TypedResults.Ok(txn)
            : TypedResults.NotFound();

    private static async Task<Ok<List<Transaction>>> List([AsParameters] PaymentQuery query, PayOpsDbContext db)
    {
        var q = db.Transactions.AsNoTracking();
        if (query.Status is { } status) q = q.Where(t => t.Status == status);
        if (query.Provider is { } provider) q = q.Where(t => t.Provider == provider);
        if (query.MerchantId is { } merchantId) q = q.Where(t => t.MerchantId == merchantId);
        if (query.From is { } from) q = q.Where(t => t.CreatedAt >= from.ToUniversalTime());
        if (query.To is { } to) q = q.Where(t => t.CreatedAt < to.ToUniversalTime());

        return TypedResults.Ok(await q.OrderByDescending(t => t.CreatedAt).Take(Math.Clamp(query.Take, 1, 500)).ToListAsync());
    }
}
