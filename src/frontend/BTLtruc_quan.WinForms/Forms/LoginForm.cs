using System.Drawing;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.WinForms.Controls.Buttons;
using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Services.Endpoints;
using BTLtruc_quan.WinForms.Services.Network;
using FontAwesome.Sharp;

namespace BTLtruc_quan.WinForms.Forms;

/// <summary>
/// Form Đăng nhập hệ thống SportChain Manager hỗ trợ JWT RBAC 4 vai trò và chế độ Demo Offline (BTL-15)
/// </summary>
public class LoginForm : Form
{
    private TextBox _txtUsername = null!;
    private TextBox _txtPassword = null!;
    private CheckBox _chkShowPassword = null!;
    private ComboBox _cboDemoRole = null!;
    private Label _lblError = null!;
    private ModernButton _btnLogin = null!;
    private ModernButton _btnDemoLogin = null!;

    public LoginForm()
    {
        InitializeForm();
        BuildLayout();
    }

    private void InitializeForm()
    {
        Text = "SportChain Manager — Đăng nhập hệ thống";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UITheme.LightBackground;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.Dpi;

        float factor = DpiHelper.GetScaleFactor(this);
        ClientSize = new Size(DpiHelper.Scale(460, factor), DpiHelper.Scale(520, factor));
    }

    private void BuildLayout()
    {
        float factor = DpiHelper.GetScaleFactor(this);
        int pad = DpiHelper.Scale(28, factor);

        // Header banner
        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(118, factor),
            BackColor = UITheme.DarkNavy,
            Padding = new Padding(pad, DpiHelper.Scale(22, factor), pad, DpiHelper.Scale(16, factor))
        };

        var lblBrand = new Label
        {
            Text = "SPORTCHAIN MANAGER",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(pad, DpiHelper.Scale(26, factor))
        };
        var lblSub = new Label
        {
            Text = "Hệ thống quản lý chuỗi sân thể thao • Đăng nhập phân quyền",
            ForeColor = UITheme.TextMuted,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            AutoSize = true,
            Location = new Point(pad, DpiHelper.Scale(62, factor))
        };
        pnlHeader.Controls.AddRange(new Control[] { lblBrand, lblSub });
        Controls.Add(pnlHeader);

        int y = DpiHelper.Scale(138, factor);
        int fieldWidth = ClientSize.Width - pad * 2;

        var lblUser = new Label
        {
            Text = "Email hoặc Số điện thoại",
            ForeColor = UITheme.TextPrimary,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(pad, y)
        };
        y += DpiHelper.Scale(24, factor);

        _txtUsername = new TextBox
        {
            Font = new Font("Segoe UI", 10.5f),
            Location = new Point(pad, y),
            Width = fieldWidth,
            PlaceholderText = "admin@sportchain.vn hoặc 09xxxxxxxx"
        };
        y += DpiHelper.Scale(40, factor);

        var lblPass = new Label
        {
            Text = "Mật khẩu",
            ForeColor = UITheme.TextPrimary,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(pad, y)
        };
        y += DpiHelper.Scale(24, factor);

        _txtPassword = new TextBox
        {
            Font = new Font("Segoe UI", 10.5f),
            Location = new Point(pad, y),
            Width = fieldWidth,
            UseSystemPasswordChar = true,
            PlaceholderText = "Nhập mật khẩu..."
        };
        y += DpiHelper.Scale(32, factor);

        _chkShowPassword = new CheckBox
        {
            Text = "Hiển thị mật khẩu",
            ForeColor = UITheme.TextSecondary,
            Font = new Font("Segoe UI", 9f),
            AutoSize = true,
            Location = new Point(pad, y)
        };
        _chkShowPassword.CheckedChanged += (_, _) =>
        {
            _txtPassword.UseSystemPasswordChar = !_chkShowPassword.Checked;
        };
        y += DpiHelper.Scale(28, factor);

        _lblError = new Label
        {
            Text = string.Empty,
            ForeColor = ColorTranslator.FromHtml("#DC2626"),
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            AutoSize = false,
            Size = new Size(fieldWidth, DpiHelper.Scale(36, factor)),
            Location = new Point(pad, y)
        };
        y += DpiHelper.Scale(40, factor);

