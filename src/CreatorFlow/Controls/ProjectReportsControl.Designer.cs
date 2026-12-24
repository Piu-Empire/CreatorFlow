#nullable enable
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Controls.Charts;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Helpers;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

partial class ProjectReportsControl
{
    private bool _arranging;
    private bool _pendingLayout;
    private int _layoutRetryBudget;
    private bool _syncingView;
    private bool _syncingDimensions;

    // Vị trí các card biểu đồ trong khung cuộn (khi AI mở chỉ thấy 2 sơ đồ đầu, cuộn xem 2 sơ đồ còn lại)
    private int _chartsContentWidth;
    private int _chartsCardWidth;
    private int _chartsCardHeight;
    private int _chartsGap;
    private int _chartsGridTop;
    private int _chartsCols;

    // Header + điều hướng + công cụ
    private Label lblTitle = null!;
    private Label lblDesc = null!;
    private SegmentedControl segViews = null!;
    private SettingsActionButton btnAnalyze = null!;

    // View Hiệu suất
    private Panel _metricsView = null!;
    private Label lblDimension = null!;
    private ComboBox _dimensionFilter = null!;
    private RoundedSurfacePanel surfaceDimension = null!;
    private Panel dimensionClipHost = null!;
    private ReportCardPanel pnlMetricsCard = null!;
    private ReportTableView gridMetrics = null!;
    private ReportStatePanel pnlMetricsState = null!;

    // View Creator & Project
    private Panel _statsView = null!;
    private Label lblCreator = null!;
    private ComboBox _creatorFilter = null!;
    private RoundedSurfacePanel surfaceCreator = null!;
    private Panel creatorClipHost = null!;
    private ReportCardPanel pnlStatsCard = null!;
    private ReportTableView gridStats = null!;
    private ReportStatePanel pnlStatsState = null!;

    // View Biểu đồ
    private ChartsScrollPanel _chartsView = null!;
    private Label _chartsStatus = null!;
    private BarChartPanel _statusChart = null!;
    private BarChartPanel _platformChart = null!;
    private BarChartPanel _timelineChart = null!;
    private BarChartPanel _performanceChart = null!;

    // Panel AI phân tích
    private ReportCardPanel pnlAiCard = null!;
    private Label lblAiTitle = null!;
    private Label _aiScopeLabel = null!;
    private Label _aiSourceLabel = null!;
    private Label _aiStatus = null!;
    private RoundedPanel aiTextHost = null!;
    private RichTextBox _aiText = null!;
    private SettingsActionButton _aiAnalyzeButton = null!;
    private SettingsActionButton _aiCopyButton = null!;
    private SettingsActionButton _aiCloseButton = null!;

    private void InitializeComponent()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SuspendLayout();

        Dock = DockStyle.Fill;
        BackColor = UITheme.Neutral50;
        Font = UITheme.FontAuthBody;
        Padding = Padding.Empty;
        AutoScroll = false;
        DoubleBuffered = true;
        Name = "ProjectReportsControl";
        Size = new Size(1600, 900);

        // 1. Header trần
        lblTitle = new Label
        {
            Name = "lblTitle",
            Text = Ui.T("Reports"),
            AutoSize = false,
            Font = UITheme.FontAuthTitle,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.Neutral50,
            UseMnemonic = false,
        };
        lblDesc = new Label
        {
            Name = "lblDesc",
            Text = Ui.T("CompletedPublishedAndOverdueContentByCreator") + Ui.T("Engagement"),
            AutoSize = false,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.Neutral50,
            UseMnemonic = false,
        };

        // 2. Chuyển view + AI phân tích
        segViews = new SegmentedControl
        {
            Name = "segViews",
            Font = UITheme.FontAuthBody,
            Height = 40,
            TabStop = true,
            AccessibleName = Ui.T("WorkspaceReportView"),
            AccessibleDescription = Ui.T("WorkspaceSwitchBetweenPerformanceCreatorsAndProjectAnd"),
        };
        segViews.Items.Clear();
        segViews.Items.AddRange([Ui.T("Performance"), Ui.T("ReportCreatorsProject"), Ui.T("Charts")]);
        segViews.Width = segViews.MeasureTotalWidth();

        btnAnalyze = new SettingsActionButton
        {
            Name = "btnAnalyze",
            Text = Ui.T("AIAnalysis"),
            Kind = SettingsButtonKind.Secondary,
            Height = 40,
            TabIndex = 1,
            AccessibleDescription = Ui.T("WorkspaceAnalyzeTheDisplayedMetricsWithAI"),
        };

        // 3. View Hiệu suất
        lblDimension = new Label
        {
            Name = "lblDimension",
            Text = Ui.T("WorkspaceGroupBy"),
            AutoSize = false,
            Font = UITheme.FontAuthLabel,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.Neutral50,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false,
        };
        _dimensionFilter = new ComboBox
        {
            Name = "dimensionFilter",
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            Font = UITheme.FontAuthBody,
            BackColor = UITheme.White,
            ForeColor = UITheme.AuthTextPrimary,
            IntegralHeight = false,
            TabStop = false,
            Enabled = true,
            AccessibleName = Ui.T("WorkspacePerformanceGrouping"),
            AccessibleDescription = Ui.T("WorkspaceGroupPerformanceByContentCreatorPlatformOr"),
        };
        _dimensionFilter.Items.Clear();
        _dimensionFilter.Items.AddRange(Dimensions.Select(d => d.Label).ToArray());
        _dimensionFilter.SelectedIndex = 0;
        dimensionClipHost = new Panel();
        surfaceDimension = new RoundedSurfacePanel
        {
            Name = "surfaceDimension",
            Radius = 8,
            Height = 40,
            TabIndex = 0,
        };
        surfaceDimension.AttachSprintStyleCombo(dimensionClipHost, _dimensionFilter);

