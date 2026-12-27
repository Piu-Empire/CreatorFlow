using System.Drawing.Drawing2D;
using CreatorFlow.Theme;
using CreatorFlow.Controls.ContentLibrary;

namespace CreatorFlow.Controls;

/// <summary>Lưới lịch vẽ tay duy nhất cho cả 3 chế độ (không tạo control theo ô).</summary>
public class CalendarGridView : Control
{
    private const int MaxChipsPerCell = 3;
    private int S(int px) => (int)Math.Round(px * DeviceDpi / 96f);
    private int HeaderH => S(38);
    private int ChipH => S(26);
    private int ChipGap => S(4);
    private int CellPad => S(8);
    private int UnscheduledRowH => S(34);
    private int UnscheduledHeaderH => S(36);
    private int UnscheduledColGap => S(10);
    private int MoreH => S(18);
    private static int Edge(int total, int parts, int i) => (int)((long)total * i / parts);
    private Rectangle _hoverRect;
    private string _tipText = string.Empty;
    private int _dayTop, _unschedTop, _dueTop;
    private readonly ThinScrollBarControl _dayBar = new() { Visible = false };
    private readonly ThinScrollBarControl _unscheduledBar = new();
    private readonly ThinScrollBarControl _dueBar = new();

    private readonly List<(Rectangle Rect, long ContentId, string Label)> _chipHits = new();
    private readonly List<(Rectangle Rect, DateTime Date)> _moreHits = new();
    private readonly ToolTip _tip = new();

