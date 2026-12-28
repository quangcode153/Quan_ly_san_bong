using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.WinForms.Services.Network;

namespace BTLtruc_quan.WinForms.Services.Endpoints;

/// <summary>
/// Service tương tác với các Endpoint Lịch sân và Ma trận sân (/api/courts)
/// </summary>
public class CourtScheduleApiService : BaseApiClient
{
    /// <summary>
    /// Lấy danh sách chi nhánh đang hoạt động cho màn hình đặt sân (GET /api/courts/branches)
    /// </summary>
    public static async Task<List<BranchDto>> GetBranchesAsync(CancellationToken cancellationToken = default)
    {
        return await GetAsync<List<BranchDto>>("courts/branches", cancellationToken);
    }

    /// <summary>
    /// Lấy ma trận sân và khung giờ trực quan theo Chi nhánh và Ngày chọn (GET /api/courts/grid)
    /// </summary>
    public static async Task<CourtGridResponseDto> GetCourtMatrixAsync(int branchId, DateTime date, CancellationToken cancellationToken = default)
    {
        string endpoint = $"courts/grid?branchId={branchId}&date={date:yyyy-MM-dd}";
        return await GetAsync<CourtGridResponseDto>(endpoint, cancellationToken);
    }
}
