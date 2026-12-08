using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Controls.Views;

namespace BTLtruc_quan.WinForms.Forms;

public partial class MainForm : Form
{
    private BranchManagementView? _branchManagementView;
    private AuditLogView? _auditLogView;

    private void BuildSettingsPage(float factor)
    {
        _pnlSettingsView = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.LightBackground,
            Padding = new Padding(DpiHelper.Scale(16, factor))
        };

        var adminTabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 10f)
        };

        _branchManagementView = new BranchManagementView();
        var tabBranch = new TabPage("Quản trị Chi nhánh & Bảng giá");
        tabBranch.Controls.Add(_branchManagementView);

        _auditLogView = new AuditLogView();
        var tabAudit = new TabPage("Nhật ký Audit Log");
        tabAudit.Controls.Add(_auditLogView);

        adminTabs.TabPages.AddRange(new[] { tabBranch, tabAudit });
        _pnlSettingsView.Controls.Add(adminTabs);
    }

    private async Task LoadAdminViewsAsync()
    {
        if (_branchManagementView != null)
        {
            await _branchManagementView.LoadDataAsync();
        }
        if (_auditLogView != null)
        {
            await _auditLogView.LoadLogsAsync();
        }
    }
}
