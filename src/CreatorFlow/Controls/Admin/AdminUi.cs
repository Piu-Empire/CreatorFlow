using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Helpers;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls.Admin;

internal static class AdminLayout
{
    public static int S(Control control, int value) => (int)Math.Round(value * control.DeviceDpi / 96f);

    public static int MeasureLine(string text, Font font) =>
        TextRenderer.MeasureText(text, font, Size.Empty,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Height + 2;

    public static int MeasureWrapped(string text, Font font, int width)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        return TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), 0),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
    }

    public static int MeasureTextWidth(string text, Font font) =>
        TextRenderer.MeasureText(text, font, Size.Empty,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;

    /// <summary>Khung nội dung chuẩn: lề 32px hai bên, tối đa 1440px, căn giữa ngang.</summary>
    public static Rectangle ContentBounds(Control control, int top, int scrollY)
    {
        int marginX = S(control, 32);
        int contentW = Math.Max(S(control, 280), Math.Min(S(control, 1440), control.ClientSize.Width - marginX * 2));
        int left = marginX + Math.Max(0, (control.ClientSize.Width - marginX * 2 - contentW) / 2);
        return new Rectangle(left, top + scrollY, contentW, 0);
    }
}

/// <summary>Card trắng bo 12px viền #E5E5E5, clip con theo góc bo (Monochrome Editorial).</summary>
internal sealed class AdminCardPanel : Panel
{
    public AdminCardPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = UITheme.White;
        DpiChangedAfterParent += (_, _) => { ClipChildren(); Invalidate(); };
    }

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        ClipChildren();
    }

    public void ClipChildren()
    {
        if (Width <= 4 || Height <= 4) return;
        int radius = Math.Max(2, S(12) - 2);
        var inner = new Rectangle(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
        foreach (Control child in Controls)
        {
            if (child.Width <= 2 || child.Height <= 2)
            {
                child.Region = null;
                continue;
            }
            Region? old = child.Region;
            var rect = new Rectangle(inner.X - child.Left, inner.Y - child.Top, inner.Width, inner.Height);
            using var path = UITheme.CreateRoundedRectanglePath(rect, radius);
            child.Region = new Region(path);
            old?.Dispose();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 4 || Height <= 4) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? UITheme.Neutral50);
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UITheme.CreateRoundedRectanglePath(rect, S(12));
        using var fill = new SolidBrush(UITheme.White);
        using var pen = new Pen(UITheme.Neutral200, 1f);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
    }
}

/// <summary>Footer trong card: nền Neutral50, đường kẻ trên 1px #E5E5E5.</summary>
internal sealed class AdminFooterPanel : Panel
{
    public AdminFooterPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = UITheme.Neutral50;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(BackColor);
        using var pen = new Pen(UITheme.Neutral200, 1f);
        g.DrawLine(pen, 0, 0, Width, 0);
    }
}

/// <summary>Trạng thái Rỗng/Lỗi/Đang tải nằm trong lòng card.</summary>
internal sealed class AdminStatePanel : Panel
{
    private readonly Label _title = new();
    private readonly Label _sub = new();
    private readonly SettingsActionButton _button = new();

    public event EventHandler? ActionClicked;

    public AdminStatePanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = UITheme.White;
        Visible = false;

        _title.AutoSize = false;
        _title.Font = UITheme.FontAuthBodySemibold;
        _title.ForeColor = UITheme.AuthTextPrimary;
        _title.BackColor = UITheme.White;
        _title.TextAlign = ContentAlignment.MiddleCenter;
        _title.UseMnemonic = false;

        _sub.AutoSize = false;
        _sub.Font = UITheme.FontAuthBody;
        _sub.ForeColor = UITheme.Neutral600;
        _sub.BackColor = UITheme.White;
        _sub.TextAlign = ContentAlignment.MiddleCenter;
        _sub.UseMnemonic = false;

        _button.Kind = SettingsButtonKind.Secondary;
        _button.Height = 40;
        _button.UseMnemonic = false;
        _button.Visible = false;
        _button.Click += (_, _) => ActionClicked?.Invoke(this, EventArgs.Empty);

        Controls.Add(_title);
        Controls.Add(_sub);
        Controls.Add(_button);

