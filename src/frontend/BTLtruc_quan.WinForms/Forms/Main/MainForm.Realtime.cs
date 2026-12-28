using System.Drawing.Drawing2D;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WinForms.Controls.Badges;
using BTLtruc_quan.WinForms.Controls.Buttons;
using BTLtruc_quan.WinForms.Controls.Cards;
using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Controls.Grids;
using BTLtruc_quan.WinForms.Controls.Inputs;
using BTLtruc_quan.WinForms.Controls.Views;
using BTLtruc_quan.WinForms.Services.Endpoints;
using BTLtruc_quan.WinForms.Services.Network;
using BTLtruc_quan.WinForms.Services.Realtime;
using FontAwesome.Sharp;

namespace BTLtruc_quan.WinForms.Forms;

public partial class MainForm : Form
{
    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await CheckBackendHealthAsync();
        await Task.WhenAll(
            LoadGlobalBranchesAsync(),
            LoadMatrixDataAsync(),
            LoadDashboardOverviewAsync(),
            InitializeRealtimeAsync()
        );
    }

    private async Task CheckBackendHealthAsync()
    {
        try
        {
            string baseRoot = NetworkConfig.BaseApiUrl.Replace("/api", "", StringComparison.OrdinalIgnoreCase).TrimEnd('/');
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            using var response = await http.GetAsync($"{baseRoot}/swagger/v1/swagger.json");
            _isBackendHttpOnline = true;
        }
        catch
        {
            _isBackendHttpOnline = false;
        }

        if (IsDisposed || Disposing) return;

        if (_isBackendHttpOnline)
            _badgeShiftStatus.SetStatus("Available", "Online");
        else
            _badgeShiftStatus.SetStatus("Maintenance", "Offline");
    }

    private void HandleSessionExpired()
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(HandleSessionExpired));
            return;
        }

        MessageBox.Show("Phiên làm việc của bạn đã hết hạn (401 Unauthorized). Vui lòng đăng nhập lại để tiếp tục thao tác.",
            "Hết hạn phiên làm việc", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private async Task InitializeRealtimeAsync()
    {
        try
        {
            _courtRealtimeClient = new CourtRealtimeClient();
            _courtRealtimeClient.OnCellUpdated += HandleRealtimeCellUpdated;
            _courtRealtimeClient.OnConnectionStateChanged += HandleRealtimeConnectionChanged;
            await _courtRealtimeClient.StartAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Lỗi khởi động SignalR: {ex.Message}");
        }
    }

    private void HandleRealtimeConnectionChanged(bool isConnected, string message)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => HandleRealtimeConnectionChanged(isConnected, message)));
            return;
        }

        if (isConnected)
        {
            _badgeShiftStatus.SetStatus("Available", "Online");
        }
        else if (!_isBackendHttpOnline)
        {
            _badgeShiftStatus.SetStatus("Maintenance", "Offline");
        }
    }

    private void HandleRealtimeCellUpdated(CourtTimeSlotCellDto updatedCell)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => HandleRealtimeCellUpdated(updatedCell)));
            return;
        }

        if (_fullMatrixData == null) return;

        var targetRow = _fullMatrixData.Rows.FirstOrDefault(r => r.CourtId == updatedCell.CourtId);
        if (targetRow != null)
        {
            var targetCell = targetRow.Cells.FirstOrDefault(c => c.TimeSlotId == updatedCell.TimeSlotId);
            if (targetCell != null)
            {
                targetCell.VisualStatus = updatedCell.VisualStatus;
                if (!string.IsNullOrEmpty(updatedCell.BookingCode)) targetCell.BookingCode = updatedCell.BookingCode;
                if (!string.IsNullOrEmpty(updatedCell.CustomerName)) targetCell.CustomerName = updatedCell.CustomerName;
                if (!string.IsNullOrEmpty(updatedCell.CustomerPhone)) targetCell.CustomerPhone = updatedCell.CustomerPhone;
                if (updatedCell.Price > 0) targetCell.Price = updatedCell.Price;

                ApplyCourtMatrixFilter();
                _lblMatrixStatusInfo.Text = $"⚡ [Realtime] Ô sân {targetRow.CourtName} ({targetCell.TimeSlotDisplayName}) vừa cập nhật sang trạng thái: {updatedCell.VisualStatus}";
            }
        }
    }

    // =========================================================================
    // 9. NẠP DỮ LIỆU MA TRẬN SÂN (API NETWORK & FALLBACK MOCK DATA)
    // =========================================================================

    private async Task LoadMatrixDataAsync()
    {
        var selectedDate = _dtpDate.Value.Date;
        int branchId = UserSession.BranchId;

        if (_lblMatrixStatusInfo != null)
        {
            _lblMatrixStatusInfo.Text = "⏳ Đang kết nối máy chủ WebApi và nạp lịch sân...";
        }

        Cursor = Cursors.WaitCursor;

        try
        {
            // 1. Thử gọi API lấy dữ liệu thực tế từ máy chủ Backend
            var apiData = await CourtScheduleApiService.GetCourtMatrixAsync(branchId, selectedDate);
            if (apiData != null && apiData.Rows != null && apiData.Rows.Count > 0)
            {
                _fullMatrixData = apiData;
                if (_lblMatrixStatusInfo != null)
                {
                    _lblMatrixStatusInfo.Text = $"🟢 Đã đồng bộ lịch sân trực tiếp từ SQL Server/WebApi ({apiData.Rows.Count} sân).";
                }
            }
            else
            {
                _fullMatrixData = new CourtGridResponseDto
                {
                    BranchId = branchId,
                    BranchName = UserSession.BranchName,
                    SelectedDate = selectedDate
                };
                if (_lblMatrixStatusInfo != null)
                {
                    _lblMatrixStatusInfo.Text = "ℹ️ Chưa có dữ liệu sân trong CSDL cho ngày này.";
                }
            }
        }
        catch (Exception ex)
        {
            _fullMatrixData = new CourtGridResponseDto
            {
                BranchId = branchId,
                BranchName = UserSession.BranchName,
                SelectedDate = selectedDate
            };
            if (_lblMatrixStatusInfo != null)
            {
                _lblMatrixStatusInfo.Text = $"⚠️ Chưa kết nối được WebApi/SQL Server ({ex.Message}).";
            }
        }
        finally
        {
            Cursor = Cursors.Default;
            ApplyCourtMatrixFilter();
        }
    }

    private CourtGridResponseDto GenerateMockData(DateTime date)
    {
        var mockResponse = new CourtGridResponseDto
        {
            BranchId = UserSession.BranchId,
            BranchName = UserSession.BranchName,
            SelectedDate = date.Date
        };

        // 17 Khung giờ từ 06:00 đến 23:00 (mỗi ca 60 phút)
        for (int i = 6; i <= 22; i++)
        {
            var start = new TimeSpan(i, 0, 0);
            var end = new TimeSpan(i + 1, 0, 0);
            bool isPeak = (i >= 17 && i <= 21); // Giờ cao điểm: 17h - 22h

            mockResponse.TimeSlots.Add(new TimeSlotDto
            {
                Id = i - 5,
                SlotIndex = i - 5,
                StartTime = start,
                EndTime = end,
                IsPeakHour = isPeak
            });
        }

        // Danh sách 6 Sân thi đấu mẫu với các loại sân khác nhau
        var courtsInfo = new[]
        {
            ("Sân 5-A (Bắc)", "S5-01", CourtType.Football, 180000m, 280000m),
            ("Sân 5-B (Nam)", "S5-02", CourtType.Football, 180000m, 280000m),
            ("Sân 7-A (Trung tâm)", "S7-01", CourtType.Football, 350000m, 500000m),
            ("Sân Cầu Lông 1", "CL-01", CourtType.Badminton, 80000m, 120000m),
            ("Sân Pickleball 1", "PB-01", CourtType.Pickleball, 120000m, 180000m),
            ("Sân Tennis 1", "TN-01", CourtType.Tennis, 150000m, 250000m)
        };

        for (int r = 0; r < courtsInfo.Length; r++)
        {
            var (name, code, type, normalPrice, peakPrice) = courtsInfo[r];

            var row = new CourtGridRowDto
            {
                CourtId = r + 1,
                CourtCode = code,
                CourtName = name,
                CourtType = type
            };

            for (int s = 0; s < mockResponse.TimeSlots.Count; s++)
            {
                var slot = mockResponse.TimeSlots[s];
                decimal price = slot.IsPeakHour ? peakPrice : normalPrice;

                var cell = new CourtTimeSlotCellDto
                {
                    CourtId = row.CourtId,
                    TimeSlotId = slot.Id,
                    TimeSlotDisplayName = slot.DisplayName,
                    BookingDate = date.Date,
                    Price = price,
                    VisualStatus = "Available"
                };

                // Phủ dữ liệu thực tế mô phỏng 5 trạng thái
                if (r == 0) // Sân 5-A
                {
                    if (s == 0) { cell.VisualStatus = "Confirmed"; cell.CustomerName = "CLB Hừng Đông"; cell.CustomerPhone = "0908123456"; cell.BookingCode = "BK-1001"; }
                    else if (s == 11) { cell.VisualStatus = "InUse"; cell.CustomerName = "FC Tiger"; cell.CustomerPhone = "0912345678"; cell.BookingCode = "BK-1002"; }
                    else if (s == 12) { cell.VisualStatus = "InUse"; cell.CustomerName = "FC Tiger"; cell.CustomerPhone = "0912345678"; cell.BookingCode = "BK-1002"; }
                    else if (s == 13) { cell.VisualStatus = "PendingPayment"; cell.BookingCode = "HOLD-882"; }
                    else if (s == 16) { cell.VisualStatus = "Maintenance"; }
                }
                else if (r == 1) // Sân 5-B
                {
                    if (s >= 11 && s <= 13) { cell.VisualStatus = "Confirmed"; cell.CustomerName = "Anh Tuấn Anh"; cell.CustomerPhone = "0977889900"; cell.BookingCode = "BK-1005"; }
                    else if (s == 14) { cell.VisualStatus = "PendingPayment"; cell.BookingCode = "HOLD-771"; }
                }
                else if (r == 2) // Sân 7-A
                {
                    if (s >= 12 && s <= 14) { cell.VisualStatus = "InUse"; cell.CustomerName = "Đội Doanh Nhân"; cell.CustomerPhone = "0933445566"; cell.BookingCode = "BK-1010"; }
                    else if (s == 15) { cell.VisualStatus = "Confirmed"; cell.CustomerName = "FC Bách Khoa"; cell.CustomerPhone = "0944556677"; cell.BookingCode = "BK-1011"; }
                }
                else if (r == 3) // Cầu Lông 1
                {
                    if (s >= 1 && s <= 3) { cell.VisualStatus = "Confirmed"; cell.CustomerName = "CLB Cầu Lông Q7"; cell.CustomerPhone = "0966778899"; cell.BookingCode = "BK-1020"; }
                    else if (s == 16) { cell.VisualStatus = "Maintenance"; }
                }
                else if (r == 4) // Pickleball 1
                {
                    if (s >= 11 && s <= 14) { cell.VisualStatus = "Confirmed"; cell.CustomerName = "Hội Pickleball"; cell.CustomerPhone = "0988112233"; cell.BookingCode = "BK-1030"; }
                }
                else if (r == 5) // Tennis 1
                {
                    if (s == 10) { cell.VisualStatus = "PendingPayment"; cell.BookingCode = "HOLD-990"; }
                    else if (s >= 12 && s <= 13) { cell.VisualStatus = "Confirmed"; cell.CustomerName = "Anh Minh Quân"; cell.CustomerPhone = "0909090909"; cell.BookingCode = "BK-1040"; }
                }

                row.Cells.Add(cell);
            }

            mockResponse.Rows.Add(row);
        }

        return mockResponse;
    }

    private void ApplyCourtMatrixFilter()
    {
        if (_fullMatrixData == null) return;

        var filteredResponse = new CourtGridResponseDto
        {
            BranchId = _fullMatrixData.BranchId,
            BranchName = _fullMatrixData.BranchName,
            SelectedDate = _dtpDate.Value.Date
        };

        foreach (var slot in _fullMatrixData.TimeSlots)
            filteredResponse.TimeSlots.Add(slot);

        int selectedTypeIndex = _cboCourtTypeFilter.SelectedIndex;
        string searchQuery = _txtSearchCourt.Text.Trim().ToLowerInvariant();

        foreach (var row in _fullMatrixData.Rows)
        {
            // Lọc theo loại sân
            bool matchesType = selectedTypeIndex switch
            {
                1 => row.CourtType == CourtType.Football,
                2 => row.CourtType == CourtType.Badminton,
                3 => row.CourtType == CourtType.Pickleball,
                4 => row.CourtType == CourtType.Tennis,
                _ => true // Tất cả
            };

            if (!matchesType) continue;

            // Lọc nhanh theo trạng thái ca sân (POS Action Bar)
            if (!string.IsNullOrEmpty(_quickStatusFilter) && _quickStatusFilter != "All")
            {
                bool matchesStatus = row.Cells.Any(c => string.Equals(c.VisualStatus, _quickStatusFilter, StringComparison.OrdinalIgnoreCase));
                if (!matchesStatus) continue;
            }

            // Lọc theo tìm kiếm từ khóa
            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                bool matchesSearch = row.CourtName.ToLowerInvariant().Contains(searchQuery) ||
                                     row.CourtCode.ToLowerInvariant().Contains(searchQuery) ||
                                     row.Cells.Any(c => (!string.IsNullOrEmpty(c.CustomerName) && c.CustomerName.ToLowerInvariant().Contains(searchQuery)) ||
                                                        (!string.IsNullOrEmpty(c.BookingCode) && c.BookingCode.ToLowerInvariant().Contains(searchQuery)));

                if (!matchesSearch) continue;
            }

            filteredResponse.Rows.Add(row);
        }

        _courtMatrixGrid.LoadData(filteredResponse);
    }

}