    private static readonly string[] VietnameseDays = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"];
    private static readonly string[] EnglishDays = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];
    private static string[] WeekdayNames => Ui.English ? EnglishDays : VietnameseDays;

    /// <summary>Số cột thẻ "Chưa xếp lịch" theo bề rộng hiện tại.</summary>
    private int UnscheduledColumns => Width >= S(620) ? 3 : Width >= S(380) ? 2 : 1;

    private int GroupHeight => UnscheduledHeaderH + UnscheduledRowH + S(6);
    private int FooterHeight => (Unscheduled.Count > 0 ? GroupHeight : 0) + (DueSoon.Count > 0 ? GroupHeight : 0);

    /// <summary>Tên thứ theo lịch Việt Nam (tuần bắt đầu Thứ 2).</summary>
    private static string WeekdayName(DateTime date) => WeekdayNames[((int)date.DayOfWeek + 6) % 7];

    public CalendarView View { get; set; } = CalendarView.Month;

    public DateTime CursorDate { get; set; } = DateTime.Today;

    public Dictionary<DateTime, List<CalendarChip>> ChipsByDate { get; set; } = new();

    public List<Models.ContentBoardCard> Unscheduled { get; private set; } = new();
    internal List<Models.ContentBoardCard> DueSoon { get; private set; } = new();

    internal void SetGroups(List<Models.ContentBoardCard> unscheduled, List<Models.ContentBoardCard> dueSoon, bool preserveScroll)
    {
        Unscheduled = unscheduled;
        DueSoon = dueSoon;
        if (!preserveScroll) _dayTop = _unschedTop = _dueTop = 0;
        _hoverRect = Rectangle.Empty;
        Invalidate();
    }

    public event Action<long>? ChipClicked;

    public event Action<DateTime>? MoreClicked;

    public CalendarGridView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = UITheme.White;
        Cursor = Cursors.Default;
        Font = UITheme.FontAuthBody;
        Controls.AddRange([_dayBar, _unscheduledBar, _dueBar]);
        _dayBar.SetHostHovered(true);
        _dayBar.ScrollRequested += ScrollDay;
        _unscheduledBar.SetHostHovered(true);
        _dueBar.SetHostHovered(true);
        _unscheduledBar.ScrollRequested += offset => { _unschedTop = offset; Invalidate(); };
        _dueBar.ScrollRequested += offset => { _dueTop = offset; Invalidate(); };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var chip = _chipHits.FirstOrDefault(h => h.Rect.Contains(e.Location));
        var moreHit = _moreHits.FirstOrDefault(h => h.Rect.Contains(e.Location));
        bool more = moreHit != default;
        Cursor = chip != default || more ? Cursors.Hand : Cursors.Default;
        string tip = chip != default ? chip.Label : string.Empty;
        if (tip != _tipText) { _tipText = tip; _tip.SetToolTip(this, tip); }
        Rectangle hover = chip != default ? chip.Rect : more ? moreHit.Rect : Rectangle.Empty;
        if (hover != _hoverRect) { _hoverRect = hover; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Focus(); // để nhận cuộn chuột
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverRect != Rectangle.Empty) { _hoverRect = Rectangle.Empty; Invalidate(); }
    }

    private void ScrollDay(int offset)
    {
        _dayTop = offset;
        _hoverRect = Rectangle.Empty;
        _tip.SetToolTip(this, _tipText = string.Empty);
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (e.Y < Height - FooterHeight)
        {
            if (View == CalendarView.Day && _dayBar.Visible && e.Y >= _dayBar.Top)
            {
                ScrollDay(_dayTop - Math.Sign(e.Delta));
                if (e is HandledMouseEventArgs handled) handled.Handled = true;
            }
            return;
        }
        int step = -Math.Sign(e.Delta) * UnscheduledColumns;
        if (DueSoon.Count > 0 && e.Y >= Height - GroupHeight)
            _dueTop += step;
        else
            _unschedTop += step;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        var chip = _chipHits.FirstOrDefault(h => h.Rect.Contains(e.Location));
        if (chip != default)
        {
            ChipClicked?.Invoke(chip.ContentId);
            return;
        }

        var more = _moreHits.FirstOrDefault(h => h.Rect.Contains(e.Location));
        if (more != default) MoreClicked?.Invoke(more.Date);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(UITheme.White);
        _chipHits.Clear();
        _moreHits.Clear();
        _viewHeight = Math.Max(0, Height - FooterHeight);
        if (View != CalendarView.Day) _dayBar.Visible = false;
        _unschedTop = Math.Clamp(_unschedTop, 0, Math.Max(0, Unscheduled.Count - UnscheduledColumns));
        _dueTop = Math.Clamp(_dueTop, 0, Math.Max(0, DueSoon.Count - UnscheduledColumns));
        switch (View)
        {
            case CalendarView.Month: PaintMonth(g); break;
            case CalendarView.Week: PaintWeek(g); break;
            default: PaintDay(g); break;
        }

        PaintGroup(g, _viewHeight, Unscheduled, _unschedTop, _unscheduledBar, false);
        PaintGroup(g, Height - GroupHeight, DueSoon, _dueTop, _dueBar, true);
    }

    /// <summary>Chiều cao vùng vẽ lưới (trừ dải chưa xếp lịch).</summary>
    private int _viewHeight;

    // ---------- Month ----------

    private void PaintMonth(Graphics g)
    {
        int gridH = Math.Max(0, _viewHeight - HeaderH);
        using (var headBrush = new SolidBrush(UITheme.Neutral50))
            g.FillRectangle(headBrush, 0, 0, Width, HeaderH);
        for (int i = 0; i < 7; i++)
        {
            int x = Edge(Width, 7, i);
            var r = new Rectangle(x, 0, Edge(Width, 7, i + 1) - x, HeaderH);
            TextRenderer.DrawText(g, WeekdayNames[i], UITheme.FontAuthLabel, r, UITheme.Neutral600,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        List<DateTime> cells = CalendarDateLogic.MonthGrid(CursorDate.Year, CursorDate.Month);
        using var offBrush = new SolidBrush(UITheme.Neutral50);
        for (int i = 0; i < 42; i++)
        {
            int col = i % 7, row = i / 7;
            int x = Edge(Width, 7, col);
            int y = HeaderH + Edge(gridH, 6, row);
            int w = Edge(Width, 7, col + 1) - x;
            int h = HeaderH + Edge(gridH, 6, row + 1) - y;
            var cell = new Rectangle(x, y, w, h);
            DateTime date = cells[i];
            bool inMonth = date.Month == CursorDate.Month;
            if (!inMonth) g.FillRectangle(offBrush, cell);
            PaintDateNumber(g, date, new Rectangle(cell.X + CellPad, cell.Y + S(3), S(30), S(24)), inMonth);
            if (!inMonth) continue;
            var moreSlot = new Rectangle(cell.X + CellPad, cell.Y + S(3),
                Math.Max(1, cell.Width - CellPad * 2), S(24));
            PaintChips(g, Chips(date),
                new Rectangle(cell.X + CellPad, cell.Y + S(28), Math.Max(1, cell.Width - CellPad * 2),
                    Math.Max(0, cell.Height - S(30))),
                date, MaxChipsPerCell, moreSlot);
        }

        using var gridPen = new Pen(UITheme.Neutral200, 1f);
        g.DrawLine(gridPen, 0, HeaderH, Width, HeaderH);
        for (int c = 1; c < 7; c++)
        {
            int x = Edge(Width, 7, c);
            g.DrawLine(gridPen, x, HeaderH, x, _viewHeight);
        }
        for (int r = 1; r < 6; r++)
        {
            int y = HeaderH + Edge(gridH, 6, r);
            g.DrawLine(gridPen, 0, y, Width, y);
        }
    }

    // ---------- Week ----------

    private void PaintWeek(Graphics g)
    {
        List<DateTime> days = CalendarDateLogic.WeekDays(CursorDate);
        using var gridPen = new Pen(UITheme.Neutral200, 1f);
        using var headBrush = new SolidBrush(UITheme.Neutral50);
        using var todayBrush = new SolidBrush(UITheme.Neutral50);
        g.FillRectangle(headBrush, 0, 0, Width, HeaderH);

        for (int i = 0; i < 7; i++)
        {
            int x = Edge(Width, 7, i);
            int colW = Edge(Width, 7, i + 1) - x;
            DateTime date = days[i];
            TextRenderer.DrawText(g, WeekdayNames[i], UITheme.FontAuthLabel,
                new Rectangle(x, 0, colW, HeaderH), UITheme.Neutral600,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            var body = new Rectangle(x, HeaderH, colW, Math.Max(0, _viewHeight - HeaderH));
            if (date.Date == DateTime.Today && body.Height > 0) g.FillRectangle(todayBrush, body);
            PaintDateNumber(g, date,
                new Rectangle(x + CellPad, HeaderH + S(8), Math.Max(1, colW - CellPad * 2), S(24)), true);
            PaintChips(g, Chips(date),
                new Rectangle(x + CellPad, HeaderH + S(40), Math.Max(1, colW - CellPad * 2),
                    Math.Max(0, _viewHeight - (HeaderH + S(40)) - CellPad)),
                date, int.MaxValue);
        }

        g.DrawLine(gridPen, 0, HeaderH, Width, HeaderH);
        for (int c = 1; c < 7; c++)
        {
            int x = Edge(Width, 7, c);
            g.DrawLine(gridPen, x, HeaderH, x, _viewHeight);
        }
    }

    // ---------- Day ----------

    private void PaintDay(Graphics g)
    {
        DateTime date = CursorDate.Date;
        int x = CellPad;
        int y = S(10);
        TextRenderer.DrawText(g, WeekdayName(date), UITheme.FontAuthLabel,
            new Rectangle(x, y, Math.Max(1, Width - x * 2), S(20)), UITheme.Neutral600,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        y += S(22);
        PaintDateNumber(g, date, new Rectangle(x, y, S(220), S(26)), true);
        y += S(34);
        List<CalendarChip> chips = Chips(date);
        int listTop = y + S(26);
        int available = Math.Max(0, _viewHeight - S(8) - listTop);
        int stride = ChipH + S(6);
        int rows = (available + S(6)) / stride;
        int maxTop = Math.Max(0, chips.Count - rows);
        _dayTop = Math.Clamp(_dayTop, 0, maxTop);
        _dayBar.SetBounds(Width - S(16), listTop, S(14), available);
        _dayBar.UpdateMetrics(chips.Count, rows, _dayTop);
        string title = Ui.T("AllDay") + (maxTop > 0 ? Ui.T("ScrollForMore") : string.Empty);
        TextRenderer.DrawText(g, title, UITheme.FontAuthLabel,
            new Rectangle(x, y, Math.Max(1, Width - x * 2), S(20)), UITheme.Neutral600,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        y = listTop;

        using (var linePen = new Pen(UITheme.Neutral200, 1f))
            g.DrawLine(linePen, x, y - S(4), Math.Max(x, Width - x), y - S(4));

        int chipW = Math.Min(Math.Max(1, Width - x * 2 - (maxTop > 0 ? S(16) : 0)), S(560));
        for (int i = _dayTop; i < Math.Min(chips.Count, _dayTop + rows); i++)
        {
            var rect = new Rectangle(x, y, chipW, ChipH);
            PaintChip(g, chips[i], rect);
            y += stride;
        }

        if (chips.Count == 0)
            TextRenderer.DrawText(g, Ui.T("WorkspaceNoContentForThisDay"), UITheme.FontAuthBody,
                new Rectangle(x, y, Math.Max(1, Width - x * 2), S(26)), UITheme.Neutral600,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }

    /// <summary>Mỗi nhóm dưới lịch có một hàng thẻ và thanh cuộn riêng.</summary>
    private void PaintGroup(Graphics g, int top, List<Models.ContentBoardCard> cards, int offset,
        ThinScrollBarControl bar, bool due)
    {
        if (cards.Count == 0) { bar.Visible = false; return; }
        bar.SetBounds(Width - S(16), top + 1, S(14), GroupHeight - 2);
        bar.UpdateMetrics(cards.Count, UnscheduledColumns, offset);
        using (var linePen = new Pen(UITheme.Neutral200, 1f))
            g.DrawLine(linePen, 0, top, Width, top);
        string title = string.Format(Ui.T(due ? "CalendarDueSoon" : "CalendarGridView_Unscheduled"), cards.Count)
            + (cards.Count > UnscheduledColumns ? Ui.T("ScrollForMore") : string.Empty);
        TextRenderer.DrawText(g, title, UITheme.FontAuthLabel,
            new Rectangle(CellPad + S(4), top, Math.Max(1, Width - CellPad * 2), UnscheduledHeaderH), UITheme.Neutral600,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

        int cols = Math.Max(1, UnscheduledColumns);
        int gap = UnscheduledColGap;
        int availW = Math.Max(1, Width - CellPad * 2 - S(16));
        int cardW = Math.Max(S(80), (availW - gap * (cols - 1)) / cols);
        int y = top + UnscheduledHeaderH;
        int col = 0;
        foreach (var card in cards.Skip(offset).Take(cols))
        {
            int x = CellPad + S(4) + col++ * (cardW + gap);
            PaintGroupCard(g, card, new Rectangle(x, y, cardW, UnscheduledRowH), due);
        }
    }

    private void PaintGroupCard(Graphics g, Models.ContentBoardCard card, Rectangle rect, bool due)
    {
        bool hover = rect == _hoverRect;
        using (var path = UITheme.CreateRoundedRectanglePath(rect, S(8)))
        using (var fill = new SolidBrush(hover ? UITheme.Neutral100 : UITheme.Neutral50))
        using (var pen = new Pen(hover ? UITheme.Neutral300 : UITheme.Neutral200, 1f))
        {
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }

        // Chấm trạng thái monochrome + mã + tiêu đề, gọn trong một dòng.
        int dotD = S(6);
        int dotX = rect.X + S(12);
        var dotRect = new Rectangle(dotX, rect.Y + (rect.Height - dotD) / 2, dotD, dotD);
        using (var dotBrush = new SolidBrush(UITheme.GetStageMonochromeShade(card.Status)))
            g.FillEllipse(dotBrush, dotRect);

        int textLeft = dotRect.Right + S(8);
        int textRight = rect.Right - S(12);
        if (textLeft >= textRight) return;

        string code = due ? $"{card.Deadline?.ToString(Ui.DatePattern)} · {card.Code}" : card.Code ?? string.Empty;
        if (code.Length > 0)
        {
            int codeW = TextRenderer.MeasureText(code, UITheme.FontAuthLabel, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width + S(8);
            codeW = Math.Min(codeW, Math.Max(0, textRight - textLeft - S(36)));
            if (codeW > 0)
            {
                TextRenderer.DrawText(g, code, UITheme.FontAuthLabel,
                    new Rectangle(textLeft, rect.Y, codeW, rect.Height), UITheme.Neutral600,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                        | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                textLeft += codeW + S(8);
            }
        }

        if (textLeft < textRight)
        {
            TextRenderer.DrawText(g, card.Title, UITheme.FontAuthBody,
                new Rectangle(textLeft, rect.Y, textRight - textLeft, rect.Height), UITheme.AuthTextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                    | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        string tip = code + " · " + card.Title;
        _chipHits.Add((rect, card.ContentId, tip));
    }

    // ---------- Khối dùng chung ----------

    private List<CalendarChip> Chips(DateTime date) =>
        ChipsByDate.TryGetValue(date.Date, out List<CalendarChip>? list) ? list : new List<CalendarChip>();

    private void PaintDateNumber(Graphics g, DateTime date, Rectangle rect, bool inMonth)
    {
        if (date.Date == DateTime.Today)
        {
            int d = S(24);
            var circle = new Rectangle(rect.X, rect.Y + Math.Max(0, (rect.Height - d) / 2), d, d);
            using var path = UITheme.CreateRoundedRectanglePath(circle, d / 2);
            using var fill = new SolidBrush(UITheme.Black);
            g.FillPath(fill, path);
            TextRenderer.DrawText(g, date.Day.ToString(), UITheme.FontAuthLabel, circle, UITheme.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            return;
        }

        TextRenderer.DrawText(g, date.Day.ToString(), UITheme.FontAuthBody, rect,
            inMonth ? UITheme.Ink : UITheme.Neutral400,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }

    private void PaintChips(Graphics g, List<CalendarChip> chips, Rectangle area, DateTime date,
        int max = MaxChipsPerCell, Rectangle? moreSlot = null)
    {
        int y = area.Y;
        int shown = 0;
        for (int i = 0; i < chips.Count && shown < max; i++)
        {
            var rect = new Rectangle(area.X, y, area.Width, ChipH);
            bool hasMoreAfter = i + 1 < chips.Count;
            // Nếu đã có chỗ riêng cho link "+n nữa" (dòng ngày ở chế độ Tháng) thì chip không cần chừa chỗ đó nữa.
            int reserve = hasMoreAfter && moreSlot is null ? MoreH : 0;
            if (rect.Bottom + reserve > area.Bottom) break;
            PaintChip(g, chips[i], rect);
            y += ChipH + ChipGap;
            shown++;
        }

        if (chips.Count <= shown) return;

        string moreText = string.Format(Ui.T("CalendarGridView_More"), chips.Count - shown);
        int w = TextRenderer.MeasureText(moreText, UITheme.FontAuthLabel,
            Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width + S(10);
        if (moreSlot is { } slot)
        {
            var more = new Rectangle(slot.Right - w, slot.Y + Math.Max(0, (slot.Height - MoreH) / 2), w, MoreH);
            DrawMore(g, moreText, more, date);
        }
        else if (y + MoreH <= area.Bottom)
        {
            var more = new Rectangle(area.X, y, w, MoreH);
            DrawMore(g, moreText, more, date);
        }
    }

    private void DrawMore(Graphics g, string text, Rectangle rect, DateTime date)
    {
        bool hover = rect == _hoverRect;
        if (hover)
        {
            using var path = UITheme.CreateRoundedRectanglePath(rect, S(6));
            using var fill = new SolidBrush(UITheme.Neutral100);
            g.FillPath(fill, path);
        }
        TextRenderer.DrawText(g, text, UITheme.FontAuthLabel, rect,
            hover ? UITheme.AuthTextPrimary : UITheme.Neutral600,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        _moreHits.Add((rect, date));
    }

    private void PaintChip(Graphics g, CalendarChip chip, Rectangle rect)
    {
        Color bg = chip.IsOverdue ? UITheme.OverdueBg : rect == _hoverRect ? UITheme.Neutral100 : UITheme.White;
        Color border = chip.IsOverdue ? UITheme.Danger : UITheme.Neutral200;
        using (var path = UITheme.CreateRoundedRectanglePath(rect, S(6)))
        using (var fill = new SolidBrush(bg))
        using (var pen = new Pen(border, 1f))
        {
            if (chip.IsPublish) pen.DashStyle = DashStyle.Dash;
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }

        Color dot = chip.IsOverdue ? UITheme.Danger : UITheme.GetStageMonochromeShade(chip.Status);
        int d = S(8);
        var dotRect = new Rectangle(rect.X + S(8), rect.Y + (rect.Height - d) / 2, d, d);
        if (chip.IsPublish)
        {
            using var ring = new Pen(dot, 2f);
            g.DrawEllipse(ring, dotRect.X + 1, dotRect.Y + 1, Math.Max(1, d - 2), Math.Max(1, d - 2));
        }
        else
        {
            using var dotBrush = new SolidBrush(dot);
            g.FillEllipse(dotBrush, dotRect);
        }

        TextRenderer.DrawText(g, chip.Label, UITheme.FontAuthLabel,
            new Rectangle(rect.X + S(22), rect.Y, Math.Max(1, rect.Width - S(26)), rect.Height),
            chip.IsOverdue ? UITheme.Danger : UITheme.AuthTextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        _chipHits.Add((rect, chip.ContentId, chip.Label));
    }
}
