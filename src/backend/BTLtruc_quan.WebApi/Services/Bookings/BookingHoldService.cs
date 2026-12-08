using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WebApi.Data;
using BTLtruc_quan.WebApi.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace BTLtruc_quan.WebApi.Services.Bookings;

public class BookingHoldService : IBookingHoldService
{
    private const int HoldTimeoutMinutes = 15;
    private readonly AppDbContext _dbContext;
    private readonly IHubContext<CourtHub, ICourtHubClient> _hubContext;

    public BookingHoldService(
        AppDbContext dbContext,
        IHubContext<CourtHub, ICourtHubClient> hubContext)
    {
        _dbContext = dbContext;
        _hubContext = hubContext;
    }

    public async Task<int> ReleaseExpiredHeldBookingsAsync(CancellationToken cancellationToken = default)
    {
        var cutoffUtc = DateTime.UtcNow.AddMinutes(-HoldTimeoutMinutes);

        var expiredBookings = await _dbContext.Bookings
            .Include(b => b.Slots)
            .Where(b => b.Status == BookingStatus.Holding && b.CreatedAt <= cutoffUtc)
            .ToListAsync(cancellationToken);

        if (expiredBookings.Count == 0)
        {
            return 0;
        }

        var messagesToBroadcast = new List<SlotStateChangedMessage>();

        foreach (var booking in expiredBookings)
        {
            booking.Status = BookingStatus.Expired;
            booking.CancelType = CancelType.Expired;
            booking.CancelReason = "Quá hạn giữ chỗ 15 phút";
            booking.CancelledAt = DateTime.UtcNow;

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

        return expiredBookings.Count;
    }
}
