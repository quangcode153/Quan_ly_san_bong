using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WebApi.Data;
using BTLtruc_quan.WebApi.Entities.Users;
using BTLtruc_quan.WebApi.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace BTLtruc_quan.WebApi.Services.Bookings;

public class BookingNoShowService : IBookingNoShowService
{
    private const int GracePeriodMinutes = 30;
    private const int NoShowRestrictThreshold = 3;
    private const int RestrictDays = 30;

    private readonly AppDbContext _dbContext;
    private readonly IHubContext<CourtHub, ICourtHubClient> _hubContext;

    public BookingNoShowService(
        AppDbContext dbContext,
        IHubContext<CourtHub, ICourtHubClient> hubContext)
    {
        _dbContext = dbContext;
        _hubContext = hubContext;
    }

    public async Task<int> ProcessNoShowBookingsAsync(CancellationToken cancellationToken = default)
    {
        var cutoffUtc = DateTime.UtcNow.AddMinutes(-GracePeriodMinutes);

        var noShowBookings = await _dbContext.Bookings
            .Include(b => b.Slots)
            .Include(b => b.Customer)
            .Where(b =>
                b.Status == BookingStatus.Confirmed &&
                b.CheckedInAt == null &&
                b.StartAt <= cutoffUtc)
            .ToListAsync(cancellationToken);

        if (noShowBookings.Count == 0)
        {
            return 0;
        }

        var messagesToBroadcast = new List<SlotStateChangedMessage>();

        foreach (var booking in noShowBookings)
        {
            booking.Status = BookingStatus.NoShow;
            booking.CancelType = CancelType.NoShow;
            booking.CancelReason = "Khách không đến nhận sân quá 30 phút";
            booking.CancelledAt = DateTime.UtcNow;

            if (booking.Customer != null)
            {
                booking.Customer.NoShowCount += 1;
                var reachedThreshold = booking.Customer.NoShowCount >= NoShowRestrictThreshold;
                if (reachedThreshold)
                {
                    booking.Customer.BookingRestrictedUntil = DateTime.UtcNow.AddDays(RestrictDays);
                    booking.Customer.RequireFullPrepay = true;
                }

                _dbContext.CustomerViolations.Add(new CustomerViolation
                {
                    UserId = booking.CustomerId,
                    BookingId = booking.Id,
                    Type = CustomerViolationType.NoShow,
                    ActionTaken = reachedThreshold
                        ? CustomerViolationAction.RestrictBooking
                        : CustomerViolationAction.None
                });
            }

            foreach (var slot in booking.Slots.Where(s => s.Status == BookingSlotStatus.Active))
            {
                slot.Status = BookingSlotStatus.Released;
                messagesToBroadcast.Add(new SlotStateChangedMessage
                {
                    BranchId = booking.BranchId,
                    CourtId = slot.CourtId,
                    TimeSlotId = slot.SlotId,
                    SlotDate = slot.SlotDate,
                    NewState = TimeSlotState.Available,
                    BookingId = booking.Id,
                    BookingCode = booking.Code
                });
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        foreach (var msg in messagesToBroadcast)
        {
            await _hubContext.Clients
                .Group($"branch_{msg.BranchId}")
                .CourtSlotReleased(msg);
        }

        return noShowBookings.Count;
    }
}
