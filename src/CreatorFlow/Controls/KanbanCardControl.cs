using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Thẻ Content trên Production Board theo phong cách Monochrome Editorial:
/// - Nền #FFFFFF, viền 1px #E5E5E5, bo 12px (hover #171717 chuyển màu 120ms, chọn 2px #000000).
/// - Không tô nền hồng khi quá hạn; dấu hiệu quá hạn là pill đỏ ở footer.
/// - Chiều cao tính động theo nội dung bằng TextRenderer.MeasureText (cache theo Width + DPI).
/// </summary>
public class KanbanCardControl : Control
{
    private readonly ContentBoardCard _card;
    private bool _isSelected;
    private int _hoverArrow; // -1: prev, 0: none, 1: next

    private Color _borderColor = UITheme.Neutral200;
    private Color _borderStartColor = UITheme.Neutral200;
    private Color _borderTargetColor = UITheme.Neutral200;
    private System.Windows.Forms.Timer? _borderTimer;
    private long _borderAnimStartMs;

    // Cache layout đo theo chiều rộng & DPI để cuộn 100+ thẻ không phải đo lại liên tục
    private int _measuredWidth = -1;
    private int _measuredDpi = -1;
    private int _cachedTitleH;
    private int _cachedDescH;
    private int _cachedHeight;

