using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.WebApi.Services.Courts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BTLtruc_quan.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CourtsController : ControllerBase
{
    private readonly ICourtService _courtService;

    public CourtsController(ICourtService courtService)
    {
        _courtService = courtService;
    }

    [HttpGet("grid")]
    public async Task<ActionResult<ApiResponse<CourtGridResponseDto>>> GetGrid(
        [FromQuery] long branchId,
        [FromQuery] DateTime? date,
        CancellationToken cancellationToken)
    {
        var targetDate = DateOnly.FromDateTime((date ?? DateTime.Today).Date);
        var result = await _courtService.GetCourtGridAsync(branchId, targetDate, cancellationToken);
        if (!result.Success)
        {
            return result.StatusCode == 404 ? NotFound(result) : BadRequest(result);
        }

        return Ok(result);
    }
}
