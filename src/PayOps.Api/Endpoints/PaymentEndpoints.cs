using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayOps.Api.Contracts;
using PayOps.Domain;
using PayOps.Infrastructure;
using PayOps.Infrastructure.Payments;

namespace PayOps.Api.Endpoints;

public static class PaymentEndpoints
{
    public static IEndpointRouteBuilder MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/payments").WithTags("Payments");
        group.MapPost("/", Create).WithName("CreatePayment");
        group.MapGet("/{id:guid}", GetById).WithName("GetPayment");
        group.MapGet("/", List).WithName("ListPayments");
        return app;
    }

    private static async Task<Accepted<Transaction>> Create(
        CreatePaymentRequest request, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, PaymentService payments)
    {
        var txn = await payments.CreateAsync(request.MerchantId, request.Amount, request.Provider, idempotencyKey!);
        return TypedResults.Accepted($"/api/payments/{txn.Id}", txn);
    }

    private static async Task<Results<Ok<Transaction>, NotFound>> GetById(Guid id, PayOpsDbContext db) =>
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
