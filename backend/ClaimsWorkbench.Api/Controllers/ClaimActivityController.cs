using ClaimsWorkbench.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsWorkbench.Api.Controllers;

[ApiController]
[Route("api")]
public class ClaimActivityController(IClaimActivityService service) : ControllerBase
{
    private const string CurrentUser = "adjuster"; // TODO: replace with the authenticated user

    [HttpPost("claims/{id:int}/notes")]
    public async Task<IActionResult> AddNote(int id, [FromBody] AddNoteRequest req, CancellationToken ct)
    {
        await service.AddNoteAsync(id, req.Note, CurrentUser, ct);
        return NoContent();
    }

    [HttpPost("claims/{id:int}/documents")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Upload(int id, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        var doc = await service.AddDocumentAsync(id, file.FileName, file.Length, stream, CurrentUser, ct);
        return Ok(new { doc.Id, doc.FileName });
    }

    [HttpGet("claims/{id:int}/documents/{docId:int}")]
    public async Task<IActionResult> Download(int id, int docId, CancellationToken ct)
    {
        var (stream, contentType, fileName) = await service.OpenDocumentAsync(id, docId, ct);
        return File(stream, contentType, fileName); // sent as an attachment
    }

    [HttpGet("repairers")]
    public async Task<IActionResult> Repairers([FromQuery] string? market, CancellationToken ct)
        => Ok(await service.ListRepairersAsync(market, ct));

    [HttpPatch("claims/{id:int}/repairer")]
    public async Task<IActionResult> AssignRepairer(int id, [FromBody] AssignRepairerRequest req, CancellationToken ct)
    {
        var claim = await service.AssignRepairerAsync(id, req.RepairerId, req.RowVersion, CurrentUser, ct);
        return Ok(new { claim.Id, claim.RepairerId, RowVersion = Convert.ToBase64String(claim.RowVersion) });
    }

    [HttpPost("claims/{id:int}/repairer-messages")]
    public async Task<IActionResult> MessageRepairer(int id, [FromBody] RepairerMessageRequest req, CancellationToken ct)
    {
        await service.SendRepairerMessageAsync(id, req.Message, CurrentUser, ct);
        return NoContent();
    }
}
