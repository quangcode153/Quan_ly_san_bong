using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Text;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.WinForms.Controls.Buttons;
using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Services.Endpoints;
using BTLtruc_quan.WinForms.Services.Network;
using FontAwesome.Sharp;

namespace BTLtruc_quan.WinForms.Forms;

/// <summary>
/// Hộp thoại Xem trước & Xuất Báo Cáo Doanh Thu (Tuần / Tháng / Quý / Năm)
/// Định dạng văn bản hành chính Việt Nam (khổ A4) + bảng chi tiết theo mẫu tham khảo.
/// Hỗ trợ xuất PDF (A4) và Excel (.csv UTF-8 BOM).
/// </summary>
public sealed class RevenueReportDialog : Form
{
    private readonly List<DashboardBranchItemDto> _branches;
    private readonly int? _initialBranchId;

    private ComboBox _cboPeriod = null!;
    private Label _lblSubPeriod = null!;
    private ComboBox _cboMonth = null!;
    private ComboBox _cboQuarter = null!;
    private Label _lblYear = null!;
    private NumericUpDown _numYear = null!;
    private ComboBox _cboBranch = null!;
    private ModernButton _btnReload = null!;
    private ModernButton _btnExportCsv = null!;
    private ModernButton _btnExportPdf = null!;
    private Label _lblStatus = null!;
    private Panel _pnlCanvasHost = null!;
    private Panel _pnlPagePreview = null!;

    private RevenueReportDto? _report;
    private bool _isLoading;

    public RevenueReportDialog(List<DashboardBranchItemDto> branches, int? initialBranchId = null)
    {
        _branches = branches ?? new List<DashboardBranchItemDto>();
        _initialBranchId = initialBranchId;
        InitializeDialog();
    }

    private void InitializeDialog()
    {
        float factor = DpiHelper.GetScaleFactor(this);

        Text = "SportChain VN — Xuất Báo Cáo Doanh Thu Hành Chính";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(DpiHelper.Scale(1060, factor), DpiHelper.Scale(780, factor));
        MinimumSize = new Size(DpiHelper.Scale(880, factor), DpiHelper.Scale(620, factor));
        BackColor = ColorTranslator.FromHtml("#E2E8F0");
        Font = new Font("Segoe UI", 9f);

        // 1. Thanh điều khiển lọc kỳ báo cáo (Top)
        var pnlTop = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(64, factor),
            BackColor = Color.White,
            Padding = new Padding(DpiHelper.Scale(16, factor), DpiHelper.Scale(12, factor), DpiHelper.Scale(16, factor), DpiHelper.Scale(10, factor))
        };
        pnlTop.Paint += (s, e) =>
        {
            using var pen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawLine(pen, 0, pnlTop.Height - 1, pnlTop.Width, pnlTop.Height - 1);
        };

