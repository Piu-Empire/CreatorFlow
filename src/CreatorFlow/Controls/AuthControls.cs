using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Helpers;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Nút chính cụm Auth kế thừa Button (hỗ trợ AcceptButton & Enter).
/// Chuyển màu 120ms ease-out, trạng thái loading giữ nền #262626 + spinner GDI+ 14px trắng,
/// và phản hồi Pressed 80ms khi kích hoạt bằng phím Enter.
/// </summary>
public sealed class AuthPrimaryButton : Button
{
    private bool _hovered;
    private bool _pressed;
    private bool _loading;
    private bool _focusedByMouse;
    private string _normalText = string.Empty;
    private Color _currentBackColor = UITheme.Black;
    private float _spinnerAngle;
    private readonly System.Windows.Forms.Timer _spinnerTimer;
    private bool _suppressEnterFlash;

    public AuthPrimaryButton()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Font = UITheme.FontAuthBodySemibold;
        ForeColor = UITheme.White;
        BackColor = UITheme.Black;
        Cursor = Cursors.Hand;
        Height = 44;

        _spinnerTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _spinnerTimer.Tick += (_, _) =>
        {
            _spinnerAngle = (_spinnerAngle + 10f) % 360f;
            Invalidate();
        };
    }

    public bool IsLoading => _loading;

    public void SetLoading(bool loading, string? loadingText = null)
    {
        if (_loading == loading)
        {
            if (loading && !string.IsNullOrEmpty(loadingText))
            {
                base.Text = loadingText;
                Invalidate();
            }
            return;
        }

        _loading = loading;
        if (loading)
        {
            _normalText = base.Text;
            if (!string.IsNullOrEmpty(loadingText)) base.Text = loadingText;
            Cursor = Cursors.Default;
            TransitionTo(UITheme.Neutral800); // Giữ #262626 khi loading, không chuyển xám
            _spinnerTimer.Start();
        }
        else
        {
            _spinnerTimer.Stop();
            if (!string.IsNullOrEmpty(_normalText)) base.Text = _normalText;
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            TransitionTo(ResolveTargetBackColor());
        }
        Invalidate();
    }

    public new void PerformClick()
    {
        if (!Enabled || _loading) return;
        if (_suppressEnterFlash || !SystemInformation.UIEffectsEnabled)
        {
            base.PerformClick();
            return;
        }

        // Phản hồi Pressed 80ms khi nhấn Enter (AcceptButton)
        _pressed = true;
        _currentBackColor = UITheme.Neutral700;
        Invalidate();
        var flashTimer = new System.Windows.Forms.Timer { Interval = 80 };
        flashTimer.Tick += (_, _) =>
        {
            flashTimer.Stop();
            flashTimer.Dispose();
            if (IsDisposed) return;
            _pressed = false;
            TransitionTo(ResolveTargetBackColor());
            _suppressEnterFlash = true;
            try { base.PerformClick(); }
            finally { _suppressEnterFlash = false; }
        };
        flashTimer.Start();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = (Enabled && !_loading) ? Cursors.Hand : Cursors.Default;
        TransitionTo(ResolveTargetBackColor());
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        if (!_loading && Enabled) TransitionTo(ResolveTargetBackColor());
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        _pressed = false;
        if (!_loading && Enabled) TransitionTo(ResolveTargetBackColor());
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        _focusedByMouse = true;
        base.OnMouseDown(mevent);
        if (_loading || !Enabled) return;
        _pressed = true;
        TransitionTo(ResolveTargetBackColor());
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        if (_loading || !Enabled) return;
        _pressed = false;
        TransitionTo(ResolveTargetBackColor());
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        _focusedByMouse = false;
        Invalidate();
    }

    protected override void OnClick(EventArgs e)
    {
        if (_loading) return;
        base.OnClick(e);
    }

    private Color ResolveTargetBackColor()
    {
        if (_loading) return UITheme.Neutral800; // #262626
        if (!Enabled) return UITheme.Neutral400; // #A3A3A3
        if (_pressed) return UITheme.Neutral700; // #404040
        if (_hovered) return UITheme.Neutral800; // #262626
        return UITheme.Black;                    // #000000
    }

    private void TransitionTo(Color target)
    {
        UiTheme.AnimateColor(this, _currentBackColor, target, c =>
        {
            _currentBackColor = c;
            Invalidate();
        });
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        Graphics g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        Color parentBg = Parent?.BackColor ?? UITheme.White;
        g.Clear(parentBg);

        float scale = DeviceDpi / 96f;
        int radius = (int)Math.Round(8 * scale);
        int focusInset = (Focused && ShowFocusCues && !_focusedByMouse) ? (int)Math.Round(3 * scale) : 0;

        var btnRect = new Rectangle(focusInset, focusInset, Width - 1 - focusInset * 2, Height - 1 - focusInset * 2);
        using (GraphicsPath path = UITheme.CreateRoundedRectanglePath(btnRect, radius))
        using (var brush = new SolidBrush(_currentBackColor))
        {
            g.FillPath(brush, path);
        }

        if (focusInset > 0)
        {
            var focusRect = new Rectangle(1, 1, Width - 3, Height - 3);
            using GraphicsPath focusPath = UITheme.CreateRoundedRectanglePath(focusRect, radius + 1);
            using var focusPen = new Pen(UITheme.Neutral900, 2f);
            g.DrawPath(focusPen, focusPath);
        }

        TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        Size textSize = TextRenderer.MeasureText(g, Text, Font, btnRect.Size, flags);

        if (_loading)
        {
            int spinnerSize = (int)Math.Round(14 * scale);
            int gap = (int)Math.Round(8 * scale);
            int totalW = spinnerSize + gap + textSize.Width;
            int startX = btnRect.Left + (btnRect.Width - totalW) / 2;
            int spinnerY = btnRect.Top + (btnRect.Height - spinnerSize) / 2;

            using var trackPen = new Pen(Color.FromArgb(64, 255, 255, 255), 2f);
            g.DrawEllipse(trackPen, startX, spinnerY, spinnerSize, spinnerSize);

            using var arcPen = new Pen(UITheme.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(arcPen, startX, spinnerY, spinnerSize, spinnerSize, _spinnerAngle, 100f);

            var textRect = new Rectangle(startX + spinnerSize + gap, btnRect.Top, textSize.Width + 4, btnRect.Height);
            TextRenderer.DrawText(g, Text, Font, textRect, UITheme.White, flags);
        }
        else
        {
            TextRenderer.DrawText(g, Text, Font, btnRect, UITheme.White, flags | TextFormatFlags.HorizontalCenter);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _spinnerTimer.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>
/// Icon con mắt vẽ thuần GDI+ đặt ở mép phải bên trong Panel ô mật khẩu.
/// TabStop = false, giữ focus và vị trí con trỏ trong TextBox khi bấm.
/// </summary>
public sealed class AuthEyeToggleButton : Control
{
    private readonly TextBox _target;
    private readonly TextBox? _pairedTarget;
    private readonly ToolTip _toolTip;
    private bool _pressed;
    private bool _revealed;
    private Color _iconColor = UITheme.AuthTextSecondary;

    public AuthEyeToggleButton(TextBox target, TextBox? pairedTarget = null)
    {
        _target = target;
        _pairedTarget = pairedTarget;
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.Selectable,
            false);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        TabStop = false;
        Cursor = Cursors.Hand;
        Size = new Size(32, 32);
        BackColor = UITheme.White;
        AccessibleName = Ui.T("ShowPassword");

        _toolTip = new ToolTip();
        Ui.Observe(this, () =>
        {
            AccessibleName = Ui.T(_revealed ? "HidePassword" : "ShowPassword");
            _toolTip.SetToolTip(this, AccessibleName);
        });
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        UiTheme.AnimateColor(this, _iconColor, UITheme.Neutral900, c => { _iconColor = c; Invalidate(); });
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _pressed = false;
        UiTheme.AnimateColor(this, _iconColor, UITheme.AuthTextSecondary, c => { _iconColor = c; Invalidate(); });
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!Enabled || e.Button != MouseButtons.Left) return;
        _pressed = true;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_pressed) return;
        _pressed = false;
        Invalidate();

        if (!Enabled || !ClientRectangle.Contains(e.Location)) return;
        TogglePasswordVisibility();
    }

    private void TogglePasswordVisibility()
    {
        int selStart = _target.SelectionStart;
        int selLength = _target.SelectionLength;

        _revealed = !_revealed;
        _target.UseSystemPasswordChar = !_revealed;
        if (_pairedTarget is not null) _pairedTarget.UseSystemPasswordChar = !_revealed;

        string tip = _revealed ? Ui.T("HidePassword") : Ui.T("ShowPassword");
        AccessibleName = tip;
        _toolTip.SetToolTip(this, tip);

        // Giữ nguyên focus và vị trí con trỏ trong ô mật khẩu
        if (!_target.Focused && _target.CanFocus) _target.Focus();
        _target.SelectionStart = Math.Min(selStart, _target.TextLength);
        _target.SelectionLength = Math.Min(selLength, _target.TextLength - _target.SelectionStart);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? UITheme.White);

        float scale = DeviceDpi / 96f;
        int cx = Width / 2;
        int cy = Height / 2;

        if (_pressed)
        {
            int d = (int)Math.Round(28 * scale);
            using var bgBrush = new SolidBrush(UITheme.Neutral100);
            g.FillEllipse(bgBrush, cx - d / 2, cy - d / 2, d, d);
        }

        Color stroke = Enabled ? _iconColor : UITheme.Neutral400;
        using var pen = new Pen(stroke, 1.6f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };

        float rx = 8.5f * scale;
        float ry = 5.2f * scale;
        // Vẽ 2 cung hình con mắt
        using (var eyePath = new GraphicsPath())
        {
            eyePath.AddBezier(
                cx - rx, cy,
                cx - rx * 0.45f, cy - ry * 1.35f,
                cx + rx * 0.45f, cy - ry * 1.35f,
                cx + rx, cy);
            eyePath.AddBezier(
                cx + rx, cy,
                cx + rx * 0.45f, cy + ry * 1.35f,
                cx - rx * 0.45f, cy + ry * 1.35f,
                cx - rx, cy);
            g.DrawPath(pen, eyePath);
        }

        // Con ngươi ở giữa
        float pr = 2.4f * scale;
        g.DrawEllipse(pen, cx - pr, cy - pr, pr * 2, pr * 2);

        // Nếu đang hiện mật khẩu → vẽ nét gạch chéo (mắt gạch = bấm để ẩn)
        if (_revealed)
        {
            float sx = 7.5f * scale;
            float sy = 6.5f * scale;
            g.DrawLine(pen, cx - sx, cy - sy, cx + sx, cy + sy);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _toolTip.Dispose();
        base.Dispose(disposing);
    }
}
