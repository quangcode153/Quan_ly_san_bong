
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WinForms.Controls.Buttons;
using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Controls.Inputs;
using BTLtruc_quan.WinForms.Services.Endpoints;
using BTLtruc_quan.WinForms.Services.Network;
using FontAwesome.Sharp;

namespace BTLtruc_quan.WinForms.Forms;

/// <summary>
/// Hộp thoại Bán Hàng & Tính Tiền Tại Quầy (Thực phẩm bổ sung, đồ uống, dụng cụ thể thao)
/// Hỗ trợ 2 chế độ:
///   1. Tính trực tiếp tại quầy (Bán lẻ, xuất bill riêng)
///   2. Tính theo Bill (Gộp vào đơn đặt sân đang hoạt động)
/// </summary>
public class CounterSaleDialog : Form
{
    private readonly List<(CourtGridRowDto Row, CourtTimeSlotCellDto Cell)> _activeBookings = new();
    private List<CounterProductDto> _allProducts = new();
    private List<CounterProductDto> _filteredProducts = new();
    private readonly List<(CounterProductDto Product, int Quantity)> _cart = new();

    private bool _isDirectMode = true;
    private bool _isUpdatingCash = false;
    public bool HasDataChanged { get; private set; }

    // Mode Header Controls
    private ModernButton _btnModeDirect = null!;
    private ModernButton _btnModeBill = null!;
    private Label _lblModeHint = null!;

    // Left: Product Catalog
    private ComboBox _cboCategory = null!;
    private SearchTextBox _txtSearch = null!;
    private DataGridView _dgvProducts = null!;
    private NumericUpDown _numQty = null!;
    private ModernButton _btnAddToCart = null!;

    // Right: Cart & Payment / Bill Attachment
    private DataGridView _dgvCart = null!;
    private ModernButton _btnRemoveItem = null!;
    private ModernButton _btnClearCart = null!;

    // Mode 1 Panel (Direct Sale)
    private Panel _pnlDirectOptions = null!;
    private TextBox _txtCustomerName = null!;
    private TextBox _txtCustomerPhone = null!;
    private ComboBox _cboPaymentMethod = null!;
    private TextBox _txtDiscount = null!;
    private TextBox _txtCashGiven = null!;
    private Label _lblCashReturn = null!;

    // Mode 2 Panel (Attach to Booking Bill)
    private Panel _pnlBillOptions = null!;
    private ComboBox _cboBookings = null!;
    private Label _lblExistingBillItems = null!;

    // Summary & Submit
    private Label _lblTotalSummary = null!;
    private ModernButton _btnSubmit = null!;

