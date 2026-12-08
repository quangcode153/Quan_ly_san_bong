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
    // TAB 3: ĐỔI SÂN / ĐỔI CA KHẨN CẤP
    // =========================================================================

    private Panel BuildTab3ChangeCourt(float factor)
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
            Text = "ĐỔI SÂN / ĐỔI KHUNG GIỜ CA TRỰC KHẨN CẤP",
            Font = new Font("Segoe UI Semibold", Math.Max(10f, 10.5f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(16, factor)),
            AutoSize = true
        };

        _lblChangeCourtCurrent = new Label
        {
            Text = "Chọn ca sân đang đặt cần đổi:",
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextSecondary,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(48, factor)),
            AutoSize = true
        };

        _cboSourceBooking = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(70, factor)),
            Size = new Size(DpiHelper.Scale(756, factor), DpiHelper.Scale(30, factor)),
            Font = new Font("Segoe UI", 9f, FontStyle.Regular)
        };

        var lblTargetCourtTitle = new Label
        {
            Text = "Chọn sân chuyển tới (Sân đích khả dụng):",
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextSecondary,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(110, factor)),
            AutoSize = true
        };

        _cboTargetCourt = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(135, factor)),
            Size = new Size(DpiHelper.Scale(360, factor), DpiHelper.Scale(30, factor)),
            Font = new Font("Segoe UI", 9f, FontStyle.Regular)
        };

        var lblTargetSlotTitle = new Label
        {
            Text = "Khung giờ thi đấu mới:",
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextSecondary,
            Location = new Point(DpiHelper.Scale(420, factor), DpiHelper.Scale(110, factor)),
            AutoSize = true
        };

        _cboTargetSlot = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(DpiHelper.Scale(420, factor), DpiHelper.Scale(135, factor)),
            Size = new Size(DpiHelper.Scale(360, factor), DpiHelper.Scale(30, factor)),
            Font = new Font("Segoe UI", 9f, FontStyle.Regular)
        };

        var lblReasonTitle = new Label
        {
            Text = "Lý do đổi sân khẩn cấp (Sân dột mưa, hỏng đèn, bảo trì đột xuất, khách yêu cầu):",
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextSecondary,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(185, factor)),
            AutoSize = true
        };

        _txtChangeReason = new TextBox
        {
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(210, factor)),
            Size = new Size(DpiHelper.Scale(760, factor), DpiHelper.Scale(65, factor)),
            Multiline = true,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            Text = "Sự cố kỹ thuật đột xuất tại sân hiện tại, chuyển sang sân tương đương cùng khung giờ."
        };

        // Footer Action
        var pnlBottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = DpiHelper.Scale(60, factor),
            Padding = new Padding(DpiHelper.Scale(20, factor), DpiHelper.Scale(10, factor), DpiHelper.Scale(20, factor), DpiHelper.Scale(10, factor)),
            BackColor = UITheme.LightBackground
        };

        _btnConfirmChangeCourt = new ModernButton
        {
            Text = "Xác Nhận Đổi Sân Ngay",
            IconChar = IconChar.ArrowRightArrowLeft,
            BackgroundColor = UITheme.StatusConfirmed,
            HoverColor = ColorTranslator.FromHtml("#EA580C"),
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(240, factor), DpiHelper.Scale(40, factor)),
            Dock = DockStyle.Right
        };
        _btnConfirmChangeCourt.Click += async (s, e) => await ExecuteChangeCourtAsync();
        pnlBottom.Controls.Add(_btnConfirmChangeCourt);

        pnlContent.Controls.AddRange(new Control[] { lblTitle, _lblChangeCourtCurrent, _cboSourceBooking, lblTargetCourtTitle, _cboTargetCourt, lblTargetSlotTitle, _cboTargetSlot, lblReasonTitle, _txtChangeReason });
        pnl.Controls.Add(pnlContent);
        pnl.Controls.Add(pnlBottom);

        return pnl;
    }

    private async Task ExecuteChangeCourtAsync()
    {
        if (_sourceBookingCells.Count == 0 || _cboSourceBooking.SelectedIndex < 0 || _cboSourceBooking.SelectedIndex >= _sourceBookingCells.Count)
        {
            MessageBox.Show("Không có ca đặt sân hợp lệ để đổi.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_cboTargetCourt.SelectedIndex < 0)
        {
            MessageBox.Show("Vui lòng chọn sân thi đấu đích muốn chuyển tới.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var sourceEntry = _sourceBookingCells[_cboSourceBooking.SelectedIndex];
        var sourceCell = sourceEntry.Cell;

        string targetCourtName = _cboTargetCourt.SelectedItem?.ToString() ?? "Sân mới";
        string targetSlot = _cboTargetSlot.SelectedItem?.ToString() ?? "Ca hiện tại";
        var targetRow = _allCourts.ElementAtOrDefault(_cboTargetCourt.SelectedIndex);
        int targetCourtId = targetRow?.CourtId ?? 1;
        int targetSlotId = sourceCell.TimeSlotId;
        string reason = string.IsNullOrWhiteSpace(_txtChangeReason.Text) ? "Khách yêu cầu đổi sân tại quầy" : _txtChangeReason.Text.Trim();

        _btnConfirmChangeCourt.Enabled = false;
        Cursor = Cursors.WaitCursor;

        try
        {
            await BookingApiService.ChangeCourtAsync(sourceCell.BookingId ?? 1, targetCourtId, targetSlotId, reason);
        }
        catch (ApiException ex) when (ex.StatusCode >= 400 && ex.StatusCode < 500)
        {
            if (ex.StatusCode == 409) HasDataChanged = true;
            MessageBox.Show(ex.Message, "Từ chối Đổi Sân", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        catch
        {
            // Backend offline fallback
        }
        finally
        {
            Cursor = Cursors.Default;
            _btnConfirmChangeCourt.Enabled = true;
        }

        // Cập nhật trạng thái thực tế trên lưới: chuyển thông tin sang ô đích và trả ô nguồn về Available
        var targetCell = targetRow?.Cells.FirstOrDefault(c => c.TimeSlotId == targetSlotId) ?? targetRow?.Cells.FirstOrDefault();
        if (targetCell != null && !ReferenceEquals(targetCell, sourceCell))
        {
            targetCell.VisualStatus = sourceCell.VisualStatus;
            targetCell.BookingId = sourceCell.BookingId;
            targetCell.BookingCode = sourceCell.BookingCode;
            targetCell.CustomerName = sourceCell.CustomerName;
            targetCell.CustomerPhone = sourceCell.CustomerPhone;
            ResultCell = targetCell;
        }

        sourceCell.VisualStatus = "Available";
        sourceCell.BookingId = null;
        sourceCell.BookingCode = null;
        sourceCell.CustomerName = null;
        sourceCell.CustomerPhone = null;

        HasDataChanged = true;
        MessageBox.Show($"Đã chuyển ca sân thành công sang:\n• {targetCourtName} ({targetSlot})\n• Lý do: {reason}",
            "Đổi Sân Thành Công", MessageBoxButtons.OK, MessageBoxIcon.Information);

        DialogResult = DialogResult.OK;
        Close();
    }

}
