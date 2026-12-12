using System.Security.Claims;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.WebApi.Services;
using BTLtruc_quan.WebApi.Services.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BTLtruc_quan.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "ADMIN,BRANCH_MANAGER")]
public class BranchManagementController : ControllerBase
{
    private readonly IBranchManagementService _branchService;
    private readonly IPasswordHasher _passwordHasher;

    public BranchManagementController(IBranchManagementService branchService, IPasswordHasher passwordHasher)
    {
        _branchService = branchService;
        _passwordHasher = passwordHasher;
    }

    private (string Role, int? BranchId, string PerformerName) GetCallerContext()
    {
        string role = User.FindFirst(ClaimTypes.Role)?.Value ?? "BRANCH_MANAGER";
        int? branchId = int.TryParse(User.FindFirst("branch_id")?.Value, out int bId) ? bId : null;
        string name = User.FindFirst(ClaimTypes.Name)?.Value ?? (role == "ADMIN" ? "Quản trị viên" : "Quản lý khu vực");
        return (role, branchId, name);
    }

    private bool IsOutOfManagerScope(int requestedBranchId)
    {
        var (role, branchId, _) = GetCallerContext();
        return string.Equals(role, "BRANCH_MANAGER", StringComparison.OrdinalIgnoreCase)
            && branchId.HasValue
            && requestedBranchId > 0
            && requestedBranchId != branchId.Value;
    }

    // 1. Quản lý Sân
    [HttpGet("courts")]
    public async Task<ActionResult<ApiResponse<List<CourtDto>>>> GetCourts([FromQuery] int branchId, CancellationToken cancellationToken)
    {
        if (IsOutOfManagerScope(branchId)) return StatusCode(403, ApiResponse<List<CourtDto>>.Fail("Quản lý khu vực chỉ được xem sân thuộc khu vực mình."));
        var courts = await _branchService.GetCourtsByBranchAsync(branchId, cancellationToken);
        return Ok(ApiResponse<List<CourtDto>>.Ok(courts));
    }

    [HttpPost("courts")]
    public async Task<ActionResult<ApiResponse<CourtDto>>> CreateCourt([FromBody] CreateCourtRequest request, [FromQuery] string? performerName, CancellationToken cancellationToken)
    {
        if (IsOutOfManagerScope(request.BranchId)) return StatusCode(403, ApiResponse<CourtDto>.Fail("Quản lý khu vực chỉ được tạo sân thuộc khu vực mình."));
        string performer = !string.IsNullOrWhiteSpace(performerName) ? performerName : "Quản lý cơ sở";
        var court = await _branchService.CreateCourtAsync(request, performer, cancellationToken);
        return Ok(ApiResponse<CourtDto>.Ok(court, "Tạo sân thi đấu mới thành công."));
    }

    [HttpPut("courts/{id}")]
    public async Task<ActionResult<ApiResponse<CourtDto>>> UpdateCourt(int id, [FromBody] UpdateCourtRequest request, [FromQuery] string? performerName, CancellationToken cancellationToken)
    {
        string performer = !string.IsNullOrWhiteSpace(performerName) ? performerName : "Quản lý cơ sở";
        var court = await _branchService.UpdateCourtAsync(id, request, performer, cancellationToken);
        return Ok(ApiResponse<CourtDto>.Ok(court, "Cập nhật sân thi đấu thành công."));
    }

