using CreatorFlow.Models.Enums;
using CreatorFlow.Contracts.Search;
using CreatorFlow.AI;
using CreatorFlow.Controls;
using CreatorFlow.Controls.AiAssistant;
using CreatorFlow.Controls.IdeaBank;
using CreatorFlow.Controls.MyTasks;
using CreatorFlow.Controls.ReviewQueue;
using CreatorFlow.Forms.Invitations;
using CreatorFlow.Forms.ProjectSettings;
using CreatorFlow.Models;
using CreatorFlow.Repositories.Interfaces;
using CreatorFlow.Services;
using CreatorFlow.Services.AI;
using CreatorFlow.Services.Backends;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Board;

/// <summary>
/// Màn hình Production Board. Layout tĩnh nằm trong BoardForm.Designer.cs,
/// file này chỉ chứa dữ liệu, sự kiện và logic.
/// </summary>
public partial class BoardForm : Form, IMessageFilter
{
    private static readonly ContentStatus[] PipelineStages =
    {
        ContentStatus.Idea, ContentStatus.Script, ContentStatus.Production,
        ContentStatus.Editing, ContentStatus.Review, ContentStatus.Ready, ContentStatus.Published,
    };

    private const int WM_MOUSEWHEEL = 0x020A;
    private const int MK_SHIFT = 0x0004;

    private readonly WorkflowService _workflowService;
    private readonly IBoardRepository _boardRepository;
    private readonly IReviewQueueRepository _reviewQueueRepository;
    private readonly IActivityRepository _activityRepository;
    private readonly IProjectMemberRepository _memberRepository;
    private readonly ContentService _contentService;
    private readonly MyTaskService _myTaskService;
    private readonly IdeaService _ideaService;
    private readonly IIdeaBackend? _ideaBackend;
    private readonly IBoardBackend? _boardBackend;
    private readonly IContentDetailBackend? _detailBackend;
    private readonly IAssignmentBackend? _assignmentBackend;
    private readonly IReviewQueueBackend? _reviewQueueBackend;
    private readonly INotificationBackend? _notificationBackend;
    private readonly IMetricBackend? _metricBackend;
    private readonly IStatisticsBackend? _statisticsBackend;
    private readonly IAIService? _aiService;
    private readonly IRepurposeAiService? _repurposeAi;
    private readonly IPerformanceAiService? _performanceAi;
    private NotificationPanelControl? _notificationPanel;
    private long? _reopenContentId; // chế độ API: mở lại drawer của thẻ này sau khi Board tải lại (sau khi lưu/đổi trạng thái/giao việc)
    private readonly IMyTaskBackend? _taskBackend;
    private readonly AuthApiFacade? _auth;
    private readonly ProjectInvitationService? _invitationService;
    private readonly InvitationInboxService? _invitationInboxService;
    private ProfileControl? _profile;
    private AdminUserManagementControl? _admin;
    private AdminReportsControl? _reports;
    private AdminPlansControl? _adminPlans;
    private AdminStatisticsControl? _adminStatistics;
    private CalendarControl? _calendar;
    private DashboardControl? _dashboard;
    private readonly CancellationTokenSource _authLifetime = new();
    private int _avatarGeneration;
    private int _globalSearchGeneration;
    private CancellationTokenSource? _globalSearchRequest;

    private readonly Dictionary<ContentStatus, KanbanColumnControl> _columns = new();
    private List<ContentBoardCard> _allCards = new();
    private KanbanCardControl? _selectedCardControl;
    private long? _selectedContentId;

    /// <summary>
    /// Constructor không tham số CHỈ để Visual Studio Designer mở được form. Không dùng khi chạy thật.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public BoardForm()
    {
        InitializeComponent();
        _workflowService = null!;
        _boardRepository = null!;
        _reviewQueueRepository = null!;
        _activityRepository = null!;
        _memberRepository = null!;
        _contentService = null!;
        _myTaskService = null!;
        _ideaService = null!;
    }

    /// <summary>Composition root của ứng dụng: các nguồn dữ liệu đều là API backend.</summary>
    public BoardForm(AuthApiFacade auth, ProjectApiFacade projects, ScriptService script,
        IMyTaskBackend tasks, IIdeaBackend ideas, IBoardBackend board, IContentDetailBackend detail,
        IAssignmentBackend assignments, IReviewQueueBackend reviews, INotificationBackend notifications,
        IMetricBackend metrics, ProjectInvitationService invitations, InvitationInboxService inbox,
        IStatisticsBackend? statisticsBackend = null,
        IAIService? aiService = null, IRepurposeAiService? repurposeAi = null,
        IPerformanceAiService? performanceAi = null)
        : this(null!, null!, null!, null!, null!, null!, null!, script, null!, auth, metrics,
            invitations, inbox, projects, tasks, ideas, board, detail, assignments, reviews, notifications,
            statisticsBackend, aiService, repurposeAi, performanceAi)
    {
        ArgumentNullException.ThrowIfNull(auth);
        ArgumentNullException.ThrowIfNull(projects);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(detail);
        ArgumentNullException.ThrowIfNull(assignments);
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(ideas);
        ArgumentNullException.ThrowIfNull(reviews);
        ArgumentNullException.ThrowIfNull(notifications);
    }

