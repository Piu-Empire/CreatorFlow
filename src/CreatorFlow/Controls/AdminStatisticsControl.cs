using CreatorFlow.Contracts.Admin;
using CreatorFlow.Controls.Admin;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// SCRUM-23: thống kê cơ bản toàn hệ thống cho System Admin theo chuẩn Monochrome Editorial.
/// Toàn bộ con số do API tổng hợp bằng SQL; màn hình chỉ hiển thị.
/// </summary>
public sealed class AdminStatisticsControl : UserControl
{
    private readonly AuthApiFacade _auth;
    private readonly CancellationTokenSource _lifetime = new();

    private readonly Label _title = new();
    private readonly AdminTagLabel _tag = new();
    private readonly Label _desc = new();
    private readonly Label _statusLabel = new();
    private readonly SettingsActionButton _btnReload = new();

    private readonly AdminCardPanel _pageStateCard = new();
    private readonly AdminStatePanel _pageState = new();

    private readonly AdminStatCard[] _statCards;
    private readonly AdminCardPanel[] _tableCards;
    private readonly Label[] _tableTitles;
    private readonly AdminTable[] _tables;
    private readonly AdminStatePanel[] _tableStates;
    private readonly int[] _tableRowCounts = new int[3];

    private bool _busy;
    private bool _hasData;
    private string _pageStateAction = string.Empty;

    private bool _arranging;
    private bool _pendingLayout;
    private bool _scrollSyncScheduled;
    private int _layoutRetryBudget;

    public AdminStatisticsControl(AuthApiFacade auth)
    {
        _auth = auth;

        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SuspendLayout();
        Dock = DockStyle.Fill;
        BackColor = UITheme.Neutral50;
        Font = UITheme.FontAuthBody;
        Padding = Padding.Empty;
        AutoScroll = true;
        DoubleBuffered = true;
        Name = "AdminStatisticsControl";
        Size = new Size(1600, 900);

        _title.Text = Ui.T("SystemStatistics");
        _title.AutoSize = false;
        _title.Font = UITheme.FontAuthTitle;
        _title.ForeColor = UITheme.AuthTextPrimary;
        _title.BackColor = UITheme.Neutral50;
        _title.UseMnemonic = false;

        _tag.Text = Ui.T("SystemAdmin");
        _tag.BackColor = UITheme.Neutral50;

        _desc.Text = Ui.T("TotalsFromTheSystemDatabase");
        _desc.AutoSize = false;
        _desc.Font = UITheme.FontAuthBody;
        _desc.ForeColor = UITheme.AuthTextSecondary;
        _desc.BackColor = UITheme.Neutral50;
        _desc.UseMnemonic = false;

        _statusLabel.AutoSize = false;
        _statusLabel.AutoEllipsis = true;
        _statusLabel.Font = UITheme.FontAuthBody;
        _statusLabel.ForeColor = UITheme.Neutral600;
        _statusLabel.BackColor = UITheme.Neutral50;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _statusLabel.UseMnemonic = false;
        _statusLabel.Text = Ui.T("LoadingMetrics");

        _btnReload.Text = Ui.T("Reload");
        _btnReload.Kind = SettingsButtonKind.Secondary;
        _btnReload.Height = 40;
        _btnReload.Click += (_, _) => _ = LoadAsync();

        // ----- Trạng thái trang (đang tải / lỗi lần đầu) -----
        _pageState.ActionClicked += (_, _) =>
        {
            if (_pageStateAction == "retry") _ = LoadAsync();
        };
        _pageStateCard.Controls.Add(_pageState);
        _pageStateCard.Visible = true;
        _pageState.ShowState(Ui.T("Loading"), Ui.T("PleaseWait"), null);

        // ----- 5 thẻ KPI -----
        _statCards =
        [
            NewStatCard(Ui.T("Users")),
            NewStatCard(Ui.T("Project")),
            NewStatCard(Ui.T("Content")),
            NewStatCard(Ui.T("Subscriptions")),
            NewStatCard(Ui.T("AbuseReports")),
        ];

        // ----- 3 bảng -----
        _tableCards = [new AdminCardPanel(), new AdminCardPanel(), new AdminCardPanel()];
        _tableTitles =
        [
            NewTableTitle(Ui.T("ContentByStatus")),
            NewTableTitle(Ui.T("CurrentPlans")),
            NewTableTitle(Ui.T("ReportsByStatus")),
        ];
        _tables =
        [
            NewTable(Ui.T("ContentByStatus"),
            [
                new AdminTableColumn(Ui.T("StatusHeading"), 60),
                new AdminTableColumn(Ui.T("CONTENTCOUNT"), 40, true),
            ]),
            NewTable(Ui.T("CurrentPlans"),
            [
                new AdminTableColumn(Ui.T("PLAN"), 47),
                new AdminTableColumn(Ui.T("TotalHeading"), 22, true),
                new AdminTableColumn(Ui.T("AdminActiveHeading"), 31, true),
            ]),
            NewTable(Ui.T("ReportsByStatus"),
            [
                new AdminTableColumn(Ui.T("StatusHeading"), 60),
                new AdminTableColumn(Ui.T("ReportsHeading"), 40, true),
            ]),
        ];
        _tableStates = [new AdminStatePanel(), new AdminStatePanel(), new AdminStatePanel()];

        for (int i = 0; i < 3; i++)
        {
            _tableCards[i].Controls.Add(_tables[i]);
            _tableCards[i].Controls.Add(_tableStates[i]);
            _tableCards[i].Controls.Add(_tableTitles[i]);
            _tableStates[i].BringToFront();
            _tableCards[i].Visible = false;
        }

        foreach (AdminStatCard card in _statCards)
        {
            card.Visible = false;
            Controls.Add(card);
        }
        foreach (AdminCardPanel card in _tableCards) Controls.Add(card);

        Controls.Add(_title);
        Controls.Add(_tag);
        Controls.Add(_desc);
        Controls.Add(_statusLabel);
        Controls.Add(_btnReload);
        Controls.Add(_pageStateCard);

        ResumeLayout(true);

        SizeChanged += (_, _) => RequestLayout();
        HandleCreated += (_, _) => RequestLayout();
        VisibleChanged += (_, _) => { if (Visible) RequestLayout(); };
        DpiChangedAfterParent += (_, _) => RequestLayout();
        _pageState.Resize += (_, _) => { if (_pageState.Visible) _pageState.ArrangeNow(); };
    }

