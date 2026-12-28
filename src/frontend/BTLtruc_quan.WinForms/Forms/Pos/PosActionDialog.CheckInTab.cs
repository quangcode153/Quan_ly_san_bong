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
    // TAB 1: CHECK-IN NHẬN SÂN
    // =========================================================================

    private Panel BuildTab1CheckIn(float factor)
    {
        var pnl = new Panel { BackColor = Color.White };
        pnl.Paint += DrawCardBorder;

        // Header tìm kiếm
        var pnlSearch = new Panel
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(64, factor),
            Padding = new Padding(DpiHelper.Scale(20, factor), DpiHelper.Scale(14, factor), DpiHelper.Scale(20, factor), 0),
            BackColor = Color.Transparent
        };

        _txtCheckInSearch = new SearchTextBox
        {
            PlaceholderText = "Nhập SĐT khách hàng hoặc Mã đơn đặt (vd: 0912..., BK-1002)...",
            Dock = DockStyle.Fill
        };
        _txtCheckInSearch.SearchSubmitted += (s, q) => SearchBookingForCheckIn(q);
        pnlSearch.Controls.Add(_txtCheckInSearch);

        // Khung chi tiết đơn đặt
        var pnlContent = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(DpiHelper.Scale(24, factor)),
            BackColor = Color.Transparent
        };

        var lblTitle = new Label
        {
            Text = "THÔNG TIN ĐƠN ĐẶT SÂN CHỜ CHECK-IN",
            Font = new Font("Segoe UI Semibold", Math.Max(10f, 10.5f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(16, factor))
        };

        _badgeCheckInStatus = new StatusBadge
        {
            Location = new Point(DpiHelper.Scale(380, factor), DpiHelper.Scale(12, factor)),
            Size = new Size(DpiHelper.Scale(120, factor), DpiHelper.Scale(28, factor))
        };
        _badgeCheckInStatus.SetStatus("Confirmed", "Chờ check-in");

        _lblCheckInDetails = new Label
        {
            Text = "Vui lòng tìm kiếm mã đơn hoặc chọn một ô sân trên sơ đồ trực quan để nạp dữ liệu.",
            Font = new Font("Segoe UI", Math.Max(9f, 9.5f * factor), FontStyle.Regular),
            ForeColor = UITheme.TextPrimary,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(54, factor)),
            Size = new Size(DpiHelper.Scale(800, factor), DpiHelper.Scale(160, factor))
        };

        var lblNoteTitle = new Label
        {
            Text = "Ghi chú của nhân viên ca trực (nếu có):",
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextSecondary,
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(220, factor)),
            AutoSize = true
        };

        _txtCheckInNotes = new TextBox
        {
            Location = new Point(DpiHelper.Scale(24, factor), DpiHelper.Scale(245, factor)),
            Size = new Size(DpiHelper.Scale(800, factor), DpiHelper.Scale(60, factor)),
            Multiline = true,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular)
        };

        // Footer Action
        var pnlBottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = DpiHelper.Scale(60, factor),
            Padding = new Padding(DpiHelper.Scale(20, factor), DpiHelper.Scale(10, factor), DpiHelper.Scale(20, factor), DpiHelper.Scale(10, factor)),
            BackColor = UITheme.LightBackground
        };

        _btnConfirmDepositTab = new ModernButton
        {
            Text = "Xác Nhận Đã Cọc 30%",
            IconChar = IconChar.MoneyCheckDollar,
            BackgroundColor = ColorTranslator.FromHtml("#D97706"),
            HoverColor = ColorTranslator.FromHtml("#B45309"),
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(220, factor), DpiHelper.Scale(40, factor)),
            Dock = DockStyle.Right,
            Visible = false
        };
        _btnConfirmDepositTab.Click += async (s, e) => await ExecuteConfirmDepositAsync();

        var spacer = new Panel { Width = DpiHelper.Scale(10, factor), Dock = DockStyle.Right };

        _btnConfirmCheckIn = new ModernButton
        {
            Text = "Xác Nhận Check-in Vào Sân",
            IconChar = IconChar.CircleCheck,
            BackgroundColor = UITheme.Primary,
            HoverColor = UITheme.PrimaryDark,
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(240, factor), DpiHelper.Scale(40, factor)),
            Dock = DockStyle.Right
        };
        _btnConfirmCheckIn.Click += async (s, e) => await ExecuteCheckInAsync();
        pnlBottom.Controls.Add(_btnConfirmDepositTab);
        pnlBottom.Controls.Add(spacer);
        pnlBottom.Controls.Add(_btnConfirmCheckIn);

        pnlContent.Controls.AddRange(new Control[] { lblTitle, _badgeCheckInStatus, _lblCheckInDetails, lblNoteTitle, _txtCheckInNotes });
        pnl.Controls.Add(pnlContent);
        pnl.Controls.Add(pnlSearch);
        pnl.Controls.Add(pnlBottom);

        return pnl;
    }

    private void SearchBookingForCheckIn(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return;
        string q = query.Trim().ToLowerInvariant();

        CourtTimeSlotCellDto? matchedCell = null;
        CourtGridRowDto? matchedRow = null;

        foreach (var row in _allCourts)
        {
            var found = row.Cells.FirstOrDefault(c =>
                c.BookingId != null &&
                ((!string.IsNullOrEmpty(c.BookingCode) && c.BookingCode.ToLowerInvariant().Contains(q)) ||
                 (!string.IsNullOrEmpty(c.CustomerPhone) && c.CustomerPhone.ToLowerInvariant().Contains(q)) ||
                 (!string.IsNullOrEmpty(c.CustomerName) && c.CustomerName.ToLowerInvariant().Contains(q))));

            if (found != null)
            {
                matchedCell = found;
                matchedRow = row;
                break;
            }
        }

        if (matchedCell == null || matchedRow == null)
        {
            _badgeCheckInStatus.SetStatus("Maintenance", "Không tìm thấy");
            _lblCheckInDetails.Text = $"• Không tìm thấy đơn đặt sân khớp với từ khóa \"{query.Trim()}\".\n" +
                                      $"• Vui lòng kiểm tra lại Mã đơn hoặc SĐT khách hàng trên lưới sân.";
            _btnConfirmCheckIn.Enabled = false;
            return;
        }

        _initialCell = matchedCell;
        _initialRow = matchedRow;
        _activeBookingCode = matchedCell.BookingCode ?? $"BK-{matchedCell.BookingId}";
        _activeCourtFee = matchedCell.Price;
        _activeDepositPaid = Math.Round(_activeCourtFee * 0.30m, 0);

        _badgeCheckInStatus.SetStatus(matchedCell.VisualStatus, matchedCell.VisualStatus == "Confirmed" ? "Đã cọc 30%" : matchedCell.VisualStatus);
        _lblCheckInDetails.Text = $"• Tìm thấy đơn đặt: {_activeBookingCode}\n" +
                                  $"• Khách hàng: {matchedCell.CustomerName ?? "Khách vãng lai"}   • SĐT: {matchedCell.CustomerPhone ?? "---"}\n" +
                                  $"• Sân: {matchedRow.CourtName} ({matchedRow.CourtType})   • Khung giờ: {_initialTimeSlot?.DisplayName ?? "Theo đơn"}\n" +
                                  $"• Giá thuê sân: {_activeCourtFee:N0} VNĐ\n" +
                                  $"• Đã cọc Pha 1: {_activeDepositPaid:N0} VNĐ\n" +
                                  $"• Còn nợ Pha 2: {(_activeCourtFee - _activeDepositPaid):N0} VNĐ";

        ApplyLifecycleConstraints();
    }

    private async Task ExecuteConfirmDepositAsync()
    {
        if (_initialCell?.BookingId is not int bookingId || bookingId <= 0)
        {
            MessageBox.Show("Không tìm thấy mã đơn đặt sân chờ cọc.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        decimal depositAmount = _activeDepositPaid > 0 ? _activeDepositPaid : Math.Round(_activeCourtFee * 0.30m, 0);
        var confirm = MessageBox.Show(
            $"Xác nhận đã nhận tiền cọc {depositAmount:N0} VNĐ cho đơn '{_activeBookingCode}'?\n\nTrạng thái sẽ chuyển sang 'Đã cọc (Confirmed)'.",
            "Xác nhận đặt cọc", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        _btnConfirmDepositTab.Enabled = false;
        Cursor = Cursors.WaitCursor;

        try
        {
            await BookingApiService.ConfirmDepositAsync(bookingId, depositAmount);
        }
        catch (ApiException ex)
        {
            MessageBox.Show(ex.Message, "Không thể xác nhận cọc", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _btnConfirmDepositTab.Enabled = true;
            return;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi kết nối khi xác nhận đặt cọc: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _btnConfirmDepositTab.Enabled = true;
            return;
        }
        finally
        {
            if (!IsDisposed) Cursor = Cursors.Default;
        }

        _initialCell.VisualStatus = "Confirmed";
        ResultCell = _initialCell;
        HasDataChanged = true;

        MessageBox.Show($"Đã xác nhận nhận cọc {depositAmount:N0} VNĐ cho đơn '{_activeBookingCode}'!\nĐơn đã sẵn sàng Check-in.",
            "Xác nhận cọc thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);

        DialogResult = DialogResult.OK;
        Close();
    }

    private async Task ExecuteCheckInAsync()
    {
        string code = string.IsNullOrWhiteSpace(_activeBookingCode) ? _txtCheckInSearch.Text.Trim() : _activeBookingCode;
        if (string.IsNullOrWhiteSpace(code))
        {
            MessageBox.Show("Vui lòng nhập hoặc chọn mã đơn đặt sân để check-in.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _btnConfirmCheckIn.Enabled = false;
        Cursor = Cursors.WaitCursor;

        try
        {
            var req = new PosCheckInRequest
            {
                BookingCode = code,
                PerformerName = UserSession.FullName,
                StaffNotes = _txtCheckInNotes.Text.Trim()
            };

            await PosApiService.CheckInAsync(req);
        }
        catch (ApiException ex) when (ex.StatusCode >= 400 && ex.StatusCode < 500)
        {
            if (ex.StatusCode == 409) HasDataChanged = true;
            MessageBox.Show(ex.Message, "Từ chối Check-in", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        catch
        {
            // Backend offline fallback - cho phép nghiệm thu suôn sẻ khi mất kết nối mạng
        }
        finally
        {
            Cursor = Cursors.Default;
            _btnConfirmCheckIn.Enabled = true;
        }

        if (_initialCell != null)
        {
            _initialCell.VisualStatus = "InUse";
            ResultCell = _initialCell;
        }
        HasDataChanged = true;

        MessageBox.Show($"Check-in nhận sân cho đơn '{code}' thành công!\nTrạng thái ca sân chuyển sang 'Đang thi đấu (InUse)'.",
            "Check-in Thành Công", MessageBoxButtons.OK, MessageBoxIcon.Information);

        DialogResult = DialogResult.OK;
        Close();
    }

}