        _btnLogin = new ModernButton
        {
            Text = "  Đăng nhập hệ thống",
            IconChar = IconChar.RightToBracket,
            IconColor = Color.White,
            BackgroundColor = UITheme.Primary,
            HoverColor = UITheme.PrimaryDark,
            Size = new Size(fieldWidth, DpiHelper.Scale(42, factor)),
            Location = new Point(pad, y),
            CornerRadius = 8,
            Cursor = Cursors.Hand
        };
        _btnLogin.Click += async (_, _) => await ExecuteLoginAsync();
        y += DpiHelper.Scale(56, factor);

        var lblDemo = new Label
        {
            Text = "Hoặc dùng nhanh chế độ Demo (Offline) theo vai trò:",
            ForeColor = UITheme.TextSecondary,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            AutoSize = true,
            Location = new Point(pad, y)
        };
        y += DpiHelper.Scale(22, factor);

        int comboWidth = DpiHelper.Scale(210, factor);
        _cboDemoRole = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 9.5f),
            Location = new Point(pad, y),
            Width = comboWidth
        };
        _cboDemoRole.Items.AddRange(new object[] { "Staff", "BranchManager", "Admin", "Customer" });
        _cboDemoRole.SelectedIndex = 0;

        _btnDemoLogin = new ModernButton
        {
            Text = " Vào Demo",
            IconChar = IconChar.Bolt,
            IconColor = Color.White,
            BackgroundColor = UITheme.DarkNavy,
            HoverColor = UITheme.NavySurface,
            Size = new Size(fieldWidth - comboWidth - DpiHelper.Scale(10, factor), DpiHelper.Scale(34, factor)),
            Location = new Point(pad + comboWidth + DpiHelper.Scale(10, factor), y - 2),
            CornerRadius = 6,
            Cursor = Cursors.Hand
        };
        _btnDemoLogin.Click += (_, _) => ExecuteDemoLogin();

        Controls.AddRange(new Control[]
        {
            lblUser, _txtUsername, lblPass, _txtPassword, _chkShowPassword,
            _lblError, _btnLogin, lblDemo, _cboDemoRole, _btnDemoLogin
        });

        AcceptButton = _btnLogin;
    }

    private async Task ExecuteLoginAsync()
    {
        _lblError.Text = string.Empty;
        var username = _txtUsername.Text.Trim();
        var password = _txtPassword.Text;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            _lblError.Text = "Vui lòng nhập đầy đủ tài khoản và mật khẩu.";
            return;
        }

        _btnLogin.Enabled = false;
        Cursor = Cursors.WaitCursor;

        try
        {
            await AuthApiService.LoginAsync(new LoginRequestDto
            {
                Username = username,
                Password = password
            });

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (ApiException ex)
        {
            _lblError.Text = ex.Message;
        }
        catch (Exception ex)
        {
            _lblError.Text = $"Không thể kết nối máy chủ: {ex.Message}";
        }
        finally
        {
            if (!IsDisposed)
            {
                Cursor = Cursors.Default;
                _btnLogin.Enabled = true;
            }
        }
    }

    private void ExecuteDemoLogin()
    {
        var selectedRole = _cboDemoRole.SelectedItem?.ToString() ?? "Staff";
        var displayName = selectedRole switch
        {
            "Admin" => "Quản trị viên Hệ thống",
            "BranchManager" => "Quản lý Chi nhánh Q7",
            "Customer" => "Khách hàng Thành viên",
            _ => "Lễ tân Huỳnh Tấn Phát"
        };

        UserSession.SetSession(
            token: $"demo_jwt_{selectedRole.ToLowerInvariant()}",
            userId: 1,
            username: $"{selectedRole.ToLowerInvariant()}@sportchain.vn",
            fullName: displayName,
            role: selectedRole,
            branchId: 1,
            branchName: "SportChain - Chi nhánh Quận 7");
        UserSession.IsDevMode = true;

        DialogResult = DialogResult.OK;
        Close();
    }
}
