using ClaimsWorkbench.Api.Data;
using ClaimsWorkbench.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClaimsWorkbench.Api.Services;

public record ClaimListItem(
    int Id, string ClaimNumber, string Status, string Priority, string Type,
    string ClaimantName, decimal ReserveAmount, DateTime UpdatedAt, string RowVersion);

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public record StatusSummary(string Status, int Count, decimal Exposure);
public record CaseloadSummary(IReadOnlyList<StatusSummary> ByStatus, decimal OpenExposure);

public interface IClaimQueryService
{
    Task<PagedResult<ClaimListItem>> ListAsync(int? adjusterId, ClaimStatus? status, int page, int pageSize, CancellationToken ct);
    Task<CaseloadSummary> SummaryAsync(int? adjusterId, CancellationToken ct);
    Task<object> GetAsync(int id, CancellationToken ct);
}

public class ClaimQueryService(ClaimsDbContext db) : IClaimQueryService
{
    // Claims that still carry liability
    private static readonly ClaimStatus[] OpenStatuses =
        { ClaimStatus.New, ClaimStatus.UnderReview, ClaimStatus.Approved };

    public async Task<PagedResult<ClaimListItem>> ListAsync(
        int? adjusterId, ClaimStatus? status, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = db.Claims.AsNoTracking().AsQueryable();
        if (adjusterId is not null) q = q.Where(c => c.AdjusterId == adjusterId);
        if (status is not null) q = q.Where(c => c.Status == status);

        var total = await q.CountAsync(ct);

        var rows = await q
            .OrderByDescending(c => c.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id, c.ClaimNumber, c.Status, c.Priority, c.Type,
                ClaimantName = c.Claimant.Name, c.ReserveAmount, c.UpdatedAt, c.RowVersion
            })
            .ToListAsync(ct);

        var items = rows.Select(r => new ClaimListItem(
            r.Id, r.ClaimNumber, r.Status.ToString(), r.Priority.ToString(), r.Type.ToString(),
            r.ClaimantName, r.ReserveAmount, r.UpdatedAt, Convert.ToBase64String(r.RowVersion))).ToList();

        return new PagedResult<ClaimListItem>(items, page, pageSize, total);
    }

    public async Task<CaseloadSummary> SummaryAsync(int? adjusterId, CancellationToken ct)
    {
        var q = db.Claims.AsNoTracking().AsQueryable();
        if (adjusterId is not null) q = q.Where(c => c.AdjusterId == adjusterId);

        // SQLite can't SUM decimals in SQL, so fetch the two columns and aggregate in memory.
        var rows = await q.Select(c => new { c.Status, c.ReserveAmount }).ToListAsync(ct);

        // LINQ version
        var byStatus = rows
            .GroupBy(r => r.Status)
            .Select(g => new StatusSummary(g.Key.ToString(), g.Count(), g.Sum(x => x.ReserveAmount)))
            .OrderBy(s => s.Status)
            .ToList();

        var openExposure = rows.Where(r => OpenStatuses.Contains(r.Status)).Sum(r => r.ReserveAmount);

        return new CaseloadSummary(byStatus, openExposure);
    }

    public async Task<object> GetAsync(int id, CancellationToken ct)
    {
        var claim = await db.Claims.AsNoTracking()
            .Include(c => c.Claimant).Include(c => c.Policy)
            .Include(c => c.Adjuster).Include(c => c.Repairer)
            .Include(c => c.Documents)
            .Include(c => c.Events)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException($"Claim {id} not found.");

        return new
        {
            claim.Id, claim.ClaimNumber,
            Status = claim.Status.ToString(), Priority = claim.Priority.ToString(), Type = claim.Type.ToString(),
            claim.Description, claim.LossDate, claim.ReserveAmount, claim.UpdatedAt,
            RowVersion = Convert.ToBase64String(claim.RowVersion),
            Claimant = new { claim.Claimant.Name, claim.Claimant.Phone, claim.Claimant.Email },
            Policy = new { claim.Policy.PolicyNumber, claim.Policy.CoverageLimit, claim.Policy.Market },
            Adjuster = claim.Adjuster.Name,
            RepairerId = claim.RepairerId,
            Repairer = claim.Repairer?.Name,
            Documents = claim.Documents.Select(d => new { d.Id, d.FileName, d.UploadedAt }),
            Timeline = claim.Events.OrderByDescending(e => e.CreatedAt).Select(e => new
            {
                EventType = e.EventType.ToString(),
                From = e.FromStatus?.ToString(), To = e.ToStatus?.ToString(),
                e.Note, e.CreatedBy, e.CreatedAt
            })
        };
    }
}
