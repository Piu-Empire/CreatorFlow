using CreatorFlow.Contracts.Admin;
using CreatorFlow.Controls.Admin;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// SCRUM-23: màn System Admin quản lý gói dịch vụ và đăng ký gói theo chuẩn Monochrome Editorial.
/// Chỉ hiển thị dữ liệu API trả về; mọi validation/permission nằm ở CreatorFlow.Api.
/// </summary>
public sealed class AdminPlansControl : UserControl
{
    private const int PageSize = 20;

    private readonly AuthApiFacade _auth;
    private readonly ToastNotification? _toast;
    private readonly CancellationTokenSource _lifetime = new();
    private static readonly string[] StatusCodes = ["ACTIVE", "EXPIRED", "CANCELLED"];

    private readonly Label _title = new();
    private readonly AdminTagLabel _tag = new();
    private readonly Label _desc = new();
    private readonly AdminSearchField _search = new();
    private readonly SegmentedControl _segStatus = new();
    private readonly SettingsActionButton _btnRefresh = new();
    private readonly SettingsActionButton _btnCreatePlan = new();

    private readonly AdminCardPanel _plansCard = new();
    private readonly CardHeaderPanel _plansHeader = new();
    private readonly Label _plansTitle = new();
    private readonly SettingsActionButton _btnEditPlan = new();
    private readonly AdminTable _plansTable;
    private readonly AdminStatePanel _plansState = new();

    private readonly AdminCardPanel _subsCard = new();
    private readonly CardHeaderPanel _subsHeader = new();
    private readonly Label _subsTitle = new();
    private readonly SettingsActionButton _btnAssignPlan = new();
    private readonly SettingsActionButton _btnChangeStatus = new();
    private readonly AdminTable _subsTable;
    private readonly AdminStatePanel _subsState = new();
    private readonly AdminFooterPanel _subsFooter = new();
    private readonly Label _summaryLabel = new();
    private readonly SettingsActionButton _btnPrev = new();
    private readonly SettingsActionButton _btnNext = new();

    private List<AdminPlanResponse> _plans = [];
    private List<AdminSubscriptionResponse> _subs = [];
    private int _totalCount;
    private int _page;
    private bool _busy;
    private bool _plansBusy;
    private string _plansStateAction = string.Empty;
    private string _subsStateAction = string.Empty;

    private bool _arranging;
    private bool _pendingLayout;
    private bool _scrollSyncScheduled;
    private int _layoutRetryBudget;

    public AdminPlansControl(AuthApiFacade auth, ToastNotification? toast = null)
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
        Name = "AdminPlansControl";
        Size = new Size(1600, 900);

        _title.Text = Ui.T("Plans");
        _title.AutoSize = false;
        _title.Font = UITheme.FontAuthTitle;
        _title.ForeColor = UITheme.AuthTextPrimary;
        _title.BackColor = UITheme.Neutral50;
        _title.UseMnemonic = false;

        _tag.Text = Ui.T("SystemAdmin");
        _tag.BackColor = UITheme.Neutral50;

        _desc.Text = Ui.T("ManagePlansAndAssignThemToUsers");
        _desc.AutoSize = false;
        _desc.Font = UITheme.FontAuthBody;
        _desc.ForeColor = UITheme.AuthTextSecondary;
        _desc.BackColor = UITheme.Neutral50;
        _desc.UseMnemonic = false;

        _search.BackColor = UITheme.Neutral50;
        _search.PlaceholderText = Ui.T("SearchByEmail");
        _search.InputAccessibleName = Ui.T("SearchByEmail");
        _search.SearchSubmitted += (_, _) => { _page = 0; _ = LoadSubscriptionsAsync(); };

        _segStatus.Height = 40;
        _segStatus.Items.Clear();
        _segStatus.Items.Add(Ui.T("All"));
        _segStatus.Items.AddRange(StatusCodes.Select(Ui.AdminStatus));
        _segStatus.Width = _segStatus.MeasureTotalWidth();
        _segStatus.SelectedIndexChanged += (_, _) => { _page = 0; _ = LoadSubscriptionsAsync(); };

