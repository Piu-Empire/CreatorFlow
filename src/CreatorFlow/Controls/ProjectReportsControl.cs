using CreatorFlow.Contracts.Metrics;
using CreatorFlow.Contracts.Statistics;
using CreatorFlow.Controls.Charts;
using CreatorFlow.Models;
using CreatorFlow.Services;
using CreatorFlow.Services.AI;
using CreatorFlow.Services.Backends;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Màn Báo cáo của Project:
/// - SCRUM-52: hiệu suất Views/Likes/Comments/Shares và Engagement theo Content / Creator / Platform / Project.
/// - SCRUM-55: thống kê số Content (Total / In Progress / Published / Overdue) theo Creator, lọc được theo Creator.
/// - SCRUM-60: AI nhận xét hiệu suất dựa trên đúng số liệu đã lưu (không tự lấy dữ liệu nền tảng, không ghi DB).
/// Số liệu lấy từ Backend (SQL); control chỉ hiển thị, không tự tính hay tự đổi phạm vi project.
/// </summary>
public sealed partial class ProjectReportsControl : UserControl
{
    private static (string Key, string Label)[] Dimensions =>
    [
        ("content", Ui.T("ReportByContent")),
        ("creator", Ui.T("ReportByCreator")),
        ("platform", Ui.T("ReportByPlatform")),
        ("project", Ui.T("EntireProject")),
    ];

    private readonly IMetricBackend _backend;
    private readonly IStatisticsBackend? _statisticsBackend;
    private readonly IPerformanceAiService? _performanceAi;
    private readonly long _projectId;
    private readonly Func<bool>? _isCurrent;

    private readonly List<CreatorFilterOption> _creatorOptions = new();

    // SCRUM-54: view Biểu đồ dùng dữ liệu Board + Metrics đã lưu; mỗi ô là một BarChartPanel.
    private readonly IBoardBackend? _boardBackend;
    private CancellationTokenSource? _chartCts;
    private bool _chartsLoaded;

    private CancellationTokenSource? _aiCts;
    private bool _aiBusy;
    private bool _loadingCreators;
    private bool _statsLoaded;
    private string _current = "content";
    private long? SelectedCreatorId => (_creatorFilter.SelectedItem as CreatorFilterOption)?.CreatorId;

    public ProjectReportsControl(
        IMetricBackend backend, long projectId, IStatisticsBackend? statisticsBackend = null,
        IPerformanceAiService? performanceAi = null, IBoardBackend? boardBackend = null,
        Func<bool>? isCurrent = null)
    {
        _backend = backend;
        _statisticsBackend = statisticsBackend;
        _performanceAi = performanceAi;
        _boardBackend = boardBackend;
        _projectId = projectId;
        _isCurrent = isCurrent;

        InitializeComponent();
        ShowView(ReportView.Metrics);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        LoadSummary(_current);
    }

    /// <summary>Đổi giữa bảng hiệu suất, bảng thống kê Creator và lưới biểu đồ. Mỗi view chỉ tải lần đầu mở.</summary>
    private void ShowView(ReportView view)
    {
        _metricsView.Visible = view == ReportView.Metrics;
        _statsView.Visible = view == ReportView.Statistics;
        _chartsView.Visible = view == ReportView.Charts;
        _syncingView = true;
        try
        {
            segViews.SelectedIndex = (int)view;
        }
        finally
        {
            _syncingView = false;
        }

        if (view == ReportView.Statistics && !_statsLoaded)
        {
            _statsLoaded = true;
            LoadStatistics();
        }

        if (view == ReportView.Charts && !_chartsLoaded)
        {
            _chartsLoaded = true;
            _ = LoadChartsAsync();
        }

        RequestLayout();
    }