    private static AdminStatCard NewStatCard(string title) => new()
    {
        Title = title,
        Value = "—",
        Subtitle = string.Empty,
    };

    private static Label NewTableTitle(string text) => new()
    {
        Text = text,
        AutoSize = false,
        Font = UITheme.FontAuthBodySemibold,
        ForeColor = UITheme.AuthTextPrimary,
        BackColor = UITheme.White,
        TextAlign = ContentAlignment.MiddleLeft,
        UseMnemonic = false,
    };

    private static AdminTable NewTable(string accessibleName, IReadOnlyList<AdminTableColumn> columns)
    {
        var table = new AdminTable(accessibleName);
        table.SetColumns(columns);
        return table;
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

            // Thanh trạng thái + nút Tải lại.
            int barH = S(40);
            int reloadW = Math.Max(S(112), _btnReload.PreferredWidth);
            _btnReload.SetBounds(left + contentW - reloadW, y + scrollY, reloadW, barH);
            int statusW = Math.Max(0, contentW - reloadW - S(12));
            _statusLabel.SetBounds(left, y + scrollY + (barH - S(24)) / 2, statusW, S(24));
            y += barH + S(16);

            int totalHeight;
            if (!_hasData)
            {
                int stateH = S(320);
                _pageStateCard.SetBounds(left, y + scrollY, contentW, stateH);
                _pageState.SetBounds(1, 1, Math.Max(1, contentW - 2), Math.Max(1, stateH - 2));
                _pageStateCard.ClipChildren();
                if (_pageState.Visible) _pageState.ArrangeNow();
                totalHeight = y + stateH + marginBottom;
            }
            else
            {
                int gap = S(12);
                int statCols = contentW >= S(1040) ? 5 : contentW >= S(640) ? 3 : 2;
                int statCardW = Math.Max(S(120), (contentW - gap * (statCols - 1)) / statCols);
                for (int rowStart = 0; rowStart < _statCards.Length; rowStart += statCols)
                {
                    int rowEnd = Math.Min(_statCards.Length, rowStart + statCols);
                    int rowH = 0;
                    for (int i = rowStart; i < rowEnd; i++)
                    {
                        int pref = _statCards[i].PreferredHeightForWidth(statCardW);
                        if (pref > rowH) rowH = pref;
                    }
                    for (int i = rowStart; i < rowEnd; i++)
                    {
                        int col = i - rowStart;
                        _statCards[i].SetBounds(left + col * (statCardW + gap), y + scrollY, statCardW, rowH);
                    }
                    y += rowH + gap;
                }

                int tableGap = S(16);
                int tableCols = contentW >= S(960) ? 3 : contentW >= S(600) ? 2 : 1;
                int tableCardW = Math.Max(S(180), (contentW - tableGap * (tableCols - 1)) / tableCols);
                int padX = S(20);
                int padTop = S(18);
                int tableTitleH = Math.Max(S(24), AdminLayout.MeasureLine(Ui.T("StatusHeading"), UITheme.FontAuthBodySemibold));
                int titleGap = S(6);
                int bottomPad = S(14);

                for (int rowStart = 0; rowStart < 3; rowStart += tableCols)
                {
                    int rowEnd = Math.Min(3, rowStart + tableCols);
                    int count = rowEnd - rowStart;
                    int[] bodyHeights = new int[count];
                    int rowH = 0;
                    for (int i = 0; i < count; i++)
                    {
                        int rows = _tableRowCounts[rowStart + i];
                        bodyHeights[i] = rows > 0
                            ? S(42) + Math.Clamp(rows, 1, 6) * S(52)
                            : S(160);
                        int needed = 2 + padTop + tableTitleH + titleGap + bodyHeights[i] + bottomPad;
                        if (needed > rowH) rowH = needed;
                    }
                    for (int i = 0; i < count; i++)
                    {
                        int index = rowStart + i;
                        int x = left + i * (tableCardW + tableGap);
                        AdminCardPanel card = _tableCards[index];
                        card.SetBounds(x, y + scrollY, tableCardW, rowH);
                        int innerW = Math.Max(1, tableCardW - 2);
                        _tableTitles[index].SetBounds(1 + padX, 1 + padTop, Math.Max(1, innerW - padX * 2), tableTitleH);
                        int bodyY = 1 + padTop + tableTitleH + titleGap;
                        _tables[index].SetBounds(1, bodyY, innerW, bodyHeights[i]);
                        _tableStates[index].SetBounds(1, bodyY, innerW, bodyHeights[i]);
                        card.ClipChildren();
                        if (_tableStates[index].Visible) _tableStates[index].ArrangeNow();
                    }
                    y += rowH + tableGap;
                }
                if (y >= tableGap) y -= tableGap;

                totalHeight = y + marginBottom;
            }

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

    // ---------- Dữ liệu ----------

    /// <summary>Tải lại toàn bộ số liệu; gọi khi mở màn hoặc bấm "Tải lại".</summary>
    public async Task<bool> LoadAsync()
    {
        if (_busy) return false;
        _busy = true;
        _btnReload.Enabled = false;
        _statusLabel.ForeColor = UITheme.Neutral600;
        _statusLabel.Text = Ui.T("LoadingMetrics");
        UseWaitCursor = true;
        if (!_hasData)
        {
            _pageStateAction = string.Empty;
            _pageState.ShowState(Ui.T("Loading"), Ui.T("PleaseWait"), null);
        }
        try
        {
            AdminStatisticsResult result = await _auth.GetAdminStatisticsAsync(_lifetime.Token);
            if (IsDisposed || _lifetime.IsCancellationRequested) return false;
            if (!result.Succeeded || result.Response is null)
            {
                string error = result.ErrorMessage ?? Ui.T("CouldNotLoadSystemStatistics");
                _statusLabel.ForeColor = UITheme.Danger;
                _statusLabel.Text = error;
                _btnReload.Text = Ui.T("Retry");
                if (!_hasData)
                {
                    _pageStateAction = "retry";
                    _pageState.ShowState(Ui.T("UnableToLoadData"), error, Ui.T("Retry"), danger: true);
                    _pageStateCard.ClipChildren();
                    _pageState.ArrangeNow();
                }
                return false;
            }

            Render(result.Response);
            _hasData = true;
            _pageStateCard.Visible = false;
            _btnReload.Text = Ui.T("Reload");
            _statusLabel.ForeColor = UITheme.Neutral600;
            _statusLabel.Text = string.Format(
                Ui.T("AdminStatisticsControl_UpdatedAtG"), result.Response.GeneratedAt.LocalDateTime);
            RequestLayout();
            return true;
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { return false; }
        finally
        {
            if (!IsDisposed)
            {
                _busy = false;
                _btnReload.Enabled = true;
                UseWaitCursor = false;
            }
        }
    }

    private void Render(AdminStatisticsResponse data)
    {
        _statCards[0].SetData(data.Users.Total.ToString("N0"),
            string.Format(Ui.T("AdminUserCounts"), data.Users.Active, data.Users.Locked,
                data.Users.Disabled, data.Users.SystemAdmins));

        _statCards[1].SetData(data.Projects.Total.ToString("N0"),
            string.Format(Ui.T("AdminStatisticsControl_ProjectsWithPublicationsInThe"), data.Projects.ActiveLast30Days));

        int contents = data.ContentsByStatus.Sum(row => row.Count);
        _statCards[2].SetData(contents.ToString("N0"),
            data.ContentsByStatus.Count == 0
                ? Ui.T("NoContentYet")
                : string.Join(" · ", data.ContentsByStatus.Select(row => $"{Ui.AdminStatus(row.Key)} {row.Count}")));

        _statCards[3].SetData(data.SubscriptionsByPlan.Sum(row => row.Active).ToString("N0"),
            data.SubscriptionsByPlan.Count == 0
                ? Ui.T("NoPlansYet")
                : string.Join(" · ", data.SubscriptionsByPlan.Where(row => row.Total > 0)
                    .Select(row => $"{row.Code} {row.Active}/{row.Total}")));

        int reports = data.ReportsByStatus.Sum(row => row.Count);
        _statCards[4].SetData(reports.ToString("N0"),
            data.ReportsByStatus.Count == 0
                ? Ui.T("NoReports")
                : string.Join(" · ", data.ReportsByStatus.Select(row => $"{Ui.AdminStatus(row.Key)} {row.Count}")));

        ApplyTable(0, Ui.T("NoContentYet"),
            data.ContentsByStatus.Select(row => new AdminTableRow(
                [Ui.AdminStatus(row.Key), row.Count.ToString("N0")],
                [AdminCellKind.Badge, AdminCellKind.Strong])).ToList());

        ApplyTable(1, Ui.T("NoPlansYet"),
            data.SubscriptionsByPlan.Select(row => new AdminTableRow(
                [$"{row.Code} — {row.Name}", row.Total.ToString("N0"), row.Active.ToString("N0")],
                [AdminCellKind.Text, AdminCellKind.Strong, AdminCellKind.Muted])).ToList());

        ApplyTable(2, Ui.T("NoReports"),
            data.ReportsByStatus.Select(row => new AdminTableRow(
                [Ui.AdminStatus(row.Key), row.Count.ToString("N0")],
                [AdminCellKind.Badge, AdminCellKind.Strong])).ToList());

        foreach (AdminStatCard card in _statCards) card.Visible = true;
        foreach (AdminCardPanel card in _tableCards) card.Visible = true;
    }

    private void ApplyTable(int index, string emptyTitle, List<AdminTableRow> rows)
    {
        _tableRowCounts[index] = rows.Count;
        _tables[index].SetRows(rows);
        if (rows.Count == 0)
        {
            _tables[index].Visible = false;
            _tableStates[index].ShowState(emptyTitle, string.Empty, null);
        }
        else
        {
            _tables[index].Visible = true;
            _tableStates[index].Visible = false;
        }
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
