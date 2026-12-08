namespace BTLtruc_quan.WebApi.Services.Bookings;

public interface IBookingNoShowService
{
    Task<int> ProcessNoShowBookingsAsync(CancellationToken cancellationToken = default);
}
