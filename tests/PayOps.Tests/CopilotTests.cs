using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using PayOps.Copilot;
using PayOps.Copilot.Rag;
using PayOps.Copilot.Tools;
using PayOps.Domain;
using PayOps.Infrastructure;
using PayOps.Infrastructure.Gateway;
using PayOps.Infrastructure.Payments;
using PayOps.Infrastructure.Seeding;

namespace PayOps.Tests;

/// <summary>Seeded once (5k payments, incidents relative to today) and shared: the tools only read.</summary>
public sealed class SeededDb : IAsyncLifetime
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    public PayOpsDbContext Db { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _conn.Open();
        Db = new PayOpsDbContext(new DbContextOptionsBuilder<PayOpsDbContext>().UseSqlite(_conn).Options);
        await Db.Database.EnsureCreatedAsync();
        await DataSeeder.SeedAsync(Db, transactionCount: 5_000, today: DateTime.UtcNow.Date);
    }

    public async Task DisposeAsync() { await Db.DisposeAsync(); _conn.Dispose(); }
}

public sealed class CopilotToolTests(SeededDb seeded) : IClassFixture<SeededDb>
{
    private readonly OpsTools _tools = new(seeded.Db);

    [Fact]
    public async Task FailureHotspots_finds_the_razorpay_timeout_spike_and_nothing_else()
    {
        var report = await _tools.FailureHotspots(hoursBack: 168);

        var spike = Assert.Single(report.Hotspots);
        Assert.Equal("Razorpay", spike.Provider);
        Assert.Equal(ErrorCodes.GatewayTimeout, spike.ErrorCode);
        Assert.Equal(DataSeeder.RazorpayTimeoutSpike(DateTime.UtcNow.Date).From, spike.HourStartUtc);
        Assert.InRange(spike.NormalRatePct, 0, 2); // about 1%: the spike must not count towards its own normal rate
    }

    [Fact]
    public async Task StuckPendingPayments_points_at_cashfree_with_no_webhooks()
    {
        var report = await _tools.StuckPendingPayments();

        var top = report.Groups.First();
        Assert.Equal("Cashfree", top.Provider);
        Assert.Equal(0, top.WithAnyWebhook);
        Assert.True(report.Groups.Where(g => g.Provider == "Cashfree").Sum(g => g.Payments) >= 20);
    }

    [Fact]
    public async Task DuplicateWebhooks_reports_stripe_and_no_double_application()
    {
        var report = await _tools.DuplicateWebhooks();

        Assert.Equal("Stripe", report.ByDay.First().Provider);
        Assert.Equal(0, report.PaymentsAppliedTwice);
    }

    [Fact]
    public async Task PayoutRefundFailures_surface_kirana_mart_and_urban_threads()
    {
        var report = await _tools.PayoutRefundFailures();

        var payouts = report.Payouts.First();
        Assert.Equal((DataSeeder.BrokenIfscMerchant, ErrorCodes.InvalidAccount), (payouts.Merchant, payouts.ErrorCode));
        Assert.Contains(report.Refunds, r => r.Merchant == DataSeeder.LowBalanceMerchant && r.ErrorCode == ErrorCodes.InsufficientBalance);

        // Ids the model can pass to ProposePayoutRetry: timeouts yes, Kirana Mart's invalid account never.
        Assert.NotEmpty(report.RetryablePayouts);
        Assert.All(report.RetryablePayouts, p => Assert.True(ErrorCodes.IsRetryable(p.ErrorCode)));
        Assert.DoesNotContain(report.RetryablePayouts, p => p.Merchant == DataSeeder.BrokenIfscMerchant);
    }

    [Fact]
    public async Task MerchantOverview_flags_the_invalid_ifsc()
    {
        var report = Assert.IsType<MerchantReport>(await _tools.MerchantOverview("kirana"));
        Assert.False(report.IfscValid);
        Assert.NotEmpty(report.RecentFailedPayouts);
    }

