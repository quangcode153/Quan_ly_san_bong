namespace BTLtruc_quan.WebApi.Services.Bookings;

public interface IBookingHoldService
{
    Task<int> ReleaseExpiredHeldBookingsAsync(CancellationToken cancellationToken = default);
}