        _btnRefresh.Text = Ui.T("Refresh");
        _btnRefresh.Kind = SettingsButtonKind.Secondary;
        _btnRefresh.Height = 40;
        _btnRefresh.Click += (_, _) => _ = LoadAsync();

        _btnCreatePlan.Text = Ui.T("CreatePlan2");
        _btnCreatePlan.Kind = SettingsButtonKind.Primary;
        _btnCreatePlan.Height = 40;
        _btnCreatePlan.Click += async (_, _) => await CreatePlanAsync();

        // ----- Card Gói dịch vụ -----
        _plansTitle.Text = Ui.T("Plans2");
        _plansTitle.AutoSize = false;
        _plansTitle.Font = UITheme.FontAuthBodySemibold;
        _plansTitle.ForeColor = UITheme.AuthTextPrimary;
        _plansTitle.BackColor = UITheme.White;
        _plansTitle.TextAlign = ContentAlignment.MiddleLeft;
        _plansTitle.UseMnemonic = false;

        _btnEditPlan.Text = Ui.T("EditPlan2");
        _btnEditPlan.Kind = SettingsButtonKind.Secondary;
        _btnEditPlan.Height = 36;
        _btnEditPlan.Enabled = false;
        _btnEditPlan.Click += async (_, _) => await EditPlanAsync();

        _plansTable = new AdminTable(_plansTitle.Text)
        {
            AutoSelectFirstRow = true,
        };
        _plansTable.SetColumns(
        [
            new AdminTableColumn(Ui.T("PlanCodeHeading"), 14),
            new AdminTableColumn(Ui.T("PlanNameHeading"), 24),
            new AdminTableColumn(Ui.T("PRICEMONTH"), 14, true),
            new AdminTableColumn(Ui.T("Project").ToUpper(), 10, true),
            new AdminTableColumn(Ui.T("MembersHeading"), 12, true),
            new AdminTableColumn(Ui.T("AIREQUESTS"), 12, true),
            new AdminTableColumn(Ui.T("StatusHeading"), 14),
        ]);
        _plansTable.SelectionChanged += UpdateActionStates;
        _plansTable.RowActivated += index => _ = EditPlanAsync();

        _plansState.ActionClicked += (_, _) =>
        {
            if (_plansStateAction == "retry") _ = LoadPlansAsync();
        };

        _plansHeader.Controls.Add(_plansTitle);
        _plansHeader.Controls.Add(_btnEditPlan);
        _plansCard.Controls.Add(_plansTable);
        _plansCard.Controls.Add(_plansState);
        _plansCard.Controls.Add(_plansHeader);
        _plansState.BringToFront();

        // ----- Card Đăng ký gói -----
        _subsTitle.Text = Ui.T("Subscriptions");
        _subsTitle.AutoSize = false;
        _subsTitle.Font = UITheme.FontAuthBodySemibold;
        _subsTitle.ForeColor = UITheme.AuthTextPrimary;
        _subsTitle.BackColor = UITheme.White;
        _subsTitle.TextAlign = ContentAlignment.MiddleLeft;
        _subsTitle.UseMnemonic = false;

        _btnAssignPlan.Text = Ui.T("AssignPlan2");
        _btnAssignPlan.Kind = SettingsButtonKind.Secondary;
        _btnAssignPlan.Height = 36;
        _btnAssignPlan.Click += async (_, _) => await AssignPlanAsync();

        _btnChangeStatus.Text = Ui.T("ChangeStatus");
        _btnChangeStatus.Kind = SettingsButtonKind.Secondary;
        _btnChangeStatus.Height = 36;
        _btnChangeStatus.Enabled = false;
        _btnChangeStatus.Click += async (_, _) => await ChangeStatusAsync();

