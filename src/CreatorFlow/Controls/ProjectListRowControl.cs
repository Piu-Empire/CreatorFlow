using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Helpers;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

public sealed class ProjectListRowControl : Button
{
    private string subtitle = string.Empty;
    private string badge = string.Empty;
    private bool hovered;
    private readonly ToolTip fullName = new();
    private Color pageFill = UITheme.White;
    private Color pageTargetFill = UITheme.White;

    public bool ShowDivider { get; set; } = true;
    public bool IsCurrent { get; set; }
    public bool SelectableProject { get; set; } = true;
    public bool Compact { get; set; }
    public string Subtitle { get => subtitle; set { subtitle = value; AccessibleDescription = subtitle + " · " + badge; fullName.SetToolTip(this, Text + "\n" + subtitle); Invalidate(); } }
    public string Badge { get => badge; set { badge = value; AccessibleDescription = subtitle + " · " + badge; Invalidate(); } }

    public ProjectListRowControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false; BackColor = UITheme.White; ForeColor = UITheme.Ink;
        Font = UITheme.FontBodyBold; Height = 72; Margin = Padding.Empty;
        TextAlign = ContentAlignment.MiddleLeft; Cursor = Cursors.Hand; UseMnemonic = false;
        TextChanged += (_, _) => fullName.SetToolTip(this, Text);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        hovered = true;
        if (!Compact) AnimatePageFill(SelectableProject && !IsCurrent ? UITheme.Neutral50 : PageBaseFill);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hovered = false;
        if (!Compact) AnimatePageFill(PageBaseFill);
        Invalidate();
    }

    private Color PageBaseFill => IsCurrent ? UITheme.Neutral100 : UITheme.White;

    private void AnimatePageFill(Color to)
    {
        if (pageTargetFill.ToArgb() == to.ToArgb() && pageFill.ToArgb() == to.ToArgb()) return;
        Color from = pageFill;
        pageTargetFill = to;
        UiTheme.AnimateColor(this, from, to, c => { pageFill = c; Invalidate(); });
    }

    protected override void OnClick(EventArgs e)
    {
        if (SelectableProject) base.OnClick(e);
    }

    protected override bool ProcessDialogKey(Keys keyData)
    {
        if (keyData == Keys.Enter && SelectableProject) { PerformClick(); return true; }
        return base.ProcessDialogKey(keyData);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        if (!Compact) { PaintPageRow(g); return; }
        g.Clear(hovered && SelectableProject ? UITheme.Neutral50 : IsCurrent ? UITheme.Neutral100 : BackColor);
        int iconSize = Compact ? 24 : 32, iconX = 12, iconY = (Height - iconSize) / 2;
        using (var fill = new SolidBrush(UITheme.Neutral100)) g.FillEllipse(fill, iconX, iconY, iconSize, iconSize);
        UIIcons.Summary(g, new Rectangle(iconX + 6, iconY + 6, iconSize - 12, iconSize - 12), UITheme.Neutral600);
        int badgeWidth = Compact ? (IsCurrent ? 28 : 0) : Math.Min(140, TextRenderer.MeasureText(badge, UITheme.FontLabel).Width + 20);
        int textX = iconX + iconSize + 12;
        var flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(textX, 8, Math.Max(1, Width - textX - badgeWidth - 24), string.IsNullOrEmpty(subtitle) ? Height - 16 : 26), UITheme.Ink, flags);
        if (!string.IsNullOrEmpty(subtitle)) TextRenderer.DrawText(g, subtitle, UITheme.FontLabel,
            new Rectangle(textX, 34, Math.Max(1, Width - textX - badgeWidth - 24), 22), UITheme.Neutral600, flags);
        if (Compact && IsCurrent) UIIcons.CheckCircle(g, new Rectangle(Width - 30, (Height - 18) / 2, 18, 18), UITheme.Ink);
        else if (!Compact && !string.IsNullOrEmpty(badge))
        {
            var rect = new Rectangle(Width - badgeWidth - 12, (Height - 24) / 2, badgeWidth, 24);
            using var path = UITheme.CreateRoundedRectanglePath(rect, 12);
            using var fill = new SolidBrush(UITheme.Neutral100); g.FillPath(fill, path);
            TextRenderer.DrawText(g, badge, UITheme.FontLabel, rect, UITheme.Neutral700, flags | TextFormatFlags.HorizontalCenter);
        }
        if (ShowDivider) { using var divider = new Pen(UITheme.Neutral200); g.DrawLine(divider, 12, Height - 1, Width - 12, Height - 1); }
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, new Rectangle(4, 4, Width - 8, Height - 8));
    }

    // Dòng Project ở trang quản lý: đồng bộ nhịp 64px, chữ và pill của Kho nội dung / Ngân hàng ý tưởng.
    // Hover nội suy 120ms, Project hiện tại có nền #F5F5F5 + monogram đảo màu.
    private void PaintPageRow(Graphics g)
    {
        float scale = DeviceDpi / 96f;
        int S(int v) => (int)Math.Round(v * scale);
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        Color fill = IsCurrent ? UITheme.Neutral100 : SelectableProject ? pageFill : UITheme.White;
        g.Clear(fill);

        int pad = S(20), icon = S(36), iconY = (Height - icon) / 2;
        int iconX = pad;
        var avatarRect = new Rectangle(iconX, iconY, icon, icon);
        Color avatarFill = !SelectableProject ? UITheme.Neutral50 : IsCurrent ? UITheme.Black : UITheme.Neutral100;
        Color avatarText = IsCurrent ? UITheme.White : SelectableProject ? UITheme.Neutral600 : UITheme.Neutral400;
        using (var avatarPath = UITheme.CreateRoundedRectanglePath(avatarRect, S(10)))
        using (var avatarBrush = new SolidBrush(avatarFill))
            g.FillPath(avatarBrush, avatarPath);
        if (!SelectableProject)
        {
            using var avatarPen = new Pen(UITheme.Neutral200, 1f);
            using var avatarPath = UITheme.CreateRoundedRectanglePath(avatarRect, S(10));
            g.DrawPath(avatarPen, avatarPath);
        }
        TextRenderer.DrawText(g, Monogram(), UITheme.FontAuthBodySemibold, avatarRect, avatarText,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        var badgeFont = UITheme.FontAuthLabel;
        int badgeW = string.IsNullOrEmpty(badge) ? 0 : Math.Min(S(180), TextRenderer.MeasureText(badge, badgeFont, Size.Empty, TextFormatFlags.NoPadding).Width + S(20));
        int badgeH = S(24);
        bool archived = !SelectableProject;
        int textX = avatarRect.Right + S(12);
        int textW = Math.Max(S(40), Width - textX - pad - (badgeW > 0 ? badgeW + S(12) : 0));
        var flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        Color nameColor = archived ? UITheme.AuthTextSecondary : UITheme.AuthTextPrimary;
        if (string.IsNullOrEmpty(subtitle))
        {
            TextRenderer.DrawText(g, Text, UITheme.FontAuthFeatureTitle, new Rectangle(textX, 0, textW, Height), nameColor, flags);
        }
        else
        {
            TextRenderer.DrawText(g, Text, UITheme.FontAuthFeatureTitle, new Rectangle(textX, S(10), textW, S(22)), nameColor, flags);
            Color subColor = archived ? UITheme.Neutral400 : UITheme.AuthTextSecondary;
            TextRenderer.DrawText(g, subtitle, UITheme.FontAuthFeatureSub, new Rectangle(textX, S(33), textW, S(20)), subColor, flags);
        }
        if (badgeW > 0)
        {
            bool open = badge == Ui.Label("Đang mở");
            var rect = new Rectangle(Width - pad - badgeW, (Height - badgeH) / 2, badgeW, badgeH);
            using var path = UITheme.CreateRoundedRectanglePath(rect, S(6));
            using var badgeFill = new SolidBrush(open ? UITheme.Black : UITheme.Neutral100);
            g.FillPath(badgeFill, path);
            Color badgeText = open ? UITheme.White : archived ? UITheme.Neutral400 : UITheme.Neutral600;
            TextRenderer.DrawText(g, badge, badgeFont, rect, badgeText,
                flags | TextFormatFlags.HorizontalCenter);
        }
        if (ShowDivider)
        {
            using var divider = new Pen(UITheme.Neutral100);
            g.DrawLine(divider, pad, Height - 1, Width - pad, Height - 1);
        }
        if (Focused && ShowFocusCues)
        {
            var focusRect = new Rectangle(S(4), S(4), Math.Max(1, Width - S(8)), Math.Max(1, Height - S(8)));
            using var focusPath = UITheme.CreateRoundedRectanglePath(focusRect, S(6));
            using var pen = new Pen(UITheme.Neutral900, Math.Max(1.5f, 2f * scale));
            g.DrawPath(pen, focusPath);
        }
    }

    private string Monogram()
    {
        var words = Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "P";
        string first = char.ToUpperInvariant(words[0][0]).ToString();
        if (words.Length == 1) return first;
        return first + char.ToUpperInvariant(words[1][0]);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) fullName.Dispose();
        base.Dispose(disposing);
    }
}