    /// <summary>
    /// SCRUM-54: tải card của Board và 2 tổng hợp Metrics (content/platform) rồi vẽ 4 biểu đồ.
    /// Card lỗi → cả view báo lỗi; Metrics lỗi → chỉ ô hiệu suất báo lỗi, 3 biểu đồ card vẫn hiện.
    /// </summary>
    private async Task LoadChartsAsync()
    {
        if (_boardBackend is null)
        {
            SetChartsUnavailable(Ui.T("ConnectToTheServerToSeeCharts"), UITheme.Neutral600);
            return;
        }

        _chartsStatus.Text = Ui.T("LoadingCharts");
        _chartsStatus.ForeColor = UITheme.Neutral600;
        _chartsStatus.Visible = true;
        RequestLayout();

        _chartCts?.Cancel();
        _chartCts = new CancellationTokenSource();
        CancellationToken token = _chartCts.Token;

        try
        {
            List<ContentBoardCard> cards = await _boardBackend.GetBoardCardsAsync(_projectId, token);

            string? metricsError = null;
            MetricsSummaryResponse? contentSummary = null;
            MetricsSummaryResponse? platformSummary = null;

            await Task.Run(() =>
            {
                try
                {
                    contentSummary = _backend.GetMetricsSummary(_projectId, "content");
                }
                catch (Exception ex)
                {
                    metricsError = Ui.Error(ex);
                }

                try
                {
                    platformSummary = _backend.GetMetricsSummary(_projectId, "platform");
                }
                catch (Exception ex)
                {
                    metricsError ??= Ui.Error(ex);
                }
            }, token);

            token.ThrowIfCancellationRequested();
            if (!CanUpdate) return;

            BindCharts(cards, contentSummary, platformSummary, metricsError);
            _chartsStatus.Visible = false;
            RequestLayout();
        }
        catch (OperationCanceledException)
        {
            // Rời trang/đóng control: không hiện lỗi.
        }
        catch (Exception ex)
        {
            if (CanUpdate) SetChartsUnavailable(Ui.T("CouldNotLoadCharts") + Ui.Error(ex), UITheme.Danger);
        }
    }

    private void SetChartsUnavailable(string message, Color color)
    {
        _statusChart.SetEmpty(Ui.T("ContentByStatus2"), message);
        _platformChart.SetEmpty(Ui.T("ContentByPlatform"), message);
        _timelineChart.SetEmpty(Ui.T("MonthlyPublishingPlan"), message);
        _performanceChart.SetEmpty(Ui.T("ContentAndPlatformPerformance"), message);
        _chartsStatus.Text = message;
        _chartsStatus.ForeColor = color;
        _chartsStatus.Visible = true;
        RequestLayout();
    }

    private void BindCharts(
        List<ContentBoardCard> cards,
        MetricsSummaryResponse? contentSummary,
        MetricsSummaryResponse? platformSummary,
        string? metricsError)
    {
        StatusChartData status = ChartDataBuilder.BuildStatus(cards);
        _statusChart.SetBars(
            Ui.T("ContentByStatus2"),
            string.Format(Ui.T("ProjectReportsControl_BoardItemsExcludingArchivedContent"), status.Total),
            status.Buckets.Select(bucket => new ChartBar(
                UITheme.GetStageDisplayName(bucket.Status),
                bucket.Count,
                bucket.Count.ToString("N0"),
                $"{bucket.Percent:0.#}%",
                UITheme.GetStageMonochromeShade(bucket.Status))).ToList());

        PlatformChartData platforms = ChartDataBuilder.BuildPlatforms(cards);
        string platformCaption = platforms.Untagged > 0
            ? string.Format(Ui.T("ProjectReportsControl_ItemsNWithoutAPlatform"), platforms.Total, platforms.Untagged)
            : string.Format(Ui.T("ProjectReportsControl_ItemsNItemsCanHave"), platforms.Total);
        _platformChart.SetBars(
            Ui.T("ContentByPlatform"),
            platformCaption,
            platforms.Buckets.Select((bucket, index) => new ChartBar(
                bucket.Name,
                bucket.Count,
                bucket.Count.ToString("N0"),
                null,
                BarPalette[index % BarPalette.Length])).ToList());

        TimelineChartData timeline = ChartDataBuilder.BuildTimeline(cards);
        string timelineCaption = timeline.NoDate > 0
            ? string.Format(Ui.T("ProjectReportsControl_ByPublicationDateOrDeadline"), timeline.NoDate)
            : Ui.T("ByPublicationDateOrDueDateIf");
        _timelineChart.SetBars(
            Ui.T("MonthlyPublishingPlan"),
            timelineCaption,
            timeline.Buckets.Select(bucket => new ChartBar(
                bucket.Month.ToString("MM/yyyy"),
                bucket.Count,
                bucket.Count.ToString("N0"),
                null,
                UITheme.Neutral700)).ToList());

        if (contentSummary is null || platformSummary is null)
        {
            _performanceChart.SetEmpty(
                Ui.T("ContentAndPlatformPerformance"),
                Ui.T("CouldNotLoadMetrics3") + (metricsError ?? Ui.T("NoData")));
            return;
        }

        PerformanceChartData performance = ChartDataBuilder.BuildPerformance(contentSummary, platformSummary);
        if (performance.TopContents.Count == 0 && performance.Platforms.Count == 0)
        {
            _performanceChart.SetEmpty(Ui.T("ContentAndPlatformPerformance"), Ui.T("NoSavedMetricsForThisProject"));
            return;
        }

        string performanceCaption = performance.ContentTotal == 0
            ? Ui.T("NoSavedMetricsForThisProject")
            : string.Format(Ui.T("ProjectReportsControl_SavedMetricsTopNN"), performance.TopContents.Count, performance.ContentTotal);
        _performanceChart.SetData(
            Ui.T("ContentAndPlatformPerformance"),
            performanceCaption,
            new[]
            {
                new ChartSection(Ui.T("TopByViews"),
                    performance.TopContents.Select(row => new ChartBar(
                        row.Name,
                        row.Views,
                        row.Views.ToString("N0"),
                        EngagementHint(row),
                        UITheme.Neutral900)).ToList()),
                new ChartSection("Platform theo Views",
                    performance.Platforms.Select((row, index) => new ChartBar(
                        row.Name,
                        row.Views,
                        row.Views.ToString("N0"),
                        EngagementHint(row),
                        BarPalette[index % BarPalette.Length])).ToList()),
            });
    }

