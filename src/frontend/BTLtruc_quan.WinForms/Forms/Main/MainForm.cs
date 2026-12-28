using System.Drawing.Drawing2D;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WinForms.Controls.Badges;
using BTLtruc_quan.WinForms.Controls.Buttons;
using BTLtruc_quan.WinForms.Controls.Cards;
using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Controls.Grids;
using BTLtruc_quan.WinForms.Controls.Inputs;
using BTLtruc_quan.WinForms.Services.Endpoints;
using BTLtruc_quan.WinForms.Services.Network;
using BTLtruc_quan.WinForms.Services.Realtime;
using FontAwesome.Sharp;

namespace BTLtruc_quan.WinForms.Forms;

public partial class MainForm : Form
{
    // =========================================================================
    // FIELDS & CONTROLS
    // =========================================================================

    // Layout Containers
    private Panel _pnlSidebar = null!;
    private Panel _pnlMainWrapper = null!;
    private Panel _pnlHeader = null!;
    private Panel _pnlContent = null!;

    // Sidebar Items
    private Panel _pnlBrand = null!;
    private Panel _pnlNavMenu = null!;
    private ModernButton _btnNavDashboard = null!;
    private ModernButton _btnNavSchedule = null!;
    private ModernButton _btnNavBookings = null!;
    private ModernButton _btnNavShop = null!;
    private ModernButton _btnNavSettings = null!;
    private ModernButton _btnFloatingAi = null!;
    private AiAssistantDialog? _aiDialog;
    private Label _lblSidebarFooter = null!;

    // Header Items
    private Label _lblHeaderTitle = null!;
    private Label _lblHeaderSubtitle = null!;
    private ModernButton _btnRefresh = null!;
    private Label _lblUserShift = null!;
    private StatusBadge _badgeShiftStatus = null!;
    private ComboBox? _cboGlobalBranchSelector;
    private readonly List<BranchDto> _globalBranches = new();
    private bool _isUpdatingBranchSelector;
    private Panel? _pnlHeaderTitleContainer;
    private FlowLayoutPanel? _pnlHeaderRightContainer;
    private bool _isSidebarCompact = false;

    // Content Pages
    private Panel _pnlDashboardView = null!;
    private Panel _pnlScheduleView = null!;
    private Panel _pnlBookingsView = null!;
    private Panel _pnlSettingsView = null!;

    // Schedule / Matrix Controls
    private CourtMatrixGrid _courtMatrixGrid = null!;
    private DateTimePicker _dtpDate = null!;
    private ComboBox _cboCourtTypeFilter = null!;
    private SearchTextBox _txtSearchCourt = null!;
    private Label _lblMatrixStatusInfo = null!;
    private CourtGridResponseDto _fullMatrixData = null!;

    // POS & Bookings Management Controls (BTL-21)
    private string _quickStatusFilter = "All";
    private ComboBox? _cboBookingsMode;
    private DateTimePicker _dtpBookingsDate = null!;
    private ComboBox _cboBookingStatusFilter = null!;
    private SearchTextBox _txtSearchBookings = null!;
    private DataGridView _dgvBookings = null!;
    private DataGridView? _dgvDirectInvoices;
    private EmptyStateControl _emptyBookingsState = null!;
    private Label _lblBookingsSummary = null!;
    private List<BookingDto> _allBookingsData = new();
    private List<InvoiceDto> _allDirectInvoices = new();
    private ModernButton? _btnQuickCheckIn;
    private ModernButton? _btnQuickEmergencySwap;
    private FlowLayoutPanel? _pnlSchedulePosActions;
    private FlowLayoutPanel? _pnlScheduleCustomerActions;
    private ModernButton? _btnBookingsOpenPos;
    private ModernButton? _btnBookingsConfirmDeposit;
    private ModernButton? _btnBookingsPrintReceipt;
    private ModernButton? _btnCustomerViewQr;
    private ModernButton? _btnCustomerBuyGear;

    // Network & Realtime Services
    private CourtRealtimeClient? _courtRealtimeClient;
    private bool _isBackendHttpOnline = false;

    // Current State
    private int _currentNavigationIndex = 0; // 0: Dashboard, 1: Schedule, 2: Bookings, 3: Settings
    public bool IsLogoutRequested { get; private set; }

    // =========================================================================
    // CONSTRUCTOR & INITIALIZATION
    // =========================================================================

