using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Models.Auth;
using Unrolld.Business.Models.Common;
using Unrolld.Business.Models.Reviews;

namespace Unrolld.Controllers;

[ApiController]
[Route("api/reviews")]
[Authorize(Policy = AppPolicies.RequireUser)]
public class ReviewsController(IReviewsService service) : ControllerBase
{
    [HttpPut]
    public async Task<ActionResult<GameSystemReviewResponse>> Upsert(UpsertGameSystemReviewRequest request, CancellationToken ct)
    {
        return await service.UpsertAsync(request, ct);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var deleted = await service.DeleteAsync(id, ct);
        return deleted ? NoContent() : NotFound();
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<GameSystemReviewResponse>>> GetAll([FromQuery] GameSystemReviewQueryRequest request, CancellationToken ct)
    {
        return await service.QueryAsync(request, ct);
    }

    [HttpGet("summaries")]
    public async Task<ActionResult<List<GameSystemRatingSummaryResponse>>> GetSummaries([FromQuery] Guid[] gameSystemIds, CancellationToken ct)
    {
        return await service.GetSummariesAsync(gameSystemIds, ct);
    }
}
