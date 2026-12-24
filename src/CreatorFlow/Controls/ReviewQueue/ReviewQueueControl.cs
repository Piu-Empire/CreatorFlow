using CreatorFlow.Models;
using CreatorFlow.Repositories.Interfaces;
using CreatorFlow.Services;
using CreatorFlow.Services.Backends;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls.ReviewQueue;

/// <summary>
/// Trang Hàng đợi duyệt (Review Queue — dành cho Owner/Manager) nhúng trực tiếp trong vùng nội dung chính.
/// Không tự kiểm tra quyền ở UI; Backend (API) hoặc WorkflowService sẽ kiểm tra quyền thực tế.
/// </summary>
public sealed partial class ReviewQueueControl : UserControl
{
    private readonly IReviewQueueRepository? _reviewQueueRepo;
    private readonly WorkflowService? _workflowService;
    private readonly IReviewQueueBackend? _backend;
    private readonly Func<bool>? _contextValid;
    private readonly long _projectId = CurrentSession.CurrentProjectId;
    private readonly ToastNotification? _toast;

    private List<ReviewQueueItem> _allItems = new();
    private List<ReviewQueueItem> _filteredItems = new();
    private bool _contextInvalidated;
    private string _stateAction = string.Empty;

    /// <summary>Phát khi tổng số mục chờ duyệt của Project hiện tại thay đổi để cập nhật badge trên Sidebar.</summary>
    public event Action<int>? PendingCountChanged;

    /// <summary>Constructor không tham số chỉ phục vụ Visual Studio Designer.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public ReviewQueueControl()
    {
        InitializeComponent();
        ApplyTheme();
        WireEvents();
    }

    /// <summary>Chế độ Local / In-memory (chưa qua CreatorFlow.Api).</summary>
    public ReviewQueueControl(IReviewQueueRepository reviewQueueRepo, WorkflowService workflowService)
        : this()
    {
        _reviewQueueRepo = reviewQueueRepo;
        _workflowService = workflowService;
        _toast = new ToastNotification();
        Controls.Add(_toast);
        Load += (_, _) => ReloadQueue();
    }

    /// <summary>Chế độ API: danh sách chờ duyệt và quyết định duyệt đều chạy qua CreatorFlow.Api.</summary>
    public ReviewQueueControl(IReviewQueueBackend backend, Func<bool>? contextValid = null)
        : this()
    {
        _backend = backend;
        _contextValid = contextValid;
        _toast = new ToastNotification();
        Controls.Add(_toast);
        Load += (_, _) => ReloadQueue();
    }

    private void ApplyTheme()
    {
        BackColor = UITheme.Neutral50;
        lblTitle.Font = UITheme.FontAuthTitle;
        lblTitle.ForeColor = UITheme.AuthTextPrimary;
        lblTitle.BackColor = UITheme.Neutral50;
        lblDesc.Font = UITheme.FontAuthBody;
        lblDesc.ForeColor = UITheme.AuthTextSecondary;
        lblDesc.BackColor = UITheme.Neutral50;
        lblSummary.Font = UITheme.FontAuthBody;
        lblSummary.ForeColor = UITheme.Neutral600;
        lblSummary.BackColor = UITheme.Neutral50;
        lblHint.Font = UITheme.FontAuthError;
        lblHint.ForeColor = UITheme.AuthTextSecondary;
        lblHint.BackColor = UITheme.Neutral50;
        lblStateTitle.Font = UITheme.FontAuthBodySemibold;
        lblStateTitle.ForeColor = UITheme.AuthTextPrimary;
        lblStateTitle.BackColor = UITheme.White;
        lblStateSub.Font = UITheme.FontAuthBody;
        lblStateSub.ForeColor = UITheme.Neutral600;
        lblStateSub.BackColor = UITheme.White;
        pnlState.BackColor = UITheme.White;
        pnlFooter.BackColor = UITheme.Neutral50;
        pnlQueueCard.BackColor = UITheme.White;
    }

    private void WireEvents()
    {
        searchBox.TextChanged += (_, _) => ApplySearchFilter();
        btnRefresh.Click += (_, _) => ReloadQueue();
        btnOpenReview.Click += (_, _) => OpenSelectedReview();
        tableView.SelectionChanged += (_, _) => UpdateActionState();
        tableView.RowActivated += (_, _) => OpenSelectedReview();
        btnState.Click += (_, _) =>
        {
            if (_stateAction == "clear_search")
            {
                searchBox.Clear();
                return;
            }
            ReloadQueue();
        };
    }

    private bool CheckContext()
    {
        if (_contextValid?.Invoke() != false) return true;
        if (!_contextInvalidated)
        {
            _contextInvalidated = true;
            _allItems.Clear();
            _filteredItems.Clear();
            tableView.SetItems(_filteredItems, null);
            searchBox.Enabled = false;
            btnRefresh.Enabled = false;
            btnOpenReview.Enabled = false;
            lblSummary.Text = Ui.T("ProjectChanged");
            ShowState(
                "context",
                Ui.T("WorkspaceCurrentProjectChanged"),
                Ui.T("WorkspaceReopenTheReviewQueueFromTheSidebar"),
                null,
                string.Empty);
        }
        return false;
    }

