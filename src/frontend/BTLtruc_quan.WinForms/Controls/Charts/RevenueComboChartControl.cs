using System.Drawing.Drawing2D;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.WinForms.Controls.Common;

namespace BTLtruc_quan.WinForms.Controls.Charts;

/// <summary>
/// Biểu đồ kết hợp Cột (Doanh thu VNĐ) & Đường (Tỷ lệ lấp đầy %) vẽ bằng GDI+ mượt mà
/// </summary>
public class RevenueComboChartControl : Control
{
    private List<DashboardTrendPointDto> _points = new();
    private readonly ToolTip _toolTip = new() { InitialDelay = 120, ReshowDelay = 60, AutoPopDelay = 8000 };
    private int _hoveredIndex = -1;
    private Rectangle _lastPlot;

    public RevenueComboChartControl()
    {
        DoubleBuffered = true;
        BackColor = Color.White;
        ResizeRedraw = true;
        MouseMove += OnChartMouseMove;
        MouseLeave += (_, _) =>
        {
            if (_hoveredIndex != -1)
            {
                _hoveredIndex = -1;
                _toolTip.Hide(this);
                Invalidate();
            }
        };
    }

    public void SetData(List<DashboardTrendPointDto>? points)
    {
        _points = points ?? new List<DashboardTrendPointDto>();
        _hoveredIndex = -1;
        _toolTip.Hide(this);
        Invalidate();
    }

    private static string FormatCompactRevenue(decimal value)
    {
        if (value >= 1_000_000_000m) return $"{value / 1_000_000_000m:0.##}B";
        if (value >= 1_000_000m) return $"{value / 1_000_000m:0.#}M";
        if (value >= 1_000m) return $"{value / 1_000m:0}k";
        return "0";
    }

    private void OnChartMouseMove(object? sender, MouseEventArgs e)
    {
        if (_points.Count == 0 || _lastPlot.Width <= 0 || !_lastPlot.Contains(e.Location))
        {
            if (_hoveredIndex != -1)
            {
                _hoveredIndex = -1;
                _toolTip.Hide(this);
                Invalidate();
            }
            return;
        }

        float slotW = _lastPlot.Width / (float)_points.Count;
        int idx = Math.Clamp((int)((e.X - _lastPlot.Left) / slotW), 0, _points.Count - 1);
        if (idx != _hoveredIndex)
        {
            _hoveredIndex = idx;
            var pt = _points[idx];
            string tip = $"{pt.Label}\nDoanh thu: {pt.Revenue:N0} đ\nSố đơn: {pt.BookingCount:N0}\nLấp đầy: {pt.OccupancyPercent:0.#}%";
            _toolTip.Show(tip, this, e.X + 14, Math.Max(8, e.Y - 48));
            Invalidate();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _toolTip.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using var borderPen = new Pen(UITheme.BorderColor, 1f);
        g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);

        if (_points.Count == 0)
        {
            using var emptyFont = new Font("Segoe UI", 9.5f, FontStyle.Italic);
            using var emptyBrush = new SolidBrush(UITheme.TextMuted);
            var sfEmpty = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Chưa có dữ liệu biểu đồ cho khoảng thời gian đang chọn.", emptyFont, emptyBrush, ClientRectangle, sfEmpty);
            return;
        }

        int padLeft = 68;
        int padRight = 52;
        int padTop = 38;
        int padBottom = 34;

        var plot = new Rectangle(padLeft, padTop, Math.Max(80, Width - padLeft - padRight), Math.Max(60, Height - padTop - padBottom));
        _lastPlot = plot;

        // Legend
        using var legendFont = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold);
        using var barBrush = new SolidBrush(UITheme.Primary);
        using var lineColorBrush = new SolidBrush(ColorTranslator.FromHtml("#2563EB"));
        using var textBrush = new SolidBrush(UITheme.TextSecondary);
        g.FillRectangle(barBrush, plot.Left, 10, 12, 12);
        g.DrawString("Doanh thu (VNĐ)", legendFont, textBrush, plot.Left + 17, 9);
        g.FillEllipse(lineColorBrush, plot.Left + 145, 11, 10, 10);
        g.DrawString("Tỷ lệ lấp đầy (%)", legendFont, textBrush, plot.Left + 160, 9);

        decimal rawMaxRev = _points.Max(p => p.Revenue);
        decimal maxRev = rawMaxRev <= 0 ? 1_000_000m : Math.Ceiling(rawMaxRev * 1.18m / 100_000m) * 100_000m;

        using var gridPen = new Pen(Color.FromArgb(226, 232, 240), 1f) { DashStyle = DashStyle.Dot };
        using var axisFont = new Font("Segoe UI", 8f);
        using var axisBrush = new SolidBrush(UITheme.TextMuted);

