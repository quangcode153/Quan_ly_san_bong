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
    private Label _lblStatus = null!;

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
            Height = DpiHelper.Scale(60, factor),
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
            Dock = DockStyle.Right,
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
            Dock = DockStyle.Right,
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
            Dock = DockStyle.Right,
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
            Dock = DockStyle.Right,
            Margin = new Padding(0, 0, DpiHelper.Scale(8, factor), 0),
            CornerRadius = 6,
            Cursor = Cursors.Hand,
            Visible = Forms.MainForm.IsAdminRole(UserSession.Role)
        };
        btnToggleMaintenance.Click += (_, _) =>
        {
            if (_dgvCourts.SelectedRows.Count == 0)
            {
                MessageBox.Show("Vui lòng chọn một sân trong bảng Danh sách Sân.", "Chưa chọn sân", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var row = _dgvCourts.SelectedRows[0];
            string courtName = row.Cells[1].Value?.ToString() ?? "Sân";
            string currentStatus = row.Cells[3].Value?.ToString() ?? "Active";
            string nextStatus = currentStatus.Equals("Maintenance", StringComparison.OrdinalIgnoreCase) ? "Active" : "Maintenance";
            row.Cells[3].Value = nextStatus;
            _lblStatus.Text = $"Đã chuyển trạng thái '{courtName}' sang {nextStatus}.";
        };

        var btnReload = new ModernButton
        {
            Text = " Tải lại dữ liệu",
            IconChar = IconChar.Rotate,
            IconColor = Color.White,
            BackgroundColor = UITheme.Primary,
            HoverColor = UITheme.PrimaryDark,
            Size = new Size(DpiHelper.Scale(145, factor), DpiHelper.Scale(34, factor)),
            Dock = DockStyle.Right,
            CornerRadius = 6,
            Cursor = Cursors.Hand
        };
        btnReload.Click += async (_, _) => await LoadDataAsync();

        _lblStatus = new Label
        {
            Text = "Sẵn sàng",
            ForeColor = UITheme.TextSecondary,
            Font = new Font("Segoe UI", 8.5f),
            AutoSize = false,
            AutoEllipsis = true,
            Height = DpiHelper.Scale(20, factor),
            Width = DpiHelper.Scale(360, factor),
            Location = new Point(pad, DpiHelper.Scale(36, factor))
        };

        var actionsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, DpiHelper.Scale(4, factor), 0, 0)
        };
        actionsFlow.Controls.AddRange(new Control[]
        {
            btnToggleMaintenance, btnAddCourt, btnUpdatePrice, btnUpdateStock, btnReload
        });

        topBar.Controls.AddRange(new Control[]
        {
            lblTitle, _lblStatus, actionsFlow
        });

        _tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5f)
        };

        void UpdateTabActionButtons()
        {
            bool isAdminOrManager = Forms.MainForm.IsAdminRole(UserSession.Role);
            bool isSuperAdmin = Forms.MainForm.IsSuperAdminRole(UserSession.Role);
            int idx = _tabs.SelectedIndex;

            btnToggleMaintenance.Visible = isAdminOrManager && idx == 0;
            btnAddCourt.Visible = isSuperAdmin && idx == 0;
            btnUpdatePrice.Visible = isAdminOrManager && idx == 1;
            btnUpdateStock.Visible = isAdminOrManager && idx == 2;
            btnReload.Visible = true;
        }
        _tabs.SelectedIndexChanged += (_, _) => UpdateTabActionButtons();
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

        _tabs.TabPages.AddRange(new[] { tabCourts, tabPrices, tabServices });

        Controls.Add(_tabs);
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
        int branchId = UserSession.BranchId > 0 ? UserSession.BranchId : 1;
        _lblStatus.Text = "Đang tải dữ liệu...";

        try
        {
            var courts = await BranchAdminApiService.GetCourtsAsync(branchId);
            PopulateCourts(courts);

            var prices = await BranchAdminApiService.GetPriceRulesAsync(branchId);
            PopulatePrices(prices);

            var services = await BranchAdminApiService.GetServicesAsync(branchId);
            PopulateServices(services);

            _lblStatus.Text = $"Đã đồng bộ từ máy chủ lúc {DateTime.Now:HH:mm:ss}";
        }
        catch (Services.Network.ApiException ex)
        {
            _dgvCourts.Rows.Clear();
            _dgvPrices.Rows.Clear();
            _dgvServices.Rows.Clear();
            _lblStatus.Text = $"⚠️ Không thể tải dữ liệu quản trị từ máy chủ (HTTP {ex.StatusCode}). Vui lòng kiểm tra Backend.";
        }
        catch
        {
            _dgvCourts.Rows.Clear();
            _dgvPrices.Rows.Clear();
            _dgvServices.Rows.Clear();
            _lblStatus.Text = "⚠️ Không thể kết nối máy chủ WebApi. Vui lòng kiểm tra Backend.";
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
}
