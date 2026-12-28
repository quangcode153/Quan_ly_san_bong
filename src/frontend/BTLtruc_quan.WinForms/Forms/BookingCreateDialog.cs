using System.Drawing;
using BTLtruc_quan.Shared.Configuration;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WinForms.Controls.Buttons;
using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Services.Endpoints;
using BTLtruc_quan.WinForms.Services.Network;
using FontAwesome.Sharp;

namespace BTLtruc_quan.WinForms.Forms;

/// <summary>
/// Hộp thoại Đặt sân mới, sinh QR chuyển khoản Cọc VietQR 30% + Đếm ngược 15 phút & Xuất Vé QR (BTL-20)
/// </summary>
public class BookingCreateDialog : Form
{
    private readonly CourtTimeSlotCellDto _cell;
    private readonly CourtGridRowDto _row;
    private readonly TimeSlotDto _slot;
    private readonly int _branchId;

    private TextBox _txtCustomerName = null!;
    private TextBox _txtCustomerPhone = null!;
    private TextBox _txtNotes = null!;
    private CheckBox _chkPayFull = null!;
    private ModernButton _btnCreateBooking = null!;

    private Panel _pnlVietQr = null!;
    private PictureBox _picVietQr = null!;
    private Label _lblQrDetails = null!;
    private Label _lblCountdown = null!;
    private ModernButton _btnConfirmDeposit = null!;
    private System.Windows.Forms.Timer? _countdownTimer;
    private int _remainingSeconds = 15 * 60;
    private Bitmap? _vietQrBitmap;

    public decimal TotalAmount => _cell.Price > 0 ? _cell.Price : 250000m;
    public decimal DepositAmount => Math.Round(TotalAmount * 0.30m, 0);
    public BookingDto? CreatedBooking { get; private set; }
    public bool HasDataChanged { get; private set; }

    public BookingCreateDialog(CourtTimeSlotCellDto cell, CourtGridRowDto row, TimeSlotDto slot, int branchId)
    {
        _cell = cell ?? throw new ArgumentNullException(nameof(cell));
        _row = row ?? throw new ArgumentNullException(nameof(row));
        _slot = slot ?? throw new ArgumentNullException(nameof(slot));
        _branchId = branchId;

        Text = $"Đặt sân mới — {_row.CourtName} ({_slot.DisplayName})";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UITheme.LightBackground;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.Dpi;

        float factor = DpiHelper.GetScaleFactor(this);
        ClientSize = new Size(DpiHelper.Scale(520, factor), DpiHelper.Scale(620, factor));

        BuildLayout(factor);
    }

    private void BuildLayout(float factor)
    {
        int pad = DpiHelper.Scale(22, factor);
        int width = ClientSize.Width - pad * 2;

        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(78, factor),
            BackColor = UITheme.DarkNavy,
            Padding = new Padding(pad, DpiHelper.Scale(14, factor), pad, 0)
        };
        pnlHeader.Controls.Add(new Label
        {
            Text = $"{_row.CourtName}  •  Ca {_slot.DisplayName}",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(pad, DpiHelper.Scale(14, factor))
        });
        pnlHeader.Controls.Add(new Label
        {
            Text = $"Ngày: {_cell.BookingDate:dd/MM/yyyy}  |  Giá ca: {TotalAmount:N0} VNĐ  |  Cọc 30%: {DepositAmount:N0} VNĐ",
            ForeColor = UITheme.TextMuted,
            Font = new Font("Segoe UI", 9f),
            AutoSize = true,
            Location = new Point(pad, DpiHelper.Scale(44, factor))
        });
        Controls.Add(pnlHeader);

        int y = DpiHelper.Scale(94, factor);

        var lblName = new Label { Text = "Tên khách hàng *", Font = new Font("Segoe UI", 9f, FontStyle.Bold), AutoSize = true, Location = new Point(pad, y) };
        y += DpiHelper.Scale(22, factor);
        _txtCustomerName = new TextBox { Font = new Font("Segoe UI", 10f), Width = width, Location = new Point(pad, y), PlaceholderText = "Ví dụ: Nguyễn Văn A" };
        y += DpiHelper.Scale(34, factor);

