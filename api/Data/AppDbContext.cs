using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser, IdentityRole<int>, int>(options)
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Parent> Parents => Set<Parent>();
    public DbSet<Child> Children => Set<Child>();
    public DbSet<ServiceType> ServiceTypes => Set<ServiceType>();
    public DbSet<ActivationCode> ActivationCodes => Set<ActivationCode>();
    public DbSet<PaymentSession> PaymentSessions => Set<PaymentSession>();
    public DbSet<FeePayment> FeePayments => Set<FeePayment>();
    public DbSet<RegistrationPayment> RegistrationPayments => Set<RegistrationPayment>();
    public DbSet<PaymentCallbackLog> PaymentCallbackLogs => Set<PaymentCallbackLog>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>().HasIndex(u => u.NormalizedEmail).HasDatabaseName("EmailIndex").IsUnique();
        builder.Entity<AppUser>().HasIndex(u => u.PhoneNumber).IsUnique();
        builder.Entity<RefreshToken>().HasIndex(t => t.TokenHash).IsUnique();

        // RESTRICT TO NEVER DELETE RECORDS THAT PAYMENT WILL DEPEND ON.
        builder.Entity<Parent>().HasOne(p => p.User).WithOne()
            .HasForeignKey<Parent>(p => p.UserId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Child>().HasOne(c => c.Parent).WithMany(p => p.Children)
            .HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);


        builder.Entity<ChildService>().HasIndex(s => new { s.ChildId, s.ServiceTypeId }).IsUnique();
        builder.Entity<ChildService>().HasOne(s => s.ServiceType).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.Entity<ChildService>().Property(s => s.MonthlyFeeOverride).HasPrecision(10, 2);

        builder.Entity<ServiceType>().HasIndex(t => t.Name).IsUnique();
        builder.Entity<ServiceType>().Property(t => t.MonthlyFee).HasPrecision(10, 2);
        builder.Entity<ServiceType>().Property(t => t.RegistrationFee).HasPrecision(10, 2);
        builder.Entity<ServiceType>().Property(t => t.ExclusiveGroup).HasMaxLength(50);
        builder.Entity<ActivationCode>().HasIndex(c => c.UserId).IsUnique();

        // PAYMENTS: Money records are never deleted along with anything else.
        var session = builder.Entity<PaymentSession>();
        session.Property(p => p.TotalAmount).HasPrecision(10, 2);
        session.Property(p => p.Method).HasConversion<string>().HasMaxLength(20);
        session.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        session.Property(p => p.Reference).HasMaxLength(64);
        session.Property(p => p.ProviderBillCode).HasMaxLength(64);
        session.Property(p => p.ProviderTransactionRef).HasMaxLength(64);
        session.HasOne(p => p.Parent).WithMany()
            .HasForeignKey(p => p.ParentId).OnDelete(DeleteBehavior.Restrict);
        session.HasOne(p => p.CreatedBy).WithMany()
            .HasForeignKey(p => p.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        session.Property(p => p.Channel).HasMaxLength(50);
        session.Property(p => p.ReceiptFile).HasMaxLength(100);
        session.Property(p => p.ReviewNote).HasMaxLength(500);
        session.HasOne(p => p.ReviewedBy).WithMany()
            .HasForeignKey(p => p.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);

        // IDEMPOTENCY AND MATCHING: Database will refuse duplicates even if the code has a bug.
        session.HasIndex(p => p.RequestId).IsUnique();
        session.HasIndex(p => p.Reference).IsUnique();
        session.HasIndex(p => p.ProviderBillCode).IsUnique()
            .HasFilter("\"ProviderBillCode\" IS NOT NULL");
        session.HasIndex(p => p.ProviderTransactionRef).IsUnique()
            .HasFilter("\"ProviderTransactionRef\" IS NOT NULL");
        // For the reconcilation job that looks for payments stuck in Pending.
        session.HasIndex(p => new { p.Status, p.CreatedAt });

        var fee = builder.Entity<FeePayment>();
        fee.Property(f => f.Amount).HasPrecision(10, 2);
        fee.HasOne(f => f.Session).WithMany(s => s.Fees)
            .HasForeignKey(f => f.SessionId).OnDelete(DeleteBehavior.Restrict);
        fee.HasOne(f => f.ChildService).WithMany()
            .HasForeignKey(f => f.ChildServiceId).OnDelete(DeleteBehavior.Restrict);
        // Same Service, Same Month: Only one live (Not voided) payment at a time.
        fee.HasIndex(f => new { f.ChildServiceId, f.Month }).IsUnique()
            .HasFilter("\"IsVoided\" = false");

        var registration = builder.Entity<RegistrationPayment>();
        registration.Property(r => r.Amount).HasPrecision(10, 2);
        registration.HasOne(r => r.Session).WithMany(s => s.Registrations)
            .HasForeignKey(r => r.SessionId).OnDelete(DeleteBehavior.Restrict);
        registration.HasOne(r => r.ChildService).WithMany()
            .HasForeignKey(r => r.ChildServiceId).OnDelete(DeleteBehavior.Restrict);
        registration.HasIndex(r => r.ChildServiceId).IsUnique()
            .HasFilter("\"IsVoided\" = false");

        builder.Entity<PaymentCallbackLog>().Property(l => l.Outcome).HasMaxLength(40);
        builder.Entity<PaymentCallbackLog>().HasIndex(l => l.Reference);
        builder.Entity<PaymentCallbackLog>().HasIndex(l => l.ReceivedAt);

        var outbox = builder.Entity<OutboxMessage>();
        outbox.Property(o => o.Type).HasMaxLength(100);
        outbox.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        // The queue worker looks for: Pending Message whose time has come.
        outbox.HasIndex(o => new { o.Status, o.NextAttemptAt });
    }
}
