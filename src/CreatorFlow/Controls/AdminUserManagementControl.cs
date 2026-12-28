using CreatorFlow.Contracts.Admin;
using CreatorFlow.Controls.Admin;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>Màn hình quản trị người dùng theo chuẩn Monochrome Editorial.</summary>
public class AdminUserManagementControl : UserControl
{
    private const int PageSize = 20;
    private const int ActionColumn = 7;

    private readonly AuthApiFacade _auth;
    private readonly ToastNotification? _toast;
    private readonly CancellationTokenSource _lifetime = new();
    private static readonly string[] StatusCodes = ["ACTIVE", "LOCKED", "DISABLED"];

    private readonly Label _title = new();
    private readonly AdminTagLabel _tag = new();
    private readonly Label _desc = new();
    private readonly AdminSearchField _search = new();
    private readonly SegmentedControl _segStatus = new();
    private readonly SettingsActionButton _btnRefresh = new();
    private readonly AdminCardPanel _card = new();
    private readonly AdminTable _table;
    private readonly AdminStatePanel _state = new();
    private readonly AdminFooterPanel _footer = new();
    private readonly Label _summaryLabel = new();
    private readonly SettingsActionButton _btnPrev = new();
    private readonly SettingsActionButton _btnNext = new();
    private readonly Label _pageLabel = new();

    private List<AdminUserSummaryResponse> _rows = new();
    private int _totalCount;
    private int _page;
    private bool _busy;
    private string _stateAction = string.Empty;

    private bool _arranging;
    private bool _pendingLayout;
    private bool _scrollSyncScheduled;
    private int _layoutRetryBudget;

