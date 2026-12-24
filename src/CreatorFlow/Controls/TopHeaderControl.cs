using System.Drawing.Drawing2D;
using CreatorFlow.Contracts.Search;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Thanh trên cùng: breadcrumb và toolbar chung; avatar mở Account ở góc phải.
/// </summary>
public class TopHeaderControl : UserControl, IMessageFilter
{
    private const int PadX = 32;
    private readonly Button _accountButton;
    private string _accountName = string.Empty;
    private Image? _accountAvatar;
    private bool _accountHovered;
    private bool _accountMouseDown;
    private bool _accountKeyboardFocused;
    public event EventHandler? ProfileRequested;
    private const int WmLeftButtonDown = 0x0201;
    private const int WmRightButtonDown = 0x0204;
    private const int WmMiddleButtonDown = 0x0207;
    private readonly ImeAwareTextBox _globalSearchBox;
    private readonly System.Windows.Forms.Timer _globalSearchTimer = new() { Interval = 650 };
    private Panel? _globalSearchPopup;
    private TableLayoutPanel? _globalSearchPopupLayout;
    private FlowLayoutPanel? _globalSearchResultsPanel;
    private Label? _globalSearchStatus;
    private readonly List<Button> _globalSearchResultButtons = new();
    private Rectangle _globalSearchRect;
    private bool _globalSearchEnabled;
    private bool _globalSearchOutsideClickFilterAdded;
    private string _globalSearchQuery = string.Empty;

    public const string BoardPageTitle = "Bảng sản xuất";
    public const string NewContentCtaText = "Tạo nội dung";

    private string _statsText = "";
    private Rectangle _newContentRect;
    private bool _newContentHover;
    private Rectangle _bellRect;
    private bool _bellHover;
    private int _unreadNotificationCount;
    private bool _notificationsEnabled = true;
    private string _authenticatedPage = BoardPageTitle;
    private string _projectName = "Chưa chọn dự án";
    private bool _projectActionsEnabled;

    public event EventHandler<GlobalSearchQueryEventArgs>? GlobalSearchRequested;
    public event EventHandler<GlobalSearchResultEventArgs>? GlobalSearchResultSelected;
    public event EventHandler? BellClicked;

    /// <summary>Vùng icon Bell (để neo panel thông báo bên dưới).</summary>
    public Rectangle BellBounds => _bellRect;

    public void SetUnreadNotificationCount(int count)
    {
        _unreadNotificationCount = Math.Max(0, count);
        Invalidate();
    }

    public void SetNotificationsEnabled(bool enabled)
    {
        _notificationsEnabled = enabled;
        if (!enabled) { _bellHover = false; Invalidate(); }
    }

    public string GlobalSearchText => _globalSearchBox.Text;

    public void SetGlobalSearchEnabled(bool enabled)
    {
        _globalSearchEnabled = enabled;
        _globalSearchBox.Enabled = enabled;
        _globalSearchBox.PlaceholderText = enabled
            ? Ui.T("SearchProjectsContentIdeasTasks")
            : Ui.T("SignInToSearch");
        if (!enabled) CloseGlobalSearchPopup();
        LayoutGlobalSearchBox();
        Invalidate();
    }

    public void SetProjectContext(string? projectName, bool actionsEnabled)
    {
        _projectName = string.IsNullOrWhiteSpace(projectName) ? Ui.T("NoProjectSelected2") : projectName;
        _projectActionsEnabled = actionsEnabled;
        _newContentHover = false;
        Cursor = Cursors.Default;
        LayoutGlobalSearchBox();
        Invalidate();
    }

    private void UpdatePageTitle()
    {
        if (FindForm() is Form window) window.Text = "CreatorFlow — " + Ui.Label(_authenticatedPage);
    }