    private static string? EngagementHint(MetricsSummaryRow row) =>
        row.Views == 0 ? null : $"{row.EngagementPercent:0.##}%";

    private static readonly Color[] BarPalette =
    [
        UITheme.Neutral900,
        UITheme.Neutral700,
        UITheme.Neutral600,
        UITheme.Neutral400,
        UITheme.Neutral300,
        UITheme.Neutral800,
    ];

    private enum ReportView
    {
        Metrics,
        Statistics,
        Charts,
    }

    /// <summary>Tải và hiển thị tổng hợp theo chiều <paramref name="groupBy"/> (content/creator/platform/project).</summary>
    public void LoadSummary(string groupBy)
    {
        if (!CanUpdate) return;
        _current = groupBy;
        SyncDimensionSelector();

        MetricsSummaryResponse response;
        try
        {
            response = _backend.GetMetricsSummary(_projectId, groupBy);
        }
        catch (Exception ex)
        {
            ShowMetricsState(Ui.T("CouldNotLoadMetrics2"), Ui.Error(ex), Ui.T("Retry"), danger: true);
            return;
        }

        if (CanUpdate) Render(response);
    }

    private bool CanUpdate => !IsDisposed && !Disposing && (_isCurrent?.Invoke() ?? true);

    private void SyncDimensionSelector()
    {
        int index = Array.FindIndex(Dimensions, d => d.Key == _current);
        if (index < 0) index = 0;
        if (_dimensionFilter.SelectedIndex == index) return;

        _syncingDimensions = true;
        try
        {
            _dimensionFilter.SelectedIndex = index;
        }
        finally
        {
            _syncingDimensions = false;
        }
    }

    private void ShowMetricsState(string title, string sub, string? buttonText, bool danger)
    {
        gridMetrics.Visible = false;
        pnlMetricsState.ShowState(title, sub, buttonText, danger);
    }

    private void Render(MetricsSummaryResponse response)
    {
        var rows = new List<ReportTableRow>(response.Rows.Count);
        foreach (MetricsSummaryRow row in response.Rows)
        {
            // Views = 0: hiển thị "—" để không gây hiểu lầm là "0% tương tác" (AC1).
            string engagement = row.Views == 0 ? "—" : $"{row.EngagementPercent:0.##}%";
            rows.Add(new ReportTableRow(
            [
                row.Name,
                row.Views.ToString("N0"),
                row.Likes.ToString("N0"),
                row.Comments.ToString("N0"),
                row.Shares.ToString("N0"),
                engagement,
            ]));
        }

        gridMetrics.SetRows(rows);

        if (response.Rows.Count == 0)
        {
            ShowMetricsState(Ui.T("NoMetricsForThisProjectYet"), string.Empty, null, danger: false);
            return;
        }

        pnlMetricsState.Visible = false;
        gridMetrics.Visible = true;
        gridMetrics.Invalidate();
    }

