using System.Net;
using CreatorFlow.ApiClients;
using CreatorFlow.Contracts.Projects;
using CreatorFlow.Helpers;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

internal enum ProjectSettingsTabKind
{
    Manage,
    Members,
    Invitations,
    Roles,
    Platforms,
    Tags
}

/// <summary>
/// Nội dung 3 tab Vai trò & quyền / Nền tảng / Thẻ trong Cài đặt dự án.
/// Dùng chung UITheme, SettingsActionButton và Ui.T; mỗi lần LoadAsync tạo control mới
/// để Ui.Observe và sự kiện được dọn sạch cùng control cũ, không giữ tham chiếu đã dispose.
/// </summary>
internal sealed class ProjectSettingsTabContent : Panel, IProjectSettingsTabPanel
{
    private readonly ProjectApiFacade projects;
    private readonly ProjectSettingsTabKind kind;
    private readonly Panel body;
    private readonly TableLayoutPanel rows;
    private readonly List<PlatformCheckBox> platformBoxes = [];
    private readonly List<TagRow> tagRows = [];
    private RoleMatrix? roleMatrix;
    private CancellationTokenSource loadTokens = new();

    private readonly List<Label> introLabels = [];
    private CancellationToken parentToken;
    private long projectId;
    private bool isOwner;
    private bool canManage;
    private bool platformsDirty;
    private SettingsActionButton? savePlatformsButton;
    private bool platformsMutating;
    private bool tagMutating;
    private SettingsActionButton? addTagButton;
    private CancellationTokenSource mutationTokens = new();
    private bool loadedOnce;
    private bool cacheInvalidated;
    private long loadedProjectId;
    private ProjectRole loadedRole;

    public event EventHandler? ChangeRoleRequested;
    public event Action<string>? MessageRequested;
    public event Action? ContentChanged;

    public bool IsLoadedFor(long id, ProjectRole role) =>
        loadedOnce && !cacheInvalidated && loadedProjectId == id && loadedRole == role;

    public void InvalidateCache() => cacheInvalidated = true;

    public void ClearContent()
    {
        loadTokens.Cancel();
        loadTokens.Dispose();
        loadTokens = new CancellationTokenSource();
        loadedOnce = false;
        cacheInvalidated = false;
        loadedProjectId = 0;
        projectId = 0;
        platformsDirty = false;
        ClearRowControls();
    }

    private void ClearRowControls()
    {
        platformBoxes.Clear();
        tagRows.Clear();
        introLabels.Clear();
        roleMatrix = null;
        platformsDirty = false;
        savePlatformsButton = null;
        addTagButton = null;
        foreach (Control control in rows.Controls.Cast<Control>().ToArray())
        {
            rows.Controls.Remove(control);
            control.Dispose();
        }
        rows.RowStyles.Clear();
        rows.RowCount = 0;
    }

    public ProjectSettingsTabContent(ProjectApiFacade projects, ProjectSettingsTabKind kind)
    {
        this.projects = projects;
        this.kind = kind;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = UITheme.Neutral50;
        Margin = Padding.Empty;
        Padding = Padding.Empty;

        body = new Panel
        {
            BackColor = UITheme.White,
            AutoScroll = true,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        rows = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Top,
            ColumnCount = 1,
            RowCount = 0,
            Margin = Padding.Empty,
            Padding = new Padding(S(20)),
            BackColor = UITheme.White
        };
        body.Controls.Add(rows);
        Controls.Add(body);
    }

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    public async Task LoadAsync(ProjectRole role, long id, CancellationToken token)
    {
        loadTokens.Cancel();
        loadTokens.Dispose();
        loadTokens = CancellationTokenSource.CreateLinkedTokenSource(token);
        CancellationToken loadToken = loadTokens.Token;
        parentToken = token;
        projectId = id;
        isOwner = role == ProjectRole.Owner;
        canManage = role is ProjectRole.Owner or ProjectRole.Manager;
        loadedOnce = false;
        ClearRowControls();

        if (kind == ProjectSettingsTabKind.Roles) BuildRoles();
        else if (kind == ProjectSettingsTabKind.Platforms) await BuildPlatformsAsync(loadToken);
        else await BuildTagsAsync(loadToken);
        if (!IsDisposed && !loadToken.IsCancellationRequested)
        {
            loadedOnce = true;
            cacheInvalidated = false;
            loadedProjectId = id;
            loadedRole = role;
            ApplyLayout();
            ContentChanged?.Invoke();
        }
    }

