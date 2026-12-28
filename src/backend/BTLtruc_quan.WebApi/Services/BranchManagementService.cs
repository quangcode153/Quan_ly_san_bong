using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WebApi.Data;
using BTLtruc_quan.WebApi.Entities.Branches;
using BTLtruc_quan.WebApi.Entities.Courts;
using BTLtruc_quan.WebApi.Entities.Services;
using BTLtruc_quan.WebApi.Entities.Users;
using BTLtruc_quan.WebApi.Services.Security;
using Microsoft.EntityFrameworkCore;

namespace BTLtruc_quan.WebApi.Services;

/// <summary>
/// Hiện thực hóa dịch vụ Quản trị cơ sở Chi nhánh (Sân, Bảng giá ca, Dịch vụ kho)
/// Căn cứ: doc/Đặc tả chức năng - Hệ thống quản lý chuỗi cho thuê sân thể thao.md (QT05, QT11, QT18)
/// </summary>
public class BranchManagementService : IBranchManagementService
{
    private readonly AppDbContext _context;
    private readonly IAuditLogService _auditLogService;

    public BranchManagementService(AppDbContext context, IAuditLogService auditLogService)
    {
        _context = context;
        _auditLogService = auditLogService;
    }

    // =========================================================================
    // 1. QUẢN LÝ SÂN THI ĐẤU
    // =========================================================================

