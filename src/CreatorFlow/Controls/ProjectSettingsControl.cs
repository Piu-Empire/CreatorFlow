using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Net;
using CreatorFlow.ApiClients;
using CreatorFlow.Contracts.Projects;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Models.Enums;
using CreatorFlow.Forms.Projects;
using CreatorFlow.Helpers;
using CreatorFlow.Services;
using CreatorFlow.Services.Backends;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

public sealed class ProjectSettingsControl : UserControl
{
    private readonly ProjectApiFacade projects;
    private readonly CancellationTokenSource lifetime = new();

    private readonly FooterBand footerBand;
    private readonly Label summary;
    private readonly ProjectPageHeaderControl header;
    private readonly SettingsTabBar tabBar;
    private readonly StatusBanner message;
    private readonly TableLayoutPanel currentRows;
    private readonly TableLayoutPanel activeRows;
    private readonly TableLayoutPanel archivedRows;
    private readonly SectionCard currentCard;
    private readonly SectionCard activeCard;
    private readonly SectionCard archivedCard;
    private readonly DangerCard danger;
    private readonly Button archive;
    private readonly Button delete;
    private readonly Label targetName;

    private readonly Dictionary<TableLayoutPanel, SectionCard> counts = [];

    private readonly Dictionary<ProjectSettingsTabKind, SettingsTabItem> tabEntries = [];
    private readonly Dictionary<ProjectSettingsTabKind, IProjectSettingsTabPanel> tabPanels = [];
    private readonly Dictionary<ProjectSettingsTabKind, (long ProjectId, ProjectRole Role, Task Task)> inflightTabLoads = [];
    private CancellationTokenSource tabLoadLifetime = new();
    private ProjectSettingsTabKind activeSettingsTab = ProjectSettingsTabKind.Manage;
    private ProjectResponse? loadedCurrent;

    private bool busy;
    private bool released;
    private bool arranging;
    private bool pendingLayout;
    private int layoutRetryBudget;
    private int sequence;
    private long? uncertainTarget;
    private bool uncertainRestore;

    public event Action<long>? SelectRequested;
    public event EventHandler? CreateRequested;
    public event Action<long>? ProjectUnavailable;

