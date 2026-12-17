using System.Text.Json.Serialization;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure;
using PayOps.Infrastructure.Gateway;
using PayOps.Infrastructure.Payments;
using PayOps.Infrastructure.Seeding;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("PayOps")
                       ?? throw new InvalidOperationException("ConnectionStrings:PayOps is missing.");
var gatewayOptions = builder.Configuration.GetSection("Gateway").Get<GatewayOptions>() ?? new GatewayOptions();
if (string.IsNullOrWhiteSpace(gatewayOptions.CallbackSecret))
    throw new InvalidOperationException("Gateway:CallbackSecret is missing: webhooks cannot be verified without it.");

builder.Services.AddDbContext<PayOpsDbContext>(o => o.UseNpgsql(connectionString));
builder.Services.AddSingleton(gatewayOptions);
builder.Services.AddSingleton(new MockGateway(Random.Shared));
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<PayoutService>();
builder.Services.AddScoped<RefundService>();
builder.Services.AddScoped<CallbackProcessor>();
builder.Services.AddScoped<CallbackSimulator>();
builder.Services.AddHangfire(c => c.UsePostgreSqlStorage(o => o.UseNpgsqlConnection(connectionString)));
builder.Services.AddHangfireServer();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PayOpsDbContext>();
    await db.Database.MigrateAsync();
    if (args.Contains("seed"))
    {
        var summary = await DataSeeder.SeedAsync(db);
        app.Logger.LogInformation("Seed: {Summary}", summary?.ToString() ?? "skipped, database already has data");
        return;
    }
}

app.UseExceptionHandler();
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (AppException ex) { await Results.Problem(ex.Message, statusCode: ex.StatusCode).ExecuteAsync(ctx); }
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseHangfireDashboard("/hangfire"); // local requests only by default
}

app.Services.GetRequiredService<IRecurringJobManager>()
    .AddOrUpdate<PayoutService>("payout-retry", s => s.RetryFailedAsync(), "*/5 * * * *");

var api = app.MapGroup("/api");

api.MapGet("/merchants", (PayOpsDbContext db) => db.Merchants.AsNoTracking().OrderBy(m => m.Id).ToListAsync());

api.MapPost("/payments", async (CreatePayment req, [FromHeader(Name = "Idempotency-Key")] string? key, PaymentService svc) =>
    Results.Accepted(null, await svc.CreateAsync(req.MerchantId, req.Amount, req.Provider, key!)));

api.MapGet("/payments/{id:guid}", async (Guid id, PayOpsDbContext db) =>
    await db.Transactions.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id) is { } t ? Results.Ok(t) : Results.NotFound());

api.MapGet("/payments", (PayOpsDbContext db, TransactionStatus? status, Provider? provider, int? merchantId,
    DateTime? from, DateTime? to, int take = 50) =>
{
    var q = db.Transactions.AsNoTracking();
    if (status is not null) q = q.Where(t => t.Status == status);
    if (provider is not null) q = q.Where(t => t.Provider == provider);
    if (merchantId is not null) q = q.Where(t => t.MerchantId == merchantId);
    if (from is not null) q = q.Where(t => t.CreatedAt >= from.Value.ToUniversalTime());
    if (to is not null) q = q.Where(t => t.CreatedAt < to.Value.ToUniversalTime());
    return q.OrderByDescending(t => t.CreatedAt).Take(Math.Clamp(take, 1, 500)).ToListAsync();
});

api.MapPost("/payouts", async (CreatePayout req, [FromHeader(Name = "Idempotency-Key")] string? key, PayoutService svc) =>
    Results.Accepted(null, await svc.CreateAsync(req.MerchantId, req.Amount, key!)));

api.MapGet("/payouts/{id:guid}", async (Guid id, PayOpsDbContext db) =>
    await db.Payouts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id) is { } p ? Results.Ok(p) : Results.NotFound());

api.MapPost("/refunds", async (CreateRefund req, [FromHeader(Name = "Idempotency-Key")] string? key, RefundService svc) =>
    Results.Ok(await svc.CreateAsync(req.TransactionId, req.Amount, key!)));

// What a real gateway calls. The body is read raw because the signature covers the exact bytes.
api.MapPost("/callbacks/{provider}", async (Provider provider, HttpRequest request, CallbackProcessor processor) =>
{
    if (request.ContentLength is null or > 16_384) return Results.StatusCode(413);
    using var reader = new StreamReader(request.Body);
    var payload = await reader.ReadToEndAsync();
    return await processor.HandleAsync(provider, payload, request.Headers["X-Signature"]) switch
    {
        CallbackResult.InvalidSignature => Results.Unauthorized(),
        CallbackResult.BadPayload => Results.BadRequest(),
        CallbackResult.UnknownReference => Results.NotFound(),
        var r => Results.Ok(new { result = r.ToString() })
    };
});

app.Run();

record CreatePayment(int MerchantId, decimal Amount, Provider Provider);
record CreatePayout(int MerchantId, decimal Amount);
record CreateRefund(Guid TransactionId, decimal Amount);
