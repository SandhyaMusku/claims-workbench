using ClaimsWorkbench.Api.Data;
using ClaimsWorkbench.Api.Domain;
using ClaimsWorkbench.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClaimsWorkbench.Tests;

public sealed class ClaimServiceTests
{
    [Fact]
    public async Task UpdateStatusAsync_ValidTransition_UpdatesClaimAndWritesAuditEvent()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = new ClaimService(database.Context);
        var rowVersion = Convert.ToBase64String(database.Claim.RowVersion);

        var updated = await service.UpdateStatusAsync(
            database.Claim.Id,
            new UpdateStatusRequest(ClaimStatus.UnderReview, "Review started", rowVersion),
            "adjuster-1",
            CancellationToken.None);

        Assert.Equal(ClaimStatus.UnderReview, updated.Status);
        var auditEvent = await database.Context.ClaimEvents.SingleAsync();
        Assert.Equal(EventType.StatusChange, auditEvent.EventType);
        Assert.Equal(ClaimStatus.New, auditEvent.FromStatus);
        Assert.Equal(ClaimStatus.UnderReview, auditEvent.ToStatus);
        Assert.Equal("Review started", auditEvent.Note);
        Assert.Equal("adjuster-1", auditEvent.CreatedBy);
    }

    [Fact]
    public async Task UpdateStatusAsync_InvalidTransition_LeavesClaimAndTimelineUnchanged()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = new ClaimService(database.Context);
        var rowVersion = Convert.ToBase64String(database.Claim.RowVersion);

        await Assert.ThrowsAsync<InvalidTransitionException>(() =>
            service.UpdateStatusAsync(
                database.Claim.Id,
                new UpdateStatusRequest(ClaimStatus.Settled, null, rowVersion),
                "adjuster-1",
                CancellationToken.None));

        Assert.Equal(ClaimStatus.New, database.Claim.Status);
        Assert.Empty(await database.Context.ClaimEvents.ToListAsync());
    }

    [Fact]
    public async Task UpdateStatusAsync_StaleRowVersion_RejectsUpdateWithoutAuditEvent()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = new ClaimService(database.Context);
        var staleRowVersion = Convert.ToBase64String(new byte[16]);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            service.UpdateStatusAsync(
                database.Claim.Id,
                new UpdateStatusRequest(ClaimStatus.UnderReview, "Review started", staleRowVersion),
                "adjuster-1",
                CancellationToken.None));

        await database.Context.Entry(database.Claim).ReloadAsync();
        Assert.Equal(ClaimStatus.New, database.Claim.Status);
        Assert.Empty(await database.Context.ClaimEvents.ToListAsync());
    }

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;

        private TestDatabase(SqliteConnection connection, ClaimsDbContext context, Claim claim)
        {
            _connection = connection;
            Context = context;
            Claim = claim;
        }

        public ClaimsDbContext Context { get; }
        public Claim Claim { get; }

        public static async Task<TestDatabase> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();

            var options = new DbContextOptionsBuilder<ClaimsDbContext>()
                .UseSqlite(connection)
                .Options;
            var context = new ClaimsDbContext(options);
            await context.Database.EnsureCreatedAsync();

            var policy = new Policy
            {
                PolicyNumber = "POL-TEST-1",
                Type = ClaimType.Motor,
                CoverageLimit = 100_000,
                Market = "India"
            };
            var claimant = new Claimant { Name = "Test claimant" };
            var adjuster = new Adjuster { Name = "Test adjuster", Email = "adjuster@example.test" };
            var claim = new Claim
            {
                ClaimNumber = "CLM-TEST-1",
                Type = ClaimType.Motor,
                Status = ClaimStatus.New,
                Description = "Test claim",
                LossDate = DateTime.UtcNow,
                ReserveAmount = 10_000,
                Policy = policy,
                Claimant = claimant,
                Adjuster = adjuster
            };

            context.Claims.Add(claim);
            await context.SaveChangesAsync();

            return new TestDatabase(connection, context, claim);
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