    public CounterSaleDialog(List<CourtGridRowDto>? allCourts = null, CourtTimeSlotCellDto? preselectCell = null)
    {
        bool isCustomer = MainForm.IsCustomerRole(UserSession.Role);
        if (allCourts != null)
        {
            foreach (var row in allCourts)
            {
                foreach (var cell in row.Cells)
                {
                    if (string.Equals(cell.VisualStatus, "InUse", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(cell.VisualStatus, "CheckedIn", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(cell.VisualStatus, "Confirmed", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(cell.VisualStatus, "PendingPayment", StringComparison.OrdinalIgnoreCase))
                    {
                        if (isCustomer)
                        {
                            bool isMine = !string.IsNullOrWhiteSpace(UserSession.FullName) &&
                                          string.Equals(cell.CustomerName?.Trim(), UserSession.FullName.Trim(), StringComparison.OrdinalIgnoreCase);
                            if (!isMine) continue;
                        }
                        _activeBookings.Add((row, cell));
                    }
                }
            }
        }

        InitializeComponent();
        if (isCustomer)
        {
            Text = "SPORTCHAIN VN - ĐẶT MUA ĐỒ UỐNG & DỤNG CỤ";
            _btnModeDirect.Text = "Đặt mua trực tiếp (Nhận tại quầy)";
            _btnModeBill.Text = "Gộp vào đơn đặt sân của tôi";
            _txtCustomerName.Text = UserSession.FullName;
            _txtCustomerName.ReadOnly = true;
            _txtDiscount.Visible = false;
            _txtCashGiven.Visible = false;
            _lblCashReturn.Visible = false;
        }
        LoadFallbackProducts();
        PopulateBookingDropdown(preselectCell);
        ApplyModeUI();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await LoadProductsFromApiAsync();
    }

    private void InitializeComponent()
    {
        float factor = DpiHelper.GetScaleFactor(this);

        Text = "SPORTCHAIN POS - BÁN HÀNG & TÍNH TIỀN QUẦY (THỰC PHẨM / DỤNG CỤ)";
        Size = new Size(DpiHelper.Scale(1060, factor), DpiHelper.Scale(700, factor));
        MinimumSize = new Size(DpiHelper.Scale(940, factor), DpiHelper.Scale(620, factor));
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UITheme.LightBackground;
        Font = new Font("Segoe UI", 9f, FontStyle.Regular);

        // 1. TOP MODE BAR
        var pnlTop = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(76, factor),
            BackColor = UITheme.DarkNavy,
            Padding = new Padding(DpiHelper.Scale(16, factor), DpiHelper.Scale(10, factor), DpiHelper.Scale(16, factor), DpiHelper.Scale(10, factor))
        };

        var modeFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(38, factor),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent
        };

        _btnModeDirect = new ModernButton
        {
            Text = "⚡ Chế độ 1: Tính trực tiếp tại quầy (Bán lẻ)",
            IconChar = IconChar.Bolt,
            IconSize = 15,
            Size = new Size(DpiHelper.Scale(310, factor), DpiHelper.Scale(36, factor)),
            CornerRadius = 8,
            Font = new Font("Segoe UI Semibold", 9.2f, FontStyle.Bold),
            Margin = new Padding(0, 0, DpiHelper.Scale(10, factor), 0),
            UseMnemonic = false
        };
        _btnModeDirect.Click += (s, e) => { _isDirectMode = true; ApplyModeUI(); };

        _btnModeBill = new ModernButton
        {
            Text = "🧾 Chế độ 2: Tính theo Bill (Gộp đơn dùng sân)",
            IconChar = IconChar.FileInvoiceDollar,
            IconSize = 15,
            Size = new Size(DpiHelper.Scale(320, factor), DpiHelper.Scale(36, factor)),
            CornerRadius = 8,
            Font = new Font("Segoe UI Semibold", 9.2f, FontStyle.Bold),
            UseMnemonic = false
        };
        _btnModeBill.Click += (s, e) => { _isDirectMode = false; ApplyModeUI(); };

        modeFlow.Controls.AddRange(new Control[] { _btnModeDirect, _btnModeBill });

        _lblModeHint = new Label
        {
            Dock = DockStyle.Bottom,
            Height = DpiHelper.Scale(20, factor),
            ForeColor = UITheme.TextLight,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
            Text = "Chế độ Tính trực tiếp: Xuất hóa đơn bán lẻ ngay tại quầy, không cần gắn vào ca sân."
        };

        pnlTop.Controls.Add(modeFlow);
        pnlTop.Controls.Add(_lblModeHint);

        // 2. MAIN SPLIT BODY
        var pnlBody = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(DpiHelper.Scale(14, factor)),
            BackColor = UITheme.LightBackground
        };

        // LEFT: CATALOG
        var pnlLeft = new Panel
        {
            Dock = DockStyle.Left,
            Width = DpiHelper.Scale(520, factor),
            BackColor = Color.White,
            Padding = new Padding(DpiHelper.Scale(12, factor))
        };
        pnlLeft.Paint += DrawBorder;

        var lblCatalogTitle = new Label
        {
            Text = "🛒 DANH MỤC THỰC PHẨM & DỤNG CỤ TẠI QUẦY",
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(26, factor),
            Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
            ForeColor = UITheme.TextPrimary
        };

        var pnlFilter = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(42, factor),
            Padding = new Padding(0, DpiHelper.Scale(4, factor), 0, DpiHelper.Scale(4, factor))
        };

