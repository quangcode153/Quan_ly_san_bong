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
}
