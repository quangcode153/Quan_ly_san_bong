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
    // 6. TRANG 3: QUẢN LÝ ĐẶT SÂN & LỊCH SỬ HÓA ĐƠN (MỤC 7.3)
    // =========================================================================

    private void BuildBookingsPage(float factor)
    {
        _pnlBookingsView = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.LightBackground
        };

        // 1. THANH TÌM KIẾM & BỘ LỌC HÓA ĐƠN
        int topBarHeight = DpiHelper.Scale(60, factor);
        var filterBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = topBarHeight,
            BackColor = Color.White,
            Padding = new Padding(DpiHelper.Scale(16, factor), DpiHelper.Scale(12, factor), DpiHelper.Scale(16, factor), DpiHelper.Scale(12, factor))
        };
        filterBar.SizeChanged += (s, e) =>
        {
            int maxB = 0;
            foreach (Control c in filterBar.Controls)
                if (c.Bottom > maxB) maxB = c.Bottom;
            int desired = Math.Max(topBarHeight, maxB + filterBar.Padding.Bottom);
            if (filterBar.Height != desired) filterBar.Height = desired;
        };
        filterBar.Paint += (s, e) =>
        {
            using var borderPen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawLine(borderPen, 0, filterBar.Height - 1, filterBar.Width, filterBar.Height - 1);
        };

        var leftFilterFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent
        };

        _cboBookingsMode = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.2f * factor), FontStyle.Bold),
            Size = new Size(DpiHelper.Scale(175, factor), DpiHelper.Scale(32, factor)),
            Margin = new Padding(0, DpiHelper.Scale(2, factor), DpiHelper.Scale(12, factor), 0)
        };
        _cboBookingsMode.Items.AddRange(new object[]
        {
            "Đơn đặt sân",
            "Bill mua lẻ quầy"
        });
        _cboBookingsMode.SelectedIndex = 0;

        var lblDate = new Label
        {
            Text = "📅 Ngày:",
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.2f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, DpiHelper.Scale(7, factor), DpiHelper.Scale(6, factor), 0),
            UseMnemonic = false
        };

        _dtpBookingsDate = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "dd/MM/yyyy",
            Value = DateTime.Today,
            Font = new Font("Segoe UI", Math.Max(8.5f, 9.2f * factor), FontStyle.Regular),
            Size = new Size(DpiHelper.Scale(125, factor), DpiHelper.Scale(32, factor)),
            Margin = new Padding(0, DpiHelper.Scale(2, factor), DpiHelper.Scale(14, factor), 0)
        };
        _dtpBookingsDate.ValueChanged += async (s, e) => await LoadBookingsDataAsync();

        var lblStatus = new Label
        {
            Text = "Trạng thái:",
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.2f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, DpiHelper.Scale(7, factor), DpiHelper.Scale(6, factor), 0),
            UseMnemonic = false
        };

        _cboBookingStatusFilter = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", Math.Max(8.5f, 9.2f * factor), FontStyle.Regular),
            Size = new Size(DpiHelper.Scale(150, factor), DpiHelper.Scale(32, factor)),
            Margin = new Padding(0, DpiHelper.Scale(2, factor), DpiHelper.Scale(10, factor), 0)
        };
        _cboBookingStatusFilter.Items.AddRange(new object[]
        {
            "Tất cả trạng thái",
            "Chờ cọc (Pending)",
            "Đã cọc 30% (Confirmed)",
            "Đang đá (InUse)",
            "Đã tất toán 100% (Completed)",
            "Đã hủy (Cancelled)"
        });
        _cboBookingStatusFilter.SelectedIndex = 0;
        _cboBookingStatusFilter.SelectedIndexChanged += (s, e) => FilterBookingsGrid();

        _txtSearchBookings = new SearchTextBox
        {
            PlaceholderText = "Tìm theo mã đơn, khách hàng, SĐT...",
            Size = new Size(DpiHelper.Scale(210, factor), DpiHelper.Scale(34, factor)),
            MinimumSize = new Size(DpiHelper.Scale(180, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(10, factor), 0)
        };
        _txtSearchBookings.SearchSubmitted += (s, q) => FilterBookingsGrid();
        _txtSearchBookings.TextChanged += (s, e) => FilterBookingsGrid();

        leftFilterFlow.Controls.AddRange(new Control[] { _cboBookingsMode, lblDate, _dtpBookingsDate, lblStatus, _cboBookingStatusFilter, _txtSearchBookings });

        _cboBookingsMode.SelectedIndexChanged += async (s, e) =>
        {
            bool isDirect = _cboBookingsMode.SelectedIndex == 1;
            lblStatus.Visible = !isDirect;
            _cboBookingStatusFilter.Visible = !isDirect;
            if (_btnBookingsPrintReceipt != null)
                _btnBookingsPrintReceipt.Text = isDirect ? "Xem / In Bill PDF" : "In Hóa Đơn Tạm";
            if (_btnBookingsConfirmDeposit != null)
                _btnBookingsConfirmDeposit.Visible = !isDirect && CanUsePosOperations(UserSession.Role);
            await LoadBookingsDataAsync();
        };

        // Nút hành động bên phải
        var rightActionFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent
        };

        var btnConfirmDeposit = new ModernButton
        {
            Text = "Xác Nhận Cọc",
            IconChar = IconChar.MoneyCheckDollar,
            IconSize = 16,
            BackgroundColor = ColorTranslator.FromHtml("#D97706"),
            HoverColor = ColorTranslator.FromHtml("#B45309"),
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(132, factor), DpiHelper.Scale(36, factor)),
            CornerRadius = 6,
            Font = new Font("Segoe UI Semibold", Math.Max(8.2f, 8.8f * factor), FontStyle.Bold),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            UseMnemonic = false
        };
        _btnBookingsConfirmDeposit = btnConfirmDeposit;
        btnConfirmDeposit.Click += async (s, e) => await ConfirmSelectedBookingDepositAsync();

        var btnOpenPos = new ModernButton
        {
            Text = "Mở Quầy POS",
            IconChar = IconChar.CashRegister,
            IconSize = 16,
            BackgroundColor = UITheme.Primary,
            HoverColor = UITheme.PrimaryDark,
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(128, factor), DpiHelper.Scale(36, factor)),
            CornerRadius = 6,
            Font = new Font("Segoe UI Semibold", Math.Max(8.2f, 8.8f * factor), FontStyle.Bold),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            UseMnemonic = false
        };
        _btnBookingsOpenPos = btnOpenPos;
        btnOpenPos.Click += (s, e) => OpenPosDialog();

        var btnPrintReceipt = new ModernButton
        {
            Text = "In Hóa Đơn Tạm",
            IconChar = IconChar.Print,
            IconSize = 16,
            BackgroundColor = UITheme.NavySurface,
            HoverColor = UITheme.DarkNavy,
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(138, factor), DpiHelper.Scale(36, factor)),
            CornerRadius = 6,
            Font = new Font("Segoe UI Semibold", Math.Max(8.2f, 8.8f * factor), FontStyle.Bold),
            UseMnemonic = false
        };
        _btnBookingsPrintReceipt = btnPrintReceipt;
        btnPrintReceipt.Click += (s, e) => ShowSelectedInvoicePreview();

        var btnCustomerViewQr = new ModernButton
        {
            Text = "🎫 Xem Vé QR",
            IconChar = IconChar.Qrcode,
            IconSize = 16,
            BackgroundColor = UITheme.Primary,
            HoverColor = UITheme.PrimaryDark,
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(140, factor), DpiHelper.Scale(36, factor)),
            CornerRadius = 6,
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.2f * factor), FontStyle.Bold),
            Margin = new Padding(0, 0, DpiHelper.Scale(8, factor), 0),
            UseMnemonic = false,
            Visible = false
        };
        _btnCustomerViewQr = btnCustomerViewQr;
        btnCustomerViewQr.Click += (s, e) => ShowSelectedCustomerQrTicket();

        var btnCustomerBuyGear = new ModernButton
        {
            Text = "🛒 Đặt Thêm Đồ",
            IconChar = IconChar.BagShopping,
            IconSize = 16,
            BackgroundColor = UITheme.NavySurface,
            HoverColor = UITheme.DarkNavy,
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(150, factor), DpiHelper.Scale(36, factor)),
            CornerRadius = 6,
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.2f * factor), FontStyle.Bold),
            UseMnemonic = false,
            Visible = false
        };
        _btnCustomerBuyGear = btnCustomerBuyGear;
        btnCustomerBuyGear.Click += (s, e) => OpenCounterSaleDialog();

        rightActionFlow.Controls.AddRange(new Control[] { btnConfirmDeposit, btnOpenPos, btnPrintReceipt, btnCustomerViewQr, btnCustomerBuyGear });

        filterBar.Controls.Add(rightActionFlow);
        filterBar.Controls.Add(leftFilterFlow);

        // 2. THANH THỐNG KÊ TỔNG KẾT DƯỚI ĐÁY
        int bottomHeight = DpiHelper.Scale(38, factor);
        var bottomStatus = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = bottomHeight,
            BackColor = UITheme.NavySurface,
            Padding = new Padding(DpiHelper.Scale(16, factor), 0, DpiHelper.Scale(16, factor), 0)
        };

        _lblBookingsSummary = new Label
        {
            Text = "📊 Đang tải danh sách đơn đặt sân...",
            Font = new Font("Segoe UI", Math.Max(8f, 9f * factor), FontStyle.Regular),
            ForeColor = UITheme.TextLight,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        bottomStatus.Controls.Add(_lblBookingsSummary);

        // 3. KHUNG BẢNG DỮ LIỆU & EMPTY STATE
        var pnlGridContainer = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(DpiHelper.Scale(16, factor)),
            BackColor = UITheme.LightBackground
        };

        _dgvBookings = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            GridColor = UITheme.BorderColor
        };
        _dgvBookings.ColumnHeadersDefaultCellStyle.BackColor = UITheme.LightBackground;
        _dgvBookings.ColumnHeadersDefaultCellStyle.ForeColor = UITheme.TextPrimary;
        _dgvBookings.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.2f * factor), FontStyle.Bold);
        _dgvBookings.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _dgvBookings.ColumnHeadersHeight = DpiHelper.Scale(56, factor);
        _dgvBookings.DefaultCellStyle.Font = new Font("Segoe UI", Math.Max(8.5f, 9f * factor), FontStyle.Regular);
        _dgvBookings.DefaultCellStyle.ForeColor = UITheme.TextPrimary;
        _dgvBookings.DefaultCellStyle.SelectionBackColor = UITheme.PrimaryLight;
        _dgvBookings.DefaultCellStyle.SelectionForeColor = UITheme.TextPrimary;
        _dgvBookings.RowTemplate.Height = DpiHelper.Scale(38, factor);
        _dgvBookings.DefaultCellStyle.Padding = new Padding(DpiHelper.Scale(8, factor), DpiHelper.Scale(4, factor), DpiHelper.Scale(8, factor), DpiHelper.Scale(4, factor));
        _dgvBookings.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);

        _dgvBookings.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Mã Đơn", FillWeight = 12 });
        _dgvBookings.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Khách Hàng", FillWeight = 20 });
        _dgvBookings.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Số Điện Thoại", FillWeight = 16 });
        _dgvBookings.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sân Thi Đấu & Khung Giờ", FillWeight = 28 });
        _dgvBookings.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tổng Tiền", FillWeight = 15 });
        _dgvBookings.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Đã Thu / Cọc", FillWeight = 16 });
        _dgvBookings.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Còn Lại", FillWeight = 15 });
        _dgvBookings.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Trạng Thái", FillWeight = 22 });
        _dgvBookings.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thanh Toán", FillWeight = 18 });
        _dgvBookings.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Ngày Đặt", FillWeight = 15 });

        var statusBoldFont = new Font("Segoe UI Semibold", Math.Max(8.5f, 9f * factor), FontStyle.Bold);
        _dgvBookings.Disposed += (_, _) => statusBoldFont.Dispose();

        _dgvBookings.CellFormatting += (s, e) =>
        {
            if (e.ColumnIndex == 7 && e.Value != null) // Trạng thái
            {
                string val = e.Value.ToString() ?? "";
                if (val.Contains("thi đấu") || val.Contains("InUse") || val.Contains("Đang đá"))
                {
                    e.CellStyle!.ForeColor = UITheme.StatusInUse;
                    e.CellStyle!.Font = statusBoldFont;
                }
                else if (val.Contains("Đã cọc") || val.Contains("Confirmed"))
                {
                    e.CellStyle!.ForeColor = UITheme.StatusConfirmed;
                    e.CellStyle!.Font = statusBoldFont;
                }
                else if (val.Contains("tất toán") || val.Contains("thanh toán đủ") || val.Contains("Completed"))
                {
                    e.CellStyle!.ForeColor = UITheme.StatusAvailable;
                    e.CellStyle!.Font = statusBoldFont;
                }
                else if (val.Contains("hủy") || val.Contains("Cancelled"))
                {
                    e.CellStyle!.ForeColor = UITheme.TextMuted;
                }
                else if (val.Contains("Chờ cọc") || val.Contains("Holding"))
                {
                    e.CellStyle!.ForeColor = UITheme.StatusPendingPayment;
                    e.CellStyle!.Font = statusBoldFont;
                }
            }
        };

        _dgvBookings.SelectionChanged += (_, _) => UpdateBookingsConfirmButtonState();

        _dgvBookings.CellDoubleClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && e.RowIndex < _dgvBookings.Rows.Count)
            {
                var booking = _dgvBookings.Rows[e.RowIndex].Tag as BookingDto;
                if (booking != null)
                {
                    if (booking.BookingStatus == BookingStatus.Completed)
                        ShowSelectedInvoicePreview();
                    else
                        OpenPosDialog(null, null, null, booking.BookingStatus == BookingStatus.CheckedIn ? 1 : 0);
                }
            }
        };

        bool isCustomer = UserSession.Role.Equals("Customer", StringComparison.OrdinalIgnoreCase);
        _emptyBookingsState = new EmptyStateControl
        {
            Dock = DockStyle.Fill,
            Icon = IconChar.Receipt,
            Title = "Không tìm thấy đơn đặt sân nào",
            Description = isCustomer
                ? "Bạn chưa có đơn đặt sân nào trong ngày được chọn.\nHãy chọn khung giờ trống trên sơ đồ sân để đặt lịch trực tuyến ngay."
                : "Không có đơn đặt sân nào khớp với từ khóa tìm kiếm hoặc ngày được chọn.\nBạn có thể tạo đơn đặt mới trực tiếp tại Quầy POS.",
            ActionButtonText = isCustomer ? "+ Đặt Sân Trực Tuyến Ngay" : "Mở Quầy POS Tạo Đơn Mới",
            ShowActionButton = true,
            Visible = false
        };
        _emptyBookingsState.ActionClick += (s, e) =>
        {
            if (UserSession.Role.Equals("Customer", StringComparison.OrdinalIgnoreCase))
                NavigateTo(1);
            else
                OpenPosDialog();
        };

        pnlGridContainer.Controls.Add(_dgvBookings);

        _dgvDirectInvoices = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            GridColor = UITheme.BorderColor,
            Visible = false
        };
        _dgvDirectInvoices.ColumnHeadersDefaultCellStyle.BackColor = UITheme.LightBackground;
        _dgvDirectInvoices.ColumnHeadersDefaultCellStyle.ForeColor = UITheme.TextPrimary;
        _dgvDirectInvoices.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.2f * factor), FontStyle.Bold);
        _dgvDirectInvoices.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _dgvDirectInvoices.ColumnHeadersHeight = DpiHelper.Scale(52, factor);
        _dgvDirectInvoices.DefaultCellStyle.Font = new Font("Segoe UI", Math.Max(8.5f, 9f * factor), FontStyle.Regular);
        _dgvDirectInvoices.DefaultCellStyle.ForeColor = UITheme.TextPrimary;
        _dgvDirectInvoices.DefaultCellStyle.SelectionBackColor = UITheme.PrimaryLight;
        _dgvDirectInvoices.DefaultCellStyle.SelectionForeColor = UITheme.TextPrimary;
        _dgvDirectInvoices.RowTemplate.Height = DpiHelper.Scale(38, factor);
        _dgvDirectInvoices.DefaultCellStyle.Padding = new Padding(DpiHelper.Scale(8, factor), DpiHelper.Scale(4, factor), DpiHelper.Scale(8, factor), DpiHelper.Scale(4, factor));
        _dgvDirectInvoices.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);

        _dgvDirectInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Mã Hóa Đơn", FillWeight = 16 });
        _dgvDirectInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thời Gian", FillWeight = 13 });
        _dgvDirectInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Khách Hàng", FillWeight = 17 });
        _dgvDirectInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "SĐT", FillWeight = 12 });
        _dgvDirectInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Vật Phẩm / Sản Phẩm", FillWeight = 28 });
        _dgvDirectInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thanh Toán", FillWeight = 16 });
        _dgvDirectInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Giảm Giá", FillWeight = 11 });
        _dgvDirectInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tổng Tiền", FillWeight = 13 });
        _dgvDirectInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thu Ngân", FillWeight = 14 });
        _dgvDirectInvoices.CellDoubleClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && e.RowIndex < _dgvDirectInvoices.Rows.Count)
            {
                ShowSelectedInvoicePreview();
            }
        };

        pnlGridContainer.Controls.Add(_dgvDirectInvoices);
        pnlGridContainer.Controls.Add(_emptyBookingsState);

        _pnlBookingsView.Controls.Add(pnlGridContainer);
        _pnlBookingsView.Controls.Add(filterBar);
        _pnlBookingsView.Controls.Add(bottomStatus);
    }

    private async Task LoadBookingsDataAsync()
    {
        var selectedDate = _dtpBookingsDate?.Value.Date ?? DateTime.Today;
        int branchId = UserSession.BranchId;
        bool isDirectMode = _cboBookingsMode?.SelectedIndex == 1 && CanUsePosOperations(UserSession.Role);

        if (isDirectMode)
        {
            try
            {
                _allDirectInvoices = await PosApiService.GetDirectInvoicesAsync(branchId, selectedDate);
            }
            catch
            {
                _allDirectInvoices = new List<InvoiceDto>();
            }
            FilterDirectInvoicesGrid();
            return;
        }

        try
        {
            _allBookingsData = await BookingApiService.GetBookingsAsync(branchId, selectedDate);
        }
        catch
        {
            _allBookingsData = BookingApiService.GenerateMockBookings(branchId, selectedDate);
        }

        FilterBookingsGrid();
        RefreshDashboardMetrics();
    }

    private void FilterBookingsGrid()
    {
        if (_cboBookingsMode?.SelectedIndex == 1 && CanUsePosOperations(UserSession.Role))
        {
            FilterDirectInvoicesGrid();
            return;
        }
        if (_dgvBookings == null) return;
        if (_dgvDirectInvoices != null) _dgvDirectInvoices.Visible = false;

        string query = _txtSearchBookings?.Text.Trim().ToLowerInvariant() ?? "";
        int statusIdx = _cboBookingStatusFilter?.SelectedIndex ?? 0;

        bool isCustomer = IsCustomerRole(UserSession.Role);
        var filtered = _allBookingsData.Where(b =>
        {
            if (isCustomer)
            {
                bool isMine = (UserSession.UserId.HasValue && UserSession.UserId.Value > 0 && b.CustomerId == UserSession.UserId.Value) ||
                              (!string.IsNullOrWhiteSpace(UserSession.FullName) && string.Equals(b.CustomerName?.Trim(), UserSession.FullName.Trim(), StringComparison.OrdinalIgnoreCase));
                if (!isMine) return false;
            }

            bool matchQuery = string.IsNullOrWhiteSpace(query) ||
                              (b.BookingCode ?? string.Empty).ToLowerInvariant().Contains(query) ||
                              (b.CustomerName ?? string.Empty).ToLowerInvariant().Contains(query) ||
                              (b.CustomerPhone ?? string.Empty).ToLowerInvariant().Contains(query) ||
                              (b.PaymentMethodLabel ?? string.Empty).ToLowerInvariant().Contains(query) ||
                              b.Details.Any(d => (d.CourtName ?? string.Empty).ToLowerInvariant().Contains(query));

            if (!matchQuery) return false;

            return statusIdx switch
            {
                1 => b.BookingStatus == BookingStatus.Holding,
                2 => b.BookingStatus == BookingStatus.Confirmed,
                3 => b.BookingStatus == BookingStatus.CheckedIn,
                4 => b.BookingStatus == BookingStatus.Completed,
                5 => b.BookingStatus == BookingStatus.Cancelled,
                _ => true
            };
        }).ToList();

        _dgvBookings.Rows.Clear();

        foreach (var b in filtered)
        {
            string courts = string.Join(", ", b.Details.Select(d => $"{d.CourtName} ({d.TimeSlotDisplayName})"));
            if (string.IsNullOrEmpty(courts)) courts = "Sân 5-A (Bắc) (17:00 - 18:00)";

            string statusText = b.BookingStatus switch
            {
                BookingStatus.Holding => "Chờ cọc",
                BookingStatus.Confirmed => (b.PaymentStatus == PaymentStatus.FullyPaid || b.DepositAmount >= b.TotalAmount)
                    ? "Đã thanh toán đủ"
                    : "Đã cọc 30%",
                BookingStatus.CheckedIn => "Đang thi đấu",
                BookingStatus.Completed => "Đã tất toán",
                BookingStatus.Cancelled => "Đã hủy",
                BookingStatus.NoShow => "Vắng mặt (No-show)",
                _ => b.BookingStatus.ToString()
            };

            string payLabel = !string.IsNullOrWhiteSpace(b.PaymentMethodLabel)
                ? b.PaymentMethodLabel
                : (b.PaymentStatus == PaymentStatus.Unpaid ? "⏳ Chưa thanh toán" : "💵 Tiền mặt");

            decimal paidOrDeposit = b.BookingStatus == BookingStatus.Holding ? 0m : b.DepositAmount;
            decimal remaining = b.BookingStatus == BookingStatus.Holding ? b.TotalAmount : b.RemainingAmount;

            int rowIdx = _dgvBookings.Rows.Add(
                b.BookingCode,
                b.CustomerName,
                b.CustomerPhone,
                courts,
                b.TotalAmount.ToString("N0") + " đ",
                paidOrDeposit.ToString("N0") + " đ",
                remaining.ToString("N0") + " đ",
                statusText,
                payLabel,
                b.CreatedAt.ToString("HH:mm - dd/MM")
            );

            _dgvBookings.Rows[rowIdx].Tag = b;
        }

        bool hasData = filtered.Count > 0;
        _dgvBookings.Visible = hasData;
        _emptyBookingsState.Visible = !hasData;

        decimal totalRevenue = filtered.Where(b => b.BookingStatus != BookingStatus.Cancelled).Sum(b => b.TotalAmount);
        decimal depositCollected = filtered
            .Where(b => b.BookingStatus != BookingStatus.Cancelled && b.BookingStatus != BookingStatus.Holding)
            .Sum(b => b.DepositAmount);
        if (isCustomer)
        {
            _lblBookingsSummary.Text = $"📜 Lịch sử của bạn: {filtered.Count} đơn đặt  •  Tổng giá trị: {totalRevenue:N0} VNĐ  •  Đã cọc: {depositCollected:N0} VNĐ";
        }
        else
        {
            int expiredHoldingCount = filtered.Count(b => b.BookingStatus == BookingStatus.Holding && (DateTime.Now - b.CreatedAt).TotalMinutes > 15);
            string antiSpamWarning = expiredHoldingCount > 0
                ? $"  ⚠️ CẢNH BÁO: {expiredHoldingCount} ca giữ chỗ quá 15 phút (cần giải phóng sân)"
                : string.Empty;
            _lblBookingsSummary.Text = $"Tổng số: {filtered.Count} đơn đặt  •  Tổng giá trị ca sân: {totalRevenue:N0} VNĐ  •  Tiền cọc đã thu: {depositCollected:N0} VNĐ{antiSpamWarning}";
        }
        UpdateBookingsConfirmButtonState();
    }

    private void UpdateBookingsConfirmButtonState()
    {
        if (_btnBookingsConfirmDeposit == null || _dgvBookings == null) return;
        BookingDto? selected = null;
        if (_dgvBookings.SelectedRows.Count > 0)
            selected = _dgvBookings.SelectedRows[0].Tag as BookingDto;
        else if (_dgvBookings.CurrentRow != null)
            selected = _dgvBookings.CurrentRow.Tag as BookingDto;

        _btnBookingsConfirmDeposit.Enabled = selected != null && selected.BookingStatus == BookingStatus.Holding;
    }

    private async Task ConfirmSelectedBookingDepositAsync()
    {
        if (!CanUsePosOperations(UserSession.Role)) return;

        BookingDto? selectedBooking = null;
        if (_dgvBookings.SelectedRows.Count > 0)
        {
            selectedBooking = _dgvBookings.SelectedRows[0].Tag as BookingDto;
        }

        if (selectedBooking == null)
        {
            MessageBox.Show("Vui lòng chọn một đơn đặt sân ở trạng thái 'Chờ cọc' trong danh sách.", "Chưa chọn đơn", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (selectedBooking.BookingStatus != BookingStatus.Holding)
        {
            MessageBox.Show($"Đơn '{selectedBooking.BookingCode}' không ở trạng thái Chờ cọc (hiện tại: {selectedBooking.BookingStatus}).", "Không thể xác nhận", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        decimal depositAmount = selectedBooking.DepositAmount > 0
            ? selectedBooking.DepositAmount
            : Math.Round(selectedBooking.TotalAmount * 0.30m, 0);

        var confirm = MessageBox.Show(
            $"Xác nhận đã nhận tiền cọc {depositAmount:N0} VNĐ cho đơn '{selectedBooking.BookingCode}'?\nKhách hàng: {selectedBooking.CustomerName} ({selectedBooking.CustomerPhone})",
            "Xác nhận đặt cọc", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        if (_btnBookingsConfirmDeposit != null) _btnBookingsConfirmDeposit.Enabled = false;
        Cursor = Cursors.WaitCursor;

        try
        {
            await BookingApiService.ConfirmDepositAsync(selectedBooking.Id, depositAmount);
            MessageBox.Show($"Đã xác nhận đặt cọc {depositAmount:N0} VNĐ cho đơn '{selectedBooking.BookingCode}' thành công!",
                "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await LoadBookingsDataAsync();
            await LoadMatrixDataAsync();
        }
        catch (ApiException ex)
        {
            MessageBox.Show(ex.Message, "Không thể xác nhận cọc", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi kết nối khi xác nhận đặt cọc: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed)
            {
                Cursor = Cursors.Default;
                if (_btnBookingsConfirmDeposit != null) _btnBookingsConfirmDeposit.Enabled = true;
            }
        }
    }

    private void ShowSelectedCustomerQrTicket()
    {
        BookingDto? selectedBooking = null;
        if (_dgvBookings.SelectedRows.Count > 0)
        {
            selectedBooking = _dgvBookings.SelectedRows[0].Tag as BookingDto;
        }
        if (selectedBooking == null)
        {
            MessageBox.Show("Vui lòng chọn một đơn đặt sân trong lịch sử để xem vé QR.", "Chưa chọn đơn", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using var qrDialog = new TicketQrDialog(selectedBooking);
        qrDialog.ShowDialog(this);
    }

    private void FilterDirectInvoicesGrid()
    {
        if (_dgvDirectInvoices == null) return;

        if (_dgvBookings != null) _dgvBookings.Visible = false;
        string query = _txtSearchBookings?.Text.Trim().ToLowerInvariant() ?? "";

        var filtered = _allDirectInvoices.Where(inv =>
            string.IsNullOrWhiteSpace(query) ||
            (inv.InvoiceCode ?? string.Empty).ToLowerInvariant().Contains(query) ||
            (inv.CustomerName ?? string.Empty).ToLowerInvariant().Contains(query) ||
            (inv.CustomerPhone ?? string.Empty).ToLowerInvariant().Contains(query) ||
            (inv.SupplementSummary ?? string.Empty).ToLowerInvariant().Contains(query) ||
            (inv.PaymentMethodName ?? string.Empty).ToLowerInvariant().Contains(query) ||
            (inv.CashierName ?? string.Empty).ToLowerInvariant().Contains(query)
        ).ToList();

        _dgvDirectInvoices.Rows.Clear();
        foreach (var inv in filtered)
        {
            string itemsText = !string.IsNullOrWhiteSpace(inv.SupplementSummary)
                ? inv.SupplementSummary!
                : string.Join(", ", inv.ServiceDetails.Select(d => $"{d.ServiceItemName} x{d.Quantity}"));
            int idx = _dgvDirectInvoices.Rows.Add(
                inv.InvoiceCode,
                inv.CreatedAt.ToString("HH:mm dd/MM/yyyy"),
                inv.CustomerName,
                string.IsNullOrWhiteSpace(inv.CustomerPhone) ? "—" : inv.CustomerPhone,
                itemsText,
                inv.PaymentMethodName,
                $"{inv.DiscountAmount:N0}đ",
                $"{inv.TotalAmount:N0}đ",
                inv.CashierName);
            _dgvDirectInvoices.Rows[idx].Tag = inv;
        }

        bool hasData = filtered.Count > 0;
        _dgvDirectInvoices.Visible = hasData;
        if (_emptyBookingsState != null)
        {
            _emptyBookingsState.Visible = !hasData;
            if (!hasData)
            {
                _emptyBookingsState.Title = "Chưa có bill bán lẻ nào trong ngày";
                _emptyBookingsState.Description = "Không có hóa đơn bán lẻ vật phẩm / đồ uống nào khớp với ngày hoặc từ khóa tìm kiếm.";
                _emptyBookingsState.ActionButtonText = "Mở Quầy POS Tạo Bill Mới";
                _emptyBookingsState.ShowActionButton = true;
            }
        }

        if (_lblBookingsSummary != null)
        {
            decimal totalRev = filtered.Sum(x => x.TotalAmount);
            _lblBookingsSummary.Text = $"Tổng số: {filtered.Count} bill bán lẻ quầy  |  Tổng doanh thu bán lẻ: {totalRev:N0} đ";
        }
    }

    private void ShowSelectedInvoicePreview()
    {
        if (_cboBookingsMode?.SelectedIndex == 1 && _dgvDirectInvoices != null && CanUsePosOperations(UserSession.Role))
        {
            InvoiceDto? selectedInv = _dgvDirectInvoices.SelectedRows.Count > 0
                ? _dgvDirectInvoices.SelectedRows[0].Tag as InvoiceDto
                : _allDirectInvoices.FirstOrDefault();

            if (selectedInv == null)
            {
                MessageBox.Show("Vui lòng chọn một bill bán lẻ trên bảng để xem hoặc in PDF.", "Chưa chọn bill", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var directPreview = new InvoicePreviewDialog(selectedInv);
            directPreview.ShowDialog(this);
            return;
        }

        BookingDto? selectedBooking = null;
        if (_dgvBookings.SelectedRows.Count > 0)
        {
            selectedBooking = _dgvBookings.SelectedRows[0].Tag as BookingDto;
        }

        if (selectedBooking == null && _allBookingsData.Count > 0)
        {
            selectedBooking = _allBookingsData[0];
        }

        if (selectedBooking == null)
        {
            MessageBox.Show("Vui lòng chọn một đơn đặt sân trên bảng để xem trước hóa đơn.", "Chưa chọn đơn", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var invoice = new InvoiceDto
        {
            InvoiceCode = $"HD-{DateTime.Today:yyyyMMdd}-{selectedBooking.Id:D3}",
            BookingCode = selectedBooking.BookingCode,
            BranchId = selectedBooking.BranchId,
            BranchName = selectedBooking.BranchName,
            CustomerName = selectedBooking.CustomerName,
            CustomerPhone = selectedBooking.CustomerPhone,
            CourtFee = selectedBooking.TotalAmount,
            ServiceFee = 35000,
            DiscountAmount = 0,
            DepositPaid = selectedBooking.DepositAmount,
            CashGiven = selectedBooking.TotalAmount + 35000 - selectedBooking.DepositAmount,
            PaymentMethod = selectedBooking.PaymentMethod ?? PaymentMethod.Cash,
            CashierName = UserSession.FullName,
            CreatedAt = DateTime.Now,
            ServiceDetails = new List<BookingServiceDetailDto>
            {
                new() { ServiceItemName = "Nước điện giải Revive", Unit = "Chai", Quantity = 2, UnitPrice = 15000 },
                new() { ServiceItemName = "Khăn lạnh thể thao", Unit = "Cái", Quantity = 1, UnitPrice = 5000 }
            }
        };

        using var preview = new InvoicePreviewDialog(invoice);
        preview.ShowDialog(this);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        UserSession.OnSessionExpired -= HandleSessionExpired;
        if (_courtRealtimeClient != null)
        {
            var clientToDispose = _courtRealtimeClient;
            _courtRealtimeClient = null;
            _ = Task.Run(async () =>
            {
                try { await clientToDispose.DisposeAsync(); } catch { }
            });
        }
    }
}