    [Fact]
    public void Agent_and_mcp_expose_the_documented_tools()
    {
        var names = ToolCatalog.ToolMethods(typeof(OpsTools)).Concat(ToolCatalog.ToolMethods(typeof(RunbookTools)))
            .Concat(ToolCatalog.ToolMethods(typeof(ActionTools))).Select(m => m.Name).Order();
        Assert.Equal(
            ["DuplicateWebhooks", "FailureHotspots", "GetPayment", "MerchantOverview", "PayoutRefundFailures",
             "ProposePayoutRetry", "ProposeRetriesForFailedPayouts", "SearchRunbooks", "StuckPendingPayments"], names);
    }

    [Fact]
    public void Chunker_splits_runbooks_by_section_and_keeps_the_title()
    {
        var chunks = RunbookChunker.Chunk("x.md", "# Title\nintro\n## Symptoms\nslow\n## Fix\n1. retry\n");
        Assert.Equal(["Symptoms", "Fix"], chunks.Select(c => c.Heading));
        Assert.StartsWith("Title - Fix\n1. retry", chunks[1].Content);
    }
}

/// <summary>Write paths: proposals, approvals and the agent loop. Fresh database per test.</summary>
public sealed class CopilotFlowTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private readonly PayOpsDbContext _db;
    private readonly FakeJobs _jobs = new();

    public CopilotFlowTests()
    {
        _conn.Open();
        _db = new PayOpsDbContext(new DbContextOptionsBuilder<PayOpsDbContext>().UseSqlite(_conn).Options);
        _db.Database.EnsureCreated();
        _db.Merchants.Add(new Merchant { Name = "Shop", BeneficiaryAccount = "1", BeneficiaryIfsc = "PAYB0000001", Balance = 50_000 });
        _db.SaveChanges();
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private Guid AddFailedPayout(string errorCode)
    {
        var p = new Payout
        {
            Id = Guid.NewGuid(), MerchantId = 1, Amount = 1_000, Status = PayoutStatus.Failed, ErrorCode = errorCode,
            Attempts = 3, IdempotencyKey = Guid.NewGuid().ToString(), CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        };
        _db.Payouts.Add(p);
        _db.SaveChanges();
        return p.Id;
    }

    [Fact]
    public async Task Proposal_needs_approval_and_only_executes_once()
    {
        var payoutId = AddFailedPayout(ErrorCodes.GatewayTimeout);
        var actions = new ActionTools(_db);
        await actions.ProposePayoutRetry(payoutId.ToString(), "gateway recovered");
        await actions.ProposePayoutRetry(payoutId.ToString(), "asked twice"); // de-duplicated
        var proposalId = Assert.Single(actions.ProposalsCreated);

        Assert.Equal(PayoutStatus.Failed, (await _db.Payouts.AsNoTracking().SingleAsync()).Status); // nothing ran yet

        var service = new ProposalService(_db, new PayoutService(_db, new MockGateway(new Random(1)), _jobs));
        var decision = (await service.ApproveAsync(proposalId, "ram")).Value!;

        Assert.True(decision.Executed);
        Assert.Equal(PayoutStatus.Queued, (await _db.Payouts.AsNoTracking().SingleAsync()).Status);
        Assert.Single(_jobs.Created);
        Assert.Equal(409, (await service.ApproveAsync(proposalId, "someone else")).Error?.StatusCode);
        Assert.Equal(404, (await service.RejectAsync(Guid.NewGuid(), "ram")).Error?.StatusCode);
        Assert.Equal(400, (await service.RejectAsync(proposalId, " ")).Error?.StatusCode);
    }

    [Fact]
    public async Task Bulk_retry_proposes_each_retryable_payout_once_and_skips_invalid_accounts()
    {
        var timeouts = new[] { AddFailedPayout(ErrorCodes.GatewayTimeout), AddFailedPayout(ErrorCodes.GatewayTimeout) };
        var invalid = AddFailedPayout(ErrorCodes.InvalidAccount);
        var actions = new ActionTools(_db);

        var result = await actions.ProposeRetriesForFailedPayouts(hoursBack: 1);
        Assert.Contains("\"totalAmount\":2000", JsonSerializer.Serialize(result)); // the invalid account is not counted
        Assert.Contains("\"automaticRetriesUsedUp\":2", JsonSerializer.Serialize(result)); // so the model does not promise another automatic retry
        var targets = await _db.ActionProposals.Select(p => p.TargetId).ToListAsync();
        Assert.Subset(targets.ToHashSet(), timeouts.ToHashSet());
        Assert.DoesNotContain(invalid, targets);

        var countAfterFirst = actions.ProposalsCreated.Count;
        await actions.ProposeRetriesForFailedPayouts(hoursBack: 1); // asked again: nothing new
        Assert.Equal(countAfterFirst, actions.ProposalsCreated.Count);
        Assert.Equal(countAfterFirst, await _db.ActionProposals.CountAsync());
    }

    [Fact]
    public async Task Proposal_is_refused_for_invalid_account()
    {
        var actions = new ActionTools(_db);
        await actions.ProposePayoutRetry(AddFailedPayout(ErrorCodes.InvalidAccount).ToString(), "try again");
        Assert.Empty(actions.ProposalsCreated);
        Assert.Equal(0, await _db.ActionProposals.CountAsync());
    }

    [Fact]
    public async Task Agent_calls_the_tool_the_model_asks_for_and_logs_the_query()
    {
        var model = new ScriptedChatClient(
            new FunctionCallContent("call-1", "MerchantOverview", new Dictionary<string, object?> { ["merchantName"] = "Shop" }),
            "Root cause: none. Evidence: Shop has valid bank details.");
        var runbooks = new RunbookTools(new FakeRunbookStore());
        var copilot = new CopilotService(model, new OpsTools(_db), runbooks, new ActionTools(_db), _db,
            new CopilotOptions(), NullLogger<CopilotService>.Instance);

        var answer = (await copilot.AskAsync("Is anything wrong with Shop?")).Value!;

        Assert.Equal("MerchantOverview", Assert.Single(answer.ToolCalls).Name);
        Assert.Equal(["payout-retry-policy.md"], answer.Sources); // retrieved up front, before the model runs
        Assert.Contains("valid bank details", answer.Answer);
        Assert.Contains("\"IfscValid\":true", model.ToolResultsSeen.Single(), StringComparison.OrdinalIgnoreCase);
        var log = await _db.CopilotQueryLogs.SingleAsync();
        Assert.Equal("MerchantOverview", log.ToolsCalled);
        Assert.Null(log.Error);
    }

    [Fact]
    public async Task Question_length_is_validated()
    {
        var copilot = new CopilotService(new ScriptedChatClient(), new OpsTools(_db), new RunbookTools(new FakeRunbookStore()), new ActionTools(_db), _db,
            new CopilotOptions(), NullLogger<CopilotService>.Instance);
        Assert.Equal(400, (await copilot.AskAsync("?")).Error?.StatusCode);
        Assert.Equal(0, await _db.CopilotQueryLogs.CountAsync()); // rejected before any model call or log
    }

    #region Test doubles

    /// <summary>A fake model: replies with the scripted steps in order, and records the tool results it is sent.</summary>
    private sealed class ScriptedChatClient(params object[] steps) : IChatClient
    {
        private int _step;
        public List<string> ToolResultsSeen { get; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken ct = default)
        {
            ToolResultsSeen.AddRange(messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>()
                .Select(r => System.Text.Json.JsonSerializer.Serialize(r.Result)));
            var content = steps[_step++] is AIContent c ? c : new TextContent((string)steps[_step - 1]);
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [content])));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            foreach (var u in (await GetResponseAsync(messages, options, ct)).ToChatResponseUpdates()) yield return u;
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    /// <summary>Returns one fixed runbook section, so the agent test needs no Postgres or embedding model.</summary>
    private sealed class FakeRunbookStore() : RunbookStore(null!, null!)
    {
        public override Task<List<RunbookHit>> SearchAsync(string query, int take = 3, CancellationToken ct = default) =>
            Task.FromResult(new List<RunbookHit> { new("payout-retry-policy.md", "Manual retry", "Retries need approval.", 0.8) });
    }

    #endregion
}
