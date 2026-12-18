using Hangfire;
using Microsoft.EntityFrameworkCore;
using PayOps.Copilot;
using PayOps.Copilot.Rag;
using PayOps.Infrastructure;
using PayOps.Infrastructure.Payments;
using PayOps.Infrastructure.Seeding;

namespace PayOps.Api.Startup;

public static class StartupTasks
{
    /// <summary>
    /// Applies migrations, then runs the one-off commands: "seed" (demo data) and "ingest" (embed the runbooks).
    /// Returns true when a command ran and the app should exit.
    /// </summary>
    public static async Task<bool> MigrateAndRunCommandsAsync(this WebApplication app, string[] args)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PayOpsDbContext>();
        await db.Database.MigrateAsync();

        var ranCommand = false;
        if (args.Contains("seed"))
        {
            var summary = await DataSeeder.SeedAsync(db);
            app.Logger.LogInformation("Seed: {Summary}", summary?.ToString() ?? "skipped, database already has data");
            ranCommand = true;
        }
        if (args.Contains("ingest"))
        {
            var dir = FindUpwards(app.Environment.ContentRootPath, scope.ServiceProvider.GetRequiredService<CopilotOptions>().RunbooksPath);
            var chunks = await scope.ServiceProvider.GetRequiredService<RunbookStore>().IngestAsync(dir);
            app.Logger.LogInformation("Ingested {Chunks} runbook sections from {Dir}", chunks, dir);
            ranCommand = true;
        }
        return ranCommand;
    }

    public static void ScheduleRecurringJobs(this WebApplication app)
    {
        var jobs = app.Services.GetRequiredService<IRecurringJobManager>();
        jobs.AddOrUpdate<PayoutService>("payout-retry", s => s.RetryFailedAsync(), "*/5 * * * *");
        jobs.AddOrUpdate<TriageService>("hourly-triage", s => s.RunAsync(1, CancellationToken.None), Cron.Hourly());
    }

    /// <summary>Resolves a relative folder from the content root or any parent, so it works from the repo root or the project folder.</summary>
    private static string FindUpwards(string start, string relative)
    {
        if (Path.IsPathRooted(relative)) return relative;
        for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new DirectoryNotFoundException($"'{relative}' not found above {start}.");
    }
}