    public ProjectSettingsControl(ProjectApiFacade projects, bool invitationsAvailable = false, IInvitationBackend? invitationBackend = null)
    {
        this.projects = projects;
        Dock = DockStyle.Fill;
        Font = UITheme.FontBody;
        BackColor = UITheme.Neutral50;

        currentRows = CreateRows();
        activeRows = CreateRows();
        archivedRows = CreateRows();
        archivedRows.ColumnCount = 2;
        archivedRows.ColumnStyles.Clear();
        archivedRows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        archivedRows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));

        currentCard = new SectionCard(Ui.T("CurrentProject"), currentRows);
        activeCard = new SectionCard(Ui.T("ActiveProjects"), activeRows);
        archivedCard = new SectionCard(Ui.T("ArchivedProjects"), archivedRows);
        counts[currentRows] = currentCard;
        counts[activeRows] = activeCard;
        counts[archivedRows] = archivedCard;
        foreach (var card in new[] { currentCard, activeCard, archivedCard })
            card.LayoutChanged += (_, _) => RequestLayout();

        archive = new SettingsActionButton
        {
            Name = "archive",
            Text = Ui.T("ArchiveProject"),
            Kind = SettingsButtonKind.Secondary,
            Width = 168,
            Height = 40,
            TabIndex = 0
        };
        delete = new SettingsActionButton
        {
            Name = "delete",
            Text = Ui.T("DeleteProject"),
            Kind = SettingsButtonKind.Danger,
            Width = 168,
            Height = 40,
            TabIndex = 1
        };
        targetName = new Label
        {
            AutoSize = false,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            Text = string.Empty
        };
        danger = new DangerCard(targetName, archive, delete);
        danger.VisibleChanged += (_, _) => RequestLayout();
        danger.LayoutChanged += (_, _) => RequestLayout();

        header = new ProjectPageHeaderControl(Ui.T("ProjectSettings"), Ui.T("SelectAProjectToWorkOn"));
        header.CreateRequested += (_, _) => CreateRequested?.Invoke(this, EventArgs.Empty);
        header.ReloadRequested += async (_, _) =>
        {
            if (busy) return;
            foreach (var panel in tabPanels.Values) panel.InvalidateCache();
            await LoadProjectAsync();
        };
        header.SizeChanged += (_, _) => RequestLayout();

        message = new StatusBanner { Name = "message", Visible = false };
        message.TextChanged += (_, _) => RequestLayout();
        message.VisibleChanged += (_, _) => RequestLayout();

        DoubleBuffered = true;
        tabBar = new SettingsTabBar();
        tabBar.LayoutChanged += (_, _) => RequestLayout();
        var tabDefinitions = new (ProjectSettingsTabKind Kind, string Key)[]
        {
            (ProjectSettingsTabKind.Manage, "ManageProjects"),
            (ProjectSettingsTabKind.Members, "Members"),
            (ProjectSettingsTabKind.Invitations, "Invitations"),
            (ProjectSettingsTabKind.Roles, "RolesAndPermissions"),
            (ProjectSettingsTabKind.Platforms, "Platforms"),
            (ProjectSettingsTabKind.Tags, "Tags")
        };
        foreach (var (kind, key) in tabDefinitions)
        {
            var item = new SettingsTabItem { Clickable = true, Enabled = true, Selected = kind == ProjectSettingsTabKind.Manage };
            Ui.Observe(item, () => { item.Text = Ui.T(key); item.AccessibleName = item.Text; });
            ProjectSettingsTabKind target = kind;
            item.Click += (_, _) => SelectSettingsTab(target);
            tabEntries[kind] = item;
            tabBar.AddItem(item);

            IProjectSettingsTabPanel? panel = kind switch
            {
                ProjectSettingsTabKind.Members => new ProjectMembersPanel(projects),
                ProjectSettingsTabKind.Invitations => new ProjectInvitationsPanel(invitationBackend),
                ProjectSettingsTabKind.Roles or ProjectSettingsTabKind.Platforms or ProjectSettingsTabKind.Tags
                    => new ProjectSettingsTabContent(projects, kind),
                _ => null
            };
            if (panel is Control panelControl)
            {
                panelControl.Visible = false;
                tabPanels[kind] = panel;
                panel.MessageRequested += text =>
                {
                    if (IsDisposed || activeSettingsTab != target) return;
                    message.Text = text;
                    message.Visible = true;
                    RequestLayout();
                };
                panel.ContentChanged += () =>
                {
                    if (!IsDisposed && activeSettingsTab == target) RequestLayout();
                };
                if (panel is ProjectSettingsTabContent roleContent && kind == ProjectSettingsTabKind.Roles)
                    roleContent.ChangeRoleRequested += (_, _) => SelectSettingsTab(ProjectSettingsTabKind.Members);
            }
        }
        footerBand = new FooterBand();
        summary = new Label
        {
            AutoSize = false,
            BackColor = UITheme.Neutral50,
            ForeColor = UITheme.AuthTextSecondary,
            Font = UITheme.FontAuthLabel,
            UseMnemonic = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Text = Ui.T("LoadingProjects2")
        };
        footerBand.Controls.Add(summary);

        Controls.AddRange([currentCard, activeCard, archivedCard, danger, footerBand, header, message, tabBar,
            .. tabPanels.Values.OfType<Control>()]);

        SizeChanged += (_, _) => RequestLayout();
        HandleCreated += (_, _) => RequestLayout();

        archive.Click += async (_, _) => await MutateAsync(false);
        delete.Click += async (_, _) => await MutateAsync(true);
        projects.Context.Changed += ContextChanged;
        SetBusy(true);
        RequestLayout();
    }

    private static TableLayoutPanel CreateRows() => new()
    {
        AutoSize = false,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Dock = DockStyle.None,
        ColumnCount = 1,
        RowCount = 0,
        Margin = Padding.Empty,
        Padding = Padding.Empty,
        BackColor = UITheme.White
    };

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    private void RequestLayout()
    {
        if (IsDisposed) return;
        if (arranging) { pendingLayout = true; return; }
        ArrangePage();
    }

    private void ArrangePage()
    {
        if (arranging || IsDisposed) return;
        if (ClientSize.Width <= S(96) || ClientSize.Height <= S(120)) return;
        arranging = true;
        SuspendLayout();
        try
        {
            pendingLayout = false;
            int marginX = S(32);
            int marginTop = S(20);
            int contentW = Math.Max(S(280), Math.Min(S(1440), ClientSize.Width - marginX * 2));
            int left = marginX + Math.Max(0, (ClientSize.Width - marginX * 2 - contentW) / 2);

            int cursor = marginTop;
            header.SetBounds(left, cursor, contentW, header.Height);
            cursor += header.Height + S(24);

            int tabWidth = Math.Min(contentW, tabBar.PreferredWidth);
            tabBar.SetBounds(left, cursor, tabWidth, tabBar.Height);
            tabBar.ArrangeItems(tabWidth);
            cursor += tabBar.Height;

            if (message.Visible)
            {
                int messageH = message.MeasureHeight(contentW);
                cursor += S(16);
                message.SetBounds(left, cursor, contentW, messageH);
                cursor += messageH;
            }
            else
            {
                message.SetBounds(left, cursor, contentW, 1);
            }

            int footerH = S(40);
            int footerTop = Math.Max(cursor + S(12), ClientSize.Height - S(20) - footerH);
            footerBand.SetBounds(0, footerTop, ClientSize.Width, footerH);
            footerBand.ContentLeft = left;
            footerBand.ContentWidth = contentW;
            footerBand.Invalidate();
            summary.SetBounds(left, 1, contentW, Math.Max(1, footerH - 2));

            // Trang cố định trong 1 màn hình: 3 nhóm Project xếp thành 3 cột dọc kiểu Bảng sản xuất,
            // mỗi cột tự cuộn bên trong khi danh sách dài; không cuộn toàn trang.
            int bodyTop = cursor + S(20);
            int bodyBottom = Math.Max(bodyTop + S(80), footerTop - S(12));
            int totalH = Math.Max(0, bodyBottom - bodyTop);
            int gap = S(16);

            SectionCard[] cards = [currentCard, activeCard, archivedCard];
            bool tabMode = activeSettingsTab != ProjectSettingsTabKind.Manage && !busy;
            var visibleCards = tabMode ? [] : cards.Where(card => card.Visible).ToArray();

            if (tabMode)
            {
                foreach (var card in cards) card.Visible = false;
                foreach (var panel in tabPanels.Values) ((Control)panel).Visible = false;
                var activePanel = tabPanels[activeSettingsTab];
                ((Control)activePanel).Visible = true;
                int panelH = Math.Clamp(activePanel.PreferredHeight(contentW), S(160), totalH);
                ((Control)activePanel).SetBounds(left, bodyTop, contentW, panelH);
                activePanel.ApplyLayout();
                danger.Visible = false;
                return;
            }
            foreach (var panel in tabPanels.Values) ((Control)panel).Visible = false;

            int dangerH = 0;
            if (danger.Visible) dangerH = Math.Min(danger.MeasureNaturalHeight(contentW), totalH);

            int columnsH = Math.Max(S(120), totalH - (danger.Visible ? dangerH + gap : 0));
            int columnGap = S(16);
            int count = Math.Max(1, visibleCards.Length);
            int columnW = Math.Max(S(160), (contentW - columnGap * (count - 1)) / count);

            int x = left;
            for (int i = 0; i < visibleCards.Length; i++)
            {
                SectionCard card = visibleCards[i];
                int width = i == visibleCards.Length - 1 ? left + contentW - x : columnW;
                card.SetBounds(x, bodyTop, width, columnsH);
                card.ApplyCardLayout();
                x += width + columnGap;
            }

            if (danger.Visible)
            {
                int dangerTop = bodyTop + columnsH + gap;
                danger.SetBounds(left, dangerTop, contentW, Math.Max(0, bodyBottom - dangerTop));
                danger.RefreshLayout();
            }
        }
        finally
        {
            ResumeLayout(false);
            arranging = false;
            if (pendingLayout && !IsDisposed)
            {
                pendingLayout = false;
                if (IsHandleCreated) BeginInvoke(new Action(RequestLayout));
                else if (layoutRetryBudget++ < 8) RequestLayout();
                else layoutRetryBudget = 0;
            }
            else layoutRetryBudget = 0;
        }
    }

    private void ClearRows(TableLayoutPanel rows)
    {
        foreach (Control control in rows.Controls.Cast<Control>().ToArray())
        {
            rows.Controls.Remove(control);
            control.Dispose();
        }
        rows.RowStyles.Clear();
        rows.RowCount = 0;
    }

    private void AddEmptyRows(TableLayoutPanel rows)
    {
        UiTheme.AddRow(rows, new Label
        {
            Text = rows == currentRows ? Ui.T("NoProjectSelected3") : Ui.T("NoProjectsInThisGroup"),
            AutoSize = true,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.White,
            Padding = new Padding(S(20), S(18), S(20), S(18)),
            Margin = Padding.Empty
        });
    }

    private void ResetCardsForData()
    {
        bool showCards = activeSettingsTab == ProjectSettingsTabKind.Manage;
        currentCard.Visible = showCards;
        activeCard.Visible = showCards;
        archivedCard.Visible = showCards;
        activeCard.Title = Ui.T("ActiveProjects");
        bool owner = showCards && loadedCurrent is { CurrentUserRole: "OWNER", Status: "ACTIVE" } &&
            projects.Context.Current is { Role: ProjectRole.Owner } current && current.ProjectId == loadedCurrent.ProjectId;
        danger.Visible = owner;
    }

    private ProjectListRowControl AddProject(TableLayoutPanel rows, ProjectListItem item, bool current)
    {
        var row = new ProjectListRowControl
        {
            Text = item.Name,
            Subtitle = Ui.Label(item.CurrentUserRole),
            IsCurrent = current,
            Badge = current ? Ui.T("Open") : item.Status == "ACTIVE" ? Ui.T("Active2") : Ui.T("Archived"),
            SelectableProject = item.Status == "ACTIVE",
            TabStop = item.Status == "ACTIVE",
            Tag = item.ProjectId,
            AccessibleName = item.Name + (current ? Ui.T("CurrentProject2") : ""),
            AccessibleDescription = item.Status,
            Height = S(64)
        };
        if (!row.SelectableProject) row.Cursor = Cursors.Default;
        row.Click += (_, _) => SelectRequested?.Invoke(item.ProjectId);
        int rowHeight = row.Height;
        int rowIndex = rows.RowCount;
        UiTheme.AddRow(rows, row, 0);
        if (rowIndex < rows.RowStyles.Count)
        {
            rows.RowStyles[rowIndex].SizeType = SizeType.Absolute;
            rows.RowStyles[rowIndex].Height = rowHeight;
        }
        if (ReferenceEquals(rows, archivedRows) && item.CurrentUserRole == "OWNER")
        {
            var restore = new SettingsActionButton
            {
                Name = $"restoreProject_{item.ProjectId}",
                Text = Ui.T("Restore"),
                Kind = SettingsButtonKind.Secondary,
                Width = 112,
                Height = 36,
                Anchor = AnchorStyles.Right,
                Margin = new(0, 0, 16, 0),
                TabIndex = 0
            };
            restore.Click += async (_, _) =>
            {
                restore.Enabled = false;
                try { await RestoreArchivedProjectAsync(item); }
                finally { if (!restore.IsDisposed) restore.Enabled = true; }
            };
            rows.Controls.Add(restore, 1, rowIndex);
        }
        return row;
    }

    private void SetBusy(bool value)
    {
        busy = value;
        message.Visible = !string.IsNullOrEmpty(message.Text);
        bool owner = loadedCurrent is { CurrentUserRole: "OWNER", Status: "ACTIVE" } &&
            projects.Context.Current is { Role: CreatorFlow.Models.Enums.ProjectRole.Owner } current && current.ProjectId == loadedCurrent.ProjectId;
        foreach (var entry in tabEntries) entry.Value.Enabled = !value && uncertainTarget is null;
        danger.Visible = owner;
        archive.Enabled = delete.Enabled = owner && !value && uncertainTarget is null;
        targetName.Text = loadedCurrent is null ? "" : Ui.T("CurrentProject3") + loadedCurrent.Name;
        danger.RefreshLayout();
        RequestLayout();
    }

    public async Task LoadProjectAsync()
    {
        int version = ++sequence;
        long generation = projects.Context.Generation;
        var current = projects.Context.Current;
        bool Valid() => !IsDisposed && !lifetime.IsCancellationRequested && version == sequence && generation == projects.Context.Generation;
        loadedCurrent = null;
        SetBusy(true);
        message.Text = string.Empty;
        message.Visible = false;
        summary.Text = Ui.T("LoadingProjects2");
        bool showSkeleton = !new[] { currentRows, activeRows, archivedRows }.Any(r => r.Controls.OfType<ProjectListRowControl>().Any());
        if (showSkeleton)
        {
            currentCard.Visible = false;
            archivedCard.Visible = false;
            activeCard.Visible = true;
            activeCard.Title = Ui.T("LoadingProjects");
            activeCard.Count = 0;
            ClearRows(activeRows);
            for (int i = 0; i < 3; i++)
                UiTheme.AddRow(activeRows, new SkeletonRow { Height = S(64), ShowDivider = i < 2 }, 0);
        }
        try
        {
            var result = await projects.ListAsync(lifetime.Token);
            if (!Valid()) return;
            ResetCardsForData();
            foreach (var rows in new[] { currentRows, activeRows, archivedRows }) ClearRows(rows);
            loadedCurrent = null;
            var details = new List<(ProjectListItem Item, ProjectListRowControl Label)>();
            foreach (var item in result.Items.OrderBy(item => item.ProjectId == current?.ProjectId ? 0 : 1))
            {
                bool isCurrent = item.ProjectId == current?.ProjectId && item.Status == "ACTIVE";
                var rows = isCurrent ? currentRows : item.Status == "ACTIVE" ? activeRows : archivedRows;
                details.Add((item, AddProject(rows, item, isCurrent)));
            }
            foreach (var rows in new[] { currentRows, activeRows, archivedRows })
            {
                if (rows.Controls.OfType<ProjectListRowControl>().LastOrDefault() is { } last) last.ShowDivider = false;
                if (rows.Controls.Count == 0) AddEmptyRows(rows);
            }
            foreach (var (rows, card) in counts)
            {
                int total = rows.Controls.OfType<ProjectListRowControl>().Count();
                card.Count = total;
            }
            summary.Text = result.Items.Count == 0 ? Ui.T("NoProjectsYet") : string.Format(Ui.T("ProjectSettingsControl_TotalProjects"), result.Items.Count);
            message.Text = string.Empty;
            message.Visible = false;
            RequestLayout();
            foreach (var (item, label) in details)
            {
                try
                {
                    var detail = await projects.GetAsync(item.ProjectId, lifetime.Token);
                    if (!Valid()) return;
                    label.Subtitle = string.IsNullOrWhiteSpace(detail.Description) ? Ui.Label(item.CurrentUserRole) : Ui.Label(item.CurrentUserRole) + " · " + detail.Description;
                    if (detail.ProjectId == current?.ProjectId) loadedCurrent = detail;
                    if (detail.ProjectId == current?.ProjectId && detail.Status != "ACTIVE")
                    { ProjectUnavailable?.Invoke(detail.ProjectId); return; }
                }
                catch (Exception error) when (error is ApiException or ApiBusinessException)
                {
                    if (!Valid()) return;
                    label.Subtitle = Ui.Label(item.CurrentUserRole) + Ui.T("UnableToLoadDetailsSelectRefresh");
                    if (error is ApiBusinessException invalid && item.ProjectId == current?.ProjectId && invalid.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Conflict)
                    { ProjectUnavailable?.Invoke(item.ProjectId); return; }
                }
            }
            if (!Valid()) return;
            if (current is not null && !result.Items.Any(item => item.ProjectId == current.ProjectId))
            {
                try { await projects.AccessAsync(current.ProjectId, lifetime.Token); }
                catch (ApiBusinessException invalid) when (invalid.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Conflict)
                { if (Valid()) ProjectUnavailable?.Invoke(current.ProjectId); return; }
                if (!Valid()) return;
            }
            if (uncertainTarget is { } target)
            {
                var actual = result.Items.FirstOrDefault(item => item.ProjectId == target);
                if (uncertainRestore)
                {
                    message.Text = actual is null
                        ? Ui.T("YouNoLongerHaveAccessToThis")
                        : string.Format(Ui.T("ProjectSettingsControl_RestoreStatus"), actual.Name, actual.Status);
                    if (actual is null || actual.Status is "ACTIVE" or "ARCHIVED")
                    {
                        uncertainTarget = null;
                        uncertainRestore = false;
                    }
                }
                else
                {
                    message.Text = actual is null ? Ui.T("YouNoLongerHaveAccessToThis") : string.Format(Ui.T("ProjectSettingsControl_VerifiedStatus"), actual.Name, actual.Status);
                    if (actual is null || actual.Status == "ARCHIVED") { uncertainTarget = null; if (current?.ProjectId == target) ProjectUnavailable?.Invoke(target); }
                    else if (loadedCurrent?.ProjectId == target && loadedCurrent.Status == "ACTIVE")
                    { uncertainTarget = null; message.Text += Ui.T("ConfirmAgainToContinue"); }
                }
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (Valid())
            {
                summary.Text = Ui.T("CouldNotLoadProjects2");
                message.Text = Ui.Error(error) + " Chọn Làm mới / Thử lại để đọc trạng thái; không tự gửi lại thao tác.";
                if (showSkeleton)
                {
                    ResetCardsForData();
                    foreach (var rows in new[] { currentRows, activeRows, archivedRows })
                    {
                        ClearRows(rows);
                        AddEmptyRows(rows);
                        if (counts.TryGetValue(rows, out var card)) card.Count = 0;
                    }
                }
            }
        }
        finally
        {
            if (Valid())
            {
                SetBusy(false);
                if (activeSettingsTab != ProjectSettingsTabKind.Manage) await LoadSettingsTabAsync(activeSettingsTab);
            }
        }
    }

    private const int WmSetRedraw = 0x000B;

    private void SelectSettingsTab(ProjectSettingsTabKind kind)
    {
        if (IsDisposed) return;
        if (activeSettingsTab == kind && tabEntries.TryGetValue(kind, out var currentEntry) && currentEntry.Selected)
            return;

        activeSettingsTab = kind;
        foreach (var entry in tabEntries) entry.Value.Selected = entry.Key == kind;

        bool canFreeze = IsHandleCreated && !IsDisposed;
        if (canFreeze)
            ProjectSettingsCardPanel.SendMessage(Handle, WmSetRedraw, IntPtr.Zero, IntPtr.Zero);
        try
        {
            message.Text = string.Empty;
            message.Visible = false;
            ResetCardsForData();
            // Khởi tạo trạng thái tải đồng bộ của tab ngay bên trong khối đóng băng WM_SETREDRAW
            // để khung thẻ được đo chiều cao và vẽ trọn vẹn trong đúng 1 khung hình duy nhất, không nháy co giãn 2 nhịp.
            if (kind != ProjectSettingsTabKind.Manage) _ = LoadSettingsTabAsync(kind);
            RequestLayout();
        }
        finally
        {
            if (canFreeze && !IsDisposed && IsHandleCreated)
            {
                ProjectSettingsCardPanel.SendMessage(Handle, WmSetRedraw, new IntPtr(1), IntPtr.Zero);
                Invalidate(true);
                Update();
            }
        }
    }

    private async Task LoadSettingsTabAsync(ProjectSettingsTabKind kind)
    {
        if (IsDisposed || busy || lifetime.IsCancellationRequested) return;
        if (projects.Context.Current is not { } current)
        {
            if (activeSettingsTab == kind)
            {
                message.Text = Ui.T("NoProjectSelected3");
                message.Visible = true;
                RequestLayout();
            }
            return;
        }
        if (kind == ProjectSettingsTabKind.Manage) return;
        var panel = tabPanels[kind];
        if (panel.IsLoadedFor(current.ProjectId, current.Role))
        {
            if (activeSettingsTab == kind) RequestLayout();
            return;
        }
        if (inflightTabLoads.TryGetValue(kind, out var running) && !running.Task.IsCompleted &&
            running.ProjectId == current.ProjectId && running.Role == current.Role)
        {
            await running.Task;
            return;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, tabLoadLifetime.Token);
        Task loadTask = panel.LoadAsync(current.Role, current.ProjectId, linked.Token);
        inflightTabLoads[kind] = (current.ProjectId, current.Role, loadTask);
        try
        {
            await loadTask;
            if (!IsDisposed && activeSettingsTab == kind) RequestLayout();
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested || lifetime.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            panel.InvalidateCache();
            if (!IsDisposed && activeSettingsTab == kind)
            {
                message.Text = ProjectSettingsErrorClassifier.Message(error);
                message.Visible = true;
                RequestLayout();
            }
        }
        finally
        {
            if (inflightTabLoads.TryGetValue(kind, out var entry) && ReferenceEquals(entry.Task, loadTask))
                inflightTabLoads.Remove(kind);
        }
    }

    private async Task MutateAsync(bool deleting)
    {
        var current = projects.Context.Current;
        if (busy || uncertainTarget is not null || current is null || loadedCurrent is null || loadedCurrent.ProjectId != current.ProjectId || loadedCurrent.CurrentUserRole != "OWNER" || current.Role != CreatorFlow.Models.Enums.ProjectRole.Owner) return;
        long generation = projects.Context.Generation; int version = ++sequence; bool sent = false;
        bool Valid() => !IsDisposed && !lifetime.IsCancellationRequested && version == sequence && generation == projects.Context.Generation && projects.Context.Current?.ProjectId == current.ProjectId;
        SetBusy(true);
        try
        {
            var latest = await projects.GetAsync(current.ProjectId, lifetime.Token);
            if (!Valid()) return;
            loadedCurrent = latest;
            if (latest.CurrentUserRole != "OWNER" || latest.Status != "ACTIVE") { message.Text = Ui.T("YouCanNoLongerChangeThisProject"); return; }
            if (deleting)
            {
                using var confirm = new DeleteProjectDialog(latest.Name);
                if (confirm.ShowProjectDialog(this) != DialogResult.OK || !Valid()) return;
                sent = true; await projects.DeleteAsync(current.ProjectId, lifetime.Token);
            }
            else
            {
                using var confirm = new ArchiveProjectDialog(latest.Name);
                if (confirm.ShowProjectDialog(this) != DialogResult.OK || !Valid()) return;
                sent = true; await projects.ArchiveAsync(current.ProjectId, lifetime.Token);
            }
            if (Valid()) ProjectUnavailable?.Invoke(current.ProjectId);
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (!Valid()) return;
            message.Text = Ui.Error(error);
            if (sent && (error is ApiException || error is ApiBusinessException unavailable && (int)unavailable.StatusCode >= 500))
            { uncertainTarget = current.ProjectId; uncertainRestore = false; message.Text = Ui.T("CheckStatus"); await LoadProjectAsync(); }
            else if (error is ApiBusinessException invalid && invalid.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict) ProjectUnavailable?.Invoke(current.ProjectId);
            else if (error is ApiBusinessException denied && denied.StatusCode == HttpStatusCode.Forbidden)
            { loadedCurrent = null; await LoadProjectAsync(); }
        }
        finally { if (Valid()) SetBusy(false); }
    }

    private async Task RestoreArchivedProjectAsync(ProjectListItem item)
    {
        if (busy || uncertainTarget is not null || IsDisposed || lifetime.IsCancellationRequested || item.CurrentUserRole != "OWNER") return;
        using (var confirm = new RestoreProjectDialog(item.Name))
        {
            if (confirm.ShowProjectDialog(this) != DialogResult.OK || IsDisposed || lifetime.IsCancellationRequested) return;
        }

        var current = projects.Context.Current;
        long generation = projects.Context.Generation;
        int version = ++sequence;
        bool sent = false;
        bool Valid() => !IsDisposed && !lifetime.IsCancellationRequested && version == sequence &&
            generation == projects.Context.Generation && projects.Context.Current?.ProjectId == current?.ProjectId;
        SetBusy(true);
        try
        {
            var latest = await projects.GetAsync(item.ProjectId, lifetime.Token);
            if (!Valid()) return;
            if (latest.CurrentUserRole != "OWNER" || latest.Status != "ARCHIVED")
            {
                message.Text = Ui.T("TheProjectStatusOrYourRestorePermission");
                await LoadProjectAsync();
                return;
            }

            sent = true;
            await projects.RestoreAsync(item.ProjectId, lifetime.Token);
            if (Valid()) await LoadProjectAsync();
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (!Valid()) return;
            message.Text = Ui.Error(error);
            if (sent && (error is ApiException || error is ApiBusinessException unavailable && (int)unavailable.StatusCode >= 500))
            {
                uncertainTarget = item.ProjectId;
                uncertainRestore = true;
                message.Text = Ui.T("CheckStatus");
                await LoadProjectAsync();
            }
            else if (error is ApiBusinessException denied && denied.StatusCode == HttpStatusCode.Forbidden)
            {
                await LoadProjectAsync();
            }
            else if (error is ApiBusinessException invalid && invalid.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict)
            {
                await LoadProjectAsync();
            }
        }
        finally { if (Valid()) SetBusy(false); }
    }

    private async void ContextChanged(object? sender, EventArgs e)
    {
        if (IsDisposed) return;
        tabLoadLifetime.Cancel();
        tabLoadLifetime.Dispose();
        tabLoadLifetime = new CancellationTokenSource();
        foreach (var panel in tabPanels.Values) panel.ClearContent();
        loadedCurrent = null;
        SetBusy(true);
        await LoadProjectAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !released)
        {
            released = true;
            projects.Context.Changed -= ContextChanged;
            lifetime.Cancel();
            lifetime.Dispose();
            tabLoadLifetime.Cancel();
            tabLoadLifetime.Dispose();
        }
        base.Dispose(disposing);
    }

    // ---------- UI phụ trợ ----------

    internal static GraphicsPath CreateTopRoundedPath(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        if (bounds.Width <= 0 || bounds.Height <= 0) return path;
        int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (d <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }
        float r = d / 2f;
        path.AddLine(bounds.Left, bounds.Bottom, bounds.Left, bounds.Top + r);
        path.AddArc(new Rectangle(bounds.Left, bounds.Top, d, d), 180, 90);
        path.AddLine(bounds.Left + r, bounds.Top, bounds.Right - r, bounds.Top);
        path.AddArc(new Rectangle(bounds.Right - d, bounds.Top, d, d), 270, 90);
        path.AddLine(bounds.Right, bounds.Top + r, bounds.Right, bounds.Bottom);
        path.CloseFigure();
        return path;
    }

    internal static GraphicsPath CreateBottomRoundedPath(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        if (bounds.Width <= 0 || bounds.Height <= 0) return path;
        int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (d <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }
        float r = d / 2f;
        path.AddLine(bounds.Left, bounds.Top, bounds.Right, bounds.Top);
        path.AddLine(bounds.Right, bounds.Top, bounds.Right, bounds.Bottom - r);
        path.AddArc(new Rectangle(bounds.Right - d, bounds.Bottom - d, d, d), 0, 90);
        path.AddLine(bounds.Right - r, bounds.Bottom, bounds.Left + r, bounds.Bottom);
        path.AddArc(new Rectangle(bounds.Left, bounds.Bottom - d, d, d), 90, 90);
        path.AddLine(bounds.Left, bounds.Bottom - r, bounds.Left, bounds.Top);
        path.CloseFigure();
        return path;
    }

    private sealed class SectionCard : Panel
    {
        private readonly TableLayoutPanel rows;
        private readonly Panel clipHost;
        private readonly ThinScrollBarControl scrollBar;
        private string title;
        private int count;
        private bool syncing;
        private int rowsHeight;
        private int bodyHeight;
        private int scrollY;
        private int lastNaturalBody = -1;

        public event EventHandler? LayoutChanged;

        public string Title { get => title; set { title = value; Invalidate(); } }
        public int Count { get => count; set { count = value; Invalidate(); } }
        public int ScrollOffset => scrollY;

        public SectionCard(string title, TableLayoutPanel rows)
        {
            this.title = title;
            this.rows = rows;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            Margin = Padding.Empty;
            Padding = Padding.Empty;

            clipHost = new Panel
            {
                BackColor = UITheme.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            scrollBar = new ThinScrollBarControl();
            scrollBar.ScrollRequested += ScrollTo;

            rows.Dock = DockStyle.None;
            rows.AutoSize = false;
            rows.Margin = Padding.Empty;
            rows.Padding = Padding.Empty;
            rows.BackColor = UITheme.White;
            clipHost.Controls.Add(rows);
            Controls.Add(clipHost);
            Controls.Add(scrollBar);
            scrollBar.BringToFront();

            rows.ControlAdded += (_, _) => ApplyCardLayout();
            rows.ControlRemoved += (_, _) => ApplyCardLayout();
            rows.Layout += (_, _) => { if (!syncing) ApplyCardLayout(); };
            rows.SizeChanged += (_, _) => { if (!syncing) ApplyCardLayout(); };

            Wire(this);
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        private void Wire(Control control)
        {
            control.MouseWheel += CardMouseWheel;
            control.MouseEnter += (_, _) => UpdateHover();
            control.MouseLeave += (_, _) => UpdateHover();
            control.Enter += (_, _) => EnsureChildVisible(control);
            control.ControlAdded += (_, e) => { if (e.Control is { } child) Wire(child); };
            foreach (Control child in control.Controls) Wire(child);
        }

        private void CardMouseWheel(object? sender, MouseEventArgs e)
        {
            if (e.Delta == 0) return;
            int lines = SystemInformation.MouseWheelScrollLines;
            if (lines <= 0) lines = 3;
            int step = Math.Max(S(48), S(18) * lines);
            ScrollTo(scrollY - (int)Math.Round(e.Delta / 120.0 * step));
            scrollBar.SetHostHovered(true);
        }

        private void UpdateHover()
        {
            if (IsDisposed || !IsHandleCreated) return;
            bool inside = ClientRectangle.Contains(PointToClient(Cursor.Position));
            scrollBar.SetHostHovered(inside);
        }

        private void ScrollTo(int value)
        {
            if (syncing) return;
            int max = Math.Max(0, rowsHeight - bodyHeight);
            int next = Math.Clamp(value, 0, max);
            if (next != scrollY)
            {
                scrollY = next;
                if (rows.Top != -scrollY) rows.Top = -scrollY;
            }
            scrollBar.UpdateMetrics(rowsHeight, bodyHeight, scrollY);
        }

        private void EnsureChildVisible(Control control)
        {
            if (syncing || rowsHeight <= 0) return;
            int y = 0;
            Control? current = control;
            while (current is not null && current != rows)
            {
                y += current.Top;
                current = current.Parent;
            }
            if (current != rows) return;
            int bottom = y + control.Height;
            int pad = S(4);
            if (y - scrollY < 0) ScrollTo(y - pad);
            else if (bottom - scrollY > bodyHeight) ScrollTo(bottom - bodyHeight + pad);
        }

        private int NaturalBodyHeight(int innerW) =>
            Math.Max(1, rows.GetPreferredSize(new Size(innerW, 0)).Height);

        public void ApplyCardLayout()
        {
            if (syncing || Width <= 2 || Height <= 1) return;
            syncing = true;
            int naturalBody = 1;
            try
            {
                int innerW = Math.Max(1, Width - 2);
                int headerH = S(48);
                bodyHeight = Math.Max(0, Height - headerH - 1);
                naturalBody = NaturalBodyHeight(innerW);
                rowsHeight = naturalBody;
                int maxScroll = Math.Max(0, rowsHeight - bodyHeight);
                scrollY = Math.Clamp(scrollY, 0, maxScroll);

                int gutter = S(12);
                clipHost.SetBounds(1, headerH, innerW, bodyHeight);
                clipHost.Region?.Dispose();
                clipHost.Region = null;
                if (bodyHeight > 0)
                {
                    using var clipPath = CreateBottomRoundedPath(new Rectangle(0, 0, innerW, bodyHeight), Math.Max(1, S(12) - 1));
                    clipHost.Region = new Region(clipPath);
                }
                rows.SetBounds(0, -scrollY, innerW, Math.Max(1, rowsHeight));
                scrollBar.SetBounds(1 + innerW - gutter, headerH + S(4), gutter, Math.Max(0, bodyHeight - S(8)));
                scrollBar.UpdateMetrics(rowsHeight, bodyHeight, scrollY);
            }
            finally { syncing = false; }

            bool naturalChanged = naturalBody != lastNaturalBody;
            lastNaturalBody = naturalBody;
            Invalidate();
            if (naturalChanged) LayoutChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            ApplyCardLayout();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.Neutral50);

            int radius = S(12);
            int headerH = S(48);
            int pad = S(20);
            var full = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var cardPath = UITheme.CreateRoundedRectanglePath(full, radius))
            {
                using (var fill = new SolidBrush(UITheme.White)) g.FillPath(fill, cardPath);
                using (var headerPath = CreateTopRoundedPath(new Rectangle(0, 0, Width - 1, headerH), radius))
                using (var headerFill = new SolidBrush(UITheme.Neutral50))
                    g.FillPath(headerFill, headerPath);
                using (var divider = new Pen(UITheme.Neutral200, 1f))
                    g.DrawLine(divider, 1, headerH - 1, Width - 2, headerH - 1);
                using (var border = new Pen(UITheme.Neutral200, 1f))
                    g.DrawPath(border, cardPath);
            }

            int pillW = 0;
            if (count > 0)
            {
                string label = count.ToString();
                Size textSize = TextRenderer.MeasureText(label, UITheme.FontAuthLabel, Size.Empty, TextFormatFlags.NoPadding);
                pillW = Math.Max(S(26), textSize.Width + S(16));
                int pillH = S(22);
                var pillRect = new Rectangle(Width - pad - pillW, (headerH - pillH) / 2, pillW, pillH);
                using var pillPath = UITheme.CreateRoundedRectanglePath(pillRect, S(6));
                using var pillFill = new SolidBrush(UITheme.Neutral100);
                g.FillPath(pillFill, pillPath);
                TextRenderer.DrawText(g, label, UITheme.FontAuthLabel, pillRect, UITheme.Neutral600,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            int titleW = Math.Max(1, Width - pad * 2 - (pillW > 0 ? pillW + S(12) : 0));
            TextRenderer.DrawText(g, title, UITheme.FontAuthBodySemibold, new Rectangle(pad, 0, titleW, headerH),
                UITheme.AuthTextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    private sealed class SkeletonRow : Control
    {
        public bool ShowDivider { get; set; } = true;

        public SkeletonRow()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UITheme.White;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UITheme.White);
            float scale = DeviceDpi / 96f;
            int S(int v) => (int)Math.Round(v * scale);
            int pad = S(20), avatar = S(36), y = (Height - avatar) / 2;
            using (var path = UITheme.CreateRoundedRectanglePath(new Rectangle(pad, y, avatar, avatar), S(10)))
            using (var fill = new SolidBrush(UITheme.Neutral100))
                g.FillPath(fill, path);
            int textX = pad + avatar + S(12);
            int bar1W = Math.Min(S(220), Math.Max(S(80), (Width - textX - pad) * 2 / 5));
            int bar2W = Math.Min(S(150), Math.Max(S(60), (Width - textX - pad) / 4));
            using (var fill = new SolidBrush(UITheme.Neutral100))
            {
                using (var path = UITheme.CreateRoundedRectanglePath(new Rectangle(textX, S(16), bar1W, S(12)), S(6)))
                    g.FillPath(fill, path);
                using (var path = UITheme.CreateRoundedRectanglePath(new Rectangle(textX, S(36), bar2W, S(10)), S(5)))
                    g.FillPath(fill, path);
            }
            if (ShowDivider)
            {
                using var line = new Pen(UITheme.Neutral100, 1f);
                g.DrawLine(line, pad, Height - 1, Width - pad, Height - 1);
            }
        }
    }

    private sealed class StatusBanner : Label
    {
        public StatusBanner()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            BackColor = UITheme.White;
            Font = UITheme.FontAuthBody;
            UseMnemonic = false;
        }

        public int MeasureHeight(int width)
        {
            if (string.IsNullOrEmpty(Text)) return 40;
            int textW = Math.Max(40, width - 28);
            int textH = TextRenderer.MeasureText(Text, Font, new Size(textW, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            return Math.Max(40, textH + 20);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.Neutral50);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UITheme.CreateRoundedRectanglePath(rect, 8))
            using (var fill = new SolidBrush(UITheme.White))
            using (var pen = new Pen(UITheme.Neutral200, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(14, 0, Math.Max(1, Width - 28), Height),
                UITheme.Neutral600,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    private sealed class DangerCard : Panel
    {
        private readonly Panel body;
        private readonly Label target;
        private readonly DangerActionRow archiveRow;
        private readonly DangerActionRow deleteRow;
        private bool syncing;

        public event EventHandler? LayoutChanged;

        public DangerCard(Label target, Button archive, Button delete)
        {
            this.target = target;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
            target.BackColor = UITheme.White;
            archiveRow = new DangerActionRow(Ui.T("ArchiveProject"), Ui.T("StopWorkingOnThisProjectAndKeep"), UITheme.AuthTextPrimary, archive);
            deleteRow = new DangerActionRow(Ui.T("DeleteProject"), Ui.T("PermanentlyDeleteThisProjectAndItsData"), UITheme.Danger, delete);
            body = new Panel { BackColor = UITheme.White, Margin = Padding.Empty, Padding = Padding.Empty };
            body.Controls.AddRange([target, archiveRow, deleteRow]);
            Controls.Add(body);
            target.TextChanged += (_, _) => RefreshLayout();
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        public int MeasureNaturalHeight(int cardWidth)
        {
            int innerW = Math.Max(1, cardWidth - 2);
            int headerH = S(50);
            int pad = S(20);
            int y = 0;
            if (!string.IsNullOrEmpty(target.Text))
            {
                int textW = Math.Max(1, innerW - pad * 2);
                Size measured = TextRenderer.MeasureText(target.Text, target.Font, new Size(textW, 0),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                y += measured.Height + S(24);
            }
            y += archiveRow.MeasureRowHeight(innerW);
            y += deleteRow.MeasureRowHeight(innerW);
            return headerH + Math.Max(1, y) + 1;
        }

        public void RefreshLayout()
        {
            if (syncing || Width <= 2) return;
            syncing = true;
            int previous = Height;
            try
            {
                int innerW = Math.Max(1, Width - 2);
                int headerH = S(50);
                int pad = S(20);
                int y = 0;

                if (!string.IsNullOrEmpty(target.Text))
                {
                    int textW = Math.Max(1, innerW - pad * 2);
                    Size measured = TextRenderer.MeasureText(target.Text, target.Font, new Size(textW, 0),
                        TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                    target.SetBounds(pad, S(12), textW, measured.Height);
                    target.Visible = true;
                    y += measured.Height + S(24);
                }
                else
                {
                    target.SetBounds(pad, 0, 1, 1);
                    target.Visible = false;
                }

                archiveRow.SetBounds(0, y, innerW, 1);
                archiveRow.RefreshLayout();
                y += archiveRow.Height;
                deleteRow.SetBounds(0, y, innerW, 1);
                deleteRow.RefreshLayout();
                y += deleteRow.Height;

                int bodyH = Math.Max(1, y);
                body.SetBounds(1, headerH, innerW, bodyH);
                using var clipPath = CreateBottomRoundedPath(new Rectangle(0, 0, innerW, bodyH), Math.Max(1, S(12) - 1));
                body.Region?.Dispose();
                body.Region = new Region(clipPath);

                int wanted = headerH + bodyH + 1;
                if (Height != wanted) Height = wanted;
            }
            finally { syncing = false; }
            if (Height != previous) LayoutChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            RefreshLayout();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.Neutral50);

            int radius = S(12);
            int headerH = S(50);
            int pad = S(20);
            var borderColor = ColorTranslator.FromHtml("#FECACA");
            var full = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var cardPath = UITheme.CreateRoundedRectanglePath(full, radius))
            {
                using (var fill = new SolidBrush(UITheme.White)) g.FillPath(fill, cardPath);
                using (var headerPath = CreateTopRoundedPath(new Rectangle(0, 0, Width - 1, headerH), radius))
                using (var headerFill = new SolidBrush(ColorTranslator.FromHtml("#FEF2F2")))
                    g.FillPath(headerFill, headerPath);
                using (var divider = new Pen(borderColor, 1f))
                    g.DrawLine(divider, 1, headerH - 1, Width - 2, headerH - 1);
                using (var border = new Pen(borderColor, 1f))
                    g.DrawPath(border, cardPath);
            }

            int dot = S(8);
            int cy = headerH / 2;
            using (var brush = new SolidBrush(UITheme.Danger))
                g.FillEllipse(brush, pad, cy - dot / 2, dot, dot);
            TextRenderer.DrawText(g, Ui.T("DangerZone"), UITheme.FontAuthBodySemibold,
                new Rectangle(pad + dot + S(10), 0, Math.Max(1, Width - pad * 2 - dot - S(10)), headerH),
                ColorTranslator.FromHtml("#B91C1C"),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    private sealed class DangerActionRow : Panel
    {
        private readonly string title;
        private readonly string description;
        private readonly Button action;
        private readonly Label titleLabel;
        private readonly Label descLabel;
        private bool syncing;

        public DangerActionRow(string title, string description, Color titleColor, Button action)
        {
            this.title = title;
            this.description = description;
            this.action = action;
            BackColor = UITheme.White;
            titleLabel = new Label { Text = title, AutoSize = false, Font = UITheme.FontAuthBodySemibold, ForeColor = titleColor, BackColor = UITheme.White, UseMnemonic = false };
            descLabel = new Label { Text = description, AutoSize = false, Font = UITheme.FontAuthBody, ForeColor = UITheme.AuthTextSecondary, BackColor = UITheme.White, UseMnemonic = false };
            Controls.Add(titleLabel);
            Controls.Add(descLabel);
            Controls.Add(action);
        }

        public int MeasureRowHeight(int width)
        {
            if (width <= 2) return 1;
            float scale = DeviceDpi / 96f;
            int S(int v) => (int)Math.Round(v * scale);
            int padX = S(20), padY = S(16), gap = S(16);
            int actionW = action.Width, actionH = action.Height;
            int infoW = Math.Max(S(80), width - padX * 2 - actionW - gap);
            int titleH = TextRenderer.MeasureText(title, UITheme.FontAuthBodySemibold, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Height + S(2);
            int descH = TextRenderer.MeasureText(description, UITheme.FontAuthBody, new Size(infoW, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            int infoH = titleH + S(4) + descH;
            return Math.Max(actionH, infoH) + padY * 2;
        }

        public void RefreshLayout()
        {
            if (syncing || Width <= 2) return;
            syncing = true;
            try
            {
                float scale = DeviceDpi / 96f;
                int S(int v) => (int)Math.Round(v * scale);
                int padX = S(20), padY = S(16), gap = S(16);
                int actionW = action.Width, actionH = action.Height;
                int infoW = Math.Max(S(80), Width - padX * 2 - actionW - gap);
                int titleH = TextRenderer.MeasureText(title, UITheme.FontAuthBodySemibold, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Height + S(2);
                int descH = TextRenderer.MeasureText(description, UITheme.FontAuthBody, new Size(infoW, 0),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                int infoH = titleH + S(4) + descH;
                int rowH = Math.Max(actionH, infoH) + padY * 2;
                titleLabel.SetBounds(padX, padY, infoW, titleH);
                descLabel.SetBounds(padX, padY + titleH + S(4), infoW, descH);
                action.Location = new Point(Width - padX - actionW, (rowH - actionH) / 2);
                if (Height != rowH) Height = rowH;
            }
            finally { syncing = false; }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            RefreshLayout();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var pen = new Pen(UITheme.Neutral100, 1f);
            int pad = (int)Math.Round(20 * DeviceDpi / 96f);
            e.Graphics.DrawLine(pen, pad, 0, Math.Max(0, Width - pad), 0);
        }
    }

    private sealed class SettingsTabBar : Panel
    {
        private readonly List<SettingsTabItem> items = [];

        public event EventHandler? LayoutChanged;

        public SettingsTabBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UITheme.Neutral50;
            Height = 44;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
        }

        public int PreferredWidth
        {
            get
            {
                int inset = S(4), gap = S(4);
                int total = inset * 2;
                for (int i = 0; i < items.Count; i++) total += items[i].MeasureWidth + (i > 0 ? gap : 0);
                return total;
            }
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        public void AddItem(SettingsTabItem item)
        {
            items.Add(item);
            Controls.Add(item);
            item.TextChanged += (_, _) => { ArrangeItems(Width); LayoutChanged?.Invoke(this, EventArgs.Empty); };
        }

        public void ArrangeItems(int width)
        {
            if (width <= 2) return;
            int inset = S(4), gap = S(4), itemH = S(36);
            int x = inset, y = inset, rows = 1;
            foreach (var item in items)
            {
                int w = Math.Max(S(40), item.MeasureWidth);
                if (x > inset && x + w > width - inset)
                {
                    x = inset;
                    y += itemH + S(2);
                    rows++;
                }
                item.SetBounds(x, y, w, itemH);
                x += w + gap;
            }
            int wanted = inset * 2 + rows * itemH + (rows - 1) * S(2);
            if (Height != wanted) Height = wanted;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? UITheme.Neutral50);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = UITheme.CreateRoundedRectanglePath(rect, S(8));
            using var fill = new SolidBrush(UITheme.White);
            using var pen = new Pen(UITheme.Neutral200, 1f);
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }
    }

    private sealed class SettingsTabItem : Label
    {
        private bool selected;
        private bool clickable;
        private Color fillColor = UITheme.White;
        private Color targetFill = UITheme.White;

        public bool Selected
        {
            get => selected;
            set
            {
                if (selected == value) return;
                selected = value;
                fillColor = targetFill = UITheme.White;
                UiTheme.AnimateColor(this, UITheme.White, UITheme.White, _ => { }, 0);
                Invalidate();
            }
        }

        public bool Clickable
        {
            get => clickable;
            set
            {
                clickable = value;
                TabStop = value;
                SetStyle(ControlStyles.Selectable, value);
                Cursor = value ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        public string Hint
        {
            set
            {
                if (string.IsNullOrEmpty(value)) return;
                Controls.Add(new Label { Text = value, Visible = false, AutoSize = true });
            }
        }

        public SettingsTabItem()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            BackColor = UITheme.White;
            ForeColor = UITheme.Neutral600;
            Font = UITheme.FontAuthBody;
            Height = 36;
            Width = 120;
            UseMnemonic = false;
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
        }

        public int MeasureWidth
        {
            get
            {
                float scale = DeviceDpi / 96f;
                int textW = TextRenderer.MeasureText(Text, UITheme.FontAuthBodySemibold, Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
                return textW + (int)Math.Round(32 * scale);
            }
        }

        private Color RestFill => selected ? UITheme.Black : UITheme.White;
        private Color RestText => selected ? UITheme.White : clickable && Enabled ? UITheme.Neutral600 : UITheme.Neutral400;

        private void AnimateFill(Color to)
        {
            if (!clickable || !Enabled || selected) return;
            if (targetFill.ToArgb() == to.ToArgb()) return;
            Color from = fillColor;
            targetFill = to;
            UiTheme.AnimateColor(this, from, to, c => { fillColor = c; Invalidate(); });
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            AnimateFill(UITheme.Neutral100);
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            AnimateFill(UITheme.White);
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            fillColor = targetFill = UITheme.White;
            Cursor = clickable && Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (clickable && Enabled && e.KeyCode is Keys.Enter or Keys.Space)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
        }

        protected override bool IsInputKey(Keys keyData) => keyData is Keys.Enter or Keys.Space || base.IsInputKey(keyData);

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UITheme.White);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            float scale = DeviceDpi / 96f;
            int radius = (int)Math.Round(6 * scale);
            if (selected)
            {
                using var path = UITheme.CreateRoundedRectanglePath(rect, radius);
                using var fill = new SolidBrush(UITheme.Black);
                g.FillPath(fill, path);
            }
            else if (fillColor.ToArgb() != UITheme.White.ToArgb())
            {
                using var path = UITheme.CreateRoundedRectanglePath(rect, radius);
                using var fill = new SolidBrush(fillColor);
                g.FillPath(fill, path);
            }
            Color textColor = RestText;
            if (!selected && clickable && Enabled && fillColor.ToArgb() != UITheme.White.ToArgb())
                textColor = UITheme.AuthTextPrimary;
            Font font = selected ? UITheme.FontAuthBodySemibold : Font;
            TextRenderer.DrawText(g, Text, font, rect, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            if (Focused && ShowFocusCues)
            {
                int inset = Math.Max(2, (int)Math.Round(2 * scale));
                var focusRect = new Rectangle(inset, inset, Math.Max(1, Width - 1 - inset * 2), Math.Max(1, Height - 1 - inset * 2));
                using var focusPath = UITheme.CreateRoundedRectanglePath(focusRect, Math.Max(3, radius - inset));
                using var pen = new Pen(selected ? UITheme.White : UITheme.Neutral900, Math.Max(1.4f, 1.8f * scale));
                g.DrawPath(pen, focusPath);
            }
        }
    }

    private sealed class FooterBand : Panel
    {
        public int ContentLeft { get; set; }
        public int ContentWidth { get; set; }

        public FooterBand()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.Neutral50;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.Clear(UITheme.Neutral50);
            if (ContentWidth <= 2) return;
            using var pen = new Pen(UITheme.Neutral200, 1f);
            g.DrawLine(pen, ContentLeft, 0, ContentLeft + ContentWidth - 1, 0);
        }
    }
}