        Resize += (_, _) => ArrangeNow();
        VisibleChanged += (_, _) => { if (Visible) ArrangeNow(); };
        DpiChangedAfterParent += (_, _) => ArrangeNow();
    }

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    public void ShowState(string title, string sub, string? buttonText, bool danger = false)
    {
        _title.Text = title ?? string.Empty;
        _sub.Text = sub ?? string.Empty;
        _sub.ForeColor = danger ? UITheme.Danger : UITheme.Neutral600;
        bool hasButton = !string.IsNullOrWhiteSpace(buttonText);
        _button.Visible = hasButton;
        if (hasButton) _button.Text = buttonText!;
        _title.Visible = !string.IsNullOrWhiteSpace(_title.Text);
        _sub.Visible = !string.IsNullOrWhiteSpace(_sub.Text);
        Visible = true;
        BringToFront();
        ArrangeNow();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(UITheme.White);
    }

    public void ArrangeNow()
    {
        if (Width <= 0 || Height <= 0) return;

        int padX = S(24);
        int innerW = Math.Max(S(60), Width - padX * 2);
        int titleH = _title.Visible
            ? Math.Max(S(24), AdminLayout.MeasureLine(_title.Text, _title.Font))
            : 0;
        int subW = Math.Min(innerW, S(480));
        int subH = _sub.Visible
            ? Math.Max(S(20), AdminLayout.MeasureWrapped(_sub.Text, _sub.Font, subW))
            : 0;
        int btnH = _button.Visible ? S(40) : 0;
        int gap1 = titleH > 0 && subH > 0 ? S(8) : 0;
        int gap2 = btnH > 0 ? S(16) : 0;
        int totalH = titleH + gap1 + subH + gap2 + btnH;
        int top = Math.Max(S(16), (Height - totalH) / 2);

        _title.SetBounds(padX, top, innerW, titleH);
        int y = top + titleH + gap1;
        if (subH > 0)
        {
            _sub.SetBounds(padX + (innerW - subW) / 2, y, subW, subH);
            y += subH + gap2;
        }
        else
        {
            _sub.SetBounds(padX, y, innerW, 0);
            y += gap2;
        }
        if (btnH > 0)
        {
            int btnW = Math.Max(S(124), _button.PreferredWidth);
            _button.SetBounds(padX + (innerW - btnW) / 2, y, btnW, btnH);
        }
    }
}

/// <summary>Ô tìm kiếm chuẩn Monochrome: icon kính lúp, nút xóa nhanh, viền chuyển sắc 120ms.</summary>
internal sealed class AdminSearchField : Panel
{
    private readonly TextBox _box = new();
    private bool _hovered;
    private bool _clearHovered;
    private bool _focused;
    private Color _currentBorder = UITheme.Neutral300;
    private Color _targetBorder = UITheme.Neutral300;

    public event EventHandler? QueryChanged;
    public event EventHandler? SearchSubmitted;

    public string QueryText => _box.Text.Trim();

    public string PlaceholderText
    {
        get => _box.PlaceholderText;
        set => _box.PlaceholderText = value;
    }

    public string InputAccessibleName
    {
        get => _box.AccessibleName ?? string.Empty;
        set => _box.AccessibleName = value;
    }

    public void Clear()
    {
        if (_box.Text.Length == 0) return;
        _box.Clear();
        LayoutInput();
        Invalidate();
    }

    public void FocusInput()
    {
        if (_box.CanFocus) _box.Focus();
    }

    public AdminSearchField()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = UITheme.Neutral50;
        Cursor = Cursors.IBeam;
        TabStop = false;

