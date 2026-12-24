using System.Drawing.Drawing2D;
using CreatorFlow.Theme;
using CreatorFlow.Helpers;

namespace CreatorFlow.Controls;

/// <summary>
/// Sidebar đen: Logo, chọn Project, nhóm PROJECT / WORK / AI, mục cài đặt + trạng thái hệ thống ở đáy.
/// </summary>
public class SidebarControl : UserControl
{
    private const int ItemH = 42;
    private const int ItemStep = 44;
    private const int NavTopY = 160;
    private const int BottomReservedH = 114;

    private static readonly Color ObsidianBg = ColorTranslator.FromHtml("#0D0D10");
    private static readonly Color SurfaceCard = ColorTranslator.FromHtml("#16161B");
    private static readonly Color SurfaceCardHover = ColorTranslator.FromHtml("#1F1F26");
    private static readonly Color SurfaceBorder = ColorTranslator.FromHtml("#2A2A32");
    private static readonly Color SurfaceBorderHover = ColorTranslator.FromHtml("#3F3F4A");
    private static readonly Color ActiveItemBg = ColorTranslator.FromHtml("#1E1E24");
    private static readonly Color ActiveItemBorder = ColorTranslator.FromHtml("#32323C");
    private static readonly Color HoverItemBg = ColorTranslator.FromHtml("#16161C");
    private static readonly Color NavTextRest = ColorTranslator.FromHtml("#A3A3A3");
    private static readonly Color NavTextMuted = ColorTranslator.FromHtml("#737373");
    private static readonly Color NavTextDisabled = ColorTranslator.FromHtml("#4A4A52");
    private static readonly Color DividerLine = Color.FromArgb(24, 255, 255, 255);

    private int _navScrollOffset;
    private int _currentItemH = ItemH;
    private readonly List<int> _groupDividerYs = new();
    private System.Windows.Forms.Timer? _hoverTimer;
    private long _hoverAnimStartMs;

    public event EventHandler? ReviewQueueRequested;
    public event EventHandler? SummaryRequested;
    public event EventHandler? BoardRequested;
    public event EventHandler? ContentLibraryRequested;
    public event EventHandler? MyTasksRequested;
    public event EventHandler? IdeaBankRequested;
    public event EventHandler? AdminWorkspaceRequested;
    public event EventHandler? AdminReportsRequested;
    public event EventHandler? AdminPlansRequested;
    public event EventHandler? AdminStatisticsRequested;
    public event EventHandler? ReportsRequested;
    public event EventHandler? CalendarRequested;
    public event EventHandler? AiAssistantRequested;
    public event EventHandler? ProjectSettingsRequested;
    public event EventHandler? InvitationsRequested;

    public event EventHandler? ProjectSelectionRequested;
    private readonly Button _projectButton;
    private string? _projectName;
    public bool ProjectManagementEnabled { get; set; }
    public Point ProjectMenuScreenLocation => _projectButton.PointToScreen(new Point(0, _projectButton.Height + 4));
    public int ProjectMenuAnchorWidth => _projectButton.Width;
    public void ShowProjectMenu(ToolStripDropDown menu) => menu.Show(_projectButton, new Point(0, _projectButton.Height + 4));

    public bool ProjectActionsEnabled { get; set; }
    public bool ReviewActionsEnabled { get; set; }
    public int BacklogCount = 0;
    public int MyWorkCount = 0;
    private bool _isSystemAdmin;
    public int ReviewQueueCount = 0;

    /// <summary>Bật/tắt nhóm menu quản trị hệ thống theo quyền admin.</summary>
    public void SetSystemAdmin(bool value)
    {
        if (_isSystemAdmin == value) return;
        _isSystemAdmin = value;
        BuildNavItems();
        Invalidate();
    }

    private enum NavIcon { Summary, Board, Library, Ideas, Calendar, Chart, Check, Review, Sparkle, Gear, Shield, Flag }

    private sealed class NavItem
    {
        public string Title = "";           // Khóa điều hướng nội bộ (giữ nguyên cho SetActiveMenu & test)
        public string Label = "";           // Nhãn tiếng Việt hiển thị trên giao diện
        public NavIcon Icon;
        public int GroupIndex;
        public int Y;                       // Toạ độ Y (từ trên, hoặc khoảng cách từ đáy nếu AnchorBottom)
        public bool AnchorBottom;
        public bool AlwaysEnabled;          // true: bấm được cả khi chưa có Project (Board, Invitations)
        public bool IsActive;
        public bool IsHovered;
        public float HoverProgress;
        public float HoverStart;
        public Action? Action;
        public Func<int>? Badge;            // null: không badge; >0: số; <0: nhãn MỚI
    }

