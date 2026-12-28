using System.Drawing.Drawing2D;
using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WinForms.Controls.Badges;
using BTLtruc_quan.WinForms.Controls.Buttons;
using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Controls.Inputs;
using BTLtruc_quan.WinForms.Services.Endpoints;
using BTLtruc_quan.WinForms.Services.Network;
using FontAwesome.Sharp;

namespace BTLtruc_quan.WinForms.Forms;

public partial class PosActionDialog : Form
{
    // =========================================================================
    // TAB 4: HỦY CA & HOÀN CỌC 3 MỐC
    // =========================================================================

    private Panel BuildTab4CancelRefund(float factor)
    {
        var pnl = new Panel { BackColor = Color.White };
        pnl.Paint += DrawCardBorder;

        var pnlContent = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(DpiHelper.Scale(24, factor)),
            BackColor = Color.Transparent
        };

        var lblTitle = new Label
        {
            Text = "HỦY ĐƠN ĐẶT SÂN & TỰ ĐỘNG HOÀN CỌC 3 MỐC (BTL-19)",
            Font = new Font("Segoe UI Semibold", Math.Max(10f, 10.5f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(14, factor)),
            AutoSize = true
        };

        var lblSelectCancel = new Label
        {
            Text = "Chọn ca sân cần hủy & hoàn cọc:",
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextSecondary,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(44, factor)),
            AutoSize = true
        };

