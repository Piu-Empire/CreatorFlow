using CreatorFlow.Controls;
using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services;
using CreatorFlow.Services.Backends;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls.MyTasks;

/// <summary>
/// Trang Việc của tôi (My Tasks — Monochrome Editorial):
///   - Chỉ hiện task của CurrentSession.CurrentUserId trong CurrentSession.CurrentProjectId (MyTaskService / API đảm bảo).
///   - Tìm kiếm nhanh phía client (Mã / Tiêu đề / Người giao), lọc theo trạng thái (SegmentBar) và hạn chót (Dropdown phẳng đơn sắc).
///   - Creator cập nhật tiến độ (kèm chip chọn nhanh 0–100%); chỉ Owner/Manager đổi được deadline.
///   - "Mở Content": phát yêu cầu để BoardForm mở drawer chi tiết Content đã chọn.
/// </summary>
public partial class MyTasksControl : UserControl
{
    private static (string Label, AssignmentStatus? Value)[] StatusOptions =>
    [
        (Ui.T("All"), null),
        (Ui.T("Assigned"), AssignmentStatus.Assigned),
        (Ui.T("InProgress2"), AssignmentStatus.InProgress),
        (Ui.T("Completed"), AssignmentStatus.Completed),
    ];

    private static (string Label, MyTaskDeadlineFilter Value)[] DeadlineOptions =>
    [
        (Ui.T("WorkspaceAllDueDates"), MyTaskDeadlineFilter.All),
        (Ui.T("Overdue"), MyTaskDeadlineFilter.Overdue),
        (Ui.T("Today2"), MyTaskDeadlineFilter.Today),
        (Ui.T("Next7Days"), MyTaskDeadlineFilter.Next7Days),
        (Ui.T("WorkspaceNoDueDateWithTime"), MyTaskDeadlineFilter.NoDeadline),
    ];

    private readonly MyTaskService _taskService;
    private readonly IMyTaskBackend? _backend;
    private readonly Func<bool>? _contextValid;
    private readonly long _projectId = CurrentSession.CurrentProjectId;
    private readonly long _userId = CurrentSession.CurrentUserId;
    private readonly ToastNotification? _toast;

    private List<MyTaskItem> _allTasks = new();
    private List<MyTaskItem> _visibleTasks = new();
    private bool _canChangeDeadline;
    private bool _contextInvalidated;
    private string _emptyTitle = string.Empty;
    private string _emptySub = string.Empty;
    private string _stateAction = string.Empty;
    private bool _hasErrorHint;

    /// <summary>Yêu cầu mở Content trên Board khi người dùng chọn một công việc.</summary>
    public event Action<long>? ContentOpenRequested;

    /// <summary>Số công việc chưa hoàn thành để cập nhật badge trên thanh điều hướng.</summary>
    public event Action<int>? ActiveTaskCountChanged;

    /// <summary>Constructor không tham số CHỈ để Visual Studio Designer mở được control. Không dùng khi chạy thật.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public MyTasksControl()
    {
        InitializeComponent();
        _taskService = null!;
        InitFilters();
        WireModernEvents();
    }

    public MyTasksControl(MyTaskService taskService)
    {
        InitializeComponent();
        _taskService = taskService;
        InitFilters();
        WireModernEvents();

        _toast = new ToastNotification();
        Controls.Add(_toast);

        Load += (_, _) =>
        {
            if (!CheckContext()) return;
            ResetHint();
            ReloadTasks();
        };
    }

    public MyTasksControl(IMyTaskBackend backend, Func<bool>? contextValid = null) : this((MyTaskService)null!)
    {
        _backend = backend;
        _contextValid = contextValid;
    }

    private MyTaskItem? SelectedTask =>
        tableView.SelectedItem ?? (listViewTasks.SelectedItems.Count > 0 ? listViewTasks.SelectedItems[0].Tag as MyTaskItem : null);

    private void InitFilters()
    {
        var statusLabels = StatusOptions.Select(o => o.Label).ToArray();
        segStatus.Items.Clear();
        segStatus.Items.AddRange(statusLabels);
        statusBar.SetItems(statusLabels);

        cboDeadline.Items.Clear();
        cboDeadline.Items.AddRange(DeadlineOptions.Select(o => (object)o.Label).ToArray());
        cboDeadline.SelectedIndex = 0;
    }

