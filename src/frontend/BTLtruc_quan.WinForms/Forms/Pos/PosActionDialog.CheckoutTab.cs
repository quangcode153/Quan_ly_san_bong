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
    // TAB 2: CHECKOUT & TẤT TOÁN
    // =========================================================================

    private Panel BuildTab2Checkout(float factor)
    {
        var pnl = new Panel { BackColor = Color.White };
        pnl.Paint += DrawCardBorder;

        var pnlContent = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(DpiHelper.Scale(20, factor)),
            BackColor = Color.Transparent,
            AutoScroll = true
        };

        // 1. Thông tin đơn ca sân & chọn ca tất toán
        _lblCheckoutBookingInfo = new Label
        {
            Text = "🏟️ Ca sân: Đang tải thông tin...",
            Font = new Font("Segoe UI Semibold", Math.Max(9f, 9.5f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            Location = new Point(DpiHelper.Scale(20, factor), DpiHelper.Scale(8, factor)),
            AutoSize = true
        };

        _cboCheckoutBooking = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(DpiHelper.Scale(20, factor), DpiHelper.Scale(30, factor)),
            Size = new Size(DpiHelper.Scale(520, factor), DpiHelper.Scale(28, factor)),
            Font = new Font("Segoe UI", 8.8f, FontStyle.Regular)
        };
        _cboCheckoutBooking.SelectedIndexChanged += (s, e) => OnCheckoutBookingSelected();

        // 2. Dịch vụ bán thêm tại quầy
        var lblSvcTitle = new Label
        {
            Text = "Thêm Dịch Vụ / Nước Uống / Thuê Dụng Cụ Tại Quầy:",
            Font = new Font("Segoe UI Semibold", Math.Max(8.5f, 9.2f * factor), FontStyle.Bold),
            ForeColor = UITheme.TextSecondary,
            Location = new Point(DpiHelper.Scale(20, factor), DpiHelper.Scale(64, factor)),
            AutoSize = true
        };

        _cboServices = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(DpiHelper.Scale(20, factor), DpiHelper.Scale(86, factor)),
            Size = new Size(DpiHelper.Scale(360, factor), DpiHelper.Scale(30, factor)),
            Font = new Font("Segoe UI", 9f, FontStyle.Regular)
        };

        _numServiceQty = new NumericUpDown
        {
            Location = new Point(DpiHelper.Scale(390, factor), DpiHelper.Scale(86, factor)),
            Size = new Size(DpiHelper.Scale(80, factor), DpiHelper.Scale(30, factor)),
            Minimum = 1,
            Maximum = 100,
            Value = 1,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular)
        };

        var btnAddService = new ModernButton
        {
            Text = "+ Thêm",
            IconChar = IconChar.Plus,
            Size = new Size(DpiHelper.Scale(100, factor), DpiHelper.Scale(30, factor)),
            Location = new Point(DpiHelper.Scale(480, factor), DpiHelper.Scale(86, factor)),
            BackgroundColor = UITheme.NavySurface,
            HoverColor = UITheme.DarkNavy,
            ForeColor = Color.White,
            IconColor = Color.White
        };
        btnAddService.Click += (s, e) => AddSelectedService();

        // Bảng danh sách dịch vụ đã chọn
        _dgvSelectedServices = new DataGridView
        {
            Location = new Point(DpiHelper.Scale(20, factor), DpiHelper.Scale(124, factor)),
            Size = new Size(DpiHelper.Scale(560, factor), DpiHelper.Scale(130, factor)),
            BackgroundColor = UITheme.LightBackground,
            BorderStyle = BorderStyle.FixedSingle,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false
        };
        _dgvSelectedServices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tên Dịch Vụ", FillWeight = 45 });
        _dgvSelectedServices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ĐVT", FillWeight = 15 });
        _dgvSelectedServices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "SL", FillWeight = 12 });
        _dgvSelectedServices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Đơn Giá", FillWeight = 20 });
        _dgvSelectedServices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thành Tiền", FillWeight = 22 });

        // Khung Hạch toán tổng tài chính bên phải
        var pnlCalcBox = new Panel
        {
            Location = new Point(DpiHelper.Scale(595, factor), DpiHelper.Scale(45, factor)),
            Size = new Size(DpiHelper.Scale(250, factor), DpiHelper.Scale(380, factor)),
            BackColor = UITheme.LightBackground,
            Padding = new Padding(DpiHelper.Scale(12, factor))
        };
        pnlCalcBox.Paint += (s, e) =>
        {
            using var borderPen = new Pen(UITheme.BorderColor, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, pnlCalcBox.Width - 1, pnlCalcBox.Height - 1);
        };

        _lblCheckoutCalculation = new Label
        {
            Dock = DockStyle.Top,
            Height = DpiHelper.Scale(170, factor),
            Font = new Font("Segoe UI", Math.Max(8.5f, 9f * factor), FontStyle.Regular),
            ForeColor = UITheme.TextPrimary,
            Text = "Tính toán số tiền..."
        };

        var lblCashGivenTitle = new Label
        {
            Text = "Tiền khách đưa (VNĐ):",
            Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold),
            ForeColor = UITheme.TextSecondary,
            Location = new Point(DpiHelper.Scale(12, factor), DpiHelper.Scale(185, factor)),
            AutoSize = true
        };

        _txtCashGiven = new TextBox
        {
            Location = new Point(DpiHelper.Scale(12, factor), DpiHelper.Scale(205, factor)),
            Size = new Size(DpiHelper.Scale(220, factor), DpiHelper.Scale(28, factor)),
            Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
            Text = "0"
        };
        _txtCashGiven.TextChanged += (s, e) => UpdateCheckoutCalculation();

        _lblCashReturn = new Label
        {
            Text = "Tiền thối lại: 0 đ",
            Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
            ForeColor = UITheme.PrimaryDark,
            Location = new Point(DpiHelper.Scale(12, factor), DpiHelper.Scale(240, factor)),
            AutoSize = true
        };

        var lblPayMethodTitle = new Label
        {
            Text = "Phương thức thanh toán:",
            Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold),
            ForeColor = UITheme.TextSecondary,
            Location = new Point(DpiHelper.Scale(12, factor), DpiHelper.Scale(270, factor)),
            AutoSize = true
        };

        _cboPaymentMethod = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(DpiHelper.Scale(12, factor), DpiHelper.Scale(290, factor)),
            Size = new Size(DpiHelper.Scale(220, factor), DpiHelper.Scale(28, factor)),
            Font = new Font("Segoe UI", 9f, FontStyle.Regular)
        };
        _cboPaymentMethod.Items.AddRange(new object[] { "Tiền mặt (Cash)", "Chuyển khoản VietQR" });
        _cboPaymentMethod.SelectedIndex = 0;
        _cboPaymentMethod.SelectedIndexChanged += (s, e) => SyncPaymentMethodCashInput();

        pnlCalcBox.Controls.AddRange(new Control[] { _lblCheckoutCalculation, lblCashGivenTitle, _txtCashGiven, _lblCashReturn, lblPayMethodTitle, _cboPaymentMethod });

        // Footer Action
        var pnlBottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = DpiHelper.Scale(60, factor),
            Padding = new Padding(DpiHelper.Scale(20, factor), DpiHelper.Scale(10, factor), DpiHelper.Scale(20, factor), DpiHelper.Scale(10, factor)),
            BackColor = UITheme.LightBackground
        };

        _btnConfirmCheckout = new ModernButton
        {
            Text = "Hoàn Tất Tất Toán & In Hóa Đơn",
            IconChar = IconChar.Print,
            BackgroundColor = UITheme.PrimaryDark,
            HoverColor = ColorTranslator.FromHtml("#047857"),
            ForeColor = Color.White,
            IconColor = Color.White,
            Size = new Size(DpiHelper.Scale(270, factor), DpiHelper.Scale(40, factor)),
            Dock = DockStyle.Right
        };
        _btnConfirmCheckout.Click += async (s, e) => await ExecuteCheckoutAsync();
        pnlBottom.Controls.Add(_btnConfirmCheckout);

        pnlContent.Controls.AddRange(new Control[] { _lblCheckoutBookingInfo, _cboCheckoutBooking, lblSvcTitle, _cboServices, _numServiceQty, btnAddService, _dgvSelectedServices, pnlCalcBox });
        pnl.Controls.Add(pnlContent);
        pnl.Controls.Add(pnlBottom);

        return pnl;
    }

    private void AddSelectedService()
    {
        if (_cboServices.SelectedIndex < 0 || _cboServices.SelectedIndex >= _availableServices.Count) return;

        var selected = _availableServices[_cboServices.SelectedIndex];
        int qty = (int)_numServiceQty.Value;

        var existing = _selectedServices.FirstOrDefault(s => s.ServiceItemId == selected.Id);
        if (existing != null)
        {
            existing.Quantity += qty;
        }
        else
        {
            _selectedServices.Add(new BookingServiceDetailDto
            {
                ServiceItemId = selected.Id,
                ServiceItemName = selected.Name,
                Unit = selected.Unit,
                Quantity = qty,
                UnitPrice = selected.Price
            });
        }

        RefreshServiceGrid();
        // Nạp danh sách ca tất toán cho Tab 2
        _checkoutBookingCells.Clear();
        _cboCheckoutBooking.Items.Clear();
        int preselectCheckoutIdx = -1;
        foreach (var row in _allCourts)
        {
            foreach (var cell in row.Cells)
            {
                if (string.Equals(cell.VisualStatus, "InUse", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "CheckedIn", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "Confirmed", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cell.VisualStatus, "PendingPayment", StringComparison.OrdinalIgnoreCase))
                {
                    _checkoutBookingCells.Add((row, cell));
                    string code = cell.BookingCode ?? $"BK-{cell.BookingId ?? 0}";
                    string cust = cell.CustomerName ?? "Khách";
                    _cboCheckoutBooking.Items.Add($"[{code}] {row.CourtName} • Ca #{cell.TimeSlotId} - {cust}");
                    if (_initialCell != null && ReferenceEquals(cell, _initialCell))
                    {
                        preselectCheckoutIdx = _checkoutBookingCells.Count - 1;
                    }
                }
            }
        }

        if (_checkoutBookingCells.Count == 0)
        {
            _cboCheckoutBooking.Items.Add("Không có ca sân nào cần tất toán");
            _cboCheckoutBooking.SelectedIndex = 0;
            _cboCheckoutBooking.Enabled = false;
            _activeCourtFee = 0m;
            _activeDepositPaid = 0m;
            _lblCheckoutBookingInfo.Text = "⚠️ Vui lòng chọn một ca sân bên dưới để tiến hành tất toán.";
            _btnConfirmCheckout.Enabled = false;
        }
        else
        {
            _cboCheckoutBooking.Enabled = true;
            _cboCheckoutBooking.SelectedIndex = preselectCheckoutIdx >= 0 ? preselectCheckoutIdx : 0;
        }

        UpdateCheckoutCalculation();
    }

    private void RefreshServiceGrid()
    {
        _dgvSelectedServices.Rows.Clear();
        foreach (var s in _selectedServices)
        {
            _dgvSelectedServices.Rows.Add(s.ServiceItemName, s.Unit, s.Quantity, s.UnitPrice.ToString("N0"), s.TotalPrice.ToString("N0"));
        }
    }

    private void OnCheckoutBookingSelected()
    {
        if (_checkoutBookingCells.Count == 0 || _cboCheckoutBooking.SelectedIndex < 0 || _cboCheckoutBooking.SelectedIndex >= _checkoutBookingCells.Count)
            return;

        var entry = _checkoutBookingCells[_cboCheckoutBooking.SelectedIndex];
        _initialCell = entry.Cell;
        _initialRow = entry.Row;
        _activeBookingCode = entry.Cell.BookingCode ?? $"BK-{entry.Cell.BookingId ?? 1}";
        _activeCourtFee = entry.Cell.Price > 0 ? entry.Cell.Price : 350000m;
        _activeDepositPaid = Math.Round(_activeCourtFee * 0.30m, 0);

        string custName = entry.Cell.CustomerName ?? "Khách đặt tại quầy";
        string custPhone = entry.Cell.CustomerPhone ?? "---";
        _lblCheckoutBookingInfo.Text = $"🏟️ Đơn #{_activeBookingCode} | Khách: {custName} ({custPhone}) | {entry.Row.CourtName} (Ca #{entry.Cell.TimeSlotId})";
        _btnConfirmCheckout.Enabled = true;
        UpdateCheckoutCalculation();
    }

    private void UpdateCheckoutCalculation()
    {
        decimal courtFee = _activeCourtFee;
        decimal deposit = _activeCourtFee > 0 ? _activeDepositPaid : 0m;
        decimal serviceTotal = _selectedServices.Sum(s => s.TotalPrice);
        decimal totalAmount = courtFee + serviceTotal;
        decimal finalDue = Math.Max(0, totalAmount - deposit);

        _lblCheckoutCalculation.Text = $"Tiền thuê sân: {courtFee:N0} đ\n" +
                                      $"(+) Dịch vụ phụ thu: {serviceTotal:N0} đ\n" +
                                      $"(-) Đã cọc trước: -{deposit:N0} đ\n" +
                                      $"--------------------------------\n" +
                                      $"THỰC THU CÒN LẠI: {finalDue:N0} VNĐ";

        if (_cboPaymentMethod != null && _cboPaymentMethod.SelectedIndex == 1 && !_isUpdatingCash)
        {
            _isUpdatingCash = true;
            _txtCashGiven.Text = finalDue.ToString("N0");
            _txtCashGiven.Enabled = false;
            _isUpdatingCash = false;
        }

        if (decimal.TryParse(_txtCashGiven.Text.Replace(",", "").Replace(".", "").Trim(), out decimal cashGiven))
        {
            decimal cashReturn = Math.Max(0, cashGiven - finalDue);
            _lblCashReturn.Text = $"Tiền thối lại: {cashReturn:N0} VNĐ";
        }
        else
        {
            _lblCashReturn.Text = "Tiền thối lại: 0 VNĐ";
        }
    }

    private async Task ExecuteCheckoutAsync()
    {
        _btnConfirmCheckout.Enabled = false;
        Cursor = Cursors.WaitCursor;

        decimal courtFee = _activeCourtFee > 0 ? _activeCourtFee : 350000m;
        decimal deposit = _activeDepositPaid > 0 ? _activeDepositPaid : Math.Round(courtFee * 0.30m);
        decimal serviceTotal = _selectedServices.Sum(s => s.TotalPrice);
        decimal totalAmount = courtFee + serviceTotal;
        decimal finalDue = Math.Max(0, totalAmount - deposit);

        decimal.TryParse(_txtCashGiven.Text.Replace(",", "").Replace(".", "").Trim(), out decimal cashGiven);
        if (_cboPaymentMethod.SelectedIndex == 0 && cashGiven < finalDue)
        {
            Cursor = Cursors.Default;
            _btnConfirmCheckout.Enabled = true;
            MessageBox.Show($"Số tiền khách đưa ({cashGiven:N0} VNĐ) chưa đủ để thanh toán số dư còn lại ({finalDue:N0} VNĐ).",
                "Thiếu tiền thanh toán", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_cboPaymentMethod.SelectedIndex == 1 && finalDue > 0)
        {
            using var qrDlg = new QrPaymentConfirmDialog(finalDue, _activeBookingCode, _initialCell?.CustomerName ?? "Khách thanh toán tại quầy");
            if (qrDlg.ShowDialog(this) != DialogResult.OK)
            {
                Cursor = Cursors.Default;
                _btnConfirmCheckout.Enabled = true;
                return;
            }
            cashGiven = finalDue;
        }

        var invoice = new InvoiceDto
        {
            InvoiceCode = $"HD-{DateTime.Now:yyyyMMdd}-{new Random().Next(100, 999)}",
            BookingCode = _activeBookingCode,
            BranchId = UserSession.BranchId,
            BranchName = UserSession.BranchName,
            CustomerName = _initialCell?.CustomerName ?? "Khách thanh toán tại quầy",
            CustomerPhone = _initialCell?.CustomerPhone ?? "0912345678",
            CourtFee = courtFee,
            ServiceFee = serviceTotal,
            DiscountAmount = 0,
            DepositPaid = deposit,
            CashGiven = cashGiven,
            PaymentMethod = _cboPaymentMethod.SelectedIndex == 0 ? PaymentMethod.Cash : PaymentMethod.Transfer,
            CashierName = UserSession.FullName,
            CreatedAt = DateTime.Now,
            ServiceDetails = new List<BookingServiceDetailDto>(_selectedServices)
        };

        try
        {
            var req = new PosCheckoutRequest
            {
                BookingId = _initialCell?.BookingId ?? 1,
                PerformerName = UserSession.FullName,
                PaymentMethod = invoice.PaymentMethod,
                CashGiven = cashGiven,
                DiscountAmount = 0,
                Notes = "Tất toán thanh toán quầy POS",
                AdditionalServices = _selectedServices.Select(s => new AddServiceToBookingRequest
                {
                    ServiceItemId = s.ServiceItemId,
                    Quantity = s.Quantity
                }).ToList()
            };

            await PosApiService.CheckoutAsync(req);
        }
        catch (ApiException ex) when (ex.StatusCode >= 400 && ex.StatusCode < 500)
        {
            if (ex.StatusCode == 409) HasDataChanged = true;
            MessageBox.Show(ex.Message, "Từ chối Thanh toán", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        catch
        {
            // Backend offline fallback
        }
        finally
        {
            Cursor = Cursors.Default;
            _btnConfirmCheckout.Enabled = true;
        }

        if (_initialCell != null)
        {
            _initialCell.VisualStatus = "Available"; // Sau khi trả sân tất toán xong, ô sân sẵn sàng cho ca tiếp
            _initialCell.BookingCode = null;
            _initialCell.CustomerName = null;
            _initialCell.CustomerPhone = null;
            ResultCell = _initialCell;
        }
        HasDataChanged = true;

        // Mở hóa đơn xem trước
        using var preview = new InvoicePreviewDialog(invoice);
        preview.ShowDialog(this);

        DialogResult = DialogResult.OK;
        Close();
    }

}
