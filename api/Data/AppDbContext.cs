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
        builder.Entity<ActivationCode>().HasIndex(c => c.UserId).IsUnique();
    }
}
