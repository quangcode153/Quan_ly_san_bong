using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WebApi.Entities.Bookings;
using BTLtruc_quan.WebApi.Entities.Branches;
using BTLtruc_quan.WebApi.Entities.Courts;
using BTLtruc_quan.WebApi.Entities.Payments;
using BTLtruc_quan.WebApi.Entities.Services;
using BTLtruc_quan.WebApi.Entities.System;
using BTLtruc_quan.WebApi.Entities.Users;
using BTLtruc_quan.WebApi.Services.Security;
using Microsoft.EntityFrameworkCore;
using CourtType = BTLtruc_quan.WebApi.Entities.Courts.CourtType;

namespace BTLtruc_quan.WebApi.Data;

/// <summary>
/// Bổ sung dữ liệu mẫu phong phú (~10-20 bản ghi mỗi mục, đa trạng thái & chi nhánh)
/// để dễ quan sát và kiểm thử toàn diện WinForms, Biểu đồ Doanh thu và Chatbot RBAC.
/// </summary>
public static class DbSeedRichExtensions
{
    public static async Task SeedRichDemoDataAsync(AppDbContext context)
    {
        var adminUser = await context.Users.FirstOrDefaultAsync(u => u.Email == "admin@sportchain.vn");
        var cn1 = await context.Branches.FirstOrDefaultAsync(b => b.Name == "Cụm Sân Thể Thao Cầu Giấy")
                  ?? await context.Branches.FirstOrDefaultAsync();
        if (adminUser == null || cn1 == null) return;

        // 1. Bổ sung thêm Chi nhánh (tổng cộng 6 chi nhánh, gồm 5 Active + 1 Locked)
        var extraBranchSpecs = new[]
        {
            new { Name = "SportChain - Chi nhánh Đống Đa", Address = "45 Chùa Láng, Đống Đa", District = "Đống Đa", City = "Hà Nội", Phone = "02438881122", Lat = 21.0235m, Lng = 105.8051m, Status = BranchStatus.Active },
            new { Name = "SportChain - Chi nhánh Thủ Đức", Address = "210 Võ Văn Ngân, Thủ Đức", District = "Thủ Đức", City = "TP. Hồ Chí Minh", Phone = "02837228899", Lat = 10.8506m, Lng = 106.7621m, Status = BranchStatus.Active },
            new { Name = "SportChain - Chi nhánh Hải Châu", Address = "88 Bạch Đằng, Hải Châu", District = "Hải Châu", City = "Đà Nẵng", Phone = "02363889977", Lat = 16.0678m, Lng = 108.2208m, Status = BranchStatus.Active },
            new { Name = "SportChain - Chi nhánh Bình Thạnh (Tạm khóa)", Address = "12 Điện Biên Phủ, Bình Thạnh", District = "Bình Thạnh", City = "TP. Hồ Chí Minh", Phone = "02835112233", Lat = 10.8012m, Lng = 106.7115m, Status = BranchStatus.Locked }
        };

        foreach (var spec in extraBranchSpecs)
        {
            if (!await context.Branches.AnyAsync(b => b.Name == spec.Name))
            {
                await context.Branches.AddAsync(new Branch
                {
                    OwnerUserId = adminUser.Id,
                    Name = spec.Name,
                    Address = spec.Address,
                    District = spec.District,
                    City = spec.City,
                    Phone = spec.Phone,
                    Description = $"Cụm sân thể thao phức hợp tại {spec.District}, {spec.City}",
                    Latitude = spec.Lat,
                    Longitude = spec.Lng,
                    OpenTime = new TimeOnly(6, 0),
                    CloseTime = new TimeOnly(23, 0),
                    Status = spec.Status
                });
            }
        }
        await context.SaveChangesAsync();

        var allBranches = await context.Branches.Where(b => b.DeletedAt == null).OrderBy(b => b.Id).ToListAsync();
        var courtTypes = await context.CourtTypes.OrderBy(t => t.Id).ToListAsync();
        var ct5 = courtTypes.FirstOrDefault(t => t.Name.Contains("5"))?.Id ?? courtTypes.First().Id;
        var ct7 = courtTypes.FirstOrDefault(t => t.Name.Contains("7"))?.Id ?? ct5;
        var ctBadminton = courtTypes.FirstOrDefault(t => t.Name.Contains("Cầu lông"))?.Id ?? ct5;
        var ctPickleball = courtTypes.FirstOrDefault(t => t.Name.Contains("Pickleball"))?.Id ?? ct5;

        var cn1Slots = await context.TimeSlots.AsNoTracking().Where(t => t.BranchId == cn1.Id).OrderBy(t => t.SlotIndex).ToListAsync();
        var cn1Prices = await context.PriceRules.AsNoTracking().Where(p => p.BranchId == cn1.Id).ToListAsync();

        // 2. Đảm bảo TẤT CẢ chi nhánh đều có 17 TimeSlots, PriceRules, Courts (6-10 sân), Services (10 món) & CounterProducts (14 món)
        foreach (var branch in allBranches)
        {
            if (!await context.TimeSlots.AnyAsync(t => t.BranchId == branch.Id) && cn1Slots.Count > 0)
            {
                await context.TimeSlots.AddRangeAsync(cn1Slots.Select(s => new TimeSlot
                {
                    BranchId = branch.Id,
                    SlotIndex = s.SlotIndex,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    SlotType = s.SlotType,
                    IsActive = s.IsActive
                }));
                await context.SaveChangesAsync();
            }

            if (!await context.PriceRules.AnyAsync(p => p.BranchId == branch.Id) && cn1Prices.Count > 0)
            {
                await context.PriceRules.AddRangeAsync(cn1Prices.Select(p => new PriceRule
                {
                    BranchId = branch.Id,
                    CourtTypeId = p.CourtTypeId,
                    SlotType = p.SlotType,
                    DayType = p.DayType,
                    Price = p.Price,
                    ValidFrom = p.ValidFrom,
                    ValidTo = p.ValidTo
                }));
                await context.SaveChangesAsync();
            }

            // Sân: nâng lên 10 sân cho CN1 & CN2, 6 sân cho các CN mới
            int targetCourts = branch.Id <= 2 ? 10 : 6;
            int currentCourtCount = await context.Courts.CountAsync(c => c.BranchId == branch.Id && c.DeletedAt == null);
            if (currentCourtCount < targetCourts)
            {
                var templates = new (string Suffix, long TypeId, int Cap, CourtStatus Status)[]
                {
                    ("Sân bóng 5-C", ct5, 10, CourtStatus.Active),
                    ("Sân bóng 7-C", ct7, 14, CourtStatus.Active),
                    ("Sân Cầu Lông 03", ctBadminton, 4, CourtStatus.Active),
                    ("Sân Pickleball 02", ctPickleball, 4, CourtStatus.Active),
                    ("Sân Pickleball 03 (Bảo trì)", ctPickleball, 4, CourtStatus.Maintenance),
                    ("Sân bóng 5-D", ct5, 10, CourtStatus.Active),
                    ("Sân Cầu Lông 04", ctBadminton, 4, CourtStatus.Active),
                    ("Sân bóng 7-D", ct7, 14, CourtStatus.Active),
                    ("Sân Pickleball 04", ctPickleball, 4, CourtStatus.Active),
                    ("Sân Cầu Lông 05 (Bảo trì)", ctBadminton, 4, CourtStatus.Maintenance)
                };

                var existingNames = await context.Courts
                    .Where(c => c.BranchId == branch.Id)
                    .Select(c => c.Name)
                    .ToListAsync();

                int toAdd = targetCourts - currentCourtCount;
                var newCourts = new List<Court>();
                foreach (var tpl in templates)
                {
                    if (newCourts.Count >= toAdd) break;
                    string candidateName = branch.Id == 1 ? tpl.Suffix : $"{tpl.Suffix} - CN{branch.Id}";
                    if (!existingNames.Contains(candidateName))
                    {
                        newCourts.Add(new Court
                        {
                            BranchId = branch.Id,
                            CourtTypeId = tpl.TypeId,
                            Name = candidateName,
                            Capacity = tpl.Cap,
                            Status = tpl.Status
                        });
                    }
                }
                if (newCourts.Count > 0)
                {
                    await context.Courts.AddRangeAsync(newCourts);
                    await context.SaveChangesAsync();
                }
            }

            // Services (10 dịch vụ / chi nhánh)
            var existingSvcNames = await context.Services
                .Where(s => s.BranchId == branch.Id && s.DeletedAt == null)
                .Select(s => s.Name)
                .ToListAsync();

            var serviceCatalog = new (string Name, string Unit, decimal Price, int Stock, bool Active)[]
            {
                ("Nước suối Aquafina", "Chai", 10000m, 120, true),
                ("Nước tăng lực RedBull", "Lon", 20000m, 80, true),
                ("Trà chanh giải nhiệt", "Ly", 15000m, 60, true),
                ("Nước bù khoáng Revive", "Chai", 15000m, 95, true),
                ("Thuê áo tập / bóng", "Bộ", 30000m, 25, true),
                ("Thuê vợt cầu lông / Pickleball", "Cây", 40000m, 20, true),
                ("Khăn lạnh thể thao", "Cái", 5000m, 150, true),
                ("Nước dừa tươi đóng chai", "Chai", 22000m, 4, true),       // Sắp hết hàng
                ("Bóng Pickleball thi đấu (3 quả)", "Hộp", 90000m, 15, true),
                ("Trà sữa Matcha (Ngừng bán)", "Ly", 30000m, 0, false),       // Tạm ngừng
                ("Nước ép cam tươi", "Ly", 28000m, 30, true),
                ("Sữa đậu nành Fami", "Hộp", 10000m, 70, true),
                ("Thuê giày đá bóng sân cỏ nhân tạo", "Đôi", 50000m, 18, true),
                ("Thuê găng tay thủ môn", "Đôi", 35000m, 12, true)
            };

            var missingSvcs = serviceCatalog
                .Where(s => !existingSvcNames.Contains(s.Name))
                .Select(s => new Service
                {
                    BranchId = branch.Id,
                    Name = s.Name,
                    Unit = s.Unit,
                    Price = s.Price,
                    StockQty = s.Stock,
                    IsActive = s.Active
                })
                .ToList();
            if (missingSvcs.Count > 0)
            {
                await context.Services.AddRangeAsync(missingSvcs);
                await context.SaveChangesAsync();
            }

            // CounterProducts (14 sản phẩm / chi nhánh: Thực phẩm & Dụng cụ, đủ tồn cao / tồn thấp / hết hàng / tạm khóa)
            var existingProdCodes = await context.CounterProducts
                .Where(p => p.BranchId == branch.Id && p.DeletedAt == null)
                .Select(p => p.Code)
                .ToListAsync();

            var productCatalog = new (string Code, string Name, string Category, string Unit, decimal Price, int Stock, bool Active)[]
            {
                ("TP-001", "Nước suối Aquafina 500ml", "Thực phẩm & Đồ uống", "Chai", 10000m, 140, true),
                ("TP-002", "Nước tăng lực RedBull", "Thực phẩm & Đồ uống", "Lon", 20000m, 85, true),
                ("TP-003", "Nước bù khoáng Revive", "Thực phẩm & Đồ uống", "Chai", 15000m, 95, true),
                ("TP-004", "Trà chanh giải nhiệt", "Thực phẩm & Đồ uống", "Ly", 15000m, 60, true),
                ("TP-005", "Bánh mì sandwich năng lượng", "Thực phẩm & Đồ uống", "Phần", 25000m, 35, true),
                ("TP-006", "Thanh Protein Bar bổ sung", "Thực phẩm & Đồ uống", "Thanh", 35000m, 3, true),     // Tồn thấp
                ("TP-007", "Cà phê sữa đá pha sẵn", "Thực phẩm & Đồ uống", "Ly", 22000m, 0, true),           // Hết hàng (test nhập kho)
                ("TP-008", "Nước điện giải Pocari Sweat", "Thực phẩm & Đồ uống", "Chai", 18000m, 110, true),
                ("TP-009", "Sữa chua uống Probi", "Thực phẩm & Đồ uống", "Lốc", 26000m, 45, true),
                ("TP-010", "Xúc xích nướng nóng", "Thực phẩm & Đồ uống", "Cây", 15000m, 4, true),             // Tồn thấp
                ("TP-011", "Mì ly Omachi ăn liền", "Thực phẩm & Đồ uống", "Ly", 18000m, 0, true),             // Hết hàng
                ("DC-001", "Quấn cán vợt Yonex", "Dụng cụ thể thao", "Cuộn", 25000m, 65, true),
                ("DC-002", "Ống cầu lông Hải Yến (12 quả)", "Dụng cụ thể thao", "Ống", 240000m, 28, true),
                ("DC-003", "Thuê vợt cầu lông / Pickleball", "Dụng cụ thể thao", "Cây", 40000m, 20, true),
                ("DC-004", "Thuê bóng đá số 5 & áo tập", "Dụng cụ thể thao", "Bộ", 30000m, 25, true),
                ("DC-005", "Tất thể thao chống trượt", "Dụng cụ thể thao", "Đôi", 45000m, 2, true),           // Tồn thấp
                ("DC-006", "Khăn lạnh thể thao", "Dụng cụ thể thao", "Cái", 5000m, 120, true),
                ("DC-007", "Băng gối thể thao Pro (Tạm khóa)", "Dụng cụ thể thao", "Cái", 85000m, 12, false), // Tạm khóa
                ("DC-008", "Bóng Pickleball thi đấu Joola", "Dụng cụ thể thao", "Quả", 65000m, 36, true),
                ("DC-009", "Băng cổ tay thấm mồ hôi", "Dụng cụ thể thao", "Cặp", 35000m, 42, true),
                ("DC-010", "Túi rút đựng giày SportChain", "Dụng cụ thể thao", "Cái", 55000m, 18, true)
            };

            var missingProds = productCatalog
                .Where(p => !existingProdCodes.Contains(p.Code))
                .Select(p => new CounterProduct
                {
                    BranchId = branch.Id,
                    Code = p.Code,
                    Name = p.Name,
                    Category = p.Category,
                    Unit = p.Unit,
                    Price = p.Price,
                    StockQty = p.Stock,
                    IsActive = p.Active
                })
                .ToList();
            if (missingProds.Count > 0)
            {
                await context.CounterProducts.AddRangeAsync(missingProds);
                await context.SaveChangesAsync();
            }
        }

        // 3. Bổ sung Tài khoản đa vai trò & trạng thái (~18 tài khoản toàn hệ thống)
        var hasher = new PasswordHasher();
        var branchQ7 = allBranches.FirstOrDefault(b => b.Name.Contains("Quận 7"));
        var branchDongDa = allBranches.FirstOrDefault(b => b.Name.Contains("Đống Đa"));
        var branchThuDuc = allBranches.FirstOrDefault(b => b.Name.Contains("Thủ Đức"));
        var branchHaiChau = allBranches.FirstOrDefault(b => b.Name.Contains("Hải Châu"));

        var extraUsers = new (long RoleId, long? BranchId, string Name, string Email, string Phone, string Pass, UserStatus Status)[]
        {
            (2, branchQ7?.Id, "Quản lý Quận 7", "manager.cn2@sportchain.vn", "0977777702", "Manager@123", UserStatus.Active),
            (2, branchDongDa?.Id, "Quản lý Đống Đa", "manager.cn3@sportchain.vn", "0977777703", "Manager@123", UserStatus.Active),
            (2, branchThuDuc?.Id, "Quản lý Thủ Đức", "manager.cn4@sportchain.vn", "0977777704", "Manager@123", UserStatus.Active),
            (2, branchHaiChau?.Id, "Quản lý Hải Châu (Tạm khóa)", "manager.cn5@sportchain.vn", "0977777705", "Manager@123", UserStatus.Locked),
            (3, cn1.Id, "Thu ngân Trần Minh Anh", "staff2.cn1@sportchain.vn", "0966666602", "Staff@123", UserStatus.Active),
            (3, cn1.Id, "Nhân viên Lê Quốc Bảo (Tạm khóa)", "staff3.cn1@sportchain.vn", "0966666603", "Staff@123", UserStatus.Locked),
            (3, branchQ7?.Id, "Lễ tân Nguyễn Thảo Vy", "staff.cn2@sportchain.vn", "0966666604", "Staff@123", UserStatus.Active),
            (3, branchQ7?.Id, "Thu ngân Phạm Gia Huy", "staff2.cn2@sportchain.vn", "0966666605", "Staff@123", UserStatus.Active),
            (3, branchDongDa?.Id, "Lễ tân Vũ Hải Đăng", "staff.cn3@sportchain.vn", "0966666606", "Staff@123", UserStatus.Active),
            (3, branchThuDuc?.Id, "Lễ tân Đỗ Ngọc Hân", "staff.cn4@sportchain.vn", "0966666607", "Staff@123", UserStatus.Active),
            (3, branchHaiChau?.Id, "Lễ tân Ngô Minh Quân", "staff.cn5@sportchain.vn", "0966666608", "Staff@123", UserStatus.Active),
            (3, branchDongDa?.Id, "Thu ngân Bùi Phương Thảo", "staff2.cn3@sportchain.vn", "0966666609", "Staff@123", UserStatus.Active),
            (3, branchThuDuc?.Id, "Thu ngân Hoàng Đức Thắng", "staff2.cn4@sportchain.vn", "0966666610", "Staff@123", UserStatus.Locked),
            (4, null, "Khách hàng Lê Tuấn Kiệt", "tuankiet@gmail.com", "0912345601", "Customer@123", UserStatus.Active),
            (4, null, "Khách hàng Phạm Mai Linh", "mailinh@gmail.com", "0912345602", "Customer@123", UserStatus.Active),
            (4, null, "Đội bóng FPT United", "fptunited@gmail.com", "0912345603", "Customer@123", UserStatus.Active),
            (4, null, "CLB Pickleball Sài Gòn", "picklesg@gmail.com", "0912345604", "Customer@123", UserStatus.Active),
            (4, null, "Khách hàng vi phạm (Tạm khóa)", "locked.cust@gmail.com", "0912345605", "Customer@123", UserStatus.Locked),
            (4, null, "CLB Cầu Lông Thăng Long", "thanglong.cl@gmail.com", "0912345606", "Customer@123", UserStatus.Active),
            (4, null, "FC Ngân Hàng Vietcombank", "fcvcb@gmail.com", "0912345607", "Customer@123", UserStatus.Active),
            (4, null, "Nguyễn Đức Mạnh", "ducmanh@gmail.com", "0912345608", "Customer@123", UserStatus.Active),
            (4, null, "Trần Thị Ngọc Ánh", "ngocanh@gmail.com", "0912345609", "Customer@123", UserStatus.Active),
            (4, null, "CLB Pickleball Hà Nội", "picklehanoi@gmail.com", "0912345610", "Customer@123", UserStatus.Active),
            (4, null, "FC Công Nghệ AI", "fcai@gmail.com", "0912345611", "Customer@123", UserStatus.Active),
            (4, null, "Lý Hoàng Long", "hoanglong@gmail.com", "0912345612", "Customer@123", UserStatus.Active),
            (4, null, "Đặng Thùy Chi", "thuychi@gmail.com", "0912345613", "Customer@123", UserStatus.Active),
            (4, null, "CLB Thể Thao Quận 7", "clbq7@gmail.com", "0912345614", "Customer@123", UserStatus.Active),
            (4, null, "Tài khoản Spam (Tạm khóa)", "spam.user@gmail.com", "0912345615", "Customer@123", UserStatus.Locked)
        };

        foreach (var u in extraUsers)
        {
            if (!await context.Users.AnyAsync(x => x.Email == u.Email))
            {
                await context.Users.AddAsync(new User
                {
                    RoleId = u.RoleId,
                    BranchId = u.BranchId,
                    FullName = u.Name,
                    Email = u.Email,
                    Phone = u.Phone,
                    PasswordHash = hasher.HashPassword(u.Pass),
                    Status = u.Status
                });
            }
        }
        await context.SaveChangesAsync();

        // 4. Seed thêm Booking cho TẤT CẢ chi nhánh hoạt động (CN1..CN5) với đa trạng thái & ngày
        var customers = await context.Users.Where(u => u.RoleId == 4 && u.DeletedAt == null).OrderBy(u => u.Id).ToListAsync();
        if (customers.Count > 0)
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            var existingBookingCodes = await context.Bookings.Select(b => b.Code).ToListAsync();

            foreach (var branch in allBranches.Where(b => b.Status == BranchStatus.Active))
            {
                var bCourts = await context.Courts.Where(c => c.BranchId == branch.Id && c.Status == CourtStatus.Active && c.DeletedAt == null).OrderBy(c => c.Id).ToListAsync();
                var bSlots = await context.TimeSlots.Where(t => t.BranchId == branch.Id).OrderBy(t => t.SlotIndex).ToListAsync();
                if (bCourts.Count == 0 || bSlots.Count < 16) continue;

                var branchBookings = new List<(string Code, int CourtIdx, int SlotIdx, DateOnly Date, decimal Price, BookingStatus Status, BookingPaymentStatus Pay)>
                {
                    ($"BK-CN{branch.Id}-001", 0, 10, today, 400000m, BookingStatus.Confirmed, BookingPaymentStatus.Deposited),
                    ($"BK-CN{branch.Id}-002", 0, 11, today, 450000m, BookingStatus.CheckedIn, BookingPaymentStatus.Deposited),
                    ($"BK-CN{branch.Id}-003", 1 % bCourts.Count, 12, today, 450000m, BookingStatus.Holding, BookingPaymentStatus.Unpaid),
                    ($"BK-CN{branch.Id}-004", 1 % bCourts.Count, 3, today, 300000m, BookingStatus.Completed, BookingPaymentStatus.Paid),
                    ($"BK-CN{branch.Id}-005", 2 % bCourts.Count, 13, today.AddDays(-1), 350000m, BookingStatus.Completed, BookingPaymentStatus.Paid),
                    ($"BK-CN{branch.Id}-006", 2 % bCourts.Count, 14, today.AddDays(1), 400000m, BookingStatus.Confirmed, BookingPaymentStatus.Deposited),
                    ($"BK-CN{branch.Id}-007", 3 % bCourts.Count, 8, today.AddDays(-2), 320000m, BookingStatus.Completed, BookingPaymentStatus.Paid),
                    ($"BK-CN{branch.Id}-008", 3 % bCourts.Count, 9, today.AddDays(-3), 280000m, BookingStatus.Cancelled, BookingPaymentStatus.Refunded),
                    ($"BK-CN{branch.Id}-009", 4 % bCourts.Count, 15, today.AddDays(-5), 420000m, BookingStatus.NoShow, BookingPaymentStatus.Deposited),
                    ($"BK-CN{branch.Id}-010", 4 % bCourts.Count, 7, today.AddDays(2), 360000m, BookingStatus.Confirmed, BookingPaymentStatus.Deposited)
                };

                for (int i = 0; i < branchBookings.Count; i++)
                {
                    var item = branchBookings[i];
                    if (existingBookingCodes.Contains(item.Code)) continue;
                    existingBookingCodes.Add(item.Code);

                    var cust = customers[(i + (int)branch.Id) % customers.Count];
                    var court = bCourts[item.CourtIdx];
                    var slot = bSlots[item.SlotIdx];
                    decimal deposit = Math.Round(item.Price * 0.3m, 0);
                    decimal paid = item.Pay switch
                    {
                        BookingPaymentStatus.Paid => item.Price,
                        BookingPaymentStatus.Deposited => deposit,
                        _ => 0m
                    };

                    var startAtUtc = DateTime.SpecifyKind(item.Date.ToDateTime(slot.StartTime), DateTimeKind.Local).ToUniversalTime();
                    var endAtUtc = DateTime.SpecifyKind(item.Date.ToDateTime(slot.EndTime), DateTimeKind.Local).ToUniversalTime();
                    var booking = new Booking
                    {
                        Code = item.Code,
                        BranchId = branch.Id,
                        CustomerId = cust.Id,
                        PlayDate = item.Date,
                        StartAt = startAtUtc,
                        EndAt = endAtUtc,
                        Source = i % 2 == 0 ? BookingSource.Online : BookingSource.Counter,
                        Status = item.Status,
                        PaymentStatus = item.Pay,
                        SlotAmount = item.Price,
                        TotalAmount = item.Price,
                        DepositPercentSnapshot = 30,
                        DepositAmount = deposit,
                        PaidAmount = paid,
                        HoldExpiresAt = DateTime.UtcNow.AddMinutes(15),
                        QrSecret = Guid.NewGuid().ToString("N"),
                        CreatedByUserId = cust.Id,
                        CheckedInAt = item.Status is BookingStatus.CheckedIn or BookingStatus.Completed ? DateTime.UtcNow.AddMinutes(-30) : null,
                        CompletedAt = item.Status == BookingStatus.Completed ? DateTime.UtcNow : null,
                        CancelType = item.Status switch
                        {
                            BookingStatus.Cancelled => CancelType.Customer,
                            BookingStatus.NoShow => CancelType.NoShow,
                            BookingStatus.Expired => CancelType.Expired,
                            _ => null
                        },
                        CancelReason = item.Status switch
                        {
                            BookingStatus.Cancelled => "Khách báo bận đổi lịch",
                            BookingStatus.NoShow => "Khách không đến nhận sân quá 15 phút",
                            BookingStatus.Expired => "Hết hạn giữ chỗ 15 phút chưa cọc",
                            _ => null
                        },
                        CancelledAt = item.Status is BookingStatus.Cancelled or BookingStatus.NoShow or BookingStatus.Expired
                            ? DateTime.UtcNow.AddDays(-2)
                            : null,
                        Note = $"Đơn mẫu {branch.Name}"
                    };
                    booking.Slots.Add(new BookingSlot
                    {
                        CourtId = court.Id,
                        SlotId = slot.Id,
                        SlotDate = item.Date,
                        StartAt = startAtUtc,
                        EndAt = endAtUtc,
                        SlotTypeSnapshot = slot.SlotType,
                        DayTypeSnapshot = item.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? DayType.Weekend : DayType.Weekday,
                        PriceSnapshot = item.Price,
                        Status = item.Status == BookingStatus.Cancelled ? BookingSlotStatus.Released : BookingSlotStatus.Active
                    });
                    await context.Bookings.AddAsync(booking);
                }
                await context.SaveChangesAsync();
            }
        }