    private void AddRow(Control control, int bottomGap = 16)
    {
        control.Margin = new Padding(0, 0, 0, S(bottomGap));
        control.Dock = DockStyle.Top;
        rows.RowCount++;
        rows.Controls.Add(control, 0, rows.RowCount - 1);
    }

    private void ApplyWidths(int width)
    {
        int innerW = Math.Max(80, width - S(40));
        foreach (var label in introLabels)
        {
            label.MaximumSize = new Size(innerW, 0);
            label.Width = innerW;
        }
        foreach (var box in platformBoxes) box.ApplyWidth(innerW);
        foreach (var tag in tagRows) tag.ApplyWidth(innerW);
        roleMatrix?.ApplyWidth(innerW);
    }

    /// <summary>Chiều cao vừa đủ cho card nội dung để không kéo dài trắng toàn trang.</summary>
    public int PreferredHeight(int width)
    {
        if (IsDisposed || width <= 2) return S(160);
        int rowsW = Math.Max(1, width - 2);
        ApplyWidths(rowsW);
        rows.Width = rowsW;
        int content = rows.GetPreferredSize(new Size(rowsW, 0)).Height;
        return S(48) + content + 1;
    }

    public void ApplyLayout()
    {
        if (IsDisposed || Width <= 2 || Height <= 2) return;
        int headerH = S(48);
        Region?.Dispose();
        using var path = UITheme.CreateRoundedRectanglePath(new Rectangle(0, 0, Width - 1, Height - 1), S(12));
        Region = new Region(path);
        body.SetBounds(1, headerH, Math.Max(1, Width - 2), Math.Max(1, Height - headerH - 1));
        rows.Width = Math.Max(1, body.ClientSize.Width - (body.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0));
        ApplyWidths(rows.Width);
        rows.Height = Math.Max(1, rows.GetPreferredSize(new Size(rows.Width, 0)).Height);
        Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        ApplyLayout();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 2 || Height <= 2) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(UITheme.Neutral50);
        int headerH = S(48);
        int pad = S(20);
        var full = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var cardPath = UITheme.CreateRoundedRectanglePath(full, S(12)))
        using (var fill = new SolidBrush(UITheme.White))
        using (var border = new Pen(UITheme.Neutral200, 1f))
        {
            g.FillPath(fill, cardPath);
            using var headerPath = ProjectSettingsControl.CreateTopRoundedPath(new Rectangle(0, 0, Width - 1, headerH), S(12));
            using var headerFill = new SolidBrush(UITheme.Neutral50);
            g.FillPath(headerFill, headerPath);
            using var divider = new Pen(UITheme.Neutral200, 1f);
            g.DrawLine(divider, 1, headerH - 1, Width - 2, headerH - 1);
            g.DrawPath(border, cardPath);
        }
        string title = kind switch
        {
            ProjectSettingsTabKind.Roles => Ui.T("RolesAndPermissions"),
            ProjectSettingsTabKind.Platforms => Ui.T("Platforms"),
            _ => Ui.T("Tags")
        };
        TextRenderer.DrawText(g, title, UITheme.FontAuthBodySemibold,
            new Rectangle(pad, 0, Math.Max(1, Width - pad * 2), headerH), UITheme.AuthTextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }

    private Label Intro(string key)
    {
        var label = new Label
        {
            AutoSize = true,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, S(4))
        };
        Ui.Observe(label, () => { label.Text = Ui.T(key); ApplyLayout(); });
        introLabels.Add(label);
        return label;
    }

    private SettingsActionButton ActionButton(string key, SettingsButtonKind buttonKind, int height = 36)
    {
        var button = new SettingsActionButton
        {
            Kind = buttonKind,
            Height = S(height),
            UseMnemonic = false
        };
        Ui.Observe(button, () => button.Text = Ui.T(key));
        button.Width = button.PreferredWidth;
        return button;
    }

    // ------------------------- Vai trò & quyền -------------------------

    private Panel ButtonRow(Control button)
    {
        var row = new Panel { Height = button.Height, BackColor = UITheme.White, Margin = Padding.Empty };
        button.Dock = DockStyle.Left;
        row.Controls.Add(button);
        return row;
    }

    private void BuildRoles()
    {
        AddRow(Intro("SettingsRolesIntro"), 20);
        roleMatrix = new RoleMatrix();
        AddRow(roleMatrix, 16);
        if (isOwner)
        {
            var changeRole = ActionButton("ChangeRole", SettingsButtonKind.Primary);
            changeRole.Click += (_, _) => ChangeRoleRequested?.Invoke(this, EventArgs.Empty);
            AddRow(ButtonRow(changeRole), 0);
        }
        else
        {
            AddRow(Intro("SettingsRolesManageHint"), 12);
            var viewMembers = ActionButton("ViewMembers", SettingsButtonKind.Secondary);
            viewMembers.Click += (_, _) => ChangeRoleRequested?.Invoke(this, EventArgs.Empty);
            AddRow(ButtonRow(viewMembers), 0);
        }
    }

    private sealed class RoleMatrix : Panel
    {
        private readonly Label[,] cells = new Label[4, 2];
        private readonly TableLayoutPanel grid;
        private readonly string[,] keys =
        {
            { "Role", "RoleHeading" },
            { "Owner", "SettingsRolesOwnerFull" },
            { "Manager", "SettingsRolesManager" },
            { "Creator", "SettingsRolesCreator" }
        };

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        public RoleMatrix()
        {
            BackColor = UITheme.Neutral200;
            Margin = Padding.Empty;
            grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 4,
                BackColor = UITheme.Neutral200,
                CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(170)));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int r = 0; r < 4; r++) grid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(38)));
            Controls.Add(grid);

            for (int r = 0; r < 4; r++)
            {
                cells[r, 0] = MakeCell(r == 0);
                cells[r, 1] = MakeCell(r == 0);
                grid.Controls.Add(cells[r, 0], 0, r);
                grid.Controls.Add(cells[r, 1], 1, r);
            }
            Ui.Observe(this, () =>
            {
                for (int r = 0; r < 4; r++)
                    for (int c = 0; c < 2; c++)
                        cells[r, c].Text = Ui.T(keys[r, c]);
                ApplyWidth(Width);
            });
        }

        public void ApplyWidth(int width)
        {
            if (width <= 2) return;
            int padX = S(12);
            int padY = S(10);
            int firstCol = S(170);
            int secondCol = Math.Max(S(160), width - firstCol - 2);
            int total = 1;
            for (int r = 0; r < 4; r++)
            {
                int h0 = TextRenderer.MeasureText(cells[r, 0].Text, cells[r, 0].Font,
                    new Size(Math.Max(40, firstCol - padX * 2), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                int h1 = TextRenderer.MeasureText(cells[r, 1].Text, cells[r, 1].Font,
                    new Size(Math.Max(40, secondCol - padX * 2), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                int rowH = Math.Max(S(38), Math.Max(h0, h1) + padY * 2);
                grid.RowStyles[r].Height = rowH;
                total += rowH + 1;
            }
            if (Height != total) Height = total;
        }

        private Label MakeCell(bool header) => new()
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            BackColor = header ? UITheme.Neutral50 : UITheme.White,
            ForeColor = header ? UITheme.Neutral700 : UITheme.AuthTextPrimary,
            Font = header ? UITheme.FontLabelBold : UITheme.FontAuthBody,
            Padding = new Padding(S(12), S(10), S(12), S(10)),
            Margin = Padding.Empty,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };
    }

    // ------------------------- Nền tảng -------------------------

    private async Task BuildPlatformsAsync(CancellationToken token)
    {
        AddRow(Intro("SettingsPlatformsIntro"), 8);
        var loadingLabel = Intro("SettingsTabLoading");
        AddRow(loadingLabel, 12);
        long loadProjectId = projectId;
        try
        {

            var result = await projects.GetPlatformsAsync(projectId, token);
            loadingLabel.Visible = false;
            if (IsDisposed || token.IsCancellationRequested) return;
            if (result.Platforms.Count == 0)
            {
                AddRow(Intro("SettingsPlatformsEmpty"), 16);
                return;
            }
            foreach (var item in result.Platforms)
            {
                var box = new PlatformCheckBox(item) { Enabled = canManage };
                box.CheckedChanged += (_, _) =>
                {
                    if (canManage && !IsDisposed)
                    {
                        platformsDirty = true;
                        if (savePlatformsButton is not null && !savePlatformsButton.IsDisposed) savePlatformsButton.Enabled = true;
                        ApplyLayout();
                    }
                };
                platformBoxes.Add(box);
                AddRow(box, 4);
            }
            if (canManage)
            {
                var save = ActionButton("SaveChanges", SettingsButtonKind.Primary);
                save.Enabled = false;
                save.Click += async (_, _) => await UpdatePlatformsAsync(save);
                savePlatformsButton = save;
                AddRow(ButtonRow(save), 8);
            }
            else AddRow(Intro("SettingsPlatformsReadOnly"), 0);
            ApplyLayout();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            loadingLabel.Visible = false;
            if (!IsDisposed)
            {
                AddRow(IntroForMessage(ProjectSettingsErrorClassifier.Message(error, schemaKey: "SettingsPlatformNotReady")), 8);
                AddRetryRow(loadProjectId);
                ApplyLayout();
            }
        }
    }

    private Label IntroForMessage(string text)
    {
        var label = new Label
        {
            AutoSize = true,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            Text = text,
            Margin = new Padding(0, 0, 0, S(4))
        };
        introLabels.Add(label);
        return label;
    }

    private void AddRetryRow(long forProjectId)
    {
        var retry = ActionButton("Reload", SettingsButtonKind.Secondary);
        retry.Click += async (_, _) =>
        {
            if (IsDisposed || forProjectId != projectId) return;
            var currentRole = projects.Context.Current is { ProjectId: var pid } current && pid == forProjectId
                ? current.Role
                : (isOwner ? ProjectRole.Owner : ProjectRole.Creator);
            await LoadAsync(currentRole, forProjectId, parentToken);
        };
        AddRow(ButtonRow(retry), 0);
    }

    private async Task UpdatePlatformsAsync(SettingsActionButton button)
    {
        if (!canManage || !platformsDirty || platformsMutating || button.IsDisposed) return;
        platformsMutating = true;
        long targetProject = projectId;
        long generation = projects.Context.Generation;
        button.Enabled = false;
        foreach (var box in platformBoxes) box.Enabled = false;
        try
        {
            long[] ids = platformBoxes.Where(b => b.Checked).Select(b => b.PlatformId).ToArray();
            await projects.UpdatePlatformsAsync(targetProject, ids, mutationTokens.Token);
            if (!IsDisposed && projectId == targetProject && projects.Context.Generation == generation)
            {
                platformsDirty = false;
                MessageRequested?.Invoke(Ui.T("SettingsPlatformsSaved"));
            }
            else InvalidateCache();
        }
        catch (OperationCanceledException) when (mutationTokens.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (!IsDisposed) MessageRequested?.Invoke(ProjectSettingsErrorClassifier.Message(error, schemaKey: "SettingsPlatformNotReady"));
        }
        finally
        {
            platformsMutating = false;
            if (!IsDisposed && !button.IsDisposed)
            {
                foreach (var box in platformBoxes) box.Enabled = canManage;
                button.Enabled = platformsDirty;
            }
        }
    }

    private sealed class PlatformCheckBox : CheckBox
    {
        public long PlatformId { get; }

        public PlatformCheckBox(ProjectPlatformItem item)
        {
            PlatformId = item.PlatformId;
            Checked = item.Enabled;
            Enabled = false;
            AutoSize = false;
            Height = 36;
            Font = UITheme.FontAuthBody;
            ForeColor = UITheme.AuthTextPrimary;
            BackColor = UITheme.White;
            UseMnemonic = false;
            // Tên nền tảng là tên riêng, không dịch theo ngôn ngữ giao diện.
            Text = item.Name;
        }

        public void ApplyWidth(int width) => Width = Math.Max(80, width);
    }

    // ------------------------- Thẻ (Tags) -------------------------

    private async Task BuildTagsAsync(CancellationToken token)
    {
        AddRow(Intro("SettingsTagsIntro"), 12);
        if (!canManage) AddRow(Intro("SettingsTagReadOnly"), 12);

        var inputBorder = new Panel
        {
            BackColor = UITheme.White,
            ForeColor = UITheme.Neutral300,
            Padding = new Padding(S(12), 0, S(12), 0),
            Height = S(40),
            Margin = new Padding(0, 0, S(8), 0),
            Dock = DockStyle.Left,
            Width = S(320)
        };
        var input = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.White,
            Enabled = canManage
        };
        Ui.Observe(input, () => input.PlaceholderText = Ui.T("SettingsTagPlaceholder"));
        inputBorder.Controls.Add(input);
        UiTheme.StyleField(inputBorder, input);
        inputBorder.Height = S(40);
        inputBorder.Margin = new Padding(0, 0, S(8), 0);

        var addButton = ActionButton("SettingsTagAdd", SettingsButtonKind.Primary, 40);
        addButton.Margin = new Padding(S(8), 0, 0, 0);
        addButton.Dock = DockStyle.Left;
        addButton.Enabled = canManage;
        addTagButton = addButton;
        addButton.Click += async (_, _) => await CreateTagAsync(input);
        input.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await CreateTagAsync(input);
            }
        };
        var addRow = new Panel { Height = S(40), Margin = new Padding(0, 0, 0, S(16)), BackColor = UITheme.White };
        addRow.Controls.Add(addButton);
        addRow.Controls.Add(inputBorder);
        AddRow(addRow, 16);

        var tagLoading = Intro("SettingsTabLoading");
        AddRow(tagLoading, 8);
        long loadProjectId = projectId;
        try
        {

            var result = await projects.GetTagsAsync(projectId, token);
            tagLoading.Visible = false;
            if (IsDisposed || token.IsCancellationRequested) return;
            if (result.Tags.Count == 0)
            {
                AddRow(Intro("SettingsTagEmpty"), 0);
                return;
            }
            foreach (var tag in result.Tags)
            {
                var row = new TagRow(tag, canManage,
                    async edited => await RenameTagAsync(tag.TagId, edited),
                    async () => await DeleteTagAsync(tag));
                tagRows.Add(row);
                AddRow(row, 0);
            }
            ApplyLayout();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            tagLoading.Visible = false;
            if (!IsDisposed)
            {
                AddRow(IntroForMessage(ProjectSettingsErrorClassifier.Message(error)), 8);
                AddRetryRow(loadProjectId);
                ApplyLayout();
            }
        }
    }

    private async Task CreateTagAsync(TextBox input)
    {
        if (!canManage || tagMutating || input.IsDisposed) return;
        string name = input.Text.Trim();
        if (name.Length is < 1 or > 80)
        {
            MessageRequested?.Invoke(Ui.T("InvalidInput"));
            return;
        }
        tagMutating = true;
        long targetProject = projectId;
        long generation = projects.Context.Generation;
        input.Enabled = false;
        if (addTagButton is { IsDisposed: false } addBtn) addBtn.Enabled = false;
        try
        {
            await projects.CreateTagAsync(targetProject, name, mutationTokens.Token);
            if (SameMutationContext(targetProject, generation))
            {
                if (!IsDisposed && !input.IsDisposed) input.Clear();
                MessageRequested?.Invoke(Ui.T("SettingsTagCreated"));
                await ReloadTagsAsync();
            }
            else InvalidateCache();
        }
        catch (OperationCanceledException) when (mutationTokens.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (!IsDisposed) MessageRequested?.Invoke(Ui.Error(error));
            if (SameMutationContext(targetProject, generation)) await ReloadTagsAsync();
        }
        finally
        {
            tagMutating = false;
            if (!IsDisposed && !input.IsDisposed) input.Enabled = canManage;
            if (addTagButton is { IsDisposed: false } btn) btn.Enabled = canManage;
        }
    }

    private bool SameMutationContext(long targetProject, long generation) =>
        !IsDisposed && projectId == targetProject && projects.Context.Generation == generation;

    private async Task RenameTagAsync(long tagId, string name)
    {
        if (!canManage || tagMutating) return;
        if (name.Length is < 1 or > 80)
        {
            MessageRequested?.Invoke(Ui.T("InvalidInput"));
            return;
        }
        tagMutating = true;
        long targetProject = projectId;
        long generation = projects.Context.Generation;
        try
        {
            await projects.RenameTagAsync(targetProject, tagId, name, mutationTokens.Token);
            if (SameMutationContext(targetProject, generation))
            {
                MessageRequested?.Invoke(Ui.T("SettingsTagRenamed"));
                await ReloadTagsAsync();
            }
            else InvalidateCache();
        }
        catch (OperationCanceledException) when (mutationTokens.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (!IsDisposed) MessageRequested?.Invoke(Ui.Error(error));
        }
        finally { tagMutating = false; }
    }

    private async Task DeleteTagAsync(ProjectTagItem tag)
    {
        if (!canManage || tagMutating) return;
        string prompt = string.Format(Ui.T("SettingsTagDeleteConfirm"), tag.Name);
        if (MessageBox.Show(this, prompt, Ui.T("SettingsTagDelete"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        if (tagMutating) return;
        tagMutating = true;
        long targetProject = projectId;
        long generation = projects.Context.Generation;
        try
        {
            await projects.DeleteTagAsync(targetProject, tag.TagId, mutationTokens.Token);
            if (SameMutationContext(targetProject, generation))
            {
                MessageRequested?.Invoke(Ui.T("SettingsTagDeleted"));
                await ReloadTagsAsync();
            }
            else InvalidateCache();
        }
        catch (OperationCanceledException) when (mutationTokens.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (!IsDisposed) MessageRequested?.Invoke(Ui.Error(error));
        }
        finally { tagMutating = false; }
    }

    private async Task ReloadTagsAsync()
    {
        if (IsDisposed) return;
        var role = projects.Context.Current?.Role ?? ProjectRole.Creator;
        await LoadAsync(role, projectId, parentToken);
    }

    private sealed class TagRow : Panel
    {
        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        private readonly bool canManage;
        private readonly Func<string, Task> rename;
        private readonly Func<Task> delete;
        private readonly Label pill = new();
        private readonly TextBox editor = new();
        private readonly SettingsActionButton renameButton = new();
        private readonly SettingsActionButton saveButton = new();
        private readonly SettingsActionButton cancelButton = new();
        private readonly SettingsActionButton deleteButton = new();
        private bool editing;

        public TagRow(ProjectTagItem tag, bool canManage, Func<string, Task> rename, Func<Task> delete)
        {
            this.canManage = canManage;
            this.rename = rename;
            this.delete = delete;
            BackColor = UITheme.White;
            Height = S(48);
            Margin = Padding.Empty;

            pill.AutoSize = false;
            pill.BackColor = UITheme.Neutral100;
            pill.ForeColor = UITheme.Neutral800;
            pill.Font = UITheme.FontAuthBodySemibold;
            pill.TextAlign = ContentAlignment.MiddleLeft;
            pill.Padding = new Padding(S(10), 0, S(10), 0);
            pill.Text = tag.Name;
            pill.UseMnemonic = false;

            editor.BorderStyle = BorderStyle.None;
            editor.Font = UITheme.FontAuthBody;
            editor.ForeColor = UITheme.AuthTextPrimary;
            editor.BackColor = UITheme.White;
            editor.Text = tag.Name;
            editor.Visible = false;

            ConfigureButton(renameButton, SettingsButtonKind.Secondary, "SettingsTagRename");
            ConfigureButton(saveButton, SettingsButtonKind.Primary, "Save");
            ConfigureButton(cancelButton, SettingsButtonKind.Secondary, "Cancel");
            ConfigureButton(deleteButton, SettingsButtonKind.Danger, "SettingsTagDelete");
            renameButton.Click += (_, _) => BeginEdit();
            saveButton.Click += async (_, _) => { string name = editor.Text.Trim(); EndEdit(); await rename(name); };
            cancelButton.Click += (_, _) => EndEdit();
            deleteButton.Click += async (_, _) => await delete();

            Controls.AddRange([pill, editor, renameButton, saveButton, cancelButton, deleteButton]);
            ApplyWidth(600);
            Paint += (_, e) =>
            {
                using var pen = new Pen(UITheme.Neutral100, 1f);
                e.Graphics.DrawLine(pen, 0, 0, Width, 0);
            };
        }

        private void ConfigureButton(SettingsActionButton button, SettingsButtonKind kind, string key)
        {
            button.Kind = kind;
            button.Height = S(32);
            button.UseMnemonic = false;
            Ui.Observe(button, () => { button.Text = Ui.T(key); button.Width = button.PreferredWidth; ApplyWidth(Width); });
            button.Width = button.PreferredWidth;
        }

        private void BeginEdit()
        {
            editing = true;
            pill.Visible = false;
            renameButton.Visible = false;
            deleteButton.Visible = false;
            editor.Visible = true;
            saveButton.Visible = true;
            cancelButton.Visible = true;
            editor.Focus();
            editor.SelectAll();
            ApplyWidth(Width);
        }

        private void EndEdit()
        {
            editing = false;
            editor.Visible = false;
            saveButton.Visible = false;
            cancelButton.Visible = false;
            pill.Visible = true;
            renameButton.Visible = canManage;
            deleteButton.Visible = canManage;
            ApplyWidth(Width);
        }

        public void ApplyWidth(int width)
        {
            if (width <= 2) return;
            int pad = S(16);
            int gap = S(8);
            int pillW = Math.Max(S(120), Math.Min(S(320), width / 2));
            pill.SetBounds(pad, (Height - S(32)) / 2, pillW, S(32));
            int nameW = Math.Max(S(120), width - pad * 2 - renameButton.Width - deleteButton.Width - gap * 2);
            editor.SetBounds(pad, (Height - S(32)) / 2, Math.Min(nameW, S(320)), S(32));
            int right = width - pad;
            deleteButton.Left = right - deleteButton.Width;
            deleteButton.Top = (Height - deleteButton.Height) / 2;
            renameButton.Left = deleteButton.Left - gap - renameButton.Width;
            renameButton.Top = (Height - renameButton.Height) / 2;
            saveButton.Left = right - saveButton.Width;
            saveButton.Top = (Height - saveButton.Height) / 2;
            cancelButton.Left = saveButton.Left - gap - cancelButton.Width;
            cancelButton.Top = (Height - cancelButton.Height) / 2;
            renameButton.Visible = canManage && !editing;
            deleteButton.Visible = canManage && !editing;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { loadTokens.Cancel(); mutationTokens.Cancel(); mutationTokens.Dispose(); }
        base.Dispose(disposing);
    }
}