    private readonly List<NavItem> _items = new();
    private readonly List<(string Text, int Y)> _groups = new();

    public SidebarControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Left;
        Width = 260;
        BackColor = ObsidianBg;
        DoubleBuffered = true;
        BuildNavItems();
        _projectButton = new Button
        {
            Text = Ui.T("NoProjectSelected2"),
            Bounds = new Rectangle(14, 72, Width - 28, 62),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            FlatStyle = FlatStyle.Flat,
            BackColor = SurfaceCard,
            ForeColor = UITheme.White,
            AutoEllipsis = true,
            AccessibleName = Ui.T("SelectProject"),
            TabIndex = 0,
            Font = UITheme.FontAuthBodySemibold,
            Cursor = Cursors.Hand
        };
        UiTheme.StyleButton(_projectButton);
        _projectButton.BackColor = SurfaceCard;
        _projectButton.FlatAppearance.MouseOverBackColor = SurfaceCardHover;
        _projectButton.FlatAppearance.MouseDownBackColor = ActiveItemBg;
        _projectButton.Paint += (_, e) =>
        {
            bool hov = _projectButton.ClientRectangle.Contains(_projectButton.PointToClient(MousePosition));
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(ObsidianBg);
            using var path = UITheme.CreateRoundedRectanglePath(new Rectangle(0, 0, _projectButton.Width - 1, _projectButton.Height - 1), 10);
            using var fill = new SolidBrush(hov ? SurfaceCardHover : SurfaceCard);
            using var border = new Pen(hov ? SurfaceBorderHover : SurfaceBorder, 1f);
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);
            UIIcons.Workspace(e.Graphics, new Rectangle(14, 21, 20, 20), UITheme.White);
            TextRenderer.DrawText(e.Graphics, Ui.T("CurrentProjectHeading"), UITheme.FontMicro, new Rectangle(46, 11, _projectButton.Width - 76, 16), NavTextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(e.Graphics, _projectButton.Text, _projectButton.Font, new Rectangle(46, 28, _projectButton.Width - 76, 22), UITheme.White,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            UIIcons.Chevron(e.Graphics, new Rectangle(_projectButton.Width - 26, 25, 12, 12), ChevronDir.Down, NavTextRest);
            if (_projectButton.Focused && ShowFocusCues)
            {
                using var focusPen = new Pen(UITheme.White, 1.5f);
                using var focusPath = UITheme.CreateRoundedRectanglePath(new Rectangle(2, 2, _projectButton.Width - 5, _projectButton.Height - 5), 8);
                e.Graphics.DrawPath(focusPen, focusPath);
            }
        };
        _projectButton.Click += (_, _) => ProjectSelectionRequested?.Invoke(this, EventArgs.Empty);
        Controls.Add(_projectButton);
        Ui.Observe(this, () => SetProjectName(_projectName));
        Resize += (_, _) => { LayoutNavItems(); Invalidate(); };
        LayoutNavItems();
    }

    public void SetProjectName(string? name)
    {
        _projectName = name;
        _projectButton.Text = string.IsNullOrWhiteSpace(name) ? Ui.T("NoProjectSelected2") : name;
        _projectButton.AccessibleName = Ui.T("SelectProject3") + _projectButton.Text;
    }