    public BoardForm(
        WorkflowService workflowService,
        IBoardRepository boardRepository,
        IReviewQueueRepository reviewQueueRepository,
        IActivityRepository activityRepository,
        IProjectMemberRepository memberRepository,
        ContentService contentService,
        MyTaskService myTaskService,
        ScriptService scriptService,
        IdeaService ideaService,
        AuthApiFacade? auth = null,
        IMetricBackend? metrics = null,
        ProjectInvitationService? invitationService = null,
        InvitationInboxService? invitationInboxService = null,
        ProjectApiFacade? projects = null,
        IMyTaskBackend? taskBackend = null,
        IIdeaBackend? ideaBackend = null,
        IBoardBackend? boardBackend = null,
        IContentDetailBackend? detailBackend = null,
        IAssignmentBackend? assignmentBackend = null,
        IReviewQueueBackend? reviewQueueBackend = null,
        INotificationBackend? notificationBackend = null,
        IStatisticsBackend? statisticsBackend = null,
        IAIService? aiService = null,
        IRepurposeAiService? repurposeAi = null,
        IPerformanceAiService? performanceAi = null)
    {
        InitializeComponent();
        _workflowService = workflowService;
        _boardRepository = boardRepository;
        _contentService = contentService;
        _myTaskService = myTaskService;
        _ideaService = ideaService;
        _reviewQueueRepository = reviewQueueRepository;
        _activityRepository = activityRepository;
        _memberRepository = memberRepository;
        _auth = auth;
        _invitationService = invitationService;
        _invitationInboxService = invitationInboxService;
        _taskBackend = taskBackend;
        _ideaBackend = ideaBackend;
        _boardBackend = boardBackend;
        _detailBackend = detailBackend;
        _assignmentBackend = assignmentBackend;
        _reviewQueueBackend = reviewQueueBackend;
        _notificationBackend = notificationBackend;
        _metricBackend = metrics;
        _statisticsBackend = statisticsBackend;
        _aiService = aiService;
        _repurposeAi = repurposeAi;
        _performanceAi = performanceAi;
        _topHeaderControl.BellClicked += async (_, _) => await OnBellClickedAsync();
        _topHeaderControl.SetNotificationsEnabled(_notificationBackend is not null);
        InitializeProjects(projects);
        if (auth is null && HasProjectContext)
            _topHeaderControl.SetAuthenticatedAccount(CurrentSession.CurrentUserName, null);
        if (auth is not null)
        {
            _topHeaderControl.SetAuthenticatedAccount(auth.Session.CurrentUser?.DisplayName ?? string.Empty, null);
            _sidebarControl.SetSystemAdmin(auth.Session.CurrentUser?.IsSystemAdmin == true);
            Shown += async (_, _) => await RefreshAuthenticatedAvatarAsync();
            _topHeaderControl.ProfileRequested += async (_, _) => await OpenProfileAsync();
            _sidebarControl.AdminWorkspaceRequested += async (_, _) => await OpenAdminAsync();
            _sidebarControl.AdminReportsRequested += async (_, _) => await OpenReportsAsync();
            _sidebarControl.AdminPlansRequested += async (_, _) => await OpenAdminPlansAsync();
            _sidebarControl.AdminStatisticsRequested += async (_, _) => await OpenAdminStatisticsAsync();
            _sidebarControl.SummaryRequested += (_, _) => OpenDashboard();
            _sidebarControl.AiAssistantRequested += (_, _) => OpenAiAssistant();
            _sidebarControl.ReportsRequested += (_, _) => OpenProjectReports();
        }

        _pnlDrawerHost.Paint += PnlDrawerHost_Paint;
        InitializeDrawerAnimation();
        BuildColumns();

        _contentDetailPanel.Initialize(_workflowService, _activityRepository, _memberRepository, _contentService, scriptService, metrics, loadLocalPlatforms: projects is null, detailBackend: detailBackend, assignmentBackend: assignmentBackend, repurposeAi: _repurposeAi);
        _contentDetailPanel.ContentChanged += (_, _) => OnContentDetailChanged();
        _contentDetailPanel.ContentRepurposed += OnContentRepurposed;
        _contentDetailPanel.CloseRequested += (_, _) => CloseDrawer();

        _topHeaderControl.NewContentClicked += (_, _) => OpenCreateContentDialog();
        _topHeaderControl.GlobalSearchRequested += async (_, args) => await SearchGloballyAsync(args.Query);
        _topHeaderControl.GlobalSearchResultSelected += async (_, args) => await OpenGlobalSearchResultAsync(args.Result);
        _topHeaderControl.SetGlobalSearchEnabled(auth is not null && projects is not null);

        _modulePageHeader.CreateContentClicked += (_, _) => OpenCreateContentDialog();
        _modulePageHeader.SearchTextChanged += (_, _) => ApplyFilters();
        _modulePageHeader.PlatformFilterChanged += (_, _) => ApplyFilters();
        _modulePageHeader.SprintFilterChanged += (_, _) => ApplyFilters();

        _sidebarControl.CalendarRequested += (_, _) => OpenCalendar();
        _sidebarControl.ReviewQueueRequested += (_, _) => OpenReviewQueue();
        _sidebarControl.ContentLibraryRequested += async (_, _) => await OpenContentLibraryAsync();
        _sidebarControl.BoardRequested += async (_, _) =>
        {
            if (!CanLeaveProjectPage()) return;
            if (_projects is not null && !await ValidateProjectAsync()) return;

            CloseProjectPage();
            CloseProfile();
            CloseAdmin();
            CloseReports();
            CloseAdminPlans();
            CloseAdminStatistics();
            CloseCalendar();
            CloseDashboard();
            _sidebarControl.SetActiveMenu("Board");
            ReloadBoard();
        };
        _sidebarControl.MyTasksRequested += (_, _) => OpenMyTasks();
        _sidebarControl.IdeaBankRequested += (_, _) => OpenIdeaBank();
        if (projects is null) _sidebarControl.ProjectSettingsRequested += (_, _) => OpenProjectSettings();
        _sidebarControl.InvitationsRequested += (_, _) => OpenMyInvitations();
        UpdateProjectContext();
        if (!HasProjectContext) ReloadBoard();

        Load += (_, _) =>
        {
            Application.AddMessageFilter(this);
            ReloadBoard();
        };
    }

    protected override void OnLoad(EventArgs e)
    {
        Rectangle area = Screen.FromControl(this).WorkingArea;
        if (WindowState == FormWindowState.Normal && (Width > area.Width || Height > area.Height))
        {
            // Keep the restored window inside the work area, including its title bar.
            MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
            int width = Math.Min(Width, area.Width);
            int height = Math.Min(Height, area.Height);
            Bounds = new Rectangle(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height);

            if (DeviceDpi >= 120) // 125% of 96 DPI
                WindowState = FormWindowState.Maximized;
        }

        base.OnLoad(e);
    }

    /// <summary>SCRUM-59: Content mới được tạo từ AI Repurpose → tải lại Board và báo cho người dùng.</summary>
    private void OnContentRepurposed(object? sender, ContentRepurposedEventArgs e)
    {
        ReloadBoard();
        _toast.ShowToast(this, $"Da tao Content CNT-{e.DerivedContentId:000} tu CNT-{e.SourceContentId:000}");
    }

    // Handler đặt tên (Designer không đọc được lambda trong InitializeComponent)
    private void PnlDrawerHost_Paint(object? sender, PaintEventArgs e)
    {
        using var pen = new Pen(UITheme.Neutral200, 1f);
        e.Graphics.DrawLine(pen, 0, 0, 0, _pnlDrawerHost.Height);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _drawerAnimationTimer?.Stop();
        _drawerAnimationTimer?.Dispose();
        _drawerAnimationTimer = null;
        _authLifetime.Cancel();
        _globalSearchRequest?.Cancel();
        _globalSearchRequest?.Dispose();
        _globalSearchRequest = null;
        _authLifetime.Dispose();
        Application.RemoveMessageFilter(this);
        base.OnFormClosed(e);
    }

    // ==========================================================
    // Dựng cột Kanban (dùng native AutoScroll của _flowColumns để kéo mượt 60fps bằng Win32 ScrollWindowEx)
    // ==========================================================
    private int _boardColStep = 336;
    private Panel? _boardEndSpacer;

    private void BuildColumns()
    {
        _pnlBoardArea.Padding = Padding.Empty;
        _flowColumns.AutoScroll = true;
        _flowColumns.BackColor = UITheme.Neutral50;
        _flowColumns.WrapContents = false;
        typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(_flowColumns, true);

        _flowColumns.SuspendLayout();
        foreach (var status in PipelineStages)
        {
            var col = new KanbanColumnControl(status) { Margin = new Padding(0, 0, 16, 0) };
            if (status == ContentStatus.Idea) col.IdeaBankRequested += (_, _) => OpenIdeaBank();
            col.AddCardRequested += (_, st) => OpenCreateContentDialog(st);
            _columns[status] = col;
            _flowColumns.Controls.Add(col);
        }
        // Spacer cuối cùng để FlowLayoutPanel luôn tính đủ chiều rộng cột cuối + lề phải 32px khi AutoScroll
        _boardEndSpacer = new Panel
        {
            Width = 32,
            Height = 1,
            BackColor = UITheme.Neutral50,
            Margin = Padding.Empty,
            TabStop = false,
        };
        _flowColumns.Controls.Add(_boardEndSpacer);
        _flowColumns.ResumeLayout(true);

        _flowColumns.ClientSizeChanged += (_, _) => AdjustColumnHeights();
        AdjustColumnHeights();
    }

    /// <summary>
    /// Tính số cột vừa khít theo công thức:
    /// n = max(1, floor((W - 64 + 16) / (320 + 16)))
    /// colW = clamp((W - 64 - 16 * (n - 1)) / n, 280, 380)
    /// Chiều cao các cột bằng nhau, dùng native AutoScroll để cuộn ngang mượt hoàn toàn.
    /// </summary>
    private void AdjustColumnHeights()
    {
        int w = _flowColumns.ClientSize.Width;
        int h = _flowColumns.ClientSize.Height;
        if (w <= 2 || h <= 2) return;

        float scale = DeviceDpi / 96f;
        int S(int px) => (int)Math.Round(px * scale);

        int margin = S(32);
        int gap = S(16);
        int minColW = S(280);
        int baseColW = S(320);
        int maxColW = S(380);

        int n = Math.Max(1, (int)Math.Floor((w - 2 * margin + gap) / (double)(baseColW + gap)));
        int colW = Math.Clamp((w - 2 * margin - gap * (n - 1)) / n, minColW, maxColW);
        int colH = Math.Max(S(200), h - S(16));
        _boardColStep = colW + gap;

        int count = PipelineStages.Length;
        int totalColsW = count * colW + Math.Max(0, count - 1) * gap;
        int leftPad = totalColsW <= w - 2 * margin ? (w - totalColsW) / 2 : margin;

        _flowColumns.SuspendLayout();
        _flowColumns.Padding = new Padding(leftPad, 0, 0, S(12));
        int idx = 0;
        foreach (var status in PipelineStages)
        {
            if (_columns.TryGetValue(status, out var col))
            {
                bool isLast = idx == count - 1;
                col.Margin = new Padding(0, 0, isLast ? 0 : gap, 0);
                bool sizeChanged = col.Width != colW || col.Height != colH;
                if (sizeChanged)
                {
                    col.Size = new Size(colW, colH);
                    col.LayoutCards();
                }
                idx++;
            }
        }
        if (_boardEndSpacer is not null)
        {
            _boardEndSpacer.Width = margin;
        }
        _flowColumns.AutoScrollMinSize = new Size(leftPad + totalColsW + margin, 0);
        _flowColumns.ResumeLayout(true);
    }

