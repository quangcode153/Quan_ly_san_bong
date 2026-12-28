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
    // 5. TRANG 2: SƠ ĐỒ SÂN TRỰC QUAN (COURT MATRIX GRID)
    // =========================================================================

    private void BuildSchedulePage(float factor)
    {
        _pnlScheduleView = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White
        };

        // 1. THANH ĐIỀU KHIỂN & BỘ LỌC (TOP CONTROL BAR)
        int filterHeight = DpiHelper.Scale(54, factor);
        var filterBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = filterHeight,
            BackColor = UITheme.LightBackground,
            Padding = new Padding(DpiHelper.Scale(16, factor), DpiHelper.Scale(9, factor), DpiHelper.Scale(16, factor), DpiHelper.Scale(9, factor))
        };
        filterBar.SizeChanged += (s, e) =>
        {
            int maxB = 0;
            foreach (Control c in filterBar.Controls)
                if (c.Bottom > maxB) maxB = c.Bottom;
            int desired = Math.Max(filterHeight, maxB + filterBar.Padding.Bottom);
            if (filterBar.Height != desired) filterBar.Height = desired;
        };
        filterBar.Paint += (s, e) =>
        {
            using var borderPen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawLine(borderPen, 0, filterBar.Height - 1, filterBar.Width, filterBar.Height - 1);
        };

        // Container bộ lọc bên trái dùng FlowLayoutPanel (chống chồng chéo chữ và box nhập liệu)
        var filterFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent,
            Padding = new Padding(0)
        };

        // Bộ chọn ngày
        var lblDateIcon = new Label
        {
            Text = "📅 Ngày:",
            UseMnemonic = false,
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.5f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, DpiHelper.Scale(7, factor), DpiHelper.Scale(6, factor), 0)
        };

        _dtpDate = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "dd/MM/yyyy",
            Value = DateTime.Today,
            MinDate = IsCustomerRole(UserSession.Role) ? DateTime.Today : DateTimePicker.MinimumDateTime,
            Font = new Font("Segoe UI", Math.Max(8.5f, 9.5f * factor), FontStyle.Regular),
            Size = new Size(DpiHelper.Scale(125, factor), DpiHelper.Scale(32, factor)),
            Margin = new Padding(0, DpiHelper.Scale(2, factor), DpiHelper.Scale(16, factor), 0)
        };
        _dtpDate.ValueChanged += async (s, e) => await LoadMatrixDataAsync();

        // Lọc loại sân
        var lblType = new Label
        {
            Text = "Loại sân:",
            UseMnemonic = false,
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.5f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, DpiHelper.Scale(7, factor), DpiHelper.Scale(6, factor), 0)
        };

        _cboCourtTypeFilter = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", Math.Max(8.5f, 9.5f * factor), FontStyle.Regular),
            Size = new Size(DpiHelper.Scale(160, factor), DpiHelper.Scale(32, factor)),
            Margin = new Padding(0, DpiHelper.Scale(2, factor), DpiHelper.Scale(16, factor), 0)
        };
        _cboCourtTypeFilter.Items.AddRange(new object[]
        {
            "Tất cả loại sân",
            "Bóng đá (Football)",
            "Cầu lông (Badminton)",
            "Pickleball",
            "Tennis"
        });
        _cboCourtTypeFilter.SelectedIndex = 0;
        _cboCourtTypeFilter.SelectedIndexChanged += (s, e) => ApplyCourtMatrixFilter();

        // Thanh tìm kiếm nhanh (rút gọn width để không đè lên legendFlow ở màn hình 1280px)
        _txtSearchCourt = new SearchTextBox
        {
            PlaceholderText = "Tìm tên sân, mã đơn...",
            Size = new Size(DpiHelper.Scale(185, factor), DpiHelper.Scale(34, factor)),
            MinimumSize = new Size(DpiHelper.Scale(160, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(10, factor), 0)
        };
        _txtSearchCourt.SearchSubmitted += (s, query) => ApplyCourtMatrixFilter();

        filterFlow.Controls.AddRange(new Control[] { lblDateIcon, _dtpDate, lblType, _cboCourtTypeFilter, _txtSearchCourt });

        // Chú giải trạng thái (Legend) bên phải
        var legendFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent,
            Padding = new Padding(0, DpiHelper.Scale(5, factor), 0, 0)
        };

        var lg1 = new StatusBadge { Size = new Size(DpiHelper.Scale(68, factor), DpiHelper.Scale(24, factor)), ShowDot = true, Margin = new Padding(0, 0, 4, 0) }; lg1.SetStatus("Available", "Trống");
        var lg2 = new StatusBadge { Size = new Size(DpiHelper.Scale(78, factor), DpiHelper.Scale(24, factor)), ShowDot = true, Margin = new Padding(0, 0, 4, 0) }; lg2.SetStatus("PendingPayment", "Chờ cọc");
        var lg3 = new StatusBadge { Size = new Size(DpiHelper.Scale(75, factor), DpiHelper.Scale(24, factor)), ShowDot = true, Margin = new Padding(0, 0, 4, 0) }; lg3.SetStatus("Confirmed", "Đã cọc");
        var lg4 = new StatusBadge { Size = new Size(DpiHelper.Scale(82, factor), DpiHelper.Scale(24, factor)), ShowDot = true, Margin = new Padding(0, 0, 4, 0) }; lg4.SetStatus("InUse", "Đang đá");
        var lg5 = new StatusBadge { Size = new Size(DpiHelper.Scale(74, factor), DpiHelper.Scale(24, factor)), ShowDot = true, Margin = new Padding(0) }; lg5.SetStatus("Maintenance", "Bảo trì");

        legendFlow.Controls.AddRange(new Control[] { lg1, lg2, lg3, lg4, lg5 });

        filterBar.Controls.Add(legendFlow);
        filterBar.Controls.Add(filterFlow);

        // 2. THANH CÔNG CỤ POS ACTION BAR TRÊN ĐỈNH MA TRẬN SÂN (MỤC 7.1)
        int posActionBarHeight = DpiHelper.Scale(46, factor);
        var posActionBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = posActionBarHeight,
            BackColor = Color.White,
            Padding = new Padding(DpiHelper.Scale(16, factor), DpiHelper.Scale(6, factor), DpiHelper.Scale(16, factor), DpiHelper.Scale(6, factor))
        };
        posActionBar.Paint += (s, e) =>
        {
            using var borderPen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawLine(borderPen, 0, posActionBar.Height - 1, posActionBar.Width, posActionBar.Height - 1);
        };

        // Nút lọc nhanh theo trạng thái (bên trái)
        var statusFilterFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent
        };

        ModernButton CreateQuickFilterBtn(string text, string filterKey, Color activeBg, int widthDp)
        {
            var btn = new ModernButton
            {
                Text = text,
                Size = new Size(DpiHelper.Scale(widthDp, factor), DpiHelper.Scale(32, factor)),
                CornerRadius = 6,
                BackgroundColor = (_quickStatusFilter == filterKey) ? activeBg : UITheme.LightBackground,
                ForeColor = (_quickStatusFilter == filterKey) ? Color.White : UITheme.TextPrimary,
                Font = new Font("Segoe UI Semibold", Math.Max(8f, 8.8f * factor), FontStyle.Bold),
                Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
                BorderSize = 1f,
                BorderColor = UITheme.BorderColor,
                UseMnemonic = false
            };
            btn.Click += (s, e) =>
            {
                _quickStatusFilter = filterKey;
                foreach (Control c in statusFilterFlow.Controls)
                {
                    if (c is ModernButton b)
                    {
                        bool isSel = (b == btn);
                        b.BackgroundColor = isSel ? activeBg : UITheme.LightBackground;
                        b.ForeColor = isSel ? Color.White : UITheme.TextPrimary;
                    }
                }
                ApplyCourtMatrixFilter();
            };
            return btn;
        }

        var btnFAll = CreateQuickFilterBtn("Tất cả", "All", UITheme.DarkNavy, 88);
        var btnFAvail = CreateQuickFilterBtn("🟢 Trống", "Available", UITheme.StatusAvailable, 98);
        var btnFConfirmed = CreateQuickFilterBtn("🟠 Sắp check-in", "Confirmed", UITheme.StatusConfirmed, 134);
        var btnFInUse = CreateQuickFilterBtn("🔴 Đang đá", "InUse", UITheme.StatusInUse, 112);
        var btnFPending = CreateQuickFilterBtn("🟡 Chờ cọc", "PendingPayment", UITheme.StatusPendingPayment, 108);

        statusFilterFlow.Controls.AddRange(new Control[] { btnFAll, btnFAvail, btnFConfirmed, btnFInUse, btnFPending });

        // Các nút mở nhanh hộp thoại POS (bên phải)
        var posActionsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent
        };

        var btnQuickCheckIn = new ModernButton
        {
            Text = "🛎️ Check-in nhanh",
            IconChar = IconChar.UserCheck,
            IconSize = 14,
            BackgroundColor = UITheme.Primary,
            HoverColor = UITheme.PrimaryDark,
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(130, factor), DpiHelper.Scale(32, factor)),
            CornerRadius = 6,
            Font = new Font("Segoe UI Semibold", Math.Max(8f, 8.8f * factor), FontStyle.Bold),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            UseMnemonic = false
        };
        btnQuickCheckIn.Click += (s, e) => OpenPosDialogFromSelection(0);

        var btnQuickCheckout = new ModernButton
        {
            Text = "💳 Tất toán POS",
            IconChar = IconChar.CashRegister,
            IconSize = 14,
            BackgroundColor = UITheme.PrimaryDark,
            HoverColor = ColorTranslator.FromHtml("#047857"),
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(125, factor), DpiHelper.Scale(32, factor)),
            CornerRadius = 6,
            Font = new Font("Segoe UI Semibold", Math.Max(8f, 8.8f * factor), FontStyle.Bold),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            UseMnemonic = false
        };
        btnQuickCheckout.Click += (s, e) => OpenPosDialogFromSelection(1);

        var btnQuickSwap = new ModernButton
        {
            Text = "Đổi sân",
            IconChar = IconChar.ArrowRightArrowLeft,
            IconSize = 14,
            BackgroundColor = Color.White,
            HoverColor = ColorTranslator.FromHtml("#FFF7ED"),
            BorderColor = UITheme.StatusConfirmed,
            BorderSize = 1f,
            ForeColor = UITheme.StatusConfirmed,
            IconColor = UITheme.StatusConfirmed,
            Size = new Size(DpiHelper.Scale(105, factor), DpiHelper.Scale(32, factor)),
            CornerRadius = 6,
            Font = new Font("Segoe UI Semibold", Math.Max(8f, 8.8f * factor), FontStyle.Bold),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            UseMnemonic = false
        };
        btnQuickSwap.Click += (s, e) => OpenPosDialogFromSelection(2);

        var btnQuickCancel = new ModernButton
        {
            Text = "Hủy ca",
            IconChar = IconChar.CalendarXmark,
            IconSize = 14,
            BackgroundColor = Color.White,
            HoverColor = ColorTranslator.FromHtml("#FEF2F2"),
            BorderColor = ColorTranslator.FromHtml("#EF4444"),
            BorderSize = 1f,
            ForeColor = ColorTranslator.FromHtml("#EF4444"),
            IconColor = ColorTranslator.FromHtml("#EF4444"),
            Size = new Size(DpiHelper.Scale(100, factor), DpiHelper.Scale(32, factor)),
            CornerRadius = 6,
            Font = new Font("Segoe UI Semibold", Math.Max(8f, 8.8f * factor), FontStyle.Bold),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            UseMnemonic = false
        };
        btnQuickCancel.Click += (s, e) => OpenPosDialogFromSelection(3);

        var btnCounterSale = new ModernButton
        {
            Text = "🛒 Bán Hàng Quầy",
            IconChar = IconChar.CartShopping,
            IconSize = 14,
            BackgroundColor = UITheme.NavySurface,
            HoverColor = UITheme.DarkNavy,
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(145, factor), DpiHelper.Scale(32, factor)),
            CornerRadius = 6,
            Font = new Font("Segoe UI Semibold", Math.Max(8f, 8.8f * factor), FontStyle.Bold),
            UseMnemonic = false
        };
        btnCounterSale.Click += (s, e) => OpenCounterSaleDialog();

        posActionsFlow.Controls.AddRange(new Control[] { btnQuickCheckIn, btnQuickCheckout, btnQuickSwap, btnQuickCancel, btnCounterSale });

        _pnlSchedulePosActions = posActionsFlow;

        // Thanh hành động dành riêng cho Khách hàng (Mua đồ & Dụng cụ trên App / tại quầy)
        var customerActionsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent,
            Visible = false
        };
        var btnCustShop = new ModernButton
        {
            Text = "Mua Đồ & Dụng Cụ",
            IconChar = IconChar.BagShopping,
            IconSize = 14,
            BackgroundColor = UITheme.PrimaryDark,
            HoverColor = ColorTranslator.FromHtml("#047857"),
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(175, factor), DpiHelper.Scale(32, factor)),
            AutoSize = false,
            CornerRadius = 6,
            Font = new Font("Segoe UI Semibold", Math.Max(8f, 8.8f * factor), FontStyle.Bold),
            UseMnemonic = false
        };
        btnCustShop.Click += (s, e) => OpenCounterSaleDialog();
        customerActionsFlow.Controls.Add(btnCustShop);
        _pnlScheduleCustomerActions = customerActionsFlow;

        posActionBar.Controls.Add(customerActionsFlow);
        posActionBar.Controls.Add(posActionsFlow);
        posActionBar.Controls.Add(statusFilterFlow);

        // 3. THANH THÔNG TIN TƯƠNG TÁC DƯỚI ĐÁY (BOTTOM STATUS BAR)
        int statusBarHeight = DpiHelper.Scale(38, factor);
        var statusBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = statusBarHeight,
            BackColor = UITheme.NavySurface,
            Padding = new Padding(DpiHelper.Scale(16, factor), 0, DpiHelper.Scale(16, factor), 0)
        };

        _lblMatrixStatusInfo = new Label
        {
            Text = "💡 Nhấp vào ô ca sân để xem thông tin chi tiết. Nhấp đúp chuột để mở ngay hộp thoại thao tác Quầy POS.",
            ForeColor = UITheme.TextLight,
            Font = new Font("Segoe UI", Math.Max(8f, 9f * factor), FontStyle.Regular),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        statusBar.Controls.Add(_lblMatrixStatusInfo);

        // 4. MA TRẬN SÂN (COURT MATRIX GRID)
        _courtMatrixGrid = new CourtMatrixGrid
        {
            Dock = DockStyle.Fill
        };

        _courtMatrixGrid.CellClicked += (s, e) =>
        {
            string cust = !string.IsNullOrWhiteSpace(e.Cell.CustomerName) ? $" • Khách: {e.Cell.CustomerName}" : "";
            string code = !string.IsNullOrWhiteSpace(e.Cell.BookingCode) ? $" • Mã: {e.Cell.BookingCode}" : "";
            _lblMatrixStatusInfo.Text = $"👉 Đã chọn: {e.Row.CourtName} | Ca: {e.TimeSlot.DisplayName} | Trạng thái: {e.Cell.VisualStatus} | Giá: {e.Cell.Price:N0} đ{cust}{code}";
        };

        // Đấu nối Hook Sự kiện POS (Mục 7.1)
        _courtMatrixGrid.PosActionRequested += (s, e) =>
        {
            if (IsCustomerRole(UserSession.Role))
            {
                MessageBox.Show($"Ca sân này đã có lịch ({e.Cell.BookingCode ?? "Đang giữ chỗ"}). Vui lòng chọn ô Trống (màu xanh) để đặt sân mới!", "Thông báo đặt sân", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int tab = 0;
            if (string.Equals(e.Cell.VisualStatus, "InUse", StringComparison.OrdinalIgnoreCase)) tab = 1; // Checkout
            else if (string.Equals(e.Cell.VisualStatus, "Confirmed", StringComparison.OrdinalIgnoreCase)) tab = 0; // Checkin
            else if (string.Equals(e.Cell.VisualStatus, "PendingPayment", StringComparison.OrdinalIgnoreCase)) tab = 0;

            OpenPosDialog(e.Cell, e.Row, e.TimeSlot, tab);
        };

        _courtMatrixGrid.BookingRequested += async (s, e) =>
        {
            var slotEnd = e.Cell.BookingDate.Date + e.TimeSlot.EndTime;
            if (slotEnd <= DateTime.Now)
            {
                MessageBox.Show(
                    $"Khung giờ {e.TimeSlot.DisplayName} ngày {e.Cell.BookingDate:dd/MM/yyyy} đã qua thời gian hiện tại.\nVui lòng chọn ca từ khung giờ hiện tại trở về sau.",
                    "Khung giờ đã qua",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            int branchId = _fullMatrixData?.BranchId ?? UserSession.BranchId;
            using var dialog = new BookingCreateDialog(e.Cell, e.Row, e.TimeSlot, branchId);
            dialog.ShowDialog(this);
            if (dialog.HasDataChanged)
            {
                await LoadMatrixDataAsync();
                await LoadBookingsDataAsync();
                _lblMatrixStatusInfo.Text = $"Đã tạo đơn {dialog.CreatedBooking?.BookingCode ?? ""} cho {e.Row.CourtName} ({e.TimeSlot.DisplayName}).";
            }
        };

        _courtMatrixGrid.CellDoubleClicked += (s, e) =>
        {
            string msg = $"🏟️ THÔNG TIN CHI TIẾT CA SÂN THỂ THAO:\n\n" +
                         $"• Sân thi đấu: {e.Row.CourtName} ({e.Row.CourtTypeName})\n" +
                         $"• Khung giờ ca: {e.TimeSlot.DisplayName} (Ca {e.TimeSlot.SlotIndex})\n" +
                         $"• Trạng thái hiện tại: {e.Cell.VisualStatus}\n" +
                         $"• Đơn giá niêm yết: {e.Cell.Price:N0} VNĐ\n" +
                         $"• Khách hàng đặt: {e.Cell.CustomerName ?? "Chưa có"}\n" +
                         $"• Số điện thoại: {e.Cell.CustomerPhone ?? "Chưa có"}\n" +
                         $"• Mã đơn booking: {e.Cell.BookingCode ?? "Chưa có"}";

            MessageBox.Show(msg, "Chi Tiết Ca Sân", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };

        _pnlScheduleView.Controls.Add(_courtMatrixGrid);
        _pnlScheduleView.Controls.Add(posActionBar);
        _pnlScheduleView.Controls.Add(filterBar);
        _pnlScheduleView.Controls.Add(statusBar);
    }

    // =========================================================================
    // 10. PHƯƠNG THỨC NGHIỆP VỤ POS & QUẢN LÝ ĐẶT SÂN (BTL-21)
    // =========================================================================

    private void OpenPosDialogFromSelection(int initialTab)
    {
        var selectedCell = _courtMatrixGrid?.SelectedCells.FirstOrDefault();
        if (selectedCell != null && _fullMatrixData != null)
        {
            var row = _fullMatrixData.Rows.FirstOrDefault(r => r.CourtId == selectedCell.CourtId);
            var slot = _fullMatrixData.TimeSlots.FirstOrDefault(ts => ts.Id == selectedCell.TimeSlotId);
            OpenPosDialog(selectedCell, row, slot, initialTab);
            return;
        }
        OpenPosDialog(initialTab: initialTab);
    }

    public void OpenPosDialog(CourtTimeSlotCellDto? cell = null, CourtGridRowDto? row = null, TimeSlotDto? slot = null, int initialTab = 0)
    {
        if (IsCustomerRole(UserSession.Role))
        {
            MessageBox.Show("Chức năng quầy POS chỉ dành cho Lễ tân / Quản lý.", "Phân quyền", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var allCourts = _fullMatrixData?.Rows ?? new List<CourtGridRowDto>();
        using var dlg = new PosActionDialog(cell, row, slot, initialTab, allCourts);
        dlg.ShowDialog(this);
        if (dlg.HasDataChanged)
        {
            RefreshAfterPosMutation();
        }
    }

    public void OpenCounterSaleDialog(CourtTimeSlotCellDto? preselectCell = null)
    {
        var allCourts = _fullMatrixData?.Rows ?? new List<CourtGridRowDto>();
        using var dlg = new CounterSaleDialog(allCourts, preselectCell);
        dlg.ShowDialog(this);
        if (dlg.HasDataChanged)
        {
            RefreshAfterPosMutation();
        }
    }

    private void RefreshAfterPosMutation()
    {
        ApplyCourtMatrixFilter();
        RefreshDashboardMetrics();
        _ = LoadDashboardOverviewAsync();
        _ = LoadBookingsDataAsync();
        if (_branchManagementView != null)
        {
            _ = _branchManagementView.LoadDataAsync();
        }
    }

}
