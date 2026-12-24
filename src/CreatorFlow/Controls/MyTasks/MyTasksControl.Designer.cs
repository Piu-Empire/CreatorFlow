#nullable enable
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using CreatorFlow.Controls;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Helpers;
using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls.MyTasks;

partial class MyTasksControl
{
    private const int CardMinHeight = 232;
    private const int FooterHeightNormal = 46;
    private const int FooterHeightStacked = 74;

    private bool _arranging;
    private bool _pendingLayout;
    private bool _scrollSyncScheduled;
    private int _layoutRetryBudget;
    private bool _syncingSelection;

    private System.ComponentModel.IContainer? components = null;

    // Giữ nguyên các field gốc để tương thích 100% với Designer và bộ test tích hợp ProjectShellTests
    private Panel panelHeader = null!;
    private Panel panelHeaderGap = null!;
    private SegmentedControl segStatus = null!;
    private ComboBox cboDeadline = null!;
    private SettingsActionButton btnRefresh = null!;
    private Label lblSummary = null!;
    private RoundedPanel cardList = null!;
    private BufferedListView listViewTasks = null!;
    private ImageList imageListRow = null!;
    private ColumnHeader columnCode = null!;
    private ColumnHeader columnTitle = null!;
    private ColumnHeader columnStatus = null!;
    private ColumnHeader columnPriority = null!;
    private ColumnHeader columnDeadline = null!;
    private ColumnHeader columnProgress = null!;
    private ColumnHeader columnTeam = null!;
    private ColumnHeader columnAssignedBy = null!;
    private Panel pnlEmpty = null!;
    private Panel panelBottomHost = null!;
    private RoundedPanel panelEdit = null!;
    private Label lblProgressEdit = null!;
    private NumericUpDown nudProgress = null!;
    private SettingsActionButton btnSaveProgress = null!;
    private Label lblDeadlineEdit = null!;
    private DateTimePicker dtpDeadline = null!;
    private SettingsActionButton btnSaveDeadline = null!;
    private SettingsActionButton btnOpenContent = null!;
    private Label lblHint = null!;