    private void SnapBoardHorizontalScroll(int direction)
    {
        int currentX = -_flowColumns.AutoScrollPosition.X;
        int maxX = Math.Max(0, _flowColumns.DisplayRectangle.Width - _flowColumns.ClientSize.Width);
        if (maxX <= 0 || _boardColStep <= 0) return;

        int currentStep = (int)Math.Round(currentX / (double)_boardColStep);
        int nextX = Math.Clamp((currentStep + direction) * _boardColStep, 0, maxX);
        if (nextX == currentX && direction > 0 && currentX < maxX) nextX = maxX;
        if (nextX == currentX && direction < 0 && currentX > 0) nextX = 0;

        _flowColumns.AutoScrollPosition = new Point(nextX, -_flowColumns.AutoScrollPosition.Y);
    }

    // ==========================================================
    // Tải & lọc dữ liệu
    // ==========================================================
    private bool HasProjectContext => CurrentSession.CurrentProjectId > 0 &&
        (_auth is null || _auth.Session.IsAuthenticated);

    private void UpdateProjectContext()
    {
        _topHeaderControl.SetProjectContext(HasProjectContext ? CurrentSession.CurrentProjectName : null,
            HasProjectContext && (_projects is null || CanCreateContentViaApi));
        _sidebarControl.SetProjectName(HasProjectContext ? CurrentSession.CurrentProjectName : null);
        _sidebarControl.ProjectActionsEnabled = HasProjectContext;
        _sidebarControl.ReviewActionsEnabled = HasProjectContext &&
            CurrentSession.CurrentUserRole is ProjectRole.Owner or ProjectRole.Manager;
        _sidebarControl.Invalidate();
    }

    /// <summary>Chế độ API: nút New Content chỉ bật khi tạo Content và lấy danh sách người nhận việc đã nối API.</summary>
    private bool CanCreateContentViaApi => _detailBackend is not null && _assignmentBackend is not null;

    private void ReloadBoard()
    {
        UpdateProjectContext();
        if (_projects is not null) { RenderServerWorkspace(); return; }
        if (!HasProjectContext)
        {
            _allCards.Clear();
            _selectedContentId = null;
            _selectedCardControl = null;
            _sidebarControl.BacklogCount = _sidebarControl.MyWorkCount = _sidebarControl.ReviewQueueCount = 0;
            _modulePageHeader.Visible = false;
            _flowColumns.Visible = false;
            HideDetailDrawerImmediately();
            if (_pnlBoardArea.Controls["noProjectContext"] is null)
                _pnlBoardArea.Controls.Add(new Label
                {
                    Name = "noProjectContext",
                    Dock = DockStyle.Fill,
                    Text = Ui.T("NoProjectSelectedOpenYourProfileTo"),
                    ForeColor = UITheme.Neutral600,
                    BackColor = UITheme.Neutral50,
                    TextAlign = ContentAlignment.MiddleCenter
                });
            _dashboard?.RefreshData();
            return;
        }
        if (_pnlBoardArea.Controls["noProjectContext"] is Control emptyState)
        {
            _pnlBoardArea.Controls.Remove(emptyState);
            emptyState.Dispose();
        }
        _modulePageHeader.Visible = true;
        _flowColumns.Visible = true;
        _allCards = _boardRepository.GetBoardCards(CurrentSession.CurrentProjectId);
        int overdueCount = _allCards.Count(c => c.IsOverdue);
        _topHeaderControl.UpdateStats(_allCards.Count, overdueCount);
        var pendingReviews = _reviewQueueRepository.GetPendingReviews(CurrentSession.CurrentProjectId);
        _sidebarControl.ReviewQueueCount = pendingReviews.Count;
        _sidebarControl.MyWorkCount = _myTaskService.CountOpenTasks(CurrentSession.CurrentProjectId, CurrentSession.CurrentUserId);
        _sidebarControl.BacklogCount = _ideaService.CountBacklog(CurrentSession.CurrentProjectId, CurrentSession.CurrentUserId);
        _sidebarControl.Invalidate();
        ApplyFilters();
        _dashboard?.RefreshData();

        // Drawer đang mở: nạp lại dữ liệu mới (trạng thái/nút workflow) hoặc đóng nếu thẻ không còn.
        // Nếu đang có thay đổi chưa lưu thì KHÔNG ghi đè, để không mất dữ liệu người dùng đang nhập.
        if (_selectedContentId.HasValue && !_contentDetailPanel.HasUnsavedChanges)
        {
            var current = _allCards.FirstOrDefault(c => c.ContentId == _selectedContentId.Value);
            if (current != null) _contentDetailPanel.LoadContent(current);
            else CloseDrawer();
        }
    }

    private void ApplyFilters()
    {
        string searchText = _modulePageHeader.SearchText;
        string platformFilter = _modulePageHeader.SelectedPlatform;
        string sprintFilter = _modulePageHeader.SelectedSprint;
        var filtered = _allCards.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(searchText))
            filtered = filtered.Where(c => c.Title.Contains(searchText, StringComparison.OrdinalIgnoreCase) ||
                                           c.Code.Contains(searchText, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(platformFilter) && platformFilter != "All")
            filtered = filtered.Where(c => c.Platforms.Any(p => p.Equals(platformFilter, StringComparison.OrdinalIgnoreCase)));

        if (!string.IsNullOrWhiteSpace(sprintFilter) && sprintFilter != ModulePageHeaderControl.AllSprintsFilter)
            filtered = filtered.Where(c => c.Sprint.Equals(sprintFilter, StringComparison.OrdinalIgnoreCase));

        var list = filtered.ToList();
        _selectedCardControl = null;

        foreach (var status in PipelineStages)
        {
            var column = _columns[status];
            var columnCards = list.Where(c => c.Status == status).ToList();

            column.CardsFlow.SuspendLayout();
            column.ClearCards();
            column.SetCardCount(columnCards.Count);
            foreach (var card in columnCards)
            {
                var cardControl = new KanbanCardControl(card);
                cardControl.CardClicked += OnCardClicked;
                cardControl.MoveNextRequested += OnMoveNextRequested;
                cardControl.MovePrevRequested += OnMovePrevRequested;
                if (_selectedContentId == card.ContentId)
                {
                    cardControl.IsSelected = true;
                    _selectedCardControl = cardControl;
                }
                column.CardsFlow.Controls.Add(cardControl);
            }
            column.CardsFlow.ResumeLayout(true);
            column.LayoutCards();
        }

        AdjustColumnHeights();
    }

    // ==========================================================
    // Chọn thẻ / Drawer chi tiết
    // ==========================================================
    private void OnCardClicked(object? sender, ContentBoardCard card)
    {
        if (_projects is not null)
        {
            // Đã đăng nhập: drawer chi tiết chạy qua API khi có IContentDetailBackend.
            if (_detailBackend is not null && sender is KanbanCardControl apiCardCtrl)
                SelectCard(apiCardCtrl);
            else if (_boardBackend is not null)
                _toast.ShowToast(this, Ui.T("ContentDetailsUnavailable2"));
            return;
        }
        if (sender is KanbanCardControl cardCtrl)
            SelectCard(cardCtrl);
    }

    private void SelectCard(KanbanCardControl cardCtrl)
    {
        if (!HasProjectContext || (_projects is not null && _detailBackend is null)) return;
        // Đang có thay đổi chưa lưu; chuyển thẻ hoặc tải lại cùng thẻ đều phải xác nhận trước.
        if (_selectedContentId.HasValue && _contentDetailPanel.HasUnsavedChanges)
        {
            if (!_contentDetailPanel.Clear()) return;
        }

        if (_selectedCardControl != null && !_selectedCardControl.IsDisposed)
            _selectedCardControl.IsSelected = false;

        _selectedCardControl = cardCtrl;
        _selectedCardControl.IsSelected = true;
        _selectedContentId = cardCtrl.Card.ContentId;

        var card = cardCtrl.Card;
        if (!_pnlDrawerHost.Visible) _contentDetailPanel.ShowLoadingState();
        ShowDetailDrawer(() => _contentDetailPanel.LoadContent(card));
    }

