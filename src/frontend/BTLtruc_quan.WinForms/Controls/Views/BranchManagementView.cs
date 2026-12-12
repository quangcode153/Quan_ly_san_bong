using System.Drawing;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WinForms.Controls.Buttons;
using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Services.Endpoints;
using BTLtruc_quan.WinForms.Services.Network;
using FontAwesome.Sharp;

namespace BTLtruc_quan.WinForms.Controls.Views;

/// <summary>
/// View Quản trị Chi nhánh: Quản lý Sân, Bảng giá ca sân và Kho dịch vụ (BTL-18 UI)
/// </summary>
public class BranchManagementView : UserControl
{
    private TabControl _tabs = null!;
    private DataGridView _dgvCourts = null!;
    private DataGridView _dgvPrices = null!;
    private DataGridView _dgvServices = null!;
    private DataGridView _dgvCounterProducts = null!;
    private DataGridView _dgvAccounts = null!;
    private DataGridView _dgvBranches = null!;
    private DataGridView _dgvProductAnalytics = null!;
    private Label _lblCashFlowBanner = null!;
    private ComboBox _cboAnalyticsBranch = null!;
    private ComboBox _cboAnalyticsDays = null!;
    private bool _isPopulatingAnalyticsBranches;
    private List<CounterProductAnalyticsDto> _analyticsBreakdownCache = new();
    private bool? _revenueSortDescending;
    private List<BranchDto> _branchesCache = new();
    private Label _lblStatus = null!;
    private TextBox _txtSearch = null!;
    private TabPage _tabBranches = null!;
    private TabPage _tabAnalytics = null!;
    private Action? _updateTabButtons;

    public BranchManagementView()
    {
        DoubleBuffered = true;
        Dock = DockStyle.Fill;
        BackColor = UITheme.LightBackground;
        BuildLayout();
    }

    private void BuildLayout()
    {
        float factor = DpiHelper.GetScaleFactor(this);
        int pad = DpiHelper.Scale(16, factor);

        var topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(68, factor),
            BackColor = Color.White,
            Padding = new Padding(pad, DpiHelper.Scale(10, factor), pad, DpiHelper.Scale(10, factor))
        };

        var lblTitle = new Label
        {
            Text = "Quản trị Chi nhánh, Sân & Bảng giá",
            UseMnemonic = false,
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = UITheme.DarkNavy,
            AutoSize = true,
            Location = new Point(pad, DpiHelper.Scale(12, factor))
        };