        _subsTable = new AdminTable(_subsTitle.Text);
        _subsTable.SetColumns(
        [
            new AdminTableColumn(Ui.T("USER"), 30),
            new AdminTableColumn(Ui.T("PLAN"), 22),
            new AdminTableColumn(Ui.T("StatusHeading"), 14),
            new AdminTableColumn(Ui.T("START"), 17),
            new AdminTableColumn(Ui.T("EXPIRES"), 17),
        ]);
        _subsTable.SelectionChanged += UpdateActionStates;
        _subsTable.RowActivated += index => _ = ChangeStatusAsync();

        _subsState.ActionClicked += (_, _) =>
        {
            if (_subsStateAction == "retry")
            {
                _ = LoadSubscriptionsAsync();
            }
            else if (_subsStateAction == "clear")
            {
                _search.Clear();
                _segStatus.SelectedIndex = 0;
                _page = 0;
                _ = LoadSubscriptionsAsync();
            }
        };

        _summaryLabel.AutoSize = false;
        _summaryLabel.AutoEllipsis = true;
        _summaryLabel.Font = UITheme.FontAuthBody;
        _summaryLabel.ForeColor = UITheme.Neutral600;
        _summaryLabel.BackColor = UITheme.Neutral50;
        _summaryLabel.TextAlign = ContentAlignment.MiddleLeft;
        _summaryLabel.UseMnemonic = false;

        _btnPrev.Text = Ui.T("Previous");
        _btnPrev.Kind = SettingsButtonKind.Secondary;
        _btnPrev.Height = 32;
        _btnPrev.Click += (_, _) => { if (_page > 0) { _page--; _ = LoadSubscriptionsAsync(); } };

        _btnNext.Text = Ui.T("Next");
        _btnNext.Kind = SettingsButtonKind.Secondary;
        _btnNext.Height = 32;
        _btnNext.Click += (_, _) => { _page++; _ = LoadSubscriptionsAsync(); };

        _subsFooter.Controls.Add(_summaryLabel);
        _subsFooter.Controls.Add(_btnPrev);
        _subsFooter.Controls.Add(_btnNext);

        _subsHeader.Controls.Add(_subsTitle);
        _subsHeader.Controls.Add(_btnAssignPlan);
        _subsHeader.Controls.Add(_btnChangeStatus);
        _subsCard.Controls.Add(_subsTable);
        _subsCard.Controls.Add(_subsState);
        _subsCard.Controls.Add(_subsFooter);
        _subsCard.Controls.Add(_subsHeader);
        _subsState.BringToFront();

        Controls.Add(_title);
        Controls.Add(_tag);
        Controls.Add(_desc);
        Controls.Add(_search);
        Controls.Add(_segStatus);
        Controls.Add(_btnRefresh);
        Controls.Add(_btnCreatePlan);
        Controls.Add(_plansCard);
        Controls.Add(_subsCard);

        ResumeLayout(true);

        SizeChanged += (_, _) => RequestLayout();
        HandleCreated += (_, _) => RequestLayout();
        VisibleChanged += (_, _) => { if (Visible) RequestLayout(); };
        DpiChangedAfterParent += (_, _) => RequestLayout();
        _plansState.Resize += (_, _) => { if (_plansState.Visible) _plansState.ArrangeNow(); };
        _subsState.Resize += (_, _) => { if (_subsState.Visible) _subsState.ArrangeNow(); };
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
            int marginBottom = S(28);
            Rectangle area = AdminLayout.ContentBounds(this, 0, AutoScrollPosition.Y);
            int left = area.Left;
            int contentW = Math.Max(S(280), Math.Min(S(1440), ClientSize.Width - S(32) * 2));
            int scrollY = AutoScrollPosition.Y;
            int y = S(14);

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

            int innerW = Math.Max(1, contentW - 2);