    private void CloseDrawer()
    {
        if (!_contentDetailPanel.ConfirmDiscardChanges()) return;

        if (_selectedCardControl != null && !_selectedCardControl.IsDisposed)
            _selectedCardControl.IsSelected = false;

        _selectedCardControl = null;
        _selectedContentId = null;
        _calendar?.RefreshData(preserveScroll: true);

        if (!_pnlDrawerHost.Visible)
        {
            _contentDetailPanel.ClearAfterConfirmedClose();
            return;
        }

        HideDetailDrawer(() => _contentDetailPanel.ClearAfterConfirmedClose());
    }

    private KanbanCardControl? FindCardControl(long contentId)
    {
        foreach (var col in _columns.Values)
            foreach (Control c in col.CardsFlow.Controls)
                if (c is KanbanCardControl kc && kc.Card.ContentId == contentId)
                    return kc;
        return null;
    }

    // ==========================================================
    // Mũi tên ‹ › trên thẻ
    // ==========================================================
    private void OnMoveNextRequested(object? sender, ContentBoardCard card)
    {
        // Hoãn sang vòng lặp message kế tiếp: ReloadBoard sẽ dispose chính thẻ vừa bấm.
        BeginInvoke(new Action(() =>
        {
            if (card.Status == ContentStatus.Review)
            {
                OpenReviewDecision(card);
                return;
            }
            if (card.Status == ContentStatus.Script && !_contentDetailPanel.CanLeaveScript(card.ContentId)) return;
            bool confirmPublish = card.Status == ContentStatus.Ready && card.PlannedPublishAt is null;
            if (confirmPublish)
            {
                if (!PublishConfirmation.Show(this, card.Title)) return;
            }
            else if (card.Status < ContentStatus.Published)
            {
                string fromStage = UITheme.GetStageDisplayName(card.Status);
                string toStage = UITheme.GetStageDisplayName(card.Status + 1);
                DialogResult confirm = MessageBox.Show(
                    this,
                    string.Format(Ui.T("BoardForm_MoveFromTo"), card.Code, card.Title, fromStage, toStage),
                    Ui.T("CreatorFlowConfirmStageChange"),
                    MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2);
                if (confirm != DialogResult.OK) return;
            }
            TryMoveNext(card, confirmPublish);
        }));
    }

    private void OnMovePrevRequested(object? sender, ContentBoardCard card)
    {
        // Hoãn sang vòng lặp message kế tiếp: ReloadBoard sẽ dispose chính thẻ vừa bấm.
        BeginInvoke(new Action(() => OpenReviewDecision(card)));
    }

    private bool _reviewOpen;

    private void OpenReviewDecision(ContentBoardCard card)
    {
        if (_reviewOpen) return;
        _reviewOpen = true;
        try { DecideReview(card); }
        finally { _reviewOpen = false; }
    }

    private void DecideReview(ContentBoardCard card)
    {
        if (!HasProjectContext) return;

        if (card.Status != ContentStatus.Review)
        {
            _toast.ShowToast(this, Ui.T("CannotMoveBackFromThisStage"));
            return;
        }

        if (_projects is not null && _detailBackend is null)
        {
            _toast.ShowToast(this, Ui.T("StageChangesAreOffline"));
            return;
        }

        if (CurrentSession.CurrentUserRole is not (ProjectRole.Owner or ProjectRole.Manager))
        {
            _toast.ShowToast(this, Ui.T("NoReview"));
            return;
        }
        using var dialog = new ReviewDecisionDialog(
            $"{card.Code} — {card.Title}",
            Ui.T("ReviewInfo"));

        var scroll = _flowColumns.AutoScrollPosition;
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            // Khi đóng hộp thoại, WinForms có thể cuộn tới control nhận lại focus.
            if (!_flowColumns.IsDisposed && _flowColumns.Visible)
                _flowColumns.AutoScrollPosition = new Point(-scroll.X, -scroll.Y);
            return;
        }

