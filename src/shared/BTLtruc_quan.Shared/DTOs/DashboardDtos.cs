namespace BTLtruc_quan.Shared.DTOs;

public class DashboardBranchItemDto
{
    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public int TotalCourts { get; set; }
    public int ActiveCourts { get; set; }
    public int MaintenanceCourts { get; set; }
    public int TotalBookingsToday { get; set; }
    public int PendingBookingsToday { get; set; }
    public double OccupancyPercent { get; set; }
    public decimal Revenue { get; set; }
}

public class DashboardTrendPointDto
{
    public string Label { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public int BookingCount { get; set; }
    public double OccupancyPercent { get; set; }
}

public class DashboardOverviewDto
{
    public string ScopeLabel { get; set; } = string.Empty;
    public int TotalBranches { get; set; }
    public int TotalCourts { get; set; }
    public int ActiveCourts { get; set; }
    public int MaintenanceCourts { get; set; }
    public decimal TotalRevenue { get; set; }
    public int PendingCount { get; set; }
    public int InUseOrConfirmedSlots { get; set; }
    public int TotalSlots { get; set; }
    public double OccupancyPercent { get; set; }
    public List<DashboardBranchItemDto> Branches { get; set; } = new();
    public List<DashboardTrendPointDto> DailyTrend { get; set; } = new();
    public string GroupBy { get; set; } = "day";
    public int Year { get; set; }
    public int Month { get; set; }
    public string PeriodLabel { get; set; } = string.Empty;
}

public class RevenueReportBranchRowDto
{
    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public int InvoiceCount { get; set; }
    public decimal CourtFee { get; set; }
    public decimal SupplementAmount { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal NetAmount { get; set; }
}

public class RevenueReportItemDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal NetAmount { get; set; }
}

public class RevenueReportDto
{
    public string ReportNumber { get; set; } = string.Empty;
    public string PeriodType { get; set; } = "month";
    public string PeriodTitle { get; set; } = string.Empty;
    public string PeriodRangeLabel { get; set; } = string.Empty;
    public string ScopeLabel { get; set; } = string.Empty;
    public string PreparedByName { get; set; } = string.Empty;
    public DateTime PreparedDate { get; set; }
    public int TotalInvoices { get; set; }
    public decimal GrossTotal { get; set; }
    public decimal TotalDiscount { get; set; }
    public decimal TotalRevenue { get; set; }
    public decimal CourtFeeTotal { get; set; }
    public decimal SupplementTotal { get; set; }
    public decimal CashTotal { get; set; }
    public decimal TransferTotal { get; set; }
    public List<RevenueReportBranchRowDto> BranchRows { get; set; } = new();
    public List<RevenueReportItemDto> Items { get; set; } = new();
}