    public void SetAuthenticatedPage(string page)
    {
        // Chuẩn hóa mọi đường vào trang Board về cùng 1 tên duy nhất "Bảng sản xuất"
        _authenticatedPage = page switch
        {
            "Board" or "Production Board" => BoardPageTitle,
            "Summary" or "Tổng quan Project" => "Tổng quan",
            "Kho Content" => "Kho nội dung",
            "Backlog" => "Ngân hàng ý tưởng",
            "Calendar" or "Lịch Content" => "Lịch xuất bản",
            "Reports" => "Báo cáo",
            "My Tasks" => "Việc của tôi",
            "Review Queue" => "Hàng đợi duyệt",
            "AI Assistant" => "Trợ lý AI",
            "Project Settings" => "Cài đặt dự án",
            _ => page
        };
        UpdatePageTitle();
        LayoutGlobalSearchBox();
        Invalidate();
    }

    public void ClearStats() { _statsText = string.Empty; Invalidate(); }

    public event EventHandler? NewContentClicked;

    public TopHeaderControl()
    {
        HandleCreated += (_, _) => UpdatePageTitle();
        Ui.Observe(this, UpdatePageTitle);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Top;
        Height = 68;
        BackColor = UITheme.White;
        _globalSearchBox = new ImeAwareTextBox
        {
            Name = "globalSearch",
            BorderStyle = BorderStyle.None,
            BackColor = UITheme.Neutral50,
            ForeColor = UITheme.Ink,
            Font = UITheme.FontBody,
            Enabled = false,
            MaxLength = 100,
            TabIndex = 1,
            AccessibleName = Ui.T("GlobalSearch"),
            PlaceholderText = Ui.T("SignInToSearch")
        };
        _globalSearchBox.TextChanged += GlobalSearchBox_TextChanged;
        _globalSearchBox.KeyDown += GlobalSearchBox_KeyDown;
        _globalSearchBox.ImeCompositionStarted += (_, _) =>
        {
            _globalSearchTimer.Stop();
            _globalSearchQuery = string.Empty;
            CloseGlobalSearchPopup();
        };
        _globalSearchBox.ImeCompositionEnded += (_, _) => GlobalSearchBox_TextChanged(_globalSearchBox, EventArgs.Empty);
        _globalSearchBox.GotFocus += (_, _) =>
        {
            _globalSearchBox.BackColor = UITheme.White;
            Invalidate();
            if (_globalSearchBox.Text.Trim().Length >= 2) _globalSearchTimer.Start();
        };
        _globalSearchBox.LostFocus += (_, _) =>
        {
            _globalSearchBox.BackColor = UITheme.Neutral50;
            Invalidate();
        };
        _globalSearchTimer.Tick += (_, _) =>
        {
            _globalSearchTimer.Stop();
            RequestGlobalSearch(_globalSearchBox.Text.Trim());
        };
        Controls.Add(_globalSearchBox);

        _accountButton = new Button { Name = "authenticatedAccount", Text = string.Empty,
            Bounds = new Rectangle(Math.Max(0, Width - PadX - 40), 14, 40, 40),
            Anchor = AnchorStyles.Top | AnchorStyles.Right, FlatStyle = FlatStyle.Flat,
            BackColor = UITheme.White, UseVisualStyleBackColor = false, Cursor = Cursors.Hand,
            Visible = false, TabIndex = 2, AccessibleRole = AccessibleRole.PushButton };
        _accountButton.FlatAppearance.BorderSize = 0;
        _accountButton.Paint += PaintAccount;
        _accountButton.MouseDown += (_, _) => _accountMouseDown = true;
        _accountButton.MouseUp += (_, _) => _accountMouseDown = false;
        _accountButton.MouseEnter += (_, _) => { _accountHovered = true; _accountButton.Invalidate(); };
        _accountButton.MouseLeave += (_, _) => { _accountHovered = false; _accountMouseDown = false; _accountButton.Invalidate(); };
        _accountButton.GotFocus += (_, _) =>
        {
            // Chỉ hiện vòng focus khi điều hướng thật bằng phím Tab (ShowFocusCues bật và không phải do bấm chuột/khởi tạo form)
            _accountKeyboardFocused = !_accountMouseDown && MouseButtons == MouseButtons.None && (ModifierKeys & Keys.Alt) == 0 && IsKeyLockedOrTabPressed() && ShowFocusCues;
            _accountMouseDown = false;
            _accountButton.Invalidate();
        };
        _accountButton.LostFocus += (_, _) => { _accountKeyboardFocused = false; _accountButton.Invalidate(); };
        _accountButton.Click += (_, _) => ProfileRequested?.Invoke(this, EventArgs.Empty);
        Controls.Add(_accountButton);
        Ui.Observe(this, () =>
        {
            _globalSearchBox.AccessibleName = Ui.T("GlobalSearch");
            _globalSearchBox.PlaceholderText = Ui.T(_globalSearchEnabled ? "SearchProjectsContentIdeasTasks" : "SignInToSearch");
            _accountButton.AccessibleName = string.Format(Ui.T("TopHeaderControl_OpenProfileFor"), _accountName);
        });
        LayoutToolbar();
    }

