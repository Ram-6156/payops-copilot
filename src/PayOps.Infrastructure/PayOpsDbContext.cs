using Microsoft.EntityFrameworkCore;
using PayOps.Domain;

namespace PayOps.Infrastructure;

public class PayOpsDbContext(DbContextOptions<PayOpsDbContext> options) : DbContext(options)
{
    public DbSet<Merchant> Merchants => Set<Merchant>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<Payout> Payouts => Set<Payout>();
    public DbSet<Refund> Refunds => Set<Refund>();
    public DbSet<CallbackLog> CallbackLogs => Set<CallbackLog>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // Enums as text so raw SQL (and later the AI's read-only queries) stay readable.
        b.Properties<Provider>().HaveConversion<string>().HaveMaxLength(16);
        b.Properties<TransactionStatus>().HaveConversion<string>().HaveMaxLength(16);
        b.Properties<PayoutStatus>().HaveConversion<string>().HaveMaxLength(16);
        b.Properties<RefundStatus>().HaveConversion<string>().HaveMaxLength(16);
        b.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Merchant>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.BeneficiaryAccount).HasMaxLength(34);
            e.Property(x => x.BeneficiaryIfsc).HasMaxLength(11);
        });

        b.Entity<Transaction>(e =>
        {
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.ErrorCode).HasMaxLength(32);
            e.Property(x => x.GatewayReference).HasMaxLength(40);
            e.Property(x => x.IdempotencyKey).HasMaxLength(64);
            e.HasIndex(x => new { x.MerchantId, x.IdempotencyKey }).IsUnique();
            e.HasIndex(x => x.GatewayReference).IsUnique();
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.HasIndex(x => new { x.Provider, x.CreatedAt });
        });

        b.Entity<Payout>(e =>
        {
            e.Property(x => x.ErrorCode).HasMaxLength(32);
            e.Property(x => x.IdempotencyKey).HasMaxLength(64);
            e.HasIndex(x => new { x.MerchantId, x.IdempotencyKey }).IsUnique();
            e.HasIndex(x => new { x.Status, x.ErrorCode });
        });

        b.Entity<Refund>(e =>
        {
            e.Property(x => x.ErrorCode).HasMaxLength(32);
            e.Property(x => x.IdempotencyKey).HasMaxLength(64);
            e.HasIndex(x => new { x.TransactionId, x.IdempotencyKey }).IsUnique();
        });

        b.Entity<CallbackLog>(e =>
        {
            e.Property(x => x.EventType).HasMaxLength(32);
            e.Property(x => x.ReferenceId).HasMaxLength(40);
            e.HasIndex(x => new { x.ReferenceId, x.EventType });
            e.HasIndex(x => x.ReceivedAt);
        });
    }
}