    /// <summary>Tải thống kê Creator theo project hiện tại (và Creator đang chọn, nếu có).</summary>
    public void LoadStatistics()
    {
        if (_statisticsBackend is null)
        {
            ShowStatsState(Ui.T("ConnectToTheServerToSeeStatistics"), string.Empty, null, danger: false);
            return;
        }

        long? creatorId = SelectedCreatorId;
        CreatorStatisticsResponse response;
        try
        {
            response = _statisticsBackend.GetCreatorStatistics(_projectId, creatorId);
        }
        catch (Exception ex)
        {
            ShowStatsState(Ui.T("WorkspaceCouldNotLoadStatistics"), Ui.Error(ex), Ui.T("Retry"), danger: true);
            return;
        }

        // Chỉ nạp lại danh sách chọn khi đang xem tất cả (lúc đó response có đủ Creator của project).
        if (creatorId is null) UpdateCreatorOptions(response.Creators);
        RenderStatistics(response, creatorId is not null);
    }

    private void UpdateCreatorOptions(IReadOnlyList<CreatorStatisticsRow> creators)
    {
        _loadingCreators = true;
        try
        {
            _creatorOptions.Clear();
            _creatorOptions.Add(new CreatorFilterOption(null, Ui.T("AllCreators3")));
            _creatorOptions.AddRange(creators.Select(c => new CreatorFilterOption(c.CreatorId, c.Name)));

            _creatorFilter.Items.Clear();
            foreach (CreatorFilterOption option in _creatorOptions)
                _creatorFilter.Items.Add(option);
            _creatorFilter.SelectedIndex = 0;
            _creatorFilter.Enabled = creators.Count > 0;
        }
        finally
        {
            _loadingCreators = false;
        }
    }

    private void ShowStatsState(string title, string sub, string? buttonText, bool danger)
    {
        gridStats.Visible = false;
        pnlStatsState.ShowState(title, sub, buttonText, danger);
    }

    private void RenderStatistics(CreatorStatisticsResponse response, bool filteredByCreator)
    {
        var rows = new List<ReportTableRow>(response.Creators.Count + 1);
        CreatorStatisticsRow project = response.Project;
        rows.Add(CreateStatisticsRow(project, emphasized: true));

        foreach (CreatorStatisticsRow row in response.Creators)
            rows.Add(CreateStatisticsRow(row, emphasized: false));

        gridStats.SetRows(rows);

        if (response.Creators.Count == 0)
        {
            ShowStatsState(filteredByCreator
                ? Ui.T("WorkspaceThisCreatorHasNoContentInThis")
                : Ui.T("NoCreatorsHaveContentInThisProject"), string.Empty, null, danger: false);
            return;
        }

        pnlStatsState.Visible = false;
        gridStats.Visible = true;
        gridStats.Invalidate();
    }

    private static ReportTableRow CreateStatisticsRow(CreatorStatisticsRow row, bool emphasized)
    {
        int[]? dangerCells = row.Overdue > 0 ? [4] : null;
        return new ReportTableRow(
        [
            row.Name,
            row.Total.ToString("N0"),
            row.InProgress.ToString("N0"),
            row.Published.ToString("N0"),
            row.Overdue.ToString("N0"),
            row.Views.ToString("N0"),
            row.Likes.ToString("N0"),
            row.Comments.ToString("N0"),
            row.Shares.ToString("N0"),
            EngagementText(row),
        ], emphasized, dangerCells);
    }

    private static string EngagementText(CreatorStatisticsRow row) =>
        row.Views == 0 ? "—" : $"{row.EngagementPercent:0.##}%";

