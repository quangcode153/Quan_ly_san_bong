using System.Drawing.Drawing2D;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WinForms.Controls.Badges;
using BTLtruc_quan.WinForms.Controls.Buttons;
using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Controls.Inputs;
using BTLtruc_quan.WinForms.Services.Endpoints;
using BTLtruc_quan.WinForms.Services.Network;
using FontAwesome.Sharp;

namespace BTLtruc_quan.WinForms.Forms;

/// <summary>
/// Hộp thoại Thao tác Nghiệp vụ POS Quầy Lễ tân (BTL-21)
/// Hỗ trợ 4 nghiệp vụ chính: Check-in, Checkout tất toán 70%, Đổi sân khẩn cấp, Hủy ca hoàn cọc 3 mốc.
/// </summary>
public partial class PosActionDialog : Form
{
    // Context Data
    private CourtTimeSlotCellDto? _initialCell;
    private CourtGridRowDto? _initialRow;
    private readonly TimeSlotDto? _initialTimeSlot;
    private readonly int _initialTabIndex;
    private readonly List<CourtGridRowDto> _allCourts;

    // Services Catalog
    private List<ServiceItemDto> _availableServices = new();
    private readonly List<BookingServiceDetailDto> _selectedServices = new();

    // Controls
    private Panel _pnlTopTabs = null!;
    private Panel _pnlTabContainer = null!;
    private ModernButton[] _tabButtons = null!;
    private Panel[] _tabPanels = null!;
    private int _currentTabIndex = 0;

    // Tab 1: Check-in Controls
    private SearchTextBox _txtCheckInSearch = null!;
    private Label _lblCheckInDetails = null!;
    private StatusBadge _badgeCheckInStatus = null!;
    private TextBox _txtCheckInNotes = null!;
    private ModernButton _btnConfirmCheckIn = null!;
    private ModernButton _btnConfirmDepositTab = null!;
    private string _activeBookingCode = string.Empty;
    private decimal _activeCourtFee = 0;
    private decimal _activeDepositPaid = 0;

    // Tab 2: Checkout Controls
    private Label _lblCheckoutBookingInfo = null!;
    private ComboBox _cboCheckoutBooking = null!;
    private readonly List<(CourtGridRowDto Row, CourtTimeSlotCellDto Cell)> _checkoutBookingCells = new();
    private ComboBox _cboServices = null!;
    private NumericUpDown _numServiceQty = null!;
    private DataGridView _dgvSelectedServices = null!;
    private Label _lblCheckoutCalculation = null!;
    private TextBox _txtCashGiven = null!;
    private Label _lblCashReturn = null!;
    private ComboBox _cboPaymentMethod = null!;
    private ModernButton _btnConfirmCheckout = null!;

    // Tab 3: Change Court Controls
    private Label _lblChangeCourtCurrent = null!;
    private ComboBox _cboSourceBooking = null!;
    private readonly List<(CourtGridRowDto Row, CourtTimeSlotCellDto Cell)> _sourceBookingCells = new();
    private ComboBox _cboTargetCourt = null!;
    private bool _isUpdatingCash = false;
    private ComboBox _cboTargetSlot = null!;
    private TextBox _txtChangeReason = null!;
    private ModernButton _btnConfirmChangeCourt = null!;

    // Tab 4: Cancel & Refund Controls
    private ComboBox _cboCancelBooking = null!;
    private readonly List<(CourtGridRowDto Row, CourtTimeSlotCellDto Cell)> _cancelBookingCells = new();
    private CourtGridRowDto? _selectedCancelRow;
    private CourtTimeSlotCellDto? _selectedCancelCell;
    private Label _lblCancelBookingInfo = null!;
    private StatusBadge _badgeRefundPolicy = null!;
    private Label _lblRefundCalc = null!;
    private TextBox _txtCancelReason = null!;
    private ModernButton _btnConfirmCancel = null!;
    private decimal _refundAmount = 0;

    public CourtTimeSlotCellDto? ResultCell { get; private set; }
    public bool HasDataChanged { get; private set; } = false;

