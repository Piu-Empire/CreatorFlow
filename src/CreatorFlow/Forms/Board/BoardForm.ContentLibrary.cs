using CreatorFlow.ApiClients;
using CreatorFlow.Contracts.Board;
using CreatorFlow.Controls;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Models;
using CreatorFlow.Services;
using CreatorFlow.Services.Exceptions;

namespace CreatorFlow.Forms.Board;

public partial class BoardForm
{
    /// <summary>Mở Content được chọn từ My Tasks trên Board hiện hành.</summary>
    private async void OpenMyTaskContent(long contentId)
    {
        if (!HasProjectContext || !CanLeaveProjectPage()) return;

        if (_projects is null)
        {
            CloseProjectPage();
            _sidebarControl.SetActiveMenu("Board");
            ReloadBoard();
            OpenContentById(contentId);
            return;
        }

        if (_detailBackend is null)
        {
            _toast.ShowToast(this, Ui.T("ContentDetailsUnavailable"));
            return;
        }

        long projectId = CurrentSession.CurrentProjectId;
        long projectGeneration = _projects.Context.Generation;
        long authGeneration = _auth?.Session.Generation ?? 0;
        Control? sourcePage = _projectPage;
        bool IsCurrentPage() => !IsDisposed && sourcePage is not null &&
            ReferenceEquals(_projectPage, sourcePage) && HasProjectContext &&
            CurrentSession.CurrentProjectId == projectId &&
            projectGeneration == _projects.Context.Generation &&
            authGeneration == (_auth?.Session.Generation ?? 0);

        // My Tasks có thể mở trước khi Board kết thúc tải; nạp cache thư viện nếu card chưa có.
        if (_allCards.All(card => card.ContentId != contentId) && _boardBackend is not null)
        {
            try
            {
                List<ContentBoardCard> cards = await _boardBackend.GetProjectContentsAsync(projectId, _authLifetime.Token);
                if (!IsCurrentPage()) return;
                _allCards = cards;
            }
            catch (OperationCanceledException) when (_authLifetime.IsCancellationRequested || IsDisposed) { return; }
            catch (Exception error) when (error is ContentValidationException or UnauthorizedWorkflowActionException or
                                           InvalidOperationException or ApiException or ApiBusinessException)
            {
                if (IsCurrentPage()) _toast.ShowToast(this, Ui.T("CouldNotLoadContent") + Ui.Error(error));
                return;
            }
        }

        if (!IsCurrentPage()) return;
        OpenContentLibraryDetail(contentId);
    }

