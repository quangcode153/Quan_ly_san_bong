using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WebApi.Services.Security;

namespace BTLtruc_quan.WebApi.Services;

/// <summary>
/// Giao diện xử lý nghiệp vụ Quản trị cơ sở Chi nhánh (Quản lý sân, Bảng giá, Dịch vụ kho)
/// Căn cứ: doc/Đặc tả chức năng - Hệ thống quản lý chuỗi cho thuê sân thể thao.md (Mục 2 & Mục 3)
/// </summary>
public interface IBranchManagementService
{
    // 1. Quản lý Sân thi đấu
    Task<List<CourtDto>> GetCourtsByBranchAsync(int branchId, CancellationToken cancellationToken = default);
    Task<CourtDto> CreateCourtAsync(CreateCourtRequest request, string performerName, CancellationToken cancellationToken = default);
    Task<CourtDto> UpdateCourtAsync(int courtId, UpdateCourtRequest request, string performerName, CancellationToken cancellationToken = default);
    Task<bool> SetCourtMaintenanceStatusAsync(int courtId, bool isMaintenance, string performerName, CancellationToken cancellationToken = default);
    Task<bool> SoftDeleteCourtAsync(int courtId, string performerName, CancellationToken cancellationToken = default);

    // 2. Cấu hình Bảng giá ca sân (Phụ thu cao điểm / cuối tuần)
    Task<List<CourtPriceDto>> GetPriceRulesAsync(int branchId, CancellationToken cancellationToken = default);
    Task<CourtPriceDto> SetCourtPriceAsync(SetCourtPriceRequest request, string performerName, CancellationToken cancellationToken = default);

    // 3. Quản lý danh mục Dịch vụ & Tồn kho
    Task<List<ServiceItemDto>> GetServiceItemsAsync(int branchId, CancellationToken cancellationToken = default);
    Task<ServiceItemDto> CreateServiceItemAsync(CreateServiceItemRequest request, string performerName, CancellationToken cancellationToken = default);
    Task<ServiceItemDto> UpdateServiceItemAsync(int serviceItemId, UpdateServiceItemRequest request, string performerName, CancellationToken cancellationToken = default);
    Task<bool> UpdateStockQuantityAsync(int serviceItemId, int newStock, string performerName, CancellationToken cancellationToken = default);

    // 4. Quản lý Khu vực / Chi nhánh (Admin toàn hệ thống, BranchManager chỉ xem chi nhánh mình)
    Task<List<BranchDto>> GetBranchesAsync(string callerRole, int? callerBranchId, CancellationToken cancellationToken = default);
    Task<BranchDto> CreateBranchAsync(CreateBranchRequest request, string performerName, CancellationToken cancellationToken = default);
    Task<bool> ToggleBranchStatusAsync(int branchId, string performerName, CancellationToken cancellationToken = default);
    Task<bool> SoftDeleteBranchAsync(int branchId, string performerName, CancellationToken cancellationToken = default);

    // 5. Quản lý Tài khoản (Admin tạo Quản lý/Nhân viên toàn hệ thống; BranchManager tạo Nhân viên & xem NV/Khách)
    Task<List<ManagedAccountDto>> GetManagedAccountsAsync(string callerRole, int? callerBranchId, int? filterBranchId, string? roleFilter, CancellationToken cancellationToken = default);
    Task<ManagedAccountDto> CreateManagedAccountAsync(CreateManagedAccountRequest request, string performerName, string callerRole, int? callerBranchId, IPasswordHasher passwordHasher, CancellationToken cancellationToken = default);
    Task<bool> ToggleAccountStatusAsync(int userId, string performerName, string callerRole, int? callerBranchId, CancellationToken cancellationToken = default);
    Task<bool> SoftDeleteAccountAsync(int userId, string performerName, string callerRole, int? callerBranchId, CancellationToken cancellationToken = default);
}