    public MainForm()
    {
        InitializeComponent();
        DoubleBuffered = true;
        MinimumSize = new Size(DpiHelper.Scale(420, DpiHelper.GetScaleFactor(this)), DpiHelper.Scale(580, DpiHelper.GetScaleFactor(this)));

        // Chỉ kích hoạt DevMode nếu chưa có phiên đăng nhập hợp lệ
        if (!UserSession.IsLoggedIn)
        {
            UserSession.EnableDevMode();
        }
        SyncBranchNameFromId();
        UserSession.OnSessionExpired += HandleSessionExpired;

        BuildMainLayout();
        _fullMatrixData = GenerateMockData(DateTime.Today);
        ApplyCourtMatrixFilter();
        NavigateTo(0); // Mặc định mở Dashboard
        InitializeFloatingAiButton();
        ApplyRolePermissions();

        KeyPreview = true;
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.F1)
            {
                e.Handled = true;
                if (_currentNavigationIndex == 1 && _txtSearchCourt != null)
                    _txtSearchCourt.Focus();
                else if (_currentNavigationIndex == 2 && _txtSearchBookings != null)
                    _txtSearchBookings.Focus();
            }
        };
    }

    // =========================================================================
    // 1. DỰNG LAYOUT TỔNG THỂ (SIDEBAR - HEADER - CONTENT)
    // =========================================================================

    private void BuildMainLayout()
    {
        float factor = DpiHelper.GetScaleFactor(this);

        SuspendLayout();

        // ---------------------------------------------------------------------
        // 1. SIDEBAR (BÊN TRÁI - CHIẾM TRỌN 100% CHIỀU CAO TỪ ĐỈNH ĐẾN ĐÁY)
        // ---------------------------------------------------------------------
        int sidebarWidth = DpiHelper.Scale(240, factor);
        _pnlSidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = sidebarWidth,
            BackColor = UITheme.DarkNavy,
            Padding = new Padding(0)
        };
        BuildSidebar(factor);

        // ---------------------------------------------------------------------
        // 2. MAIN WRAPPER (CHỨA HEADER & CONTENT BÊN PHẢI SIDEBAR)
        // ---------------------------------------------------------------------
        _pnlMainWrapper = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.LightBackground
        };

        // 3. HEADER (NẰM Ở ĐỈNH CỦA MAIN WRAPPER)
        int headerHeight = DpiHelper.Scale(72, factor);
        _pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = headerHeight,
            BackColor = Color.White
        };
        _pnlHeader.Paint += (s, e) =>
        {
            using var borderPen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawLine(borderPen, 0, _pnlHeader.Height - 1, _pnlHeader.Width, _pnlHeader.Height - 1);
        };
        BuildHeader(factor);

        // 4. CONTENT (BÊN DƯỚI HEADER)
        _pnlContent = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.LightBackground
        };

        BuildDashboardPage(factor);
        BuildSchedulePage(factor);
        BuildBookingsPage(factor);
        BuildSettingsPage(factor);

        _pnlContent.Controls.Add(_pnlDashboardView);
        _pnlContent.Controls.Add(_pnlScheduleView);
        _pnlContent.Controls.Add(_pnlBookingsView);
        _pnlContent.Controls.Add(_pnlSettingsView);

        // Ráp Header và Content vào MainWrapper
        _pnlMainWrapper.Controls.Add(_pnlContent); // Fill
        _pnlMainWrapper.Controls.Add(_pnlHeader);  // Top
        _pnlHeader.SendToBack();
        _pnlContent.BringToFront();

        // Ráp Sidebar và MainWrapper lên Form chính
        Controls.Add(_pnlMainWrapper); // Fill
        Controls.Add(_pnlSidebar);     // Left (Full Height)
        _pnlSidebar.SendToBack();
        _pnlMainWrapper.BringToFront();

        ResumeLayout(false);
        PerformLayout();
    }

    // =========================================================================
    // 2. XÂY DỰNG SIDEBAR
    // =========================================================================

    private void BuildSidebar(float factor)
    {
        // 1. BRAND PANEL (TOP)
        int brandHeight = DpiHelper.Scale(80, factor);
        _pnlBrand = new Panel
        {
            Dock = DockStyle.Top,
            Height = brandHeight,
            BackColor = UITheme.DarkNavy,
            Padding = new Padding(DpiHelper.Scale(16, factor), DpiHelper.Scale(14, factor), DpiHelper.Scale(16, factor), DpiHelper.Scale(10, factor))
        };
        _pnlBrand.Paint += (s, e) =>
        {
            using var linePen = new Pen(UITheme.NavySurface, 1f);
            e.Graphics.DrawLine(linePen, DpiHelper.Scale(16, factor), _pnlBrand.Height - 1, _pnlBrand.Width - DpiHelper.Scale(16, factor), _pnlBrand.Height - 1);
        };

        var brandIcon = new IconPictureBox
        {
            IconChar = IconChar.Trophy,
            IconColor = UITheme.Primary,
            IconSize = DpiHelper.Scale(32, factor),
            Size = new Size(DpiHelper.Scale(36, factor), DpiHelper.Scale(36, factor)),
            Location = new Point(DpiHelper.Scale(16, factor), DpiHelper.Scale(20, factor)),
            BackColor = Color.Transparent
        };

        var lblBrandTitle = new Label
        {
            Text = "SPORTCHAIN VN",
            UseMnemonic = false,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", Math.Max(10f, 11.5f * factor), FontStyle.Bold),
            Location = new Point(DpiHelper.Scale(56, factor), DpiHelper.Scale(17, factor)),
            AutoSize = true
        };

        var lblBrandSubtitle = new Label
        {
            Text = "Hệ Thống Quản Lý Sân",
            UseMnemonic = false,
            ForeColor = UITheme.TextMuted,
            Font = new Font("Segoe UI", Math.Max(7.5f, 8.5f * factor), FontStyle.Regular),
            Location = new Point(DpiHelper.Scale(57, factor), DpiHelper.Scale(39, factor)),
            AutoSize = true
        };

        _pnlBrand.Controls.AddRange(new Control[] { brandIcon, lblBrandTitle, lblBrandSubtitle });

        // 2. MENU BUTTONS CONTAINER
        _pnlNavMenu = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.DarkNavy,
            Padding = new Padding(DpiHelper.Scale(12, factor), DpiHelper.Scale(14, factor), DpiHelper.Scale(12, factor), DpiHelper.Scale(14, factor)),
            AutoScroll = true
        };

        int btnHeight = DpiHelper.Scale(46, factor);

        _btnNavDashboard = CreateNavButton("  Tổng quan & Thống kê", IconChar.ChartPie, factor, btnHeight);
        _btnNavDashboard.Click += (s, e) => NavigateTo(0);

        _btnNavSchedule = CreateNavButton("  Sơ đồ sân trực quan", IconChar.CalendarDays, factor, btnHeight);
        _btnNavSchedule.Click += (s, e) => NavigateTo(1);

        _btnNavBookings = CreateNavButton("  Quản lý đặt sân", IconChar.Receipt, factor, btnHeight);
        _btnNavBookings.Click += (s, e) => NavigateTo(2);

        _btnNavShop = CreateNavButton("  Mua đồ & Dụng cụ", IconChar.BagShopping, factor, btnHeight);
        _btnNavShop.Click += (s, e) => OpenCounterSaleDialog();

        _btnNavSettings = CreateNavButton("  Cài đặt & Chi nhánh", IconChar.Gear, factor, btnHeight);
        _btnNavSettings.Click += (s, e) => NavigateTo(3);

        _pnlNavMenu.Controls.AddRange(new Control[] { _btnNavDashboard, _btnNavSchedule, _btnNavBookings, _btnNavShop, _btnNavSettings });
        LayoutSidebarButtons(factor);

        // 3. FOOTER INFO
        int footerHeight = DpiHelper.Scale(78, factor);
        var pnlSidebarFooter = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = footerHeight,
            BackColor = UITheme.DarkNavy,
            Padding = new Padding(DpiHelper.Scale(16, factor), DpiHelper.Scale(10, factor), DpiHelper.Scale(16, factor), DpiHelper.Scale(10, factor))
        };
        pnlSidebarFooter.Paint += (s, e) =>
        {
            using var linePen = new Pen(UITheme.NavySurface, 1f);
            e.Graphics.DrawLine(linePen, DpiHelper.Scale(16, factor), 0, pnlSidebarFooter.Width - DpiHelper.Scale(16, factor), 0);
        };

        _lblSidebarFooter = new Label
        {
            Text = $"Chi nhánh: {UserSession.BranchName}\nSportChain v1.0 • .NET 8 WinForms",
            UseMnemonic = false,
            ForeColor = UITheme.TextMuted,
            Font = new Font("Segoe UI", Math.Max(7f, 8f * factor), FontStyle.Regular),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        pnlSidebarFooter.Controls.Add(_lblSidebarFooter);

        _pnlSidebar.Controls.Add(_pnlNavMenu);
        _pnlSidebar.Controls.Add(pnlSidebarFooter);
        _pnlSidebar.Controls.Add(_pnlBrand);

        _pnlBrand.SendToBack();
        pnlSidebarFooter.SendToBack();
        _pnlNavMenu.BringToFront();
    }

    private void LayoutSidebarButtons(float factor)
    {
        if (_pnlNavMenu == null) return;
        int x = DpiHelper.Scale(12, factor);
        int y = DpiHelper.Scale(14, factor);
        int btnHeight = DpiHelper.Scale(46, factor);
        int btnSpacing = DpiHelper.Scale(6, factor);

        var ordered = new ModernButton?[] { _btnNavDashboard, _btnNavSchedule, _btnNavBookings, _btnNavShop, _btnNavSettings };
        foreach (var btn in ordered)
        {
            if (btn == null || !btn.Visible) continue;
            btn.Location = new Point(x, y);
            y += btnHeight + btnSpacing;
        }
    }

    private ModernButton CreateNavButton(string text, IconChar icon, float factor, int height)
    {
        return new ModernButton
        {
            Text = text,
            IconChar = icon,
            IconColor = UITheme.TextMuted,
            IconSize = DpiHelper.Scale(18, factor),
            TextAlign = ContentAlignment.MiddleLeft,
            ImageAlign = ContentAlignment.MiddleLeft,
            BackgroundColor = Color.Transparent,
            HoverColor = UITheme.NavySurface,
            ForeColor = UITheme.TextLight,
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.5f * factor), FontStyle.Bold),
            CornerRadius = 8,
            Size = new Size(DpiHelper.Scale(216, factor), height),
            Cursor = Cursors.Hand
        };
    }

    // =========================================================================
    // 3. XÂY DỰNG HEADER
    // =========================================================================

    private void BuildHeader(float factor)
    {
        int headerHeight = DpiHelper.Scale(72, factor);

        // Bên Phải: Nút làm mới + Thông tin ca trực (Dùng FlowLayoutPanel chống chồng chéo, tự co dãn)
        var rightContainer = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, (headerHeight - DpiHelper.Scale(36, factor)) / 2, DpiHelper.Scale(20, factor), 0)
        };

        int btnWidth = DpiHelper.Scale(110, factor);
        int btnHeight = DpiHelper.Scale(36, factor);

        _btnRefresh = new ModernButton
        {
            Text = " Làm mới",
            IconChar = IconChar.Rotate,
            IconColor = UITheme.PrimaryDark,
            IconSize = DpiHelper.Scale(15, factor),
            BackgroundColor = UITheme.PrimaryLight,
            HoverColor = ColorTranslator.FromHtml("#A7F3D0"),
            ForeColor = UITheme.PrimaryDark,
            CornerRadius = 8,
            Size = new Size(btnWidth, btnHeight),
            Margin = new Padding(0, 0, DpiHelper.Scale(18, factor), 0),
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.5f * factor), FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _btnRefresh.Click += async (s, e) =>
        {
            await CheckBackendHealthAsync();
            await Task.WhenAll(
                LoadMatrixDataAsync(),
                LoadBookingsDataAsync(),
                LoadDashboardOverviewAsync()
            );
            MessageBox.Show("Dữ liệu ca sân và thống kê vừa được đồng bộ thành công!", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };

        _lblUserShift = new Label
        {
            Text = "👤 Lễ tân Ca 1 (Huỳnh Tấn Phát)",
            UseMnemonic = false,
            ForeColor = UITheme.TextPrimary,
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.5f * factor), FontStyle.Bold),
            AutoSize = true,
            Margin = new Padding(0, DpiHelper.Scale(8, factor), DpiHelper.Scale(10, factor), 0)
        };

        int badgeHeight = DpiHelper.Scale(26, factor);
        _badgeShiftStatus = new StatusBadge
        {
            Size = new Size(DpiHelper.Scale(80, factor), badgeHeight),
            Margin = new Padding(0, DpiHelper.Scale(5, factor), 0, 0),
            ShowDot = true
        };
        _badgeShiftStatus.SetStatus("Available", "Online");

        _cboGlobalBranchSelector = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = DpiHelper.Scale(250, factor),
            DropDownWidth = DpiHelper.Scale(320, factor),
            Font = new Font("Segoe UI", Math.Max(8f, 8.5f * factor), FontStyle.Regular),
            Margin = new Padding(0, DpiHelper.Scale(5, factor), DpiHelper.Scale(8, factor), 0),
            Visible = false,
            DisplayMember = nameof(BranchComboItem.Display),
            ValueMember = nameof(BranchComboItem.Id)
        };
        _cboGlobalBranchSelector.Items.Add(new BranchComboItem(
            UserSession.BranchId > 0 ? UserSession.BranchId : 1,
            string.IsNullOrWhiteSpace(UserSession.BranchName) ? "Cụm Sân Thể Thao Cầu Giấy" : UserSession.BranchName));
        _cboGlobalBranchSelector.SelectedIndex = 0;
        _cboGlobalBranchSelector.SelectedIndexChanged += async (s, e) =>
        {
            if (_isUpdatingBranchSelector || _cboGlobalBranchSelector.SelectedItem is not BranchComboItem selected)
                return;

            UserSession.BranchId = selected.Id;
            UserSession.BranchName = selected.Name;
            UpdateDynamicBranchLabels();
            await LoadMatrixDataAsync();
            await LoadBookingsDataAsync();
            RefreshDashboardMetrics();
            await LoadAdminViewsAsync();
        };

        rightContainer.Controls.AddRange(new Control[] { _cboGlobalBranchSelector, _btnRefresh, _lblUserShift, _badgeShiftStatus });

        if (UserSession.IsDevMode)
        {
            var btnSwitchRoleDev = new ModernButton
            {
                Text = "Đổi Role (Dev)",
                IconChar = IconChar.UserShield,
                IconSize = 14,
                BackgroundColor = UITheme.LightBackground,
                HoverColor = UITheme.HoverBackground,
                BorderColor = UITheme.BorderColor,
                BorderSize = 1f,
                ForeColor = UITheme.TextPrimary,
                IconColor = UITheme.PrimaryDark,
                Size = new Size(DpiHelper.Scale(120, factor), DpiHelper.Scale(28, factor)),
                CornerRadius = 6,
                Font = new Font("Segoe UI Semibold", Math.Max(7.8f, 8.2f * factor), FontStyle.Bold),
                Margin = new Padding(DpiHelper.Scale(8, factor), DpiHelper.Scale(4, factor), 0, 0),
                UseMnemonic = false
            };
            btnSwitchRoleDev.Click += (s, e) =>
            {
                UserSession.Role = UserSession.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase)
                    ? "Receptionist"
                    : "Admin";
                ApplyRolePermissions();
            };
            rightContainer.Controls.Add(btnSwitchRoleDev);
        }

        var btnLogout = new ModernButton
        {
            Text = " Đăng xuất",
            IconChar = IconChar.RightFromBracket,
            IconSize = 14,
            BackgroundColor = UITheme.LightBackground,
            HoverColor = ColorTranslator.FromHtml("#FEE2E2"),
            BorderColor = UITheme.BorderColor,
            BorderSize = 1f,
            ForeColor = ColorTranslator.FromHtml("#B91C1C"),
            IconColor = ColorTranslator.FromHtml("#B91C1C"),
            Size = new Size(DpiHelper.Scale(105, factor), DpiHelper.Scale(28, factor)),
            CornerRadius = 6,
            Font = new Font("Segoe UI Semibold", Math.Max(7.8f, 8.2f * factor), FontStyle.Bold),
            Margin = new Padding(DpiHelper.Scale(8, factor), DpiHelper.Scale(4, factor), 0, 0),
            UseMnemonic = false,
            Cursor = Cursors.Hand
        };
        btnLogout.Click += (s, e) =>
        {
            IsLogoutRequested = true;
            Close();
        };
        rightContainer.Controls.Add(btnLogout);

        // Bên Trái: Tiêu đề trang & Breadcrumb (dùng Padding + AutoEllipsis để không đè lên rightContainer)
        var titleContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Padding = new Padding(DpiHelper.Scale(20, factor), DpiHelper.Scale(10, factor), DpiHelper.Scale(12, factor), DpiHelper.Scale(6, factor))
        };

        _lblHeaderSubtitle = new Label
        {
            Text = $"Trang chủ  ›  {UserSession.BranchName}  ›  Bảng điều khiển trung tâm",
            UseMnemonic = false,
            ForeColor = ColorTranslator.FromHtml("#475569"),
            Font = new Font("Segoe UI", Math.Max(8.5f, 9.2f * factor), FontStyle.Regular),
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(22, factor),
            AutoSize = false,
            AutoEllipsis = true
        };

        _lblHeaderTitle = new Label
        {
            Text = "📊 TỔNG QUAN & THỐNG KÊ CHI NHÁNH",
            UseMnemonic = false,
            ForeColor = UITheme.TextPrimary,
            Font = new Font("Segoe UI", Math.Max(11.5f, 13f * factor), FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(28, factor),
            AutoSize = false,
            AutoEllipsis = true
        };

        titleContainer.Controls.Add(_lblHeaderSubtitle);
        titleContainer.Controls.Add(_lblHeaderTitle);

        _pnlHeaderTitleContainer = titleContainer;
        _pnlHeaderRightContainer = rightContainer;

        _pnlHeader.Controls.Add(titleContainer); // Fill
        _pnlHeader.Controls.Add(rightContainer); // Right
        rightContainer.SendToBack();
        titleContainer.BringToFront();

        SizeChanged += (s, e) => UpdateResponsiveShellLayout();
    }

    private void UpdateResponsiveShellLayout()
    {
        if (IsDisposed || Disposing || _pnlSidebar == null || _pnlHeader == null) return;
        float factor = DpiHelper.GetScaleFactor(this);

        // 1. Sidebar Compact Icon Bar khi màn hình < 960px
        bool shouldCompact = ClientSize.Width < DpiHelper.Scale(960, factor);
        if (shouldCompact != _isSidebarCompact)
        {
            _isSidebarCompact = shouldCompact;
            _pnlSidebar.Width = DpiHelper.Scale(shouldCompact ? 64 : 240, factor);

            var navItems = new (ModernButton? Btn, string Text)[]
            {
                (_btnNavDashboard, "  Tổng quan & Thống kê"),
                (_btnNavSchedule, IsCustomerRole(UserSession.Role) ? "  Đặt sân trực tuyến" : "  Sơ đồ sân trực quan"),
                (_btnNavBookings, IsCustomerRole(UserSession.Role) ? "  Lịch sử đặt sân" : "  Quản lý đặt sân"),
                (_btnNavShop, "  Mua đồ & Dụng cụ"),
                (_btnNavSettings, "  Cài đặt & Chi nhánh")
            };
            foreach (var (btn, fullText) in navItems)
            {
                if (btn == null) continue;
                btn.Text = shouldCompact ? string.Empty : fullText;
                btn.Width = DpiHelper.Scale(shouldCompact ? 48 : 216, factor);
                btn.ImageAlign = shouldCompact ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft;
            }
        }

        // 2. Header 1 hàng (>= 1240px) hoặc 2 tầng (< 1240px)
        if (_pnlHeaderTitleContainer != null && _pnlHeaderRightContainer != null)
        {
            bool twoRows = ClientSize.Width < DpiHelper.Scale(1240, factor);
            if (twoRows)
            {
                _pnlHeader.Height = DpiHelper.Scale(108, factor);
                _pnlHeaderTitleContainer.Dock = DockStyle.Top;
                _pnlHeaderTitleContainer.Height = DpiHelper.Scale(60, factor);
                _pnlHeaderRightContainer.Dock = DockStyle.Bottom;
                _pnlHeaderRightContainer.Height = DpiHelper.Scale(44, factor);
                _pnlHeaderRightContainer.Padding = new Padding(DpiHelper.Scale(16, factor), DpiHelper.Scale(4, factor), DpiHelper.Scale(16, factor), 0);
            }
            else
            {
                int headerHeight = DpiHelper.Scale(72, factor);
                _pnlHeader.Height = headerHeight;
                _pnlHeaderRightContainer.Dock = DockStyle.Right;
                _pnlHeaderRightContainer.Padding = new Padding(0, (headerHeight - DpiHelper.Scale(36, factor)) / 2, DpiHelper.Scale(20, factor), 0);
                _pnlHeaderTitleContainer.Dock = DockStyle.Fill;
                _pnlHeaderTitleContainer.BringToFront();
            }
        }
    }

    // =========================================================================
    // 8. ĐIỀU HƯỚNG VÀ CHUYỂN TRANG
    // =========================================================================

    private void NavigateTo(int index)
    {
        _currentNavigationIndex = index;

        // Reset màu sắc tất cả các nút Sidebar
        ResetNavButton(_btnNavDashboard, IconChar.ChartPie);
        ResetNavButton(_btnNavSchedule, IconChar.CalendarDays);
        ResetNavButton(_btnNavBookings, IconChar.Receipt);
        ResetNavButton(_btnNavShop, IconChar.BagShopping);
        ResetNavButton(_btnNavSettings, IconChar.Gear);

        // Ẩn tất cả các view
        _pnlDashboardView.Visible = false;
        _pnlScheduleView.Visible = false;
        _pnlBookingsView.Visible = false;
        _pnlSettingsView.Visible = false;

        bool isCustomer = IsCustomerRole(UserSession.Role);

        switch (index)
        {
            case 0:
                if (isCustomer)
                {
                    NavigateTo(1);
                    return;
                }
                SetActiveNavButton(_btnNavDashboard);
                _pnlDashboardView.Visible = true;
                _pnlDashboardView.BringToFront();
                _lblHeaderTitle.Text = "📊 TỔNG QUAN & THỐNG KÊ CHI NHÁNH";
                _lblHeaderSubtitle.Text = $"Trang chủ  ›  {UserSession.BranchName}  ›  Bảng điều khiển trung tâm";
                break;

            case 1:
                SetActiveNavButton(_btnNavSchedule);
                _pnlScheduleView.Visible = true;
                _pnlScheduleView.BringToFront();
                _lblHeaderTitle.Text = isCustomer ? "🏟️ ĐẶT SÂN THỂ THAO TRỰC TUYẾN" : "🏟️ SƠ ĐỒ MA TRẬN SÂN THỂ THAO TRỰC QUAN";
                _lblHeaderSubtitle.Text = isCustomer
                    ? $"Đặt sân  ›  {UserSession.BranchName}  ›  Chọn ô trống (màu xanh) để đặt lịch"
                    : $"Sơ đồ sân trực quan  ›  {UserSession.BranchName}  ›  Lưới phân bổ ca trực quan";
                break;

            case 2:
                SetActiveNavButton(_btnNavBookings);
                _pnlBookingsView.Visible = true;
                _pnlBookingsView.BringToFront();
                _lblHeaderTitle.Text = isCustomer ? "📜 LỊCH SỬ ĐẶT SÂN CỦA BẠN" : "📑 QUẢN LÝ ĐẶT SÂN & HÓA ĐƠN CA TRỰC";
                _lblHeaderSubtitle.Text = isCustomer
                    ? $"Lịch sử  ›  {UserSession.BranchName}  ›  Theo dõi đơn đặt, vé QR & thanh toán"
                    : $"Quản lý đặt sân  ›  {UserSession.BranchName}  ›  Hóa đơn & Đặt cọc";
                _ = LoadBookingsDataAsync();
                break;

            case 3:
                SetActiveNavButton(_btnNavSettings);
                _pnlSettingsView.Visible = true;
                _pnlSettingsView.BringToFront();
                _lblHeaderTitle.Text = "⚙️ QUẢN TRỊ CHI NHÁNH & AUDIT LOG";
                _lblHeaderSubtitle.Text = $"Quản trị  ›  {UserSession.BranchName}  ›  Sân, Bảng giá & Nhật ký hệ thống";
                _ = LoadAdminViewsAsync();
                break;
        }
    }

    private void SetActiveNavButton(ModernButton btn)
    {
        btn.BackgroundColor = UITheme.Primary;
        btn.HoverColor = UITheme.PrimaryDark;
        btn.ForeColor = Color.White;
        btn.IconColor = Color.White;

        if (_cboGlobalBranchSelector != null)
        {
            // Trang Tổng quan & Thống kê đã có bộ lọc "Phạm vi thống kê" riêng; khách hàng chỉ cần chọn chi nhánh ở trang Đặt sân trực tuyến
            _cboGlobalBranchSelector.Visible =
                (IsSuperAdminRole(UserSession.Role) && btn != _btnNavDashboard) ||
                (IsCustomerRole(UserSession.Role) && btn == _btnNavSchedule);
        }
    }

    private void ResetNavButton(ModernButton btn, IconChar icon)
    {
        btn.BackgroundColor = Color.Transparent;
        btn.HoverColor = UITheme.NavySurface;
        btn.ForeColor = UITheme.TextLight;
        btn.IconColor = UITheme.TextMuted;
    }

    public static bool IsSuperAdminRole(string? role)
    {
        return !string.IsNullOrWhiteSpace(role) && role.Equals("Admin", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAdminRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;
        return role.Equals("Admin", StringComparison.OrdinalIgnoreCase) ||
               role.Equals("BRANCH_MANAGER", StringComparison.OrdinalIgnoreCase) ||
               role.Equals("BranchManager", StringComparison.OrdinalIgnoreCase) ||
               role.Equals("Manager", StringComparison.OrdinalIgnoreCase);
    }

    private void SyncBranchNameFromId()
    {
        if (UserSession.BranchId <= 0)
        {
            UserSession.BranchId = 1;
        }

        var matched = _globalBranches.FirstOrDefault(b => b.Id == UserSession.BranchId);
        if (matched != null)
        {
            UserSession.BranchName = matched.Name;
        }
        else if (string.IsNullOrWhiteSpace(UserSession.BranchName))
        {
            UserSession.BranchName = UserSession.BranchId == 2
                ? "SportChain - Chi nhánh Quận 7"
                : "Cụm Sân Thể Thao Cầu Giấy";
        }
    }

    private async Task LoadGlobalBranchesAsync()
    {
        if (_cboGlobalBranchSelector == null || (!IsSuperAdminRole(UserSession.Role) && !IsCustomerRole(UserSession.Role)))
            return;

        try
        {
            var branches = await CourtScheduleApiService.GetBranchesAsync();
            if (IsDisposed || Disposing || branches == null || branches.Count == 0)
                return;

            _globalBranches.Clear();
            _globalBranches.AddRange(branches.OrderBy(b => b.Id));

            _isUpdatingBranchSelector = true;
            try
            {
                _cboGlobalBranchSelector.Items.Clear();
                int selectedIndex = 0;
                for (int i = 0; i < _globalBranches.Count; i++)
                {
                    var b = _globalBranches[i];
                    _cboGlobalBranchSelector.Items.Add(new BranchComboItem(b.Id, b.Name));
                    if (b.Id == UserSession.BranchId)
                    {
                        selectedIndex = i;
                    }
                }

                if (_cboGlobalBranchSelector.Items.Count > 0)
                {
                    _cboGlobalBranchSelector.SelectedIndex = selectedIndex;
                    if (_cboGlobalBranchSelector.SelectedItem is BranchComboItem current)
                    {
                        UserSession.BranchId = current.Id;
                        UserSession.BranchName = current.Name;
                        if (_lblSidebarFooter != null)
                        {
                            _lblSidebarFooter.Text = $"Chi nhánh: {UserSession.BranchName}\nSportChain v1.0 • .NET 8 WinForms";
                        }
                    }
                }
            }
            finally
            {
                _isUpdatingBranchSelector = false;
            }
            UpdateBranchSelectorWidths();
        }
        catch
        {
            // Giữ danh sách fallback hiện tại nếu chưa kết nối được API
        }
    }

    private void UpdateBranchSelectorWidths()
    {
        if (_cboGlobalBranchSelector == null || _cboGlobalBranchSelector.Items.Count == 0)
            return;

        float factor = DpiHelper.GetScaleFactor(this);
        int maxTextWidth = 0;
        foreach (var item in _cboGlobalBranchSelector.Items)
        {
            string text = item is BranchComboItem b ? b.Display : item?.ToString() ?? string.Empty;
            int measured = TextRenderer.MeasureText(text, _cboGlobalBranchSelector.Font).Width;
            if (measured > maxTextWidth) maxTextWidth = measured;
        }

        int fullDropWidth = maxTextWidth + DpiHelper.Scale(28, factor);
        int boxWidth = Math.Max(DpiHelper.Scale(240, factor), Math.Min(maxTextWidth + DpiHelper.Scale(36, factor), DpiHelper.Scale(300, factor)));
        _cboGlobalBranchSelector.Width = boxWidth;
        _cboGlobalBranchSelector.DropDownWidth = Math.Max(boxWidth, fullDropWidth);
    }

    private sealed record BranchComboItem(int Id, string Name)
    {
        public string Display => $"[CN{Id}] {Name}";
    }

    private void UpdateDynamicBranchLabels()
    {
        if (_lblSidebarFooter != null)
        {
            _lblSidebarFooter.Text = $"Chi nhánh: {UserSession.BranchName}\nSportChain v1.0 • .NET 8 WinForms";
        }
        NavigateTo(_currentNavigationIndex);
    }

    public static bool IsCustomerRole(string? role)
    {
        return !string.IsNullOrWhiteSpace(role) &&
               role.Equals("Customer", StringComparison.OrdinalIgnoreCase);
    }

    public static bool CanUsePosOperations(string? role)
    {
        return !IsCustomerRole(role);
    }

    private void ApplyRolePermissions()
    {
        bool isReceptionist = UserSession.Role.Equals("Receptionist", StringComparison.OrdinalIgnoreCase) ||
                              UserSession.Role.Equals("Staff", StringComparison.OrdinalIgnoreCase);
        bool isCustomer = IsCustomerRole(UserSession.Role);
        bool canUsePos = CanUsePosOperations(UserSession.Role);
        bool isSuperAdmin = IsSuperAdminRole(UserSession.Role);
        bool canAccessAdmin = IsAdminRole(UserSession.Role);

        if (_btnNavDashboard != null)
        {
            _btnNavDashboard.Visible = !isCustomer;
        }
        if (_dtpDate != null)
        {
            if (isCustomer)
            {
                if (_dtpDate.Value.Date < DateTime.Today)
                {
                    _dtpDate.Value = DateTime.Today;
                }
                _dtpDate.MinDate = DateTime.Today;
            }
            else
            {
                _dtpDate.MinDate = DateTimePicker.MinimumDateTime;
            }
        }
        if (_btnNavSchedule != null && !_isSidebarCompact)
        {
            _btnNavSchedule.Text = isCustomer ? "  Đặt sân trực tuyến" : "  Sơ đồ sân trực quan";
        }
        if (_btnNavBookings != null && !_isSidebarCompact)
        {
            _btnNavBookings.Text = isCustomer ? "  Lịch sử đặt sân" : "  Quản lý đặt sân";
        }
        if (_btnNavShop != null)
        {
            _btnNavShop.Visible = canUsePos;
        }
        if (_btnNavSettings != null)
        {
            _btnNavSettings.Visible = canAccessAdmin;
        }
        LayoutSidebarButtons(DpiHelper.GetScaleFactor(this));

        if (_cboGlobalBranchSelector != null)
        {
            _cboGlobalBranchSelector.Visible =
                (isSuperAdmin && _currentNavigationIndex != 0) ||
                (isCustomer && _currentNavigationIndex == 1);
        }

        if (_btnQuickCheckIn != null) _btnQuickCheckIn.Visible = canUsePos;
        if (_btnQuickEmergencySwap != null) _btnQuickEmergencySwap.Visible = canUsePos;
        if (_pnlSchedulePosActions != null) _pnlSchedulePosActions.Visible = canUsePos;
        if (_pnlScheduleCustomerActions != null) _pnlScheduleCustomerActions.Visible = false;
        if (_btnBookingsOpenPos != null) _btnBookingsOpenPos.Visible = canUsePos;
        if (_btnBookingsConfirmDeposit != null) _btnBookingsConfirmDeposit.Visible = canUsePos;
        if (_btnBookingsPrintReceipt != null) _btnBookingsPrintReceipt.Visible = canUsePos;
        if (_cboBookingsMode != null)
        {
            _cboBookingsMode.Visible = canUsePos;
            if (isCustomer && _cboBookingsMode.SelectedIndex != 0)
            {
                _cboBookingsMode.SelectedIndex = 0;
            }
        }
        if (_btnCustomerViewQr != null) _btnCustomerViewQr.Visible = isCustomer;
        if (_btnCustomerBuyGear != null) _btnCustomerBuyGear.Visible = false;

        if (isCustomer && _currentNavigationIndex == 0)
        {
            NavigateTo(1);
        }
        else if (!canAccessAdmin && _currentNavigationIndex == 3)
        {
            NavigateTo(isCustomer ? 1 : 0);
        }

        if (_lblUserShift != null)
        {
            _lblUserShift.AutoEllipsis = true;
            _lblUserShift.MaximumSize = new Size(DpiHelper.Scale(260, DpiHelper.GetScaleFactor(this)), 0);
            string fullName = string.IsNullOrWhiteSpace(UserSession.FullName) ? "Nhân viên" : UserSession.FullName.Trim();

            if (isReceptionist)
            {
                _lblUserShift.Text = fullName.Contains("Lễ tân", StringComparison.OrdinalIgnoreCase)
                    ? $"👤 {fullName}"
                    : $"👤 Lễ tân • {fullName}";
            }
            else if (isCustomer)
            {
                _lblUserShift.Text = $"🙋 {fullName}";
            }
            else if (isSuperAdmin)
            {
                _lblUserShift.Text = fullName.Contains("Quản trị", StringComparison.OrdinalIgnoreCase)
                    ? $"👑 {fullName}"
                    : $"👑 Admin • {fullName}";
            }
            else
            {
                _lblUserShift.Text = fullName.Contains("Quản lý", StringComparison.OrdinalIgnoreCase)
                    ? $"👑 {fullName}"
                    : $"👑 Quản lý • {fullName}";
            }
        }

        ApplyDashboardRoleLayout();
        ApplyAdminRoleVisibility();
    }

    private void InitializeFloatingAiButton()
    {
        float factor = DpiHelper.GetScaleFactor(this);
        int btnWidth = DpiHelper.Scale(148, factor);
        int btnHeight = DpiHelper.Scale(42, factor);
        int margin = DpiHelper.Scale(20, factor);

        _btnFloatingAi = new ModernButton
        {
            Text = "  Trợ lý AI",
            IconChar = IconChar.Robot,
            IconColor = Color.White,
            IconSize = DpiHelper.Scale(16, factor),
            BackColor = Color.FromArgb(16, 185, 129),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Size = new Size(btnWidth, btnHeight),
            Location = new Point(ClientSize.Width - btnWidth - margin, ClientSize.Height - btnHeight - margin),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            Cursor = Cursors.Hand
        };

        _btnFloatingAi.Click += (s, e) =>
        {
            if (_aiDialog != null && !_aiDialog.IsDisposed && _aiDialog.Visible)
            {
                _aiDialog.Hide();
                return;
            }

            if (_aiDialog == null || _aiDialog.IsDisposed)
            {
                _aiDialog = new AiAssistantDialog
                {
                    StartPosition = FormStartPosition.Manual
                };
                _aiDialog.FormClosed += (_, _) => _aiDialog = null;
            }

            var screenPos = PointToScreen(new Point(
                Math.Max(0, ClientSize.Width - _aiDialog.Width - margin),
                Math.Max(0, ClientSize.Height - _aiDialog.Height - btnHeight - margin - DpiHelper.Scale(8, factor))));
            _aiDialog.Location = screenPos;
            _aiDialog.Show(this);
            _aiDialog.Activate();
        };

        Controls.Add(_btnFloatingAi);
        _btnFloatingAi.BringToFront();
    }
}
