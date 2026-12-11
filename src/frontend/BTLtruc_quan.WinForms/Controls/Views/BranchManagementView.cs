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
            AutoSize = true,
            Location = new Point(DpiHelper.Scale(340, factor), DpiHelper.Scale(16, factor))
        };

        topBar.Controls.AddRange(new Control[] { lblTitle, _lblStatus, btnToggleMaintenance, btnReload });

        _tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5f)
        };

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
        return new DataGridView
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
}
