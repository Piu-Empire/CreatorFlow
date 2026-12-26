using System.Drawing.Drawing2D;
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
/// Nội dung 3 tab Vai trò và quyền / Nền tảng / Thẻ trong Cài đặt dự án.
/// Kế thừa ProjectSettingsCardPanel để dùng chung khung card, header, pill đếm và bố cục với 2 tab Thành viên / Lời mời.
/// Mỗi lần LoadAsync dựng lại control mới để Ui.Observe và sự kiện được dọn sạch cùng control cũ.
/// </summary>
internal sealed class ProjectSettingsTabContent : ProjectSettingsCardPanel, IProjectSettingsTabPanel
{
    private readonly ProjectApiFacade projects;
    private readonly ProjectSettingsTabKind kind;
    private readonly List<PlatformCheckBox> platformBoxes = [];
    private readonly List<TagRow> tagRows = [];
    private CancellationTokenSource loadTokens = new();
    private readonly CancellationTokenSource mutationTokens = new();
    private CancellationToken parentToken;
    private long projectId;
    private bool isOwner;
    private bool canManage;
    private bool platformsDirty;
    private bool platformsMutating;
    private bool tagMutating;
    private bool loadedOnce;
    private bool cacheInvalidated;
    private long loadedProjectId;
    private ProjectRole loadedRole;
    private ProjectActionButton? savePlatformsButton;
    private ProjectActionButton? addTagButton;

    public event EventHandler? ChangeRoleRequested;
    public event Action<string>? MessageRequested;
    public event Action? ContentChanged;