    // The shell transfers ownership of its decoded avatar to this control.
    public void SetAuthenticatedAccount(string name, Image? avatar)
    {
        _accountName = name;
        Image? previous = _accountAvatar;
        _accountAvatar = avatar;
        if (!ReferenceEquals(previous, avatar)) previous?.Dispose();
        _accountButton.AccessibleName = string.Format(Ui.T("TopHeaderControl_OpenProfileFor"), name);
        _accountButton.Visible = true;
        _accountButton.Invalidate();
        LayoutToolbar();
        Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        LayoutToolbar();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        LayoutToolbar();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        LayoutToolbar();
    }

    private void LayoutToolbar()
    {
        // Các sự kiện kích thước/handle có thể đến trước khi khởi tạo xong control con.
        if (IsDisposed || _accountButton is null || _globalSearchBox is null) return;
        int size = Math.Min(LogicalToDeviceUnits(40), Math.Max(1, ClientSize.Height));
        var bounds = new Rectangle(
            Math.Max(0, ClientSize.Width - LogicalToDeviceUnits(PadX) - size),
            (ClientSize.Height - size) / 2, size, size);
        if (_accountButton.Bounds != bounds) _accountButton.Bounds = bounds;
        LayoutGlobalSearchBox();
        Invalidate();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        LayoutToolbar();
        _accountButton?.Invalidate();
    }

    private int ToolbarRightEdge => _accountButton is { Visible: true }
        ? _accountButton.Left - LogicalToDeviceUnits(20)
        : ClientSize.Width - LogicalToDeviceUnits(PadX);