        try
        {
            if (_projects is not null)
                _detailBackend!.DecideReview(card.ContentId, dialog.Approved, dialog.Feedback);
            else if (dialog.Approved)
                _workflowService.ApproveReview(card.ContentId, CurrentSession.CurrentUserId, dialog.Feedback);
            else
                _workflowService.RejectReview(card.ContentId, CurrentSession.CurrentUserId, dialog.Feedback);

            ReloadBoard();
            _toast.ShowToast(this, Ui.T("StageUpdated"));
        }
        catch (InvalidWorkflowTransitionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CannotChangeStage"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (ContentValidationException ex) // chế độ API: lỗi nghiệp vụ/mạng từ Backend
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CannotChangeStage"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("PermissionDenied"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidOperationException ex) // chế độ API: 404 endpoint/dữ liệu
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CannotChangeStage"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void TryMoveNext(ContentBoardCard card, bool confirmPublish)
    {
        if (!HasProjectContext) return;
        try
        {
            // Chế độ API: quyền và luồng trạng thái do Backend kiểm tra, client chỉ gửi yêu cầu.
            if (_projects is not null)
            {
                if (_detailBackend is null)
                {
                    _toast.ShowToast(this, Ui.T("StageChangesAreOffline"));
                    return;
                }

                switch (card.Status)
                {
                    case ContentStatus.Editing:
                        _detailBackend.SubmitForReview(card.ContentId);
                        break;


                    default:
                        var apiNext = ContentWorkflowPolicy.GetNextSimpleStatus(card.Status);
                        if (!apiNext.HasValue) return;
                        _detailBackend.ChangeStatus(card.ContentId, apiNext.Value, confirmPublish);
                        break;
                }

                ReloadBoard();
                _toast.ShowToast(this, Ui.T("StageUpdated"));
                return;
            }

            switch (card.Status)
            {
                case ContentStatus.Editing:
                    _workflowService.SubmitForReview(card.ContentId, CurrentSession.CurrentUserId);
                    break;


                default:
                    var next = ContentWorkflowPolicy.GetNextSimpleStatus(card.Status);
                    if (!next.HasValue) return;
                    _workflowService.ChangeStatus(card.ContentId, next.Value, CurrentSession.CurrentUserId, publishedConfirmed: confirmPublish);
                    break;
            }

            ReloadBoard();
            _toast.ShowToast(this, Ui.T("StageUpdated"));
        }
        catch (InvalidWorkflowTransitionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CannotChangeStage"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (ContentValidationException ex) // chế độ API: lỗi nghiệp vụ/mạng từ Backend
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CannotChangeStage"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("PermissionDenied"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidOperationException ex) // chế độ API: 404 endpoint/dữ liệu
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CannotChangeStage"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ==========================================================
    // Dialogs
    // ==========================================================
    private void OpenCreateContentDialog(ContentStatus initialStatus = ContentStatus.Idea)
    {
        // New Content is available over Profile and Admin pages when a Project is selected;
        // its modal opens above the current page and returns to Board on success.
        if (!HasProjectContext) return;
        bool viaApi = _projects is not null;
        if (viaApi && (_detailBackend is null || _assignmentBackend is null)) { ShowUnavailableModule(Ui.T("CreateContent3")); return; }

        List<ProjectMemberInfo> members;
        List<string> platforms;
        string apiOperation = string.Format(Ui.T("BoardForm_LoadAssigneesForProject"), CurrentSession.CurrentProjectId);
        try
        {
            // Chế độ API: danh sách người nhận việc và platform lấy từ API (quyền do Backend quyết định).
            members = viaApi
                ? _assignmentBackend!.GetAssignableMembers(CurrentSession.CurrentProjectId)
                : _contentService.GetAssignableMembers(CurrentSession.CurrentProjectId, CurrentSession.CurrentUserId);
            apiOperation = Ui.T("LoadPlatforms");
            platforms = viaApi ? _detailBackend!.GetAvailablePlatforms() : _contentService.GetAvailablePlatforms();
        }
        catch (ContentValidationException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CouldNotOpenTheCreationDialog"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("PermissionDenied"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        catch (InvalidOperationException ex)
        {
            if (viaApi) ShowContentApiNotFound(apiOperation, ex);
            else MessageBox.Show(this, Ui.Error(ex), Ui.T("CouldNotOpenTheCreationDialog"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dlg = new CreateContentDialog(members, platforms, initialStatus);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            long newId = viaApi
                ? _detailBackend!.Create(CurrentSession.CurrentProjectId, initialStatus, dlg.Draft)
                : _contentService.Create(CurrentSession.CurrentProjectId, initialStatus, dlg.Draft, CurrentSession.CurrentUserId);
            if (_projectPage is CreatorFlow.Controls.ContentLibrary.ContentLibraryControl library)
                library.RefreshQuery(afterCreate: true);
            else
            {
                CloseAdmin();
                CloseReports();
                CloseAdminPlans();
                CloseAdminStatistics();
                CloseCalendar();
                CloseDashboard();
                CloseProfile();
                ReloadBoard();
            }
            _toast.ShowToast(this, string.Format(Ui.T("Created"), newId));
        }
        catch (ContentValidationException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("InvalidInput"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("PermissionDenied"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidOperationException ex)
        {
            if (viaApi)
                ShowContentApiNotFound(string.Format(Ui.T("BoardForm_CreateContentForProject"), CurrentSession.CurrentProjectId), ex);
            else
                MessageBox.Show(this, Ui.Error(ex), Ui.T("CouldNotCreateContent"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ShowContentApiNotFound(string operation, InvalidOperationException error)
    {
        if (error.InnerException is not (CreatorFlow.ApiClients.ApiException { StatusCode: System.Net.HttpStatusCode.NotFound }
            or CreatorFlow.ApiClients.ApiBusinessException { StatusCode: System.Net.HttpStatusCode.NotFound }))
        {
            MessageBox.Show(this, Ui.Error(error.InnerException ?? error), Ui.T("CouldNotCreateContent"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        MessageBox.Show(this,
            string.Format(Ui.T("BoardForm_CouldNotServerReturnedHTTP"), operation) +
            Ui.T("TheBoardAlsoReceivedHTTP404Check"),
            Ui.T("ServerVersionMismatch"),
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    /// <summary>Mở trang My Tasks trong vùng nội dung chính.</summary>
    private async void OpenMyTasks()
    {
        if (!HasProjectContext || !CanLeaveProjectPage()) return;
        if (_projects is not null && !await ValidateProjectAsync()) return;
        if (_projects is not null && _taskBackend is null) { ShowUnavailableModule("My Tasks"); return; }

        long generation = _projects?.Context.Generation ?? 0;
        long authGeneration = _auth?.Session.Generation ?? 0;
        MyTasksControl page = _projects is null
            ? new MyTasksControl(_myTaskService)
            : new MyTasksControl(_taskBackend!, () => !IsDisposed && _auth?.Session.IsAuthenticated == true &&
                authGeneration == _auth.Session.Generation && generation == _projects.Context.Generation);
        page.Dock = DockStyle.Fill;
        page.ContentOpenRequested += OpenMyTaskContent;
        page.ActiveTaskCountChanged += count =>
        {
            _sidebarControl.MyWorkCount = count;
            _sidebarControl.Invalidate();
        };

        ShowProjectPage(page, "My Tasks");
        _sidebarControl.SetActiveMenu("My Tasks");
    }

    /// <summary>Mở trang Idea Bank của Project hiện hành ngay trong vùng nội dung chính.</summary>
    private async void OpenIdeaBank() => await OpenIdeaBankPageAsync();

    private async Task<IdeaBankControl?> OpenIdeaBankPageAsync(long? focusIdeaId = null)
    {
        if (!HasProjectContext || !CanLeaveProjectPage()) return null;
        if (_projects is not null && !await ValidateProjectAsync()) return null;
        if (!HasProjectContext) return null;

        IIdeaBackend? backend = _projects is null ? _ideaService : _ideaBackend;
        if (backend is null)
        {
            ShowUnavailableModule("Idea Bank");
            return null;
        }

        long projectId = CurrentSession.CurrentProjectId;
        var page = new IdeaBankControl(backend)
        {
            Dock = DockStyle.Fill,
        };
        page.IdeasChanged += (_, _) => RefreshBacklogCount();
        page.CloseRequested += (_, _) => CloseIdeaBankPage(page);
        ShowProjectPage(page, "Backlog");
        _sidebarControl.SetActiveMenu("Backlog");
        if (focusIdeaId is long ideaId && !page.FocusIdea(ideaId))
            _toast.ShowToast(this, Ui.T("IdeaNoLongerFoundInThisProject"));
        RefreshBacklogCount();

        void RefreshBacklogCount()
        {
            try
            {
                _sidebarControl.BacklogCount = backend.CountBacklog(projectId, CurrentSession.CurrentUserId);
            }
            catch (Exception error) when (error is IdeaValidationException or UnauthorizedWorkflowActionException)
            {
                _toast.ShowToast(this, Ui.T("CouldNotRefreshIdeaCount") + Ui.Error(error));
            }
            _sidebarControl.Invalidate();
        }
        return page;
    }

    private void CloseIdeaBankPage(IdeaBankControl page)
    {
        if (!ReferenceEquals(_projectPage, page)) return;

        CloseProjectPage();
        _pnlBoardArea.Visible = true;
        _modulePageHeader.Visible = true;
        _flowColumns.Visible = true;
        HideDetailDrawerImmediately();
        if (_pnlBoardArea.Controls["serverProjectState"] is Label serverState)
            serverState.Visible = false;
        _topHeaderControl.SetAuthenticatedPage(TopHeaderControl.BoardPageTitle);
        _sidebarControl.SetActiveMenu("Board");
        ReloadBoard();
    }

    /// <summary>SCRUM-57: mở trang Trợ lý AI. Cổng AI hiện là AIService phía client (đọc .env) — POC, xem plan.md.</summary>
    private void OpenAiAssistant()
    {
        if (!HasProjectContext || !CanLeaveProjectPage()) return;

        IIdeaBackend? backend = _projects is null ? _ideaService : _ideaBackend;
        if (backend is null)
        {
            ShowUnavailableModule("AI Assistant");
            return;
        }

        Func<List<string>> platformProvider = _projects is null
            ? () => _contentService.GetAvailablePlatforms()
            : () => _detailBackend?.GetAvailablePlatforms() ?? new List<string>();

        long projectId = CurrentSession.CurrentProjectId;
        var page = new AiAssistantControl(new IdeaAssistService(_aiService), platformProvider, backend)
        {
            Dock = DockStyle.Fill,
        };
        page.IdeasChanged += (_, _) => RefreshBacklogCount();
        page.CloseRequested += (_, _) => CloseAiAssistantPage(page);
        ShowProjectPage(page, "Trợ lý AI");
        _sidebarControl.SetActiveMenu("AI Assistant");
        RefreshBacklogCount();

        void RefreshBacklogCount()
        {
            try
            {
                _sidebarControl.BacklogCount = backend.CountBacklog(projectId, CurrentSession.CurrentUserId);
            }
            catch (Exception error) when (error is IdeaValidationException or UnauthorizedWorkflowActionException)
            {
                _toast.ShowToast(this, Ui.T("CouldNotRefreshIdeaCount") + Ui.Error(error));
            }
            _sidebarControl.Invalidate();
        }
    }

    private void CloseAiAssistantPage(AiAssistantControl page)
    {
        if (!ReferenceEquals(_projectPage, page)) return;

        CloseProjectPage();
        _pnlBoardArea.Visible = true;
        _modulePageHeader.Visible = true;
        _flowColumns.Visible = true;
        HideDetailDrawerImmediately();
        if (_pnlBoardArea.Controls["serverProjectState"] is Label serverState)
            serverState.Visible = false;
        _topHeaderControl.SetAuthenticatedPage(TopHeaderControl.BoardPageTitle);
        _sidebarControl.SetActiveMenu("Board");
        ReloadBoard();
    }

    /// <summary>Chạy một hộp thoại mở từ sidebar: sáng mục <paramref name="menu"/> trong lúc mở, đóng xong trả highlight về mục trước đó.</summary>
    private void ShowWithActiveMenu(string menu, Action show)
    {
        string? previous = _sidebarControl.ActiveMenu;
        _sidebarControl.SetActiveMenu(menu);
        try
        {
            show();
        }
        finally
        {
            _sidebarControl.SetActiveMenu(previous ?? "Board");
        }
    }

    /// <summary>Mở hộp thoại Mời thành viên (SCRUM-26) của Project hiện hành. Quyền Owner do API quyết định.</summary>
    private void OpenProjectSettings()
    {
        if (!HasProjectContext || CurrentSession.CurrentUserRole != ProjectRole.Owner) return;
        if (!CanLeaveProjectPage()) return;
        CloseProfile();
        if (_invitationService is null)
        {
            _toast.ShowToast(this, Ui.T("Offline"));
            return;
        }

        using var dialog = new InviteMemberDialog(_invitationService, CurrentSession.CurrentProjectId, CurrentSession.CurrentProjectName);
        ShowWithActiveMenu("Project Settings", () => dialog.ShowDialog(this));
    }

    /// <summary>
    /// Mở hộp thoại Lời mời của tôi: xem lời mời gửi tới tài khoản đang đăng nhập và chấp nhận / từ chối.
    /// Không cần đang ở trong Project nào (người mới được mời thường chưa có Project). Hạn dùng, trạng thái và việc tạo thành viên do API quyết định.
    /// </summary>
    private void OpenMyInvitations()
    {
        if (!CanLeaveProjectPage()) return;
        CloseProfile();
        if (_invitationInboxService is null)
        {
            _toast.ShowToast(this, Ui.T("ConnectToSeeInvitations"));
            return;
        }

        using var dialog = new MyInvitationsDialog(_invitationInboxService);
        ShowWithActiveMenu("Invitations", () => dialog.ShowDialog(this));
    }

    /// <summary>Mở drawer chi tiết cho Content theo Id (kể cả khi thẻ đang bị ẩn bởi bộ lọc tìm kiếm/platform).</summary>
    private void OpenContentById(long contentId)
    {
        if (!HasProjectContext) return;
        var card = _allCards.FirstOrDefault(c => c.ContentId == contentId);
        if (card is null)
        {
            _toast.ShowToast(this, Ui.T("MissingItem"));
            return;
        }

        // Đang có thay đổi chưa lưu; chuyển thẻ hoặc tải lại cùng thẻ đều phải xác nhận trước.
        if (_selectedContentId.HasValue && _contentDetailPanel.HasUnsavedChanges)
        {
            if (!_contentDetailPanel.Clear()) return;
        }

        if (_selectedCardControl != null && !_selectedCardControl.IsDisposed)
            _selectedCardControl.IsSelected = false;

        _selectedCardControl = FindCardControl(contentId);
        if (_selectedCardControl != null) _selectedCardControl.IsSelected = true;
        _selectedContentId = contentId;

        if (!_pnlDrawerHost.Visible) _contentDetailPanel.ShowLoadingState();
        ShowDetailDrawer(() => _contentDetailPanel.LoadContent(card));
    }

    private async void OpenReviewQueue()
    {
        if (!HasProjectContext || CurrentSession.CurrentUserRole is not (ProjectRole.Owner or ProjectRole.Manager)) return;
        if (!CanLeaveProjectPage()) return;
        if (_projects is not null && !await ValidateProjectAsync()) return;
        if (!HasProjectContext || CurrentSession.CurrentUserRole is not (ProjectRole.Owner or ProjectRole.Manager)) return;
        if (_projects is not null && _reviewQueueBackend is null) { ShowUnavailableModule("Review Queue"); return; }

        long generation = _projects?.Context.Generation ?? 0;
        long authGeneration = _auth?.Session.Generation ?? 0;
        ReviewQueueControl page = _reviewQueueBackend is not null
            ? new ReviewQueueControl(_reviewQueueBackend, () => !IsDisposed &&
                (_auth is null || (_auth.Session.IsAuthenticated && authGeneration == _auth.Session.Generation)) &&
                (_projects is null || generation == _projects.Context.Generation))
            : new ReviewQueueControl(_reviewQueueRepository, _workflowService);
        page.Dock = DockStyle.Fill;
        page.PendingCountChanged += count =>
        {
            _sidebarControl.ReviewQueueCount = count;
            _sidebarControl.Invalidate();
        };

        ShowProjectPage(page, "Review Queue");
        _sidebarControl.SetActiveMenu("Review Queue");
    }

    private async Task OnBellClickedAsync()
    {
        if (_notificationBackend is null)
        {
            _toast.ShowToast(this, Ui.T("ConnectToSeeNotifications"));
            return;
        }
        // Nếu popup Chuông đang mở sẵn thì bấm lần 2 chỉ đóng lại gọn gàng, không gọi lại toast
        if (_notificationPanel is { Visible: true } && _notificationPanel.Parent == this)
        {
            _notificationPanel.Visible = false;
            return;
        }
        try
        {
            var result = _notificationBackend.GetNotifications(unreadOnly: false);
            _topHeaderControl.SetUnreadNotificationCount(result.UnreadCount);

            _notificationPanel ??= new NotificationPanelControl();
            _notificationPanel.SetItems(result.Items, result.SchemaReady, result.SchemaMessage);
            _notificationPanel.ItemClicked -= NotificationPanel_ItemClicked;
            _notificationPanel.ItemClicked += NotificationPanel_ItemClicked;
            _notificationPanel.MarkAllRequested -= NotificationPanel_MarkAllRequested;
            _notificationPanel.MarkAllRequested += NotificationPanel_MarkAllRequested;

            // Neo panel dưới icon Bell.
            Point bellScreen = _topHeaderControl.PointToScreen(_topHeaderControl.BellBounds.Location);
            Point panelLocation = PointToClient(new Point(bellScreen.X - 40, bellScreen.Y + _topHeaderControl.BellBounds.Height + 6));
            if (panelLocation.X + _notificationPanel.Width > ClientSize.Width)
                panelLocation.X = ClientSize.Width - _notificationPanel.Width - 16;
            if (panelLocation.X < 8) panelLocation.X = 8;
            _notificationPanel.Location = panelLocation;

            if (_notificationPanel.Parent != this) Controls.Add(_notificationPanel);
            _notificationPanel.BringToFront();
            _notificationPanel.Visible = true;

            // Hiện Toast SAU khi mở panel (và luôn BringToFront) để Toast luôn nổi ở phía trước góc trên bên phải
            if (!result.SchemaReady)
                _toast.ShowToast(this, result.SchemaMessage ?? Ui.T("NotificationsRequireADatabaseUpdate"));
            else if (_toast.Visible)
                _toast.BringToFront();
        }
        catch (Exception ex)
        {
            _toast.ShowToast(this, Ui.Error(ex));
        }
    }

    private void NotificationPanel_ItemClicked(object? sender, long notificationId)
    {
        if (_notificationBackend is null) return;
        try
        {
            _notificationBackend.MarkRead(notificationId);
            var result = _notificationBackend.GetNotifications(unreadOnly: false);
            _notificationPanel?.SetItems(result.Items);
            _topHeaderControl.SetUnreadNotificationCount(result.UnreadCount);
        }
        catch (Exception ex)
        {
            _toast.ShowToast(this, Ui.Error(ex));
        }
    }

    private void NotificationPanel_MarkAllRequested(object? sender, EventArgs e)
    {
        if (_notificationBackend is null) return;
        try
        {
            _notificationBackend.MarkAllRead();
            var result = _notificationBackend.GetNotifications(unreadOnly: false);
            _notificationPanel?.SetItems(result.Items);
            _topHeaderControl.SetUnreadNotificationCount(result.UnreadCount);
        }
        catch (Exception ex)
        {
            _toast.ShowToast(this, Ui.Error(ex));
        }
    }

    private async Task OpenProfileAsync()
    {
        if (_auth is null || !_auth.Session.IsAuthenticated || _profile is not null || !CanLeaveProjectPage()) return;
        CloseProjectPage();
        CloseAdmin();
        CloseReports();
        CloseAdminPlans();
        CloseAdminStatistics();
        CloseCalendar();
        CloseDashboard();
        var profile = new ProfileControl(_auth) { Dock = DockStyle.Fill };
        _profile = profile;
        _sidebarControl.SetActiveMenu(string.Empty);
        UpdateProjectContext();
        profile.ProfileSaved += async saved =>
        {
            CurrentSession.CurrentUserName = saved.DisplayName;
            await RefreshAuthenticatedAvatarAsync();
        };
        profile.PasswordChanged += (_, _) => _auth.Logout();
        profile.LogoutRequested += (_, _) => _auth.Logout();
        HideDetailDrawerImmediately();
        _pnlBoardArea.Visible = false;
        _pnlMain.Controls.Add(profile);
        profile.BringToFront();
        _topHeaderControl.SetAuthenticatedPage("Hồ sơ cá nhân");
        await profile.LoadProfileAsync();
    }

    private void CloseProfile()
    {
        if (_profile is null) return;
        ProfileControl profile = _profile;
        _profile = null;
        _pnlMain.Controls.Remove(profile);
        profile.Dispose();
        _pnlBoardArea.Visible = true;
        _topHeaderControl.SetAuthenticatedPage(TopHeaderControl.BoardPageTitle);
        UpdateProjectContext();
    }

    private async Task OpenAdminAsync()
    {
        if (_auth is null || !_auth.Session.IsAuthenticated || _admin is not null) return;
        if (_auth.Session.CurrentUser?.IsSystemAdmin != true || !CanLeaveProjectPage()) return;
        CloseProjectPage();
        CloseProfile();
        CloseReports();
        CloseAdminPlans();
        CloseAdminStatistics();
        CloseCalendar();
        CloseDashboard();
        var admin = new AdminUserManagementControl(_auth, _toast) { Dock = DockStyle.Fill };
        _admin = admin;
        HideDetailDrawerImmediately();
        _pnlBoardArea.Visible = false;
        _pnlMain.Controls.Add(admin);
        admin.BringToFront();
        _sidebarControl.SetActiveMenu("Quản trị người dùng");
        _topHeaderControl.SetAuthenticatedPage("Quản trị hệ thống");
        UpdateProjectContext();
        await admin.LoadUsersAsync();
    }

    private void CloseAdmin()
    {
        if (_admin is null) return;
        AdminUserManagementControl admin = _admin;
        _admin = null;
        _pnlMain.Controls.Remove(admin);
        admin.Dispose();
        _sidebarControl.SetActiveMenu("Board");
        _pnlBoardArea.Visible = true;
        _topHeaderControl.SetAuthenticatedPage(TopHeaderControl.BoardPageTitle);
        UpdateProjectContext();
    }

    private async Task OpenReportsAsync()
    {
        if (_auth is null || !_auth.Session.IsAuthenticated || _reports is not null) return;
        if (_auth.Session.CurrentUser?.IsSystemAdmin != true || !CanLeaveProjectPage()) return;
        CloseProjectPage();
        CloseProfile();
        CloseAdmin();
        CloseAdminPlans();
        CloseAdminStatistics();
        CloseCalendar();
        CloseDashboard();
        var reports = new AdminReportsControl(_auth, _toast) { Dock = DockStyle.Fill };
        _reports = reports;
        HideDetailDrawerImmediately();
        _pnlBoardArea.Visible = false;
        _pnlMain.Controls.Add(reports);
        reports.BringToFront();
        _sidebarControl.SetActiveMenu("Báo cáo vi phạm");
        _topHeaderControl.SetAuthenticatedPage("Báo cáo vi phạm");
        UpdateProjectContext();
        await reports.LoadReportsAsync();
    }

    private void CloseReports()
    {
        if (_reports is null) return;
        AdminReportsControl reports = _reports;
        _reports = null;
        _pnlMain.Controls.Remove(reports);
        reports.Dispose();
        _sidebarControl.SetActiveMenu("Board");
        _pnlBoardArea.Visible = true;
        _topHeaderControl.SetAuthenticatedPage(TopHeaderControl.BoardPageTitle);
        UpdateProjectContext();
    }

    private async Task OpenAdminPlansAsync()
    {
        if (_auth is null || !_auth.Session.IsAuthenticated || _adminPlans is not null) return;
        if (_auth.Session.CurrentUser?.IsSystemAdmin != true || !CanLeaveProjectPage()) return;
        CloseProjectPage();
        CloseProfile();
        CloseAdmin();
        CloseReports();
        CloseAdminStatistics();
        CloseCalendar();
        CloseDashboard();
        var plans = new AdminPlansControl(_auth, _toast) { Dock = DockStyle.Fill };
        _adminPlans = plans;
        HideDetailDrawerImmediately();
        _pnlBoardArea.Visible = false;
        _pnlMain.Controls.Add(plans);
        plans.BringToFront();
        _sidebarControl.SetActiveMenu("Gói dịch vụ");
        _topHeaderControl.SetAuthenticatedPage("Gói dịch vụ");
        UpdateProjectContext();
        await plans.LoadAsync();
    }

    private void CloseAdminPlans()
    {
        if (_adminPlans is null) return;
        AdminPlansControl plans = _adminPlans;
        _adminPlans = null;
        _pnlMain.Controls.Remove(plans);
        plans.Dispose();
        _sidebarControl.SetActiveMenu("Board");
        _pnlBoardArea.Visible = true;
        _topHeaderControl.SetAuthenticatedPage(TopHeaderControl.BoardPageTitle);
        UpdateProjectContext();
    }

    private async Task OpenAdminStatisticsAsync()
    {
        if (_auth is null || !_auth.Session.IsAuthenticated || _adminStatistics is not null) return;
        if (_auth.Session.CurrentUser?.IsSystemAdmin != true || !CanLeaveProjectPage()) return;
        CloseProjectPage();
        CloseProfile();
        CloseAdmin();
        CloseReports();
        CloseAdminPlans();
        CloseCalendar();
        CloseDashboard();
        var statistics = new AdminStatisticsControl(_auth) { Dock = DockStyle.Fill };
        _adminStatistics = statistics;
        HideDetailDrawerImmediately();
        _pnlBoardArea.Visible = false;
        _pnlMain.Controls.Add(statistics);
        statistics.BringToFront();
        _sidebarControl.SetActiveMenu("Thống kê hệ thống");
        _topHeaderControl.SetAuthenticatedPage("Thống kê hệ thống");
        UpdateProjectContext();
        await statistics.LoadAsync();
    }

    private void CloseAdminStatistics()
    {
        if (_adminStatistics is null) return;
        AdminStatisticsControl statistics = _adminStatistics;
        _adminStatistics = null;
        _pnlMain.Controls.Remove(statistics);
        statistics.Dispose();
        _sidebarControl.SetActiveMenu("Board");
        _pnlBoardArea.Visible = true;
        _topHeaderControl.SetAuthenticatedPage(TopHeaderControl.BoardPageTitle);
        UpdateProjectContext();
    }

    private void OpenCalendar()
    {
        if (_calendar is not null || !CanLeaveProjectPage()) return;
        CloseProjectPage();
        CloseProfile();
        CloseAdmin();
        CloseReports();
        CloseAdminPlans();
        CloseAdminStatistics();
        CloseDashboard();
        var calendar = new CalendarControl { Dock = DockStyle.Fill };
        // Server mode: Lịch chỉ chạy khi có nguồn card từ server; unavailable thì không cấp provider.
        calendar.CardProvider = () => HasProjectContext && (_projects is null || _boardBackend is not null) ? _allCards : null;
        if (_projects is not null && _boardBackend is null) calendar.UnavailableReason = Ui.T("CalendarContentIsUnavailable");
        calendar.ContentOpened += contentId =>
        {
            if (_calendar != calendar || !HasProjectContext) return;
            if (_projects is null) OpenContentById(contentId);
            else if (_detailBackend is null) _toast.ShowToast(this, Ui.T("ContentServiceUnavailable"));
            else if (CanLeaveProjectPage()) _ = LoadServerBoardAsync(openCalendarContentId: contentId);
        };
        _calendar = calendar;
        HideDetailDrawerImmediately();
        _pnlBoardArea.Visible = false;
        _pnlMain.Controls.Add(calendar);
        calendar.BringToFront();
        _sidebarControl.SetActiveMenu("Calendar");
        _topHeaderControl.SetAuthenticatedPage("Lịch xuất bản");
        calendar.RefreshData();
        if (_projects is not null && _boardBackend is not null) _ = LoadServerBoardAsync();
    }

    private void CloseCalendar()
    {
        if (_calendar is null) return;
        CalendarControl calendar = _calendar;
        _calendar = null;
        _pnlMain.Controls.Remove(calendar);
        calendar.Dispose();
        _sidebarControl.SetActiveMenu("Board");
        _pnlBoardArea.Visible = true;
        _topHeaderControl.SetAuthenticatedPage(TopHeaderControl.BoardPageTitle);
        UpdateProjectContext();
    }

    /// <summary>Màn Báo cáo Metrics của Project (SCRUM-52). Cần chế độ máy chủ (có backend metrics).</summary>
    private void OpenProjectReports()
    {
        if (!CanLeaveProjectPage()) return;
        if (_metricBackend is null || !HasProjectContext)
        {
            _toast.ShowToast(this, Ui.T("ConnectToTheServerToViewMetrics"));
            return;
        }

        long authGeneration = _auth?.Session.Generation ?? 0;
        long? projectGeneration = _projects?.Context.Generation;
        var page = new ProjectReportsControl(_metricBackend, CurrentSession.CurrentProjectId,
            _statisticsBackend, _performanceAi, _boardBackend,
            () => !IsDisposed && (_auth is null || _auth.Session.IsAuthenticated && _auth.Session.Generation == authGeneration) &&
                (_projects is null || _projects.Context.Generation == projectGeneration)) { Dock = DockStyle.Fill };
        ShowProjectPage(page, "Báo cáo");
        if (!IsDisposed) _sidebarControl.SetActiveMenu("Reports");
    }

    private void OpenDashboard()
    {
        if (_dashboard is not null || !CanLeaveProjectPage()) return;
        CloseProjectPage();
        CloseProfile();
        CloseAdmin();
        CloseReports();
        CloseAdminPlans();
        CloseAdminStatistics();
        CloseCalendar();
        var dashboard = new DashboardControl { Dock = DockStyle.Fill };
        dashboard.CardProvider = () => HasProjectContext ? _allCards : null;
        dashboard.ContentSelected += (_, card) => OpenContentFromDashboard(card);
        if (_projects is not null && _boardBackend is null)
            dashboard.UnavailableReason = Ui.T("OverviewUnavailableForThisProject");
        _dashboard = dashboard;
        HideDetailDrawerImmediately();
        _pnlBoardArea.Visible = false;
        _pnlMain.Controls.Add(dashboard);
        dashboard.BringToFront();
        _sidebarControl.SetActiveMenu("Summary");
        _topHeaderControl.SetAuthenticatedPage(Ui.T("Overview"));

        // Server: nạp lại card của Project hiện hành cho chắc (số liệu khớp DB), hiện trạng thái đang tải.
        // Local: _allCards đã có sẵn sau ReloadBoard nên chỉ việc vẽ.
        if (_projects is not null && _boardBackend is not null)
        {
            dashboard.BeginLoading();
            _ = LoadServerBoardAsync();
        }
        else
        {
            dashboard.RefreshData();
        }
    }

    private void OpenContentFromDashboard(ContentBoardCard card)
    {
        CloseDashboard();
        _pnlBoardArea.Visible = true;
        _sidebarControl.SetActiveMenu("Board");
        _topHeaderControl.SetAuthenticatedPage(TopHeaderControl.BoardPageTitle);

        if (FindCardControl(card.ContentId) is { } cardCtrl)
        {
            OnCardClicked(cardCtrl, card);
        }
    }

    private void CloseDashboard()
    {
        if (_dashboard is null) return;
        DashboardControl dashboard = _dashboard;
        _dashboard = null;
        _pnlMain.Controls.Remove(dashboard);
        dashboard.Dispose();
        _sidebarControl.SetActiveMenu("Board");
        _pnlBoardArea.Visible = true;
        _topHeaderControl.SetAuthenticatedPage(TopHeaderControl.BoardPageTitle);
        UpdateProjectContext();
    }

    private async Task RefreshAuthenticatedAvatarAsync()
    {
        if (_auth is null || !_auth.Session.IsAuthenticated || IsDisposed || _authLifetime.IsCancellationRequested) return;
        int generation = ++_avatarGeneration;
        long sessionGeneration = _auth.Session.Generation;
        Image? avatar = null;
        try
        {
            var stored = await _auth.GetCurrentAvatarAsync(_authLifetime.Token);
            if (IsDisposed || _authLifetime.IsCancellationRequested || !_auth.Session.IsAuthenticated) return;
            if (stored is not null) avatar = CreatorFlow.Helpers.AvatarImageLoader.Decode(stored.ImageData);
            else
            {
                var profile = await _auth.GetCurrentProfileAsync(_authLifetime.Token);
                avatar = await CreatorFlow.Helpers.AvatarImageLoader.LoadAsync(profile.Profile?.AvatarUrl, _authLifetime.Token);
            }
            if (IsDisposed || _authLifetime.IsCancellationRequested || generation != _avatarGeneration ||
                !_auth.Session.IsAuthenticated || _auth.Session.Generation != sessionGeneration)
            { return; }
            var currentUser = _auth.Session.CurrentUser!;
            _topHeaderControl.SetAuthenticatedAccount(currentUser.DisplayName, avatar);
            avatar = null; // Header now owns the image.
        }
        catch (OperationCanceledException) when (_authLifetime.IsCancellationRequested) { }
        finally { avatar?.Dispose(); }
    }

    // ==========================================================
    // Cuộn chuột theo vị trí con trỏ (WinForms mặc định chỉ cuộn control đang focus)
    //  - Lăn chuột trên cột: cuộn dọc danh sách thẻ
    //  - Shift + lăn (hoặc lăn ngoài cột): cuộn ngang board
    // ==========================================================
    public bool PreFilterMessage(ref Message m)
    {
        const int WM_LBUTTONDOWN = 0x0201;
        if (m.Msg == WM_LBUTTONDOWN && _notificationPanel is { Visible: true })
        {
            var cursor = Cursor.Position;
            var panelRect = new Rectangle(_notificationPanel.PointToScreen(Point.Empty), _notificationPanel.Size);
            var bellRect = new Rectangle(_topHeaderControl.PointToScreen(_topHeaderControl.BellBounds.Location), _topHeaderControl.BellBounds.Size);
            if (!panelRect.Contains(cursor) && !bellRect.Contains(cursor))
                _notificationPanel.Visible = false;
        }

        if (m.Msg != WM_MOUSEWHEEL || !Visible || !ReferenceEquals(ActiveForm, this))
            return false;

        long wParam = m.WParam.ToInt64();
        int delta = unchecked((short)(wParam >> 16));
        bool shift = (wParam & MK_SHIFT) != 0;

        var hit = FindControlAt(Cursor.Position);
        for (Control? p = hit; p != null; p = p.Parent)
        {
            if (ReferenceEquals(p, _sidebarControl)) { _sidebarControl.ScrollNavigation(delta); return true; }
            if (ReferenceEquals(p, _pnlDrawerHost))
                return false; // Để drawer tự xử lý

            if (p is FlowLayoutPanel flow && flow.Parent is KanbanColumnControl)
            {
                if (!shift)
                {
                    if (flow.VerticalScroll.Visible)
                        ScrollBy(flow, horizontal: false, delta);
                    return true; // Luôn giữ con lăn thường trong cột (kể cả khi chạm đầu/cuối), không làm bảng trượt ngang
                }
                continue; // Giữ Shift → cuộn ngang board theo bước 1 cột
            }

            if (ReferenceEquals(p, _flowColumns))
            {
                SnapBoardHorizontalScroll(delta < 0 ? 1 : -1);
                return true;
            }
        }
        return false;
    }

    private Control? FindControlAt(Point screenPoint)
    {
        Control current = this;
        while (true)
        {
            var child = current.GetChildAtPoint(current.PointToClient(screenPoint), GetChildAtPointSkip.Invisible);
            if (child == null) return ReferenceEquals(current, this) ? null : current;
            current = child;
        }
    }

    private static void ScrollBy(ScrollableControl target, bool horizontal, int wheelDelta)
    {
        int step = 60 * wheelDelta / 120;              // ~60px mỗi nấc
        var pos = target.AutoScrollPosition;           // giá trị trả về là số âm/0
        target.AutoScrollPosition = horizontal
            ? new Point(-pos.X - step, -pos.Y)
            : new Point(-pos.X, -pos.Y - step);
    }
}