    public PosActionDialog(
        CourtTimeSlotCellDto? initialCell = null,
        CourtGridRowDto? initialRow = null,
        TimeSlotDto? initialTimeSlot = null,
        int initialTabIndex = 0,
        List<CourtGridRowDto>? allCourts = null)
    {
        _initialCell = initialCell;
        _initialRow = initialRow;
        _initialTimeSlot = initialTimeSlot;
        _initialTabIndex = Math.Clamp(initialTabIndex, 0, 3);
        _allCourts = allCourts ?? new List<CourtGridRowDto>();

        InitializeComponent();
        InitializeBookingDataSync();
        ApplyLifecycleConstraints();
        SetupKeyboardShortcuts();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await LoadServicesFromApiAsync();
    }

    private void InitializeComponent()
    {
        float factor = DpiHelper.GetScaleFactor(this);

        Text = "SPORTCHAIN POS - HỘP THOẠI THAO TÁC NGHIỆP VỤ CA SÂN";
        Size = new Size(DpiHelper.Scale(920, factor), DpiHelper.Scale(660, factor));
        MinimumSize = new Size(DpiHelper.Scale(850, factor), DpiHelper.Scale(600, factor));
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 9f, FontStyle.Regular);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        // 1. THANH ĐIỀU HƯỚNG TABS PHÍA TRÊN
        int tabHeaderHeight = DpiHelper.Scale(54, factor);
        _pnlTopTabs = new Panel
        {
            Dock = DockStyle.Top,
            Height = tabHeaderHeight,
            BackColor = UITheme.DarkNavy,
            Padding = new Padding(DpiHelper.Scale(12, factor), DpiHelper.Scale(8, factor), DpiHelper.Scale(12, factor), 0)
        };

