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

    public RevenueComboChartControl()
    {
        DoubleBuffered = true;
        BackColor = Color.White;
        ResizeRedraw = true;
    }

    public void SetData(List<DashboardTrendPointDto>? points)
    {
        _points = points ?? new List<DashboardTrendPointDto>();
        Invalidate();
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
        int padTop = 36;
        int padBottom = 34;

        var plot = new Rectangle(padLeft, padTop, Math.Max(80, Width - padLeft - padRight), Math.Max(60, Height - padTop - padBottom));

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
        decimal maxRev = rawMaxRev <= 0 ? 1_000_000m : Math.Ceiling(rawMaxRev * 1.15m / 100_000m) * 100_000m;

        using var gridPen = new Pen(Color.FromArgb(226, 232, 240), 1f) { DashStyle = DashStyle.Dot };
        using var axisFont = new Font("Segoe UI", 8f);
        using var axisBrush = new SolidBrush(UITheme.TextMuted);

        int gridSteps = 4;
        for (int i = 0; i <= gridSteps; i++)
        {
            float y = plot.Bottom - (plot.Height * i / (float)gridSteps);
            g.DrawLine(gridPen, plot.Left, y, plot.Right, y);

            decimal revTick = maxRev * i / gridSteps;
            string revLabel = revTick >= 1_000_000m
                ? $"{revTick / 1_000_000m:0.#}M"
                : revTick >= 1000m ? $"{revTick / 1000m:0}k" : "0";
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
        float barWidth = Math.Min(36f, Math.Max(12f, slotWidth * 0.48f));
        var linePoints = new List<PointF>(count);

        using var valFont = new Font("Segoe UI Semibold", 7.8f, FontStyle.Bold);
        using var xBrush = new SolidBrush(UITheme.TextPrimary);
        var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        for (int i = 0; i < count; i++)
        {
            var pt = _points[i];
            float cx = plot.Left + slotWidth * (i + 0.5f);

            // Cột Doanh thu
            float barRatio = maxRev > 0 ? (float)(pt.Revenue / maxRev) : 0f;
            float barH = Math.Max(2f, plot.Height * Math.Clamp(barRatio, 0f, 1f));
            var barRect = new RectangleF(cx - barWidth / 2f, plot.Bottom - barH, barWidth, barH);
            using var barGrad = new LinearGradientBrush(
                barRect,
                ColorTranslator.FromHtml("#34D399"),
                UITheme.PrimaryDark,
                LinearGradientMode.Vertical);
            g.FillRectangle(barGrad, barRect);

            // Nhãn X
            if (count <= 14 || i % 2 == 0 || i == count - 1)
            {
                g.DrawString(pt.Label, axisFont, xBrush, new RectangleF(cx - 26, plot.Bottom + 4, 52, 22), sfCenter);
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
            g.FillEllipse(Brushes.White, lp.X - 4.5f, lp.Y - 4.5f, 9f, 9f);
            using var dotPen = new Pen(ColorTranslator.FromHtml("#2563EB"), 2.2f);
            g.DrawEllipse(dotPen, lp.X - 4.5f, lp.Y - 4.5f, 9f, 9f);

            if (count <= 14 || i % 2 == 0 || i == count - 1)
            {
                g.DrawString($"{_points[i].OccupancyPercent:0.#}%", valFont, lineColorBrush,
                    new RectangleF(lp.X - 24, Math.Max(plot.Top - 2, lp.Y - 20), 48, 16), sfCenter);
            }
        }
    }
}