    private void BuildNavItems()
    {
        _navScrollOffset = 0;
        _items.Clear();
        _groups.Clear();

        _groups.Add(("DỰ ÁN", 0));
        _items.Add(new NavItem { Title = "Summary", Label = "Tổng quan", Icon = NavIcon.Summary, GroupIndex = 0, AlwaysEnabled = true, Action = () => SummaryRequested?.Invoke(this, EventArgs.Empty) });
        _items.Add(new NavItem { Title = "Board", Label = "Bảng sản xuất", Icon = NavIcon.Board, GroupIndex = 0, IsActive = true, AlwaysEnabled = true, Action = () => BoardRequested?.Invoke(this, EventArgs.Empty) });
        _items.Add(new NavItem { Title = "Kho Content", Label = "Kho nội dung", Icon = NavIcon.Library, GroupIndex = 0, Action = () => ContentLibraryRequested?.Invoke(this, EventArgs.Empty) });
        _items.Add(new NavItem { Title = "Backlog", Label = "Ngân hàng ý tưởng", Icon = NavIcon.Ideas, GroupIndex = 0, Badge = () => BacklogCount, Action = () => IdeaBankRequested?.Invoke(this, EventArgs.Empty) });
        _items.Add(new NavItem { Title = "Calendar", Label = "Lịch xuất bản", Icon = NavIcon.Calendar, GroupIndex = 0, AlwaysEnabled = true, Action = () => CalendarRequested?.Invoke(this, EventArgs.Empty) });
        _items.Add(new NavItem { Title = "Reports", Label = "Báo cáo", Icon = NavIcon.Chart, GroupIndex = 0, Action = () => ReportsRequested?.Invoke(this, EventArgs.Empty) });

        _groups.Add(("CÔNG VIỆC", 0));
        _items.Add(new NavItem { Title = "My Tasks", Label = "Việc của tôi", Icon = NavIcon.Check, GroupIndex = 1, Badge = () => MyWorkCount, Action = () => MyTasksRequested?.Invoke(this, EventArgs.Empty) });
        _items.Add(new NavItem { Title = "Review Queue", Label = "Hàng đợi duyệt", Icon = NavIcon.Review, GroupIndex = 1, Badge = () => ReviewQueueCount, Action = () => ReviewQueueRequested?.Invoke(this, EventArgs.Empty) });

        _groups.Add(("TRỢ LÝ AI", 0));
        _items.Add(new NavItem { Title = "AI Assistant", Label = "Trợ lý AI", Icon = NavIcon.Sparkle, GroupIndex = 2, AlwaysEnabled = true, Action = () => AiAssistantRequested?.Invoke(this, EventArgs.Empty) });

        if (_isSystemAdmin)
        {
            _groups.Add(("QUẢN TRỊ", 0));
            _items.Add(new NavItem { Title = "Quản trị người dùng", Label = "Quản trị người dùng", Icon = NavIcon.Shield, GroupIndex = 3, AlwaysEnabled = true, Action = () => AdminWorkspaceRequested?.Invoke(this, EventArgs.Empty) });
            _items.Add(new NavItem { Title = "Báo cáo vi phạm", Label = "Báo cáo vi phạm", Icon = NavIcon.Flag, GroupIndex = 3, AlwaysEnabled = true, Action = () => AdminReportsRequested?.Invoke(this, EventArgs.Empty) });
            _items.Add(new NavItem { Title = "Gói dịch vụ", Label = "Gói dịch vụ", Icon = NavIcon.Gear, GroupIndex = 3, AlwaysEnabled = true, Action = () => AdminPlansRequested?.Invoke(this, EventArgs.Empty) });
            _items.Add(new NavItem { Title = "Thống kê hệ thống", Label = "Thống kê hệ thống", Icon = NavIcon.Chart, GroupIndex = 3, AlwaysEnabled = true, Action = () => AdminStatisticsRequested?.Invoke(this, EventArgs.Empty) });
        }

        // Neo đáy: Cài đặt dự án nằm phía trên dòng trạng thái (không bao giờ bị cắt)
        _items.Add(new NavItem { Title = "Project Settings", Label = "Cài đặt dự án", Icon = NavIcon.Gear, GroupIndex = -1, Y = 98, AnchorBottom = true, Action = () => ProjectSettingsRequested?.Invoke(this, EventArgs.Empty) });
        LayoutNavItems();
    }

    /// <summary>
    /// Phân bổ chiều cao cân đối theo chiều cao thực của Sidebar:
    /// khi màn hình cao sẽ tự giãn khoảng cách nhóm & chiều cao mục cho dàn đều, không để khoảng đen trống lớn phía dưới;
    /// khi cửa sổ thấp hoặc bật menu Admin sẽ giữ kích thước gọn và cho phép cuộn mượt.
    /// </summary>
    private int EffectiveNavTop => _projectButton is not null ? Math.Max(NavTopY, _projectButton.Bottom + 18) : NavTopY;