    private void PaintAccount(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(_accountHovered ? UITheme.Neutral50 : UITheme.White);
        int diameter = Math.Max(1, Math.Min(_accountButton.ClientSize.Width, _accountButton.ClientSize.Height) - LogicalToDeviceUnits(8));
        var bounds = new Rectangle((_accountButton.ClientSize.Width - diameter) / 2,
            (_accountButton.ClientSize.Height - diameter) / 2, diameter, diameter);
        if (_accountAvatar is null)
        {
            string[] words = _accountName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string initials = words.Length == 0 ? "?" :
                (System.Globalization.StringInfo.GetNextTextElement(words[0]) +
                 (words.Length > 1 ? System.Globalization.StringInfo.GetNextTextElement(words[^1]) : string.Empty)).ToUpperInvariant();
            UITheme.DrawAvatar(g, initials, bounds, UITheme.Black, UITheme.White, UITheme.FontLabelBold);
        }
        else
        {
            var state = g.Save();
            using var circle = new GraphicsPath();
            circle.AddEllipse(bounds);
            g.SetClip(circle, CombineMode.Intersect);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(_accountAvatar, bounds, new Rectangle(0, 0, _accountAvatar.Width, _accountAvatar.Height), GraphicsUnit.Pixel);
            g.Restore(state);
        }
        using var border = new Pen(UITheme.Neutral200);
        g.DrawEllipse(border, bounds);
        if (_accountButton.Focused && _accountKeyboardFocused && ShowFocusCues)
        {
            var focusRing = Rectangle.Inflate(bounds, LogicalToDeviceUnits(2), LogicalToDeviceUnits(2));
            using var focusPen = new Pen(UITheme.Neutral900, 2f);
            g.DrawEllipse(focusPen, focusRing);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    private static bool IsKeyLockedOrTabPressed() =>
        (GetAsyncKeyState((int)Keys.Tab) & 0x8000) != 0 ||
        (GetAsyncKeyState((int)Keys.Left) & 0x8000) != 0 ||
        (GetAsyncKeyState((int)Keys.Right) & 0x8000) != 0 ||
        (GetAsyncKeyState((int)Keys.Up) & 0x8000) != 0 ||
        (GetAsyncKeyState((int)Keys.Down) & 0x8000) != 0;

    private void GlobalSearchBox_TextChanged(object? sender, EventArgs e)
    {
        _globalSearchTimer.Stop();
        if (!_globalSearchEnabled) return;

        if (_globalSearchBox.IsImeComposing)
        {
            _globalSearchQuery = string.Empty;
            CloseGlobalSearchPopup();
            return;
        }

        string query = _globalSearchBox.Text.Trim();
        if (query.Length == 0)
        {
            _globalSearchQuery = string.Empty;
            CloseGlobalSearchPopup();
            return;
        }
        if (query.Length < 2)
        {
            _globalSearchQuery = query;
            CloseGlobalSearchPopup();
            return;
        }

        _globalSearchQuery = query;
        _globalSearchTimer.Start();
    }

    private void GlobalSearchBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Down && _globalSearchResultButtons.Count > 0)
        {
            _globalSearchResultButtons[0].Focus();
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.Enter)
        {
            _globalSearchTimer.Stop();
            if (_globalSearchResultButtons.Count > 0)
                _globalSearchResultButtons[0].PerformClick();
            else if (_globalSearchBox.Text.Trim().Length >= 2)
                RequestGlobalSearch(_globalSearchBox.Text.Trim());
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.Escape)
        {
            _globalSearchQuery = string.Empty;
            CloseGlobalSearchPopup();
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    private void RequestGlobalSearch(string query)
    {
        if (!_globalSearchEnabled || query.Length < 2 || IsDisposed) return;
        _globalSearchQuery = query;
        SetGlobalSearchStatus(query, Ui.T("Searching"));
        GlobalSearchRequested?.Invoke(this, new GlobalSearchQueryEventArgs(query));
    }

    public void SetGlobalSearchResults(string query, IReadOnlyList<GlobalSearchItemResponse> results)
    {
        if (!IsCurrentGlobalSearch(query)) return;
        ArgumentNullException.ThrowIfNull(results);
        EnsureGlobalSearchPopup();
        ClearGlobalSearchRows();
        _globalSearchStatus!.Text = results.Count == 0
            ? Ui.T("NoMatchesFound")
            : string.Format(Ui.T("TopHeaderControl_ResultsPressEnterToOpen"), results.Count);
        _globalSearchStatus.ForeColor = UITheme.Neutral600;
        _globalSearchStatus.Visible = true;

        foreach (GlobalSearchItemResponse result in results)
        {
            var button = new Button
            {
                Name = $"globalSearchResult_{result.Type}_{result.EntityId}",
                Text = $"{result.Title}\r\n{TypeLabel(result.Type)} · {result.ProjectName} · {result.Subtitle}",
                Tag = result,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = UITheme.FontBody,
                ForeColor = UITheme.Ink,
                BackColor = UITheme.White,
                UseVisualStyleBackColor = false,
                FlatStyle = FlatStyle.Flat,
                Height = 62,
                Margin = new Padding(0, 0, 0, 4),
                Padding = new Padding(10, 4, 8, 4),
                Width = Math.Max(260, Math.Clamp(_globalSearchRect.Width, 280, 440) - 20),
                AccessibleName = $"{TypeLabel(result.Type)}: {result.Title}, {result.ProjectName}"
            };
            button.FlatAppearance.BorderColor = UITheme.Neutral200;
            button.FlatAppearance.MouseOverBackColor = UITheme.Neutral50;
            button.Click += (_, _) =>
            {
                GlobalSearchResultSelected?.Invoke(this, new GlobalSearchResultEventArgs(result));
                if (IsHandleCreated) BeginInvoke(new Action(ClearGlobalSearch));
                else ClearGlobalSearch();
            };
            button.KeyDown += (_, e) =>
            {
                int index = _globalSearchResultButtons.IndexOf(button);
                if (e.KeyCode == Keys.Down && index + 1 < _globalSearchResultButtons.Count)
                {
                    _globalSearchResultButtons[index + 1].Focus();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
                else if (e.KeyCode == Keys.Up)
                {
                    if (index > 0) _globalSearchResultButtons[index - 1].Focus();
                    else _globalSearchBox.Focus();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    CloseGlobalSearchPopup();
                    _globalSearchBox.Focus();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            };
            _globalSearchResultButtons.Add(button);
            _globalSearchResultsPanel!.Controls.Add(button);
        }

        OpenGlobalSearchPopup();
    }

    public void SetGlobalSearchError(string query, string message)
    {
        if (!IsCurrentGlobalSearch(query)) return;
        SetGlobalSearchStatus(query, string.IsNullOrWhiteSpace(message)
            ? Ui.T("SearchUnavailableTryAgain")
            : message);
        if (_globalSearchStatus is not null) _globalSearchStatus.ForeColor = UITheme.Danger;
    }

    public void ClearGlobalSearch()
    {
        _globalSearchTimer.Stop();
        _globalSearchQuery = string.Empty;
        _globalSearchBox.Clear();
        CloseGlobalSearchPopup();
    }

    private bool IsCurrentGlobalSearch(string query) =>
        !IsDisposed && _globalSearchEnabled && query.Equals(_globalSearchQuery, StringComparison.Ordinal) &&
        query.Equals(_globalSearchBox.Text.Trim(), StringComparison.Ordinal);

    private void SetGlobalSearchStatus(string query, string message)
    {
        if (!_globalSearchEnabled || query.Length == 0) return;
        _globalSearchQuery = query;
        EnsureGlobalSearchPopup();
        ClearGlobalSearchRows();
        _globalSearchStatus!.Text = message;
        _globalSearchStatus.ForeColor = UITheme.Neutral600;
        _globalSearchStatus.Visible = true;
        OpenGlobalSearchPopup();
    }

    private void EnsureGlobalSearchPopup()
    {
        if (_globalSearchPopup is { IsDisposed: false }) return;

        int width = Math.Clamp(_globalSearchRect.Width, 280, 440);
        var surface = new Panel
        {
            Name = "globalSearchPopup",
            BackColor = UITheme.White,
            BorderStyle = BorderStyle.FixedSingle,
            Size = new Size(width, 360),
            Padding = new Padding(1),
            Visible = false
        };
        _globalSearchPopupLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.White,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        _globalSearchPopupLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _globalSearchPopupLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
        _globalSearchPopupLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        _globalSearchStatus = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 2, 8, 2),
            Font = UITheme.FontBody,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            AutoEllipsis = true,
            Text = Ui.T("Searching")
        };
        _globalSearchResultsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(6),
            Margin = Padding.Empty,
            BackColor = UITheme.White
        };
        _globalSearchPopupLayout.Controls.Add(_globalSearchStatus, 0, 0);
        _globalSearchPopupLayout.Controls.Add(_globalSearchResultsPanel, 0, 1);
        surface.Controls.Add(_globalSearchPopupLayout);
        _globalSearchPopup = surface;
    }

    private void OpenGlobalSearchPopup()
    {
        if (_globalSearchPopup is null || !_globalSearchBox.Visible || _globalSearchRect.IsEmpty || Parent is null) return;
        if (!ReferenceEquals(_globalSearchPopup.Parent, Parent))
        {
            _globalSearchPopup.Parent?.Controls.Remove(_globalSearchPopup);
            Parent.Controls.Add(_globalSearchPopup);
        }
        PositionGlobalSearchPopup();
        _globalSearchPopup.Visible = true;
        _globalSearchPopup.BringToFront();
        if (!_globalSearchOutsideClickFilterAdded)
        {
            Application.AddMessageFilter(this);
            _globalSearchOutsideClickFilterAdded = true;
        }
    }

    private void PositionGlobalSearchPopup()
    {
        if (_globalSearchPopup is null || Parent is null || _globalSearchRect.IsEmpty) return;
        int width = Math.Clamp(_globalSearchRect.Width, 280, 440);
        _globalSearchPopup.Size = new Size(width, 360);
        Point screenLocation = PointToScreen(new Point(_globalSearchRect.X, _globalSearchRect.Bottom + 4));
        _globalSearchPopup.Location = Parent.PointToClient(screenLocation);
    }

    private void ClearGlobalSearchRows()
    {
        _globalSearchResultButtons.Clear();
        if (_globalSearchResultsPanel is null) return;
        foreach (Control control in _globalSearchResultsPanel.Controls.Cast<Control>().ToArray())
        {
            _globalSearchResultsPanel.Controls.Remove(control);
            control.Dispose();
        }
    }

    private void CloseGlobalSearchPopup()
    {
        Panel? popup = _globalSearchPopup;
        _globalSearchPopup = null;
        _globalSearchPopupLayout = null;
        _globalSearchResultsPanel = null;
        _globalSearchStatus = null;
        _globalSearchResultButtons.Clear();
        if (_globalSearchOutsideClickFilterAdded)
        {
            Application.RemoveMessageFilter(this);
            _globalSearchOutsideClickFilterAdded = false;
        }
        if (popup is null) return;
        popup.Parent?.Controls.Remove(popup);
        popup.Dispose();
    }

    public bool PreFilterMessage(ref Message m)
    {
        if (_globalSearchPopup is not { Visible: true } popup ||
            m.Msg is not (WmLeftButtonDown or WmRightButtonDown or WmMiddleButtonDown))
            return false;

        Point point = Cursor.Position;
        Rectangle searchBounds = _globalSearchBox.RectangleToScreen(_globalSearchBox.ClientRectangle);
        Rectangle popupBounds = popup.RectangleToScreen(popup.ClientRectangle);
        if (!searchBounds.Contains(point) && !popupBounds.Contains(point)) CloseGlobalSearchPopup();
        return false;
    }

    private static string TypeLabel(string type) => type switch
    {
        "Project" => "Project",
        "Content" => "Content",
        "Idea" => "Ý tưởng",
        "Task" => "Công việc được giao",
        _ => type
    };

    private void LayoutGlobalSearchBox()
    {
        if (IsDisposed || !IsHandleCreated) return;
        _globalSearchRect = CalculateGlobalSearchRectangle();
        bool visible = !_globalSearchRect.IsEmpty;
        _globalSearchBox.Visible = visible;
        if (!visible) CloseGlobalSearchPopup();
        if (visible)
        {
            int txtH = _globalSearchBox.PreferredHeight;
            var bounds = new Rectangle(_globalSearchRect.X + 40, _globalSearchRect.Y + (_globalSearchRect.Height - txtH) / 2,
                Math.Max(0, _globalSearchRect.Width - 52), txtH);
            if (_globalSearchBox.Bounds != bounds) _globalSearchBox.Bounds = bounds;
            PositionGlobalSearchPopup();
        }
    }

    private Rectangle CalculateGlobalSearchRectangle()
    {
        int right = ToolbarRightEdge;
        right -= 36 + 16;
        const int btnW = 152;
        int newContentX = right - btnW;
        right = newContentX - 24;
        int x = PadX;
        string[] crumbs = { "CreatorFlow", _projectName, Ui.Label(_authenticatedPage) };
        for (int i = 0; i < crumbs.Length; i++)
        {
            Font font = i == crumbs.Length - 1 ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;
            int availableWidth = Math.Max(0, right - x - (crumbs.Length - i - 1) * 28);
            int measured = TextRenderer.MeasureText(crumbs[i], font, new Size(int.MaxValue, 24),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            x += Math.Min(availableWidth, measured) + 8;
            if (i < crumbs.Length - 1) x += 20 + 8;
        }

        // Căn giữa cân đối ô Tìm kiếm trong khoảng trống giữa Breadcrumb (trái) và cụm nút hành động (phải)
        int minLeft = x + 28;
        int maxRight = right;
        int availW = maxRight - minLeft;
        if (availW < 200) return Rectangle.Empty;
        int searchWidth = Math.Min(420, availW);
        int idealCenterX = (Width - searchWidth) / 2;
        int searchX = Math.Clamp(idealCenterX, minLeft, maxRight - searchWidth);
        return new Rectangle(searchX, (Height - 40) / 2, searchWidth, 40);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _accountAvatar?.Dispose();
            _accountAvatar = null;
            _globalSearchTimer.Stop();
            _globalSearchTimer.Dispose();
            CloseGlobalSearchPopup();
        }
        base.Dispose(disposing);
    }

    private sealed class ImeAwareTextBox : TextBox
    {
        private const int WmImeStartComposition = 0x010D;
        private const int WmImeEndComposition = 0x010E;

        public bool IsImeComposing { get; private set; }
        public event EventHandler? ImeCompositionStarted;
        public event EventHandler? ImeCompositionEnded;

        protected override void WndProc(ref Message m)
        {
            bool started = m.Msg == WmImeStartComposition;
            bool ended = m.Msg == WmImeEndComposition;
            if (started)
            {
                IsImeComposing = true;
                ImeCompositionStarted?.Invoke(this, EventArgs.Empty);
            }

            base.WndProc(ref m);

            if (ended)
            {
                IsImeComposing = false;
                ImeCompositionEnded?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public void UpdateStats(int totalCards, int overdueCount)
    {
        _statsText = overdueCount > 0
            ? string.Format(Ui.T("TopHeaderControl_ContentOverdue"), totalCards, overdueCount)
            : string.Format(Ui.T("TopHeaderControl_InProduction"), totalCards);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool newContentHover = _projectActionsEnabled && _newContentRect.Contains(e.Location);
        bool bellHover = _notificationsEnabled && _bellRect.Contains(e.Location);
        if (newContentHover != _newContentHover || bellHover != _bellHover)
        {
            _newContentHover = newContentHover;
            _bellHover = bellHover;
            Cursor = (newContentHover || bellHover) ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_newContentHover || _bellHover) { _newContentHover = false; _bellHover = false; Cursor = Cursors.Default; Invalidate(); }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left)
        {
            if (_projectActionsEnabled && _newContentRect.Contains(e.Location))
                NewContentClicked?.Invoke(this, EventArgs.Empty);
            else if (_bellRect.Contains(e.Location))
                BellClicked?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(UITheme.White);

        using (var borderPen = new Pen(UITheme.Neutral200, 1f))
            g.DrawLine(borderPen, 0, Height - 1, Width, Height - 1);

        int cy = Height / 2;
        using var bodyFont = new Font("Segoe UI", 10F);
        using var bodyBold = new Font("Segoe UI", 10F, FontStyle.Bold);
        const TextFormatFlags tf = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        // Avatar ở mép phải; chuông (36×36 có nền hover) và nút + Tạo nội dung (40px) nằm đều bên trái avatar.
        int right = ToolbarRightEdge;
        _bellRect = new Rectangle(right - 36, cy - 18, 36, 36);
        if (_bellHover && _notificationsEnabled)
        {
            using var bellBg = new SolidBrush(UITheme.Neutral100);
            using var bellPath = UITheme.CreateRoundedRectanglePath(_bellRect, 8);
            g.FillPath(bellBg, bellPath);
        }
        var bellIconRect = new Rectangle(_bellRect.X + 7, _bellRect.Y + 7, 22, 22);
        UIIcons.Bell(g, bellIconRect, _notificationsEnabled ? (_bellHover ? UITheme.Black : UITheme.Neutral600) : UITheme.Neutral400, 1.8f);
        if (_unreadNotificationCount > 0)
        {
            int badgeD = 12;
            var badgeRect = new Rectangle(bellIconRect.Right - badgeD + 3, bellIconRect.Top - 2, badgeD, badgeD);
            using (var badgeBrush = new SolidBrush(UITheme.Danger))
                g.FillEllipse(badgeBrush, badgeRect);
            string txt = _unreadNotificationCount > 9 ? "9+" : _unreadNotificationCount.ToString();
            using (var badgeFont = new Font("Segoe UI", 7F, FontStyle.Bold))
            using (var badgeTextBrush = new SolidBrush(UITheme.White))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(txt, badgeFont, badgeTextBrush, badgeRect, sf);
            }
        }
        right -= 36 + 16;
        // Nút + Tạo nội dung (CTA chính duy nhất toàn cục, cao 40px đồng bộ với Search & Avatar)
        const int btnW = 152, btnH = 40;
        _newContentRect = new Rectangle(right - btnW, cy - btnH / 2, btnW, btnH);
        using (var btnBrush = new SolidBrush(!_projectActionsEnabled ? UITheme.Neutral200 :
            _newContentHover ? UITheme.Neutral800 : UITheme.Black))
        using (var btnPath = UITheme.CreateRoundedRectanglePath(_newContentRect, 8))
            g.FillPath(btnBrush, btnPath);
        int tW = TextRenderer.MeasureText(g, Ui.Label(NewContentCtaText), UITheme.FontAuthBodySemibold, new Size(int.MaxValue, 20), TextFormatFlags.NoPadding).Width;
        int contentX = _newContentRect.X + (btnW - (16 + 8 + tW)) / 2;
        Color actionColor = _projectActionsEnabled ? UITheme.White : UITheme.Neutral600;
        UIIcons.Plus(g, new Rectangle(contentX, cy - 8, 16, 16), actionColor, 2f);
        TextRenderer.DrawText(g, Ui.Label(NewContentCtaText), UITheme.FontAuthBodySemibold, new Rectangle(contentX + 24, _newContentRect.Y, tW + 6, btnH), actionColor,
            tf | TextFormatFlags.SingleLine);
        right = _newContentRect.X - 24;

        // ===== Trái → phải =====
        int x = PadX;
        string[] crumbs = { "CreatorFlow", _projectName, Ui.Label(_authenticatedPage) };
        for (int i = 0; i < crumbs.Length; i++)
        {
            bool last = i == crumbs.Length - 1;
            var font = last ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;
            int availableWidth = Math.Max(0, right - x - (crumbs.Length - i - 1) * 28);
            int w = Math.Min(availableWidth, TextRenderer.MeasureText(g, crumbs[i], font, new Size(int.MaxValue, 24), TextFormatFlags.NoPadding).Width);
            TextRenderer.DrawText(g, crumbs[i], font, new Rectangle(x, cy - 12, w, 24), last ? UITheme.AuthTextPrimary : UITheme.AuthTextSecondary,
                tf | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            x += w + 8;
            if (!last)
            {
                if (x + 20 <= right)
                    UIIcons.Chevron(g, new Rectangle(x, cy - 10, 20, 20), ChevronDir.Right, UITheme.Neutral400, 1.6f);
                x += 20 + 8;
            }
        }

        // Ô tìm kiếm toàn cục: nền #FAFAFA nghỉ / #FFFFFF khi focus, viền #E5E5E5 → 1.5px #171717 khi focus
        if (!_globalSearchRect.IsEmpty)
        {
            var sr = _globalSearchRect;
            bool focused = _globalSearchBox.Focused;
            using (var sBrush = new SolidBrush(focused ? UITheme.White : UITheme.Neutral50))
            using (var sPen = new Pen(focused ? UITheme.Neutral900 : UITheme.Neutral200, focused ? 1.5f : 1f))
            using (var sPath = UITheme.CreateRoundedRectanglePath(new Rectangle(sr.X, sr.Y, sr.Width - 1, sr.Height - 1), 8))
            {
                g.FillPath(sBrush, sPath);
                g.DrawPath(sPen, sPath);
            }
            UIIcons.Search(g, new Rectangle(sr.X + 12, sr.Y + 11, 18, 18), focused ? UITheme.Neutral900 : UITheme.Neutral400);
        }
    }
}

public sealed class GlobalSearchQueryEventArgs(string query) : EventArgs
{
    public string Query { get; } = query;
}

public sealed class GlobalSearchResultEventArgs(GlobalSearchItemResponse result) : EventArgs
{
    public GlobalSearchItemResponse Result { get; } = result;
}
