using System.Drawing;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.WinForms.Controls.Buttons;
using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Services.Endpoints;
using BTLtruc_quan.WinForms.Services.Network;
using FontAwesome.Sharp;

namespace BTLtruc_quan.WinForms.Controls.Views;

/// <summary>
/// View Tra cứu Nhật ký Kiểm toán hệ thống (BTL-18 UI)
/// </summary>
public class AuditLogView : UserControl
{
    private ComboBox _cboAction = null!;
    private DataGridView _dgvLogs = null!;
    private Label _lblStatus = null!;

    public AuditLogView()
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

        var filterBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(52, factor),
            BackColor = Color.White,
            Padding = new Padding(pad, DpiHelper.Scale(8, factor), pad, DpiHelper.Scale(8, factor))
        };

        var lblTitle = new Label
        {
            Text = "Nhật ký Audit Log:",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = UITheme.DarkNavy,
            AutoSize = true,
            Location = new Point(pad, DpiHelper.Scale(14, factor))
        };

        _cboAction = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 9.5f),
            Width = DpiHelper.Scale(180, factor),
            Location = new Point(DpiHelper.Scale(175, factor), DpiHelper.Scale(11, factor))
        };
        _cboAction.Items.AddRange(new object[] { "Tất cả", "CheckIn", "Checkout", "CancelBooking", "ChangeCourt", "UpdatePrice" });
        _cboAction.SelectedIndex = 0;
        _cboAction.SelectedIndexChanged += async (_, _) => await LoadLogsAsync();

        _lblStatus = new Label
        {
            Text = "Sẵn sàng",
            ForeColor = UITheme.TextSecondary,
            Font = new Font("Segoe UI", 8.5f),
            AutoSize = true,
            Location = new Point(DpiHelper.Scale(375, factor), DpiHelper.Scale(16, factor))
        };

        var btnRefresh = new ModernButton
        {
            Text = " Tra cứu",
            IconChar = IconChar.MagnifyingGlass,
            IconColor = Color.White,
            BackgroundColor = UITheme.DarkNavy,
            HoverColor = UITheme.NavySurface,
            Size = new Size(DpiHelper.Scale(120, factor), DpiHelper.Scale(34, factor)),
            Dock = DockStyle.Right,
            CornerRadius = 6,
            Cursor = Cursors.Hand
        };
        btnRefresh.Click += async (_, _) => await LoadLogsAsync();

        filterBar.Controls.AddRange(new Control[] { lblTitle, _cboAction, _lblStatus, btnRefresh });

        _dgvLogs = new DataGridView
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
        _dgvLogs.Columns.Add("Time", "Thời gian");
        _dgvLogs.Columns.Add("Actor", "Người thực hiện");
        _dgvLogs.Columns.Add("Action", "Hành động");
        _dgvLogs.Columns.Add("Entity", "Đối tượng");
        _dgvLogs.Columns.Add("Details", "Chi tiết");

        Controls.Add(_dgvLogs);
        Controls.Add(filterBar);
    }

    public async Task LoadLogsAsync()
    {
        var selectedAction = _cboAction.SelectedIndex <= 0 ? null : _cboAction.SelectedItem?.ToString();
        var filter = new AuditLogFilterRequest
        {
            BranchId = UserSession.BranchId > 0 ? UserSession.BranchId : 1,
            Action = selectedAction,
            PageIndex = 1,
            PageSize = 50
        };

        _lblStatus.Text = "Đang tải...";
        try
        {
            var logs = await AuditLogApiService.GetLogsAsync(filter);
            PopulateLogs(logs);
            _lblStatus.Text = $"Hiển thị {logs.Count} bản ghi";
        }
        catch
        {
            PopulateLogs(new List<AuditLogDto>
            {
                new()
                {
                    CreatedAt = DateTime.Now.AddMinutes(-15),
                    PerformerName = UserSession.FullName,
                    Action = "CHECKIN",
                    EntityName = "Booking",
                    EntityId = "101",
                    NewValue = "Check-in thành công tại quầy"
                }
            });
            _lblStatus.Text = "Chế độ Offline (nhật ký mẫu)";
        }
    }

    private void PopulateLogs(List<AuditLogDto> logs)
    {
        _dgvLogs.Rows.Clear();
        foreach (var log in logs)
        {
            _dgvLogs.Rows.Add(
                log.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"),
                log.PerformerName,
                log.Action,
                $"{log.EntityName} #{log.EntityId}",
                log.NewValue ?? log.Notes ?? string.Empty);
        }
    }
}