    /// <summary>SCRUM-60: gọi AI trên đúng số liệu của view đang mở. Không ghi dữ liệu, không đổi Metrics.</summary>
    private async Task AnalyzeAsync()
    {
        if (_aiBusy || _performanceAi is not { IsConfigured: true } ai)
            return;

        PerformanceAiRequest request;
        try
        {
            request = BuildAiRequest();
        }
        catch (Exception ex)
        {
            // Lỗi khi tải số liệu: báo rõ và KHÔNG gửi dữ liệu rỗng cho AI (AC3).
            pnlAiCard.Visible = true;
            _aiScopeLabel.Text = string.Empty;
            _aiSourceLabel.Text = string.Empty;
            _aiText.Clear();
            _aiCopyButton.Enabled = false;
            ShowAiStatus(Ui.T("CouldNotLoadMetrics3") + Ui.Error(ex), UITheme.Danger);
            return;
        }

        pnlAiCard.Visible = true;
        _aiScopeLabel.Text = Ui.T("Scope") + request.ScopeLabel;
        _aiSourceLabel.Text = SourceText(request.LoadedAt);
        _aiText.Clear();
        _aiCopyButton.Enabled = false;
        ShowAiStatus(Ui.T("Analyzing"), UITheme.Neutral600);
        SetAiBusy(true);

        // Chỉ hủy token cũ; không Dispose ngay để không cắt ngang lời gọi đang dở.
        _aiCts?.Cancel();
        _aiCts = new CancellationTokenSource();
        try
        {
            PerformanceAiResponse response = await ai.AnalyzeAsync(request, _aiCts.Token);
            if (!response.Succeeded)
            {
                ShowAiStatus(response.ErrorMessage ?? Ui.T("NoAIResultReceived"), UITheme.Danger);
                return;
            }

            RenderAi(response);
        }
        catch (OperationCanceledException)
        {
            // Người dùng đóng panel/hủy yêu cầu: không hiện lỗi.
        }
        catch (Exception)
        {
            ShowAiStatus(Ui.T("CannotReachTheAIServicePleaseTry"), UITheme.Danger);
        }
        finally
        {
            SetAiBusy(false);
        }
    }

    /// <summary>Chốt phạm vi + số liệu tại thời điểm gọi, để kết quả cũ không bị hiểu theo bộ lọc mới.</summary>
    private PerformanceAiRequest BuildAiRequest() =>
        _statsView.Visible ? BuildCreatorAiRequest() : BuildMetricsAiRequest();

    private PerformanceAiRequest BuildMetricsAiRequest()
    {
        MetricsSummaryResponse response = _backend.GetMetricsSummary(_projectId, _current);
        List<PerformanceMetricLine> lines = response.Rows
            .Select(row => new PerformanceMetricLine(
                row.Name, row.Views, row.Likes, row.Comments, row.Shares, row.EngagementPercent))
            .ToList();

        return new PerformanceAiRequest
        {
            ProjectId = _projectId,
            ProjectName = ProjectNameForPrompt(),
            Scope = PerformanceScope.Metrics,
            ScopeLabel = DimensionLabel(_current),
            GroupBy = _current,
            LoadedAt = DateTime.Now,
            Metrics = lines,
            IsTruncated = lines.Count > PerformanceAiPromptBuilder.MaxRows,
        };
    }

    private PerformanceAiRequest BuildCreatorAiRequest()
    {
        if (_statisticsBackend is null)
            throw new InvalidOperationException(Ui.T("ConnectToTheServerToSeeStatistics"));

        long? creatorId = SelectedCreatorId;
        CreatorStatisticsResponse response = _statisticsBackend.GetCreatorStatistics(_projectId, creatorId);
        List<PerformanceCreatorLine> lines = response.Creators.Select(ToPerformanceLine).ToList();

        string scopeLabel = creatorId is null
            ? Ui.T("EntireProject")
            : Ui.T("Creator") + ": " + (_creatorOptions.FirstOrDefault(o => o.CreatorId == creatorId)?.Label ?? $"#{creatorId}");

        return new PerformanceAiRequest
        {
            ProjectId = _projectId,
            ProjectName = ProjectNameForPrompt(),
            Scope = PerformanceScope.Creator,
            ScopeLabel = scopeLabel,
            LoadedAt = DateTime.Now,
            Creators = lines,
            ProjectTotals = ToPerformanceLine(response.Project),
            IsTruncated = lines.Count > PerformanceAiPromptBuilder.MaxRows,
        };
    }

