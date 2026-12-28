using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WebApi.Data;
using BTLtruc_quan.WebApi.Entities.Bookings;
using BTLtruc_quan.WebApi.Entities.Courts;
using BTLtruc_quan.WebApi.Entities.Users;
using BTLtruc_quan.WebApi.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SharedCourtType = BTLtruc_quan.Shared.Enums.CourtType;

namespace BTLtruc_quan.WebApi.Services.Bookings;

public class BookingService : IBookingService
{
    private const int DefaultDepositPercent = 30;
    private const int HoldMinutes = 15;

    private readonly AppDbContext _dbContext;
    private readonly IHubContext<CourtHub, ICourtHubClient> _hubContext;

    public BookingService(
        AppDbContext dbContext,
        IHubContext<CourtHub, ICourtHubClient> hubContext)
    {
        _dbContext = dbContext;
        _hubContext = hubContext;
    }

    public async Task<ApiResponse<List<BookingDto>>> GetBookingsAsync(
        long branchId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        var bookings = await _dbContext.Bookings
            .Include(b => b.Branch)
            .Include(b => b.Customer)
            .Include(b => b.Payments)
            .Include(b => b.Slots)
                .ThenInclude(s => s.Court)
                    .ThenInclude(c => c.CourtType)
            .Include(b => b.Slots)
                .ThenInclude(s => s.Slot)
            .Where(b => b.BranchId == branchId && b.PlayDate == date)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(cancellationToken);

        return ApiResponse<List<BookingDto>>.Ok(bookings.Select(MapToDto).ToList());
    }

    public async Task<ApiResponse<BookingDto>> GetBookingByIdAsync(
        long bookingId,
        CancellationToken cancellationToken = default)
    {
        var booking = await LoadBookingWithDetailsAsync(bookingId, cancellationToken);
        if (booking == null)
        {
            return ApiResponse<BookingDto>.Fail("Không tìm thấy đơn đặt sân.", 404);
        }

        return ApiResponse<BookingDto>.Ok(MapToDto(booking));
    }

