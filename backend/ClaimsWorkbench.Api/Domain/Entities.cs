namespace ClaimsWorkbench.Api.Domain;

public enum ClaimStatus { New, UnderReview, Approved, Rejected, Settled, Closed }
public enum ClaimType { Motor, Property }
public enum Priority { Low, Medium, High }
public enum EventType { StatusChange, Note, Document, RepairerMessage }

public class Adjuster
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public string Email { get; set; } = default!;
    public List<Claim> Claims { get; set; } = new();
}

public class Policy
{
    public int Id { get; set; }
    public string PolicyNumber { get; set; } = default!;
    public ClaimType Type { get; set; }
    public decimal CoverageLimit { get; set; }
    public string Market { get; set; } = default!;
}

public class Claimant
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public string? Phone { get; set; }
    public string? Email { get; set; }
}

public class Repairer
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public string Market { get; set; } = default!;
    public string? Contact { get; set; }
}

public class Claim
{
    public int Id { get; set; }
    public string ClaimNumber { get; set; } = default!;
    public ClaimType Type { get; set; }
    public ClaimStatus Status { get; set; } = ClaimStatus.New;
    public Priority Priority { get; set; } = Priority.Medium;
    public string Description { get; set; } = default!;
    public DateTime LossDate { get; set; }

    // Outstanding liability exposure
    public decimal ReserveAmount { get; set; }

    public int PolicyId { get; set; }
    public Policy Policy { get; set; } = default!;

    public int ClaimantId { get; set; }
    public Claimant Claimant { get; set; } = default!;

    public int AdjusterId { get; set; }
    public Adjuster Adjuster { get; set; } = default!;

    public int? RepairerId { get; set; }
    public Repairer? Repairer { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Optimistic concurrency token
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public List<ClaimEvent> Events { get; set; } = new();
    public List<Document> Documents { get; set; } = new();
}

public class ClaimEvent
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public Claim Claim { get; set; } = default!;
    public EventType EventType { get; set; }
    public ClaimStatus? FromStatus { get; set; }
    public ClaimStatus? ToStatus { get; set; }
    public string? Note { get; set; }
    public string CreatedBy { get; set; } = default!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Document
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public Claim Claim { get; set; } = default!;
    public string FileName { get; set; } = default!;
    public string ContentType { get; set; } = default!;
    public string StoragePath { get; set; } = default!;
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
