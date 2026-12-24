using System.Drawing.Drawing2D;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Đầu trang "Production Board" theo phong cách Monochrome Editorial:
/// - Lề trái = phải = trên = 32px, cách vùng cột bên dưới 24px.
/// - Hàng 1: Tiêu đề "Production Board" + pill Sprint | nút phụ "Add Ticket" sát mép phải.
/// - Mô tả cách tiêu đề 8px.
/// - Hàng 2 (Toolbar, cao 40px): bộ lọc nền tảng (trái) | Search (280px) + All Sprints (160px) (phải).
///   Khi chiều rộng &lt; 900px: bộ lọc xuống hàng riêng, Search + Sprint chia 50/50 full-width.
/// </summary>
public class ModulePageHeaderControl : UserControl
{
    public const string AllSprintsFilter = "Tất cả Sprint";

    private readonly TextBox _txtSearch;
    private readonly SegmentedControl _segmentedFilter;
    private readonly RoundedButton _btnAddTicket;
    private readonly ContextMenuStrip _mnuSprintFilter;
    private string _selectedSprint = AllSprintsFilter;

    private Rectangle _searchRect;
    private Rectangle _sprintRect;
    private bool _searchHovered;
    private bool _searchFocused;
    private bool _sprintHovered;
    private bool _sprintVisible = true;
    private Color _searchBorderColor = UITheme.Neutral300;
    private Color _searchStartColor = UITheme.Neutral300;
    private Color _searchTargetColor = UITheme.Neutral300;
    private Color _sprintBorderColor = UITheme.Neutral300;
    private Color _sprintStartColor = UITheme.Neutral300;
    private Color _sprintTargetColor = UITheme.Neutral300;
    private long _borderAnimStartMs;
    private System.Windows.Forms.Timer? _borderTimer;

    public event EventHandler? CreateContentClicked;
    public event EventHandler<string>? SearchTextChanged;
    public event EventHandler<string>? PlatformFilterChanged;
    public event EventHandler<string>? SprintFilterChanged;

    public string SearchText => _txtSearch.Text.Trim();
    public string SelectedPlatform => _segmentedFilter.SelectedValue;
    public string SelectedSprint => _selectedSprint;

    public void SetContentCreationEnabled(bool enabled) => _btnAddTicket.Enabled = enabled;

    public void ResetFilters()
    {
        _txtSearch.Clear();
        _segmentedFilter.SelectedIndex = 0;
        SetSprintFilter(AllSprintsFilter);
    }

    public ModulePageHeaderControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = UITheme.Neutral50;
        Dock = DockStyle.Top;
        Height = 168;

        _txtSearch = new TextBox
        {
            PlaceholderText = Ui.T("SearchTheBoard"),
            Font = UITheme.FontAuthBody,
            BorderStyle = BorderStyle.None,
            BackColor = UITheme.White,
            ForeColor = UITheme.AuthTextPrimary,
            AccessibleName = Ui.T("SearchBoard"),
        };
        _txtSearch.TextChanged += (_, _) => SearchTextChanged?.Invoke(this, _txtSearch.Text);
        _txtSearch.GotFocus += (_, _) => { _searchFocused = true; StartBorderAnimation(); };
        _txtSearch.LostFocus += (_, _) => { _searchFocused = false; StartBorderAnimation(); };

        _segmentedFilter = new SegmentedControl
        {
            Height = 40,
            AccessibleName = "Platform filter",
        };
        _segmentedFilter.SelectedIndexChanged += (_, _) => PlatformFilterChanged?.Invoke(this, _segmentedFilter.SelectedValue);

        _mnuSprintFilter = new ContextMenuStrip
        {
            Renderer = new ContentDetailPanel.MonochromeMenuRenderer(),
            ShowImageMargin = false,
            ShowCheckMargin = false,
            Font = UITheme.FontAuthBody,
            BackColor = UITheme.White,
            Padding = new Padding(0, 2, 0, 2),
        };
        AddSprintFilterOption(AllSprintsFilter);
        foreach (string sprint in CreatorFlow.Contracts.ContentDetail.SprintCatalog.Available)
            AddSprintFilterOption(sprint);