    public void ReloadQueue()
    {
        if (IsDisposed || !CheckContext()) return;
        if (_backend is null && _reviewQueueRepo is null) return;

        long? previousSelectedId = tableView.SelectedItem?.ContentId;
        List<ReviewQueueItem> loaded;
        try
        {
            loaded = _backend is not null
                ? _backend.GetPending(_projectId)
                : _reviewQueueRepo!.GetPendingReviews(_projectId);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            if (!CheckContext()) return;
            ShowLoadFailure(Ui.T("WorkspaceAccessDenied"), Ui.Error(ex));
            return;
        }
        catch (Exception ex) when (ex is ContentValidationException or InvalidOperationException)
        {
            if (!CheckContext()) return;
            ShowLoadFailure(Ui.T("CouldNotLoadReviewQueue"), Ui.Error(ex));
            return;
        }

        if (!CheckContext()) return;

        _allItems = loaded
            .OrderByDescending(i => i.SubmittedAt)
            .ThenByDescending(i => i.ReviewNo)
            .ToList();

        PendingCountChanged?.Invoke(_allItems.Count);
        ApplySearchFilter(previousSelectedId);
    }

    private void ShowLoadFailure(string title, string detail)
    {
        _allItems.Clear();
        _filteredItems.Clear();
        tableView.SetItems(_filteredItems, null);
        lblSummary.Text = Ui.T("UnableToLoadData");
        UpdateActionState();
        ShowState(
            "error",
            title,
            string.IsNullOrWhiteSpace(detail) ? Ui.T("CheckYourConnectionAndTryAgain") : detail,
            Ui.T("Retry"),
            "retry");
        RequestLayout();
    }

    private void ApplySearchFilter(long? preferredContentId = null)
    {
        if (_contextInvalidated) return;

        long? keepId = preferredContentId ?? tableView.SelectedItem?.ContentId;
        string query = searchBox.QueryText;

        if (query.Length == 0)
        {
            _filteredItems = _allItems.ToList();
        }
        else
        {
            _filteredItems = _allItems
                .Where(item =>
                    (item.ContentCode?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (item.ContentTitle?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (item.SubmittedByName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }

        tableView.SetItems(_filteredItems, keepId);

        if (_allItems.Count == 0)
        {
            lblSummary.Text = Ui.T("WorkspaceNoPendingReviews");
            ShowState(
                "empty",
                Ui.T("WorkspaceNoContentAwaitingReview"),
                Ui.T("WorkspaceAllSubmissionsInThisProjectHaveBeen"),
                Ui.T("Refresh"),
                "retry");
        }
        else if (_filteredItems.Count == 0)
        {
            lblSummary.Text = string.Format(Ui.T("WorkspaceShowingPendingReviews"), _allItems.Count);
            ShowState(
                "empty_search",
                Ui.T("WorkspaceNoMatchingContent"),
                Ui.T("WorkspaceTryAnotherKeywordOrClearTheSearch"),
                Ui.T("WorkspaceClearSearch"),
                "clear_search");
        }
        else
        {
            lblSummary.Text = query.Length > 0
                ? string.Format(Ui.T("WorkspaceShowingPendingReviewsWithTime"), _filteredItems.Count, _allItems.Count)
                : string.Format(Ui.T("WorkspacePendingReviewsWithTime"), _allItems.Count);
            ShowState(null, string.Empty, string.Empty, null, string.Empty);
        }

        UpdateActionState();
        RequestLayout();
    }

    private void ShowState(string? mode, string title, string sub, string? buttonText, string action)
    {
        _stateAction = action;
        lblStateTitle.Text = title;
        lblStateSub.Text = sub;
        btnState.Visible = buttonText is not null;
        if (buttonText is not null) btnState.Text = buttonText;
        pnlState.Visible = mode is not null;
        tableView.Visible = mode is null;
        if (pnlState.Visible) ArrangeState();
    }

    private void UpdateActionState()
    {
        bool canReview = !_contextInvalidated && !pnlState.Visible && tableView.SelectedItem is not null;
        btnOpenReview.Enabled = canReview;
    }

    private void OpenSelectedReview()
    {
        if (!CheckContext()) return;
        if (tableView.SelectedItem is not { } item) return;

        string codeLabel = string.IsNullOrWhiteSpace(item.ContentCode) ? $"#{item.ContentId}" : item.ContentCode;
        string reviewMeta = item.SubmittedAt == default
            ? string.Format(Ui.T("WorkspaceReviewSubmittedBy"), Math.Max(1, item.ReviewNo), item.SubmittedByName)
            : string.Format(Ui.T("WorkspaceReviewSubmittedByAt"), Math.Max(1, item.ReviewNo), item.SubmittedByName, item.SubmittedAt.ToString(Ui.DatePattern + " HH:mm"));

        using var dialog = new Forms.Board.ReviewDecisionDialog(
            $"{codeLabel} — {item.ContentTitle}",
            reviewMeta);

        Form? owner = FindForm();
        DialogResult result = owner is not null ? dialog.ShowDialog(owner) : dialog.ShowDialog(this);
        if (result != DialogResult.OK) return;
        if (!CheckContext()) return;

        try
        {
            if (_backend is not null)
                _backend.Decide(item.ContentId, dialog.Approved, dialog.Feedback);
            else if (dialog.Approved)
                _workflowService!.ApproveReview(item.ContentId, CurrentSession.CurrentUserId, dialog.Feedback);
            else
                _workflowService!.RejectReview(item.ContentId, CurrentSession.CurrentUserId, dialog.Feedback);

            ReloadQueue();
            if (!IsDisposed && _toast is not null)
            {
                string outcome = dialog.Approved
                    ? string.Format(Ui.T("WorkspaceApprovedContent"), codeLabel)
                    : string.Format(Ui.T("WorkspaceRejectedContent"), codeLabel);
                _toast.ShowToast(this, outcome);
            }
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("PermissionDenied"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidWorkflowTransitionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CannotProcessRequest"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex) when (ex is ContentValidationException or InvalidOperationException)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CannotProcessRequest"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
