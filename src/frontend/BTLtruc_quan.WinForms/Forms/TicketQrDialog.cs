using System.Drawing;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.WinForms.Controls.Buttons;
using BTLtruc_quan.WinForms.Controls.Common;
using FontAwesome.Sharp;

namespace BTLtruc_quan.WinForms.Forms;

/// <summary>
/// Hộp thoại hiển thị Vé Điện Tử Check-in QR sau khi đặt cọc / xác nhận đặt sân (BTL-20)
/// </summary>
public class TicketQrDialog : Form
{
    private PictureBox _picQr = null!;
    private Bitmap? _qrBitmap;

    public TicketQrDialog(BookingDto booking)
    {
        ArgumentNullException.ThrowIfNull(booking);

        Text = $"Vé điện tử QR — {booking.BookingCode}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.Dpi;

        float factor = DpiHelper.GetScaleFactor(this);
        ClientSize = new Size(DpiHelper.Scale(420, factor), DpiHelper.Scale(520, factor));

        BuildLayout(booking, factor);
    }

    private void BuildLayout(BookingDto booking, float factor)
    {
        int pad = DpiHelper.Scale(24, factor);

        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(76, factor),
            BackColor = UITheme.Primary,
            Padding = new Padding(pad, DpiHelper.Scale(14, factor), pad, 0)
        };
        pnlHeader.Controls.Add(new Label
        {
            Text = "VÉ ĐIỆN TỬ CHECK-IN QR",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(pad, DpiHelper.Scale(14, factor))
        });
        pnlHeader.Controls.Add(new Label
        {
            Text = $"Mã đơn: {booking.BookingCode}",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            AutoSize = true,
            Location = new Point(pad, DpiHelper.Scale(44, factor))
        });
        Controls.Add(pnlHeader);

        int qrSize = DpiHelper.Scale(200, factor);
        _qrBitmap = QrCodeHelper.GenerateQrBitmap(booking.BookingCode, pixelsPerModule: 8);
        _picQr = new PictureBox
        {
            Image = _qrBitmap,
            SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(qrSize, qrSize),
            Location = new Point((ClientSize.Width - qrSize) / 2, DpiHelper.Scale(94, factor)),
            BorderStyle = BorderStyle.FixedSingle
        };
        Controls.Add(_picQr);

        var firstDetail = booking.Details.FirstOrDefault();
        var courtLine = firstDetail != null
            ? $"{firstDetail.CourtName} ({firstDetail.TimeSlotDisplayName})"
            : "Theo thông tin đặt sân";

        var lblInfo = new Label
        {
            Text = $"Khách hàng: {booking.CustomerName} ({booking.CustomerPhone})\n" +
                   $"Sân & Ca: {courtLine}\n" +
                   $"Tổng tiền: {booking.TotalAmount:N0} VNĐ\n" +
                   $"Đã cọc: {booking.DepositAmount:N0} VNĐ  |  Còn lại: {booking.RemainingAmount:N0} VNĐ\n" +
                   $"Trạng thái: {booking.BookingStatusName}",
            ForeColor = UITheme.TextPrimary,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            AutoSize = false,
            Size = new Size(ClientSize.Width - pad * 2, DpiHelper.Scale(116, factor)),
            Location = new Point(pad, DpiHelper.Scale(312, factor))
        };
        Controls.Add(lblInfo);

        var btnClose = new ModernButton
        {
            Text = "  Đóng vé",
            IconChar = IconChar.Check,
            IconColor = Color.White,
            BackgroundColor = UITheme.DarkNavy,
            HoverColor = UITheme.NavySurface,
            Size = new Size(ClientSize.Width - pad * 2, DpiHelper.Scale(40, factor)),
            Location = new Point(pad, DpiHelper.Scale(450, factor)),
            CornerRadius = 8,
            Cursor = Cursors.Hand
        };
        btnClose.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };
        Controls.Add(btnClose);
        AcceptButton = btnClose;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _qrBitmap?.Dispose();
        }
        base.Dispose(disposing);
    }
}