    public AdminUserManagementControl(AuthApiFacade auth, ToastNotification? toast = null)
    {
        _auth = auth;
        _toast = toast;

        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SuspendLayout();
        Dock = DockStyle.Fill;
        BackColor = UITheme.Neutral50;
        Font = UITheme.FontAuthBody;
        Padding = Padding.Empty;
        AutoScroll = true;
        DoubleBuffered = true;
        Name = "AdminUserManagementControl";
        Size = new Size(1600, 900);

        _title.Text = Ui.T("UserManagement");
        _title.AutoSize = false;
        _title.Font = UITheme.FontAuthTitle;
        _title.ForeColor = UITheme.AuthTextPrimary;
        _title.BackColor = UITheme.Neutral50;
        _title.UseMnemonic = false;

        _tag.Text = Ui.T("SystemAdmin");
        _tag.BackColor = UITheme.Neutral50;

        _desc.Text = Ui.T("FindLockAndUnlockUserAccounts");
        _desc.AutoSize = false;
        _desc.Font = UITheme.FontAuthBody;
        _desc.ForeColor = UITheme.AuthTextSecondary;
        _desc.BackColor = UITheme.Neutral50;
        _desc.UseMnemonic = false;

        _search.BackColor = UITheme.Neutral50;
        _search.PlaceholderText = Ui.T("SearchByEmailOrName");
        _search.InputAccessibleName = Ui.T("SearchByEmailOrName");
        _search.SearchSubmitted += (_, _) => { _page = 0; _ = LoadUsersAsync(); };

        _segStatus.Height = 40;
        _segStatus.Items.Clear();
        _segStatus.Items.Add(Ui.T("All"));
        _segStatus.Items.AddRange(StatusCodes.Select(Ui.AdminStatus));
        _segStatus.Width = _segStatus.MeasureTotalWidth();
        _segStatus.SelectedIndexChanged += (_, _) => { _page = 0; _ = LoadUsersAsync(); };

        _btnRefresh.Text = Ui.T("Refresh");
        _btnRefresh.Kind = SettingsButtonKind.Secondary;
        _btnRefresh.Height = 40;
        _btnRefresh.Click += (_, _) => _ = LoadUsersAsync();

        _table = new AdminTable(Ui.T("UserManagement"));
        _table.SetColumns(
        [
            new AdminTableColumn("ID", 7),
            new AdminTableColumn(Ui.T("DisplayNameHeading"), 18),
            new AdminTableColumn("EMAIL", 23),
            new AdminTableColumn(Ui.T("RoleHeading"), 11),
            new AdminTableColumn(Ui.T("StatusHeading"), 12),
            new AdminTableColumn(Ui.T("JOINED"), 15),
            new AdminTableColumn(Ui.T("LASTSIGNIN"), 15),
            new AdminTableColumn(Ui.T("ActionsHeading"), 11),
        ]);
        _table.CellClicked += (row, col) =>
        {
            if (col == ActionColumn) _ = OnActionAsync(row);
        };

        _state.ActionClicked += (_, _) =>
        {
            if (_stateAction == "retry") _ = LoadUsersAsync();
            else if (_stateAction == "clear")
            {
                _search.Clear();
                _segStatus.SelectedIndex = 0;
                _page = 0;
                _ = LoadUsersAsync();
            }
        };

        _summaryLabel.AutoSize = false;
        _summaryLabel.AutoEllipsis = true;
        _summaryLabel.Font = UITheme.FontAuthBody;
        _summaryLabel.ForeColor = UITheme.Neutral600;
        _summaryLabel.BackColor = UITheme.Neutral50;
        _summaryLabel.UseMnemonic = false;

        _btnPrev.Text = Ui.T("Previous");
        _btnPrev.Kind = SettingsButtonKind.Secondary;
        _btnPrev.Height = 32;
        _btnPrev.Click += (_, _) => { if (_page > 0) { _page--; _ = LoadUsersAsync(); } };

        _pageLabel.AutoSize = false;
        _pageLabel.Font = UITheme.FontAuthBodySemibold;
        _pageLabel.ForeColor = UITheme.AuthTextPrimary;
        _pageLabel.BackColor = UITheme.Neutral50;
        _pageLabel.TextAlign = ContentAlignment.MiddleCenter;
        _pageLabel.UseMnemonic = false;

        _btnNext.Text = Ui.T("Next");
        _btnNext.Kind = SettingsButtonKind.Secondary;
        _btnNext.Height = 32;
        _btnNext.Click += (_, _) => { _page++; _ = LoadUsersAsync(); };

        _card.Controls.Add(_table);
        _card.Controls.Add(_state);
        _card.Controls.Add(_footer);
        _footer.Controls.Add(_summaryLabel);
        _footer.Controls.Add(_btnPrev);
        _footer.Controls.Add(_pageLabel);
        _footer.Controls.Add(_btnNext);

        Controls.Add(_title);
        Controls.Add(_tag);
        Controls.Add(_desc);
        Controls.Add(_search);
        Controls.Add(_segStatus);
        Controls.Add(_btnRefresh);
        Controls.Add(_card);

        ResumeLayout(true);

        SizeChanged += (_, _) => RequestLayout();
        HandleCreated += (_, _) => RequestLayout();
        VisibleChanged += (_, _) => { if (Visible) RequestLayout(); };
        DpiChangedAfterParent += (_, _) => RequestLayout();
        _state.Resize += (_, _) => { if (_state.Visible) _state.ArrangeNow(); };
    }

    // ---------- Layout ----------

    private int S(int value) => AdminLayout.S(this, value);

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
            int marginTop = S(14);
            int marginBottom = S(28);
            Rectangle area = AdminLayout.ContentBounds(this, 0, AutoScrollPosition.Y);
            int left = area.Left;
            int contentW = Math.Max(S(280), Math.Min(S(1440), ClientSize.Width - S(32) * 2));
            int y = marginTop;

            int scrollY = AutoScrollPosition.Y;

            int titleH = Math.Max(S(36), AdminLayout.MeasureLine(_title.Text, _title.Font));
            _title.SetBounds(left, y + scrollY, contentW, titleH);
            int titleW = Math.Min(contentW, AdminLayout.MeasureTextWidth(_title.Text, _title.Font) + S(8));
            int tagW = _tag.PreferredWidth;
            int tagH = _tag.PreferredHeight;
            _tag.SetBounds(left + titleW + S(12), y + scrollY + (titleH - tagH) / 2, tagW, tagH);
            y += titleH + S(2);

