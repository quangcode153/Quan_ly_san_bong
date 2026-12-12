using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.WinForms.Services.Network;

namespace BTLtruc_quan.WinForms.Services.Endpoints;

/// <summary>
/// Service tương tác với Backend API Quản trị chi nhánh (/api/branchmanagement)
/// </summary>
public class BranchAdminApiService : BaseApiClient
{
    public static async Task<List<CourtDto>> GetCourtsAsync(int branchId, CancellationToken cancellationToken = default)
    {
        return await GetAsync<List<CourtDto>>($"branchmanagement/courts?branchId={branchId}", cancellationToken);
    }

    public static async Task<CourtDto> CreateCourtAsync(CreateCourtRequest request, string performerName, CancellationToken cancellationToken = default)
    {
        return await PostAsync<CourtDto>($"branchmanagement/courts?performerName={Uri.EscapeDataString(performerName)}", request, cancellationToken);
    }

    public static async Task<bool> SetMaintenanceAsync(int courtId, bool isMaintenance, string performerName, CancellationToken cancellationToken = default)
    {
        return await PutAsync<bool>($"branchmanagement/courts/{courtId}/maintenance?isMaintenance={isMaintenance}&performerName={Uri.EscapeDataString(performerName)}", null, cancellationToken);
    }

    public static async Task<List<CourtPriceDto>> GetPriceRulesAsync(int branchId, CancellationToken cancellationToken = default)
    {
        return await GetAsync<List<CourtPriceDto>>($"branchmanagement/prices?branchId={branchId}", cancellationToken);
    }

    public static async Task<CourtPriceDto> SetPriceRuleAsync(SetCourtPriceRequest request, string performerName, CancellationToken cancellationToken = default)
    {
        return await PostAsync<CourtPriceDto>($"branchmanagement/prices?performerName={Uri.EscapeDataString(performerName)}", request, cancellationToken);
    }

    public static async Task<List<ServiceItemDto>> GetServicesAsync(int branchId, CancellationToken cancellationToken = default)
    {
        return await GetAsync<List<ServiceItemDto>>($"branchmanagement/services?branchId={branchId}", cancellationToken);
    }

    public static async Task<bool> UpdateStockAsync(int serviceItemId, int newStock, string performerName, CancellationToken cancellationToken = default)
    {
        return await PutAsync<bool>($"branchmanagement/services/{serviceItemId}/stock?newStock={newStock}&performerName={Uri.EscapeDataString(performerName)}", null, cancellationToken);
    }

    public static async Task<List<BranchDto>> GetBranchesAsync(CancellationToken cancellationToken = default)
    {
        return await GetAsync<List<BranchDto>>("branchmanagement/branches", cancellationToken);
    }

    public static async Task<BranchDto> CreateBranchAsync(CreateBranchRequest request, CancellationToken cancellationToken = default)
    {
        return await PostAsync<BranchDto>("branchmanagement/branches", request, cancellationToken);
    }

    public static async Task<List<ManagedAccountDto>> GetManagedAccountsAsync(int? branchId = null, string? roleFilter = null, CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (branchId.HasValue && branchId.Value > 0) query.Add($"branchId={branchId.Value}");
        if (!string.IsNullOrWhiteSpace(roleFilter)) query.Add($"roleFilter={Uri.EscapeDataString(roleFilter)}");
        string qs = query.Count > 0 ? "?" + string.Join("&", query) : string.Empty;
        return await GetAsync<List<ManagedAccountDto>>($"branchmanagement/accounts{qs}", cancellationToken);
    }

    public static async Task<ManagedAccountDto> CreateManagedAccountAsync(CreateManagedAccountRequest request, CancellationToken cancellationToken = default)
    {
        return await PostAsync<ManagedAccountDto>("branchmanagement/accounts", request, cancellationToken);
    }

    public static async Task<bool> ToggleAccountStatusAsync(int userId, CancellationToken cancellationToken = default)
    {
        return await PutAsync<bool>($"branchmanagement/accounts/{userId}/toggle-status", null, cancellationToken);
    }

    public static async Task<bool> DeleteAccountAsync(int userId, CancellationToken cancellationToken = default)
    {
        return await DeleteAsync<bool>($"branchmanagement/accounts/{userId}", cancellationToken);
    }

    public static async Task<bool> DeleteCourtAsync(int courtId, string performerName, CancellationToken cancellationToken = default)
    {
        return await DeleteAsync<bool>($"branchmanagement/courts/{courtId}?performerName={Uri.EscapeDataString(performerName)}", cancellationToken);
    }

    public static async Task<bool> ToggleBranchStatusAsync(int branchId, CancellationToken cancellationToken = default)
    {
        return await PutAsync<bool>($"branchmanagement/branches/{branchId}/toggle-status", null, cancellationToken);
    }

    public static async Task<bool> DeleteBranchAsync(int branchId, CancellationToken cancellationToken = default)
    {
        return await DeleteAsync<bool>($"branchmanagement/branches/{branchId}", cancellationToken);
    }
}

