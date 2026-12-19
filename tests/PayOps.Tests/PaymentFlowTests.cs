using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PayOps.Domain;
using PayOps.Infrastructure;
using PayOps.Infrastructure.Gateway;
using PayOps.Infrastructure.Payments;
using PayOps.Infrastructure.Seeding;

namespace PayOps.Tests;

public sealed class PaymentFlowTests : IDisposable
{
    private const string Secret = "test-secret";
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private readonly PayOpsDbContext _db;
    private readonly FakeJobs _jobs = new();
    private readonly GatewayOptions _options = new() { CallbackSecret = Secret };

    public PaymentFlowTests()
    {
        _conn.Open();
        _db = new PayOpsDbContext(new DbContextOptionsBuilder<PayOpsDbContext>().UseSqlite(_conn).Options);
        _db.Database.EnsureCreated();
        _db.Merchants.AddRange(
            new Merchant { Name = "Good", BeneficiaryAccount = "1", BeneficiaryIfsc = "PAYB0000001", Balance = 10_000 },
            new Merchant { Name = "BadIfsc", BeneficiaryAccount = "2", BeneficiaryIfsc = "PAYB123", Balance = 10_000 });
        _db.SaveChanges();
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private PaymentService Payments() => new(_db, new MockGateway(new Random(1)), _jobs);

    [Fact]
    public async Task Same_idempotency_key_returns_same_payment_and_different_body_conflicts()
    {
        var first = (await Payments().CreateAsync(1, 500, Provider.Razorpay, "key-1")).Value!;
        var again = (await Payments().CreateAsync(1, 500, Provider.Razorpay, "key-1")).Value!;

        Assert.Equal(first.Id, again.Id);
        Assert.Equal(1, await _db.Transactions.CountAsync());
        Assert.Single(_jobs.Created); // the callback is scheduled once, not per retry
        var conflict = await Payments().CreateAsync(1, 999, Provider.Razorpay, "key-1");
        Assert.Equal(409, conflict.Error?.StatusCode);
    }

    [Theory]
    [InlineData(0, "k", 400)]          // amount out of range
    [InlineData(10.555, "k", 400)]     // more than 2 decimals
    [InlineData(10, null, 400)]        // missing Idempotency-Key
    public async Task Invalid_input_is_returned_as_an_error_not_thrown(decimal amount, string? key, int status)
    {
        var result = await Payments().CreateAsync(1, amount, Provider.Razorpay, key);
        Assert.Null(result.Value);
        Assert.Equal(status, result.Error?.StatusCode);
        Assert.Equal(404, (await Payments().CreateAsync(999, 10, Provider.Razorpay, "k")).Error?.StatusCode);
    }

    [Fact]
    public async Task Callback_needs_valid_signature_and_is_applied_once()
    {
        var txn = (await Payments().CreateAsync(1, 500, Provider.Stripe, "key-2")).Value!;
        var payload = new CallbackPayload(CallbackPayload.Captured, txn.GatewayReference, null).ToJson();
        var processor = new CallbackProcessor(_db, _options);

        Assert.Equal(CallbackResult.InvalidSignature, await processor.HandleAsync(Provider.Stripe, payload, "forged"));
        Assert.Equal(TransactionStatus.Pending, (await Reload(txn.Id)).Status);

        var signature = CallbackSigner.Sign(Secret, payload);
        Assert.Equal(CallbackResult.Processed, await processor.HandleAsync(Provider.Stripe, payload, signature));
        Assert.Equal(CallbackResult.Duplicate, await processor.HandleAsync(Provider.Stripe, payload, signature));

        Assert.Equal(TransactionStatus.Succeeded, (await Reload(txn.Id)).Status);
        Assert.Equal(3, await _db.CallbackLogs.CountAsync());
        Assert.Equal(1, await _db.CallbackLogs.CountAsync(c => c.IsDuplicate));
    }

    [Fact]
    public async Task Payout_to_invalid_ifsc_fails_and_returns_the_money()
    {
        var svc = new PayoutService(_db, new MockGateway(new Random(1)), _jobs);
        var payout = (await svc.CreateAsync(2, 2_500, "payout-1")).Value!;

        await svc.ProcessAsync(payout.Id);
        await svc.ProcessAsync(payout.Id); // a second Hangfire run must be a no-op

        var after = await _db.Payouts.AsNoTracking().SingleAsync(p => p.Id == payout.Id);
        Assert.Equal(PayoutStatus.Failed, after.Status);
        Assert.Equal(ErrorCodes.InvalidAccount, after.ErrorCode);
        Assert.Equal(1, after.Attempts);
        Assert.Equal(10_000, (await _db.Merchants.AsNoTracking().SingleAsync(m => m.Id == 2)).Balance);
    }

    [Fact]
    public async Task Refund_cannot_exceed_payment_and_fails_on_low_balance()
    {
        var txn = (await Payments().CreateAsync(1, 15_000, Provider.Razorpay, "key-3")).Value!;
        await _db.Transactions.Where(t => t.Id == txn.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TransactionStatus.Succeeded));
        var svc = new RefundService(_db);

        Assert.Equal(422, (await svc.CreateAsync(txn.Id, 15_001, "r-1")).Error?.StatusCode);

        var refund = (await svc.CreateAsync(txn.Id, 12_000, "r-2")).Value!; // balance is only 10,000
        Assert.Equal(RefundStatus.Failed, refund.Status);
        Assert.Equal(ErrorCodes.InsufficientBalance, refund.ErrorCode);
        Assert.Equal(RefundStatus.Processed, (await svc.CreateAsync(txn.Id, 4_000, "r-3")).Value!.Status);
        Assert.Equal(6_000, (await _db.Merchants.AsNoTracking().SingleAsync(m => m.Id == 1)).Balance);
    }

    [Fact]
    public async Task Seeder_plants_the_documented_incidents()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        await using var db = new PayOpsDbContext(new DbContextOptionsBuilder<PayOpsDbContext>().UseSqlite(conn).Options);
        await db.Database.EnsureCreatedAsync();
        var today = new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc);

        var summary = await DataSeeder.SeedAsync(db, transactionCount: 5_000, today: today);

        Assert.NotNull(summary);
        Assert.Null(await DataSeeder.SeedAsync(db, today: today)); // never seeds twice

        var (sFrom, sTo) = DataSeeder.RazorpayTimeoutSpike(today);
        var spike = await db.Transactions.Where(t => t.Provider == Provider.Razorpay && t.CreatedAt >= sFrom && t.CreatedAt < sTo).ToListAsync();
        Assert.True(spike.Count(t => t.ErrorCode == ErrorCodes.GatewayTimeout) > spike.Count * 0.3);

        var (oFrom, oTo) = DataSeeder.CashfreeCallbackOutage(today);
        Assert.All(await db.Transactions.Where(t => t.Provider == Provider.Cashfree && t.CreatedAt >= oFrom && t.CreatedAt < oTo).ToListAsync(),
            t => Assert.Equal(TransactionStatus.Pending, t.Status));

        var kirana = await db.Merchants.SingleAsync(m => m.Name == DataSeeder.BrokenIfscMerchant);
        Assert.Equal(7, await db.Payouts.CountAsync(p => p.MerchantId == kirana.Id && p.ErrorCode == ErrorCodes.InvalidAccount));
        Assert.True(await db.CallbackLogs.AnyAsync(c => c.IsDuplicate && c.Provider == Provider.Stripe));
    }

    private Task<Transaction> Reload(Guid id) => _db.Transactions.AsNoTracking().SingleAsync(t => t.Id == id);
}