        // Giữ instance _btnAddTicket để tương thích API nhưng ẩn đi vì TopHeader đã có CTA chính duy nhất "+ Tạo nội dung"
        _btnAddTicket = new ProjectActionButton
        {
            Text = TopHeaderControl.NewContentCtaText,
            Style = RoundButtonStyle.Secondary,
            ShowPlusIcon = true,
            Width = 126,
            Height = 40,
            Font = UITheme.FontAuthBodySemibold,
            AccessibleName = TopHeaderControl.NewContentCtaText,
            Visible = false,
        };
        _btnAddTicket.Click += (_, _) => CreateContentClicked?.Invoke(this, EventArgs.Empty);

        Ui.Observe(this, () =>
        {
            _txtSearch.PlaceholderText = Ui.T("SearchTheBoard");
            foreach (var item in _mnuSprintFilter.Items.OfType<ToolStripMenuItem>())
                if (item.Tag as string == AllSprintsFilter) item.Text = Ui.Label(AllSprintsFilter);
        });
        Controls.AddRange(new Control[] { _txtSearch, _segmentedFilter, _btnAddTicket });
        Resize += (_, _) => LayoutControls();
        LayoutControls();
    }

    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);

    private void LayoutControls()
    {
        if (Width <= 2) return;

        int pad = S(32);
        int topPad = S(20);
        int toolbarH = S(40);
        int gap = S(12);
        int contentW = Math.Max(S(260), Width - pad * 2);

        // Hàng 1: Tiêu đề "Bảng sản xuất" (khớp 100% Sidebar & Breadcrumb TopHeader)
        int titleH = TextRenderer.MeasureText(Ui.Label(TopHeaderControl.BoardPageTitle), UITheme.FontAuthTitle, new Size(int.MaxValue, 0), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        int row1H = titleH;
        int row1Y = topPad;

        _btnAddTicket.Height = toolbarH;
        _btnAddTicket.Width = S(136);
        _btnAddTicket.Location = new Point(pad + contentW - _btnAddTicket.Width, row1Y);

        // Mô tả: 8px dưới tiêu đề
        int descY = row1Y + row1H + S(8);
        int descH = TextRenderer.MeasureText(
            Ui.T("TrackContentFromTheFirstIdeaTo"),
            UITheme.FontAuthBody,
            new Size(contentW, 0),
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;

        // Hàng 2 (Toolbar): 24px dưới mô tả
        int toolbarY = descY + descH + S(24);
        int logicalW = (int)Math.Round(Width / ScaleFactor);

        _segmentedFilter.Height = toolbarH;
        _sprintVisible = true;
        _txtSearch.Visible = true;

        int searchW = S(280);
        int sprintW = S(160);
        int rightGroupW = searchW + gap + sprintW;
        bool narrow = logicalW < 900 || (contentW < _segmentedFilter.Width + gap + rightGroupW);

        int bottomY;
        if (!narrow)
        {
            _segmentedFilter.Location = new Point(pad, toolbarY);

            int sprintX = pad + contentW - sprintW;
            int searchX = sprintX - gap - searchW;
            _searchRect = new Rectangle(searchX, toolbarY, searchW, toolbarH);
            _sprintRect = new Rectangle(sprintX, toolbarY, sprintW, toolbarH);
            bottomY = toolbarY + toolbarH;
        }
        else
        {
            _segmentedFilter.Location = new Point(pad, toolbarY);

            int row3Y = toolbarY + toolbarH + gap;
            int halfW = Math.Max(S(110), (contentW - gap) / 2);
            int rightW = Math.Max(S(110), contentW - halfW - gap);
            _searchRect = new Rectangle(pad, row3Y, halfW, toolbarH);
            _sprintRect = new Rectangle(pad + halfW + gap, row3Y, rightW, toolbarH);
            bottomY = row3Y + toolbarH;
        }

        int txtPadLeft = S(36);
        int txtPadRight = S(12);
        _txtSearch.Width = Math.Max(S(40), _searchRect.Width - txtPadLeft - txtPadRight);
        _txtSearch.Location = new Point(_searchRect.X + txtPadLeft, _searchRect.Y + (toolbarH - _txtSearch.Height) / 2);

        // Cách vùng cột Kanban bên dưới đúng 24px
        int desiredH = bottomY + S(24);
        if (Height != desiredH)
        {
            Height = desiredH;
        }
        Invalidate();
    }

    public void UpdateReviewQueueBadge(int count)
    {
        // Không dùng trong thiết kế mới
    }

    private void AddSprintFilterOption(string sprint)
    {
        var item = new ToolStripMenuItem(sprint == AllSprintsFilter ? Ui.Label(sprint) : sprint)
        {
            Tag = sprint,
            Checked = string.Equals(sprint, _selectedSprint, StringComparison.OrdinalIgnoreCase),
        };
        item.Click += (_, _) => SetSprintFilter(sprint);
        _mnuSprintFilter.Items.Add(item);
    }

    private void SetSprintFilter(string sprint)
    {
        if (string.Equals(_selectedSprint, sprint, StringComparison.OrdinalIgnoreCase)) return;

        _selectedSprint = sprint;
        foreach (ToolStripMenuItem item in _mnuSprintFilter.Items.OfType<ToolStripMenuItem>())
            item.Checked = string.Equals(item.Tag as string, sprint, StringComparison.OrdinalIgnoreCase);

        Invalidate();
        SprintFilterChanged?.Invoke(this, _selectedSprint);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;

        if (_sprintVisible && _sprintRect.Contains(e.Location))
        {
            int itemW = Math.Max(S(120), _sprintRect.Width - 2);
            int itemH = S(30);
            foreach (ToolStripItem item in _mnuSprintFilter.Items)
            {
                item.AutoSize = false;
                item.Size = new Size(itemW, itemH);
            }
            _mnuSprintFilter.MinimumSize = new Size(_sprintRect.Width, 0);
            _mnuSprintFilter.Show(this, new Point(_sprintRect.Left, _sprintRect.Bottom + 4));
            return;
        }

        if (_searchRect.Contains(e.Location))
        {
            _txtSearch.Focus();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool sprintH = _sprintVisible && _sprintRect.Contains(e.Location);
        bool searchH = _searchRect.Contains(e.Location);

        if (sprintH != _sprintHovered || searchH != _searchHovered)
        {
            _sprintHovered = sprintH;
            _searchHovered = searchH;
            Cursor = sprintH ? Cursors.Hand : (searchH ? Cursors.IBeam : Cursors.Default);
            StartBorderAnimation();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_sprintHovered || _searchHovered)
        {
            _sprintHovered = false;
            _searchHovered = false;
            Cursor = Cursors.Default;
            StartBorderAnimation();
        }
    }

    private static Color LerpColor(Color a, Color b, double t) => Color.FromArgb(
        (int)Math.Round(a.A + (b.A - a.A) * t),
        (int)Math.Round(a.R + (b.R - a.R) * t),
        (int)Math.Round(a.G + (b.G - a.G) * t),
        (int)Math.Round(a.B + (b.B - a.B) * t));

    private void StartBorderAnimation()
    {
        Color desiredSearch = _searchFocused ? UITheme.Neutral900 : (_searchHovered ? UITheme.Neutral400 : UITheme.Neutral300);
        Color desiredSprint = _sprintHovered ? UITheme.Neutral400 : UITheme.Neutral300;

        if (!SystemInformation.UIEffectsEnabled)
        {
            _borderTimer?.Stop();
            _searchBorderColor = desiredSearch;
            _sprintBorderColor = desiredSprint;
            Invalidate();
            return;
        }

        _searchStartColor = _searchBorderColor;
        _searchTargetColor = desiredSearch;
        _sprintStartColor = _sprintBorderColor;
        _sprintTargetColor = desiredSprint;
        _borderAnimStartMs = Environment.TickCount64;

        if (_borderTimer is null)
        {
            _borderTimer = new System.Windows.Forms.Timer { Interval = 15 };
            _borderTimer.Tick += (_, _) =>
            {
                double t = Math.Clamp((Environment.TickCount64 - _borderAnimStartMs) / 120.0, 0.0, 1.0);
                double ease = 1.0 - Math.Pow(1.0 - t, 3.0);
                _searchBorderColor = LerpColor(_searchStartColor, _searchTargetColor, ease);
                _sprintBorderColor = LerpColor(_sprintStartColor, _sprintTargetColor, ease);
                Invalidate();
                if (t >= 1.0) _borderTimer.Stop();
            };
        }
        _borderTimer.Start();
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

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width <= 2 || Height <= 2) return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        int pad = S(32);
        int topPad = S(20);
        int toolbarH = S(40);
        int contentW = Math.Max(S(260), Width - pad * 2);

        // 1. Tiêu đề "Bảng sản xuất" (đồng bộ 100% với Sidebar, Breadcrumb và trang Tổng quan)
        Size titleSize = TextRenderer.MeasureText(g, Ui.Label(TopHeaderControl.BoardPageTitle), UITheme.FontAuthTitle, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        int row1H = titleSize.Height;
        int row1Y = topPad;

        TextRenderer.DrawText(
            g,
            Ui.Label(TopHeaderControl.BoardPageTitle),
            UITheme.FontAuthTitle,
            new Rectangle(pad - S(3), row1Y, titleSize.Width + S(6), titleSize.Height),
            UITheme.AuthTextPrimary,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        // 2. Mô tả (8px dưới tiêu đề)
        int descY = row1Y + row1H + S(8);
        int descH = TextRenderer.MeasureText(
            g,
            Ui.T("TrackContentFromTheFirstIdeaTo"),
            UITheme.FontAuthBody,
            new Size(contentW, 0),
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
        TextRenderer.DrawText(
            g,
            Ui.T("TrackContentFromTheFirstIdeaTo"),
            UITheme.FontAuthBody,
            new Rectangle(pad, descY, contentW, descH),
            UITheme.AuthTextSecondary,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        // 4. Ô Search (40px, bo 8px, viền 1px #D4D4D4 → hover #A3A3A3 → focus 1.5px #171717 chuyển mượt 120ms)
        if (!_searchRect.IsEmpty)
        {
            float searchBorderW = _searchFocused ? 1.5f : 1f;
            var r = new Rectangle(_searchRect.X, _searchRect.Y, _searchRect.Width - 1, _searchRect.Height - 1);
            using (var fill = new SolidBrush(UITheme.White))
            using (var pen = new Pen(_searchBorderColor, searchBorderW))
            using (var path = UITheme.CreateRoundedRectanglePath(r, S(8)))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            int iconSz = S(16);
            UIIcons.Search(g, new Rectangle(_searchRect.X + S(12), _searchRect.Y + (_searchRect.Height - iconSz) / 2, iconSz, iconSz), UITheme.AuthTextSecondary);
        }

        // 5. Dropdown Tất cả Sprint (40px, bo 8px, viền 1px #D4D4D4 → hover #A3A3A3 chuyển mượt 120ms)
        if (_sprintVisible && !_sprintRect.IsEmpty)
        {
            var r = new Rectangle(_sprintRect.X, _sprintRect.Y, _sprintRect.Width - 1, _sprintRect.Height - 1);
            using (var fill = new SolidBrush(UITheme.White))
            using (var pen = new Pen(_sprintBorderColor, 1f))
            using (var path = UITheme.CreateRoundedRectanglePath(r, S(8)))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(
                g,
                _selectedSprint == AllSprintsFilter ? Ui.Label(AllSprintsFilter) : _selectedSprint,
                UITheme.FontAuthBody,
                new Rectangle(_sprintRect.X + S(12), _sprintRect.Y, _sprintRect.Width - S(36), _sprintRect.Height),
                UITheme.AuthTextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int chevSz = S(18);
            UIIcons.Chevron(g, new Rectangle(_sprintRect.Right - S(10) - chevSz, _sprintRect.Y + (_sprintRect.Height - chevSz) / 2, chevSz, chevSz), ChevronDir.Down, UITheme.AuthTextSecondary, 1.6f);
        }
    }
}