        _box.BorderStyle = BorderStyle.None;
        _box.BackColor = UITheme.White;
        _box.ForeColor = UITheme.AuthTextPrimary;
        _box.Font = UITheme.FontAuthBody;
        _box.TextChanged += (_, e) =>
        {
            LayoutInput();
            Invalidate();
            QueryChanged?.Invoke(this, e);
        };
        _box.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            SearchSubmitted?.Invoke(this, EventArgs.Empty);
        };
        _box.MouseEnter += (_, _) => SetHover(true);
        _box.MouseLeave += (_, _) => CheckHoverLeave();
        _box.GotFocus += (_, _) => { _focused = true; TransitionVisual(true); };
        _box.LostFocus += (_, _) => { _focused = false; TransitionVisual(true); };
        Controls.Add(_box);

        MouseEnter += (_, _) => SetHover(true);
        MouseLeave += (_, _) =>
        {
            if (_clearHovered) { _clearHovered = false; Invalidate(); }
            CheckHoverLeave();
        };
        HandleCreated += (_, _) => { LayoutInput(); TransitionVisual(false); };
        DpiChangedAfterParent += (_, _) => { LayoutInput(); Invalidate(); };
    }

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    private bool StrongFocus => Enabled && _focused;
    private bool HasText => _box.Text.Length > 0;

    private Rectangle ClearButtonBounds
    {
        get
        {
            int sz = S(22);
            return new Rectangle(Width - S(10) - sz, (Height - sz) / 2, sz, sz);
        }
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        if (_box.Enabled != Enabled) _box.Enabled = Enabled;
        TransitionVisual(false);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool hitClear = HasText && Enabled && ClearButtonBounds.Contains(e.Location);
        Cursor = hitClear ? Cursors.Hand : Cursors.IBeam;
        if (hitClear != _clearHovered)
        {
            _clearHovered = hitClear;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || !Enabled) return;
        if (HasText && ClearButtonBounds.Contains(e.Location))
        {
            _clearHovered = false;
            Cursor = Cursors.IBeam;
            Clear();
            if (_box.CanFocus) _box.Focus();
            return;
        }
        if (_box.CanFocus) _box.Focus();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        LayoutInput();
        Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        LayoutInput();
    }

    private void LayoutInput()
    {
        if (Width <= 0 || Height <= 0) return;
        int padX = S(14);
        int iconSz = S(17);
        int textLeft = padX + iconSz + S(10);
        int rightReserve = HasText ? S(36) : S(12);
        int textH = _box.PreferredHeight;
        int textW = Math.Max(S(20), Width - textLeft - rightReserve);
        _box.SetBounds(textLeft, Math.Max(2, (Height - textH) / 2), textW, textH);
    }

    private void SetHover(bool value)
    {
        if (_hovered == value) return;
        _hovered = value;
        TransitionVisual(true);
    }

    private void CheckHoverLeave()
    {
        if (IsDisposed) return;
        bool inside = IsHandleCreated && ClientRectangle.Contains(PointToClient(Cursor.Position));
        if (!inside) SetHover(false);
    }

    private Color ResolveBorder()
    {
        if (!Enabled) return UITheme.Neutral200;
        if (StrongFocus) return UITheme.Neutral900;
        if (_hovered) return UITheme.Neutral400;
        return UITheme.Neutral300;
    }

    private void TransitionVisual(bool animate)
    {
        Color next = ResolveBorder();
        if (next.ToArgb() == _targetBorder.ToArgb())
        {
            Invalidate();
            return;
        }
        Color from = _currentBorder;
        _targetBorder = next;
        if (!animate || !IsHandleCreated)
        {
            _currentBorder = _targetBorder;
            Invalidate();
            return;
        }
        UiTheme.AnimateColor(this, from, next, c =>
        {
            _currentBorder = c;
            Invalidate();
        }, 120);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 2 || Height <= 2) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Parent?.BackColor ?? UITheme.Neutral50);

        float scale = DeviceDpi / 96f;
        bool strong = StrongFocus;
        float stroke = Math.Max(1f, (strong ? 1.5f : 1f) * scale);
        int inset = strong ? 2 : 1;
        int radius = Math.Max(1, S(8));
        var rect = new Rectangle(inset, inset,
            Math.Max(1, Width - inset * 2 - 1), Math.Max(1, Height - inset * 2 - 1));
        using (var path = UITheme.CreateRoundedRectanglePath(rect, radius))
        using (var fill = new SolidBrush(Enabled ? UITheme.White : UITheme.Neutral100))
        using (var pen = new Pen(Enabled ? _currentBorder : UITheme.Neutral200, stroke))
        {
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }

        int padX = S(14);
        int iconSz = S(17);
        UIIcons.Search(g, new Rectangle(padX, (Height - iconSz) / 2, iconSz, iconSz),
            Enabled ? UITheme.Neutral400 : UITheme.Neutral300, 1.8f);

        if (HasText && Enabled)
        {
            Rectangle clearRect = ClearButtonBounds;
            if (_clearHovered)
            {
                using var hoverBrush = new SolidBrush(UITheme.Neutral100);
                g.FillEllipse(hoverBrush, clearRect);
            }
            int crossSz = S(12);
            var crossRect = new Rectangle(
                clearRect.X + (clearRect.Width - crossSz) / 2,
                clearRect.Y + (clearRect.Height - crossSz) / 2,
                crossSz, crossSz);
            UIIcons.Close(g, crossRect, _clearHovered ? UITheme.AuthTextPrimary : UITheme.Neutral400, 1.6f);
        }
    }
}

