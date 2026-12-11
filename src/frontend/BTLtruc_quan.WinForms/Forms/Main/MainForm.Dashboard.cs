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
    // =========================================================================
    // 4. TRANG 1: TỔNG QUAN DASHBOARD
    // =========================================================================

    private MetricCard _cardActiveCourts = null!;
    private MetricCard _cardRevenue = null!;
    private MetricCard _cardPending = null!;
    private MetricCard _cardOccupancy = null!;
    private Label _lblSummaryTitle = null!;
    private FlowLayoutPanel _summaryFlow = null!;

    private void BuildDashboardPage(float factor)
    {
        _pnlDashboardView = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = UITheme.LightBackground,
            Padding = new Padding(DpiHelper.Scale(24, factor))
        };

        // 4 Thẻ MetricCard hàng ngang
        int cardHeight = DpiHelper.Scale(110, factor);
        var metricsTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = cardHeight,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        for (int i = 0; i < 4; i++)
            metricsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        metricsTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        void ReflowMetrics()
        {
            int w = _pnlDashboardView.ClientSize.Width - _pnlDashboardView.Padding.Horizontal;
            if (w <= 0) return;

            int cols = w >= DpiHelper.Scale(1050, factor) ? 4
                     : w >= DpiHelper.Scale(650, factor) ? 2 : 1;
            int rows = 4 / cols;

            if (metricsTable.ColumnCount == cols && metricsTable.RowCount == rows) return;

            metricsTable.SuspendLayout();
            metricsTable.ColumnCount = cols;
            metricsTable.RowCount = rows;
            metricsTable.ColumnStyles.Clear();
            metricsTable.RowStyles.Clear();

            float colPct = 100f / cols;
            float rowPct = 100f / rows;
            for (int c = 0; c < cols; c++) metricsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, colPct));
            for (int r = 0; r < rows; r++) metricsTable.RowStyles.Add(new RowStyle(SizeType.Percent, rowPct));

            var cards = new Control[] { _cardActiveCourts, _cardRevenue, _cardPending, _cardOccupancy };
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] != null)
                    metricsTable.SetCellPosition(cards[i], new TableLayoutPanelCellPosition(i % cols, i / cols));
            }
            metricsTable.Height = cardHeight * rows + DpiHelper.Scale(6 * (rows - 1), factor);
            metricsTable.ResumeLayout();
        }
        _pnlDashboardView.SizeChanged += (s, e) => ReflowMetrics();

        _cardActiveCourts = new MetricCard
        {
            Dock = DockStyle.Fill,
            Title = "SÂN HOẠT ĐỘNG",
            Value = "0 / 0 Sân",
            TrendText = "Đang tải dữ liệu chi nhánh...",
            TrendColor = UITheme.Primary,
            Icon = IconChar.Futbol,
            IconColor = UITheme.Primary,
            IconBackgroundColor = UITheme.PrimaryLight,
            Margin = new Padding(0, 0, DpiHelper.Scale(8, factor), 0)
        };

        _cardRevenue = new MetricCard
        {
            Dock = DockStyle.Fill,
            Title = "DOANH THU CHI NHÁNH",
            Value = "0 đ",
            TrendText = "Đang đồng bộ hóa đơn...",
            TrendColor = UITheme.StatusPendingPayment,
            Icon = IconChar.Coins,
            IconColor = ColorTranslator.FromHtml("#D97706"),
            IconBackgroundColor = ColorTranslator.FromHtml("#FEF3C7"),
            Margin = new Padding(DpiHelper.Scale(4, factor), 0, DpiHelper.Scale(4, factor), 0)
        };

        _cardPending = new MetricCard
        {
            Dock = DockStyle.Fill,
            Title = "CA CHỜ DUYỆT CỌC",
            Value = "0 ca",
            TrendText = "Giữ chỗ tối đa 15 phút",
            TrendColor = UITheme.StatusInUse,
            Icon = IconChar.Clock,
            IconColor = UITheme.StatusInUse,
            IconBackgroundColor = UITheme.StatusInUseLight,
            Margin = new Padding(DpiHelper.Scale(4, factor), 0, DpiHelper.Scale(4, factor), 0)
        };

        _cardOccupancy = new MetricCard
        {
            Dock = DockStyle.Fill,
            Title = "TỶ LỆ LẤP ĐẦY",
            Value = "0%",
            TrendText = "Theo công suất khung giờ ngày",
            TrendColor = ColorTranslator.FromHtml("#2563EB"),
            Icon = IconChar.ChartLine,
            IconColor = ColorTranslator.FromHtml("#2563EB"),
            IconBackgroundColor = ColorTranslator.FromHtml("#DBEAFE"),
            Margin = new Padding(DpiHelper.Scale(8, factor), 0, 0, 0)
        };

        metricsTable.Controls.Add(_cardActiveCourts, 0, 0);
        metricsTable.Controls.Add(_cardRevenue, 1, 0);
        metricsTable.Controls.Add(_cardPending, 2, 0);
        metricsTable.Controls.Add(_cardOccupancy, 3, 0);

        // KHU VỰC THAO TÁC NHANH TRONG CA
        var quickActionsCard = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(110, factor),
            BackColor = Color.White,
            Padding = new Padding(DpiHelper.Scale(18, factor)),
            Margin = new Padding(0, DpiHelper.Scale(16, factor), 0, 0)
        };
        quickActionsCard.Paint += (s, e) =>
        {
            using var borderPen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, quickActionsCard.Width - 1, quickActionsCard.Height - 1);
        };

        var lblQuickActionTitle = new Label
        {
            Text = "⚡ THAO TÁC NHANH TRONG CA TRỰC",
            ForeColor = UITheme.TextSecondary,
            Font = new Font("Segoe UI", Math.Max(8.5f, 9.5f * factor), FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(24, factor)
        };

        var quickButtonsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = Color.Transparent,
            Padding = new Padding(0, DpiHelper.Scale(6, factor), 0, 0)
        };

        void UpdateQuickActionsHeight()
        {
            int maxBottom = 0;
            foreach (Control c in quickButtonsFlow.Controls)
            {
                if (c.Bottom + c.Margin.Bottom > maxBottom)
                    maxBottom = c.Bottom + c.Margin.Bottom;
            }
            if (maxBottom > 0)
            {
                int desired = lblQuickActionTitle.Height + maxBottom + quickActionsCard.Padding.Vertical + DpiHelper.Scale(8, factor);
                if (quickActionsCard.Height != desired)
                    quickActionsCard.Height = desired;
            }
        }
        quickButtonsFlow.Layout += (s, e) => UpdateQuickActionsHeight();
        quickButtonsFlow.SizeChanged += (s, e) => UpdateQuickActionsHeight();

        var btnCreateBooking = new ModernButton
        {
            Text = " Tạo đơn đặt sân nhanh",
            IconChar = IconChar.PlusCircle,
            IconColor = Color.White,
            BackgroundColor = UITheme.Primary,
            HoverColor = UITheme.PrimaryDark,
            Size = new Size(DpiHelper.Scale(185, factor), DpiHelper.Scale(40, factor)),
            CornerRadius = 8,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, DpiHelper.Scale(12, factor), 0)
        };
        btnCreateBooking.Click += (s, e) =>
        {
            NavigateTo(1); // Chuyển sang Sơ đồ sân
            MessageBox.Show("Mời bạn chọn ô khung giờ trên ma trận sân để tạo đơn đặt sân mới!", "Đặt sân nhanh", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };

        _btnQuickCheckIn = new ModernButton
        {
            Text = " Check-in nhận sân",
            IconChar = IconChar.UserCheck,
            IconColor = Color.White,
            BackgroundColor = ColorTranslator.FromHtml("#2563EB"),
            HoverColor = ColorTranslator.FromHtml("#1D4ED8"),
            Size = new Size(DpiHelper.Scale(165, factor), DpiHelper.Scale(40, factor)),
            CornerRadius = 8,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, DpiHelper.Scale(12, factor), 0)
        };
        _btnQuickCheckIn.Click += (s, e) => OpenPosDialog(initialTab: 0);

        _btnQuickEmergencySwap = new ModernButton
        {
            Text = " Đổi sân / Đổi ca khẩn",
            IconChar = IconChar.RightLeft,
            IconColor = Color.White,
            BackgroundColor = ColorTranslator.FromHtml("#D97706"),
            HoverColor = ColorTranslator.FromHtml("#B45309"),
            Size = new Size(DpiHelper.Scale(175, factor), DpiHelper.Scale(40, factor)),
            CornerRadius = 8,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, DpiHelper.Scale(12, factor), 0)
        };
        _btnQuickEmergencySwap.Click += (s, e) => OpenPosDialog(initialTab: 2);

        var btnViewFullSchedule = new ModernButton
        {
            Text = " Xem sơ đồ trực quan",
            IconChar = IconChar.CalendarDays,
            IconColor = Color.White,
            BackgroundColor = UITheme.DarkNavy,
            HoverColor = UITheme.NavySurface,
            Size = new Size(DpiHelper.Scale(170, factor), DpiHelper.Scale(40, factor)),
            CornerRadius = 8,
            Cursor = Cursors.Hand
        };
        btnViewFullSchedule.Click += (s, e) => NavigateTo(1);

        quickButtonsFlow.Controls.AddRange(new Control[] { btnCreateBooking, _btnQuickCheckIn, _btnQuickEmergencySwap, btnViewFullSchedule });

        quickActionsCard.Controls.Add(quickButtonsFlow);
        quickActionsCard.Controls.Add(lblQuickActionTitle);

        // KHU VỰC THÔNG TIN TÓM TẮT SÂN THI ĐẤU
        var summaryCard = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(280, factor),
            BackColor = Color.White,
            Padding = new Padding(DpiHelper.Scale(18, factor)),
            Margin = new Padding(0, DpiHelper.Scale(16, factor), 0, 0)
        };
        summaryCard.Paint += (s, e) =>
        {
            using var borderPen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, summaryCard.Width - 1, summaryCard.Height - 1);
        };

        _lblSummaryTitle = new Label
        {
            Text = $"🏟️ TRẠNG THÁI CÁC SÂN THI ĐẤU HÔM NAY ({UserSession.BranchName.ToUpperInvariant()})",
            ForeColor = UITheme.TextSecondary,
            Font = new Font("Segoe UI", Math.Max(8.5f, 9.5f * factor), FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(26, factor)
        };

        _summaryFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.Transparent,
            AutoScroll = true,
            Padding = new Padding(0, DpiHelper.Scale(6, factor), 0, 0)
        };
        _summaryFlow.SizeChanged += (s, e) =>
        {
            int targetW = Math.Max(300, _summaryFlow.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 8);
            foreach (Control ctrl in _summaryFlow.Controls)
            {
                if (ctrl is Panel p) p.Width = targetW;
            }
        };

        summaryCard.Controls.Add(_summaryFlow);
        summaryCard.Controls.Add(_lblSummaryTitle);

        // Ghép các khối vào Dashboard Panel
        _pnlDashboardView.Controls.Add(summaryCard);
        _pnlDashboardView.Controls.Add(quickActionsCard);
        _pnlDashboardView.Controls.Add(metricsTable);
    }

    private void ApplyDashboardRoleLayout()
    {
        RefreshDashboardMetrics();
    }

    private void RefreshDashboardMetrics()
    {
        if (_cardActiveCourts == null || _cardRevenue == null || _cardPending == null || _cardOccupancy == null)
            return;

        var rows = _fullMatrixData?.Rows ?? new List<CourtGridRowDto>();
        int totalCourts = rows.Count;
        int maintCourts = rows.Count(r => r.Cells.Any(c => string.Equals(c.VisualStatus, "Maintenance", StringComparison.OrdinalIgnoreCase)));
        int activeCourts = Math.Max(0, totalCourts - maintCourts);
        int activePct = totalCourts > 0 ? (int)Math.Round(activeCourts * 100.0 / totalCourts) : 0;

        _cardActiveCourts.Value = $"{activeCourts} / {totalCourts} Sân";
        _cardActiveCourts.TrendText = $"{activePct}% sân sẵn sàng • {maintCourts} bảo trì";

        var allCells = rows.SelectMany(r => r.Cells).ToList();
        int pendingCount = allCells.Count(c => string.Equals(c.VisualStatus, "PendingPayment", StringComparison.OrdinalIgnoreCase));
        int inUseOrConfirmed = allCells.Count(c =>
            string.Equals(c.VisualStatus, "InUse", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c.VisualStatus, "Confirmed", StringComparison.OrdinalIgnoreCase));
        int totalSlots = allCells.Count;
        double occupancyPct = totalSlots > 0 ? Math.Round(inUseOrConfirmed * 100.0 / totalSlots, 1) : 0;

        _cardPending.Value = $"{pendingCount} ca";
        _cardOccupancy.Value = $"{occupancyPct:0.#}%";
        _cardOccupancy.TrendText = $"{inUseOrConfirmed}/{totalSlots} ca đã đặt trong ngày";

        bool isStaff = UserSession.Role.Equals("Staff", StringComparison.OrdinalIgnoreCase) ||
                       UserSession.Role.Equals("Receptionist", StringComparison.OrdinalIgnoreCase);

        if (isStaff)
        {
            _cardRevenue.Title = "CA ĐÃ CHECK-IN / ĐANG ĐÁ";
            _cardRevenue.Value = $"{inUseOrConfirmed} ca";
            _cardRevenue.TrendText = "Theo dõi vận hành ca trực tại quầy";
            _cardRevenue.Icon = IconChar.CircleCheck;
        }
        else
        {
            decimal totalRevenue = (_allBookingsData ?? new List<BookingDto>())
                .Where(b => b.BookingStatus != BookingStatus.Cancelled)
                .Sum(b => b.TotalAmount);
            _cardRevenue.Title = "DOANH THU CHI NHÁNH";
            _cardRevenue.Value = $"{totalRevenue:N0} đ";
            _cardRevenue.TrendText = $"{UserSession.BranchName}";
            _cardRevenue.Icon = IconChar.Coins;
        }

        RefreshDashboardCourtSummaries();
    }

    private void RefreshDashboardCourtSummaries()
    {
        if (_lblSummaryTitle == null || _summaryFlow == null) return;

        float factor = DpiHelper.GetScaleFactor(this);
        _lblSummaryTitle.Text = $"🏟️ TRẠNG THÁI CÁC SÂN THI ĐẤU HÔM NAY ({UserSession.BranchName.ToUpperInvariant()})";
        _summaryFlow.SuspendLayout();
        _summaryFlow.Controls.Clear();

        var rows = _fullMatrixData?.Rows ?? new List<CourtGridRowDto>();
        if (rows.Count == 0)
        {
            _summaryFlow.Controls.Add(new Label
            {
                Text = "Chưa có dữ liệu sân cho chi nhánh/ngày đang chọn.",
                Font = new Font("Segoe UI", Math.Max(8.5f, 9.2f * factor), FontStyle.Italic),
                ForeColor = UITheme.TextMuted,
                AutoSize = true,
                Padding = new Padding(0, DpiHelper.Scale(8, factor), 0, 0)
            });
            _summaryFlow.ResumeLayout();
            return;
        }

        foreach (var row in rows)
        {
            bool isMaint = row.Cells.Any(c => string.Equals(c.VisualStatus, "Maintenance", StringComparison.OrdinalIgnoreCase));
            int inUseCount = row.Cells.Count(c => string.Equals(c.VisualStatus, "InUse", StringComparison.OrdinalIgnoreCase));
            int confirmedCount = row.Cells.Count(c => string.Equals(c.VisualStatus, "Confirmed", StringComparison.OrdinalIgnoreCase));
            int pendingCount = row.Cells.Count(c => string.Equals(c.VisualStatus, "PendingPayment", StringComparison.OrdinalIgnoreCase));

            string status = isMaint ? "Maintenance"
                : inUseCount > 0 ? "InUse"
                : confirmedCount > 0 ? "Confirmed"
                : pendingCount > 0 ? "PendingPayment"
                : "Available";

            string statusText = status switch
            {
                "Maintenance" => "Bảo trì",
                "InUse" => "Đang đá",
                "Confirmed" => "Đã cọc",
                "PendingPayment" => "Chờ cọc",
                _ => "Sẵn sàng"
            };

            string desc = isMaint
                ? "Đang tạm khóa bảo trì kỹ thuật"
                : $"{inUseCount} ca đang đá • {confirmedCount} ca đã cọc • {pendingCount} ca chờ cọc";

            int rowWidth = Math.Max(300, _summaryFlow.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 8);
            var rowPanel = new Panel
            {
                Size = new Size(rowWidth, DpiHelper.Scale(32, factor)),
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, DpiHelper.Scale(4, factor))
            };

            var badge = new StatusBadge
            {
                Size = new Size(DpiHelper.Scale(92, factor), DpiHelper.Scale(24, factor)),
                Location = new Point(0, DpiHelper.Scale(2, factor)),
                ShowDot = true
            };
            badge.SetStatus(status, statusText);

            var lblCourtInfo = new Label
            {
                Text = $"[{row.CourtCode}] {row.CourtName} ({row.CourtTypeName}): {desc}",
                Font = new Font("Segoe UI", Math.Max(8.5f, 9.2f * factor), FontStyle.Regular),
                ForeColor = UITheme.TextPrimary,
                Location = new Point(DpiHelper.Scale(104, factor), DpiHelper.Scale(4, factor)),
                AutoSize = true
            };

            rowPanel.Controls.Add(badge);
            rowPanel.Controls.Add(lblCourtInfo);
            _summaryFlow.Controls.Add(rowPanel);
        }

        _summaryFlow.ResumeLayout();
    }

}
