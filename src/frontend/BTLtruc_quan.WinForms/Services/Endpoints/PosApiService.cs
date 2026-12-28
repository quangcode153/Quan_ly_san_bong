using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.WinForms.Services.Network;

namespace BTLtruc_quan.WinForms.Services.Endpoints;

/// <summary>
/// Service tương tác với Backend API POS Thu ngân tại quầy (/api/pos)
/// </summary>
public class PosApiService : BaseApiClient
{
    /// <summary>
    /// Check-in nhận sân cho khách hàng (QT04)
    /// </summary>
    public static async Task<PosCheckInResponseDto> CheckInAsync(PosCheckInRequest request, CancellationToken cancellationToken = default)
    {
        return await PostAsync<PosCheckInResponseDto>("pos/checkin", request, cancellationToken);
    }

    /// <summary>
    /// Bán thêm dịch vụ / nước uống / thuê dụng cụ vào đơn (trừ kho)
    /// </summary>
    public static async Task<BookingServiceDetailDto> AddServiceAsync(PosAddServiceRequest request, CancellationToken cancellationToken = default)
    {
        return await PostAsync<BookingServiceDetailDto>("pos/add-service", request, cancellationToken);
    }

    /// <summary>
    /// Check-out thanh toán nốt tiền dư, tạo hóa đơn POS và hoàn tất đơn (QT07)
    /// </summary>
    public static async Task<PosCheckoutResponseDto> CheckoutAsync(PosCheckoutRequest request, CancellationToken cancellationToken = default)
    {
        return await PostAsync<PosCheckoutResponseDto>("pos/checkout", request, cancellationToken);
    }

    /// <summary>
    /// Lấy chi tiết đơn đặt phục vụ hiển thị màn hình POS
    /// </summary>
    public static async Task<BookingDto> GetBookingDetailsAsync(int bookingId, CancellationToken cancellationToken = default)
    {
        return await GetAsync<BookingDto>($"pos/booking/{bookingId}", cancellationToken);
    }

    /// <summary>
    /// Lấy danh mục sản phẩm bán tại quầy (Thực phẩm & Dụng cụ)
    /// </summary>
    public static async Task<List<CounterProductDto>> GetCounterProductsAsync(int branchId, string? category = null, CancellationToken cancellationToken = default)
    {
        string url = $"pos/products?branchId={branchId}";
        if (!string.IsNullOrWhiteSpace(category))
        {
            url += $"&category={Uri.EscapeDataString(category)}";
        }
        return await GetAsync<List<CounterProductDto>>(url, cancellationToken);
    }

    /// <summary>
    /// Chế độ 1: Tính tiền trực tiếp tại quầy (Bán lẻ không gắn đơn sân)
    /// </summary>
    public static async Task<PosCheckoutResponseDto> ProcessDirectCounterSaleAsync(CounterDirectSaleRequest request, CancellationToken cancellationToken = default)
    {
        return await PostAsync<PosCheckoutResponseDto>("pos/counter-sale", request, cancellationToken);
    }

    public static async Task<List<InvoiceDto>> GetDirectInvoicesAsync(int? branchId = null, DateTime? date = null, CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (branchId.HasValue && branchId.Value > 0) query.Add($"branchId={branchId.Value}");
        if (date.HasValue) query.Add($"date={date.Value:yyyy-MM-dd}");
        string path = query.Count > 0 ? $"pos/direct-invoices?{string.Join("&", query)}" : "pos/direct-invoices";
        return await GetAsync<List<InvoiceDto>>(path, cancellationToken);
    }

    /// <summary>
    /// Chế độ 2: Gộp thực phẩm / dụng cụ vào Bill của đơn đặt sân
    /// </summary>
    public static async Task<List<BookingProductItemDto>> AttachProductsToBookingAsync(AttachProductsToBookingRequest request, CancellationToken cancellationToken = default)
    {
        return await PostAsync<List<BookingProductItemDto>>("pos/booking-add-products", request, cancellationToken);
    }

    /// <summary>
    /// Lấy danh sách sản phẩm đã gộp vào đơn đặt sân
    /// </summary>
    public static async Task<List<BookingProductItemDto>> GetBookingProductsAsync(int bookingId, CancellationToken cancellationToken = default)
    {
        return await GetAsync<List<BookingProductItemDto>>($"pos/booking/{bookingId}/products", cancellationToken);
    }

