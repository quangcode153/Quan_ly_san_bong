using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;
using BTLtruc_quan.WinForms.Controls.Buttons;
using BTLtruc_quan.WinForms.Controls.Common;
using BTLtruc_quan.WinForms.Services.Network;
using FontAwesome.Sharp;

namespace BTLtruc_quan.WinForms.Forms
{
    public sealed class AiAssistantDialog : Form
    {
        private Panel _pnlHeader = null!;
        private Label _lblTitle = null!;
        private Label _lblStatus = null!;
        private FlowLayoutPanel _pnlMessages = null!;
        private FlowLayoutPanel _pnlQuickReplies = null!;
        private Panel _pnlInput = null!;
        private TextBox _txtInput = null!;
        private ModernButton _btnSend = null!;
        private bool _isSending;
        private bool _welcomeAdded;
        private string _lastRole = string.Empty;
        private readonly List<ChatHistoryItem> _history = new();

        public AiAssistantDialog()
        {
            InitializeDialog();
        }

        private void InitializeDialog()
        {
            float factor = DpiHelper.GetScaleFactor(this);

            Text = "SportChain VN — Trợ lý AI Đặt Sân & Dịch Vụ";
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(248, 250, 252);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            MinimumSize = new Size(DpiHelper.Scale(360, factor), DpiHelper.Scale(440, factor));
            Size = new Size(DpiHelper.Scale(400, factor), DpiHelper.Scale(500, factor));
            Padding = new Padding(1);
            KeyPreview = true;
            Deactivate += (s, e) => Hide();
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    Hide();
                }
            };

