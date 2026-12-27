using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Màn hình Tổng quan Project (Summary / Dashboard) theo phong cách Monochrome Editorial.
/// Chỉ đọc dữ liệu từ <see cref="CardProvider"/> và giữ nguyên 100% cách tính 6 KPI qua <see cref="DashboardMetrics.From"/>.
/// </summary>
public sealed class DashboardControl : UserControl
{
    // 7 giai đoạn dùng chung tên & thang xám–đen duy nhất từ UITheme (khớp 100% với Board)
    private static readonly (ContentStatus Status, string Label, Color Shade)[] StageDefs =
    {
        (ContentStatus.Idea,       UITheme.GetStageDisplayName(ContentStatus.Idea),       UITheme.GetStageMonochromeShade(ContentStatus.Idea)),
        (ContentStatus.Script,     UITheme.GetStageDisplayName(ContentStatus.Script),     UITheme.GetStageMonochromeShade(ContentStatus.Script)),
        (ContentStatus.Production, UITheme.GetStageDisplayName(ContentStatus.Production), UITheme.GetStageMonochromeShade(ContentStatus.Production)),
        (ContentStatus.Editing,    UITheme.GetStageDisplayName(ContentStatus.Editing),    UITheme.GetStageMonochromeShade(ContentStatus.Editing)),
        (ContentStatus.Review,     UITheme.GetStageDisplayName(ContentStatus.Review),     UITheme.GetStageMonochromeShade(ContentStatus.Review)),
        (ContentStatus.Ready,      UITheme.GetStageDisplayName(ContentStatus.Ready),      UITheme.GetStageMonochromeShade(ContentStatus.Ready)),
        (ContentStatus.Published,  UITheme.GetStageDisplayName(ContentStatus.Published),  UITheme.GetStageMonochromeShade(ContentStatus.Published)),
    };

    internal sealed record StageSlice(ContentStatus Status, string Label, Color Shade, int Count, int Percent);

    internal sealed record AttentionRow(ContentBoardCard Card, string Title, string StageLabel, string DueBadge, bool IsOverdue, int SortOrder);

    internal sealed record SummarySnapshot(
        DashboardCounts Counts,
        int CompletionPercent,
        StageSlice[] Stages,
        int OverdueAttentionCount,
        int UpcomingAttentionCount,
        AttentionRow[] VisibleAttention,
        int HiddenAttentionCount);

    private readonly Panel _scrollHost;
    private readonly Panel _contentCanvas;
    private readonly Panel _headerPanel;
    private readonly Label _titleLabel;
    private readonly Label _subtitleLabel;
    private readonly CompletionPill _completionPill;

    private readonly StatCard _total;
    private readonly StatCard _inProgress;
    private readonly StatCard _waitingReview;
    private readonly StatCard _ready;
    private readonly StatCard _published;
    private readonly StatCard _overdue;
    private readonly StatCard[] _allKpis;

    private readonly PipelineBreakdownCard _pipelineCard;
    private readonly AttentionCard _attentionCard;
    private readonly Panel _stateCard;
    private readonly Label _stateLabel;

    private readonly SkeletonCard[] _kpiSkeletons = new SkeletonCard[6];
    private readonly SkeletonCard _leftSkeleton = new();
    private readonly SkeletonCard _rightSkeleton = new();

    private readonly ToolTip _toolTip = new();

    private bool _isLoading;
    private bool _hasData;
    private string? _stateMessage;

    /// <summary>Phát ra khi người dùng bấm vào một bài trong khối "Cần chú ý".</summary>
    public event EventHandler<ContentBoardCard>? ContentSelected;

    /// <summary>Nguồn cards dùng chung với Board (BoardForm gán khi mở màn hình; null = chưa chọn project).</summary>
    public Func<List<ContentBoardCard>?>? CardProvider { get; set; }

    /// <summary>Lý do không có nguồn dữ liệu (server chưa nối Board cho Project này).</summary>
    public string? UnavailableReason { get; set; }

    public DashboardControl()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = UITheme.Neutral50;
        Font = UITheme.FontAuthBody;