        var flowTop = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.Transparent
        };

        var lblPeriod = new Label
        {
            Text = "Kỳ báo cáo:",
            Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, DpiHelper.Scale(8, factor), DpiHelper.Scale(6, factor), 0)
        };

        _cboPeriod = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = DpiHelper.Scale(105, factor),
            Margin = new Padding(0, DpiHelper.Scale(4, factor), DpiHelper.Scale(12, factor), 0)
        };
        _cboPeriod.Items.AddRange(new object[] { "Tuần này", "Tháng", "Quý", "Năm" });
        _cboPeriod.SelectedIndex = 2; // Mặc định Quý
        _cboPeriod.SelectedIndexChanged += (s, e) => UpdateSubPeriodVisibility();

        _lblSubPeriod = new Label
        {
            Text = "Quý:",
            Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, DpiHelper.Scale(8, factor), DpiHelper.Scale(6, factor), 0)
        };

        _cboMonth = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = DpiHelper.Scale(95, factor),
            Margin = new Padding(0, DpiHelper.Scale(4, factor), DpiHelper.Scale(12, factor), 0)
        };
        for (int m = 1; m <= 12; m++) _cboMonth.Items.Add($"Tháng {m:00}");
        _cboMonth.SelectedIndex = Math.Clamp(DateTime.Today.Month - 1, 0, 11);

        _cboQuarter = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = DpiHelper.Scale(85, factor),
            Margin = new Padding(0, DpiHelper.Scale(4, factor), DpiHelper.Scale(12, factor), 0)
        };
        for (int q = 1; q <= 4; q++) _cboQuarter.Items.Add($"Quý {q}");
        _cboQuarter.SelectedIndex = Math.Clamp(((DateTime.Today.Month - 1) / 3), 0, 3);

        _lblYear = new Label
        {
            Text = "Năm:",
            Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, DpiHelper.Scale(8, factor), DpiHelper.Scale(6, factor), 0)
        };

        _numYear = new NumericUpDown
        {
            Minimum = 2020,
            Maximum = 2035,
            Value = Math.Clamp(DateTime.Today.Year, 2020, 2035),
            Width = DpiHelper.Scale(72, factor),
            Margin = new Padding(0, DpiHelper.Scale(4, factor), DpiHelper.Scale(12, factor), 0)
        };

        var lblScope = new Label
        {
            Text = "Phạm vi:",
            Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, DpiHelper.Scale(8, factor), DpiHelper.Scale(6, factor), 0)
        };

        _cboBranch = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = DpiHelper.Scale(230, factor),
            Margin = new Padding(0, DpiHelper.Scale(4, factor), DpiHelper.Scale(12, factor), 0)
        };
        bool isSuperAdmin = MainForm.IsSuperAdminRole(UserSession.Role);
        if (isSuperAdmin)
        {
            _cboBranch.Items.Add("Toàn bộ các chi nhánh");
            int selIdx = 0;
            foreach (var b in _branches)
            {
                _cboBranch.Items.Add($"[{b.BranchId}] {b.BranchName}");
                if (_initialBranchId.HasValue && b.BranchId == _initialBranchId.Value)
                    selIdx = _cboBranch.Items.Count - 1;
            }
            _cboBranch.SelectedIndex = selIdx;
        }
        else
        {
            _cboBranch.Items.Add($"[{UserSession.BranchId}] {UserSession.BranchName}");
            _cboBranch.SelectedIndex = 0;
            _cboBranch.Enabled = false;
        }

        _btnReload = new ModernButton
        {
            Text = "Xem báo cáo",
            IconChar = IconChar.Rotate,
            BackgroundColor = UITheme.Primary,
            HoverColor = UITheme.PrimaryDark,
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(132, factor), DpiHelper.Scale(34, factor)),
            Margin = new Padding(0, DpiHelper.Scale(1, factor), 0, 0)
        };
        _btnReload.Click += async (s, e) => await LoadReportAsync();

        flowTop.Controls.AddRange(new Control[]
        {
            lblPeriod, _cboPeriod, _lblSubPeriod, _cboMonth, _cboQuarter,
            _lblYear, _numYear, lblScope, _cboBranch, _btnReload
        });
        pnlTop.Controls.Add(flowTop);

        // 2. Thanh nút hành động (Bottom)
        var pnlBottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = DpiHelper.Scale(62, factor),
            BackColor = Color.White,
            Padding = new Padding(DpiHelper.Scale(16, factor), DpiHelper.Scale(11, factor), DpiHelper.Scale(16, factor), DpiHelper.Scale(11, factor))
        };
        pnlBottom.Paint += (s, e) =>
        {
            using var pen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawLine(pen, 0, 0, pnlBottom.Width, 0);
        };

        _lblStatus = new Label
        {
            Text = "Đang tải dữ liệu báo cáo...",
            ForeColor = UITheme.TextSecondary,
            Font = new Font("Segoe UI", 9f),
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var btnClose = new ModernButton
        {
            Text = "Đóng",
            BackgroundColor = ColorTranslator.FromHtml("#F1F5F9"),
            HoverColor = ColorTranslator.FromHtml("#E2E8F0"),
            ForeColor = UITheme.TextPrimary,
            Size = new Size(DpiHelper.Scale(95, factor), DpiHelper.Scale(38, factor)),
            Dock = DockStyle.Right
        };
        btnClose.Click += (s, e) => Close();

        _btnExportCsv = new ModernButton
        {
            Text = "Xuất Excel (.csv)",
            IconChar = IconChar.FileExcel,
            BackgroundColor = ColorTranslator.FromHtml("#059669"),
            HoverColor = ColorTranslator.FromHtml("#047857"),
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(158, factor), DpiHelper.Scale(38, factor)),
            Dock = DockStyle.Right,
            Enabled = false
        };
        _btnExportCsv.Click += (s, e) => ExportCsv();

        _btnExportPdf = new ModernButton
        {
            Text = "Xuất Báo Cáo PDF (A4)",
            IconChar = IconChar.FilePdf,
            BackgroundColor = ColorTranslator.FromHtml("#2563EB"),
            HoverColor = ColorTranslator.FromHtml("#1D4ED8"),
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(195, factor), DpiHelper.Scale(38, factor)),
            Dock = DockStyle.Right,
            Enabled = false
        };
        _btnExportPdf.Click += (s, e) => ExportPdf();

        pnlBottom.Controls.Add(_lblStatus);
        pnlBottom.Controls.Add(_btnExportPdf);
        pnlBottom.Controls.Add(new Panel { Width = DpiHelper.Scale(10, factor), Dock = DockStyle.Right });
        pnlBottom.Controls.Add(_btnExportCsv);
        pnlBottom.Controls.Add(new Panel { Width = DpiHelper.Scale(10, factor), Dock = DockStyle.Right });
        pnlBottom.Controls.Add(btnClose);

        // 3. Vùng xem trước văn bản hành chính khổ A4
        _pnlCanvasHost = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = ColorTranslator.FromHtml("#CBD5E1"),
            Padding = new Padding(DpiHelper.Scale(20, factor))
        };

        _pnlPagePreview = new Panel
        {
            BackColor = Color.White,
            Size = new Size(DpiHelper.Scale(820, factor), DpiHelper.Scale(1160, factor)),
            Location = new Point(DpiHelper.Scale(20, factor), DpiHelper.Scale(20, factor))
        };
        _pnlPagePreview.Paint += (s, e) => DrawPreviewCanvas(e.Graphics);

        _pnlCanvasHost.Controls.Add(_pnlPagePreview);
        _pnlCanvasHost.SizeChanged += (s, e) => CenterPreviewPage();

        Controls.Add(_pnlCanvasHost);
        Controls.Add(pnlBottom);
        Controls.Add(pnlTop);

        UpdateSubPeriodVisibility();
        Shown += async (s, e) =>
        {
            CenterPreviewPage();
            await LoadReportAsync();
        };
    }

    private void CenterPreviewPage()
    {
        if (_pnlCanvasHost == null || _pnlPagePreview == null) return;
        int x = Math.Max(16, (_pnlCanvasHost.ClientSize.Width - _pnlPagePreview.Width) / 2);
        _pnlPagePreview.Left = x;
    }

    private void UpdateSubPeriodVisibility()
    {
        int idx = _cboPeriod.SelectedIndex;
        // 0: Tuần, 1: Tháng, 2: Quý, 3: Năm
        _lblSubPeriod.Visible = idx is 1 or 2;
        _lblSubPeriod.Text = idx == 1 ? "Tháng:" : "Quý:";
        _cboMonth.Visible = idx == 1;
        _cboQuarter.Visible = idx == 2;
        _lblYear.Visible = idx != 0;
        _numYear.Visible = idx != 0;
    }

    private async Task LoadReportAsync()
    {
        if (_isLoading) return;
        _isLoading = true;
        _btnReload.Enabled = false;
        _btnExportPdf.Enabled = false;
        _btnExportCsv.Enabled = false;
        _lblStatus.Text = "Đang tổng hợp dữ liệu doanh thu...";

        try
        {
            string periodType = _cboPeriod.SelectedIndex switch
            {
                0 => "week",
                1 => "month",
                2 => "quarter",
                3 => "year",
                _ => "quarter"
            };
            int year = (int)_numYear.Value;
            int? month = periodType == "month" ? _cboMonth.SelectedIndex + 1 : null;
            int? quarter = periodType == "quarter" ? _cboQuarter.SelectedIndex + 1 : null;

            int? branchId = null;
            if (!MainForm.IsSuperAdminRole(UserSession.Role))
            {
                branchId = UserSession.BranchId > 0 ? UserSession.BranchId : 1;
            }
            else if (_cboBranch.SelectedIndex > 0)
            {
                string txt = _cboBranch.SelectedItem?.ToString() ?? "";
                var matched = _branches.FirstOrDefault(b => txt.StartsWith($"[{b.BranchId}]"));
                if (matched != null) branchId = matched.BranchId;
            }

            string preparedBy = string.IsNullOrWhiteSpace(UserSession.FullName)
                ? "Quản trị viên Hệ thống"
                : UserSession.FullName;

            var report = await PosApiService.GetRevenueReportAsync(branchId, periodType, year, quarter, month, preparedBy);
            if (IsDisposed) return;

            _report = report;
            AdjustPreviewHeight();
            _pnlPagePreview.Invalidate();
            _lblStatus.Text = $"Đã tải: {report.TotalInvoices:N0} hóa đơn • Thực thu: {report.TotalRevenue:N0} đ • {report.ScopeLabel}";
            _btnExportPdf.Enabled = true;
            _btnExportCsv.Enabled = true;
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                _lblStatus.Text = $"Lỗi tải báo cáo: {ex.Message}";
                MessageBox.Show($"Không thể tải báo cáo doanh thu:\n{ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally
        {
            if (!IsDisposed) _btnReload.Enabled = true;
            _isLoading = false;
        }
    }

    private void AdjustPreviewHeight()
    {
        if (_report == null || IsDisposed) return;
        float factor = DpiHelper.GetScaleFactor(this);
        int pad = DpiHelper.Scale(34, factor);
        float contentW = Math.Max(200f, _pnlPagePreview.Width - pad * 2);

        float usedHeight;
        using (var g = _pnlPagePreview.CreateGraphics())
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var rect = new RectangleF(pad, pad, contentW, 20000f);
            int dummyIdx = 0;
            DrawReportDocument(g, _report, rect, ref dummyIdx, isFirstPage: true, drawAllItems: true, out float usedBottom, dryRun: true);
            usedHeight = usedBottom + pad;
        }

        _pnlPagePreview.Height = Math.Max(DpiHelper.Scale(1160, factor), (int)Math.Ceiling(usedHeight));
        CenterPreviewPage();
    }

    private void DrawPreviewCanvas(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(Color.White);

        using var borderPen = new Pen(ColorTranslator.FromHtml("#94A3B8"), 1f);
        g.DrawRectangle(borderPen, 0, 0, _pnlPagePreview.Width - 1, _pnlPagePreview.Height - 1);

        if (_report == null)
        {
            using var f = new Font("Segoe UI", 10f, FontStyle.Italic);
            using var b = new SolidBrush(UITheme.TextMuted);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Đang tải dữ liệu báo cáo doanh thu...", f, b, _pnlPagePreview.ClientRectangle, sf);
            return;
        }

        float factor = DpiHelper.GetScaleFactor(this);
        int pad = DpiHelper.Scale(34, factor);
        var rect = new RectangleF(pad, pad, _pnlPagePreview.Width - pad * 2, _pnlPagePreview.Height - pad * 2);
        int dummyIdx = 0;
        DrawReportDocument(g, _report, rect, ref dummyIdx, isFirstPage: true, drawAllItems: true, out _, dryRun: false);
    }

    private void ExportPdf()
    {
        if (_report == null) return;

        string? pdfPrinter = PrinterSettings.InstalledPrinters
            .Cast<string>()
            .FirstOrDefault(p => p.Contains("Microsoft Print to PDF", StringComparison.OrdinalIgnoreCase));

        using var doc = CreatePrintDocument(_report);

        if (string.IsNullOrWhiteSpace(pdfPrinter))
        {
            using var preview = new PrintPreviewDialog { Document = doc, Width = 960, Height = 720 };
            preview.ShowDialog(this);
            return;
        }

        using var sfd = new SaveFileDialog
        {
            Title = "Lưu báo cáo doanh thu hành chính (PDF A4)",
            Filter = "PDF Document (*.pdf)|*.pdf",
            FileName = $"BaoCaoDoanhThu_{_report.PeriodType.ToUpperInvariant()}_{_report.PreparedDate:yyyyMMdd_HHmm}.pdf",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };

        if (sfd.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(sfd.FileName))
            return;

        try
        {
            if (File.Exists(sfd.FileName)) File.Delete(sfd.FileName);

            doc.PrinterSettings = new PrinterSettings
            {
                PrinterName = pdfPrinter,
                PrintToFile = true,
                PrintFileName = sfd.FileName
            };
            doc.PrintController = new StandardPrintController();
            doc.Print();

            MessageBox.Show(
                $"Đã xuất báo cáo doanh thu PDF khổ A4 thành công:\n{sfd.FileName}",
                "Xuất Báo Cáo PDF",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể xuất file PDF: {ex.Message}", "Lỗi Xuất PDF", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private PrintDocument CreatePrintDocument(RevenueReportDto report)
    {
        var doc = new PrintDocument { DocumentName = $"BaoCaoDoanhThu_{report.ReportNumber}" };
        doc.DefaultPageSettings.PaperSize = new PaperSize("A4", 827, 1169);
        doc.DefaultPageSettings.Margins = new Margins(40, 40, 40, 40);

        int nextItemIndex = 0;
        bool isFirstPage = true;

        doc.BeginPrint += (_, _) =>
        {
            nextItemIndex = 0;
            isFirstPage = true;
        };

        doc.PrintPage += (_, e) =>
        {
            if (e.Graphics == null) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            var bounds = new RectangleF(
                e.MarginBounds.Left,
                e.MarginBounds.Top,
                e.MarginBounds.Width,
                e.MarginBounds.Height);

            bool hasMore = DrawReportDocument(e.Graphics, report, bounds, ref nextItemIndex, isFirstPage, drawAllItems: false, out float _, dryRun: false);
            isFirstPage = false;
            e.HasMorePages = hasMore;
        };

        return doc;
    }

    private static float MeasureCellHeight(Graphics g, string text, Font font, float cellWidth, float horizontalPad, StringFormat sf, float minHeight, float verticalPad = 6f)
    {
        float availW = Math.Max(8f, cellWidth - horizontalPad * 2f);
        SizeF measured = g.MeasureString(string.IsNullOrEmpty(text) ? " " : text, font, new SizeF(availW, 4000f), sf);
        return Math.Max(minHeight, (float)Math.Ceiling(measured.Height) + verticalPad);
    }

    private static float MeasureRowHeight(Graphics g, string[] values, float[] colRatios, float totalWidth, Font font, float horizontalPad, StringFormat[] formats, float minHeight, float verticalPad = 6f)
    {
        float rowH = minHeight;
        for (int i = 0; i < colRatios.Length; i++)
        {
            float cw = totalWidth * colRatios[i];
            float h = MeasureCellHeight(g, values[i], font, cw, horizontalPad, formats[i], minHeight, verticalPad);
            if (h > rowH) rowH = h;
        }
        return rowH;
    }

    private static bool DrawReportDocument(
        Graphics g,
        RevenueReportDto r,
        RectangleF bounds,
        ref int itemIndex,
        bool isFirstPage,
        bool drawAllItems,
        out float usedBottom,
        bool dryRun)
    {
        float x = bounds.Left;
        float w = bounds.Width;
        float y = bounds.Top;
        float bottomLimit = bounds.Bottom;

        Color navy = ColorTranslator.FromHtml("#0F172A");
        Color blue = ColorTranslator.FromHtml("#3B82F6");
        Color darkBlue = ColorTranslator.FromHtml("#1E3A8A");
        Color muted = ColorTranslator.FromHtml("#475569");
        Color lightBg = ColorTranslator.FromHtml("#F1F5F9");
        Color zebraBg = ColorTranslator.FromHtml("#F8FAFC");
        Color borderColor = ColorTranslator.FromHtml("#CBD5E1");

        using var fOrg = new Font("Times New Roman", 9.5f, FontStyle.Bold);
        using var fOrgSub = new Font("Times New Roman", 8.5f, FontStyle.Regular);
        using var fMotto = new Font("Times New Roman", 9.5f, FontStyle.Bold);
        using var fMottoSub = new Font("Times New Roman", 9f, FontStyle.Bold | FontStyle.Italic);
        using var fTitle = new Font("Times New Roman", 14.5f, FontStyle.Bold);
        using var fSubTitle = new Font("Times New Roman", 9.5f, FontStyle.Italic);
        using var fSec = new Font("Times New Roman", 10f, FontStyle.Bold);
        using var fBold = new Font("Times New Roman", 8.8f, FontStyle.Bold);
        using var fReg = new Font("Times New Roman", 8.5f, FontStyle.Regular);
        using var fSmall = new Font("Times New Roman", 7.8f, FontStyle.Regular);
        using var fSmallBold = new Font("Times New Roman", 7.8f, FontStyle.Bold);
        using var fTotalBox = new Font("Times New Roman", 11f, FontStyle.Bold);

        using var bNavy = new SolidBrush(navy);
        using var bBlue = new SolidBrush(blue);
        using var bDarkBlue = new SolidBrush(darkBlue);
        using var bMuted = new SolidBrush(muted);
        using var bLight = new SolidBrush(lightBg);
        using var bZebra = new SolidBrush(zebraBg);
        using var pBorder = new Pen(borderColor, 0.8f);
        using var pLine = new Pen(navy, 1f);

        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.Word };
        using var sfCenterNoWrap = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        using var sfLeftWrap = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.Word };
        using var sfRightNoWrap = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        using var sfComment = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Near, Trimming = StringTrimming.Word };

        float lhOrg = fOrg.GetHeight(g) + 2f;
        float lhOrgSub = fOrgSub.GetHeight(g) + 2f;
        float lhSmall = fSmall.GetHeight(g) + 2f;
        float lhSubTitle = fSubTitle.GetHeight(g) + 2f;
        float lhTitle = fTitle.GetHeight(g) + 4f;
        float lhSec = fSec.GetHeight(g) + 4f;
        float lhBold = fBold.GetHeight(g) + 3f;
        float lhReg = fReg.GetHeight(g) + 3f;
        float minSmallRowH = Math.Max(20f, fSmall.GetHeight(g) + 8f);
        float minHeaderRowH = Math.Max(24f, fSmallBold.GetHeight(g) + 8f);

        if (isFirstPage)
        {
            // A. QUỐC HIỆU & TIÊU NGỮ HÀNH CHÍNH VIỆT NAM
            float leftW = w * 0.44f;
            float rightX = x + w * 0.46f;
            float rightW = w * 0.54f;
            float lineY = y + lhOrg + lhOrgSub + 2f;

            if (!dryRun)
            {
                g.DrawString("CÔNG TY CP SPORTCHAIN VN", fOrg, bNavy, new RectangleF(x, y, leftW, lhOrg), sfCenter);
                g.DrawString("HỆ THỐNG QUẢN LÝ SÂN THỂ THAO", fOrgSub, bMuted, new RectangleF(x, y + lhOrg, leftW, lhOrgSub), sfCenter);
                g.DrawLine(pLine, x + leftW * 0.25f, lineY, x + leftW * 0.75f, lineY);
                g.DrawString($"Số: {r.ReportNumber}", fSmall, bMuted, new RectangleF(x, lineY + 3f, leftW, lhSmall), sfCenter);

                g.DrawString("CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM", fMotto, bNavy, new RectangleF(rightX, y, rightW, lhOrg), sfCenter);
                g.DrawString("Độc lập - Tự do - Hạnh phúc", fMottoSub, bNavy, new RectangleF(rightX, y + lhOrg, rightW, lhOrgSub), sfCenter);
                g.DrawLine(pLine, rightX + rightW * 0.24f, lineY, rightX + rightW * 0.76f, lineY);
                g.DrawString($"Ngày {r.PreparedDate:dd} tháng {r.PreparedDate:MM} năm {r.PreparedDate:yyyy}", fSubTitle, bMuted, new RectangleF(rightX, lineY + 3f, rightW, lhSubTitle), sfCenter);
            }

            y = lineY + Math.Max(lhSmall, lhSubTitle) + 14f;

            // B. TIÊU ĐỀ BÁO CÁO
            float subTitleH = MeasureCellHeight(g, $"{r.PeriodRangeLabel}  •  Phạm vi: {r.ScopeLabel}", fSubTitle, w, 0f, sfCenter, lhSubTitle, 4f);
            if (!dryRun)
            {
                g.DrawString(r.PeriodTitle, fTitle, bDarkBlue, new RectangleF(x, y, w, lhTitle), sfCenter);
                g.DrawString($"{r.PeriodRangeLabel}  •  Phạm vi: {r.ScopeLabel}", fSubTitle, bMuted, new RectangleF(x, y + lhTitle, w, subTitleH), sfCenter);
            }
            y += lhTitle + subTitleH + 10f;

            // C. KHỐI ĐẦU BẢNG (theo form tham khảo: Người lập | Ngày lập | [Tổng doanh thu])
            float infoLeftW = w * 0.56f;
            float colPersonW = infoLeftW * 0.56f;
            float colDateW = infoLeftW * 0.44f;
            float boxGap = 14f;
            float revBoxX = x + infoLeftW + boxGap;
            float revBoxW = w - infoLeftW - boxGap;
            float revLabelW = revBoxW * 0.44f;
            float revValW = revBoxW - revLabelW;
            float infoValH = Math.Max(26f, lhReg + 8f);
            float revBoxH = Math.Max(34f, fTotalBox.GetHeight(g) + 14f);

            if (!dryRun)
            {
                g.DrawString("Người lập báo cáo", fBold, bNavy, new RectangleF(x, y, colPersonW, lhBold), sfCenter);
                g.DrawString("Ngày lập", fBold, bNavy, new RectangleF(x + colPersonW, y, colDateW, lhBold), sfCenter);

                g.FillRectangle(bLight, x, y + lhBold, colPersonW, infoValH);
                g.FillRectangle(bLight, x + colPersonW, y + lhBold, colDateW, infoValH);
                g.DrawRectangle(pBorder, x, y + lhBold, colPersonW, infoValH);
                g.DrawRectangle(pBorder, x + colPersonW, y + lhBold, colDateW, infoValH);
                g.DrawString(r.PreparedByName, fReg, bNavy, new RectangleF(x + 6, y + lhBold, colPersonW - 12, infoValH), sfCenter);
                g.DrawString($"{r.PreparedDate:dd/MM/yyyy}", fReg, bNavy, new RectangleF(x + colPersonW + 4, y + lhBold, colDateW - 8, infoValH), sfCenter);

                // Hộp Tổng doanh thu nổi bật màu xanh
                float boxY = y + Math.Max(0f, (lhBold + infoValH - revBoxH) / 2f);
                g.FillRectangle(bBlue, revBoxX, boxY, revLabelW, revBoxH);
                g.DrawRectangle(pBorder, revBoxX, boxY, revBoxW, revBoxH);
                g.DrawString("Tổng doanh thu", fBold, Brushes.White, new RectangleF(revBoxX + 4, boxY, revLabelW - 8, revBoxH), sfCenter);
                g.DrawString($"{r.TotalRevenue:N0} đ", fTotalBox, bDarkBlue, new RectangleF(revBoxX + revLabelW + 4, boxY, revValW - 10, revBoxH), sfRightNoWrap);
            }

            y += Math.Max(lhBold + infoValH, revBoxH) + 12f;

            // Thanh tóm tắt chỉ tiêu phụ
            string summaryStrip =
                $"Tổng hóa đơn: {r.TotalInvoices:N0}   |   Tiền sân: {r.CourtFeeTotal:N0} đ   |   " +
                $"Bán quầy & DV: {r.SupplementTotal:N0} đ   |   Tổng giảm: {r.TotalDiscount:N0} đ\n" +
                $"Tiền mặt: {r.CashTotal:N0} đ   |   Chuyển khoản / Online: {r.TransferTotal:N0} đ";
            float stripH = MeasureCellHeight(g, summaryStrip, fSmallBold, w, 8f, sfCenter, minHeaderRowH, 10f);
            if (!dryRun)
            {
                g.FillRectangle(bZebra, x, y, w, stripH);
                g.DrawRectangle(pBorder, x, y, w, stripH);
                g.DrawString(summaryStrip, fSmallBold, bNavy, new RectangleF(x + 8, y, w - 16, stripH), sfCenter);
            }
            y += stripH + 12f;

            // D. BẢNG I: TỔNG HỢP THEO CHI NHÁNH
            if (!dryRun)
                g.DrawString("I. TỔNG HỢP DOANH THU THEO CHI NHÁNH", fSec, bNavy, new RectangleF(x, y, w, lhSec), sfLeftWrap);
            y += lhSec + 3f;

            float[] brCols = { 0.05f, 0.27f, 0.08f, 0.13f, 0.12f, 0.12f, 0.10f, 0.13f };
            string[] brHeaders = { "STT", "Chi nhánh", "Số HĐ", "Tiền sân", "Quầy & DV", "Tổng", "Giảm giá", "Thực thu" };
            StringFormat[] brHdrFormats = { sfCenter, sfCenter, sfCenter, sfCenter, sfCenter, sfCenter, sfCenter, sfCenter };
            StringFormat[] brFormats = { sfCenterNoWrap, sfLeftWrap, sfCenterNoWrap, sfRightNoWrap, sfRightNoWrap, sfRightNoWrap, sfRightNoWrap, sfRightNoWrap };

            float brHeaderH = MeasureRowHeight(g, brHeaders, brCols, w, fSmallBold, 3f, brHdrFormats, minHeaderRowH, 8f);
            float cx = x;
            if (!dryRun)
            {
                for (int i = 0; i < brCols.Length; i++)
                {
                    float cw = w * brCols[i];
                    g.FillRectangle(bLight, cx, y, cw, brHeaderH);
                    g.DrawRectangle(pBorder, cx, y, cw, brHeaderH);
                    g.DrawString(brHeaders[i], fSmallBold, bNavy, new RectangleF(cx + 3, y, cw - 6, brHeaderH), sfCenter);
                    cx += cw;
                }
            }
            y += brHeaderH;

            for (int idx = 0; idx < r.BranchRows.Count; idx++)
            {
                var br = r.BranchRows[idx];
                string[] vals =
                {
                    (idx + 1).ToString(),
                    br.BranchName,
                    br.InvoiceCount.ToString("N0"),
                    br.CourtFee.ToString("N0"),
                    br.SupplementAmount.ToString("N0"),
                    br.GrossAmount.ToString("N0"),
                    br.DiscountAmount.ToString("N0"),
                    br.NetAmount.ToString("N0")
                };
                float rh = MeasureRowHeight(g, vals, brCols, w, fSmall, 4f, brFormats, minSmallRowH, 10f);
                if (!dryRun)
                {
                    if (idx % 2 == 1) g.FillRectangle(bZebra, x, y, w, rh);
                    cx = x;
                    for (int i = 0; i < brCols.Length; i++)
                    {
                        float cw = w * brCols[i];
                        g.DrawRectangle(pBorder, cx, y, cw, rh);
                        g.DrawString(vals[i], fSmall, bNavy, new RectangleF(cx + 4, y, cw - 8, rh), brFormats[i]);
                        cx += cw;
                    }
                }
                y += rh;
            }

            // Dòng tổng cộng Bảng I
            {
                string[] sumVals =
                {
                    "",
                    "TỔNG CỘNG",
                    r.TotalInvoices.ToString("N0"),
                    r.CourtFeeTotal.ToString("N0"),
                    r.SupplementTotal.ToString("N0"),
                    r.GrossTotal.ToString("N0"),
                    r.TotalDiscount.ToString("N0"),
                    r.TotalRevenue.ToString("N0")
                };
                float rh = MeasureRowHeight(g, sumVals, brCols, w, fSmallBold, 4f, brFormats, minSmallRowH + 2f, 7f);
                if (!dryRun)
                {
                    g.FillRectangle(bLight, x, y, w, rh);
                    cx = x;
                    for (int i = 0; i < brCols.Length; i++)
                    {
                        float cw = w * brCols[i];
                        g.DrawRectangle(pBorder, cx, y, cw, rh);
                        g.DrawString(sumVals[i], fSmallBold, bDarkBlue, new RectangleF(cx + 4, y, cw - 8, rh), brFormats[i]);
                        cx += cw;
                    }
                }
                y += rh + 14f;
            }

            // E. TIÊU ĐỀ BẢNG II: CHI TIẾT HẠNG MỤC / SẢN PHẨM (theo form tham khảo Ảnh 2)
            if (!dryRun)
                g.DrawString("II. CHI TIẾT DOANH THU THEO HẠNG MỤC / SẢN PHẨM", fSec, bNavy, new RectangleF(x, y, w, lhSec), sfLeftWrap);
            y += lhSec + 3f;
        }
        else
        {
            if (!dryRun)
                g.DrawString($"II. CHI TIẾT DOANH THU (tiếp theo — {r.ReportNumber})", fSec, bNavy, new RectangleF(x, y, w, lhSec), sfLeftWrap);
            y += lhSec + 3f;
        }

        // Cột Bảng II sát form tham khảo: Mã hàng | Tên sản phẩm | Mô tả | Giá | SL | Tổng | Giảm giá | Tổng giảm | Thực thu
        float[] itCols = { 0.085f, 0.23f, 0.21f, 0.085f, 0.045f, 0.095f, 0.065f, 0.085f, 0.10f };
        string[] itHeaders = { "Mã hàng", "Tên sản phẩm / Hạng mục", "Mô tả", "Giá TB", "SL", "Tổng", "Giảm %", "Tổng giảm", "Thực thu" };
        StringFormat[] itHdrFormats = { sfCenter, sfCenter, sfCenter, sfCenter, sfCenter, sfCenter, sfCenter, sfCenter, sfCenter };
        StringFormat[] itFormats = { sfCenterNoWrap, sfLeftWrap, sfLeftWrap, sfRightNoWrap, sfCenterNoWrap, sfRightNoWrap, sfCenterNoWrap, sfRightNoWrap, sfRightNoWrap };

        float itHeaderH = MeasureRowHeight(g, itHeaders, itCols, w, fSmallBold, 2f, itHdrFormats, minHeaderRowH, 8f);
        float itX = x;
        if (!dryRun)
        {
            for (int i = 0; i < itCols.Length; i++)
            {
                float cw = w * itCols[i];
                g.FillRectangle(bLight, itX, y, cw, itHeaderH);
                g.DrawRectangle(pBorder, itX, y, cw, itHeaderH);
                g.DrawString(itHeaders[i], fSmallBold, bNavy, new RectangleF(itX + 2, y, cw - 4, itHeaderH), sfCenter);
                itX += cw;
            }
        }
        y += itHeaderH;

        if (r.Items.Count == 0 && itemIndex == 0)
        {
            float emptyH = Math.Max(26f, minSmallRowH + 4f);
            if (!dryRun)
            {
                g.DrawRectangle(pBorder, x, y, w, emptyH);
                g.DrawString("Chưa phát sinh dữ liệu doanh thu trong kỳ báo cáo này.", fSmall, bMuted, new RectangleF(x, y, w, emptyH), sfCenter);
            }
            y += emptyH;
        }
        else
        {
            while (itemIndex < r.Items.Count)
            {
                var it = r.Items[itemIndex];
                string[] vals =
                {
                    it.Code,
                    it.Name,
                    it.Description,
                    it.UnitPrice.ToString("N0"),
                    it.Quantity.ToString("N0"),
                    it.GrossAmount.ToString("N0"),
                    $"{it.DiscountPercent:0.#}%",
                    it.DiscountAmount.ToString("N0"),
                    it.NetAmount.ToString("N0")
                };

                float itemRowH = MeasureRowHeight(g, vals, itCols, w, fSmall, 4f, itFormats, minSmallRowH, 11f);
                if (!drawAllItems && y + itemRowH > bottomLimit - 24f)
                {
                    usedBottom = y;
                    return true; // còn trang tiếp theo
                }

                if (!dryRun)
                {
                    if (itemIndex % 2 == 1) g.FillRectangle(bZebra, x, y, w, itemRowH);
                    itX = x;
                    for (int i = 0; i < itCols.Length; i++)
                    {
                        float cw = w * itCols[i];
                        g.DrawRectangle(pBorder, itX, y, cw, itemRowH);
                        g.DrawString(vals[i], fSmall, bNavy, new RectangleF(itX + 4, y, cw - 8, itemRowH), itFormats[i]);
                        itX += cw;
                    }
                }
                y += itemRowH;
                itemIndex++;
            }
        }

        // F. PHẦN NHẬN XÉT & KÝ XÁC NHẬN HÀNH CHÍNH
        var topBranch = r.BranchRows.OrderByDescending(b => b.NetAmount).FirstOrDefault();
        double courtShare = r.GrossTotal > 0 ? Math.Round((double)(r.CourtFeeTotal * 100m / r.GrossTotal), 1) : 0;
        double suppShare = r.GrossTotal > 0 ? Math.Round((double)(r.SupplementTotal * 100m / r.GrossTotal), 1) : 0;
        string comment = r.TotalInvoices > 0
            ? $"Trong kỳ báo cáo, toàn phạm vi ghi nhận {r.TotalInvoices:N0} hóa đơn với tổng thực thu {r.TotalRevenue:N0} đ " +
              $"(tiền thuê sân chiếm {courtShare:0.#}%, sản phẩm/dịch vụ quầy chiếm {suppShare:0.#}%). " +
              (topBranch != null ? $"Đơn vị dẫn đầu: {topBranch.BranchName} ({topBranch.NetAmount:N0} đ)." : "")
            : "Trong kỳ báo cáo chưa ghi nhận hóa đơn phát sinh.";

        float commentH = MeasureCellHeight(g, comment, fReg, w, 0f, sfComment, lhReg * 1.6f, 6f);
        float sigGap = Math.Max(54f, lhBold * 3.5f);
        float footerH = 14f + lhSec + 4f + commentH + 12f + lhBold + lhSubTitle + sigGap + lhBold + 8f;

        // Nếu không đủ chỗ cho phần nhận xét + chữ ký trên trang in A4 -> sang trang mới
        if (!drawAllItems && y + footerH > bottomLimit)
        {
            usedBottom = y;
            return true;
        }

        y += 14f;
        if (!dryRun)
        {
            g.DrawString("III. NHẬN XÉT TÓM TẮT", fSec, bNavy, new RectangleF(x, y, w, lhSec), sfLeftWrap);
            g.DrawString(comment, fReg, bNavy, new RectangleF(x, y + lhSec + 4f, w, commentH), sfComment);
        }
        y += lhSec + 4f + commentH + 12f;

        float sigW = w / 3f;
        string[] sigTitles = { "NGƯỜI LẬP BÁO CÁO", "KẾ TOÁN / QUẢN LÝ", "GIÁM ĐỐC PHÊ DUYỆT" };
        string[] sigNotes = { "(Ký, ghi rõ họ tên)", "(Ký, ghi rõ họ tên)", "(Ký, đóng dấu)" };
        string[] sigNames = { r.PreparedByName, "", "" };

        if (!dryRun)
        {
            for (int i = 0; i < 3; i++)
            {
                float sx = x + sigW * i;
                g.DrawString(sigTitles[i], fBold, bNavy, new RectangleF(sx, y, sigW, lhBold), sfCenter);
                g.DrawString(sigNotes[i], fSubTitle, bMuted, new RectangleF(sx, y + lhBold, sigW, lhSubTitle), sfCenter);
                if (!string.IsNullOrWhiteSpace(sigNames[i]))
                {
                    g.DrawString(sigNames[i], fBold, bNavy, new RectangleF(sx, y + lhBold + lhSubTitle + sigGap, sigW, lhBold), sfCenter);
                }
            }
        }

        usedBottom = y + lhBold + lhSubTitle + sigGap + lhBold + 8f;
        return false;
    }

    private void ExportCsv()
    {
        if (_report == null) return;

        using var sfd = new SaveFileDialog
        {
            Title = "Xuất báo cáo doanh thu ra Excel (.csv)",
            Filter = "Excel CSV (*.csv)|*.csv",
            FileName = $"BaoCaoDoanhThu_{_report.PeriodType.ToUpperInvariant()}_{_report.PreparedDate:yyyyMMdd_HHmm}.csv",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };

        if (sfd.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(sfd.FileName))
            return;

        try
        {
            var sb = new StringBuilder();
            static string Esc(string? s) => $"\"{(s ?? string.Empty).Replace("\"", "\"\"")}\"";

            sb.AppendLine(Esc("CÔNG TY CP SPORTCHAIN VN - BÁO CÁO DOANH THU"));
            sb.AppendLine($"{Esc("Số báo cáo")},{Esc(_report.ReportNumber)},{Esc("Ngày lập")},{Esc(_report.PreparedDate.ToString("dd/MM/yyyy"))}");
            sb.AppendLine($"{Esc("Tiêu đề")},{Esc(_report.PeriodTitle)}");
            sb.AppendLine($"{Esc("Thời gian")},{Esc(_report.PeriodRangeLabel)},{Esc("Phạm vi")},{Esc(_report.ScopeLabel)}");
            sb.AppendLine($"{Esc("Người lập")},{Esc(_report.PreparedByName)},{Esc("Tổng doanh thu thực thu")},{_report.TotalRevenue}");
            sb.AppendLine();

            sb.AppendLine(Esc("I. TỔNG HỢP DOANH THU THEO CHI NHÁNH"));
            sb.AppendLine("STT,Chi nhánh,Số HĐ,Tiền sân,Quầy & DV,Tổng trước giảm,Giảm giá,Thực thu");
            for (int i = 0; i < _report.BranchRows.Count; i++)
            {
                var br = _report.BranchRows[i];
                sb.AppendLine($"{i + 1},{Esc(br.BranchName)},{br.InvoiceCount},{br.CourtFee},{br.SupplementAmount},{br.GrossAmount},{br.DiscountAmount},{br.NetAmount}");
            }
            sb.AppendLine($",{Esc("TỔNG CỘNG")},{_report.TotalInvoices},{_report.CourtFeeTotal},{_report.SupplementTotal},{_report.GrossTotal},{_report.TotalDiscount},{_report.TotalRevenue}");
            sb.AppendLine();

            sb.AppendLine(Esc("II. CHI TIẾT DOANH THU THEO HẠNG MỤC / SẢN PHẨM"));
            sb.AppendLine("Mã hàng,Tên sản phẩm / Hạng mục,Mô tả,Giá TB,Số lượng,Tổng,Giảm giá (%),Tổng giảm,Thực thu");
            foreach (var it in _report.Items)
            {
                sb.AppendLine($"{Esc(it.Code)},{Esc(it.Name)},{Esc(it.Description)},{it.UnitPrice},{it.Quantity},{it.GrossAmount},{it.DiscountPercent},{it.DiscountAmount},{it.NetAmount}");
            }
            sb.AppendLine();
            sb.AppendLine($"{Esc("Người lập báo cáo")},{Esc(_report.PreparedByName)},,{Esc("Kế toán / Quản lý")},,{Esc("Giám đốc phê duyệt")}");

            // UTF-8 BOM để Microsoft Excel mở hiển thị đúng tiếng Việt có dấu
            File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            MessageBox.Show(
                $"Đã xuất báo cáo Excel (.csv) thành công:\n{sfd.FileName}",
                "Xuất Báo Cáo Excel",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể xuất file CSV: {ex.Message}", "Lỗi Xuất CSV", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