    public ProjectSettingsTabContent(ProjectApiFacade projects, ProjectSettingsTabKind kind)
        : base(kind switch
        {
            ProjectSettingsTabKind.Roles => "RolesAndPermissions",
            ProjectSettingsTabKind.Platforms => "Platforms",
            _ => "Tags"
        })
    {
        this.projects = projects;
        this.kind = kind;
    }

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
        loadedRole = default;
        projectId = 0;
        platformBoxes.Clear();
        tagRows.Clear();
        savePlatformsButton = null;
        addTagButton = null;
        platformsDirty = false;
        HeaderCount = -1;
        ClearRows();
    }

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
        loadedProjectId = id;
        loadedRole = role;
        platformBoxes.Clear();
        tagRows.Clear();
        savePlatformsButton = null;
        addTagButton = null;
        platformsDirty = false;

        BeginRowsUpdate();
        try
        {
            HeaderCount = -1;
            ClearRows();
            if (kind == ProjectSettingsTabKind.Roles) BuildRoles();
            else if (kind == ProjectSettingsTabKind.Platforms) BuildPlatformsLoading();
            else BuildTagsLoading();
        }
        finally
        {
            EndRowsUpdate();
        }

        if (kind == ProjectSettingsTabKind.Roles)
        {
            loadedOnce = true;
            cacheInvalidated = false;
            ContentChanged?.Invoke();
            return;
        }

        try
        {
            if (kind == ProjectSettingsTabKind.Platforms) await LoadPlatformsAsync(loadToken);
            else await LoadTagsAsync(loadToken);
            if (IsDisposed || loadToken.IsCancellationRequested || id != projectId) return;
            loadedOnce = true;
            cacheInvalidated = false;
            loadedProjectId = id;
            loadedRole = role;
            ApplyLayout();
            ContentChanged?.Invoke();
        }
        catch (OperationCanceledException) when (loadToken.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (IsDisposed || loadToken.IsCancellationRequested || id != projectId) return;
            loadedOnce = false;
            BeginRowsUpdate();
            try
            {
                HeaderCount = -1;
                ClearRows();
                platformBoxes.Clear();
                tagRows.Clear();
                savePlatformsButton = null;
                addTagButton = null;
                if (kind == ProjectSettingsTabKind.Platforms)
                {
                    AddNoticeBannerRow("SettingsPlatformsIntro", 12);
                    AddMessageRow(ProjectSettingsErrorClassifier.Message(error, schemaKey: "SettingsPlatformNotReady"), UITheme.Danger);
                }
                else
                {
                    AddNoticeBannerRow("SettingsTagsIntro", 12);
                    AddMessageRow(ProjectSettingsErrorClassifier.Message(error), UITheme.Danger);
                }
                AddRetryRow();
            }
            finally
            {
                EndRowsUpdate();
            }
            ContentChanged?.Invoke();
        }
    }

    private ProjectActionButton CreateActionButton(string key, RoundButtonStyle style = RoundButtonStyle.Secondary, int height = 40)
    {
        var button = new ProjectActionButton
        {
            Style = style,
            Font = UITheme.FontAuthBodySemibold,
            Height = S(height),
            UseMnemonic = false
        };
        Ui.Observe(button, () =>
        {
            button.Text = Ui.T(key);
            button.Width = ButtonWidth(button, button.Text);
        });
        return button;
    }

    private int ButtonWidth(ProjectActionButton button, string text) =>
        Math.Max(S(80),
            TextRenderer.MeasureText(text, button.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + S(36));

    private static Panel ButtonRow(Control button, int topGap = 0)
    {
        var row = new Panel { Height = button.Height + topGap, BackColor = UITheme.White, Margin = Padding.Empty };
        button.Location = new Point(0, topGap);
        row.Controls.Add(button);
        return row;
    }

    private Label AddMessageRow(string text, Color color)
    {
        var label = new Label
        {
            AutoSize = true,
            Font = UITheme.FontAuthBody,
            ForeColor = color,
            BackColor = UITheme.White,
            UseMnemonic = false,
            Text = text,
            Margin = new Padding(0, 0, 0, S(4))
        };
        TrackLabel(label, text);
        AddRow(label, 10);
        return label;
    }

    private void AddRetryRow()
    {
        var retry = CreateActionButton("Reload");
        retry.Click += async (_, _) =>
        {
            if (IsDisposed || projectId <= 0) return;
            ProjectRole role = projects.Context.Current is { } current && current.ProjectId == projectId
                ? current.Role
                : loadedRole;
            await LoadAsync(role, projectId, parentToken);
        };
        AddRow(ButtonRow(retry, S(4)), 0);
    }

    // ------------------------- Vai trò và quyền -------------------------

    private void BuildRoles()
    {
        HeaderCount = 3;
        AddNoticeBannerRow("SettingsRolesIntro", 12);
        var matrix = new RoleMatrix();
        OnContentWidth(matrix.ApplyWidth);
        AddRow(matrix, 16);
        if (isOwner)
        {
            var changeRole = CreateActionButton("ChangeRole");
            changeRole.Click += (_, _) => ChangeRoleRequested?.Invoke(this, EventArgs.Empty);
            AddRow(ButtonRow(changeRole), 0);
        }
        else
        {
            AddTextRow("SettingsRolesManageHint", UITheme.AuthTextSecondary, UITheme.FontAuthBody, 12);
            var viewMembers = CreateActionButton("ViewMembers");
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
            BackColor = UITheme.White;
            Margin = Padding.Empty;
            Padding = new Padding(1);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;

            grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 4,
                BackColor = UITheme.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(170)));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int r = 0; r < 4; r++)
            {
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(42)));
                cells[r, 0] = MakeCell(r == 0, r == 3, false);
                cells[r, 1] = MakeCell(r == 0, r == 3, true);
                grid.Controls.Add(cells[r, 0], 0, r);
                grid.Controls.Add(cells[r, 1], 1, r);
            }
            Controls.Add(grid);
            Ui.Observe(this, () =>
            {
                for (int r = 0; r < 4; r++)
                    for (int c = 0; c < 2; c++)
                        cells[r, c].Text = Ui.T(keys[r, c]);
                ApplyWidth(Width);
            });
        }

        private Label MakeCell(bool header, bool lastRow, bool description)
        {
            var cell = new Label
            {
                AutoSize = false,
                Dock = DockStyle.Fill,
                BackColor = header ? UITheme.Neutral50 : UITheme.White,
                ForeColor = header ? UITheme.Neutral600 : description ? UITheme.Neutral600 : UITheme.AuthTextPrimary,
                Font = header ? UITheme.FontAuthLabel : description ? UITheme.FontAuthBody : UITheme.FontAuthBodySemibold,
                Padding = new Padding(S(14), S(10), S(14), S(10)),
                Margin = Padding.Empty,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            if (!lastRow)
            {
                cell.Paint += (_, e) =>
                {
                    using var pen = new Pen(UITheme.Neutral100, 1f);
                    e.Graphics.DrawLine(pen, 0, cell.Height - 1, cell.Width, cell.Height - 1);
                };
            }
            return cell;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            ClipGrid();
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            ClipGrid();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            ApplyWidth(Width);
        }

        private void ClipGrid()
        {
            // OnLayout có thể chạy ngay khi constructor còn đang gán Padding, trước khi field grid được tạo.
            if (grid is null || grid.IsDisposed || grid.Width <= 2 || grid.Height <= 2) return;
            using var path = UITheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, grid.Width - 1, grid.Height - 1), Math.Max(2, S(10) - 1));
            Region? old = grid.Region;
            grid.Region = new Region(path);
            old?.Dispose();
        }

        public void ApplyWidth(int width)
        {
            if (width <= 2 || IsDisposed) return;
            int padX = S(14);
            int padY = S(10);
            int innerW = Math.Max(1, width - 2);
            int firstCol = Math.Min(S(180), Math.Max(S(120), innerW / 3));
            int secondCol = Math.Max(S(140), innerW - firstCol);
            grid.ColumnStyles[0].Width = firstCol;
            int total = 0;
            for (int r = 0; r < 4; r++)
            {
                int h0 = TextRenderer.MeasureText(cells[r, 0].Text, cells[r, 0].Font,
                    new Size(Math.Max(40, firstCol - padX * 2), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                int h1 = TextRenderer.MeasureText(cells[r, 1].Text, cells[r, 1].Font,
                    new Size(Math.Max(40, secondCol - padX * 2), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                int rowH = Math.Max(S(42), Math.Max(h0, h1) + padY * 2);
                grid.RowStyles[r].Height = rowH;
                total += rowH;
            }
            int wanted = total + 2;
            if (Height != wanted) Height = wanted;
            ClipGrid();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.White);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = UITheme.CreateRoundedRectanglePath(rect, S(10));
            using var fill = new SolidBrush(UITheme.White);
            using var pen = new Pen(UITheme.Neutral200, 1f);
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }
    }

    // ------------------------- Nền tảng -------------------------

    private void BuildPlatformsLoading()
    {
        AddNoticeBannerRow("SettingsPlatformsIntro", 12);
        AddTextRow("SettingsTabLoading", UITheme.AuthTextSecondary, UITheme.FontAuthBody, 0);
    }

    private async Task LoadPlatformsAsync(CancellationToken token)
    {
        var result = await projects.GetPlatformsAsync(projectId, token);
        if (IsDisposed || token.IsCancellationRequested) return;

        BeginRowsUpdate();
        try
        {
            HeaderCount = result.Platforms.Count;
            ClearRows();
            platformBoxes.Clear();
            savePlatformsButton = null;
            platformsDirty = false;
            AddNoticeBannerRow("SettingsPlatformsIntro", 12);
            if (result.Platforms.Count == 0)
            {
                AddTextRow("SettingsPlatformsEmpty", UITheme.AuthTextSecondary, UITheme.FontAuthBody, 0);
                return;
            }
            foreach (var item in result.Platforms)
            {
                var box = new PlatformCheckBox(item, canManage) { Enabled = canManage };
                box.CheckedChanged += (_, _) =>
                {
                    if (canManage && !IsDisposed)
                    {
                        platformsDirty = true;
                        if (savePlatformsButton is { IsDisposed: false } save) save.Enabled = true;
                    }
                };
                platformBoxes.Add(box);
                AddRow(box, 0);
            }
            if (canManage)
            {
                var save = CreateActionButton("SaveChanges");
                save.Enabled = false;
                save.Click += async (_, _) => await UpdatePlatformsAsync(save);
                savePlatformsButton = save;
                AddRow(ButtonRow(save, S(12)), 0);
            }
            else
            {
                AddTextRow("SettingsPlatformsReadOnly", UITheme.AuthTextSecondary, UITheme.FontAuthBody, 0);
            }
        }
        finally
        {
            EndRowsUpdate();
        }
    }

    private async Task UpdatePlatformsAsync(ProjectActionButton button)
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
        private bool hover;

        public long PlatformId { get; }

        public PlatformCheckBox(ProjectPlatformItem item, bool editable)
        {
            PlatformId = item.PlatformId;
            Checked = item.Enabled;
            AutoSize = false;
            Height = S(48);
            MinimumSize = new Size(0, S(48));
            Font = UITheme.FontAuthBody;
            ForeColor = UITheme.AuthTextPrimary;
            BackColor = UITheme.White;
            UseMnemonic = false;
            Cursor = editable ? Cursors.Hand : Cursors.Default;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            // Tên nền tảng là tên riêng, không dịch theo ngôn ngữ giao diện.
            Text = item.Name;
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            hover = false;
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.White);

            int pad = S(4);
            using (var divider = new Pen(UITheme.Neutral100, 1f))
                g.DrawLine(divider, pad, Height - 1, Width - pad, Height - 1);

            int box = S(18);
            int x = pad;
            int y = (Height - box) / 2;
            var boxRect = new Rectangle(x, y, box - 1, box - 1);
            using (var boxPath = UITheme.CreateRoundedRectanglePath(boxRect, S(5)))
            {
                if (Checked)
                {
                    using var fill = new SolidBrush(Enabled ? UITheme.Black : UITheme.Neutral400);
                    g.FillPath(fill, boxPath);
                }
                else
                {
                    using var fill = new SolidBrush(Enabled ? UITheme.White : UITheme.Neutral50);
                    g.FillPath(fill, boxPath);
                    Color border = !Enabled ? UITheme.Neutral200 : hover ? UITheme.Neutral900 : UITheme.Neutral300;
                    using var pen = new Pen(border, 1f);
                    g.DrawPath(pen, boxPath);
                }
                if (Checked)
                {
                    using var check = new Pen(UITheme.White, Math.Max(1.6f, 2f * DeviceDpi / 96f))
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round,
                        LineJoin = LineJoin.Round
                    };
                    Point[] points =
                    [
                        new(x + (int)(box * 0.26), y + (int)(box * 0.52)),
                        new(x + (int)(box * 0.44), y + (int)(box * 0.70)),
                        new(x + (int)(box * 0.76), y + (int)(box * 0.30))
                    ];
                    g.DrawLines(check, points);
                }
            }

            int textX = x + box + S(12);
            Color fore = Enabled ? UITheme.AuthTextPrimary : UITheme.Neutral400;
            Font font = Checked && Enabled ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;
            TextRenderer.DrawText(g, Text, font,
                new Rectangle(textX, 0, Math.Max(1, Width - textX - S(4)), Height), fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    // ------------------------- Thẻ (Tags) -------------------------

    private void BuildTagsLoading()
    {
        AddNoticeBannerRow("SettingsTagsIntro", 12);
        if (!canManage) AddNoticeBannerRow("SettingsTagReadOnly", 12);
        BuildTagsEditor();
        AddTextRow("SettingsTabLoading", UITheme.AuthTextSecondary, UITheme.FontAuthBody, 0);
    }

    private void BuildTagsEditor()
    {
        var inputBorder = new BufferedFieldPanel
        {
            BackColor = UITheme.White,
            ForeColor = UITheme.Neutral300,
            Padding = new Padding(S(12), 0, S(12), 0),
            Margin = Padding.Empty,
            Dock = DockStyle.Fill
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

        var addButton = CreateActionButton("SettingsTagAdd", RoundButtonStyle.Secondary, 40);
        addButton.Dock = DockStyle.None;
        addButton.Anchor = AnchorStyles.Left;
        addButton.Margin = Padding.Empty;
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
        var addRow = new TableLayoutPanel
        {
            Height = S(40),
            MinimumSize = new Size(0, S(40)),
            Margin = new Padding(0, 0, 0, S(12)),
            BackColor = UITheme.White,
            ColumnCount = 3,
            RowCount = 1,
            Padding = Padding.Empty
        };
        addRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(340)));
        addRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(8)));
        addRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        addRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        addRow.Controls.Add(inputBorder, 0, 0);
        addRow.Controls.Add(addButton, 2, 0);
        AddRow(addRow, 12);
    }

    private async Task LoadTagsAsync(CancellationToken token)
    {
        var result = await projects.GetTagsAsync(projectId, token);
        if (IsDisposed || token.IsCancellationRequested) return;

        BeginRowsUpdate();
        try
        {
            HeaderCount = result.Tags.Count;
            ClearRows();
            tagRows.Clear();
            addTagButton = null;
            AddNoticeBannerRow("SettingsTagsIntro", 12);
            if (!canManage) AddNoticeBannerRow("SettingsTagReadOnly", 12);
            BuildTagsEditor();
            if (result.Tags.Count == 0)
            {
                AddTextRow("SettingsTagEmpty", UITheme.AuthTextSecondary, UITheme.FontAuthBody, 0);
                return;
            }
            foreach (var tag in result.Tags)
            {
                var row = new TagRow(tag, canManage, ButtonWidth,
                    async edited => await RenameTagAsync(tag.TagId, edited),
                    async () => await DeleteTagAsync(tag));
                OnContentWidth(row.ApplyWidth);
                tagRows.Add(row);
                AddRow(row, 0);
            }
        }
        finally
        {
            EndRowsUpdate();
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

    private sealed class TagPillLabel : Label
    {
        public TagPillLabel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            BackColor = UITheme.White;
            UseMnemonic = false;
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.White);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UITheme.CreateRoundedRectanglePath(rect, S(6)))
            using (var fill = new SolidBrush(UITheme.Neutral100))
                g.FillPath(fill, path);
            TextRenderer.DrawText(g, Text, Font,
                new Rectangle(S(12), 0, Math.Max(1, Width - S(24)), Height), ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    private sealed class TagRow : Panel
    {
        private readonly bool canManage;
        private readonly Func<string, Task> rename;
        private readonly Func<Task> delete;
        private readonly Func<ProjectActionButton, string, int> measureButton;
        private readonly TagPillLabel pill = new();
        private readonly TextBox editor = new();
        private readonly Panel editorHost;
        private readonly ProjectActionButton renameButton = new();
        private readonly ProjectActionButton saveButton = new();
        private readonly ProjectActionButton cancelButton = new();
        private readonly ProjectActionButton deleteButton = new();
        private bool editing;

        public TagRow(ProjectTagItem tag, bool canManage, Func<ProjectActionButton, string, int> measureButton,
            Func<string, Task> rename, Func<Task> delete)
        {
            this.canManage = canManage;
            this.measureButton = measureButton;
            this.rename = rename;
            this.delete = delete;
            BackColor = UITheme.White;
            Height = S(56);
            MinimumSize = new Size(0, S(56));
            Margin = Padding.Empty;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;

            pill.Font = UITheme.FontAuthBodySemibold;
            pill.ForeColor = UITheme.AuthTextPrimary;
            pill.Text = tag.Name;

            editor.BorderStyle = BorderStyle.None;
            editor.Font = UITheme.FontAuthBody;
            editor.ForeColor = UITheme.AuthTextPrimary;
            editor.BackColor = UITheme.White;
            editor.Text = tag.Name;
            editorHost = new BufferedFieldPanel { Height = S(36), BackColor = UITheme.White, Visible = false };
            editorHost.Controls.Add(editor);
            UiTheme.StyleField(editorHost, editor);
            editorHost.Height = S(36);

            ConfigureButton(renameButton, "SettingsTagRename", RoundButtonStyle.Secondary);
            ConfigureButton(saveButton, "Save", RoundButtonStyle.Secondary);
            ConfigureButton(cancelButton, "Cancel", RoundButtonStyle.Secondary);
            ConfigureButton(deleteButton, "SettingsTagDelete", RoundButtonStyle.DangerGhost);
            saveButton.Visible = false;
            cancelButton.Visible = false;
            renameButton.Click += (_, _) => BeginEdit();
            saveButton.Click += async (_, _) => { string name = editor.Text.Trim(); EndEdit(); await rename(name); };
            cancelButton.Click += (_, _) => EndEdit();
            deleteButton.Click += async (_, _) => await delete();

            Controls.AddRange([pill, editorHost, renameButton, saveButton, cancelButton, deleteButton]);
            ApplyWidth(600);
            Paint += (_, e) =>
            {
                using var pen = new Pen(UITheme.Neutral100, 1f);
                e.Graphics.DrawLine(pen, S(4), Height - 1, Width - S(4), Height - 1);
            };
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        private void ConfigureButton(ProjectActionButton button, string key, RoundButtonStyle kind)
        {
            button.Style = kind;
            button.Font = UITheme.FontAuthBodySemibold;
            button.Height = S(36);
            button.UseMnemonic = false;
            Ui.Observe(button, () =>
            {
                button.Text = Ui.T(key);
                button.Width = measureButton(button, button.Text);
                ApplyWidth(Width);
            });
        }

        private void BeginEdit()
        {
            editing = true;
            editor.Text = pill.Text;
            pill.Visible = false;
            renameButton.Visible = false;
            deleteButton.Visible = false;
            editorHost.Visible = true;
            saveButton.Visible = true;
            cancelButton.Visible = true;
            ApplyWidth(Width);
            editor.Focus();
            editor.SelectAll();
        }

        private void EndEdit()
        {
            editing = false;
            editorHost.Visible = false;
            saveButton.Visible = false;
            cancelButton.Visible = false;
            pill.Visible = true;
            renameButton.Visible = canManage && !editing;
            deleteButton.Visible = canManage && !editing;
            ApplyWidth(Width);
        }

        public void ApplyWidth(int width)
        {
            if (width <= 2 || IsDisposed) return;
            int pad = S(4);
            int gap = S(8);
            int rowH = S(56);
            if (Height != rowH) Height = rowH;

            int right = width - pad;
            deleteButton.Location = new Point(right - deleteButton.Width, (rowH - deleteButton.Height) / 2);
            renameButton.Location = new Point(deleteButton.Left - gap - renameButton.Width, (rowH - renameButton.Height) / 2);
            saveButton.Location = new Point(right - saveButton.Width, (rowH - saveButton.Height) / 2);
            cancelButton.Location = new Point(saveButton.Left - gap - cancelButton.Width, (rowH - cancelButton.Height) / 2);

            int actionsW = Math.Max(renameButton.Width + gap + deleteButton.Width, saveButton.Width + gap + cancelButton.Width);
            int maxPill = Math.Max(S(72), width - pad * 2 - actionsW - gap * 2);
            int textW = TextRenderer.MeasureText(pill.Text, pill.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            int pillW = Math.Clamp(textW + S(24), Math.Min(S(48), maxPill), maxPill);
            pill.SetBounds(pad, (rowH - S(32)) / 2, pillW, S(32));

            int editorW = Math.Max(S(120), cancelButton.Left - gap - pad);
            editorHost.SetBounds(pad, (rowH - S(36)) / 2, editorW, S(36));
            renameButton.Visible = canManage && !editing;
            deleteButton.Visible = canManage && !editing;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            loadTokens.Cancel();
            loadTokens.Dispose();
            mutationTokens.Cancel();
            mutationTokens.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class BufferedFieldPanel : Panel
    {
        public BufferedFieldPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }
    }
}
