using ClaimsWorkbench.Api.Data;
using ClaimsWorkbench.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClaimsWorkbench.Api.Services;

public class BadRequestException(string message) : Exception(message);

public record AddNoteRequest(string? Note);
public record AssignRepairerRequest(int? RepairerId, string RowVersion);
public record RepairerMessageRequest(string? Message);
public record RepairerDto(int Id, string Name, string Market, string? Contact);

public interface IClaimActivityService
{
    Task AddNoteAsync(int claimId, string? note, string user, CancellationToken ct);
    Task<Document> AddDocumentAsync(int claimId, string fileName, long length, Stream content, string user, CancellationToken ct);
    Task<(Stream Stream, string ContentType, string FileName)> OpenDocumentAsync(int claimId, int docId, CancellationToken ct);
    Task<Claim> AssignRepairerAsync(int claimId, int? repairerId, string rowVersion, string user, CancellationToken ct);
    Task SendRepairerMessageAsync(int claimId, string? message, string user, CancellationToken ct);
    Task<List<RepairerDto>> ListRepairersAsync(string? market, CancellationToken ct);
}

public class ClaimActivityService(ClaimsDbContext db, IWebHostEnvironment env) : IClaimActivityService
{
    private const long MaxFileBytes = 10 * 1024 * 1024;
    private const int MaxTextLength = 1000;
    private static readonly string[] AllowedExtensions = { ".pdf", ".png", ".jpg", ".jpeg", ".docx" };

    private string UploadRoot => Path.Combine(env.ContentRootPath, "uploads");

    // ---------- Notes ----------
    public async Task AddNoteAsync(int claimId, string? note, string user, CancellationToken ct)
    {
        var text = ValidateText(note, "Note");
        await EnsureClaimExists(claimId, ct);

        // Notes only add a timeline event. They do not touch the Claim row, so they never invalidate
        // another adjuster's RowVersion (a note should not cause a status-update conflict).
        db.ClaimEvents.Add(new ClaimEvent { ClaimId = claimId, EventType = EventType.Note, Note = text, CreatedBy = user });
        await db.SaveChangesAsync(ct);
    }

    // ---------- Documents ----------
    public async Task<Document> AddDocumentAsync(int claimId, string fileName, long length, Stream content, string user, CancellationToken ct)
    {
        if (length <= 0) throw new BadRequestException("The file is empty.");
        if (length > MaxFileBytes) throw new BadRequestException("The file is larger than 10 MB.");

        var safeName = Path.GetFileName(fileName); // strips any path the client sent
        var ext = Path.GetExtension(safeName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            throw new BadRequestException("Only .pdf, .png, .jpg, .jpeg and .docx files are allowed.");

        await EnsureClaimExists(claimId, ct);

        // Stored under a generated name, so the client's file name never reaches the file system.
        var relative = Path.Combine(claimId.ToString(), $"{Guid.NewGuid():N}{ext}");
        var full = Path.Combine(UploadRoot, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);

        await using (var fs = File.Create(full))
            await content.CopyToAsync(fs, ct);

        try
        {
            var doc = new Document { ClaimId = claimId, FileName = safeName, ContentType = MimeFor(ext), StoragePath = relative };
            db.Documents.Add(doc);
            db.ClaimEvents.Add(new ClaimEvent { ClaimId = claimId, EventType = EventType.Document, Note = $"Uploaded {safeName}", CreatedBy = user });
            await db.SaveChangesAsync(ct);
            return doc;
        }
        catch
        {
            File.Delete(full); // no orphan file if the database write fails
            throw;
        }
    }

    public async Task<(Stream Stream, string ContentType, string FileName)> OpenDocumentAsync(int claimId, int docId, CancellationToken ct)
    {
        var doc = await db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.Id == docId && d.ClaimId == claimId, ct)
            ?? throw new NotFoundException("Document not found.");

        var root = Path.GetFullPath(UploadRoot) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(UploadRoot, doc.StoragePath));
        if (!full.StartsWith(root, StringComparison.Ordinal) || !File.Exists(full))
            throw new NotFoundException("The file is missing from storage.");

        return (new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read), doc.ContentType, doc.FileName);
    }

    // ---------- Repairers ----------
    public async Task<List<RepairerDto>> ListRepairersAsync(string? market, CancellationToken ct)
    {
        var q = db.Repairers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(market)) q = q.Where(r => r.Market == market);

        return await q.OrderBy(r => r.Name)
            .Select(r => new RepairerDto(r.Id, r.Name, r.Market, r.Contact))
            .ToListAsync(ct);
    }

    public async Task<Claim> AssignRepairerAsync(int claimId, int? repairerId, string rowVersion, string user, CancellationToken ct)
    {
        var claim = await db.Claims.Include(c => c.Policy).FirstOrDefaultAsync(c => c.Id == claimId, ct)
            ?? throw new NotFoundException($"Claim {claimId} not found.");

        Repairer? repairer = null;
        if (repairerId is not null)
        {
            repairer = await db.Repairers.FirstOrDefaultAsync(r => r.Id == repairerId, ct)
                ?? throw new NotFoundException("Repairer not found.");
            if (repairer.Market != claim.Policy.Market)
                throw new BadRequestException($"{repairer.Name} does not operate in {claim.Policy.Market}.");
        }

        byte[] version;
        try { version = Convert.FromBase64String(rowVersion); }
        catch (FormatException) { throw new BadRequestException("Invalid row version."); }

        db.Entry(claim).Property(c => c.RowVersion).OriginalValue = version; // optimistic concurrency, as for status
        claim.RepairerId = repairerId;

        db.ClaimEvents.Add(new ClaimEvent
        {
            ClaimId = claim.Id,
            EventType = EventType.Note,
            Note = repairer is null ? "Repairer unassigned" : $"Repairer assigned: {repairer.Name}",
            CreatedBy = user
        });

        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException("This claim was changed by someone else. Reload and try again.");
        }
        return claim;
    }

    public async Task SendRepairerMessageAsync(int claimId, string? message, string user, CancellationToken ct)
    {
        var text = ValidateText(message, "Message");

        var claim = await db.Claims.AsNoTracking().Include(c => c.Repairer)
            .FirstOrDefaultAsync(c => c.Id == claimId, ct)
            ?? throw new NotFoundException($"Claim {claimId} not found.");

        if (claim.Repairer is null)
            throw new BadRequestException("Assign a repairer before sending a message.");

        // Logged on the timeline only. Real delivery to a partner would be asynchronous (queue + retry).
        db.ClaimEvents.Add(new ClaimEvent
        {
            ClaimId = claimId,
            EventType = EventType.RepairerMessage,
            Note = $"To {claim.Repairer.Name}: {text}",
            CreatedBy = user
        });
        await db.SaveChangesAsync(ct);
    }

    // ---------- Helpers ----------
    private async Task EnsureClaimExists(int claimId, CancellationToken ct)
    {
        if (!await db.Claims.AnyAsync(c => c.Id == claimId, ct))
            throw new NotFoundException($"Claim {claimId} not found.");
    }

    private static string ValidateText(string? value, string label)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) throw new BadRequestException($"{label} cannot be empty.");
        if (text.Length > MaxTextLength) throw new BadRequestException($"{label} must be {MaxTextLength} characters or fewer.");
        return text;
    }

    private static string MimeFor(string ext) => ext switch
    {
        ".pdf" => "application/pdf",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        _ => "application/octet-stream"
    };
}