            // Card Gói dịch vụ: cao theo số dòng (tối đa 6 dòng hiển thị, cuộn bên trong nếu nhiều hơn).
            int plansHeaderH = HeaderHeight(innerW, _plansTitle, [_btnEditPlan]);
            int visiblePlanRows = Math.Clamp(_plans.Count, 1, 6);
            int plansTableH = _plans.Count > 0 ? S(42) + visiblePlanRows * S(52) : S(180);
            int plansCardH = 2 + plansHeaderH + plansTableH;

            int cardGap = S(16);
            int remaining = ClientSize.Height - (y + plansCardH + cardGap) - marginBottom;
            int subsCardH = Math.Max(S(360), remaining);

            _plansCard.SetBounds(left, y + scrollY, contentW, plansCardH);
            ArrangeHeader(_plansHeader, _plansTitle, [_btnEditPlan], innerW, plansHeaderH);
            _plansTable.SetBounds(1, 1 + plansHeaderH, innerW, plansTableH);
            _plansState.SetBounds(1, 1 + plansHeaderH, innerW, plansTableH);
            _plansCard.ClipChildren();
            if (_plansState.Visible) _plansState.ArrangeNow();

            int subsY = y + plansCardH + cardGap;
            _subsCard.SetBounds(left, subsY + scrollY, contentW, subsCardH);
            int subsHeaderH = HeaderHeight(innerW, _subsTitle, [_btnAssignPlan, _btnChangeStatus]);
            ArrangeHeader(_subsHeader, _subsTitle, [_btnAssignPlan, _btnChangeStatus], innerW, subsHeaderH);
            int footerH = S(48);
            int footerTop = subsCardH - 1 - footerH;
            int subsBodyH = Math.Max(1, footerTop - 1 - subsHeaderH);
            _subsTable.SetBounds(1, 1 + subsHeaderH, innerW, subsBodyH);
            _subsState.SetBounds(1, 1 + subsHeaderH, innerW, subsBodyH);
            _subsFooter.SetBounds(1, footerTop, innerW, footerH);
            ArrangeSubsFooter(innerW, footerH);
            _subsCard.ClipChildren();
            if (_subsState.Visible) _subsState.ArrangeNow();

            int totalHeight = subsY + subsCardH + marginBottom;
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
        int h = S(40);
        int gap = S(10);
        int createW = Math.Max(S(112), _btnCreatePlan.PreferredWidth);
        int refreshW = Math.Max(S(112), _btnRefresh.PreferredWidth);
        int segW = Math.Min(Math.Max(S(160), _segStatus.MeasureTotalWidth()), contentW);
        int searchMin = S(220);
        int searchPref = S(360);

        if (contentW >= searchMin + gap + segW + gap + refreshW + gap + createW)
        {
            int right = left + contentW;
            int createX = right - createW;
            int refreshX = createX - gap - refreshW;
            int segX = refreshX - gap - segW;
            int searchW = Math.Clamp(segX - gap - left, searchMin, searchPref);
            _search.SetBounds(left, top + scrollY, searchW, h);
            _segStatus.SetBounds(segX, top + scrollY, segW, h);
            _btnRefresh.SetBounds(refreshX, top + scrollY, refreshW, h);
            _btnCreatePlan.SetBounds(createX, top + scrollY, createW, h);
            return h;
        }

        _search.SetBounds(left, top + scrollY, contentW, h);
        int row2 = top + h + gap;
        if (segW + gap + refreshW + gap + createW <= contentW)
        {
            int right = left + contentW;
            int createX = right - createW;
            int refreshX = createX - gap - refreshW;
            int segX = refreshX - gap - segW;
            _segStatus.SetBounds(segX, row2 + scrollY, segW, h);
            _btnRefresh.SetBounds(refreshX, row2 + scrollY, refreshW, h);
            _btnCreatePlan.SetBounds(createX, row2 + scrollY, createW, h);
            return h * 2 + gap;
        }

        _segStatus.SetBounds(left, row2 + scrollY, contentW, h);
        int row3 = row2 + h + gap;
        if (refreshW + gap + createW <= contentW)
        {
            int right = left + contentW;
            _btnCreatePlan.SetBounds(right - createW, row3 + scrollY, createW, h);
            _btnRefresh.SetBounds(right - createW - gap - refreshW, row3 + scrollY, refreshW, h);
            return h * 3 + gap * 2;
        }