    private void LayoutNavItems()
    {
        _groupDividerYs.Clear();
        var topItems = _items.Where(item => !item.AnchorBottom).ToList();
        int groupCount = _groups.Count;
        if (groupCount == 0 || topItems.Count == 0) return;

        int navTop = EffectiveNavTop;
        int availH = Math.Max(200, Height - navTop - BottomReservedH);
        const int groupLabelH = 24;
        const int baseItemH = 42;
        const int baseItemGap = 4;
        const int baseGroupGap = 18;

        int minTotalH = groupCount * groupLabelH
            + topItems.Count * baseItemH
            + Math.Max(0, topItems.Count - groupCount) * baseItemGap
            + Math.Max(0, groupCount - 1) * baseGroupGap;

        int extra = Math.Max(0, availH - minTotalH);
        int slotCount = topItems.Count + Math.Max(1, groupCount - 1) * 2;
        int extraPerSlot = extra / Math.Max(1, slotCount);

        _currentItemH = baseItemH + Math.Min(6, extraPerSlot / 2);
        int itemGap = baseItemGap + Math.Min(12, extraPerSlot);
        int usedByItems = groupCount * groupLabelH
            + topItems.Count * _currentItemH
            + Math.Max(0, topItems.Count - groupCount) * itemGap;
        int remaining = Math.Max(0, availH - usedByItems);
        int groupGap = groupCount > 1
            ? Math.Clamp(remaining / groupCount, baseGroupGap, 76)
            : baseGroupGap;

        int y = navTop;
        for (int gIdx = 0; gIdx < groupCount; gIdx++)
        {
            if (gIdx > 0)
            {
                _groupDividerYs.Add(y - groupGap / 2);
            }
            _groups[gIdx] = (_groups[gIdx].Text, y);
            y += groupLabelH;

            bool firstInGroup = true;
            foreach (NavItem item in topItems)
            {
                if (item.GroupIndex != gIdx) continue;
                if (!firstInGroup) y += itemGap;
                item.Y = y;
                y += _currentItemH;
                firstInGroup = false;
            }
            y += groupGap;
        }

        int maxScroll = ComputeMaxScroll();
        _navScrollOffset = Math.Clamp(_navScrollOffset, 0, maxScroll);
    }

    private int ComputeMaxScroll()
    {
        int bottom = _items.Where(item => !item.AnchorBottom).Select(item => item.Y + _currentItemH).DefaultIfEmpty(0).Max();
        return Math.Max(0, bottom - Math.Max(EffectiveNavTop, Height - BottomReservedH));
    }

    private Rectangle GetItemRect(NavItem item)
    {
        int h = item.AnchorBottom ? ItemH : _currentItemH;
        int y = item.AnchorBottom ? Height - item.Y : item.Y - _navScrollOffset;
        return new Rectangle(12, y, Width - 24, h);
    }

    public void ScrollNavigation(int delta)
    {
        int max = ComputeMaxScroll();
        _navScrollOffset = Math.Clamp(_navScrollOffset - delta / 120 * ItemStep, 0, max);
        Invalidate();
    }