    private async Task OpenContentLibraryAsync()
    {
        if (!HasProjectContext || !CanLeaveProjectPage()) return;
        if (_projects is not null && !await ValidateProjectAsync()) return;
        if (!HasProjectContext) return;

        long projectId = CurrentSession.CurrentProjectId;
        long projectGeneration = _projects?.Context.Generation ?? 0;
        long? authGeneration = _auth?.Session.Generation;
        var page = new ContentLibraryControl(CurrentSession.CurrentProjectName)
        {
            Dock = DockStyle.Fill,
        };
        page.OpenContentRequested += OpenContentLibraryDetail;
        ShowProjectPage(page, "Kho Content");
        _sidebarControl.SetActiveMenu("Kho Content");

        bool IsCurrentPage() => !IsDisposed && !page.IsDisposed && ReferenceEquals(_projectPage, page) &&
            CurrentSession.CurrentProjectId == projectId &&
            (_projects is null || projectGeneration == _projects.Context.Generation) &&
            authGeneration == _auth?.Session.Generation;

        int queryGeneration = 0;
        async void LoadQuery(ContentLibraryQuery query)
        {
            if (_boardBackend is null) return;
            int currentGeneration = ++queryGeneration;
            try
            {
                List<ContentBoardCard> cards = await _boardBackend.GetProjectContentsAsync(projectId, query, _authLifetime.Token);
                if (!IsCurrentPage() || currentGeneration != queryGeneration) return;
                page.SetFilteredContents(cards);
            }
            catch (OperationCanceledException) when (_authLifetime.IsCancellationRequested || IsDisposed) { }
            catch (Exception error) when (error is ContentValidationException or UnauthorizedWorkflowActionException or
                                           InvalidOperationException or ApiException or ApiBusinessException)
            {
                if (IsCurrentPage() && currentGeneration == queryGeneration)
                    _toast.ShowToast(this, Ui.T("CouldNotFilterContent") + Ui.Error(error));
            }
        }
        page.QueryRequested += LoadQuery;
        page.RefreshRequested += async afterCreate =>
        {
            if (!IsCurrentPage() || (_projects is not null && _boardBackend is null)) return;
            int request = ++queryGeneration;
            try
            {
                var updated = _projects is null
                    ? _boardRepository.GetBoardCards(projectId)
                    : await _boardBackend!.GetProjectContentsAsync(projectId, _authLifetime.Token);
                if (!IsCurrentPage() || request != queryGeneration) return;
                _allCards = updated;
                page.SetContentsPreservingFilters(updated);
                if (_projects is not null) page.RequestCurrentFilter();
            }
            catch (OperationCanceledException) when (!IsCurrentPage() || _authLifetime.IsCancellationRequested) { }
            catch (Exception error) when (error is ContentValidationException or UnauthorizedWorkflowActionException
                or InvalidOperationException or ApiException or ApiBusinessException)
            {
                if (IsCurrentPage() && request == queryGeneration)
                    _toast.ShowToast(this, Ui.T(afterCreate ? "CreatedRefreshError" : "RefreshError"));
            }
        };

        if (_projects is null)
        {
            try
            {
                _allCards = _boardRepository.GetBoardCards(projectId);
                if (IsCurrentPage()) page.SetContents(_allCards);
            }
            catch (Exception error) when (error is InvalidOperationException or ArgumentException)
            {
                if (IsCurrentPage()) page.SetLoadError(Ui.Error(error));
            }
            return;
        }

        if (_boardBackend is null)
        {
            page.SetLoadError(Ui.T("ContentLibraryIsOffline"));
            return;
        }

        try
        {
            List<CreatorFlow.Models.ContentBoardCard> cards = await _boardBackend.GetProjectContentsAsync(projectId, _authLifetime.Token);
            if (!IsCurrentPage() || queryGeneration != 0) return;
            _allCards = cards;
            page.SetContents(cards);
        }
        catch (OperationCanceledException) when (_authLifetime.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ContentValidationException or UnauthorizedWorkflowActionException or InvalidOperationException or ApiException or ApiBusinessException)
        {
            if (IsCurrentPage()) page.SetLoadError(Ui.Error(error));
        }
    }