    /// <summary>
    /// Admin tạo sản phẩm mới tại quầy (tồn kho ban đầu mặc định = 0)
    /// </summary>
    public static async Task<CounterProductDto> CreateCounterProductAsync(CreateCounterProductRequest request, string performerName, CancellationToken cancellationToken = default)
    {
        return await PostAsync<CounterProductDto>($"pos/products?performerName={Uri.EscapeDataString(performerName)}", request, cancellationToken);
    }

    /// <summary>
    /// Quản lý chi nhánh nhập kho (+SL) cho sản phẩm tại quầy của chi nhánh mình
    /// </summary>
    public static async Task<CounterProductDto> ImportCounterProductStockAsync(int productId, int addQuantity, string performerName, CancellationToken cancellationToken = default)
    {
        return await PutAsync<CounterProductDto>($"pos/products/{productId}/stock?addQuantity={addQuantity}&performerName={Uri.EscapeDataString(performerName)}", null, cancellationToken);
    }

    /// <summary>
    /// Thống kê doanh thu từng mặt hàng quầy, số lượng bán được và dòng tiền
    /// </summary>
    public static async Task<CashFlowSummaryDto> GetProductAndCashFlowAnalyticsAsync(int? branchId = null, int days = 30, CancellationToken cancellationToken = default)
    {
        string url = $"pos/analytics/products-cashflow?days={days}";
        if (branchId.HasValue && branchId.Value > 0)
            url += $"&branchId={branchId.Value}";
        return await GetAsync<CashFlowSummaryDto>(url, cancellationToken);
    }

    /// <summary>
    /// Lấy tổng quan Dashboard toàn chuỗi hoặc theo 1 chi nhánh kèm dữ liệu biểu đồ cột - đường (ngày / tháng / quý / năm)
    /// </summary>
    public static async Task<DashboardOverviewDto> GetDashboardOverviewAsync(
        int? branchId = null,
        int days = 7,
        string groupBy = "day",
        int? year = null,
        int? month = null,
        CancellationToken cancellationToken = default)
    {
        string url = $"pos/analytics/dashboard-overview?days={days}&groupBy={Uri.EscapeDataString(groupBy)}";
        if (branchId.HasValue && branchId.Value > 0)
            url += $"&branchId={branchId.Value}";
        if (year.HasValue && year.Value >= 2000)
            url += $"&year={year.Value}";
        if (month.HasValue && month.Value >= 1 && month.Value <= 12)
            url += $"&month={month.Value}";
        return await GetAsync<DashboardOverviewDto>(url, cancellationToken);
    }

    /// <summary>
    /// Lấy dữ liệu báo cáo doanh thu hành chính theo tuần / tháng / quý / năm
    /// </summary>
    public static async Task<RevenueReportDto> GetRevenueReportAsync(
        int? branchId,
        string periodType,
        int year,
        int? quarter = null,
        int? month = null,
        string? preparedBy = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>
        {
            $"periodType={Uri.EscapeDataString(periodType)}",
            $"year={year}"
        };
        if (branchId.HasValue && branchId.Value > 0)
            query.Add($"branchId={branchId.Value}");
        if (quarter.HasValue && quarter.Value >= 1 && quarter.Value <= 4)
            query.Add($"quarter={quarter.Value}");
        if (month.HasValue && month.Value >= 1 && month.Value <= 12)
            query.Add($"month={month.Value}");
        if (!string.IsNullOrWhiteSpace(preparedBy))
            query.Add($"preparedBy={Uri.EscapeDataString(preparedBy)}");

        return await GetAsync<RevenueReportDto>($"pos/analytics/revenue-report?{string.Join("&", query)}", cancellationToken);
    }

    public static async Task<bool> ToggleCounterProductActiveAsync(int productId, CancellationToken cancellationToken = default)
    {
        return await PutAsync<bool>($"pos/products/{productId}/toggle-active", null, cancellationToken);
    }

    public static async Task<bool> DeleteCounterProductAsync(int productId, CancellationToken cancellationToken = default)
    {
        return await DeleteAsync<bool>($"pos/products/{productId}", cancellationToken);
    }
}