    // Hệ thống control Monochrome Editorial mới
    private Label lblTitle = null!;
    private Label lblDesc = null!;
    private MyTasksSearchField searchBox = null!;
    private MyTasksSegmentBar statusBar = null!;
    private RoundedSurfacePanel deadlineFilterSurface = null!;
    private Panel deadlineClipHost = null!;
    private MyTasksCardPanel pnlTasksCard = null!;
    private MyTasksTableView tableView = null!;
    private MyTasksFooterPanel pnlCardFooter = null!;
    private Label lblFooterHint = null!;
    private Panel pnlState = null!;
    private Label lblStateTitle = null!;
    private Label lblStateSub = null!;
    private SettingsActionButton btnState = null!;
    private MyTasksCardPanel pnlActionCard = null!;
    private Label lblSelectedTaskInfo = null!;
    private MyTasksProgressField progressField = null!;
    private readonly List<MyTasksQuickChip> _quickProgressChips = new();
    private MyTasksDateSurface deadlineDateSurface = null!;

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
        components = new System.ComponentModel.Container();
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        // Khởi tạo các control tương thích nền
        panelHeader = new Panel { Visible = false, Name = "panelHeader" };
        panelHeaderGap = new Panel { Visible = false, Name = "panelHeaderGap" };
        segStatus = new SegmentedControl { Visible = false, Name = "segStatus" };
        cboDeadline = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Name = "cboDeadline" };
        cardList = new RoundedPanel { Visible = false, Name = "cardList" };
        listViewTasks = new BufferedListView { Visible = false, Name = "listViewTasks" };
        columnCode = new ColumnHeader { Text = Ui.T("ID"), Width = 90 };
        columnTitle = new ColumnHeader { Text = Ui.T("Title"), Width = 300 };
        columnStatus = new ColumnHeader { Text = Ui.T("Status"), Width = 120 };
        columnPriority = new ColumnHeader { Text = Ui.T("Priority2"), Width = 100 };
        columnDeadline = new ColumnHeader { Text = Ui.T("TaskDeadlineLabel"), Width = 170 };
        columnProgress = new ColumnHeader { Text = Ui.T("Progress"), Width = 170 };
        columnTeam = new ColumnHeader { Text = Ui.T("Group"), Width = 80 };
        columnAssignedBy = new ColumnHeader { Text = Ui.T("AssignedBy"), Width = 110 };
        imageListRow = new ImageList(components) { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(1, 46) };
        pnlEmpty = new Panel { Visible = false, Name = "pnlEmpty" };
        panelBottomHost = new Panel { Visible = false, Name = "panelBottomHost" };
        panelEdit = new RoundedPanel { Visible = false, Name = "panelEdit" };
        nudProgress = new NumericUpDown
        {
            Name = "nudProgress",
            Minimum = 0,
            Maximum = 100,
            Enabled = false,
            BorderStyle = BorderStyle.None,
            TextAlign = HorizontalAlignment.Center,
            Font = UITheme.FontAuthBodySemibold,
            BackColor = UITheme.White,
            ForeColor = UITheme.AuthTextPrimary,
        };
        dtpDeadline = new DateTimePicker
        {
            Name = "dtpDeadline",
            Format = DateTimePickerFormat.Short,
            ShowCheckBox = true,
            Enabled = false,
            Font = UITheme.FontAuthBody,
        };

        ((System.ComponentModel.ISupportInitialize)nudProgress).BeginInit();
        SuspendLayout();

        Dock = DockStyle.Fill;
        BackColor = UITheme.Neutral50;
        Font = UITheme.FontAuthBody;
        Padding = Padding.Empty;
        AutoScroll = true;
        DoubleBuffered = true;
        Name = "MyTasksControl";
        Size = new Size(1440, 860);

        // Giữ listViewTasks đồng bộ ngầm (không hiển thị) cho các bài test tích hợp
        listViewTasks.View = View.Details;
        listViewTasks.FullRowSelect = true;
        listViewTasks.HideSelection = false;
        listViewTasks.MultiSelect = false;
        listViewTasks.Columns.AddRange([
            columnCode, columnTitle, columnStatus, columnPriority,
            columnDeadline, columnProgress, columnTeam, columnAssignedBy
        ]);
        listViewTasks.SelectedIndexChanged += listViewTasks_SelectedIndexChanged;

        // 1. Header trần Monochrome Editorial
        lblTitle = new Label
        {
            Name = "lblTitle",
            Text = Ui.T("MyTasks"),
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
            Text = Ui.T("WorkspaceTrackTheStatusProgressAndDueDates"),
            AutoSize = false,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.Neutral50,
            UseMnemonic = false,
            TabIndex = 1,
        };

        // 2. Thanh công cụ & Bộ lọc cao 40px
        searchBox = new MyTasksSearchField
        {
            Name = "searchBox",
            PlaceholderText = Ui.T("WorkspaceSearchByCodeTitleOrAssigner"),
            TabIndex = 2,
        };
        statusBar = new MyTasksSegmentBar
        {
            Name = "statusBar",
            TabIndex = 3,
        };

        deadlineClipHost = new Panel { BackColor = UITheme.White };
        deadlineFilterSurface = new RoundedSurfacePanel
        {
            Name = "deadlineFilterSurface",
            AccessibleName = Ui.T("FilterByDueDate"),
            FillColor = UITheme.White,
            BackColor = UITheme.White,
            BorderColor = UITheme.Neutral300,
            Radius = 8,
            TabIndex = 4,
        };
        deadlineFilterSurface.AttachSprintStyleCombo(deadlineClipHost, cboDeadline);
        WireDeadlineComboSurface();
        cboDeadline.SelectedIndexChanged += cboDeadline_SelectedIndexChanged;

        btnRefresh = new SettingsActionButton
        {
            Name = "btnRefresh",
            Text = Ui.T("Refresh"),
            Kind = SettingsButtonKind.Secondary,
            Height = 40,
            TabIndex = 5,
        };
        btnRefresh.Click += btnRefresh_Click;

        // 3. Card Bảng danh sách công việc
        pnlTasksCard = new MyTasksCardPanel
        {
            Name = "pnlTasksCard",
            TabIndex = 6,
        };
        tableView = new MyTasksTableView
        {
            Name = "tableView",
            TabIndex = 0,
        };
        pnlCardFooter = new MyTasksFooterPanel
        {
            Name = "pnlCardFooter",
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
        lblFooterHint = new Label
        {
            Name = "lblFooterHint",
            Text = Ui.T("WorkspaceSelectARowToUpdateProgressOr"),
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

        pnlCardFooter.Controls.Add(lblSummary);
        pnlCardFooter.Controls.Add(lblFooterHint);
        pnlState.Controls.Add(lblStateTitle);
        pnlState.Controls.Add(lblStateSub);
        pnlState.Controls.Add(btnState);

        pnlTasksCard.Controls.Add(tableView);
        pnlTasksCard.Controls.Add(pnlCardFooter);
        pnlTasksCard.Controls.Add(pnlState);
        pnlState.BringToFront();

        // 4. Card Thao tác Công việc đang chọn (Action Dock)
        pnlActionCard = new MyTasksCardPanel
        {
            Name = "pnlActionCard",
            TabIndex = 7,
        };
        lblSelectedTaskInfo = new Label
        {
            Name = "lblSelectedTaskInfo",
            Text = Ui.T("WorkspaceSelectATaskInTheTableAbove"),
            AutoSize = false,
            AutoEllipsis = true,
            Font = UITheme.FontAuthBodySemibold,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.White,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false,
            TabIndex = 0,
        };
        lblHint = new Label
        {
            Name = "lblHint",
            Text = string.Empty,
            AutoSize = false,
            AutoEllipsis = true,
            Font = UITheme.FontAuthError,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            TextAlign = ContentAlignment.MiddleRight,
            UseMnemonic = false,
            TabIndex = 1,
        };

        lblProgressEdit = new Label
        {
            Name = "lblProgressEdit",
            Text = Ui.T("Progress2"),
            AutoSize = false,
            Font = UITheme.FontAuthLabel,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false,
            TabIndex = 2,
        };
        progressField = new MyTasksProgressField(nudProgress)
        {
            Name = "progressField",
            TabIndex = 3,
        };
        nudProgress.KeyDown += nudProgress_KeyDown;
        nudProgress.ValueChanged += (_, _) => SyncQuickProgressChips();

        foreach (int preset in new[] { 0, 25, 50, 75, 100 })
        {
            int captured = preset;
            var chip = new MyTasksQuickChip($"{preset}%")
            {
                Enabled = false,
                TabIndex = 4,
            };
            chip.Click += (_, _) =>
            {
                if (!nudProgress.Enabled) return;
                nudProgress.Value = captured;
                SyncQuickProgressChips();
            };
            _quickProgressChips.Add(chip);
        }

        btnSaveProgress = new SettingsActionButton
        {
            Name = "btnSaveProgress",
            Text = Ui.T("UpdateProgress"),
            Kind = SettingsButtonKind.Primary,
            Height = 40,
            Enabled = false,
            TabIndex = 5,
        };
        btnSaveProgress.Click += btnSaveProgress_Click;

        lblDeadlineEdit = new Label
        {
            Name = "lblDeadlineEdit",
            Text = Ui.T("TaskDeadlineLabel"),
            AutoSize = false,
            Font = UITheme.FontAuthLabel,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false,
            TabIndex = 6,
        };
        deadlineDateSurface = new MyTasksDateSurface(dtpDeadline)
        {
            Name = "deadlineDateSurface",
            AccessibleName = Ui.T("WorkspaceSelectATaskDueDate"),
            TabIndex = 7,
        };
        btnSaveDeadline = new SettingsActionButton
        {
            Name = "btnSaveDeadline",
            Text = Ui.T("WorkspaceChangeDueDate"),
            Kind = SettingsButtonKind.Secondary,
            Height = 40,
            Enabled = false,
            TabIndex = 8,
        };
        btnSaveDeadline.Click += btnSaveDeadline_Click;

        btnOpenContent = new SettingsActionButton
        {
            Name = "btnOpenContent",
            Text = Ui.T("OpenContent"),
            Kind = SettingsButtonKind.Secondary,
            Height = 40,
            Enabled = false,
            TabIndex = 9,
        };
        btnOpenContent.Click += btnOpenContent_Click;

        pnlActionCard.Controls.Add(lblSelectedTaskInfo);
        pnlActionCard.Controls.Add(lblHint);
        pnlActionCard.Controls.Add(lblProgressEdit);
        pnlActionCard.Controls.Add(progressField);
        foreach (var chip in _quickProgressChips)
            pnlActionCard.Controls.Add(chip);
        pnlActionCard.Controls.Add(btnSaveProgress);
        pnlActionCard.Controls.Add(lblDeadlineEdit);
        pnlActionCard.Controls.Add(deadlineDateSurface);
        pnlActionCard.Controls.Add(btnSaveDeadline);
        pnlActionCard.Controls.Add(btnOpenContent);

        Controls.Add(lblTitle);
        Controls.Add(lblDesc);
        Controls.Add(searchBox);
        Controls.Add(statusBar);
        Controls.Add(deadlineFilterSurface);
        Controls.Add(btnRefresh);
        Controls.Add(pnlTasksCard);
        Controls.Add(pnlActionCard);
        // Thêm control ẩn để giữ handle/parent cho reflection tests
        Controls.Add(listViewTasks);
        Controls.Add(segStatus);

        ((System.ComponentModel.ISupportInitialize)nudProgress).EndInit();
        ResumeLayout(true);

        SizeChanged += (_, _) => RequestLayout();
        HandleCreated += (_, _) => RequestLayout();
        VisibleChanged += (_, _) => { if (Visible) RequestLayout(); };
        DpiChangedAfterParent += (_, _) => RequestLayout();
        pnlState.Resize += (_, _) => ArrangeState();
    }

    private void WireDeadlineComboSurface()
    {
        bool focused = false;
        bool hovered = false;
        Color currentBorder = UITheme.Neutral300;
        Color targetBorder = UITheme.Neutral300;

        Color ResolveBorder()
        {
            if (!cboDeadline.Enabled) return UITheme.Neutral200;
            if (focused) return UITheme.Neutral900;
            if (cboDeadline.SelectedIndex > 0) return UITheme.Neutral900;
            if (hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        void UpdateVisual(bool animate)
        {
            Color fill = cboDeadline.Enabled ? UITheme.White : UITheme.Neutral100;
            if (deadlineFilterSurface.FillColor != fill) deadlineFilterSurface.FillColor = fill;

            Color next = ResolveBorder();
            deadlineFilterSurface.BorderWidth = cboDeadline.Enabled && focused ? 1.5f : 1f;
            if (!animate || !deadlineFilterSurface.IsHandleCreated)
            {
                targetBorder = currentBorder = next;
                deadlineFilterSurface.BorderColor = next;
                deadlineFilterSurface.Invalidate();
                return;
            }
            if (next.ToArgb() != targetBorder.ToArgb())
            {
                targetBorder = next;
                UiTheme.AnimateColor(deadlineFilterSurface, currentBorder, next, c =>
                {
                    currentBorder = c;
                    deadlineFilterSurface.BorderColor = c;
                }, 120);
            }
            else
            {
                deadlineFilterSurface.Invalidate();
            }
        }

        void CheckHoverLeave()
        {
            if (deadlineFilterSurface.IsDisposed) return;
            bool inside = deadlineFilterSurface.IsHandleCreated &&
                          deadlineFilterSurface.ClientRectangle.Contains(deadlineFilterSurface.PointToClient(Cursor.Position));
            if (!inside && hovered)
            {
                hovered = false;
                UpdateVisual(animate: true);
            }
        }

        deadlineFilterSurface.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateVisual(animate: true); } };
        deadlineFilterSurface.MouseLeave += (_, _) => CheckHoverLeave();
        cboDeadline.GotFocus += (_, _) => { focused = true; UpdateVisual(animate: true); };
        cboDeadline.LostFocus += (_, _) => { focused = false; UpdateVisual(animate: true); };
        cboDeadline.SelectedIndexChanged += (_, _) => UpdateVisual(animate: true);
        cboDeadline.EnabledChanged += (_, _) => UpdateVisual(animate: false);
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
            int contentW = Math.Max(S(300), Math.Min(S(1440), ClientSize.Width - marginX * 2));
            int left = marginX + Math.Max(0, (ClientSize.Width - marginX * 2 - contentW) / 2);
            int scrollY = AutoScrollPosition.Y;
            int y = marginTop;

            // 1. Header
            int titleH = Math.Max(S(36), MeasureLine(lblTitle.Text, lblTitle.Font));
            lblTitle.SetBounds(left, y + scrollY, contentW, titleH);
            y += titleH + S(2);

            int descH = Math.Max(S(20), MeasureWrapped(lblDesc.Text, lblDesc.Font, contentW));
            lblDesc.SetBounds(left, y + scrollY, contentW, descH);
            y += descH + S(14);

            // 2. Toolbar & Bộ lọc
            int toolbarH = ArrangeToolbar(left, y, contentW, scrollY);
            y += toolbarH + S(16);

            // 3. Đo chiều cao Card thao tác bên dưới trước để dành phần còn lại cho Card bảng
            int actionGap = S(14);
            int actionH = MeasureAndArrangeActionCard(contentW, applyBounds: false);
            int remainingH = ClientSize.Height - y - actionGap - actionH - marginBottom;
            int tasksCardH = Math.Max(S(CardMinHeight), remainingH);

            pnlTasksCard.SetBounds(left, y + scrollY, contentW, tasksCardH);
            ArrangeTasksCard(contentW, tasksCardH);
            y += tasksCardH + actionGap;

            pnlActionCard.SetBounds(left, y + scrollY, contentW, actionH);
            MeasureAndArrangeActionCard(contentW, applyBounds: true);
            pnlActionCard.ClipChildren();

            int totalHeight = y + actionH + marginBottom;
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
        int controlH = S(40);
        int gap = S(10);
        int rowGap = S(10);

        int segW = Math.Min(contentW, statusBar.MeasurePreferredWidth());
        int deadlineW = S(178);
        int refreshW = Math.Max(S(108), btnRefresh.PreferredWidth);
        int searchMin = S(210);
        int searchMax = S(330);

        int rightGroupW = segW + gap + deadlineW + gap + refreshW;
        deadlineFilterSurface.Radius = S(8);

        if (contentW >= searchMin + S(12) + rightGroupW)
        {
            int searchW = Math.Clamp(contentW - rightGroupW - S(12), searchMin, searchMax);
            searchBox.SetBounds(left, top + scrollY, searchW, controlH);

            int rightX = left + contentW;
            btnRefresh.SetBounds(rightX - refreshW, top + scrollY, refreshW, controlH);
            deadlineFilterSurface.SetBounds(btnRefresh.Left - gap - deadlineW, top + scrollY, deadlineW, controlH);
            statusBar.SetBounds(deadlineFilterSurface.Left - gap - segW, top + scrollY, segW, controlH);
            statusBar.ArrangeSegments();
            return controlH;
        }

        // Xuống 2 hàng khi màn hẹp: Hàng 1 = Search + Làm mới; Hàng 2 = Status Segmented + Deadline Dropdown
        int searchRow1W = Math.Max(S(140), contentW - refreshW - gap);
        searchBox.SetBounds(left, top + scrollY, searchRow1W, controlH);
        btnRefresh.SetBounds(left + contentW - refreshW, top + scrollY, refreshW, controlH);

        int row2Y = top + controlH + rowGap;
        if (segW + gap + deadlineW <= contentW)
        {
            statusBar.SetBounds(left, row2Y + scrollY, segW, controlH);
            statusBar.ArrangeSegments();
            deadlineFilterSurface.SetBounds(left + contentW - deadlineW, row2Y + scrollY, deadlineW, controlH);
            return controlH * 2 + rowGap;
        }

        statusBar.SetBounds(left, row2Y + scrollY, contentW, controlH);
        statusBar.ArrangeSegments();
        int row3Y = row2Y + controlH + rowGap;
        deadlineFilterSurface.SetBounds(left, row3Y + scrollY, contentW, controlH);
        return controlH * 3 + rowGap * 2;
    }

    private void ArrangeTasksCard(int cardW, int cardH)
    {
        int padX = S(20);
        int innerW = Math.Max(1, cardW - 2);
        int summaryW = MeasureTextWidth(lblSummary.Text, lblSummary.Font);
        int hintW = MeasureTextWidth(lblFooterHint.Text, lblFooterHint.Font);
        bool stacked = padX * 2 + summaryW + S(24) + hintW > innerW;
        int footerH = S(stacked ? FooterHeightStacked : FooterHeightNormal);
        int footerTop = cardH - 1 - footerH;
        int bodyH = Math.Max(1, footerTop - 1);

        tableView.SetBounds(1, 1, innerW, bodyH);
        pnlState.SetBounds(1, 1, innerW, bodyH);
        pnlCardFooter.SetBounds(1, footerTop, innerW, footerH);
        pnlTasksCard.ClipChildren();

        ArrangeCardFooter(innerW, footerH, stacked, padX);
        if (pnlState.Visible) ArrangeState();
    }

    private void ArrangeCardFooter(int footerW, int footerH, bool stacked, int padX)
    {
        int innerW = Math.Max(S(60), footerW - padX * 2);
        int lineH = Math.Max(S(20), MeasureLine("Ág", lblSummary.Font));

        if (!stacked)
        {
            int hintW = Math.Min(innerW / 2, MeasureTextWidth(lblFooterHint.Text, lblFooterHint.Font) + S(8));
            int summaryW = Math.Max(S(60), innerW - hintW - S(16));
            int y = (footerH - lineH) / 2;
            lblSummary.TextAlign = ContentAlignment.MiddleLeft;
            lblSummary.SetBounds(padX, y, summaryW, lineH);
            lblFooterHint.TextAlign = ContentAlignment.MiddleRight;
            lblFooterHint.SetBounds(footerW - padX - hintW, y, hintW, lineH);
            return;
        }

        lblSummary.TextAlign = ContentAlignment.MiddleLeft;
        lblSummary.SetBounds(padX, S(11), innerW, lineH);
        lblFooterHint.TextAlign = ContentAlignment.MiddleLeft;
        lblFooterHint.SetBounds(padX, S(13) + lineH, innerW, lineH);
    }

    private int MeasureAndArrangeActionCard(int cardW, bool applyBounds)
    {
        int padX = S(20);
        int padY = S(14);
        int innerW = Math.Max(S(220), cardW - padX * 2);
        int lineH = Math.Max(S(20), MeasureLine("Ág", lblSelectedTaskInfo.Font));
        int ctrlH = S(40);
        int chipH = S(32);
        int gap = S(8);
        int groupGap = S(20);

        // Dòng tiêu đề nhỏ phía trên: Trái = Task đang chọn, Phải = Gợi ý / Báo lỗi validation
        int topRowY = padY;
        int hintTextW = string.IsNullOrWhiteSpace(lblHint.Text)
            ? 0
            : MeasureTextWidth(lblHint.Text, lblHint.Font) + S(8);
        bool stackHeader = hintTextW > 0 && hintTextW + S(240) > innerW;

        int controlsTop;
        if (!stackHeader)
        {
            int hintW = Math.Min(innerW / 2, hintTextW);
            int selW = Math.Max(S(100), innerW - (hintW > 0 ? hintW + S(12) : 0));
            if (applyBounds)
            {
                lblSelectedTaskInfo.SetBounds(padX, topRowY, selW, lineH);
                lblHint.TextAlign = ContentAlignment.MiddleRight;
                lblHint.SetBounds(cardW - padX - Math.Max(1, hintW), topRowY, Math.Max(1, hintW), lineH);
            }
            controlsTop = topRowY + lineH + S(10);
        }
        else
        {
            if (applyBounds)
            {
                lblSelectedTaskInfo.SetBounds(padX, topRowY, innerW, lineH);
                lblHint.TextAlign = ContentAlignment.MiddleLeft;
                lblHint.SetBounds(padX, topRowY + lineH + S(2), innerW, lineH);
            }
            controlsTop = topRowY + lineH * 2 + S(12);
        }

        int lblProgW = MeasureTextWidth(lblProgressEdit.Text, lblProgressEdit.Font) + S(14);
        int progBoxW = S(108);
        int chipsTotalW = 0;
        foreach (var chip in _quickProgressChips)
        {
            int cw = chip.MeasurePreferredWidth();
            chipsTotalW += cw + S(4);
        }
        if (chipsTotalW > 0) chipsTotalW -= S(4);

        int saveProgW = Math.Max(S(142), btnSaveProgress.PreferredWidth);
        int lblDeadW = MeasureTextWidth(lblDeadlineEdit.Text, lblDeadlineEdit.Font) + S(14);
        int deadBoxW = S(168);
        int saveDeadW = Math.Max(S(118), btnSaveDeadline.PreferredWidth);
        int openW = Math.Max(S(120), btnOpenContent.PreferredWidth);

        int cluster1FullW = lblProgW + gap + progBoxW + gap + chipsTotalW + gap + saveProgW;
        int cluster1CompactW = lblProgW + gap + progBoxW + gap + saveProgW;
        int cluster2W = lblDeadW + gap + deadBoxW + gap + saveDeadW;

        // Chế độ 1 hàng rộng rãi (có đủ cả 5 chip chọn nhanh)
        bool fitSingleWithChips = cluster1FullW + groupGap + cluster2W + groupGap + openW <= innerW;
        bool fitSingleCompact = !fitSingleWithChips && (cluster1CompactW + groupGap + cluster2W + groupGap + openW <= innerW);

        if (fitSingleWithChips || fitSingleCompact)
        {
            if (applyBounds)
            {
                int x = padX;
                lblProgressEdit.SetBounds(x, controlsTop, lblProgW, ctrlH);
                x += lblProgW + gap;
                progressField.LayoutField(x, controlsTop, progBoxW, ctrlH);
                x += progBoxW + gap;

                foreach (var chip in _quickProgressChips)
                {
                    chip.Visible = fitSingleWithChips;
                    if (fitSingleWithChips)
                    {
                        int cw = chip.MeasurePreferredWidth();
                        chip.SetBounds(x, controlsTop + (ctrlH - chipH) / 2, cw, chipH);
                        x += cw + S(4);
                    }
                }
                if (fitSingleWithChips) x += gap - S(4);

                btnSaveProgress.SetBounds(x, controlsTop, saveProgW, ctrlH);
                x += saveProgW + groupGap;

                lblDeadlineEdit.SetBounds(x, controlsTop, lblDeadW, ctrlH);
                x += lblDeadW + gap;
                deadlineDateSurface.LayoutSurface(x, controlsTop, deadBoxW, ctrlH);
                x += deadBoxW + gap;
                btnSaveDeadline.SetBounds(x, controlsTop, saveDeadW, ctrlH);

                btnOpenContent.SetBounds(cardW - padX - openW, controlsTop, openW, ctrlH);
            }
            return controlsTop + ctrlH + padY;
        }

        // Chế độ 2 hàng cân đối khi cửa sổ vừa hoặc hẹp
        int row2Top = controlsTop + ctrlH + S(10);
        if (applyBounds)
        {
            int x = padX;
            lblProgressEdit.SetBounds(x, controlsTop, lblProgW, ctrlH);
            x += lblProgW + gap;
            progressField.LayoutField(x, controlsTop, progBoxW, ctrlH);
            x += progBoxW + gap;

            bool showChipsRow1 = x + chipsTotalW + gap + saveProgW <= cardW - padX;
            foreach (var chip in _quickProgressChips)
            {
                chip.Visible = showChipsRow1;
                if (showChipsRow1)
                {
                    int cw = chip.MeasurePreferredWidth();
                    chip.SetBounds(x, controlsTop + (ctrlH - chipH) / 2, cw, chipH);
                    x += cw + S(4);
                }
            }
            if (showChipsRow1) x += gap - S(4);
            btnSaveProgress.SetBounds(x, controlsTop, saveProgW, ctrlH);

            int x2 = padX;
            lblDeadlineEdit.SetBounds(x2, row2Top, lblDeadW, ctrlH);
            x2 += lblDeadW + gap;
            deadlineDateSurface.LayoutSurface(x2, row2Top, deadBoxW, ctrlH);
            x2 += deadBoxW + gap;
            btnSaveDeadline.SetBounds(x2, row2Top, saveDeadW, ctrlH);

            btnOpenContent.SetBounds(cardW - padX - openW, row2Top, openW, ctrlH);
        }
        return row2Top + ctrlH + padY;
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
    // Nested UI Surfaces (Monochrome Editorial — cô lập hoàn toàn trong MyTasks)
    // =========================================================================

    private sealed class MyTasksCardPanel : Panel
    {
        public MyTasksCardPanel()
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
                // Chỉ clip các panel lớn tràn sát viền card (tableView, pnlCardFooter, pnlState); control lọt lòng luôn xóa Region cũ
                if (child.Left > 2 && child.Right < Width - 2 && child.Top > 2 && child.Bottom < Height - 2)
                {
                    if (old is not null)
                    {
                        child.Region = null;
                        old.Dispose();
                    }
                    continue;
                }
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

    private sealed class MyTasksFooterPanel : Panel
    {
        public MyTasksFooterPanel()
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

    /// <summary>Thanh phân đoạn lọc trạng thái cao 40px chuẩn Monochrome Editorial, chuyển màu mượt.</summary>
    private sealed class MyTasksSegmentBar : Panel
    {
        private readonly List<SegmentTab> _tabs = new();
        private int _selectedIndex;

        public event EventHandler? SelectedIndexChanged;

        public int SelectedIndex
        {
            get => _selectedIndex;
            set
            {
                if (value < 0 || value >= _tabs.Count || value == _selectedIndex) return;
                _selectedIndex = value;
                for (int i = 0; i < _tabs.Count; i++)
                    _tabs[i].Selected = i == _selectedIndex;
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public MyTasksSegmentBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.Neutral50;
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        public void SetItems(IEnumerable<string> labels)
        {
            foreach (var t in _tabs) t.Dispose();
            _tabs.Clear();
            Controls.Clear();

            int idx = 0;
            foreach (string label in labels)
            {
                int captured = idx;
                var tab = new SegmentTab(label) { Selected = idx == _selectedIndex };
                tab.Click += (_, _) => SelectedIndex = captured;
                _tabs.Add(tab);
                Controls.Add(tab);
                idx++;
            }
            ArrangeSegments();
        }

        public int MeasurePreferredWidth()
        {
            int inset = S(4);
            int gap = S(3);
            int total = inset * 2;
            for (int i = 0; i < _tabs.Count; i++)
                total += _tabs[i].MeasureWidth() + (i > 0 ? gap : 0);
            return Math.Max(S(160), total);
        }

        public void ArrangeSegments()
        {
            if (_tabs.Count == 0 || Width <= 4 || Height <= 4) return;
            int inset = S(4);
            int gap = S(3);
            int itemH = Math.Max(S(24), Height - inset * 2);
            int prefTotal = MeasurePreferredWidth();

            if (Width >= prefTotal)
            {
                int x = inset;
                foreach (var tab in _tabs)
                {
                    int w = tab.MeasureWidth();
                    tab.SetBounds(x, inset, w, itemH);
                    x += w + gap;
                }
                return;
            }

            // Chia đều khi không gian hẹp hơn chiều rộng tự nhiên
            int avail = Math.Max(S(40), Width - inset * 2 - gap * (_tabs.Count - 1));
            int each = avail / _tabs.Count;
            int cx = inset;
            for (int i = 0; i < _tabs.Count; i++)
            {
                int w = i == _tabs.Count - 1 ? Math.Max(S(24), Width - inset - cx) : each;
                _tabs[i].SetBounds(cx, inset, w, itemH);
                cx += w + gap;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? UITheme.Neutral50);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = UITheme.CreateRoundedRectanglePath(rect, S(8));
            using var fill = new SolidBrush(UITheme.White);
            using var pen = new Pen(UITheme.Neutral200, 1f);
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }

        private sealed class SegmentTab : Control
        {
            private bool _selected;
            private Color _fillColor = UITheme.White;
            private Color _targetFill = UITheme.White;

            public bool Selected
            {
                get => _selected;
                set
                {
                    if (_selected == value) return;
                    _selected = value;
                    _fillColor = _targetFill = UITheme.White;
                    Invalidate();
                }
            }

            public SegmentTab(string text)
            {
                Text = text;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                         ControlStyles.Selectable, true);
                DoubleBuffered = true;
                Cursor = Cursors.Hand;
                TabStop = true;
                AccessibleName = text;
            }

            public int MeasureWidth()
            {
                float scale = DeviceDpi / 96f;
                int w = TextRenderer.MeasureText(Text, UITheme.FontAuthBodySemibold, Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
                return w + (int)Math.Round(26 * scale);
            }

            private void AnimateHover(Color to)
            {
                if (_selected || !Enabled || _targetFill.ToArgb() == to.ToArgb()) return;
                Color from = _fillColor;
                _targetFill = to;
                if (!IsHandleCreated) { _fillColor = to; Invalidate(); return; }
                UiTheme.AnimateColor(this, from, to, c => { _fillColor = c; Invalidate(); }, 120);
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); AnimateHover(UITheme.Neutral100); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); AnimateHover(UITheme.White); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

            protected override bool IsInputKey(Keys keyData) =>
                (keyData & Keys.KeyCode) is Keys.Enter or Keys.Space || base.IsInputKey(keyData);

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode is Keys.Enter or Keys.Space)
                {
                    OnClick(EventArgs.Empty);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Width <= 2 || Height <= 2) return;
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                g.Clear(UITheme.White);

                float scale = DeviceDpi / 96f;
                int radius = (int)Math.Round(6 * scale);
                var rect = new Rectangle(0, 0, Width - 1, Height - 1);

                if (_selected)
                {
                    using var path = UITheme.CreateRoundedRectanglePath(rect, radius);
                    using var fill = new SolidBrush(UITheme.Black);
                    g.FillPath(fill, path);
                }
                else if (_fillColor.ToArgb() != UITheme.White.ToArgb())
                {
                    using var path = UITheme.CreateRoundedRectanglePath(rect, radius);
                    using var fill = new SolidBrush(_fillColor);
                    g.FillPath(fill, path);
                }

                Color fg = _selected ? UITheme.White
                    : _fillColor.ToArgb() != UITheme.White.ToArgb() ? UITheme.AuthTextPrimary
                    : UITheme.Neutral600;
                Font font = _selected ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;

                TextRenderer.DrawText(g, Text, font, new Rectangle(0, 0, Width, Height), fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

                if (Focused && ShowFocusCues)
                {
                    int inset = Math.Max(2, (int)Math.Round(2 * scale));
                    var focusRect = new Rectangle(inset, inset, Math.Max(1, Width - 1 - inset * 2), Math.Max(1, Height - 1 - inset * 2));
                    using var fp = UITheme.CreateRoundedRectanglePath(focusRect, Math.Max(3, radius - inset));
                    using var pen = new Pen(_selected ? UITheme.White : UITheme.Neutral900, Math.Max(1.4f, 1.8f * scale));
                    g.DrawPath(pen, fp);
                }
            }
        }
    }

    /// <summary>Ô tìm kiếm bo góc 8px, chuyển sắc viền 120ms, icon kính lúp GDI+ và nút xóa nhanh.</summary>
    private sealed class MyTasksSearchField : Panel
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

        public MyTasksSearchField()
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
            _box.AccessibleName = Ui.T("WorkspaceSearchMyTasks");
            _box.TextChanged += (_, e) =>
            {
                LayoutInput();
                TransitionVisual(true);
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
            if (StrongFocus || HasText) return UITheme.Neutral900;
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

    /// <summary>Ô nhập Tiến độ (%) bo 8px cao 40px, ẩn spinner Win32 thô của NumericUpDown và vẽ nút − / + đơn sắc GDI+.</summary>
    private sealed class MyTasksProgressField : Panel
    {
        private readonly NumericUpDown _nud;
        private readonly Panel _clipHost = new();
        private bool _focused;
        private bool _hovered;
        private int _hoverStep; // -1: minus, 1: plus, 0: none
        private Color _borderColor = UITheme.Neutral300;
        private Color _targetBorder = UITheme.Neutral300;

        public MyTasksProgressField(NumericUpDown nud)
        {
            _nud = nud;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;

            // Ẩn sub-control UpDownButtons Win32 bên trong NumericUpDown, chỉ giữ phần ô gõ số
            if (_nud.Controls.Count > 0)
                _nud.Controls[0].Visible = false;

            _clipHost.BackColor = UITheme.White;
            _clipHost.Controls.Add(_nud);
            Controls.Add(_clipHost);

            _nud.GotFocus += (_, _) => { _focused = true; TransitionBorder(true); };
            _nud.LostFocus += (_, _) => { _focused = false; TransitionBorder(true); };
            _nud.MouseEnter += (_, _) => { _hovered = true; TransitionBorder(true); };
            _nud.MouseLeave += (_, _) => CheckHoverLeave();
            _nud.EnabledChanged += (_, _) =>
            {
                SyncColors();
                TransitionBorder(false);
            };
            SyncColors();
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        private Rectangle MinusZone => new(1, 1, S(28), Math.Max(1, Height - 2));
        private Rectangle PlusZone => new(Math.Max(1, Width - 1 - S(28)), 1, S(28), Math.Max(1, Height - 2));

        private void SyncColors()
        {
            bool en = _nud.Enabled;
            Color bg = en ? UITheme.White : UITheme.Neutral100;
            _clipHost.BackColor = bg;
            _nud.BackColor = bg;
            _nud.ForeColor = en ? UITheme.AuthTextPrimary : UITheme.Neutral400;
            Invalidate();
        }

        public void LayoutField(int x, int y, int width, int height)
        {
            SetBounds(x, y, width, height);
            int btnW = S(28);
            int hostW = Math.Max(S(26), width - btnW * 2 - S(4));
            int nudH = Math.Max(18, _nud.PreferredHeight);
            _clipHost.SetBounds(btnW + S(2), (height - nudH) / 2, hostW, nudH);
            // Đẩy nhẹ sang phải nếu nút spinner gốc chiếm biên
            _nud.SetBounds(0, 0, hostW + S(18), nudH);
            Invalidate();
        }

        private void CheckHoverLeave()
        {
            if (IsDisposed) return;
            bool inside = IsHandleCreated && ClientRectangle.Contains(PointToClient(Cursor.Position));
            if (!inside && (_hovered || _hoverStep != 0))
            {
                _hovered = false;
                _hoverStep = 0;
                TransitionBorder(true);
            }
        }

        private Color ResolveBorder()
        {
            if (!_nud.Enabled) return UITheme.Neutral200;
            if (_focused) return UITheme.Neutral900;
            if (_hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        private void TransitionBorder(bool animate)
        {
            Color next = ResolveBorder();
            if (!animate || !IsHandleCreated)
            {
                _targetBorder = _borderColor = next;
                Invalidate();
                return;
            }
            if (next.ToArgb() != _targetBorder.ToArgb())
            {
                _targetBorder = next;
                UiTheme.AnimateColor(this, _borderColor, next, c =>
                {
                    _borderColor = c;
                    Invalidate();
                }, 120);
            }
            else
            {
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            TransitionBorder(true);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            CheckHoverLeave();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_nud.Enabled)
            {
                Cursor = Cursors.Default;
                return;
            }
            int nextStep = MinusZone.Contains(e.Location) ? -1 : PlusZone.Contains(e.Location) ? 1 : 0;
            Cursor = nextStep != 0 ? Cursors.Hand : Cursors.IBeam;
            if (nextStep != _hoverStep)
            {
                _hoverStep = nextStep;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !_nud.Enabled) return;
            if (MinusZone.Contains(e.Location))
            {
                _nud.Value = Math.Max(_nud.Minimum, _nud.Value - 5);
                if (_nud.CanFocus) _nud.Focus();
                return;
            }
            if (PlusZone.Contains(e.Location))
            {
                _nud.Value = Math.Min(_nud.Maximum, _nud.Value + 5);
                if (_nud.CanFocus) _nud.Focus();
                return;
            }
            if (_nud.CanFocus) _nud.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? UITheme.White);

            bool en = _nud.Enabled;
            Color fill = en ? UITheme.White : UITheme.Neutral100;
            float bw = en && _focused ? 1.5f : 1f;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UITheme.CreateRoundedRectanglePath(rect, S(8)))
            using (var bg = new SolidBrush(fill))
            using (var pen = new Pen(_borderColor, bw))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            // Vẽ nút − và + đơn sắc gọn gàng
            Rectangle minus = MinusZone;
            Rectangle plus = PlusZone;
            if (en && _hoverStep == -1)
            {
                using var hb = new SolidBrush(UITheme.Neutral100);
                var hr = Rectangle.Inflate(minus, -S(3), -S(5));
                using var hp = UITheme.CreateRoundedRectanglePath(hr, S(5));
                g.FillPath(hb, hp);
            }
            if (en && _hoverStep == 1)
            {
                using var hb = new SolidBrush(UITheme.Neutral100);
                var hr = Rectangle.Inflate(plus, -S(3), -S(5));
                using var hp = UITheme.CreateRoundedRectanglePath(hr, S(5));
                g.FillPath(hb, hp);
            }

            Color symColor = !en ? UITheme.Neutral300 : UITheme.Neutral700;
            using var symPen = new Pen(symColor, Math.Max(1.4f, 1.6f * (DeviceDpi / 96f)))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            };
            int half = S(4);
            int mcx = minus.X + minus.Width / 2;
            int mcy = Height / 2;
            g.DrawLine(symPen, mcx - half, mcy, mcx + half, mcy);

            int pcx = plus.X + plus.Width / 2;
            int pcy = Height / 2;
            g.DrawLine(symPen, pcx - half, pcy, pcx + half, pcy);
            g.DrawLine(symPen, pcx, pcy - half, pcx, pcy + half);
        }
    }

    /// <summary>Chip pill chọn nhanh tiến độ (0%, 25%, 50%, 75%, 100%) cao 32px chuẩn Monochrome.</summary>
    private sealed class MyTasksQuickChip : Control
    {
        private bool _active;
        private bool _hovered;

        public bool Active
        {
            get => _active;
            set { if (_active != value) { _active = value; Invalidate(); } }
        }

        public MyTasksQuickChip(string text)
        {
            Text = text;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            DoubleBuffered = true;
            TabStop = true;
            AccessibleName = string.Format(Ui.T("WorkspaceSetProgressTo"), text);
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        public int MeasurePreferredWidth() =>
            MeasureTextWidth(Text, UITheme.FontAuthLabel) + S(20);

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            if (!Enabled) _hovered = false;
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); if (Enabled) { _hovered = true; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Enabled && e.KeyCode is Keys.Enter or Keys.Space)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.White);

            Color bg = !Enabled ? UITheme.Neutral50
                : _active ? UITheme.Neutral900
                : _hovered ? UITheme.Neutral100
                : UITheme.White;
            Color border = !Enabled ? UITheme.Neutral200
                : _active ? UITheme.Neutral900
                : _hovered ? UITheme.Neutral900
                : UITheme.Neutral300;
            Color fg = !Enabled ? UITheme.Neutral400
                : _active ? UITheme.White
                : UITheme.Neutral700;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UITheme.CreateRoundedRectanglePath(rect, S(6)))
            using (var fill = new SolidBrush(bg))
            using (var pen = new Pen(border, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            TextRenderer.DrawText(g, Text, UITheme.FontAuthLabel, new Rectangle(0, 0, Width, Height), fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Ô chọn ngày Hạn hoàn thành phẳng mượt Monochrome Editorial bọc DateTimePicker (ShowCheckBox = true).</summary>
    private sealed class MyTasksDateSurface : Panel
    {
        private const int WmKeyDown = 0x0100;
        private const int VkF4 = 0x73;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private readonly DateTimePicker _picker;
        private readonly Panel _hiddenHost;
        private bool _hovered;
        private bool _focused;
        private Color _borderColor = UITheme.Neutral300;
        private Color _targetBorder = UITheme.Neutral300;

        public MyTasksDateSurface(DateTimePicker picker)
        {
            _picker = picker;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;

            _hiddenHost = new Panel
            {
                Dock = DockStyle.None,
                BackColor = UITheme.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
            };
            _picker.Dock = DockStyle.None;
            _hiddenHost.Controls.Add(_picker);
            Controls.Add(_hiddenHost);

            _picker.ValueChanged += (_, _) => Invalidate();
            _picker.GotFocus += (_, _) => { _focused = true; TransitionBorder(true); };
            _picker.LostFocus += (_, _) => { _focused = false; TransitionBorder(true); };
            _picker.EnabledChanged += (_, _) =>
            {
                if (!_picker.Enabled) _hovered = false;
                Cursor = _picker.Enabled ? Cursors.Hand : Cursors.Default;
                TransitionBorder(false);
            };
            Cursor = _picker.Enabled ? Cursors.Hand : Cursors.Default;
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        public void LayoutSurface(int x, int y, int width, int height)
        {
            SetBounds(x, y, width, height);
            int dh = Math.Max(20, _picker.PreferredHeight);
            _hiddenHost.SetBounds(S(40), height - 3, 1, 1);
            _picker.SetBounds(-S(32), -dh + 5, Math.Max(S(80), width), dh);
            Invalidate();
        }

        private Color ResolveBorder()
        {
            if (!_picker.Enabled) return UITheme.Neutral200;
            if (_focused) return UITheme.Neutral900;
            if (_hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        private void TransitionBorder(bool animate)
        {
            Color next = ResolveBorder();
            if (!animate || !IsHandleCreated)
            {
                _targetBorder = _borderColor = next;
                Invalidate();
                return;
            }
            if (next.ToArgb() != _targetBorder.ToArgb())
            {
                _targetBorder = next;
                UiTheme.AnimateColor(this, _borderColor, next, c =>
                {
                    _borderColor = c;
                    Invalidate();
                }, 120);
            }
            else
            {
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (_picker.Enabled) { _hovered = true; TransitionBorder(true); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            TransitionBorder(true);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !_picker.Enabled) return;

            int checkZoneRight = S(36);
            if (_picker.CanFocus) _picker.Focus();

            if (e.X <= checkZoneRight)
            {
                _picker.Checked = !_picker.Checked;
                Invalidate();
                return;
            }

            if (!_picker.Checked)
            {
                _picker.Checked = true;
                Invalidate();
            }

            if (_picker.IsHandleCreated)
            {
                PostMessage(_picker.Handle, WmKeyDown, (IntPtr)VkF4, IntPtr.Zero);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.White);

            bool en = _picker.Enabled;
            Color fill = en ? UITheme.White : UITheme.Neutral100;
            float bw = en && _focused ? 1.5f : 1f;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UITheme.CreateRoundedRectanglePath(rect, S(8)))
            using (var bg = new SolidBrush(fill))
            using (var pen = new Pen(_borderColor, bw))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            // Vẽ ô checkbox bo góc 4px bên trái
            int padL = S(12);
            int boxSz = S(16);
            int boxY = (Height - boxSz) / 2;
            var checkRect = new Rectangle(padL, boxY, boxSz, boxSz);
            bool isChecked = _picker.Checked;

            using (var checkPath = UITheme.CreateRoundedRectanglePath(checkRect, Math.Max(3, S(4))))
            {
                if (isChecked)
                {
                    using var cbFill = new SolidBrush(en ? UITheme.Neutral900 : UITheme.Neutral400);
                    g.FillPath(cbFill, checkPath);

                    float scale = DeviceDpi / 96f;
                    using var checkPen = new Pen(UITheme.White, Math.Max(1.4f, 1.6f * scale))
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round,
                        LineJoin = LineJoin.Round,
                    };
                    g.DrawLines(checkPen,
                    [
                        new PointF(checkRect.X + boxSz * 0.24f, checkRect.Y + boxSz * 0.52f),
                        new PointF(checkRect.X + boxSz * 0.44f, checkRect.Y + boxSz * 0.72f),
                        new PointF(checkRect.X + boxSz * 0.78f, checkRect.Y + boxSz * 0.30f),
                    ]);
                }
                else
                {
                    using var cbFill = new SolidBrush(en ? UITheme.White : UITheme.Neutral100);
                    using var cbBorder = new Pen(en ? (_hovered ? UITheme.Neutral400 : UITheme.Neutral300) : UITheme.Neutral200, 1.2f);
                    g.FillPath(cbFill, checkPath);
                    g.DrawPath(cbBorder, checkPath);
                }
            }

            int textLeft = checkRect.Right + S(8);
            int chevronSz = S(15);
            int padR = S(10);
            var textRect = new Rectangle(textLeft, 0, Math.Max(S(20), Width - textLeft - chevronSz - padR - S(4)), Height);

            string display = isChecked ? _picker.Value.ToString(Ui.DatePattern) : Ui.T("WorkspaceNoDueDate");
            Color fg = !en ? UITheme.Neutral400 : (isChecked ? UITheme.AuthTextPrimary : UITheme.AuthTextSecondary);
            TextRenderer.DrawText(g, display, UITheme.FontAuthBody, textRect, fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            UIIcons.Chevron(g, new Rectangle(Width - padR - chevronSz, (Height - chevronSz) / 2, chevronSz, chevronSz),
                ChevronDir.Down, en ? UITheme.AuthTextSecondary : UITheme.Neutral300, 1.6f);
        }
    }

    /// <summary>
    /// Bảng danh sách công việc vẽ GDI+ đơn sắc (không dùng ListView Win32, không màu xanh #F0F3FF,
    /// không font Consolas, có thanh cuộn mảnh đơn sắc & chỉ báo chọn 3px đen).
    /// </summary>
    private sealed class MyTasksTableView : Control
    {
        private readonly List<MyTaskItem> _rows = new();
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

        public MyTaskItem? SelectedItem =>
            _selectedIndex >= 0 && _selectedIndex < _rows.Count ? _rows[_selectedIndex] : null;

        public int SelectedIndex => _selectedIndex;

        public MyTasksTableView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            DoubleBuffered = true;
            TabStop = true;
            BackColor = UITheme.White;
            Font = UITheme.FontAuthBody;
            AccessibleRole = AccessibleRole.Table;
            AccessibleName = Ui.T("WorkspaceAssignedTasks");
            DpiChangedAfterParent += (_, _) => { ClampScroll(); Invalidate(); };
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);
        private int HeaderHeight => S(42);
        private int RowHeight => S(54);
        private int ScrollBarGutter => S(12);
        private int TotalContentHeight => _rows.Count * RowHeight;
        private int ViewportHeight => Math.Max(0, Height - HeaderHeight);
        private int MaxScrollY => Math.Max(0, TotalContentHeight - ViewportHeight);

        public void SetItems(IReadOnlyList<MyTaskItem> items, long? preferredContentId)
        {
            _rows.Clear();
            _rows.AddRange(items);
            _hoverIndex = -1;

            int nextSelected = -1;
            if (preferredContentId is long targetId)
                nextSelected = _rows.FindIndex(r => r.ContentId == targetId);
            if (nextSelected < 0 && _rows.Count > 0)
                nextSelected = 0;

            _selectedIndex = nextSelected;
            ClampScroll();
            EnsureIndexVisible(_selectedIndex);
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        public void SelectByIndex(int index, bool notify)
        {
            int next = (index >= 0 && index < _rows.Count) ? index : -1;
            if (next == _selectedIndex) return;
            _selectedIndex = next;
            EnsureIndexVisible(_selectedIndex);
            Invalidate();
            if (notify) SelectionChanged?.Invoke(this, EventArgs.Empty);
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

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_rows.Count == 0) return;

            int pageStep = Math.Max(1, ViewportHeight / Math.Max(1, RowHeight));
            int next = _selectedIndex;
            switch (e.KeyCode)
            {
                case Keys.Up:
                    next = Math.Max(0, (_selectedIndex < 0 ? 0 : _selectedIndex) - 1);
                    break;
                case Keys.Down:
                    next = Math.Min(_rows.Count - 1, (_selectedIndex < 0 ? -1 : _selectedIndex) + 1);
                    break;
                case Keys.Home:
                    next = 0;
                    break;
                case Keys.End:
                    next = _rows.Count - 1;
                    break;
                case Keys.PageUp:
                    next = Math.Max(0, (_selectedIndex < 0 ? 0 : _selectedIndex) - pageStep);
                    break;
                case Keys.PageDown:
                    next = Math.Min(_rows.Count - 1, (_selectedIndex < 0 ? 0 : _selectedIndex) + pageStep);
                    break;
                case Keys.Enter:
                    if (_selectedIndex >= 0 && _selectedIndex < _rows.Count)
                    {
                        RowActivated?.Invoke(this, EventArgs.Empty);
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                    }
                    return;
                default:
                    return;
            }

            if (next != _selectedIndex)
            {
                _selectedIndex = next;
                EnsureIndexVisible(_selectedIndex);
                Invalidate();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
            e.Handled = true;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ClampScroll();
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (MaxScrollY <= 0) return;
            int step = Math.Max(S(28), RowHeight);
            int delta = e.Delta > 0 ? -step : step;
            int next = Math.Clamp(_scrollY + delta, 0, MaxScrollY);
            if (next != _scrollY)
            {
                _scrollY = next;
                UpdateHoverAt(PointToClient(Cursor.Position));
                Invalidate();
            }
        }

        private Rectangle GetThumbBounds()
        {
            if (MaxScrollY <= 0 || ViewportHeight <= S(16)) return Rectangle.Empty;
            int trackTop = HeaderHeight + S(4);
            int trackH = Math.Max(S(16), ViewportHeight - S(8));
            int thumbW = S(5);
            int thumbX = Width - S(9);
            int thumbH = Math.Max(S(28), (int)Math.Round(trackH * (double)ViewportHeight / Math.Max(1, TotalContentHeight)));
            thumbH = Math.Min(trackH, thumbH);
            int travel = Math.Max(0, trackH - thumbH);
            int thumbY = trackTop + (MaxScrollY > 0 ? (int)Math.Round(travel * (double)_scrollY / MaxScrollY) : 0);
            return new Rectangle(thumbX, thumbY, thumbW, thumbH);
        }

        private int HitTestRow(Point location)
        {
            if (location.Y < HeaderHeight || location.Y >= Height) return -1;
            if (MaxScrollY > 0 && location.X >= Width - ScrollBarGutter) return -1;
            int yInList = location.Y - HeaderHeight + _scrollY;
            int index = yInList / Math.Max(1, RowHeight);
            return index >= 0 && index < _rows.Count ? index : -1;
        }

        private void UpdateHoverAt(Point location)
        {
            Rectangle thumb = GetThumbBounds();
            bool overThumb = !thumb.IsEmpty && Rectangle.Inflate(thumb, S(3), S(2)).Contains(location);
            int row = overThumb ? -1 : HitTestRow(location);
            Cursor = overThumb || row >= 0 ? Cursors.Hand : Cursors.Default;

            bool dirty = false;
            if (overThumb != _thumbHovered) { _thumbHovered = overThumb; dirty = true; }
            if (row != _hoverIndex)
            {
                _hoverIndex = row;
                dirty = true;
                UpdateRowTooltip(row);
            }
            if (dirty) Invalidate();
        }

        private void UpdateRowTooltip(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _rows.Count)
            {
                if (_activeTip.Length > 0)
                {
                    _activeTip = string.Empty;
                    _toolTip.SetToolTip(this, null);
                }
                return;
            }

            MyTaskItem item = _rows[rowIndex];
            (int codeW, int titleW, _, _, _, _, _, _) = ComputeColumns();
            int availTitleW = Math.Max(S(40), titleW - S(16));
            int titleNaturalW = MeasureTextWidth(item.ContentTitle ?? string.Empty, UITheme.FontAuthBodySemibold);
            string tip = titleNaturalW > availTitleW
                ? $"{item.ContentCode} — {item.ContentTitle}"
                : string.Empty;

            if (!string.Equals(tip, _activeTip, StringComparison.Ordinal))
            {
                _activeTip = tip;
                _toolTip.SetToolTip(this, tip.Length > 0 ? tip : null);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_draggingThumb && MaxScrollY > 0)
            {
                Rectangle thumb = GetThumbBounds();
                int trackH = Math.Max(1, ViewportHeight - S(8) - thumb.Height);
                int dy = e.Y - _dragStartMouseY;
                int nextScroll = _dragStartScrollY + (int)Math.Round((double)dy / trackH * MaxScrollY);
                int clamped = Math.Clamp(nextScroll, 0, MaxScrollY);
                if (clamped != _scrollY)
                {
                    _scrollY = clamped;
                    Invalidate();
                }
                return;
            }
            UpdateHoverAt(e.Location);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!_draggingThumb && (_hoverIndex != -1 || _thumbHovered))
            {
                _hoverIndex = -1;
                _thumbHovered = false;
                Cursor = Cursors.Default;
                UpdateRowTooltip(-1);
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (CanFocus) Focus();

            Rectangle thumb = GetThumbBounds();
            if (!thumb.IsEmpty && Rectangle.Inflate(thumb, S(3), S(2)).Contains(e.Location))
            {
                _draggingThumb = true;
                _dragStartMouseY = e.Y;
                _dragStartScrollY = _scrollY;
                Capture = true;
                Invalidate();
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
                UpdateHoverAt(e.Location);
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
                    Invalidate();
                    SelectionChanged?.Invoke(this, EventArgs.Empty);
                }
                RowActivated?.Invoke(this, EventArgs.Empty);
            }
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

        private (int CodeW, int TitleW, int StatusW, int PriorityW, int DeadlineW, int ProgressW, int TeamW, int AssignedByW) ComputeColumns()
        {
            int padX = S(20);
            int rightGutter = MaxScrollY > 0 ? ScrollBarGutter : 0;
            int usable = Math.Max(S(260), Width - padX * 2 - rightGutter);

            int codeW = S(96);
            int statusW = S(124);
            int priorityW = S(92);
            int deadlineW = S(168);
            int progressW = S(148);
            int teamW = S(72);
            int assignedByW = S(144);

            // Thu gọn thông minh khi cửa sổ hẹp
            if (usable < S(980)) { teamW = 0; assignedByW = 0; }
            if (usable < S(760)) { priorityW = 0; }
            if (usable < S(640)) { deadlineW = S(130); progressW = S(116); }

            int fixedTotal = codeW + statusW + priorityW + deadlineW + progressW + teamW + assignedByW;
            int titleW = Math.Max(S(140), usable - fixedTotal);
            return (codeW, titleW, statusW, priorityW, deadlineW, progressW, teamW, assignedByW);
        }

        private static string ExtractInitials(string? fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName)) return "?";
            string[] parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            if (parts.Length == 1)
                return parts[0].Length >= 2 ? parts[0][..2].ToUpperInvariant() : parts[0].ToUpperInvariant();
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
        }

        private static (Color Dot, string Label) GetMonochromeStatus(AssignmentStatus status) => status switch
        {
            AssignmentStatus.Assigned => (UITheme.Neutral400, Ui.T("Assigned")),
            AssignmentStatus.InProgress => (UITheme.Neutral700, Ui.T("InProgress2")),
            AssignmentStatus.Completed => (UITheme.Black, Ui.T("Completed")),
            _ => (UITheme.Neutral300, Ui.T("Cancelled")),
        };

        private static (Color Bg, Color Border, Color Fg, string Label) GetMonochromePriority(Priority priority) => priority switch
        {
            Priority.Urgent => (UITheme.Black, UITheme.Black, UITheme.White, Ui.T("Urgent")),
            Priority.High => (UITheme.Neutral800, UITheme.Neutral800, UITheme.White, Ui.T("High")),
            Priority.Medium => (UITheme.Neutral200, UITheme.Neutral200, UITheme.Neutral800, Ui.T("Medium")),
            _ => (UITheme.Neutral100, UITheme.Neutral200, UITheme.Neutral600, Ui.T("Low")),
        };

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
            (int codeW, int titleW, int statusW, int priorityW, int deadlineW, int progressW, int teamW, int assignedByW) = ComputeColumns();

            // 1. Header cột nền Neutral50
            using (var headerFill = new SolidBrush(UITheme.Neutral50))
                g.FillRectangle(headerFill, 0, 0, Width, headerH);
            using (var headerLine = new Pen(UITheme.Neutral200, 1f))
                g.DrawLine(headerLine, 0, headerH - 1, Width, headerH - 1);

            const TextFormatFlags hdrFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                             TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                                             TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            int hx = padX;
            TextRenderer.DrawText(g, Ui.T("ID"), UITheme.FontAuthLabel, new Rectangle(hx, 0, codeW, headerH), UITheme.Neutral600, hdrFlags);
            hx += codeW;
            TextRenderer.DrawText(g, Ui.T("Title"), UITheme.FontAuthLabel, new Rectangle(hx, 0, titleW, headerH), UITheme.Neutral600, hdrFlags);
            hx += titleW;
            TextRenderer.DrawText(g, Ui.T("Status"), UITheme.FontAuthLabel, new Rectangle(hx, 0, statusW, headerH), UITheme.Neutral600, hdrFlags);
            hx += statusW;
            if (priorityW > 0)
            {
                TextRenderer.DrawText(g, Ui.T("Priority2"), UITheme.FontAuthLabel, new Rectangle(hx, 0, priorityW, headerH), UITheme.Neutral600, hdrFlags);
                hx += priorityW;
            }
            TextRenderer.DrawText(g, Ui.T("TaskDeadlineLabel"), UITheme.FontAuthLabel, new Rectangle(hx, 0, deadlineW, headerH), UITheme.Neutral600, hdrFlags);
            hx += deadlineW;
            TextRenderer.DrawText(g, Ui.T("Progress"), UITheme.FontAuthLabel, new Rectangle(hx, 0, progressW, headerH), UITheme.Neutral600, hdrFlags);
            hx += progressW;
            if (teamW > 0)
            {
                TextRenderer.DrawText(g, Ui.T("Group"), UITheme.FontAuthLabel, new Rectangle(hx, 0, teamW, headerH), UITheme.Neutral600, hdrFlags);
                hx += teamW;
            }
            if (assignedByW > 0)
            {
                TextRenderer.DrawText(g, Ui.T("AssignedBy"), UITheme.FontAuthLabel, new Rectangle(hx, 0, assignedByW, headerH), UITheme.Neutral600, hdrFlags);
            }

            if (_rows.Count == 0 || ViewportHeight <= 0) return;

            // 2. Các dòng dữ liệu trong vùng hiển thị
            GraphicsState state = g.Save();
            g.SetClip(new Rectangle(0, headerH, Width, ViewportHeight));

            int firstRow = Math.Max(0, _scrollY / rowH);
            int lastRow = Math.Min(_rows.Count - 1, (_scrollY + ViewportHeight) / rowH + 1);
            int rowW = MaxScrollY > 0 ? Width - ScrollBarGutter : Width;

            using var hoverBrush = new SolidBrush(UITheme.Neutral50);
            using var selectedBrush = new SolidBrush(UITheme.Neutral100);
            using var accentBrush = new SolidBrush(UITheme.Black);
            using var dividerPen = new Pen(UITheme.Neutral100, 1f);
            using var chipFill = new SolidBrush(UITheme.Neutral100);
            using var chipSelectedFill = new SolidBrush(UITheme.White);
            using var chipPen = new Pen(UITheme.Neutral200, 1f);
            using var trackBrush = new SolidBrush(UITheme.Neutral200);
            using var barFillBrush = new SolidBrush(UITheme.Black);
            using var overdueBgBrush = new SolidBrush(UITheme.AuthBannerErrorBg);
            using var overdueBorderPen = new Pen(UITheme.AuthBannerErrorBorder, 1f);

            const TextFormatFlags cellFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                              TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                                              TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

            for (int i = firstRow; i <= lastRow; i++)
            {
                MyTaskItem task = _rows[i];
                int ry = headerH + i * rowH - _scrollY;
                var rowRect = new Rectangle(0, ry, rowW, rowH);
                bool selected = i == _selectedIndex;
                bool hovered = i == _hoverIndex;
                bool done = task.Status == AssignmentStatus.Completed;

                if (selected)
                {
                    g.FillRectangle(selectedBrush, rowRect);
                    g.FillRectangle(accentBrush, new Rectangle(0, ry + S(8), S(3), Math.Max(S(12), rowH - S(16))));
                }
                else if (hovered)
                {
                    g.FillRectangle(hoverBrush, rowRect);
                }

                if (i < _rows.Count - 1)
                    g.DrawLine(dividerPen, padX, ry + rowH - 1, Math.Max(padX, rowW - padX), ry + rowH - 1);

                int cx = padX;

                // Cột 1: Mã (chip bo 6px đơn sắc, bỏ Consolas)
                string codeText = string.IsNullOrWhiteSpace(task.ContentCode) ? $"#{task.ContentId}" : task.ContentCode;
                int codeTextW = MeasureTextWidth(codeText, UITheme.FontAuthLabel);
                int codeChipW = Math.Min(codeW - S(12), Math.Max(S(56), codeTextW + S(16)));
                int chipH = S(24);
                var codeRect = new Rectangle(cx, ry + (rowH - chipH) / 2, codeChipW, chipH);
                using (var cp = UITheme.CreateRoundedRectanglePath(codeRect, S(6)))
                {
                    g.FillPath(selected ? chipSelectedFill : chipFill, cp);
                    g.DrawPath(chipPen, cp);
                }
                TextRenderer.DrawText(g, codeText, UITheme.FontAuthLabel, codeRect, UITheme.Neutral800,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                cx += codeW;

                // Cột 2: Tiêu đề
                string titleText = string.IsNullOrWhiteSpace(task.ContentTitle) ? Ui.T("WorkspaceUntitled") : task.ContentTitle;
                TextRenderer.DrawText(g, titleText, UITheme.FontAuthBodySemibold,
                    new Rectangle(cx, ry, Math.Max(S(40), titleW - S(16)), rowH),
                    done ? UITheme.Neutral600 : UITheme.AuthTextPrimary, cellFlags);
                cx += titleW;

                // Cột 3: Trạng thái (pill đơn sắc + chấm tròn thang xám)
                var (dotColor, statusLabel) = GetMonochromeStatus(task.Status);
                int statusTextW = MeasureTextWidth(statusLabel, UITheme.FontAuthLabel);
                int dotSz = S(7);
                int statusPillW = Math.Min(statusW - S(10), dotSz + S(6) + statusTextW + S(18));
                var statusRect = new Rectangle(cx, ry + (rowH - chipH) / 2, statusPillW, chipH);
                using (var sp = UITheme.CreateRoundedRectanglePath(statusRect, S(6)))
                {
                    g.FillPath(selected ? chipSelectedFill : chipFill, sp);
                    g.DrawPath(chipPen, sp);
                }
                using (var dotBrush = new SolidBrush(dotColor))
                    g.FillEllipse(dotBrush, statusRect.X + S(9), statusRect.Y + (chipH - dotSz) / 2, dotSz, dotSz);
                TextRenderer.DrawText(g, statusLabel, UITheme.FontAuthLabel,
                    new Rectangle(statusRect.X + S(9) + dotSz + S(6), statusRect.Y, Math.Max(S(20), statusRect.Width - S(20) - dotSz), chipH),
                    UITheme.Neutral700, cellFlags);
                cx += statusW;

                // Cột 4: Ưu tiên (pill đơn sắc)
                if (priorityW > 0)
                {
                    var (pBg, pBorder, pFg, pLabel) = GetMonochromePriority(task.Priority);
                    int pTextW = MeasureTextWidth(pLabel, UITheme.FontAuthLabel);
                    int pPillW = Math.Min(priorityW - S(10), Math.Max(S(48), pTextW + S(18)));
                    var pRect = new Rectangle(cx, ry + (rowH - chipH) / 2, pPillW, chipH);
                    using (var pp = UITheme.CreateRoundedRectanglePath(pRect, S(6)))
                    using (var pFill = new SolidBrush(pBg))
                    using (var pPen = new Pen(pBorder, 1f))
                    {
                        g.FillPath(pFill, pp);
                        g.DrawPath(pPen, pp);
                    }
                    TextRenderer.DrawText(g, pLabel, UITheme.FontAuthLabel, pRect, pFg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    cx += priorityW;
                }

                // Cột 5: Hạn chót (chỉ tô đỏ #DC2626 / nền #FEF2F2 khi Quá hạn)
                if (!task.Deadline.HasValue)
                {
                    TextRenderer.DrawText(g, "—", UITheme.FontAuthBody,
                        new Rectangle(cx, ry, deadlineW - S(10), rowH), UITheme.Neutral400, cellFlags);
                }
                else if (task.IsOverdue)
                {
                    int lateDays = Math.Max(1, TaskRules.DaysLate(task.Deadline, DateTime.Today));
                    string overdueText = string.Format(Ui.T("WorkspaceDLate"), task.Deadline.Value.ToString(Ui.DatePattern), lateDays);
                    int oTextW = MeasureTextWidth(overdueText, UITheme.FontAuthLabel);
                    int oPillW = Math.Min(deadlineW - S(8), oTextW + S(16));
                    var oRect = new Rectangle(cx, ry + (rowH - chipH) / 2, oPillW, chipH);
                    using (var op = UITheme.CreateRoundedRectanglePath(oRect, S(6)))
                    {
                        g.FillPath(overdueBgBrush, op);
                        g.DrawPath(overdueBorderPen, op);
                    }
                    TextRenderer.DrawText(g, overdueText, UITheme.FontAuthLabel, oRect, UITheme.Danger,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                }
                else
                {
                    bool isToday = task.Deadline.Value.Date == DateTime.Today && !done;
                    string dText = isToday
                        ? string.Format(Ui.T("WorkspaceToday"), task.Deadline.Value.ToString(Ui.DatePattern))
                        : task.Deadline.Value.ToString(Ui.DatePattern);
                    TextRenderer.DrawText(g, dText, isToday ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody,
                        new Rectangle(cx, ry, Math.Max(S(30), deadlineW - S(10)), rowH),
                        isToday ? UITheme.AuthTextPrimary : UITheme.Neutral600, cellFlags);
                }
                cx += deadlineW;

                // Cột 6: Tiến độ (Progress bar đen mảnh 6px + số %)
                int percent = Math.Clamp(task.ProgressPercent, 0, 100);
                int pctTextW = S(38);
                int barH = S(6);
                int barW = Math.Max(S(32), progressW - S(16) - pctTextW);
                var trackRect = new Rectangle(cx, ry + (rowH - barH) / 2, barW, barH);
                using (var tp = UITheme.CreateRoundedRectanglePath(trackRect, barH / 2))
                    g.FillPath(trackBrush, tp);
                if (percent > 0)
                {
                    int fillW = Math.Max(barH, barW * percent / 100);
                    var fillRect = new Rectangle(trackRect.X, trackRect.Y, Math.Min(barW, fillW), barH);
                    using var fp = UITheme.CreateRoundedRectanglePath(fillRect, barH / 2);
                    g.FillPath(barFillBrush, fp);
                }
                TextRenderer.DrawText(g, $"{percent}%", UITheme.FontAuthLabel,
                    new Rectangle(trackRect.Right + S(8), ry, pctTextW, rowH), UITheme.Neutral700, cellFlags);
                cx += progressW;

                // Cột 7: Nhóm
                if (teamW > 0)
                {
                    if (task.TeamTotal > 1)
                    {
                        string teamText = $"{task.TeamDone}/{task.TeamTotal}";
                        int tw = Math.Min(teamW - S(8), MeasureTextWidth(teamText, UITheme.FontAuthLabel) + S(16));
                        var tRect = new Rectangle(cx, ry + (rowH - chipH) / 2, tw, chipH);
                        using (var tp = UITheme.CreateRoundedRectanglePath(tRect, chipH / 2))
                        {
                            g.FillPath(selected ? chipSelectedFill : chipFill, tp);
                            g.DrawPath(chipPen, tp);
                        }
                        TextRenderer.DrawText(g, teamText, UITheme.FontAuthLabel, tRect,
                            task.IsTeamCompleted ? UITheme.AuthTextPrimary : UITheme.Neutral700,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    }
                    else
                    {
                        TextRenderer.DrawText(g, "—", UITheme.FontAuthBody,
                            new Rectangle(cx, ry, teamW - S(8), rowH), UITheme.Neutral400, cellFlags);
                    }
                    cx += teamW;
                }

                // Cột 8: Giao bởi (Avatar tròn đơn sắc + tên)
                if (assignedByW > 0)
                {
                    if (string.IsNullOrWhiteSpace(task.AssignedByName))
                    {
                        TextRenderer.DrawText(g, "—", UITheme.FontAuthBody,
                            new Rectangle(cx, ry, assignedByW - S(8), rowH), UITheme.Neutral400, cellFlags);
                    }
                    else
                    {
                        int avatarSz = S(24);
                        var avRect = new Rectangle(cx, ry + (rowH - avatarSz) / 2, avatarSz, avatarSz);
                        UITheme.DrawAvatar(g, ExtractInitials(task.AssignedByName), avRect, UITheme.Neutral800, UITheme.White, UITheme.FontMicro);
                        int nameLeft = avRect.Right + S(8);
                        int nameW = Math.Max(S(20), cx + assignedByW - S(8) - nameLeft);
                        TextRenderer.DrawText(g, task.AssignedByName, UITheme.FontAuthBody,
                            new Rectangle(nameLeft, ry, nameW, rowH), UITheme.AuthTextPrimary, cellFlags);
                    }
                }
            }

            // 3. Thanh cuộn mảnh đơn sắc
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
}