        var lblPhone = new Label { Text = "Số điện thoại *", Font = new Font("Segoe UI", 9f, FontStyle.Bold), AutoSize = true, Location = new Point(pad, y) };
        y += DpiHelper.Scale(22, factor);
        _txtCustomerPhone = new TextBox { Font = new Font("Segoe UI", 10f), Width = width, Location = new Point(pad, y), PlaceholderText = "09xxxxxxxx" };
        y += DpiHelper.Scale(34, factor);

        var lblNotes = new Label { Text = "Ghi chú", Font = new Font("Segoe UI", 9f, FontStyle.Bold), AutoSize = true, Location = new Point(pad, y) };
        y += DpiHelper.Scale(22, factor);
        _txtNotes = new TextBox { Font = new Font("Segoe UI", 9.5f), Width = width, Location = new Point(pad, y), PlaceholderText = "Yêu cầu thêm (nếu có)..." };
        y += DpiHelper.Scale(34, factor);

        if (MainForm.IsCustomerRole(UserSession.Role))
        {
            _txtCustomerName.Text = UserSession.FullName;
            _txtCustomerPhone.Text = !string.IsNullOrWhiteSpace(UserSession.Phone) ? UserSession.Phone : UserSession.Username;

            foreach (var tb in new[] { _txtCustomerName, _txtCustomerPhone })
            {
                if (!string.IsNullOrWhiteSpace(tb.Text))
                {
                    tb.ReadOnly = true;
                    tb.Enabled = false;
                    tb.BackColor = Color.FromArgb(241, 245, 249);
                    tb.ForeColor = Color.FromArgb(100, 116, 139);
                }
            }
        }

        _chkPayFull = new CheckBox
        {
            Text = $"Thanh toán đủ 100% tại quầy ({TotalAmount:N0} VNĐ) thay vì cọc VietQR 30%",
            Font = new Font("Segoe UI", 9f),
            AutoSize = true,
            Location = new Point(pad, y)
        };
        _chkPayFull.CheckedChanged += (_, _) =>
        {
            if (_btnCreateBooking == null) return;
            _btnCreateBooking.Text = _chkPayFull.Checked
                ? "Tạo đơn (Thanh toán tại quầy)"
                : "Tạo đơn & Lấy mã Cọc VietQR";
        };
        y += DpiHelper.Scale(30, factor);

        _btnCreateBooking = new ModernButton
        {
            Text = "Tạo đơn & Lấy mã Cọc VietQR",
            IconChar = IconChar.None,
            Image = null,
            TextImageRelation = TextImageRelation.Overlay,
            Font = new Font("Segoe UI", Math.Max(10f, 10.5f * factor), FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            BackgroundColor = UITheme.Primary,
            HoverColor = UITheme.PrimaryDark,
            Size = new Size(width, DpiHelper.Scale(42, factor)),
            Location = new Point(pad, y),
            CornerRadius = 8,
            Cursor = Cursors.Hand
        };
        _btnCreateBooking.Click += async (_, _) => await CreateBookingAsync();
        y += DpiHelper.Scale(52, factor);

        // Panel VietQR + Countdown
        _pnlVietQr = new Panel
        {
            Location = new Point(pad, y),
            Size = new Size(width, DpiHelper.Scale(210, factor)),
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Visible = false
        };

        int qrBoxSize = DpiHelper.Scale(150, factor);
        _picVietQr = new PictureBox
        {
            Size = new Size(qrBoxSize, qrBoxSize),
            Location = new Point(DpiHelper.Scale(14, factor), DpiHelper.Scale(14, factor)),
            SizeMode = PictureBoxSizeMode.Zoom,
            BorderStyle = BorderStyle.FixedSingle
        };

        int infoX = DpiHelper.Scale(178, factor);
        int infoW = width - infoX - DpiHelper.Scale(14, factor);

        _lblCountdown = new Label
        {
            Text = "Giữ chỗ còn: 15:00",
            ForeColor = ColorTranslator.FromHtml("#D97706"),
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            AutoSize = false,
            Size = new Size(infoW, DpiHelper.Scale(24, factor)),
            Location = new Point(infoX, DpiHelper.Scale(14, factor))
        };

        _lblQrDetails = new Label
        {
            Text = string.Empty,
            ForeColor = UITheme.TextPrimary,
            Font = new Font("Segoe UI", 9f),
            AutoSize = false,
            Size = new Size(infoW, DpiHelper.Scale(106, factor)),
            Location = new Point(infoX, DpiHelper.Scale(42, factor))
        };

        _btnConfirmDeposit = new ModernButton
        {
            Text = "  Xác nhận đã cọc & Xuất Vé QR",
            IconChar = IconChar.CheckCircle,
            IconColor = Color.White,
            BackgroundColor = ColorTranslator.FromHtml("#16A34A"),
            HoverColor = ColorTranslator.FromHtml("#15803D"),
            Size = new Size(width - DpiHelper.Scale(28, factor), DpiHelper.Scale(36, factor)),
            Location = new Point(DpiHelper.Scale(14, factor), DpiHelper.Scale(164, factor)),
            CornerRadius = 6,
            Cursor = Cursors.Hand,
            Visible = !MainForm.IsCustomerRole(UserSession.Role)
        };
        _btnConfirmDeposit.Click += async (_, _) => await ConfirmDepositAndShowTicketAsync();

        _pnlVietQr.Controls.AddRange(new Control[] { _picVietQr, _lblCountdown, _lblQrDetails, _btnConfirmDeposit });

        if (MainForm.IsCustomerRole(UserSession.Role))
        {
            var lblWaitStaff = new Label
            {
                Text = "Sau khi chuyển khoản, vui lòng chờ Lễ tân / Quản lý xác nhận đặt cọc.",
                ForeColor = ColorTranslator.FromHtml("#0369A1"),
                BackColor = ColorTranslator.FromHtml("#E0F2FE"),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false,
                Size = new Size(width - DpiHelper.Scale(28, factor), DpiHelper.Scale(34, factor)),
                Location = new Point(DpiHelper.Scale(14, factor), DpiHelper.Scale(165, factor))
            };
            _pnlVietQr.Controls.Add(lblWaitStaff);
        }

        Controls.AddRange(new Control[]
        {
            lblName, _txtCustomerName, lblPhone, _txtCustomerPhone,
            lblNotes, _txtNotes, _chkPayFull, _btnCreateBooking, _pnlVietQr
        });
    }