    private static PerformanceCreatorLine ToPerformanceLine(CreatorStatisticsRow row) => new(
        row.Name, row.Total, row.InProgress, row.Published, row.Overdue,
        row.Views, row.Likes, row.Comments, row.Shares, row.EngagementPercent);

    private static string DimensionLabel(string key) =>
        Dimensions.FirstOrDefault(d => d.Key == key).Label ?? key;

    private static string ProjectNameForPrompt() =>
        string.IsNullOrWhiteSpace(CurrentSession.CurrentProjectName)
            ? $"Project #{CurrentSession.CurrentProjectId}"
            : CurrentSession.CurrentProjectName;

    private static string SourceText(DateTime loadedAt) =>
        string.Format(Ui.T("ProjectReportsControl_BasedOnSavedMetricsLoaded"), loadedAt)
        + Ui.T("AICannotAccessSocialMediaPlatforms");

    private void RenderAi(PerformanceAiResponse response)
    {
        _aiText.Clear();
        AppendAiHeading(Ui.T("OBSERVATIONS"));
        AppendAiBody(string.IsNullOrWhiteSpace(response.Remarks) ? Ui.T("NoObservations") : response.Remarks);

        if (response.Suggestions.Count > 0)
        {
            AppendAiHeading(Ui.T("SUGGESTIONS"));
            foreach (string suggestion in response.Suggestions)
                AppendAiBody("• " + suggestion);
        }

        _aiCopyButton.Enabled = true;
        if (response.IsStructured)
            ShowAiStatus(Ui.T("AdviceOnly"), UITheme.Neutral600);
        else
            ShowAiStatus(Ui.T("UnexpectedAIResponseFormatCheckTheContent"), UITheme.Danger);
    }

    private void AppendAiHeading(string text)
    {
        _aiText.SelectionStart = _aiText.TextLength;
        _aiText.SelectionLength = 0;
        _aiText.SelectionFont = UITheme.FontAuthBodySemibold;
        _aiText.SelectionColor = UITheme.Neutral900;
        _aiText.AppendText(text + Environment.NewLine);
        _aiText.SelectionFont = UITheme.FontAuthBody;
        _aiText.SelectionColor = UITheme.Neutral800;
    }

    private void AppendAiBody(string text)
    {
        _aiText.SelectionStart = _aiText.TextLength;
        _aiText.SelectionLength = 0;
        _aiText.SelectionFont = UITheme.FontAuthBody;
        _aiText.SelectionColor = UITheme.Neutral800;
        _aiText.AppendText(text + Environment.NewLine);
    }

    private void ShowAiStatus(string message, Color color)
    {
        _aiStatus.Text = message;
        _aiStatus.ForeColor = color;
        RequestLayout();
    }

    private void SetAiBusy(bool busy)
    {
        _aiBusy = busy;
        _aiAnalyzeButton.Enabled = !busy && _performanceAi?.IsConfigured == true;
        _aiCopyButton.Enabled = !busy && _aiText.TextLength > 0;
        UseWaitCursor = busy;
    }

    private void CopyAiResult()
    {
        try
        {
            if (_aiText.TextLength == 0) return;
            Clipboard.SetText(_aiText.Text);
            ShowAiStatus(Ui.T("AnalysisCopied"), UITheme.Neutral600);
        }
        catch (Exception)
        {
            ShowAiStatus(Ui.T("CouldNotCopyToTheClipboard"), UITheme.Danger);
        }
    }

    private void CloseAiPanel()
    {
        _aiCts?.Cancel();
        pnlAiCard.Visible = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _aiCts?.Cancel();
            _aiCts?.Dispose();
            _aiCts = null;

            _chartCts?.Cancel();
            _chartCts?.Dispose();
            _chartCts = null;
        }

        base.Dispose(disposing);
    }

    /// <summary>Một lựa chọn trong combo Creator; <see cref="CreatorId"/> null = tất cả Creator của project.</summary>
    private sealed record CreatorFilterOption(long? CreatorId, string Label)
    {
        public override string ToString() => Label;
    }
}
