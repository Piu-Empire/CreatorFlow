using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using CreatorFlow.Controls;
using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Board;

/// <summary>
/// Dialog "Giao việc cho Creator": Owner/Manager tick MỘT HOẶC NHIỀU Creator của Project và đặt deadline riêng cho từng người.
/// Giao diện tĩnh nằm trong AssignContentDialog.Designer.cs; các dòng Creator được dựng trong code vì số lượng thay đổi theo Project.
/// Việc kiểm tra quyền / đúng Project / deadline hợp lệ do ContentService.AssignContent đảm nhiệm
/// (dialog chỉ kiểm tra nhanh để báo lỗi ngay dưới danh sách).
/// </summary>
public partial class AssignContentDialog : Form
{
    private sealed class CreatorRow
    {
        public required ProjectMemberInfo Member { get; init; }
        public required CheckBox Check { get; init; }
        public required DateTimePicker Deadline { get; init; }
        public MyTaskItem? Existing { get; init; }
    }

    private readonly List<CreatorRow> _rows = new();

    /// <summary>Danh sách người nhận sau khi giao (đọc sau khi ShowDialog() trả về DialogResult.OK).</summary>
    public List<AssignmentRequest> Assignments { get; private set; } = new();

    /// <summary>Constructor không tham số CHỈ để Visual Studio Designer mở được form.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public AssignContentDialog()
    {
        InitializeComponent();
    }