        // 5. Seed Hóa đơn (Invoices + InvoiceItems) rải đều 25 ngày gần nhất cho Biểu đồ cột đường & Doanh thu mặt hàng
        {
            var existingInvNos = await context.Invoices.Select(x => x.InvoiceNo).ToListAsync();
            var activeBranches = allBranches.Where(b => b.Status == BranchStatus.Active).Take(5).ToList();
            var now = DateTime.UtcNow;

            foreach (var branch in activeBranches)
            {
                var products = await context.CounterProducts
                    .Where(p => p.BranchId == branch.Id && p.DeletedAt == null && p.IsActive)
                    .OrderBy(p => p.Id)
                    .ToListAsync();
                if (products.Count < 4) continue;

                // Mỗi chi nhánh tạo 10 hóa đơn rải đều trong 22 ngày gần nhất (cả BookingBill & CounterOnly, Cash & Transfer)
                int[] dayOffsets = { 0, 1, 2, 3, 5, 7, 10, 13, 17, 21 };
                for (int i = 0; i < dayOffsets.Length; i++)
                {
                    string invNo = $"SEED-INV-{branch.Id:D2}-{i + 1:D3}";
                    if (existingInvNos.Contains(invNo)) continue;
                    existingInvNos.Add(invNo);

                    var issuedAt = now.AddDays(-dayOffsets[i]).AddHours(-i);
                    bool isBookingBill = i % 2 == 0;
                    decimal courtFee = isBookingBill ? 300000m + (i * 40000m) : 0m;
                    var p1 = products[i % Math.Min(8, products.Count)];
                    var p2 = products[(i + 3) % Math.Min(12, products.Count)];
                    int q1 = 2 + (i % 5);
                    int q2 = 1 + (i % 4);
                    decimal suppAmt = (p1.Price * q1) + (p2.Price * q2);
                    decimal discount = i is 2 or 7 ? 20000m : 0m;
                    decimal total = courtFee + suppAmt - discount;

                    var inv = new Invoice
                    {
                        BranchId = branch.Id,
                        InvoiceNo = invNo,
                        SaleMode = isBookingBill ? "BookingBill" : "CounterOnly",
                        CustomerName = customers.Count > 0 ? customers[(i + (int)branch.Id) % customers.Count].FullName : "Khách lẻ tại quầy",
                        CustomerPhone = customers.Count > 0 ? customers[(i + (int)branch.Id) % customers.Count].Phone : "0909111222",
                        PaymentMethod = i % 2 == 0 ? PaymentMethod.Transfer : PaymentMethod.Cash,
                        CourtFee = courtFee,
                        SupplementAmount = suppAmt,
                        SupplementSummary = $"{p1.Name} x{q1}, {p2.Name} x{q2}",
                        DiscountAmount = discount,
                        TotalAmount = total,
                        IssuedAt = issuedAt,
                        IssuedByName = "Thu ngân hệ thống"
                    };

                    if (isBookingBill)
                    {
                        inv.Items.Add(new InvoiceItem
                        {
                            ItemType = InvoiceItemType.Slot,
                            Description = $"Tiền thuê sân - {branch.Name}",
                            Quantity = 1,
                            UnitPrice = courtFee,
                            Amount = courtFee
                        });
                    }
                    inv.Items.Add(new InvoiceItem
                    {
                        CounterProductId = p1.Id,
                        ItemType = InvoiceItemType.Supplement,
                        Description = p1.Name,
                        Quantity = q1,
                        UnitPrice = p1.Price,
                        Amount = p1.Price * q1
                    });
                    inv.Items.Add(new InvoiceItem
                    {
                        CounterProductId = p2.Id,
                        ItemType = InvoiceItemType.Supplement,
                        Description = p2.Name,
                        Quantity = q2,
                        UnitPrice = p2.Price,
                        Amount = p2.Price * q2
                    });

                    await context.Invoices.AddAsync(inv);
                }
            }
            await context.SaveChangesAsync();
        }

