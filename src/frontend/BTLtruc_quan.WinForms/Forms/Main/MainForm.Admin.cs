using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Controls.Views;

namespace BTLtruc_quan.WinForms.Forms;

public partial class MainForm : Form
{
    private BranchManagementView? _branchManagementView;
    private AuditLogView? _auditLogView;
    private TabControl? _adminTabs;
    private TabPage? _tabAudit;

    private void BuildSettingsPage(float factor)
    {
        _pnlSettingsView = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.LightBackground,
            Padding = new Padding(DpiHelper.Scale(16, factor))
        };

        _adminTabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 10f)
        };

        _branchManagementView = new BranchManagementView();
        var tabBranch = new TabPage("Quản trị Chi nhánh & Bảng giá");
        tabBranch.Controls.Add(_branchManagementView);

        _auditLogView = new AuditLogView();
        _tabAudit = new TabPage("Nhật ký Audit Log");
        _tabAudit.Controls.Add(_auditLogView);

        _adminTabs.TabPages.AddRange(new[] { tabBranch, _tabAudit });
        _pnlSettingsView.Controls.Add(_adminTabs);
    }

    private void ApplyAdminRoleVisibility()
    {
        if (_adminTabs == null || _tabAudit == null) return;

        bool isSuperAdmin = IsSuperAdminRole(Services.Network.UserSession.Role);
        if (isSuperAdmin && !_adminTabs.TabPages.Contains(_tabAudit))
        {
            _adminTabs.TabPages.Add(_tabAudit);
        }
        else if (!isSuperAdmin && _adminTabs.TabPages.Contains(_tabAudit))
        {
            _adminTabs.TabPages.Remove(_tabAudit);
        }
    }

    private async Task LoadAdminViewsAsync()
    {
        if (_branchManagementView != null)
        {
            await _branchManagementView.LoadDataAsync();
        }
        if (_auditLogView != null && IsSuperAdminRole(Services.Network.UserSession.Role))
        {
            await _auditLogView.LoadLogsAsync();
        }
    }
}