    /// <param name="creators">Creator có thể giao (thuộc đúng Project).</param>
    /// <param name="currentAssignments">Những người đang được giao Content này (để tick sẵn, giữ tiến độ/deadline).</param>
    /// <param name="contentDeadline">Deadline chung của Content, dùng làm gợi ý khi người mới chưa có deadline riêng.</param>
    public AssignContentDialog(
        string contentCode,
        string contentTitle,
        List<ProjectMemberInfo> creators,
        List<MyTaskItem> currentAssignments,
        DateTime? contentDeadline)
    {
        InitializeComponent();

        lblSub.Text = $"{contentCode} — {contentTitle}";

        if (creators.Count == 0)
        {
            btnSubmit.Enabled = false;
            ShowError(Ui.T("NoCreatorsAvailableForAssignment"));
        }

        foreach (var member in creators)
        {
            var existing = currentAssignments.FirstOrDefault(a => a.AssigneeUserId == member.UserId);
            var row = BuildRow(member, existing, contentDeadline);
            _rows.Add(row);
        }

        AcceptButton = btnSubmit;
        CancelButton = btnCancel;
        ApplyMonochromeEditorialStyle();
        Load += (_, _) =>
        {
            // Đo sau khi WinForms đã áp dụng DPI và phông chữ của tiêu đề.
            int gap = LogicalToDeviceUnits(6);
            int bottom = pnlCreators.Bottom;
            lblSub.Top = lblHeader.Bottom + gap;
            lblSub.Height = lblSub.Font.Height + gap;
            pnlDivider.Top = lblSub.Bottom + gap;
            lblCreator.Top = pnlDivider.Bottom + gap;
            lblCreatorNote.Top = lblCreator.Bottom + gap;
            lblCreatorNote.Height = lblCreatorNote.GetPreferredSize(new Size(lblCreatorNote.Width, 0)).Height;
            pnlCreators.Top = lblCreatorNote.Bottom + gap;
            pnlCreators.Height = bottom - pnlCreators.Top;
        };
    }

    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);

    private void ApplyMonochromeEditorialStyle()
    {
        SuspendLayout();
        DoubleBuffered = true;
        Text = Ui.T("CreatorFlowAssignContent");
        BackColor = UITheme.White;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        int padX = S(28);
        int padTop = S(24);
        int innerW = S(544);

        // 1. Header: tiêu đề + dòng mã/tiêu đề Content
        lblHeader.Font = UITheme.FontAuthTitle;
        lblHeader.ForeColor = UITheme.AuthTextPrimary;
        lblHeader.UseMnemonic = false;
        lblHeader.AutoSize = true;
        lblHeader.Location = new Point(padX - S(2), padTop);

        Size hdrSz = TextRenderer.MeasureText(lblHeader.Text, lblHeader.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

        lblSub.Font = UITheme.FontAuthBody;
        lblSub.ForeColor = UITheme.AuthTextSecondary;
        lblSub.UseMnemonic = false;
        lblSub.AutoSize = false;
        lblSub.AutoEllipsis = true;
        lblSub.Location = new Point(padX, padTop + hdrSz.Height + S(4));
        lblSub.SetBounds(padX, lblSub.Top, innerW, lblSub.Font.Height + S(4));

        int y = lblSub.Bottom + S(14);
        pnlDivider.BackColor = UITheme.Neutral200;
        pnlDivider.SetBounds(padX, y, innerW, 1);
        y += 1 + S(16);

        // 2. Nhãn chọn Creator + hướng dẫn
        int labelH = TextRenderer.MeasureText("Ág", UITheme.FontAuthLabel, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;

        lblCreator.Font = UITheme.FontAuthLabel;
        lblCreator.ForeColor = UITheme.Neutral600;
        lblCreator.UseMnemonic = false;
        lblCreator.AutoSize = true;
        lblCreator.Location = new Point(padX, y);
        y += labelH + S(6);

        lblCreatorNote.Font = UITheme.FontAuthError;
        lblCreatorNote.ForeColor = UITheme.AuthTextSecondary;
        lblCreatorNote.UseMnemonic = false;
        lblCreatorNote.AutoSize = false;
        Size noteSz = TextRenderer.MeasureText(lblCreatorNote.Text, lblCreatorNote.Font, new Size(innerW, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        lblCreatorNote.SetBounds(padX, y, innerW, noteSz.Height);
        y += noteSz.Height + S(12);

        // 3. Danh sách Creator dạng thẻ bo góc
        int listH = pnlCreators.PreferredHeight;
        pnlCreators.Visible = listH > 0;
        pnlCreators.SetBounds(padX, y, innerW, listH);
        y += listH + S(12);

        // 4. Vùng lỗi cố định (cao 18px để dialog không nhảy chiều cao)
        _lblError.Font = UITheme.FontAuthError;
        _lblError.ForeColor = UITheme.Danger;
        _lblError.UseMnemonic = false;
        _lblError.AutoSize = false;
        _lblError.SetBounds(padX, y, innerW, S(18));
        y += S(18) + S(12);

        // 5. Footer: Hủy (Secondary) + Giao việc (Primary)
        pnlDivider2.BackColor = UITheme.Neutral200;
        pnlDivider2.SetBounds(padX, y, innerW, 1);
        y += 1 + S(16);

        int btnH = S(40);
        int submitW = S(150);
        int cancelW = S(100);
        btnSubmit.Style = RoundButtonStyle.Primary;
        btnSubmit.Font = UITheme.FontAuthBodySemibold;
        btnSubmit.SetBounds(padX + innerW - submitW, y, submitW, btnH);

        btnCancel.Style = RoundButtonStyle.Secondary;
        btnCancel.Font = UITheme.FontAuthBodySemibold;
        btnCancel.SetBounds(btnSubmit.Left - S(12) - cancelW, y, cancelW, btnH);

        int totalH = y + btnH + padTop;
        ClientSize = new Size(padX * 2 + innerW, totalH);
        ResumeLayout(true);
    }

    private CreatorRow BuildRow(ProjectMemberInfo member, MyTaskItem? existing, DateTime? contentDeadline)
    {
        bool isDone = existing?.Status == AssignmentStatus.Completed;

        // CheckBox / DateTimePicker gốc vẫn giữ nguyên vai trò lưu trạng thái & event;
        // phần hiển thị/tương tác do CreatorRowControl vẽ và đồng bộ với 2 control này.
        var check = new CheckBox
        {
            Text = member.Name,
            AutoSize = false,
            Size = new Size(10, 10),
            Visible = false,
            Checked = existing != null,
            Enabled = !isDone, // người đã hoàn thành luôn nằm trong danh sách, không bỏ giao được
        };

        var deadline = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = Ui.DatePattern,
            ShowCheckBox = true,
            Font = UITheme.FontBody,
            Size = new Size(S(150), S(28)),
            Value = (existing?.Deadline ?? contentDeadline ?? DateTime.Today.AddDays(7)).Date,
            // Tick = đặt deadline riêng (hiện giá trị hiện tại nếu đã có); bỏ tick = giữ nguyên / chưa đặt.
            Checked = existing?.Deadline.HasValue == true,
            Enabled = !isDone && existing != null,
        };

        // Chỉ bật ô ngày khi Creator đó được tick.
        check.CheckedChanged += (_, _) =>
        {
            deadline.Enabled = check.Checked;
            ShowError(null);
        };

        var rowControl = new CreatorRowControl(check, deadline, existing);
        pnlCreators.AddRow(rowControl);

        return new CreatorRow { Member = member, Check = check, Deadline = deadline, Existing = existing };
    }

    private void btnSubmit_Click(object? sender, EventArgs e)
    {
        ShowError(null);

        var chosen = _rows.Where(r => r.Check.Checked).ToList();
        if (chosen.Count == 0)
        {
            ShowError(Ui.T("SelectAtLeastOneCreator"));
            return;
        }

        // Validation hiện ngay dưới danh sách (style guide mục 13); service vẫn kiểm tra lại khi lưu.
        var result = new List<AssignmentRequest>();
        foreach (var row in chosen)
        {
            DateTime? deadline = row.Deadline.Enabled && row.Deadline.Checked ? row.Deadline.Value.Date : null;
            try
            {
                TaskRules.ValidateNewDeadline(deadline, row.Existing?.Deadline, DateTime.Today);
            }
            catch (ContentValidationException ex)
            {
                ShowError($"{row.Member.Name}: {Ui.Error(ex)}");
                row.Deadline.Focus();
                return;
            }
            result.Add(new AssignmentRequest(row.Member.UserId, deadline));
        }

        Assignments = result;
        DialogResult = DialogResult.OK;
    }

    private void ShowError(string? message) => _lblError.Text = message ?? string.Empty;

    /// <summary>Thẻ danh sách Creator bo góc 12px, viền 1px Neutral200, tối đa 4 dòng hiển thị, cuộn mảnh bên trong.</summary>
    private sealed class CreatorAssignList : Panel
    {
        private const int MaxVisibleRows = 4;

        private readonly List<CreatorRowControl> _rows = new();
        private readonly Panel _viewport;
        private int _scrollY;
        private int _maxScroll;
        private bool _draggingThumb;
        private bool _thumbHovered;
        private int _dragStartMouseY;
        private int _dragStartScrollY;

        public CreatorAssignList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            AccessibleRole = AccessibleRole.List;
            AccessibleName = Ui.T("WorkspaceAvailableCreators");

            _viewport = new Panel
            {
                BackColor = UITheme.White,
                Location = new Point(1, 1),
                Margin = Padding.Empty,
                Padding = Padding.Empty,
            };
            Controls.Add(_viewport);
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);
        private int RowHeight => S(54);
        private int ScrollGutter => S(10);

        /// <summary>Chiều cao vừa đủ cho số dòng hiện có (tối đa 4 dòng), không có khoảng trống thừa.</summary>
        public int PreferredHeight
        {
            get
            {
                int visible = Math.Min(_rows.Count, MaxVisibleRows);
                return visible <= 0 ? 0 : visible * RowHeight + S(4);
            }
        }

        public void AddRow(CreatorRowControl row)
        {
            _rows.Add(row);
            row.WheelScrolled += HandleWheel;
            _viewport.Controls.Add(row);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateRegion();
            LayoutRows();
            Invalidate();
        }

        private void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0)
            {
                Region = null;
                return;
            }
            using var path = UITheme.CreateRoundedRectanglePath(new Rectangle(0, 0, Width, Height), S(12));
            Region? old = Region;
            Region = new Region(path);
            old?.Dispose();
        }

        private void LayoutRows()
        {
            int rowH = RowHeight;
            int inset = S(2);
            int viewportH = Math.Max(0, Height - inset * 2);
            int contentH = _rows.Count * rowH;
            _maxScroll = Math.Max(0, contentH - viewportH);
            _scrollY = Math.Clamp(_scrollY, 0, _maxScroll);

            bool showScroll = _maxScroll > 0;
            int gutter = showScroll ? ScrollGutter : 0;
            int viewportW = Math.Max(0, Width - inset * 2 - gutter);
            _viewport.SetBounds(inset, inset, viewportW, viewportH);
            UpdateViewportRegion(viewportW, viewportH);

            for (int i = 0; i < _rows.Count; i++)
            {
                CreatorRowControl row = _rows[i];
                row.ShowDivider = i < _rows.Count - 1;
                row.SetBounds(0, i * rowH - _scrollY, viewportW, rowH);
            }
        }

        private void UpdateViewportRegion(int viewportW, int viewportH)
        {
            if (viewportW <= 0 || viewportH <= 0)
            {
                Region? oldEmpty = _viewport.Region;
                _viewport.Region = null;
                oldEmpty?.Dispose();
                return;
            }
            using var path = UITheme.CreateRoundedRectanglePath(new Rectangle(0, 0, viewportW, viewportH), Math.Max(2, S(10)));
            Region? old = _viewport.Region;
            _viewport.Region = new Region(path);
            old?.Dispose();
        }

        private void HandleWheel(int delta)
        {
            if (_maxScroll <= 0) return;
            int step = Math.Sign(delta);
            if (step == 0) return;
            int next = Math.Clamp(_scrollY - step * RowHeight, 0, _maxScroll);
            if (next == _scrollY) return;
            _scrollY = next;
            LayoutRows();
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            HandleWheel(e.Delta);
        }

        private Rectangle GetTrackRect()
        {
            int x = Width - S(7);
            return new Rectangle(x, S(6), S(4), Math.Max(0, Height - S(12)));
        }

        private Rectangle GetThumbRect()
        {
            Rectangle track = GetTrackRect();
            int contentH = _rows.Count * RowHeight;
            int viewportH = Math.Max(1, Height - S(4));
            int thumbH = contentH <= 0 ? track.Height : Math.Max(S(20), (int)Math.Round(track.Height * (double)viewportH / contentH));
            thumbH = Math.Min(track.Height, thumbH);
            int y = track.Y;
            if (_maxScroll > 0)
                y += (int)Math.Round((track.Height - thumbH) * (_scrollY / (double)_maxScroll));
            return new Rectangle(track.X, y, track.Width, thumbH);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || _maxScroll <= 0) return;
            if (!GetThumbRect().Contains(e.Location)) return;

            _draggingThumb = true;
            _dragStartMouseY = e.Y;
            _dragStartScrollY = _scrollY;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_draggingThumb)
            {
                Rectangle track = GetTrackRect();
                Rectangle thumb = GetThumbRect();
                int travel = Math.Max(1, track.Height - thumb.Height);
                int deltaY = e.Y - _dragStartMouseY;
                int next = _dragStartScrollY + (int)Math.Round(deltaY * (double)_maxScroll / travel);
                next = Math.Clamp(next, 0, _maxScroll);
                if (next != _scrollY)
                {
                    _scrollY = next;
                    LayoutRows();
                    Invalidate();
                }
                return;
            }

            bool hover = _maxScroll > 0 && GetThumbRect().Contains(e.Location);
            if (hover != _thumbHovered)
            {
                _thumbHovered = hover;
                Cursor = hover ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_draggingThumb) return;
            _draggingThumb = false;
            Capture = false;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_thumbHovered && !_draggingThumb)
            {
                _thumbHovered = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 0 || Height <= 0) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UITheme.White);

            using (var borderPath = UITheme.CreateRoundedRectanglePath(new Rectangle(1, 1, Width - 2, Height - 2), Math.Max(2, S(11))))
            using (var borderPen = new Pen(UITheme.Neutral200, 1f))
            {
                g.DrawPath(borderPen, borderPath);
            }

            if (_maxScroll > 0)
            {
                Rectangle thumb = GetThumbRect();
                Color fill = _draggingThumb || _thumbHovered ? UITheme.Neutral400 : UITheme.Neutral300;
                using var thumbPath = UITheme.CreateRoundedRectanglePath(thumb, Math.Max(2, thumb.Width / 2));
                using var brush = new SolidBrush(fill);
                g.FillPath(brush, thumbPath);
            }
        }
    }

    /// <summary>
    /// Một dòng Creator: checkbox đơn sắc 18px + tên/tiến độ + ô deadline bo góc.
    /// Tất cả trạng thái đọc/ghi qua CheckBox & DateTimePicker gốc (ẩn khỏi giao diện).
    /// </summary>
    private sealed class CreatorRowControl : Control
    {
        private const int WmKeyDown = 0x0100;
        private const int VkF4 = 0x73;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private readonly CheckBox _check;
        private readonly DateTimePicker _picker;
        private readonly Panel _pickerHost;
        private readonly string _metaText;
        private readonly bool _isDone;
        private bool _hovered;
        private bool _checkHovered;
        private bool _dateHovered;

        public event Action<int>? WheelScrolled;

        public bool ShowDivider { get; set; }

        public CreatorRowControl(CheckBox check, DateTimePicker picker, MyTaskItem? existing)
        {
            _check = check;
            _picker = picker;
            _isDone = existing?.Status == AssignmentStatus.Completed;
            _metaText = existing is null
                ? string.Empty
                : (_isDone ? Ui.T("WorkspaceCompleted") : string.Format(Ui.T("WorkspaceProgress"), existing.ProgressPercent));

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
            AccessibleRole = AccessibleRole.CheckButton;
            AccessibleName = check.Text;

            _pickerHost = new Panel
            {
                BackColor = UITheme.White,
                Location = new Point(0, 0),
                Size = new Size(1, 1),
                Margin = Padding.Empty,
                Padding = Padding.Empty,
            };
            Controls.Add(_pickerHost);
            _pickerHost.Controls.Add(_picker);

            _check.CheckedChanged += (_, _) => Invalidate();
            _check.EnabledChanged += (_, _) => { UpdateCursor(Point.Empty); Invalidate(); };
            _picker.ValueChanged += (_, _) => Invalidate();
            _picker.EnabledChanged += (_, _) => { LayoutPicker(); Invalidate(); };
            _picker.GotFocus += (_, _) => Invalidate();
            _picker.LostFocus += (_, _) => Invalidate();
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        private Rectangle CheckRect
        {
            get
            {
                int size = S(18);
                return new Rectangle(S(14), (Height - size) / 2, size, size);
            }
        }

        private Rectangle DateRect
        {
            get
            {
                int w = S(172);
                int h = S(36);
                return new Rectangle(Math.Max(0, Width - S(12) - w), (Height - h) / 2, w, h);
            }
        }

        private Rectangle MiniCheckRect
        {
            get
            {
                Rectangle date = DateRect;
                int size = S(16);
                return new Rectangle(date.X + S(10), date.Y + (date.Height - size) / 2, size, size);
            }
        }

        private Rectangle NameAreaRect
        {
            get
            {
                Rectangle check = CheckRect;
                Rectangle date = DateRect;
                int left = check.Right + S(12);
                return Rectangle.FromLTRB(left, 0, Math.Max(left, date.Left), Height);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutPicker();
        }

        private void LayoutPicker()
        {
            if (Width <= 0 || Height <= 0) return;
            Rectangle date = DateRect;
            int dh = Math.Max(20, _picker.PreferredHeight);
            // Host 1x1 đặt sát mép dưới ô ngày để che hoàn toàn khung Win32 của DateTimePicker,
            // nhưng vẫn giữ handle thật để bật popup lịch bằng VK_F4.
            _pickerHost.SetBounds(date.X + S(20), Height - S(2), 1, 1);
            _picker.SetBounds(-S(32), -dh + S(5), Math.Max(S(80), date.Width), dh);
        }

        private void UpdateCursor(Point p)
        {
            bool overCheck = CheckRect.Contains(p) || NameAreaRect.Contains(p) && p.X > CheckRect.Right;
            bool overDate = DateRect.Contains(p);
            if (overDate)
                Cursor = _picker.Enabled ? Cursors.Hand : Cursors.Default;
            else if (overCheck)
                Cursor = _check.Enabled ? Cursors.Hand : Cursors.Default;
            else
                Cursor = Cursors.Default;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (_hovered) return;
            _hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            _checkHovered = false;
            _dateHovered = false;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool checkHover = _check.Enabled && (CheckRect.Contains(e.Location) || NameAreaRect.Contains(e.Location) && !DateRect.Contains(e.Location));
            bool dateHover = _picker.Enabled && DateRect.Contains(e.Location);
            if (checkHover != _checkHovered || dateHover != _dateHovered)
            {
                _checkHovered = checkHover;
                _dateHovered = dateHover;
                Invalidate();
            }
            UpdateCursor(e.Location);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();

            bool inCheckArea = CheckRect.Contains(e.Location) ||
                (NameAreaRect.Contains(e.Location) && e.X > CheckRect.Right && !DateRect.Contains(e.Location));
            if (inCheckArea)
            {
                if (!_check.Enabled) return;
                _check.Checked = !_check.Checked;
                Invalidate();
                return;
            }

            if (!DateRect.Contains(e.Location) || !_picker.Enabled) return;

            if (_picker.CanFocus) _picker.Focus();

            // Vùng mini checkbox của ô ngày: bật/tắt đặt deadline riêng, không mở lịch.
            if (e.X <= DateRect.X + S(40))
            {
                _picker.Checked = !_picker.Checked;
                Invalidate();
                return;
            }

            if (!_picker.Checked)
            {
                _picker.Checked = true;
                Invalidate();
            }

            if (_picker.IsHandleCreated)
                PostMessage(_picker.Handle, WmKeyDown, (IntPtr)VkF4, IntPtr.Zero);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            WheelScrolled?.Invoke(e.Delta);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space && _check.Enabled)
            {
                _check.Checked = !_check.Checked;
                e.Handled = true;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 0 || Height <= 0) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color bg = _hovered && _check.Enabled ? UITheme.Neutral50 : UITheme.White;
            using (var bgBrush = new SolidBrush(bg))
                g.FillRectangle(bgBrush, ClientRectangle);

            // Checkbox chọn Creator
            DrawCheckBox(g, CheckRect, _check.Checked, _check.Enabled, _checkHovered);

            // Tên Creator + tiến độ
            Rectangle nameArea = NameAreaRect;
            if (nameArea.Width > S(8))
            {
                Color nameColor = _check.Enabled ? UITheme.AuthTextPrimary : UITheme.Neutral400;
                var nameFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

                if (string.IsNullOrEmpty(_metaText))
                {
                    TextRenderer.DrawText(g, _check.Text, UITheme.FontAuthBodySemibold, nameArea, nameColor, nameFlags);
                }
                else
                {
                    int top = Math.Max(0, (Height - S(34)) / 2);
                    var nameRect = new Rectangle(nameArea.X, top, nameArea.Width, S(20));
                    var metaRect = new Rectangle(nameArea.X, top + S(19), nameArea.Width, S(16));
                    TextRenderer.DrawText(g, _check.Text, UITheme.FontAuthBodySemibold, nameRect, nameColor, nameFlags);
                    Color metaColor = _check.Enabled ? UITheme.AuthTextSecondary : UITheme.Neutral400;
                    TextRenderer.DrawText(g, _metaText, UITheme.FontAuthError, metaRect, metaColor,
                        nameFlags | TextFormatFlags.Top);
                }
            }

            // Ô deadline bo góc
            DrawDateSurface(g);

            // Đường kẻ mảnh giữa các dòng
            if (ShowDivider)
            {
                using var line = new SolidBrush(UITheme.Neutral100);
                g.FillRectangle(line, S(14), Height - 1, Math.Max(0, Width - S(28)), 1);
            }
        }

        private void DrawCheckBox(Graphics g, Rectangle r, bool isChecked, bool enabled, bool hovered)
        {
            int radius = Math.Max(3, S(4));
            using var path = UITheme.CreateRoundedRectanglePath(r, radius);
            if (isChecked)
            {
                Color fill = enabled ? UITheme.Neutral900 : UITheme.Neutral400;
                using var br = new SolidBrush(fill);
                g.FillPath(br, path);

                float scale = DeviceDpi / 96f;
                using var tickPen = new Pen(UITheme.White, Math.Max(1.4f, 1.6f * scale))
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round,
                };
                g.DrawLines(tickPen,
                [
                    new PointF(r.X + r.Width * 0.24f, r.Y + r.Height * 0.52f),
                    new PointF(r.X + r.Width * 0.44f, r.Y + r.Height * 0.72f),
                    new PointF(r.X + r.Width * 0.78f, r.Y + r.Height * 0.30f),
                ]);
            }
            else
            {
                Color fill = enabled ? UITheme.White : UITheme.Neutral100;
                Color border = enabled ? (hovered ? UITheme.Neutral400 : UITheme.Neutral300) : UITheme.Neutral200;
                using var br = new SolidBrush(fill);
                using var pen = new Pen(border, 1.2f);
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }
        }

        private void DrawDateSurface(Graphics g)
        {
            Rectangle rect = DateRect;
            if (rect.Width <= 0) return;

            bool en = _picker.Enabled;
            bool focused = en && _picker.Focused;
            Color fill = en ? UITheme.White : UITheme.Neutral100;
            Color border = !en
                ? UITheme.Neutral200
                : (focused ? UITheme.Neutral900 : (_dateHovered ? UITheme.Neutral400 : UITheme.Neutral300));
            float bw = focused ? 1.5f : 1f;

            var drawRect = new Rectangle(rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
            using (var path = UITheme.CreateRoundedRectanglePath(drawRect, S(8)))
            using (var bg = new SolidBrush(fill))
            using (var pen = new Pen(border, bw))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            // Mini checkbox có/không đặt deadline riêng
            bool isChecked = _picker.Checked;
            Rectangle mini = MiniCheckRect;
            DrawCheckBox(g, mini, isChecked, en, _dateHovered);

            int padR = S(10);
            int chevronSz = S(15);
            int textLeft = mini.Right + S(8);
            var textRect = new Rectangle(textLeft, rect.Y,
                Math.Max(S(20), rect.Right - textLeft - chevronSz - padR - S(4)), rect.Height);

            string display = isChecked ? _picker.Value.ToString(Ui.DatePattern) : Ui.T("WorkspaceNoDueDate");
            Color fg = !en
                ? UITheme.Neutral400
                : (isChecked ? UITheme.AuthTextPrimary : UITheme.AuthTextSecondary);
            TextRenderer.DrawText(g, display, UITheme.FontAuthBody, textRect, fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            UIIcons.Chevron(g, new Rectangle(rect.Right - padR - chevronSz, rect.Y + (rect.Height - chevronSz) / 2, chevronSz, chevronSz),
                ChevronDir.Down, en ? UITheme.AuthTextSecondary : UITheme.Neutral300, 1.6f);
        }
    }
}