    private void WireModernEvents()
    {
        searchBox.TextChanged += (_, _) => ApplyFilter();
        statusBar.SelectedIndexChanged += (_, _) =>
        {
            if (segStatus.SelectedIndex != statusBar.SelectedIndex)
                segStatus.SelectedIndex = statusBar.SelectedIndex;
            ApplyFilter();
        };
        segStatus.SelectedIndexChanged += (_, _) =>
        {
            if (statusBar.SelectedIndex != segStatus.SelectedIndex)
                statusBar.SelectedIndex = segStatus.SelectedIndex;
        };

        tableView.SelectionChanged += (_, _) =>
        {
            if (_syncingSelection) return;
            _syncingSelection = true;
            try
            {
                int idx = tableView.SelectedIndex;
                for (int i = 0; i < listViewTasks.Items.Count; i++)
                    listViewTasks.Items[i].Selected = i == idx;
            }
            finally
            {
                _syncingSelection = false;
            }
            ResetHint();
            UpdateEditPanel();
        };

        tableView.RowActivated += (_, _) => OpenSelectedContent();

        btnState.Click += (_, _) =>
        {
            if (_stateAction == "clear_filters")
            {
                ResetAllFilters();
                return;
            }
            ReloadTasks();
        };
    }

    private bool HasActiveFilter =>
        statusBar.SelectedIndex > 0 || cboDeadline.SelectedIndex > 0 || searchBox.QueryText.Length > 0;

    private void ResetAllFilters()
    {
        searchBox.Clear();
        statusBar.SelectedIndex = 0;
        if (cboDeadline.Items.Count > 0) cboDeadline.SelectedIndex = 0;
        ApplyFilter();
    }

    private bool CheckContext()
    {
        if (_contextValid?.Invoke() != false) return true;
        if (!_contextInvalidated)
        {
            _contextInvalidated = true;
            _allTasks.Clear();
            _visibleTasks.Clear();
            listViewTasks.Items.Clear();
            tableView.SetItems(_visibleTasks, null);

            searchBox.Enabled = false;
            statusBar.Enabled = false;
            cboDeadline.Enabled = false;
            btnRefresh.Enabled = false;
            btnOpenContent.Enabled = false;
            nudProgress.Enabled = false;
            foreach (var chip in _quickProgressChips) chip.Enabled = false;
            btnSaveProgress.Enabled = false;
            dtpDeadline.Enabled = false;
            btnSaveDeadline.Enabled = false;

            _emptyTitle = Ui.T("ProjectChanged");
            _emptySub = Ui.T("WorkspaceReopenMyTasksFromTheSidebarTo");
            lblSummary.Text = Ui.T("ProjectChanged");
            lblSummary.ForeColor = UITheme.Neutral600;
            lblSelectedTaskInfo.Text = Ui.T("WorkspaceTheCurrentProjectHasChanged");
            lblSelectedTaskInfo.ForeColor = UITheme.AuthTextSecondary;
            ShowState("context", _emptyTitle, _emptySub, null, string.Empty);
            ActiveTaskCountChanged?.Invoke(0);
            RequestLayout();
        }
        return false;
    }

    // ==========================================================
    // Tải & lọc dữ liệu
    // ==========================================================
    private void ReloadTasks()
    {
        if ((_taskService is null && _backend is null) || !CheckContext()) return;

        long? previousSelectedId = SelectedTask?.ContentId;

        try
        {
            if (_backend is not null)
                _canChangeDeadline = _backend.CanChangeDeadline(_projectId);
            else if (_taskService is not null)
                _canChangeDeadline = _taskService.CanChangeDeadline(_projectId, _userId);
            if (!CheckContext()) return;

            if (_backend is not null)
                _allTasks = _backend.GetMyTasks(_projectId);
            else if (_taskService is not null)
                _allTasks = _taskService.GetMyTasks(_projectId, _userId);
            if (!CheckContext()) return;

            ApplyFilter(previousSelectedId);
            ResetHint();
        }
        catch (Exception error) when (error is ContentValidationException or UnauthorizedWorkflowActionException or InvalidOperationException)
        {
            if (!CheckContext()) return;
            _allTasks.Clear();
            _visibleTasks.Clear();
            SyncHiddenListView(null);
            tableView.SetItems(_visibleTasks, null);

            _emptyTitle = Ui.T("CouldNotLoadTasks");
            _emptySub = string.IsNullOrWhiteSpace(Ui.Error(error)) ? Ui.T("WorkspaceChooseRetryOrRefreshToReloadThe") : Ui.Error(error);
            lblSummary.Text = Ui.T("DataUnavailable2");
            lblSummary.ForeColor = UITheme.Neutral600;
            ShowError(Ui.Error(error));
            ShowState("error", _emptyTitle, _emptySub, Ui.T("Retry"), "retry");
            UpdateEditPanel();
            RequestLayout();
        }
    }

