using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Text;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.WinForms.Controls.Buttons;
using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Services.Network;
using FontAwesome.Sharp;

namespace BTLtruc_quan.WinForms.Forms;

/// <summary>
/// Hộp thoại xem trước và in phiếu thu / hóa đơn thanh toán quầy POS SportChain.
/// </summary>
public class InvoicePreviewDialog : Form
{
    private readonly InvoiceDto _invoice;

    public InvoicePreviewDialog(InvoiceDto invoice)
    {
        _invoice = invoice;

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        float factor = DpiHelper.GetScaleFactor(this);

        Text = $"Phiếu Thu Hóa Đơn - {_invoice.InvoiceCode}";
        Size = new Size(DpiHelper.Scale(680, factor), DpiHelper.Scale(780, factor));
        MinimumSize = new Size(DpiHelper.Scale(600, factor), DpiHelper.Scale(650, factor));
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 9f, FontStyle.Regular);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        // Container chính dạng bảng phiếu thu cuộn được
        var pnlMain = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(DpiHelper.Scale(24, factor)),
            BackColor = Color.White
        };

        // 1. HEADER HÓA ĐƠN
        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(110, factor),
            BackColor = Color.Transparent
        };
        pnlHeader.Paint += (s, e) =>
        {
            using var dashPen = new Pen(UITheme.BorderColor, 1.5f) { DashStyle = DashStyle.Dash };
            e.Graphics.DrawLine(dashPen, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
        };

        var lblBrand = new Label
        {
            Text = "⚡ SPORTCHAIN VN - HỆ THỐNG SÂN THỂ THAO",
            Font = new Font("Segoe UI", Math.Max(12f, 13.5f * factor), FontStyle.Bold),
            ForeColor = UITheme.PrimaryDark,
            AutoSize = true,
            Location = new Point(0, 0)
        };

        string branchName = !string.IsNullOrWhiteSpace(_invoice.BranchName) ? _invoice.BranchName : UserSession.BranchName;
        string branchPhone = !string.IsNullOrWhiteSpace(_invoice.BranchPhone) ? _invoice.BranchPhone : "1900 8888";
        string branchAddr = !string.IsNullOrWhiteSpace(_invoice.BranchAddress) ? _invoice.BranchAddress : $"Hệ thống cụm sân {branchName}";

        var lblBranch = new Label
        {
            Text = $"Chi nhánh xuất HĐ: {branchName} • Hotline: {branchPhone}\nĐịa chỉ: {branchAddr}",
            Font = new Font("Segoe UI", Math.Max(8.5f, 9.2f * factor), FontStyle.Regular),
            ForeColor = UITheme.TextSecondary,
            AutoSize = true,
            Location = new Point(0, DpiHelper.Scale(28, factor))
        };

        var lblTitle = new Label
        {
            Text = "PHIẾU THANH TOÁN DỊCH VỤ POS",
            Font = new Font("Segoe UI", Math.Max(11f, 12f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Location = new Point(0, DpiHelper.Scale(75, factor))
        };

        pnlHeader.Controls.AddRange(new Control[] { lblBrand, lblBranch, lblTitle });

        // 2. THÔNG TIN ĐƠN & KHÁCH HÀNG
        var pnlMeta = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(100, factor),
            BackColor = Color.Transparent,
            Padding = new Padding(0, DpiHelper.Scale(10, factor), 0, DpiHelper.Scale(10, factor))
        };

        string leftInfo = $"Mã hóa đơn: {_invoice.InvoiceCode}\n" +
                          $"Mã đơn đặt: {_invoice.BookingCode}\n" +
                          $"Thời gian lập: {_invoice.CreatedAt:HH:mm:ss - dd/MM/yyyy}";

        var lblMetaLeft = new Label
        {
            Text = leftInfo,
            Font = new Font("Segoe UI", Math.Max(8.5f, 9.2f * factor), FontStyle.Regular),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Location = new Point(0, DpiHelper.Scale(12, factor))
        };

        string rightInfo = $"Khách hàng: {_invoice.CustomerName}\n" +
                           $"Số điện thoại: {_invoice.CustomerPhone}\n" +
                           $"Thu ngân trực: {_invoice.CashierName}\n" +
                           $"Hình thức TT: {_invoice.PaymentMethodName}";

        var lblMetaRight = new Label
        {
            Text = rightInfo,
            Font = new Font("Segoe UI", Math.Max(8.5f, 9.2f * factor), FontStyle.Regular),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Location = new Point(DpiHelper.Scale(320, factor), DpiHelper.Scale(12, factor))
        };

        pnlMeta.Controls.AddRange(new Control[] { lblMetaLeft, lblMetaRight });

        // 3. BẢNG CHI TIẾT DỊCH VỤ (DATAGRIDVIEW)
        var dgvItems = new DataGridView
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(190, factor),
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            GridColor = UITheme.BorderColor
        };
        dgvItems.ColumnHeadersDefaultCellStyle.BackColor = UITheme.LightBackground;
        dgvItems.ColumnHeadersDefaultCellStyle.ForeColor = UITheme.TextPrimary;
        dgvItems.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9f * factor), FontStyle.Bold);
        dgvItems.ColumnHeadersHeight = DpiHelper.Scale(32, factor);
        dgvItems.DefaultCellStyle.Font = new Font("Segoe UI", Math.Max(8.5f, 9f * factor), FontStyle.Regular);
        dgvItems.DefaultCellStyle.ForeColor = UITheme.TextPrimary;
        dgvItems.RowTemplate.Height = DpiHelper.Scale(28, factor);

        dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "STT", FillWeight = 12 });
        dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Khoản mục / Dịch vụ", FillWeight = 48 });
        dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ĐVT", FillWeight = 15 });
        dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "SL", FillWeight = 12 });
        dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Đơn giá (đ)", FillWeight = 25 });
        dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thành tiền (đ)", FillWeight = 28 });

        // Dòng 1: Tiền thuê ca sân (chỉ hiển thị nếu có tiền sân)
        int stt = 1;
        if (_invoice.CourtFee > 0)
        {
            dgvItems.Rows.Add(stt.ToString(), $"Tiền thuê sân ({_invoice.BookingCode})", "Ca", "1", _invoice.CourtFee.ToString("N0"), _invoice.CourtFee.ToString("N0"));
            stt++;
        }

        // Các dòng dịch vụ phụ thu / thực phẩm bổ sung / dụng cụ
        if (_invoice.ServiceDetails != null)
        {
            foreach (var svc in _invoice.ServiceDetails)
            {
                dgvItems.Rows.Add(stt.ToString(), svc.ServiceItemName, svc.Unit, svc.Quantity.ToString(), svc.UnitPrice.ToString("N0"), svc.TotalPrice.ToString("N0"));
                stt++;
            }
        }

        // 4. KHUNG TỔNG KẾT TÀI CHÍNH (HẠCH TOÁN 2 PHA)
        var pnlSummary = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(170, factor),
            BackColor = UITheme.LightBackground,
            Padding = new Padding(DpiHelper.Scale(16, factor)),
            Margin = new Padding(0, DpiHelper.Scale(12, factor), 0, 0)
        };
        pnlSummary.Paint += (s, e) =>
        {
            using var borderPen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, pnlSummary.Width - 1, pnlSummary.Height - 1);
        };

        string modeLabel = string.Equals(_invoice.SaleMode, "Direct", StringComparison.OrdinalIgnoreCase)
            ? "Bán lẻ trực tiếp tại quầy"
            : "Tất toán theo Bill đơn sân";

        string paymentLine = _invoice.PaymentMethod == BTLtruc_quan.Shared.Enums.PaymentMethod.Cash
            ? $"Hình thức: {_invoice.PaymentMethodName}  •  Khách đưa: {_invoice.CashGiven:N0} đ  •  Tiền thối lại: {_invoice.CashReturn:N0} đ"
            : $"Hình thức: {_invoice.PaymentMethodName}  •  Đã nhận đủ qua chuyển khoản / quét QR: {_invoice.FinalPaid:N0} đ";

        var lblCalc = new Label
        {
            Text = $"Chế độ: {modeLabel}\n" +
                   $"Tiền thuê sân gốc: {_invoice.CourtFee:N0} đ\n" +
                   $"Dịch vụ sân: {_invoice.ServiceFee:N0} đ  •  Thực phẩm & Dụng cụ: {_invoice.SupplementAmount:N0} đ\n" +
                   $"Giảm giá / Chiết khấu: -{_invoice.DiscountAmount:N0} đ\n" +
                   $"TỔNG HÓA ĐƠN: {_invoice.TotalAmount:N0} đ\n" +
                   $"Đã nộp cọc trước: -{_invoice.DepositPaid:N0} đ  •  THỰC THU TẠI QUẦY: {_invoice.FinalPaid:N0} đ\n" +
                   paymentLine,
            Font = new Font("Segoe UI", Math.Max(8.5f, 9.2f * factor), FontStyle.Regular),
            ForeColor = UITheme.TextPrimary,
            Dock = DockStyle.Fill
        };
        pnlSummary.Controls.Add(lblCalc);

        // 5. NÚT HÀNH ĐỘNG DƯỚI ĐÁY
        var pnlBottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = DpiHelper.Scale(56, factor),
            BackColor = UITheme.LightBackground,
            Padding = new Padding(DpiHelper.Scale(16, factor), DpiHelper.Scale(8, factor), DpiHelper.Scale(16, factor), DpiHelper.Scale(8, factor))
        };
        pnlBottom.Paint += (s, e) =>
        {
            using var borderPen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawLine(borderPen, 0, 0, pnlBottom.Width, 0);
        };

        var btnClose = new ModernButton
        {
            Text = "Đóng",
            IconChar = IconChar.Xmark,
            IconColor = UITheme.TextSecondary,
            ForeColor = UITheme.TextPrimary,
            BackgroundColor = Color.White,
            HoverColor = UITheme.HoverBackground,
            BorderColor = UITheme.BorderColor,
            BorderSize = 1f,
            Size = new Size(DpiHelper.Scale(110, factor), DpiHelper.Scale(38, factor)),
            Dock = DockStyle.Right
        };
        btnClose.Click += (s, e) => Close();

        var btnPrint = new ModernButton
        {
            Text = "In Phiếu Thu (PDF)",
            IconChar = IconChar.FilePdf,
            BackgroundColor = UITheme.Primary,
            HoverColor = UITheme.PrimaryDark,
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(165, factor), DpiHelper.Scale(38, factor)),
            Dock = DockStyle.Right,
            Margin = new Padding(0, 0, DpiHelper.Scale(10, factor), 0)
        };
        btnPrint.Click += (s, e) => ExportAndOpenPdfReceipt();

        var spacer = new Panel { Width = DpiHelper.Scale(10, factor), Dock = DockStyle.Right };
        pnlBottom.Controls.Add(btnPrint);
        pnlBottom.Controls.Add(spacer);
        pnlBottom.Controls.Add(btnClose);

        // Ghép nối giao diện
        pnlMain.Controls.Add(pnlSummary);
        pnlMain.Controls.Add(dgvItems);
        pnlMain.Controls.Add(pnlMeta);
        pnlMain.Controls.Add(pnlHeader);

        Controls.Add(pnlMain);
        Controls.Add(pnlBottom);
    }

    private void ExportAndOpenPdfReceipt()
    {
        string? pdfPrinter = PrinterSettings.InstalledPrinters
            .Cast<string>()
            .FirstOrDefault(p => p.Contains("Microsoft Print to PDF", StringComparison.OrdinalIgnoreCase));

        using var doc = CreateReceiptPrintDocument();

        if (string.IsNullOrWhiteSpace(pdfPrinter))
        {
            using var preview = new PrintPreviewDialog { Document = doc, Width = 900, Height = 700 };
            preview.ShowDialog(this);
            return;
        }

        using var sfd = new SaveFileDialog
        {
            Title = "Lưu phiếu thu hóa đơn PDF",
            Filter = "PDF Document (*.pdf)|*.pdf",
            FileName = $"{_invoice.InvoiceCode}.pdf",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };

        if (sfd.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(sfd.FileName))
            return;

        try
        {
            if (File.Exists(sfd.FileName))
            {
                File.Delete(sfd.FileName);
            }

            doc.PrinterSettings = new PrinterSettings
            {
                PrinterName = pdfPrinter,
                PrintToFile = true,
                PrintFileName = sfd.FileName
            };
            doc.PrintController = new StandardPrintController();
            doc.Print();

            MessageBox.Show(
                $"Đã xuất phiếu thu PDF chuẩn kèm mã QR thành công:\n{sfd.FileName}",
                "Xuất Phiếu Thu PDF",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Không thể xuất file PDF: {ex.Message}",
                "Lỗi Xuất PDF",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private PrintDocument CreateReceiptPrintDocument()
    {
        var doc = new PrintDocument
        {
            DocumentName = $"PhieuThu_{_invoice.InvoiceCode}"
        };
        doc.DefaultPageSettings.PaperSize = new PaperSize("A4", 827, 1169);
        doc.DefaultPageSettings.Margins = new Margins(45, 45, 45, 45);

        doc.PrintPage += (_, e) =>
        {
            if (e.Graphics == null) return;
            DrawPdfReceiptPage(e.Graphics, e.MarginBounds);
            e.HasMorePages = false;
        };
        return doc;
    }

    private string BuildReceiptQrPayload()
    {
        string branchName = !string.IsNullOrWhiteSpace(_invoice.BranchName) ? _invoice.BranchName : UserSession.BranchName;
        var sb = new StringBuilder();
        sb.AppendLine("SPORTCHAIN VN - PHIEU THU HOA DON");
        sb.AppendLine($"Ma HD: {_invoice.InvoiceCode}");
        if (!string.IsNullOrWhiteSpace(_invoice.BookingCode))
            sb.AppendLine($"Ma don: {_invoice.BookingCode}");
        sb.AppendLine($"Chi nhanh: {branchName}");
        sb.AppendLine($"Khach hang: {_invoice.CustomerName} ({_invoice.CustomerPhone})");
        sb.AppendLine($"Ngay lap: {_invoice.CreatedAt:dd/MM/yyyy HH:mm:ss}");
        sb.AppendLine($"Hinh thuc: {_invoice.PaymentMethodName}");
        sb.AppendLine($"Tong HD: {_invoice.TotalAmount:N0} d");
        if (_invoice.DepositPaid > 0)
            sb.AppendLine($"Da coc: {_invoice.DepositPaid:N0} d");
        sb.AppendLine($"Thuc thu: {_invoice.FinalPaid:N0} d");
        sb.AppendLine($"Thu ngan: {_invoice.CashierName}");

        if (_invoice.ServiceDetails != null && _invoice.ServiceDetails.Count > 0)
        {
            sb.Append("Dich vu: ");
            sb.Append(string.Join(", ", _invoice.ServiceDetails.Select(x => $"{x.ServiceItemName} x{x.Quantity}")));
        }

        return sb.ToString().Trim();
    }

    private void DrawPdfReceiptPage(Graphics g, Rectangle bounds)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using var fBrand = new Font("Segoe UI", 15f, FontStyle.Bold);
        using var fTitle = new Font("Segoe UI", 13f, FontStyle.Bold);
        using var fSub = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        using var fBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        using var fSmall = new Font("Segoe UI", 8.5f, FontStyle.Regular);
        using var fTotal = new Font("Segoe UI", 11f, FontStyle.Bold);

        using var brPrimary = new SolidBrush(UITheme.PrimaryDark);
        using var brText = new SolidBrush(Color.FromArgb(15, 23, 42));
        using var brMuted = new SolidBrush(Color.FromArgb(71, 85, 105));
        using var brHeaderBg = new SolidBrush(Color.FromArgb(241, 245, 249));
        using var penBorder = new Pen(Color.FromArgb(203, 213, 225), 1f);
        using var penDash = new Pen(Color.FromArgb(148, 163, 184), 1.2f) { DashStyle = DashStyle.Dash };

        int x = bounds.Left;
        int y = bounds.Top;
        int w = bounds.Width;

        // QR Code ở góc trên bên phải
        int qrSize = 115;
        int qrX = bounds.Right - qrSize;
        int qrY = y;
        using var qrBmp = QrCodeHelper.GenerateQrBitmap(BuildReceiptQrPayload(), pixelsPerModule: 6);
        g.DrawRectangle(penBorder, qrX - 4, qrY - 4, qrSize + 8, qrSize + 8);
        g.DrawImage(qrBmp, new Rectangle(qrX, qrY, qrSize, qrSize));
        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
        g.DrawString("Quét QR xem thông tin phiếu", fSmall, brMuted, new RectangleF(qrX - 10, qrY + qrSize + 8, qrSize + 20, 28), sfCenter);

        // Header thương hiệu + chi nhánh
        string branchName = !string.IsNullOrWhiteSpace(_invoice.BranchName) ? _invoice.BranchName : UserSession.BranchName;
        string branchPhone = !string.IsNullOrWhiteSpace(_invoice.BranchPhone) ? _invoice.BranchPhone : "1900 8888";
        string branchAddr = !string.IsNullOrWhiteSpace(_invoice.BranchAddress) ? _invoice.BranchAddress : $"Hệ thống cụm sân {branchName}";

        int headerTextW = w - qrSize - 24;
        g.DrawString("SPORTCHAIN VN - HỆ THỐNG SÂN THỂ THAO", fBrand, brPrimary, x, y);
        y += 28;
        g.DrawString($"Chi nhánh xuất HĐ: {branchName} • Hotline: {branchPhone}", fSub, brMuted, new RectangleF(x, y, headerTextW, 20));
        y += 18;
        g.DrawString($"Địa chỉ: {branchAddr}", fSub, brMuted, new RectangleF(x, y, headerTextW, 34));
        y += 38;
        g.DrawString("PHIẾU THU HÓA ĐƠN THANH TOÁN POS", fTitle, brText, x, y);
        y = Math.Max(y + 32, qrY + qrSize + 40);

        g.DrawLine(penDash, x, y, bounds.Right, y);
        y += 14;

        // Thông tin hóa đơn & khách hàng
        int col2X = x + w / 2 + 10;
        g.DrawString($"Mã hóa đơn: {_invoice.InvoiceCode}", fBold, brText, x, y);
        g.DrawString($"Khách hàng: {_invoice.CustomerName}", fBold, brText, col2X, y);
        y += 20;
        g.DrawString($"Mã đơn đặt: {(_invoice.BookingCode ?? "Bán lẻ tại quầy")}", fSub, brText, x, y);
        g.DrawString($"Số điện thoại: {_invoice.CustomerPhone}", fSub, brText, col2X, y);
        y += 20;
        g.DrawString($"Thời gian lập: {_invoice.CreatedAt:HH:mm:ss - dd/MM/yyyy}", fSub, brText, x, y);
        g.DrawString($"Thu ngân trực: {_invoice.CashierName}", fSub, brText, col2X, y);
        y += 20;
        g.DrawString($"Hình thức TT: {_invoice.PaymentMethodName}", fSub, brText, col2X, y);
        y += 28;

        // Bảng chi tiết dịch vụ
        int[] colW = { 42, w - 42 - 60 - 45 - 100 - 110, 60, 45, 100, 110 };
        string[] headers = { "STT", "Khoản mục / Dịch vụ", "ĐVT", "SL", "Đơn giá (đ)", "Thành tiền (đ)" };
        int rowH = 28;

        g.FillRectangle(brHeaderBg, x, y, w, rowH);
        g.DrawRectangle(penBorder, x, y, w, rowH);

        using var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        using var sfRight = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        using var sfMid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        int cx = x;
        for (int i = 0; i < headers.Length; i++)
        {
            var fmt = i >= 4 ? sfRight : (i is 0 or 2 or 3 ? sfMid : sfLeft);
            g.DrawString(headers[i], fBold, brText, new RectangleF(cx + 4, y, colW[i] - 8, rowH), fmt);
            if (i > 0) g.DrawLine(penBorder, cx, y, cx, y + rowH);
            cx += colW[i];
        }
        y += rowH;

        var rows = new List<string[]>();
        int stt = 1;
        if (_invoice.CourtFee > 0)
        {
            rows.Add(new[] { stt++.ToString(), $"Tiền thuê sân ({_invoice.BookingCode})", "Ca", "1", _invoice.CourtFee.ToString("N0"), _invoice.CourtFee.ToString("N0") });
        }
        if (_invoice.ServiceDetails != null)
        {
            foreach (var svc in _invoice.ServiceDetails)
            {
                rows.Add(new[] { stt++.ToString(), svc.ServiceItemName, svc.Unit, svc.Quantity.ToString(), svc.UnitPrice.ToString("N0"), svc.TotalPrice.ToString("N0") });
            }
        }

        foreach (var row in rows)
        {
            g.DrawRectangle(penBorder, x, y, w, rowH);
            cx = x;
            for (int i = 0; i < row.Length; i++)
            {
                var fmt = i >= 4 ? sfRight : (i is 0 or 2 or 3 ? sfMid : sfLeft);
                g.DrawString(row[i], fSub, brText, new RectangleF(cx + 4, y, colW[i] - 8, rowH), fmt);
                if (i > 0) g.DrawLine(penBorder, cx, y, cx, y + rowH);
                cx += colW[i];
            }
            y += rowH;
        }

        y += 18;

        // Khung tổng kết tài chính
        int sumH = 152;
        g.FillRectangle(brHeaderBg, x, y, w, sumH);
        g.DrawRectangle(penBorder, x, y, w, sumH);

        int sy = y + 12;
        int sx = x + 14;
        string modeLabel = string.Equals(_invoice.SaleMode, "Direct", StringComparison.OrdinalIgnoreCase)
            ? "Bán lẻ trực tiếp tại quầy"
            : "Tất toán theo Bill đơn sân";
        string paymentLine = _invoice.PaymentMethod == BTLtruc_quan.Shared.Enums.PaymentMethod.Cash
            ? $"Hình thức: {_invoice.PaymentMethodName} • Khách đưa: {_invoice.CashGiven:N0} đ • Thối lại: {_invoice.CashReturn:N0} đ"
            : $"Hình thức: {_invoice.PaymentMethodName} • Đã nhận chuyển khoản / QR: {_invoice.FinalPaid:N0} đ";

        g.DrawString($"Chế độ: {modeLabel}", fSub, brText, sx, sy); sy += 20;
        g.DrawString($"Tiền thuê sân gốc: {_invoice.CourtFee:N0} đ   •   Dịch vụ sân: {_invoice.ServiceFee:N0} đ   •   Thực phẩm & Dụng cụ: {_invoice.SupplementAmount:N0} đ", fSub, brText, sx, sy); sy += 20;
        g.DrawString($"Giảm giá / Chiết khấu: -{_invoice.DiscountAmount:N0} đ", fSub, brText, sx, sy); sy += 22;
        g.DrawString($"TỔNG HÓA ĐƠN: {_invoice.TotalAmount:N0} đ", fTotal, brText, sx, sy); sy += 24;
        g.DrawString($"Đã nộp cọc trước: -{_invoice.DepositPaid:N0} đ   •   THỰC THU TẠI QUẦY: {_invoice.FinalPaid:N0} đ", fBold, brPrimary, sx, sy); sy += 22;
        g.DrawString(paymentLine, fSmall, brMuted, sx, sy);

        y += sumH + 26;
        g.DrawString("Cảm ơn quý khách đã sử dụng dịch vụ tại SportChain VN!", fSmall, brMuted, new RectangleF(x, y, w, 20), sfCenter);
    }
}
