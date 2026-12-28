using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WebApi.Entities.Bookings;
using BTLtruc_quan.WebApi.Entities.Branches;
using BTLtruc_quan.WebApi.Entities.Courts;
using BTLtruc_quan.WebApi.Entities.Services;
using BTLtruc_quan.WebApi.Entities.System;
using BTLtruc_quan.WebApi.Entities.Users;
using BTLtruc_quan.WebApi.Services.Security;
using Microsoft.EntityFrameworkCore;
using CourtType = BTLtruc_quan.WebApi.Entities.Courts.CourtType;

namespace BTLtruc_quan.WebApi.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(AppDbContext context)
    {
        if (context.Database.IsRelational())
        {
            await context.Database.ExecuteSqlRawAsync(@"
                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'ix_invoices_booking_id' AND object_id = OBJECT_ID('dbo.invoices') AND has_filter = 0)
                BEGIN
                    DROP INDEX [ix_invoices_booking_id] ON [dbo].[invoices];
                    CREATE UNIQUE NONCLUSTERED INDEX [ix_invoices_booking_id] ON [dbo].[invoices] ([booking_id]) WHERE [booking_id] IS NOT NULL;
                END
            ");
        }

        // 1. Seed 4 Roles chuẩn (QT08: ADMIN, BRANCH_MANAGER, STAFF, CUSTOMER)
        if (!await context.Roles.AnyAsync())
        {
            if (context.Database.IsRelational())
            {
                await context.Database.ExecuteSqlRawAsync(@"
                    SET IDENTITY_INSERT [roles] ON;
                    INSERT INTO [roles] ([id], [code], [name]) VALUES 
                    (1, 'ADMIN', N'Quản trị viên toàn chuỗi'),
                    (2, 'BRANCH_MANAGER', N'Quản lý chi nhánh'),
                    (3, 'STAFF', N'Nhân viên sân'),
                    (4, 'CUSTOMER', N'Khách hàng');
                    SET IDENTITY_INSERT [roles] OFF;
                ");
            }
            else
            {
                context.Roles.AddRange(
                    new Role { Id = 1, Code = "ADMIN", Name = "Quản trị viên toàn chuỗi" },
                    new Role { Id = 2, Code = "BRANCH_MANAGER", Name = "Quản lý chi nhánh" },
                    new Role { Id = 3, Code = "STAFF", Name = "Nhân viên sân" },
                    new Role { Id = 4, Code = "CUSTOMER", Name = "Khách hàng" }
                );
                await context.SaveChangesAsync();
            }
        }

        // 2. Seed Admin User trước (vì Branch.OwnerUserId có FK tới Users.Id)
        const string legacyHash = "a665a45920422f9d417e4867efdc4fb8a04a1f3fff1fa07e998e86f7f7a27ae3";
        var passwordHasher = new PasswordHasher();
        var adminUser = await context.Users.FirstOrDefaultAsync(u => u.Email == "admin@sportchain.vn");
        if (adminUser == null)
        {
            adminUser = new User
            {
                RoleId = 1,
                FullName = "Quản trị viên Hệ thống",
                Email = "admin@sportchain.vn",
                Phone = "0988888888",
                PasswordHash = passwordHasher.HashPassword("Admin@123"),
                Status = UserStatus.Active
            };
            await context.Users.AddAsync(adminUser);
            await context.SaveChangesAsync();
        }

        // 3. Seed Chi nhánh mẫu (không gán cứng Id trên SQL Server IDENTITY)
        Branch? branch = await context.Branches.FirstOrDefaultAsync(b => b.Name == "Cụm Sân Thể Thao Cầu Giấy")
            ?? await context.Branches.FirstOrDefaultAsync();
        if (branch == null)
        {
            branch = new Branch
            {
                OwnerUserId = adminUser.Id,
                Name = "Cụm Sân Thể Thao Cầu Giấy",
                Address = "Số 1 Duy Tân, Cầu Giấy, Hà Nội",
                Phone = "0988888888",
                OpenTime = new TimeOnly(6, 0),
                CloseTime = new TimeOnly(23, 0),
                Status = BranchStatus.Active
            };
            await context.Branches.AddAsync(branch);
            await context.SaveChangesAsync();
        }

        // 3b. Seed các tài khoản còn lại (Manager, Staff, Customer)
        if (!await context.Users.AnyAsync(u => u.Email == "manager.cn1@sportchain.vn"))
        {
            string commonPasswordHash = passwordHasher.HashPassword("Admin@123");

            var users = new List<User>
            {
                new()
                {
                    RoleId = 2,
                    BranchId = branch.Id,
                    FullName = "Quản lý Cầu Giấy",
                    Email = "manager.cn1@sportchain.vn",
                    Phone = "0977777777",
                    PasswordHash = commonPasswordHash,
                    Status = UserStatus.Active
                },
                new()
                {
                    RoleId = 3,
                    BranchId = branch.Id,
                    FullName = "Lễ tân Huỳnh Tấn Phát",
                    Email = "staff.cn1@sportchain.vn",
                    Phone = "0966666666",
                    PasswordHash = commonPasswordHash,
                    Status = UserStatus.Active
                },
                new()
                {
                    RoleId = 4,
                    FullName = "Khách hàng Minh Quân",
                    Email = "khachhang@gmail.com",
                    Phone = "0955555555",
                    PasswordHash = commonPasswordHash,
                    Status = UserStatus.Active
                }
            };

            await context.Users.AddRangeAsync(users);
            await context.SaveChangesAsync();
        }
        else
        {
            var legacyUsers = await context.Users
                .Where(u => u.PasswordHash == legacyHash)
                .ToListAsync();
            if (legacyUsers.Count > 0)
            {
                var upgradedHash = passwordHasher.HashPassword("Admin@123");
                foreach (var u in legacyUsers)
                {
                    u.PasswordHash = upgradedHash;
                }
                await context.SaveChangesAsync();
            }
        }

        // 4. Seed Danh mục loại sân thể thao (CourtTypes - không gán cứng Id trên IDENTITY)
        if (!await context.CourtTypes.AnyAsync())
        {
            var courtTypes = new List<CourtType>
            {
                new() { Name = "Sân bóng đá 7 người", Icon = "fa-futbol", Description = "Sân cỏ nhân tạo ngoài trời 7 người" },
                new() { Name = "Sân bóng đá 5 người", Icon = "fa-futbol", Description = "Sân cỏ nhân tạo trong nhà 5 người" },
                new() { Name = "Sân cầu lông", Icon = "fa-feather", Description = "Sân thảm PVC chống trơn trượt" },
                new() { Name = "Sân Pickleball", Icon = "fa-table-tennis-paddle-ball", Description = "Sân mặt nhựa acrylic" }
            };

            await context.CourtTypes.AddRangeAsync(courtTypes);
            await context.SaveChangesAsync();
        }

        var ctList = await context.CourtTypes.OrderBy(c => c.Id).ToListAsync();
        var ct7 = ctList.FirstOrDefault(c => c.Name.Contains("7"))?.Id ?? ctList[0].Id;
        var ct5 = ctList.FirstOrDefault(c => c.Name.Contains("5"))?.Id ?? ctList[0].Id;
        var ctBadminton = ctList.FirstOrDefault(c => c.Name.Contains("cầu lông"))?.Id ?? ctList[0].Id;
        var ctPickleball = ctList.FirstOrDefault(c => c.Name.Contains("Pickleball"))?.Id ?? ctList[0].Id;

        // 5. Seed 17 Ca hoạt động (06:00 đến 23:00) theo QT01
        if (!await context.TimeSlots.AnyAsync(s => s.BranchId == branch.Id))
        {
            var slots = new List<TimeSlot>();
            for (int i = 0; i < 17; i++)
            {
                int startHour = 6 + i;
                int endHour = startHour + 1;
                bool isPeak = startHour >= 17 && startHour < 22; // QT05: 17:00-22:00 là giờ cao điểm

                slots.Add(new TimeSlot
                {
                    BranchId = branch.Id,
                    SlotIndex = i + 1,
                    StartTime = new TimeOnly(startHour, 0),
                    EndTime = new TimeOnly(endHour, 0),
                    SlotType = isPeak ? SlotType.Peak : SlotType.OffPeak,
                    IsActive = true
                });
            }
            await context.TimeSlots.AddRangeAsync(slots);
            await context.SaveChangesAsync();
        }

        // 6. Seed 6 Sân mẫu đa dạng loại sân (bao gồm 1 sân bảo trì để test UI)
        if (!await context.Courts.AnyAsync(c => c.BranchId == branch.Id))
        {
            var courts = new List<Court>
            {
                new() { BranchId = branch.Id, CourtTypeId = ct7, Name = "Sân bóng 7A", Capacity = 14, Status = CourtStatus.Active },
                new() { BranchId = branch.Id, CourtTypeId = ct7, Name = "Sân bóng 7B", Capacity = 14, Status = CourtStatus.Active },
                new() { BranchId = branch.Id, CourtTypeId = ct5, Name = "Sân bóng 5A", Capacity = 10, Status = CourtStatus.Active },
                new() { BranchId = branch.Id, CourtTypeId = ctBadminton, Name = "Sân cầu lông số 1", Capacity = 4, Status = CourtStatus.Active },
                new() { BranchId = branch.Id, CourtTypeId = ctBadminton, Name = "Sân cầu lông số 2", Capacity = 4, Status = CourtStatus.Maintenance },
                new() { BranchId = branch.Id, CourtTypeId = ctPickleball, Name = "Sân Pickleball số 1", Capacity = 4, Status = CourtStatus.Active }
            };
            await context.Courts.AddRangeAsync(courts);
            await context.SaveChangesAsync();
        }

        // 7. Seed Bảng giá đầy đủ cho cả 4 loại sân (Weekday/Weekend x OffPeak/Peak)
        if (!await context.PriceRules.AnyAsync(p => p.BranchId == branch.Id))
        {
            var validFrom = DateOnly.FromDateTime(DateTime.Today.AddDays(-30));
            var priceRules = new List<PriceRule>
            {
                new() { BranchId = branch.Id, CourtTypeId = ct7, SlotType = SlotType.OffPeak, DayType = DayType.Weekday, Price = 300000m, ValidFrom = validFrom },
                new() { BranchId = branch.Id, CourtTypeId = ct7, SlotType = SlotType.Peak, DayType = DayType.Weekday, Price = 450000m, ValidFrom = validFrom },
                new() { BranchId = branch.Id, CourtTypeId = ct7, SlotType = SlotType.OffPeak, DayType = DayType.Weekend, Price = 350000m, ValidFrom = validFrom },
                new() { BranchId = branch.Id, CourtTypeId = ct7, SlotType = SlotType.Peak, DayType = DayType.Weekend, Price = 500000m, ValidFrom = validFrom },

                new() { BranchId = branch.Id, CourtTypeId = ct5, SlotType = SlotType.OffPeak, DayType = DayType.Weekday, Price = 220000m, ValidFrom = validFrom },
                new() { BranchId = branch.Id, CourtTypeId = ct5, SlotType = SlotType.Peak, DayType = DayType.Weekday, Price = 350000m, ValidFrom = validFrom },
                new() { BranchId = branch.Id, CourtTypeId = ct5, SlotType = SlotType.OffPeak, DayType = DayType.Weekend, Price = 260000m, ValidFrom = validFrom },
                new() { BranchId = branch.Id, CourtTypeId = ct5, SlotType = SlotType.Peak, DayType = DayType.Weekend, Price = 400000m, ValidFrom = validFrom },

                new() { BranchId = branch.Id, CourtTypeId = ctBadminton, SlotType = SlotType.OffPeak, DayType = DayType.Weekday, Price = 100000m, ValidFrom = validFrom },
                new() { BranchId = branch.Id, CourtTypeId = ctBadminton, SlotType = SlotType.Peak, DayType = DayType.Weekday, Price = 150000m, ValidFrom = validFrom },
                new() { BranchId = branch.Id, CourtTypeId = ctBadminton, SlotType = SlotType.OffPeak, DayType = DayType.Weekend, Price = 120000m, ValidFrom = validFrom },
                new() { BranchId = branch.Id, CourtTypeId = ctBadminton, SlotType = SlotType.Peak, DayType = DayType.Weekend, Price = 180000m, ValidFrom = validFrom },

                new() { BranchId = branch.Id, CourtTypeId = ctPickleball, SlotType = SlotType.OffPeak, DayType = DayType.Weekday, Price = 140000m, ValidFrom = validFrom },
                new() { BranchId = branch.Id, CourtTypeId = ctPickleball, SlotType = SlotType.Peak, DayType = DayType.Weekday, Price = 200000m, ValidFrom = validFrom },
                new() { BranchId = branch.Id, CourtTypeId = ctPickleball, SlotType = SlotType.OffPeak, DayType = DayType.Weekend, Price = 160000m, ValidFrom = validFrom },
                new() { BranchId = branch.Id, CourtTypeId = ctPickleball, SlotType = SlotType.Peak, DayType = DayType.Weekend, Price = 220000m, ValidFrom = validFrom }
            };
            await context.PriceRules.AddRangeAsync(priceRules);
            await context.SaveChangesAsync();
        }

        // 8. Seed Cấu hình hệ thống mặc định (SystemSettings)
        var defaultSettings = new List<SystemSetting>
        {
            new() { Key = "hold_minutes", Value = "15", Description = "Thời gian tối đa giữ chỗ đơn đặt chưa cọc (phút)" },
            new() { Key = "checkin_grace_minutes", Value = "15", Description = "Thời gian cho phép trễ check-in trước khi tính no-show (phút)" },
            new() { Key = "default_deposit_percent", Value = "30", Description = "Tỷ lệ tiền cọc tối thiểu mặc định toàn hệ thống (%)" },
            new() { Key = "noshow_threshold", Value = "3", Description = "Số lần no-show tích lũy dẫn đến hạn chế đặt sân" },
            new() { Key = "restrict_days", Value = "30", Description = "Thời gian khóa quyền đặt sân online khi vi phạm (ngày)" },
            new() { Key = "recurring_weeks_ahead", Value = "4", Description = "Số tuần sinh cuốn chiếu trước cho lịch định kỳ" }
        };

        foreach (var setting in defaultSettings)
        {
            if (!await context.SystemSettings.AnyAsync(s => s.Key == setting.Key))
            {
                await context.SystemSettings.AddAsync(setting);
            }
        }

        await context.SaveChangesAsync();

        // 9. Seed Dịch vụ & Đồ uống (Services)
        if (!await context.Services.AnyAsync(s => s.BranchId == branch.Id))
        {
            await context.Services.AddRangeAsync(
                new Service { BranchId = branch.Id, Name = "Nước suối Aquafina", Unit = "Chai", Price = 10000m, StockQty = 120, IsActive = true },
                new Service { BranchId = branch.Id, Name = "Nước tăng lực RedBull", Unit = "Lon", Price = 20000m, StockQty = 80, IsActive = true },
                new Service { BranchId = branch.Id, Name = "Trà chanh giải nhiệt", Unit = "Ly", Price = 15000m, StockQty = 60, IsActive = true },
                new Service { BranchId = branch.Id, Name = "Nước bù khoáng Revive", Unit = "Chai", Price = 15000m, StockQty = 95, IsActive = true },
                new Service { BranchId = branch.Id, Name = "Thuê áo tập / bóng", Unit = "Bộ", Price = 30000m, StockQty = 25, IsActive = true },
                new Service { BranchId = branch.Id, Name = "Thuê vợt cầu lông / Pickleball", Unit = "Cây", Price = 40000m, StockQty = 20, IsActive = true }
            );
            await context.SaveChangesAsync();
        }

        // 9b. Seed Sản phẩm bán tại quầy (CounterProducts: Thực phẩm & Dụng cụ thể thao)
        if (!await context.CounterProducts.AnyAsync(p => p.BranchId == branch.Id))
        {
            await context.CounterProducts.AddRangeAsync(
                new CounterProduct { BranchId = branch.Id, Code = "TP-001", Name = "Nước suối Aquafina 500ml", Category = "Thực phẩm & Đồ uống", Unit = "Chai", Price = 10000m, StockQty = 120, IsActive = true },
                new CounterProduct { BranchId = branch.Id, Code = "TP-002", Name = "Nước tăng lực RedBull", Category = "Thực phẩm & Đồ uống", Unit = "Lon", Price = 20000m, StockQty = 80, IsActive = true },
                new CounterProduct { BranchId = branch.Id, Code = "TP-003", Name = "Nước bù khoáng Revive", Category = "Thực phẩm & Đồ uống", Unit = "Chai", Price = 15000m, StockQty = 95, IsActive = true },
                new CounterProduct { BranchId = branch.Id, Code = "TP-004", Name = "Trà chanh giải nhiệt", Category = "Thực phẩm & Đồ uống", Unit = "Ly", Price = 15000m, StockQty = 60, IsActive = true },
                new CounterProduct { BranchId = branch.Id, Code = "TP-005", Name = "Bánh mì sandwich năng lượng", Category = "Thực phẩm & Đồ uống", Unit = "Phần", Price = 25000m, StockQty = 40, IsActive = true },
                new CounterProduct { BranchId = branch.Id, Code = "TP-006", Name = "Thanh Protein Bar bổ sung", Category = "Thực phẩm & Đồ uống", Unit = "Thanh", Price = 35000m, StockQty = 50, IsActive = true },
                new CounterProduct { BranchId = branch.Id, Code = "DC-001", Name = "Quấn cán vợt Yonex", Category = "Dụng cụ thể thao", Unit = "Cuộn", Price = 25000m, StockQty = 60, IsActive = true },
                new CounterProduct { BranchId = branch.Id, Code = "DC-002", Name = "Ống cầu lông Hải Yến (12 quả)", Category = "Dụng cụ thể thao", Unit = "Ống", Price = 240000m, StockQty = 30, IsActive = true },
                new CounterProduct { BranchId = branch.Id, Code = "DC-003", Name = "Thuê vợt cầu lông / Pickleball", Category = "Dụng cụ thể thao", Unit = "Cây", Price = 40000m, StockQty = 20, IsActive = true },
                new CounterProduct { BranchId = branch.Id, Code = "DC-004", Name = "Thuê bóng đá số 5 & áo tập", Category = "Dụng cụ thể thao", Unit = "Bộ", Price = 30000m, StockQty = 25, IsActive = true },
                new CounterProduct { BranchId = branch.Id, Code = "DC-005", Name = "Tất thể thao chống trượt", Category = "Dụng cụ thể thao", Unit = "Đôi", Price = 45000m, StockQty = 40, IsActive = true },
                new CounterProduct { BranchId = branch.Id, Code = "DC-006", Name = "Khăn lạnh thể thao", Category = "Dụng cụ thể thao", Unit = "Cái", Price = 5000m, StockQty = 100, IsActive = true }
            );
            await context.SaveChangesAsync();
        }

        // 10. Seed nhiều Đơn đặt sân thực tế trong SQL Server đủ mọi trạng thái để test
        if (!await context.Bookings.AnyAsync(b => b.BranchId == branch.Id))
        {
            var mainCustomer = await context.Users.FirstOrDefaultAsync(u => u.Email == "khachhang@gmail.com")
                ?? await context.Users.FirstAsync();

            var extraSpecs = new (string Name, string Phone)[]
            {
                ("FC Bách Khoa", "0908111222"),
                ("CLB Cầu Lông Sao Mai", "0908333444"),
                ("Nguyễn Hoàng Nam", "0908555666"),
                ("Trần Thu Trang", "0908777888")
            };
            var extraCustomers = new List<User>();
            foreach (var (name, phone) in extraSpecs)
            {
                var existing = await context.Users.FirstOrDefaultAsync(u => u.Phone == phone);
                if (existing == null)
                {
                    existing = new User { RoleId = 4, FullName = name, Phone = phone, IsWalkIn = true, Status = UserStatus.Active };
                    await context.Users.AddAsync(existing);
                }
                extraCustomers.Add(existing);
            }
            await context.SaveChangesAsync();

            var allCourts = await context.Courts.Where(c => c.BranchId == branch.Id && c.Status == CourtStatus.Active).OrderBy(c => c.Id).ToListAsync();
            var slots = await context.TimeSlots.Where(t => t.BranchId == branch.Id).OrderBy(t => t.SlotIndex).ToListAsync();

            var today = DateOnly.FromDateTime(DateTime.Today);
            var tomorrow = today.AddDays(1);

            Booking CreateSeedBooking(string code, User cust, Court court, TimeSlot slot, DateOnly date, decimal price, BookingStatus status, BookingPaymentStatus payStatus, string? note = null)
            {
                var deposit = Math.Round(price * 0.30m, 0);
                var paid = payStatus switch
                {
                    BookingPaymentStatus.Paid => price,
                    BookingPaymentStatus.Deposited => deposit,
                    _ => 0m
                };
                var b = new Booking
                {
                    Code = code,
                    CustomerId = cust.Id,
                    BranchId = branch.Id,
                    Source = BookingSource.Online,
                    Status = status,
                    PaymentStatus = payStatus,
                    PlayDate = date,
                    StartAt = DateTime.SpecifyKind(date.ToDateTime(slot.StartTime), DateTimeKind.Local).ToUniversalTime(),
                    EndAt = DateTime.SpecifyKind(date.ToDateTime(slot.EndTime), DateTimeKind.Local).ToUniversalTime(),
                    SlotAmount = price,
                    TotalAmount = price,
                    DepositPercentSnapshot = 30,
                    DepositAmount = deposit,
                    PaidAmount = paid,
                    CheckedInAt = status is BookingStatus.CheckedIn or BookingStatus.Completed ? DateTime.UtcNow.AddMinutes(-20) : null,
                    CheckedInByName = status is BookingStatus.CheckedIn or BookingStatus.Completed ? "Lễ tân Huỳnh Tấn Phát" : null,
                    CompletedAt = status == BookingStatus.Completed ? DateTime.UtcNow : null,
                    CancelType = status == BookingStatus.Cancelled ? CancelType.Customer : null,
                    CancelReason = status == BookingStatus.Cancelled ? note : null,
                    CancelledAt = status == BookingStatus.Cancelled ? DateTime.UtcNow : null,
                    HoldExpiresAt = DateTime.UtcNow.AddMinutes(15),
                    QrSecret = Guid.NewGuid().ToString("N"),
                    CreatedByUserId = cust.Id,
                    Note = note
                };
                b.Slots.Add(new BookingSlot
                {
                    CourtId = court.Id,
                    SlotId = slot.Id,
                    SlotDate = date,
                    StartAt = b.StartAt,
                    EndAt = b.EndAt,
                    SlotTypeSnapshot = slot.SlotType,
                    DayTypeSnapshot = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? DayType.Weekend : DayType.Weekday,
                    PriceSnapshot = price,
                    Status = status == BookingStatus.Cancelled ? BookingSlotStatus.Released : BookingSlotStatus.Active
                });
                return b;
            }

            var c1 = allCourts[0];
            var c2 = allCourts.Count > 1 ? allCourts[1] : allCourts[0];
            var c3 = allCourts.Count > 2 ? allCourts[2] : allCourts[0];
            var c4 = allCourts.Count > 3 ? allCourts[3] : allCourts[0];

            var seedBookings = new List<Booking>
            {
                CreateSeedBooking($"BK-{today:yyyyMMdd}-001", mainCustomer, c1, slots[11], today, 450000m, BookingStatus.Confirmed, BookingPaymentStatus.Deposited, "Đã cọc 30% chờ check-in"),
                CreateSeedBooking($"BK-{today:yyyyMMdd}-002", extraCustomers[0], c1, slots[12], today, 450000m, BookingStatus.CheckedIn, BookingPaymentStatus.Deposited, "Đang thi đấu - sẵn sàng tất toán POS"),
                CreateSeedBooking($"BK-{today:yyyyMMdd}-003", extraCustomers[1], c2, slots[12], today, 450000m, BookingStatus.Holding, BookingPaymentStatus.Unpaid, "Đang giữ chỗ 15p chờ cọc MoMo"),
                CreateSeedBooking($"BK-{today:yyyyMMdd}-004", extraCustomers[2], c2, slots[2], today, 300000m, BookingStatus.Completed, BookingPaymentStatus.Paid, "Đã tất toán 100%"),
                CreateSeedBooking($"BK-{today:yyyyMMdd}-005", extraCustomers[3], c3, slots[13], today, 350000m, BookingStatus.Confirmed, BookingPaymentStatus.Deposited, "Đặt sân 5 người tối"),
                CreateSeedBooking($"BK-{today:yyyyMMdd}-006", extraCustomers[1], c4, slots[14], today, 150000m, BookingStatus.Holding, BookingPaymentStatus.Unpaid, "Cầu lông giữ chỗ"),
                CreateSeedBooking($"BK-{tomorrow:yyyyMMdd}-007", mainCustomer, c1, slots[12], tomorrow, 450000m, BookingStatus.Confirmed, BookingPaymentStatus.Deposited, "Lịch ngày mai (>=24h hoàn 100% cọc)"),
                CreateSeedBooking($"BK-{today:yyyyMMdd}-008", extraCustomers[2], c3, slots[4], today, 220000m, BookingStatus.Cancelled, BookingPaymentStatus.Refunded, "Khách đổi kế hoạch")
            };

            await context.Bookings.AddRangeAsync(seedBookings);
            await context.SaveChangesAsync();
        }

        // 11. Seed Nhật ký Audit Log đa dạng hành động
        if (!await context.AuditLogs.AnyAsync(a => a.BranchId == branch.Id))
        {
            var admin = await context.Users.FirstOrDefaultAsync(u => u.Email == "admin@sportchain.vn");
            var staff = await context.Users.FirstOrDefaultAsync(u => u.Email == "staff.cn1@sportchain.vn");
            await context.AuditLogs.AddRangeAsync(
                new AuditLog { ActorUserId = admin?.Id, ActorRole = "ADMIN", PerformedByName = admin?.FullName ?? "Quản trị viên", BranchId = branch.Id, Action = "SEED_INIT", EntityType = "Branch", EntityId = branch.Id, NewValue = "Khởi tạo dữ liệu chi nhánh & 6 sân" },
                new AuditLog { ActorUserId = admin?.Id, ActorRole = "ADMIN", PerformedByName = admin?.FullName ?? "Quản trị viên", BranchId = branch.Id, Action = "UPDATE_PRICE", EntityType = "PriceRule", EntityId = 1, NewValue = "Cập nhật bảng giá giờ vàng 450.000đ" },
                new AuditLog { ActorUserId = staff?.Id, ActorRole = "STAFF", PerformedByName = staff?.FullName ?? "Lễ tân", BranchId = branch.Id, Action = "CHECKIN", EntityType = "Booking", EntityId = 2, NewValue = "Check-in đơn BK-002 tại quầy" },
                new AuditLog { ActorUserId = staff?.Id, ActorRole = "STAFF", PerformedByName = staff?.FullName ?? "Lễ tân", BranchId = branch.Id, Action = "POS_CHECKOUT", EntityType = "Booking", EntityId = 4, NewValue = "Tất toán 100% đơn BK-004 (300.000đ)" },
                new AuditLog { ActorUserId = staff?.Id, ActorRole = "STAFF", PerformedByName = staff?.FullName ?? "Lễ tân", BranchId = branch.Id, Action = "CANCEL_BOOKING", EntityType = "Booking", EntityId = 8, NewValue = "Hủy đơn BK-008 theo yêu cầu khách" }
            );
            await context.SaveChangesAsync();
        }

        // 12. Seed Chi nhánh 2 (SportChain - Chi nhánh Quận 7) idempotent cho toàn đội
        var branchQ7 = await context.Branches.FirstOrDefaultAsync(b => b.Name.Contains("Quận 7"));
        if (branchQ7 == null)
        {
            branchQ7 = new Branch
            {
                OwnerUserId = adminUser.Id,
                Name = "SportChain - Chi nhánh Quận 7",
                Address = "128 Nguyễn Thị Thập, Phường Tân Phú, Quận 7",
                District = "Quận 7",
                City = "TP. Hồ Chí Minh",
                Phone = "02837759999",
                Description = "Cụm sân thể thao phức hợp Quận 7 (Bóng đá mini, Pickleball, Cầu lông)",
                Latitude = 10.7385m,
                Longitude = 106.7182m,
                OpenTime = new TimeOnly(6, 0),
                CloseTime = new TimeOnly(23, 0),
                Status = BranchStatus.Active
            };
            await context.Branches.AddAsync(branchQ7);
            await context.SaveChangesAsync();
        }

        if (!await context.TimeSlots.AnyAsync(t => t.BranchId == branchQ7.Id))
        {
            var cn1Slots = await context.TimeSlots.AsNoTracking().Where(t => t.BranchId == branch.Id).ToListAsync();
            var q7Slots = cn1Slots.Select(s => new TimeSlot
            {
                BranchId = branchQ7.Id,
                SlotIndex = s.SlotIndex,
                StartTime = s.StartTime,
                EndTime = s.EndTime,
                SlotType = s.SlotType,
                IsActive = s.IsActive
            }).ToList();
            await context.TimeSlots.AddRangeAsync(q7Slots);
            await context.SaveChangesAsync();
        }

        if (!await context.Courts.AnyAsync(c => c.BranchId == branchQ7.Id))
        {
            var cn1Courts = await context.Courts.AsNoTracking().Where(c => c.BranchId == branch.Id).Take(5).ToListAsync();
            if (cn1Courts.Count > 0)
            {
                string[] q7Names =
                {
                    "Sân bóng 5-A (Bắc Q7)",
                    "Sân bóng 5-B (Nam Q7)",
                    "Sân bóng 7-A (Trung tâm Q7)",
                    "Sân Pickleball VIP Q7",
                    "Sân Cầu Lông Q7-01"
                };
                var q7Courts = cn1Courts.Select((c, idx) => new Court
                {
                    BranchId = branchQ7.Id,
                    CourtTypeId = c.CourtTypeId,
                    Name = idx < q7Names.Length ? q7Names[idx] : $"Sân Q7-{idx + 1}",
                    Capacity = c.Capacity,
                    Status = idx == 4 ? CourtStatus.Maintenance : CourtStatus.Active
                }).ToList();
                await context.Courts.AddRangeAsync(q7Courts);
                await context.SaveChangesAsync();
            }
        }

        if (!await context.PriceRules.AnyAsync(p => p.BranchId == branchQ7.Id))
        {
            var cn1Prices = await context.PriceRules.AsNoTracking().Where(p => p.BranchId == branch.Id).ToListAsync();
            var q7Prices = cn1Prices.Select(p => new PriceRule
            {
                BranchId = branchQ7.Id,
                CourtTypeId = p.CourtTypeId,
                SlotType = p.SlotType,
                DayType = p.DayType,
                Price = p.Price,
                ValidFrom = p.ValidFrom,
                ValidTo = p.ValidTo
            }).ToList();
            await context.PriceRules.AddRangeAsync(q7Prices);
            await context.SaveChangesAsync();
        }

        // 13. Bổ sung dữ liệu mẫu phong phú (~10-20 bản ghi mỗi phần, đa trạng thái & chi nhánh)
        await DbSeedRichExtensions.SeedRichDemoDataAsync(context);
    }
}
