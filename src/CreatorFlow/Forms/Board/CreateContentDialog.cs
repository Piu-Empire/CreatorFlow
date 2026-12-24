using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Controls;
using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Board;

/// <summary>
/// Dialog tạo nội dung mới (Monochrome Editorial):
/// - Giữ nguyên 100% control, tên trong Designer.cs, CollectPlatforms(), Normalize(), GetValidationError() và Draft.
/// - Bố cục 2 cột đối xứng (innerW = 544px, 2 cột × 264px, khe 16px), ô nhập bo 8px viền focus 1.5px #171717.
/// - Nền tảng hiển thị dạng pill toggle chip gắn 1-1 với CheckBox gốc (Visible = false).
/// </summary>
public partial class CreateContentDialog : Form
{
    private readonly List<ProjectMemberInfo> _members;
    private RoundedFieldBox? _titleBox;
    private FlowLayoutPanel? _pillFlow;

    /// <summary>Kết quả nhập, đọc sau khi ShowDialog() trả về DialogResult.OK.</summary>
    public ContentDraft Draft { get; private set; } = new();

    /// <param name="platforms">Tên các nền tảng đang bật (lấy từ ContentService.GetAvailablePlatforms) — mỗi tên là 1 checkbox.</param>
    public CreateContentDialog(List<ProjectMemberInfo> members, List<string> platforms, ContentStatus initialStatus = ContentStatus.Idea)
    {
        InitializeComponent();
        _members = members;
        _ = initialStatus;

        if (platforms.Count == 0)
        {
            _pnlPlatforms.Controls.Add(new Label
            {
                Text = Ui.T("NoPlatformsEnabledCheckThePlatformCatalog"),
                AutoSize = true,
                ForeColor = UITheme.Danger,
                Margin = Padding.Empty,
            });
        }
        else
        {
            foreach (string name in platforms)
                _pnlPlatforms.Controls.Add(new CheckBox { Text = name, AutoSize = true, Margin = new Padding(0, 0, 24, 0) });
        }

        lblHeader.UseMnemonic = false;
        lblHeader.Text = Ui.T("CreateContent4");

        _cboPriority.Items.AddRange(new object[] { Priority.High, Priority.Medium, Priority.Low });
        _cboPriority.SelectedIndex = 1; // Medium

        _cboSprint.Items.AddRange(ContentService.AvailableSprints);
        _cboSprint.SelectedIndex = Array.IndexOf(ContentService.AvailableSprints, ContentService.DefaultSprint);
        if (_cboSprint.SelectedIndex < 0) _cboSprint.SelectedIndex = 0;

        _cboAssignee.DataSource = _members;
        if (_members.Count > 0) _cboAssignee.SelectedIndex = 0;

        _dtpDeadline.Value = DateTime.Today.AddDays(7);

        // Ngày dự kiến đăng là tùy chọn: để bỏ tick = chưa lên lịch đăng. Gán Value trước rồi mới bỏ tick.
        _dtpPlannedPublish.Value = DateTime.Today.AddDays(10);
        _dtpPlannedPublish.Checked = false;

        _cboContentType.Items.AddRange(ContentService.AvailableContentTypes);
        _cboContentType.SelectedIndex = Math.Max(0, Array.IndexOf(ContentService.AvailableContentTypes, ContentService.DefaultContentType));

        AcceptButton = btnSubmit;
        CancelButton = btnCancel;
        ApplyMonochromeEditorialLayout();
        Shown += (_, _) => _txtTitle.Focus();
    }

    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);

    private void ApplyMonochromeEditorialLayout()
    {
        SuspendLayout();
        DoubleBuffered = true;
        Text = Ui.T("CreatorFlowCreateContent");
        BackColor = UITheme.White;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        int padX = S(28);
        int padTop = S(24);
        int innerW = S(544);
        int colGap = S(16);
        int colW = (innerW - colGap) / 2; // 264px
        int rowGap = S(16);
        int labelGap = S(6);
        int fieldH = S(40);
        int hookH = S(76);

        // Chuẩn hóa toàn bộ label: 9pt Semibold #525252, NoPrefix
        foreach (Label lbl in new[] { lblTitle, lblHook, lblPlatforms, lblPriority, lblSprint, lblAssignee, lblDuration, lblDeadline, lblPlannedPublish, lblContentType })
        {
            lbl.Font = UITheme.FontAuthLabel;
            lbl.ForeColor = UITheme.Neutral600;
            lbl.UseMnemonic = false;
            lbl.AutoSize = true;
        }

        // 1. Header: Tiêu đề "Tạo nội dung mới" (đồng bộ 100% cỡ chữ UITheme.FontAuthTitle như các trang khác)
        lblHeader.Font = UITheme.FontAuthTitle;
        lblHeader.ForeColor = UITheme.AuthTextPrimary;
        lblHeader.AutoSize = true;
        lblHeader.Location = new Point(padX - S(2), padTop);

        Size hdrSz = TextRenderer.MeasureText(lblHeader.Text, lblHeader.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

        lblSub.Text = Ui.T("EnterDetailsToStartProduction");
        lblSub.Font = UITheme.FontAuthBody;
        lblSub.ForeColor = UITheme.AuthTextSecondary;
        lblSub.UseMnemonic = false;
        lblSub.Location = new Point(padX, padTop + hdrSz.Height + S(4));
        int subH = TextRenderer.MeasureText(lblSub.Text, lblSub.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;

        int y = lblSub.Top + subH + S(16);
        pnlDivider.BackColor = UITheme.Neutral200;
        pnlDivider.SetBounds(padX, y, innerW, 1);
        y += 1 + S(16);

        int labelH = TextRenderer.MeasureText("Ág", UITheme.FontAuthLabel, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;

        // 2. Tiêu đề nội dung * (full-width)
        lblTitle.Location = new Point(padX, y);
        y += labelH + labelGap;
        _titleBox = WrapTextBox(_txtTitle, padX, y, innerW, fieldH, multiline: false);
        _txtTitle.TextChanged += (_, _) =>
        {
            if (!string.IsNullOrEmpty(_lblError.Text)) _lblError.Text = string.Empty;
            _titleBox?.SetError(false);
        };
        y += fieldH + rowGap;

        // 3. Ý tưởng mở đầu (full-width, 76px)
        lblHook.Text = Ui.T("OpeningIdea");
        lblHook.Location = new Point(padX, y);
        y += labelH + labelGap;
        WrapTextBox(_txtHook, padX, y, innerW, hookH, multiline: true);
        y += hookH + rowGap;

        // 4. Nền tảng đăng bài (pill toggle chips gắn 1-1 với CheckBox gốc Visible = false)
        lblPlatforms.Location = new Point(padX, y);
        y += labelH + labelGap;

        _pnlPlatforms.Visible = false; // Giữ nguyên CheckBox trong _pnlPlatforms cho CollectPlatforms()
        var checkboxes = _pnlPlatforms.Controls.OfType<CheckBox>().ToList();
        if (checkboxes.Count > 0)
        {
            _pillFlow = new FlowLayoutPanel
            {
                Location = new Point(padX, y),
                Width = innerW,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MaximumSize = new Size(innerW, 0),
                BackColor = UITheme.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                WrapContents = true,
                TabIndex = _pnlPlatforms.TabIndex,
            };
            foreach (CheckBox chk in checkboxes)
            {
                _pillFlow.Controls.Add(new PlatformPillToggle(chk, S));
            }
            Controls.Add(_pillFlow);
            _pillFlow.PerformLayout();
            y += Math.Max(S(34), _pillFlow.Height) + rowGap;
        }
        else
        {
            _pnlPlatforms.Visible = true;
            _pnlPlatforms.SetBounds(padX, y, innerW, S(28));
            y += S(28) + rowGap;
        }

        int rightX = padX + colW + colGap;

        // 5. Hàng 1: Mức ưu tiên | Sprint
        lblPriority.Location = new Point(padX, y);
        lblSprint.Location = new Point(rightX, y);
        y += labelH + labelGap;
        WrapComboBox(_cboPriority, padX, y, colW, fieldH);
        WrapComboBox(_cboSprint, rightX, y, colW, fieldH);
        y += fieldH + rowGap;

        // 6. Hàng 2: Người phụ trách | Thời lượng dự kiến
        lblAssignee.Location = new Point(padX, y);
        lblDuration.Location = new Point(rightX, y);
        y += labelH + labelGap;
        WrapComboBox(_cboAssignee, padX, y, colW, fieldH);
        WrapTextBox(_txtDuration, rightX, y, colW, fieldH, multiline: false);
        y += fieldH + rowGap;

        // 7. Hàng 3: Hạn hoàn thành | Ngày dự kiến đăng
        lblDeadline.Location = new Point(padX, y);
        lblPlannedPublish.Location = new Point(rightX, y);
        y += labelH + labelGap;
        WrapDatePicker(_dtpDeadline, padX, y, colW, fieldH);
        WrapDatePicker(_dtpPlannedPublish, rightX, y, colW, fieldH);
        y += fieldH + rowGap;

        // 8. Hàng 4: Loại nội dung * (full-width)
        lblContentType.Location = new Point(padX, y);
        y += labelH + labelGap;
        WrapComboBox(_cboContentType, padX, y, innerW, fieldH);
        y += fieldH + S(12);

        // 9. Vùng lỗi cố định (cao 18px để dialog không nhảy chiều cao)
        _lblError.Font = UITheme.FontAuthError;
        _lblError.ForeColor = UITheme.Danger;
        _lblError.UseMnemonic = false;
        _lblError.AutoSize = false;
        _lblError.SetBounds(padX, y, innerW, S(18));
        y += S(18) + S(12);

        // 10. Footer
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

    private RoundedFieldBox WrapTextBox(TextBox tb, int x, int y, int w, int h, bool multiline)
    {
        var box = new RoundedFieldBox(S)
        {
            Bounds = new Rectangle(x, y, w, h),
            TabIndex = tb.TabIndex,
        };
        Controls.Remove(tb);
        tb.BorderStyle = BorderStyle.None;
        tb.BackColor = UITheme.White;
        tb.ForeColor = UITheme.AuthTextPrimary;
        tb.Font = UITheme.FontAuthBody;

        int px = S(12);
        if (multiline)
        {
            int py = S(10);
            tb.Multiline = true;
            tb.ScrollBars = ScrollBars.Vertical;
            tb.SetBounds(px, py, Math.Max(40, w - px * 2), Math.Max(20, h - py * 2));
        }
        else
        {
            int th = tb.PreferredHeight;
            tb.SetBounds(px, (h - th) / 2, Math.Max(40, w - px * 2), th);
        }

        box.AttachChild(tb);
        Controls.Add(box);
        return box;
    }

    private RoundedFieldBox WrapComboBox(ComboBox cb, int x, int y, int w, int h)
    {
        var box = new RoundedFieldBox(S, drawChevron: true)
        {
            Bounds = new Rectangle(x, y, w, h),
            TabIndex = cb.TabIndex,
        };
        Controls.Remove(cb);
        cb.FlatStyle = FlatStyle.Flat;
        cb.BackColor = UITheme.White;
        cb.ForeColor = UITheme.AuthTextPrimary;
        cb.Font = UITheme.FontAuthBody;
        cb.DrawMode = DrawMode.OwnerDrawFixed;
        cb.ItemHeight = S(26);
        cb.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool isComboEdit = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
            Color bg = (!isComboEdit && isSelected) ? UITheme.Neutral100 : UITheme.White;
            using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, e.Bounds);

            object? rawItem = cb.Items[e.Index];
            string text = rawItem switch
            {
                Priority.High => Ui.T("High"),
                Priority.Medium => Ui.T("Medium"),
                Priority.Low => Ui.T("Low"),
                string type when cb == _cboContentType => Ui.Label(type),
                _ => cb.GetItemText(rawItem) ?? string.Empty
            };
            int padX = isComboEdit ? 2 : S(10);
            var textRect = new Rectangle(e.Bounds.X + padX, e.Bounds.Y, Math.Max(0, e.Bounds.Width - padX - S(6)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text, UITheme.FontAuthBody, textRect,
                cb.Enabled ? UITheme.AuthTextPrimary : UITheme.AuthTextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };

        // Cắt nhẹ mép ngoài để giấu viền vuông + mũi tên gốc của WinForms ComboBox, vẽ mũi tên GDI+ #737373 đè lên
        int padX = S(10);
        int cbH = cb.PreferredHeight;
        var clipHost = new Panel
        {
            BackColor = UITheme.White,
            Bounds = new Rectangle(padX, (h - cbH) / 2, Math.Max(40, w - padX - S(28)), cbH),
        };
        cb.SetBounds(-2, -1, clipHost.Width + S(24), cbH + 2);
        clipHost.Controls.Add(cb);
        box.Controls.Add(clipHost);
        box.WireFocusEvents(cb);
        box.Click += (_, _) => { cb.Focus(); cb.DroppedDown = true; };
        Controls.Add(box);
        return box;
    }

    private RoundedFieldBox WrapDatePicker(DateTimePicker dtp, int x, int y, int w, int h)
    {
        var box = new RoundedFieldBox(S)
        {
            Bounds = new Rectangle(x, y, w, h),
            TabIndex = dtp.TabIndex,
        };
        Controls.Remove(dtp);
        dtp.Font = UITheme.FontAuthBody;
        int padX = S(10);
        int dh = dtp.PreferredHeight;
        dtp.SetBounds(padX, (h - dh) / 2, Math.Max(60, w - padX * 2), dh);
        box.AttachChild(dtp);
        Controls.Add(box);
        return box;
    }

    private void btnSubmit_Click(object? sender, EventArgs e)
    {
        var draft = new ContentDraft
        {
            Title = _txtTitle.Text,
            Description = _txtHook.Text,
            Priority = (Priority)_cboPriority.SelectedItem!,
            Sprint = _cboSprint.SelectedItem as string ?? "",
            Deadline = _dtpDeadline.Value.Date,
            PlannedPublishAt = _dtpPlannedPublish.Checked ? _dtpPlannedPublish.Value.Date : null,
            ContentType = _cboContentType.SelectedItem as string ?? string.Empty,
            EstimatedDuration = _txtDuration.Text,
            AssigneeUserId = (_cboAssignee.SelectedItem as ProjectMemberInfo)?.UserId,
            Platforms = CollectPlatforms(),
        };

        // Dùng cùng bộ quy tắc với ContentService để báo lỗi ngay trong dialog (không đóng dialog, không mất dữ liệu đã nhập).
        ContentService.Normalize(draft);
        string? error = ContentService.GetValidationError(draft);
        if (error != null)
        {
            _lblError.Text = error;
            bool titleErr = draft.Title.Length == 0 || draft.Title.Length > ContentService.MaxTitleLength;
            _titleBox?.SetError(titleErr);
            if (titleErr) _txtTitle.Focus();
            return;
        }

        _lblError.Text = string.Empty;
        _titleBox?.SetError(false);

        Draft = draft;
        DialogResult = DialogResult.OK;
        Close();
    }

    private List<string> CollectPlatforms()
    {
        return _pnlPlatforms.Controls.OfType<CheckBox>()
            .Where(c => c.Checked)
            .Select(c => c.Text)
            .ToList();
    }

    /// <summary>Khung bo 8px tự vẽ GDI+ bọc TextBox/ComboBox/DateTimePicker, đổi viền focus #171717 / lỗi #DC2626.</summary>
    private sealed class RoundedFieldBox : Panel
    {
        private readonly Func<int, int> _s;
        private readonly bool _drawChevron;
        private Control? _child;
        private bool _focused;
        private bool _hovered;
        private bool _hasError;

        public RoundedFieldBox(Func<int, int> scale, bool drawChevron = false)
        {
            _s = scale;
            _drawChevron = drawChevron;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            Cursor = drawChevron ? Cursors.Hand : Cursors.IBeam;
        }

        public void AttachChild(Control child)
        {
            _child = child;
            Controls.Add(child);
            WireFocusEvents(child);
        }

        public void WireFocusEvents(Control child)
        {
            _child = child;
            child.GotFocus += (_, _) => { _focused = true; Invalidate(); };
            child.LostFocus += (_, _) => { _focused = false; Invalidate(); };
            child.MouseEnter += (_, _) => { _hovered = true; Invalidate(); };
            child.MouseLeave += (_, _) => { _hovered = false; Invalidate(); };
        }

        public void SetError(bool hasError)
        {
            if (_hasError == hasError) return;
            _hasError = hasError;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); _child?.Focus(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UITheme.White);

            Color fill = Enabled ? UITheme.White : UITheme.Neutral100;
            Color border = _hasError
                ? UITheme.Danger
                : (_focused ? UITheme.Neutral900 : (_hovered ? UITheme.Neutral400 : UITheme.Neutral300));
            float bw = _focused && !_hasError ? 1.5f : 1f;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = UITheme.CreateRoundedRectanglePath(rect, _s(8));
            using (var bg = new SolidBrush(fill)) g.FillPath(bg, path);
            using (var pen = new Pen(border, bw)) g.DrawPath(pen, path);

            if (_drawChevron)
            {
                int sz = _s(16);
                UIIcons.Chevron(g, new Rectangle(Width - _s(10) - sz, (Height - sz) / 2, sz, sz), ChevronDir.Down, UITheme.AuthTextSecondary, 1.6f);
            }
        }
    }

    /// <summary>Pill toggle chip bo 8px gắn 1-1 với CheckBox gốc của nền tảng (hỗ trợ chuột + Tab + Space/Enter).</summary>
    private sealed class PlatformPillToggle : Control
    {
        private readonly CheckBox _source;
        private readonly Func<int, int> _s;
        private bool _hovered;

        public PlatformPillToggle(CheckBox source, Func<int, int> scale)
        {
            _source = source;
            _s = scale;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            DoubleBuffered = true;
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleName = source.Text;
            Margin = new Padding(0, 0, _s(8), _s(8));

            Size textSz = TextRenderer.MeasureText(source.Text, UITheme.FontAuthBodySemibold, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            Size = new Size(textSz.Width + _s(28), _s(34));

            source.CheckedChanged += (_, _) => Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); _source.Checked = !_source.Checked; }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                _source.Checked = !_source.Checked;
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UITheme.White);

            bool active = _source.Checked;
            Color bg = active ? UITheme.Black : (_hovered ? UITheme.Neutral100 : UITheme.White);
            Color fg = active ? UITheme.White : (_hovered ? UITheme.AuthTextPrimary : UITheme.Neutral600);
            Color border = active ? UITheme.Black : (_hovered ? UITheme.Neutral900 : UITheme.Neutral300);

            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UITheme.CreateRoundedRectanglePath(r, _s(8)))
            using (var fill = new SolidBrush(bg))
            using (var pen = new Pen(border, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            if (Focused && ShowFocusCues)
            {
                using var fp = UITheme.CreateRoundedRectanglePath(new Rectangle(2, 2, Width - 5, Height - 5), _s(6));
                using var fpen = new Pen(active ? UITheme.White : UITheme.Neutral900, 2f);
                g.DrawPath(fpen, fp);
            }

            TextRenderer.DrawText(g, _source.Text, active ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody,
                new Rectangle(0, 0, Width, Height), fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }
}
