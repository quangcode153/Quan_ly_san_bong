using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WebApi.Data;
using BTLtruc_quan.WebApi.Entities.Bookings;
using BTLtruc_quan.WebApi.Entities.Courts;
using Microsoft.EntityFrameworkCore;
using SharedCourtType = BTLtruc_quan.Shared.Enums.CourtType;

namespace BTLtruc_quan.WebApi.Services.Courts;

public class CourtService : ICourtService
{
    private readonly AppDbContext _dbContext;

    public CourtService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ApiResponse<CourtGridResponseDto>> GetCourtGridAsync(
        long branchId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        var branch = await _dbContext.Branches
            .FirstOrDefaultAsync(b => b.Id == branchId, cancellationToken);

        if (branch == null)
        {
            return ApiResponse<CourtGridResponseDto>.Fail("Không tìm thấy chi nhánh.", 404);
        }

        var courts = await _dbContext.Courts
            .Include(c => c.CourtType)
            .Where(c => c.BranchId == branchId && c.DeletedAt == null)
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);

        var timeSlots = await _dbContext.TimeSlots
            .Where(t => t.BranchId == branchId && t.IsActive)
            .OrderBy(t => t.SlotIndex)
            .ToListAsync(cancellationToken);

        var isHoliday = await _dbContext.Holidays
            .AnyAsync(h => h.HolidayDate == date && (h.BranchId == null || h.BranchId == branchId), cancellationToken);

        var dayType = isHoliday || date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
            ? DayType.Weekend
            : DayType.Weekday;

        var priceRules = await _dbContext.PriceRules
            .Where(p =>
                p.BranchId == branchId &&
                p.DayType == dayType &&
                p.ValidFrom <= date &&
                (p.ValidTo == null || p.ValidTo >= date))
            .ToListAsync(cancellationToken);

        var courtIds = courts.Select(c => c.Id).ToList();
        var nowUtc = DateTime.UtcNow;
        var activeBookingSlots = await _dbContext.BookingSlots
            .Include(bs => bs.Booking)
                .ThenInclude(b => b.Customer)
            .Where(bs =>
                courtIds.Contains(bs.CourtId) &&
                bs.SlotDate == date &&
                bs.Status == BookingSlotStatus.Active &&
                bs.Booking.Status != BookingStatus.Cancelled &&
                bs.Booking.Status != BookingStatus.Expired &&
                bs.Booking.Status != BookingStatus.NoShow &&
                !(bs.Booking.Status == BookingStatus.Holding && bs.Booking.HoldExpiresAt <= nowUtc))
            .ToListAsync(cancellationToken);

        var slotLookup = activeBookingSlots
            .GroupBy(bs => (bs.CourtId, bs.SlotId))
            .ToDictionary(g => g.Key, g => g.First());

        var response = new CourtGridResponseDto
        {
            BranchId = (int)branch.Id,
            BranchName = branch.Name,
            SelectedDate = date.ToDateTime(TimeOnly.MinValue),
            TimeSlots = timeSlots.Select(t => new TimeSlotDto
            {
                Id = (int)t.Id,
                SlotIndex = t.SlotIndex,
                StartTime = t.StartTime.ToTimeSpan(),
                EndTime = t.EndTime.ToTimeSpan(),
                IsPeakHour = t.SlotType == SlotType.Peak
            }).ToList()
        };

        foreach (var court in courts)
        {
            var row = new CourtGridRowDto
            {
                CourtId = (int)court.Id,
                CourtCode = $"S{court.Id}",
                CourtName = court.Name,
                CourtType = MapCourtType(court.CourtType?.Name)
            };

            foreach (var slot in timeSlots)
            {
                var price = ResolveSlotPrice(priceRules, court.Id, court.CourtTypeId, slot.SlotType);
                var cell = new CourtTimeSlotCellDto
                {
                    CourtId = (int)court.Id,
                    TimeSlotId = (int)slot.Id,
                    TimeSlotDisplayName = $"{slot.StartTime:HH:mm} - {slot.EndTime:HH:mm}",
                    BookingDate = date.ToDateTime(TimeOnly.MinValue),
                    Price = price,
                    State = TimeSlotState.Available
                };

                if (court.Status == CourtStatus.Maintenance)
                {
                    cell.State = TimeSlotState.Maintenance;
                }
                else if (slotLookup.TryGetValue((court.Id, slot.Id), out var bookingSlot))
                {
                    var booking = bookingSlot.Booking;
                    var (contactName, contactPhone, _) = BTLtruc_quan.WebApi.Services.Bookings.BookingService.ResolveContactInfo(booking);
                    cell.BookingId = (int)booking.Id;
                    cell.BookingCode = booking.Code;
                    cell.CustomerName = contactName;
                    cell.CustomerPhone = contactPhone;
                    cell.State = MapBookingStatusToSlotState(booking.Status);
                }

                row.Cells.Add(cell);
            }

            response.Rows.Add(row);
        }

        return ApiResponse<CourtGridResponseDto>.Ok(response);
    }

    private static decimal ResolveSlotPrice(
        List<PriceRule> rules,
        long courtId,
        long courtTypeId,
        SlotType slotType)
    {
        var rule = rules.FirstOrDefault(r => r.CourtId == courtId && r.SlotType == slotType)
            ?? rules.FirstOrDefault(r => r.CourtId == null && r.CourtTypeId == courtTypeId && r.SlotType == slotType)
            ?? rules.FirstOrDefault(r => r.CourtId == null && r.CourtTypeId == null && r.SlotType == slotType);

        return rule?.Price ?? 0m;
    }

    private static TimeSlotState MapBookingStatusToSlotState(BookingStatus status) => status switch
    {
        BookingStatus.Holding => TimeSlotState.Holding,
        BookingStatus.Confirmed => TimeSlotState.Booked,
        BookingStatus.CheckedIn => TimeSlotState.InUse,
        BookingStatus.Completed => TimeSlotState.Booked,
        _ => TimeSlotState.Available
    };

    private static SharedCourtType MapCourtType(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return SharedCourtType.Football;
        }

        var lower = name.ToLowerInvariant();
        if (lower.Contains("cầu lông") || lower.Contains("badminton")) return SharedCourtType.Badminton;
        if (lower.Contains("tennis")) return SharedCourtType.Tennis;
        if (lower.Contains("bóng rổ") || lower.Contains("basketball")) return SharedCourtType.Basketball;
        if (lower.Contains("pickleball")) return SharedCourtType.Pickleball;
        return SharedCourtType.Football;
    }
}