    public async Task<ApiResponse<BookingDto>> CreateBookingAsync(
        CreateBookingRequest request,
        long createdByUserId,
        CancellationToken cancellationToken = default)
    {
        if (request.TimeSlotIds == null || request.TimeSlotIds.Count == 0)
        {
            return ApiResponse<BookingDto>.Fail("Vui lòng chọn ít nhất một ca sân.", 400);
        }

        var court = await _dbContext.Courts
            .Include(c => c.CourtType)
            .Include(c => c.Branch)
            .FirstOrDefaultAsync(c => c.Id == request.CourtId && c.BranchId == request.BranchId, cancellationToken);

        if (court == null)
        {
            return ApiResponse<BookingDto>.Fail("Không tìm thấy sân tại chi nhánh.", 404);
        }

        if (court.Status == CourtStatus.Maintenance)
        {
            return ApiResponse<BookingDto>.Fail("Sân đang bảo trì, không thể đặt.", 400);
        }

        var slotIds = request.TimeSlotIds.Select(id => (long)id).Distinct().ToList();
        var timeSlots = await _dbContext.TimeSlots
            .Where(t => slotIds.Contains(t.Id) && t.BranchId == request.BranchId && t.IsActive)
            .OrderBy(t => t.SlotIndex)
            .ToListAsync(cancellationToken);

        if (timeSlots.Count != slotIds.Count)
        {
            return ApiResponse<BookingDto>.Fail("Một hoặc nhiều ca sân không hợp lệ.", 400);
        }

        var playDate = DateOnly.FromDateTime(request.BookingDate.Date);

        var nowUtc = DateTime.UtcNow;

        // Tự động giải phóng các đơn Holding đã quá hạn 15p trên cùng ca sân (tránh kẹt giữ chỗ khi worker chưa quét)
        var staleHoldSlots = await _dbContext.BookingSlots
            .Include(bs => bs.Booking)
            .Where(bs =>
                bs.CourtId == court.Id &&
                bs.SlotDate == playDate &&
                slotIds.Contains(bs.SlotId) &&
                bs.Status == BookingSlotStatus.Active &&
                bs.Booking.Status == BookingStatus.Holding &&
                bs.Booking.HoldExpiresAt <= nowUtc)
            .ToListAsync(cancellationToken);
        if (staleHoldSlots.Count > 0)
        {
            foreach (var staleSlot in staleHoldSlots)
            {
                staleSlot.Status = BookingSlotStatus.Released;
                staleSlot.Booking.Status = BookingStatus.Expired;
                staleSlot.Booking.CancelType = CancelType.Expired;
                staleSlot.Booking.CancelReason = "Hết hạn giữ chỗ 15 phút";
                staleSlot.Booking.CancelledAt = nowUtc;
            }
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        // Chống trùng slot
        var hasConflict = await _dbContext.BookingSlots
            .Include(bs => bs.Booking)
            .AnyAsync(bs =>
                bs.CourtId == court.Id &&
                bs.SlotDate == playDate &&
                slotIds.Contains(bs.SlotId) &&
                bs.Status == BookingSlotStatus.Active &&
                bs.Booking.Status != BookingStatus.Cancelled &&
                bs.Booking.Status != BookingStatus.Expired &&
                bs.Booking.Status != BookingStatus.NoShow,
                cancellationToken);

        if (hasConflict)
        {
            return ApiResponse<BookingDto>.Fail("Một hoặc nhiều ca sân đã có người đặt hoặc đang được giữ chỗ.", 409);
        }

        var customer = await ResolveCustomerAsync(request, cancellationToken);

        // Tính giá theo PriceRule
        var isHoliday = await _dbContext.Holidays
            .AnyAsync(h => h.HolidayDate == playDate && (h.BranchId == null || h.BranchId == request.BranchId), cancellationToken);
        var dayType = isHoliday || playDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
            ? DayType.Weekend
            : DayType.Weekday;

        var rules = await _dbContext.PriceRules
            .Where(p =>
                p.BranchId == request.BranchId &&
                p.DayType == dayType &&
                p.ValidFrom <= playDate &&
                (p.ValidTo == null || p.ValidTo >= playDate))
            .ToListAsync(cancellationToken);

        decimal slotAmount = 0m;
        var bookingSlots = new List<BookingSlot>();
        foreach (var ts in timeSlots)
        {
            var price = ResolvePrice(rules, court.Id, court.CourtTypeId, ts.SlotType);
            slotAmount += price;
            bookingSlots.Add(new BookingSlot
            {
                CourtId = court.Id,
                SlotId = ts.Id,
                SlotDate = playDate,
                StartAt = DateTime.SpecifyKind(playDate.ToDateTime(ts.StartTime), DateTimeKind.Local).ToUniversalTime(),
                EndAt = DateTime.SpecifyKind(playDate.ToDateTime(ts.EndTime), DateTimeKind.Local).ToUniversalTime(),
                SlotTypeSnapshot = ts.SlotType,
                DayTypeSnapshot = dayType,
                PriceSnapshot = price,
                Status = BookingSlotStatus.Active
            });
        }

        var minTime = timeSlots.Min(t => t.StartTime);
        var maxTime = timeSlots.Max(t => t.EndTime);
        var startAt = DateTime.SpecifyKind(playDate.ToDateTime(minTime), DateTimeKind.Local).ToUniversalTime();
        var endAt = DateTime.SpecifyKind(playDate.ToDateTime(maxTime), DateTimeKind.Local).ToUniversalTime();

        var depositAmount = request.PayFullAtCounter
            ? slotAmount
            : Math.Round(slotAmount * DefaultDepositPercent / 100m, 0);

        var booking = new Booking
        {
            Code = $"BK-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            CustomerId = customer.Id,
            BranchId = request.BranchId,
            Source = request.PayFullAtCounter ? BookingSource.Counter : BookingSource.Online,
            Status = request.PayFullAtCounter ? BookingStatus.Confirmed : BookingStatus.Holding,
            PaymentStatus = request.PayFullAtCounter ? BookingPaymentStatus.Paid : BookingPaymentStatus.Unpaid,
            PlayDate = playDate,
            StartAt = startAt,
            EndAt = endAt,
            SlotAmount = slotAmount,
            TotalAmount = slotAmount,
            DepositPercentSnapshot = request.PayFullAtCounter ? 100 : DefaultDepositPercent,
            DepositAmount = depositAmount,
            PaidAmount = request.PayFullAtCounter ? slotAmount : 0m,
            HoldExpiresAt = DateTime.UtcNow.AddMinutes(HoldMinutes),
            QrSecret = Guid.NewGuid().ToString("N"),
            CreatedByUserId = createdByUserId > 0 ? createdByUserId : customer.Id,
            Note = BuildNoteWithContact(request.CustomerName, request.CustomerPhone, customer.FullName, customer.Phone, request.Notes),
            Slots = bookingSlots
        };

        _dbContext.Bookings.Add(booking);
        await _dbContext.SaveChangesAsync(cancellationToken);

        foreach (var slot in booking.Slots)
        {
            await _hubContext.Clients
                .Group($"branch_{booking.BranchId}")
                .CourtSlotLocked(new SlotStateChangedMessage
                {
                    BranchId = booking.BranchId,
                    CourtId = slot.CourtId,
                    TimeSlotId = slot.SlotId,
                    SlotDate = slot.SlotDate,
                    NewState = request.PayFullAtCounter ? TimeSlotState.Booked : TimeSlotState.Holding,
                    BookingId = booking.Id,
                    BookingCode = booking.Code
                });
        }

        var reloaded = await LoadBookingWithDetailsAsync(booking.Id, cancellationToken);
        return ApiResponse<BookingDto>.Ok(MapToDto(reloaded!), "Tạo đơn đặt sân thành công.");
    }

    public async Task<ApiResponse<BookingDto>> ConfirmDepositAsync(
        long bookingId,
        decimal? paidAmount = null,
        CancellationToken cancellationToken = default)
    {
        var booking = await LoadBookingWithDetailsAsync(bookingId, cancellationToken);
        if (booking == null)
        {
            return ApiResponse<BookingDto>.Fail("Không tìm thấy đơn đặt sân.", 404);
        }

        if (booking.Status != BookingStatus.Holding)
        {
            return ApiResponse<BookingDto>.Fail("Chỉ có thể xác nhận cọc cho đơn đang giữ chỗ.", 400);
        }

        if (booking.HoldExpiresAt != default && booking.HoldExpiresAt < DateTime.UtcNow)
        {
            booking.Status = BookingStatus.Expired;
            booking.CancelType = CancelType.Expired;
            booking.CancelReason = "Quá hạn giữ chỗ 15 phút";
            booking.CancelledAt = DateTime.UtcNow;

            var expiredSlots = booking.Slots.Where(s => s.Status == BookingSlotStatus.Active).ToList();
            foreach (var slot in expiredSlots)
            {
                slot.Status = BookingSlotStatus.Released;
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            foreach (var slot in expiredSlots)
            {
                await _hubContext.Clients
                    .Group($"branch_{booking.BranchId}")
                    .CourtSlotReleased(new SlotStateChangedMessage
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

            return ApiResponse<BookingDto>.Fail("Đơn giữ chỗ đã quá hạn 15 phút.", 400);
        }

        var amount = paidAmount ?? booking.DepositAmount;
        if (amount < booking.DepositAmount)
        {
            return ApiResponse<BookingDto>.Fail($"Số tiền cọc tối thiểu là {booking.DepositAmount:N0} VNĐ (30%).", 400);
        }

        booking.PaidAmount += amount;
        booking.Status = BookingStatus.Confirmed;
        booking.PaymentStatus = booking.PaidAmount >= booking.TotalAmount
            ? BookingPaymentStatus.Paid
            : BookingPaymentStatus.Deposited;

        await _dbContext.SaveChangesAsync(cancellationToken);

        foreach (var slot in booking.Slots.Where(s => s.Status == BookingSlotStatus.Active))
        {
            await _hubContext.Clients
                .Group($"branch_{booking.BranchId}")
                .CourtSlotUpdated(new SlotStateChangedMessage
                {
                    BranchId = booking.BranchId,
                    CourtId = slot.CourtId,
                    TimeSlotId = slot.SlotId,
                    SlotDate = slot.SlotDate,
                    NewState = TimeSlotState.Booked,
                    BookingId = booking.Id,
                    BookingCode = booking.Code
                });
        }

        return ApiResponse<BookingDto>.Ok(MapToDto(booking), "Xác nhận đặt cọc thành công.");
    }

    public async Task<ApiResponse<BookingDto>> CheckInAsync(
        string bookingCodeOrId,
        string? staffName = null,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Bookings
            .Include(b => b.Branch)
            .Include(b => b.Customer)
            .Include(b => b.Payments)
            .Include(b => b.Slots)
                .ThenInclude(s => s.Court)
                    .ThenInclude(c => c.CourtType)
            .Include(b => b.Slots)
                .ThenInclude(s => s.Slot);

        Booking? booking = null;
        if (long.TryParse(bookingCodeOrId, out var numericId))
        {
            booking = await query.FirstOrDefaultAsync(b => b.Id == numericId, cancellationToken);
        }

        booking ??= await query.FirstOrDefaultAsync(
            b => b.Code == bookingCodeOrId || b.QrSecret == bookingCodeOrId,
            cancellationToken);

        if (booking == null)
        {
            return ApiResponse<BookingDto>.Fail("Không tìm thấy đơn đặt sân.", 404);
        }

        if (booking.Status != BookingStatus.Confirmed)
        {
            return ApiResponse<BookingDto>.Fail("Đơn chưa xác nhận cọc hoặc không ở trạng thái sẵn sàng check-in.", 400);
        }

        booking.Status = BookingStatus.CheckedIn;
        booking.CheckedInAt = DateTime.UtcNow;
        booking.CheckedInByName = staffName;
        booking.CheckinMethod = bookingCodeOrId == booking.QrSecret ? CheckinMethod.Qr : CheckinMethod.Code;

        await _dbContext.SaveChangesAsync(cancellationToken);

        foreach (var slot in booking.Slots.Where(s => s.Status == BookingSlotStatus.Active))
        {
            await _hubContext.Clients
                .Group($"branch_{booking.BranchId}")
                .CourtSlotUpdated(new SlotStateChangedMessage
                {
                    BranchId = booking.BranchId,
                    CourtId = slot.CourtId,
                    TimeSlotId = slot.SlotId,
                    SlotDate = slot.SlotDate,
                    NewState = TimeSlotState.InUse,
                    BookingId = booking.Id,
                    BookingCode = booking.Code
                });
        }

        return ApiResponse<BookingDto>.Ok(MapToDto(booking), "Check-in nhận sân thành công.");
    }

    public async Task<ApiResponse<BookingDto>> CancelBookingAsync(
        long bookingId,
        string reason,
        CancelType cancelType = CancelType.Customer,
        CancellationToken cancellationToken = default)
    {
        var booking = await LoadBookingWithDetailsAsync(bookingId, cancellationToken);
        if (booking == null)
        {
            return ApiResponse<BookingDto>.Fail("Không tìm thấy đơn đặt sân.", 404);
        }

        if (booking.Status is not (BookingStatus.Holding or BookingStatus.Confirmed))
        {
            return ApiResponse<BookingDto>.Fail("Chỉ có thể hủy đơn đang giữ chỗ hoặc đã xác nhận cọc.", 400);
        }

        var hoursBeforeStart = (booking.StartAt - DateTime.UtcNow).TotalHours;
        decimal refundAmount = 0m;
        if (booking.PaidAmount > 0 && booking.Status == BookingStatus.Confirmed)
        {
            if (hoursBeforeStart >= 24)
            {
                refundAmount = booking.PaidAmount;
            }
            else if (hoursBeforeStart >= 12)
            {
                refundAmount = Math.Round(booking.PaidAmount * 0.5m, 0);
            }
        }

        booking.Status = BookingStatus.Cancelled;
        booking.CancelType = cancelType;
        booking.CancelReason = reason;
        booking.CancelledAt = DateTime.UtcNow;
        booking.RefundAmount = refundAmount;

        var releasedSlots = new List<BookingSlot>();
        foreach (var slot in booking.Slots.Where(s => s.Status == BookingSlotStatus.Active))
        {
            slot.Status = BookingSlotStatus.Released;
            releasedSlots.Add(slot);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        foreach (var slot in releasedSlots)
        {
            await _hubContext.Clients
                .Group($"branch_{booking.BranchId}")
                .CourtSlotReleased(new SlotStateChangedMessage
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

        return ApiResponse<BookingDto>.Ok(MapToDto(booking), $"Hủy đơn thành công. Hoàn trả: {refundAmount:N0} VNĐ.");
    }

    public async Task<ApiResponse<bool>> ChangeCourtAsync(
        long bookingId,
        long targetCourtId,
        long targetTimeSlotId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        var booking = await LoadBookingWithDetailsAsync(bookingId, cancellationToken);
        if (booking == null)
        {
            return ApiResponse<bool>.Fail("Không tìm thấy đơn đặt sân.", 404);
        }

        if (booking.Status is not (BookingStatus.Holding or BookingStatus.Confirmed))
        {
            return ApiResponse<bool>.Fail("Chỉ có thể đổi sân cho đơn đang giữ chỗ hoặc đã đặt.", 400);
        }

        var targetConflict = await _dbContext.BookingSlots
            .Include(bs => bs.Booking)
            .AnyAsync(bs =>
                bs.CourtId == targetCourtId &&
                bs.SlotId == targetTimeSlotId &&
                bs.SlotDate == booking.PlayDate &&
                bs.BookingId != booking.Id &&
                bs.Status == BookingSlotStatus.Active &&
                bs.Booking.Status != BookingStatus.Cancelled &&
                bs.Booking.Status != BookingStatus.Expired &&
                bs.Booking.Status != BookingStatus.NoShow,
                cancellationToken);

        if (targetConflict)
        {
            return ApiResponse<bool>.Fail("Ô sân đích đã có người đặt.", 409);
        }

        var currentSlot = booking.Slots.FirstOrDefault(s => s.Status == BookingSlotStatus.Active);
        if (currentSlot == null)
        {
            return ApiResponse<bool>.Fail("Đơn không có ca sân đang hoạt động để chuyển.", 400);
        }

        currentSlot.Status = BookingSlotStatus.Moved;
        var newSlot = new BookingSlot
        {
            BookingId = booking.Id,
            CourtId = targetCourtId,
            SlotId = targetTimeSlotId,
            SlotDate = booking.PlayDate,
            StartAt = currentSlot.StartAt != default ? currentSlot.StartAt : booking.StartAt,
            EndAt = currentSlot.EndAt != default ? currentSlot.EndAt : booking.EndAt,
            SlotTypeSnapshot = currentSlot.SlotTypeSnapshot,
            DayTypeSnapshot = currentSlot.DayTypeSnapshot,
            PriceSnapshot = currentSlot.PriceSnapshot,
            Status = BookingSlotStatus.Active
        };
        _dbContext.BookingSlots.Add(newSlot);
        booking.Note = string.IsNullOrWhiteSpace(booking.Note) ? reason : $"{booking.Note} | Đổi sân: {reason}";

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _hubContext.Clients
            .Group($"branch_{booking.BranchId}")
            .CourtSlotReleased(new SlotStateChangedMessage
            {
                BranchId = booking.BranchId,
                CourtId = currentSlot.CourtId,
                TimeSlotId = currentSlot.SlotId,
                SlotDate = currentSlot.SlotDate,
                NewState = TimeSlotState.Available,
                BookingId = booking.Id,
                BookingCode = booking.Code
            });

        await _hubContext.Clients
            .Group($"branch_{booking.BranchId}")
            .CourtSlotLocked(new SlotStateChangedMessage
            {
                BranchId = booking.BranchId,
                CourtId = targetCourtId,
                TimeSlotId = targetTimeSlotId,
                SlotDate = booking.PlayDate,
                NewState = booking.Status == BookingStatus.Holding ? TimeSlotState.Holding : TimeSlotState.Booked,
                BookingId = booking.Id,
                BookingCode = booking.Code
            });

        return ApiResponse<bool>.Ok(true, "Đổi sân thành công.");
    }

    private async Task<User> ResolveCustomerAsync(CreateBookingRequest request, CancellationToken cancellationToken)
    {
        if (request.CustomerId.HasValue)
        {
            var existing = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == request.CustomerId.Value, cancellationToken);
            if (existing != null)
            {
                return existing;
            }
        }

        var phone = request.CustomerPhone?.Trim();
        if (!string.IsNullOrWhiteSpace(phone))
        {
            var byPhone = await _dbContext.Users.FirstOrDefaultAsync(u => u.Phone == phone, cancellationToken);
            if (byPhone != null)
            {
                return byPhone;
            }
        }

        var customerRole = await _dbContext.Roles.FirstOrDefaultAsync(r => r.Code == "CUSTOMER", cancellationToken);
        var walkIn = new User
        {
            FullName = string.IsNullOrWhiteSpace(request.CustomerName) ? "Khách lẻ" : request.CustomerName.Trim(),
            Phone = string.IsNullOrWhiteSpace(phone) ? null : phone,
            RoleId = customerRole?.Id ?? 4L,
            IsWalkIn = true,
            Status = UserStatus.Active
        };
        _dbContext.Users.Add(walkIn);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return walkIn;
    }

    private async Task<Booking?> LoadBookingWithDetailsAsync(long bookingId, CancellationToken cancellationToken)
    {
        return await _dbContext.Bookings
            .Include(b => b.Branch)
            .Include(b => b.Customer)
            .Include(b => b.Payments)
            .Include(b => b.Slots)
                .ThenInclude(s => s.Court)
                    .ThenInclude(c => c.CourtType)
            .Include(b => b.Slots)
                .ThenInclude(s => s.Slot)
            .FirstOrDefaultAsync(b => b.Id == bookingId, cancellationToken);
    }

    private static decimal ResolvePrice(List<PriceRule> rules, long courtId, long courtTypeId, SlotType slotType)
    {
        var rule = rules.FirstOrDefault(r => r.CourtId == courtId && r.SlotType == slotType)
            ?? rules.FirstOrDefault(r => r.CourtId == null && r.CourtTypeId == courtTypeId && r.SlotType == slotType)
            ?? rules.FirstOrDefault(r => r.CourtId == null && r.CourtTypeId == null && r.SlotType == slotType);

        return rule?.Price ?? 0m;
    }

    private static BookingDto MapToDto(Booking booking)
    {
        var latestPaid = booking.Payments?
            .Where(p => p.Status == PaymentTransactionStatus.Success)
            .OrderByDescending(p => p.PaidAt ?? p.CreatedAt)
            .FirstOrDefault();

        PaymentMethod? resolvedMethod = latestPaid?.Method
            ?? (booking.PaidAmount > 0
                ? (booking.Source == BookingSource.Online ? PaymentMethod.Transfer : PaymentMethod.Cash)
                : null);

        string methodLabel = resolvedMethod switch
        {
            PaymentMethod.Cash => "💵 Tiền mặt",
            PaymentMethod.Transfer or PaymentMethod.Gateway => "📱 Chuyển khoản QR",
            PaymentMethod.Card => "💳 Thẻ ngân hàng",
            _ => "⏳ Chưa thanh toán"
        };

        var (contactName, contactPhone, cleanNotes) = ResolveContactInfo(booking);

        return new BookingDto
        {
            Id = (int)booking.Id,
            BookingCode = booking.Code,
            CustomerId = (int)booking.CustomerId,
            CustomerName = contactName,
            CustomerPhone = contactPhone,
            BranchId = (int)booking.BranchId,
            BranchName = booking.Branch?.Name ?? string.Empty,
            TotalAmount = booking.TotalAmount,
            DepositAmount = booking.DepositAmount,
            BookingStatus = booking.Status,
            PaymentStatus = booking.PaymentStatus switch
            {
                BookingPaymentStatus.Paid => PaymentStatus.FullyPaid,
                BookingPaymentStatus.Deposited => PaymentStatus.DepositPaid,
                BookingPaymentStatus.Refunded => PaymentStatus.Refunded,
                _ => PaymentStatus.Unpaid
            },
            PaymentMethod = resolvedMethod,
            PaymentMethodLabel = methodLabel,
            Notes = cleanNotes,
            CreatedAt = booking.CreatedAt,
            ExpiresAt = booking.Status == BookingStatus.Holding ? booking.HoldExpiresAt : null,
            Details = booking.Slots
                .Where(s => s.Status == BookingSlotStatus.Active)
                .Select(s => new BookingDetailDto
                {
                    Id = (int)s.Id,
                    BookingId = (int)s.BookingId,
                    CourtId = (int)s.CourtId,
                    CourtName = s.Court?.Name ?? $"Sân {s.CourtId}",
                    CourtType = SharedCourtType.Football,
                    BookingDate = s.SlotDate.ToDateTime(TimeOnly.MinValue),
                    TimeSlotId = (int)s.SlotId,
                    TimeSlotDisplayName = s.Slot != null
                        ? $"{s.Slot.StartTime:HH:mm} - {s.Slot.EndTime:HH:mm}"
                        : $"Ca {s.SlotId}",
                    Price = s.PriceSnapshot
                }).ToList()
        };
    }

    private static string? BuildNoteWithContact(
        string? typedName,
        string? typedPhone,
        string? accountName,
        string? accountPhone,
        string? rawNotes)
    {
        var cleanNotes = string.IsNullOrWhiteSpace(rawNotes) ? null : rawNotes.Trim();
        var name = typedName?.Trim();
        var phone = typedPhone?.Trim();

        bool hasCustomName = !string.IsNullOrWhiteSpace(name)
            && !string.Equals(name, accountName?.Trim(), StringComparison.OrdinalIgnoreCase);
        bool hasCustomPhone = !string.IsNullOrWhiteSpace(phone)
            && !string.Equals(phone, accountPhone?.Trim(), StringComparison.OrdinalIgnoreCase);

        if (!hasCustomName && !hasCustomPhone)
            return cleanNotes;

        var safeName = (string.IsNullOrWhiteSpace(name) ? accountName ?? string.Empty : name)
            .Replace("|", " ")
            .Replace("]", " ")
            .Trim();
        var safePhone = (string.IsNullOrWhiteSpace(phone) ? accountPhone ?? string.Empty : phone)
            .Replace("|", " ")
            .Replace("]", " ")
            .Trim();

        var prefix = $"[LH:{safeName}|{safePhone}]";
        return string.IsNullOrWhiteSpace(cleanNotes) ? prefix : $"{prefix} {cleanNotes}";
    }

    /// <summary>
    /// Lấy tên và số điện thoại liên hệ thực tế của đơn đặt sân (ưu tiên thông tin khách nhập khi đặt).
    /// </summary>
    public static (string Name, string Phone, string? CleanNotes) ResolveContactInfo(Booking booking)
    {
        var defaultName = booking.Customer?.FullName ?? string.Empty;
        var defaultPhone = booking.Customer?.Phone ?? string.Empty;
        var rawNote = booking.Note;

        if (!string.IsNullOrWhiteSpace(rawNote) && rawNote.StartsWith("[LH:", StringComparison.Ordinal))
        {
            var closeIdx = rawNote.IndexOf(']');
            if (closeIdx > 4)
            {
                var payload = rawNote.Substring(4, closeIdx - 4);
                var parts = payload.Split('|', 2);
                var name = parts.Length > 0 && !string.IsNullOrWhiteSpace(parts[0])
                    ? parts[0].Trim()
                    : defaultName;
                var phone = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1])
                    ? parts[1].Trim()
                    : defaultPhone;
                var remaining = rawNote[(closeIdx + 1)..].Trim();
                return (name, phone, string.IsNullOrWhiteSpace(remaining) ? null : remaining);
            }
        }

        return (defaultName, defaultPhone, rawNote);
    }
}