    private bool IsNavigationVisible(NavItem item) => item.AnchorBottom ||
        GetItemRect(item).Top >= EffectiveNavTop - 4 && GetItemRect(item).Bottom <= Height - BottomReservedH + 4;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool needsRepaint = false;
        bool anyHover = false;
        foreach (var item in _items)
        {
            bool hovered = IsNavigationVisible(item) && IsItemEnabled(item) && GetItemRect(item).Contains(e.Location);
            anyHover |= hovered && item.Action != null;
            if (item.IsHovered != hovered) { item.IsHovered = hovered; needsRepaint = true; }
        }
        Cursor = anyHover ? Cursors.Hand : Cursors.Default;
        if (needsRepaint) StartHoverAnimation();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        bool anyChanged = false;
        foreach (var item in _items)
        {
            if (item.IsHovered) { item.IsHovered = false; anyChanged = true; }
        }
        Cursor = Cursors.Default;
        if (anyChanged) StartHoverAnimation();
    }

    private void StartHoverAnimation()
    {
        if (!SystemInformation.UIEffectsEnabled)
        {
            _hoverTimer?.Stop();
            foreach (var item in _items) item.HoverProgress = item.IsHovered ? 1f : 0f;
            Invalidate();
            return;
        }

        foreach (var item in _items) item.HoverStart = item.HoverProgress;
        _hoverAnimStartMs = Environment.TickCount64;
        if (_hoverTimer is null)
        {
            _hoverTimer = new System.Windows.Forms.Timer { Interval = 15 };
            _hoverTimer.Tick += (_, _) =>
            {
                double t = Math.Clamp((Environment.TickCount64 - _hoverAnimStartMs) / 120.0, 0.0, 1.0);
                float ease = (float)(1.0 - Math.Pow(1.0 - t, 3.0));
                foreach (var item in _items)
                {
                    float target = item.IsHovered ? 1f : 0f;
                    item.HoverProgress = item.HoverStart + (target - item.HoverStart) * ease;
                }
                Invalidate();
                if (t >= 1.0) _hoverTimer.Stop();
            };
        }
        _hoverTimer.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hoverTimer?.Stop();
            _hoverTimer?.Dispose();
        }
        base.Dispose(disposing);
    }

    private static Color LerpColor(Color a, Color b, float t) => Color.FromArgb(
        (int)Math.Round(a.A + (b.A - a.A) * t),
        (int)Math.Round(a.R + (b.R - a.R) * t),
        (int)Math.Round(a.G + (b.G - a.G) * t),
        (int)Math.Round(a.B + (b.B - a.B) * t));

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        foreach (var item in _items)
        {
            if (IsNavigationVisible(item) && IsItemEnabled(item) && GetItemRect(item).Contains(e.Location))
            { item.Action?.Invoke(); break; }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(ObsidianBg);

        // Viền mảnh phải phân tách tinh tế với nội dung sáng
        using (var edgePen = new Pen(ColorTranslator.FromHtml("#1F1F24"), 1f))
            g.DrawLine(edgePen, Width - 1, 0, Width - 1, Height);

        const TextFormatFlags tf = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

        // 1. Logo
        UIIcons.LogoMark(g, new Rectangle(18, 22, 28, 28), UITheme.White, ObsidianBg);
        using (var brandFont = new Font("Segoe UI", 13F, FontStyle.Bold))
            TextRenderer.DrawText(g, "CreatorFlow", brandFont, new Rectangle(56, 20, Width - 70, 32), UITheme.White, tf);

        // 2. Đường kẻ mảnh phân tách các nhóm điều hướng
        int navTop = EffectiveNavTop;
        using (var groupDivPen = new Pen(DividerLine, 1f))
        {
            foreach (int divY in _groupDividerYs)
            {
                int sy = divY - _navScrollOffset;
                if (sy >= navTop && sy <= Height - BottomReservedH)
                    g.DrawLine(groupDivPen, 16, sy, Width - 16, sy);
            }
        }

        // 3. Nhãn nhóm
        foreach (var (text, y) in _groups)
        {
            int sy = y - _navScrollOffset;
            if (sy >= navTop - 4 && sy + 20 <= Height - BottomReservedH + 4)
                TextRenderer.DrawText(g, Ui.Label(text), UITheme.FontMicro, new Rectangle(20, sy, Width - 40, 20), NavTextMuted, tf);
        }

        // 4. Đường kẻ trên vùng đáy
        int dividerY = Height - BottomReservedH + 6;
        using (var divPen = new Pen(DividerLine, 1f))
            g.DrawLine(divPen, 16, dividerY, Width - 16, dividerY);

        // 5. Nav items (đồng bộ Monochrome Obsidian + chuyển màu hover 120ms ease-out)
        foreach (var item in _items)
        {
            if (!IsNavigationVisible(item)) continue;
            var rect = GetItemRect(item);
            bool enabled = IsItemEnabled(item);
            float hp = enabled ? Math.Clamp(item.HoverProgress, 0f, 1f) : 0f;

            if (item.IsActive)
            {
                using var bg = new SolidBrush(ActiveItemBg);
                using var border = new Pen(ActiveItemBorder, 1f);
                using var path = UITheme.CreateRoundedRectanglePath(new Rectangle(rect.X, rect.Y, rect.Width - 1, rect.Height - 1), 8);
                g.FillPath(bg, path);
                g.DrawPath(border, path);

                using var bar = new SolidBrush(UITheme.White);
                using var barPath = UITheme.CreateRoundedRectanglePath(new Rectangle(rect.X + 1, rect.Y + 9, 3, rect.Height - 18), 2);
                g.FillPath(bar, barPath);
            }
            else if (hp > 0.01f)
            {
                Color hovBg = LerpColor(ObsidianBg, HoverItemBg, hp);
                using var bg = new SolidBrush(hovBg);
                using var path = UITheme.CreateRoundedRectanglePath(rect, 8);
                g.FillPath(bg, path);
            }

            Color fg = !enabled ? NavTextDisabled :
                item.IsActive ? UITheme.White : LerpColor(NavTextRest, UITheme.White, hp);
            var iconRect = new Rectangle(rect.X + 14, rect.Y + (rect.Height - 20) / 2, 20, 20);
            DrawNavIcon(g, item.Icon, iconRect, fg);

            var font = item.IsActive ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;
            string displayLabel = string.IsNullOrEmpty(item.Label) ? item.Title : item.Label;
            TextRenderer.DrawText(g, Ui.Label(displayLabel), font, new Rectangle(rect.X + 46, rect.Y, rect.Width - 96, rect.Height), fg, tf);

            int badge = ProjectActionsEnabled ? item.Badge?.Invoke() ?? 0 : 0;
            if (badge > 0)
            {
                string t = badge.ToString();
                int bw = Math.Max(26, TextRenderer.MeasureText(t, UITheme.FontMicro).Width + 14);
                var br = new Rectangle(rect.Right - 12 - bw, rect.Y + (rect.Height - 22) / 2, bw, 22);
                using var bb = new SolidBrush(SurfaceBorder);
                using var bp = UITheme.CreateRoundedRectanglePath(br, 6);
                g.FillPath(bb, bp);
                TextRenderer.DrawText(g, t, UITheme.FontMicro, br, UITheme.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            else if (badge < 0)
            {
                var br = new Rectangle(rect.Right - 12 - 40, rect.Y + (rect.Height - 22) / 2, 40, 22);
                using var bb = new SolidBrush(UITheme.Neutral200);
                using var bp = UITheme.CreateRoundedRectanglePath(br, 6);
                g.FillPath(bb, bp);
                TextRenderer.DrawText(g, Ui.T("NewHeading"), UITheme.FontMicro, br, UITheme.Black,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        // 6. Trạng thái hệ thống (căn gọn phía trên đáy 16px, không bao giờ bị cắt)
        int statusY = Height - 42;
        using (var dotBrush = new SolidBrush(UITheme.Success))
            g.FillEllipse(dotBrush, 22, statusY + 8, 8, 8);
        TextRenderer.DrawText(g, Ui.T("Active2"), UITheme.FontAuthLabel, new Rectangle(38, statusY, 136, 24), NavTextRest, tf);
        TextRenderer.DrawText(g, "v2.4.0", UITheme.FontAuthError, new Rectangle(Width - 18 - 54, statusY, 54, 24), NavTextMuted,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    private static void DrawNavIcon(Graphics g, NavIcon icon, Rectangle r, Color c)
    {
        switch (icon)
        {
            case NavIcon.Summary: UIIcons.Summary(g, r, c); break;
            case NavIcon.Board: UIIcons.Board(g, r, c); break;
            case NavIcon.Library: UIIcons.Folder(g, r, c); break;
            case NavIcon.Ideas: UIIcons.Lightbulb(g, r, c); break;
            case NavIcon.Calendar: UIIcons.Calendar(g, r, c); break;
            case NavIcon.Chart: UIIcons.Chart(g, r, c); break;
            case NavIcon.Check: UIIcons.CheckCircle(g, r, c); break;
            case NavIcon.Review: UIIcons.ReviewQueue(g, r, c); break;
            case NavIcon.Sparkle: UIIcons.Sparkle(g, r, c); break;
            case NavIcon.Gear: UIIcons.Gear(g, r, c); break;
            case NavIcon.Shield: UIIcons.Shield(g, r, c); break;
            case NavIcon.Flag: UIIcons.Flag(g, r, c); break;
        }
    }

    /// <summary>Mục AlwaysEnabled thao tác được cả khi chưa có project, các mục khác cần project.</summary>
    private bool IsItemEnabled(NavItem item) => item.Icon == NavIcon.Review
        ? ProjectActionsEnabled && ReviewActionsEnabled
        : ProjectActionsEnabled || item.AlwaysEnabled || ProjectManagementEnabled && item.Icon == NavIcon.Gear;

    /// <summary>Tên mục đang được đánh dấu (null nếu chưa có).</summary>
    public string? ActiveMenu => _items.FirstOrDefault(item => item.IsActive)?.Title;

    /// <summary>Đánh dấu mục đang mở (BoardForm gọi khi chuyển màn hình).</summary>
    public void SetActiveMenu(string title)
    {
        foreach (NavItem item in _items) item.IsActive = item.Title == title;
        Invalidate();
    }
}