    public ContentBoardCard Card => _card;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            Invalidate();
        }
    }

    public event EventHandler<ContentBoardCard>? CardClicked;
    public event EventHandler<ContentBoardCard>? MoveNextRequested;
    public event EventHandler<ContentBoardCard>? MovePrevRequested;

    private bool HasDescription => !string.IsNullOrWhiteSpace(_card.Description);
    // Chỉ cột Review mới có bước lùi hợp lệ (từ chối → Editing); các cột khác không hiện mũi tên ‹.
    private bool HasPrev => _card.Status == ContentStatus.Review;
    private bool HasNext => _card.Status < ContentStatus.Published;

    public KanbanCardControl(ContentBoardCard card)
    {
        _card = card;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        Width = 300;
        Margin = new Padding(0, 0, 0, 12);
        Cursor = Cursors.Hand;
        Font = UITheme.FontAuthBody;
        AccessibleName = $"{card.Code}: {card.Title}";
        EnsureMeasuredHeight();
    }

    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);

    private void EnsureMeasuredHeight()
    {
        int w = Math.Max(S(160), Width);
        int dpi = DeviceDpi;
        if (_measuredWidth == w && _measuredDpi == dpi && _cachedHeight > 0)
        {
            if (Height != _cachedHeight) Height = _cachedHeight;
            return;
        }

        int pad = S(16);
        int innerW = Math.Max(S(80), w - pad * 2);
        const TextFormatFlags wrapFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        int singleTitleH = TextRenderer.MeasureText("Ág", UITheme.FontAuthBodySemibold, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        int fullTitleH = TextRenderer.MeasureText(_card.Title ?? string.Empty, UITheme.FontAuthBodySemibold, new Size(innerW, int.MaxValue), wrapFlags).Height;
        _cachedTitleH = Math.Min(singleTitleH * 2 + S(2), Math.Max(singleTitleH, fullTitleH));

        if (HasDescription)
        {
            int singleDescH = TextRenderer.MeasureText("Ág", UITheme.FontAuthError, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            int fullDescH = TextRenderer.MeasureText(_card.Description ?? string.Empty, UITheme.FontAuthError, new Size(innerW, int.MaxValue), wrapFlags).Height;
            _cachedDescH = Math.Min(singleDescH * 2 + S(2), Math.Max(singleDescH, fullDescH));
        }
        else
        {
            _cachedDescH = 0;
        }

        // pad(16) + meta(24) + 12 + title + (4 + desc) + 12 + divider(1) + 12 + footer(28) + pad(16)
        int h = pad + S(24) + S(12) + _cachedTitleH;
        if (HasDescription) h += S(4) + _cachedDescH;
        h += S(12) + 1 + S(12) + S(28) + pad;

        _measuredWidth = w;
        _measuredDpi = dpi;
        _cachedHeight = h;
        if (Height != h) Height = h;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Width > 2) EnsureMeasuredHeight();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        _measuredDpi = -1;
        EnsureMeasuredHeight();
        Invalidate();
    }

    private int DividerY => Height - S(16) - S(28) - S(12) - 1;

    private void GetArrowRects(out Rectangle prev, out Rectangle next)
    {
        prev = Rectangle.Empty;
        next = Rectangle.Empty;
        int pad = S(16);
        int btnSize = S(28);
        int gap = S(6);
        int footerY = Height - pad - btnSize;
        int right = Width - pad;

        if (HasNext)
        {
            next = new Rectangle(right - btnSize, footerY, btnSize, btnSize);
            right -= btnSize + gap;
        }
        if (HasPrev)
        {
            prev = new Rectangle(right - btnSize, footerY, btnSize, btnSize);
        }
    }

    private int ArrowAt(Point p)
    {
        GetArrowRects(out var prev, out var next);
        if (!next.IsEmpty && next.Contains(p)) return 1;
        if (!prev.IsEmpty && prev.Contains(p)) return -1;
        return 0;
    }

    private void AnimateBorderTo(Color target)
    {
        if (!SystemInformation.UIEffectsEnabled)
        {
            _borderTimer?.Stop();
            _borderColor = target;
            Invalidate();
            return;
        }

        _borderStartColor = _borderColor;
        _borderTargetColor = target;
        _borderAnimStartMs = Environment.TickCount64;
        if (_borderTimer is null)
        {
            _borderTimer = new System.Windows.Forms.Timer { Interval = 15 };
            _borderTimer.Tick += (_, _) =>
            {
                double t = Math.Clamp((Environment.TickCount64 - _borderAnimStartMs) / 120.0, 0.0, 1.0);
                double ease = 1.0 - Math.Pow(1.0 - t, 3.0);
                _borderColor = Color.FromArgb(
                    (int)Math.Round(_borderStartColor.A + (_borderTargetColor.A - _borderStartColor.A) * ease),
                    (int)Math.Round(_borderStartColor.R + (_borderTargetColor.R - _borderStartColor.R) * ease),
                    (int)Math.Round(_borderStartColor.G + (_borderTargetColor.G - _borderStartColor.G) * ease),
                    (int)Math.Round(_borderStartColor.B + (_borderTargetColor.B - _borderStartColor.B) * ease));
                Invalidate();
                if (t >= 1.0) _borderTimer.Stop();
            };
        }
        _borderTimer.Start();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        AnimateBorderTo(UITheme.Neutral900);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverArrow = 0;
        AnimateBorderTo(UITheme.Neutral200);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int h = ArrowAt(e.Location);
        if (h != _hoverArrow)
        {
            _hoverArrow = h;
            Invalidate();
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        int arrow = ArrowAt(e.Location);
        // Luôn gọi sự kiện ở cuối hàm: BoardForm có thể reload lại board (dispose thẻ này).
        if (arrow == 1) MoveNextRequested?.Invoke(this, _card);
        else if (arrow == -1) MovePrevRequested?.Invoke(this, _card);
        else CardClicked?.Invoke(this, _card);
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    private static string PriorityText(Priority p) => p switch
    {
        Priority.High => Ui.T("High"),
        Priority.Medium => Ui.T("Medium"),
        _ => Ui.T("Low"),
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 2 || Height <= 2) return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(UITheme.ColumnBody);

        int pad = S(16);
        int radius = S(12);
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);

        // 1. Nền #FFFFFF (không tô hồng khi quá hạn) + viền
        using (var path = UITheme.CreateRoundedRectanglePath(bounds, radius))
        using (var bgBrush = new SolidBrush(UITheme.White))
        {
            g.FillPath(bgBrush, path);
            if (_isSelected)
            {
                using var selPath = UITheme.CreateRoundedRectanglePath(new Rectangle(1, 1, Width - 3, Height - 3), Math.Max(4, radius - 1));
                using var selPen = new Pen(UITheme.Black, 2f);
                g.DrawPath(selPen, selPath);
            }
            else
            {
                using var pen = new Pen(_borderColor, 1f);
                g.DrawPath(pen, path);
            }
        }

        // Vòng focus bàn phím 2px #171717 cách mép 2px
        if (Focused && ShowFocusCues)
        {
            using var focusPath = UITheme.CreateRoundedRectanglePath(new Rectangle(2, 2, Width - 5, Height - 5), Math.Max(4, radius - 2));
            using var focusPen = new Pen(UITheme.Neutral900, 2f);
            g.DrawPath(focusPen, focusPath);
        }

        const TextFormatFlags oneLine = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        int metaY = pad;
        int metaH = S(24);
        int chipR = S(6);

        // 2. Hàng trên (24px): chip mã (Segoe UI 9pt Semibold) | Priority + Platform đơn sắc
        string codeText = _card.Code ?? string.Empty;
        Size codeSz = TextRenderer.MeasureText(g, codeText, UITheme.FontAuthLabel, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        var codeRect = new Rectangle(pad, metaY, codeSz.Width + S(14), metaH);
        using (var chipBrush = new SolidBrush(UITheme.Neutral100))
        using (var chipPath = UITheme.CreateRoundedRectanglePath(codeRect, chipR))
            g.FillPath(chipBrush, chipPath);
        TextRenderer.DrawText(g, codeText, UITheme.FontAuthLabel, codeRect, UITheme.Neutral600,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | oneLine);

        int right = Width - pad;
        if (_card.Platforms.Count > 0)
        {
            string platform = _card.Platforms[0];
            Size platSz = TextRenderer.MeasureText(g, platform, UITheme.FontAuthError, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int platW = platSz.Width + S(14);
            if (right - platW > codeRect.Right + S(6))
            {
                var platRect = new Rectangle(right - platW, metaY, platW, metaH);
                using (var platBrush = new SolidBrush(UITheme.Neutral100))
                using (var platPath = UITheme.CreateRoundedRectanglePath(platRect, chipR))
                    g.FillPath(platBrush, platPath);
                TextRenderer.DrawText(g, platform, UITheme.FontAuthError, platRect, UITheme.Neutral600,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | oneLine);
                right = platRect.Left - S(6);
            }
        }

        string prioLabel = PriorityText(_card.Priority);
        Size prioSz = TextRenderer.MeasureText(g, prioLabel, UITheme.FontAuthLabel, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        int prioW = prioSz.Width + S(14);
        if (right - prioW > codeRect.Right + S(6))
        {
            var prioRect = new Rectangle(right - prioW, metaY, prioW, metaH);
            Color prioBg = _card.Priority switch
            {
                Priority.High => UITheme.Neutral900,
                Priority.Medium => UITheme.Neutral100,
                _ => UITheme.White,
            };
            Color prioFg = _card.Priority switch
            {
                Priority.High => UITheme.White,
                Priority.Medium => UITheme.Neutral600,
                _ => UITheme.AuthTextSecondary,
            };
            using (var pBrush = new SolidBrush(prioBg))
            using (var pPath = UITheme.CreateRoundedRectanglePath(prioRect, chipR))
            {
                g.FillPath(pBrush, pPath);
                if (_card.Priority == Priority.Low)
                {
                    using var pPen = new Pen(UITheme.Neutral200, 1f);
                    g.DrawPath(pPen, pPath);
                }
            }
            TextRenderer.DrawText(g, prioLabel, UITheme.FontAuthLabel, prioRect, prioFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | oneLine);
        }

        // 3. Tiêu đề (10pt Semibold, tối đa 2 dòng, đo động không cắt dấu)
        int innerW = Math.Max(S(60), Width - pad * 2);
        int y = metaY + metaH + S(12);
        TextRenderer.DrawText(
            g,
            _card.Title ?? string.Empty,
            UITheme.FontAuthBodySemibold,
            new Rectangle(pad, y, innerW, _cachedTitleH),
            UITheme.AuthTextPrimary,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        y += _cachedTitleH;

        // 4. Mô tả (9pt #737373, tối đa 2 dòng)
        if (HasDescription)
        {
            y += S(4);
            TextRenderer.DrawText(
                g,
                _card.Description ?? string.Empty,
                UITheme.FontAuthError,
                new Rectangle(pad, y, innerW, _cachedDescH),
                UITheme.AuthTextSecondary,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        // 5. Đường kẻ 1px #F5F5F5 + Footer (28px)
        int dy = DividerY;
        using (var divPen = new Pen(UITheme.Neutral100, 1f))
            g.DrawLine(divPen, pad, dy, Width - pad, dy);

        int avatarSize = S(28);
        int avatarStep = S(18);
        int footerY = Height - pad - avatarSize;

        var names = _card.Assignees.Select(a => a.Name).ToList();
        if (names.Count == 0 && !string.IsNullOrWhiteSpace(_card.AssigneeName)) names.Add(_card.AssigneeName);

        const int MaxAvatars = 3;
        int shown = Math.Min(names.Count, MaxAvatars);
        int extra = names.Count - shown;
        int slots = Math.Max(1, shown) + (extra > 0 ? 1 : 0);
        int avatarsWidth = avatarSize + (slots - 1) * avatarStep;

        if (names.Count == 0)
        {
            DrawMonochromeAvatar(g, "--", new Rectangle(pad, footerY, avatarSize, avatarSize), UITheme.Neutral900, UITheme.White);
        }
        else
        {
            if (extra > 0)
            {
                DrawMonochromeAvatar(g, $"+{extra}", new Rectangle(pad + shown * avatarStep, footerY, avatarSize, avatarSize), UITheme.Neutral200, UITheme.AuthTextPrimary);
            }
            for (int i = shown - 1; i >= 0; i--)
            {
                var ring = new Rectangle(pad + i * avatarStep - 1, footerY - 1, avatarSize + 2, avatarSize + 2);
                using (var ringBrush = new SolidBrush(UITheme.White)) g.FillEllipse(ringBrush, ring);
                DrawMonochromeAvatar(g, GetInitials(names[i]), new Rectangle(pad + i * avatarStep, footerY, avatarSize, avatarSize), UITheme.Neutral900, UITheme.White);
            }
        }

        // 6. Mũi tên chuyển giai đoạn ‹ › (28×28, bo 6px)
        GetArrowRects(out var prevRect, out var nextRect);
        DrawArrow(g, prevRect, ChevronDir.Left, _hoverArrow == -1);
        DrawArrow(g, nextRect, ChevronDir.Right, _hoverArrow == 1);

        int arrowsLeft = !prevRect.IsEmpty ? prevRect.Left : (!nextRect.IsEmpty ? nextRect.Left : Width - pad);

        // 7. Nhãn hạn chót / thời lượng (Overdue = pill đỏ #FEF2F2 / #DC2626 cao 24px; bình thường = chữ 9pt #737373)
        string timeText = !string.IsNullOrWhiteSpace(_card.EstimatedDuration)
            ? _card.EstimatedDuration
            : (_card.Deadline.HasValue ? _card.Deadline.Value.ToString(Ui.English ? "MM/dd" : "dd/MM") : Ui.T("NoDeadline"));
        if (_card.IsOverdue) timeText = Ui.T("Overdue2") + timeText;

        int timeX = pad + avatarsWidth + S(8);
        int timeMaxW = Math.Max(S(24), arrowsLeft - timeX - S(8));
        if (_card.IsOverdue)
        {
            int pillH = S(24);
            Size tSz = TextRenderer.MeasureText(g, timeText, UITheme.FontAuthLabel, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int pillW = Math.Min(timeMaxW, tSz.Width + S(14));
            var dueRect = new Rectangle(timeX, footerY + (avatarSize - pillH) / 2, pillW, pillH);
            using (var dueBrush = new SolidBrush(UITheme.AuthBannerErrorBg))
            using (var duePath = UITheme.CreateRoundedRectanglePath(dueRect, chipR))
                g.FillPath(dueBrush, duePath);
            TextRenderer.DrawText(g, timeText, UITheme.FontAuthLabel, dueRect, UITheme.Danger,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | oneLine);
        }
        else
        {
            TextRenderer.DrawText(g, timeText, UITheme.FontAuthError,
                new Rectangle(timeX, footerY, timeMaxW, avatarSize), UITheme.AuthTextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | oneLine);
        }
    }

    private static void DrawMonochromeAvatar(Graphics g, string text, Rectangle rect, Color bg, Color fg)
    {
        using (var brush = new SolidBrush(bg))
            g.FillEllipse(brush, rect);
        TextRenderer.DrawText(
            g,
            text,
            UITheme.FontAuthLabel,
            rect,
            fg,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    private static string GetInitials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "--";
        return parts.Length >= 2
            ? $"{parts[0][0]}{parts[^1][0]}".ToUpperInvariant()
            : (parts[0].Length >= 2 ? parts[0].Substring(0, 2).ToUpperInvariant() : parts[0].ToUpperInvariant());
    }

    private void DrawArrow(Graphics g, Rectangle r, ChevronDir dir, bool hovered)
    {
        if (r.IsEmpty) return;
        if (hovered)
        {
            using var hb = new SolidBrush(UITheme.Neutral100);
            using var hp = UITheme.CreateRoundedRectanglePath(r, S(6));
            using var pen = new Pen(UITheme.Neutral900, 1f);
            g.FillPath(hb, hp);
            g.DrawPath(pen, hp);
        }
        int inset = S(4);
        var iconRect = new Rectangle(r.X + inset, r.Y + inset, Math.Max(8, r.Width - inset * 2), Math.Max(8, r.Height - inset * 2));
        UIIcons.Chevron(g, iconRect, dir, hovered ? UITheme.Black : UITheme.Neutral600, 1.8f);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _borderTimer?.Stop();
            _borderTimer?.Dispose();
        }
        base.Dispose(disposing);
    }
}