        _cboCategory = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(0, DpiHelper.Scale(4, factor)),
            Size = new Size(DpiHelper.Scale(195, factor), DpiHelper.Scale(30, factor)),
            Font = new Font("Segoe UI", 9f)
        };
        _cboCategory.Items.AddRange(new object[] { "Tất cả", "Thực phẩm & Đồ uống", "Dụng cụ thể thao" });
        _cboCategory.SelectedIndex = 0;
        _cboCategory.SelectedIndexChanged += (s, e) => ApplyProductFilter();

        _txtSearch = new SearchTextBox
        {
            PlaceholderText = "Tìm tên hoặc mã SP...",
            Location = new Point(DpiHelper.Scale(205, factor), DpiHelper.Scale(3, factor)),
            Size = new Size(DpiHelper.Scale(285, factor), DpiHelper.Scale(32, factor))
        };
        _txtSearch.TextChanged += (s, e) => ApplyProductFilter();
        pnlFilter.Controls.AddRange(new Control[] { _cboCategory, _txtSearch });

        _dgvProducts = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false
        };
        _dgvProducts.ColumnHeadersDefaultCellStyle.BackColor = UITheme.LightBackground;
        _dgvProducts.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 8.8f, FontStyle.Bold);
        _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Mã", FillWeight = 16 });
        _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sản phẩm", FillWeight = 38 });
        _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Loại", FillWeight = 24 });
        _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ĐVT", FillWeight = 12 });
        _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Giá bán", FillWeight = 18 });
        _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tồn", FillWeight = 12 });
        _dgvProducts.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) AddSelectedProductToCart(); };

        var pnlAddBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = DpiHelper.Scale(46, factor),
            Padding = new Padding(0, DpiHelper.Scale(8, factor), 0, 0)
        };

        var lblQty = new Label
        {
            Text = "Số lượng:",
            Location = new Point(0, DpiHelper.Scale(14, factor)),
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold)
        };

        _numQty = new NumericUpDown
        {
            Location = new Point(DpiHelper.Scale(75, factor), DpiHelper.Scale(10, factor)),
            Size = new Size(DpiHelper.Scale(75, factor), DpiHelper.Scale(30, factor)),
            Minimum = 1,
            Maximum = 100,
            Value = 1,
            Font = new Font("Segoe UI", 9.5f)
        };

        _btnAddToCart = new ModernButton
        {
            Text = "+ Thêm vào giỏ hàng",
            IconChar = IconChar.CartPlus,
            IconSize = 15,
            Location = new Point(DpiHelper.Scale(162, factor), DpiHelper.Scale(8, factor)),
            Size = new Size(DpiHelper.Scale(200, factor), DpiHelper.Scale(34, factor)),
            BackgroundColor = UITheme.NavySurface,
            HoverColor = UITheme.DarkNavy,
            ForeColor = Color.White,
            IconColor = Color.White
        };
        _btnAddToCart.Click += (s, e) => AddSelectedProductToCart();
        pnlAddBar.Controls.AddRange(new Control[] { lblQty, _numQty, _btnAddToCart });

        pnlLeft.Controls.Add(_dgvProducts);
        pnlLeft.Controls.Add(pnlFilter);
        pnlLeft.Controls.Add(lblCatalogTitle);
        pnlLeft.Controls.Add(pnlAddBar);

        // RIGHT: CART & BILLING
        var pnlRight = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(DpiHelper.Scale(12, factor), 0, 0, 0),
            BackColor = UITheme.LightBackground
        };

        var pnlRightCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(DpiHelper.Scale(12, factor))
        };
        pnlRightCard.Paint += DrawBorder;

        var lblCartTitle = new Label
        {
            Text = "🧺 GIỎ HÀNG ĐANG CHỌN",
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(26, factor),
            Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
            ForeColor = UITheme.TextPrimary
        };

        _dgvCart = new DataGridView
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(185, factor),
            BackgroundColor = UITheme.LightBackground,
            BorderStyle = BorderStyle.FixedSingle,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false
        };
        _dgvCart.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 8.8f, FontStyle.Bold);
        _dgvCart.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tên sản phẩm", FillWeight = 42 });
        _dgvCart.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ĐVT", FillWeight = 14 });
        _dgvCart.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "SL", FillWeight = 12 });
        _dgvCart.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Đơn giá", FillWeight = 20 });
        _dgvCart.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thành tiền", FillWeight = 22 });

        var pnlCartActions = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(38, factor),
            Padding = new Padding(0, DpiHelper.Scale(5, factor), 0, DpiHelper.Scale(5, factor))
        };

        _btnRemoveItem = new ModernButton
        {
            Text = "Xóa món chọn",
            IconChar = IconChar.TrashCan,
            IconSize = 13,
            Size = new Size(DpiHelper.Scale(125, factor), DpiHelper.Scale(28, factor)),
            Location = new Point(0, DpiHelper.Scale(5, factor)),
            BackgroundColor = ColorTranslator.FromHtml("#EF4444"),
            HoverColor = ColorTranslator.FromHtml("#DC2626"),
            ForeColor = Color.White,
            IconColor = Color.White
        };
        _btnRemoveItem.Click += (s, e) => RemoveSelectedCartItem();

        _btnClearCart = new ModernButton
        {
            Text = "Làm mới giỏ",
            IconChar = IconChar.RotateLeft,
            IconSize = 13,
            Size = new Size(DpiHelper.Scale(120, factor), DpiHelper.Scale(28, factor)),
            Location = new Point(DpiHelper.Scale(132, factor), DpiHelper.Scale(5, factor)),
            BackgroundColor = UITheme.LightBackground,
            HoverColor = UITheme.HoverBackground,
            ForeColor = UITheme.TextPrimary,
            BorderColor = UITheme.BorderColor,
            BorderSize = 1f
        };
        _btnClearCart.Click += (s, e) => { _cart.Clear(); RefreshCartGrid(); };
        pnlCartActions.Controls.AddRange(new Control[] { _btnRemoveItem, _btnClearCart });

        // MODE 1 OPTIONS PANEL
        _pnlDirectOptions = BuildDirectOptionsPanel(factor);
        // MODE 2 OPTIONS PANEL
        _pnlBillOptions = BuildBillOptionsPanel(factor);

        // SUMMARY + SUBMIT FOOTER
        var pnlFooter = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = DpiHelper.Scale(95, factor),
            BackColor = UITheme.LightBackground,
            Padding = new Padding(DpiHelper.Scale(10, factor))
        };
        pnlFooter.Paint += DrawBorder;

        _lblTotalSummary = new Label
        {
            Dock = DockStyle.Left,
            Width = DpiHelper.Scale(240, factor),
            Font = new Font("Segoe UI Semibold", 9.2f, FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            Text = "Tổng tiền: 0 VNĐ"
        };

        _btnSubmit = new ModernButton
        {
            Text = UserSession.Role.Equals("Customer", StringComparison.OrdinalIgnoreCase)
                ? "Xác Nhận Đặt Mua Đồ"
                : "💳 Thanh Toán Trực Tiếp & In Bill",
            IconChar = IconChar.Print,
            IconSize = 15,
            Dock = DockStyle.Right,
            Width = DpiHelper.Scale(235, factor),
            BackgroundColor = UITheme.PrimaryDark,
            HoverColor = ColorTranslator.FromHtml("#047857"),
            ForeColor = Color.White,
            IconColor = Color.White,
            Font = new Font("Segoe UI Semibold", 9.2f, FontStyle.Bold)
        };
        _btnSubmit.Click += async (s, e) => await SubmitCounterActionAsync();

        pnlFooter.Controls.Add(_lblTotalSummary);
        pnlFooter.Controls.Add(_btnSubmit);

        var pnlModeHost = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(0, DpiHelper.Scale(6, factor), 0, DpiHelper.Scale(6, factor))
        };
        _pnlDirectOptions.Dock = DockStyle.Top;
        _pnlBillOptions.Dock = DockStyle.Top;
        pnlModeHost.Controls.Add(_pnlDirectOptions);
        pnlModeHost.Controls.Add(_pnlBillOptions);

        pnlRightCard.Controls.Add(pnlModeHost);
        pnlRightCard.Controls.Add(pnlCartActions);
        pnlRightCard.Controls.Add(_dgvCart);
        pnlRightCard.Controls.Add(lblCartTitle);
        pnlRightCard.Controls.Add(pnlFooter);

        pnlRight.Controls.Add(pnlRightCard);
        pnlBody.Controls.Add(pnlRight);
        pnlBody.Controls.Add(pnlLeft);

        Controls.Add(pnlBody);
        Controls.Add(pnlTop);
    }

    private Panel BuildDirectOptionsPanel(float factor)
    {
        var pnl = new Panel
        {
            Height = DpiHelper.Scale(195, factor),
            BackColor = UITheme.LightBackground,
            Padding = new Padding(DpiHelper.Scale(10, factor))
        };
        pnl.Paint += DrawBorder;

        int col2 = DpiHelper.Scale(245, factor);

        pnl.Controls.Add(new Label { Text = "Tên khách (tùy chọn):", Location = new Point(10, 10), AutoSize = true, Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold) });
        _txtCustomerName = new TextBox { Location = new Point(10, 30), Width = DpiHelper.Scale(220, factor), PlaceholderText = "Khách mua lẻ tại quầy" };

        pnl.Controls.Add(new Label { Text = "SĐT khách (tùy chọn):", Location = new Point(col2, 10), AutoSize = true, Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold) });
        _txtCustomerPhone = new TextBox { Location = new Point(col2, 30), Width = DpiHelper.Scale(210, factor), PlaceholderText = "09..." };

        pnl.Controls.Add(new Label { Text = "Phương thức thanh toán:", Location = new Point(10, 62), AutoSize = true, Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold) });
        _cboPaymentMethod = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(10, 82), Width = DpiHelper.Scale(220, factor) };
        _cboPaymentMethod.Items.AddRange(new object[] { "Tiền mặt (Cash)", "Chuyển khoản VietQR" });
        _cboPaymentMethod.SelectedIndex = 0;
        _cboPaymentMethod.SelectedIndexChanged += (s, e) => UpdateCalculation();

        bool isCust = UserSession.Role.Equals("Customer", StringComparison.OrdinalIgnoreCase);
        var lblDiscount = new Label { Text = "Giảm giá (VNĐ):", Location = new Point(col2, 62), AutoSize = true, Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold), Visible = !isCust };
        pnl.Controls.Add(lblDiscount);
        _txtDiscount = new TextBox { Location = new Point(col2, 82), Width = DpiHelper.Scale(210, factor), Text = "0", Visible = !isCust };
        _txtDiscount.TextChanged += (s, e) => UpdateCalculation();

        var lblCashGiven = new Label { Text = "Tiền khách đưa (VNĐ):", Location = new Point(10, 116), AutoSize = true, Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold), Visible = !isCust };
        pnl.Controls.Add(lblCashGiven);
        _txtCashGiven = new TextBox { Location = new Point(10, 136), Width = DpiHelper.Scale(220, factor), Text = "0", Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold), Visible = !isCust };
        _txtCashGiven.TextChanged += (s, e) => UpdateCashReturnOnly();

        _lblCashReturn = new Label
        {
            Text = "Tiền thối lại: 0 VNĐ",
            Location = new Point(col2, 139),
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
            ForeColor = UITheme.PrimaryDark,
            Visible = !isCust
        };

        pnl.Controls.AddRange(new Control[] { _txtCustomerName, _txtCustomerPhone, _cboPaymentMethod, _txtDiscount, _txtCashGiven, _lblCashReturn });
        return pnl;
    }

    private Panel BuildBillOptionsPanel(float factor)
    {
        var pnl = new Panel
        {
            Height = DpiHelper.Scale(195, factor),
            BackColor = UITheme.LightBackground,
            Padding = new Padding(DpiHelper.Scale(10, factor))
        };
        pnl.Paint += DrawBorder;

        var lbl = new Label
        {
            Text = "Chọn đơn ca sân để gộp thực phẩm / dụng cụ vào Bill:",
            Location = new Point(10, 10),
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 8.8f, FontStyle.Bold)
        };

        _cboBookings = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(10, 34),
            Width = DpiHelper.Scale(445, factor),
            Font = new Font("Segoe UI", 9f)
        };
        _cboBookings.SelectedIndexChanged += async (s, e) => await LoadSelectedBookingProductsAsync();

        _lblExistingBillItems = new Label
        {
            Text = "Các món đã gộp vào bill này: (Chưa có)",
            Location = new Point(10, 70),
            Size = new Size(DpiHelper.Scale(445, factor), DpiHelper.Scale(110, factor)),
            Font = new Font("Segoe UI", 8.6f),
            ForeColor = UITheme.TextSecondary
        };

        pnl.Controls.AddRange(new Control[] { lbl, _cboBookings, _lblExistingBillItems });
        return pnl;
    }

    private void ApplyModeUI()
    {
        _btnModeDirect.BackgroundColor = _isDirectMode ? UITheme.Primary : UITheme.NavySurface;
        _btnModeDirect.ForeColor = Color.White;
        _btnModeDirect.IconColor = Color.White;

        _btnModeBill.BackgroundColor = !_isDirectMode ? UITheme.Primary : UITheme.NavySurface;
        _btnModeBill.ForeColor = Color.White;
        _btnModeBill.IconColor = Color.White;

        _pnlDirectOptions.Visible = _isDirectMode;
        _pnlBillOptions.Visible = !_isDirectMode;

        if (_isDirectMode)
        {
            _lblModeHint.Text = "Chế độ 1 (Tính trực tiếp): Bán lẻ trực tiếp tại quầy, xuất hóa đơn ngay và không cần gắn với đơn đặt sân.";
            _btnSubmit.Text = UserSession.Role.Equals("Customer", StringComparison.OrdinalIgnoreCase)
                ? "Xác Nhận Đặt Mua Đồ"
                : "💳 Thanh Toán Trực Tiếp & In Bill";
            _btnSubmit.Enabled = _cart.Count > 0;
        }
        else
        {
            _lblModeHint.Text = "Chế độ 2 (Tính theo Bill): Gộp thực phẩm / dụng cụ vào hóa đơn của ca sân để khách tất toán chung khi trả sân.";
            _btnSubmit.Text = "🧾 Gộp Vào Bill Đơn Sân";
            _btnSubmit.Enabled = _cart.Count > 0 && _activeBookings.Count > 0;
            _ = LoadSelectedBookingProductsAsync();
        }

        UpdateCalculation();
    }

    private void PopulateBookingDropdown(CourtTimeSlotCellDto? preselectCell)
    {
        _cboBookings.Items.Clear();
        int preselectIdx = -1;
        for (int i = 0; i < _activeBookings.Count; i++)
        {
            var (row, cell) = _activeBookings[i];
            string code = cell.BookingCode ?? $"BK-{cell.BookingId ?? 0}";
            string cust = cell.CustomerName ?? "Khách";
            _cboBookings.Items.Add($"[{code}] {row.CourtName} • Ca #{cell.TimeSlotId} - {cust}");
            if (preselectCell != null && ReferenceEquals(cell, preselectCell))
                preselectIdx = i;
        }

        if (_cboBookings.Items.Count == 0)
        {
            _cboBookings.Items.Add("Không có ca sân đang hoạt động để gộp bill");
            _cboBookings.SelectedIndex = 0;
            _cboBookings.Enabled = false;
        }
        else
        {
            _cboBookings.Enabled = true;
            _cboBookings.SelectedIndex = preselectIdx >= 0 ? preselectIdx : 0;
        }
    }

    private async Task LoadProductsFromApiAsync()
    {
        try
        {
            var list = await PosApiService.GetCounterProductsAsync(UserSession.BranchId);
            if (IsDisposed || Disposing) return;
            if (list != null && list.Count > 0)
            {
                _allProducts = list;
                ApplyProductFilter();
            }
        }
        catch
        {
            // Giữ dữ liệu fallback khi backend offline
        }
    }

    private void LoadFallbackProducts()
    {
        _allProducts = new List<CounterProductDto>
        {
            new() { Id = 1, Code = "TP-001", Name = "Nước suối Aquafina 500ml", Category = "Thực phẩm & Đồ uống", Unit = "Chai", Price = 10000m, StockQuantity = 120 },
            new() { Id = 2, Code = "TP-002", Name = "Nước tăng lực RedBull", Category = "Thực phẩm & Đồ uống", Unit = "Lon", Price = 20000m, StockQuantity = 80 },
            new() { Id = 3, Code = "TP-003", Name = "Nước bù khoáng Revive", Category = "Thực phẩm & Đồ uống", Unit = "Chai", Price = 15000m, StockQuantity = 95 },
            new() { Id = 4, Code = "TP-005", Name = "Bánh mì sandwich năng lượng", Category = "Thực phẩm & Đồ uống", Unit = "Phần", Price = 25000m, StockQuantity = 40 },
            new() { Id = 5, Code = "TP-006", Name = "Thanh Protein Bar bổ sung", Category = "Thực phẩm & Đồ uống", Unit = "Thanh", Price = 35000m, StockQuantity = 50 },
            new() { Id = 6, Code = "DC-001", Name = "Quấn cán vợt Yonex", Category = "Dụng cụ thể thao", Unit = "Cuộn", Price = 25000m, StockQuantity = 60 },
            new() { Id = 7, Code = "DC-002", Name = "Ống cầu lông Hải Yến (12 quả)", Category = "Dụng cụ thể thao", Unit = "Ống", Price = 240000m, StockQuantity = 30 },
            new() { Id = 8, Code = "DC-003", Name = "Thuê vợt cầu lông / Pickleball", Category = "Dụng cụ thể thao", Unit = "Cây", Price = 40000m, StockQuantity = 20 },
            new() { Id = 9, Code = "DC-005", Name = "Tất thể thao chống trượt", Category = "Dụng cụ thể thao", Unit = "Đôi", Price = 45000m, StockQuantity = 40 }
        };
        ApplyProductFilter();
    }

    private void ApplyProductFilter()
    {
        string cat = _cboCategory?.SelectedItem?.ToString() ?? "Tất cả";
        string keyword = _txtSearch?.Text?.Trim() ?? string.Empty;

        _filteredProducts = _allProducts
            .Where(p => cat == "Tất cả" || string.Equals(p.Category, cat, StringComparison.OrdinalIgnoreCase))
            .Where(p => string.IsNullOrEmpty(keyword) ||
                        p.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                        p.Code.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            .ToList();

        _dgvProducts.Rows.Clear();
        foreach (var p in _filteredProducts)
        {
            _dgvProducts.Rows.Add(p.Code, p.Name, p.Category, p.Unit, p.Price.ToString("N0"), p.StockQuantity);
        }
    }

    private void AddSelectedProductToCart()
    {
        if (_dgvProducts.SelectedRows.Count == 0) return;
        int idx = _dgvProducts.SelectedRows[0].Index;
        if (idx < 0 || idx >= _filteredProducts.Count) return;

        var product = _filteredProducts[idx];
        int qty = (int)_numQty.Value;

        int existingIdx = _cart.FindIndex(c => c.Product.Id == product.Id);
        int totalRequested = qty + (existingIdx >= 0 ? _cart[existingIdx].Quantity : 0);
        if (totalRequested > product.StockQuantity)
        {
            MessageBox.Show($"Số lượng vượt quá tồn kho ({product.StockQuantity} {product.Unit}).", "Hết hàng trong kho", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (existingIdx >= 0)
            _cart[existingIdx] = (product, totalRequested);
        else
            _cart.Add((product, qty));

        RefreshCartGrid();
    }

    private void RemoveSelectedCartItem()
    {
        if (_dgvCart.SelectedRows.Count == 0) return;
        int idx = _dgvCart.SelectedRows[0].Index;
        if (idx >= 0 && idx < _cart.Count)
        {
            _cart.RemoveAt(idx);
            RefreshCartGrid();
        }
    }

    private void RefreshCartGrid()
    {
        _dgvCart.Rows.Clear();
        foreach (var (p, qty) in _cart)
        {
            _dgvCart.Rows.Add(p.Name, p.Unit, qty, p.Price.ToString("N0"), (p.Price * qty).ToString("N0"));
        }

        _btnSubmit.Enabled = _isDirectMode
            ? _cart.Count > 0
            : (_cart.Count > 0 && _activeBookings.Count > 0);

        UpdateCalculation();
    }

    private void UpdateCalculation()
    {
        decimal subtotal = _cart.Sum(c => c.Product.Price * c.Quantity);
        decimal discount = 0m;
        if (_isDirectMode && decimal.TryParse(_txtDiscount.Text.Replace(",", "").Replace(".", "").Trim(), out var parsedDisc))
            discount = Math.Max(0, parsedDisc);

        decimal finalTotal = Math.Max(0, subtotal - discount);
        _lblTotalSummary.Text = _isDirectMode
            ? $"Tạm tính: {subtotal:N0} đ\nTHỰC THU: {finalTotal:N0} VNĐ"
            : $"Thực phẩm / Dụng cụ gộp bill:\n+{subtotal:N0} VNĐ";

        if (_isDirectMode && _cboPaymentMethod != null && _cboPaymentMethod.SelectedIndex == 1 && !_isUpdatingCash)
        {
            _isUpdatingCash = true;
            _txtCashGiven.Text = finalTotal.ToString("N0");
            _txtCashGiven.Enabled = false;
            _isUpdatingCash = false;
        }
        else if (_txtCashGiven != null)
        {
            _txtCashGiven.Enabled = true;
        }

        UpdateCashReturnOnly();
    }

    private void UpdateCashReturnOnly()
    {
        if (!_isDirectMode || _txtCashGiven == null || _lblCashReturn == null) return;
        decimal subtotal = _cart.Sum(c => c.Product.Price * c.Quantity);
        decimal.TryParse(_txtDiscount.Text.Replace(",", "").Replace(".", "").Trim(), out decimal discount);
        decimal finalTotal = Math.Max(0, subtotal - Math.Max(0, discount));

        if (decimal.TryParse(_txtCashGiven.Text.Replace(",", "").Replace(".", "").Trim(), out decimal cashGiven))
        {
            decimal change = Math.Max(0, cashGiven - finalTotal);
            _lblCashReturn.Text = $"Tiền thối lại: {change:N0} VNĐ";
        }
        else
        {
            _lblCashReturn.Text = "Tiền thối lại: 0 VNĐ";
        }
    }

    private async Task LoadSelectedBookingProductsAsync()
    {
        if (_activeBookings.Count == 0 || _cboBookings.SelectedIndex < 0 || _cboBookings.SelectedIndex >= _activeBookings.Count)
        {
            _lblExistingBillItems.Text = "Các món đã gộp vào bill này: (Chưa chọn ca sân)";
            return;
        }

        int? bookingId = _activeBookings[_cboBookings.SelectedIndex].Cell.BookingId;
        if (!bookingId.HasValue || bookingId.Value <= 0)
        {
            _lblExistingBillItems.Text = "Các món đã gộp vào bill này: (Chưa có)";
            return;
        }

        try
        {
            var items = await PosApiService.GetBookingProductsAsync(bookingId.Value);
            if (IsDisposed || Disposing) return;
            if (items.Count == 0)
            {
                _lblExistingBillItems.Text = "Các món đã gộp vào bill này: (Chưa có món nào)";
            }
            else
            {
                decimal sum = items.Sum(i => i.Amount);
                var lines = items.Select(i => $"• {i.ProductName} x{i.Quantity} ({i.Amount:N0}đ)");
                _lblExistingBillItems.Text = $"Đã gộp sẵn ({sum:N0}đ):\n" + string.Join("\n", lines.Take(5));
            }
        }
        catch
        {
            _lblExistingBillItems.Text = "Các món đã gộp vào bill này: (Không tải được từ server)";
        }
    }

    private async Task SubmitCounterActionAsync()
    {
        if (_cart.Count == 0) return;
        _btnSubmit.Enabled = false;
        Cursor = Cursors.WaitCursor;

        try
        {
            if (_isDirectMode)
            {
                decimal subtotal = _cart.Sum(c => c.Product.Price * c.Quantity);
                decimal.TryParse(_txtDiscount.Text.Replace(",", "").Replace(".", "").Trim(), out decimal discount);
                decimal finalTotal = Math.Max(0, subtotal - Math.Max(0, discount));
                decimal.TryParse(_txtCashGiven.Text.Replace(",", "").Replace(".", "").Trim(), out decimal cashGiven);
                var payMethod = _cboPaymentMethod.SelectedIndex == 0 ? PaymentMethod.Cash : PaymentMethod.Transfer;

                if (payMethod == PaymentMethod.Cash && cashGiven < finalTotal)
                {
                    MessageBox.Show($"Tiền khách đưa ({cashGiven:N0} đ) chưa đủ để thanh toán ({finalTotal:N0} đ).", "Thiếu tiền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string custName = string.IsNullOrWhiteSpace(_txtCustomerName.Text) ? "Khách mua lẻ tại quầy" : _txtCustomerName.Text.Trim();
                if (payMethod == PaymentMethod.Transfer && finalTotal > 0)
                {
                    using var qrDlg = new QrPaymentConfirmDialog(finalTotal, $"POS-{DateTime.Now:HHmmss}", custName);
                    if (qrDlg.ShowDialog(this) != DialogResult.OK) return;
                }

                var req = new CounterDirectSaleRequest
                {
                    BranchId = UserSession.BranchId,
                    PerformerName = UserSession.FullName,
                    CustomerName = custName,
                    CustomerPhone = _txtCustomerPhone.Text.Trim(),
                    PaymentMethod = payMethod,
                    CashGiven = payMethod == PaymentMethod.Cash ? cashGiven : finalTotal,
                    DiscountAmount = Math.Max(0, discount),
                    Notes = "Bán hàng trực tiếp tại quầy POS",
                    Items = _cart.Select(c => new CounterSaleItemRequest { CounterProductId = c.Product.Id, Quantity = c.Quantity }).ToList()
                };

                var res = await PosApiService.ProcessDirectCounterSaleAsync(req);
                HasDataChanged = true;

                using var preview = new InvoicePreviewDialog(res.Invoice);
                preview.ShowDialog(this);

                _cart.Clear();
                RefreshCartGrid();
                await LoadProductsFromApiAsync();
            }
            else
            {
                if (_activeBookings.Count == 0 || _cboBookings.SelectedIndex < 0) return;
                var entry = _activeBookings[_cboBookings.SelectedIndex];
                if (!entry.Cell.BookingId.HasValue || entry.Cell.BookingId.Value <= 0)
                {
                    MessageBox.Show("Ca sân này chưa có BookingId hợp lệ để gộp bill.", "Lỗi đơn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var req = new AttachProductsToBookingRequest
                {
                    BookingId = entry.Cell.BookingId.Value,
                    PerformerName = UserSession.FullName,
                    Items = _cart.Select(c => new CounterSaleItemRequest { CounterProductId = c.Product.Id, Quantity = c.Quantity }).ToList()
                };

                var updated = await PosApiService.AttachProductsToBookingAsync(req);
                HasDataChanged = true;

                decimal added = _cart.Sum(c => c.Product.Price * c.Quantity);
                MessageBox.Show($"Đã gộp thành công +{added:N0} đ vào bill đơn {entry.Cell.BookingCode ?? $"#{req.BookingId}"}!\nTổng số món trong bill: {updated.Count}.",
                    "Gộp Bill Thành Công", MessageBoxButtons.OK, MessageBoxIcon.Information);

                _cart.Clear();
                RefreshCartGrid();
                await LoadProductsFromApiAsync();
                await LoadSelectedBookingProductsAsync();
            }
        }
        catch (ApiException ex)
        {
            MessageBox.Show(ex.Message, "Lỗi thao tác POS", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể kết nối máy chủ: {ex.Message}", "Lỗi kết nối", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            Cursor = Cursors.Default;
            _btnSubmit.Enabled = _isDirectMode ? _cart.Count > 0 : (_cart.Count > 0 && _activeBookings.Count > 0);
        }
    }

    private void DrawBorder(object? sender, PaintEventArgs e)
    {
        if (sender is Control c)
        {
            using var pen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, c.Width - 1, c.Height - 1);
        }
    }
}
