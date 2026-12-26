using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Helpers;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

public sealed class ProjectActionButton : RoundedButton
{
    private bool hover;
    private bool pressed;
    private bool keyboardFocused;
    private Color currentFill = UITheme.Black;
    private Color currentBorder = Color.Transparent;
    private Color targetFill = UITheme.Black;
    private Color targetBorder = Color.Transparent;
    private RoundButtonStyle trackedStyle = RoundButtonStyle.Primary;

    public ProjectActionButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = UITheme.White;
        UseVisualStyleBackColor = false;
        UseMnemonic = false;
        SyncColorsImmediate();
    }

    private Color ResolveFill()
    {
        if (!Enabled) return UITheme.Neutral100;
        return Style switch
        {
            RoundButtonStyle.Primary => pressed ? UITheme.Neutral700 : hover ? UITheme.Neutral800 : UITheme.Black,
            RoundButtonStyle.Secondary => pressed ? UITheme.Neutral200 : hover ? UITheme.Neutral100 : keyboardFocused ? UITheme.Neutral50 : UITheme.White,
            RoundButtonStyle.Danger => pressed ? ColorTranslator.FromHtml("#B91C1C") : hover ? ColorTranslator.FromHtml("#EF4444") : UITheme.Danger,
            RoundButtonStyle.DangerGhost => pressed ? ColorTranslator.FromHtml("#FEF2F2") : hover ? ColorTranslator.FromHtml("#FFF7F7") : UITheme.White,
            _ => pressed ? UITheme.Neutral100 : hover ? UITheme.Neutral50 : Color.Transparent,
        };
    }

    private Color ResolveBorder()
    {
        if (!Enabled)
            return Style is RoundButtonStyle.Primary or RoundButtonStyle.Danger ? Color.Transparent : UITheme.Neutral200;

        return Style switch
        {
            RoundButtonStyle.Primary or RoundButtonStyle.Danger => Color.Transparent,
            RoundButtonStyle.Secondary => hover || pressed || keyboardFocused ? UITheme.Neutral900 : UITheme.Neutral300,
            RoundButtonStyle.DangerGhost => hover || pressed ? UITheme.Danger : ColorTranslator.FromHtml("#FECACA"),
            _ => UITheme.Neutral200,
        };
    }

    private Color ResolveFore()
    {
        if (!Enabled) return UITheme.Neutral400;
        return Style switch
        {
            RoundButtonStyle.Primary or RoundButtonStyle.Danger => UITheme.White,
            RoundButtonStyle.DangerGhost => UITheme.Danger,
            RoundButtonStyle.Ghost => UITheme.Neutral700,
            _ => UITheme.AuthTextPrimary,
        };
    }

    private void SyncColorsImmediate()
    {
        trackedStyle = Style;
        currentFill = targetFill = ResolveFill();
        currentBorder = targetBorder = ResolveBorder();
    }

    private void TransitionVisual(bool animate)
    {
        if (trackedStyle != Style) trackedStyle = Style;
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
        if (trackedStyle != Style) SyncColorsImmediate();

        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Parent?.BackColor ?? UITheme.White);

        float scale = DeviceDpi / 96f;
        int radius = (int)Math.Round(BorderRadius * scale);
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = UITheme.CreateRoundedRectanglePath(rect, radius))
        {
            if (currentFill.A > 0)
            {
                using var fill = new SolidBrush(currentFill);
                g.FillPath(fill, path);
            }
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
            bool darkFill = Style is RoundButtonStyle.Primary or RoundButtonStyle.Danger;
            using var focusPen = new Pen(darkFill ? UITheme.White : UITheme.Neutral900, Math.Max(1.4f, 1.6f * scale));
            g.DrawPath(focusPen, focusPath);
        }

        Color fore = ResolveFore();
        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                      TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        if (ShowPlusIcon)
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
