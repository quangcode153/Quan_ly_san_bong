using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WebApi.Data;
using BTLtruc_quan.WebApi.Entities.Bookings;
using BTLtruc_quan.WebApi.Entities.Payments;
using BTLtruc_quan.WebApi.Entities.Services;
using Microsoft.EntityFrameworkCore;

namespace BTLtruc_quan.WebApi.Services;

/// <summary>
/// Hiện thực hóa dịch vụ Thu ngân POS tại quầy (Check-in, Bán dịch vụ, Check-out & In hóa đơn)
/// Căn cứ: doc/specifications/BUSINESS_RULES_AND_STATE_MACHINE.md (QT04, QT07, QT18)
/// </summary>
public class PosService : IPosService
{
    private readonly AppDbContext _context;
    private readonly IAuditLogService _auditLogService;

    public PosService(AppDbContext context, IAuditLogService auditLogService)
    {
        _context = context;
        _auditLogService = auditLogService;
    }

    public async Task<PosCheckInResponseDto> CheckInAsync(PosCheckInRequest request, CancellationToken cancellationToken = default)
    {
        var booking = await _context.Bookings
            .Include(b => b.Customer)
            .Include(b => b.Slots)
                .ThenInclude(s => s.Court)
            .Include(b => b.Slots)
                .ThenInclude(s => s.Slot)
            .FirstOrDefaultAsync(b => b.Code == request.BookingCode || (b.Customer != null && b.Customer.Phone == request.BookingCode), cancellationToken);

        if (booking == null)
        {
            throw new KeyNotFoundException($"Không tìm thấy đơn đặt với mã hoặc SĐT '{request.BookingCode}'.");
        }

        if (booking.Status == BookingStatus.Holding && booking.HoldExpiresAt != default && booking.HoldExpiresAt < DateTime.UtcNow)
        {
            booking.Status = BookingStatus.Expired;
            await _context.SaveChangesAsync(cancellationToken);
            throw new InvalidOperationException($"Đơn đặt đã hết thời gian giữ chỗ (Hết hạn lúc {booking.HoldExpiresAt:HH:mm dd/MM/yyyy}), không thể check-in.");
        }

        if (booking.PlayDate != DateOnly.FromDateTime(DateTime.Today))
        {
            throw new InvalidOperationException($"Không thể check-in đơn đặt của ngày khác (Ngày đặt: {booking.PlayDate:dd/MM/yyyy}, Ngày hiện tại: {DateTime.Today:dd/MM/yyyy}).");
        }

        if (booking.Status == BookingStatus.Holding && booking.HoldExpiresAt != default && booking.HoldExpiresAt < DateTime.UtcNow)
        {
            booking.Status = BookingStatus.Expired;
            await _context.SaveChangesAsync(cancellationToken);
            throw new InvalidOperationException($"Đơn đặt đã hết thời gian giữ chỗ (Hết hạn lúc {booking.HoldExpiresAt:HH:mm dd/MM/yyyy}), không thể check-in.");
        }

        if (booking.PlayDate != DateOnly.FromDateTime(DateTime.Today))
        {
            throw new InvalidOperationException($"Không thể check-in đơn đặt của ngày khác (Ngày đặt: {booking.PlayDate:dd/MM/yyyy}, Ngày hiện tại: {DateTime.Today:dd/MM/yyyy}).");
        }

        if (booking.Status != BookingStatus.Confirmed && booking.Status != BookingStatus.Holding)
        {
            throw new InvalidOperationException($"Đơn đặt đang ở trạng thái '{booking.Status}', không thể thực hiện check-in.");
        }

        string oldStatus = booking.Status.ToString();
        booking.Status = BookingStatus.CheckedIn;
        booking.CheckedInAt = DateTime.UtcNow;
        booking.CheckedInByName = request.PerformerName;
        booking.CheckinMethod = CheckinMethod.Qr;
        if (!string.IsNullOrWhiteSpace(request.StaffNotes))
        {
            booking.Note = string.IsNullOrWhiteSpace(booking.Note) ? request.StaffNotes : $"{booking.Note} | {request.StaffNotes}";
        }

        await _context.SaveChangesAsync(cancellationToken);

        // Ghi Audit Log tự động (QT18)
        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = request.PerformerName,
            BranchId = (int)booking.BranchId,
            Action = "CHECKIN",
            EntityName = "Booking",
            EntityId = booking.Id.ToString(),
            OldValue = oldStatus,
            NewValue = BookingStatus.CheckedIn.ToString(),
            Notes = $"Check-in thành công mã đơn {booking.Code}"
        }, cancellationToken);

        var firstSlot = booking.Slots.FirstOrDefault();
        string timeDisplay = firstSlot != null 
            ? $"{firstSlot.StartAt:HH:mm} - {firstSlot.EndAt:HH:mm}" 
            : $"{booking.StartAt:HH:mm} - {booking.EndAt:HH:mm}";

        return new PosCheckInResponseDto
        {
            BookingId = (int)booking.Id,
            BookingCode = booking.Code,
            CustomerName = booking.Customer?.FullName ?? "Khách vãng lai",
            CustomerPhone = booking.Customer?.Phone ?? string.Empty,
            CourtId = firstSlot != null ? (int)firstSlot.CourtId : 0,
            CourtName = firstSlot?.Court?.Name ?? "Sân thể thao",
            BookingDate = booking.PlayDate.ToDateTime(TimeOnly.MinValue),
            TimeSlotDisplayName = timeDisplay,
            TotalCourtFee = booking.SlotAmount,
            DepositPaid = booking.DepositAmount,
            Status = booking.Status,
            CheckInTime = booking.CheckedInAt.Value
        };
    }

    public async Task<BookingServiceDetailDto> AddServiceAsync(PosAddServiceRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Quantity <= 0)
        {
            throw new ArgumentException("Số lượng dịch vụ phải lớn hơn 0.");
        }

        var booking = await _context.Bookings.FindAsync(new object[] { (long)request.BookingId }, cancellationToken);
        if (booking == null)
        {
            throw new KeyNotFoundException($"Không tìm thấy đơn đặt ID {request.BookingId}.");
        }

        var service = await _context.Services.FindAsync(new object[] { (long)request.ServiceItemId }, cancellationToken);
        if (service == null)
        {
            throw new KeyNotFoundException($"Không tìm thấy dịch vụ/nước uống ID {request.ServiceItemId}.");
        }

        // Kiểm tra tồn kho
        if (service.StockQty.HasValue && service.StockQty.Value < request.Quantity)
        {
            throw new InvalidOperationException($"Số lượng tồn kho không đủ để đáp ứng yêu cầu (Còn: {service.StockQty.Value}, Yêu cầu: {request.Quantity}).");
        }

        // Trừ kho
        if (service.StockQty.HasValue)
        {
            service.StockQty -= request.Quantity;
        }

        decimal lineTotal = service.Price * request.Quantity;

        var bookingService = new BookingService
        {
            BookingId = booking.Id,
            ServiceId = service.Id,
            NameSnapshot = service.Name,
            Quantity = request.Quantity,
            UnitPriceSnapshot = service.Price,
            Amount = lineTotal,
            AddedWhen = ServiceAddedWhen.OnSite,
            AddedByName = request.PerformerName,
            AddedAt = DateTime.UtcNow
        };

        _context.BookingServices.Add(bookingService);

        // Cập nhật tổng tiền đơn đặt
        booking.ServiceAmount += lineTotal;
        booking.TotalAmount = booking.SlotAmount + booking.ServiceAmount - booking.DiscountAmount;

        await _context.SaveChangesAsync(cancellationToken);

        // Ghi Audit Log
        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = request.PerformerName,
            BranchId = (int)booking.BranchId,
            Action = "ADD_SERVICE",
            EntityName = "BookingService",
            EntityId = bookingService.Id.ToString(),
            OldValue = null,
            NewValue = $"Thêm {request.Quantity} {service.Unit} {service.Name} = {lineTotal:N0}đ",
            Notes = $"Thêm dịch vụ vào đơn {booking.Code}"
        }, cancellationToken);

        return new BookingServiceDetailDto
        {
            ServiceItemId = (int)service.Id,
            ServiceItemName = service.Name,
            Unit = service.Unit,
            Quantity = request.Quantity,
            UnitPrice = service.Price
        };
    }

    public async Task<PosCheckoutResponseDto> CheckoutAsync(PosCheckoutRequest request, CancellationToken cancellationToken = default)
    {
        var booking = await _context.Bookings
            .Include(b => b.Customer)
            .Include(b => b.Branch)
            .Include(b => b.Slots)
            .FirstOrDefaultAsync(b => b.Id == request.BookingId, cancellationToken);

        if (booking == null)
        {
            throw new KeyNotFoundException($"Không tìm thấy đơn đặt ID {request.BookingId}.");
        }

        if (booking.Status != BookingStatus.CheckedIn)
        {
            throw new InvalidOperationException($"Chỉ có thể thanh toán đơn đặt đang ở trạng thái Đang đá (CheckedIn). Trạng thái hiện tại: {booking.Status}.");
        }

        // Bổ sung các dịch vụ tại quầy nếu có
        if (request.AdditionalServices != null && request.AdditionalServices.Any())
        {
            foreach (var item in request.AdditionalServices)
            {
                await AddServiceAsync(new PosAddServiceRequest
                {
                    BookingId = request.BookingId,
                    ServiceItemId = item.ServiceItemId,
                    Quantity = item.Quantity,
                    PerformerName = request.PerformerName
                }, cancellationToken);
            }
        }

        // Áp dụng giảm giá
        if (request.DiscountAmount > 0)
        {
            booking.DiscountAmount = request.DiscountAmount;
            booking.TotalAmount = Math.Max(0, booking.SlotAmount + booking.ServiceAmount - booking.DiscountAmount);
        }

        decimal finalBalanceDue = Math.Max(0, booking.TotalAmount - booking.DepositAmount);

        if (request.PaymentMethod == PaymentMethod.Cash && request.CashGiven < finalBalanceDue)
        {
            throw new InvalidOperationException($"Số tiền khách đưa ({request.CashGiven:N0}đ) không đủ để thanh toán phần còn lại ({finalBalanceDue:N0}đ).");
        }

        // Tạo hóa đơn POS (Invoice)
        string invoiceCode = $"INV-{DateTime.UtcNow:yyyyMMdd}-{booking.Id:D4}";

        var bookingServices = await _context.BookingServices
            .Where(bs => bs.BookingId == booking.Id)
            .ToListAsync(cancellationToken);

        var bookingProducts = await _context.BookingProducts
            .Where(bp => bp.BookingId == booking.Id)
            .ToListAsync(cancellationToken);

        decimal supplementAmount = bookingProducts.Sum(bp => bp.Amount);
        string? supplementSummary = bookingProducts.Count > 0
            ? string.Join(", ", bookingProducts.GroupBy(p => p.NameSnapshot).Select(g => $"{g.Key} x{g.Sum(x => x.Quantity)}"))
            : null;
        if (supplementSummary != null && supplementSummary.Length > 500)
        {
            supplementSummary = supplementSummary[..497] + "...";
        }

        var invoice = new Invoice
        {
            BookingId = booking.Id,
            BranchId = booking.BranchId,
            InvoiceNo = invoiceCode,
            SaleMode = "BookingBill",
            CustomerName = booking.Customer?.FullName ?? "Khách đặt sân",
            CustomerPhone = booking.Customer?.Phone,
            PaymentMethod = request.PaymentMethod,
            CourtFee = booking.SlotAmount,
            SupplementAmount = supplementAmount,
            SupplementSummary = supplementSummary,
            DiscountAmount = booking.DiscountAmount,
            TotalAmount = booking.TotalAmount,
            IssuedAt = DateTime.UtcNow,
            IssuedByName = request.PerformerName
        };

        // Chi tiết tiền sân trong hóa đơn
        invoice.Items.Add(new InvoiceItem
        {
            ItemType = InvoiceItemType.Slot,
            Description = $"Tiền thuê sân (Đơn {booking.Code})",
            Quantity = Math.Max(1, booking.Slots.Count),
            UnitPrice = booking.SlotAmount,
            Amount = booking.SlotAmount
        });

        // Chi tiết dịch vụ nếu có
        var serviceDetailsDto = new List<BookingServiceDetailDto>();
        foreach (var bs in bookingServices)
        {
            invoice.Items.Add(new InvoiceItem
            {
                ItemType = InvoiceItemType.Service,
                Description = bs.NameSnapshot,
                Quantity = bs.Quantity,
                UnitPrice = bs.UnitPriceSnapshot,
                Amount = bs.Amount
            });

            serviceDetailsDto.Add(new BookingServiceDetailDto
            {
                ServiceItemId = (int)bs.ServiceId,
                ServiceItemName = bs.NameSnapshot,
                Quantity = bs.Quantity,
                UnitPrice = bs.UnitPriceSnapshot
            });
        }

        // Chi tiết thực phẩm bổ sung & dụng cụ tại quầy gộp theo bill
        foreach (var bp in bookingProducts)
        {
            invoice.Items.Add(new InvoiceItem
            {
                CounterProductId = bp.CounterProductId,
                ItemType = InvoiceItemType.Supplement,
                Description = $"{bp.NameSnapshot} ({bp.CategorySnapshot})",
                Quantity = bp.Quantity,
                UnitPrice = bp.UnitPriceSnapshot,
                Amount = bp.Amount
            });

            serviceDetailsDto.Add(new BookingServiceDetailDto
            {
                ServiceItemId = (int)bp.CounterProductId,
                ServiceItemName = bp.NameSnapshot,
                Unit = bp.UnitSnapshot,
                Quantity = bp.Quantity,
                UnitPrice = bp.UnitPriceSnapshot
            });
        }

        _context.Invoices.Add(invoice);

        // Tạo giao dịch thanh toán Pha 2 (Payment)
        var payment = new Payment
        {
            BookingId = booking.Id,
            Type = PaymentType.Balance,
            Method = request.PaymentMethod,
            Amount = finalBalanceDue,
            Status = PaymentTransactionStatus.Success,
            ReceivedByName = request.PerformerName,
            PaidAt = DateTime.UtcNow,
            Note = request.Notes
        };
        _context.Payments.Add(payment);

        // Cập nhật trạng thái hoàn tất đơn
        booking.Status = BookingStatus.Completed;
        booking.PaymentStatus = BookingPaymentStatus.Paid;
        booking.PaidAmount = booking.DepositAmount + finalBalanceDue;
        booking.CompletedAt = DateTime.UtcNow;

        // Giải phóng slot locks
        var slotIds = booking.Slots.Select(s => s.Id).ToList();
        var locksToRemove = await _context.SlotLocks
            .Where(sl => sl.BookingSlotId.HasValue && slotIds.Contains(sl.BookingSlotId.Value))
            .ToListAsync(cancellationToken);
        if (locksToRemove.Any())
        {
            _context.SlotLocks.RemoveRange(locksToRemove);
        }

        await _context.SaveChangesAsync(cancellationToken);

        // Ghi Audit Log thanh toán POS
        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = request.PerformerName,
            BranchId = (int)booking.BranchId,
            Action = "POS_CHECKOUT",
            EntityName = "Invoice",
            EntityId = invoice.Id.ToString(),
            OldValue = $"Nợ: {finalBalanceDue:N0}đ",
            NewValue = $"Đã thanh toán: {finalBalanceDue:N0}đ qua {request.PaymentMethod}",
            Notes = $"Thanh toán hoàn tất hóa đơn {invoiceCode}"
        }, cancellationToken);

        decimal cashReturn = Math.Max(0, request.CashGiven - finalBalanceDue);

        return new PosCheckoutResponseDto
        {
            Success = true,
            Message = $"Thanh toán thành công hóa đơn {invoiceCode}",
            CashReturn = cashReturn,
            Invoice = new InvoiceDto
            {
                Id = (int)invoice.Id,
                InvoiceCode = invoiceCode,
                BookingId = (int)booking.Id,
                BookingCode = booking.Code,
                BranchId = (int)booking.BranchId,
                BranchName = booking.Branch?.Name ?? string.Empty,
                BranchAddress = booking.Branch != null
                    ? string.Join(", ", new[] { booking.Branch.Address, booking.Branch.District, booking.Branch.City }.Where(s => !string.IsNullOrWhiteSpace(s)))
                    : string.Empty,
                BranchPhone = booking.Branch?.Phone ?? string.Empty,
                CustomerName = booking.Customer?.FullName ?? string.Empty,
                CustomerPhone = booking.Customer?.Phone ?? string.Empty,
                CourtFee = booking.SlotAmount,
                ServiceFee = Math.Max(0, booking.ServiceAmount - supplementAmount),
                SupplementAmount = supplementAmount,
                SupplementSummary = supplementSummary,
                SaleMode = "BookingBill",
                DiscountAmount = booking.DiscountAmount,
                DepositPaid = booking.DepositAmount,
                CashGiven = request.CashGiven,
                PaymentMethod = request.PaymentMethod,
                CashierName = request.PerformerName,
                CreatedAt = invoice.IssuedAt,
                ServiceDetails = serviceDetailsDto
            }
        };
    }

    public async Task<BookingDto?> GetPosBookingDetailsAsync(int bookingId, CancellationToken cancellationToken = default)
    {
        var booking = await _context.Bookings
            .Include(b => b.Customer)
            .Include(b => b.Branch)
            .Include(b => b.Slots)
                .ThenInclude(s => s.Court)
            .Include(b => b.Slots)
                .ThenInclude(s => s.Slot)
            .FirstOrDefaultAsync(b => b.Id == bookingId, cancellationToken);

        if (booking == null) return null;

        return new BookingDto
        {
            Id = (int)booking.Id,
            BookingCode = booking.Code,
            CustomerId = (int)booking.CustomerId,
            CustomerName = booking.Customer?.FullName ?? string.Empty,
            CustomerPhone = booking.Customer?.Phone ?? string.Empty,
            BranchId = (int)booking.BranchId,
            BranchName = booking.Branch?.Name ?? string.Empty,
            TotalAmount = booking.TotalAmount,
            DepositAmount = booking.DepositAmount,
            BookingStatus = booking.Status,
            PaymentStatus = (PaymentStatus)(int)booking.PaymentStatus,
            Notes = booking.Note,
            CreatedAt = booking.CreatedAt,
            Details = booking.Slots.Select(s => new BookingDetailDto
            {
                Id = (int)s.Id,
                BookingId = (int)s.BookingId,
                CourtId = (int)s.CourtId,
                CourtName = s.Court != null ? s.Court.Name : string.Empty,
                CourtType = (BTLtruc_quan.Shared.Enums.CourtType)(int)(s.Court != null ? s.Court.CourtTypeId : 1),
                BookingDate = s.SlotDate.ToDateTime(TimeOnly.MinValue),
                TimeSlotId = (int)s.SlotId,
                TimeSlotDisplayName = $"{s.StartAt:HH:mm} - {s.EndAt:HH:mm}",
                Price = s.PriceSnapshot
            }).ToList()
        };
    }

    public async Task<List<CounterProductDto>> GetCounterProductsAsync(int branchId, string? category = null, CancellationToken cancellationToken = default)
    {
        var query = _context.CounterProducts
            .Where(p => p.BranchId == branchId && p.DeletedAt == null && p.IsActive);

        if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "Tất cả", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(p => p.Category == category);
        }

        return await query
            .OrderBy(p => p.Category)
            .ThenBy(p => p.Name)
            .Select(p => new CounterProductDto
            {
                Id = (int)p.Id,
                BranchId = (int)p.BranchId,
                Code = p.Code,
                Name = p.Name,
                Category = p.Category,
                Unit = p.Unit,
                Price = p.Price,
                StockQuantity = p.StockQty,
                IsActive = p.IsActive
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<CounterProductDto> CreateCounterProductAsync(CreateCounterProductRequest request, string performerName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Tên sản phẩm không được để trống.");
        if (request.Price < 0)
            throw new ArgumentException("Giá sản phẩm không hợp lệ.");
        if (request.StockQuantity < 0)
            throw new ArgumentException("Số lượng tồn kho không hợp lệ.");

        string code = string.IsNullOrWhiteSpace(request.Code)
            ? $"SP-{DateTime.UtcNow:HHmmss}"
            : request.Code.Trim().ToUpperInvariant();

        var entity = new CounterProduct
        {
            BranchId = request.BranchId > 0 ? request.BranchId : 1,
            Code = code,
            Name = request.Name.Trim(),
            Category = string.IsNullOrWhiteSpace(request.Category) ? "Thực phẩm & Đồ uống" : request.Category.Trim(),
            Unit = string.IsNullOrWhiteSpace(request.Unit) ? "Cái" : request.Unit.Trim(),
            Price = request.Price,
            // Quy tắc: Admin tạo sản phẩm ban đầu luôn có tồn kho = 0, Quản lý chi nhánh sẽ nhập kho sau
            StockQty = 0,
            IsActive = true
        };

        _context.CounterProducts.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)entity.BranchId,
            Action = "CREATE_COUNTER_PRODUCT",
            EntityName = "CounterProduct",
            EntityId = entity.Id.ToString(),
            NewValue = $"{entity.Name} ({entity.Price:N0}đ/{entity.Unit})"
        }, cancellationToken);

        return new CounterProductDto
        {
            Id = (int)entity.Id,
            BranchId = (int)entity.BranchId,
            Code = entity.Code,
            Name = entity.Name,
            Category = entity.Category,
            Unit = entity.Unit,
            Price = entity.Price,
            StockQuantity = entity.StockQty,
            IsActive = entity.IsActive
        };
    }

    public async Task<CounterProductDto> UpdateCounterProductAsync(int id, UpdateCounterProductRequest request, string performerName, CancellationToken cancellationToken = default)
    {
        var entity = await _context.CounterProducts.FirstOrDefaultAsync(p => p.Id == id && p.DeletedAt == null, cancellationToken);
        if (entity == null)
            throw new KeyNotFoundException($"Không tìm thấy sản phẩm quầy ID {id}.");

        if (request.Price < 0 || request.StockQuantity < 0)
            throw new ArgumentException("Giá và tồn kho phải >= 0.");

        entity.Name = string.IsNullOrWhiteSpace(request.Name) ? entity.Name : request.Name.Trim();
        entity.Category = string.IsNullOrWhiteSpace(request.Category) ? entity.Category : request.Category.Trim();
        entity.Unit = string.IsNullOrWhiteSpace(request.Unit) ? entity.Unit : request.Unit.Trim();
        entity.Price = request.Price;
        entity.StockQty = request.StockQuantity;
        entity.IsActive = request.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return new CounterProductDto
        {
            Id = (int)entity.Id,
            BranchId = (int)entity.BranchId,
            Code = entity.Code,
            Name = entity.Name,
            Category = entity.Category,
            Unit = entity.Unit,
            Price = entity.Price,
            StockQuantity = entity.StockQty,
            IsActive = entity.IsActive
        };
    }

    public async Task<CounterProductDto> ImportCounterProductStockAsync(int productId, int addQuantity, string performerName, string callerRole, int? callerBranchId, CancellationToken cancellationToken = default)
    {
        if (!string.Equals(callerRole, "BRANCH_MANAGER", StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("Chỉ Quản lý chi nhánh (BRANCH_MANAGER) mới có quyền nhập kho sản phẩm quầy.");
        }
        if (addQuantity <= 0)
        {
            throw new ArgumentException("Số lượng nhập kho phải lớn hơn 0.");
        }

        var entity = await _context.CounterProducts.FirstOrDefaultAsync(p => p.Id == productId && p.DeletedAt == null, cancellationToken);
        if (entity == null)
        {
            throw new KeyNotFoundException($"Không tìm thấy sản phẩm quầy ID {productId}.");
        }

        if (callerBranchId.HasValue && entity.BranchId != callerBranchId.Value)
        {
            throw new UnauthorizedAccessException("Quản lý chi nhánh chỉ được nhập kho cho sản phẩm thuộc chi nhánh mình.");
        }

        int oldStock = entity.StockQty;
        entity.StockQty += addQuantity;
        entity.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)entity.BranchId,
            Action = "IMPORT_COUNTER_STOCK",
            EntityName = "CounterProduct",
            EntityId = entity.Id.ToString(),
            OldValue = $"Tồn cũ: {oldStock}",
            NewValue = $"Nhập +{addQuantity} -> Tồn mới: {entity.StockQty}",
            Notes = $"Nhập kho sản phẩm {entity.Name}"
        }, cancellationToken);

        return new CounterProductDto
        {
            Id = (int)entity.Id,
            BranchId = (int)entity.BranchId,
            Code = entity.Code,
            Name = entity.Name,
            Category = entity.Category,
            Unit = entity.Unit,
            Price = entity.Price,
            StockQuantity = entity.StockQty,
            IsActive = entity.IsActive
        };
    }

    public async Task<bool> ToggleCounterProductActiveAsync(int productId, string performerName, string callerRole, int? callerBranchId, CancellationToken cancellationToken = default)
    {
        var entity = await _context.CounterProducts.FirstOrDefaultAsync(p => p.Id == productId && p.DeletedAt == null, cancellationToken);
        if (entity == null) return false;

        if (string.Equals(callerRole, "BRANCH_MANAGER", StringComparison.OrdinalIgnoreCase) &&
            callerBranchId.HasValue && entity.BranchId != callerBranchId.Value)
        {
            throw new UnauthorizedAccessException("Quản lý khu vực chỉ được tạm khóa sản phẩm thuộc chi nhánh mình.");
        }

        entity.IsActive = !entity.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)entity.BranchId,
            Action = "TOGGLE_COUNTER_PRODUCT",
            EntityName = "CounterProduct",
            EntityId = entity.Id.ToString(),
            NewValue = $"{entity.Name}: IsActive={entity.IsActive}"
        }, cancellationToken);

        return true;
    }

    public async Task<bool> SoftDeleteCounterProductAsync(int productId, string performerName, CancellationToken cancellationToken = default)
    {
        var entity = await _context.CounterProducts.FirstOrDefaultAsync(p => p.Id == productId && p.DeletedAt == null, cancellationToken);
        if (entity == null) return false;

        entity.DeletedAt = DateTime.UtcNow;
        entity.IsActive = false;
        entity.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = performerName,
            BranchId = (int)entity.BranchId,
            Action = "DELETE_COUNTER_PRODUCT",
            EntityName = "CounterProduct",
            EntityId = entity.Id.ToString(),
            NewValue = $"Đã xóa mềm sản phẩm {entity.Name}"
        }, cancellationToken);

        return true;
    }

    public async Task<PosCheckoutResponseDto> ProcessDirectCounterSaleAsync(CounterDirectSaleRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Items == null || request.Items.Count == 0)
            throw new ArgumentException("Vui lòng chọn ít nhất 1 sản phẩm để tính tiền trực tiếp.");

        var productIds = request.Items.Select(i => (long)i.CounterProductId).Distinct().ToList();
        var products = await _context.CounterProducts
            .Where(p => productIds.Contains(p.Id) && p.DeletedAt == null && p.IsActive)
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        decimal subtotal = 0m;
        var summaryParts = new List<string>();
        var detailDtos = new List<BookingServiceDetailDto>();
        var invoiceItems = new List<InvoiceItem>();

        foreach (var item in request.Items)
        {
            if (item.Quantity <= 0)
                throw new ArgumentException("Số lượng sản phẩm phải lớn hơn 0.");

            if (!products.TryGetValue(item.CounterProductId, out var product))
                throw new KeyNotFoundException($"Không tìm thấy sản phẩm quầy ID {item.CounterProductId}.");

            if (product.StockQty < item.Quantity)
                throw new InvalidOperationException($"Sản phẩm '{product.Name}' chỉ còn {product.StockQty} {product.Unit} trong kho.");

            product.StockQty -= item.Quantity;
            decimal lineTotal = product.Price * item.Quantity;
            subtotal += lineTotal;
            summaryParts.Add($"{product.Name} x{item.Quantity}");

            invoiceItems.Add(new InvoiceItem
            {
                CounterProductId = product.Id,
                ItemType = InvoiceItemType.Supplement,
                Description = $"{product.Name} ({product.Category})",
                Quantity = item.Quantity,
                UnitPrice = product.Price,
                Amount = lineTotal
            });

            detailDtos.Add(new BookingServiceDetailDto
            {
                ServiceItemId = (int)product.Id,
                ServiceItemName = product.Name,
                Unit = product.Unit,
                Quantity = item.Quantity,
                UnitPrice = product.Price
            });
        }

        decimal discount = Math.Max(0, request.DiscountAmount);
        decimal totalAmount = Math.Max(0, subtotal - discount);

        if (request.PaymentMethod == PaymentMethod.Cash && request.CashGiven < totalAmount)
        {
            throw new InvalidOperationException($"Số tiền khách đưa ({request.CashGiven:N0}đ) chưa đủ thanh toán ({totalAmount:N0}đ).");
        }

        string summary = string.Join(", ", summaryParts);
        if (summary.Length > 500) summary = summary[..497] + "...";

        int branchId = request.BranchId > 0 ? request.BranchId : 1;
        var branch = await _context.Branches.FindAsync(new object[] { (long)branchId }, cancellationToken);
        string invoiceCode = $"POS-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(10, 99)}";

        var invoice = new Invoice
        {
            BookingId = null,
            BranchId = branchId,
            InvoiceNo = invoiceCode,
            SaleMode = "Direct",
            CustomerName = string.IsNullOrWhiteSpace(request.CustomerName) ? "Khách mua lẻ tại quầy" : request.CustomerName.Trim(),
            CustomerPhone = string.IsNullOrWhiteSpace(request.CustomerPhone) ? null : request.CustomerPhone.Trim(),
            PaymentMethod = request.PaymentMethod,
            CourtFee = 0m,
            SupplementAmount = subtotal,
            SupplementSummary = summary,
            DiscountAmount = discount,
            TotalAmount = totalAmount,
            IssuedAt = DateTime.UtcNow,
            IssuedByName = request.PerformerName,
            Items = invoiceItems
        };

        _context.Invoices.Add(invoice);
        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = request.PerformerName,
            BranchId = branchId,
            Action = "POS_DIRECT_SALE",
            EntityName = "Invoice",
            EntityId = invoice.Id.ToString(),
            NewValue = $"Bán trực tiếp {totalAmount:N0}đ ({summary})",
            Notes = request.Notes
        }, cancellationToken);

        decimal cashGiven = request.PaymentMethod == PaymentMethod.Cash ? request.CashGiven : totalAmount;
        decimal cashReturn = Math.Max(0, cashGiven - totalAmount);

        return new PosCheckoutResponseDto
        {
            Success = true,
            Message = $"Thanh toán trực tiếp thành công hóa đơn {invoiceCode}",
            CashReturn = cashReturn,
            Invoice = new InvoiceDto
            {
                Id = (int)invoice.Id,
                InvoiceCode = invoiceCode,
                BookingId = 0,
                BookingCode = "BÁN LẺ TẠI QUẦY",
                BranchId = branchId,
                BranchName = branch?.Name ?? "Chi nhánh SportChain",
                BranchAddress = branch != null
                    ? string.Join(", ", new[] { branch.Address, branch.District, branch.City }.Where(s => !string.IsNullOrWhiteSpace(s)))
                    : string.Empty,
                BranchPhone = branch?.Phone ?? string.Empty,
                CustomerName = invoice.CustomerName ?? "Khách mua lẻ tại quầy",
                CustomerPhone = invoice.CustomerPhone ?? "---",
                CourtFee = 0m,
                ServiceFee = 0m,
                SupplementAmount = subtotal,
                SupplementSummary = summary,
                SaleMode = "Direct",
                DiscountAmount = discount,
                DepositPaid = 0m,
                CashGiven = cashGiven,
                PaymentMethod = request.PaymentMethod,
                CashierName = request.PerformerName,
                CreatedAt = invoice.IssuedAt,
                ServiceDetails = detailDtos
            }
        };
    }

    public async Task<List<BookingProductItemDto>> AttachProductsToBookingAsync(AttachProductsToBookingRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Items == null || request.Items.Count == 0)
            throw new ArgumentException("Vui lòng chọn ít nhất 1 sản phẩm để gộp vào bill.");

        var booking = await _context.Bookings.FirstOrDefaultAsync(b => b.Id == request.BookingId, cancellationToken);
        if (booking == null)
            throw new KeyNotFoundException($"Không tìm thấy đơn đặt ID {request.BookingId}.");

        if (booking.Status != BookingStatus.CheckedIn && booking.Status != BookingStatus.Confirmed && booking.Status != BookingStatus.Holding)
        {
            throw new InvalidOperationException($"Chỉ có thể gộp sản phẩm vào đơn đang hoạt động (CheckedIn/Confirmed/Holding). Trạng thái hiện tại: {booking.Status}.");
        }

        var productIds = request.Items.Select(i => (long)i.CounterProductId).Distinct().ToList();
        var products = await _context.CounterProducts
            .Where(p => productIds.Contains(p.Id) && p.DeletedAt == null && p.IsActive)
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        decimal addedAmount = 0m;
        var summaryParts = new List<string>();
        var createdRows = new List<BookingProduct>();

        foreach (var item in request.Items)
        {
            if (item.Quantity <= 0)
                throw new ArgumentException("Số lượng sản phẩm phải lớn hơn 0.");

            if (!products.TryGetValue(item.CounterProductId, out var product))
                throw new KeyNotFoundException($"Không tìm thấy sản phẩm quầy ID {item.CounterProductId}.");

            if (product.StockQty < item.Quantity)
                throw new InvalidOperationException($"Sản phẩm '{product.Name}' chỉ còn {product.StockQty} {product.Unit} trong kho.");

            product.StockQty -= item.Quantity;
            decimal lineTotal = product.Price * item.Quantity;
            addedAmount += lineTotal;
            summaryParts.Add($"{product.Name} x{item.Quantity}");

            var bp = new BookingProduct
            {
                BookingId = booking.Id,
                CounterProductId = product.Id,
                NameSnapshot = product.Name,
                CategorySnapshot = product.Category,
                UnitSnapshot = product.Unit,
                Quantity = item.Quantity,
                UnitPriceSnapshot = product.Price,
                Amount = lineTotal,
                AddedByName = request.PerformerName,
                AddedAt = DateTime.UtcNow
            };
            createdRows.Add(bp);
            _context.BookingProducts.Add(bp);
        }

        booking.ServiceAmount += addedAmount;
        booking.TotalAmount = Math.Max(0, booking.SlotAmount + booking.ServiceAmount - booking.DiscountAmount);

        await _context.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new CreateAuditLogRequest
        {
            PerformerName = request.PerformerName,
            BranchId = (int)booking.BranchId,
            Action = "BOOKING_ADD_PRODUCTS",
            EntityName = "Booking",
            EntityId = booking.Id.ToString(),
            NewValue = $"Gộp vào bill {booking.Code}: {string.Join(", ", summaryParts)} (+{addedAmount:N0}đ)"
        }, cancellationToken);

        return await GetBookingProductsAsync(request.BookingId, cancellationToken);
    }

    public async Task<List<BookingProductItemDto>> GetBookingProductsAsync(int bookingId, CancellationToken cancellationToken = default)
    {
        return await _context.BookingProducts
            .Where(bp => bp.BookingId == bookingId)
            .OrderBy(bp => bp.AddedAt)
            .Select(bp => new BookingProductItemDto
            {
                Id = (int)bp.Id,
                CounterProductId = (int)bp.CounterProductId,
                ProductName = bp.NameSnapshot,
                Category = bp.CategorySnapshot,
                Unit = bp.UnitSnapshot,
                Quantity = bp.Quantity,
                UnitPrice = bp.UnitPriceSnapshot,
                Amount = bp.Amount,
                AddedByName = bp.AddedByName,
                AddedAt = bp.AddedAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<CashFlowSummaryDto> GetProductAndCashFlowAnalyticsAsync(string callerRole, int? callerBranchId, int? requestedBranchId, int days = 30, CancellationToken cancellationToken = default)
    {
        bool isManager = string.Equals(callerRole, "BRANCH_MANAGER", StringComparison.OrdinalIgnoreCase);
        long? effectiveBranchId = isManager
            ? (callerBranchId ?? 1)
            : (requestedBranchId.HasValue && requestedBranchId.Value > 0 ? requestedBranchId.Value : null);

        DateTime? cutoff = days > 0 ? DateTime.UtcNow.AddDays(-days) : null;

        var invoicesQuery = _context.Invoices.AsQueryable();
        if (effectiveBranchId.HasValue)
            invoicesQuery = invoicesQuery.Where(i => i.BranchId == effectiveBranchId.Value);
        if (cutoff.HasValue)
            invoicesQuery = invoicesQuery.Where(i => i.IssuedAt >= cutoff.Value);

        var invoices = await invoicesQuery
            .Include(i => i.Items)
            .ToListAsync(cancellationToken);

        var productsQuery = _context.CounterProducts.Where(p => p.DeletedAt == null);
        if (effectiveBranchId.HasValue)
            productsQuery = productsQuery.Where(p => p.BranchId == effectiveBranchId.Value);

        var products = await productsQuery.OrderBy(p => p.Category).ThenBy(p => p.Name).ToListAsync(cancellationToken);
        var branchNames = await _context.Branches
            .Where(b => b.DeletedAt == null)
            .ToDictionaryAsync(b => b.Id, b => b.Name, cancellationToken);

        var soldStats = invoices
            .SelectMany(i => i.Items)
            .Where(ii => ii.ItemType == InvoiceItemType.Supplement && ii.CounterProductId.HasValue)
            .GroupBy(ii => ii.CounterProductId!.Value)
            .ToDictionary(
                g => g.Key,
                g => (Qty: g.Sum(x => x.Quantity), Revenue: g.Sum(x => x.Amount)));

        var breakdown = products.Select(p =>
        {
            var stat = soldStats.TryGetValue(p.Id, out var s) ? s : (Qty: 0, Revenue: 0m);
            string status = p.StockQty <= 0
                ? "❌ Hết hàng"
                : (stat.Qty >= 10 ? "🔥 Đắt hàng" : (stat.Qty >= 3 ? "✅ Bán ổn định" : "⚠️ Bán chậm / Ế"));

            return new CounterProductAnalyticsDto
            {
                ProductId = (int)p.Id,
                BranchId = (int)p.BranchId,
                BranchName = branchNames.TryGetValue(p.BranchId, out var bName) ? bName : $"CN #{p.BranchId}",
                Code = p.Code,
                Name = p.Name,
                Category = p.Category,
                Unit = p.Unit,
                Price = p.Price,
                StockQuantity = p.StockQty,
                TotalSoldQty = stat.Qty,
                TotalRevenue = stat.Revenue,
                SalesStatus = status
            };
        })
        .OrderByDescending(x => x.TotalSoldQty)
        .ThenByDescending(x => x.TotalRevenue)
        .ThenBy(x => x.Name)
        .ToList();

        return new CashFlowSummaryDto
        {
            TotalCourtRevenue = invoices.Sum(i => i.CourtFee),
            TotalProductRevenue = invoices.Sum(i => i.SupplementAmount),
            TotalDiscount = invoices.Sum(i => i.DiscountAmount),
            NetTotalRevenue = invoices.Sum(i => i.TotalAmount),
            CashAmount = invoices.Where(i => i.PaymentMethod == PaymentMethod.Cash).Sum(i => i.TotalAmount),
            TransferAmount = invoices.Where(i => i.PaymentMethod != PaymentMethod.Cash).Sum(i => i.TotalAmount),
            DirectSaleCount = invoices.Count(i => string.Equals(i.SaleMode, "Direct", StringComparison.OrdinalIgnoreCase)),
            BookingBillCount = invoices.Count(i => !string.Equals(i.SaleMode, "Direct", StringComparison.OrdinalIgnoreCase)),
            ProductBreakdown = breakdown
        };
    }

    public async Task<DashboardOverviewDto> GetDashboardOverviewAsync(string callerRole, int? callerBranchId, int? requestedBranchId, int days = 7, string groupBy = "day", int? year = null, int? month = null, CancellationToken cancellationToken = default)
    {
        bool isAdmin = string.Equals(callerRole, "ADMIN", StringComparison.OrdinalIgnoreCase);
        bool isStaff = string.Equals(callerRole, "STAFF", StringComparison.OrdinalIgnoreCase);
        long? effectiveBranchId = isAdmin
            ? (requestedBranchId.HasValue && requestedBranchId.Value > 0 ? requestedBranchId.Value : null)
            : (callerBranchId ?? 1);

        var normalizedGroup = (groupBy ?? "day").Trim().ToLowerInvariant();
        if (normalizedGroup is not ("day" or "daily_in_month" or "quarter" or "month" or "year"))
            normalizedGroup = "day";

        // Staff chỉ xem biểu đồ theo ngày gần nhất
        if (isStaff && normalizedGroup != "day")
            normalizedGroup = "day";

        int safeDays = days is 7 or 14 or 30 ? days : 7;
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        int targetYear = year.HasValue && year.Value >= 2000 && year.Value <= 2100 ? year.Value : today.Year;
        int targetMonth = month.HasValue && month.Value >= 1 && month.Value <= 12 ? month.Value : today.Month;

        DateOnly startDate;
        DateOnly endDate;
        string periodLabel;
        int startYearForMulti = Math.Max(2000, targetYear - 4);
        int endYearForMulti = targetYear;

        if (normalizedGroup == "daily_in_month")
        {
            startDate = new DateOnly(targetYear, targetMonth, 1);
            endDate = startDate.AddMonths(1).AddDays(-1);
            periodLabel = $"Tháng {targetMonth:00}/{targetYear}";
        }
        else if (normalizedGroup is "quarter" or "month")
        {
            startDate = new DateOnly(targetYear, 1, 1);
            endDate = new DateOnly(targetYear, 12, 31);
            periodLabel = $"Năm {targetYear}";
        }
        else if (normalizedGroup == "year")
        {
            startDate = new DateOnly(startYearForMulti, 1, 1);
            endDate = new DateOnly(endYearForMulti, 12, 31);
            periodLabel = $"{startYearForMulti} - {endYearForMulti}";
        }
        else
        {
            startDate = today.AddDays(-(safeDays - 1));
            endDate = today;
            periodLabel = $"{safeDays} ngày gần nhất";
        }

        var startUtc = startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
        var endUtcExclusive = endDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);

        var branchesQuery = _context.Branches.Where(b => b.DeletedAt == null);
        if (effectiveBranchId.HasValue)
            branchesQuery = branchesQuery.Where(b => b.Id == effectiveBranchId.Value);
        var branches = await branchesQuery.OrderBy(b => b.Id).ToListAsync(cancellationToken);
        var branchIds = branches.Select(b => b.Id).ToList();

        var courts = await _context.Courts
            .Where(c => c.DeletedAt == null && branchIds.Contains(c.BranchId))
            .ToListAsync(cancellationToken);

        var timeSlots = await _context.TimeSlots
            .Where(ts => ts.IsActive && branchIds.Contains(ts.BranchId))
            .ToListAsync(cancellationToken);

        // Đảm bảo vẫn lấy đơn hôm nay cho KPI kể cả khi xem tháng/năm quá khứ
        var bookingQueryStart = startDate < today ? startDate : today;
        var bookingQueryEnd = endDate > today ? endDate : today;
        var bookings = await _context.Bookings
            .Include(b => b.Slots)
            .Where(b => branchIds.Contains(b.BranchId) && b.PlayDate >= bookingQueryStart && b.PlayDate <= bookingQueryEnd)
            .ToListAsync(cancellationToken);

        var invoices = isStaff
            ? new List<Invoice>()
            : await _context.Invoices
                .Where(i => branchIds.Contains(i.BranchId) && i.IssuedAt >= startUtc && i.IssuedAt < endUtcExclusive)
                .ToListAsync(cancellationToken);

        var branchItems = new List<DashboardBranchItemDto>();
        foreach (var br in branches)
        {
            var brCourts = courts.Where(c => c.BranchId == br.Id).ToList();
            int maint = brCourts.Count(c => c.Status == CourtStatus.Maintenance);
            int active = Math.Max(0, brCourts.Count - maint);
            int brSlotPerDay = timeSlots.Count(ts => ts.BranchId == br.Id);
            int brCapacityToday = active * Math.Max(1, brSlotPerDay);

            var brBookingsToday = bookings.Where(b => b.BranchId == br.Id && b.PlayDate == today).ToList();
            int pendingToday = brBookingsToday.Count(b => b.Status == BookingStatus.Holding);
            int occupiedToday = brBookingsToday
                .Where(b => b.Status != BookingStatus.Cancelled && b.Status != BookingStatus.Expired && b.Status != BookingStatus.NoShow)
                .Sum(b => Math.Max(1, b.Slots.Count));

            double brOcc = brCapacityToday > 0 ? Math.Round(Math.Min(100.0, occupiedToday * 100.0 / brCapacityToday), 1) : 0;
            decimal brRev = isStaff ? 0m : invoices.Where(i => i.BranchId == br.Id).Sum(i => i.TotalAmount);

            branchItems.Add(new DashboardBranchItemDto
            {
                BranchId = (int)br.Id,
                BranchName = br.Name,
                TotalCourts = brCourts.Count,
                ActiveCourts = active,
                MaintenanceCourts = maint,
                TotalBookingsToday = brBookingsToday.Count(b => b.Status != BookingStatus.Cancelled),
                PendingBookingsToday = pendingToday,
                OccupancyPercent = brOcc,
                Revenue = brRev
            });
        }

        int totalActiveCourts = branchItems.Sum(b => b.ActiveCourts);
        int totalSlotsPerDay = branches.Sum(br =>
        {
            int act = branchItems.First(x => x.BranchId == br.Id).ActiveCourts;
            int tsCount = timeSlots.Count(ts => ts.BranchId == br.Id);
            return act * Math.Max(1, tsCount);
        });

        var dailyTrend = new List<DashboardTrendPointDto>();
        if (normalizedGroup == "daily_in_month")
        {
            int daysInMonth = DateTime.DaysInMonth(targetYear, targetMonth);
            for (int dayNum = 1; dayNum <= daysInMonth; dayNum++)
            {
                var d = new DateOnly(targetYear, targetMonth, dayNum);
                var dayBookings = bookings.Where(b => b.PlayDate == d && b.Status != BookingStatus.Cancelled && b.Status != BookingStatus.Expired).ToList();
                int daySlots = dayBookings.Sum(b => Math.Max(1, b.Slots.Count));
                double dayOcc = totalSlotsPerDay > 0 ? Math.Round(Math.Min(100.0, daySlots * 100.0 / totalSlotsPerDay), 1) : 0;

                decimal dayRev = 0m;
                if (!isStaff)
                {
                    var dStart = d.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
                    var dEnd = dStart.AddDays(1);
                    dayRev = invoices.Where(inv => inv.IssuedAt >= dStart && inv.IssuedAt < dEnd).Sum(inv => inv.TotalAmount);
                }

                dailyTrend.Add(new DashboardTrendPointDto
                {
                    Label = d.ToString("dd"),
                    Revenue = dayRev,
                    BookingCount = dayBookings.Count,
                    OccupancyPercent = dayOcc
                });
            }
        }
        else if (normalizedGroup == "year")
        {
            for (int y = startYearForMulti; y <= endYearForMulti; y++)
            {
                var yStart = new DateOnly(y, 1, 1);
                var yEnd = new DateOnly(y, 12, 31);
                var yStartUtc = yStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
                var yEndUtc = yEnd.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);

                var yBookings = bookings.Where(b => b.PlayDate >= yStart && b.PlayDate <= yEnd && b.Status != BookingStatus.Cancelled && b.Status != BookingStatus.Expired).ToList();
                int ySlots = yBookings.Sum(b => Math.Max(1, b.Slots.Count));
                DateOnly capEnd = yEnd < today ? yEnd : today;
                int elapsedDays = capEnd >= yStart ? (capEnd.DayNumber - yStart.DayNumber + 1) : 0;
                double yOcc = (elapsedDays > 0 && totalSlotsPerDay > 0)
                    ? Math.Round(Math.Min(100.0, ySlots * 100.0 / (totalSlotsPerDay * elapsedDays)), 1)
                    : 0;

                decimal yRev = invoices.Where(inv => inv.IssuedAt >= yStartUtc && inv.IssuedAt < yEndUtc).Sum(inv => inv.TotalAmount);
                dailyTrend.Add(new DashboardTrendPointDto
                {
                    Label = y.ToString(),
                    Revenue = yRev,
                    BookingCount = yBookings.Count,
                    OccupancyPercent = yOcc
                });
            }
        }
        else if (normalizedGroup == "quarter")
        {
            for (int q = 1; q <= 4; q++)
            {
                int qStartMonth = (q - 1) * 3 + 1;
                var qStart = new DateOnly(targetYear, qStartMonth, 1);
                var qEnd = qStart.AddMonths(3).AddDays(-1);
                var qStartUtc = qStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
                var qEndUtc = qEnd.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);

                var qBookings = bookings.Where(b => b.PlayDate >= qStart && b.PlayDate <= qEnd && b.Status != BookingStatus.Cancelled && b.Status != BookingStatus.Expired).ToList();
                int qSlots = qBookings.Sum(b => Math.Max(1, b.Slots.Count));
                DateOnly capEnd = qEnd < today ? qEnd : today;
                int elapsedDays = capEnd >= qStart ? (capEnd.DayNumber - qStart.DayNumber + 1) : 0;
                double qOcc = (elapsedDays > 0 && totalSlotsPerDay > 0)
                    ? Math.Round(Math.Min(100.0, qSlots * 100.0 / (totalSlotsPerDay * elapsedDays)), 1)
                    : 0;

                decimal qRev = invoices.Where(inv => inv.IssuedAt >= qStartUtc && inv.IssuedAt < qEndUtc).Sum(inv => inv.TotalAmount);
                dailyTrend.Add(new DashboardTrendPointDto
                {
                    Label = $"Quý {q}",
                    Revenue = qRev,
                    BookingCount = qBookings.Count,
                    OccupancyPercent = qOcc
                });
            }
        }
        else if (normalizedGroup == "month")
        {
            for (int m = 1; m <= 12; m++)
            {
                var mStart = new DateOnly(targetYear, m, 1);
                var mEnd = mStart.AddMonths(1).AddDays(-1);
                var mStartUtc = mStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
                var mEndUtc = mEnd.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);

                var mBookings = bookings.Where(b => b.PlayDate >= mStart && b.PlayDate <= mEnd && b.Status != BookingStatus.Cancelled && b.Status != BookingStatus.Expired).ToList();
                int mSlots = mBookings.Sum(b => Math.Max(1, b.Slots.Count));
                DateOnly capEnd = mEnd < today ? mEnd : today;
                int elapsedDays = capEnd >= mStart ? (capEnd.DayNumber - mStart.DayNumber + 1) : 0;
                double mOcc = (elapsedDays > 0 && totalSlotsPerDay > 0)
                    ? Math.Round(Math.Min(100.0, mSlots * 100.0 / (totalSlotsPerDay * elapsedDays)), 1)
                    : 0;

                decimal mRev = invoices.Where(inv => inv.IssuedAt >= mStartUtc && inv.IssuedAt < mEndUtc).Sum(inv => inv.TotalAmount);
                dailyTrend.Add(new DashboardTrendPointDto
                {
                    Label = $"T{m}",
                    Revenue = mRev,
                    BookingCount = mBookings.Count,
                    OccupancyPercent = mOcc
                });
            }
        }
        else
        {
            for (int i = 0; i < safeDays; i++)
            {
                var d = startDate.AddDays(i);
                var dayBookings = bookings.Where(b => b.PlayDate == d && b.Status != BookingStatus.Cancelled && b.Status != BookingStatus.Expired).ToList();
                int daySlots = dayBookings.Sum(b => Math.Max(1, b.Slots.Count));
                double dayOcc = totalSlotsPerDay > 0 ? Math.Round(Math.Min(100.0, daySlots * 100.0 / totalSlotsPerDay), 1) : 0;

                decimal dayRev = 0m;
                if (!isStaff)
                {
                    var dStart = d.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
                    var dEnd = dStart.AddDays(1);
                    dayRev = invoices.Where(inv => inv.IssuedAt >= dStart && inv.IssuedAt < dEnd).Sum(inv => inv.TotalAmount);
                }

                dailyTrend.Add(new DashboardTrendPointDto
                {
                    Label = d.ToString("dd/MM"),
                    Revenue = dayRev,
                    BookingCount = dayBookings.Count,
                    OccupancyPercent = dayOcc
                });
            }
        }

        int todayOccupied = bookings
            .Where(b => b.PlayDate == today && b.Status != BookingStatus.Cancelled && b.Status != BookingStatus.Expired && b.Status != BookingStatus.NoShow)
            .Sum(b => Math.Max(1, b.Slots.Count));

        return new DashboardOverviewDto
        {
            ScopeLabel = effectiveBranchId.HasValue
                ? (branches.FirstOrDefault()?.Name ?? $"Chi nhánh #{effectiveBranchId}")
                : $"Toàn hệ thống ({branches.Count} chi nhánh)",
            TotalBranches = branches.Count,
            TotalCourts = branchItems.Sum(b => b.TotalCourts),
            ActiveCourts = totalActiveCourts,
            MaintenanceCourts = branchItems.Sum(b => b.MaintenanceCourts),
            TotalRevenue = branchItems.Sum(b => b.Revenue),
            PendingCount = branchItems.Sum(b => b.PendingBookingsToday),
            InUseOrConfirmedSlots = todayOccupied,
            TotalSlots = totalSlotsPerDay,
            OccupancyPercent = totalSlotsPerDay > 0 ? Math.Round(Math.Min(100.0, todayOccupied * 100.0 / totalSlotsPerDay), 1) : 0,
            Branches = branchItems,
            DailyTrend = dailyTrend,
            GroupBy = normalizedGroup,
            Year = targetYear,
            Month = targetMonth,
            PeriodLabel = periodLabel
        };
    }

    public async Task<RevenueReportDto> GetRevenueReportAsync(
        string callerRole,
        int? callerBranchId,
        int? requestedBranchId,
        string periodType = "month",
        int? year = null,
        int? quarter = null,
        int? month = null,
        string? preparedByName = null,
        CancellationToken cancellationToken = default)
    {
        bool isAdmin = string.Equals(callerRole, "ADMIN", StringComparison.OrdinalIgnoreCase);
        long? effectiveBranchId = isAdmin
            ? (requestedBranchId.HasValue && requestedBranchId.Value > 0 ? requestedBranchId.Value : null)
            : (callerBranchId ?? 1);

        var nowVn = DateTime.UtcNow.AddHours(7);
        var today = DateOnly.FromDateTime(nowVn.Date);
        int targetYear = year.HasValue && year.Value >= 2000 && year.Value <= 2100 ? year.Value : today.Year;
        string pt = (periodType ?? "month").Trim().ToLowerInvariant();
        if (pt is not ("week" or "month" or "quarter" or "year")) pt = "month";

        DateOnly startDate;
        DateOnly endDate;
        string periodTitle;
        string reportSuffix;

        switch (pt)
        {
            case "week":
                int monOffset = ((int)today.DayOfWeek + 6) % 7;
                startDate = today.AddDays(-monOffset);
                endDate = startDate.AddDays(6);
                int isoWeek = System.Globalization.ISOWeek.GetWeekOfYear(startDate.ToDateTime(TimeOnly.MinValue));
                periodTitle = $"BÁO CÁO DOANH THU TUẦN {isoWeek} NĂM {startDate.Year}";
                reportSuffix = $"T{isoWeek}";
                break;
            case "quarter":
                int targetQ = quarter.HasValue && quarter.Value >= 1 && quarter.Value <= 4
                    ? quarter.Value
                    : ((today.Month - 1) / 3) + 1;
                int qStartM = (targetQ - 1) * 3 + 1;
                startDate = new DateOnly(targetYear, qStartM, 1);
                endDate = startDate.AddMonths(3).AddDays(-1);
                periodTitle = $"BÁO CÁO DOANH THU QUÝ {targetQ} NĂM {targetYear}";
                reportSuffix = $"Q{targetQ}";
                break;
            case "year":
                startDate = new DateOnly(targetYear, 1, 1);
                endDate = new DateOnly(targetYear, 12, 31);
                periodTitle = $"BÁO CÁO DOANH THU NĂM {targetYear}";
                reportSuffix = $"N{targetYear}";
                break;
            default:
                int targetM = month.HasValue && month.Value >= 1 && month.Value <= 12 ? month.Value : today.Month;
                startDate = new DateOnly(targetYear, targetM, 1);
                endDate = startDate.AddMonths(1).AddDays(-1);
                periodTitle = $"BÁO CÁO DOANH THU THÁNG {targetM:00} NĂM {targetYear}";
                reportSuffix = $"M{targetM:00}";
                break;
        }

        var startUtc = DateTime.SpecifyKind(startDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified).AddHours(-7);
        var endUtcExclusive = DateTime.SpecifyKind(endDate.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified).AddHours(-7);

        var branchesQuery = _context.Branches.AsNoTracking().Where(b => b.DeletedAt == null);
        if (effectiveBranchId.HasValue)
            branchesQuery = branchesQuery.Where(b => b.Id == effectiveBranchId.Value);
        var branches = await branchesQuery.OrderBy(b => b.Id).ToListAsync(cancellationToken);
        var branchIds = branches.Select(b => b.Id).ToList();

        var invoices = await _context.Invoices
            .AsNoTracking()
            .Include(i => i.Items)
            .Where(i => branchIds.Contains(i.BranchId) && i.IssuedAt >= startUtc && i.IssuedAt < endUtcExclusive)
            .ToListAsync(cancellationToken);

        var productCodes = await _context.CounterProducts
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(p => branchIds.Contains(p.BranchId))
            .ToDictionaryAsync(p => p.Id, p => p.Code, cancellationToken);

        var branchRows = new List<RevenueReportBranchRowDto>();
        var items = new List<RevenueReportItemDto>();

        foreach (var br in branches)
        {
            var brInv = invoices.Where(i => i.BranchId == br.Id).ToList();
            decimal courtFee = brInv.Sum(i => i.CourtFee);
            decimal suppAmt = brInv.Sum(i => i.SupplementAmount);
            decimal discount = brInv.Sum(i => i.DiscountAmount);
            decimal net = brInv.Sum(i => i.TotalAmount);
            decimal gross = courtFee + suppAmt;
            if (gross == 0m && net > 0m) gross = net + discount;
            if (gross < net + discount) gross = net + discount;

            branchRows.Add(new RevenueReportBranchRowDto
            {
                BranchId = (int)br.Id,
                BranchName = br.Name,
                InvoiceCount = brInv.Count,
                CourtFee = courtFee,
                SupplementAmount = suppAmt,
                GrossAmount = gross,
                DiscountAmount = discount,
                NetAmount = net
            });

            // Hạng mục doanh thu tiền sân theo chi nhánh
            int courtInvCount = brInv.Count(i => i.CourtFee > 0);
            if (courtInvCount > 0 && courtFee > 0)
            {
                decimal courtDisc = Math.Min(courtFee, discount);
                string shortBr = br.Name
                    .Replace("SportChain - Chi nhánh ", "")
                    .Replace("Cụm Sân Thể Thao ", "");
                items.Add(new RevenueReportItemDto
                {
                    Code = $"SAN-CN{br.Id}",
                    Name = $"Thuê sân thể thao - {shortBr}",
                    Description = $"Tổng hợp {courtInvCount} hóa đơn ca sân trong kỳ",
                    Quantity = courtInvCount,
                    UnitPrice = Math.Round(courtFee / courtInvCount, 0),
                    GrossAmount = courtFee,
                    DiscountPercent = courtFee > 0 ? Math.Round(courtDisc * 100m / courtFee, 1) : 0m,
                    DiscountAmount = courtDisc,
                    NetAmount = courtFee - courtDisc
                });
            }
        }

        // Hạng mục sản phẩm / dịch vụ bán tại quầy & gộp bill từ invoice_items (gom theo Mã hàng + Tên trên toàn phạm vi)
        var suppItems = invoices
            .SelectMany(i => i.Items)
            .Where(it => it.Amount > 0 && (it.ItemType == InvoiceItemType.Service || it.ItemType == InvoiceItemType.Supplement))
            .GroupBy(it => new
            {
                Code = it.CounterProductId.HasValue && productCodes.TryGetValue(it.CounterProductId.Value, out var c) ? c : string.Empty,
                Name = string.IsNullOrWhiteSpace(it.Description) ? "Dịch vụ / Sản phẩm quầy" : it.Description.Trim()
            })
            .Select(g => new
            {
                g.Key.Code,
                g.Key.Name,
                Qty = g.Sum(x => x.Quantity),
                Gross = g.Sum(x => x.Amount)
            })
            .OrderByDescending(x => x.Gross)
            .ToList();

        int dvSeq = 1;
        foreach (var sp in suppItems)
        {
            string code = !string.IsNullOrWhiteSpace(sp.Code)
                ? sp.Code
                : $"DV-{dvSeq++:000}";
            items.Add(new RevenueReportItemDto
            {
                Code = code,
                Name = sp.Name,
                Description = "Sản phẩm / dịch vụ quầy & gộp hóa đơn sân",
                Quantity = sp.Qty,
                UnitPrice = sp.Qty > 0 ? Math.Round(sp.Gross / sp.Qty, 0) : 0m,
                GrossAmount = sp.Gross,
                DiscountPercent = 0m,
                DiscountAmount = 0m,
                NetAmount = sp.Gross
            });
        }

        decimal totalRevenue = invoices.Sum(i => i.TotalAmount);
        decimal totalDiscount = invoices.Sum(i => i.DiscountAmount);
        decimal cashTotal = invoices
            .Where(i => i.PaymentMethod == PaymentMethod.Cash)
            .Sum(i => i.TotalAmount);
        decimal transferTotal = Math.Max(0m, totalRevenue - cashTotal);

        return new RevenueReportDto
        {
            ReportNumber = $"BC-SC/{nowVn:yyyyMMdd}-{reportSuffix}",
            PeriodType = pt,
            PeriodTitle = periodTitle,
            PeriodRangeLabel = $"Từ ngày {startDate:dd/MM/yyyy} đến ngày {endDate:dd/MM/yyyy}",
            ScopeLabel = effectiveBranchId.HasValue
                ? (branches.FirstOrDefault()?.Name ?? $"Chi nhánh #{effectiveBranchId}")
                : $"Toàn hệ thống ({branches.Count} chi nhánh)",
            PreparedByName = string.IsNullOrWhiteSpace(preparedByName) ? "Quản trị viên Hệ thống" : preparedByName.Trim(),
            PreparedDate = nowVn,
            TotalInvoices = invoices.Count,
            GrossTotal = branchRows.Sum(r => r.GrossAmount),
            TotalDiscount = totalDiscount,
            TotalRevenue = totalRevenue,
            CourtFeeTotal = invoices.Sum(i => i.CourtFee),
            SupplementTotal = invoices.Sum(i => i.SupplementAmount),
            CashTotal = cashTotal,
            TransferTotal = transferTotal,
            BranchRows = branchRows,
            Items = items
        };
    }

    public async Task<List<InvoiceDto>> GetDirectSaleInvoicesAsync(
        string callerRole,
        int? callerBranchId,
        int? requestedBranchId,
        DateTime? date,
        CancellationToken cancellationToken = default)
    {
        bool isAdmin = string.Equals(callerRole, "ADMIN", StringComparison.OrdinalIgnoreCase);
        int? effectiveBranchId = isAdmin
            ? (requestedBranchId.HasValue && requestedBranchId.Value > 0 ? requestedBranchId.Value : null)
            : (callerBranchId ?? requestedBranchId);

        var query = _context.Invoices
            .AsNoTracking()
            .Include(i => i.Items)
            .Where(i => i.BookingId == null || i.SaleMode == "Direct");

        if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
        {
            long bid = effectiveBranchId.Value;
            query = query.Where(i => i.BranchId == bid);
        }

        if (date.HasValue)
        {
            var startUtc = DateTime.SpecifyKind(date.Value.Date, DateTimeKind.Unspecified).AddHours(-7);
            var endUtc = startUtc.AddDays(1);
            query = query.Where(i => i.IssuedAt >= startUtc && i.IssuedAt < endUtc);
        }

        var invoices = await query
            .OrderByDescending(i => i.IssuedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        var branchMap = await _context.Branches
            .AsNoTracking()
            .ToDictionaryAsync(b => b.Id, cancellationToken);

        return invoices.Select(i =>
        {
            branchMap.TryGetValue(i.BranchId, out var branch);
            return new InvoiceDto
            {
                Id = (int)i.Id,
                InvoiceCode = i.InvoiceNo,
                BookingId = (int)(i.BookingId ?? 0),
                BookingCode = string.Empty,
                BranchId = (int)i.BranchId,
                BranchName = branch?.Name ?? string.Empty,
                BranchAddress = branch?.Address ?? string.Empty,
                BranchPhone = branch?.Phone ?? string.Empty,
                CustomerName = string.IsNullOrWhiteSpace(i.CustomerName) ? "Khách mua lẻ tại quầy" : i.CustomerName,
                CustomerPhone = i.CustomerPhone ?? string.Empty,
                CourtFee = i.CourtFee,
                ServiceFee = 0m,
                SupplementAmount = i.SupplementAmount,
                SupplementSummary = i.SupplementSummary,
                SaleMode = i.SaleMode,
                DiscountAmount = i.DiscountAmount,
                DepositPaid = 0m,
                CashGiven = i.TotalAmount,
                PaymentMethod = i.PaymentMethod,
                CashierName = i.IssuedByName ?? "Thu ngân",
                CreatedAt = i.IssuedAt.AddHours(7),
                ServiceDetails = i.Items.Select(it => new BookingServiceDetailDto
                {
                    ServiceItemId = (int)(it.CounterProductId ?? 0),
                    ServiceItemName = string.IsNullOrWhiteSpace(it.Description) ? $"Sản phẩm #{it.CounterProductId}" : it.Description,
                    Unit = "Cái",
                    Quantity = it.Quantity,
                    UnitPrice = it.UnitPrice
                }).ToList()
            };
        }).ToList();
    }
}
