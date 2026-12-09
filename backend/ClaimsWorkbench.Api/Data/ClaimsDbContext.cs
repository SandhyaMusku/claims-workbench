using ClaimsWorkbench.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClaimsWorkbench.Api.Data;

public class ClaimsDbContext : DbContext
{
    public ClaimsDbContext(DbContextOptions<ClaimsDbContext> options) : base(options) { }

    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<Claimant> Claimants => Set<Claimant>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<Adjuster> Adjusters => Set<Adjuster>();
    public DbSet<Repairer> Repairers => Set<Repairer>();
    public DbSet<ClaimEvent> ClaimEvents => Set<ClaimEvent>();
    public DbSet<Document> Documents => Set<Document>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Claim>(e =>
        {
            e.HasIndex(x => x.ClaimNumber).IsUnique();
            e.HasIndex(x => new { x.AdjusterId, x.Status });
            e.Property(x => x.ReserveAmount).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>();
            e.Property(x => x.Type).HasConversion<string>();
            e.Property(x => x.Priority).HasConversion<string>();

            // Optimistic concurrency (SQLite has no rowversion; see SaveChanges below)
            e.Property(x => x.RowVersion).IsConcurrencyToken();

            e.HasOne(x => x.Policy).WithMany().HasForeignKey(x => x.PolicyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Claimant).WithMany().HasForeignKey(x => x.ClaimantId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Adjuster).WithMany(a => a.Claims).HasForeignKey(x => x.AdjusterId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Repairer).WithMany().HasForeignKey(x => x.RepairerId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Policy>(e =>
        {
            e.HasIndex(x => x.PolicyNumber).IsUnique();
            e.Property(x => x.CoverageLimit).HasPrecision(18, 2);
            e.Property(x => x.Type).HasConversion<string>();
        });

        b.Entity<ClaimEvent>(e =>
        {
            e.HasIndex(x => new { x.ClaimId, x.CreatedAt });
            e.Property(x => x.EventType).HasConversion<string>();
            e.Property(x => x.FromStatus).HasConversion<string>();
            e.Property(x => x.ToStatus).HasConversion<string>();
            e.HasOne(x => x.Claim).WithMany(c => c.Events).HasForeignKey(x => x.ClaimId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Document>(e =>
        {
            e.HasOne(x => x.Claim).WithMany(c => c.Documents).HasForeignKey(x => x.ClaimId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    // SQLite doesn't auto-generate RowVersion, so bump it manually on every change.
    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        foreach (var entry in ChangeTracker.Entries<Claim>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            entry.Entity.UpdatedAt = DateTime.UtcNow;
            entry.Entity.RowVersion = Guid.NewGuid().ToByteArray();
        }
        return base.SaveChangesAsync(ct);
    }
}