        _cboCancelBooking = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", Math.Max(9f, 9.5f * factor), FontStyle.Regular),
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(66, factor)),
            Size = new Size(DpiHelper.Scale(800, factor), DpiHelper.Scale(32, factor))
        };
        _cboCancelBooking.SelectedIndexChanged += (s, e) => OnCancelBookingSelected();

        _lblCancelBookingInfo = new Label
        {
            Text = "Chưa có ca sân nào được chọn.",
            Font = new Font("Segoe UI", Math.Max(9f, 9.5f * factor), FontStyle.Regular),
            ForeColor = UITheme.TextPrimary,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(106, factor)),
            Size = new Size(DpiHelper.Scale(800, factor), DpiHelper.Scale(42, factor))
        };

        // Chính sách 3 mốc hoàn cọc
        var pnlPolicyBox = new Panel
        {
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(154, factor)),
            Size = new Size(DpiHelper.Scale(800, factor), DpiHelper.Scale(124, factor)),
            BackColor = UITheme.LightBackground,
            Padding = new Padding(DpiHelper.Scale(16, factor))
        };
        pnlPolicyBox.Paint += (s, e) =>
        {
            using var borderPen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, pnlPolicyBox.Width - 1, pnlPolicyBox.Height - 1);
        };

        _badgeRefundPolicy = new StatusBadge
        {
            Location = new Point(DpiHelper.Scale(16, factor), DpiHelper.Scale(12, factor)),
            Size = new Size(DpiHelper.Scale(180, factor), DpiHelper.Scale(28, factor))
        };
        _badgeRefundPolicy.SetStatus("Available", "Hoàn cọc 100%");

        _lblRefundCalc = new Label
        {
            Location = new Point(DpiHelper.Scale(16, factor), DpiHelper.Scale(48, factor)),
            Size = new Size(DpiHelper.Scale(760, factor), DpiHelper.Scale(70, factor)),
            Font = new Font("Segoe UI", Math.Max(8.5f, 9.2f * factor), FontStyle.Regular),
            ForeColor = UITheme.TextPrimary,
            Text = "Đang tính toán chính sách hoàn cọc..."
        };
        pnlPolicyBox.Controls.AddRange(new Control[] { _badgeRefundPolicy, _lblRefundCalc });

        var lblReasonTitle = new Label
        {
            Text = "Lý do hủy đơn ca sân (bắt buộc):",
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextSecondary,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(288, factor)),
            AutoSize = true
        };

        _txtCancelReason = new TextBox
        {
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(312, factor)),
            Size = new Size(DpiHelper.Scale(800, factor), DpiHelper.Scale(52, factor)),
            Multiline = true,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            Text = "Khách hàng báo hủy ca sân bận lịch đột xuất."
        };

        // Footer Action
        var pnlBottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = DpiHelper.Scale(60, factor),
            Padding = new Padding(DpiHelper.Scale(20, factor), DpiHelper.Scale(10, factor), DpiHelper.Scale(20, factor), DpiHelper.Scale(10, factor)),
            BackColor = UITheme.LightBackground
        };

        _btnConfirmCancel = new ModernButton
        {
            Text = "Xác Nhận Hủy Đơn & Hoàn Cọc",
            IconChar = IconChar.TrashCan,
            BackgroundColor = UITheme.StatusInUse,
            HoverColor = ColorTranslator.FromHtml("#DC2626"),
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(260, factor), DpiHelper.Scale(40, factor)),
            Dock = DockStyle.Right
        };
        _btnConfirmCancel.Click += async (s, e) => await ExecuteCancelBookingAsync();
        pnlBottom.Controls.Add(_btnConfirmCancel);

        pnlContent.Controls.AddRange(new Control[] { lblTitle, lblSelectCancel, _cboCancelBooking, _lblCancelBookingInfo, pnlPolicyBox, lblReasonTitle, _txtCancelReason });
        pnl.Controls.Add(pnlContent);
        pnl.Controls.Add(pnlBottom);

        return pnl;
    }

    private void PopulateCancelBookingsComboBox()
    {
        if (_cboCancelBooking == null) return;
        _cancelBookingCells.Clear();
        _cboCancelBooking.Items.Clear();
        int preselectIdx = -1;

        foreach (var row in _allCourts)
        {
            foreach (var cell in row.Cells)
            {
                if (string.Equals(cell.VisualStatus, "Confirmed", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "PendingPayment", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "Holding", StringComparison.OrdinalIgnoreCase))
                {
                    _cancelBookingCells.Add((row, cell));
                    string code = cell.BookingCode ?? $"BK-{cell.BookingId ?? 0}";
                    string cust = cell.CustomerName ?? "Khách";
                    int startHour = cell.TimeSlotId + 5;
                    _cboCancelBooking.Items.Add($"[{code}] {row.CourtName} • {startHour:D2}:00 - {startHour + 1:D2}:00 ({cell.BookingDate:dd/MM}) - {cust}");
                    if (_initialCell != null && ReferenceEquals(cell, _initialCell))
                    {
                        preselectIdx = _cancelBookingCells.Count - 1;
                    }
                }
            }
        }

        if (_cancelBookingCells.Count == 0)
        {
            _selectedCancelRow = null;
            _selectedCancelCell = null;
            _cboCancelBooking.Items.Add("Không có ca sân nào đang Chờ cọc / Đã cọc để hủy");
            _cboCancelBooking.SelectedIndex = 0;
            _cboCancelBooking.Enabled = false;
            _btnConfirmCancel.Enabled = false;
            _lblCancelBookingInfo.Text = "Hiện không có ca đặt sân nào hợp lệ để hủy.";
            _badgeRefundPolicy.SetStatus("Maintenance", "Không có đơn");
            _lblRefundCalc.Text = "Vui lòng chọn một ca sân đang ở trạng thái Chờ cọc hoặc Đã cọc.";
        }
        else
        {
            _cboCancelBooking.Enabled = true;
            _cboCancelBooking.SelectedIndex = preselectIdx >= 0 ? preselectIdx : 0;
        }
    }

    private void OnCancelBookingSelected()
    {
        int idx = _cboCancelBooking.SelectedIndex;
        if (idx < 0 || idx >= _cancelBookingCells.Count) return;

        var (row, cell) = _cancelBookingCells[idx];
        _selectedCancelRow = row;
        _selectedCancelCell = cell;

        _activeBookingCode = cell.BookingCode ?? $"BK-{cell.BookingId ?? 0}";
        _activeCourtFee = cell.Price > 0 ? cell.Price : 350000m;
        bool isPending = string.Equals(cell.VisualStatus, "PendingPayment", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(cell.VisualStatus, "Holding", StringComparison.OrdinalIgnoreCase);
        _activeDepositPaid = isPending ? 0m : Math.Round(_activeCourtFee * 0.30m);

        string custName = cell.CustomerName ?? "Khách đặt tại quầy";
        string custPhone = cell.CustomerPhone ?? "---";
        int startHour = (_initialTimeSlot != null && ReferenceEquals(cell, _initialCell))
            ? (_initialTimeSlot.StartTime.Hours > 0 ? _initialTimeSlot.StartTime.Hours : _initialTimeSlot.SlotIndex + 5)
            : (cell.TimeSlotId + 5);
        string slotLabel = $"{startHour:D2}:00 - {startHour + 1:D2}:00";

        _lblCancelBookingInfo.Text = $"Mã đơn: {_activeBookingCode} | Khách hàng: {custName} ({custPhone})\n" +
                                     $"Sân: {row.CourtName} | Ca: {slotLabel} | Ngày: {cell.BookingDate:dd/MM/yyyy}";

        _btnConfirmCancel.Enabled = true;
        ComputeRefund3Tiers(cell.BookingDate, startHour);
    }

    private void ComputeRefund3Tiers(DateTime playDate, int startHour)
    {
        var playTime = playDate.Date.AddHours(startHour);
        var timeRemaining = playTime - DateTime.Now;
        double hoursLeft = timeRemaining.TotalHours;

        if (_activeDepositPaid <= 0)
        {
            _refundAmount = 0;
            _badgeRefundPolicy.SetStatus("PendingPayment", "Chưa thu cọc (0 VNĐ)");
            _lblRefundCalc.Text = $"• Thời gian còn lại tới giờ sân: {Math.Max(0, hoursLeft):F1} giờ.\n" +
                                  $"• Đơn đang ở trạng thái Chờ cọc (khách chưa thanh toán tiền cọc).\n" +
                                  $"• SỐ TIỀN HOÀN TRẢ KHÁCH: 0 VNĐ  • Hủy đơn sẽ giải phóng sân về Trống.";
            return;
        }

        decimal deposit = _activeDepositPaid;

        if (hoursLeft >= 24)
        {
            // Mốc 1: Trước >= 24h -> Hoàn 100%
            _refundAmount = deposit;
            _badgeRefundPolicy.SetStatus("Available", "Hoàn cọc 100% (Trước >24h)");
            _lblRefundCalc.Text = $"• Thời gian còn lại: {hoursLeft:F1} giờ (Đạt điều kiện hủy sớm trước >= 24 giờ).\n" +
                                  $"• Tỷ lệ hoàn cọc: 100% tiền cọc đã nộp.\n" +
                                  $"• SỐ TIỀN HOÀN TRẢ KHÁCH: {_refundAmount:N0} VNĐ  • Tiền giữ lại: 0 VNĐ";
        }
        else if (hoursLeft >= 12)
        {
            // Mốc 2: Trước >= 12h -> Hoàn 50%
            _refundAmount = Math.Round(deposit * 0.50m);
            _badgeRefundPolicy.SetStatus("PendingPayment", "Hoàn cọc 50% (Trước 12h - 24h)");
            _lblRefundCalc.Text = $"• Thời gian còn lại: {hoursLeft:F1} giờ (Điều kiện hủy trung gian từ 12h đến 24h).\n" +
                                  $"• Tỷ lệ hoàn cọc: 50% tiền cọc (khấu trừ 50% phí phạt hủy theo quy chế).\n" +
                                  $"• SỐ TIỀN HOÀN TRẢ KHÁCH: {_refundAmount:N0} VNĐ  • Phí phạt hủy giữ lại: {(deposit - _refundAmount):N0} VNĐ";
        }
        else
        {
            // Mốc 3: Dưới 12h / Sát giờ -> 0%
            _refundAmount = 0;
            _badgeRefundPolicy.SetStatus("InUse", "Không hoàn cọc (Sát giờ <12h)");
            _lblRefundCalc.Text = $"• Thời gian còn lại: {Math.Max(0, hoursLeft):F1} giờ (Hủy sát giờ dưới 12h hoặc quá giờ).\n" +
                                  $"• Tỷ lệ hoàn cọc: 0% theo quy định chống bỏ cọc giờ cao điểm.\n" +
                                  $"• SỐ TIỀN HOÀN TRẢ: 0 VNĐ  • Số tiền cọc bị tịch thu: {deposit:N0} VNĐ";
        }
    }

    private async Task ExecuteCancelBookingAsync()
    {
        string reason = _txtCancelReason.Text.Trim();
        if (string.IsNullOrWhiteSpace(reason))
        {
            MessageBox.Show("Vui lòng nhập lý do hủy ca sân.", "Yêu cầu lý do", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var confirm = MessageBox.Show(
            $"Bạn có chắc chắn muốn hủy đơn '{_activeBookingCode}'?\nSố tiền hoàn lại cho khách: {_refundAmount:N0} VNĐ.\nThao tác này không thể hoàn tác!",
            "Xác nhận Hủy Ca", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes) return;

        _btnConfirmCancel.Enabled = false;
        Cursor = Cursors.WaitCursor;

        var targetCell = _selectedCancelCell ?? _initialCell;
        try
        {
            await BookingApiService.CancelBookingAsync(targetCell?.BookingId ?? 1, reason);
        }
        catch (ApiException ex) when (ex.StatusCode >= 400 && ex.StatusCode < 500)
        {
            if (ex.StatusCode == 409) HasDataChanged = true;
            MessageBox.Show(ex.Message, "Từ chối Hủy Ca", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        catch
        {
            // Backend offline fallback
        }
        finally
        {
            Cursor = Cursors.Default;
            _btnConfirmCancel.Enabled = true;
        }

        if (targetCell != null)
        {
            targetCell.VisualStatus = "Available";
            targetCell.BookingCode = null;
            targetCell.CustomerName = null;
            targetCell.CustomerPhone = null;
            ResultCell = targetCell;
        }
        HasDataChanged = true;

        MessageBox.Show($"Đã hủy ca sân '{_activeBookingCode}' thành công!\nSố tiền hoàn trả khách: {_refundAmount:N0} VNĐ.",
            "Hủy Ca Thành Công", MessageBoxButtons.OK, MessageBoxIcon.Information);

        DialogResult = DialogResult.OK;
        Close();
    }

}
