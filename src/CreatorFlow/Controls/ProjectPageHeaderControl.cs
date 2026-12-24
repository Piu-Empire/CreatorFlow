using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Helpers;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

// Header trần trên nền #FAFAFA, đồng bộ với các trang module (Kho nội dung, Bảng sản xuất, Ngân hàng ý tưởng).
public sealed class ProjectPageHeaderControl : Panel
{
    public event EventHandler? CreateRequested;
    public event EventHandler? ReloadRequested;
    private readonly Label title;
    private readonly Label description;
    private readonly SettingsActionButton retry;
    private readonly SettingsActionButton create;

    public ProjectPageHeaderControl(string caption, string explanation)
    {
        BackColor = UITheme.Neutral50;
        DoubleBuffered = true;
        title = new Label
        {
            Text = caption,
            Font = UITheme.FontAuthTitle,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.Neutral50,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false
        };
        description = new Label
        {
            Text = explanation,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.Neutral50,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false
        };
        retry = new SettingsActionButton { Text = Ui.T("Refresh"), Kind = SettingsButtonKind.Secondary, Height = 40, TabIndex = 0 };
        create = new SettingsActionButton { Text = Ui.T("AddProject"), Kind = SettingsButtonKind.Primary, ShowPlusIcon = true, Height = 40, TabIndex = 1 };
        Controls.AddRange([title, description, retry, create]);
        retry.Click += (_, _) => ReloadRequested?.Invoke(this, EventArgs.Empty);
        create.Click += (_, _) => CreateRequested?.Invoke(this, EventArgs.Empty);
        SizeChanged += (_, _) => Arrange();
        Arrange();
    }

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Arrange();
    }

    private void Arrange()
    {
        if (ClientSize.Width <= 2) return;
        int width = ClientSize.Width;
        int gap = S(8);
        int buttonH = S(40);
        retry.Height = create.Height = buttonH;
        int retryW = retry.PreferredWidth;
        int createW = create.PreferredWidth;
        int actionsW = retryW + gap + createW;

        int titleH = TextRenderer.MeasureText(title.Text, title.Font, Size.Empty,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Height + S(4);
        int descH = TextRenderer.MeasureText("Ag", description.Font, Size.Empty,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Height + S(4);
        int titleBlockH = titleH + S(8) + descH;
        bool narrow = width < S(820) || width - actionsW - S(24) < S(280);
        int textW = Math.Max(S(120), narrow ? width : width - actionsW - S(24));

        title.SetBounds(0, 0, textW, titleH);
        description.SetBounds(0, titleH + S(8), textW, descH);

        retry.Size = new Size(retryW, buttonH);
        create.Size = new Size(createW, buttonH);
        if (narrow)
        {
            int top = titleBlockH + S(16);
            retry.Location = new Point(0, top);
            create.Location = new Point(retryW + gap, top);
            Height = top + buttonH;
        }
        else
        {
            int buttonY = Math.Max(0, (titleH - buttonH) / 2);
            create.Location = new Point(width - createW, buttonY);
            retry.Location = new Point(create.Left - gap - retryW, buttonY);
            Height = Math.Max(titleBlockH, buttonH);
        }
    }
}

internal enum SettingsButtonKind
{
    Primary,
    Secondary,
    Danger
}

/// <summary>
/// Nút bấm đồng bộ phong cách SecondaryActionButton/Primary của Kho nội dung và Ngân hàng ý tưởng:
/// nội suy màu nền + viền 120ms ease-out, focus ring 2px bên trong, hỗ trợ icon dấu cộng.
/// </summary>
internal sealed class SettingsActionButton : Button
{
    private SettingsButtonKind kind = SettingsButtonKind.Secondary;
    private bool hover;
    private bool pressed;
    private bool keyboardFocused;
    private Color currentFill;
    private Color currentBorder;
    private Color targetFill;
    private Color targetBorder;
    private bool showPlusIcon;

    public SettingsActionButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Font = UITheme.FontAuthBodySemibold;
        Height = 40;
        Cursor = Cursors.Hand;
        UseMnemonic = false;
        currentFill = targetFill = ResolveFill();
        currentBorder = targetBorder = ResolveBorder();
    }

    public SettingsButtonKind Kind
    {
        get => kind;
        set
        {
            kind = value;
            currentFill = targetFill = ResolveFill();
            currentBorder = targetBorder = ResolveBorder();
            Invalidate();
        }
    }

    public bool ShowPlusIcon
    {
        get => showPlusIcon;
        set { showPlusIcon = value; Invalidate(); }
    }

    public int PreferredWidth
    {
        get
        {
            float scale = DeviceDpi / 96f;
            int textW = TextRenderer.MeasureText(Text, Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            return textW + (int)Math.Round((showPlusIcon ? 56 : 36) * scale);
        }
    }

    private bool IsPrimary => kind == SettingsButtonKind.Primary;
    private bool IsDanger => kind == SettingsButtonKind.Danger;

    private Color ResolveFill()
    {
        if (!Enabled) return IsPrimary || IsDanger ? UITheme.Neutral100 : UITheme.Neutral100;
        if (pressed)
            return IsPrimary ? UITheme.Neutral700
                : IsDanger ? ColorTranslator.FromHtml("#B91C1C")
                : UITheme.Neutral200;
        if (hover)
            return IsPrimary ? UITheme.Neutral800
                : IsDanger ? ColorTranslator.FromHtml("#EF4444")
                : UITheme.Neutral100;
        if (keyboardFocused && !IsPrimary && !IsDanger) return UITheme.Neutral50;
        return IsPrimary ? UITheme.Black : IsDanger ? UITheme.Danger : UITheme.White;
    }

    private Color ResolveBorder()
    {
        if (IsPrimary || IsDanger) return Color.Transparent;
        if (!Enabled) return UITheme.Neutral200;
        if (hover || pressed || keyboardFocused) return UITheme.Neutral900;
        return UITheme.Neutral300;
    }

    private Color ResolveFore()
    {
        if (IsPrimary || IsDanger) return Enabled ? UITheme.White : UITheme.Neutral400;
        if (!Enabled) return UITheme.Neutral400;
        return UITheme.AuthTextPrimary;
    }

    private void TransitionVisual(bool animate)
    {
        Color nextFill = ResolveFill();
        Color nextBorder = ResolveBorder();
        if (!animate || !IsHandleCreated)
        {
            currentFill = targetFill = nextFill;
            currentBorder = targetBorder = nextBorder;
            Invalidate();
            return;
        }
        if (nextFill.ToArgb() == targetFill.ToArgb() && nextBorder.ToArgb() == targetBorder.ToArgb()) return;
        Color fromFill = currentFill;
        Color fromBorder = currentBorder;
        targetFill = nextFill;
        targetBorder = nextBorder;
        UiTheme.AnimateColor(this, fromFill, nextFill, c =>
        {
            currentFill = c;
            double ratio = ComputeProgress(fromFill, nextFill, c);
            currentBorder = LerpColor(fromBorder, nextBorder, ratio);
            Invalidate();
        }, 120);
    }

    private static double ComputeProgress(Color a, Color b, Color cur)
    {
        int dr = Math.Abs(b.R - a.R), dg = Math.Abs(b.G - a.G), db = Math.Abs(b.B - a.B);
        if (dr >= dg && dr >= db && dr > 0) return Math.Clamp(Math.Abs(cur.R - a.R) / (double)dr, 0.0, 1.0);
        if (dg >= db && dg > 0) return Math.Clamp(Math.Abs(cur.G - a.G) / (double)dg, 0.0, 1.0);
        if (db > 0) return Math.Clamp(Math.Abs(cur.B - a.B) / (double)db, 0.0, 1.0);
        return 1.0;
    }

    private static Color LerpColor(Color a, Color b, double t) => Color.FromArgb(
        (int)Math.Round(a.A + (b.A - a.A) * t),
        (int)Math.Round(a.R + (b.R - a.R) * t),
        (int)Math.Round(a.G + (b.G - a.G) * t),
        (int)Math.Round(a.B + (b.B - a.B) * t));

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; TransitionVisual(true); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; pressed = false; TransitionVisual(true); }
    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        if (mevent.Button == MouseButtons.Left) { pressed = true; TransitionVisual(false); }
    }
    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        if (pressed) { pressed = false; TransitionVisual(true); }
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); keyboardFocused = ShowFocusCues || !hover; TransitionVisual(true); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); keyboardFocused = false; TransitionVisual(true); }
    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        hover = pressed = false;
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        TransitionVisual(false);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 2 || Height <= 2) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Parent?.BackColor ?? UITheme.White);

        float scale = DeviceDpi / 96f;
        int radius = (int)Math.Round(8 * scale);
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = UITheme.CreateRoundedRectanglePath(rect, radius))
        {
            using (var fill = new SolidBrush(currentFill)) g.FillPath(fill, path);
            if (currentBorder.A > 0)
            {
                using var pen = new Pen(currentBorder, 1f);
                g.DrawPath(pen, path);
            }
        }

        if (Focused && ShowFocusCues)
        {
            int inset = Math.Max(2, (int)Math.Round(2 * scale));
            var focusRect = new Rectangle(inset, inset, Math.Max(1, Width - 1 - inset * 2), Math.Max(1, Height - 1 - inset * 2));
            using var focusPath = UITheme.CreateRoundedRectanglePath(focusRect, Math.Max(4, radius - inset));
            using var focusPen = new Pen(IsPrimary || IsDanger ? UITheme.White : UITheme.Neutral900, Math.Max(1.4f, 1.6f * scale));
            g.DrawPath(focusPen, focusPath);
        }

        Color fore = ResolveFore();
        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                      TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        if (showPlusIcon)
        {
            int textW = TextRenderer.MeasureText(g, Text, Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            int icon = (int)Math.Round(12 * scale);
            int gap = (int)Math.Round(8 * scale);
            int startX = (Width - (icon + gap + textW)) / 2;
            int cy = Height / 2;
            using (var pen = new Pen(fore, 1.6f * scale))
            {
                g.DrawLine(pen, startX, cy, startX + icon, cy);
                g.DrawLine(pen, startX + icon / 2, cy - icon / 2, startX + icon / 2, cy + icon / 2);
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(startX + icon + gap, 0, textW + 4, Height), fore, flags);
        }
        else
        {
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), fore,
                flags | TextFormatFlags.HorizontalCenter);
        }
    }
}