    private void ApplyFilter(long? preferredContentId = null)
    {
        if (_contextInvalidated) return;

        long? selectedContentId = preferredContentId ?? SelectedTask?.ContentId;

        var filter = new MyTaskFilter
        {
            Status = StatusOptions[Math.Clamp(statusBar.SelectedIndex, 0, StatusOptions.Length - 1)].Value,
            Deadline = DeadlineOptions[Math.Clamp(cboDeadline.SelectedIndex, 0, DeadlineOptions.Length - 1)].Value,
        };

        List<MyTaskItem> filtered = MyTaskService.ApplyFilter(_allTasks, filter, DateTime.Today);
        string query = searchBox.QueryText;
        if (query.Length > 0)
        {
            filtered = filtered
                .Where(t =>
                    (t.ContentCode?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (t.ContentTitle?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (t.AssignedByName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }

        _visibleTasks = filtered;

        _syncingSelection = true;
        try
        {
            tableView.SetItems(_visibleTasks, selectedContentId);
            SyncHiddenListView(tableView.SelectedItem?.ContentId);
        }
        finally
        {
            _syncingSelection = false;
        }

        int overdue = _allTasks.Count(t => t.IsOverdue);
        lblSummary.Text = overdue > 0
            ? string.Format(Ui.T("WorkspaceShowingTasksOverdue"), _visibleTasks.Count, _allTasks.Count, overdue)
            : string.Format(Ui.T("WorkspaceShowingTasks"), _visibleTasks.Count, _allTasks.Count);
        lblSummary.ForeColor = overdue > 0 ? UITheme.OverdueText : UITheme.Neutral600;
        ActiveTaskCountChanged?.Invoke(_allTasks.Count(t => t.Status != AssignmentStatus.Completed));

        if (_visibleTasks.Count > 0)
        {
            _emptyTitle = string.Empty;
            _emptySub = string.Empty;
            ShowState(null, string.Empty, string.Empty, null, string.Empty);
        }
        else if (_allTasks.Count == 0)
        {
            _emptyTitle = Ui.T("NoTasksYet");
            _emptySub = Ui.T("WorkspaceTasksAppearHereWhenTheOwnerOr");
            ShowState("empty", _emptyTitle, _emptySub, Ui.T("Refresh"), "retry");
        }
        else
        {
            _emptyTitle = Ui.T("NoTasksMatchYourFilters");
            _emptySub = Ui.T("WorkspaceTryAnotherKeywordOrResetTheStatus");
            ShowState("empty_filter", _emptyTitle, _emptySub, HasActiveFilter ? Ui.T("ClearFilters2") : Ui.T("Refresh"),
                HasActiveFilter ? "clear_filters" : "retry");
        }

        UpdateEditPanel();
        RequestLayout();
    }

    private void SyncHiddenListView(long? selectedContentId)
    {
        listViewTasks.BeginUpdate();
        listViewTasks.Items.Clear();
        foreach (var task in _visibleTasks)
        {
            var item = new ListViewItem(task.ContentCode) { Tag = task };
            item.SubItems.Add(task.ContentTitle);
            item.SubItems.Add(GetStatusLabel(task.Status));
            item.SubItems.Add(GetPriorityLabel(task.Priority));
            item.SubItems.Add(FormatDeadline(task));
            item.SubItems.Add($"{task.ProgressPercent}%");
            item.SubItems.Add(FormatTeam(task));
            item.SubItems.Add(task.AssignedByName ?? "—");
            if (selectedContentId.HasValue && selectedContentId.Value == task.ContentId)
                item.Selected = true;
            listViewTasks.Items.Add(item);
        }
        listViewTasks.EndUpdate();
    }

    private void ShowState(string? mode, string title, string sub, string? buttonText, string action)
    {
        _stateAction = action;
        lblStateTitle.Text = title;
        lblStateSub.Text = sub;
        btnState.Visible = buttonText is not null;
        if (buttonText is not null) btnState.Text = buttonText;
        pnlState.Visible = mode is not null;
        pnlEmpty.Visible = mode is not null;
        tableView.Visible = mode is null;
        if (pnlState.Visible) ArrangeState();
    }

    /// <summary>Đồng bộ khu vực sửa Progress/Deadline và nút Mở Content theo dòng đang chọn + quyền của User.</summary>
    private void UpdateEditPanel()
    {
        MyTaskItem? task = !pnlState.Visible ? SelectedTask : null;
        bool hasTask = task != null && !_contextInvalidated;

        btnOpenContent.Enabled = hasTask;
        nudProgress.Enabled = hasTask;
        foreach (var chip in _quickProgressChips)
            chip.Enabled = hasTask;
        btnSaveProgress.Enabled = hasTask;
        dtpDeadline.Enabled = hasTask && _canChangeDeadline;
        btnSaveDeadline.Enabled = hasTask && _canChangeDeadline;

        if (!hasTask || task is null)
        {
            if (!_contextInvalidated)
            {
                lblSelectedTaskInfo.Text = Ui.T("WorkspaceSelectATaskInTheTableAbove");
                lblSelectedTaskInfo.ForeColor = UITheme.AuthTextSecondary;
            }
            SyncQuickProgressChips();
            return;
        }

        if (!CheckContext()) return;

        string code = string.IsNullOrWhiteSpace(task.ContentCode) ? $"#{task.ContentId}" : task.ContentCode;
        lblSelectedTaskInfo.Text = string.Format(Ui.T("WorkspaceSelectedTask"), code, task.ContentTitle);
        lblSelectedTaskInfo.ForeColor = UITheme.AuthTextPrimary;

        nudProgress.Value = Math.Clamp(task.ProgressPercent, 0, 100);
        SyncQuickProgressChips();

        if (task.Deadline.HasValue)
        {
            dtpDeadline.Value = task.Deadline.Value.Date;
            dtpDeadline.Checked = true;
        }
        else
        {
            dtpDeadline.Value = DateTime.Today;
            dtpDeadline.Checked = false;
        }
        deadlineDateSurface.Invalidate();
    }

    private void SyncQuickProgressChips()
    {
        int current = nudProgress.Enabled ? (int)nudProgress.Value : -1;
        int[] presets = [0, 25, 50, 75, 100];
        for (int i = 0; i < _quickProgressChips.Count && i < presets.Length; i++)
        {
            _quickProgressChips[i].Active = nudProgress.Enabled && current == presets[i];
        }
    }

    // ==========================================================
    // Gợi ý / báo lỗi và Toast thành công
    // ==========================================================
    private string DefaultHint => _canChangeDeadline
        ? Ui.T("WorkspaceYouCanUpdateProgressAndChangeThe")
        : Ui.T("WorkspaceOnlyTheOwnerOrAManagerCan");

    private void ShowHint(string text, Color color, bool isError = false)
    {
        _hasErrorHint = isError;
        lblHint.Text = text;
        lblHint.ForeColor = color;
        lblHint.Font = isError ? UITheme.FontAuthLabel : UITheme.FontAuthError;
        RequestLayout();
    }

    private void ShowError(string message) => ShowHint(message, UITheme.Danger, isError: true);

    private void ResetHint()
    {
        if (!_hasErrorHint && string.Equals(lblHint.Text, DefaultHint, StringComparison.Ordinal))
            return;
        ShowHint(DefaultHint, UITheme.AuthTextSecondary, isError: false);
    }

    private void ShowSuccess(string message)
    {
        ResetHint();
        _toast?.ShowToast(this, message);
    }

    // ==========================================================
    // Sự kiện
    // ==========================================================
    private void cboDeadline_SelectedIndexChanged(object? sender, EventArgs e) => ApplyFilter();

    private void btnRefresh_Click(object? sender, EventArgs e) => ReloadTasks();

    private void listViewTasks_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_syncingSelection) return;
        _syncingSelection = true;
        try
        {
            int idx = listViewTasks.SelectedIndices.Count > 0 ? listViewTasks.SelectedIndices[0] : -1;
            tableView.SelectByIndex(idx, notify: false);
        }
        finally
        {
            _syncingSelection = false;
        }
        ResetHint();
        UpdateEditPanel();
    }

    private void btnOpenContent_Click(object? sender, EventArgs e) => OpenSelectedContent();

    private void nudProgress_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.Handled = e.SuppressKeyPress = true;
        btnSaveProgress_Click(sender, EventArgs.Empty);
    }

    private void btnSaveProgress_Click(object? sender, EventArgs e)
    {
        var task = SelectedTask;
        if (task is null || !CheckContext()) return;

        int percent = (int)nudProgress.Value;
        bool wasOverdue = task.IsOverdue;
        int daysLate = TaskRules.DaysLate(task.Deadline, DateTime.Today);

        try
        {
            var updated = _backend?.UpdateProgress(task.ContentId, percent) ?? _taskService.UpdateProgress(task.ContentId, percent, _userId);
            if (!CheckContext()) return;
            ReloadTasks();

            ShowSuccess(updated.Status == AssignmentStatus.Completed && wasOverdue
                ? string.Format(Ui.T("WorkspaceCompletedDaysLate"), daysLate)
                : string.Format(Ui.T("WorkspaceProgressUpdatedTo"), percent, GetStatusLabel(updated.Status)));
        }
        catch (ContentValidationException ex)
        {
            if (CheckContext()) ShowError(Ui.Error(ex));
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            if (CheckContext()) ShowError(Ui.Error(ex));
        }
        catch (InvalidOperationException ex)
        {
            if (CheckContext()) ShowError(Ui.Error(ex));
        }
    }

    private void btnSaveDeadline_Click(object? sender, EventArgs e)
    {
        var task = SelectedTask;
        if (task is null || !CheckContext()) return;

        DateTime? newDeadline = dtpDeadline.Checked ? dtpDeadline.Value.Date : null;

        try
        {
            var updated = _backend?.ChangeDeadline(task.ContentId, task.AssigneeUserId, newDeadline)
                          ?? _taskService.ChangeDeadline(task.ContentId, task.AssigneeUserId, newDeadline, _userId);
            if (!CheckContext()) return;
            ReloadTasks();

            ShowSuccess(updated.Deadline.HasValue
                ? string.Format(Ui.T("WorkspaceDueDateChangedTo"), updated.Deadline.Value.ToString(Ui.DatePattern))
                : Ui.T("WorkspaceDueDateCleared"));
        }
        catch (ContentValidationException ex)
        {
            if (CheckContext()) ShowError(Ui.Error(ex));
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            if (CheckContext()) ShowError(Ui.Error(ex));
        }
        catch (InvalidOperationException ex)
        {
            if (CheckContext()) ShowError(Ui.Error(ex));
        }
    }

    private void OpenSelectedContent()
    {
        var task = SelectedTask;
        if (task is null || !CheckContext()) return;

        ContentOpenRequested?.Invoke(task.ContentId);
    }

    // ==========================================================
    // Định dạng hiển thị
    // ==========================================================
    private static string GetStatusLabel(AssignmentStatus status) => status switch
    {
        AssignmentStatus.Assigned => Ui.T("Assigned"),
        AssignmentStatus.InProgress => Ui.T("InProgress2"),
        AssignmentStatus.Completed => Ui.T("Completed"),
        _ => Ui.T("Cancelled"),
    };

    private static string GetPriorityLabel(Priority priority) => priority switch
    {
        Priority.Urgent => Ui.T("Urgent"),
        Priority.High => Ui.T("High"),
        Priority.Medium => Ui.T("Medium"),
        _ => Ui.T("Low"),
    };

    private static string FormatTeam(MyTaskItem task) =>
        task.TeamTotal > 1 ? $"{task.TeamDone}/{task.TeamTotal}" : "—";

    private static string FormatDeadline(MyTaskItem task)
    {
        if (!task.Deadline.HasValue) return "—";

        string date = task.Deadline.Value.ToString(Ui.DatePattern);
        if (task.IsOverdue)
            return string.Format(Ui.T("MyTasksControl_DaysOverdue"), date, (DateTime.Today - task.Deadline.Value.Date).Days);
        if (task.Deadline.Value.Date == DateTime.Today && task.Status != AssignmentStatus.Completed)
            return string.Format(Ui.T("MyTasksControl_Today"), date);
        return date;
    }
}