            int descH = Math.Max(S(20), AdminLayout.MeasureWrapped(_desc.Text, _desc.Font, contentW));
            _desc.SetBounds(left, y + scrollY, contentW, descH);
            y += descH + S(14);

            int toolbarH = ArrangeToolbar(left, y, contentW, scrollY);
            y += toolbarH + S(16);

            int availableH = ClientSize.Height - y - marginBottom;
            int cardH = Math.Max(S(420), availableH);
            _card.SetBounds(left, y + scrollY, contentW, cardH);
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
        int controlH = S(40);
        int gap = S(10);
        int refreshW = Math.Max(S(112), _btnRefresh.PreferredWidth);
        int segW = Math.Min(Math.Max(S(120), _segStatus.MeasureTotalWidth()), contentW);
        int searchMin = S(220);
        int searchPref = S(360);

        if (contentW >= searchMin + gap + segW + gap + refreshW)
        {
            int rightX = left + contentW;
            int refreshX = rightX - refreshW;
            int segX = refreshX - gap - segW;
            int searchW = Math.Clamp(segX - gap - left, searchMin, searchPref);
            _search.SetBounds(left, top + scrollY, searchW, controlH);
            _segStatus.SetBounds(segX, top + scrollY, segW, controlH);
            _btnRefresh.SetBounds(refreshX, top + scrollY, refreshW, controlH);
            return controlH;
        }

        _search.SetBounds(left, top + scrollY, contentW, controlH);
        int row2Y = top + controlH + gap;
        if (segW + gap + refreshW <= contentW)
        {
            int rightX = left + contentW;
            _btnRefresh.SetBounds(rightX - refreshW, row2Y + scrollY, refreshW, controlH);
            _segStatus.SetBounds(rightX - refreshW - gap - segW, row2Y + scrollY, segW, controlH);
            return controlH * 2 + gap;
        }