        // 6. Bổ sung AuditLogs lên ~12 bản ghi đa dạng hành động
        if (await context.AuditLogs.CountAsync() < 10)
        {
            var staffUser = await context.Users.FirstOrDefaultAsync(u => u.Email == "staff.cn1@sportchain.vn");
            var mgrUser = await context.Users.FirstOrDefaultAsync(u => u.Email == "manager.cn1@sportchain.vn");

            var extraLogs = new List<AuditLog>
            {
                new() { ActorUserId = mgrUser?.Id, ActorRole = "BRANCH_MANAGER", PerformedByName = mgrUser?.FullName ?? "Quản lý CN1", BranchId = cn1.Id, Action = "IMPORT_STOCK", EntityType = "CounterProduct", EntityId = 1, NewValue = "Nhập kho Nước suối Aquafina (+50 chai)" },
                new() { ActorUserId = staffUser?.Id, ActorRole = "STAFF", PerformedByName = staffUser?.FullName ?? "Lễ tân", BranchId = cn1.Id, Action = "POS_CHECKOUT", EntityType = "Invoice", EntityId = 1, NewValue = "Thanh toán hóa đơn gộp sân & đồ quầy" },
                new() { ActorUserId = adminUser.Id, ActorRole = "ADMIN", PerformedByName = adminUser.FullName, BranchId = branchQ7?.Id ?? cn1.Id, Action = "CREATE_BRANCH", EntityType = "Branch", EntityId = branchQ7?.Id ?? 2, NewValue = "Mở rộng chi nhánh Quận 7 & Đống Đa" },
                new() { ActorUserId = adminUser.Id, ActorRole = "ADMIN", PerformedByName = adminUser.FullName, BranchId = cn1.Id, Action = "TOGGLE_PRODUCT", EntityType = "CounterProduct", EntityId = 14, NewValue = "Tạm khóa Băng gối thể thao Pro" },
                new() { ActorUserId = mgrUser?.Id, ActorRole = "BRANCH_MANAGER", PerformedByName = mgrUser?.FullName ?? "Quản lý CN1", BranchId = cn1.Id, Action = "TOGGLE_COURT_MAINTENANCE", EntityType = "Court", EntityId = 5, NewValue = "Bảo trì định kỳ lưới & đèn chiếu sáng" },
                new() { ActorUserId = adminUser.Id, ActorRole = "ADMIN", PerformedByName = adminUser.FullName, BranchId = branchDongDa?.Id ?? cn1.Id, Action = "CREATE_ACCOUNT", EntityType = "User", EntityId = 10, NewValue = "Cấp tài khoản Quản lý khu vực Đống Đa" }
            };
            await context.AuditLogs.AddRangeAsync(extraLogs);
            await context.SaveChangesAsync();
        }