/// <summary>Pill đơn sắc nhỏ (nhãn System Admin cạnh tiêu đề).</summary>
internal sealed class AdminTagLabel : Control
{
    public AdminTagLabel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        Font = UITheme.FontAuthLabel;
        ForeColor = UITheme.Neutral600;
        BackColor = UITheme.Neutral50;
        TabStop = false;
    }

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    public int PreferredWidth =>
        AdminLayout.MeasureTextWidth(Text, Font) + S(20);

    public int PreferredHeight => S(24);

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 2 || Height <= 2) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? UITheme.Neutral50);
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UITheme.CreateRoundedRectanglePath(rect, Height / 2);
        using var fill = new SolidBrush(UITheme.Neutral100);
        using var pen = new Pen(UITheme.Neutral200, 1f);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
        TextRenderer.DrawText(g, Text, Font, rect, ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Thẻ KPI Monochrome Editorial: tiêu đề nhỏ, giá trị lớn, mô tả phụ xuống dòng.</summary>
internal sealed class AdminStatCard : Control
{
    public AdminStatCard()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = UITheme.Neutral50;
        AccessibleRole = AccessibleRole.StaticText;
    }

    public string Title { get; set; } = string.Empty;
    public string Value { get; set; } = "—";
    public string Subtitle { get; set; } = string.Empty;

    public void SetData(string value, string subtitle)
    {
        Value = value ?? "—";
        Subtitle = subtitle ?? string.Empty;
        Invalidate();
    }

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    public int PreferredHeightForWidth(int width)
    {
        int padX = S(18);
        int padY = S(16);
        int innerW = Math.Max(S(60), width - padX * 2);
        int titleH = Math.Max(S(16), AdminLayout.MeasureLine("Ag", UITheme.FontAuthLabel));
        int valueH = Math.Max(S(36), AdminLayout.MeasureLine("Ag", UITheme.FontAuthTitle));
        int subH = string.IsNullOrEmpty(Subtitle) ? 0 : AdminLayout.MeasureWrapped(Subtitle, UITheme.FontAuthError, innerW);
        return padY + titleH + S(6) + valueH + S(6) + Math.Max(S(16), subH) + padY;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 4 || Height <= 4) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Parent?.BackColor ?? UITheme.Neutral50);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = UITheme.CreateRoundedRectanglePath(rect, S(12)))
        using (var fill = new SolidBrush(UITheme.White))
        using (var pen = new Pen(UITheme.Neutral200, 1f))
        {
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }

        int padX = S(18);
        int padY = S(16);
        int innerW = Math.Max(S(40), Width - padX * 2);
        int y = padY;

        int titleH = Math.Max(S(16), AdminLayout.MeasureLine(Title, UITheme.FontAuthLabel));
        TextRenderer.DrawText(g, Title, UITheme.FontAuthLabel,
            new Rectangle(padX, y, innerW, titleH), UITheme.Neutral600,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        y += titleH + S(6);

        int valueH = Math.Max(S(36), AdminLayout.MeasureLine(Value, UITheme.FontAuthTitle));
        TextRenderer.DrawText(g, Value, UITheme.FontAuthTitle,
            new Rectangle(padX, y, innerW, valueH), UITheme.AuthTextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        y += valueH + S(6);

        if (!string.IsNullOrEmpty(Subtitle))
        {
            int subH = Math.Max(0, Height - padY - y);
            if (subH > 0)
            {
                TextRenderer.DrawText(g, Subtitle, UITheme.FontAuthError,
                    new Rectangle(padX, y, innerW, subH), UITheme.Neutral600,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak |
                    TextFormatFlags.NoPrefix);
            }
        }
    }
}

internal enum AdminCellKind
{
    Text,
    Muted,
    Strong,
    Danger,
    Badge,
    BadgeStrong,
    BadgeMuted,
    BadgeDanger,
    Action,
    ActionDisabled,
}

internal readonly record struct AdminTableColumn(string Header, int Weight, bool RightAlign = false);

internal sealed class AdminTableRow
{
    public string[] Cells { get; }
    public AdminCellKind[] Kinds { get; }
    public string?[]? Tooltips { get; }
    public bool Emphasized { get; init; }

    public AdminTableRow(string[] cells, AdminCellKind[]? kinds = null, string?[]? tooltips = null)
    {
        Cells = cells;
        Kinds = new AdminCellKind[cells.Length];
        if (kinds is not null)
        {
            for (int i = 0; i < Kinds.Length && i < kinds.Length; i++) Kinds[i] = kinds[i];
        }
        Tooltips = tooltips;
    }
}

/// <summary>
/// Bảng dữ liệu GDI+ đơn sắc dùng chung cho nhóm Admin: header 42px nền #FAFAFA,
/// dòng 52px, hover #FAFAFA, chọn #F5F5F5 + vạch đen 3px, cuộn mảnh, tooltip, bàn phím.
/// </summary>
internal sealed class AdminTable : Control
{
    private readonly ToolTip _toolTip = new();
    private readonly List<AdminTableColumn> _columns = new();
    private readonly List<AdminTableRow> _rows = new();
    private int _selectedIndex = -1;
    private int _hoverIndex = -1;
    private int _hoverColumn = -1;
    private int _scrollY;
    private bool _draggingThumb;
    private int _dragStartMouseY;
    private int _dragStartScrollY;
    private bool _thumbHovered;
    private string _activeTip = string.Empty;

    public event Action<int, int>? CellClicked;
    public event Action<int>? RowActivated;
    public event Action? SelectionChanged;

    public bool AutoSelectFirstRow { get; set; }

    public int SelectedIndex => _selectedIndex;

    public AdminTableRow? SelectedRow =>
        _selectedIndex >= 0 && _selectedIndex < _rows.Count ? _rows[_selectedIndex] : null;