    private async Task CreateBookingAsync()
    {
        var customerName = _txtCustomerName.Text.Trim();
        var customerPhone = _txtCustomerPhone.Text.Trim();
        if (string.IsNullOrWhiteSpace(customerName) || string.IsNullOrWhiteSpace(customerPhone))
        {
            MessageBox.Show("Vui lòng nhập đầy đủ Tên và Số điện thoại khách hàng.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _btnCreateBooking.Enabled = false;
        Cursor = Cursors.WaitCursor;

        var request = new CreateBookingRequest
        {
            CustomerId = MainForm.IsCustomerRole(UserSession.Role) ? UserSession.UserId : null,
            CustomerName = customerName,
            CustomerPhone = customerPhone,
            BranchId = _branchId,
            CourtId = _row.CourtId,
            BookingDate = _cell.BookingDate,
            TimeSlotIds = new List<int> { _slot.Id },
            Notes = _txtNotes.Text.Trim(),
            PayFullAtCounter = _chkPayFull.Checked
        };

        try
        {
            CreatedBooking = await BookingApiService.CreateBookingAsync(request);
        }
        catch (ApiException ex) when (ex.StatusCode >= 400 && ex.StatusCode < 500)
        {
            MessageBox.Show(ex.Message, "Không thể tạo đơn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _btnCreateBooking.Enabled = true;
            Cursor = Cursors.Default;
            return;
        }
        catch
        {
            // Fallback offline khi chưa kết nối WebApi
            CreatedBooking = new BookingDto
            {
                Id = Random.Shared.Next(1000, 9999),
                BookingCode = $"BK-{DateTime.Now:yyyyMMdd}-{Random.Shared.Next(100, 999)}",
                CustomerName = customerName,
                CustomerPhone = customerPhone,
                BranchId = _branchId,
                TotalAmount = TotalAmount,
                DepositAmount = _chkPayFull.Checked ? TotalAmount : DepositAmount,
                BookingStatus = _chkPayFull.Checked ? BookingStatus.Confirmed : BookingStatus.Holding,
                PaymentStatus = _chkPayFull.Checked ? PaymentStatus.FullyPaid : PaymentStatus.Unpaid,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddMinutes(15),
                Details = new List<BookingDetailDto>
                {
                    new()
                    {
                        CourtId = _row.CourtId,
                        CourtName = _row.CourtName,
                        TimeSlotId = _slot.Id,
                        TimeSlotDisplayName = _slot.DisplayName,
                        BookingDate = _cell.BookingDate,
                        Price = TotalAmount
                    }
                }
            };
        }
        finally
        {
            if (!IsDisposed) Cursor = Cursors.Default;
        }

        if (CreatedBooking == null) return;

        HasDataChanged = true;
        _cell.BookingId = CreatedBooking.Id;
        _cell.BookingCode = CreatedBooking.BookingCode;
        _cell.CustomerName = CreatedBooking.CustomerName;
        _cell.CustomerPhone = CreatedBooking.CustomerPhone;

        if (_chkPayFull.Checked)
        {
            _cell.VisualStatus = "Confirmed";
            using var ticket = new TicketQrDialog(CreatedBooking);
            ticket.ShowDialog(this);
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        _cell.VisualStatus = "PendingPayment";
        ShowVietQrPanel(CreatedBooking);
    }

    private void ShowVietQrPanel(BookingDto booking)
    {
        EnvConfigLoader.Load();
        var momoPhone = EnvConfigLoader.Get("MOMO_PHONE", "0869161050");
        var momoName = EnvConfigLoader.Get("MOMO_ACCOUNT_NAME", "ADMIN SPORTCHAIN");

        var payload = QrCodeHelper.BuildMoMoQrPayload(momoPhone, booking.DepositAmount, booking.BookingCode);
        _vietQrBitmap?.Dispose();
        _vietQrBitmap = QrCodeHelper.GenerateQrBitmap(payload, pixelsPerModule: 7);
        _picVietQr.Image = _vietQrBitmap;

        _lblQrDetails.Text =
            $"Ví nhận cọc: MoMo (Admin)\n" +
            $"SĐT MoMo: {momoPhone} • {momoName}\n" +
            $"Số tiền cọc (30%): {booking.DepositAmount:N0} VNĐ\n" +
            $"Lời nhắn CK: {booking.BookingCode}";

        _pnlVietQr.Visible = true;
        StartCountdownTimer();
    }

    private void StartCountdownTimer()
    {
        _countdownTimer?.Stop();
        _countdownTimer?.Dispose();
        _remainingSeconds = 15 * 60;
        _countdownTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _countdownTimer.Tick += (_, _) =>
        {
            _remainingSeconds--;
            if (_remainingSeconds <= 0)
            {
                _countdownTimer?.Stop();
                _lblCountdown.Text = "Đã hết thời gian giữ chỗ!";
                _btnConfirmDeposit.Enabled = false;
                return;
            }
            var ts = TimeSpan.FromSeconds(_remainingSeconds);
            _lblCountdown.Text = $"Giữ chỗ còn: {ts:mm\\:ss}";
        };
        _countdownTimer.Start();
    }

    private async Task ConfirmDepositAndShowTicketAsync()
    {
        if (CreatedBooking == null || MainForm.IsCustomerRole(UserSession.Role)) return;

        _btnConfirmDeposit.Enabled = false;
        Cursor = Cursors.WaitCursor;

        try
        {
            CreatedBooking = await BookingApiService.ConfirmDepositAsync(CreatedBooking.Id, CreatedBooking.DepositAmount);
        }
        catch (ApiException ex) when (ex.StatusCode >= 400 && ex.StatusCode < 500)
        {
            MessageBox.Show(ex.Message, "Lỗi xác nhận cọc", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _btnConfirmDeposit.Enabled = true;
            Cursor = Cursors.Default;
            return;
        }
        catch
        {
            CreatedBooking.BookingStatus = BookingStatus.Confirmed;
            CreatedBooking.PaymentStatus = PaymentStatus.DepositPaid;
        }
        finally
        {
            if (!IsDisposed) Cursor = Cursors.Default;
        }

        _countdownTimer?.Stop();
        _cell.VisualStatus = "Confirmed";
        HasDataChanged = true;

        using var ticket = new TicketQrDialog(CreatedBooking);
        ticket.ShowDialog(this);

        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _countdownTimer?.Stop();
            _countdownTimer?.Dispose();
            _vietQrBitmap?.Dispose();
        }
        base.Dispose(disposing);
    }
}