        gridMetrics = new ReportTableView(Ui.T("WorkspacePerformanceByGroup"));
        gridMetrics.SetColumns(
        [
            new ReportTableColumn(Ui.T("Name"), 42, false),
            new ReportTableColumn(Ui.T("Views"), 12, true),
            new ReportTableColumn(Ui.T("Likes"), 11, true),
            new ReportTableColumn(Ui.T("Comments"), 12, true),
            new ReportTableColumn(Ui.T("Shares"), 11, true),
            new ReportTableColumn(Ui.T("ReportEngagementRate"), 12, true),
        ]);

        pnlMetricsState = new ReportStatePanel();
        pnlMetricsCard = new ReportCardPanel();
        pnlMetricsCard.Controls.Add(gridMetrics);
        pnlMetricsCard.Controls.Add(pnlMetricsState);
        pnlMetricsState.BringToFront();
        pnlMetricsState.Visible = false;

        _metricsView = new Panel
        {
            Name = "metricsView",
            BackColor = UITheme.Neutral50,
        };
        _metricsView.Controls.Add(pnlMetricsCard);

        // 4. View Creator & Project
        _creatorFilter = new ComboBox
        {
            Name = "creatorFilter",
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            Font = UITheme.FontAuthBody,
            BackColor = UITheme.White,
            ForeColor = UITheme.AuthTextPrimary,
            IntegralHeight = false,
            TabStop = false,
            Enabled = false,
            AccessibleName = Ui.T("WorkspaceFilterByCreator"),
        };
        creatorClipHost = new Panel();
        surfaceCreator = new RoundedSurfacePanel
        {
            Name = "surfaceCreator",
            Radius = 8,
            Height = 40,
            TabIndex = 1,
            Visible = false,
        };
        surfaceCreator.AttachSprintStyleCombo(creatorClipHost, _creatorFilter);

        lblCreator = new Label
        {
            Name = "lblCreator",
            Text = Ui.T("Creator"),
            AutoSize = false,
            Font = UITheme.FontAuthLabel,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.Neutral50,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false,
            Visible = false,
        };

        gridStats = new ReportTableView(Ui.T("WorkspaceContentStatisticsByCreatorAndProject"));
        gridStats.SetColumns(
        [
            new ReportTableColumn(Ui.T("Creator"), 20, false),
            new ReportTableColumn(Ui.T("Total"), 8, true),
            new ReportTableColumn(Ui.T("InProgress"), 10, true),
            new ReportTableColumn(Ui.T("Published"), 9, true),
            new ReportTableColumn(Ui.T("Overdue"), 9, true),
            new ReportTableColumn(Ui.T("Views"), 9, true),
            new ReportTableColumn(Ui.T("Likes"), 8, true),
            new ReportTableColumn(Ui.T("Comments"), 10, true),
            new ReportTableColumn(Ui.T("Shares"), 8, true),
            new ReportTableColumn(Ui.T("ReportEngagementRate"), 9, true),
        ]);

        pnlStatsState = new ReportStatePanel();
        pnlStatsCard = new ReportCardPanel();
        pnlStatsCard.Controls.Add(gridStats);
        pnlStatsCard.Controls.Add(pnlStatsState);
        pnlStatsState.BringToFront();
        pnlStatsState.Visible = false;

        _statsView = new Panel
        {
            Name = "statsView",
            BackColor = UITheme.Neutral50,
            Visible = false,
        };
        _statsView.Controls.Add(pnlStatsCard);

        // 5. View Biểu đồ
        _chartsStatus = new Label
        {
            Name = "chartsStatus",
            AutoSize = false,
            Font = UITheme.FontAuthError,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.Neutral50,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false,
            Visible = false,
        };
        _statusChart = new BarChartPanel { Name = "statusChart" };
        _platformChart = new BarChartPanel { Name = "platformChart" };
        _timelineChart = new BarChartPanel { Name = "timelineChart" };
        _performanceChart = new BarChartPanel { Name = "performanceChart" };
        _chartsView = new ChartsScrollPanel
        {
            Name = "chartsView",
            BackColor = UITheme.Neutral50,
            Visible = false,
        };
        _chartsView.Controls.AddRange(
        [
            _chartsStatus,
            _statusChart,
            _platformChart,
            _timelineChart,
            _performanceChart,
        ]);

        // 6. Panel AI phân tích
        lblAiTitle = new Label
        {
            Name = "lblAiTitle",
            Text = Ui.T("AIPerformanceAnalysis"),
            AutoSize = false,
            Font = UITheme.FontAuthBodySemibold,
            ForeColor = UITheme.Neutral900,
            BackColor = UITheme.White,
            UseMnemonic = false,
        };
        _aiScopeLabel = new Label
        {
            Name = "aiScopeLabel",
            Text = string.Empty,
            AutoSize = false,
            Font = UITheme.FontAuthLabel,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            UseMnemonic = false,
        };
        _aiSourceLabel = new Label
        {
            Name = "aiSourceLabel",
            Text = string.Empty,
            AutoSize = false,
            Font = UITheme.FontAuthError,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            UseMnemonic = false,
        };
        _aiStatus = new Label
        {
            Name = "aiStatus",
            Text = string.Empty,
            AutoSize = false,
            Font = UITheme.FontAuthError,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            UseMnemonic = false,
        };
        aiTextHost = new RoundedPanel
        {
            Name = "aiTextHost",
            Radius = 8,
            FillColor = UITheme.Neutral50,
            BorderColor = UITheme.Neutral200,
            BorderWidth = 1f,
        };
        _aiText = new RichTextBox
        {
            Name = "aiText",
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = UITheme.Neutral50,
            ForeColor = UITheme.Neutral800,
            Font = UITheme.FontAuthBody,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            DetectUrls = false,
            TabStop = true,
            AccessibleName = Ui.T("WorkspaceAIAnalysisResults"),
        };
        aiTextHost.Controls.Add(_aiText);

