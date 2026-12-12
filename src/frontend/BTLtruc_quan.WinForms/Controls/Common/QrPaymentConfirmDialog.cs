using BTLtruc_quan.Shared.Configuration;
using BTLtruc_quan.WinForms.Controls.Buttons;

namespace BTLtruc_quan.WinForms.Controls.Common;

/// <summary>
/// Hộp thoại hiển thị mã QR MoMo/VietQR cho quầy POS khi khách chọn thanh toán chuyển khoản / quét mã QR.
/// </summary>
public sealed class QrPaymentConfirmDialog : Form
{
    private Bitmap? _qrBitmap;

    public QrPaymentConfirmDialog(decimal amount, string referenceCode, string customerName)
    {
        float factor = DpiHelper.GetScaleFactor(this);

        Text = "Thanh toán Chuyển khoản / Mã QR (MoMo / VietQR)";
        Size = new Size(DpiHelper.Scale(440, factor), DpiHelper.Scale(520, factor));
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;

        EnvConfigLoader.Load();
        string momoPhone = EnvConfigLoader.Get("MOMO_PHONE", "0869161050");
        string momoName = EnvConfigLoader.Get("MOMO_ACCOUNT_NAME", "ADMIN SPORTCHAIN");

        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(58, factor),
            BackColor = UITheme.DarkNavy,
            Padding = new Padding(DpiHelper.Scale(16, factor), DpiHelper.Scale(10, factor), DpiHelper.Scale(16, factor), DpiHelper.Scale(10, factor))
        };
        pnlHeader.Controls.Add(new Label
        {
            Text = "📱 QUÉT MÃ QR THANH TOÁN TẠI QUẦY",
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            ForeColor = Color.White,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        });

        string payload = QrCodeHelper.BuildMoMoQrPayload(momoPhone, amount, referenceCode);
        _qrBitmap = QrCodeHelper.GenerateQrBitmap(payload, pixelsPerModule: 8);

        var picQr = new PictureBox
        {
            Image = _qrBitmap,
            SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(DpiHelper.Scale(220, factor), DpiHelper.Scale(220, factor)),
            Location = new Point(DpiHelper.Scale(102, factor), DpiHelper.Scale(74, factor)),
            BorderStyle = BorderStyle.FixedSingle
        };

        var lblInfo = new Label
        {
            Text =
                $"Khách hàng: {customerName}\n" +
                $"Ví nhận: MoMo / VietQR • {momoPhone} ({momoName})\n" +
                $"Số tiền cần thanh toán: {amount:N0} VNĐ\n" +
                $"Nội dung chuyển khoản: {referenceCode}",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(306, factor)),
            Size = new Size(DpiHelper.Scale(380, factor), DpiHelper.Scale(92, factor)),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var btnConfirm = new ModernButton
        {
            Text = "✓ Đã nhận đủ tiền chuyển khoản",
            BackgroundColor = UITheme.Primary,
            HoverColor = UITheme.PrimaryDark,
            ForeColor = Color.White,
            Location = new Point(DpiHelper.Scale(28, factor), DpiHelper.Scale(412, factor)),
            Size = new Size(DpiHelper.Scale(245, factor), DpiHelper.Scale(40, factor)),
            CornerRadius = 8,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnConfirm.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };

        var btnCancel = new ModernButton
        {
            Text = "Hủy / Đổi cách TT",
            BackgroundColor = UITheme.NavySurface,
            HoverColor = UITheme.DarkNavy,
            ForeColor = Color.White,
            Location = new Point(DpiHelper.Scale(282, factor), DpiHelper.Scale(412, factor)),
            Size = new Size(DpiHelper.Scale(125, factor), DpiHelper.Scale(40, factor)),
            CornerRadius = 8,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        Controls.AddRange(new Control[] { pnlHeader, picQr, lblInfo, btnConfirm, btnCancel });
        AcceptButton = btnConfirm;
        CancelButton = btnCancel;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _qrBitmap?.Dispose();
            _qrBitmap = null;
        }
        base.Dispose(disposing);
    }
}