        _scrollHost = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Neutral50,
            AutoScroll = true
        };
        _scrollHost.HorizontalScroll.Maximum = 0;
        _scrollHost.HorizontalScroll.Enabled = false;
        _scrollHost.HorizontalScroll.Visible = false;

        _contentCanvas = new DoubleBufferedPanel
        {
            BackColor = UITheme.Neutral50,
            Location = Point.Empty
        };

        // Tầng 1: Header
        _headerPanel = new DoubleBufferedPanel { BackColor = UITheme.Neutral50 };
        _titleLabel = new Label
        {
            Text = Ui.T("Overview"),
            Font = UITheme.FontAuthTitle,
            ForeColor = UITheme.AuthTextPrimary,
            AutoSize = true,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        _subtitleLabel = new Label
        {
            Text = Ui.T("ProjectContentByStage"),
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            AutoSize = true,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        _completionPill = new CompletionPill { Visible = false };
        _headerPanel.Controls.Add(_titleLabel);
        _headerPanel.Controls.Add(_subtitleLabel);
        _headerPanel.Controls.Add(_completionPill);

        // Tầng 2: 6 thẻ KPI đơn sắc (icon chip nền #F5F5F5, icon #171717, không hover, nhãn 100% tiếng Việt)
        _total = new StatCard(Ui.T("Total"), Ui.T("AllProjectContent"), false, UIIcons.List, _toolTip);
        _inProgress = new StatCard(Ui.T("InProgress"), Ui.T("ProductionAndEditing"), false, UIIcons.Chart, _toolTip);
        _waitingReview = new StatCard(Ui.T("PendingReview"), Ui.T("WaitingForReview"), false, UIIcons.ReviewQueue, _toolTip);
        _ready = new StatCard(Ui.T("Ready"), Ui.T("ReadyToPublish"), false, UIIcons.CheckCircle, _toolTip);
        _published = new StatCard(Ui.T("Published2"), Ui.T("PublishedToPlatforms"), false, UIIcons.Upload, _toolTip);
        _overdue = new StatCard(Ui.T("Overdue"), Ui.T("OverdueAndUnpublished"), true, UIIcons.Warning, _toolTip);
        _allKpis = [_total, _inProgress, _waitingReview, _ready, _published, _overdue];

        // Tầng 3: 2 khối đối xứng
        _pipelineCard = new PipelineBreakdownCard();
        _attentionCard = new AttentionCard();
        _attentionCard.RowClicked += (_, card) => ContentSelected?.Invoke(this, card);

        // Trạng thái thông báo / chưa chọn project
        _stateCard = new MessageCard();
        _stateLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.White,
            Padding = new Padding(24)
        };
        _stateCard.Controls.Add(_stateLabel);
        _stateCard.Visible = false;

        _contentCanvas.Controls.Add(_headerPanel);
        foreach (StatCard kpi in _allKpis) _contentCanvas.Controls.Add(kpi);
        _contentCanvas.Controls.Add(_pipelineCard);
        _contentCanvas.Controls.Add(_attentionCard);
        _contentCanvas.Controls.Add(_stateCard);

        for (int i = 0; i < _kpiSkeletons.Length; i++)
        {
            _kpiSkeletons[i] = new SkeletonCard { Visible = false };
            _contentCanvas.Controls.Add(_kpiSkeletons[i]);
        }
        _leftSkeleton.Visible = false;
        _rightSkeleton.Visible = false;
        _contentCanvas.Controls.Add(_leftSkeleton);
        _contentCanvas.Controls.Add(_rightSkeleton);

        _scrollHost.Controls.Add(_contentCanvas);
        Controls.Add(_scrollHost);

        _scrollHost.SizeChanged += (_, _) => PerformResponsiveLayout();
        SizeChanged += (_, _) => PerformResponsiveLayout();
    }

    /// <summary>Hiện trạng thái "đang tải" (skeleton #F5F5F5) trong lúc chờ BoardForm nạp lại card.</summary>
    public void BeginLoading()
    {
        _isLoading = true;
        _hasData = false;
        _stateMessage = null;
        _completionPill.Visible = false;
        ApplyVisibilityAndLayout();
    }

    /// <summary>Hiện một thông báo trạng thái (vd. lỗi tải dữ liệu) thay cho lưới chỉ số.</summary>
    public void ShowMessage(string message) => ShowState(message);

    /// <summary>Tải lại từ provider (BoardForm gọi khi mở màn hình và khi đổi/reload Project).</summary>
    public void RefreshData()
    {
        if (UnavailableReason is { } unavailable)
        {
            ShowState(unavailable);
            return;
        }

        List<ContentBoardCard>? cards;
        try
        {
            cards = CardProvider?.Invoke();
        }
        catch
        {
            ShowState(Ui.T("CouldNotLoadDataCheckYourConnection"));
            return;
        }

        if (cards is null)
        {
            ShowState(Ui.T("SelectAProjectToSeeItsOverview"));
            return;
        }

        Point savedScroll = _scrollHost.AutoScrollPosition;
        _scrollHost.SuspendLayout();
        _contentCanvas.SuspendLayout();
        try
        {
            SummarySnapshot snapshot = BuildSnapshot(cards, DateTime.Today);

            _total.SetValue(snapshot.Counts.Total);
            _inProgress.SetValue(snapshot.Counts.InProgress);
            _waitingReview.SetValue(snapshot.Counts.WaitingReview);
            _ready.SetValue(snapshot.Counts.Ready);
            _published.SetValue(snapshot.Counts.Published);
            _overdue.SetValue(snapshot.Counts.Overdue);

            _completionPill.SetData(snapshot.Counts.Published, snapshot.Counts.Total, snapshot.CompletionPercent);
            _pipelineCard.SetData(snapshot.Counts.Total, snapshot.Stages);
            _attentionCard.SetData(
                snapshot.OverdueAttentionCount + snapshot.UpcomingAttentionCount,
                snapshot.VisibleAttention,
                snapshot.HiddenAttentionCount);

            _isLoading = false;
            _hasData = true;
            _stateMessage = null;
            ApplyVisibilityAndLayout();
        }
        finally
        {
            _contentCanvas.ResumeLayout(true);
            _scrollHost.ResumeLayout(true);
            if (_scrollHost.AutoScroll)
            {
                _scrollHost.AutoScrollPosition = new Point(0, Math.Abs(savedScroll.Y));
            }
        }
    }

    private void ShowState(string message)
    {
        _isLoading = false;
        _hasData = false;
        _stateMessage = message;
        _stateLabel.Text = message;
        _completionPill.Visible = false;
        ApplyVisibilityAndLayout();
    }

    private void ApplyVisibilityAndLayout()
    {
        bool showData = _hasData && !_isLoading && _stateMessage is null;
        bool showSkeleton = _isLoading;
        bool showState = !showData && !showSkeleton;

        foreach (StatCard kpi in _allKpis) kpi.Visible = showData;
        _pipelineCard.Visible = showData;
        _attentionCard.Visible = showData;

        foreach (SkeletonCard sk in _kpiSkeletons) sk.Visible = showSkeleton;
        _leftSkeleton.Visible = showSkeleton;
        _rightSkeleton.Visible = showSkeleton;

        _stateCard.Visible = showState;
        PerformResponsiveLayout();
    }

    private void PerformResponsiveLayout()
    {
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;

        float scale = DeviceDpi / 96f;
        int S(int px) => (int)Math.Round(px * scale);

        int margin = S(32);
        int marginV = S(20);
        int tierGap = S(16);
        int cardGap = S(16);
        int maxContentW = S(1200);

        int viewportW = _scrollHost.ClientSize.Width;
        int viewportH = _scrollHost.ClientSize.Height;

        // Đo chiều cao tự nhiên của các phần để biết có cần thanh cuộn dọc hay không
        int availW = Math.Max(S(280), viewportW - margin * 2);
        int contentW = Math.Min(maxContentW, availW);
        int logicalContentW = (int)Math.Round(contentW / scale);

        // Responsive breakpoints theo chiều rộng nội dung (logical px)
        int kpiCols = logicalContentW >= 900 ? 3 : (logicalContentW >= 600 ? 2 : 1);
        int kpiRows = (int)Math.Ceiling(6.0 / kpiCols);
        bool stackTier3 = logicalContentW < 600 || (logicalContentW < 900 && (contentW - cardGap) / 2 < S(300));
        bool stackPill = logicalContentW < 600;

        // Tầng 1: Header (không cắt chân chữ)
        int titleH = _titleLabel.PreferredHeight;
        int subH = _subtitleLabel.PreferredHeight;
        int pillW = _completionPill.Visible ? _completionPill.PreferredWidth(scale) : 0;
        int pillH = S(32);

        int headerH;
        _titleLabel.Location = new Point(-S(3), 0);
        if (stackPill && _completionPill.Visible)
        {
            _subtitleLabel.MaximumSize = new Size(contentW, 0);
            _subtitleLabel.Location = new Point(0, titleH + S(8));
            _completionPill.SetBounds(0, _subtitleLabel.Bottom + S(12), pillW, pillH);
            headerH = _completionPill.Bottom;
        }
        else
        {
            int leftMaxW = _completionPill.Visible ? Math.Max(S(180), contentW - pillW - S(16)) : contentW;
            _subtitleLabel.MaximumSize = new Size(leftMaxW, 0);
            _subtitleLabel.Location = new Point(0, titleH + S(8));
            headerH = Math.Max(titleH + S(8) + _subtitleLabel.PreferredHeight, pillH);
            if (_completionPill.Visible)
            {
                _completionPill.SetBounds(contentW - pillW, (headerH - pillH) / 2, pillW, pillH);
            }
        }

        int kpiCardH = S(114);
        int kpiTotalH = kpiRows * kpiCardH + (kpiRows - 1) * cardGap;

        int minTier3H = S(260);
        int tier3H;
        if (stackTier3)
        {
            tier3H = Math.Max(S(296), minTier3H);
        }
        else
        {
            int remainingH = viewportH - marginV - headerH - tierGap - kpiTotalH - tierGap - marginV;
            tier3H = Math.Max(minTier3H, remainingH);
        }

        int totalContentH;
        if (_stateCard.Visible)
        {
            int stateH = Math.Max(S(240), viewportH - marginV * 2 - headerH - tierGap);
            totalContentH = marginV + headerH + tierGap + stateH + marginV;
        }
        else
        {
            int tier3TotalH = stackTier3 ? (tier3H * 2 + cardGap) : tier3H;
            totalContentH = marginV + headerH + tierGap + kpiTotalH + tierGap + tier3TotalH + marginV;
        }

        // Lề trái = lề phải = 32px kể cả khi có thanh cuộn dọc; tắt AutoScroll khi vừa khít 1 màn hình
        bool needsVScroll = totalContentH > viewportH;
        if (_scrollHost.AutoScroll != needsVScroll)
        {
            _scrollHost.AutoScroll = needsVScroll;
        }
        int scrollBarW = needsVScroll ? SystemInformation.VerticalScrollBarWidth : 0;
        int effectiveViewportW = Math.Max(S(320), _scrollHost.Width - scrollBarW);
        contentW = Math.Min(maxContentW, Math.Max(S(280), effectiveViewportW - margin * 2));
        int leftX = margin + Math.Max(0, (effectiveViewportW - margin * 2 - contentW) / 2);

        _scrollHost.HorizontalScroll.Maximum = 0;
        _scrollHost.HorizontalScroll.Enabled = false;
        _scrollHost.HorizontalScroll.Visible = false;

        _contentCanvas.Size = new Size(effectiveViewportW, needsVScroll ? totalContentH : viewportH);

        int y = marginV;
        _headerPanel.SetBounds(leftX, y, contentW, headerH);
        if (!stackPill && _completionPill.Visible)
        {
            _completionPill.Left = contentW - pillW;
        }
        y += headerH + tierGap;

        if (_stateCard.Visible)
        {
            int stateH = Math.Max(S(240), viewportH - marginV * 2 - headerH - tierGap);
            _stateCard.SetBounds(leftX, y, contentW, stateH);
            return;
        }

        // Đặt 6 thẻ KPI (hoặc 6 skeleton) thẳng mép trái & mép phải
        int kpiW = (contentW - cardGap * (kpiCols - 1)) / kpiCols;
        int kpiRemainder = contentW - (kpiW * kpiCols + cardGap * (kpiCols - 1));
        for (int i = 0; i < 6; i++)
        {
            int col = i % kpiCols;
            int row = i / kpiCols;
            int cx = leftX + col * (kpiW + cardGap);
            int cy = y + row * (kpiCardH + cardGap);
            int cw = col == kpiCols - 1 ? kpiW + kpiRemainder : kpiW;
            Control target = _isLoading ? _kpiSkeletons[i] : _allKpis[i];
            target.SetBounds(cx, cy, cw, kpiCardH);
        }

        y += kpiTotalH + tierGap;

        // Đặt tầng 3 (2 khối đối xứng cao bằng nhau)
        Control leftBlock = _isLoading ? _leftSkeleton : _pipelineCard;
        Control rightBlock = _isLoading ? _rightSkeleton : _attentionCard;

        if (stackTier3)
        {
            leftBlock.SetBounds(leftX, y, contentW, tier3H);
            rightBlock.SetBounds(leftX, y + tier3H + cardGap, contentW, tier3H);
        }
        else
        {
            int halfW = (contentW - cardGap) / 2;
            int rightW = contentW - halfW - cardGap;
            leftBlock.SetBounds(leftX, y, halfW, tier3H);
            rightBlock.SetBounds(leftX + halfW + cardGap, y, rightW, tier3H);
        }
    }

    // =========================================================================
    // LOGIC TÍNH TOÁN DÙNG CHUNG (Giữ nguyên 100% DashboardMetrics.From)
    // =========================================================================

    internal static SummarySnapshot BuildSnapshot(IReadOnlyList<ContentBoardCard> cards, DateTime today)
    {
        DashboardCounts counts = DashboardMetrics.From(cards, today);
        int completionPct = counts.Total > 0 ? (int)Math.Round(counts.Published * 100.0 / counts.Total) : 0;

        // Đếm 7 giai đoạn (mọi card đều được map vào 1 trong 7 giai đoạn để tổng = Total)
        int[] rawCounts = new int[StageDefs.Length];
        var overdueList = new List<(ContentBoardCard Card, int DaysOverdue)>();
        var upcomingList = new List<(ContentBoardCard Card, int DaysLeft)>();

        DateTime todayDate = today.Date;
        foreach (ContentBoardCard card in cards)
        {
            int stageIdx = MapStageIndex(card.Status);
            rawCounts[stageIdx]++;

            // Dùng ĐÚNG điều kiện Overdue của DashboardMetrics
            if (TaskRules.IsOverdue(card.Deadline, card.Status == ContentStatus.Published, today))
            {
                int daysOver = card.Deadline.HasValue ? Math.Max(1, (todayDate - card.Deadline.Value.Date).Days) : 1;
                overdueList.Add((card, daysOver));
            }
            else if (card.Status != ContentStatus.Published && card.Deadline.HasValue)
            {
                int daysLeft = (card.Deadline.Value.Date - todayDate).Days;
                if (daysLeft >= 0 && daysLeft <= 7)
                {
                    upcomingList.Add((card, daysLeft));
                }
            }
        }

        // Làm tròn % theo phương pháp phần dư lớn nhất (largest remainder) để tổng luôn = 100% khi Total > 0
        int[] percents = ComputeLargestRemainderPercents(rawCounts, counts.Total);
        var stages = new StageSlice[StageDefs.Length];
        for (int i = 0; i < StageDefs.Length; i++)
        {
            stages[i] = new StageSlice(StageDefs[i].Status, StageDefs[i].Label, StageDefs[i].Shade, rawCounts[i], percents[i]);
        }

        // Sắp xếp Cần chú ý: Quá hạn lâu nhất -> Sắp đến hạn gần nhất -> Tên A→Z
        var combined = new List<AttentionRow>(overdueList.Count + upcomingList.Count);
        foreach (var item in overdueList
            .OrderByDescending(x => x.DaysOverdue)
            .ThenBy(x => x.Card.Title, StringComparer.CurrentCultureIgnoreCase))
        {
            string title = string.IsNullOrWhiteSpace(item.Card.Title) ? Ui.T("Untitled") : item.Card.Title;
            combined.Add(new AttentionRow(
                item.Card,
                title,
                StageDefs[MapStageIndex(item.Card.Status)].Label,
                string.Format(Ui.T("DashboardControl_DaysOverdue"), item.DaysOverdue),
                IsOverdue: true,
                SortOrder: -item.DaysOverdue));
        }

        foreach (var item in upcomingList
            .OrderBy(x => x.DaysLeft)
            .ThenBy(x => x.Card.Title, StringComparer.CurrentCultureIgnoreCase))
        {
            string title = string.IsNullOrWhiteSpace(item.Card.Title) ? Ui.T("Untitled") : item.Card.Title;
            string dueText = item.DaysLeft == 0 ? Ui.T("Today2") : string.Format(Ui.T("DashboardControl_DaysLeft"), item.DaysLeft);
            combined.Add(new AttentionRow(
                item.Card,
                title,
                StageDefs[MapStageIndex(item.Card.Status)].Label,
                dueText,
                IsOverdue: false,
                SortOrder: item.DaysLeft));
        }

        AttentionRow[] allAttention = combined.ToArray();

        return new SummarySnapshot(
            counts,
            completionPct,
            stages,
            overdueList.Count,
            upcomingList.Count,
            allAttention,
            0);
    }

    private static int MapStageIndex(ContentStatus status) => status switch
    {
        ContentStatus.Idea => 0,
        ContentStatus.Script => 1,
        ContentStatus.Production => 2,
        ContentStatus.Editing => 3,
        ContentStatus.Review => 4,
        ContentStatus.Ready => 5,
        ContentStatus.Published => 6,
        _ => 0
    };

    private static int[] ComputeLargestRemainderPercents(int[] counts, int total)
    {
        int[] result = new int[counts.Length];
        if (total <= 0) return result;

        double[] remainders = new double[counts.Length];
        int sum = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            double exact = counts[i] * 100.0 / total;
            int floor = (int)Math.Floor(exact);
            result[i] = floor;
            remainders[i] = exact - floor;
            sum += floor;
        }

        int missing = 100 - sum;
        int[] order = Enumerable.Range(0, counts.Length)
            .OrderByDescending(i => remainders[i])
            .ThenByDescending(i => counts[i])
            .ToArray();

        for (int i = 0; i < missing && i < order.Length; i++)
        {
            result[order[i]]++;
        }

        return result;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _toolTip.Dispose();
        base.Dispose(disposing);
    }

    // =========================================================================
    // SUB-CONTROLS (Đơn sắc tuyệt đối, GDI+ AntiAlias, không cắt Region)
    // =========================================================================

    private sealed class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }
    }

    private static void DrawFlatCard(Graphics g, Rectangle bounds, int radius, Color fill, Color border, float scale)
    {
        if (bounds.Width <= 2 || bounds.Height <= 2) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float inset = 0.5f;
        var rect = new RectangleF(bounds.X + inset, bounds.Y + inset, bounds.Width - 1.5f, bounds.Height - 1.5f);
        using GraphicsPath path = CreateRoundedRectF(rect, radius * scale);
        using (var bg = new SolidBrush(fill)) g.FillPath(bg, path);
        using (var pen = new Pen(border, 1f)) g.DrawPath(pen, path);
    }

    private static GraphicsPath CreateRoundedRectF(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        if (bounds.Width <= 0.5f || bounds.Height <= 0.5f) return path;
        float d = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
        if (d <= 0.5f) { path.AddRectangle(bounds); return path; }
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private sealed class CompletionPill : Control
    {
        private string _text = string.Empty;

        public CompletionPill()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UITheme.Neutral50;
            TabStop = false;
        }

        public void SetData(int published, int total, int percent)
        {
            Visible = total > 0;
            _text = string.Format(Ui.T("DashboardControl_Completed"), published.ToString("N0", CultureInfo.CurrentCulture), total.ToString("N0", CultureInfo.CurrentCulture), percent);
            AccessibleName = _text;
            Invalidate();
        }

        public int PreferredWidth(float scale)
        {
            Size sz = TextRenderer.MeasureText(_text, UITheme.FontAuthLabel, Size.Empty, TextFormatFlags.NoPadding);
            return sz.Width + (int)Math.Round(28 * scale);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UITheme.Neutral50);
            float scale = DeviceDpi / 96f;
            DrawFlatCard(g, new Rectangle(0, 0, Width, Height), 8, UITheme.White, UITheme.Neutral200, scale);
            TextRenderer.DrawText(g, _text, UITheme.FontAuthLabel, new Rectangle(0, 0, Width, Height),
                UITheme.AuthTextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    private sealed class StatCard : Control
    {
        private readonly string _label;
        private readonly string _caption;
        private readonly bool _isOverdueCard;
        private readonly Action<Graphics, Rectangle, Color> _icon;
        private readonly ToolTip _toolTip;
        private int _rawValue;
        private string _formattedValue = "0";

        public StatCard(string label, string caption, bool isOverdueCard, Action<Graphics, Rectangle, Color> icon, ToolTip toolTip)
        {
            _label = label;
            _caption = caption;
            _isOverdueCard = isOverdueCard;
            _icon = icon;
            _toolTip = toolTip;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UITheme.Neutral50;
            Cursor = Cursors.Default;
            TabStop = false;
            UpdateAccessibility();
        }

        public void SetValue(int value)
        {
            _rawValue = value;
            _formattedValue = value >= 1000 ? value.ToString("N0", CultureInfo.CurrentCulture) : value.ToString(CultureInfo.CurrentCulture);
            UpdateAccessibility();
            Invalidate();
        }

        private void UpdateAccessibility()
        {
            AccessibleName = $"{_label}: {_formattedValue}";
            AccessibleDescription = _caption;
            _toolTip.SetToolTip(this, $"{_label}: {_formattedValue} — {_caption}");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UITheme.Neutral50);

            float scale = DeviceDpi / 96f;
            int S(int px) => (int)Math.Round(px * scale);

            DrawFlatCard(g, new Rectangle(0, 0, Width, Height), 12, UITheme.White, UITheme.Neutral200, scale);

            int pad = S(24);
            int padV = S(16);
            int chipSize = S(36);
            var chipRect = new Rectangle(Width - pad - chipSize, padV, chipSize, chipSize);
            DrawFlatCard(g, chipRect, 8, UITheme.Neutral100, UITheme.Neutral100, scale);
            int iconSize = S(18);
            _icon(g, new Rectangle(chipRect.X + (chipSize - iconSize) / 2, chipRect.Y + (chipSize - iconSize) / 2, iconSize, iconSize), UITheme.Neutral900);

            int leftTextW = Math.Max(S(40), chipRect.Left - pad - S(12));
            int fullTextW = Math.Max(S(40), Width - pad * 2);

            int labelH = TextRenderer.MeasureText(g, _label, UITheme.FontAuthLabel, new Size(leftTextW, 0), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
            TextRenderer.DrawText(
                g, _label, UITheme.FontAuthLabel,
                new Rectangle(pad, padV, leftTextW, labelH),
                UITheme.Neutral600,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            // Số KPI 24pt Semibold (tự thu xuống 10pt Semibold nếu quá rộng)
            Font valueFont = UITheme.FontAuthTitle;
            Size valSize = TextRenderer.MeasureText(g, _formattedValue, valueFont, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            if (valSize.Width > leftTextW)
            {
                valueFont = UITheme.FontAuthBodySemibold;
                valSize = TextRenderer.MeasureText(g, _formattedValue, valueFont, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }

            Color valueColor = (_isOverdueCard && _rawValue > 0) ? UITheme.Danger : UITheme.AuthTextPrimary;
            int valueTop = padV + labelH + S(4);
            TextRenderer.DrawText(
                g, _formattedValue, valueFont,
                new Rectangle(pad - S(2), valueTop, fullTextW, valSize.Height),
                valueColor,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            int capH = TextRenderer.MeasureText(g, _caption, UITheme.FontAuthError, new Size(fullTextW, 0), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
            int capTop = valueTop + valSize.Height + S(4);
            TextRenderer.DrawText(
                g, _caption, UITheme.FontAuthError,
                new Rectangle(pad, capTop, fullTextW, capH),
                UITheme.AuthTextSecondary,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    private sealed class PipelineBreakdownCard : Control
    {
        private int _total;
        private StageSlice[] _stages = Array.Empty<StageSlice>();

        public PipelineBreakdownCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UITheme.Neutral50;
            Cursor = Cursors.Default;
            TabStop = false;
            AccessibleName = Ui.T("BreakdownByStage");
        }

        public void SetData(int total, StageSlice[] stages)
        {
            _total = total;
            _stages = stages;
            AccessibleDescription = string.Join("; ", stages.Select(s => $"{s.Label}: {s.Count} ({s.Percent}%)"));
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UITheme.Neutral50);

            float scale = DeviceDpi / 96f;
            int S(int px) => (int)Math.Round(px * scale);

            DrawFlatCard(g, new Rectangle(0, 0, Width, Height), 12, UITheme.White, UITheme.Neutral200, scale);

            int pad = S(24);
            int innerW = Math.Max(S(100), Width - pad * 2);
            int y = pad;

            // Header khối
            int titleH = TextRenderer.MeasureText(g, Ui.T("BreakdownByStage"), UITheme.FontAuthBodySemibold, new Size(innerW, 0), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            TextRenderer.DrawText(g, Ui.T("BreakdownByStage"), UITheme.FontAuthBodySemibold,
                new Rectangle(pad, y, innerW, titleH), UITheme.AuthTextPrimary,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            y += titleH + S(4);

            int subH = TextRenderer.MeasureText(g, Ui.T("ContentAcrossTheSevenStages"), UITheme.FontAuthError, new Size(innerW, 0), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            TextRenderer.DrawText(g, Ui.T("ContentAcrossTheSevenStages"), UITheme.FontAuthError,
                new Rectangle(pad, y, innerW, subH), UITheme.AuthTextSecondary,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            y += subH + S(16);

            // Thanh tổng hợp ngang (cao 8px, khe 2px #FFFFFF, đoạn > 0 tối thiểu 4px)
            int barH = S(8);
            var barRect = new Rectangle(pad, y, innerW, barH);
            DrawStackedBar(g, barRect, scale);
            y += barH + S(20);

            // 7 hàng giai đoạn (tự co nhẹ nếu khung nhỏ để luôn hiện đủ 7 hàng không bị cắt)
            int availRowsH = Math.Max(S(140), Height - pad - y);
            int rowGap = S(4);
            int rowH = Math.Min(S(28), Math.Max(S(20), (availRowsH - rowGap * 6) / 7));
            int dotSize = S(8);
            int labelColW = S(92);
            int statColW = S(76);
            int progressW = Math.Max(S(40), innerW - dotSize - S(10) - labelColW - S(12) - statColW - S(12));

            foreach (StageSlice stage in _stages)
            {
                int cy = y + rowH / 2;
                using (var dotBrush = new SolidBrush(stage.Shade))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillEllipse(dotBrush, pad, cy - dotSize / 2, dotSize, dotSize);
                }

                int labelX = pad + dotSize + S(10);
                TextRenderer.DrawText(g, stage.Label, UITheme.FontAuthLabel,
                    new Rectangle(labelX, y, labelColW, rowH), UITheme.AuthTextPrimary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

                int progX = labelX + labelColW + S(12);
                int progH = S(6);
                var trackRect = new RectangleF(progX, cy - progH / 2f, progressW, progH);
                using (GraphicsPath trackPath = CreateRoundedRectF(trackRect, progH / 2f))
                using (var trackBrush = new SolidBrush(UITheme.Neutral100))
                {
                    g.FillPath(trackBrush, trackPath);
                }

                if (_total > 0 && stage.Count > 0)
                {
                    float fillW = Math.Max(S(4), progressW * (stage.Count / (float)_total));
                    var fillRect = new RectangleF(progX, cy - progH / 2f, Math.Min(progressW, fillW), progH);
                    using GraphicsPath fillPath = CreateRoundedRectF(fillRect, progH / 2f);
                    using var fillBrush = new SolidBrush(stage.Shade);
                    g.FillPath(fillBrush, fillPath);
                }

                string statText = $"{stage.Count} · {stage.Percent}%";
                TextRenderer.DrawText(g, statText, UITheme.FontAuthError,
                    new Rectangle(pad + innerW - statColW, y, statColW, rowH), UITheme.AuthTextSecondary,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

                y += rowH + rowGap;
            }
        }

        private void DrawStackedBar(Graphics g, Rectangle barRect, float scale)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath clipPath = CreateRoundedRectF(barRect, barRect.Height / 2f);

            if (_total <= 0)
            {
                using var emptyBrush = new SolidBrush(UITheme.Neutral100);
                g.FillPath(emptyBrush, clipPath);
                return;
            }

            List<StageSlice> nonZero = _stages.Where(s => s.Count > 0).ToList();
            if (nonZero.Count == 0)
            {
                using var emptyBrush = new SolidBrush(UITheme.Neutral100);
                g.FillPath(emptyBrush, clipPath);
                return;
            }

            int gap = Math.Max(1, (int)Math.Round(2 * scale));
            int minSeg = Math.Max(4, (int)Math.Round(4 * scale));
            int usableW = Math.Max(nonZero.Count * minSeg, barRect.Width - gap * (nonZero.Count - 1));

            int[] widths = new int[nonZero.Count];
            int sumW = 0;
            int largestIdx = 0;
            for (int i = 0; i < nonZero.Count; i++)
            {
                widths[i] = Math.Max(minSeg, (int)Math.Round(usableW * (nonZero[i].Count / (double)_total)));
                sumW += widths[i];
                if (nonZero[i].Count > nonZero[largestIdx].Count) largestIdx = i;
            }

            // Điều chỉnh phần dư vào đoạn lớn nhất để tổng khít 100%
            widths[largestIdx] = Math.Max(minSeg, widths[largestIdx] + (usableW - sumW));

            GraphicsState saved = g.Save();
            g.SetClip(clipPath);
            using (var bg = new SolidBrush(UITheme.White)) g.FillRectangle(bg, barRect);

            int x = barRect.Left;
            for (int i = 0; i < nonZero.Count; i++)
            {
                using var brush = new SolidBrush(nonZero[i].Shade);
                g.FillRectangle(brush, x, barRect.Top, widths[i], barRect.Height);
                x += widths[i] + gap;
            }
            g.Restore(saved);
        }
    }

    private sealed class AttentionCard : Control
    {
        public event EventHandler<ContentBoardCard>? RowClicked;

        private int _totalCount;
        private AttentionRow[] _rows = Array.Empty<AttentionRow>();

        private int _scrollOffset;
        private bool _isHovered;
        private bool _isDraggingThumb;
        private int _dragStartY;
        private int _dragStartOffset;
        private Rectangle _thumbRect;
        private Rectangle _viewportRect;
        private int _maxScroll;
        private int _hoveredRowIndex = -1;
        private float[] _rowHoverProgress = Array.Empty<float>();
        private float[] _rowHoverStart = Array.Empty<float>();
        private long _rowAnimStartMs;
        private System.Windows.Forms.Timer? _rowHoverTimer;
        private int _rowH;
        private int _rowGap;
        private int _rowW;

        public AttentionCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UITheme.Neutral50;
            Cursor = Cursors.Default;
            TabStop = false;
            AccessibleName = Ui.T("NeedsAttention");
        }

        public void SetData(int totalCount, AttentionRow[] rows, int hiddenCount)
        {
            _totalCount = totalCount;
            _rows = rows;
            _rowHoverProgress = new float[rows.Length];
            _rowHoverStart = new float[rows.Length];
            _hoveredRowIndex = -1;
            _ = hiddenCount;
            _scrollOffset = Math.Clamp(_scrollOffset, 0, Math.Max(0, _maxScroll));
            AccessibleDescription = totalCount == 0
                ? Ui.T("AllContentIsOnSchedule")
                : string.Format(Ui.T("DashboardControl_NeedsAttention"), totalCount) + string.Join("; ", rows.Take(5).Select(r => $"{r.Title} ({r.StageLabel}, {r.DueBadge})"));
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _isHovered = true;
            if (_maxScroll > 0) Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _isHovered = false;
            if (_hoveredRowIndex != -1)
            {
                _hoveredRowIndex = -1;
                Cursor = Cursors.Default;
                StartRowHoverAnimation();
            }
            else if (!_isDraggingThumb && _maxScroll > 0)
            {
                Invalidate();
            }
        }

        private int HitTestRow(Point pt)
        {
            if (_rows.Length == 0 || !_viewportRect.Contains(pt)) return -1;
            if (pt.X > _viewportRect.Left + _rowW) return -1;
            int step = _rowH + _rowGap;
            if (step <= 0) return -1;
            int relY = pt.Y - _viewportRect.Top + _scrollOffset;
            if (relY < 0) return -1;
            int idx = relY / step;
            int within = relY % step;
            if (idx >= 0 && idx < _rows.Length && within < _rowH)
                return idx;
            return -1;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_maxScroll <= 0) return;
            if (e is HandledMouseEventArgs handled)
            {
                handled.Handled = true;
            }
            float scale = DeviceDpi / 96f;
            int step = (int)Math.Round(54 * scale);
            int next = Math.Clamp(_scrollOffset - Math.Sign(e.Delta) * step, 0, _maxScroll);
            if (next != _scrollOffset)
            {
                _scrollOffset = next;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (_maxScroll > 0 && _thumbRect.Contains(e.Location))
            {
                _isDraggingThumb = true;
                _dragStartY = e.Y;
                _dragStartOffset = _scrollOffset;
                Capture = true;
                Invalidate();
                return;
            }

            int idx = HitTestRow(e.Location);
            if (idx >= 0 && idx < _rows.Length)
            {
                RowClicked?.Invoke(this, _rows[idx].Card);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isDraggingThumb && _maxScroll > 0)
            {
                int trackRange = Math.Max(1, _viewportRect.Height - _thumbRect.Height);
                int deltaY = e.Y - _dragStartY;
                int next = Math.Clamp(_dragStartOffset + (int)Math.Round(deltaY * (_maxScroll / (double)trackRange)), 0, _maxScroll);
                if (next != _scrollOffset)
                {
                    _scrollOffset = next;
                    Invalidate();
                }
                return;
            }

            int hit = HitTestRow(e.Location);
            if (hit != _hoveredRowIndex)
            {
                _hoveredRowIndex = hit;
                Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
                StartRowHoverAnimation();
            }
        }

        private void StartRowHoverAnimation()
        {
            if (_rowHoverProgress.Length != _rows.Length)
            {
                _rowHoverProgress = new float[_rows.Length];
                _rowHoverStart = new float[_rows.Length];
            }

            if (!SystemInformation.UIEffectsEnabled)
            {
                _rowHoverTimer?.Stop();
                for (int i = 0; i < _rowHoverProgress.Length; i++)
                    _rowHoverProgress[i] = i == _hoveredRowIndex ? 1f : 0f;
                Invalidate();
                return;
            }

            Array.Copy(_rowHoverProgress, _rowHoverStart, _rowHoverProgress.Length);
            _rowAnimStartMs = Environment.TickCount64;
            if (_rowHoverTimer is null)
            {
                _rowHoverTimer = new System.Windows.Forms.Timer { Interval = 15 };
                _rowHoverTimer.Tick += (_, _) =>
                {
                    double t = Math.Clamp((Environment.TickCount64 - _rowAnimStartMs) / 120.0, 0.0, 1.0);
                    float ease = (float)(1.0 - Math.Pow(1.0 - t, 3.0));
                    for (int i = 0; i < _rowHoverProgress.Length; i++)
                    {
                        float target = i == _hoveredRowIndex ? 1f : 0f;
                        _rowHoverProgress[i] = _rowHoverStart[i] + (target - _rowHoverStart[i]) * ease;
                    }
                    Invalidate();
                    if (t >= 1.0) _rowHoverTimer.Stop();
                };
            }
            _rowHoverTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _rowHoverTimer?.Stop();
                _rowHoverTimer?.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_isDraggingThumb)
            {
                _isDraggingThumb = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UITheme.Neutral50);

            float scale = DeviceDpi / 96f;
            int S(int px) => (int)Math.Round(px * scale);

            DrawFlatCard(g, new Rectangle(0, 0, Width, Height), 12, UITheme.White, UITheme.Neutral200, scale);

            int pad = S(24);
            int innerW = Math.Max(S(100), Width - pad * 2);

            Size titleSize = TextRenderer.MeasureText(g, Ui.T("NeedsAttention"), UITheme.FontAuthBodySemibold, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            int titleH = titleSize.Height;
            int subTop = pad + titleH + S(4);
            int subH = TextRenderer.MeasureText(g, Ui.T("ItemsOverdueOrDueInTheNext"), UITheme.FontAuthError, new Size(innerW, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            int listTop = subTop + subH + S(16);

            _viewportRect = new Rectangle(pad, listTop, innerW, Math.Max(S(40), Height - pad - listTop));

            if (_rows.Length == 0)
            {
                _maxScroll = 0;
                _scrollOffset = 0;
                _thumbRect = Rectangle.Empty;
                TextRenderer.DrawText(g, Ui.T("AllContentIsOnSchedule"), UITheme.FontAuthBody,
                    _viewportRect, UITheme.AuthTextSecondary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            }
            else
            {
                // Danh sách toàn bộ bài cần chú ý, cuộn mượt bằng con lăn chuột hoặc thanh cuộn mảnh 4px
                int rowH = S(46);
                int rowGap = S(8);
                int totalListH = _rows.Length * rowH + Math.Max(0, _rows.Length - 1) * rowGap;
                _maxScroll = Math.Max(0, totalListH - _viewportRect.Height);
                _scrollOffset = Math.Clamp(_scrollOffset, 0, _maxScroll);

                int scrollReserve = _maxScroll > 0 ? S(10) : 0;
                int rowW = Math.Max(S(100), innerW - scrollReserve);
                _rowH = rowH;
                _rowGap = rowGap;
                _rowW = rowW;

                GraphicsState savedState = g.Save();
                g.SetClip(_viewportRect);

                int rowY = _viewportRect.Top - _scrollOffset;
                for (int i = 0; i < _rows.Length; i++)
                {
                    AttentionRow row = _rows[i];
                    if (rowY + rowH >= _viewportRect.Top && rowY <= _viewportRect.Bottom)
                    {
                        var rowRect = new Rectangle(pad, rowY, rowW, rowH);
                        float hp = i < _rowHoverProgress.Length ? Math.Clamp(_rowHoverProgress[i], 0f, 1f) : (i == _hoveredRowIndex ? 1f : 0f);
                        Color rowBorder = Color.FromArgb(
                            (int)Math.Round(UITheme.Neutral200.R + (UITheme.Neutral900.R - UITheme.Neutral200.R) * hp),
                            (int)Math.Round(UITheme.Neutral200.G + (UITheme.Neutral900.G - UITheme.Neutral200.G) * hp),
                            (int)Math.Round(UITheme.Neutral200.B + (UITheme.Neutral900.B - UITheme.Neutral200.B) * hp));
                        DrawFlatCard(g, rowRect, 8, UITheme.White, rowBorder, scale);

                        int rxPad = S(12);
                        const TextFormatFlags clippedBadgeFlags =
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                            TextFormatFlags.PreserveGraphicsClipping;

                        // 1. Nhãn hạn chót: giữ nguyên chiều rộng theo nội dung, sát mép phải hàng
                        Size dueSz = TextRenderer.MeasureText(g, row.DueBadge, UITheme.FontAuthLabel, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                        int dueW = dueSz.Width + S(14);
                        int dueH = S(22);
                        var dueRect = new Rectangle(rowRect.Right - rxPad - dueW, rowRect.Top + (rowH - dueH) / 2, dueW, dueH);
                        Color dueBg = row.IsOverdue ? UITheme.AuthBannerErrorBg : UITheme.Neutral100;
                        Color dueFg = row.IsOverdue ? UITheme.Danger : UITheme.Neutral600;
                        DrawFlatCard(g, dueRect, 6, dueBg, dueBg, scale);
                        TextRenderer.DrawText(g, row.DueBadge, UITheme.FontAuthLabel, dueRect, dueFg, clippedBadgeFlags);

                        // 2. Badge giai đoạn: đặt ngay bên trái nhãn hạn chót, không bị đẩy ra ngoài
                        Size stageSz = TextRenderer.MeasureText(g, row.StageLabel, UITheme.FontAuthError, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                        int stageW = stageSz.Width + S(12);
                        int stageH = S(22);
                        var stageRect = new Rectangle(dueRect.Left - S(8) - stageW, rowRect.Top + (rowH - stageH) / 2, stageW, stageH);
                        DrawFlatCard(g, stageRect, 4, UITheme.Neutral100, UITheme.Neutral100, scale);
                        TextRenderer.DrawText(g, row.StageLabel, UITheme.FontAuthError, stageRect, UITheme.Neutral600, clippedBadgeFlags);

                        // 3. Tên content: tự co và cắt "…" trong phần còn lại
                        int titleMaxW = Math.Max(S(40), stageRect.Left - (rowRect.Left + rxPad) - S(10));
                        TextRenderer.DrawText(g, row.Title, UITheme.FontAuthBodySemibold,
                            new Rectangle(rowRect.Left + rxPad, rowRect.Top, titleMaxW, rowH),
                            UITheme.AuthTextPrimary,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                            TextFormatFlags.PreserveGraphicsClipping);
                    }

                    rowY += rowH + rowGap;
                }

                g.Restore(savedState);

                // Che sạch dải header phía trên và dải đệm dưới của card để tuyệt đối không còn vệt chữ GDI lọt ra ngoài
                using (var maskBrush = new SolidBrush(UITheme.White))
                {
                    if (_viewportRect.Top > 2)
                        g.FillRectangle(maskBrush, new Rectangle(pad, 2, innerW, _viewportRect.Top - 2));
                    int bottomMaskH = (Height - 2) - _viewportRect.Bottom;
                    if (bottomMaskH > 0)
                        g.FillRectangle(maskBrush, new Rectangle(pad, _viewportRect.Bottom, innerW, bottomMaskH));
                }

                // Thanh cuộn mảnh 4px bo tròn bên phải vùng danh sách
                if (_maxScroll > 0)
                {
                    int trackW = S(4);
                    int trackX = _viewportRect.Right - trackW;
                    int thumbH = Math.Max(S(28), (int)Math.Round(_viewportRect.Height * (_viewportRect.Height / (double)totalListH)));
                    int trackRange = Math.Max(1, _viewportRect.Height - thumbH);
                    int thumbY = _viewportRect.Top + (int)Math.Round((_scrollOffset / (double)_maxScroll) * trackRange);
                    _thumbRect = new Rectangle(trackX - S(4), thumbY, trackW + S(8), thumbH);

                    Color thumbColor = _isDraggingThumb
                        ? UITheme.Neutral600
                        : (_isHovered ? UITheme.Neutral400 : UITheme.Neutral300);

                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using GraphicsPath thumbPath = CreateRoundedRectF(new RectangleF(trackX, thumbY, trackW, thumbH), trackW / 2f);
                    using var thumbBrush = new SolidBrush(thumbColor);
                    g.FillPath(thumbBrush, thumbPath);
                }
                else
                {
                    _thumbRect = Rectangle.Empty;
                }
            }

            // Vẽ Header + badge đếm tổng số bài cần chú ý SAU cùng để luôn sắc nét và đứng yên trên lớp danh sách cuộn
            TextRenderer.DrawText(g, Ui.T("NeedsAttention"), UITheme.FontAuthBodySemibold,
                new Rectangle(pad, pad, titleSize.Width + S(4), titleH), UITheme.AuthTextPrimary,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            string badgeText = _totalCount.ToString(CultureInfo.CurrentCulture);
            Size badgeSz = TextRenderer.MeasureText(g, badgeText, UITheme.FontAuthLabel, Size.Empty, TextFormatFlags.NoPadding);
            int badgeW = Math.Max(S(22), badgeSz.Width + S(12));
            int badgeH = S(20);
            var badgeRect = new Rectangle(pad + titleSize.Width + S(8), pad + (titleH - badgeH) / 2, badgeW, badgeH);
            Color badgeBg = _totalCount > 0 ? UITheme.AuthBannerErrorBg : UITheme.Neutral100;
            Color badgeFg = _totalCount > 0 ? UITheme.Danger : UITheme.Neutral600;
            DrawFlatCard(g, badgeRect, 10, badgeBg, badgeBg, scale);
            TextRenderer.DrawText(g, badgeText, UITheme.FontAuthLabel, badgeRect, badgeFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            TextRenderer.DrawText(g, Ui.T("ItemsOverdueOrDueInTheNext"), UITheme.FontAuthError,
                new Rectangle(pad, subTop, innerW, subH), UITheme.AuthTextSecondary,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    private sealed class MessageCard : Panel
    {
        public MessageCard()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            BackColor = UITheme.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            DrawFlatCard(e.Graphics, new Rectangle(0, 0, Width, Height), 12, UITheme.White, UITheme.Neutral200, DeviceDpi / 96f);
        }
    }

    private sealed class SkeletonCard : Control
    {
        public SkeletonCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UITheme.Neutral50;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            e.Graphics.Clear(UITheme.Neutral50);
            DrawFlatCard(e.Graphics, new Rectangle(0, 0, Width, Height), 12, UITheme.SkeletonFill, UITheme.SkeletonFill, DeviceDpi / 96f);
        }
    }
}
