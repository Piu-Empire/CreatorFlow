using System.Drawing.Drawing2D;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Helpers;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>Dialog admin xử lý báo cáo: chọn trạng thái + ghi chú (Monochrome Editorial).</summary>
public sealed class HandleReportDialog : Form
{
    private readonly ComboBox _cboStatus = new();
    private readonly TextBox _txtNote = new();
    private RoundedFieldBox? _noteBox;

    private sealed record StatusOption(string Code, string Caption)
    {
        public override string ToString() => Caption;
    }

    public string SelectedStatus => (_cboStatus.SelectedItem as StatusOption)?.Code ?? "IN_REVIEW";

    public string? Note => string.IsNullOrWhiteSpace(_txtNote.Text) ? null : _txtNote.Text.Trim();

    public HandleReportDialog(string reportedEmail)
    {
        SuspendLayout();
        DoubleBuffered = true;
        Text = "CreatorFlow - " + Ui.T("HandleReport");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;
        BackColor = UITheme.White;
        Font = UITheme.FontAuthBody;

        int padX = S(28);
        int padTop = S(24);
        int innerW = S(464);
        int rowGap = S(16);
        int labelGap = S(6);
        int fieldH = S(40);
        int y = padTop;

        // 1. Header: tiêu đề + dòng phụ + đường kẻ phân cách
        var lblHeader = new Label
        {
            Text = Ui.T("HandleReport"),
            Font = UITheme.FontAuthTitle,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            AutoSize = false,
        };
        int hdrH = TextRenderer.MeasureText(lblHeader.Text, lblHeader.Font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height + S(4);
        lblHeader.SetBounds(padX - S(2), y, innerW + S(2), hdrH);
        Controls.Add(lblHeader);
        y += hdrH;

        var lblSub = new Label
        {
            Text = string.Format(Ui.T("HandleReportDialog_ReportAbout"), reportedEmail),
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            AutoSize = false,
        };
        int subH = TextRenderer.MeasureText(lblSub.Text, lblSub.Font, new Size(innerW, 0),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + S(2);
        lblSub.SetBounds(padX, lblHeader.Bottom + S(4), innerW, subH);
        Controls.Add(lblSub);
        y = lblSub.Bottom + rowGap;

        var topDivider = new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(padX, y, innerW, 1),
        };
        Controls.Add(topDivider);
        y += 1 + rowGap;

        int labelH = TextRenderer.MeasureText("Ág", UITheme.FontAuthLabel, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;

        // 2. Trạng thái xử lý (dropdown bo góc kiểu Sprint)
        var lblStatus = new Label
        {
            Text = Ui.T("ResolutionStatus"),
            Font = UITheme.FontAuthLabel,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            UseMnemonic = false,
            AutoSize = true,
            Location = new Point(padX, y),
        };
        Controls.Add(lblStatus);
        y += labelH + labelGap;

        _cboStatus.DropDownStyle = ComboBoxStyle.DropDownList;
        _cboStatus.Font = UITheme.FontAuthBody;
        _cboStatus.Items.AddRange([
            new StatusOption("IN_REVIEW", Ui.T("InReview")),
            new StatusOption("RESOLVED", Ui.T("Resolved")),
            new StatusOption("REJECTED", Ui.T("ReportRejectedLabel")),
        ]);
        _cboStatus.SelectedIndex = 0;
        RoundedSurfacePanel statusSurface = WrapStatusCombo(padX, y, innerW, fieldH);
        statusSurface.TabIndex = 0;
        y += fieldH + rowGap;

        // 3. Ghi chú xử lý (ô nhiều dòng bo góc, tự hiện thanh cuộn khi tràn)
        var lblNote = new Label
        {
            Text = Ui.T("NotesUpTo1000Characters"),
            Font = UITheme.FontAuthLabel,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            UseMnemonic = false,
            AutoSize = true,
            Location = new Point(padX, y),
        };
        Controls.Add(lblNote);
        y += labelH + labelGap;

        int noteH = S(112);
        _noteBox = new RoundedFieldBox(S)
        {
            Bounds = new Rectangle(padX, y, innerW, noteH),
            TabIndex = 1,
        };
        int fx = S(12);
        int fy = S(10);
        _txtNote.BorderStyle = BorderStyle.None;
        _txtNote.BackColor = UITheme.White;
        _txtNote.ForeColor = UITheme.AuthTextPrimary;
        _txtNote.Font = UITheme.FontAuthBody;
        _txtNote.Multiline = true;
        _txtNote.WordWrap = true;
        _txtNote.AcceptsReturn = true;
        _txtNote.ScrollBars = ScrollBars.None;
        _txtNote.MaxLength = 1000;
        _txtNote.TabIndex = 0;
        _txtNote.SetBounds(fx, fy, Math.Max(S(40), innerW - fx * 2), Math.Max(S(24), noteH - fy * 2));
        _txtNote.TextChanged += (_, _) => SyncNoteScrollbar();
        _noteBox.AttachChild(_txtNote);
        Controls.Add(_noteBox);
        y += noteH + rowGap;

        // 4. Đường kẻ + footer: Hủy bên trái, Xác nhận (nút đen duy nhất) bên phải
        var bottomDivider = new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(padX, y, innerW, 1),
        };
        Controls.Add(bottomDivider);
        y += 1 + rowGap;

        int btnH = S(40);
        int btnGap = S(12);
        int cancelW = S(96);
        int okW = S(124);
        var btnOk = new ProjectActionButton
        {
            Text = Ui.T("Confirm"),
            Style = RoundButtonStyle.Primary,
            Font = UITheme.FontAuthBodySemibold,
            TabIndex = 3,
            DialogResult = DialogResult.OK,
        };
        btnOk.SetBounds(padX + innerW - okW, y, okW, btnH);
        var btnCancel = new ProjectActionButton
        {
            Text = Ui.T("Cancel2"),
            Style = RoundButtonStyle.Secondary,
            Font = UITheme.FontAuthBodySemibold,
            TabIndex = 2,
            DialogResult = DialogResult.Cancel,
        };
        btnCancel.SetBounds(btnOk.Left - btnGap - cancelW, y, cancelW, btnH);
        Controls.Add(btnOk);
        Controls.Add(btnCancel);
        AcceptButton = btnOk;
        CancelButton = btnCancel;

        int totalH = y + btnH + padTop;
        ClientSize = new Size(padX * 2 + innerW, totalH);
        ResumeLayout(true);
        Shown += (_, _) => _cboStatus.Focus();
    }

    private int S(int px) => (int)Math.Round(px * DeviceDpi / 96f);

    private void SyncNoteScrollbar()
    {
        if (_txtNote.IsDisposed || _txtNote.Height <= 0) return;
        int lineH = Math.Max(1, _txtNote.Font.Height);
        int visibleLines = Math.Max(1, _txtNote.ClientSize.Height / lineH);
        int actualLines = _txtNote.GetLineFromCharIndex(Math.Max(0, _txtNote.TextLength)) + 1;
        ScrollBars desired = actualLines > visibleLines ? ScrollBars.Vertical : ScrollBars.None;
        if (_txtNote.ScrollBars != desired) _txtNote.ScrollBars = desired;
    }

    private RoundedSurfacePanel WrapStatusCombo(int x, int y, int w, int h)
    {
        var clipHost = new Panel { BackColor = UITheme.White };
        var surface = new RoundedSurfacePanel
        {
            Bounds = new Rectangle(x, y, w, h),
        };
        surface.AttachSprintStyleCombo(clipHost, _cboStatus);
        surface.FillColor = UITheme.White;
        surface.BackColor = UITheme.White;
        surface.Radius = S(8);

        bool focused = false;
        bool hovered = false;
        Color currentBorder = UITheme.Neutral300;
        Color targetBorder = UITheme.Neutral300;

        Color ResolveBorderColor()
        {
            if (!_cboStatus.Enabled) return UITheme.Neutral200;
            if (focused && ShowFocusCues) return UITheme.Neutral900;
            if (hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        void UpdateVisual(bool animate)
        {
            Color fill = _cboStatus.Enabled ? UITheme.White : UITheme.Neutral100;
            if (surface.FillColor != fill) surface.FillColor = fill;

            Color next = ResolveBorderColor();
            surface.BorderWidth = _cboStatus.Enabled && focused && ShowFocusCues ? 1.5f : 1f;
            if (!animate || !surface.IsHandleCreated)
            {
                targetBorder = next;
                currentBorder = next;
                surface.BorderColor = next;
                surface.Invalidate();
                return;
            }

            if (next.ToArgb() != targetBorder.ToArgb())
            {
                targetBorder = next;
                UiTheme.AnimateColor(surface, currentBorder, next, c =>
                {
                    currentBorder = c;
                    surface.BorderColor = c;
                }, 120);
            }
            else
            {
                surface.Invalidate();
            }
        }

        void CheckHoverLeave()
        {
            if (surface.IsDisposed) return;
            bool inside = surface.IsHandleCreated && surface.ClientRectangle.Contains(surface.PointToClient(Cursor.Position));
            if (!inside && hovered)
            {
                hovered = false;
                UpdateVisual(animate: true);
            }
        }

        surface.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateVisual(animate: true); } };
        surface.MouseLeave += (_, _) => CheckHoverLeave();
        _cboStatus.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateVisual(animate: true); } };
        _cboStatus.MouseLeave += (_, _) => CheckHoverLeave();
        _cboStatus.GotFocus += (_, _) => { focused = true; UpdateVisual(animate: true); };
        _cboStatus.LostFocus += (_, _) => { focused = false; UpdateVisual(animate: true); };
        _cboStatus.EnabledChanged += (_, _) =>
        {
            surface.Cursor = _cboStatus.Enabled ? Cursors.Hand : Cursors.Default;
            UpdateVisual(animate: false);
        };