        var tabFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent
        };

        _tabButtons = new ModernButton[4];
        _tabButtons[0] = CreateTabButton("🛎️ Check-in Nhận Sân", IconChar.UserCheck, 0, factor);
        _tabButtons[1] = CreateTabButton("💳 Checkout & Tất Toán", IconChar.CashRegister, 1, factor);
        _tabButtons[2] = CreateTabButton("🔄 Đổi Sân / Đổi Ca", IconChar.ArrowRightArrowLeft, 2, factor);
        _tabButtons[3] = CreateTabButton("❌ Hủy Ca & Hoàn Cọc", IconChar.CalendarXmark, 3, factor);

        foreach (var btn in _tabButtons)
            tabFlow.Controls.Add(btn);

        _pnlTopTabs.Controls.Add(tabFlow);

        // 2. KHUNG NỘI DUNG TABS
        _pnlTabContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.LightBackground,
            Padding = new Padding(DpiHelper.Scale(20, factor))
        };

        _tabPanels = new Panel[4];
        _tabPanels[0] = BuildTab1CheckIn(factor);
        _tabPanels[1] = BuildTab2Checkout(factor);
        _tabPanels[2] = BuildTab3ChangeCourt(factor);
        _tabPanels[3] = BuildTab4CancelRefund(factor);

        foreach (var pnl in _tabPanels)
        {
            pnl.Dock = DockStyle.Fill;
            _pnlTabContainer.Controls.Add(pnl);
        }

        Controls.Add(_pnlTabContainer);
        Controls.Add(_pnlTopTabs);

        SwitchTab(_initialTabIndex);
    }

    private ModernButton CreateTabButton(string text, IconChar icon, int index, float factor)
    {
        var btn = new ModernButton
        {
            Text = text,
            IconChar = icon,
            IconSize = 16,
            Size = new Size(DpiHelper.Scale(195, factor), DpiHelper.Scale(42, factor)),
            CornerRadius = 8,
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.2f * factor), FontStyle.Bold),
            Margin = new Padding(0, 0, DpiHelper.Scale(8, factor), 0),
            UseMnemonic = false
        };
        btn.Click += (s, e) => SwitchTab(index);
        return btn;
    }

    private void SwitchTab(int index)
    {
        _currentTabIndex = index;
        for (int i = 0; i < 4; i++)
        {
            bool isActive = (i == index);
            _tabPanels[i].Visible = isActive;
            if (isActive) _tabPanels[i].BringToFront();

            _tabButtons[i].BackgroundColor = isActive ? UITheme.Primary : Color.Transparent;
            _tabButtons[i].ForeColor = isActive ? Color.White : UITheme.TextLight;
            _tabButtons[i].IconColor = isActive ? Color.White : UITheme.TextMuted;
        }
    }

    private void DrawCardBorder(object? sender, PaintEventArgs e)
    {
        if (sender is Control c)
        {
            using var borderPen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, c.Width - 1, c.Height - 1);
        }
    }

    // =========================================================================
    // NẠP DỮ LIỆU BAN ĐẦU & TÍNH TOÁN
    // =========================================================================

    private void InitializeBookingDataSync()
    {
        // 1. Nạp danh mục dịch vụ fallback ngay lập tức để UI sẵn sàng đồng bộ
        PopulateServicesComboBox(GetFallbackServices());

        // 2. Nạp danh sách ca nguồn đang đặt & sân đích cho Tab Đổi sân
        _sourceBookingCells.Clear();
        _cboSourceBooking.Items.Clear();
        int preselectSourceIdx = -1;

        foreach (var row in _allCourts)
        {
            foreach (var cell in row.Cells)
            {
                if (string.Equals(cell.VisualStatus, "Confirmed", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "PendingPayment", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "InUse", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "CheckedIn", StringComparison.OrdinalIgnoreCase))
                {
                    _sourceBookingCells.Add((row, cell));
                    string code = cell.BookingCode ?? $"BK-{cell.BookingId ?? 0}";
                    string cust = cell.CustomerName ?? "Khách";
                    _cboSourceBooking.Items.Add($"[{code}] {row.CourtName} • Ca #{cell.TimeSlotId} - {cust}");
                    if (_initialCell != null && ReferenceEquals(cell, _initialCell))
                    {
                        preselectSourceIdx = _sourceBookingCells.Count - 1;
                    }
                }
            }
        }

        if (_sourceBookingCells.Count == 0)
        {
            _cboSourceBooking.Items.Add("Không có ca đặt sân nào để đổi");
            _cboSourceBooking.SelectedIndex = 0;
            _cboSourceBooking.Enabled = false;
            _btnConfirmChangeCourt.Enabled = false;
        }
        else
        {
            _cboSourceBooking.Enabled = true;
            _cboSourceBooking.SelectedIndex = preselectSourceIdx >= 0 ? preselectSourceIdx : 0;
        }

        _cboTargetCourt.Items.Clear();
        foreach (var court in _allCourts)
        {
            if (_initialRow == null || court.CourtId != _initialRow.CourtId)
            {
                _cboTargetCourt.Items.Add($"{court.CourtName} ({court.CourtTypeName})");
            }
        }
        if (_cboTargetCourt.Items.Count > 0) _cboTargetCourt.SelectedIndex = 0;

        _cboTargetSlot.Items.Clear();
        for (int i = 6; i <= 22; i++)
        {
            _cboTargetSlot.Items.Add($"Ca {i - 5}: {i:D2}:00 - {i + 1:D2}:00");
        }
        if (_cboTargetSlot.Items.Count > 0) _cboTargetSlot.SelectedIndex = 0;

        // 2b. Nạp danh sách ca có thể hủy cho Tab 4 (Hủy Ca & Hoàn Cọc)
        PopulateCancelBookingsComboBox();

        // 3. Nạp thông tin từ Cell được truyền vào
        if (_initialCell != null && _initialRow != null && _initialTimeSlot != null)
        {
            _activeBookingCode = _initialCell.BookingCode ?? $"BK-{_initialCell.CourtId}{_initialCell.TimeSlotId:D2}";
            _activeCourtFee = _initialCell.Price > 0 ? _initialCell.Price : 350000m;
            _activeDepositPaid = Math.Round(_activeCourtFee * 0.30m);

            string custName = _initialCell.CustomerName ?? "Khách đặt tại quầy";
            string custPhone = _initialCell.CustomerPhone ?? "0912345678";

            // Tab 1 UI
            _txtCheckInSearch.Text = _activeBookingCode;
            _badgeCheckInStatus.SetStatus(_initialCell.VisualStatus, _initialCell.VisualStatus);
            _lblCheckInDetails.Text = $"• Khách hàng: {custName}   • SĐT: {custPhone}\n" +
                                      $"• Sân: {_initialRow.CourtName} ({_initialRow.CourtTypeName})   • Khung giờ: {_initialTimeSlot.DisplayName}\n" +
                                      $"• Ngày thi đấu: {_initialCell.BookingDate:dd/MM/yyyy}\n" +
                                      $"• Giá thuê sân niêm yết: {_activeCourtFee:N0} VNĐ\n" +
                                      $"• Đã thanh toán cọc (Pha 1 - 30%): {_activeDepositPaid:N0} VNĐ\n" +
                                      $"• Tiền sân còn lại phải thu (Pha 2 - 70%): {(_activeCourtFee - _activeDepositPaid):N0} VNĐ";

            // Tab 2 UI
            _lblCheckoutBookingInfo.Text = $"🏟️ Đơn #{_activeBookingCode} | Khách: {custName} ({custPhone}) | {_initialRow.CourtName} ({_initialTimeSlot.DisplayName})";

            // Tab 3 UI
            _lblChangeCourtCurrent.Text = $"Sân hiện tại: {_initialRow.CourtName} ({_initialRow.CourtTypeName}) • Khung giờ: {_initialTimeSlot.DisplayName}\n" +
                                          $"Khách hàng: {custName} • Mã đơn: {_activeBookingCode}";

            // Tab 4 UI (Hủy hoàn cọc 3 mốc) -> đồng bộ qua PopulateCancelBookingsComboBox()
        }
        else
        {
            _lblCheckInDetails.Text = "Chưa chọn ô ca sân. Hãy nhập mã đơn hoặc số điện thoại vào ô tìm kiếm bên trên.";
        }

        // Nạp danh sách ca tất toán cho Tab 2
        _checkoutBookingCells.Clear();
        _cboCheckoutBooking.Items.Clear();
        int preselectCheckoutIdx = -1;
        foreach (var row in _allCourts)
        {
            foreach (var cell in row.Cells)
            {
                if (string.Equals(cell.VisualStatus, "InUse", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "CheckedIn", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "Confirmed", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "PendingPayment", StringComparison.OrdinalIgnoreCase))
                {
                    _checkoutBookingCells.Add((row, cell));
                    string code = cell.BookingCode ?? $"BK-{cell.BookingId ?? 0}";
                    string cust = cell.CustomerName ?? "Khách";
                    _cboCheckoutBooking.Items.Add($"[{code}] {row.CourtName} • Ca #{cell.TimeSlotId} - {cust}");
                    if (_initialCell != null && ReferenceEquals(cell, _initialCell))
                    {
                        preselectCheckoutIdx = _checkoutBookingCells.Count - 1;
                    }
                }
            }
        }

        if (_checkoutBookingCells.Count == 0)
        {
            _cboCheckoutBooking.Items.Add("Không có ca sân nào cần tất toán");
            _cboCheckoutBooking.SelectedIndex = 0;
            _cboCheckoutBooking.Enabled = false;
            _activeCourtFee = 0m;
            _activeDepositPaid = 0m;
            _lblCheckoutBookingInfo.Text = "⚠️ Vui lòng chọn một ca sân bên dưới để tiến hành tất toán.";
            _btnConfirmCheckout.Enabled = false;
        }
        else
        {
            _cboCheckoutBooking.Enabled = true;
            _cboCheckoutBooking.SelectedIndex = preselectCheckoutIdx >= 0 ? preselectCheckoutIdx : 0;
        }

        UpdateCheckoutCalculation();
    }

    private async Task LoadServicesFromApiAsync()
    {
        try
        {
            var services = await BranchAdminApiService.GetServicesAsync(UserSession.BranchId);
            if (IsDisposed || Disposing || _cboServices.IsDisposed) return;

            if (services != null && services.Count > 0)
            {
                PopulateServicesComboBox(services);
            }
        }
        catch
        {
            // Giữ nguyên danh mục dịch vụ fallback đã nạp đồng bộ khi Backend offline
        }
    }

    private void PopulateServicesComboBox(List<ServiceItemDto> services)
    {
        _availableServices = services;
        _cboServices.Items.Clear();
        foreach (var svc in _availableServices)
        {
            _cboServices.Items.Add($"{svc.Name} ({svc.Price:N0} đ / {svc.Unit})");
        }
        if (_cboServices.Items.Count > 0) _cboServices.SelectedIndex = 0;
    }

    private List<ServiceItemDto> GetFallbackServices()
    {
        return new List<ServiceItemDto>
        {
            new() { Id = 1, Name = "Nước suối Aquafina 500ml", Unit = "Chai", Price = 10000, StockQuantity = 50 },
            new() { Id = 2, Name = "Nước tăng lực RedBull", Unit = "Lon", Price = 20000, StockQuantity = 40 },
            new() { Id = 3, Name = "Nước điện giải Revive", Unit = "Chai", Price = 15000, StockQuantity = 35 },
            new() { Id = 4, Name = "Trà chanh C2", Unit = "Chai", Price = 12000, StockQuantity = 30 },
            new() { Id = 5, Name = "Thuê bóng đá thi đấu số 5", Unit = "Quả/Ca", Price = 30000, StockQuantity = 10 },
            new() { Id = 6, Name = "Thuê vợt cầu lông cao cấp", Unit = "Cây/Ca", Price = 30000, StockQuantity = 12 },
            new() { Id = 7, Name = "Khăn lạnh thể thao", Unit = "Cái", Price = 5000, StockQuantity = 100 }
        };
    }

    private void SetupKeyboardShortcuts()
    {
        KeyPreview = true;
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                Close();
            }
            else if (e.KeyCode == Keys.F1)
            {
                e.Handled = true;
                SwitchTab(0);
                _txtCheckInSearch.Focus();
            }
            else if (e.KeyCode == Keys.Enter && ActiveControl is not TextBoxBase { Multiline: true })
            {
                if (ActiveControl == _txtCheckInSearch || _txtCheckInSearch.ContainsFocus) return;
                e.Handled = true;
                if (_currentTabIndex == 0 && _btnConfirmCheckIn.Enabled)
                    _btnConfirmCheckIn.PerformClick();
                else if (_currentTabIndex == 1 && _btnConfirmCheckout.Enabled)
                    _btnConfirmCheckout.PerformClick();
                else if (_currentTabIndex == 2 && _btnConfirmChangeCourt.Enabled)
                    _btnConfirmChangeCourt.PerformClick();
                else if (_currentTabIndex == 3 && _btnConfirmCancel.Enabled)
                    _btnConfirmCancel.PerformClick();
            }
        };
    }

    private void SyncPaymentMethodCashInput()
    {
        bool isVietQr = _cboPaymentMethod.SelectedIndex == 1;
        decimal serviceTotal = _selectedServices.Sum(s => s.Quantity * s.UnitPrice);
        decimal totalAmount = _activeCourtFee + serviceTotal;
        decimal finalDue = Math.Max(0, totalAmount - _activeDepositPaid);

        if (isVietQr)
        {
            _txtCashGiven.Text = finalDue.ToString("N0");
            _txtCashGiven.Enabled = false;
        }
        else
        {
            _txtCashGiven.Enabled = true;
        }
        // Nạp danh sách ca tất toán cho Tab 2
        _checkoutBookingCells.Clear();
        _cboCheckoutBooking.Items.Clear();
        int preselectCheckoutIdx = -1;
        foreach (var row in _allCourts)
        {
            foreach (var cell in row.Cells)
            {
                if (string.Equals(cell.VisualStatus, "InUse", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "CheckedIn", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "Confirmed", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "PendingPayment", StringComparison.OrdinalIgnoreCase))
                {
                    _checkoutBookingCells.Add((row, cell));
                    string code = cell.BookingCode ?? $"BK-{cell.BookingId ?? 0}";
                    string cust = cell.CustomerName ?? "Khách";
                    _cboCheckoutBooking.Items.Add($"[{code}] {row.CourtName} • Ca #{cell.TimeSlotId} - {cust}");
                    if (_initialCell != null && ReferenceEquals(cell, _initialCell))
                    {
                        preselectCheckoutIdx = _checkoutBookingCells.Count - 1;
                    }
                }
            }
        }

        if (_checkoutBookingCells.Count == 0)
        {
            _cboCheckoutBooking.Items.Add("Không có ca sân nào cần tất toán");
            _cboCheckoutBooking.SelectedIndex = 0;
            _cboCheckoutBooking.Enabled = false;
            _activeCourtFee = 0m;
            _activeDepositPaid = 0m;
            _lblCheckoutBookingInfo.Text = "⚠️ Vui lòng chọn một ca sân bên dưới để tiến hành tất toán.";
            _btnConfirmCheckout.Enabled = false;
        }
        else
        {
            _cboCheckoutBooking.Enabled = true;
            _cboCheckoutBooking.SelectedIndex = preselectCheckoutIdx >= 0 ? preselectCheckoutIdx : 0;
        }

        UpdateCheckoutCalculation();
    }

    private void ApplyLifecycleConstraints()
    {
        if (_initialCell == null) return;

        string status = _initialCell.VisualStatus ?? "Available";
        bool isAvailableOrMaint = status.Equals("Available", StringComparison.OrdinalIgnoreCase) ||
                                  status.Equals("Maintenance", StringComparison.OrdinalIgnoreCase);
        bool isPending = status.Equals("PendingPayment", StringComparison.OrdinalIgnoreCase);
        bool isConfirmed = status.Equals("Confirmed", StringComparison.OrdinalIgnoreCase);
        bool isInUse = status.Equals("InUse", StringComparison.OrdinalIgnoreCase) ||
                       status.Equals("CheckedIn", StringComparison.OrdinalIgnoreCase);

        _btnConfirmDepositTab.Visible = isPending;
        _btnConfirmDepositTab.Enabled = isPending;
        _btnConfirmCheckIn.Enabled = isConfirmed;
        _btnConfirmCheckout.Enabled = isInUse;
        _btnConfirmChangeCourt.Enabled = isPending || isConfirmed || isInUse;
        _btnConfirmCancel.Enabled = isPending || isConfirmed;

        if (isAvailableOrMaint)
        {
            _btnConfirmDepositTab.Visible = false;
            _btnConfirmDepositTab.Enabled = false;
            _btnConfirmCheckIn.Enabled = false;
            _btnConfirmCheckout.Enabled = false;
            _btnConfirmChangeCourt.Enabled = false;
            _btnConfirmCancel.Enabled = false;
        }
    }

    /// <summary>
    /// Kiểm tra quy tắc chống spam / đầu cơ giữ chỗ:
    /// - Tối đa 2 ca chưa thanh toán cọc (PendingPayment/Holding) trên cùng SĐT trong ngày.
    /// - Chặn đặt trùng khung giờ cho cùng SĐT.
    /// </summary>
    public static bool ValidateAntiSpamBookingRules(string customerPhone, int timeSlotId, List<BookingDto> existingBookings, out string errorMessage)
    {
        errorMessage = string.Empty;
        if (string.IsNullOrWhiteSpace(customerPhone) || existingBookings == null) return true;

        string normalizedPhone = customerPhone.Trim();
        var activeSamePhone = existingBookings
            .Where(b => string.Equals(b.CustomerPhone?.Trim(), normalizedPhone, StringComparison.OrdinalIgnoreCase)
                     && b.BookingStatus != BookingStatus.Cancelled
                     && b.BookingStatus != BookingStatus.Completed)
            .ToList();

        int pendingCount = activeSamePhone.Count(b => b.BookingStatus == BookingStatus.Holding);
        if (pendingCount >= 2)
        {
            errorMessage = $"SĐT {normalizedPhone} đang giữ chỗ {pendingCount} ca chưa thanh toán cọc. Tối đa chỉ được giữ 2 ca chờ cọc trong ngày để chống đầu cơ.";
            return false;
        }

        bool duplicateSlot = activeSamePhone.Any(b => b.Details.Any(d => d.TimeSlotId == timeSlotId));
        if (duplicateSlot)
        {
            errorMessage = $"SĐT {normalizedPhone} đã có đơn đặt trong khung giờ này. Không thể đặt trùng ca.";
            return false;
        }

        return true;
    }
}
