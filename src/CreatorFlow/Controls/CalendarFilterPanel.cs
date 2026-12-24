using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Helpers;
using CreatorFlow.Models.Enums;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Nội dung panel "Bộ lọc" của màn Lịch Content: Project / Creator / Platform / Status.
/// Chỉ dựng UI và đọc lựa chọn; CalendarControl quyết định lọc và vẽ lại lịch.
/// </summary>
public sealed class CalendarFilterPanel : UserControl
{
    private const int DesignPanelWidth = 300;
    private const int DesignPad = 16;
    private const int DesignFieldHeight = 40;
    private const int DesignLabelHeight = 18;
    private const int DesignLabelGap = 6;
    private const int DesignRowGap = 14;

    private readonly ComboBox _cboProject = NewCombo(Ui.T("Project"));
    private readonly ComboBox _cboCreator = NewCombo(Ui.T("Creator"));
    private readonly ComboBox _cboPlatform = NewCombo(Ui.T("Platforms"));
    private readonly ComboBox _cboStatus = NewCombo(Ui.T("Status"));
    private readonly FilterFieldSurface _projectSurface;
    private readonly FilterFieldSurface _creatorSurface;
    private readonly FilterFieldSurface _platformSurface;
    private readonly FilterFieldSurface _statusSurface;
    private readonly Label _lblProject = NewLabel(Ui.T("Project"));
    private readonly Label _lblCreator = NewLabel(Ui.T("Creator"));
    private readonly Label _lblPlatform = NewLabel(Ui.T("Platforms"));
    private readonly Label _lblStatus = NewLabel(Ui.T("Status"));
    private readonly SettingsActionButton _btnClear;
    private readonly Panel _comboHost = new();

    private readonly List<long?> _projectIds = new() { null };
    private readonly List<long?> _creatorIds = new() { null };
    private List<ContentStatus> _statusValues = new();

    private bool _suppress;

    /// <summary>Một tiêu chí vừa đổi (CalendarControl lọc lại và cập nhật badge).</summary>
    public event EventHandler? FiltersChanged;

    public CalendarFilterPanel()
    {
        BackColor = UITheme.White;

        _projectSurface = new FilterFieldSurface(_cboProject, Ui.T("WorkspaceSelectAProject"));
        _creatorSurface = new FilterFieldSurface(_cboCreator, Ui.T("WorkspaceSelectACreator"));
        _platformSurface = new FilterFieldSurface(_cboPlatform, Ui.T("ChoosePlatform"));
        _statusSurface = new FilterFieldSurface(_cboStatus, Ui.T("WorkspaceSelectAStatus"));

        _btnClear = new SettingsActionButton
        {
            Name = "btnClearFilters",
            Text = Ui.T("ClearFilters2"),
            Kind = SettingsButtonKind.Secondary,
            Height = DesignFieldHeight,
            TabIndex = 8,
        };
        _btnClear.Click += (_, _) => Reset();

        _cboProject.SelectedIndexChanged += (_, _) => RaiseChanged();
        _cboCreator.SelectedIndexChanged += (_, _) => RaiseChanged();
        _cboPlatform.SelectedIndexChanged += (_, _) => RaiseChanged();
        _cboStatus.SelectedIndexChanged += (_, _) => RaiseChanged();

        _comboHost.SetBounds(-2000, -2000, 1, 1);
        _comboHost.TabStop = false;
        foreach (ComboBox combo in new[] { _cboProject, _cboCreator, _cboPlatform, _cboStatus })
        {
            combo.SetBounds(0, 0, 1, 1);
            combo.TabStop = false;
            _comboHost.Controls.Add(combo);
        }

        Controls.Add(_lblProject);
        Controls.Add(_lblCreator);
        Controls.Add(_lblPlatform);
        Controls.Add(_lblStatus);
        Controls.Add(_projectSurface);
        Controls.Add(_creatorSurface);
        Controls.Add(_platformSurface);
        Controls.Add(_statusSurface);
        Controls.Add(_btnClear);
        Controls.Add(_comboHost);

        HandleCreated += (_, _) => ArrangeLayout();
        DpiChangedAfterParent += (_, _) => ArrangeLayout();
        ArrangeLayout();
    }

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    private void ArrangeLayout()
    {
        if (IsDisposed) return;
        int pad = S(DesignPad);
        int labelH = S(DesignLabelHeight);
        int labelGap = S(DesignLabelGap);
        int fieldH = S(DesignFieldHeight);
        int rowGap = S(DesignRowGap);
        int fieldW = S(DesignPanelWidth - DesignPad * 2);
        int y = pad;

        void Place(Label label, FilterFieldSurface surface, int tabIndex)
        {
            label.SetBounds(pad, y, fieldW, labelH);
            y += labelH + labelGap;
            surface.SetBounds(pad, y, fieldW, fieldH);
            surface.TabIndex = tabIndex;
            y += fieldH + rowGap;
        }

        Place(_lblProject, _projectSurface, 0);
        Place(_lblCreator, _creatorSurface, 2);
        Place(_lblPlatform, _platformSurface, 4);
        Place(_lblStatus, _statusSurface, 6);

        int clearY = y - rowGap + S(4);
        _btnClear.SetBounds(pad, clearY, fieldW, fieldH);
        Size = new Size(pad * 2 + fieldW, clearY + fieldH + pad);
        Invalidate();
    }