        surface.Cursor = _cboStatus.Enabled ? Cursors.Hand : Cursors.Default;
        UpdateVisual(animate: false);
        Controls.Add(surface);
        return surface;
    }

    /// <summary>Khung bo 8px bọc TextBox: viền Neutral300 → hover Neutral400 → focus 1.5px Neutral900 (120ms).</summary>
    private sealed class RoundedFieldBox : Panel
    {
        private readonly Func<int, int> _s;
        private Control? _child;
        private bool _focused;
        private bool _hovered;
        private Color _borderColor = UITheme.Neutral300;
        private Color _targetBorder = UITheme.Neutral300;

        public RoundedFieldBox(Func<int, int> scale)
        {
            _s = scale;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            Cursor = Cursors.IBeam;
        }

        public void AttachChild(Control child)
        {
            _child = child;
            Controls.Add(child);
            child.GotFocus += (_, _) => { _focused = true; UpdateBorder(animate: true); };
            child.LostFocus += (_, _) => { _focused = false; UpdateBorder(animate: true); };
            child.MouseEnter += (_, _) => { _hovered = true; UpdateBorder(animate: true); };
            child.MouseLeave += (_, _) => { _hovered = false; UpdateBorder(animate: true); };
        }

        private Color ResolveBorderColor()
        {
            if (_focused) return UITheme.Neutral900;
            if (_hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        private void UpdateBorder(bool animate)
        {
            Color next = ResolveBorderColor();
            if (!animate || !IsHandleCreated)
            {
                _targetBorder = next;
                _borderColor = next;
                Invalidate();
                return;
            }
            if (next.ToArgb() != _targetBorder.ToArgb())
            {
                _targetBorder = next;
                UiTheme.AnimateColor(this, _borderColor, next, c =>
                {
                    _borderColor = c;
                    Invalidate();
                }, 120);
            }
            else
            {
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            UpdateBorder(animate: true);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            UpdateBorder(animate: true);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            _child?.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UITheme.White);

            Color fill = Enabled ? UITheme.White : UITheme.Neutral100;
            float bw = _focused ? 1.5f : 1f;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = UITheme.CreateRoundedRectanglePath(rect, _s(8));
            using (var bg = new SolidBrush(fill)) g.FillPath(bg, path);
            using (var pen = new Pen(_borderColor, bw)) g.DrawPath(pen, path);
        }
    }
}
