using System.Drawing.Drawing2D;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls.Charts;

/// <summary>Một thanh trong biểu đồ: giá trị dùng để tính độ dài, ValueText/Hint dùng để hiển thị.</summary>
public sealed record ChartBar(string Label, long Value, string ValueText, string? Hint, Color Color);

/// <summary>Một nhóm thanh có tiêu đề phụ (rỗng = không vẽ tiêu đề).</summary>
public sealed record ChartSection(string Subtitle, IReadOnlyList<ChartBar> Bars);

/// <summary>
/// SCRUM-54: control vẽ biểu đồ thanh ngang bằng GDI+, không phụ thuộc thư viện ngoài.
/// Thang đo mỗi nhóm thanh lấy từ giá trị lớn nhất thực tế của nhóm (qua ChartDataBuilder.NiceCeiling).
/// Khung card trắng bo góc Monochrome Editorial; giữ nguyên public API SetData/SetBars/SetEmpty.
/// Khi card không đủ cao cho toàn bộ thanh, các dòng giữ chiều cao đọc được và cuộn mảnh bên trong card.
/// </summary>
public sealed class BarChartPanel : UserControl
{
    private string _title = string.Empty;
    private string _caption = string.Empty;
    private IReadOnlyList<ChartSection> _sections = Array.Empty<ChartSection>();
    private string? _emptyMessage;

    private int _scrollY;
    private bool _draggingThumb;
    private bool _thumbHovered;
    private int _dragStartMouseY;
    private int _dragStartScrollY;