        _aiCopyButton = new SettingsActionButton
        {
            Name = "aiCopyButton",
            Text = Ui.T("Copy"),
            Kind = SettingsButtonKind.Secondary,
            Height = 40,
            Enabled = false,
            TabIndex = 0,
        };
        _aiCloseButton = new SettingsActionButton
        {
            Name = "aiCloseButton",
            Text = Ui.T("Close"),
            Kind = SettingsButtonKind.Secondary,
            Height = 40,
            TabIndex = 1,
        };
        _aiAnalyzeButton = btnAnalyze;

        pnlAiCard = new ReportCardPanel
        {
            Name = "aiPanel",
            AccessibleName = Ui.T("WorkspaceAIPerformanceResults"),
            AccessibleDescription = Ui.T("WorkspaceThisAnalysisIsForReferenceOnlyAnd"),
            Visible = false,
        };
        pnlAiCard.Controls.Add(lblAiTitle);
        pnlAiCard.Controls.Add(_aiScopeLabel);
        pnlAiCard.Controls.Add(_aiSourceLabel);
        pnlAiCard.Controls.Add(_aiStatus);
        pnlAiCard.Controls.Add(aiTextHost);
        pnlAiCard.Controls.Add(_aiCopyButton);
        pnlAiCard.Controls.Add(_aiCloseButton);

        Controls.Add(lblTitle);
        Controls.Add(lblDesc);
        Controls.Add(segViews);
        Controls.Add(lblDimension);
        Controls.Add(surfaceDimension);
        Controls.Add(lblCreator);
        Controls.Add(surfaceCreator);
        Controls.Add(btnAnalyze);
        Controls.Add(_metricsView);
        Controls.Add(_statsView);
        Controls.Add(_chartsView);
        Controls.Add(pnlAiCard);

        ResumeLayout(true);