        _btnCreatePlan.SetBounds(left, row3 + scrollY, contentW, h);
        _btnRefresh.SetBounds(left, row3 + h + gap + scrollY, contentW, h);
        return h * 4 + gap * 3;
    }

    private int HeaderHeight(int innerW, Label title, SettingsActionButton[] buttons)
    {
        int padX = S(20);
        int gap = S(8);
        int btnH = S(36);
        int titleW = AdminLayout.MeasureTextWidth(title.Text, title.Font);
        int buttonsW = 0;
        for (int i = 0; i < buttons.Length; i++)
        {
            buttonsW += Math.Max(S(84), buttons[i].PreferredWidth);
            if (i > 0) buttonsW += gap;
        }
        bool wrap = padX * 2 + titleW + S(16) + buttonsW > innerW;
        return wrap ? S(12) + S(24) + S(10) + btnH + S(12) : S(56);
    }

    private void ArrangeHeader(CardHeaderPanel header, Label title, SettingsActionButton[] buttons, int innerW, int headerH)
    {
        header.SetBounds(1, 1, innerW, headerH);
        int padX = S(20);
        int gap = S(8);
        int btnH = S(36);
        int titleH = Math.Max(S(22), AdminLayout.MeasureLine(title.Text, title.Font));

        int[] widths = new int[buttons.Length];
        int buttonsW = 0;
        for (int i = 0; i < buttons.Length; i++)
        {
            widths[i] = Math.Max(S(84), buttons[i].PreferredWidth);
            buttonsW += widths[i];
            if (i > 0) buttonsW += gap;
        }
        int titleW = AdminLayout.MeasureTextWidth(title.Text, title.Font);
        bool wrap = padX * 2 + titleW + S(16) + buttonsW > innerW;

        if (wrap)
        {
            title.SetBounds(padX, S(12), Math.Max(S(40), innerW - padX * 2), titleH);
        }
        else
        {
            title.SetBounds(padX, (headerH - titleH) / 2,
                Math.Max(S(40), innerW - padX * 2 - buttonsW - S(16)), titleH);
        }

        int btnY = wrap ? headerH - S(12) - btnH : (headerH - btnH) / 2;
        int x = innerW - padX;
        for (int i = buttons.Length - 1; i >= 0; i--)
        {
            x -= widths[i];
            buttons[i].SetBounds(x, btnY, widths[i], btnH);
            buttons[i].BringToFront();
            x -= gap;
        }
    }

    private void ArrangeSubsFooter(int innerW, int footerH)
    {
        int padX = S(20);
        int btnH = S(32);
        int btnY = (footerH - btnH) / 2;
        int nextW = Math.Max(S(84), _btnNext.PreferredWidth);
        int prevW = Math.Max(S(84), _btnPrev.PreferredWidth);
        int right = innerW - padX;

        _btnNext.SetBounds(right - nextW, btnY, nextW, btnH);
        _btnPrev.SetBounds(right - nextW - S(8) - prevW, btnY, prevW, btnH);

        int summaryRight = right - nextW - S(8) - prevW - S(16);
        _summaryLabel.SetBounds(padX, (footerH - S(24)) / 2, Math.Max(0, summaryRight - padX), S(24));
    }

    // ---------- Dữ liệu ----------

    /// <summary>Tải cả gói và đăng ký gói; gọi một lần khi mở màn.</summary>
    public async Task LoadAsync()
    {
        await LoadPlansAsync();
        await LoadSubscriptionsAsync();
    }

    private async Task LoadPlansAsync()
    {
        if (_plansBusy) return;
        _plansBusy = true;
        UpdateActionStates();
        bool hadPlans = _plans.Count > 0;
        if (!hadPlans)
        {
            _plansTable.Visible = false;
            _plansStateAction = string.Empty;
            _plansState.ShowState(Ui.T("Loading"), Ui.T("PleaseWait"), null);
            _plansCard.ClipChildren();
        }

        try
        {
            AdminPlansResult result = await _auth.GetAdminPlansAsync(_lifetime.Token);
            if (IsDisposed || _lifetime.IsCancellationRequested) return;
            if (!result.Succeeded || result.Response is null)
            {
                if (hadPlans)
                {
                    Notify(Ui.T("UnableToLoadData"), result.ErrorMessage ?? Ui.T("CouldNotLoadPlans"), warning: true);
                }
                else
                {
                    _plansTable.Visible = false;
                    _plansStateAction = "retry";
                    _plansState.ShowState(Ui.T("UnableToLoadData"),
                        result.ErrorMessage ?? Ui.T("CouldNotLoadPlans"), Ui.T("Retry"), danger: true);
                    _plansCard.ClipChildren();
                }
                return;
            }

            _plans = [.. result.Response.Items];
            if (_plans.Count == 0)
            {
                _plansTable.SetRows([]);
                _plansTable.Visible = false;
                _plansStateAction = string.Empty;
                _plansState.ShowState(Ui.T("NoPlansPrompt"), string.Empty, null);
            }
            else
            {
                RenderPlans();
                _plansTable.Visible = true;
                _plansState.Visible = false;
            }
            RequestLayout();
            _plansCard.ClipChildren();
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        finally
        {
            if (!IsDisposed)
            {
                _plansBusy = false;
                UpdateActionStates();
            }
        }
    }

    private async Task LoadSubscriptionsAsync()
    {
        if (_busy) return;
        _busy = true;
        UpdateActionStates();
        bool hadRows = _subs.Count > 0;
        if (!hadRows)
        {
            _subsTable.Visible = false;
            _subsStateAction = string.Empty;
            _subsState.ShowState(Ui.T("Loading"), Ui.T("PleaseWait"), null);
            _subsCard.ClipChildren();
        }

        try
        {
            AdminSubscriptionsResult result = await _auth.GetAdminSubscriptionsAsync(
                SelectedStatus(),
                null,
                string.IsNullOrWhiteSpace(_search.QueryText) ? null : _search.QueryText,
                PageSize, _page * PageSize, _lifetime.Token);
            if (IsDisposed || _lifetime.IsCancellationRequested) return;
            if (!result.Succeeded || result.Response is null)
            {
                if (hadRows)
                {
                    Notify(Ui.T("UnableToLoadData"), result.ErrorMessage ?? Ui.T("CouldNotLoadSubscriptions"), warning: true);
                }
                else
                {
                    _subsTable.Visible = false;
                    _subsStateAction = "retry";
                    _subsState.ShowState(Ui.T("UnableToLoadData"),
                        result.ErrorMessage ?? Ui.T("CouldNotLoadSubscriptions"), Ui.T("Retry"), danger: true);
                    _subsCard.ClipChildren();
                }
                return;
            }

            _subs = [.. result.Response.Items];
            _totalCount = result.Response.TotalCount;
            if (_subs.Count == 0)
            {
                _subsTable.SetRows([]);
                _subsTable.Visible = false;
                _subsStateAction = "clear";
                _subsState.ShowState(Ui.T("NoSubscriptionsYet"), Ui.T("TryAnotherKeywordOrStatus"), Ui.T("ClearFilters2"));
            }
            else
            {
                RenderSubs();
                _subsTable.Visible = true;
                _subsState.Visible = false;
            }
            RenderPager();
            _subsCard.ClipChildren();
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        finally
        {
            if (!IsDisposed)
            {
                _busy = false;
                UpdateActionStates();
            }
        }
    }

    private void RenderPlans()
    {
        var rows = new List<AdminTableRow>(_plans.Count);
        foreach (AdminPlanResponse plan in _plans)
        {
            rows.Add(new AdminTableRow(
            [
                plan.Code,
                plan.Name,
                plan.PriceMonthly.ToString("N0") + " đ",
                plan.MaxProjects?.ToString() ?? Ui.T("Unlimited"),
                plan.MaxMembers?.ToString() ?? Ui.T("Unlimited"),
                plan.AiRequestLimit?.ToString() ?? Ui.T("Unlimited"),
                plan.IsActive ? Ui.T("Enabled") : Ui.T("Disabled"),
            ],
            [
                AdminCellKind.Muted,
                AdminCellKind.Strong,
                AdminCellKind.Text,
                AdminCellKind.Text,
                AdminCellKind.Text,
                AdminCellKind.Text,
                plan.IsActive ? AdminCellKind.Badge : AdminCellKind.BadgeMuted,
            ],
            [null, plan.Name, null, null, null, null, null]));
        }
        _plansTable.SetRows(rows, _plansTable.SelectedIndex >= 0 ? _plansTable.SelectedIndex : -2);
    }

    private void RenderSubs()
    {
        var rows = new List<AdminTableRow>(_subs.Count);
        foreach (AdminSubscriptionResponse row in _subs)
        {
            string planLabel = $"{row.PlanCode} — {row.PlanName}";
            rows.Add(new AdminTableRow(
            [
                row.UserEmail,
                planLabel,
                Ui.AdminStatus(row.Status),
                row.StartedAt.LocalDateTime.ToString(Ui.DatePattern),
                row.ExpiresAt?.LocalDateTime.ToString(Ui.DatePattern) ?? Ui.T("NeverExpires"),
            ],
            [
                AdminCellKind.Strong,
                AdminCellKind.Text,
                StatusKind(row.Status),
                AdminCellKind.Muted,
                AdminCellKind.Muted,
            ],
            [row.UserEmail, planLabel, null, null, null]));
        }
        _subsTable.SetRows(rows, _subsTable.SelectedIndex);
    }

    private static AdminCellKind StatusKind(string status) => status switch
    {
        "ACTIVE" => AdminCellKind.Badge,
        "EXPIRED" => AdminCellKind.BadgeDanger,
        _ => AdminCellKind.BadgeMuted,
    };

    private void RenderPager()
    {
        int totalPages = Math.Max(1, (_totalCount + PageSize - 1) / PageSize);
        int from = _totalCount == 0 ? 0 : _page * PageSize + 1;
        int to = Math.Min(_totalCount, (_page + 1) * PageSize);
        _summaryLabel.Text = $"{from}-{to} / {_totalCount} · {Ui.T("Page")} {_page + 1}/{totalPages}";
        UpdateActionStates();
    }

    private string? SelectedStatus() =>
        _segStatus.SelectedIndex <= 0 ? null : StatusCodes[_segStatus.SelectedIndex - 1];

    private void UpdateActionStates()
    {
        bool anyBusy = _busy || _plansBusy;
        _search.Enabled = !anyBusy;
        _segStatus.Enabled = !anyBusy;
        _btnRefresh.Enabled = !anyBusy;
        _btnCreatePlan.Enabled = !anyBusy;
        _btnAssignPlan.Enabled = !anyBusy;
        _btnEditPlan.Enabled = !anyBusy && _plansTable.SelectedIndex >= 0 && _plansTable.SelectedIndex < _plans.Count;
        _btnChangeStatus.Enabled = !anyBusy && _subsTable.SelectedIndex >= 0 && _subsTable.SelectedIndex < _subs.Count;
        _btnPrev.Enabled = !anyBusy && _page > 0;
        _btnNext.Enabled = !anyBusy && (_page + 1) * PageSize < _totalCount;
        UseWaitCursor = anyBusy;
    }

    // ---------- Nghiệp vụ ----------

    private async Task CreatePlanAsync()
    {
        if (_busy || _plansBusy) return;
        using var dialog = new PlanEditorDialog(null);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        AdminPlanSaveResult result = await _auth.CreateAdminPlanAsync(new CreatePlanRequest(
            dialog.Code, dialog.PlanName, dialog.Description, dialog.Price,
            dialog.MaxProjects, dialog.MaxMembers, dialog.AiRequestLimit), _lifetime.Token);
        if (IsDisposed || _lifetime.IsCancellationRequested) return;
        if (!result.Succeeded)
        {
            MessageBox.Show(this, result.ErrorMessage ?? Ui.T("CouldNotCreatePlan"), Ui.T("Plans"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _toast?.ShowToast(this, string.Format(Ui.T("AdminPlansControl_PlanCreated"), result.Response!.Code));
        await LoadPlansAsync();
    }

    private async Task EditPlanAsync()
    {
        if (_busy || _plansBusy) return;
        int index = _plansTable.SelectedIndex;
        if (index < 0 || index >= _plans.Count) return;
        AdminPlanResponse plan = _plans[index];

        using var dialog = new PlanEditorDialog(plan);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        AdminPlanSaveResult result = await _auth.UpdateAdminPlanAsync(plan.PlanId, new UpdatePlanRequest(
            dialog.Price, dialog.MaxProjects, dialog.MaxMembers, dialog.AiRequestLimit, dialog.IsActive),
            _lifetime.Token);
        if (IsDisposed || _lifetime.IsCancellationRequested) return;
        if (!result.Succeeded)
        {
            MessageBox.Show(this, result.ErrorMessage ?? Ui.T("CouldNotUpdatePlan"), Ui.T("Plans"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _toast?.ShowToast(this, string.Format(Ui.T("AdminPlansControl_PlanUpdated"), result.Response!.Code));
        await LoadPlansAsync();
    }

    private async Task AssignPlanAsync()
    {
        if (_busy || _plansBusy) return;
        if (_plans.Count == 0)
        {
            MessageBox.Show(this, Ui.T("NoPlansAvailable"), Ui.T("Plans"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new SubscriptionDialog(_auth, _lifetime.Token, _plans);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (dialog.SelectedUserId is not { } userId || dialog.SelectedPlanId is not { } planId) return;

        AdminSubscriptionSaveResult result = await _auth.CreateAdminSubscriptionAsync(
            new CreateSubscriptionRequest(userId, planId, dialog.ExpiresAt), _lifetime.Token);
        if (IsDisposed || _lifetime.IsCancellationRequested) return;
        if (!result.Succeeded)
        {
            MessageBox.Show(this, result.ErrorMessage ?? Ui.T("CouldNotAssignPlan"), Ui.T("Subscriptions"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _toast?.ShowToast(this, string.Format(Ui.T("AdminPlansControl_AssignedTo"), result.Response!.PlanCode, result.Response.UserEmail));
        await LoadSubscriptionsAsync();
    }

    private async Task ChangeStatusAsync()
    {
        if (_busy || _plansBusy) return;
        int index = _subsTable.SelectedIndex;
        if (index < 0 || index >= _subs.Count) return;
        AdminSubscriptionResponse sub = _subs[index];

        using var dialog = new SubscriptionStatusDialog(sub);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        AdminSubscriptionSaveResult result = await _auth.UpdateAdminSubscriptionAsync(
            sub.SubscriptionId, new UpdateSubscriptionRequest(dialog.Status, dialog.ExpiresAt), _lifetime.Token);
        if (IsDisposed || _lifetime.IsCancellationRequested) return;
        if (!result.Succeeded)
        {
            MessageBox.Show(this, result.ErrorMessage ?? Ui.T("CouldNotUpdateSubscription"), Ui.T("Subscriptions"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _toast?.ShowToast(this, Ui.T("SubscriptionUpdated"));
        await LoadSubscriptionsAsync();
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

    /// <summary>Header bên trong card: nền trắng, đường kẻ dưới 1px #E5E5E5.</summary>
    private sealed class CardHeaderPanel : Panel
    {
        public CardHeaderPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(UITheme.White);
            using var pen = new Pen(UITheme.Neutral200, 1f);
            e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }
    }
}