    private void OpenContentLibraryDetail(long contentId)
    {
        if (!HasProjectContext) return;
        if (_projects is not null && _detailBackend is null)
        {
            _toast.ShowToast(this, Ui.T("ContentDetailsUnavailable"));
            return;
        }

        ContentBoardCard? card = _allCards.FirstOrDefault(item => item.ContentId == contentId);
        if (card is null)
        {
            _toast.ShowToast(this, Ui.T("ContentNotFoundInThisProject"));
            return;
        }
        if (_contentDetailPanel.HasUnsavedChanges && !_contentDetailPanel.Clear()) return;

        // Mở từ Kho nội dung: giữ nguyên trang và mở drawer ngay bên phải, không chuyển về Bảng sản xuất.
        if (_projectPage is not ContentLibraryControl)
        {
            CloseProjectPage();
            CloseProfile();
            CloseAdmin();
            CloseReports();
            CloseAdminPlans();
            CloseAdminStatistics();
            CloseCalendar();
            CloseDashboard();
            _pnlBoardArea.Visible = true;
            _modulePageHeader.Visible = true;
            _flowColumns.Visible = true;
            if (_pnlBoardArea.Controls["serverProjectState"] is Label serverState) serverState.Visible = false;
            _topHeaderControl.SetAuthenticatedPage(TopHeaderControl.BoardPageTitle);
            _sidebarControl.SetActiveMenu("Board");

            if (_projects is not null)
            {
                foreach (KanbanColumnControl column in _columns.Values) column.SourceAvailable = true;
                _modulePageHeader.SetContentCreationEnabled(CanCreateContentViaApi);
                ApplyFilters(); // Archived Content stays out of Kanban columns but remains openable from the library.
            }
            else
            {
                ReloadBoard();
                card = _allCards.FirstOrDefault(item => item.ContentId == contentId);
                if (card is null)
                {
                    _toast.ShowToast(this, Ui.T("ContentNotFoundInThisProject"));
                    return;
                }
            }
        }

        if (_selectedCardControl is not null && !_selectedCardControl.IsDisposed)
            _selectedCardControl.IsSelected = false;
        _selectedCardControl = FindCardControl(contentId);
        if (_selectedCardControl is not null) _selectedCardControl.IsSelected = true;
        _selectedContentId = contentId;
        if (!_pnlDrawerHost.Visible) _contentDetailPanel.ShowLoadingState();
        ShowDetailDrawer(() => _contentDetailPanel.LoadContent(card));
    }

    private void OnContentDetailChanged()
    {
        if (_projectPage is ContentLibraryControl libraryPage)
        {
            _ = RefreshContentLibraryAfterChangeAsync(libraryPage);
        }
        else if (_calendar is not null && _projects is not null)
        {
            _ = LoadServerBoardAsync();
        }
        else
        {
            if (_projects is not null) _reopenContentId = _selectedContentId;
            ReloadBoard();
        }
        _toast.ShowToast(this, Ui.T("Saved"));
    }

    private async Task RefreshContentLibraryAfterChangeAsync(ContentLibraryControl page)
    {
        if (IsDisposed || page.IsDisposed) return;
        if (_projects is null)
        {
            try
            {
                _allCards = _boardRepository.GetBoardCards(CurrentSession.CurrentProjectId);
            }
            catch (Exception error) when (error is InvalidOperationException or ArgumentException)
            {
                if (!IsDisposed) _toast.ShowToast(this, Ui.T("CouldNotRefreshContentLibrary") + Ui.Error(error));
                return;
            }
            if (!IsDisposed && ReferenceEquals(_projectPage, page)) ApplyContentLibraryRefresh(page);
            return;
        }
        if (_boardBackend is null) return;

        long projectId = CurrentSession.CurrentProjectId;
        long generation = _projects.Context.Generation;
        long? authGeneration = _auth?.Session.Generation;
        try
        {
            List<ContentBoardCard> cards = await _boardBackend.GetProjectContentsAsync(projectId, _authLifetime.Token);
            if (IsDisposed || page.IsDisposed || !ReferenceEquals(_projectPage, page) ||
                _projects.Context.Generation != generation || _auth?.Session.Generation != authGeneration ||
                CurrentSession.CurrentProjectId != projectId) return;
            _allCards = cards;
            ApplyContentLibraryRefresh(page);
        }
        catch (OperationCanceledException) when (_authLifetime.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ContentValidationException or UnauthorizedWorkflowActionException or
                                       InvalidOperationException or ApiException or ApiBusinessException)
        {
            if (!IsDisposed) _toast.ShowToast(this, Ui.T("CouldNotRefreshContentLibrary") + Ui.Error(error));
        }
    }

    private void ApplyContentLibraryRefresh(ContentLibraryControl page)
    {
        page.SetContentsPreservingFilters(_allCards);
        _selectedCardControl = null;
        if (_selectedContentId is long contentId && !_contentDetailPanel.HasUnsavedChanges)
        {
            ContentBoardCard? card = _allCards.FirstOrDefault(item => item.ContentId == contentId);
            if (card is not null) _contentDetailPanel.LoadContent(card);
        }
    }
}
