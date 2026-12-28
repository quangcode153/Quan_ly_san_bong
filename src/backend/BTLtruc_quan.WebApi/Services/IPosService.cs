using BTLtruc_quan.Shared.DTOs;

namespace BTLtruc_quan.WebApi.Services;

/// <summary>
/// Giao diện xử lý nghiệp vụ Quầy thu ngân POS (Check-in, Bán dịch vụ, Check-out & In hóa đơn)
/// Căn cứ: doc/specifications/BUSINESS_RULES_AND_STATE_MACHINE.md (QT04, QT07, QT18)
/// </summary>
public interface IPosService
{
    /// <summary>
    /// Check-in nhận sân cho khách hàng (theo mã BookingCode hoặc SĐT)
    /// </summary>
    Task<PosCheckInResponseDto> CheckInAsync(PosCheckInRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Thêm dịch vụ / nước uống / thuê vợt vào đơn đặt đang thi đấu (trừ kho)
    /// </summary>
    Task<BookingServiceDetailDto> AddServiceAsync(PosAddServiceRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Check-out ca sân, tính tiền hạch toán Pha 2, xuất hóa đơn POS và hoàn tất đơn
    /// </summary>
    Task<PosCheckoutResponseDto> CheckoutAsync(PosCheckoutRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lấy chi tiết thông tin đơn đặt phục vụ màn hình POS thu ngân
    /// </summary>
    Task<BookingDto?> GetPosBookingDetailsAsync(int bookingId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lấy danh mục sản phẩm bán tại quầy (Thực phẩm, Đồ uống, Dụng cụ)
    /// </summary>
    Task<List<CounterProductDto>> GetCounterProductsAsync(int branchId, string? category = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Thêm sản phẩm mới vào bảng counter_products
    /// </summary>
    Task<CounterProductDto> CreateCounterProductAsync(CreateCounterProductRequest request, string performerName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cập nhật thông tin / giá / tồn kho sản phẩm tại quầy
    /// </summary>
    Task<CounterProductDto> UpdateCounterProductAsync(int id, UpdateCounterProductRequest request, string performerName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Quản lý chi nhánh nhập kho bổ sung số lượng cho sản phẩm tại quầy của chi nhánh mình
    /// </summary>
    Task<CounterProductDto> ImportCounterProductStockAsync(int productId, int addQuantity, string performerName, string callerRole, int? callerBranchId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tạm khóa (ngừng bán) / mở bán sản phẩm quầy
    /// </summary>
    Task<bool> ToggleCounterProductActiveAsync(int productId, string performerName, string callerRole, int? callerBranchId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Xóa mềm sản phẩm quầy (chỉ Admin)
    /// </summary>
    Task<bool> SoftDeleteCounterProductAsync(int productId, string performerName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Chế độ 1: Tính trực tiếp tại quầy (Bán lẻ thực phẩm / dụng cụ, tạo bill riêng không gắn ca sân)
    /// </summary>
    Task<PosCheckoutResponseDto> ProcessDirectCounterSaleAsync(CounterDirectSaleRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Chế độ 2: Tính theo Bill (Gộp thực phẩm / dụng cụ vào đơn đặt sân)
    /// </summary>
    Task<List<BookingProductItemDto>> AttachProductsToBookingAsync(AttachProductsToBookingRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lấy danh sách thực phẩm bổ sung / dụng cụ đã gộp vào đơn đặt sân
    /// </summary>
    Task<List<BookingProductItemDto>> GetBookingProductsAsync(int bookingId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Thống kê doanh thu từng mặt hàng quầy, số lượng đã bán và dòng tiền (Tiền mặt / Chuyển khoản)
    /// </summary>
    Task<CashFlowSummaryDto> GetProductAndCashFlowAnalyticsAsync(string callerRole, int? callerBranchId, int? requestedBranchId, int days = 30, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lấy danh sách hóa đơn bán lẻ riêng tại quầy (không gộp với đơn đặt sân)
    /// </summary>
    Task<List<InvoiceDto>> GetDirectSaleInvoicesAsync(string callerRole, int? callerBranchId, int? requestedBranchId, DateTime? date, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tổng quan Dashboard toàn chuỗi hoặc 1 chi nhánh kèm dữ liệu biểu đồ cột - đường theo ngày / tháng / quý / năm
    /// </summary>
    Task<DashboardOverviewDto> GetDashboardOverviewAsync(string callerRole, int? callerBranchId, int? requestedBranchId, int days = 7, string groupBy = "day", int? year = null, int? month = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Xuất dữ liệu báo cáo doanh thu hành chính theo tuần / tháng / quý / năm
    /// </summary>
    Task<RevenueReportDto> GetRevenueReportAsync(string callerRole, int? callerBranchId, int? requestedBranchId, string periodType = "month", int? year = null, int? quarter = null, int? month = null, string? preparedByName = null, CancellationToken cancellationToken = default);
}

