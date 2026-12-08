using System.Drawing;
using QRCoder;

namespace BTLtruc_quan.WinForms.Controls.Common;

/// <summary>
/// Tiện ích sinh mã QR (MoMo thanh toán cọc và Vé điện tử check-in) bằng QRCoder
/// </summary>
public static class QrCodeHelper
{
    public static string BuildMoMoQrPayload(string phone, decimal amount, string bookingCode)
    {
        var cleanPhone = (phone ?? string.Empty).Trim();
        var cleanAmount = Math.Max(0, Math.Round(amount, 0));
        return $"2|99|{cleanPhone}|||0|0|{cleanAmount:0}|{bookingCode}|transfer_myqr";
    }

    public static string BuildVietQrPayload(string bankBin, string accountNumber, decimal amount, string bookingCode)
    {
        var cleanAmount = Math.Max(0, Math.Round(amount, 0));
        return $"VIETQR|BIN:{bankBin}|ACC:{accountNumber}|AMT:{cleanAmount:0}|INFO:{bookingCode}";
    }

    public static Bitmap GenerateQrBitmap(string payload, int pixelsPerModule = 8)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            throw new ArgumentException("Nội dung mã QR không được để trống.", nameof(payload));
        }

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        using var qrCode = new PngByteQRCode(data);
        byte[] pngBytes = qrCode.GetGraphic(pixelsPerModule);

        using var ms = new MemoryStream(pngBytes);
        using var temp = new Bitmap(ms);
        return new Bitmap(temp);
    }
}
