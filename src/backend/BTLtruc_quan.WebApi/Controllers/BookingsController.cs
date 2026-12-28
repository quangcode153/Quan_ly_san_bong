using System.Security.Claims;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WebApi.Services.Bookings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BTLtruc_quan.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;

    public BookingsController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<BookingDto>>>> GetBookings(
        [FromQuery] long branchId,
        [FromQuery] DateTime? date,
        CancellationToken cancellationToken)
    {
        var targetDate = DateOnly.FromDateTime((date ?? DateTime.Today).Date);
        var result = await _bookingService.GetBookingsAsync(branchId, targetDate, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ApiResponse<BookingDto>>> GetById(long id, CancellationToken cancellationToken)
    {
        var result = await _bookingService.GetBookingByIdAsync(id, cancellationToken);
        if (!result.Success)
        {
            return NotFound(result);
        }

        if (!IsAuthorizedCustomerOwner(result.Data))
        {
            return Forbid();
        }

        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<BookingDto>>> Create(
        [FromBody] CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        long.TryParse(rawId, out var userId);

        var role = User.FindFirstValue(ClaimTypes.Role);
        if (string.Equals(role, "CUSTOMER", StringComparison.OrdinalIgnoreCase) && userId > 0)
        {
            var vnToday = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date);
            if (DateOnly.FromDateTime(request.BookingDate.Date) < vnToday)
            {
                return BadRequest(ApiResponse<BookingDto>.Fail("Không thể đặt sân cho ngày trong quá khứ.", 400));
            }

            // Đảm bảo đơn do Khách tự đặt luôn gắn với tài khoản đang đăng nhập để xác nhận cọc (không bị 403) và hiện trong Lịch sử
            request.CustomerId = (int)userId;
        }

        var result = await _bookingService.CreateBookingAsync(request, userId, cancellationToken);
        if (!result.Success)
        {
            return StatusCode(result.StatusCode, result);
        }

        return Ok(result);
    }

    [HttpPost("{id:long}/confirm-deposit")]
    public async Task<ActionResult<ApiResponse<BookingDto>>> ConfirmDeposit(
        long id,
        [FromBody] ConfirmDepositRequest? request,
        CancellationToken cancellationToken)
    {
        var existing = await _bookingService.GetBookingByIdAsync(id, cancellationToken);
        if (existing.Success && !IsAuthorizedCustomerOwner(existing.Data))
        {
            return Forbid();
        }

        var result = await _bookingService.ConfirmDepositAsync(id, request?.PaidAmount, cancellationToken);
        return result.Success ? Ok(result) : StatusCode(result.StatusCode, result);
    }

    [HttpPost("checkin")]
    [Authorize(Roles = "ADMIN,BRANCH_MANAGER,STAFF")]
    public async Task<ActionResult<ApiResponse<BookingDto>>> CheckIn(
        [FromBody] CheckInRequest request,
        CancellationToken cancellationToken)
    {
        var staffName = User.FindFirstValue(ClaimTypes.Name);
        var result = await _bookingService.CheckInAsync(request.BookingCode, staffName, cancellationToken);
        return result.Success ? Ok(result) : StatusCode(result.StatusCode, result);
    }

    [HttpPost("{id:long}/checkin")]
    [Authorize(Roles = "ADMIN,BRANCH_MANAGER,STAFF")]
    public async Task<ActionResult<ApiResponse<BookingDto>>> CheckInById(
        long id,
        CancellationToken cancellationToken)
    {
        var staffName = User.FindFirstValue(ClaimTypes.Name);
        var result = await _bookingService.CheckInAsync(id.ToString(), staffName, cancellationToken);
        return result.Success ? Ok(result) : StatusCode(result.StatusCode, result);
    }

    [HttpPost("{id:long}/cancel")]
    public async Task<ActionResult<ApiResponse<BookingDto>>> Cancel(
        long id,
        [FromBody] CancelBookingRequest request,
        CancellationToken cancellationToken)
    {
        var existing = await _bookingService.GetBookingByIdAsync(id, cancellationToken);
        if (existing.Success && !IsAuthorizedCustomerOwner(existing.Data))
        {
            return Forbid();
        }

        var role = User.FindFirstValue(ClaimTypes.Role);
        var cancelType = role switch
        {
            "ADMIN" => CancelType.Admin,
            "BRANCH_MANAGER" or "STAFF" => CancelType.Manager,
            _ => CancelType.Customer
        };

        var result = await _bookingService.CancelBookingAsync(id, request.Reason, cancelType, cancellationToken);
        return result.Success ? Ok(result) : StatusCode(result.StatusCode, result);
    }

    private bool IsAuthorizedCustomerOwner(BookingDto? booking)
    {
        if (booking == null) return true;
        var role = User.FindFirstValue(ClaimTypes.Role);
        if (!string.Equals(role, "CUSTOMER", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return long.TryParse(rawId, out var userId) && booking.CustomerId == userId;
    }

    [HttpPost("{id:long}/change-court")]
    [Authorize(Roles = "ADMIN,BRANCH_MANAGER,STAFF")]
    public async Task<ActionResult<ApiResponse<bool>>> ChangeCourt(
        long id,
        [FromBody] ChangeCourtRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _bookingService.ChangeCourtAsync(
            id,
            request.TargetCourtId,
            request.TargetTimeSlotId,
            request.Reason,
            cancellationToken);

        return result.Success ? Ok(result) : StatusCode(result.StatusCode, result);
    }
}

public class ConfirmDepositRequest
{
    public decimal? PaidAmount { get; set; }
}

public class ChangeCourtRequest
{
    public long TargetCourtId { get; set; }
    public long TargetTimeSlotId { get; set; }
    public string Reason { get; set; } = string.Empty;
}