            // Header
            _pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = DpiHelper.Scale(64, factor),
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(DpiHelper.Scale(16, factor), DpiHelper.Scale(10, factor), DpiHelper.Scale(16, factor), DpiHelper.Scale(10, factor))
            };

            _lblTitle = new Label
            {
                Text = "Trợ lý AI SportChain VN",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(DpiHelper.Scale(16, factor), DpiHelper.Scale(10, factor))
            };

            _lblStatus = new Label
            {
                Text = "Đang kiểm tra kết nối máy chủ AI...",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(DpiHelper.Scale(16, factor), DpiHelper.Scale(36, factor))
            };

            _pnlHeader.Controls.Add(_lblTitle);
            _pnlHeader.Controls.Add(_lblStatus);

            var btnClose = new Button
            {
                Text = "✕",
                ForeColor = Color.FromArgb(203, 213, 225),
                BackColor = Color.Transparent,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Size = new Size(DpiHelper.Scale(32, factor), DpiHelper.Scale(32, factor)),
                Location = new Point(_pnlHeader.Width - DpiHelper.Scale(42, factor), DpiHelper.Scale(16, factor)),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 41, 59);
            btnClose.Click += (s, e) => Hide();
            _pnlHeader.Controls.Add(btnClose);

            ApplyRoundedCorners(factor);
            Resize += (s, e) => ApplyRoundedCorners(DpiHelper.GetScaleFactor(this));
            Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = CreateRoundedRectPath(new Rectangle(0, 0, Width - 1, Height - 1), DpiHelper.Scale(16, DpiHelper.GetScaleFactor(this)));
                using var pen = new Pen(Color.FromArgb(203, 213, 225), 1.5f);
                e.Graphics.DrawPath(pen, path);
            };

            // Input bar
            _pnlInput = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = DpiHelper.Scale(62, factor),
                BackColor = Color.White,
                Padding = new Padding(DpiHelper.Scale(12, factor), DpiHelper.Scale(10, factor), DpiHelper.Scale(12, factor), DpiHelper.Scale(10, factor))
            };
            _pnlInput.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(226, 232, 240), 1f);
                e.Graphics.DrawLine(pen, 0, 0, _pnlInput.Width, 0);
            };

            _btnSend = new ModernButton
            {
                Dock = DockStyle.Right,
                Width = DpiHelper.Scale(96, factor),
                Text = "Gửi",
                IconChar = IconChar.PaperPlane,
                IconColor = Color.White,
                IconSize = DpiHelper.Scale(14, factor),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnSend.Click += async (s, e) => await SendCurrentMessageAsync();

            var inputWrapper = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 0, DpiHelper.Scale(8, factor), 0)
            };

            _txtInput = new TextBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10F),
                BorderStyle = BorderStyle.FixedSingle,
                PlaceholderText = "Hỏi về sân trống, giá đồ uống, chính sách..."
            };
            _txtInput.KeyDown += async (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && !e.Shift)
                {
                    e.SuppressKeyPress = true;
                    await SendCurrentMessageAsync();
                }
            };

            inputWrapper.Controls.Add(_txtInput);
            _pnlInput.Controls.Add(inputWrapper);
            _pnlInput.Controls.Add(_btnSend);

            // Quick replies (tùy biến theo Role)
            _pnlQuickReplies = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(DpiHelper.Scale(12, factor), DpiHelper.Scale(8, factor), DpiHelper.Scale(12, factor), DpiHelper.Scale(8, factor))
            };

            RefreshQuickChipsByRole(factor);

            // Messages container
            _pnlMessages = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(DpiHelper.Scale(12, factor))
            };
            _pnlMessages.SizeChanged += (s, e) => ResizeMessageBubbles();

            Controls.Add(_pnlMessages);
            Controls.Add(_pnlQuickReplies);
            Controls.Add(_pnlInput);
            Controls.Add(_pnlHeader);

            Shown += async (s, e) =>
            {
                string currentRole = UserSession.Role ?? string.Empty;
                if (!string.Equals(_lastRole, currentRole, StringComparison.OrdinalIgnoreCase))
                {
                    _lastRole = currentRole;
                    _history.Clear();
                    _pnlMessages.Controls.Clear();
                    _welcomeAdded = false;
                    _pnlQuickReplies.Visible = true;
                }

                if (!_welcomeAdded)
                {
                    _welcomeAdded = true;
                    AppendBubble("Xin chào! Tôi là Trợ lý AI SportChain VN. Bạn cần kiểm tra sân trống, bảng giá dịch vụ quầy hay chính sách đặt sân?", isUser: false);
                }
                bool healthy = await ChatbotApiService.CheckHealthAsync();
                if (!IsDisposed)
                {
                    RefreshQuickChipsByRole(DpiHelper.GetScaleFactor(this));
                    _lblStatus.Text = healthy
                        ? $"Đã kết nối AI ({NetworkConfig.ChatbotBaseUrl}) • Role: {UserSession.Role}"
                        : $"Chưa kết nối được AI ({NetworkConfig.ChatbotBaseUrl})";
                    _lblStatus.ForeColor = healthy
                        ? Color.FromArgb(52, 211, 153)
                        : Color.FromArgb(248, 113, 113);
                    _txtInput.Focus();
                }
            };
        }

        private void RefreshQuickChipsByRole(float factor)
        {
            _pnlQuickReplies.Controls.Clear();
            if (MainForm.IsAdminRole(UserSession.Role))
            {
                AddQuickChip("Doanh thu hôm nay và tháng này?", factor);
                AddQuickChip("Sản phẩm quầy nào bán chạy nhất?", factor);
                AddQuickChip("Kiểm tra tồn kho & đơn hôm nay", factor);
            }
            else if (MainForm.IsCustomerRole(UserSession.Role))
            {
                AddQuickChip("Kiểm tra sân trống hôm nay", factor);
                AddQuickChip("Quầy có bán nước suối, thuê vợt không?", factor);
                AddQuickChip("Chính sách hủy ca hoàn cọc?", factor);
            }
            else
            {
                AddQuickChip("Các đơn đặt sân hôm nay?", factor);
                AddQuickChip("Kiểm tra tồn kho nước & dụng cụ", factor);
                AddQuickChip("Kiểm tra sân trống hôm nay", factor);
            }
        }

        private void AddQuickChip(string text, float factor)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                UseMnemonic = false,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(15, 23, 42),
                Font = new Font("Segoe UI", 8.5F),
                Padding = new Padding(DpiHelper.Scale(6, factor), DpiHelper.Scale(2, factor), DpiHelper.Scale(6, factor), DpiHelper.Scale(2, factor)),
                Margin = new Padding(0, 0, DpiHelper.Scale(6, factor), DpiHelper.Scale(4, factor)),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btn.FlatAppearance.BorderSize = 1;
            btn.Click += async (s, e) =>
            {
                _txtInput.Text = text;
                await SendCurrentMessageAsync();
            };
            _pnlQuickReplies.Controls.Add(btn);
        }

        private async Task SendCurrentMessageAsync()
        {
            if (_isSending) return;
            string message = _txtInput.Text.Trim();
            if (string.IsNullOrEmpty(message)) return;

            _isSending = true;
            _btnSend.Enabled = false;
            _txtInput.Clear();
            _pnlQuickReplies.Visible = false;

            AppendBubble(message, isUser: true);
            var thinkingBubble = AppendBubble("Trợ lý AI đang chuẩn bị câu trả lời cho bạn...", isUser: false);

            var recentHistory = _history.Count > 10
                ? _history.GetRange(_history.Count - 10, 10)
                : _history;

            var result = await ChatbotApiService.SendMessageAsync(message, recentHistory);
            if (IsDisposed) return;

            _pnlMessages.Controls.Remove(thinkingBubble);
            thinkingBubble.Dispose();

            string replyText = result.Success ? result.Reply : result.ErrorMessage;
            AppendBubble(replyText, isUser: false, isError: !result.Success);

            if (result.Success)
            {
                _history.Add(new ChatHistoryItem { role = "user", content = message });
                _history.Add(new ChatHistoryItem { role = "assistant", content = replyText });
            }

            _btnSend.Enabled = true;
            _isSending = false;
            _txtInput.Focus();
        }

        private Control AppendBubble(string text, bool isUser, bool isError = false)
        {
            float factor = DpiHelper.GetScaleFactor(this);
            int maxBubbleWidth = Math.Max(DpiHelper.Scale(240, factor), _pnlMessages.ClientSize.Width - DpiHelper.Scale(48, factor));

            var row = new Panel
            {
                Width = Math.Max(DpiHelper.Scale(260, factor), _pnlMessages.ClientSize.Width - DpiHelper.Scale(28, factor)),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, DpiHelper.Scale(8, factor)),
                BackColor = Color.Transparent
            };

            var bubble = new Panel
            {
                AutoSize = true,
                MaximumSize = new Size(maxBubbleWidth, 0),
                Padding = new Padding(DpiHelper.Scale(12, factor), DpiHelper.Scale(8, factor), DpiHelper.Scale(12, factor), DpiHelper.Scale(8, factor)),
                BackColor = isUser
                    ? Color.FromArgb(16, 185, 129)
                    : (isError ? Color.FromArgb(254, 242, 242) : Color.White)
            };

            bubble.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                if (!isUser)
                {
                    using var pen = new Pen(isError ? Color.FromArgb(252, 165, 165) : Color.FromArgb(226, 232, 240), 1f);
                    e.Graphics.DrawRectangle(pen, 0, 0, bubble.Width - 1, bubble.Height - 1);
                }
            };

            var lbl = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(maxBubbleWidth - DpiHelper.Scale(24, factor), 0),
                Text = text,
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = isUser
                    ? Color.White
                    : (isError ? Color.FromArgb(185, 28, 28) : Color.FromArgb(15, 23, 42))
            };

            bubble.Controls.Add(lbl);
            row.Controls.Add(bubble);

            bubble.PerformLayout();
            row.PerformLayout();
            if (isUser)
            {
                bubble.Left = Math.Max(0, row.Width - bubble.Width);
            }

            _pnlMessages.Controls.Add(row);
            _pnlMessages.ScrollControlIntoView(row);
            return row;
        }

        private void ResizeMessageBubbles()
        {
            if (_pnlMessages == null || _pnlMessages.IsDisposed) return;
            float factor = DpiHelper.GetScaleFactor(this);
            int rowWidth = Math.Max(DpiHelper.Scale(260, factor), _pnlMessages.ClientSize.Width - DpiHelper.Scale(28, factor));
            foreach (Control row in _pnlMessages.Controls)
            {
                row.Width = rowWidth;
            }
        }

        private void ApplyRoundedCorners(float factor)
        {
            if (Width <= 0 || Height <= 0) return;
            using var path = CreateRoundedRectPath(new Rectangle(0, 0, Width, Height), DpiHelper.Scale(16, factor));
            Region?.Dispose();
            Region = new Region(path);
        }

        private static GraphicsPath CreateRoundedRectPath(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