    [HttpPut("courts/{id}/maintenance")]
    public async Task<ActionResult<ApiResponse<bool>>> SetMaintenance(int id, [FromQuery] bool isMaintenance, [FromQuery] string? performerName, CancellationToken cancellationToken)
    {
        try
        {
            string? jwtName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? User.Identity?.Name;
            string performer = !string.IsNullOrWhiteSpace(jwtName)
                ? jwtName
                : (!string.IsNullOrWhiteSpace(performerName) ? performerName : "Quản lý cơ sở");
            bool result = await _branchService.SetCourtMaintenanceStatusAsync(id, isMaintenance, performer, cancellationToken);
            return Ok(ApiResponse<bool>.Ok(result, isMaintenance ? "Đã chuyển sân sang trạng thái bảo trì." : "Đã mở lại sân hoạt động."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<bool>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<bool>.Fail($"Lỗi khi đổi trạng thái bảo trì: {ex.Message}"));
        }
    }

    [HttpDelete("courts/{id}")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteCourt(int id, [FromQuery] string? performerName, CancellationToken cancellationToken)
    {
        try
        {
            string? jwtName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? User.Identity?.Name;
            string performer = !string.IsNullOrWhiteSpace(jwtName)
                ? jwtName
                : (!string.IsNullOrWhiteSpace(performerName) ? performerName : "Quản lý cơ sở");
            bool result = await _branchService.SoftDeleteCourtAsync(id, performer, cancellationToken);
            return Ok(ApiResponse<bool>.Ok(result, "Đã xóa mềm sân thi đấu thành công."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<bool>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<bool>.Fail($"Lỗi khi xóa sân: {ex.Message}"));
        }
    }

    // 2. Bảng giá ca sân
    [HttpGet("prices")]
    public async Task<ActionResult<ApiResponse<List<CourtPriceDto>>>> GetPrices([FromQuery] int branchId, CancellationToken cancellationToken)
    {
        var prices = await _branchService.GetPriceRulesAsync(branchId, cancellationToken);
        return Ok(ApiResponse<List<CourtPriceDto>>.Ok(prices));
    }

    [HttpPost("prices")]
    public async Task<ActionResult<ApiResponse<CourtPriceDto>>> SetPrice([FromBody] SetCourtPriceRequest request, [FromQuery] string? performerName, CancellationToken cancellationToken)
    {
        string performer = !string.IsNullOrWhiteSpace(performerName) ? performerName : "Quản lý cơ sở";
        var price = await _branchService.SetCourtPriceAsync(request, performer, cancellationToken);
        return Ok(ApiResponse<CourtPriceDto>.Ok(price, "Thiết lập bảng giá ca sân thành công."));
    }

    // 3. Dịch vụ & Kho
    [HttpGet("services")]
    public async Task<ActionResult<ApiResponse<List<ServiceItemDto>>>> GetServices([FromQuery] int branchId, CancellationToken cancellationToken)
    {
        var services = await _branchService.GetServiceItemsAsync(branchId, cancellationToken);
        return Ok(ApiResponse<List<ServiceItemDto>>.Ok(services));
    }

    [HttpPost("services")]
    public async Task<ActionResult<ApiResponse<ServiceItemDto>>> CreateService([FromBody] CreateServiceItemRequest request, [FromQuery] string? performerName, CancellationToken cancellationToken)
    {
        string performer = !string.IsNullOrWhiteSpace(performerName) ? performerName : "Quản lý cơ sở";
        var service = await _branchService.CreateServiceItemAsync(request, performer, cancellationToken);
        return Ok(ApiResponse<ServiceItemDto>.Ok(service, "Tạo mặt hàng dịch vụ thành công."));
    }

    [HttpPut("services/{id}/stock")]
    public async Task<ActionResult<ApiResponse<bool>>> UpdateStock(int id, [FromQuery] int newStock, [FromQuery] string? performerName, CancellationToken cancellationToken)
    {
        try
        {
            string? jwtName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? User.Identity?.Name;
            string performer = !string.IsNullOrWhiteSpace(jwtName)
                ? jwtName
                : (!string.IsNullOrWhiteSpace(performerName) ? performerName : "Quản lý cơ sở");
            bool result = await _branchService.UpdateStockQuantityAsync(id, newStock, performer, cancellationToken);
            return Ok(ApiResponse<bool>.Ok(result, "Cập nhật tồn kho thành công."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<bool>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<bool>.Fail($"Lỗi khi cập nhật kho: {ex.Message}"));
        }
    }

    // 4. Quản lý Khu vực / Chi nhánh
    [HttpGet("branches")]
    public async Task<ActionResult<ApiResponse<List<BranchDto>>>> GetBranches(CancellationToken cancellationToken)
    {
        var (role, branchId, _) = GetCallerContext();
        var list = await _branchService.GetBranchesAsync(role, branchId, cancellationToken);
        return Ok(ApiResponse<List<BranchDto>>.Ok(list));
    }

    [HttpPost("branches")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ApiResponse<BranchDto>>> CreateBranch([FromBody] CreateBranchRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var (_, _, performer) = GetCallerContext();
            var created = await _branchService.CreateBranchAsync(request, performer, cancellationToken);
            return Ok(ApiResponse<BranchDto>.Ok(created, $"Đã tạo khu vực mới '{created.Name}'."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<BranchDto>.Fail(ex.Message));
        }
    }

    // 5. Quản lý Tài khoản (Admin & BranchManager)
    [HttpGet("accounts")]
    public async Task<ActionResult<ApiResponse<List<ManagedAccountDto>>>> GetManagedAccounts(
        [FromQuery] int? branchId,
        [FromQuery] string? roleFilter,
        CancellationToken cancellationToken)
    {
        var (role, callerBranchId, _) = GetCallerContext();
        var list = await _branchService.GetManagedAccountsAsync(role, callerBranchId, branchId, roleFilter, cancellationToken);
        return Ok(ApiResponse<List<ManagedAccountDto>>.Ok(list));
    }

    [HttpPost("accounts")]
    public async Task<ActionResult<ApiResponse<ManagedAccountDto>>> CreateManagedAccount(
        [FromBody] CreateManagedAccountRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var (role, callerBranchId, performer) = GetCallerContext();
            var created = await _branchService.CreateManagedAccountAsync(request, performer, role, callerBranchId, _passwordHasher, cancellationToken);
            return Ok(ApiResponse<ManagedAccountDto>.Ok(created, $"Đã tạo tài khoản {created.RoleCode} thành công."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<ManagedAccountDto>.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<ManagedAccountDto>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<ManagedAccountDto>.Fail(ex.Message));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<ManagedAccountDto>.Fail(ex.Message));
        }
    }

    [HttpPut("accounts/{id}/toggle-status")]
    public async Task<ActionResult<ApiResponse<bool>>> ToggleAccountStatus(int id, CancellationToken cancellationToken)
    {
        try
        {
            var (role, callerBranchId, performer) = GetCallerContext();
            bool ok = await _branchService.ToggleAccountStatusAsync(id, performer, role, callerBranchId, cancellationToken);
            if (!ok) return NotFound(ApiResponse<bool>.Fail($"Không tìm thấy tài khoản #{id}."));
            return Ok(ApiResponse<bool>.Ok(true, "Đã cập nhật trạng thái tài khoản."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<bool>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<bool>.Fail(ex.Message));
        }
    }

    [HttpDelete("accounts/{id}")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAccount(int id, CancellationToken cancellationToken)
    {
        try
        {
            var (role, callerBranchId, performer) = GetCallerContext();
            bool ok = await _branchService.SoftDeleteAccountAsync(id, performer, role, callerBranchId, cancellationToken);
            if (!ok) return NotFound(ApiResponse<bool>.Fail($"Không tìm thấy tài khoản #{id}."));
            return Ok(ApiResponse<bool>.Ok(true, "Đã xóa mềm tài khoản thành công."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<bool>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<bool>.Fail(ex.Message));
        }
    }

    [HttpPut("branches/{id}/toggle-status")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ApiResponse<bool>>> ToggleBranchStatus(int id, CancellationToken cancellationToken)
    {
        var (_, _, performer) = GetCallerContext();
        bool ok = await _branchService.ToggleBranchStatusAsync(id, performer, cancellationToken);
        if (!ok) return NotFound(ApiResponse<bool>.Fail($"Không tìm thấy chi nhánh #{id}."));
        return Ok(ApiResponse<bool>.Ok(true, "Đã cập nhật trạng thái chi nhánh."));
    }

    [HttpDelete("branches/{id}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteBranch(int id, CancellationToken cancellationToken)
    {
        try
        {
            var (_, _, performer) = GetCallerContext();
            bool ok = await _branchService.SoftDeleteBranchAsync(id, performer, cancellationToken);
            if (!ok) return NotFound(ApiResponse<bool>.Fail($"Không tìm thấy chi nhánh #{id}."));
            return Ok(ApiResponse<bool>.Ok(true, "Đã xóa mềm chi nhánh thành công."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<bool>.Fail(ex.Message));
        }
    }
}