    public BarChartPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = UITheme.White;
        DoubleBuffered = true;
        Margin = Padding.Empty;
        TabStop = false;
    }

    public void SetData(string title, string caption, IReadOnlyList<ChartSection> sections)
    {
        _title = title ?? string.Empty;
        _caption = caption ?? string.Empty;
        _sections = sections ?? Array.Empty<ChartSection>();
        _emptyMessage = null;
        _scrollY = 0;
        Invalidate();
    }

    public void SetBars(string title, string caption, IReadOnlyList<ChartBar> bars) =>
        SetData(title, caption, new[] { new ChartSection(string.Empty, bars) });

    public void SetEmpty(string title, string message)
    {
        _title = title ?? string.Empty;
        _caption = string.Empty;
        _sections = Array.Empty<ChartSection>();
        _emptyMessage = message;
        _scrollY = 0;
        Invalidate();
    }

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    /// <summary>Chiều cao tối thiểu để toàn bộ thanh hiển thị đủ, không cần cuộn bên trong card.</summary>
    public int PreferredHeightForWidth(int width)
    {
        if (width <= 4) return S(80);
        int edge = S(16);
        int fullWidth = Math.Max(S(20), width - edge * 2);
        int y = edge;
        y += Math.Max(S(22), MeasureLine(_title, UITheme.FontAuthBodySemibold)) + S(4);
        if (!string.IsNullOrEmpty(_caption))
            y += Math.Max(S(16), MeasureWrapped(_caption, UITheme.FontAuthError, fullWidth)) + S(12);

        if (_emptyMessage is not null) return y + S(60) + edge;

        int barRows = _sections.Sum(section => Math.Max(1, section.Bars.Count));
        int subtitleRows = _sections.Count(section => !string.IsNullOrWhiteSpace(section.Subtitle));
        if (barRows == 0) return y + S(40) + edge;

        int labelLine = MeasureLine("Ag", UITheme.FontAuthLabel);
        int subtitleHeight = Math.Max(S(20), labelLine + S(2));
        int minRowHeight = Math.Max(S(24), labelLine + S(6));
        return y + barRows * minRowHeight + subtitleRows * subtitleHeight + edge;
    }

    private static int MeasureLine(string text, Font font) =>
        TextRenderer.MeasureText(text, font, Size.Empty,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Height + 2;

    private static int MeasureWrapped(string text, Font font, int width)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        return TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), 0),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
    }

    private struct ChartLayout
    {
        public int Left;
        public int FullWidth;
        public int BodyTop;
        public int BodyHeight;
        public int ContentWidth;
        public int SubtitleHeight;
        public int RowHeight;
        public int TextHeight;
        public int ContentHeight;
        public int MaxScroll;
        public bool ShowScroll;
        public int TrackX;
        public int TrackY;
        public int TrackWidth;
        public int TrackHeight;
        public int ThumbHeight;
    }

    private ChartLayout ComputeLayout(int width, int height)
    {
        var layout = new ChartLayout();
        if (width <= 4 || height <= 4) return layout;

        int edge = S(16);
        layout.Left = edge;
        layout.FullWidth = Math.Max(S(20), width - edge * 2);
        layout.ContentWidth = layout.FullWidth;

        int y = edge;
        int titleHeight = Math.Max(S(22), MeasureLine(_title, UITheme.FontAuthBodySemibold));
        y += titleHeight + S(4);

        if (!string.IsNullOrEmpty(_caption))
        {
            int captionHeight = Math.Max(S(16), MeasureWrapped(_caption, UITheme.FontAuthError, layout.FullWidth));
            y += captionHeight + S(12);
        }

        layout.BodyTop = y;
        layout.BodyHeight = Math.Max(0, height - y - edge);

        if (_emptyMessage is not null || layout.BodyHeight <= 0) return layout;

        int barRows = _sections.Sum(section => Math.Max(1, section.Bars.Count));
        int subtitleRows = _sections.Count(section => !string.IsNullOrWhiteSpace(section.Subtitle));
        if (barRows == 0) return layout;

        int labelLine = MeasureLine("Ag", UITheme.FontAuthLabel);
        layout.SubtitleHeight = Math.Max(S(20), labelLine + S(2));
        int minRowHeight = Math.Max(S(24), labelLine + S(6));
        int neededMin = barRows * minRowHeight + subtitleRows * layout.SubtitleHeight;
        layout.ShowScroll = neededMin > layout.BodyHeight;

        int gutter = layout.ShowScroll ? S(10) : 0;
        layout.ContentWidth = Math.Max(S(20), layout.FullWidth - gutter);

        if (layout.ShowScroll)
        {
            layout.RowHeight = minRowHeight;
        }
        else
        {
            int availableRows = Math.Max(1, layout.BodyHeight - subtitleRows * layout.SubtitleHeight);
            layout.RowHeight = Math.Clamp(availableRows / barRows, minRowHeight, S(32));
        }

        layout.ContentHeight = barRows * layout.RowHeight + subtitleRows * layout.SubtitleHeight;
        layout.MaxScroll = Math.Max(0, layout.ContentHeight - layout.BodyHeight);
        layout.TextHeight = Math.Min(layout.RowHeight, Math.Max(S(16), labelLine));

        if (layout.MaxScroll > 0)
        {
            layout.TrackWidth = S(4);
            layout.TrackX = layout.Left + layout.FullWidth - layout.TrackWidth;
            layout.TrackY = layout.BodyTop;
            layout.TrackHeight = Math.Max(1, layout.BodyHeight);
            layout.ThumbHeight = Math.Max(S(24),
                (int)Math.Round(layout.TrackHeight * (double)layout.BodyHeight / Math.Max(1, layout.ContentHeight)));
            layout.ThumbHeight = Math.Min(layout.TrackHeight, layout.ThumbHeight);
        }

        return layout;
    }

    private Rectangle GetThumbRect(ChartLayout layout)
    {
        if (layout.MaxScroll <= 0) return Rectangle.Empty;
        int travel = Math.Max(0, layout.TrackHeight - layout.ThumbHeight);
        int y = layout.TrackY;
        if (travel > 0)
            y += (int)Math.Round(travel * (Math.Clamp(_scrollY, 0, layout.MaxScroll) / (double)layout.MaxScroll));
        return new Rectangle(layout.TrackX, y, layout.TrackWidth, layout.ThumbHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        int width = ClientSize.Width;
        int height = ClientSize.Height;
        if (width <= 4 || height <= 4) return;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(Parent?.BackColor ?? UITheme.Neutral50);

        // Khung card trắng bo góc 12px + viền Neutral200.
        var bounds = new Rectangle(0, 0, width - 1, height - 1);
        using (GraphicsPath path = UITheme.CreateRoundedRectanglePath(bounds, S(12)))
        using (var fill = new SolidBrush(UITheme.White))
        using (var border = new Pen(UITheme.Neutral200, 1f))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        int edge = S(16);
        int left = edge;
        int textWidth = Math.Max(S(20), width - edge * 2);
        int y = edge;

        int titleHeight = Math.Max(S(22), MeasureLine(_title, UITheme.FontAuthBodySemibold));
        TextRenderer.DrawText(g, _title, UITheme.FontAuthBodySemibold,
            new Rectangle(left, y, textWidth, titleHeight), UITheme.AuthTextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
            TextFormatFlags.NoPrefix);
        y += titleHeight + S(4);

        if (!string.IsNullOrEmpty(_caption))
        {
            int captionHeight = Math.Max(S(16), MeasureWrapped(_caption, UITheme.FontAuthError, textWidth));
            TextRenderer.DrawText(g, _caption, UITheme.FontAuthError,
                new Rectangle(left, y, textWidth, captionHeight), UITheme.Neutral600,
                TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            y += captionHeight + S(12);
        }

        ChartLayout layout = ComputeLayout(width, height);
        if (_scrollY > layout.MaxScroll) _scrollY = layout.MaxScroll;
        else if (_scrollY < 0) _scrollY = 0;

        if (_emptyMessage is not null)
        {
            DrawCenteredMessage(g, _emptyMessage, layout.Left, layout.BodyTop, layout.FullWidth, layout.BodyHeight);
            return;
        }

        if (layout.ContentHeight <= 0 || layout.BodyHeight <= 0)
        {
            DrawCenteredMessage(g, Ui.T("NoDataYet"), layout.Left, layout.BodyTop, layout.FullWidth, layout.BodyHeight);
            return;
        }

        var brushes = new Dictionary<Color, SolidBrush>();
        GraphicsState state = g.Save();
        try
        {
            g.SetClip(new Rectangle(layout.Left, layout.BodyTop, layout.ContentWidth, layout.BodyHeight));

            int contentY = layout.BodyTop - _scrollY;
            int bodyBottom = layout.BodyTop + layout.BodyHeight;
            foreach (ChartSection section in _sections)
            {
                if (!string.IsNullOrWhiteSpace(section.Subtitle))
                {
                    int subtitleBottom = contentY + layout.SubtitleHeight;
                    if (contentY >= layout.BodyTop && subtitleBottom <= bodyBottom)
                    {
                        TextRenderer.DrawText(g, section.Subtitle, UITheme.FontAuthLabel,
                            new Rectangle(layout.Left, contentY, layout.ContentWidth, layout.SubtitleHeight), UITheme.Neutral600,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                            TextFormatFlags.NoPrefix);
                    }
                    contentY += layout.SubtitleHeight;
                }

                long max = section.Bars.Count == 0 ? 0 : section.Bars.Max(bar => bar.Value);
                long ceiling = ChartDataBuilder.NiceCeiling(max);

                foreach (ChartBar bar in section.Bars)
                {
                    int rowBottom = contentY + layout.RowHeight;
                    bool overlaps = rowBottom > layout.BodyTop && contentY < bodyBottom;
                    bool fullyVisible = contentY >= layout.BodyTop && rowBottom <= bodyBottom;
                    if (overlaps)
                    {
                        // TextRenderer (GDI) không tôn trọng clip GDI+: chỉ vẽ chữ khi dòng nằm trọn trong vùng thân card.
                        DrawBar(g, brushes, bar, layout.Left, contentY, layout.ContentWidth,
                            layout.RowHeight, layout.TextHeight, ceiling, drawText: fullyVisible);
                    }
                    contentY += layout.RowHeight;
                }
            }
        }
        finally
        {
            g.Restore(state);
            foreach (SolidBrush brush in brushes.Values) brush.Dispose();
        }

        if (layout.MaxScroll > 0)
            DrawScrollbar(g, layout);
    }

    private void DrawScrollbar(Graphics g, ChartLayout layout)
    {
        var track = new Rectangle(layout.TrackX, layout.TrackY, layout.TrackWidth, layout.TrackHeight);
        using (var trackPath = UITheme.CreateRoundedRectanglePath(track, Math.Max(1, layout.TrackWidth / 2)))
        using (var trackBrush = new SolidBrush(UITheme.Neutral100))
        {
            g.FillPath(trackBrush, trackPath);
        }

        Rectangle thumb = GetThumbRect(layout);
        if (thumb.Width <= 0 || thumb.Height <= 0) return;
        Color fill = _draggingThumb || _thumbHovered ? UITheme.Neutral400 : UITheme.Neutral300;
        using var thumbPath = UITheme.CreateRoundedRectanglePath(thumb, Math.Max(1, thumb.Width / 2));
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, thumbPath);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        ChartLayout layout = ComputeLayout(ClientSize.Width, ClientSize.Height);
        if (layout.MaxScroll <= 0) return;
        int step = Math.Sign(e.Delta);
        if (step == 0) return;

        int next = Math.Clamp(_scrollY - step * Math.Max(S(24), layout.RowHeight), 0, layout.MaxScroll);
        if (next == _scrollY) return;
        _scrollY = next;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left) return;

        ChartLayout layout = ComputeLayout(ClientSize.Width, ClientSize.Height);
        if (layout.MaxScroll <= 0) return;
        if (!GetThumbRect(layout).Contains(e.Location)) return;

        _draggingThumb = true;
        _dragStartMouseY = e.Y;
        _dragStartScrollY = _scrollY;
        Capture = true;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        ChartLayout layout = ComputeLayout(ClientSize.Width, ClientSize.Height);

        if (_draggingThumb)
        {
            int travel = Math.Max(1, layout.TrackHeight - layout.ThumbHeight);
            int deltaY = e.Y - _dragStartMouseY;
            int next = _dragStartScrollY + (int)Math.Round(deltaY * (double)layout.MaxScroll / travel);
            next = Math.Clamp(next, 0, layout.MaxScroll);
            if (next != _scrollY)
            {
                _scrollY = next;
                Invalidate();
            }
            return;
        }

        bool hover = layout.MaxScroll > 0 && GetThumbRect(layout).Contains(e.Location);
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
        Invalidate();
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

    private void DrawCenteredMessage(Graphics g, string message,
        int left, int top, int width, int height)
    {
        if (height < 10) return;

        TextRenderer.DrawText(g, message, UITheme.FontAuthBody,
            new Rectangle(left, top, width, height), UITheme.Neutral600,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
    }

    private void DrawBar(Graphics g, Dictionary<Color, SolidBrush> brushes, ChartBar bar,
        int left, int top, int width, int height, int textHeight, long ceiling, bool drawText)
    {
        if (height < 8) return;

        int labelWidth = Math.Clamp((int)(width * 0.30), S(70), S(240));
        labelWidth = Math.Min(labelWidth, Math.Max(0, width - S(120)));
        int valueWidth = Math.Min(S(120), Math.Max(S(40), width / 3));
        int barLeft = left + labelWidth + S(8);
        int barWidth = width - labelWidth - S(8) - valueWidth - S(4);
        if (barWidth < S(12)) return;

        int textTop = top + (height - textHeight) / 2;

        if (drawText)
        {
            TextRenderer.DrawText(g, bar.Label, UITheme.FontAuthLabel,
                new Rectangle(left, textTop, labelWidth, textHeight), UITheme.Neutral700,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPrefix);
        }

        int trackHeight = Math.Max(S(6), (int)(height * 0.55));
        int trackTop = top + (height - trackHeight) / 2;
        using (GraphicsPath trackPath = UITheme.CreateRoundedRectanglePath(
                   new Rectangle(barLeft, trackTop, barWidth, trackHeight), trackHeight / 2))
        using (var track = new SolidBrush(UITheme.Neutral100))
        {
            g.FillPath(track, trackPath);
        }

        long value = Math.Max(0, bar.Value);
        double ratio = ceiling <= 0 ? 0 : Math.Min(1d, value / (double)ceiling);
        int filled = (int)Math.Round(barWidth * ratio);
        if (value > 0 && filled < 2) filled = 2;
        if (filled > 0)
        {
            if (!brushes.TryGetValue(bar.Color, out SolidBrush? brush))
            {
                brush = new SolidBrush(bar.Color);
                brushes[bar.Color] = brush;
            }

            int fillRadius = Math.Min(trackHeight / 2, Math.Max(1, filled / 2));
            using GraphicsPath fillPath = UITheme.CreateRoundedRectanglePath(
                new Rectangle(barLeft, trackTop, filled, trackHeight), fillRadius);
            g.FillPath(brush, fillPath);
        }

        if (!drawText) return;

        string valueText = string.IsNullOrEmpty(bar.Hint)
            ? bar.ValueText
            : $"{bar.ValueText} · {bar.Hint}";
        TextRenderer.DrawText(g, valueText, UITheme.FontAuthLabel,
            new Rectangle(barLeft + barWidth + S(6), textTop, valueWidth, textHeight), UITheme.Neutral800,
            TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPrefix);
    }
}