        var btnAddCourt = new ModernButton
        {
            Text = " Thêm sân mới",
            IconChar = IconChar.Plus,
            IconColor = Color.White,
            BackgroundColor = ColorTranslator.FromHtml("#2563EB"),
            HoverColor = ColorTranslator.FromHtml("#1D4ED8"),
            Size = new Size(DpiHelper.Scale(135, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            CornerRadius = 6,
            Cursor = Cursors.Hand,
            Visible = Forms.MainForm.IsAdminRole(UserSession.Role)
        };
        btnAddCourt.Click += async (_, _) => await PromptCreateCourtAsync();

        var btnUpdatePrice = new ModernButton
        {
            Text = " Cập nhật giá",
            IconChar = IconChar.Tag,
            IconColor = Color.White,
            BackgroundColor = UITheme.DarkNavy,
            HoverColor = UITheme.NavySurface,
            Size = new Size(DpiHelper.Scale(135, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            CornerRadius = 6,
            Cursor = Cursors.Hand,
            Visible = Forms.MainForm.IsAdminRole(UserSession.Role)
        };
        btnUpdatePrice.Click += async (_, _) => await PromptUpdatePriceAsync();

        var btnUpdateStock = new ModernButton
        {
            Text = " Cập nhật tồn kho",
            IconChar = IconChar.BoxesStacked,
            IconColor = Color.White,
            BackgroundColor = ColorTranslator.FromHtml("#0D9488"),
            HoverColor = ColorTranslator.FromHtml("#0F766E"),
            Size = new Size(DpiHelper.Scale(155, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            CornerRadius = 6,
            Cursor = Cursors.Hand,
            Visible = Forms.MainForm.IsAdminRole(UserSession.Role)
        };
        btnUpdateStock.Click += async (_, _) => await PromptUpdateStockAsync();

        var btnToggleMaintenance = new ModernButton
        {
            Text = " Bật / Tắt Bảo Trì Sân",
            IconChar = IconChar.Wrench,
            IconColor = Color.White,
            BackgroundColor = UITheme.StatusPendingPayment,
            HoverColor = ColorTranslator.FromHtml("#D97706"),
            Size = new Size(DpiHelper.Scale(175, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(8, factor), 0),
            CornerRadius = 6,
            Cursor = Cursors.Hand,
            Visible = Forms.MainForm.IsAdminRole(UserSession.Role)
        };
        btnToggleMaintenance.Click += async (_, _) =>
        {
            if (_dgvCourts.SelectedRows.Count == 0)
            {
                MessageBox.Show("Vui lòng chọn một sân trong bảng Danh sách Sân.", "Chưa chọn sân", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var row = _dgvCourts.SelectedRows[0];
            if (!int.TryParse(row.Cells[0].Value?.ToString(), out int courtId)) return;
            string courtName = row.Cells[1].Value?.ToString() ?? "Sân";
            string currentStatus = row.Cells[3].Value?.ToString() ?? "Active";
            bool nextMaint = !currentStatus.Equals("Maintenance", StringComparison.OrdinalIgnoreCase);

            try
            {
                await BranchAdminApiService.SetMaintenanceAsync(courtId, nextMaint, UserSession.FullName);
                await LoadDataAsync();
                _lblStatus.Text = $"Đã chuyển '{courtName}' sang {(nextMaint ? "Bảo trì" : "Hoạt động")}.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể cập nhật trạng thái sân: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };

        var btnDeleteCourt = new ModernButton
        {
            Text = " Xóa Sân",
            IconChar = IconChar.TrashCan,
            IconColor = Color.White,
            BackgroundColor = Color.FromArgb(220, 38, 38),
            HoverColor = Color.FromArgb(185, 28, 28),
            Size = new Size(DpiHelper.Scale(115, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnDeleteCourt.Click += async (_, _) => await DeleteSelectedCourtAsync();

        var btnReload = new ModernButton
        {
            Text = " Tải lại dữ liệu",
            IconChar = IconChar.Rotate,
            IconColor = Color.White,
            BackgroundColor = UITheme.Primary,
            HoverColor = UITheme.PrimaryDark,
            Size = new Size(DpiHelper.Scale(145, factor), DpiHelper.Scale(34, factor)),
            CornerRadius = 6,
            Cursor = Cursors.Hand
        };
        btnReload.Click += async (_, _) => await LoadDataAsync();

        var btnCreateProduct = new ModernButton
        {
            Text = " + Tạo SP Quầy (Kho=0)",
            IconChar = IconChar.Plus,
            IconColor = Color.White,
            BackgroundColor = ColorTranslator.FromHtml("#2563EB"),
            HoverColor = ColorTranslator.FromHtml("#1D4ED8"),
            Size = new Size(DpiHelper.Scale(180, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            CornerRadius = 6,
            Cursor = Cursors.Hand
        };
        btnCreateProduct.Click += async (_, _) => await PromptCreateCounterProductAsync();

        var btnToggleProductActive = new ModernButton
        {
            Text = " Khóa / Mở SP",
            IconChar = IconChar.Lock,
            IconColor = Color.White,
            BackgroundColor = Color.FromArgb(245, 158, 11),
            HoverColor = Color.FromArgb(217, 119, 6),
            Size = new Size(DpiHelper.Scale(140, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnToggleProductActive.Click += async (_, _) => await ToggleSelectedCounterProductActiveAsync();

        var btnDeleteProduct = new ModernButton
        {
            Text = " Xóa SP",
            IconChar = IconChar.TrashCan,
            IconColor = Color.White,
            BackgroundColor = Color.FromArgb(220, 38, 38),
            HoverColor = Color.FromArgb(185, 28, 28),
            Size = new Size(DpiHelper.Scale(105, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnDeleteProduct.Click += async (_, _) => await DeleteSelectedCounterProductAsync();

        var btnImportProductStock = new ModernButton
        {
            Text = " Nhập kho (+SL)",
            IconChar = IconChar.BoxesStacked,
            IconColor = Color.White,
            BackgroundColor = ColorTranslator.FromHtml("#0D9488"),
            HoverColor = ColorTranslator.FromHtml("#0F766E"),
            Size = new Size(DpiHelper.Scale(145, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            CornerRadius = 6,
            Cursor = Cursors.Hand
        };
        btnImportProductStock.Click += async (_, _) => await PromptImportCounterStockAsync();

        var btnCreateAccount = new ModernButton
        {
            Text = " + Tạo Tài Khoản",
            IconChar = IconChar.UserPlus,
            IconColor = Color.White,
            BackgroundColor = ColorTranslator.FromHtml("#2563EB"),
            HoverColor = ColorTranslator.FromHtml("#1D4ED8"),
            Size = new Size(DpiHelper.Scale(155, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            CornerRadius = 6,
            Cursor = Cursors.Hand
        };
        btnCreateAccount.Click += async (_, _) => await PromptCreateAccountAsync();

        var btnToggleAccount = new ModernButton
        {
            Text = " Khóa / Mở TK",
            IconChar = IconChar.UserLock,
            IconColor = Color.White,
            BackgroundColor = UITheme.StatusPendingPayment,
            HoverColor = ColorTranslator.FromHtml("#D97706"),
            Size = new Size(DpiHelper.Scale(140, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            CornerRadius = 6,
            Cursor = Cursors.Hand
        };
        btnToggleAccount.Click += async (_, _) => await ToggleSelectedAccountAsync();

        var btnDeleteAccount = new ModernButton
        {
            Text = " Xóa TK",
            IconChar = IconChar.TrashCan,
            IconColor = Color.White,
            BackgroundColor = Color.FromArgb(220, 38, 38),
            HoverColor = Color.FromArgb(185, 28, 28),
            Size = new Size(DpiHelper.Scale(105, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnDeleteAccount.Click += async (_, _) => await DeleteSelectedAccountAsync();

        var btnStockHistory = new ModernButton
        {
            Text = " Lịch sử nhập kho",
            IconChar = IconChar.ClockRotateLeft,
            IconColor = Color.White,
            BackgroundColor = UITheme.NavySurface,
            HoverColor = UITheme.DarkNavy,
            Size = new Size(DpiHelper.Scale(155, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnStockHistory.Click += async (_, _) => await ShowStockHistoryDialogAsync();

        var btnCreateBranch = new ModernButton
        {
            Text = " + Tạo Khu Vực Mới",
            IconChar = IconChar.Building,
            IconColor = Color.White,
            BackgroundColor = ColorTranslator.FromHtml("#2563EB"),
            HoverColor = ColorTranslator.FromHtml("#1D4ED8"),
            Size = new Size(DpiHelper.Scale(165, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            CornerRadius = 6,
            Cursor = Cursors.Hand
        };
        btnCreateBranch.Click += async (_, _) => await PromptCreateBranchAsync();

        var btnToggleBranchStatus = new ModernButton
        {
            Text = " Khóa / Mở CN",
            IconChar = IconChar.Lock,
            IconColor = Color.White,
            BackgroundColor = Color.FromArgb(245, 158, 11),
            HoverColor = Color.FromArgb(217, 119, 6),
            Size = new Size(DpiHelper.Scale(145, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnToggleBranchStatus.Click += async (_, _) => await ToggleSelectedBranchStatusAsync();

        var btnDeleteBranch = new ModernButton
        {
            Text = " Xóa Khu vực",
            IconChar = IconChar.TrashCan,
            IconColor = Color.White,
            BackgroundColor = Color.FromArgb(220, 38, 38),
            HoverColor = Color.FromArgb(185, 28, 28),
            Size = new Size(DpiHelper.Scale(135, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), 0),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnDeleteBranch.Click += async (_, _) => await DeleteSelectedBranchAsync();

        _lblStatus = new Label
        {
            Text = "Sẵn sàng",
            ForeColor = UITheme.TextSecondary,
            Font = new Font("Segoe UI", 8.5f),
            AutoSize = false,
            AutoEllipsis = true,
            Height = DpiHelper.Scale(20, factor),
            Width = DpiHelper.Scale(340, factor),
            Location = new Point(pad, DpiHelper.Scale(36, factor))
        };

        var actionsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, DpiHelper.Scale(4, factor), 0, 0)
        };
        actionsFlow.Controls.AddRange(new Control[]
        {
            btnToggleMaintenance, btnAddCourt, btnDeleteCourt, btnUpdatePrice,
            btnCreateProduct, btnImportProductStock, btnToggleProductActive, btnDeleteProduct, btnStockHistory,
            btnCreateAccount, btnToggleAccount, btnDeleteAccount,
            btnCreateBranch, btnToggleBranchStatus, btnDeleteBranch, btnReload
        });

        topBar.Controls.AddRange(new Control[]
        {
            lblTitle, _lblStatus, actionsFlow
        });

        var searchBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(42, factor),
            BackColor = ColorTranslator.FromHtml("#F8FAFC"),
            Padding = new Padding(pad, DpiHelper.Scale(6, factor), pad, DpiHelper.Scale(6, factor))
        };
        var lblSearch = new Label
        {
            Text = "🔍 Tìm kiếm:",
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
            ForeColor = UITheme.DarkNavy,
            Location = new Point(pad, DpiHelper.Scale(10, factor))
        };
        _txtSearch = new TextBox
        {
            PlaceholderText = "Nhập tên, mã, SĐT, email, phân loại hoặc trạng thái để lọc nhanh...",
            Font = new Font("Segoe UI", 9.5f),
            Location = new Point(pad + DpiHelper.Scale(95, factor), DpiHelper.Scale(7, factor)),
            Width = DpiHelper.Scale(420, factor),
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };
        var btnClearSearch = new Button
        {
            Text = "✕ Xóa lọc",
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = UITheme.TextMuted,
            Font = new Font("Segoe UI", 8.5f),
            Location = new Point(pad + DpiHelper.Scale(523, factor), DpiHelper.Scale(6, factor)),
            Size = new Size(DpiHelper.Scale(82, factor), DpiHelper.Scale(27, factor)),
            Cursor = Cursors.Hand
        };
        btnClearSearch.FlatAppearance.BorderColor = ColorTranslator.FromHtml("#CBD5E1");
        btnClearSearch.Click += (_, _) => _txtSearch.Clear();
        _txtSearch.TextChanged += (_, _) => ApplyTabSearchFilter();
        searchBar.Controls.AddRange(new Control[] { lblSearch, _txtSearch, btnClearSearch });

        _tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5f)
        };

        void UpdateTabActionButtons()
        {
            bool isAdminOrManager = Forms.MainForm.IsAdminRole(UserSession.Role);
            bool isSuperAdmin = Forms.MainForm.IsSuperAdminRole(UserSession.Role);
            bool isBranchManager = isAdminOrManager && !isSuperAdmin;
            string tabKey = _tabs.SelectedTab?.Tag?.ToString() ?? string.Empty;

            btnToggleMaintenance.Visible = isAdminOrManager && tabKey == "courts";
            btnAddCourt.Visible = isSuperAdmin && tabKey == "courts";
            btnDeleteCourt.Visible = isAdminOrManager && tabKey == "courts";
            btnUpdatePrice.Visible = isAdminOrManager && tabKey == "prices";
            // Admin tạo SP (tồn=0), Quản lý chi nhánh nhập kho (+SL)
            btnCreateProduct.Visible = isSuperAdmin && tabKey == "products";
            btnImportProductStock.Visible = isBranchManager && (tabKey == "products" || tabKey == "analytics");
            btnToggleProductActive.Visible = isAdminOrManager && tabKey == "products";
            btnDeleteProduct.Visible = isSuperAdmin && tabKey == "products";
            btnStockHistory.Visible = isAdminOrManager && (tabKey == "products" || tabKey == "analytics");
            btnCreateAccount.Visible = isAdminOrManager && tabKey == "accounts";
            btnToggleAccount.Visible = isAdminOrManager && tabKey == "accounts";
            btnDeleteAccount.Visible = isAdminOrManager && tabKey == "accounts";
            btnCreateBranch.Visible = isSuperAdmin && tabKey == "branches";
            btnToggleBranchStatus.Visible = isSuperAdmin && tabKey == "branches";
            btnDeleteBranch.Visible = isSuperAdmin && tabKey == "branches";
            btnReload.Visible = true;
        }
        _updateTabButtons = UpdateTabActionButtons;
        _tabs.SelectedIndexChanged += (_, _) =>
        {
            UpdateTabActionButtons();
            ApplyTabSearchFilter();
        };
        UpdateTabActionButtons();

        _dgvCourts = CreateGrid();
        _dgvCourts.Columns.Add("Id", "Mã");
        _dgvCourts.Columns.Add("Name", "Tên sân");
        _dgvCourts.Columns.Add("Type", "Loại sân");
        _dgvCourts.Columns.Add("Status", "Trạng thái");
        _dgvCourts.Columns.Add("Price", "Giá mặc định");

        var tabCourts = new TabPage("Danh sách Sân");
        tabCourts.Controls.Add(_dgvCourts);

        _dgvPrices = CreateGrid();
        _dgvPrices.Columns.Add("Id", "Mã");
        _dgvPrices.Columns.Add("DayType", "Loại ngày");
        _dgvPrices.Columns.Add("TimeSlot", "Khung giờ");
        _dgvPrices.Columns.Add("CourtType", "Loại sân");
        _dgvPrices.Columns.Add("Price", "Đơn giá (VNĐ)");

        var tabPrices = new TabPage("Bảng giá Ca sân");
        tabPrices.Controls.Add(_dgvPrices);

        _dgvServices = CreateGrid();
        _dgvServices.Columns.Add("Id", "Mã");
        _dgvServices.Columns.Add("Name", "Tên dịch vụ");
        _dgvServices.Columns.Add("Unit", "Đơn vị");
        _dgvServices.Columns.Add("Price", "Đơn giá");
        _dgvServices.Columns.Add("Stock", "Tồn kho");

        var tabServices = new TabPage("Kho Dịch vụ & Đồ uống");
        tabServices.Controls.Add(_dgvServices);

        _dgvCounterProducts = CreateGrid();
        _dgvCounterProducts.Columns.Add("Id", "ID");
        _dgvCounterProducts.Columns.Add("Code", "Mã SP");
        _dgvCounterProducts.Columns.Add("Name", "Tên sản phẩm quầy");
        _dgvCounterProducts.Columns.Add("Category", "Phân loại");
        _dgvCounterProducts.Columns.Add("Unit", "ĐVT");
        _dgvCounterProducts.Columns.Add("Price", "Giá bán (VNĐ)");
        _dgvCounterProducts.Columns.Add("Stock", "Tồn kho");
        _dgvCounterProducts.Columns.Add("Status", "Trạng thái");
        var tabCounterProducts = new TabPage("Sản phẩm & Dịch vụ Quầy");
        tabCounterProducts.Controls.Add(_dgvCounterProducts);

        _dgvAccounts = CreateGrid();
        _dgvAccounts.Columns.Add("Id", "ID");
        _dgvAccounts.Columns.Add("FullName", "Họ tên");
        _dgvAccounts.Columns.Add("Email", "Email");
        _dgvAccounts.Columns.Add("Phone", "SĐT");
        _dgvAccounts.Columns.Add("Role", "Vai trò");
        _dgvAccounts.Columns.Add("Branch", "Khu vực / Chi nhánh");
        _dgvAccounts.Columns.Add("Status", "Trạng thái");
        var tabAccounts = new TabPage("Tài khoản & Nhân sự");
        tabAccounts.Controls.Add(_dgvAccounts);

        _dgvBranches = CreateGrid();
        _dgvBranches.Columns.Add("Id", "ID");
        _dgvBranches.Columns.Add("Code", "Mã CN");
        _dgvBranches.Columns.Add("Name", "Tên khu vực / chi nhánh");
        _dgvBranches.Columns.Add("Address", "Địa chỉ");
        _dgvBranches.Columns.Add("Phone", "Hotline");
        _dgvBranches.Columns.Add("Hours", "Giờ mở cửa");
        _dgvBranches.Columns.Add("Courts", "Số sân");
        _dgvBranches.Columns.Add("Status", "Trạng thái");
        _tabBranches = new TabPage("Khu vực / Chi nhánh") { Tag = "branches" };
        _tabBranches.Controls.Add(_dgvBranches);

        // Tab 6: Doanh thu Mặt hàng & Dòng tiền
        var pnlAnalyticsTop = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(92, factor),
            BackColor = UITheme.LightBackground,
            Padding = new Padding(DpiHelper.Scale(12, factor), DpiHelper.Scale(8, factor), DpiHelper.Scale(12, factor), DpiHelper.Scale(8, factor))
        };

        _lblCashFlowBanner = new Label
        {
            Dock = DockStyle.Fill,
            UseMnemonic = false,
            Font = new Font("Segoe UI Semibold", 9.2f, FontStyle.Bold),
            ForeColor = UITheme.DarkNavy,
            Text = "💰 Đang tải thống kê dòng tiền & sản lượng bán từng mặt hàng..."
        };

        var pnlDays = new Panel { Dock = DockStyle.Right, Width = DpiHelper.Scale(525, factor) };
        _cboAnalyticsBranch = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(0, DpiHelper.Scale(16, factor)),
            Width = DpiHelper.Scale(200, factor)
        };
        _cboAnalyticsBranch.Items.Add("🌐 Toàn hệ thống");
        _cboAnalyticsBranch.SelectedIndex = 0;
        _cboAnalyticsBranch.SelectedIndexChanged += async (_, _) =>
        {
            if (!_isPopulatingAnalyticsBranches)
                await LoadAnalyticsTabAsync();
        };
        var btnSortRev = new ModernButton
        {
            Text = "↕ Sắp xếp DT",
            BackgroundColor = UITheme.NavySurface,
            HoverColor = UITheme.DarkNavy,
            ForeColor = Color.White,
            Location = new Point(DpiHelper.Scale(208, factor), DpiHelper.Scale(14, factor)),
            Size = new Size(DpiHelper.Scale(135, factor), DpiHelper.Scale(30, factor)),
            CornerRadius = 6,
            Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _cboAnalyticsDays = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(DpiHelper.Scale(351, factor), DpiHelper.Scale(16, factor)),
            Width = DpiHelper.Scale(165, factor)
        };
        _cboAnalyticsDays.Items.AddRange(new object[] { "7 ngày gần nhất", "30 ngày gần nhất", "Toàn thời gian" });
        _cboAnalyticsDays.SelectedIndex = 1;
        _cboAnalyticsDays.SelectedIndexChanged += async (_, _) => await LoadAnalyticsTabAsync();
        pnlDays.Controls.Add(_cboAnalyticsBranch);
        pnlDays.Controls.Add(btnSortRev);
        pnlDays.Controls.Add(_cboAnalyticsDays);

        pnlAnalyticsTop.Controls.Add(_lblCashFlowBanner);
        pnlAnalyticsTop.Controls.Add(pnlDays);

        _dgvProductAnalytics = CreateGrid();
        _dgvProductAnalytics.Columns.Add("Id", "ID");
        _dgvProductAnalytics.Columns.Add("Branch", "Chi nhánh");
        _dgvProductAnalytics.Columns.Add("Code", "Mã SP");
        _dgvProductAnalytics.Columns.Add("Name", "Tên mặt hàng");
        _dgvProductAnalytics.Columns.Add("Category", "Phân loại");
        _dgvProductAnalytics.Columns.Add("Price", "Giá bán");
        _dgvProductAnalytics.Columns.Add("Stock", "Tồn kho");
        _dgvProductAnalytics.Columns.Add("SoldQty", "Đã bán (SL)");
        _dgvProductAnalytics.Columns.Add("Revenue", "↕ Doanh thu");
        _dgvProductAnalytics.Columns.Add("Status", "Đánh giá nhập hàng");
        foreach (DataGridViewColumn col in _dgvProductAnalytics.Columns)
            col.SortMode = DataGridViewColumnSortMode.Programmatic;

        void ToggleRevenueSort()
        {
            _revenueSortDescending = !(_revenueSortDescending ?? false);
            bool desc = _revenueSortDescending.Value;
            _dgvProductAnalytics.Columns[8].HeaderText = desc ? "▼ Doanh thu" : "▲ Doanh thu";
            btnSortRev.Text = desc ? "▼ Doanh thu" : "▲ Doanh thu";
            RenderAnalyticsGrid();
        }
        btnSortRev.Click += (_, _) => ToggleRevenueSort();
        _dgvProductAnalytics.ColumnHeaderMouseClick += (_, e) =>
        {
            if (e.ColumnIndex == 8) ToggleRevenueSort();
        };
        _dgvProductAnalytics.CellFormatting += (_, e) =>
        {
            if (e.ColumnIndex == 9 && e.Value != null)
            {
                string val = e.Value.ToString() ?? "";
                if (val.Contains("Đắt hàng")) e.CellStyle!.ForeColor = UITheme.PrimaryDark;
                else if (val.Contains("Hết hàng")) e.CellStyle!.ForeColor = ColorTranslator.FromHtml("#DC2626");
                else if (val.Contains("Ế")) e.CellStyle!.ForeColor = ColorTranslator.FromHtml("#D97706");
            }
        };

        _tabAnalytics = new TabPage("Doanh thu & Dòng tiền") { Tag = "analytics" };
        _tabAnalytics.Controls.Add(_dgvProductAnalytics);
        _tabAnalytics.Controls.Add(pnlAnalyticsTop);

        tabCourts.Tag = "courts";
        tabPrices.Tag = "prices";
        tabCounterProducts.Tag = "products";
        tabAccounts.Tag = "accounts";

        _tabs.TabPages.AddRange(new[] { tabCourts, tabPrices, tabCounterProducts, tabAccounts, _tabBranches, _tabAnalytics });
        ApplyRoleTabVisibility();

        Controls.Add(_tabs);
        Controls.Add(searchBar);
        Controls.Add(topBar);
    }

    private static DataGridView CreateGrid()
    {
        var dgv = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            RowHeadersVisible = false
        };
        dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        dgv.ColumnHeadersHeight = 42;
        dgv.RowTemplate.Height = 38;
        dgv.DefaultCellStyle.Padding = new Padding(8, 4, 8, 4);
        return dgv;
    }

    public async Task LoadDataAsync()
    {
        ApplyRoleTabVisibility();
        int branchId = UserSession.BranchId > 0 ? UserSession.BranchId : 1;
        _lblStatus.Text = "Đang tải dữ liệu...";

        int errors = 0;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        async Task SafeLoadAsync(Func<Task> loader)
        {
            try { await loader(); }
            catch { errors++; }
        }

        await Task.WhenAll(
            SafeLoadAsync(async () => PopulateCourts(await BranchAdminApiService.GetCourtsAsync(branchId, cts.Token))),
            SafeLoadAsync(async () => PopulatePrices(await BranchAdminApiService.GetPriceRulesAsync(branchId, cts.Token))),
            SafeLoadAsync(async () => PopulateServices(await BranchAdminApiService.GetServicesAsync(branchId, cts.Token))),
            SafeLoadAsync(async () => PopulateCounterProducts(await PosApiService.GetCounterProductsAsync(branchId, null, cts.Token))),
            SafeLoadAsync(async () =>
            {
                var branches = await BranchAdminApiService.GetBranchesAsync(cts.Token);
                _branchesCache = branches;
                PopulateBranches(branches);
            }),
            SafeLoadAsync(async () =>
            {
                var accounts = await BranchAdminApiService.GetManagedAccountsAsync(
                    Forms.MainForm.IsSuperAdminRole(UserSession.Role) ? null : branchId, null, cts.Token);
                PopulateAccounts(accounts);
            }),
            SafeLoadAsync(() => LoadAnalyticsTabAsync(cts.Token))
        );

        _lblStatus.Text = errors == 0
            ? $"Đã đồng bộ đầy đủ lúc {DateTime.Now:HH:mm:ss}"
            : $"Đã đồng bộ lúc {DateTime.Now:HH:mm:ss} ({errors} mục không tải được - kiểm tra Backend)";
        ApplyTabSearchFilter();
    }

    private async Task LoadAnalyticsTabAsync(CancellationToken cancellationToken = default)
    {
        if (_cboAnalyticsDays == null || _lblCashFlowBanner == null || _dgvProductAnalytics == null) return;
        bool isSuperAdmin = Forms.MainForm.IsSuperAdminRole(UserSession.Role);
        int days = _cboAnalyticsDays.SelectedIndex switch { 0 => 7, 2 => 0, _ => 30 };

        int? branchParam = null;
        if (!isSuperAdmin)
        {
            branchParam = UserSession.BranchId > 0 ? UserSession.BranchId : 1;
        }
        else if (_cboAnalyticsBranch != null && _cboAnalyticsBranch.SelectedIndex > 0)
        {
            var sel = _cboAnalyticsBranch.SelectedItem?.ToString() ?? "";
            var matched = _branchesCache.FirstOrDefault(b => sel.StartsWith($"[{b.Id}]"));
            if (matched != null) branchParam = matched.Id;
        }

        string scopePrefix = isSuperAdmin
            ? (branchParam.HasValue ? _branchesCache.FirstOrDefault(b => b.Id == branchParam.Value)?.Name ?? $"CN #{branchParam}" : "Toàn hệ thống")
            : (string.IsNullOrWhiteSpace(UserSession.BranchName) ? $"CN #{branchParam}" : UserSession.BranchName);

        var summary = await PosApiService.GetProductAndCashFlowAnalyticsAsync(branchParam, days, cancellationToken);
        if (IsDisposed || Disposing) return;

        _lblCashFlowBanner.Text =
            $"💵 DÒNG TIỀN [{scopePrefix}] ({(days == 0 ? "Toàn thời gian" : $"{days} ngày")}):  Tổng thực thu: {summary.NetTotalRevenue:N0} đ   |   Tiền mặt: {summary.CashAmount:N0} đ   |   Chuyển khoản VietQR: {summary.TransferAmount:N0} đ\n" +
            $"🏟️ Doanh thu sân: {summary.TotalCourtRevenue:N0} đ   |   🥤 Thực phẩm & Dụng cụ: {summary.TotalProductRevenue:N0} đ   |   Giảm giá: -{summary.TotalDiscount:N0} đ\n" +
            $"🧾 Số hóa đơn: {summary.BookingBillCount} bill gộp sân  •  {summary.DirectSaleCount} đơn bán lẻ tại quầy";

        _analyticsBreakdownCache = summary.ProductBreakdown ?? new List<CounterProductAnalyticsDto>();
        RenderAnalyticsGrid();
        ApplyTabSearchFilter();
    }

    private void RenderAnalyticsGrid()
    {
        if (_dgvProductAnalytics == null) return;
        IEnumerable<CounterProductAnalyticsDto> items = _analyticsBreakdownCache;
        if (_revenueSortDescending.HasValue)
        {
            items = _revenueSortDescending.Value
                ? items.OrderByDescending(x => x.TotalRevenue).ThenByDescending(x => x.TotalSoldQty)
                : items.OrderBy(x => x.TotalRevenue).ThenBy(x => x.TotalSoldQty);
        }

        _dgvProductAnalytics.Rows.Clear();
        bool showBranchCol = Forms.MainForm.IsSuperAdminRole(UserSession.Role) &&
                             (_cboAnalyticsBranch == null || _cboAnalyticsBranch.SelectedIndex == 0);
        if (_dgvProductAnalytics.Columns.Count > 1)
            _dgvProductAnalytics.Columns[1].Visible = showBranchCol;

        foreach (var item in items)
        {
            _dgvProductAnalytics.Rows.Add(
                item.ProductId,
                string.IsNullOrWhiteSpace(item.BranchName) ? $"CN #{item.BranchId}" : item.BranchName,
                item.Code, item.Name, item.Category,
                $"{item.Price:N0}", item.StockQuantity, item.TotalSoldQty,
                $"{item.TotalRevenue:N0}", item.SalesStatus);
        }
    }

    private void PopulateCourts(List<CourtDto> courts)
    {
        _dgvCourts.Rows.Clear();
        foreach (var c in courts)
        {
            string typeName = !string.IsNullOrWhiteSpace(c.CourtTypeName) ? c.CourtTypeName : c.CourtType.ToString();
            string priceText = c.DefaultPricePerHour > 0 ? $"{c.DefaultPricePerHour:N0} đ" : "Theo bảng giá";
            _dgvCourts.Rows.Add(c.Id, c.Name, typeName, c.StatusName, priceText);
        }
    }

    private void PopulatePrices(List<CourtPriceDto> prices)
    {
        _dgvPrices.Rows.Clear();
        foreach (var p in prices)
        {
            var dayLabel = p.SpecificDayOfWeek?.ToString() ?? (p.IsPeakHour ? "Giờ vàng" : "Thường");
            _dgvPrices.Rows.Add(p.Id, dayLabel, p.TimeSlotName, p.CourtTypeName, $"{p.PricePerHour:N0}");
        }
    }

    private void PopulateServices(List<ServiceItemDto> services)
    {
        _dgvServices.Rows.Clear();
        foreach (var s in services)
        {
            _dgvServices.Rows.Add(s.Id, s.Name, s.Unit, $"{s.Price:N0}", s.StockQuantity);
        }
    }

    private void PopulateCounterProducts(List<CounterProductDto> products)
    {
        _dgvCounterProducts.Rows.Clear();
        foreach (var p in products)
        {
            _dgvCounterProducts.Rows.Add(p.Id, p.Code, p.Name, p.Category, p.Unit, $"{p.Price:N0}", p.StockQuantity, p.IsActive ? "Đang bán" : "Tạm khóa");
        }
    }

    private void PopulateAccounts(List<ManagedAccountDto> accounts)
    {
        _dgvAccounts.Rows.Clear();
        foreach (var a in accounts)
        {
            _dgvAccounts.Rows.Add(a.Id, a.FullName, a.Email, a.Phone, a.RoleCode, a.BranchName ?? "(Toàn hệ thống)", a.Status);
        }
    }

    private void PopulateBranches(List<BranchDto> branches)
    {
        _dgvBranches.Rows.Clear();
        bool isSuperAdmin = Forms.MainForm.IsSuperAdminRole(UserSession.Role);
        var visibleBranches = isSuperAdmin
            ? branches
            : branches.Where(b => b.Id == UserSession.BranchId).ToList();

        foreach (var b in visibleBranches)
        {
            _dgvBranches.Rows.Add(b.Id, b.Code, b.Name, b.Address, b.PhoneNumber, b.OperatingHours, b.TotalCourts, b.IsActive ? "Hoạt động" : "Tạm khóa");
        }

        if (_cboAnalyticsBranch != null && isSuperAdmin)
        {
            var prevText = _cboAnalyticsBranch.SelectedItem?.ToString();
            _isPopulatingAnalyticsBranches = true;
            _cboAnalyticsBranch.Items.Clear();
            _cboAnalyticsBranch.Items.Add("🌐 Toàn hệ thống");
            int selIdx = 0;
            foreach (var b in branches)
            {
                string label = $"[{b.Id}] {b.Name}";
                _cboAnalyticsBranch.Items.Add(label);
                if (label == prevText) selIdx = _cboAnalyticsBranch.Items.Count - 1;
            }
            _cboAnalyticsBranch.SelectedIndex = selIdx;
            _isPopulatingAnalyticsBranches = false;
        }
    }

    private async Task PromptCreateCourtAsync()
    {
        var name = PromptSimpleInput("Thêm sân mới", "Tên sân (vd: Sân bóng 7C):", "Sân bóng mới");
        if (string.IsNullOrWhiteSpace(name)) return;

        var priceStr = PromptSimpleInput("Thêm sân mới", "Giá mặc định / giờ (VNĐ):", "350000");
        if (!decimal.TryParse(priceStr, out var price) || price <= 0)
        {
            MessageBox.Show("Đơn giá không hợp lệ.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        int branchId = UserSession.BranchId > 0 ? UserSession.BranchId : 1;
        try
        {
            await BranchAdminApiService.CreateCourtAsync(new CreateCourtRequest
            {
                BranchId = branchId,
                Code = $"S-{Random.Shared.Next(100, 999)}",
                Name = name.Trim(),
                CourtType = CourtType.Football,
                DefaultPricePerHour = price
            }, UserSession.FullName);

            await LoadDataAsync();
            _lblStatus.Text = $"Đã thêm sân '{name.Trim()}' thành công.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể thêm sân: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task PromptUpdatePriceAsync()
    {
        int timeSlotId = 1;
        decimal currentPrice = 350000m;
        if (_dgvPrices.SelectedRows.Count > 0)
        {
            int.TryParse(_dgvPrices.SelectedRows[0].Cells[0].Value?.ToString(), out timeSlotId);
            var rawPrice = _dgvPrices.SelectedRows[0].Cells[4].Value?.ToString()?.Replace(",", "").Replace(".", "");
            decimal.TryParse(rawPrice, out currentPrice);
        }

        var priceStr = PromptSimpleInput("Cập nhật giá ca sân", $"Nhập giá mới cho mã ca #{timeSlotId} (VNĐ):", currentPrice.ToString("0"));
        if (!decimal.TryParse(priceStr, out var newPrice) || newPrice <= 0) return;

        int branchId = UserSession.BranchId > 0 ? UserSession.BranchId : 1;
        try
        {
            await BranchAdminApiService.SetPriceRuleAsync(new SetCourtPriceRequest
            {
                BranchId = branchId,
                CourtType = CourtType.Football,
                TimeSlotId = timeSlotId > 0 ? timeSlotId : 1,
                PricePerHour = newPrice
            }, UserSession.FullName);

            await LoadDataAsync();
            _lblStatus.Text = $"Đã cập nhật bảng giá #{timeSlotId} thành {newPrice:N0} VNĐ.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể cập nhật giá: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task PromptUpdateStockAsync()
    {
        if (_dgvServices.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn một dịch vụ trong tab Kho Dịch vụ.", "Chưa chọn dịch vụ", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var row = _dgvServices.SelectedRows[0];
        if (!int.TryParse(row.Cells[0].Value?.ToString(), out int serviceId)) return;
        string serviceName = row.Cells[1].Value?.ToString() ?? "Dịch vụ";
        string currentStock = row.Cells[4].Value?.ToString() ?? "0";

        var stockStr = PromptSimpleInput("Cập nhật tồn kho", $"Số lượng tồn kho mới cho '{serviceName}':", currentStock);
        if (!int.TryParse(stockStr, out int newStock) || newStock < 0) return;

        try
        {
            await BranchAdminApiService.UpdateStockAsync(serviceId, newStock, UserSession.FullName);
            await LoadDataAsync();
            _lblStatus.Text = $"Đã cập nhật tồn kho '{serviceName}' = {newStock}.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể cập nhật tồn kho: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string? PromptSimpleInput(string title, string prompt, string defaultValue)
    {
        using var form = new Form
        {
            Text = title,
            Width = 380,
            Height = 165,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };
        var lbl = new Label { Left = 16, Top = 14, Width = 330, Text = prompt };
        var txt = new TextBox { Left = 16, Top = 40, Width = 330, Text = defaultValue };
        var btnOk = new Button { Text = "Xác nhận", Left = 180, Top = 80, Width = 80, DialogResult = DialogResult.OK };
        var btnCancel = new Button { Text = "Hủy", Left = 266, Top = 80, Width = 80, DialogResult = DialogResult.Cancel };
        form.Controls.AddRange(new Control[] { lbl, txt, btnOk, btnCancel });
        form.AcceptButton = btnOk;
        form.CancelButton = btnCancel;
        return form.ShowDialog() == DialogResult.OK ? txt.Text : null;
    }

    private async Task PromptCreateCounterProductAsync()
    {
        using var form = new Form
        {
            Text = "Admin — Tạo sản phẩm quầy mới (Tồn kho ban đầu = 0)",
            Width = 430,
            Height = 320,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var txtCode = new TextBox { Left = 140, Top = 18, Width = 250, PlaceholderText = "VD: TP-010 (tự sinh nếu trống)" };
        var txtName = new TextBox { Left = 140, Top = 52, Width = 250, PlaceholderText = "VD: Nước dừa đóng lon" };
        var cboCat = new ComboBox { Left = 140, Top = 86, Width = 250, DropDownStyle = ComboBoxStyle.DropDownList };
        cboCat.Items.AddRange(new object[] { "Thực phẩm & Đồ uống", "Dụng cụ thể chất" });
        cboCat.SelectedIndex = 0;
        var txtUnit = new TextBox { Left = 140, Top = 120, Width = 250, Text = "Chai" };
        var txtPrice = new TextBox { Left = 140, Top = 154, Width = 250, Text = "20000" };
        var lblNote = new Label { Left = 16, Top = 192, Width = 374, ForeColor = UITheme.TextSecondary, Text = "* Tồn kho ban đầu = 0. Quản lý chi nhánh sẽ nhập kho sau." };

        var btnOk = new Button { Text = "Tạo sản phẩm", Left = 200, Top = 228, Width = 100, DialogResult = DialogResult.OK };
        var btnCancel = new Button { Text = "Hủy", Left = 306, Top = 228, Width = 84, DialogResult = DialogResult.Cancel };

        form.Controls.AddRange(new Control[]
        {
            new Label { Left = 16, Top = 21, Text = "Mã SP:" }, txtCode,
            new Label { Left = 16, Top = 55, Text = "Tên sản phẩm:" }, txtName,
            new Label { Left = 16, Top = 89, Text = "Phân loại:" }, cboCat,
            new Label { Left = 16, Top = 123, Text = "Đơn vị tính:" }, txtUnit,
            new Label { Left = 16, Top = 157, Text = "Giá bán (VNĐ):" }, txtPrice,
            lblNote, btnOk, btnCancel
        });
        form.AcceptButton = btnOk;
        form.CancelButton = btnCancel;
        if (form.ShowDialog() != DialogResult.OK || string.IsNullOrWhiteSpace(txtName.Text)) return;

        if (!decimal.TryParse(txtPrice.Text.Replace(",", "").Replace(".", "").Trim(), out decimal price) || price < 0)
        {
            MessageBox.Show("Giá bán không hợp lệ.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            int branchId = UserSession.BranchId > 0 ? UserSession.BranchId : 1;
            await PosApiService.CreateCounterProductAsync(new CreateCounterProductRequest
            {
                BranchId = branchId,
                Code = txtCode.Text.Trim(),
                Name = txtName.Text.Trim(),
                Category = cboCat.SelectedItem?.ToString() ?? "Thực phẩm & Đồ uống",
                Unit = string.IsNullOrWhiteSpace(txtUnit.Text) ? "Cái" : txtUnit.Text.Trim(),
                Price = price,
                StockQuantity = 0
            }, UserSession.FullName);

            await LoadDataAsync();
            _lblStatus.Text = $"Đã tạo sản phẩm '{txtName.Text.Trim()}' với tồn kho = 0.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi tạo sản phẩm: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task PromptImportCounterStockAsync()
    {
        DataGridView activeGrid = _tabs.SelectedTab == _tabAnalytics ? _dgvProductAnalytics : _dgvCounterProducts;
        if (activeGrid.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn một sản phẩm quầy cần nhập kho.", "Chưa chọn sản phẩm", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var row = activeGrid.SelectedRows[0];
        if (!int.TryParse(row.Cells[0].Value?.ToString(), out int productId)) return;
        string name = row.Cells[2].Value?.ToString() ?? "Sản phẩm";

        string? input = PromptSimpleInput("Quản lý Chi nhánh — Nhập kho", $"Số lượng nhập thêm cho '{name}':", "20");
        if (string.IsNullOrWhiteSpace(input)) return;
        if (!int.TryParse(input.Trim(), out int addQty) || addQty <= 0)
        {
            MessageBox.Show("Số lượng nhập kho phải > 0.", "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            var updated = await PosApiService.ImportCounterProductStockAsync(productId, addQty, UserSession.FullName);
            await LoadDataAsync();
            _lblStatus.Text = $"Đã nhập kho +{addQty} '{name}' (Tồn mới: {updated.StockQuantity}).";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể nhập kho: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task PromptCreateAccountAsync()
    {
        bool isSuperAdmin = Forms.MainForm.IsSuperAdminRole(UserSession.Role);
        using var form = new Form
        {
            Text = isSuperAdmin ? "Admin — Tạo tài khoản Quản lý / Nhân viên" : "Quản lý — Tạo tài khoản Nhân viên chi nhánh",
            Width = 440,
            Height = 350,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var txtFullName = new TextBox { Left = 140, Top = 18, Width = 260, PlaceholderText = "Nguyễn Văn A" };
        var txtEmail = new TextBox { Left = 140, Top = 52, Width = 260, PlaceholderText = "nhanvien@sportchain.vn" };
        var txtPhone = new TextBox { Left = 140, Top = 86, Width = 260, PlaceholderText = "09..." };
        var txtPass = new TextBox { Left = 140, Top = 120, Width = 260, Text = "Admin@123" };
        var cboRole = new ComboBox { Left = 140, Top = 154, Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
        if (isSuperAdmin)
            cboRole.Items.AddRange(new object[] { "BRANCH_MANAGER", "STAFF" });
        else
            cboRole.Items.Add("STAFF");
        cboRole.SelectedIndex = 0;

        var cboBranch = new ComboBox { Left = 140, Top = 188, Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
        var branchList = _branchesCache.Count > 0
            ? _branchesCache
            : new List<BranchDto> { new() { Id = UserSession.BranchId > 0 ? UserSession.BranchId : 1, Name = UserSession.BranchName } };

        int preselectIdx = 0;
        for (int i = 0; i < branchList.Count; i++)
        {
            cboBranch.Items.Add($"[{branchList[i].Id}] {branchList[i].Name}");
            if (branchList[i].Id == UserSession.BranchId) preselectIdx = i;
        }
        cboBranch.SelectedIndex = preselectIdx;
        cboBranch.Enabled = isSuperAdmin;

        var btnOk = new Button { Text = "Tạo tài khoản", Left = 206, Top = 250, Width = 104, DialogResult = DialogResult.OK };
        var btnCancel = new Button { Text = "Hủy", Left = 316, Top = 250, Width = 84, DialogResult = DialogResult.Cancel };

        form.Controls.AddRange(new Control[]
        {
            new Label { Left = 16, Top = 21, Text = "Họ tên:" }, txtFullName,
            new Label { Left = 16, Top = 55, Text = "Email:" }, txtEmail,
            new Label { Left = 16, Top = 89, Text = "Số điện thoại:" }, txtPhone,
            new Label { Left = 16, Top = 123, Text = "Mật khẩu:" }, txtPass,
            new Label { Left = 16, Top = 157, Text = "Vai trò:" }, cboRole,
            new Label { Left = 16, Top = 191, Text = "Khu vực / CN:" }, cboBranch,
            btnOk, btnCancel
        });
        form.AcceptButton = btnOk;
        form.CancelButton = btnCancel;

        if (form.ShowDialog() != DialogResult.OK) return;
        int selectedBranchId = branchList[Math.Max(0, cboBranch.SelectedIndex)].Id;

        try
        {
            var created = await BranchAdminApiService.CreateManagedAccountAsync(new CreateManagedAccountRequest
            {
                FullName = txtFullName.Text.Trim(),
                Email = txtEmail.Text.Trim(),
                Phone = txtPhone.Text.Trim(),
                Password = txtPass.Text,
                RoleCode = cboRole.SelectedItem?.ToString() ?? "STAFF",
                BranchId = selectedBranchId
            });
            await LoadDataAsync();
            _lblStatus.Text = $"Đã tạo tài khoản {created.RoleCode}: {created.FullName}.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể tạo tài khoản: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ToggleSelectedAccountAsync()
    {
        if (_dgvAccounts.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn một tài khoản trong bảng.", "Chưa chọn tài khoản", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var row = _dgvAccounts.SelectedRows[0];
        if (!int.TryParse(row.Cells[0].Value?.ToString(), out int userId)) return;

        try
        {
            await BranchAdminApiService.ToggleAccountStatusAsync(userId);
            await LoadDataAsync();
            _lblStatus.Text = $"Đã cập nhật trạng thái tài khoản #{userId}.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể đổi trạng thái: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task PromptCreateBranchAsync()
    {
        using var form = new Form
        {
            Text = "Admin — Tạo Khu vực / Chi nhánh mới",
            Width = 420,
            Height = 250,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };
        var txtName = new TextBox { Left = 135, Top = 18, Width = 245, PlaceholderText = "VD: Cụm Sân Đống Đa" };
        var txtAddr = new TextBox { Left = 135, Top = 54, Width = 245, PlaceholderText = "Địa chỉ chi nhánh" };
        var txtPhone = new TextBox { Left = 135, Top = 90, Width = 245, Text = "0988112233" };
        var btnOk = new Button { Text = "Tạo chi nhánh", Left = 190, Top = 150, Width = 100, DialogResult = DialogResult.OK };
        var btnCancel = new Button { Text = "Hủy", Left = 296, Top = 150, Width = 84, DialogResult = DialogResult.Cancel };

        form.Controls.AddRange(new Control[]
        {
            new Label { Left = 16, Top = 21, Text = "Tên khu vực:" }, txtName,
            new Label { Left = 16, Top = 57, Text = "Địa chỉ:" }, txtAddr,
            new Label { Left = 16, Top = 93, Text = "Hotline:" }, txtPhone,
            btnOk, btnCancel
        });
        form.AcceptButton = btnOk;
        form.CancelButton = btnCancel;
        if (form.ShowDialog() != DialogResult.OK || string.IsNullOrWhiteSpace(txtName.Text)) return;

        try
        {
            var created = await BranchAdminApiService.CreateBranchAsync(new CreateBranchRequest
            {
                Name = txtName.Text.Trim(),
                Address = txtAddr.Text.Trim(),
                PhoneNumber = txtPhone.Text.Trim()
            });
            await LoadDataAsync();
            _lblStatus.Text = $"Đã tạo khu vực mới '{created.Name}' (ID: {created.Id}).";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể tạo chi nhánh: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task DeleteSelectedCourtAsync()
    {
        if (_dgvCourts.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn một sân trong bảng Danh sách Sân.", "Chưa chọn sân", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var row = _dgvCourts.SelectedRows[0];
        if (!int.TryParse(row.Cells[0].Value?.ToString(), out int courtId)) return;
        string courtName = row.Cells[1].Value?.ToString() ?? $"#{courtId}";

        if (MessageBox.Show($"Xác nhận xóa mềm sân '{courtName}'?", "Xác nhận xóa sân", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            await BranchAdminApiService.DeleteCourtAsync(courtId, UserSession.FullName);
            await LoadDataAsync();
            _lblStatus.Text = $"Đã xóa sân '{courtName}'.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể xóa sân: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ToggleSelectedCounterProductActiveAsync()
    {
        if (_dgvCounterProducts.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn một sản phẩm quầy trong bảng.", "Chưa chọn sản phẩm", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var row = _dgvCounterProducts.SelectedRows[0];
        if (!int.TryParse(row.Cells[0].Value?.ToString(), out int productId)) return;
        string productName = row.Cells[2].Value?.ToString() ?? $"#{productId}";

        try
        {
            await PosApiService.ToggleCounterProductActiveAsync(productId);
            await LoadDataAsync();
            _lblStatus.Text = $"Đã cập nhật trạng thái sản phẩm '{productName}'.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể đổi trạng thái sản phẩm: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task DeleteSelectedCounterProductAsync()
    {
        if (_dgvCounterProducts.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn một sản phẩm quầy trong bảng.", "Chưa chọn sản phẩm", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var row = _dgvCounterProducts.SelectedRows[0];
        if (!int.TryParse(row.Cells[0].Value?.ToString(), out int productId)) return;
        string productName = row.Cells[2].Value?.ToString() ?? $"#{productId}";

        if (MessageBox.Show($"Xác nhận xóa mềm sản phẩm '{productName}'?", "Xác nhận xóa sản phẩm", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            await PosApiService.DeleteCounterProductAsync(productId);
            await LoadDataAsync();
            _lblStatus.Text = $"Đã xóa sản phẩm '{productName}'.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể xóa sản phẩm: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task DeleteSelectedAccountAsync()
    {
        if (_dgvAccounts.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn một tài khoản trong bảng.", "Chưa chọn tài khoản", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var row = _dgvAccounts.SelectedRows[0];
        if (!int.TryParse(row.Cells[0].Value?.ToString(), out int userId)) return;
        string fullName = row.Cells[1].Value?.ToString() ?? $"#{userId}";

        if (MessageBox.Show($"Xác nhận xóa mềm tài khoản '{fullName}'?", "Xác nhận xóa tài khoản", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            await BranchAdminApiService.DeleteAccountAsync(userId);
            await LoadDataAsync();
            _lblStatus.Text = $"Đã xóa tài khoản '{fullName}'.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể xóa tài khoản: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ToggleSelectedBranchStatusAsync()
    {
        if (_dgvBranches.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn một khu vực / chi nhánh trong bảng.", "Chưa chọn chi nhánh", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var row = _dgvBranches.SelectedRows[0];
        if (!int.TryParse(row.Cells[0].Value?.ToString(), out int branchId)) return;
        string branchName = row.Cells[2].Value?.ToString() ?? $"#{branchId}";

        try
        {
            await BranchAdminApiService.ToggleBranchStatusAsync(branchId);
            await LoadDataAsync();
            _lblStatus.Text = $"Đã cập nhật trạng thái chi nhánh '{branchName}'.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể đổi trạng thái chi nhánh: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task DeleteSelectedBranchAsync()
    {
        if (_dgvBranches.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn một khu vực / chi nhánh trong bảng.", "Chưa chọn chi nhánh", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var row = _dgvBranches.SelectedRows[0];
        if (!int.TryParse(row.Cells[0].Value?.ToString(), out int branchId)) return;
        string branchName = row.Cells[2].Value?.ToString() ?? $"#{branchId}";

        if (MessageBox.Show($"Xác nhận xóa mềm khu vực '{branchName}'?", "Xác nhận xóa chi nhánh", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            await BranchAdminApiService.DeleteBranchAsync(branchId);
            await LoadDataAsync();
            _lblStatus.Text = $"Đã xóa khu vực '{branchName}'.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể xóa chi nhánh: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ApplyRoleTabVisibility()
    {
        if (_tabs == null || _tabBranches == null || _tabAnalytics == null) return;
        bool isSuperAdmin = Forms.MainForm.IsSuperAdminRole(UserSession.Role);
        bool hasBranchesTab = _tabs.TabPages.Contains(_tabBranches);
        if (isSuperAdmin && !hasBranchesTab)
        {
            int analyticsIdx = _tabs.TabPages.IndexOf(_tabAnalytics);
            if (analyticsIdx >= 0) _tabs.TabPages.Insert(analyticsIdx, _tabBranches);
            else _tabs.TabPages.Add(_tabBranches);
        }
        else if (!isSuperAdmin && hasBranchesTab)
        {
            _tabs.TabPages.Remove(_tabBranches);
        }
        if (_cboAnalyticsBranch != null)
            _cboAnalyticsBranch.Visible = isSuperAdmin;
        _updateTabButtons?.Invoke();
    }

    private void ApplyTabSearchFilter()
    {
        if (_tabs == null || _txtSearch == null) return;
        DataGridView? activeGrid = _tabs.SelectedTab?.Tag?.ToString() switch
        {
            "courts" => _dgvCourts,
            "prices" => _dgvPrices,
            "products" => _dgvCounterProducts,
            "accounts" => _dgvAccounts,
            "branches" => _dgvBranches,
            "analytics" => _dgvProductAnalytics,
            _ => null
        };
        if (activeGrid == null) return;

        string keyword = _txtSearch.Text.Trim();
        foreach (DataGridViewRow row in activeGrid.Rows)
        {
            if (row.IsNewRow) continue;
            if (string.IsNullOrEmpty(keyword))
            {
                row.Visible = true;
                continue;
            }

            bool matched = false;
            foreach (DataGridViewCell cell in row.Cells)
            {
                string val = cell.Value?.ToString() ?? "";
                if (val.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                {
                    matched = true;
                    break;
                }
            }
            row.Visible = matched;
        }
    }

    private async Task ShowStockHistoryDialogAsync()
    {
        try
        {
            var branchId = Forms.MainForm.IsSuperAdminRole(UserSession.Role) ? (int?)null : UserSession.BranchId;
            var logs = await AuditLogApiService.GetLogsAsync(new AuditLogFilterRequest
            {
                BranchId = branchId
            });

            var stockActions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "IMPORT_COUNTER_STOCK",
                "IMPORT_STOCK",
                "STOCK_ADJUSTMENT",
                "CREATE_COUNTER_PRODUCT",
                "CREATE_SERVICE"
            };

            var stockLogs = logs
                .Where(l => stockActions.Contains(l.Action) ||
                            l.EntityName.Contains("Product", StringComparison.OrdinalIgnoreCase) ||
                            l.EntityName.Contains("Service", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(l => l.CreatedAt)
                .ToList();

            using var dlg = new Form
            {
                Text = "Truy xuất Lịch sử Nhập kho & Điều chỉnh tồn (Quy trách nhiệm)",
                Width = 960,
                Height = 520,
                StartPosition = FormStartPosition.CenterParent
            };

            var txtFilter = new TextBox
            {
                Dock = DockStyle.Top,
                PlaceholderText = "🔍 Lọc theo tên người nhập, tên sản phẩm, chi nhánh...",
                Font = new Font("Segoe UI", 9.5f)
            };

            var grid = CreateGrid();
            grid.Columns.Add("Time", "Thời gian");
            grid.Columns.Add("Performer", "Người thực hiện");
            grid.Columns.Add("Branch", "Chi nhánh");
            grid.Columns.Add("Action", "Hành động");
            grid.Columns.Add("OldVal", "Trước thay đổi");
            grid.Columns.Add("NewVal", "Sau thay đổi");
            grid.Columns.Add("Notes", "Ghi chú / Mặt hàng");

            void RenderLogs()
            {
                string q = txtFilter.Text.Trim();
                grid.Rows.Clear();
                foreach (var l in stockLogs)
                {
                    if (!string.IsNullOrEmpty(q) &&
                        !(l.PerformerName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                          (l.Notes ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                          (l.NewValue ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                          l.BranchName.Contains(q, StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }
                    grid.Rows.Add(
                        l.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"),
                        string.IsNullOrWhiteSpace(l.PerformerName) ? $"User #{l.ActorUserId}" : l.PerformerName,
                        string.IsNullOrWhiteSpace(l.BranchName) ? $"CN #{l.BranchId}" : l.BranchName,
                        l.Action,
                        l.OldValue ?? "-",
                        l.NewValue ?? "-",
                        l.Notes ?? "-");
                }
            }

            txtFilter.TextChanged += (_, _) => RenderLogs();
            RenderLogs();

            dlg.Controls.Add(grid);
            dlg.Controls.Add(txtFilter);
            dlg.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể tải lịch sử nhập kho: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