        WireUiEvents();
    }

    private void WireUiEvents()
    {
        SizeChanged += (_, _) => RequestLayout();
        HandleCreated += (_, _) => RequestLayout();
        VisibleChanged += (_, _) => { if (Visible) RequestLayout(); };
        DpiChangedAfterParent += (_, _) => RequestLayout();

        segViews.SelectedIndexChanged += (_, _) =>
        {
            if (_syncingView) return;
            int index = Math.Clamp(segViews.SelectedIndex, 0, 2);
            ShowView((ReportView)index);
        };

        _dimensionFilter.SelectedIndexChanged += (_, _) =>
        {
            if (_syncingDimensions) return;
            int index = _dimensionFilter.SelectedIndex;
            if (index >= 0 && index < Dimensions.Length)
                LoadSummary(Dimensions[index].Key);
        };

        btnAnalyze.Click += async (_, _) => await AnalyzeAsync();
        btnAnalyze.Enabled = _performanceAi?.IsConfigured == true;

        _creatorFilter.SelectedIndexChanged += (_, _) => { if (!_loadingCreators) LoadStatistics(); };
        _creatorFilter.SelectedIndexChanged += (_, _) =>
            RefreshComboSurface(surfaceCreator, _creatorFilter, _creatorSurfaceState, animate: true);
        _creatorFilter.EnabledChanged += (_, _) =>
            RefreshComboSurface(surfaceCreator, _creatorFilter, _creatorSurfaceState, animate: false);
        _dimensionFilter.SelectedIndexChanged += (_, _) =>
            RefreshComboSurface(surfaceDimension, _dimensionFilter, _dimensionSurfaceState, animate: true);
        _dimensionFilter.EnabledChanged += (_, _) =>
            RefreshComboSurface(surfaceDimension, _dimensionFilter, _dimensionSurfaceState, animate: false);

        pnlMetricsState.ActionClicked += (_, _) => LoadSummary(_current);
        pnlStatsState.ActionClicked += (_, _) => LoadStatistics();

        _aiCopyButton.Click += (_, _) => CopyAiResult();
        _aiCloseButton.Click += (_, _) => CloseAiPanel();
        pnlAiCard.VisibleChanged += (_, _) => RequestLayout();

        _chartsView.ScrollChanged += (_, _) => ApplyChartsPositions();
        foreach (BarChartPanel chart in new[] { _statusChart, _platformChart, _timelineChart, _performanceChart })
            chart.MouseWheel += (_, e) => _chartsView.ForwardWheel(e.Delta);

        WireComboSurface(surfaceDimension, _dimensionFilter, _dimensionSurfaceState);
        WireComboSurface(surfaceCreator, _creatorFilter, _creatorSurfaceState);
    }

    private sealed class ComboSurfaceState
    {
        public bool Hovered;
        public bool Focused;
        public Color Border = UITheme.Neutral300;
        public Color TargetBorder = UITheme.Neutral300;
    }

    private readonly ComboSurfaceState _creatorSurfaceState = new();
    private readonly ComboSurfaceState _dimensionSurfaceState = new();

    private void WireComboSurface(RoundedSurfacePanel surface, ComboBox combo, ComboSurfaceState state)
    {
        surface.MouseEnter += (_, _) =>
        {
            if (state.Hovered) return;
            state.Hovered = true;
            RefreshComboSurface(surface, combo, state, animate: true);
        };
        surface.MouseLeave += (_, _) => CheckComboHoverLeave(surface, combo, state);
        combo.GotFocus += (_, _) =>
        {
            state.Focused = true;
            RefreshComboSurface(surface, combo, state, animate: true);
        };
        combo.LostFocus += (_, _) =>
        {
            state.Focused = false;
            RefreshComboSurface(surface, combo, state, animate: true);
        };
        RefreshComboSurface(surface, combo, state, animate: false);
    }

    private void CheckComboHoverLeave(RoundedSurfacePanel surface, ComboBox combo, ComboSurfaceState state)
    {
        if (surface.IsDisposed) return;
        bool inside = surface.IsHandleCreated &&
                      surface.ClientRectangle.Contains(surface.PointToClient(Cursor.Position));
        if (inside || !state.Hovered) return;
        state.Hovered = false;
        RefreshComboSurface(surface, combo, state, animate: true);
    }

    private static Color ResolveComboBorder(ComboBox combo, ComboSurfaceState state)
    {
        if (!combo.Enabled) return UITheme.Neutral200;
        if (state.Focused || combo.SelectedIndex > 0) return UITheme.Neutral900;
        if (state.Hovered) return UITheme.Neutral400;
        return UITheme.Neutral300;
    }

    private void RefreshComboSurface(RoundedSurfacePanel surface, ComboBox combo, ComboSurfaceState state, bool animate)
    {
        if (surface.IsDisposed) return;
        Color fill = combo.Enabled ? UITheme.White : UITheme.Neutral100;
        if (surface.FillColor != fill) surface.FillColor = fill;
        surface.BorderWidth = state.Focused ? 1.5f : 1f;

        Color next = ResolveComboBorder(combo, state);
        if (!animate || !surface.IsHandleCreated)
        {
            state.TargetBorder = state.Border = next;
            surface.BorderColor = next;
            surface.Invalidate();
            return;
        }
        if (next.ToArgb() == state.TargetBorder.ToArgb())
        {
            surface.Invalidate();
            return;
        }
        Color from = state.Border;
        state.TargetBorder = next;
        UiTheme.AnimateColor(surface, from, next, color =>
        {
            if (surface.IsDisposed) return;
            state.Border = color;
            surface.BorderColor = color;
            surface.Invalidate();
        }, 120);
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
        if (IsDisposed || !IsHandleCreated) return;
        if (_arranging) { _pendingLayout = true; return; }
        ArrangePage();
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
            int marginBottom = S(20);
            int contentW = Math.Max(S(300), Math.Min(S(1440), ClientSize.Width - marginX * 2));
            int left = marginX + Math.Max(0, (ClientSize.Width - marginX * 2 - contentW) / 2);
            int y = marginTop;

            // 1. Header trần
            int titleH = Math.Max(S(36), MeasureLine(lblTitle.Text, lblTitle.Font));
            lblTitle.SetBounds(left, y, contentW, titleH);
            y += titleH + S(2);

            int descH = Math.Max(S(20), MeasureWrapped(lblDesc.Text, lblDesc.Font, contentW));
            lblDesc.SetBounds(left, y, contentW, descH);
            y += descH + S(14);

            // 2. Thanh chuyển view + AI
            int toolbarH = ArrangeToolbar(left, y, contentW);
            y += toolbarH + S(14);

            // 3. Vùng nội dung và card AI cùng nằm gọn trong một khung hình (không cuộn trang).
            int availableH = Math.Max(S(160), ClientSize.Height - y - marginBottom);
            int aiH = 0;
            int aiGap = 0;
            if (pnlAiCard.Visible)
            {
                int desiredAiH = MeasureAiCardHeight(contentW);
                int maxAiH = Math.Max(S(160), availableH - S(120) - S(16));
                aiH = Math.Min(desiredAiH, maxAiH);
                aiH = Math.Max(S(160), aiH);
                aiGap = S(16);
            }

            int viewTop = y;
            int viewH = Math.Max(S(100), availableH - aiH - aiGap);

            if (_metricsView.Visible)
            {
                _metricsView.SetBounds(left, viewTop, contentW, viewH);
                ArrangeMetricsView(contentW, viewH);
            }
            if (_statsView.Visible)
            {
                _statsView.SetBounds(left, viewTop, contentW, viewH);
                ArrangeStatsView(contentW, viewH);
            }
            if (_chartsView.Visible)
            {
                _chartsView.SetBounds(left, viewTop, contentW, viewH);
                ArrangeChartsView(contentW, viewH, availableH);
            }

            if (pnlAiCard.Visible)
            {
                int aiTop = viewTop + viewH + aiGap;
                ArrangeAiCard(left, aiTop, contentW, aiH);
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

    private int ArrangeToolbar(int left, int top, int contentW)
    {
        int controlH = S(40);
        int analyzeW = Math.Max(S(124), btnAnalyze.PreferredWidth);
        int segW = Math.Min(segViews.MeasureTotalWidth(), Math.Max(S(180), contentW - analyzeW - S(12)));
        segViews.SetBounds(left, top, segW, controlH);
        btnAnalyze.SetBounds(left + contentW - analyzeW, top, analyzeW, controlH);

        Label? filterLabel = null;
        RoundedSurfacePanel? filterSurface = null;
        if (_metricsView.Visible)
        {
            filterLabel = lblDimension;
            filterSurface = surfaceDimension;
        }
        else if (_statsView.Visible)
        {
            filterLabel = lblCreator;
            filterSurface = surfaceCreator;
        }

        // Mỗi view chỉ hiện đúng bộ lọc của mình trên cùng một hàng với segmented control.
        bool showDimension = ReferenceEquals(filterSurface, surfaceDimension);
        bool showCreator = ReferenceEquals(filterSurface, surfaceCreator);
        if (lblDimension.Visible != showDimension) lblDimension.Visible = showDimension;
        if (surfaceDimension.Visible != showDimension) surfaceDimension.Visible = showDimension;
        if (lblCreator.Visible != showCreator) lblCreator.Visible = showCreator;
        if (surfaceCreator.Visible != showCreator) surfaceCreator.Visible = showCreator;

        if (filterLabel is null || filterSurface is null) return controlH;

        int filterX = left + segW + S(24);
        int filterRight = left + contentW - analyzeW - S(16);
        int available = filterRight - filterX;
        if (available <= S(24))
        {
            if (filterLabel.Visible) filterLabel.Visible = false;
            if (filterSurface.Visible) filterSurface.Visible = false;
            return controlH;
        }

        int labelW = MeasureTextWidth(filterLabel.Text, filterLabel.Font) + S(14);
        int maxSurfaceW = S(240);
        int minSurfaceW = S(132);
        bool showLabel = available - labelW >= minSurfaceW;
        int surfaceW = showLabel
            ? Math.Min(maxSurfaceW, Math.Max(minSurfaceW, available - labelW))
            : Math.Min(maxSurfaceW, Math.Max(S(96), available));

        filterSurface.Radius = S(8);
        if (showLabel)
        {
            filterLabel.SetBounds(filterX, top, labelW, controlH);
            filterSurface.SetBounds(filterX + labelW, top, surfaceW, controlH);
        }
        else
        {
            if (filterLabel.Visible) filterLabel.Visible = false;
            filterSurface.SetBounds(filterX, top, surfaceW, controlH);
        }

        return controlH;
    }

    private void ArrangeMetricsView(int width, int height)
    {
        int cardH = Math.Max(S(80), height);
        pnlMetricsCard.SetBounds(0, 0, width, cardH);
        ArrangeCardContent(pnlMetricsCard, gridMetrics, pnlMetricsState);
    }

    private void ArrangeStatsView(int width, int height)
    {
        int cardH = Math.Max(S(80), height);
        pnlStatsCard.SetBounds(0, 0, width, cardH);
        ArrangeCardContent(pnlStatsCard, gridStats, pnlStatsState);
    }

    private static void ArrangeCardContent(ReportCardPanel card, ReportTableView grid, ReportStatePanel state)
    {
        int innerW = Math.Max(1, card.Width - 2);
        int innerH = Math.Max(1, card.Height - 2);
        grid.SetBounds(1, 1, innerW, innerH);
        state.SetBounds(1, 1, innerW, innerH);
        card.ClipChildren();
        if (state.Visible) state.ArrangeNow();
    }

    private int ChartsStatusHeight(int width) =>
        _chartsStatus.Visible
            ? Math.Max(S(20), MeasureWrapped(_chartsStatus.Text, _chartsStatus.Font, width))
            : 0;

    private void ArrangeChartsView(int width, int height, int fullHeight)
    {
        int statusH = ChartsStatusHeight(width);
        if (_chartsStatus.Visible)
            _chartsStatus.SetBounds(0, 0, width, statusH);
        else
            _chartsStatus.SetBounds(0, 0, 0, 0);

        int gridTop = statusH > 0 ? statusH + S(8) : 0;
        int gap = S(12);
        int cols = width >= S(720) ? 2 : 1;
        int rows = cols == 2 ? 2 : 4;
        BarChartPanel[] charts = [_statusChart, _platformChart, _timelineChart, _performanceChart];

        // Kích thước card gốc = kích thước khi không có panel AI (chia đều 2 hàng).
        int baseCardH = Math.Max(S(120), (Math.Max(height, fullHeight) - gap) / 2);
        int usableW = width;
        int cardW = cols == 2 ? Math.Max(S(120), (usableW - gap) / 2) : usableW;
        int naturalH = charts.Max(chart => chart.PreferredHeightForWidth(cardW));
        int cardH = Math.Max(baseCardH, naturalH);
        int contentH = gridTop + rows * cardH + (rows - 1) * gap;
        bool needScroll = contentH > height;

        if (needScroll)
        {
            int gutter = S(10);
            usableW = Math.Max(S(160), width - gutter);
            cardW = cols == 2 ? Math.Max(S(120), (usableW - gap) / 2) : usableW;
            naturalH = charts.Max(chart => chart.PreferredHeightForWidth(cardW));
            // Giữ card đủ lớn để đọc trọn dữ liệu; đồng thời vừa khít 1 hàng trong khung nhìn
            // để chỉ thấy 2 sơ đồ đầu, hàng sau nằm dưới thanh cuộn.
            cardH = Math.Max(naturalH, Math.Max(S(120), height - gridTop - gap));
            contentH = gridTop + rows * cardH + (rows - 1) * gap;
        }

        _chartsContentWidth = usableW;
        _chartsCardWidth = cardW;
        _chartsCardHeight = cardH;
        _chartsGap = gap;
        _chartsGridTop = gridTop;
        _chartsCols = cols;

        _chartsView.SetScrollRange(contentH, height);
        ApplyChartsPositions();
    }

    private void ApplyChartsPositions()
    {
        int scrollY = _chartsView.ScrollY;
        BarChartPanel[] charts = [_statusChart, _platformChart, _timelineChart, _performanceChart];
        for (int i = 0; i < charts.Length; i++)
        {
            int col = i % _chartsCols;
            int row = i / _chartsCols;
            int x = _chartsCols == 2 && col == 1
                ? _chartsContentWidth - _chartsCardWidth
                : col * (_chartsCardWidth + _chartsGap);
            int y = _chartsGridTop + row * (_chartsCardHeight + _chartsGap) - scrollY;
            charts[i].SetBounds(x, y, _chartsCardWidth, _chartsCardHeight);
        }

        if (_chartsStatus.Visible && _chartsStatus.Height > 0)
            _chartsStatus.SetBounds(0, -scrollY, _chartsContentWidth, _chartsStatus.Height);
    }

    private int MeasureAiCardHeight(int width)
    {
        int pad = S(20);
        int innerW = Math.Max(S(160), width - pad * 2);
        int header = Math.Max(S(22), MeasureLine(lblAiTitle.Text, lblAiTitle.Font)) + S(4);

        if (!string.IsNullOrWhiteSpace(_aiScopeLabel.Text))
            header += Math.Max(S(18), MeasureLine(_aiScopeLabel.Text, _aiScopeLabel.Font)) + S(2);
        if (!string.IsNullOrWhiteSpace(_aiSourceLabel.Text))
            header += Math.Max(S(18), MeasureWrapped(_aiSourceLabel.Text, _aiSourceLabel.Font, innerW)) + S(6);
        if (!string.IsNullOrWhiteSpace(_aiStatus.Text))
            header += Math.Max(S(18), MeasureWrapped(_aiStatus.Text, _aiStatus.Font, innerW)) + S(8);

        return pad + header + S(120) + S(12) + S(40) + pad;
    }

    private void ArrangeAiCard(int left, int top, int width, int height)
    {
        pnlAiCard.SetBounds(left, top, width, height);

        int pad = S(20);
        int innerW = Math.Max(S(160), width - pad * 2);
        int y = pad;

        int titleH = Math.Max(S(22), MeasureLine(lblAiTitle.Text, lblAiTitle.Font));
        lblAiTitle.SetBounds(pad, y, innerW, titleH);
        y += titleH + S(4);

        int scopeH = string.IsNullOrWhiteSpace(_aiScopeLabel.Text)
            ? 0
            : Math.Max(S(18), MeasureLine(_aiScopeLabel.Text, _aiScopeLabel.Font));
        _aiScopeLabel.SetBounds(pad, y, innerW, scopeH);
        if (scopeH > 0) y += scopeH + S(2);

        int sourceH = string.IsNullOrWhiteSpace(_aiSourceLabel.Text)
            ? 0
            : Math.Max(S(18), MeasureWrapped(_aiSourceLabel.Text, _aiSourceLabel.Font, innerW));
        _aiSourceLabel.SetBounds(pad, y, innerW, sourceH);
        if (sourceH > 0) y += sourceH + S(6);

        int statusH = string.IsNullOrWhiteSpace(_aiStatus.Text)
            ? 0
            : Math.Max(S(18), MeasureWrapped(_aiStatus.Text, _aiStatus.Font, innerW));
        _aiStatus.SetBounds(pad, y, innerW, statusH);
        if (statusH > 0) y += statusH + S(8);

        int btnH = S(40);
        int closeW = Math.Max(S(96), _aiCloseButton.PreferredWidth);
        int copyW = Math.Max(S(108), _aiCopyButton.PreferredWidth);
        int footerY = height - pad - btnH;
        _aiCloseButton.SetBounds(pad + innerW - closeW, footerY, closeW, btnH);
        _aiCopyButton.SetBounds(pad + innerW - closeW - S(8) - copyW, footerY, copyW, btnH);

        int textTop = y;
        int textBottom = footerY - S(8);
        int textH = Math.Max(S(28), textBottom - textTop);
        aiTextHost.SetBounds(pad, textTop, innerW, textH);
        int textPadX = S(12);
        int textPadY = S(10);
        _aiText.SetBounds(textPadX, textPadY,
            Math.Max(S(40), aiTextHost.Width - textPadX * 2),
            Math.Max(S(20), aiTextHost.Height - textPadY * 2));

        pnlAiCard.ClipChildren();
    }

    // =========================================================================
    // Nested UI controls (Monochrome Editorial - nội bộ trang Báo cáo)
    // =========================================================================

    /// <summary>Khung cuộn dọc cho lưới biểu đồ: thanh cuộn mảnh đơn sắc, không đổi kích thước card khi mở AI.</summary>
    private sealed class ChartsScrollPanel : Panel
    {
        private int _contentHeight;
        private int _viewportHeight;
        private int _maxScroll;
        private int _scrollY;
        private bool _draggingThumb;
        private bool _thumbHovered;
        private int _dragStartMouseY;
        private int _dragStartScrollY;

        public event EventHandler? ScrollChanged;

        public int ScrollY => _scrollY;

        public ChartsScrollPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            DoubleBuffered = true;
            TabStop = false;
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        private Rectangle TrackRect => new Rectangle(
            Math.Max(0, Width - S(7)), S(4), S(4), Math.Max(0, Height - S(8)));

        private Rectangle GetThumbRect()
        {
            Rectangle track = TrackRect;
            if (_maxScroll <= 0 || _contentHeight <= 0 || track.Height <= 0) return Rectangle.Empty;
            int viewport = Math.Max(1, _viewportHeight);
            int thumbH = Math.Max(S(32), (int)Math.Round(track.Height * (double)viewport / _contentHeight));
            thumbH = Math.Min(track.Height, thumbH);
            int travel = Math.Max(0, track.Height - thumbH);
            int y = track.Y + (travel > 0
                ? (int)Math.Round(travel * (_scrollY / (double)_maxScroll))
                : 0);
            return new Rectangle(track.X, y, track.Width, thumbH);
        }

        public void SetScrollRange(int contentHeight, int viewportHeight)
        {
            _contentHeight = Math.Max(0, contentHeight);
            _viewportHeight = Math.Max(0, viewportHeight);
            _maxScroll = Math.Max(0, _contentHeight - _viewportHeight);
            int next = Math.Clamp(_scrollY, 0, _maxScroll);
            bool changed = next != _scrollY;
            _scrollY = next;
            if (changed || _maxScroll == 0)
            {
                _draggingThumb = false;
                _thumbHovered = false;
                Cursor = Cursors.Default;
            }
            Invalidate();
        }

        private void HandleWheel(int delta)
        {
            if (_maxScroll <= 0) return;
            int step = Math.Sign(delta);
            if (step == 0) return;
            int amount = Math.Max(S(48), _viewportHeight / 3);
            int next = Math.Clamp(_scrollY - step * amount, 0, _maxScroll);
            if (next == _scrollY) return;
            _scrollY = next;
            Invalidate();
            ScrollChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ForwardWheel(int delta) => HandleWheel(delta);

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            HandleWheel(e.Delta);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left || _maxScroll <= 0) return;

            Rectangle thumb = GetThumbRect();
            if (thumb.Contains(e.Location))
            {
                _draggingThumb = true;
                _dragStartMouseY = e.Y;
                _dragStartScrollY = _scrollY;
                Capture = true;
                Invalidate();
                return;
            }

            Rectangle track = TrackRect;
            if (track.Contains(e.Location))
            {
                int travel = Math.Max(1, track.Height - thumb.Height);
                double ratio = Math.Clamp((e.Y - track.Y - thumb.Height / 2d) / travel, 0d, 1d);
                int next = (int)Math.Round(ratio * _maxScroll);
                if (next == _scrollY) return;
                _scrollY = next;
                Invalidate();
                ScrollChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_draggingThumb)
            {
                Rectangle track = TrackRect;
                Rectangle thumb = GetThumbRect();
                int travel = Math.Max(1, track.Height - thumb.Height);
                int deltaY = e.Y - _dragStartMouseY;
                int next = _dragStartScrollY + (int)Math.Round(deltaY * (double)_maxScroll / travel);
                next = Math.Clamp(next, 0, _maxScroll);
                if (next != _scrollY)
                {
                    _scrollY = next;
                    Invalidate();
                    ScrollChanged?.Invoke(this, EventArgs.Empty);
                }
                return;
            }

            bool hover = _maxScroll > 0 && GetThumbRect().Contains(e.Location);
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

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_maxScroll <= 0 || Width <= 4 || Height <= 4) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle track = TrackRect;
            if (track.Height <= 0) return;
            using (var trackPath = UITheme.CreateRoundedRectanglePath(track, Math.Max(1, track.Width / 2)))
            using (var trackBrush = new SolidBrush(UITheme.Neutral100))
            {
                g.FillPath(trackBrush, trackPath);
            }

            Rectangle thumb = GetThumbRect();
            if (thumb.Width <= 0 || thumb.Height <= 0) return;
            Color fill = _draggingThumb || _thumbHovered ? UITheme.Neutral400 : UITheme.Neutral300;
            using var thumbPath = UITheme.CreateRoundedRectanglePath(thumb, Math.Max(1, thumb.Width / 2));
            using var thumbBrush = new SolidBrush(fill);
            g.FillPath(thumbBrush, thumbPath);
        }
    }

    private sealed class ReportCardPanel : Panel
    {
        public ReportCardPanel()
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

    private sealed class ReportStatePanel : Panel
    {
        private readonly Label _title = new();
        private readonly Label _sub = new();
        private readonly SettingsActionButton _button = new();

        public event EventHandler? ActionClicked;

        public ReportStatePanel()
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
            _sub.Font = UITheme.FontAuthError;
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

        private static int MeasureLine(string text, Font font) =>
            TextRenderer.MeasureText(text, font, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Height + 2;

        private static int MeasureWrapped(string text, Font font, int width)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
        }

        public void ShowState(string title, string sub, string? buttonText, bool danger)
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
            int titleH = _title.Visible ? Math.Max(S(22), MeasureLine(_title.Text, _title.Font)) : 0;
            int subW = Math.Min(innerW, S(480));
            int subH = _sub.Visible ? Math.Max(S(18), MeasureWrapped(_sub.Text, _sub.Font, subW)) : 0;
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

    private sealed record ReportTableColumn(string Header, int Weight, bool RightAlign);

    private sealed record ReportTableRow(string[] Cells, bool Emphasized = false, int[]? DangerCells = null);

    /// <summary>Bảng dữ liệu GDI+ đơn sắc: header Neutral50, hover Neutral50, chọn Neutral100 + vạch đen 3px.</summary>
    private sealed class ReportTableView : Control
    {
        private readonly ToolTip _toolTip = new();
        private readonly List<ReportTableColumn> _columns = new();
        private readonly List<ReportTableRow> _rows = new();
        private int _selectedIndex = -1;
        private int _hoverIndex = -1;
        private int _hoverColumn = -1;
        private int _scrollY;
        private bool _draggingThumb;
        private int _dragStartMouseY;
        private int _dragStartScrollY;
        private bool _thumbHovered;
        private string _activeTip = string.Empty;

        public ReportTableView(string accessibleName)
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

        public void SetColumns(IReadOnlyList<ReportTableColumn> columns)
        {
            _columns.Clear();
            _columns.AddRange(columns);
            Invalidate();
        }

        public void SetRows(IReadOnlyList<ReportTableRow> rows)
        {
            _rows.Clear();
            _rows.AddRange(rows);
            _hoverIndex = -1;
            _hoverColumn = -1;
            _selectedIndex = -1;
            _scrollY = 0;
            _activeTip = string.Empty;
            _toolTip.SetToolTip(this, null);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _toolTip.Dispose();
            base.Dispose(disposing);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key is Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown)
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

        private int HitTestRow(Point location)
        {
            if (location.Y < HeaderHeight || location.Y >= Height || _rows.Count == 0) return -1;
            if (MaxScrollY > 0 && location.X >= Width - ScrollBarGutter) return -1;
            int idx = (location.Y - HeaderHeight + _scrollY) / RowHeight;
            return idx >= 0 && idx < _rows.Count ? idx : -1;
        }

        private int[] ComputeColumnWidths(int usable)
        {
            int count = _columns.Count;
            int[] widths = new int[count];
            if (count == 0) return widths;
            int totalWeight = 0;
            foreach (ReportTableColumn col in _columns) totalWeight += Math.Max(1, col.Weight);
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

        private int HitTestColumn(int x, int padX, int usable)
        {
            int[] widths = ComputeColumnWidths(usable);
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
            int col = -1;
            if (row >= 0)
            {
                int padX = S(20);
                int usable = UsableWidth;
                col = HitTestColumn(clientPoint.X, padX, usable);
            }

            bool overScroll = MaxScrollY > 0 && clientPoint.X >= Width - ScrollBarGutter;
            Cursor = row >= 0 || _thumbHovered ? Cursors.Hand : Cursors.Default;

            bool dirty = false;
            if (row != _hoverIndex) { _hoverIndex = row; dirty = true; }
            if (col != _hoverColumn) { _hoverColumn = col; dirty = true; }

            string tip = string.Empty;
            if (row >= 0 && row < _rows.Count && col >= 0 && col < _columns.Count &&
                col < _rows[row].Cells.Length && !overScroll)
            {
                string cell = _rows[row].Cells[col] ?? string.Empty;
                int[] widths = ComputeColumnWidths(UsableWidth);
                int cellW = widths[col] - S(8);
                Font font = _rows[row].Emphasized ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;
                int textW = MeasureTextWidth(cell, font);
                if (cell.Length > 0 && textW > Math.Max(S(16), cellW))
                    tip = cell;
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
            if (_hoverIndex != -1 || _hoverColumn != -1 || _thumbHovered)
            {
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

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_rows.Count == 0) return;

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

            if (next != _selectedIndex && next >= 0)
            {
                e.Handled = true;
                _selectedIndex = next;
                EnsureIndexVisible(_selectedIndex);
                Invalidate();
            }
        }

        private int UsableWidth => Math.Max(S(160), Width - S(20) * 2 - (MaxScrollY > 0 ? ScrollBarGutter : 0));

        private static int MeasureTextWidth(string text, Font font) =>
            TextRenderer.MeasureText(text, font, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;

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
            int[] widths = ComputeColumnWidths(usable);

            // 1. Header cột
            using (var headFill = new SolidBrush(UITheme.Neutral50))
                g.FillRectangle(headFill, 0, 0, Width, headerH);
            using (var headLine = new Pen(UITheme.Neutral200, 1f))
                g.DrawLine(headLine, 0, headerH - 1, Width, headerH - 1);

            const TextFormatFlags cellLeft = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                             TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                                             TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            const TextFormatFlags cellRight = TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                                              TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                                              TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

            int hx = padX;
            for (int c = 0; c < _columns.Count && c < widths.Length; c++)
            {
                ReportTableColumn col = _columns[c];
                var rect = new Rectangle(hx, 0, Math.Max(S(20), widths[c] - S(8)), headerH);
                TextRenderer.DrawText(g, col.Header, UITheme.FontAuthLabel, rect, UITheme.Neutral600,
                    col.RightAlign ? cellRight : cellLeft);
                hx += widths[c];
            }

            if (_rows.Count == 0 || ViewportHeight <= 0) return;

            // 2. Dòng dữ liệu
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
                ReportTableRow row = _rows[i];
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
                Font cellFont = row.Emphasized ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;
                for (int c = 0; c < widths.Length && c < _columns.Count; c++)
                {
                    string text = c < row.Cells.Length ? row.Cells[c] ?? string.Empty : string.Empty;
                    bool danger = row.DangerCells is not null && Array.IndexOf(row.DangerCells, c) >= 0;
                    Color fore = danger ? UITheme.Danger
                        : row.Emphasized ? UITheme.AuthTextPrimary
                        : UITheme.Neutral800;
                    var rect = new Rectangle(cx, ry, Math.Max(S(20), widths[c] - S(8)), rowH);
                    TextRenderer.DrawText(g, text, cellFont, rect, fore,
                        _columns[c].RightAlign ? cellRight : cellLeft);
                    cx += widths[c];
                }
            }

            // 3. Thanh cuộn dọc mảnh đơn sắc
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