    public long? ProjectId => SelectedId(_cboProject, _projectIds);
    public long? CreatorId => SelectedId(_cboCreator, _creatorIds);
    public string? Platform => _cboPlatform.SelectedIndex <= 0 ? null : _cboPlatform.SelectedItem as string;

    public ContentStatus? Status =>
        _cboStatus.SelectedIndex > 0 && _cboStatus.SelectedIndex < _statusValues.Count
            ? _statusValues[_cboStatus.SelectedIndex]
            : null;

    /// <summary>Số tiêu chí đang bật (để hiện badge trên nút "Bộ lọc").</summary>
    public int ActiveCount =>
        (ProjectId is null ? 0 : 1) + (CreatorId is null ? 0 : 1) +
        (Platform is null ? 0 : 1) + (Status is null ? 0 : 1);

    /// <summary>Có dropdown con nào đang mở hoặc vừa mới đóng trong cùng lượt click hay không.</summary>
    internal bool HasOpenDropdown =>
        _projectSurface.IsMenuOpen || _creatorSurface.IsMenuOpen ||
        _platformSurface.IsMenuOpen || _statusSurface.IsMenuOpen;

    /// <summary>Điểm màn hình có nằm trong một dropdown con đang mở hay không.</summary>
    internal bool ContainsDropdownScreenPoint(Point screenPoint) =>
        _projectSurface.ContainsMenuScreenPoint(screenPoint) ||
        _creatorSurface.ContainsMenuScreenPoint(screenPoint) ||
        _platformSurface.ContainsMenuScreenPoint(screenPoint) ||
        _statusSurface.ContainsMenuScreenPoint(screenPoint);

    /// <summary>Đóng tất cả dropdown con đang mở (nếu có).</summary>
    internal void CloseDropdowns()
    {
        _projectSurface.CloseMenu();
        _creatorSurface.CloseMenu();
        _platformSurface.CloseMenu();
        _statusSurface.CloseMenu();
    }

    /// <summary>Danh sách Status cố định (mục đầu tiên là "Tất cả").</summary>
    public void SetStatuses(IReadOnlyList<(string Label, ContentStatus Status)> items)
    {
        _suppress = true;
        try
        {
            _statusValues = items.Skip(1).Select(i => i.Status).ToList();
            _cboStatus.Items.Clear();
            _cboStatus.Items.AddRange(items.Select(i => i.Label).ToArray());
            _cboStatus.SelectedIndex = 0;
        }
        finally
        {
            _suppress = false;
        }
    }