    public async Task<List<CourtDto>> GetCourtsByBranchAsync(int branchId, CancellationToken cancellationToken = default)
    {
        return await _context.Courts
            .Where(c => c.BranchId == branchId && c.DeletedAt == null)
            .OrderBy(c => c.Name)
            .Select(c => new CourtDto
            {
                Id = (int)c.Id,
                BranchId = (int)c.BranchId,
                Code = $"CRT-{c.Id:D3}",
                Name = c.Name,
                CourtType = (BTLtruc_quan.Shared.Enums.CourtType)(int)c.CourtTypeId,
                SurfaceType = "Tiêu chuẩn",
                Status = c.Status,
                Description = c.Description,
                DefaultPricePerHour = 300000m
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<CourtDto> CreateCourtAsync(CreateCourtRequest request, string performerName, CancellationToken cancellationToken = default)
    {
        var court = new Court
        {
            BranchId = request.BranchId,
            Name = request.Name,
            CourtTypeId = (long)(int)request.CourtType,
            Description = request.Description,
            Status = CourtStatus.Active,
            Capacity = 10
        };

        _context.Courts.Add(court);
        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = request.BranchId,
            Action = "CREATE_COURT",
            EntityName = "Court",
            EntityId = court.Id.ToString(),
            OldValue = null,
            NewValue = $"Tạo sân mới {court.Name}",
            Notes = $"Thêm sân thể thao mới tại chi nhánh {request.BranchId}"
        }, cancellationToken);

        return new CourtDto
        {
            Id = (int)court.Id,
            BranchId = (int)court.BranchId,
            Code = string.IsNullOrWhiteSpace(request.Code) ? $"CRT-{court.Id:D3}" : request.Code,
            Name = court.Name,
            CourtType = request.CourtType,
            SurfaceType = request.SurfaceType ?? "Tiêu chuẩn",
            Status = CourtStatus.Active,
            Description = court.Description,
            DefaultPricePerHour = request.DefaultPricePerHour
        };
    }

    public async Task<CourtDto> UpdateCourtAsync(int courtId, UpdateCourtRequest request, string performerName, CancellationToken cancellationToken = default)
    {
        var court = await _context.Courts.FindAsync(new object[] { (long)courtId }, cancellationToken);
        if (court == null || court.DeletedAt != null)
        {
            throw new KeyNotFoundException($"Không tìm thấy sân thể thao ID {courtId}.");
        }

        string oldInfo = $"{court.Name}";
        court.Name = request.Name;
        court.CourtTypeId = (long)(int)request.CourtType;
        court.Status = request.Status;
        court.Description = request.Description;

        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)court.BranchId,
            Action = "UPDATE_COURT",
            EntityName = "Court",
            EntityId = court.Id.ToString(),
            OldValue = oldInfo,
            NewValue = $"{court.Name}",
            Notes = $"Cập nhật thông tin sân #{courtId}"
        }, cancellationToken);

        return new CourtDto
        {
            Id = (int)court.Id,
            BranchId = (int)court.BranchId,
            Code = $"CRT-{court.Id:D3}",
            Name = court.Name,
            CourtType = request.CourtType,
            SurfaceType = request.SurfaceType ?? "Tiêu chuẩn",
            Status = request.Status,
            Description = court.Description,
            DefaultPricePerHour = request.DefaultPricePerHour
        };
    }

    public async Task<bool> SetCourtMaintenanceStatusAsync(int courtId, bool isMaintenance, string performerName, CancellationToken cancellationToken = default)
    {
        var court = await _context.Courts.FindAsync(new object[] { (long)courtId }, cancellationToken);
        if (court == null || court.DeletedAt != null)
        {
            throw new KeyNotFoundException($"Không tìm thấy sân thi đấu ID {courtId}.");
        }

        if (isMaintenance)
        {
            bool hasInPlayBooking = await _context.BookingSlots
                .AnyAsync(bs => bs.CourtId == courtId && 
                                bs.Status == BookingSlotStatus.Active &&
                                bs.Booking.Status == BookingStatus.CheckedIn, cancellationToken);
            if (hasInPlayBooking)
            {
                throw new InvalidOperationException("Không thể khóa bảo trì sân đang có trận đấu diễn ra (CheckedIn).");
            }
        }

        if (isMaintenance)
        {
            bool hasInPlayBooking = await _context.BookingSlots
                .AnyAsync(bs => bs.CourtId == courtId && 
                                bs.Status == BookingSlotStatus.Active &&
                                bs.Booking.Status == BookingStatus.CheckedIn, cancellationToken);
            if (hasInPlayBooking)
            {
                throw new InvalidOperationException("Không thể khóa bảo trì sân đang có trận đấu diễn ra (CheckedIn).");
            }
        }

        var targetStatus = isMaintenance 
            ? CourtStatus.Maintenance 
            : CourtStatus.Active;

        string oldStatus = court.Status.ToString();
        court.Status = targetStatus;

        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)court.BranchId,
            Action = "MAINTENANCE_CHANGE",
            EntityName = "Court",
            EntityId = court.Id.ToString(),
            OldValue = oldStatus,
            NewValue = targetStatus.ToString(),
            Notes = isMaintenance ? "Khóa sân để bảo trì kỹ thuật" : "Mở lại sân hoạt động bình thường"
        }, cancellationToken);

        return true;
    }

    public async Task<bool> SoftDeleteCourtAsync(int courtId, string performerName, CancellationToken cancellationToken = default)
    {
        var court = await _context.Courts.FindAsync(new object[] { (long)courtId }, cancellationToken);
        if (court == null || court.DeletedAt != null)
        {
            throw new KeyNotFoundException($"Không tìm thấy sân thi đấu ID {courtId}.");
        }

        bool hasActiveBookings = await _context.BookingSlots
            .AnyAsync(bs => bs.CourtId == courtId && 
                            bs.Status == BookingSlotStatus.Active &&
                            (bs.Booking.Status == BookingStatus.Confirmed || 
                             bs.Booking.Status == BookingStatus.CheckedIn || 
                             bs.Booking.Status == BookingStatus.Holding), cancellationToken);
        if (hasActiveBookings)
        {
            throw new InvalidOperationException("Không thể xóa sân đang có đơn đặt hiệu lực hoặc đang có khách sử dụng (QT15).");
        }

        // Xóa mềm theo QT11
        court.DeletedAt = DateTime.UtcNow;
        court.Status = CourtStatus.Inactive;

        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)court.BranchId,
            Action = "DELETE_COURT",
            EntityName = "Court",
            EntityId = court.Id.ToString(),
            OldValue = "Active",
            NewValue = "SoftDeleted",
            Notes = $"Xóa mềm sân {court.Name}"
        }, cancellationToken);

        return true;
    }

    // =========================================================================
    // 2. CẤU HÌNH BẢNG GIÁ CA SÂN (QT05)
    // =========================================================================

    public async Task<List<CourtPriceDto>> GetPriceRulesAsync(int branchId, CancellationToken cancellationToken = default)
    {
        var rules = await _context.PriceRules
            .AsNoTracking()
            .Where(p => p.BranchId == branchId)
            .OrderBy(p => p.CourtTypeId)
            .ToListAsync(cancellationToken);

        return rules.Select(p => new CourtPriceDto
        {
            Id = (int)p.Id,
            BranchId = (int)p.BranchId,
            CourtType = (BTLtruc_quan.Shared.Enums.CourtType)(int)(p.CourtTypeId ?? 1),
            TimeSlotId = (int)p.SlotType,
            PricePerHour = p.Price,
            IsPeakHour = p.SlotType == SlotType.Peak
        }).ToList();
    }

    public async Task<CourtPriceDto> SetCourtPriceAsync(SetCourtPriceRequest request, string performerName, CancellationToken cancellationToken = default)
    {
        bool isPeak = request.TimeSlotId >= 12; // Sau 17:00 là giờ cao điểm (QT05)
        var targetSlotType = isPeak ? SlotType.Peak : SlotType.OffPeak;
        var targetDayType = request.SpecificDayOfWeek.HasValue && (request.SpecificDayOfWeek == DayOfWeek.Saturday || request.SpecificDayOfWeek == DayOfWeek.Sunday) 
            ? DayType.Weekend 
            : DayType.Weekday;

        var rule = await _context.PriceRules
            .FirstOrDefaultAsync(p => p.BranchId == request.BranchId && 
                                     p.CourtTypeId == (long)(int)request.CourtType &&
                                     p.SlotType == targetSlotType &&
                                     p.DayType == targetDayType, cancellationToken);

        decimal oldPrice = 0;

        if (rule == null)
        {
            rule = new PriceRule
            {
                BranchId = request.BranchId,
                CourtTypeId = (long)(int)request.CourtType,
                SlotType = targetSlotType,
                DayType = request.SpecificDayOfWeek.HasValue && (request.SpecificDayOfWeek == DayOfWeek.Saturday || request.SpecificDayOfWeek == DayOfWeek.Sunday) 
                    ? DayType.Weekend 
                    : DayType.Weekday,
                Price = request.PricePerHour,
                ValidFrom = DateOnly.FromDateTime(DateTime.Today),
                ValidTo = DateOnly.FromDateTime(DateTime.Today.AddYears(1))
            };
            _context.PriceRules.Add(rule);
        }
        else
        {
            oldPrice = rule.Price;
            rule.Price = request.PricePerHour;
        }

        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = request.BranchId,
            Action = "UPDATE_PRICE",
            EntityName = "PriceRule",
            EntityId = rule.Id.ToString(),
            OldValue = $"{oldPrice:N0}đ",
            NewValue = $"{request.PricePerHour:N0}đ",
            Notes = $"Đổi bảng giá loại sân {request.CourtType} - {(isPeak ? "Giờ cao điểm" : "Giờ thường")}"
        }, cancellationToken);

        return new CourtPriceDto
        {
            Id = (int)rule.Id,
            BranchId = (int)rule.BranchId,
            CourtType = request.CourtType,
            TimeSlotId = request.TimeSlotId,
            PricePerHour = rule.Price,
            IsPeakHour = isPeak
        };
    }

    // =========================================================================
    // 3. QUẢN LÝ DỊCH VỤ & TỒN KHO
    // =========================================================================

    public async Task<List<ServiceItemDto>> GetServiceItemsAsync(int branchId, CancellationToken cancellationToken = default)
    {
        return await _context.Services
            .Where(s => s.BranchId == branchId && s.DeletedAt == null)
            .OrderBy(s => s.Name)
            .Select(s => new ServiceItemDto
            {
                Id = (int)s.Id,
                BranchId = (int)s.BranchId,
                Code = $"SVC-{s.Id:D3}",
                Name = s.Name,
                Price = s.Price,
                Unit = s.Unit,
                StockQuantity = s.StockQty ?? 0,
                IsActive = s.IsActive
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceItemDto> CreateServiceItemAsync(CreateServiceItemRequest request, string performerName, CancellationToken cancellationToken = default)
    {
        var service = new Service
        {
            BranchId = request.BranchId,
            Name = request.Name,
            Unit = request.Unit,
            Price = request.Price,
            StockQty = request.StockQuantity,
            IsActive = true
        };

        _context.Services.Add(service);
        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = request.BranchId,
            Action = "CREATE_SERVICE",
            EntityName = "Service",
            EntityId = service.Id.ToString(),
            OldValue = null,
            NewValue = $"Thêm mặt hàng {service.Name} (Kho: {service.StockQty})",
            Notes = $"Thêm dịch vụ mới tại chi nhánh #{request.BranchId}"
        }, cancellationToken);

        return new ServiceItemDto
        {
            Id = (int)service.Id,
            BranchId = (int)service.BranchId,
            Code = $"SVC-{service.Id:D3}",
            Name = service.Name,
            Price = service.Price,
            Unit = service.Unit,
            StockQuantity = service.StockQty ?? 0,
            IsActive = true
        };
    }

    public async Task<ServiceItemDto> UpdateServiceItemAsync(int serviceItemId, UpdateServiceItemRequest request, string performerName, CancellationToken cancellationToken = default)
    {
        var service = await _context.Services.FindAsync(new object[] { (long)serviceItemId }, cancellationToken);
        if (service == null || service.DeletedAt != null)
        {
            throw new KeyNotFoundException($"Không tìm thấy dịch vụ ID {serviceItemId}.");
        }

        string oldVal = $"{service.Name} - {service.Price:N0}đ (Kho: {service.StockQty})";
        service.Name = request.Name;
        service.Price = request.Price;
        service.Unit = request.Unit;
        service.StockQty = request.StockQuantity;
        service.IsActive = request.IsActive;

        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)service.BranchId,
            Action = "UPDATE_SERVICE",
            EntityName = "Service",
            EntityId = service.Id.ToString(),
            OldValue = oldVal,
            NewValue = $"{service.Name} - {service.Price:N0}đ (Kho: {service.StockQty})",
            Notes = $"Cập nhật dịch vụ #{serviceItemId}"
        }, cancellationToken);

        return new ServiceItemDto
        {
            Id = (int)service.Id,
            BranchId = (int)service.BranchId,
            Code = $"SVC-{service.Id:D3}",
            Name = service.Name,
            Price = service.Price,
            Unit = service.Unit,
            StockQuantity = service.StockQty ?? 0,
            IsActive = service.IsActive
        };
    }

    public async Task<bool> UpdateStockQuantityAsync(int serviceItemId, int newStock, string performerName, CancellationToken cancellationToken = default)
    {
        if (newStock < 0)
        {
            throw new ArgumentException("Số lượng tồn kho không được âm.");
        }

        var service = await _context.Services.FindAsync(new object[] { (long)serviceItemId }, cancellationToken);
        if (service == null || service.DeletedAt != null) return false;

        int oldStock = service.StockQty ?? 0;
        service.StockQty = newStock;

        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)service.BranchId,
            Action = "STOCK_ADJUSTMENT",
            EntityName = "Service",
            EntityId = service.Id.ToString(),
            OldValue = $"Tồn kho cũ: {oldStock}",
            NewValue = $"Tồn kho mới: {newStock}",
            Notes = $"Điều chỉnh tồn kho mặt hàng {service.Name}"
        }, cancellationToken);

        return true;
    }

    // =========================================================================
    // 4. QUẢN LÝ KHU VỰC / CHI NHÁNH
    // =========================================================================

    public async Task<List<BranchDto>> GetBranchesAsync(string callerRole, int? callerBranchId, CancellationToken cancellationToken = default)
    {
        var query = _context.Branches.Where(b => b.DeletedAt == null);
        if (string.Equals(callerRole, "BRANCH_MANAGER", StringComparison.OrdinalIgnoreCase) && callerBranchId.HasValue)
        {
            query = query.Where(b => b.Id == callerBranchId.Value);
        }
        else if (string.Equals(callerRole, "CUSTOMER", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(b => b.Status == BranchStatus.Active);
        }

        var branches = await query.OrderBy(b => b.Id).ToListAsync(cancellationToken);
        var courtCounts = await _context.Courts
            .Where(c => c.DeletedAt == null)
            .GroupBy(c => c.BranchId)
            .Select(g => new { BranchId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BranchId, x => x.Count, cancellationToken);

        return branches.Select(b => new BranchDto
        {
            Id = (int)b.Id,
            Code = $"CN-{b.Id:D2}",
            Name = b.Name,
            Address = b.Address,
            PhoneNumber = b.Phone ?? string.Empty,
            OpenTime = b.OpenTime.ToTimeSpan(),
            CloseTime = b.CloseTime.ToTimeSpan(),
            IsActive = b.Status == BranchStatus.Active,
            TotalCourts = courtCounts.TryGetValue(b.Id, out int cnt) ? cnt : 0,
            CreatedAt = b.CreatedAt
        }).ToList();
    }

    public async Task<BranchDto> CreateBranchAsync(CreateBranchRequest request, string performerName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Tên khu vực / chi nhánh không được để trống.");

        var owner = await _context.Users.OrderBy(u => u.Id).FirstOrDefaultAsync(cancellationToken);
        var branch = new Branch
        {
            OwnerUserId = owner?.Id ?? 1,
            Name = request.Name.Trim(),
            Address = string.IsNullOrWhiteSpace(request.Address) ? "Đang cập nhật" : request.Address.Trim(),
            Phone = string.IsNullOrWhiteSpace(request.PhoneNumber) ? "0900000000" : request.PhoneNumber.Trim(),
            OpenTime = TimeOnly.FromTimeSpan(request.OpenTime),
            CloseTime = TimeOnly.FromTimeSpan(request.CloseTime),
            Status = BranchStatus.Active
        };

        _context.Branches.Add(branch);
        await _context.SaveChangesAsync(cancellationToken);

        // Khởi tạo sẵn 17 khung giờ mặc định (06:00 - 23:00) cho chi nhánh mới
        var slots = new List<TimeSlot>();
        for (int hour = 6; hour < 23; hour++)
        {
            slots.Add(new TimeSlot
            {
                BranchId = branch.Id,
                SlotIndex = hour - 5,
                StartTime = new TimeOnly(hour, 0),
                EndTime = new TimeOnly(hour + 1, 0),
                SlotType = (hour >= 17 && hour <= 20) ? SlotType.Peak : SlotType.OffPeak,
                IsActive = true
            });
        }
        await _context.TimeSlots.AddRangeAsync(slots, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)branch.Id,
            Action = "CREATE_BRANCH",
            EntityName = "Branch",
            EntityId = branch.Id.ToString(),
            NewValue = branch.Name,
            Notes = $"Tạo khu vực / chi nhánh mới: {branch.Name}"
        }, cancellationToken);

        return new BranchDto
        {
            Id = (int)branch.Id,
            Code = $"CN-{branch.Id:D2}",
            Name = branch.Name,
            Address = branch.Address,
            PhoneNumber = branch.Phone,
            OpenTime = branch.OpenTime.ToTimeSpan(),
            CloseTime = branch.CloseTime.ToTimeSpan(),
            IsActive = true,
            TotalCourts = 0,
            CreatedAt = branch.CreatedAt
        };
    }

    // =========================================================================
    // 5. QUẢN LÝ TÀI KHOẢN THEO PHÂN QUYỀN (ADMIN & BRANCH_MANAGER)
    // =========================================================================

    public async Task<List<ManagedAccountDto>> GetManagedAccountsAsync(string callerRole, int? callerBranchId, int? filterBranchId, string? roleFilter, CancellationToken cancellationToken = default)
    {
        bool isManager = string.Equals(callerRole, "BRANCH_MANAGER", StringComparison.OrdinalIgnoreCase);

        var query = _context.Users
            .Include(u => u.Role)
            .Include(u => u.Branch)
            .Where(u => u.DeletedAt == null && u.Role != null);

        if (isManager)
        {
            long mgrBranchId = callerBranchId ?? 1;
            // Quản lý khu vực chỉ được xem: Nhân viên (STAFF) thuộc chi nhánh mình + Khách hàng (CUSTOMER)
            query = query.Where(u =>
                (u.Role.Code == "STAFF" && u.BranchId == mgrBranchId) ||
                u.Role.Code == "CUSTOMER");
        }
        else
        {
            // ADMIN xem toàn bộ (trừ hoặc gồm cả ADMIN) và lọc được theo branchId / roleFilter
            if (filterBranchId.HasValue && filterBranchId.Value > 0)
            {
                query = query.Where(u => u.BranchId == filterBranchId.Value);
            }
        }

        if (!string.IsNullOrWhiteSpace(roleFilter) && !string.Equals(roleFilter, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            string rf = roleFilter.Trim().ToUpperInvariant();
            query = query.Where(u => u.Role.Code == rf);
        }

        return await query
            .OrderBy(u => u.RoleId)
            .ThenByDescending(u => u.CreatedAt)
            .Select(u => new ManagedAccountDto
            {
                Id = (int)u.Id,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                Phone = u.Phone ?? string.Empty,
                RoleCode = u.Role.Code,
                RoleName = u.Role.Name,
                BranchId = u.BranchId.HasValue ? (int)u.BranchId.Value : null,
                BranchName = u.Branch != null ? u.Branch.Name : null,
                Status = u.Status.ToString(),
                CreatedAt = u.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ManagedAccountDto> CreateManagedAccountAsync(CreateManagedAccountRequest request, string performerName, string callerRole, int? callerBranchId, IPasswordHasher passwordHasher, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.FullName))
            throw new ArgumentException("Họ tên không được để trống.");
        if (string.IsNullOrWhiteSpace(request.Email) && string.IsNullOrWhiteSpace(request.Phone))
            throw new ArgumentException("Vui lòng nhập Email hoặc Số điện thoại.");
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 6)
            throw new ArgumentException("Mật khẩu phải có ít nhất 6 ký tự.");

        string targetRole = (request.RoleCode ?? "STAFF").Trim().ToUpperInvariant();
        bool isAdmin = string.Equals(callerRole, "ADMIN", StringComparison.OrdinalIgnoreCase);
        bool isManager = string.Equals(callerRole, "BRANCH_MANAGER", StringComparison.OrdinalIgnoreCase);

        if (isManager)
        {
            if (targetRole != "STAFF")
                throw new UnauthorizedAccessException("Quản lý khu vực chỉ được phép tạo tài khoản Nhân viên (STAFF).");
            if (callerBranchId.HasValue && request.BranchId.HasValue && request.BranchId.Value != callerBranchId.Value)
                throw new UnauthorizedAccessException("Quản lý khu vực chỉ được tạo nhân viên trong khu vực của mình.");
        }
        else if (isAdmin)
        {
            if (targetRole != "BRANCH_MANAGER" && targetRole != "STAFF")
                throw new ArgumentException("Chỉ hỗ trợ tạo tài khoản BRANCH_MANAGER hoặc STAFF.");
        }
        else
        {
            throw new UnauthorizedAccessException("Không có quyền tạo tài khoản.");
        }

        long effectiveBranchId = isManager
            ? (callerBranchId ?? 1)
            : (request.BranchId ?? 0);

        var branch = await _context.Branches.FirstOrDefaultAsync(b => b.Id == effectiveBranchId && b.DeletedAt == null, cancellationToken);
        if (branch == null)
            throw new KeyNotFoundException($"Không tìm thấy khu vực / chi nhánh ID {effectiveBranchId}.");

        string? normalizedEmail = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        string? normalizedPhone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();

        if (normalizedEmail != null && await _context.Users.AnyAsync(u => u.Email == normalizedEmail && u.DeletedAt == null, cancellationToken))
            throw new InvalidOperationException($"Email '{normalizedEmail}' đã tồn tại.");
        if (normalizedPhone != null && await _context.Users.AnyAsync(u => u.Phone == normalizedPhone && u.DeletedAt == null, cancellationToken))
            throw new InvalidOperationException($"SĐT '{normalizedPhone}' đã tồn tại.");

        var roleEntity = await _context.Roles.FirstOrDefaultAsync(r => r.Code == targetRole, cancellationToken);
        long roleId = roleEntity?.Id ?? (targetRole == "BRANCH_MANAGER" ? 2L : 3L);

        var user = new User
        {
            RoleId = roleId,
            BranchId = branch.Id,
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            Phone = normalizedPhone,
            PasswordHash = passwordHasher.HashPassword(request.Password),
            Status = UserStatus.Active
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)branch.Id,
            Action = "CREATE_ACCOUNT",
            EntityName = "User",
            EntityId = user.Id.ToString(),
            NewValue = $"{user.FullName} ({targetRole}) - {branch.Name}"
        }, cancellationToken);

        return new ManagedAccountDto
        {
            Id = (int)user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Phone = user.Phone ?? string.Empty,
            RoleCode = targetRole,
            RoleName = roleEntity?.Name ?? targetRole,
            BranchId = (int)branch.Id,
            BranchName = branch.Name,
            Status = user.Status.ToString(),
            CreatedAt = user.CreatedAt
        };
    }

    public async Task<bool> ToggleAccountStatusAsync(int userId, string performerName, string callerRole, int? callerBranchId, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null, cancellationToken);
        if (user == null) return false;

        if (string.Equals(callerRole, "BRANCH_MANAGER", StringComparison.OrdinalIgnoreCase))
        {
            if (user.Role?.Code != "STAFF" || user.BranchId != callerBranchId)
                throw new UnauthorizedAccessException("Quản lý khu vực chỉ được khóa/mở khóa tài khoản Nhân viên thuộc chi nhánh mình.");
        }

        if (user.Role?.Code == "ADMIN")
            throw new InvalidOperationException("Không thể khóa tài khoản Quản trị viên tối cao.");

        user.Status = user.Status == UserStatus.Active ? UserStatus.Locked : UserStatus.Active;
        user.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)(user.BranchId ?? 1),
            Action = "TOGGLE_ACCOUNT_STATUS",
            EntityName = "User",
            EntityId = user.Id.ToString(),
            NewValue = $"{user.FullName}: {user.Status}"
        }, cancellationToken);

        return true;
    }

    public async Task<bool> SoftDeleteAccountAsync(int userId, string performerName, string callerRole, int? callerBranchId, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null, cancellationToken);
        if (user == null) return false;

        if (user.Role?.Code == "ADMIN")
            throw new InvalidOperationException("Không thể xóa tài khoản Quản trị viên tối cao.");

        if (string.Equals(callerRole, "BRANCH_MANAGER", StringComparison.OrdinalIgnoreCase))
        {
            if (user.Role?.Code != "STAFF" || user.BranchId != callerBranchId)
                throw new UnauthorizedAccessException("Quản lý khu vực chỉ được xóa tài khoản Nhân viên thuộc chi nhánh mình.");
        }

        user.DeletedAt = DateTime.UtcNow;
        user.Status = UserStatus.Locked;
        user.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)(user.BranchId ?? 1),
            Action = "DELETE_ACCOUNT",
            EntityName = "User",
            EntityId = user.Id.ToString(),
            NewValue = $"Đã xóa mềm tài khoản {user.FullName} ({user.Role?.Code})"
        }, cancellationToken);

        return true;
    }

    public async Task<bool> ToggleBranchStatusAsync(int branchId, string performerName, CancellationToken cancellationToken = default)
    {
        var branch = await _context.Branches.FirstOrDefaultAsync(b => b.Id == branchId && b.DeletedAt == null, cancellationToken);
        if (branch == null) return false;

        branch.Status = branch.Status == BranchStatus.Active ? BranchStatus.Locked : BranchStatus.Active;
        branch.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)branch.Id,
            Action = "TOGGLE_BRANCH_STATUS",
            EntityName = "Branch",
            EntityId = branch.Id.ToString(),
            NewValue = $"{branch.Name}: {branch.Status}"
        }, cancellationToken);

        return true;
    }

    public async Task<bool> SoftDeleteBranchAsync(int branchId, string performerName, CancellationToken cancellationToken = default)
    {
        if (branchId == 1)
            throw new InvalidOperationException("Không thể xóa chi nhánh mặc định của hệ thống.");

        var branch = await _context.Branches.FirstOrDefaultAsync(b => b.Id == branchId && b.DeletedAt == null, cancellationToken);
        if (branch == null) return false;

        bool hasActiveBookings = await _context.Bookings.AnyAsync(b =>
            b.BranchId == branchId &&
            (b.Status == BookingStatus.Holding || b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.CheckedIn),
            cancellationToken);
        if (hasActiveBookings)
            throw new InvalidOperationException("Không thể xóa chi nhánh đang có đơn đặt sân hoạt động.");

        branch.DeletedAt = DateTime.UtcNow;
        branch.Status = BranchStatus.Locked;
        branch.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)branch.Id,
            Action = "DELETE_BRANCH",
            EntityName = "Branch",
            EntityId = branch.Id.ToString(),
            NewValue = $"Đã xóa mềm chi nhánh {branch.Name}"
        }, cancellationToken);

        return true;
    }
}
