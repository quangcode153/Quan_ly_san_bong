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
    private Label _lblError = null!;
    private ModernButton _btnLogin = null!;
    private readonly List<ModernButton> _quickButtons = new();
    private bool _isLoggingIn = false;

    public string UsernameInput => _txtUsername.Text;
    public string PasswordInput => _txtPassword.Text;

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

        var lnkRegister = new LinkLabel
        {
            Text = "Tạo tài khoản mới (Khách)",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            LinkColor = UITheme.PrimaryDark,
            ActiveLinkColor = UITheme.Primary,
            AutoSize = true,
            Location = new Point(pad + fieldWidth - DpiHelper.Scale(170, factor), y)
        };
        lnkRegister.LinkClicked += async (_, _) => await OpenRegisterDialogAsync();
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

        var lblQuickLogin = new Label
        {
            Text = "Đăng nhập nhanh (tự điền tài khoản & mật khẩu thật):",
            UseMnemonic = false,
            ForeColor = UITheme.TextSecondary,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            AutoSize = true,
            Location = new Point(pad, y)
        };
        y += DpiHelper.Scale(22, factor);

        int gap = DpiHelper.Scale(6, factor);
        int quickBtnWidth = (fieldWidth - gap * 3) / 4;
        int quickBtnHeight = DpiHelper.Scale(34, factor);

        var quickButtons = new (string Label, string Role, Color Bg)[]
        {
            ("Admin", "Admin", UITheme.DarkNavy),
            ("Quản lý", "BranchManager", ColorTranslator.FromHtml("#2563EB")),
            ("Lễ tân", "Staff", UITheme.Primary),
            ("Khách", "Customer", ColorTranslator.FromHtml("#64748B"))
        };

        var quickControls = new List<Control>();
        for (int i = 0; i < quickButtons.Length; i++)
        {
            var (label, role, bg) = quickButtons[i];
            var btn = new ModernButton
            {
                Text = label,
                BackgroundColor = bg,
                HoverColor = UITheme.NavySurface,
                ForeColor = Color.White,
                Size = new Size(quickBtnWidth, quickBtnHeight),
                Location = new Point(pad + i * (quickBtnWidth + gap), y),
                CornerRadius = 6,
                Padding = Padding.Empty,
                TextAlign = ContentAlignment.MiddleCenter,
                UseCompatibleTextRendering = false,
                Font = new Font("Segoe UI Semibold", Math.Max(8f, 8.5f * factor), FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.Click += async (_, _) =>
            {
                FillQuickAccount(role);
                await ExecuteLoginAsync();
            };
            quickControls.Add(btn);
            _quickButtons.Add(btn);
        }

        Controls.AddRange(new Control[]
        {
            lblUser, _txtUsername, lblPass, _txtPassword, _chkShowPassword, lnkRegister,
            _lblError, _btnLogin, lblQuickLogin
        });
        Controls.AddRange(quickControls.ToArray());

        AcceptButton = _btnLogin;
    }

    public void FillQuickAccount(string role)
    {
        _txtUsername.Text = role switch
        {
            "Admin" => "admin@sportchain.vn",
            "BranchManager" => "manager.cn1@sportchain.vn",
            "Customer" => "khachhang@gmail.com",
            _ => "staff.cn1@sportchain.vn"
        };
        _txtPassword.Text = "Admin@123";
        _lblError.Text = string.Empty;
    }

    private async Task ExecuteLoginAsync()
    {
        if (_isLoggingIn) return;

        _lblError.Text = string.Empty;
        var username = _txtUsername.Text.Trim();
        var password = _txtPassword.Text;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            _lblError.Text = "Vui lòng nhập đầy đủ tài khoản và mật khẩu.";
            return;
        }

        _isLoggingIn = true;
        _btnLogin.Enabled = false;
        foreach (var btn in _quickButtons) btn.Enabled = false;
        Cursor = Cursors.WaitCursor;

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await AuthApiService.LoginAsync(new LoginRequestDto
            {
                Username = username,
                Password = password
            }, cts.Token);

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (ApiException ex) when (ex.StatusCode == 408)
        {
            _lblError.Text = "Máy chủ / SQL Server không phản hồi (hãy kiểm tra dịch vụ SQL Server SQLEXPRESS).";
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
            _isLoggingIn = false;
            if (!IsDisposed)
            {
                Cursor = Cursors.Default;
                _btnLogin.Enabled = true;
                foreach (var btn in _quickButtons) btn.Enabled = true;
            }
        }
    }

    private async Task OpenRegisterDialogAsync()
    {
        float factor = DpiHelper.GetScaleFactor(this);
        using var dlg = new Form
        {
            Text = "Đăng ký tài khoản Khách hàng mới",
            Size = new Size(DpiHelper.Scale(430, factor), DpiHelper.Scale(370, factor)),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = Color.White
        };

        var txtName = new TextBox { Left = DpiHelper.Scale(145, factor), Top = DpiHelper.Scale(24, factor), Width = DpiHelper.Scale(245, factor), PlaceholderText = "Nguyễn Văn A" };
        var txtPhone = new TextBox { Left = DpiHelper.Scale(145, factor), Top = DpiHelper.Scale(66, factor), Width = DpiHelper.Scale(245, factor), PlaceholderText = "09xxxxxxxx" };
        var txtEmail = new TextBox { Left = DpiHelper.Scale(145, factor), Top = DpiHelper.Scale(108, factor), Width = DpiHelper.Scale(245, factor), PlaceholderText = "email@gmail.com (không bắt buộc)" };
        var txtPass = new TextBox { Left = DpiHelper.Scale(145, factor), Top = DpiHelper.Scale(150, factor), Width = DpiHelper.Scale(245, factor), UseSystemPasswordChar = true };
        var txtConfirm = new TextBox { Left = DpiHelper.Scale(145, factor), Top = DpiHelper.Scale(192, factor), Width = DpiHelper.Scale(245, factor), UseSystemPasswordChar = true };
        var lblErr = new Label { Left = DpiHelper.Scale(20, factor), Top = DpiHelper.Scale(230, factor), Width = DpiHelper.Scale(370, factor), Height = DpiHelper.Scale(32, factor), ForeColor = ColorTranslator.FromHtml("#DC2626") };
        var btnSubmit = new ModernButton
        {
            Text = "Đăng ký ngay",
            BackgroundColor = UITheme.Primary,
            HoverColor = UITheme.PrimaryDark,
            ForeColor = Color.White,
            Location = new Point(DpiHelper.Scale(145, factor), DpiHelper.Scale(272, factor)),
            Size = new Size(DpiHelper.Scale(150, factor), DpiHelper.Scale(38, factor)),
            CornerRadius = 6
        };
        var btnCancel = new Button { Text = "Hủy", Left = DpiHelper.Scale(305, factor), Top = DpiHelper.Scale(272, factor), Width = DpiHelper.Scale(85, factor), Height = DpiHelper.Scale(38, factor), DialogResult = DialogResult.Cancel };

        dlg.Controls.AddRange(new Control[]
        {
            new Label { Left = DpiHelper.Scale(20, factor), Top = DpiHelper.Scale(27, factor), Text = "Họ và tên (*):", AutoSize = true }, txtName,
            new Label { Left = DpiHelper.Scale(20, factor), Top = DpiHelper.Scale(69, factor), Text = "Số điện thoại (*):", AutoSize = true }, txtPhone,
            new Label { Left = DpiHelper.Scale(20, factor), Top = DpiHelper.Scale(111, factor), Text = "Email:", AutoSize = true }, txtEmail,
            new Label { Left = DpiHelper.Scale(20, factor), Top = DpiHelper.Scale(153, factor), Text = "Mật khẩu (*):", AutoSize = true }, txtPass,
            new Label { Left = DpiHelper.Scale(20, factor), Top = DpiHelper.Scale(195, factor), Text = "Nhập lại MK (*):", AutoSize = true }, txtConfirm,
            lblErr, btnSubmit, btnCancel
        });

        btnSubmit.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtPhone.Text) || txtPass.Text.Length < 6)
            {
                lblErr.Text = "Vui lòng nhập họ tên, SĐT và mật khẩu tối thiểu 6 ký tự.";
                return;
            }
            if (txtPass.Text != txtConfirm.Text)
            {
                lblErr.Text = "Mật khẩu nhập lại chưa khớp.";
                return;
            }

            btnSubmit.Enabled = false;
            lblErr.Text = string.Empty;
            try
            {
                await AuthApiService.RegisterAsync(new RegisterCustomerDto
                {
                    FullName = txtName.Text.Trim(),
                    Phone = txtPhone.Text.Trim(),
                    Email = string.IsNullOrWhiteSpace(txtEmail.Text) ? null : txtEmail.Text.Trim(),
                    Password = txtPass.Text
                });
                MessageBox.Show("Đăng ký tài khoản thành công! Hệ thống sẽ tự động đăng nhập.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
            }
            catch (Exception ex)
            {
                lblErr.Text = ex.Message;
                btnSubmit.Enabled = true;
            }
        };

        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
