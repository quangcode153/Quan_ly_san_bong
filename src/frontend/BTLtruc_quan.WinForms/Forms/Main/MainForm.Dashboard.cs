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

        var cardActiveCourts = new MetricCard
        {
            Dock = DockStyle.Fill,
            Title = "SÂN HOẠT ĐỘNG",
            Value = "6 / 6 Sân",
            TrendText = "100% sân sẵn sàng • 0 bảo trì",
            TrendColor = UITheme.Primary,
            Icon = IconChar.Futbol,
            IconColor = UITheme.Primary,
            IconBackgroundColor = UITheme.PrimaryLight,
            Margin = new Padding(0, 0, DpiHelper.Scale(8, factor), 0)
        };

        var cardRevenue = new MetricCard
        {
            Dock = DockStyle.Fill,
            Title = "DOANH THU CA TRỰC",
            Value = "8.450.000 đ",
            TrendText = "+18.5% so với mục tiêu ca",
            TrendColor = UITheme.StatusPendingPayment,
            Icon = IconChar.Coins,
            IconColor = ColorTranslator.FromHtml("#D97706"),
            IconBackgroundColor = ColorTranslator.FromHtml("#FEF3C7"),
            Margin = new Padding(DpiHelper.Scale(4, factor), 0, DpiHelper.Scale(4, factor), 0)
        };

        var cardPending = new MetricCard
        {
            Dock = DockStyle.Fill,
            Title = "CA CHỜ DUYỆT CỌC",
            Value = "3 ca",
            TrendText = "Giữ chỗ tối đa 15 phút",
            TrendColor = UITheme.StatusInUse,
            Icon = IconChar.Clock,
            IconColor = UITheme.StatusInUse,
            IconBackgroundColor = UITheme.StatusInUseLight,
            Margin = new Padding(DpiHelper.Scale(4, factor), 0, DpiHelper.Scale(4, factor), 0)
        };

        var cardOccupancy = new MetricCard
        {
            Dock = DockStyle.Fill,
            Title = "TỶ LỆ LẤP ĐẦY",
            Value = "78.4%",
            TrendText = "Khung giờ vàng đạt 95%",
            TrendColor = ColorTranslator.FromHtml("#2563EB"),
            Icon = IconChar.ChartLine,
            IconColor = ColorTranslator.FromHtml("#2563EB"),
            IconBackgroundColor = ColorTranslator.FromHtml("#DBEAFE"),
            Margin = new Padding(DpiHelper.Scale(8, factor), 0, 0, 0)
        };

        metricsTable.Controls.Add(cardActiveCourts, 0, 0);
        metricsTable.Controls.Add(cardRevenue, 1, 0);
        metricsTable.Controls.Add(cardPending, 2, 0);
        metricsTable.Controls.Add(cardOccupancy, 3, 0);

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
            BackColor = Color.Transparent,
            Padding = new Padding(0, DpiHelper.Scale(6, factor), 0, 0)
        };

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

        var btnCheckIn = new ModernButton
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
        btnCheckIn.Click += (s, e) => OpenPosDialog(initialTab: 0);

        var btnEmergencySwap = new ModernButton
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
        btnEmergencySwap.Click += (s, e) => OpenPosDialog(initialTab: 2);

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

        quickButtonsFlow.Controls.AddRange(new Control[] { btnCreateBooking, btnCheckIn, btnEmergencySwap, btnViewFullSchedule });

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

        var lblSummaryTitle = new Label
        {
            Text = "🏟️ TRẠNG THÁI CÁC SÂN THI ĐẤU HÔM NAY (SPORTCHAIN QUẬN 7)",
            ForeColor = UITheme.TextSecondary,
            Font = new Font("Segoe UI", Math.Max(8.5f, 9.5f * factor), FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(26, factor)
        };

        var summaryFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.Transparent,
            AutoScroll = true,
            Padding = new Padding(0, DpiHelper.Scale(6, factor), 0, 0)
        };

        var courtSummaries = new[]
        {
            ("Sân 5-A (Bắc)", "S5-01", "Bóng đá 5 người", "Đang đá ca 17:00 • Tiếp theo: FC Tiger (18:00)", "InUse", "Đang đá"),
            ("Sân 5-B (Nam)", "S5-02", "Bóng đá 5 người", "Đã cọc 3 ca tối • Khung 19:00 - 22:00", "Confirmed", "Đã cọc"),
            ("Sân 7-A (Trung tâm)", "S7-01", "Bóng đá 7 người", "Đang đá ca 18:00 • Khách: Đội Doanh Nhân", "InUse", "Đang đá"),
            ("Sân Cầu Lông 1", "CL-01", "Cầu lông thảm cao cấp", "Đã đặt 4 ca • Còn trống ca 20:00", "Confirmed", "Đã cọc"),
            ("Sân Pickleball 1", "PB-01", "Pickleball tiêu chuẩn", "Kín lịch tối • 4 ca liên tiếp", "Confirmed", "Đã cọc"),
            ("Sân Tennis 1", "TN-01", "Tennis ngoài trời", "Chờ cọc ca 16:00 • Đã xác nhận ca 18:00", "PendingPayment", "Chờ cọc")
        };

        foreach (var (cName, cCode, cType, cDesc, status, statusText) in courtSummaries)
        {
            var rowPanel = new Panel
            {
                Size = new Size(DpiHelper.Scale(1100, factor), DpiHelper.Scale(32, factor)),
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, DpiHelper.Scale(4, factor))
            };

            var badge = new StatusBadge
            {
                Size = new Size(DpiHelper.Scale(85, factor), DpiHelper.Scale(24, factor)),
                Location = new Point(0, DpiHelper.Scale(2, factor)),
                ShowDot = true
            };
            badge.SetStatus(status, statusText);

            var lblCourtInfo = new Label
            {
                Text = $"[{cCode}] {cName} ({cType}): {cDesc}",
                Font = new Font("Segoe UI", Math.Max(8.5f, 9.2f * factor), FontStyle.Regular),
                ForeColor = UITheme.TextPrimary,
                Location = new Point(DpiHelper.Scale(96, factor), DpiHelper.Scale(4, factor)),
                AutoSize = true
            };

            rowPanel.Controls.Add(badge);
            rowPanel.Controls.Add(lblCourtInfo);
            summaryFlow.Controls.Add(rowPanel);
        }

        summaryCard.Controls.Add(summaryFlow);
        summaryCard.Controls.Add(lblSummaryTitle);

        // Ghép các khối vào Dashboard Panel
        _pnlDashboardView.Controls.Add(summaryCard);
        _pnlDashboardView.Controls.Add(quickActionsCard);
        _pnlDashboardView.Controls.Add(metricsTable);
    }

}