        _segStatus.SetBounds(left, row2Y + scrollY, contentW, controlH);
        int row3Y = row2Y + controlH + gap;
        _btnRefresh.SetBounds(left + contentW - refreshW, row3Y + scrollY, refreshW, controlH);
        return controlH * 3 + gap * 2;
    }

    private void ArrangeCard(int cardW, int cardH)
    {
        int padX = S(20);
        int footerH = S(48);
        int footerTop = cardH - 1 - footerH;
        int bodyH = Math.Max(1, footerTop - 1);
        int innerW = Math.Max(1, cardW - 2);

        _table.SetBounds(1, 1, innerW, bodyH);
        _state.SetBounds(1, 1, innerW, bodyH);
        _footer.SetBounds(1, footerTop, innerW, footerH);
        _card.ClipChildren();
        if (_state.Visible) _state.ArrangeNow();

        int btnH = S(32);
        int btnY = (footerH - btnH) / 2;
        int nextW = Math.Max(S(84), _btnNext.PreferredWidth);
        int prevW = Math.Max(S(84), _btnPrev.PreferredWidth);
        int pageW = Math.Max(S(92), AdminLayout.MeasureTextWidth(_pageLabel.Text, _pageLabel.Font) + S(16));
        int right = innerW - padX;

        _btnNext.SetBounds(right - nextW, btnY, nextW, btnH);
        _pageLabel.SetBounds(right - nextW - S(8) - pageW, (footerH - S(24)) / 2, pageW, S(24));
        _btnPrev.SetBounds(right - nextW - S(8) - pageW - S(8) - prevW, btnY, prevW, btnH);

        int summaryX = padX;
        int summaryRight = right - nextW - S(8) - pageW - S(8) - prevW - S(16);
        int summaryW = Math.Max(0, summaryRight - summaryX);
        _summaryLabel.SetBounds(summaryX, (footerH - S(24)) / 2, summaryW, S(24));
    }

    // ---------- Dữ liệu ----------

    /// <summary>Tải trang danh sách hiện tại từ API, trả về true khi thành công.</summary>
    public async Task<bool> LoadUsersAsync()
    {
        if (_busy) return false;
        _busy = true;
        SetLoading(true);
        bool hasRows = _rows.Count > 0;
        if (!hasRows)
        {
            _table.Visible = false;
            _stateAction = string.Empty;
            _state.ShowState(Ui.T("Loading"), Ui.T("PleaseWait"), null);
        }
        try
        {
            AdminUsersResult result = await _auth.GetAdminUsersAsync(
                string.IsNullOrWhiteSpace(_search.QueryText) ? null : _search.QueryText,
                SelectedStatus(), PageSize, _page * PageSize, _lifetime.Token);
            if (IsDisposed || _lifetime.IsCancellationRequested) return false;
            if (!result.Succeeded || result.Response is null)
            {
                if (hasRows)
                {
                    Notify(Ui.T("UnableToLoadData"), result.ErrorMessage ?? Ui.T("CheckYourConnectionAndTryAgain"), warning: true);
                }
                else
                {
                    _table.Visible = false;
                    _stateAction = "retry";
                    _state.ShowState(Ui.T("UnableToLoadData"),
                        result.ErrorMessage ?? Ui.T("CheckYourConnectionAndTryAgain"), Ui.T("Retry"), danger: true);
                }
                return false;
            }

            _rows = [.. result.Response.Items];
            _totalCount = result.Response.TotalCount;
            if (_rows.Count == 0)
            {
                _table.SetRows([]);
                _table.Visible = false;
                _stateAction = "clear";
                _state.ShowState(Ui.T("NoAccountsYet"), Ui.T("TryAnotherKeywordOrStatus"), Ui.T("ClearFilters2"));
                RenderPager();
                return true;
            }

            RenderRows();
            _table.Visible = true;
            _state.Visible = false;
            RenderPager();
            return true;
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { return false; }
        finally { if (!IsDisposed) { _busy = false; SetLoading(false); } }
    }

    private string? SelectedStatus() =>
        _segStatus.SelectedIndex <= 0 ? null : StatusCodes[_segStatus.SelectedIndex - 1];

    private void SetLoading(bool loading)
    {
        _search.Enabled = !loading;
        _segStatus.Enabled = !loading;
        _btnRefresh.Enabled = !loading;
        _btnPrev.Enabled = !loading && _page > 0;
        _btnNext.Enabled = !loading && (_page + 1) * PageSize < _totalCount;
        UseWaitCursor = loading;
    }

    private void RenderRows()
    {
        var rows = new List<AdminTableRow>(_rows.Count);
        foreach (AdminUserSummaryResponse row in _rows)
        {
            bool actionable = IsActionable(row);
            rows.Add(new AdminTableRow(
            [
                row.UserId.ToString(),
                row.DisplayName,
                row.Email,
                row.IsSystemAdmin ? Ui.T("AdminShortLabel") : Ui.T("AccountUserLabel"),
                StatusText(row.AccountStatus),
                row.CreatedAt.LocalDateTime.ToString(Ui.DatePattern + " HH:mm"),
                row.LastLoginAt is null ? "—" : row.LastLoginAt.Value.LocalDateTime.ToString(Ui.DatePattern + " HH:mm"),
                actionable ? ActionText(row) : "—",
            ],
            [
                AdminCellKind.Muted,
                AdminCellKind.Strong,
                AdminCellKind.Text,
                row.IsSystemAdmin ? AdminCellKind.BadgeStrong : AdminCellKind.Badge,
                StatusKind(row.AccountStatus),
                AdminCellKind.Muted,
                AdminCellKind.Muted,
                actionable ? AdminCellKind.Action : AdminCellKind.ActionDisabled,
            ]));
        }
        _table.SetRows(rows);
    }

    private static string StatusText(string code) => code switch
    {
        "ACTIVE" => Ui.T("Active2"),
        "LOCKED" => Ui.T("Locked2"),
        _ => Ui.T("Disabled3"),
    };

    private static AdminCellKind StatusKind(string code) => code switch
    {
        "ACTIVE" => AdminCellKind.Badge,
        "LOCKED" => AdminCellKind.BadgeDanger,
        _ => AdminCellKind.BadgeMuted,
    };

    private string ActionText(AdminUserSummaryResponse row)
    {
        if (row.UserId == _auth.Session.CurrentUser?.UserId || row.AccountStatus == "DISABLED") return "—";
        return row.AccountStatus == "LOCKED" ? Ui.T("Unlock") : Ui.T("Lock");
    }

    private bool IsActionable(AdminUserSummaryResponse row) => ActionText(row) != "—";

    private void RenderPager()
    {
        int totalPages = Math.Max(1, (_totalCount + PageSize - 1) / PageSize);
        int from = _totalCount == 0 ? 0 : _page * PageSize + 1;
        int to = Math.Min(_totalCount, (_page + 1) * PageSize);
        _summaryLabel.Text = string.Format(Ui.T("AdminUserManagementControl_AccountsOf"), from, to, _totalCount);
        _pageLabel.Text = $"{Ui.T("Page")} {_page + 1}/{totalPages}";
        _btnPrev.Enabled = !_busy && _page > 0;
        _btnNext.Enabled = !_busy && (_page + 1) * PageSize < _totalCount;
    }

    private async Task OnActionAsync(int rowIndex)
    {
        if (_busy || rowIndex < 0 || rowIndex >= _rows.Count) return;
        AdminUserSummaryResponse row = _rows[rowIndex];
        if (row.UserId == _auth.Session.CurrentUser?.UserId)
        {
            Notify(Ui.T("CannotLockYourOwnAccount"), Ui.T("YouCannotChangeYourOwnAccountHere"), warning: false);
            return;
        }
        if (!IsActionable(row))
        {
            Notify(Ui.T("ActionUnavailable"), Ui.T("YouCannotChangeDisabledAccountsHere"), warning: false);
            return;
        }

        bool locking = row.AccountStatus != "LOCKED";
        string action = locking ? Ui.T("Lock2") : Ui.T("Unlock2");
        string prompt = row.IsSystemAdmin
            ? string.Format(Ui.T("AdminUserManagementControl_ThisIsAnAdministratorAccount"), row.Email, action)
            : string.Format(Ui.T("AdminUserManagementControl_AreYouSureYouWant"), action, row.Email);
        if (MessageBox.Show(this, prompt, Ui.T("Confirm"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        _busy = true;
        SetLoading(true);
        try
        {
            AdminStatusResult result = await _auth.UpdateUserStatusAsync(
                row.UserId, locking ? "LOCKED" : "ACTIVE", _lifetime.Token);
            if (IsDisposed || _lifetime.IsCancellationRequested) return;
            if (!result.Succeeded)
            {
                Notify(Ui.T("ActionFailed"), result.ErrorMessage ?? Ui.T("CheckYourConnectionAndTryAgain"), warning: true);
                return;
            }

            _busy = false;
            if (await LoadUsersAsync())
            {
                _toast?.ShowToast(this, Ui.T("Saved"));
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        finally { if (!IsDisposed) { _busy = false; SetLoading(false); } }
    }

    private void Notify(string title, string message, bool warning)
    {
        string text = string.IsNullOrWhiteSpace(message) ? title : message;
        if (_toast is not null)
        {
            _toast.ShowToast(this, text);
            return;
        }
        MessageBox.Show(this, text, title, MessageBoxButtons.OK,
            warning ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var brush = new SolidBrush(UITheme.Neutral50);
        e.Graphics.FillRectangle(brush, ClientRectangle);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        base.Dispose(disposing);
    }
}
