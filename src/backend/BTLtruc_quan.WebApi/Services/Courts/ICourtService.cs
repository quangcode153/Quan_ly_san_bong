using BTLtruc_quan.Shared.DTOs;

namespace BTLtruc_quan.WebApi.Services.Courts;

public interface ICourtService
{
    Task<ApiResponse<CourtGridResponseDto>> GetCourtGridAsync(long branchId, DateOnly date, CancellationToken cancellationToken = default);
}
