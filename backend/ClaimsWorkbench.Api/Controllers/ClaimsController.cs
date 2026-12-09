using ClaimsWorkbench.Api.Domain;
using ClaimsWorkbench.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsWorkbench.Api.Controllers;

[ApiController]
[Route("api/claims")]
public class ClaimsController(IClaimService service, IClaimQueryService queries) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int? adjusterId, [FromQuery] ClaimStatus? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await queries.ListAsync(adjusterId, status, page, pageSize, ct));

    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] int? adjusterId, CancellationToken ct)
        => Ok(await queries.SummaryAsync(adjusterId, ct));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        try { return Ok(await queries.GetAsync(id, ct)); }
        catch (NotFoundException ex) { return Problem(ex.Message, statusCode: StatusCodes.Status404NotFound); }
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateStatusRequest req, CancellationToken ct)
    {
        try
        {
            var claim = await service.UpdateStatusAsync(id, req, user: "adjuster", ct);
            return Ok(new
            {
                claim.Id,
                Status = claim.Status.ToString(),
                RowVersion = Convert.ToBase64String(claim.RowVersion),
                claim.UpdatedAt
            });
        }
        catch (NotFoundException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status404NotFound);
        }
        catch (InvalidTransitionException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status409Conflict, title: "Invalid transition");
        }
        catch (ConcurrencyConflictException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status409Conflict, title: "Stale data");
        }
    }
}
