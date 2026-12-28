using System.Security.Claims;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.WebApi.Services;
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
    private readonly IBranchManagementService _branchService;

    public CourtsController(ICourtService courtService, IBranchManagementService branchService)
    {
        _courtService = courtService;
        _branchService = branchService;
    }

    [HttpGet("branches")]
    public async Task<ActionResult<ApiResponse<List<BranchDto>>>> GetBranches(CancellationToken cancellationToken)
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? "CUSTOMER";
        int? branchId = int.TryParse(User.FindFirst("branch_id")?.Value, out int bId) ? bId : null;
        var list = await _branchService.GetBranchesAsync(role, branchId, cancellationToken);
        return Ok(ApiResponse<List<BranchDto>>.Ok(list));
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
