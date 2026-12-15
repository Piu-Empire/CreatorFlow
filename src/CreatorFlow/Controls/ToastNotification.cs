using System.Drawing.Drawing2D;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Toast nổi góc trên phải. Loại bỏ emoji, chỉ dùng dấu checkmark ASCII.
/// </summary>
public class ToastNotification : Control
{
    private string _message = string.Empty;
    private System.Windows.Forms.Timer? _timer;

    public ToastNotification()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        DoubleBuffered = true;
        Visible = false;
        Height = 48;
        Width = 360;
        Font = UITheme.FontAuthBodySemibold;
    }

    public void ShowToast(Control parent, string message)
    {
        _message = message;
        if (Parent != parent)
        {
            parent.Controls.Add(this);
            BringToFront();
        }

        int maxW = Math.Clamp(parent.ClientSize.Width - 48, 260, 420);
        Size textSz = TextRenderer.MeasureText(
            _message,
            UITheme.FontAuthBodySemibold,
            new Size(maxW - 56, 0),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);

        Width = Math.Clamp(textSz.Width + 56, 240, maxW);
        Height = Math.Max(46, textSz.Height + 24);

        // Luôn nằm ở góc phải phía trên (dời xuống ~3cm = ~115px cho thoáng đẹp) và nổi lên phía trước tất cả control khác
        int topOffset = (int)Math.Round(114 * (parent.DeviceDpi / 96f));
        Location = new Point(Math.Max(16, parent.ClientSize.Width - Width - 20), topOffset);
        Visible = true;
        BringToFront();
        Invalidate();

        _timer?.Stop();
        _timer?.Dispose();

        _timer = new System.Windows.Forms.Timer { Interval = 3200 };
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            Visible = false;
        };
        _timer.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        // Phong cách Monochrome Editorial sáng: nền trắng #FFFFFF, viền #D4D4D4, bo 10px
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var bgBrush = new SolidBrush(UITheme.White))
        using (var borderPen = new Pen(UITheme.Neutral300, 1.2f))
        using (var path = UITheme.CreateRoundedRectanglePath(bounds, 10))
        {
            g.FillPath(bgBrush, path);
            g.DrawPath(borderPen, path);
        }

        // Chip tròn nhỏ #F5F5F5 + dấu tích đơn sắc #171717
        int cy = Height / 2;
        var chipRect = new Rectangle(12, cy - 11, 22, 22);
        using (var chipBrush = new SolidBrush(UITheme.Neutral100))
            g.FillEllipse(chipBrush, chipRect);
        using (var checkPen = new Pen(UITheme.Neutral900, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawLines(checkPen, new[]
            {
                new Point(18, cy),
                new Point(22, cy + 4),
                new Point(28, cy - 4),
            });
        }

        var textRect = new Rectangle(42, 10, Math.Max(40, Width - 54), Math.Max(20, Height - 20));
        TextRenderer.DrawText(
            g,
            _message,
            UITheme.FontAuthBodySemibold,
            textRect,
            UITheme.AuthTextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer?.Stop();
            _timer?.Dispose();
        }
        base.Dispose(disposing);
    }
}