        int gridSteps = 4;
        for (int i = 0; i <= gridSteps; i++)
        {
            float y = plot.Bottom - (plot.Height * i / (float)gridSteps);
            g.DrawLine(gridPen, plot.Left, y, plot.Right, y);

            decimal revTick = maxRev * i / gridSteps;
            string revLabel = FormatCompactRevenue(revTick);
            var sfRight = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
            g.DrawString(revLabel, axisFont, axisBrush, new RectangleF(4, y - 10, padLeft - 10, 20), sfRight);

            int pctTick = i * 25;
            var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
            g.DrawString($"{pctTick}%", axisFont, lineColorBrush, new RectangleF(plot.Right + 6, y - 10, padRight - 8, 20), sfLeft);
        }

        using var axisPen = new Pen(UITheme.BorderColor, 1.2f);
        g.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);

        int count = _points.Count;
        float slotWidth = plot.Width / (float)count;
        float barWidth = Math.Min(42f, Math.Max(8f, slotWidth * 0.52f));
        var linePoints = new List<PointF>(count);
        var barTops = new float[count];

        using var valFont = new Font("Segoe UI Semibold", 7.8f, FontStyle.Bold);
        using var revValBrush = new SolidBrush(UITheme.PrimaryDark);
        using var xBrush = new SolidBrush(UITheme.TextPrimary);
        using var hoverBg = new SolidBrush(Color.FromArgb(24, 16, 185, 129));
        var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        int labelStep = count > 20 ? 2 : 1;

        for (int i = 0; i < count; i++)
        {
            var pt = _points[i];
            float cx = plot.Left + slotWidth * (i + 0.5f);

            if (i == _hoveredIndex)
            {
                g.FillRectangle(hoverBg, plot.Left + slotWidth * i, plot.Top, slotWidth, plot.Height);
            }

            // Cột Doanh thu
            float barRatio = maxRev > 0 ? (float)(pt.Revenue / maxRev) : 0f;
            float barH = pt.Revenue > 0 ? Math.Max(3f, plot.Height * Math.Clamp(barRatio, 0f, 1f)) : 2f;
            var barRect = new RectangleF(cx - barWidth / 2f, plot.Bottom - barH, barWidth, barH);
            barTops[i] = barRect.Top;
            using var barGrad = new LinearGradientBrush(
                barRect,
                i == _hoveredIndex ? ColorTranslator.FromHtml("#10B981") : ColorTranslator.FromHtml("#34D399"),
                UITheme.PrimaryDark,
                LinearGradientMode.Vertical);
            g.FillRectangle(barGrad, barRect);

            // Nhãn X (tránh dính nhãn áp cuối và cuối khi số cột > 20)
            bool showLabel = labelStep == 1 || i == count - 1 || (i % labelStep == 0 && i < count - 2);
            if (showLabel)
            {
                g.DrawString(pt.Label, axisFont, xBrush, new RectangleF(cx - 28, plot.Bottom + 4, 56, 22), sfCenter);
            }

            // Điểm Đường Lấp đầy (%)
            float occRatio = (float)Math.Clamp(pt.OccupancyPercent / 100.0, 0.0, 1.0);
            float ly = plot.Bottom - plot.Height * occRatio;
            linePoints.Add(new PointF(cx, ly));
        }

        if (linePoints.Count >= 2)
        {
            using var linePen = new Pen(ColorTranslator.FromHtml("#2563EB"), 2.4f);
            g.DrawLines(linePen, linePoints.ToArray());
        }

        for (int i = 0; i < linePoints.Count; i++)
        {
            var lp = linePoints[i];
            var pt = _points[i];
            float dotR = i == _hoveredIndex ? 5.5f : 4.5f;
            g.FillEllipse(Brushes.White, lp.X - dotR, lp.Y - dotR, dotR * 2f, dotR * 2f);
            using var dotPen = new Pen(ColorTranslator.FromHtml("#2563EB"), 2.2f);
            g.DrawEllipse(dotPen, lp.X - dotR, lp.Y - dotR, dotR * 2f, dotR * 2f);

            bool showLabel = labelStep == 1 || i == count - 1 || (i % labelStep == 0 && i < count - 2);
            if (showLabel && (pt.OccupancyPercent > 0 || i == _hoveredIndex || count <= 14))
            {
                float pctY = Math.Max(plot.Top - 4, lp.Y - 19);
                g.DrawString($"{pt.OccupancyPercent:0.#}%", valFont, lineColorBrush,
                    new RectangleF(lp.X - 24, pctY, 48, 16), sfCenter);
            }

            // Hiện doanh thu gọn ngay trên đỉnh cột khi <= 12 cột và không trùng nhãn %
            if (count <= 12 && pt.Revenue > 0)
            {
                float revY = Math.Max(plot.Top - 16, barTops[i] - 18);
                if (Math.Abs(revY - (lp.Y - 19)) >= 14f)
                {
                    g.DrawString(FormatCompactRevenue(pt.Revenue), valFont, revValBrush,
                        new RectangleF(lp.X - 28, revY, 56, 15), sfCenter);
                }
            }
        }
    }
}
