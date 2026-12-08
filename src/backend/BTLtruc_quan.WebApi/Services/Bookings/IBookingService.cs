using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;

namespace BTLtruc_quan.WebApi.Services.Bookings;

public interface IBookingService
{
    Task<ApiResponse<List<BookingDto>>> GetBookingsAsync(long branchId, DateOnly date, CancellationToken cancellationToken = default);
    Task<ApiResponse<BookingDto>> GetBookingByIdAsync(long bookingId, CancellationToken cancellationToken = default);
    Task<ApiResponse<BookingDto>> CreateBookingAsync(CreateBookingRequest request, long createdByUserId, CancellationToken cancellationToken = default);
    Task<ApiResponse<BookingDto>> ConfirmDepositAsync(long bookingId, decimal? paidAmount = null, CancellationToken cancellationToken = default);
    Task<ApiResponse<BookingDto>> CheckInAsync(string bookingCodeOrId, string? staffName = null, CancellationToken cancellationToken = default);
    Task<ApiResponse<BookingDto>> CancelBookingAsync(long bookingId, string reason, CancelType cancelType = CancelType.Customer, CancellationToken cancellationToken = default);
    Task<ApiResponse<bool>> ChangeCourtAsync(long bookingId, long targetCourtId, long targetTimeSlotId, string reason, CancellationToken cancellationToken = default);
}
