using ClaimsWorkbench.Api.Data;
using ClaimsWorkbench.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClaimsWorkbench.Api.Services;

public record UpdateStatusRequest(ClaimStatus ToStatus, string? Note, string RowVersion);

public class NotFoundException(string message) : Exception(message);
public class InvalidTransitionException(string message) : Exception(message);
public class ConcurrencyConflictException(string message) : Exception(message);

public interface IClaimService
{
    Task<Claim> UpdateStatusAsync(int claimId, UpdateStatusRequest req, string user, CancellationToken ct);
}

public class ClaimService(ClaimsDbContext db) : IClaimService
{
    private static readonly Dictionary<ClaimStatus, ClaimStatus[]> Allowed = new()
    {
        [ClaimStatus.New]         = new[] { ClaimStatus.UnderReview },
        [ClaimStatus.UnderReview] = new[] { ClaimStatus.Approved, ClaimStatus.Rejected },
        [ClaimStatus.Approved]    = new[] { ClaimStatus.Settled },
        [ClaimStatus.Rejected]    = new[] { ClaimStatus.Closed },
        [ClaimStatus.Settled]     = new[] { ClaimStatus.Closed },
        [ClaimStatus.Closed]      = Array.Empty<ClaimStatus>()
    };

    // Loop version
    public static bool IsAllowedLoop(ClaimStatus from, ClaimStatus to)
    {
        foreach (var next in Allowed[from])
        {
            if (next == to) return true;
        }
        return false;
    }

    // LINQ version (used below)
    public static bool IsAllowed(ClaimStatus from, ClaimStatus to) =>
        Allowed[from].Any(next => next == to);

    public async Task<Claim> UpdateStatusAsync(int claimId, UpdateStatusRequest req, string user, CancellationToken ct)
    {
        var claim = await db.Claims.FirstOrDefaultAsync(c => c.Id == claimId, ct)
            ?? throw new NotFoundException($"Claim {claimId} not found.");

        if (!IsAllowed(claim.Status, req.ToStatus))
            throw new InvalidTransitionException($"Cannot move claim from {claim.Status} to {req.ToStatus}.");

        // Tell EF which version the client saw; the UPDATE's WHERE clause uses it.
        db.Entry(claim).Property(c => c.RowVersion).OriginalValue = Convert.FromBase64String(req.RowVersion);

        var from = claim.Status;
        claim.Status = req.ToStatus;

        db.ClaimEvents.Add(new ClaimEvent
        {
            ClaimId = claim.Id,
            EventType = EventType.StatusChange,
            FromStatus = from,
            ToStatus = req.ToStatus,
            Note = req.Note,
            CreatedBy = user
        });

        try
        {
            // One SaveChanges = one transaction: status change and audit event succeed or fail together.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException("This claim was changed by someone else. Reload and try again.");
        }

        return claim;
    }
}