    public AdminTable(string accessibleName)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.Selectable, true);
        DoubleBuffered = true;
        TabStop = true;
        BackColor = UITheme.White;
        Font = UITheme.FontAuthBody;
        AccessibleRole = AccessibleRole.Table;
        AccessibleName = accessibleName;
        AccessibleDescription = Ui.T("WorkspaceUseTheArrowKeysHomeEndPage");
        DpiChangedAfterParent += (_, _) => { ClampScroll(); Invalidate(); };
    }

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);
    private int HeaderHeight => S(42);
    private int RowHeight => S(52);
    private int ScrollBarGutter => S(12);
    private int TotalContentHeight => _rows.Count * RowHeight;
    private int ViewportHeight => Math.Max(0, Height - HeaderHeight);
    private int MaxScrollY => Math.Max(0, TotalContentHeight - ViewportHeight);

    public void SetColumns(IReadOnlyList<AdminTableColumn> columns)
    {
        _columns.Clear();
        _columns.AddRange(columns);
        Invalidate();
    }

    public void SetRows(IReadOnlyList<AdminTableRow> rows, int preferredSelection = -2)
    {
        _rows.Clear();
        _rows.AddRange(rows);
        _hoverIndex = -1;
        _hoverColumn = -1;
        _activeTip = string.Empty;
        _toolTip.SetToolTip(this, null);

        int next;
        if (preferredSelection == -2)
            next = AutoSelectFirstRow && _rows.Count > 0 ? 0 : -1;
        else
            next = preferredSelection >= 0 && preferredSelection < _rows.Count ? preferredSelection : -1;

        bool changed = next != _selectedIndex;
        _selectedIndex = next;
        ClampScroll();
        if (_selectedIndex >= 0) EnsureIndexVisible(_selectedIndex);
        Invalidate();
        if (changed) SelectionChanged?.Invoke();
    }

    public void SelectRow(int index)
    {
        int next = index >= 0 && index < _rows.Count ? index : -1;
        if (next == _selectedIndex) return;
        _selectedIndex = next;
        if (_selectedIndex >= 0) EnsureIndexVisible(_selectedIndex);
        Invalidate();
        SelectionChanged?.Invoke();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _toolTip.Dispose();
        base.Dispose(disposing);
    }

    protected override bool IsInputKey(Keys keyData)
    {
        Keys key = keyData & Keys.KeyCode;
        if (key is Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Enter)
            return true;
        return base.IsInputKey(keyData);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ClampScroll();
        Invalidate();
    }

    private void ClampScroll() => _scrollY = Math.Clamp(_scrollY, 0, MaxScrollY);

    private void EnsureIndexVisible(int index)
    {
        if (index < 0 || index >= _rows.Count || ViewportHeight <= 0) return;
        int rowTop = index * RowHeight;
        int rowBottom = rowTop + RowHeight;
        if (rowTop < _scrollY) _scrollY = rowTop;
        else if (rowBottom > _scrollY + ViewportHeight) _scrollY = rowBottom - ViewportHeight;
        ClampScroll();
    }

    private Rectangle GetThumbBounds()
    {
        if (MaxScrollY <= 0 || ViewportHeight <= S(16)) return Rectangle.Empty;
        int trackTop = HeaderHeight + S(4);
        int trackHeight = Math.Max(S(16), ViewportHeight - S(8));
        int thumbH = Math.Max(S(28), (int)Math.Round((double)ViewportHeight / TotalContentHeight * trackHeight));
        thumbH = Math.Min(trackHeight, thumbH);
        int available = trackHeight - thumbH;
        int thumbY = trackTop + (available > 0 ? (int)Math.Round((double)_scrollY / MaxScrollY * available) : 0);
        int thumbW = S(6);
        int thumbX = Width - ScrollBarGutter + (ScrollBarGutter - thumbW) / 2;
        return new Rectangle(thumbX, thumbY, thumbW, thumbH);
    }

    private int UsableWidth => Math.Max(S(120), Width - S(20) * 2 - (MaxScrollY > 0 ? ScrollBarGutter : 0));

    private int[] ComputeColumnWidths(int usable)
    {
        int count = _columns.Count;
        int[] widths = new int[count];
        if (count == 0) return widths;
        int totalWeight = 0;
        foreach (AdminTableColumn col in _columns) totalWeight += Math.Max(1, col.Weight);
        int used = 0;
        for (int i = 0; i < count; i++)
        {
            if (i == count - 1)
            {
                widths[i] = Math.Max(S(40), usable - used);
            }
            else
            {
                int w = (int)Math.Round((double)usable * Math.Max(1, _columns[i].Weight) / Math.Max(1, totalWeight));
                w = Math.Max(S(40), w);
                widths[i] = w;
                used += w;
            }
        }
        return widths;
    }

    private int HitTestRow(Point location)
    {
        if (location.Y < HeaderHeight || location.Y >= Height || _rows.Count == 0) return -1;
        if (MaxScrollY > 0 && location.X >= Width - ScrollBarGutter) return -1;
        int idx = (location.Y - HeaderHeight + _scrollY) / RowHeight;
        return idx >= 0 && idx < _rows.Count ? idx : -1;
    }

    private int HitTestColumn(int x)
    {
        int padX = S(20);
        int[] widths = ComputeColumnWidths(UsableWidth);
        int cx = padX;
        for (int i = 0; i < widths.Length; i++)
        {
            if (x >= cx && x < cx + widths[i]) return i;
            cx += widths[i];
        }
        return -1;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (MaxScrollY <= 0) return;
        int step = Math.Max(S(24), RowHeight);
        int delta = -Math.Sign(e.Delta) * step;
        int next = Math.Clamp(_scrollY + delta, 0, MaxScrollY);
        if (next == _scrollY) return;
        _scrollY = next;
        UpdateHoverAt(PointToClient(Cursor.Position));
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_draggingThumb)
        {
            int trackHeight = Math.Max(1, ViewportHeight - S(8));
            Rectangle thumb = GetThumbBounds();
            int travel = Math.Max(1, trackHeight - thumb.Height);
            int dy = e.Y - _dragStartMouseY;
            _scrollY = Math.Clamp(_dragStartScrollY + (int)Math.Round((double)dy / travel * MaxScrollY), 0, MaxScrollY);
            Invalidate();
            return;
        }

        Rectangle thumbRect = GetThumbBounds();
        bool overThumb = !thumbRect.IsEmpty && thumbRect.Contains(e.Location);
        if (overThumb != _thumbHovered)
        {
            _thumbHovered = overThumb;
            Invalidate();
        }
        UpdateHoverAt(e.Location);
    }

    private void UpdateHoverAt(Point clientPoint)
    {
        int row = HitTestRow(clientPoint);
        int col = row >= 0 ? HitTestColumn(clientPoint.X) : -1;
        bool overScroll = MaxScrollY > 0 && clientPoint.X >= Width - ScrollBarGutter;

        Cursor = row >= 0 || overScroll ? Cursors.Hand : Cursors.Default;

        bool dirty = false;
        if (row != _hoverIndex) { _hoverIndex = row; dirty = true; }
        if (col != _hoverColumn) { _hoverColumn = col; dirty = true; }

        string tip = string.Empty;
        if (row >= 0 && row < _rows.Count && col >= 0 && col < _columns.Count && !overScroll)
        {
            AdminTableRow data = _rows[row];
            string? explicitTip = data.Tooltips is not null && col < data.Tooltips.Length ? data.Tooltips[col] : null;
            if (!string.IsNullOrEmpty(explicitTip))
            {
                tip = explicitTip!;
            }
            else
            {
                string cell = col < data.Cells.Length ? data.Cells[col] ?? string.Empty : string.Empty;
                int[] widths = ComputeColumnWidths(UsableWidth);
                int cellW = widths[col] - S(8);
                AdminCellKind kind = col < data.Kinds.Length ? data.Kinds[col] : AdminCellKind.Text;
                Font font = kind == AdminCellKind.Strong ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;
                bool badgeLike = kind is AdminCellKind.Badge or AdminCellKind.BadgeStrong
                    or AdminCellKind.BadgeMuted or AdminCellKind.BadgeDanger;
                int textW = badgeLike
                    ? AdminLayout.MeasureTextWidth(cell, UITheme.FontAuthLabel) + S(20)
                    : AdminLayout.MeasureTextWidth(cell, font);
                if (cell.Length > 0 && textW > Math.Max(S(16), cellW)) tip = cell;
            }
        }
        if (!string.Equals(tip, _activeTip, StringComparison.Ordinal))
        {
            _activeTip = tip;
            _toolTip.SetToolTip(this, tip.Length > 0 ? tip : null);
        }
        if (dirty) Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverIndex == -1 && _hoverColumn == -1 && !_thumbHovered) return;
        _hoverIndex = -1;
        _hoverColumn = -1;
        _thumbHovered = false;
        Cursor = Cursors.Default;
        if (_activeTip.Length > 0)
        {
            _activeTip = string.Empty;
            _toolTip.SetToolTip(this, null);
        }
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();

        Rectangle thumb = GetThumbBounds();
        if (!thumb.IsEmpty && e.X >= Width - ScrollBarGutter && e.Y >= HeaderHeight)
        {
            if (thumb.Contains(e.Location))
            {
                _draggingThumb = true;
                _dragStartMouseY = e.Y;
                _dragStartScrollY = _scrollY;
                Capture = true;
            }
            else
            {
                int page = Math.Max(RowHeight, ViewportHeight - RowHeight);
                _scrollY = Math.Clamp(_scrollY + (e.Y < thumb.Top ? -page : page), 0, MaxScrollY);
                Invalidate();
            }
            return;
        }

        int row = HitTestRow(e.Location);
        if (row < 0) return;
        bool changed = row != _selectedIndex;
        _selectedIndex = row;
        EnsureIndexVisible(_selectedIndex);
        Invalidate();
        if (changed) SelectionChanged?.Invoke();
        int col = HitTestColumn(e.X);
        if (col >= 0) CellClicked?.Invoke(row, col);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_draggingThumb) return;
        _draggingThumb = false;
        Capture = false;
        Invalidate();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button != MouseButtons.Left) return;
        int row = HitTestRow(e.Location);
        if (row >= 0) RowActivated?.Invoke(row);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_rows.Count == 0) return;
        if (e.KeyCode == Keys.Enter)
        {
            if (_selectedIndex >= 0 && _selectedIndex < _rows.Count)
            {
                e.Handled = true;
                RowActivated?.Invoke(_selectedIndex);
            }
            return;
        }

        int pageRows = Math.Max(1, ViewportHeight / Math.Max(1, RowHeight));
        int current = _selectedIndex;
        int next = e.KeyCode switch
        {
            Keys.Up => Math.Max(0, (current < 0 ? 0 : current) - 1),
            Keys.Down => Math.Min(_rows.Count - 1, (current < 0 ? -1 : current) + 1),
            Keys.Home => 0,
            Keys.End => _rows.Count - 1,
            Keys.PageUp => Math.Max(0, (current < 0 ? 0 : current) - pageRows),
            Keys.PageDown => Math.Min(_rows.Count - 1, (current < 0 ? -1 : current) + pageRows),
            _ => current,
        };
        if (next == _selectedIndex || next < 0) return;
        e.Handled = true;
        _selectedIndex = next;
        EnsureIndexVisible(_selectedIndex);
        Invalidate();
        SelectionChanged?.Invoke();
    }

    private static readonly TextFormatFlags CellLeft = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
        TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

    private static readonly TextFormatFlags CellRight = TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
        TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

    private void DrawCellBadge(Graphics g, string text, AdminCellKind kind, Rectangle cellRect)
    {
        (Color bg, Color border, Color fore) = kind switch
        {
            AdminCellKind.BadgeStrong => (UITheme.Black, UITheme.Black, UITheme.White),
            AdminCellKind.BadgeMuted => (UITheme.Neutral100, UITheme.Neutral100, UITheme.Neutral600),
            AdminCellKind.BadgeDanger => (ColorTranslator.FromHtml("#FEF2F2"), ColorTranslator.FromHtml("#FECACA"), UITheme.Danger),
            _ => (UITheme.Neutral100, UITheme.Neutral200, UITheme.Neutral800),
        };
        int textW = AdminLayout.MeasureTextWidth(text, UITheme.FontAuthLabel);
        int pillW = textW + S(20);
        int pillH = S(24);
        int pillX = cellRect.X;
        int pillY = cellRect.Y + (cellRect.Height - pillH) / 2;
        var pill = new Rectangle(pillX, pillY, pillW, pillH);
        using var path = UITheme.CreateRoundedRectanglePath(pill, pillH / 2);
        using var fill = new SolidBrush(bg);
        using var pen = new Pen(border, 1f);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
        TextRenderer.DrawText(g, text, UITheme.FontAuthLabel, pill, fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }

    private void DrawCellAction(Graphics g, string text, Rectangle cellRect, bool hovered)
    {
        int textW = AdminLayout.MeasureTextWidth(text, UITheme.FontAuthLabel);
        int pillW = textW + S(24);
        int pillH = S(28);
        int pillX = cellRect.X;
        int pillY = cellRect.Y + (cellRect.Height - pillH) / 2;
        var pill = new Rectangle(pillX, pillY, pillW, pillH);
        using var path = UITheme.CreateRoundedRectanglePath(pill, S(6));
        using var fill = new SolidBrush(hovered ? UITheme.Neutral50 : UITheme.White);
        using var pen = new Pen(hovered ? UITheme.Neutral900 : UITheme.Neutral300, 1f);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
        TextRenderer.DrawText(g, text, UITheme.FontAuthLabel, pill, UITheme.AuthTextPrimary,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 4 || Height <= 4) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(UITheme.White);

        int padX = S(20);
        int headerH = HeaderHeight;
        int rowH = RowHeight;
        int usable = UsableWidth;

        if (_rows.Count > 0 && ViewportHeight > 0)
        {
            int[] widths = ComputeColumnWidths(usable);
            GraphicsState state = g.Save();
            g.SetClip(new Rectangle(0, headerH, Width, ViewportHeight));

        int firstRow = Math.Max(0, _scrollY / rowH);
        int lastRow = Math.Min(_rows.Count - 1, (_scrollY + ViewportHeight) / rowH + 1);
        int rowW = MaxScrollY > 0 ? Width - ScrollBarGutter : Width;

        using var hoverBrush = new SolidBrush(UITheme.Neutral50);
        using var selectedBrush = new SolidBrush(UITheme.Neutral100);
        using var emphasisBrush = new SolidBrush(UITheme.Neutral50);
        using var accentBrush = new SolidBrush(UITheme.Black);
        using var dividerPen = new Pen(UITheme.Neutral100, 1f);

        for (int i = firstRow; i <= lastRow; i++)
        {
            AdminTableRow row = _rows[i];
            int ry = headerH + i * rowH - _scrollY;
            var rowRect = new Rectangle(0, ry, rowW, rowH);
            bool selected = i == _selectedIndex;
            bool hovered = i == _hoverIndex;

            if (selected)
            {
                g.FillRectangle(selectedBrush, rowRect);
                g.FillRectangle(accentBrush, new Rectangle(0, ry + S(8), S(3), Math.Max(S(12), rowH - S(16))));
            }
            else if (hovered)
            {
                g.FillRectangle(hoverBrush, rowRect);
            }
            else if (row.Emphasized)
            {
                g.FillRectangle(emphasisBrush, rowRect);
            }

            if (i < _rows.Count - 1)
                g.DrawLine(dividerPen, padX, ry + rowH - 1, Math.Max(padX, rowW - padX), ry + rowH - 1);

            int cx = padX;
            for (int c = 0; c < widths.Length && c < _columns.Count; c++)
            {
                string text = c < row.Cells.Length ? row.Cells[c] ?? string.Empty : string.Empty;
                AdminCellKind kind = c < row.Kinds.Length ? row.Kinds[c] : AdminCellKind.Text;
                var cellRect = new Rectangle(cx, ry, Math.Max(S(20), widths[c] - S(8)), rowH);

                switch (kind)
                {
                    case AdminCellKind.Badge:
                    case AdminCellKind.BadgeStrong:
                    case AdminCellKind.BadgeMuted:
                    case AdminCellKind.BadgeDanger:
                        DrawCellBadge(g, text, kind, cellRect);
                        break;
                    case AdminCellKind.Action:
                        DrawCellAction(g, text, cellRect, hovered && c == _hoverColumn);
                        break;
                    case AdminCellKind.ActionDisabled:
                        TextRenderer.DrawText(g, "—", UITheme.FontAuthBody, cellRect, UITheme.Neutral400, CellLeft);
                        break;
                    default:
                        Font font = kind == AdminCellKind.Strong ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;
                        Color fore = kind switch
                        {
                            AdminCellKind.Strong => UITheme.AuthTextPrimary,
                            AdminCellKind.Muted => UITheme.Neutral600,
                            AdminCellKind.Danger => UITheme.Danger,
                            _ => UITheme.Neutral800,
                        };
                        TextRenderer.DrawText(g, text, font, cellRect, fore,
                            _columns[c].RightAlign ? CellRight : CellLeft);
                        break;
                }
                cx += widths[c];
            }
        }

        Rectangle thumbBounds = GetThumbBounds();
        if (!thumbBounds.IsEmpty)
        {
            Color thumbColor = _draggingThumb ? UITheme.Neutral700
                : _thumbHovered ? UITheme.Neutral600
                : UITheme.Neutral300;
            using var thumbPath = UITheme.CreateRoundedRectanglePath(thumbBounds, thumbBounds.Width / 2);
            using var thumbBrush = new SolidBrush(thumbColor);
            g.FillPath(thumbBrush, thumbPath);
        }

            g.Restore(state);
        }

        // Vẽ header sau cùng để nền phủ kín phần chữ GDI của dòng bị cắt khi cuộn.
        int[] headWidths = ComputeColumnWidths(usable);
        using (var headFill = new SolidBrush(UITheme.Neutral50))
            g.FillRectangle(headFill, 0, 0, Width, headerH);
        using (var headLine = new Pen(UITheme.Neutral200, 1f))
            g.DrawLine(headLine, 0, headerH - 1, Width, headerH - 1);

        int hx = padX;
        for (int c = 0; c < _columns.Count && c < headWidths.Length; c++)
        {
            AdminTableColumn col = _columns[c];
            var rect = new Rectangle(hx, 0, Math.Max(S(20), headWidths[c] - S(8)), headerH);
            TextRenderer.DrawText(g, col.Header, UITheme.FontAuthLabel, rect, UITheme.Neutral600,
                col.RightAlign ? CellRight : CellLeft);
            hx += headWidths[c];
        }
    }
}