        // 7. Seed dữ liệu 14 ngày liên tiếp cho Biểu đồ cột-đường (Doanh thu & Tỷ lệ lấp đầy từng ngày)
        await SeedChartTrendDataAsync(context, allBranches, customers);
    }

    private static async Task SeedChartTrendDataAsync(
        AppDbContext context,
        List<Branch> allBranches,
        List<User> customers)
    {
        if (customers.Count == 0) return;

        var activeBranches = allBranches.Where(b => b.Status == BranchStatus.Active).Take(5).ToList();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        // Số đơn mỗi ngày cho từng chi nhánh (mỗi đơn 3 ca) để tạo đường cong Tỷ lệ lấp đầy ~14%-45%
        int[] dailyPattern = { 7, 9, 11, 6, 8, 10, 7, 6, 8, 9, 5, 7, 10, 8 };

        foreach (var branch in activeBranches)
        {
            var bCourts = await context.Courts
                .Where(c => c.BranchId == branch.Id && c.Status == CourtStatus.Active && c.DeletedAt == null)
                .OrderBy(c => c.Id)
                .ToListAsync();
            var bSlots = await context.TimeSlots
                .Where(t => t.BranchId == branch.Id)
                .OrderBy(t => t.SlotIndex)
                .ToListAsync();
            var products = await context.CounterProducts
                .Where(p => p.BranchId == branch.Id && p.DeletedAt == null && p.IsActive)
                .OrderBy(p => p.Id)
                .ToListAsync();

            if (bCourts.Count == 0 || bSlots.Count < 15) continue;

            for (int dOffset = 0; dOffset < dailyPattern.Length; dOffset++)
            {
                var playDate = today.AddDays(-dOffset);
                string dayPrefix = $"BK-R-{branch.Id}-{playDate:yyyyMMdd}-";
                if (await context.Bookings.AnyAsync(b => b.Code.StartsWith(dayPrefix)))
                    continue;
                int countForDay = dailyPattern[dOffset];

                var usedPairs = await context.BookingSlots
                    .Where(bs => bs.SlotDate == playDate && bs.Status == BookingSlotStatus.Active)
                    .Select(bs => new { bs.CourtId, bs.SlotId })
                    .ToListAsync();
                var usedSet = new HashSet<(long, long)>(usedPairs.Select(x => (x.CourtId, x.SlotId)));

                for (int k = 0; k < countForDay; k++)
                {
                    var court = bCourts[k % bCourts.Count];
                    // Chọn tối đa 3 ca trống trên sân này trong ngày
                    var chosenSlots = new List<TimeSlot>();
                    for (int sIdx = 0; sIdx < bSlots.Count && chosenSlots.Count < 3; sIdx++)
                    {
                        var candidate = bSlots[(k * 3 + sIdx) % bSlots.Count];
                        if (!usedSet.Contains((court.Id, candidate.Id)))
                        {
                            chosenSlots.Add(candidate);
                            usedSet.Add((court.Id, candidate.Id));
                        }
                    }
                    if (chosenSlots.Count == 0) continue;

                    chosenSlots = chosenSlots.OrderBy(s => s.SlotIndex).ToList();
                    decimal unitPrice = 180000m + ((k % 3) * 40000m);
                    decimal courtTotal = unitPrice * chosenSlots.Count;
                    decimal deposit = Math.Round(courtTotal * 0.3m, 0);
                    bool isHoldingToday = dOffset == 0 && k == countForDay - 1;
                    bool isCompleted = dOffset > 0 || k < countForDay - 2;
                    var cust = customers[(dOffset + k + (int)branch.Id) % customers.Count];

                    var startAtUtc = DateTime.SpecifyKind(playDate.ToDateTime(chosenSlots.First().StartTime), DateTimeKind.Local).ToUniversalTime();
                    var endAtUtc = DateTime.SpecifyKind(playDate.ToDateTime(chosenSlots.Last().EndTime), DateTimeKind.Local).ToUniversalTime();

                    var booking = new Booking
                    {
                        Code = $"BK-R-{branch.Id}-{playDate:yyyyMMdd}-{k + 1:D2}",
                        BranchId = branch.Id,
                        CustomerId = cust.Id,
                        PlayDate = playDate,
                        StartAt = startAtUtc,
                        EndAt = endAtUtc,
                        Source = k % 2 == 0 ? BookingSource.Online : BookingSource.Counter,
                        Status = isHoldingToday ? BookingStatus.Holding : (isCompleted ? BookingStatus.Completed : BookingStatus.Confirmed),
                        PaymentStatus = isHoldingToday ? BookingPaymentStatus.Unpaid : (isCompleted ? BookingPaymentStatus.Paid : BookingPaymentStatus.Deposited),
                        SlotAmount = courtTotal,
                        TotalAmount = courtTotal,
                        DepositPercentSnapshot = 30,
                        DepositAmount = deposit,
                        PaidAmount = isHoldingToday ? 0m : (isCompleted ? courtTotal : deposit),
                        HoldExpiresAt = DateTime.UtcNow.AddMinutes(15),
                        QrSecret = Guid.NewGuid().ToString("N"),
                        CreatedByUserId = cust.Id,
                        CheckedInAt = isCompleted ? playDate.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc) : null,
                        CompletedAt = isCompleted ? playDate.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc) : null,
                        Note = $"Dữ liệu biểu đồ {playDate:dd/MM}"
                    };

                    foreach (var sl in chosenSlots)
                    {
                        booking.Slots.Add(new BookingSlot
                        {
                            CourtId = court.Id,
                            SlotId = sl.Id,
                            SlotDate = playDate,
                            StartAt = DateTime.SpecifyKind(playDate.ToDateTime(sl.StartTime), DateTimeKind.Local).ToUniversalTime(),
                            EndAt = DateTime.SpecifyKind(playDate.ToDateTime(sl.EndTime), DateTimeKind.Local).ToUniversalTime(),
                            SlotTypeSnapshot = sl.SlotType,
                            DayTypeSnapshot = playDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? DayType.Weekend : DayType.Weekday,
                            PriceSnapshot = unitPrice,
                            Status = BookingSlotStatus.Active
                        });
                    }
                    await context.Bookings.AddAsync(booking);

                    if (isCompleted && products.Count >= 2)
                    {
                        var prod = products[(dOffset + k) % Math.Min(10, products.Count)];
                        int qty = 2 + (k % 3);
                        decimal suppAmt = prod.Price * qty;
                        var inv = new Invoice
                        {
                            BranchId = branch.Id,
                            Booking = booking,
                            InvoiceNo = $"INV-R-{branch.Id}-{playDate:yyyyMMdd}-{k + 1:D2}",
                            SaleMode = "BookingBill",
                            CustomerName = cust.FullName,
                            CustomerPhone = cust.Phone ?? "0909111222",
                            PaymentMethod = (dOffset + k) % 2 == 0 ? PaymentMethod.Transfer : PaymentMethod.Cash,
                            CourtFee = courtTotal,
                            SupplementAmount = suppAmt,
                            SupplementSummary = $"{prod.Name} x{qty}",
                            DiscountAmount = 0m,
                            TotalAmount = courtTotal + suppAmt,
                            IssuedAt = playDate.ToDateTime(new TimeOnly(9 + (k % 10), 30), DateTimeKind.Utc),
                            IssuedByName = "Thu ngân hệ thống"
                        };
                        inv.Items.Add(new InvoiceItem
                        {
                            ItemType = InvoiceItemType.Slot,
                            Description = $"Tiền sân {court.Name} ({chosenSlots.Count} ca)",
                            Quantity = chosenSlots.Count,
                            UnitPrice = unitPrice,
                            Amount = courtTotal
                        });
                        inv.Items.Add(new InvoiceItem
                        {
                            CounterProductId = prod.Id,
                            ItemType = InvoiceItemType.Supplement,
                            Description = prod.Name,
                            Quantity = qty,
                            UnitPrice = prod.Price,
                            Amount = suppAmt
                        });
                        await context.Invoices.AddAsync(inv);
                    }
                }
            }
            await context.SaveChangesAsync();
        }
    }
}