    /// <summary>Danh sách Platform cố định (mục đầu tiên là "Tất cả").</summary>
    public void SetPlatforms(IReadOnlyList<string> platforms)
    {
        _suppress = true;
        try
        {
            _cboPlatform.Items.Clear();
            _cboPlatform.Items.AddRange(platforms.ToArray());
            _cboPlatform.SelectedIndex = 0;
        }
        finally
        {
            _suppress = false;
        }
    }

    /// <summary>Dựng lại danh sách Project từ dữ liệu, giữ lựa chọn hiện tại nếu còn.</summary>
    public void SetProjects(IReadOnlyList<(long Id, string Name)> projects)
    {
        long? selected = ProjectId;
        _suppress = true;
        try
        {
            _projectIds.Clear();
            _projectIds.Add(null);
            _cboProject.Items.Clear();
            _cboProject.Items.Add(Ui.T("AllProjects"));
            foreach ((long id, string name) in projects)
            {
                _projectIds.Add(id);
                _cboProject.Items.Add(name);
            }
            int index = selected is { } value ? _projectIds.IndexOf(value) : 0;
            _cboProject.SelectedIndex = index >= 0 ? index : 0;
        }
        finally
        {
            _suppress = false;
        }
    }

    /// <summary>Dựng lại danh sách Creator từ dữ liệu, giữ lựa chọn hiện tại nếu còn.</summary>
    public void SetCreators(IReadOnlyList<(long Id, string Name)> creators)
    {
        long? selected = CreatorId;
        _suppress = true;
        try
        {
            _creatorIds.Clear();
            _creatorIds.Add(null);
            _cboCreator.Items.Clear();
            _cboCreator.Items.Add(Ui.T("AllCreators2"));
            foreach ((long id, string name) in creators)
            {
                _creatorIds.Add(id);
                _cboCreator.Items.Add(name);
            }
            int index = selected is { } value ? _creatorIds.IndexOf(value) : 0;
            _cboCreator.SelectedIndex = index >= 0 ? index : 0;
        }
        finally
        {
            _suppress = false;
        }
    }

    /// <summary>Đưa mọi tiêu chí về "Tất cả" và báo cho CalendarControl lọc lại.</summary>
    public void Reset()
    {
        _suppress = true;
        try
        {
            _cboProject.SelectedIndex = 0;
            _cboCreator.SelectedIndex = 0;
            _cboPlatform.SelectedIndex = 0;
            _cboStatus.SelectedIndex = 0;
        }
        finally
        {
            _suppress = false;
        }
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        if (!_suppress) FiltersChanged?.Invoke(this, EventArgs.Empty);
    }

    private static long? SelectedId(ComboBox combo, List<long?> ids) =>
        combo.SelectedIndex > 0 && combo.SelectedIndex < ids.Count ? ids[combo.SelectedIndex] : null;

    private static Label NewLabel(string text) => new()
    {
        Text = text,
        AutoSize = false,
        AutoEllipsis = false,
        Font = UITheme.FontAuthLabel,
        ForeColor = UITheme.Neutral600,
        BackColor = UITheme.White,
        TextAlign = ContentAlignment.MiddleLeft,
        UseMnemonic = false,
    };

