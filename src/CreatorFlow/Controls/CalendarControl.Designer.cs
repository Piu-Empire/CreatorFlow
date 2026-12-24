#nullable enable
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Helpers;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls
{
    partial class CalendarControl
    {
        private const int CardMinHeight = 520;
        private const int FooterHeightNormal = 56;
        private const int FooterHeightStacked = 96;

        private bool arranging;
        private bool pendingLayout;
        private bool scrollSyncScheduled;
        private int layoutRetryBudget;

        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer? components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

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
            Name = "CalendarControl";
            Size = new System.Drawing.Size(1600, 900);

            lblTitle = new Label
            {
                Name = "lblTitle",
                Text = Ui.T("PublishingCalendar2"),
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
                Text = Ui.T("WorkspaceViewContentByProductionDeadlineAndPublishing"),
                AutoSize = false,
                Font = UITheme.FontAuthBody,
                ForeColor = UITheme.AuthTextSecondary,
                BackColor = UITheme.Neutral50,
                UseMnemonic = false,
                TabIndex = 1,
            };

            _segView.Name = "segView";
            _segView.AccessibleName = Ui.T("WorkspaceCalendarView");
            _segView.TabIndex = 2;

            btnToday = new SettingsActionButton
            {
                Name = "btnToday",
                Text = Ui.T("Today"),
                Kind = SettingsButtonKind.Secondary,
                Height = 40,
                TabIndex = 3,
            };
            searchBox = new CalendarSearchField
            {
                Name = "searchBox",
                TabIndex = 4,
            };
            btnFilter = new SettingsActionButton
            {
                Name = "btnFilter",
                Text = Ui.T("Filters"),
                Kind = SettingsButtonKind.Secondary,
                Height = 40,
                TabIndex = 5,
            };

            pnlCalendarCard = new CalendarCardPanel
            {
                Name = "pnlCalendarCard",
                TabIndex = 6,
            };
            pnlGridHost = new Panel
            {
                Name = "pnlGridHost",
                BackColor = UITheme.White,
                TabIndex = 0,
            };
            pnlPager = new CalendarFooterPanel
            {
                Name = "pnlPager",
                TabIndex = 1,
            };
            lblSummary = new Label
            {
                Name = "lblSummary",
                Text = Ui.T("Showing"),
                AutoSize = false,
                AutoEllipsis = true,
                Font = UITheme.FontAuthBody,
                ForeColor = UITheme.Neutral600,
                BackColor = UITheme.Neutral50,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                TabIndex = 0,
            };
            btnPrev = new SettingsActionButton
            {
                Name = "btnPrev",
                Text = Ui.T("Previous"),
                Kind = SettingsButtonKind.Secondary,
                Height = 40,
                TabIndex = 1,
            };
            lblPage = new Label
            {
                Name = "lblPage",
                Text = Ui.T("Page"),
                AutoSize = false,
                AutoEllipsis = true,
                Font = UITheme.FontAuthBodySemibold,
                ForeColor = UITheme.AuthTextPrimary,
                BackColor = UITheme.Neutral50,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false,
                TabIndex = 2,
            };
            btnNext = new SettingsActionButton
            {
                Name = "btnNext",
                Text = Ui.T("Next"),
                Kind = SettingsButtonKind.Secondary,
                Height = 40,
                TabIndex = 3,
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

            pnlPager.Controls.Add(lblSummary);
            pnlPager.Controls.Add(btnPrev);
            pnlPager.Controls.Add(lblPage);
            pnlPager.Controls.Add(btnNext);
            pnlCalendarCard.Controls.Add(pnlGridHost);
            pnlCalendarCard.Controls.Add(pnlPager);
            pnlCalendarCard.Controls.Add(pnlState);
            pnlState.BringToFront();

            pnlState.Controls.Add(lblStateTitle);
            pnlState.Controls.Add(lblStateSub);
            pnlState.Controls.Add(btnState);

            Controls.Add(lblTitle);
            Controls.Add(lblDesc);
            Controls.Add(_segView);
            Controls.Add(btnToday);
            Controls.Add(searchBox);
            Controls.Add(btnFilter);
            Controls.Add(pnlCalendarCard);

            ResumeLayout(true);

            SizeChanged += (_, _) => RequestLayout();
            HandleCreated += (_, _) => RequestLayout();
            VisibleChanged += (_, _) => { if (Visible) RequestLayout(); };
            DpiChangedAfterParent += (_, _) => RequestLayout();
        }

        #endregion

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
            if (arranging) { pendingLayout = true; return; }
            ArrangePage();
        }

        private void ScheduleScrollSync()
        {
            if (scrollSyncScheduled || IsDisposed || !IsHandleCreated) return;
            scrollSyncScheduled = true;
            BeginInvoke(new Action(() =>
            {
                scrollSyncScheduled = false;
                if (IsDisposed) return;
                AdjustFormScrollbars(AutoScroll);
            }));
        }

        private void ArrangePage()
        {
            if (arranging || IsDisposed) return;
            if (ClientSize.Width <= S(96) || ClientSize.Height <= S(120)) return;

            arranging = true;
            try
            {
                pendingLayout = false;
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
                pnlCalendarCard.SetBounds(left, y + scrollY, contentW, cardH);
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
                arranging = false;
                if (pendingLayout && !IsDisposed)
                {
                    pendingLayout = false;
                    if (IsHandleCreated) BeginInvoke(new Action(RequestLayout));
                    else if (layoutRetryBudget++ < 8) RequestLayout();
                    else layoutRetryBudget = 0;
                }
                else
                {
                    layoutRetryBudget = 0;
                }
            }
        }

        private int ArrangeToolbar(int left, int top, int contentW, int scrollY)
        {
            int buttonH = S(40);
            int gap = S(12);
            int rowGap = S(10);

            _segView.Height = buttonH;
            _segView.Width = _segView.MeasureTotalWidth();
            int segW = _segView.Width;
            int todayW = Math.Max(S(112), btnToday.PreferredWidth);
            int filterW = Math.Max(S(120), btnFilter.PreferredWidth);
            int searchMin = S(200);
            int searchPreferred = S(272);

            bool oneRow = contentW >= segW + gap + todayW + gap + filterW + gap + searchMin;
            if (oneRow)
            {
                int searchW = Math.Clamp(contentW - segW - gap - todayW - gap - filterW - gap,
                    searchMin, searchPreferred);
                int x = left;
                _segView.SetBounds(x, top + scrollY, segW, buttonH);
                x += segW + gap;
                btnToday.SetBounds(x, top + scrollY, todayW, buttonH);
                x += todayW + gap;
                searchBox.SetBounds(x, top + scrollY, searchW, buttonH);
                x += searchW + gap;
                btnFilter.SetBounds(x, top + scrollY, filterW, buttonH);
                return buttonH;
            }

            bool segTodayFit = segW + gap + todayW <= contentW;
            if (segTodayFit)
            {
                int row2Top = top + buttonH + rowGap;
                int searchW = Math.Max(S(140), contentW - filterW - gap);
                _segView.SetBounds(left, top + scrollY, segW, buttonH);
                btnToday.SetBounds(left + segW + gap, top + scrollY, todayW, buttonH);
                searchBox.SetBounds(left, row2Top + scrollY, searchW, buttonH);
                btnFilter.SetBounds(left + contentW - filterW, row2Top + scrollY, filterW, buttonH);
                return buttonH * 2 + rowGap;
            }

            int todayRowTop = top + buttonH + rowGap;
            int searchRowTop = todayRowTop + buttonH + rowGap;
            _segView.SetBounds(left, top + scrollY, segW, buttonH);
            btnToday.SetBounds(left, todayRowTop + scrollY, todayW, buttonH);
            btnFilter.SetBounds(left + contentW - filterW, todayRowTop + scrollY, filterW, buttonH);
            searchBox.SetBounds(left, searchRowTop + scrollY, contentW, buttonH);
            return buttonH * 3 + rowGap * 2;
        }

        private void ArrangeCard(int cardW, int cardH)
        {
            int padX = S(16);
            int clusterGap = S(8);
            int btnH = S(40);
            int btnW = Math.Max(S(72), Math.Max(btnPrev.PreferredWidth, btnNext.PreferredWidth));
            int pageW = Math.Max(S(64), MeasureTextWidth(lblPage.Text, lblPage.Font) + S(16));
            int pagerW = btnW * 2 + clusterGap * 2 + pageW;
            int summaryW = MeasureTextWidth(lblSummary.Text, lblSummary.Font);
            int footerW = Math.Max(1, cardW - 2);
            bool stacked = padX * 2 + summaryW + S(16) + pagerW > footerW;
            int footerH = S(stacked ? FooterHeightStacked : FooterHeightNormal);
            int footerTop = cardH - 1 - footerH;
            int bodyH = Math.Max(1, footerTop - 1);

            pnlGridHost.SetBounds(1, 1, Math.Max(1, cardW - 2), bodyH);
            pnlState.SetBounds(1, 1, Math.Max(1, cardW - 2), bodyH);
            pnlPager.SetBounds(1, footerTop, Math.Max(1, cardW - 2), footerH);
            pnlCalendarCard.ClipChildren();
            ArrangeFooter(footerW, footerH, stacked, padX, clusterGap, btnW, btnH, pageW);
            if (pnlState.Visible) ArrangeState();
        }

        private void ArrangeFooter(int footerW, int footerH, bool stacked, int padX,
            int clusterGap, int btnW, int btnH, int pageW)
        {
            int maxPageW = Math.Max(S(40), footerW - padX * 2 - btnW * 2 - clusterGap * 2);
            int actualPageW = Math.Min(pageW, maxPageW);
            int nextX = footerW - padX - btnW;
            int pageX = nextX - clusterGap - actualPageW;
            int prevX = pageX - clusterGap - btnW;

            if (!stacked)
            {
                int btnY = (footerH - btnH) / 2;
                btnPrev.SetBounds(prevX, btnY, btnW, btnH);
                lblPage.SetBounds(pageX, btnY, actualPageW, btnH);
                btnNext.SetBounds(nextX, btnY, btnW, btnH);
                int summaryH = Math.Max(S(20), MeasureLine(lblSummary.Text, lblSummary.Font));
                int summaryW = Math.Max(S(40), prevX - S(16) - padX);
                lblSummary.TextAlign = ContentAlignment.MiddleLeft;
                lblSummary.SetBounds(padX, (footerH - summaryH) / 2, summaryW, summaryH);
                return;
            }

            int summaryRowH = S(24);
            lblSummary.TextAlign = ContentAlignment.MiddleLeft;
            lblSummary.SetBounds(padX, S(12), Math.Max(S(40), footerW - padX * 2), summaryRowH);
            int rowY = S(44);
            btnPrev.SetBounds(prevX, rowY, btnW, btnH);
            lblPage.SetBounds(pageX, rowY, actualPageW, btnH);
            btnNext.SetBounds(nextX, rowY, btnW, btnH);
        }

        private sealed class CalendarCardPanel : Panel
        {
            public CalendarCardPanel()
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

            /// <summary>
            /// Clip nội dung con theo góc bo của card để nền con không tràn ra ngoài viền.
            /// Bản thân card không đặt Region để nét viền anti-alias không bị cắt ở góc.
            /// </summary>
            public void ClipChildren()
            {
                if (Width <= 4 || Height <= 4) return;
                int radius = Math.Max(2, S(12) - 2);
                var inner = new Rectangle(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
                foreach (Control child in Controls)
                {
                    var old = child.Region;
                    if (child.Width <= 2 || child.Height <= 2)
                    {
                        child.Region = null;
                        old?.Dispose();
                        continue;
                    }
                    var rect = new Rectangle(inner.X - child.Left, inner.Y - child.Top,
                        inner.Width, inner.Height);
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

        private sealed class CalendarFooterPanel : Panel
        {
            public CalendarFooterPanel()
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

        private sealed class CalendarSearchField : Panel
        {
            private readonly TextBox box = new();
            private bool hovered;
            private bool focused;
            private Color currentBorder = UITheme.Neutral300;
            private Color targetBorder = UITheme.Neutral300;

            public new event EventHandler? TextChanged;

            public string QueryText => box.Text.Trim();

            public string PlaceholderText
            {
                get => box.PlaceholderText;
                set => box.PlaceholderText = value;
            }

            public void Clear() => box.Clear();

            public CalendarSearchField()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                DoubleBuffered = true;
                BackColor = UITheme.Neutral50;
                Cursor = Cursors.IBeam;
                TabStop = false;

                box.BorderStyle = BorderStyle.None;
                box.BackColor = UITheme.White;
                box.ForeColor = UITheme.AuthTextPrimary;
                box.Font = UITheme.FontAuthBody;
                box.AccessibleName = Ui.T("WorkspaceSearchContent");
                box.TextChanged += (_, e) => TextChanged?.Invoke(this, e);
                box.MouseEnter += (_, _) => SetHover(true);
                box.MouseLeave += (_, _) => CheckHoverLeave();
                box.GotFocus += (_, _) => { focused = true; TransitionVisual(true); };
                box.LostFocus += (_, _) => { focused = false; TransitionVisual(true); };
                Controls.Add(box);

                MouseEnter += (_, _) => SetHover(true);
                MouseLeave += (_, _) => CheckHoverLeave();
                HandleCreated += (_, _) => { LayoutInput(); TransitionVisual(false); };
                DpiChangedAfterParent += (_, _) => { LayoutInput(); Invalidate(); };
            }

            private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

            private bool StrongFocus => Enabled && focused;

            protected override void OnEnabledChanged(EventArgs e)
            {
                base.OnEnabledChanged(e);
                if (box.Enabled != Enabled) box.Enabled = Enabled;
                TransitionVisual(false);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left && box.Enabled && box.CanFocus) box.Focus();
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
                int textH = box.PreferredHeight;
                int textW = Math.Max(S(20), Width - textLeft - S(12));
                box.SetBounds(textLeft, Math.Max(2, (Height - textH) / 2), textW, textH);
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
                if (!Enabled) return UITheme.Neutral200;
                if (StrongFocus) return UITheme.Neutral900;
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
                using (var pen = new Pen(Enabled ? currentBorder : UITheme.Neutral200, stroke))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(pen, path);
                }

                int padX = S(14);
                int iconSz = S(17);
                UIIcons.Search(g, new Rectangle(padX, (Height - iconSz) / 2, iconSz, iconSz),
                    Enabled ? UITheme.Neutral400 : UITheme.Neutral300, 1.8f);
            }
        }

        private Label lblTitle = null!;
        private Label lblDesc = null!;
        private SettingsActionButton btnToday = null!;
        private CalendarSearchField searchBox = null!;
        private SettingsActionButton btnFilter = null!;
        private CalendarCardPanel pnlCalendarCard = null!;
        private Panel pnlGridHost = null!;
        private Panel pnlPager = null!;
        private Label lblSummary = null!;
        private SettingsActionButton btnPrev = null!;
        private Label lblPage = null!;
        private SettingsActionButton btnNext = null!;
        private Panel pnlState = null!;
        private Label lblStateTitle = null!;
        private Label lblStateSub = null!;
        private SettingsActionButton btnState = null!;
    }
}
