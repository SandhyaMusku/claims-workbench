using ClaimsWorkbench.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClaimsWorkbench.Api.Data;

public static class Seed
{
    public static async Task RunAsync(ClaimsDbContext db)
    {
        if (await db.Claims.AnyAsync()) return; // idempotent

        var adjusters = new[]
        {
            new Adjuster { Name = "Asha Rao",    Email = "asha.rao@protectyou.test" },
            new Adjuster { Name = "Daniel Lee",  Email = "daniel.lee@protectyou.test" },
            new Adjuster { Name = "Meera Nair",  Email = "meera.nair@protectyou.test" }
        };
        var policies = new[]
        {
            new Policy { PolicyNumber = "MTR-IN-1001", Type = ClaimType.Motor,    CoverageLimit = 800_000,   Market = "India" },
            new Policy { PolicyNumber = "MTR-UK-2002", Type = ClaimType.Motor,    CoverageLimit = 25_000,    Market = "UK" },
            new Policy { PolicyNumber = "MTR-SG-3003", Type = ClaimType.Motor,    CoverageLimit = 60_000,    Market = "Singapore" },
            new Policy { PolicyNumber = "PRP-IN-4004", Type = ClaimType.Property, CoverageLimit = 5_000_000, Market = "India" },
            new Policy { PolicyNumber = "PRP-AU-5005", Type = ClaimType.Property, CoverageLimit = 400_000,   Market = "Australia" },
            new Policy { PolicyNumber = "PRP-AE-6006", Type = ClaimType.Property, CoverageLimit = 900_000,   Market = "UAE" }
        };
        var claimants = new[]
        {
            new Claimant { Name = "Ravi Kumar",   Phone = "+91-90000-00001", Email = "ravi@example.test" },
            new Claimant { Name = "Sophie Clark", Phone = "+44-7700-900002", Email = "sophie@example.test" },
            new Claimant { Name = "Wei Tan",      Phone = "+65-8000-0003",   Email = "wei@example.test" },
            new Claimant { Name = "Priya Sharma", Phone = "+91-90000-00004", Email = "priya@example.test" },
            new Claimant { Name = "Liam Brown",   Phone = "+61-400-000-005", Email = "liam@example.test" },
            new Claimant { Name = "Omar Hassan",  Phone = "+971-50-000-0006", Email = "omar@example.test" }
        };
        var repairers = new[]
        {
            new Repairer { Name = "QuickFix Auto",       Market = "India",     Contact = "quickfix@example.test" },
            new Repairer { Name = "Hyderabad Auto Care", Market = "India",     Contact = "hydauto@example.test" },
            new Repairer { Name = "SafeBuild Repairs",   Market = "UK",        Contact = "safebuild@example.test" },
            new Repairer { Name = "LionCity Motors",     Market = "Singapore", Contact = "lioncity@example.test" },
            new Repairer { Name = "Prime Restorations",  Market = "Australia", Contact = "prime@example.test" },
            new Repairer { Name = "Gulf Restoration",    Market = "UAE",       Contact = "gulf@example.test" }
        };

        db.AddRange(adjusters); db.AddRange(policies); db.AddRange(claimants); db.AddRange(repairers);
        await db.SaveChangesAsync(); // generates Ids

        var rnd = new Random(42); // fixed seed = same data every run
        var statuses = Enum.GetValues<ClaimStatus>();
        var priorities = Enum.GetValues<Priority>();

        // LINQ version
        var claims = Enumerable.Range(1, 30).Select(i =>
        {
            var policy = policies[rnd.Next(policies.Length)];
            var status = statuses[rnd.Next(statuses.Length)];
            var closedOut = status is ClaimStatus.Settled or ClaimStatus.Closed or ClaimStatus.Rejected;
            var local = repairers.Where(r => r.Market == policy.Market).ToList(); // repairers in the policy's market
            return new Claim
            {
                ClaimNumber = $"CLM-{2026}{i:D4}",
                Type = policy.Type,
                Status = status,
                Priority = priorities[rnd.Next(priorities.Length)],
                Description = policy.Type == ClaimType.Motor ? "Vehicle collision damage" : "Water damage to property",
                LossDate = DateTime.UtcNow.AddDays(-rnd.Next(5, 90)),
                ReserveAmount = closedOut ? 0m : rnd.Next(5, 200) * 1000m, // closed claims carry no exposure
                PolicyId = policy.Id,
                ClaimantId = claimants[rnd.Next(claimants.Length)].Id,
                AdjusterId = adjusters[rnd.Next(adjusters.Length)].Id,
                RepairerId = local.Count == 0 || rnd.Next(3) == 0 ? null : local[rnd.Next(local.Count)].Id
            };
        }).ToList();

        db.Claims.AddRange(claims);
        await db.SaveChangesAsync();

        // Timeline: registered note, then one StatusChange per step to reach the current status
        foreach (var claim in claims)
        {
            db.ClaimEvents.Add(new ClaimEvent
            {
                ClaimId = claim.Id, EventType = EventType.Note,
                Note = "Claim registered", CreatedBy = "system"
            });

            var path = claim.Status switch
            {
                ClaimStatus.UnderReview => new[] { ClaimStatus.UnderReview },
                ClaimStatus.Approved    => new[] { ClaimStatus.UnderReview, ClaimStatus.Approved },
                ClaimStatus.Rejected    => new[] { ClaimStatus.UnderReview, ClaimStatus.Rejected },
                ClaimStatus.Settled     => new[] { ClaimStatus.UnderReview, ClaimStatus.Approved, ClaimStatus.Settled },
                ClaimStatus.Closed      => new[] { ClaimStatus.UnderReview, ClaimStatus.Approved, ClaimStatus.Settled, ClaimStatus.Closed },
                _                       => Array.Empty<ClaimStatus>()
            };

            var from = ClaimStatus.New;
            foreach (var to in path)
            {
                db.ClaimEvents.Add(new ClaimEvent
                {
                    ClaimId = claim.Id, EventType = EventType.StatusChange,
                    FromStatus = from, ToStatus = to, CreatedBy = "system"
                });
                from = to;
            }
        }
        await db.SaveChangesAsync();
    }
}