    private static ComboBox NewCombo(string accessibleName) => new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        FlatStyle = FlatStyle.Flat,
        Font = UITheme.FontAuthBody,
        BackColor = UITheme.White,
        ForeColor = UITheme.AuthTextPrimary,
        IntegralHeight = false,
        TabStop = false,
        AccessibleName = accessibleName,
    };

    private sealed class FilterFieldSurface : Control
    {
        private readonly ComboBox combo;
        private ContextMenuStrip? menu;
        private long menuClosedTick;
        private bool hovered;
        private bool focused;
        private bool menuOpen;
        private Color currentBorder = UITheme.Neutral300;
        private Color targetBorder = UITheme.Neutral300;

        public FilterFieldSurface(ComboBox combo, string accessibleName)
        {
            this.combo = combo;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            DoubleBuffered = true;
            TabStop = true;
            Cursor = combo.Enabled ? Cursors.Hand : Cursors.Default;
            AccessibleRole = AccessibleRole.ComboBox;
            AccessibleName = accessibleName;
            BackColor = UITheme.White;

            combo.SelectedIndexChanged += (_, _) => Invalidate();
            combo.EnabledChanged += (_, _) =>
            {
                Cursor = IsEnabled ? Cursors.Hand : Cursors.Default;
                TransitionVisual(false);
            };
            MouseEnter += (_, _) => SetHover(true);
            MouseLeave += (_, _) => CheckHoverLeave();
            GotFocus += (_, _) => { focused = true; TransitionVisual(true); };
            LostFocus += (_, _) => { focused = false; TransitionVisual(true); };
            DpiChangedAfterParent += (_, _) => Invalidate();
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        private bool IsEnabled => Enabled && combo.Enabled;

        private bool IsActive => focused || menuOpen;

        internal bool IsMenuOpen => menuOpen || menu is { Visible: true };

        internal bool ContainsMenuScreenPoint(Point screenPoint) =>
            menu is { Visible: true } popup && popup.Bounds.Contains(screenPoint);

        internal void CloseMenu()
        {
            if (menu is { Visible: true } popup) popup.Close();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            hovered = false;
            focused = false;
            Cursor = IsEnabled ? Cursors.Hand : Cursors.Default;
            TransitionVisual(false);
        }

        private void SetHover(bool value)
        {
            if (hovered == value) return;
            hovered = value;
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
            if (!IsEnabled) return UITheme.Neutral200;
            if (IsActive) return UITheme.Neutral900;
            if (hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        private void TransitionVisual(bool animate)
        {
            Color next = ResolveBorder();
            if (next.ToArgb() == targetBorder.ToArgb())
            {
                Invalidate();
                return;
            }
            Color from = currentBorder;
            targetBorder = next;
            if (!animate || !IsHandleCreated)
            {
                currentBorder = targetBorder;
                Invalidate();
                return;
            }
            UiTheme.AnimateColor(this, from, next, c =>
            {
                currentBorder = c;
                Invalidate();
            }, 120);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !IsEnabled) return;
            Focus();
            if (Environment.TickCount64 - menuClosedTick < 180) return;
            OpenMenu();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!IsEnabled) return;
            if (e.KeyCode is Keys.F4 or Keys.Space or Keys.Enter || (e.Alt && e.KeyCode == Keys.Down))
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (Environment.TickCount64 - menuClosedTick < 180) return;
                OpenMenu();
            }
        }

        private ContextMenuStrip EnsureMenu()
        {
            if (menu is not null) return menu;
            menu = new ContextMenuStrip
            {
                Renderer = new ContentDetailPanel.MonochromeMenuRenderer(),
                ShowImageMargin = false,
                ShowCheckMargin = false,
                ShowItemToolTips = true,
                Font = UITheme.FontAuthBody,
                BackColor = UITheme.White,
                Padding = new Padding(0, S(2), 0, S(2)),
            };
            menu.Opened += (_, _) =>
            {
                menuOpen = true;
                TransitionVisual(false);
            };
            menu.Closed += (_, _) =>
            {
                menuClosedTick = Environment.TickCount64;
                menuOpen = false;
                TransitionVisual(true);
            };
            return menu;
        }

        private void OpenMenu()
        {
            if (!IsEnabled || combo.Items.Count == 0) return;
            ContextMenuStrip popup = EnsureMenu();
            if (popup.Visible)
            {
                popup.Close();
                return;
            }

            // Giới hạn bề rộng popup theo màn hình; tên quá dài sẽ được cắt bằng dấu "…".
            int workingW = Screen.FromControl(this).WorkingArea.Width;
            int hardMaxW = Math.Max(S(160), Math.Min(Math.Max(Width, S(300)), workingW - S(24)));
            int maxW = Math.Max(Width, S(140));
            for (int i = 0; i < combo.Items.Count; i++)
            {
                string text = combo.Items[i]?.ToString() ?? string.Empty;
                if (text.Length == 0) continue;
                int w = MeasureTextWidth(text, UITheme.FontAuthBody) + S(32);
                if (w > maxW) maxW = w;
            }
            maxW = Math.Min(maxW, hardMaxW);
            int itemW = Math.Max(S(110), maxW - 2);
            int itemH = S(32);

            popup.SuspendLayout();
            popup.Items.Clear();
            for (int i = 0; i < combo.Items.Count; i++)
            {
                int capturedIndex = i;
                string itemText = combo.Items[i]?.ToString() ?? string.Empty;
                int textW = MeasureTextWidth(itemText, UITheme.FontAuthBody);
                var menuItem = new ToolStripMenuItem(itemText)
                {
                    Checked = i == combo.SelectedIndex,
                    AutoSize = false,
                    Size = new Size(itemW, itemH),
                    Font = UITheme.FontAuthBody,
                    ForeColor = UITheme.AuthTextPrimary,
                    ToolTipText = textW + S(20) > itemW ? itemText : string.Empty,
                };
                menuItem.Click += (_, _) =>
                {
                    if (combo.SelectedIndex != capturedIndex)
                        combo.SelectedIndex = capturedIndex;
                    Invalidate();
                };
                popup.Items.Add(menuItem);
            }
            // Tối đa ~8 mục hiển thị, các mục còn lại cuộn bằng mũi tên của menu / con lăn chuột.
            popup.MaximumSize = new Size(maxW, S(32 * 8 + 12));
            popup.MinimumSize = new Size(maxW, 0);
            popup.ResumeLayout(true);
            popup.Show(this, new Point(0, Height + S(4)));
        }

        private static int MeasureTextWidth(string text, Font font) =>
            TextRenderer.MeasureText(text, font, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Parent?.BackColor ?? UITheme.White);

            bool enabled = IsEnabled;
            bool active = IsActive && enabled;
            float scale = DeviceDpi / 96f;
            float strokeWidth = active ? 1.5f : 1f;
            float stroke = Math.Max(1f, strokeWidth * scale);
            int inset = active ? 2 : 1;
            int radius = Math.Max(1, S(8));
            var rect = new Rectangle(inset, inset,
                Math.Max(1, Width - inset * 2 - 1), Math.Max(1, Height - inset * 2 - 1));
            using (var path = UITheme.CreateRoundedRectanglePath(rect, radius))
            using (var fill = new SolidBrush(enabled ? UITheme.White : UITheme.Neutral100))
            using (var pen = new Pen(enabled ? currentBorder : UITheme.Neutral200, stroke))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            string display = combo.SelectedItem?.ToString() ?? string.Empty;
            int padL = S(12);
            int padR = S(36);
            TextRenderer.DrawText(g, display, UITheme.FontAuthBody,
                new Rectangle(padL, 0, Math.Max(4, Width - padL - padR), Height),
                enabled ? UITheme.AuthTextPrimary : UITheme.Neutral400,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            int iconSz = S(16);
            int iconRight = S(12);
            var chevron = new Rectangle(Width - iconRight - iconSz, (Height - iconSz) / 2, iconSz, iconSz);
            UIIcons.Chevron(g, chevron, ChevronDir.Down,
                enabled ? UITheme.Neutral600 : UITheme.Neutral400, 1.6f);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                menu?.Dispose();
                menu = null;
            }
            base.Dispose(disposing);
        }
    }
}
