using System.Security.Claims;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BTLtruc_quan.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "ADMIN,BRANCH_MANAGER,STAFF")]
public class PosController : ControllerBase
{
    private readonly IPosService _posService;

    public PosController(IPosService posService)
    {
        _posService = posService;
    }

    /// <summary>
    /// Check-in nhận sân tại quầy POS theo mã đơn đặt hoặc SĐT (QT04)
    /// </summary>
    [HttpPost("checkin")]
    public async Task<ActionResult<ApiResponse<PosCheckInResponseDto>>> CheckIn([FromBody] PosCheckInRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _posService.CheckInAsync(request, cancellationToken);
            return Ok(ApiResponse<PosCheckInResponseDto>.Ok(result, "Check-in nhận sân thành công."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<PosCheckInResponseDto>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<PosCheckInResponseDto>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Bán thêm dịch vụ / nước uống / thuê vợt vào đơn đang thi đấu (trừ tồn kho)
    /// </summary>
    [HttpPost("add-service")]
    public async Task<ActionResult<ApiResponse<BookingServiceDetailDto>>> AddService([FromBody] PosAddServiceRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _posService.AddServiceAsync(request, cancellationToken);
            return Ok(ApiResponse<BookingServiceDetailDto>.Ok(result, "Đã thêm dịch vụ thành công."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<BookingServiceDetailDto>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<BookingServiceDetailDto>.Fail(ex.Message));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<BookingServiceDetailDto>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Check-out trả sân, thanh toán số dư còn lại (Pha 2), xuất hóa đơn POS và hoàn tất (QT07)
    /// </summary>
    [HttpPost("checkout")]
    public async Task<ActionResult<ApiResponse<PosCheckoutResponseDto>>> Checkout([FromBody] PosCheckoutRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _posService.CheckoutAsync(request, cancellationToken);
            return Ok(ApiResponse<PosCheckoutResponseDto>.Ok(result, "Thanh toán hóa đơn POS thành công."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<PosCheckoutResponseDto>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<PosCheckoutResponseDto>.Fail($"Lỗi khi thanh toán: {ex.Message}"));
        }
    }

    /// <summary>
    /// Lấy chi tiết đơn đặt phục vụ hiển thị màn hình POS thu ngân
    /// </summary>
    [HttpGet("booking/{id}")]
    public async Task<ActionResult<ApiResponse<BookingDto>>> GetBookingDetails(int id, CancellationToken cancellationToken)
    {
        var result = await _posService.GetPosBookingDetailsAsync(id, cancellationToken);
        if (result == null)
        {
            return NotFound(ApiResponse<BookingDto>.Fail($"Không tìm thấy đơn đặt #{id}."));
        }
        return Ok(ApiResponse<BookingDto>.Ok(result));
    }

    /// <summary>
    /// Lấy danh mục sản phẩm bán tại quầy (Thực phẩm & Dụng cụ)
    /// </summary>
    [HttpGet("products")]
    [Authorize(Roles = "ADMIN,BRANCH_MANAGER,STAFF,CUSTOMER")]
    public async Task<ActionResult<ApiResponse<List<CounterProductDto>>>> GetCounterProducts(
        [FromQuery] int branchId,
        [FromQuery] string? category,
        CancellationToken cancellationToken)
    {
        var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? string.Empty;
        var branchClaim = User.FindFirst("branch_id")?.Value;
        int effectiveBranchId = (role == "BRANCH_MANAGER" || role == "STAFF") && int.TryParse(branchClaim, out int bId) && bId > 0
            ? bId
            : (branchId > 0 ? branchId : 1);

        var products = await _posService.GetCounterProductsAsync(effectiveBranchId, category, cancellationToken);
        return Ok(ApiResponse<List<CounterProductDto>>.Ok(products));
    }

    /// <summary>
    /// Tạo sản phẩm mới tại quầy (Chỉ ADMIN - khởi tạo tồn kho = 0)
    /// </summary>
    [HttpPost("products")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ApiResponse<CounterProductDto>>> CreateCounterProduct(
        [FromBody] CreateCounterProductRequest request,
        [FromQuery] string? performerName,
        CancellationToken cancellationToken)
    {
        try
        {
            string performer = !string.IsNullOrWhiteSpace(performerName) ? performerName : (User.Identity?.Name ?? "Quản trị viên");
            var created = await _posService.CreateCounterProductAsync(request, performer, cancellationToken);
            return Ok(ApiResponse<CounterProductDto>.Ok(created, "Đã tạo sản phẩm mới (tồn kho ban đầu = 0)."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<CounterProductDto>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Quản lý chi nhánh nhập kho bổ sung số lượng cho sản phẩm quầy thuộc chi nhánh mình
    /// </summary>
    [HttpPut("products/{id}/stock")]
    [Authorize(Roles = "BRANCH_MANAGER")]
    public async Task<ActionResult<ApiResponse<CounterProductDto>>> ImportProductStock(
        int id,
        [FromQuery] int addQuantity,
        [FromQuery] string? performerName,
        CancellationToken cancellationToken)
    {
        try
        {
            var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "BRANCH_MANAGER";
            int? branchId = int.TryParse(User.FindFirst("branch_id")?.Value, out int bId) ? bId : null;
            string? jwtName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? User.Identity?.Name;
            string performer = !string.IsNullOrWhiteSpace(jwtName)
                ? jwtName
                : (!string.IsNullOrWhiteSpace(performerName) ? performerName : "Quản lý chi nhánh");
            var updated = await _posService.ImportCounterProductStockAsync(id, addQuantity, performer, role, branchId, cancellationToken);
            return Ok(ApiResponse<CounterProductDto>.Ok(updated, $"Đã nhập kho +{addQuantity} {updated.Unit}."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<CounterProductDto>.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<CounterProductDto>.Fail(ex.Message));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<CounterProductDto>.Fail(ex.Message));
        }
    }

    [HttpPut("products/{id}/toggle-active")]
    [Authorize(Roles = "ADMIN,BRANCH_MANAGER")]
    public async Task<ActionResult<ApiResponse<bool>>> ToggleCounterProductActive(int id, CancellationToken cancellationToken)
    {
        try
        {
            var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "BRANCH_MANAGER";
            int? branchId = int.TryParse(User.FindFirst("branch_id")?.Value, out int bId) ? bId : null;
            string performer = User.Identity?.Name ?? "Quản lý";
            bool ok = await _posService.ToggleCounterProductActiveAsync(id, performer, role, branchId, cancellationToken);
            if (!ok) return NotFound(ApiResponse<bool>.Fail($"Không tìm thấy sản phẩm #{id}."));
            return Ok(ApiResponse<bool>.Ok(true, "Đã cập nhật trạng thái sản phẩm quầy."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<bool>.Fail(ex.Message));
        }
    }

    [HttpDelete("products/{id}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteCounterProduct(int id, CancellationToken cancellationToken)
    {
        string performer = User.Identity?.Name ?? "Quản trị viên";
        bool ok = await _posService.SoftDeleteCounterProductAsync(id, performer, cancellationToken);
        if (!ok) return NotFound(ApiResponse<bool>.Fail($"Không tìm thấy sản phẩm #{id}."));
        return Ok(ApiResponse<bool>.Ok(true, "Đã xóa mềm sản phẩm quầy."));
    }

    /// <summary>
    /// Cập nhật sản phẩm tại quầy (Admin / Quản lý chi nhánh)
    /// </summary>
    [HttpPut("products/{id}")]
    [Authorize(Roles = "ADMIN,BRANCH_MANAGER")]
    public async Task<ActionResult<ApiResponse<CounterProductDto>>> UpdateCounterProduct(
        int id,
        [FromBody] UpdateCounterProductRequest request,
        [FromQuery] string? performerName,
        CancellationToken cancellationToken)
    {
        try
        {
            string performer = !string.IsNullOrWhiteSpace(performerName) ? performerName : "Quản lý cơ sở";
            var updated = await _posService.UpdateCounterProductAsync(id, request, performer, cancellationToken);
            return Ok(ApiResponse<CounterProductDto>.Ok(updated, "Đã cập nhật sản phẩm quầy."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<CounterProductDto>.Fail(ex.Message));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<CounterProductDto>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Chế độ 1: Tính tiền trực tiếp tại quầy (Bán lẻ thực phẩm / dụng cụ, xuất bill riêng)
    /// </summary>
    [HttpPost("counter-sale")]
    [Authorize(Roles = "ADMIN,BRANCH_MANAGER,STAFF")]
    public async Task<ActionResult<ApiResponse<PosCheckoutResponseDto>>> ProcessDirectCounterSale(
        [FromBody] CounterDirectSaleRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _posService.ProcessDirectCounterSaleAsync(request, cancellationToken);
            return Ok(ApiResponse<PosCheckoutResponseDto>.Ok(result, result.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<PosCheckoutResponseDto>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<PosCheckoutResponseDto>.Fail(ex.Message));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<PosCheckoutResponseDto>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Lấy danh sách hóa đơn bán lẻ riêng tại quầy (không gộp với đơn đặt sân)
    /// </summary>
    [HttpGet("direct-invoices")]
    [Authorize(Roles = "ADMIN,BRANCH_MANAGER,STAFF")]
    public async Task<ActionResult<ApiResponse<List<InvoiceDto>>>> GetDirectSaleInvoices(
        [FromQuery] int? branchId,
        [FromQuery] DateTime? date,
        CancellationToken cancellationToken)
    {
        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        long? callerBranchId = long.TryParse(User.FindFirstValue("branchId"), out var bId) ? bId : null;
        var list = await _posService.GetDirectSaleInvoicesAsync(role, (int?)callerBranchId, branchId, date, cancellationToken);
        return Ok(ApiResponse<List<InvoiceDto>>.Ok(list));
    }

    /// <summary>
    /// Chế độ 2: Gộp thực phẩm / dụng cụ vào Bill của đơn đặt sân
    /// </summary>
    [HttpPost("booking-add-products")]
    [Authorize(Roles = "ADMIN,BRANCH_MANAGER,STAFF")]
    public async Task<ActionResult<ApiResponse<List<BookingProductItemDto>>>> AttachProductsToBooking(
        [FromBody] AttachProductsToBookingRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _posService.AttachProductsToBookingAsync(request, cancellationToken);
            return Ok(ApiResponse<List<BookingProductItemDto>>.Ok(result, "Đã gộp sản phẩm vào bill đơn đặt sân."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<List<BookingProductItemDto>>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<List<BookingProductItemDto>>.Fail(ex.Message));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<List<BookingProductItemDto>>.Fail(ex.Message));
        }
    }

    /// <summary>
    /// Lấy danh sách thực phẩm / dụng cụ đã gộp vào đơn đặt sân
    /// </summary>
    [HttpGet("booking/{id}/products")]
    [Authorize(Roles = "ADMIN,BRANCH_MANAGER,STAFF")]
    public async Task<ActionResult<ApiResponse<List<BookingProductItemDto>>>> GetBookingProducts(
        int id,
        CancellationToken cancellationToken)
    {
        var items = await _posService.GetBookingProductsAsync(id, cancellationToken);
        return Ok(ApiResponse<List<BookingProductItemDto>>.Ok(items));
    }

    /// <summary>
    /// Thống kê doanh thu từng mặt hàng quầy, số lượng đã bán (đắt hàng / ế) và dòng tiền
    /// </summary>
    [HttpGet("analytics/products-cashflow")]
    [Authorize(Roles = "ADMIN,BRANCH_MANAGER")]
    public async Task<ActionResult<ApiResponse<CashFlowSummaryDto>>> GetProductAndCashFlowAnalytics(
        [FromQuery] int? branchId,
        [FromQuery] int days = 30,
        CancellationToken cancellationToken = default)
    {
        var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "BRANCH_MANAGER";
        int? callerBranchId = int.TryParse(User.FindFirst("branch_id")?.Value, out int bId) ? bId : null;
        var summary = await _posService.GetProductAndCashFlowAnalyticsAsync(role, callerBranchId, branchId, days, cancellationToken);
        return Ok(ApiResponse<CashFlowSummaryDto>.Ok(summary));
    }

    /// <summary>
    /// Tổng quan Dashboard toàn bộ các chi nhánh hoặc 1 chi nhánh kèm dữ liệu biểu đồ cột - đường (ngày / tháng / quý / năm)
    /// </summary>
    [HttpGet("analytics/dashboard-overview")]
    [Authorize(Roles = "ADMIN,BRANCH_MANAGER,STAFF")]
    public async Task<ActionResult<ApiResponse<DashboardOverviewDto>>> GetDashboardOverview(
        [FromQuery] int? branchId,
        [FromQuery] int days = 7,
        [FromQuery] string groupBy = "day",
        [FromQuery] int? year = null,
        [FromQuery] int? month = null,
        CancellationToken cancellationToken = default)
    {
        var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "STAFF";
        int? callerBranchId = int.TryParse(User.FindFirst("branch_id")?.Value, out int bId) ? bId : null;
        var overview = await _posService.GetDashboardOverviewAsync(role, callerBranchId, branchId, days, groupBy, year, month, cancellationToken);
        return Ok(ApiResponse<DashboardOverviewDto>.Ok(overview));
    }

    /// <summary>
    /// Dữ liệu báo cáo doanh thu hành chính theo tuần / tháng / quý / năm (Admin hoặc Quản lý chi nhánh)
    /// </summary>
    [HttpGet("analytics/revenue-report")]
    [Authorize(Roles = "ADMIN,BRANCH_MANAGER")]
    public async Task<ActionResult<ApiResponse<RevenueReportDto>>> GetRevenueReport(
        [FromQuery] int? branchId,
        [FromQuery] string periodType = "month",
        [FromQuery] int? year = null,
        [FromQuery] int? quarter = null,
        [FromQuery] int? month = null,
        [FromQuery] string? preparedBy = null,
        CancellationToken cancellationToken = default)
    {
        var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "BRANCH_MANAGER";
        int? callerBranchId = int.TryParse(User.FindFirst("branch_id")?.Value, out int bId) ? bId : null;
        var performer = !string.IsNullOrWhiteSpace(preparedBy)
            ? preparedBy
            : (User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? "Quản trị viên Hệ thống");
        var report = await _posService.GetRevenueReportAsync(role, callerBranchId, branchId, periodType, year, quarter, month, performer, cancellationToken);
        return Ok(ApiResponse<RevenueReportDto>.Ok(report));
    }
}

