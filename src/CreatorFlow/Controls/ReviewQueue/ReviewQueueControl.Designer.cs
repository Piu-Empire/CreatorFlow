#nullable enable
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Helpers;
using CreatorFlow.Models;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls.ReviewQueue;

partial class ReviewQueueControl
{
    private const int CardMinHeight = 420;
    private const int FooterHeightNormal = 48;
    private const int FooterHeightStacked = 76;

    private bool _arranging;
    private bool _pendingLayout;
    private bool _scrollSyncScheduled;
    private int _layoutRetryBudget;

    private System.ComponentModel.IContainer? components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null)
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SuspendLayout();

        Dock = DockStyle.Fill;
        BackColor = UITheme.Neutral50;
        Font = UITheme.FontAuthBody;
        Padding = Padding.Empty;
        AutoScroll = true;
        DoubleBuffered = true;
        Name = "ReviewQueueControl";
        Size = new Size(1600, 900);

        lblTitle = new Label
        {
            Name = "lblTitle",
            Text = Ui.T("ReviewQueue"),
            AutoSize = false,
            Font = UITheme.FontAuthTitle,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.Neutral50,
            UseMnemonic = false,
            TabIndex = 0,
        };
        lblDesc = new Label
        {
            Name = "lblDesc",
            Text = Ui.T("WorkspaceReviewAndApprovePendingContentInThis"),
            AutoSize = false,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.Neutral50,
            UseMnemonic = false,
            TabIndex = 1,
        };

        searchBox = new ReviewQueueSearchField
        {
            Name = "searchBox",
            PlaceholderText = Ui.T("WorkspaceSearchByCodeTitleOrSubmitter"),
            TabIndex = 2,
        };
        btnRefresh = new SettingsActionButton
        {
            Name = "btnRefresh",
            Text = Ui.T("Refresh"),
            Kind = SettingsButtonKind.Secondary,
            Height = 40,
            TabIndex = 3,
        };
        btnOpenReview = new SettingsActionButton
        {
            Name = "btnOpenReview",
            Text = Ui.T("Review"),
            Kind = SettingsButtonKind.Primary,
            Height = 40,
            Enabled = false,
            TabIndex = 4,
        };

        pnlQueueCard = new ReviewQueueCardPanel
        {
            Name = "pnlQueueCard",
            TabIndex = 5,
        };
        tableView = new ReviewQueueTableView
        {
            Name = "tableView",
            TabIndex = 0,
        };
        pnlFooter = new ReviewQueueFooterPanel
        {
            Name = "pnlFooter",
            TabIndex = 1,
        };
        lblSummary = new Label
        {
            Name = "lblSummary",
            Text = Ui.T("WorkspaceLoading"),
            AutoSize = false,
            AutoEllipsis = true,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.Neutral50,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false,
            TabIndex = 0,
        };
        lblHint = new Label
        {
            Name = "lblHint",
            Text = Ui.T("WorkspaceSelectARowOrDoubleClickTo"),
            AutoSize = false,
            AutoEllipsis = true,
            Font = UITheme.FontAuthError,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.Neutral50,
            TextAlign = ContentAlignment.MiddleRight,
            UseMnemonic = false,
            TabIndex = 1,
        };

        pnlState = new Panel
        {
            Name = "pnlState",
            BackColor = UITheme.White,
            Visible = false,
            TabIndex = 2,
        };
        lblStateTitle = new Label
        {
            Name = "lblStateTitle",
            Text = Ui.T("Status"),
            AutoSize = false,
            Font = UITheme.FontAuthBodySemibold,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.White,
            TextAlign = ContentAlignment.MiddleCenter,
            UseMnemonic = false,
            TabIndex = 0,
        };
        lblStateSub = new Label
        {
            Name = "lblStateSub",
            Text = Ui.T("Details"),
            AutoSize = false,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            TextAlign = ContentAlignment.MiddleCenter,
            UseMnemonic = false,
            TabIndex = 1,
        };
        btnState = new SettingsActionButton
        {
            Name = "btnState",
            Text = Ui.T("Retry"),
            Kind = SettingsButtonKind.Secondary,
            Height = 40,
            TabIndex = 2,
        };

        pnlFooter.Controls.Add(lblSummary);
        pnlFooter.Controls.Add(lblHint);
        pnlState.Controls.Add(lblStateTitle);
        pnlState.Controls.Add(lblStateSub);
        pnlState.Controls.Add(btnState);

        pnlQueueCard.Controls.Add(tableView);
        pnlQueueCard.Controls.Add(pnlFooter);
        pnlQueueCard.Controls.Add(pnlState);
        pnlState.BringToFront();

        Controls.Add(lblTitle);
        Controls.Add(lblDesc);
        Controls.Add(searchBox);
        Controls.Add(btnRefresh);
        Controls.Add(btnOpenReview);
        Controls.Add(pnlQueueCard);

        ResumeLayout(true);

        SizeChanged += (_, _) => RequestLayout();
        HandleCreated += (_, _) => RequestLayout();
        VisibleChanged += (_, _) => { if (Visible) RequestLayout(); };
        DpiChangedAfterParent += (_, _) => RequestLayout();
        pnlState.Resize += (_, _) => ArrangeState();
    }

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    private static int MeasureLine(string text, Font font) =>
        TextRenderer.MeasureText(text, font, Size.Empty,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Height + 2;

    private static int MeasureWrapped(string text, Font font, int width)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        return TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), 0),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
    }

    private static int MeasureTextWidth(string text, Font font) =>
        TextRenderer.MeasureText(text, font, Size.Empty,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;

    private void RequestLayout()
    {
        if (IsDisposed) return;
        if (_arranging) { _pendingLayout = true; return; }
        ArrangePage();
    }

    private void ScheduleScrollSync()
    {
        if (_scrollSyncScheduled || IsDisposed || !IsHandleCreated) return;
        _scrollSyncScheduled = true;
        BeginInvoke(new Action(() =>
        {
            _scrollSyncScheduled = false;
            if (IsDisposed) return;
            AdjustFormScrollbars(AutoScroll);
        }));
    }

    private void ArrangePage()
    {
        if (_arranging || IsDisposed) return;
        if (ClientSize.Width <= S(96) || ClientSize.Height <= S(120)) return;

        _arranging = true;
        try
        {
            _pendingLayout = false;
            int marginX = S(32);
            int marginTop = S(14);
            int marginBottom = S(28);
            int contentW = Math.Max(S(280), Math.Min(S(1440), ClientSize.Width - marginX * 2));
            int left = marginX + Math.Max(0, (ClientSize.Width - marginX * 2 - contentW) / 2);
            int scrollY = AutoScrollPosition.Y;
            int y = marginTop;

            int titleH = Math.Max(S(36), MeasureLine(lblTitle.Text, lblTitle.Font));
            lblTitle.SetBounds(left, y + scrollY, contentW, titleH);
            y += titleH + S(2);

            int descH = Math.Max(S(20), MeasureWrapped(lblDesc.Text, lblDesc.Font, contentW));
            lblDesc.SetBounds(left, y + scrollY, contentW, descH);
            y += descH + S(14);

            int toolbarH = ArrangeToolbar(left, y, contentW, scrollY);
            y += toolbarH + S(16);

            int availableH = ClientSize.Height - y - marginBottom;
            int cardH = Math.Max(S(CardMinHeight), availableH);
            pnlQueueCard.SetBounds(left, y + scrollY, contentW, cardH);
            ArrangeCard(contentW, cardH);

            int totalHeight = y + cardH + marginBottom;
            var target = new Size(0, totalHeight);
            if (AutoScrollMinSize != target)
            {
                AutoScrollMinSize = target;
                ScheduleScrollSync();
            }
        }
        finally
        {
            _arranging = false;
            if (_pendingLayout && !IsDisposed)
            {
                _pendingLayout = false;
                if (IsHandleCreated) BeginInvoke(new Action(RequestLayout));
                else if (_layoutRetryBudget++ < 8) RequestLayout();
                else _layoutRetryBudget = 0;
            }
            else
            {
                _layoutRetryBudget = 0;
            }
        }
    }

    private int ArrangeToolbar(int left, int top, int contentW, int scrollY)
    {
        int buttonH = S(40);
        int gap = S(10);
        int rowGap = S(10);

        int refreshW = Math.Max(S(112), btnRefresh.PreferredWidth);
        int reviewW = Math.Max(S(132), btnOpenReview.PreferredWidth);
        int searchMin = S(220);
        int searchPreferred = S(360);
        int actionsW = refreshW + gap + reviewW;

        if (contentW >= searchMin + S(16) + actionsW)
        {
            int searchW = Math.Clamp(contentW - actionsW - S(16), searchMin, searchPreferred);
            searchBox.SetBounds(left, top + scrollY, searchW, buttonH);
            int rightX = left + contentW;
            btnOpenReview.SetBounds(rightX - reviewW, top + scrollY, reviewW, buttonH);
            btnRefresh.SetBounds(rightX - reviewW - gap - refreshW, top + scrollY, refreshW, buttonH);
            return buttonH;
        }

        searchBox.SetBounds(left, top + scrollY, contentW, buttonH);
        int row2Y = top + buttonH + rowGap;
        if (actionsW <= contentW)
        {
            int rightX = left + contentW;
            btnOpenReview.SetBounds(rightX - reviewW, row2Y + scrollY, reviewW, buttonH);
            btnRefresh.SetBounds(rightX - reviewW - gap - refreshW, row2Y + scrollY, refreshW, buttonH);
            return buttonH * 2 + rowGap;
        }

        int halfW = Math.Max(S(80), (contentW - gap) / 2);
        btnRefresh.SetBounds(left, row2Y + scrollY, halfW, buttonH);
        btnOpenReview.SetBounds(left + contentW - halfW, row2Y + scrollY, halfW, buttonH);
        return buttonH * 2 + rowGap;
    }

    private void ArrangeCard(int cardW, int cardH)
    {
        int padX = S(20);
        int footerW = Math.Max(1, cardW - 2);
        int summaryW = MeasureTextWidth(lblSummary.Text, lblSummary.Font);
        int hintW = MeasureTextWidth(lblHint.Text, lblHint.Font);
        bool stacked = padX * 2 + summaryW + S(24) + hintW > footerW;
        int footerH = S(stacked ? FooterHeightStacked : FooterHeightNormal);
        int footerTop = cardH - 1 - footerH;
        int bodyH = Math.Max(1, footerTop - 1);

        tableView.SetBounds(1, 1, footerW, bodyH);
        pnlState.SetBounds(1, 1, footerW, bodyH);
        pnlFooter.SetBounds(1, footerTop, footerW, footerH);
        pnlQueueCard.ClipChildren();

        ArrangeFooter(footerW, footerH, stacked, padX);
        if (pnlState.Visible) ArrangeState();
    }

    private void ArrangeFooter(int footerW, int footerH, bool stacked, int padX)
    {
        int innerW = Math.Max(S(60), footerW - padX * 2);
        int lineH = Math.Max(S(20), MeasureLine("Ag", lblSummary.Font));

        if (!stacked)
        {
            int hintW = Math.Min(innerW / 2, MeasureTextWidth(lblHint.Text, lblHint.Font) + S(8));
            int summaryW = Math.Max(S(60), innerW - hintW - S(16));
            int y = (footerH - lineH) / 2;
            lblSummary.TextAlign = ContentAlignment.MiddleLeft;
            lblSummary.SetBounds(padX, y, summaryW, lineH);
            lblHint.TextAlign = ContentAlignment.MiddleRight;
            lblHint.SetBounds(footerW - padX - hintW, y, hintW, lineH);
            return;
        }

        lblSummary.TextAlign = ContentAlignment.MiddleLeft;
        lblSummary.SetBounds(padX, S(12), innerW, lineH);
        lblHint.TextAlign = ContentAlignment.MiddleLeft;
        lblHint.SetBounds(padX, S(14) + lineH, innerW, lineH);
    }

    private void ArrangeState()
    {
        if (pnlState.Width <= 0 || pnlState.Height <= 0) return;

        int padX = S(24);
        int innerW = Math.Max(S(80), pnlState.ClientSize.Width - padX * 2);
        int titleH = Math.Max(S(22), MeasureLine(lblStateTitle.Text, lblStateTitle.Font));
        int subH = lblStateSub.Visible && lblStateSub.Text.Length > 0
            ? Math.Max(S(18), MeasureWrapped(lblStateSub.Text, lblStateSub.Font, Math.Min(innerW, S(480))))
            : 0;
        int btnH = btnState.Visible ? S(40) : 0;
        int gap1 = subH > 0 ? S(8) : 0;
        int gap2 = btnH > 0 ? S(16) : 0;
        int totalH = titleH + gap1 + subH + gap2 + btnH;
        int top = Math.Max(S(16), (pnlState.ClientSize.Height - totalH) / 2);

        lblStateTitle.SetBounds(padX, top, innerW, titleH);
        int y = top + titleH + gap1;
        if (subH > 0)
        {
            int subW = Math.Min(innerW, S(480));
            lblStateSub.SetBounds(padX + (innerW - subW) / 2, y, subW, subH);
            y += subH + gap2;
        }
        else
        {
            lblStateSub.SetBounds(padX, y, innerW, 0);
            y += gap2;
        }

        if (btnH > 0)
        {
            int btnW = Math.Max(S(124), btnState.PreferredWidth);
            btnState.SetBounds(padX + (innerW - btnW) / 2, y, btnW, btnH);
        }
    }

    // =========================================================================
    // Nested UI Surfaces (Monochrome Editorial — không chạm shared component)
    // =========================================================================

    private sealed class ReviewQueueCardPanel : Panel
    {
        public ReviewQueueCardPanel()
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
                Region? old = child.Region;
                if (child.Width <= 2 || child.Height <= 2)
                {
                    child.Region = null;
                    old?.Dispose();
                    continue;
                }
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

    private sealed class ReviewQueueFooterPanel : Panel
    {
        public ReviewQueueFooterPanel()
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

    private sealed class ReviewQueueSearchField : Panel
    {
        private readonly TextBox _box = new();
        private bool _hovered;
        private bool _clearHovered;
        private bool _focused;
        private Color _currentBorder = UITheme.Neutral300;
        private Color _targetBorder = UITheme.Neutral300;

        public new event EventHandler? TextChanged;

        public string QueryText => _box.Text.Trim();

        public string PlaceholderText
        {
            get => _box.PlaceholderText;
            set => _box.PlaceholderText = value;
        }

        public void Clear()
        {
            if (_box.Text.Length == 0) return;
            _box.Clear();
            LayoutInput();
            Invalidate();
        }

        public ReviewQueueSearchField()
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
            _box.AccessibleName = Ui.T("WorkspaceSearchPendingReviews");
            _box.TextChanged += (_, e) =>
            {
                LayoutInput();
                Invalidate();
                TextChanged?.Invoke(this, e);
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
            float strokeWidth = strong ? 1.5f : 1f;
            float stroke = Math.Max(1f, strokeWidth * scale);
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
                    crossSz,
                    crossSz);
                UIIcons.Close(g, crossRect, _clearHovered ? UITheme.AuthTextPrimary : UITheme.Neutral400, 1.6f);
            }
        }
    }

    /// <summary>
    /// Bảng danh sách chờ duyệt vẽ GDI+ đơn sắc (không dùng ListView mặc định của Windows,
    /// không kẻ ô dọc thô, không highlight xanh dương).
    /// </summary>
    private sealed class ReviewQueueTableView : Control
    {
        private readonly List<ReviewQueueItem> _rows = new();
        private readonly ToolTip _toolTip = new();
        private int _selectedIndex = -1;
        private int _hoverIndex = -1;
        private int _scrollY;
        private bool _draggingThumb;
        private int _dragStartMouseY;
        private int _dragStartScrollY;
        private bool _thumbHovered;
        private string _activeTip = string.Empty;

        public event EventHandler? SelectionChanged;
        public event EventHandler? RowActivated;

        public ReviewQueueItem? SelectedItem =>
            _selectedIndex >= 0 && _selectedIndex < _rows.Count ? _rows[_selectedIndex] : null;

        public ReviewQueueTableView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            DoubleBuffered = true;
            TabStop = true;
            BackColor = UITheme.White;
            Font = UITheme.FontAuthBody;
            AccessibleRole = AccessibleRole.Table;
            AccessibleName = Ui.T("WorkspacePendingReviews");
            DpiChangedAfterParent += (_, _) => { ClampScroll(); Invalidate(); };
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);
        private int HeaderHeight => S(42);
        private int RowHeight => S(54);
        private int ScrollBarGutter => S(12);
        private int TotalContentHeight => _rows.Count * RowHeight;
        private int ViewportHeight => Math.Max(0, Height - HeaderHeight);
        private int MaxScrollY => Math.Max(0, TotalContentHeight - ViewportHeight);

        public void SetItems(IReadOnlyList<ReviewQueueItem> items, long? preferredContentId)
        {
            _rows.Clear();
            _rows.AddRange(items);
            _hoverIndex = -1;

            int nextSelected = -1;
            if (preferredContentId is long targetId)
            {
                nextSelected = _rows.FindIndex(r => r.ContentId == targetId);
            }
            if (nextSelected < 0 && _rows.Count > 0)
            {
                nextSelected = 0;
            }

            _selectedIndex = nextSelected;
            ClampScroll();
            EnsureIndexVisible(_selectedIndex);
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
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
        }

        private void ClampScroll()
        {
            _scrollY = Math.Clamp(_scrollY, 0, MaxScrollY);
        }

        private void EnsureIndexVisible(int index)
        {
            if (index < 0 || index >= _rows.Count || ViewportHeight <= 0) return;
            int rowTop = index * RowHeight;
            int rowBottom = rowTop + RowHeight;
            if (rowTop < _scrollY)
                _scrollY = rowTop;
            else if (rowBottom > _scrollY + ViewportHeight)
                _scrollY = rowBottom - ViewportHeight;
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

        private int HitTestRow(Point location)
        {
            if (location.Y < HeaderHeight || location.Y >= Height || _rows.Count == 0) return -1;
            if (MaxScrollY > 0 && location.X >= Width - ScrollBarGutter) return -1;
            int idx = (location.Y - HeaderHeight + _scrollY) / RowHeight;
            return idx >= 0 && idx < _rows.Count ? idx : -1;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (MaxScrollY <= 0) return;
            int step = Math.Max(S(24), RowHeight);
            int delta = -Math.Sign(e.Delta) * step;
            int next = Math.Clamp(_scrollY + delta, 0, MaxScrollY);
            if (next != _scrollY)
            {
                _scrollY = next;
                UpdateHoverAt(PointToClient(Cursor.Position));
                Invalidate();
            }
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
            Cursor = row >= 0 || _thumbHovered ? Cursors.Hand : Cursors.Default;
            if (row != _hoverIndex)
            {
                _hoverIndex = row;
                Invalidate();
            }

            string tip = string.Empty;
            if (row >= 0 && row < _rows.Count)
            {
                ReviewQueueItem item = _rows[row];
                (_, int titleW, _, _, _) = ComputeColumns(UsableRowWidth);
                int measured = TextRenderer.MeasureText(item.ContentTitle, UITheme.FontAuthBodySemibold, Size.Empty,
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
                if (measured > Math.Max(16, titleW - S(16)))
                    tip = $"{item.ContentCode} — {item.ContentTitle}";
            }
            if (tip != _activeTip)
            {
                _activeTip = tip;
                _toolTip.SetToolTip(this, tip);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1 || _thumbHovered)
            {
                _hoverIndex = -1;
                _thumbHovered = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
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

            int hit = HitTestRow(e.Location);
            if (hit >= 0 && hit != _selectedIndex)
            {
                _selectedIndex = hit;
                EnsureIndexVisible(_selectedIndex);
                Invalidate();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_draggingThumb)
            {
                _draggingThumb = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left) return;
            int hit = HitTestRow(e.Location);
            if (hit >= 0)
            {
                if (hit != _selectedIndex)
                {
                    _selectedIndex = hit;
                    SelectionChanged?.Invoke(this, EventArgs.Empty);
                }
                Invalidate();
                RowActivated?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_rows.Count == 0) return;

            if (e.KeyCode == Keys.Enter && _selectedIndex >= 0)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                RowActivated?.Invoke(this, EventArgs.Empty);
                return;
            }

            int pageRows = Math.Max(1, ViewportHeight / Math.Max(1, RowHeight));
            int next = e.KeyCode switch
            {
                Keys.Up => Math.Max(0, _selectedIndex <= 0 ? 0 : _selectedIndex - 1),
                Keys.Down => Math.Min(_rows.Count - 1, _selectedIndex < 0 ? 0 : _selectedIndex + 1),
                Keys.Home => 0,
                Keys.End => _rows.Count - 1,
                Keys.PageUp => Math.Max(0, (_selectedIndex < 0 ? 0 : _selectedIndex) - pageRows),
                Keys.PageDown => Math.Min(_rows.Count - 1, (_selectedIndex < 0 ? 0 : _selectedIndex) + pageRows),
                _ => _selectedIndex,
            };

            if (next != _selectedIndex && next >= 0)
            {
                e.Handled = true;
                _selectedIndex = next;
                EnsureIndexVisible(_selectedIndex);
                Invalidate();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private int UsableRowWidth => Math.Max(S(240), Width - (MaxScrollY > 0 ? ScrollBarGutter : 0));

        private (int CodeW, int TitleW, int SubmitterW, int TimeW, int RoundW) ComputeColumns(int totalW)
        {
            int padX = S(20);
            int avail = Math.Max(S(200), totalW - padX * 2);

            if (avail < S(520))
            {
                int codeNarrow = S(88);
                int roundNarrow = S(78);
                int subNarrow = Math.Max(S(110), avail * 26 / 100);
                int titleNarrow = Math.Max(S(96), avail - codeNarrow - subNarrow - roundNarrow);
                return (codeNarrow, titleNarrow, subNarrow, 0, roundNarrow);
            }

            int codeW = S(108);
            int roundW = S(98);
            int timeW = S(156);
            int submitterW = Math.Clamp(avail * 22 / 100, S(156), S(236));
            int titleW = Math.Max(S(140), avail - codeW - submitterW - timeW - roundW);
            return (codeW, titleW, submitterW, timeW, roundW);
        }

        private static string ExtractInitials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            string[] parts = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1)
                return parts[0].Length >= 2 ? parts[0][..2].ToUpperInvariant() : parts[0].ToUpperInvariant();
            return string.Concat(parts[0][0], parts[^1][0]).ToUpperInvariant();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 4 || Height <= 4) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UITheme.White);

            int headerH = HeaderHeight;
            int rowW = UsableRowWidth;
            int padX = S(20);
            (int codeW, int titleW, int submitterW, int timeW, int roundW) = ComputeColumns(rowW);

            // 1. Header cột
            using (var headBrush = new SolidBrush(UITheme.Neutral50))
                g.FillRectangle(headBrush, 0, 0, Width, headerH);
            using (var headLine = new Pen(UITheme.Neutral200, 1f))
                g.DrawLine(headLine, 0, headerH - 1, Width, headerH - 1);

            const TextFormatFlags headerLeft = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                               TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            const TextFormatFlags headerRight = TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                                                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

            int hx = padX;
            TextRenderer.DrawText(g, Ui.T("ID"), UITheme.FontAuthLabel, new Rectangle(hx, 0, codeW - S(8), headerH), UITheme.Neutral600, headerLeft);
            hx += codeW;
            TextRenderer.DrawText(g, Ui.T("ContentTitle2"), UITheme.FontAuthLabel, new Rectangle(hx, 0, titleW - S(12), headerH), UITheme.Neutral600, headerLeft);
            hx += titleW;
            TextRenderer.DrawText(g, Ui.T("SubmittedBy"), UITheme.FontAuthLabel, new Rectangle(hx, 0, submitterW - S(12), headerH), UITheme.Neutral600, headerLeft);
            hx += submitterW;
            if (timeW > 0)
            {
                TextRenderer.DrawText(g, Ui.T("SubmittedAt"), UITheme.FontAuthLabel, new Rectangle(hx, 0, timeW - S(12), headerH), UITheme.Neutral600, headerLeft);
                hx += timeW;
            }
            TextRenderer.DrawText(g, Ui.T("ReviewRound"), UITheme.FontAuthLabel, new Rectangle(hx, 0, roundW, headerH), UITheme.Neutral600, headerRight);

            if (_rows.Count == 0 || ViewportHeight <= 0) return;

            // 2. Các dòng dữ liệu (clip trong vùng dưới header)
            GraphicsState state = g.Save();
            g.SetClip(new Rectangle(0, headerH, Width, ViewportHeight));

            int firstRow = Math.Max(0, _scrollY / RowHeight);
            int lastRow = Math.Min(_rows.Count - 1, (_scrollY + ViewportHeight) / RowHeight);
            int rowH = RowHeight;

            using var dividerPen = new Pen(UITheme.Neutral100, 1f);
            using var selectedBrush = new SolidBrush(UITheme.Neutral100);
            using var hoverBrush = new SolidBrush(UITheme.Neutral50);
            using var accentBrush = new SolidBrush(UITheme.Black);
            using var chipFill = new SolidBrush(UITheme.Neutral100);
            using var chipSelectedFill = new SolidBrush(UITheme.White);
            using var chipPen = new Pen(UITheme.Neutral200, 1f);

            const TextFormatFlags cellFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                              TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                                              TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

            for (int i = firstRow; i <= lastRow; i++)
            {
                ReviewQueueItem item = _rows[i];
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

                g.DrawLine(dividerPen, padX, ry + rowH - 1, Math.Max(padX, rowW - padX), ry + rowH - 1);

                int cx = padX;

                // Cột 1: Mã (chip bo 6px đơn sắc, dùng Segoe UI Semibold theo chuẩn Monochrome Editorial)
                string codeText = string.IsNullOrWhiteSpace(item.ContentCode) ? $"#{item.ContentId}" : item.ContentCode;
                int codeTextW = MeasureTextWidth(codeText, UITheme.FontAuthLabel);
                int chipW = Math.Min(codeW - S(12), Math.Max(S(58), codeTextW + S(16)));
                int chipH = S(24);
                var codeChipRect = new Rectangle(cx, ry + (rowH - chipH) / 2, chipW, chipH);
                using (var codePath = UITheme.CreateRoundedRectanglePath(codeChipRect, S(6)))
                {
                    g.FillPath(selected ? chipSelectedFill : chipFill, codePath);
                    g.DrawPath(chipPen, codePath);
                }
                TextRenderer.DrawText(g, codeText, UITheme.FontAuthLabel, codeChipRect, UITheme.Neutral800,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                cx += codeW;

                // Cột 2: Tiêu đề nội dung
                string titleText = string.IsNullOrWhiteSpace(item.ContentTitle) ? Ui.T("WorkspaceUntitled") : item.ContentTitle;
                TextRenderer.DrawText(g, titleText, UITheme.FontAuthBodySemibold,
                    new Rectangle(cx, ry, Math.Max(S(40), titleW - S(16)), rowH),
                    UITheme.AuthTextPrimary, cellFlags);
                cx += titleW;

                // Cột 3: Người gửi duyệt (Avatar tròn chữ viết tắt + tên)
                string submitter = string.IsNullOrWhiteSpace(item.SubmittedByName) ? Ui.T("WorkspaceUnknown") : item.SubmittedByName;
                int avatarSz = S(26);
                var avatarRect = new Rectangle(cx, ry + (rowH - avatarSz) / 2, avatarSz, avatarSz);
                UITheme.DrawAvatar(g, ExtractInitials(submitter), avatarRect, UITheme.Neutral800, UITheme.White, UITheme.FontMicro);
                int nameLeft = avatarRect.Right + S(10);
                int nameW = Math.Max(S(24), cx + submitterW - S(12) - nameLeft);
                TextRenderer.DrawText(g, submitter, UITheme.FontAuthBody,
                    new Rectangle(nameLeft, ry, nameW, rowH),
                    UITheme.AuthTextPrimary, cellFlags);
                cx += submitterW;

                // Cột 4: Thời gian gửi
                if (timeW > 0)
                {
                    string timeText = item.SubmittedAt == default
                        ? "—"
                        : item.SubmittedAt.ToString(Ui.DatePattern + " HH:mm");
                    TextRenderer.DrawText(g, timeText, UITheme.FontAuthBody,
                        new Rectangle(cx, ry, Math.Max(S(40), timeW - S(12)), rowH),
                        UITheme.Neutral600, cellFlags);
                    cx += timeW;
                }

                // Cột 5: Lần duyệt (pill đơn sắc căn phải)
                string roundText = string.Format(Ui.T("WorkspaceRound"), Math.Max(1, item.ReviewNo));
                int roundTextW = MeasureTextWidth(roundText, UITheme.FontAuthLabel);
                int roundPillW = Math.Min(roundW, Math.Max(S(58), roundTextW + S(18)));
                int roundPillH = S(24);
                var roundRect = new Rectangle(cx + roundW - roundPillW, ry + (rowH - roundPillH) / 2, roundPillW, roundPillH);
                using (var roundPath = UITheme.CreateRoundedRectanglePath(roundRect, roundPillH / 2))
                {
                    g.FillPath(selected ? chipSelectedFill : chipFill, roundPath);
                    g.DrawPath(chipPen, roundPath);
                }
                TextRenderer.DrawText(g, roundText, UITheme.FontAuthLabel, roundRect, UITheme.Neutral700,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }

            // 3. Thanh cuộn mảnh đơn sắc (khi nhiều dòng)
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
    }

    private Label lblTitle = null!;
    private Label lblDesc = null!;
    private ReviewQueueSearchField searchBox = null!;
    private SettingsActionButton btnRefresh = null!;
    private SettingsActionButton btnOpenReview = null!;
    private ReviewQueueCardPanel pnlQueueCard = null!;
    private ReviewQueueTableView tableView = null!;
    private ReviewQueueFooterPanel pnlFooter = null!;
    private Label lblSummary = null!;
    private Label lblHint = null!;
    private Panel pnlState = null!;
    private Label lblStateTitle = null!;
    private Label lblStateSub = null!;
    private SettingsActionButton btnState = null!;
}
