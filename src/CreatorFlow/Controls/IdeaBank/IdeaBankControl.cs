using CreatorFlow.Controls;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Helpers;
using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services;
using CreatorFlow.Services.Backends;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Theme;
using CreatorFlow.Forms.IdeaBank;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace CreatorFlow.Controls.IdeaBank;

/// <summary>
/// Trang Idea Bank (kho ý tưởng) của Project hiện hành:
///   - Danh sách Idea với trạng thái, tag, người tạo; chọn một dòng để xem mô tả + ghi chú ở khung dưới.
///   - Tìm kiếm theo từ khóa (có trễ ngắn để không truy vấn mỗi phím), lọc theo trạng thái và tag.
///   - Chuyển Idea thành Content (SCRUM-31): Content mới nằm ở cột Idea của Production Board, Idea gốc được giữ lại.
///   - Thêm / sửa / xóa theo quyền: nút bị tắt khi người dùng không có quyền (IdeaService vẫn kiểm tra lại khi ghi).
/// Layout tĩnh nằm trong IdeaBankControl.Designer.cs, file này chỉ chứa dữ liệu, sự kiện và logic.
/// </summary>
public partial class IdeaBankControl : UserControl
{
    private const string AllStatusLabel = "Tất cả trạng thái";
    private const string AllTagLabel = "Tất cả tag";
    private static string NoIdeasMessage => Ui.T("NoIdeasHint");

    // Null only in the parameterless constructor used by the Visual Studio Designer.
    private readonly IIdeaBackend? _ideaService;
    private readonly ToastNotification? _toast;
    private readonly System.Windows.Forms.Timer _searchTimer = new() { Interval = 300 };
    private List<Idea> _ideas = new();
    private bool _loading;
    private long? _pendingFocusIdeaId;

    public event EventHandler? IdeasChanged;
    public event EventHandler? CloseRequested;

    /// <summary>Constructor không tham số CHỈ để Visual Studio Designer mở được control. Không dùng khi chạy thật.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public IdeaBankControl()
    {
        InitializeComponent();
        _ideaService = null!;
    }

    public IdeaBankControl(IIdeaBackend ideaService)
    {
        InitializeComponent();
        _ideaService = ideaService;
        lblSubtitle.Text = Ui.T("AddEditTagAnnotateAndFilterProject");

        _toast = new ToastNotification();
        Controls.Add(_toast);

        cboStatus.Items.Add(Ui.Label(AllStatusLabel));
        foreach (IdeaStatus status in Enum.GetValues<IdeaStatus>())
            cboStatus.Items.Add(new StatusOption(status));
        cboStatus.SelectedIndex = 0;

        _searchTimer.Tick += (_, _) => { _searchTimer.Stop(); ReloadIdeas(); };
        txtSearch.TextChanged += (_, _) => { _searchTimer.Stop(); _searchTimer.Start(); };
        cboStatus.SelectedIndexChanged += (_, _) => ReloadIdeas();
        cboTag.SelectedIndexChanged += (_, _) => ReloadIdeas();

        Load += (_, _) =>
        {
            ReloadTagFilter();
            ReloadIdeas();
        };
        Disposed += (_, _) => _searchTimer.Dispose();

        BuildRedesignLayout();
    }

    private Idea? SelectedIdea => _table is not null ? _table.SelectedIdea : SelectedIdeaFromList;

    private Idea? SelectedIdeaFromList =>
        listViewIdeas.SelectedItems.Count > 0 ? listViewIdeas.SelectedItems[0].Tag as Idea : null;

    /// <summary>Chọn một Idea cụ thể, dùng khi điều hướng từ kết quả tìm kiếm toàn cục.</summary>
    public bool FocusIdea(long ideaId)
    {
        if (ideaId <= 0 || _ideaService is null) return false;
        _pendingFocusIdeaId = ideaId;
        if (!IsHandleCreated) return true;

        if (_ideas.All(idea => idea.IdeaId != ideaId))
        {
            _loading = true;
            try
            {
                txtSearch.Clear();
                cboStatus.SelectedIndex = 0;
                cboTag.SelectedIndex = 0;
            }
            finally { _loading = false; }
            ReloadIdeas();
        }

        FocusPendingIdea();
        return _ideas.Any(idea => idea.IdeaId == ideaId);
    }

    private void FocusPendingIdea()
    {
        if (_pendingFocusIdeaId is not long ideaId) return;
        if (_table?.SelectedIdea?.IdeaId != ideaId) ShowIdeaPage();
        ListViewItem? item = listViewIdeas.Items.Cast<ListViewItem>()
            .FirstOrDefault(row => (row.Tag as Idea)?.IdeaId == ideaId);
        if (item is null) return;

        item.Selected = true;
        item.Focused = true;
        item.EnsureVisible();
        if (_table is not null) { _table.SelectIdea(ideaId); _table.Focus(); }
        else listViewIdeas.Focus();
        _pendingFocusIdeaId = null;
        UpdateDetailAndButtons();
    }

    private static long ProjectId => CurrentSession.CurrentProjectId;
    private static long UserId => CurrentSession.CurrentUserId;

    // ==========================================================
    // Tải & lọc dữ liệu
    // ==========================================================
    private IdeaFilter BuildFilter()
    {
        string? tag = cboTag.SelectedIndex > 0 ? cboTag.SelectedItem as string : null;
        return new IdeaFilter
        {
            SearchText = txtSearch.Text.Trim(),
            Status = (cboStatus.SelectedItem as StatusOption)?.Status,
            Tag = tag,
        };
    }

    private void ReloadTagFilter()
    {
        string? previous = cboTag.SelectedIndex > 0 ? cboTag.SelectedItem as string : null;

        _loading = true;
        try
        {
            cboTag.Items.Clear();
            cboTag.Items.Add(Ui.Label(AllTagLabel));
            foreach (string tag in SafeGetProjectTags())
                cboTag.Items.Add(tag);

            int index = previous is null ? 0 : cboTag.Items.IndexOf(previous);
            cboTag.SelectedIndex = index < 0 ? 0 : index;
        }
        finally
        {
            _loading = false;
        }
        RefreshFilterVisualsAndTooltips();
    }

    private List<string> SafeGetProjectTags()
    {
        if (_ideaService is null) return new List<string>();
        try { return _ideaService.GetProjectTags(ProjectId, UserId); }
        catch (Exception ex) when (ex is UnauthorizedWorkflowActionException or IdeaValidationException) { return new List<string>(); }
    }

    private readonly TablePager _pager = new();
    private (long Project, string Search, int Status, string Tag)? _lastFilter;

    private void ShowIdeaPage(long? selectedId = null)
    {
        int focusIndex = _ideas.FindIndex(i => i.IdeaId == _pendingFocusIdeaId);
        var page = _pager.Slice(_ideas, focusIndex);
        _table?.SetIdeas(page, _pendingFocusIdeaId, selectedId);
        listViewIdeas.BeginUpdate();
        try
        {
            listViewIdeas.Items.Clear();
            foreach (var idea in page)
            {
                var item = new ListViewItem(idea.Code) { Tag = idea };
                item.SubItems.Add(idea.Title);
                item.SubItems.Add(Ui.IdeaStatusLabel(idea.Status));
                item.SubItems.Add(idea.Tags.Count == 0 ? "—" : string.Join(", ", idea.Tags));
                item.SubItems.Add(idea.CreatedByName);
                item.SubItems.Add(idea.UpdatedAt.ToString(Ui.DatePattern));
                listViewIdeas.Items.Add(item);
                if (idea.IdeaId == selectedId || idea.IdeaId == _pendingFocusIdeaId) item.Selected = true;
            }
        }
        finally
        {
            listViewIdeas.EndUpdate();
        }
        _table?.SetFooterSummary(_pager.Summary);
        UpdateDetailAndButtons();
    }

    private void ReloadIdeas()
    {
        if (_loading || _ideaService is null) return;

        var filter = (ProjectId, txtSearch.Text, cboStatus.SelectedIndex, cboTag.Text);
        if (_lastFilter != filter) _pager.Reset();
        _lastFilter = filter;
        long? selectedId = SelectedIdea?.IdeaId;
        string? loadError = null;
        try
        {
            _ideas = _ideaService.GetIdeas(ProjectId, UserId, BuildFilter());
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            _ideas = new List<Idea>();
            loadError = Ui.Error(ex);
        }
        catch (IdeaValidationException ex)
        {
            // Lỗi tải dữ liệu được hiển thị ngay trong trang. MessageBox modal ở đây làm
            // trang nền bị đổi kích thước khi form cha đang chuyển/đo lại layout.
            _ideas = new List<Idea>();
            loadError = Ui.Error(ex);
        }


        ShowIdeaPage(selectedId);
        ApplyLoadError(loadError);

        lblCount.Text = loadError is not null
            ? Ui.T("CouldNotLoadIdeas")
            : _ideas.Count == 0 ? Ui.T("NoMatchingIdeas") : string.Format(Ui.T("IdeaBankControl_Ideas"), _ideas.Count);
        if (loadError is not null) _table?.SetFooterSummary(lblCount.Text);
        lblEmptyState.Text = loadError ?? NoIdeasMessage;
        lblEmptyState.ForeColor = loadError is null ? UITheme.Neutral600 : UITheme.Danger;
        lblEmptyState.Font = loadError is null ? UITheme.FontH2 : UITheme.FontBody;
        lblEmptyState.Visible = _ideas.Count == 0;
        listViewIdeas.Visible = _ideas.Count > 0;
        UpdateDetailAndButtons();
        ResizeIdeaColumns();
        FocusPendingIdea();
    }

    public void RefreshProjectPermissions() => ReloadIdeas();

    private void UpdateDetailAndButtons()
    {
        var idea = SelectedIdea;
        var service = _ideaService;
        btnNew.Enabled = service?.CanCreate(ProjectId, UserId) == true;
        btnEdit.Enabled = service is not null && idea is not null && service.CanEdit(idea, UserId);
        btnDelete.Enabled = service is not null && idea is not null && service.CanDelete(idea, UserId);
        btnConvert.Enabled = service is not null && idea is not null && service.CanConvert(idea, UserId);
        btnClose.Enabled = idea is not null;

        if (idea is null)
        {
            txtDetail.Text = string.Empty;
            txtDetail.Visible = false;
            detailPlaceholder.Visible = true;
            detailPlaceholder.Invalidate();
            return;
        }

        txtDetail.Visible = true;
        detailPlaceholder.Visible = false;
        txtDetail.Text =
            $"{idea.Code} — {idea.Title}" + Environment.NewLine +
            Ui.T("Description2") + (idea.Description.Length == 0 ? Ui.T("None2") : idea.Description) + Environment.NewLine +
            Ui.T("Notes2") + (idea.Note.Length == 0 ? Ui.T("None2") : idea.Note) +
            (idea.ConvertedContentId is long contentId
                ? Environment.NewLine + string.Format(Ui.T("IdeaBankControl_ConvertedToContent"), contentId)
                : string.Empty);
    }

    // ==========================================================
    // Sự kiện giao diện
    // ==========================================================
    private void listViewIdeas_SelectedIndexChanged(object? sender, EventArgs e) => UpdateDetailAndButtons();

    private void listViewIdeas_DoubleClick(object? sender, EventArgs e)
    {
        if (btnEdit.Enabled) btnEdit_Click(sender, e);
    }

    private void listViewIdeas_SizeChanged(object? sender, EventArgs e) => ResizeIdeaColumns();

    private void lblSearchIcon_Paint(object? sender, PaintEventArgs e) =>
        UIIcons.Search(e.Graphics,
            new Rectangle((lblSearchIcon.Width - 17) / 2, (lblSearchIcon.Height - 17) / 2, 17, 17),
            Color.FromArgb(148, 163, 184));

    private void footerPanel_Paint(object? sender, PaintEventArgs e)
    {
        using var pen = new Pen(Color.FromArgb(238, 240, 243));
        e.Graphics.DrawLine(pen, 0, 0, footerPanel.Width, 0);
    }

    private void listViewIdeas_DrawColumnHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        using var background = new SolidBrush(Color.FromArgb(248, 250, 253));
        e.Graphics.FillRectangle(background, e.Bounds);
        TextRenderer.DrawText(e.Graphics, e.Header?.Text ?? string.Empty, UITheme.FontLabelBold,
            Rectangle.Inflate(e.Bounds, -12, 0), Color.FromArgb(91, 111, 143),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        using var divider = new Pen(Color.FromArgb(232, 237, 245));
        e.Graphics.DrawLine(divider, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
    }

    private void listViewIdeas_DrawItem(object? sender, DrawListViewItemEventArgs e)
    {
        // The item background is painted with each subitem so the selected row fills the full width.
    }

    private void listViewIdeas_DrawSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        bool selected = e.Item?.Selected == true;
        Color rowColor = selected ? Color.FromArgb(245, 243, 255) : Color.White;
        using (var background = new SolidBrush(rowColor))
            e.Graphics.FillRectangle(background, e.Bounds);

        if (e.ColumnIndex == 2 && e.Item?.Tag is Idea idea)
        {
            DrawStatusPill(e.Graphics, e.Bounds, idea.Status);
        }
        else if (e.ColumnIndex == 3 && e.Item?.Tag is Idea taggedIdea)
        {
            DrawTagPills(e.Graphics, e.Bounds, taggedIdea.Tags);
        }
        else
        {
            Font font = e.ColumnIndex == 0 ? UITheme.FontMono : e.ColumnIndex == 1 ? UITheme.FontBodyBold : UITheme.FontBody;
            Color color = e.ColumnIndex == 0 ? Color.FromArgb(132, 150, 177) : Color.FromArgb(48, 63, 88);
            TextRenderer.DrawText(e.Graphics, e.SubItem?.Text ?? string.Empty, font,
                Rectangle.Inflate(e.Bounds, -12, 0), color,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        using var divider = new Pen(Color.FromArgb(239, 243, 248));
        e.Graphics.DrawLine(divider, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
    }

    private static void DrawTagPills(Graphics graphics, Rectangle cellBounds, IReadOnlyList<string> tags)
    {
        if (tags.Count == 0)
        {
            TextRenderer.DrawText(graphics, "—", UITheme.FontBody, Rectangle.Inflate(cellBounds, -12, 0),
                Color.FromArgb(151, 165, 187), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            return;
        }

        int x = cellBounds.Left + 10;
        int y = cellBounds.Top + (cellBounds.Height - 24) / 2;
        foreach (string tag in tags)
        {
            int width = Math.Min(cellBounds.Right - x - 8, TextRenderer.MeasureText(tag, UITheme.FontMicro).Width + 18);
            if (width < 20) break;
            var badge = new Rectangle(x, y, width, 24);
            using var path = UITheme.CreateRoundedRectanglePath(badge, 6);
            using var fill = new SolidBrush(Color.FromArgb(23, 32, 51));
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.FillPath(fill, path);
            TextRenderer.DrawText(graphics, tag, UITheme.FontMicro,
                new Rectangle(badge.X + 8, badge.Y, badge.Width - 16, badge.Height), Color.White,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            x += width + 6;
        }
    }

    private static void DrawStatusPill(Graphics graphics, Rectangle cellBounds, IdeaStatus status)
    {
        (Color background, Color foreground) = status switch
        {
            IdeaStatus.Backlog => (Color.FromArgb(243, 238, 255), Color.FromArgb(109, 40, 217)),
            IdeaStatus.Converted => (Color.FromArgb(245, 245, 247), Color.FromArgb(71, 85, 105)),
            IdeaStatus.Archived => (Color.FromArgb(245, 245, 245), Color.FromArgb(107, 114, 128)),
            _ => (Color.FromArgb(241, 245, 249), Color.FromArgb(91, 111, 143)),
        };

        string text = Ui.IdeaStatusLabel(status);
        int width = Math.Min(cellBounds.Width - 16, TextRenderer.MeasureText(text, UITheme.FontLabel).Width + 24);
        int height = 24;
        if (width < 8 || cellBounds.Height < height) return;
        var pill = new Rectangle(cellBounds.Left + 10, cellBounds.Top + (cellBounds.Height - height) / 2, width, height);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = UITheme.CreateRoundedRectanglePath(pill, height / 2);
        using var fill = new SolidBrush(background);
        graphics.FillPath(fill, path);
        using var dot = new SolidBrush(foreground);
        graphics.FillEllipse(dot, pill.X + 8, pill.Y + 9, 6, 6);
        TextRenderer.DrawText(graphics, text, UITheme.FontLabel,
            new Rectangle(pill.X + 18, pill.Y, pill.Width - 20, pill.Height), foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private void ResizeIdeaColumns()
    {
        if (listViewIdeas.Columns.Count != 6 || listViewIdeas.ClientSize.Width <= 0) return;
        int width = Math.Max(0, listViewIdeas.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
        listViewIdeas.Columns[0].Width = Math.Max(82, (int)(width * 0.10));
        listViewIdeas.Columns[1].Width = Math.Max(220, (int)(width * 0.38));
        listViewIdeas.Columns[2].Width = Math.Max(150, (int)(width * 0.15));
        listViewIdeas.Columns[3].Width = Math.Max(100, (int)(width * 0.10));
        listViewIdeas.Columns[4].Width = Math.Max(140, (int)(width * 0.15));
        listViewIdeas.Columns[5].Width = Math.Max(105, width - listViewIdeas.Columns.Cast<ColumnHeader>().Take(5).Sum(column => column.Width));
    }

    private void btnClose_Click(object? sender, EventArgs e)
    {
        _table?.ClearSelection();
        if (listViewIdeas.SelectedItems.Count > 0) listViewIdeas.SelectedItems.Clear();
        UpdateDetailAndButtons();
    }

    private void btnClearFilter_Click(object? sender, EventArgs e)
    {
        _loading = true;
        txtSearch.Text = string.Empty;
        cboStatus.SelectedIndex = 0;
        if (cboTag.Items.Count > 0) cboTag.SelectedIndex = 0;
        _loading = false;
        RefreshFilterVisualsAndTooltips();
        ReloadIdeas();
    }

    private void btnNew_Click(object? sender, EventArgs e)
    {
        var service = _ideaService;
        if (service is null) return;
        using var dialog = new IdeaEditDialog(SafeGetProjectTags());
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        Execute(() => service.Create(ProjectId, dialog.Draft, UserId), Ui.T("IdeaAdded"));
    }

    private void btnEdit_Click(object? sender, EventArgs e)
    {
        var service = _ideaService;
        var idea = SelectedIdea;
        if (service is null || idea is null) return;

        using var dialog = new IdeaEditDialog(SafeGetProjectTags(), idea);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        Execute(() => service.Update(idea.IdeaId, dialog.Draft, UserId), Ui.T("IdeaUpdated"));
    }

    private void btnConvert_Click(object? sender, EventArgs e)
    {
        var service = _ideaService;
        var idea = SelectedIdea;
        if (service is null || idea is null) return;

        var confirm = MessageBox.Show(this,
            string.Format(Ui.T("IdeaBankControl_ConvertToContent"), idea.Title, Environment.NewLine, Environment.NewLine) +
            Ui.T("IdeaConversionHint"),
            Ui.T("ConvertToContent"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        Execute(() => service.ConvertToContent(idea.IdeaId, UserId), Ui.T("ConvertedToContent"));
    }

    private void btnDelete_Click(object? sender, EventArgs e)
    {
        var service = _ideaService;
        var idea = SelectedIdea;
        if (service is null || idea is null) return;

        var confirm = MessageBox.Show(this, string.Format(Ui.T("IdeaBankControl_DeleteIdeaThisCannotBe"), idea.Title),
            Ui.T("DeleteIdea"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.Yes) return;

        Execute(() => service.Delete(idea.IdeaId, UserId), Ui.T("IdeaDeleted"));
    }

    /// <summary>Chạy một thao tác ghi, hiện lỗi nghiệp vụ bằng hộp thoại, thành công thì tải lại danh sách và báo toast.</summary>
    private void Execute(Action action, string successToast)
    {
        try
        {
            action();
        }
        catch (IdeaValidationException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("InvalidInput2"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("PermissionDenied"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        ReloadTagFilter();
        ReloadIdeas();
        IdeasChanged?.Invoke(this, EventArgs.Empty);
        _toast?.ShowToast(this, successToast);
    }

    // ==========================================================
    // Giao diện Monochrome Editorial đồng bộ 100% với trang "Kho nội dung" (ContentLibraryControl).
    // Chỉ thay đổi trình bày: control gốc được giữ nguyên Name/sự kiện/logic, chuyển cha và bố trí lại bằng code.
    // ==========================================================
    private enum SkinKind { Primary, Secondary, Emphasis, Quiet, Danger }

    private DoubleBufferedPanel? _body;
    private DoubleBufferedPanel? _footerBand;
    private RoundedSurfacePanel? _searchSurface;
    private SearchGlyphControl? _searchGlyph;
    private RoundedSurfacePanel? _statusSurface;
    private Panel? _statusClip;
    private RoundedSurfacePanel? _tagSurface;
    private Panel? _tagClip;
    private RoundedSurfacePanel? _detailCard;
    private SkinButton? _skinNew;
    private SkinButton? _skinClear;
    private SkinButton? _skinConvert;
    private SkinButton? _skinEdit;
    private SkinButton? _skinDelete;
    private SkinButton? _skinClose;
    private IdeaTable? _table;
    private Panel? _errorHost;
    private Label? _errorBanner;
    private readonly ToolTip _tips = new() { InitialDelay = 240, ReshowDelay = 120, ShowAlways = true };
    private readonly List<Action> _filterVisualRefreshers = new();
    private int _contentLeft;
    private int _contentWidth;
    private bool _layingOut;

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96.0);

    private static void MoveTo(Control control, Control newParent)
    {
        control.Parent?.Controls.Remove(control);
        control.Dock = DockStyle.None;
        control.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        newParent.Controls.Add(control);
    }

    private void BuildRedesignLayout()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;

        SuspendLayout();
        BackColor = UITheme.Neutral50;

        _body = new DoubleBufferedPanel { Name = "ideaBody", Dock = DockStyle.Fill, BackColor = UITheme.Neutral50, TabIndex = 0 };
        _footerBand = new DoubleBufferedPanel { Name = "ideaFooterBand", Dock = DockStyle.Bottom, BackColor = UITheme.Neutral50, TabIndex = 1 };
        _footerBand.Paint += FooterBand_Paint;
        Controls.Add(_footerBand);
        Controls.Add(_body);
        pageLayout.Visible = false;

        // 1. Header đồng bộ 100% với trang "Kho nội dung": Tiêu đề AutoSize + 1 dòng mô tả gọn sạch, không pill/tên Project thừa
        MoveTo(lblPageTitle, _body);
        lblPageTitle.Text = Ui.T("IdeaBank");
        lblPageTitle.AutoSize = true;
        lblPageTitle.UseMnemonic = false;
        lblPageTitle.Font = UITheme.FontAuthTitle;
        lblPageTitle.ForeColor = UITheme.AuthTextPrimary;
        lblPageTitle.BackColor = Color.Transparent;
        lblPageTitle.Margin = Padding.Empty;
        lblPageTitle.Padding = Padding.Empty;

        MoveTo(lblSubtitle, _body);
        lblSubtitle.AutoSize = true;
        lblSubtitle.AutoEllipsis = false;
        lblSubtitle.UseMnemonic = false;
        lblSubtitle.Font = UITheme.FontAuthBody;
        lblSubtitle.ForeColor = UITheme.AuthTextSecondary;
        lblSubtitle.BackColor = Color.Transparent;
        lblSubtitle.Margin = Padding.Empty;
        lblSubtitle.Padding = Padding.Empty;

        // Nút "+ Thêm ý tưởng" (nút đen duy nhất trên trang)
        _skinNew = MakeSkin(btnNew, SkinKind.Primary, btnNew_Click, 0, true);
        _body.Controls.Add(_skinNew);

        // 2. Thanh tìm kiếm & bộ lọc đồng bộ 100% RoundedSurfacePanel + OwnerDrawFixed + chuyển viền 120ms của "Kho nội dung"
        _searchSurface = new RoundedSurfacePanel
        {
            Name = "ideaSearchSurface",
            FillColor = UITheme.White,
            BackColor = UITheme.White,
            BorderColor = UITheme.Neutral300,
            Radius = 8,
            Cursor = Cursors.IBeam,
            TabIndex = 1,
        };
        _searchGlyph = new SearchGlyphControl
        {
            Dock = DockStyle.None,
            BackColor = UITheme.White,
            Cursor = Cursors.IBeam,
        };
        _searchGlyph.Click += (_, _) => { if (txtSearch.Enabled && txtSearch.CanFocus) txtSearch.Focus(); };
        _searchSurface.Controls.Add(_searchGlyph);

        MoveTo(txtSearch, _searchSurface);
        txtSearch.BorderStyle = BorderStyle.None;
        txtSearch.BackColor = UITheme.White;
        txtSearch.ForeColor = UITheme.AuthTextPrimary;
        txtSearch.Font = UITheme.FontAuthBody;
        txtSearch.Margin = Padding.Empty;
        txtSearch.TabIndex = 0;
        WireFilterSurface(_searchSurface, txtSearch, () => !string.IsNullOrWhiteSpace(txtSearch.Text));
        txtSearch.TextChanged += (_, _) => RefreshFilterVisualsAndTooltips();
        _body.Controls.Add(_searchSurface);

        _statusSurface = new RoundedSurfacePanel { Name = "ideaStatusSurface", TabIndex = 2 };
        _statusClip = new Panel { BackColor = UITheme.White, Margin = Padding.Empty, Padding = Padding.Empty, TabStop = false };
        PrepareComboSurface(_statusSurface, _statusClip, cboStatus);
        _body.Controls.Add(_statusSurface);

        _tagSurface = new RoundedSurfacePanel { Name = "ideaTagSurface", TabIndex = 3 };
        _tagClip = new Panel { BackColor = UITheme.White, Margin = Padding.Empty, Padding = Padding.Empty, TabStop = false };
        PrepareComboSurface(_tagSurface, _tagClip, cboTag);
        _body.Controls.Add(_tagSurface);

        _skinClear = MakeSkin(btnClearFilter, SkinKind.Secondary, btnClearFilter_Click, 4, false);
        _body.Controls.Add(_skinClear);

        // 3. Banner lỗi tải chuẩn Auth đặt giữa thanh lọc và bảng
        _errorHost = new Panel { BackColor = UITheme.Neutral50, Visible = false, Name = "ideaErrorHost", Margin = Padding.Empty, Padding = Padding.Empty };
        _errorBanner = new Label { Name = "ideaErrorBanner", Location = Point.Empty };
        _errorHost.Controls.Add(_errorBanner);
        UiTheme.StyleAuthBanner(_errorBanner);
        _body.Controls.Add(_errorHost);

        // 4. Khối bảng đơn sắc cố định Header trên + Footer dưới, chính giữa kéo trượt lên xuống y hệt "Kho nội dung"
        listSurface.Visible = false;
        _table = new IdeaTable { Name = "ideaTable", TabIndex = 5, AccessibleName = listViewIdeas.AccessibleName };
        _pager.Attach(_table, () => S(46));
        _pager.PageChanged += () => ShowIdeaPage();
        _table.EmptyMessage = () => lblEmptyState.Text;
        _table.SelectionChanged += (_, _) => UpdateDetailAndButtons();
        _table.ItemActivated += (_, _) => { if (btnEdit.Enabled) btnEdit_Click(this, EventArgs.Empty); };
        _body.Controls.Add(_table);

        // 5. Khung chi tiết bo góc 12px GDI+ mượt (không lòi 4 góc trắng trên nền #FAFAFA), giữ nguyên txtDetail chọn/sao chép
        detailsSurface.Visible = false;
        _detailCard = new RoundedSurfacePanel
        {
            Name = "ideaDetailCard",
            FillColor = UITheme.White,
            BackColor = UITheme.White,
            BorderColor = UITheme.Neutral200,
            BorderWidth = 1f,
            Radius = 12,
            TabIndex = 6,
        };
        MoveTo(txtDetail, _detailCard);
        MoveTo(detailPlaceholder, _detailCard);
        txtDetail.Font = UITheme.FontAuthBody;
        txtDetail.ForeColor = UITheme.Neutral600;
        txtDetail.BackColor = UITheme.White;

        detailPlaceholder.BackColor = UITheme.White;
        lblDetailIcon.Visible = false;
        lblDetailEmpty.Visible = false;
        detailPlaceholder.Paint += DetailPlaceholder_Paint;
        _body.Controls.Add(_detailCard);

        // 6. Chân trang cố định ở đáy: nhãn đếm đã nằm trong Footer bảng (lblCount vẫn giữ nguyên Text cho logic/test), bên phải là 4 nút phụ
        MoveTo(lblCount, _footerBand);
        lblCount.Visible = false;

        _skinConvert = MakeSkin(btnConvert, SkinKind.Emphasis, btnConvert_Click, 1, false);
        _skinEdit = MakeSkin(btnEdit, SkinKind.Secondary, btnEdit_Click, 2, false);
        _skinDelete = MakeSkin(btnDelete, SkinKind.Danger, btnDelete_Click, 3, false);
        _skinClose = MakeSkin(btnClose, SkinKind.Quiet, btnClose_Click, 4, false);
        btnClose.Enabled = SelectedIdea is not null;
        foreach (SkinButton skin in new[] { _skinConvert, _skinEdit, _skinDelete, _skinClose })
            _footerBand.Controls.Add(skin);

        _body.Resize += (_, _) => LayoutPage();
        VisibleChanged += (_, _) => { if (Visible) LayoutPage(); };
        Load += (_, _) =>
        {
            RefreshFilterVisualsAndTooltips();
            LayoutPage();
        };

        _body.BringToFront();
        _toast?.BringToFront();
        ResumeLayout(false);
        RefreshFilterVisualsAndTooltips();
        LayoutPage();
    }

    private void DetailPlaceholder_Paint(object? sender, PaintEventArgs e)
    {
        if (detailPlaceholder.Width <= 4 || detailPlaceholder.Height <= 4) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(UITheme.White);

        int iconSz = S(18);
        int gap = S(6);
        string text = lblDetailEmpty.Text;
        int textH = TextRenderer.MeasureText(g, "Ág", UITheme.FontAuthBody, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        int blockH = iconSz + gap + textH;
        int startY = Math.Max(S(4), (detailPlaceholder.Height - blockH) / 2);

        var iconRect = new Rectangle((detailPlaceholder.Width - iconSz) / 2, startY, iconSz, iconSz);
        using (var pen = new Pen(UITheme.Neutral400, 1.4f))
        using (var iconPath = UITheme.CreateRoundedRectanglePath(iconRect, S(3)))
        {
            g.DrawPath(pen, iconPath);
            int lx1 = iconRect.X + S(4), lx2 = iconRect.Right - S(4);
            g.DrawLine(pen, lx1, iconRect.Y + S(6), lx2, iconRect.Y + S(6));
            g.DrawLine(pen, lx1, iconRect.Y + S(10), lx2, iconRect.Y + S(10));
            g.DrawLine(pen, lx1, iconRect.Y + S(14), lx2 - S(3), iconRect.Y + S(14));
        }

        var textRect = new Rectangle(0, iconRect.Bottom + gap, detailPlaceholder.Width, textH + S(2));
        TextRenderer.DrawText(
            g,
            text,
            UITheme.FontAuthBody,
            textRect,
            UITheme.AuthTextSecondary,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }

    private SkinButton MakeSkin(ProjectActionButton original, SkinKind kind, EventHandler click, int tabIndex, bool plus)
    {
        var skin = new SkinButton(kind, plus)
        {
            Text = original.Text,
            AccessibleName = string.IsNullOrEmpty(original.AccessibleName) ? original.Text : original.AccessibleName,
            TabIndex = tabIndex,
            Enabled = original.Enabled,
        };
        skin.Name = original.Name;
        original.Name += "Legacy";
        original.TabStop = false;
        original.EnabledChanged += (_, _) => skin.Enabled = original.Enabled;
        original.TextChanged += (_, _) => skin.Text = original.Text;
        skin.Click += click;
        return skin;
    }

    private void PrepareComboSurface(RoundedSurfacePanel surface, Panel clipHost, ComboBox combo)
    {
        surface.FillColor = UITheme.White;
        surface.BackColor = UITheme.White;
        surface.BorderColor = UITheme.Neutral300;
        surface.Radius = 8;
        surface.ShowChevron = true;
        surface.Cursor = Cursors.Hand;

        MoveTo(combo, clipHost);
        combo.TabIndex = 0;
        combo.SelectedIndexChanged += (_, _) => RefreshFilterVisualsAndTooltips();
        surface.AttachSprintStyleCombo(clipHost, combo);

        WireFilterSurface(surface, combo, () => combo.SelectedIndex > 0);
    }

    private void WireFilterSurface(RoundedSurfacePanel surface, Control input, Func<bool> isActiveFilter)
    {
        bool focused = false;
        bool hovered = false;
        Color targetBorder = UITheme.Neutral300;
        bool isTextBox = input is TextBox;

        Color ResolveBorderColor()
        {
            if (!input.Enabled) return UITheme.Neutral200;
            if (isTextBox && focused) return UITheme.Neutral900;
            if (!isTextBox && focused && ShowFocusCues) return UITheme.Neutral900;
            if (hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        void UpdateVisual(bool animate)
        {
            surface.FillColor = input.Enabled ? UITheme.White : UITheme.Neutral100;
            bool strongFocusBorder = input.Enabled && ((isTextBox && focused) || (!isTextBox && focused && ShowFocusCues));
            surface.BorderWidth = strongFocusBorder ? 1.5f : 1f;
            Color next = ResolveBorderColor();
            if (!animate || !surface.IsHandleCreated)
            {
                targetBorder = next;
                surface.BorderColor = next;
            }
            else if (next.ToArgb() != targetBorder.ToArgb())
            {
                targetBorder = next;
                UiTheme.AnimateColor(surface, surface.BorderColor, next, c => surface.BorderColor = c, 120);
            }
            else
            {
                surface.Invalidate();
            }

            if (input is ComboBox cb)
            {
                if (!ReferenceEquals(cb.Font, UITheme.FontAuthBody)) cb.Font = UITheme.FontAuthBody;
                if (cb.ForeColor != UITheme.AuthTextPrimary) cb.ForeColor = UITheme.AuthTextPrimary;
                surface.Invalidate();
            }
        }

        void CheckHoverLeave()
        {
            if (surface.IsDisposed) return;
            bool inside = surface.IsHandleCreated && surface.ClientRectangle.Contains(surface.PointToClient(Cursor.Position));
            if (!inside && hovered)
            {
                hovered = false;
                UpdateVisual(animate: true);
            }
        }

        if (isTextBox)
            surface.Click += (_, _) => { if (input.Enabled && input.CanFocus) input.Focus(); };

        surface.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateVisual(animate: true); } };
        surface.MouseLeave += (_, _) => CheckHoverLeave();
        input.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateVisual(animate: true); } };
        input.MouseLeave += (_, _) => CheckHoverLeave();
        if (input.Parent is Control host && !ReferenceEquals(host, surface))
        {
            host.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateVisual(animate: true); } };
            host.MouseLeave += (_, _) => CheckHoverLeave();
        }
        input.GotFocus += (_, _) => { focused = true; UpdateVisual(animate: true); };
        input.LostFocus += (_, _) => { focused = false; UpdateVisual(animate: true); };

        _filterVisualRefreshers.Add(() => UpdateVisual(animate: false));
        UpdateVisual(animate: false);
    }

    private void RefreshFilterVisualsAndTooltips()
    {
        foreach (Action refresh in _filterVisualRefreshers) refresh();

        if (_searchSurface is not null)
        {
            string searchTip = string.IsNullOrWhiteSpace(txtSearch.Text) ? txtSearch.PlaceholderText : txtSearch.Text;
            _tips.SetToolTip(_searchSurface, searchTip);
            _tips.SetToolTip(txtSearch, searchTip);
        }
        foreach ((RoundedSurfacePanel? surface, ComboBox combo) in new[] { (_statusSurface, cboStatus), (_tagSurface, cboTag) })
        {
            if (surface is null) continue;
            string tip = combo.SelectedItem?.ToString() ?? combo.AccessibleName ?? string.Empty;
            _tips.SetToolTip(surface, tip);
            _tips.SetToolTip(combo, tip);
            if (combo.Parent is Control clip && !ReferenceEquals(clip, surface))
                _tips.SetToolTip(clip, tip);
        }
    }

    private void LayoutPage()
    {
        if (_body is null || _footerBand is null || _searchSurface is null || _searchGlyph is null ||
            _statusSurface is null || _statusClip is null || _tagSurface is null || _tagClip is null ||
            _detailCard is null || _skinNew is null || _skinClear is null || _skinConvert is null ||
            _skinEdit is null || _skinDelete is null || _skinClose is null || _layingOut) return;

        _layingOut = true;
        try
        {
            int btnRowH = S(40);
            int footerTopPad = S(14);
            int footerBottomPad = S(24);
            int footerH = 1 + footerTopPad + btnRowH + footerBottomPad;
            if (_footerBand.Height != footerH) _footerBand.Height = footerH;

            Size bs = _body.ClientSize;
            if (bs.Width <= 2 || bs.Height <= 2) return;

            _body.SuspendLayout();
            _footerBand.SuspendLayout();

            int marginX = S(32);
            int marginTop = S(20); // Khớp chính xác topPad = S(20) của "Kho nội dung", "Bảng sản xuất" và "Tổng quan"
            int tierGap = S(24);
            int sectionGap = S(16);
            int cw = Math.Max(S(320), Math.Min(S(1440), bs.Width - 2 * marginX));
            int left = marginX + Math.Max(0, (bs.Width - 2 * marginX - cw) / 2);
            _contentLeft = left;
            _contentWidth = cw;

            // 1. Header đồng bộ y hệt "Kho nội dung" (AutoSize = true, không bao giờ cắt chữ ở mọi mức DPI)
            int btnH = S(42);
            int btnW = _skinNew.PreferredVisualWidth;
            bool narrow = cw < S(600);
            int textAvailW = narrow ? cw : Math.Max(S(200), cw - btnW - S(20));

            lblSubtitle.MaximumSize = new Size(textAvailW, 0);
            lblPageTitle.Location = new Point(left - S(3), marginTop);
            int titleH = lblPageTitle.Height;
            int subtitleTop = marginTop + titleH + S(8);
            lblSubtitle.Location = new Point(left - S(2), subtitleTop);
            int descH = lblSubtitle.Height;

            int headerBottom;
            if (narrow)
            {
                int btnY = subtitleTop + descH + S(12);
                _skinNew.SetBounds(left, btnY, btnW, btnH);
                headerBottom = btnY + btnH;
            }
            else
            {
                int textBlockH = titleH + S(8) + descH;
                int btnY = marginTop + Math.Max(0, (textBlockH - btnH) / 2);
                _skinNew.SetBounds(left + cw - btnW, btnY, btnW, btnH);
                headerBottom = marginTop + Math.Max(textBlockH, btnH);
            }

            // 2. Thanh lọc (boxH = S(42), khe S(12), thẳng mép trái/phải 0px với Header và Bảng)
            int boxH = S(42), gap = S(12);
            int statusW = S(196), tagW = S(186), clearW = Math.Max(S(112), _skinClear.PreferredVisualWidth);
            int searchW = cw - statusW - tagW - clearW - 3 * gap;
            bool twoRows = searchW < S(280);
            int filterTop = headerBottom + tierGap;

            if (!twoRows)
            {
                LayoutSearchSurface(left, filterTop, searchW, boxH);
                int x = left + searchW + gap;
                LayoutComboSurface(_statusSurface, _statusClip, cboStatus, x, filterTop, statusW, boxH);
                x += statusW + gap;
                LayoutComboSurface(_tagSurface, _tagClip, cboTag, x, filterTop, tagW, boxH);
                x += tagW + gap;
                _skinClear.SetBounds(x, filterTop, clearW, boxH);
            }
            else
            {
                LayoutSearchSurface(left, filterTop, cw, boxH);
                int w3 = (cw - 2 * gap) / 3;
                int y2 = filterTop + boxH + gap;
                LayoutComboSurface(_statusSurface, _statusClip, cboStatus, left, y2, w3, boxH);
                LayoutComboSurface(_tagSurface, _tagClip, cboTag, left + w3 + gap, y2, w3, boxH);
                int lastX = left + 2 * (w3 + gap);
                _skinClear.SetBounds(lastX, y2, left + cw - lastX, boxH);
            }
            int filterH = twoRows ? 2 * boxH + gap : boxH;

            // 3. Banner lỗi (nếu có)
            bool hasBanner = _errorBanner is not null && !string.IsNullOrWhiteSpace(_errorBanner.Text);
            int bannerH = 0;
            if (_errorHost is not null)
            {
                _errorHost.Visible = hasBanner;
                if (hasBanner)
                {
                    _errorBanner!.MinimumSize = new Size(cw, 0);
                    _errorBanner.MaximumSize = new Size(cw, 0);
                    bannerH = Math.Max(S(42), _errorBanner.PreferredHeight);
                    _errorHost.SetBounds(left, filterTop + filterH + S(16), cw, bannerH);
                    _errorBanner.Location = Point.Empty;
                }
            }

            // 4. Khung cố định trên – dưới: Bảng ở chính giữa chiếm trọn chiều cao khả dụng và kéo trượt các dòng bên trong
            int tableTop = filterTop + filterH + (hasBanner ? S(16) + bannerH : 0) + tierGap;
            int availCenterH = Math.Max(S(240), bs.Height - tableTop - sectionGap * 2);
            int detailH = Math.Clamp((int)Math.Round(availCenterH * 0.23), S(108), S(160));
            int tableH = Math.Max(S(150), availCenterH - detailH);

            _table?.SetBounds(left, tableTop, cw, tableH);

            int detailTop = tableTop + tableH + sectionGap;
            _detailCard.Radius = S(12);
            _detailCard.SetBounds(left, detailTop, cw, detailH);
            int dPadX = S(24), dPadY = S(14);
            var innerDetail = new Rectangle(dPadX, dPadY, Math.Max(S(40), cw - 2 * dPadX), Math.Max(S(24), detailH - 2 * dPadY));
            txtDetail.Bounds = innerDetail;
            detailPlaceholder.Bounds = innerDetail;

            // 5. Chân trang cố định ở đáy (4 nút phụ thẳng mép phải 0px với Bảng & nút "+ Thêm ý tưởng")
            int by = 1 + footerTopPad;
            int right = left + cw;
            foreach (SkinButton skin in new[] { _skinClose, _skinDelete, _skinEdit, _skinConvert })
            {
                int w = Math.Max(S(88), skin.PreferredVisualWidth);
                skin.SetBounds(right - w, by, w, btnRowH);
                right -= w + S(8);
            }
            _footerBand.Invalidate();
        }
        finally
        {
            _layingOut = false;
            _footerBand.ResumeLayout(true);
            _body.ResumeLayout(true);
        }
    }

    private void LayoutSearchSurface(int x, int y, int width, int height)
    {
        if (_searchSurface is null || _searchGlyph is null) return;
        _searchSurface.Radius = S(8);
        _searchSurface.SetBounds(x, y, width, height);

        int padX = S(14);
        int iconSz = S(17);
        _searchGlyph.SetBounds(padX, (height - iconSz) / 2, iconSz, iconSz);

        int textLeft = padX + iconSz + S(10);
        int textH = txtSearch.PreferredHeight;
        int textW = Math.Max(S(40), width - textLeft - padX);
        txtSearch.SetBounds(textLeft, Math.Max(2, (height - textH) / 2), textW, textH);
    }

    private void LayoutComboSurface(RoundedSurfacePanel surface, Panel clipHost, ComboBox combo, int x, int y, int width, int height)
    {
        surface.Radius = S(8);
        surface.SetBounds(x, y, width, height);
        clipHost.SetBounds(-2000, -2000, 1, 1);
        combo.SetBounds(0, 0, 1, 1);
        surface.Invalidate();
    }

    private void FooterBand_Paint(object? sender, PaintEventArgs e)
    {
        if (_contentWidth <= 2) return;
        using var pen = new Pen(UITheme.Neutral200);
        e.Graphics.DrawLine(pen, _contentLeft, 0, _contentLeft + _contentWidth - 1, 0);
    }

    private void ApplyLoadError(string? error)
    {
        if (_table is not null) _table.HasLoadError = error is not null;
        if (_errorBanner is null) return;
        UiTheme.ShowBanner(_errorBanner, error, AuthBannerKind.Error);
        LayoutPage();
    }

    /// <summary>
    /// Bảng ý tưởng tự vẽ đồng bộ 100% với khối bảng "Kho nội dung":
    /// - Header cột cố định ở trên (S(48), #FAFAFA, viền dưới 1px #E5E5E5)
    /// - Thân bảng kéo trượt mượt ở giữa (#FFFFFF, dòng cao GetScaledRowHeight(), rãnh cuộn mảnh S(12) bên phải)
    /// - Footer bảng cố định ở dưới (S(46), #FAFAFA, viền trên 1px #E5E5E5, hiển thị tổng số mục bên trái)
    /// - Chip Tag phẳng #F5F5F5 không viền, đo chữ trực tiếp trên Graphics theo DPI thực (không bao giờ cắt "Youto...", "TikT...")
    /// </summary>
    private sealed class IdeaTable : Control
    {
        private readonly string[] HeaderTexts = { Ui.T("ID"), Ui.T("Title"), Ui.T("Status"), Ui.T("Tag"), Ui.T("CreatedBy"), Ui.T("Updated") };
        private static readonly double[] Props = { 0.10, 0.34, 0.16, 0.16, 0.14, 0.10 };

        private readonly ThinScrollBarControl _vBar = new();
        private readonly ThinHorizontalScrollBarControl _hBar = new();
        private readonly ToolTip _tip = new();
        private readonly int[] _colX = new int[6];
        private readonly int[] _colW = new int[6];
        private List<Idea> _ideas = new();
        private int _selected = -1, _hover = -1, _scrollY, _scrollX, _trackW;
        private bool _needsH;
        private string _lastTip = string.Empty;
        private string _footerSummary = string.Empty;

        public Func<string>? EmptyMessage { get; set; }
        public bool HasLoadError { get; set; }
        public Idea? SelectedIdea => _selected >= 0 && _selected < _ideas.Count ? _ideas[_selected] : null;
        public event EventHandler? SelectionChanged;
        public event EventHandler? ItemActivated;

        public IdeaTable()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            DoubleBuffered = true;
            TabStop = true;
            AccessibleRole = AccessibleRole.Table;
            Controls.Add(_vBar);
            Controls.Add(_hBar);
            _vBar.ScrollRequested += y => { _scrollY = Math.Clamp(y, 0, MaxY); UpdateBars(); Invalidate(); };
            _hBar.ScrollRequested += x => { _scrollX = Math.Clamp(x, 0, MaxX); ComputeColumns(); UpdateBars(); Invalidate(); };
        }

        private int S(int v) => (int)Math.Round(v * DeviceDpi / 96.0);
        private int HeaderH => S(48);
        private int FooterH => S(46);
        private int PadLeft => S(24);
        private int GutterW => S(12);
        private int PadRightInside => S(12); // PadRightInside(12) + GutterW(12) = 24px đối xứng tuyệt đối với PadLeft(24)
        private int RowH
        {
            get
            {
                int titleH = TextRenderer.MeasureText("Ág", ContentLibraryControl.FontRowTitle, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
                return Math.Max(S(68), titleH + S(42));
            }
        }

        private int BodyClipW => Math.Max(0, Width - 2 - GutterW);
        private Rectangle Body => new(1, 1 + HeaderH, Math.Max(0, Width - 2), Math.Max(0, Height - 2 - HeaderH - FooterH - (_needsH ? S(10) : 0)));
        private int TotalH => _ideas.Count * RowH;
        private int MaxY => Math.Max(0, TotalH - Body.Height);
        private int MaxX => Math.Max(0, _trackW - BodyClipW);
        private Rectangle RowRect(int index) => new(1, Body.Top + index * RowH - _scrollY, Math.Max(0, Width - 2), RowH);

        // ---------- Dữ liệu & chọn dòng ----------
        public void SetFooterSummary(string summary)
        {
            _footerSummary = summary ?? string.Empty;
            Invalidate();
        }

        public void SetIdeas(List<Idea> ideas, long? preferId, long? fallbackId)
        {
            long? previous = SelectedIdea?.IdeaId;
            _ideas = new List<Idea>(ideas);
            _scrollY = 0;
            int index = -1;
            if (preferId is long p) index = _ideas.FindIndex(i => i.IdeaId == p);
            if (index < 0 && fallbackId is long f) index = _ideas.FindIndex(i => i.IdeaId == f);
            _selected = index;
            _hover = -1;
            ComputeColumns();
            _scrollY = Math.Clamp(_scrollY, 0, MaxY);
            if (_selected >= 0 && _ideas[_selected].IdeaId != previous) EnsureVisible(_selected);
            UpdateBars();
            Invalidate();
        }

        public void SelectIdea(long ideaId) => SelectRow(_ideas.FindIndex(i => i.IdeaId == ideaId), true, false);

        public void ClearSelection() => SelectRow(-1, false, true);

        private void SelectRow(int index, bool ensure, bool raise)
        {
            if (index < -1 || index >= _ideas.Count) index = -1;
            bool changed = index != _selected;
            _selected = index;
            if (ensure && index >= 0) EnsureVisible(index);
            UpdateBars();
            Invalidate();
            if (changed && raise) SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        private void EnsureVisible(int index)
        {
            int top = index * RowH;
            int bodyH = Body.Height;
            if (top < _scrollY) _scrollY = top;
            else if (top + RowH > _scrollY + bodyH) _scrollY = top + RowH - bodyH;
            _scrollY = Math.Clamp(_scrollY, 0, MaxY);
        }

        // ---------- Cột & thanh cuộn ----------
        private void ComputeColumns()
        {
            int clipW = BodyClipW;
            int colGap = S(12);
            int usableRegion = Math.Max(0, clipW - PadLeft - PadRightInside - colGap * 5);
            int[] min = { S(76), S(180), S(148), S(120), S(136), S(96) };
            var fixedCol = new bool[6];
            var cw = new int[6];
            for (int iter = 0; iter < 6; iter++)
            {
                double freeProp = 0;
                int fixedSum = 0;
                for (int i = 0; i < 6; i++)
                {
                    if (fixedCol[i]) fixedSum += cw[i];
                    else freeProp += Props[i];
                }
                int freeRegion = usableRegion - fixedSum;
                bool changed = false;
                for (int i = 0; i < 6; i++)
                {
                    if (fixedCol[i]) continue;
                    double w = freeProp > 0 ? freeRegion * Props[i] / freeProp : 0;
                    if (w < min[i]) { fixedCol[i] = true; cw[i] = min[i]; changed = true; }
                    else cw[i] = (int)w;
                }
                if (!changed) break;
            }
            int sum = cw.Sum();
            if (sum > usableRegion && _ideas.Count > 0 && !HasLoadError)
            {
                _needsH = true;
                _trackW = PadLeft + PadRightInside + sum + colGap * 5;
            }
            else
            {
                _needsH = false;
                cw[1] = Math.Max(min[1], cw[1] + (usableRegion - sum));
                _trackW = clipW;
            }
            _scrollX = _needsH ? Math.Clamp(_scrollX, 0, MaxX) : 0;
            int x = 1 + PadLeft - _scrollX;
            for (int i = 0; i < 6; i++)
            {
                _colX[i] = x;
                _colW[i] = cw[i];
                x += cw[i] + (i < 5 ? colGap : 0);
            }
        }

        private void UpdateBars()
        {
            if (Width <= 4 || Height <= 4) return;
            Rectangle b = Body;
            int clipW = BodyClipW;
            _vBar.SetBounds(1 + clipW, b.Top + S(4), GutterW, Math.Max(S(24), b.Height - S(8)));
            _vBar.UpdateMetrics(TotalH, b.Height, _scrollY);
            _hBar.Visible = _needsH;
            if (_needsH)
            {
                _hBar.SetBounds(S(12), b.Bottom, Math.Max(S(40), clipW - S(16)), S(10));
                _hBar.UpdateMetrics(_trackW, clipW, _scrollX);
                _hBar.BringToFront();
            }
            else
            {
                _hBar.UpdateMetrics(clipW, clipW, 0);
            }
            _vBar.BringToFront();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ComputeColumns();
            _scrollY = Math.Clamp(_scrollY, 0, MaxY);
            UpdateBars();
        }

        private void SetHostHover(bool hovered)
        {
            _vBar.SetHostHovered(hovered);
            _hBar.SetHostHovered(hovered);
        }

        // ---------- Chuột ----------
        private int HitRow(Point p)
        {
            Rectangle b = Body;
            if (!b.Contains(p) || p.X >= 1 + BodyClipW) return -1;
            int index = (p.Y - b.Top + _scrollY) / RowH;
            return index >= 0 && index < _ideas.Count ? index : -1;
        }

        private int HitCol(int x)
        {
            for (int i = 0; i < 6; i++)
                if (x >= _colX[i] && x < _colX[i] + _colW[i]) return i;
            return -1;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); SetHostHover(true); }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            bool inside = IsHandleCreated && RectangleToScreen(ClientRectangle).Contains(Cursor.Position);
            SetHostHover(inside);
            if (!inside) SetHover(-1);
        }

        private void SetHover(int index)
        {
            if (index == _hover) return;
            _hover = index;
            Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            SetHostHover(true);
            int row = HitRow(e.Location);
            SetHover(row);
            string tip = TipFor(e.Location, row);
            if (tip != _lastTip)
            {
                _lastTip = tip;
                _tip.SetToolTip(this, tip);
            }
        }

        private string TipFor(Point p, int row)
        {
            if (row < 0 || !IsHandleCreated) return string.Empty;
            Idea idea = _ideas[row];
            int col = HitCol(p.X);
            if (col != 1 && col != 3) return string.Empty;

            using Graphics g = CreateGraphics();
            if (col == 1 && MeasureTextW(g, idea.Title, ContentLibraryControl.FontRowTitle) > _colW[1])
                return idea.Title;
            if (col == 3 && idea.Tags.Count > 0)
            {
                var layout = ComputeTagsLayout(g, idea.Tags, _colW[3]);
                if (layout.Overflow > 0 || layout.TruncatedFirst)
                    return string.Join(", ", idea.Tags);
            }
            return string.Empty;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            int row = HitRow(e.Location);
            if (row >= 0 && (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right))
                SelectRow(row, false, true);
            else if (row < 0 && e.Button == MouseButtons.Left && Body.Contains(e.Location) && e.X < 1 + BodyClipW)
                SelectRow(-1, false, true);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && HitRow(e.Location) >= 0) ItemActivated?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            SetHostHover(true);
            if (MaxY <= 0) return;
            int step = Math.Max(S(36), RowH / 2);
            int delta = -Math.Sign(e.Delta) * step;
            int next = Math.Clamp(_scrollY + delta, 0, MaxY);
            if (next == _scrollY) return;
            _scrollY = next;
            UpdateBars();
            Invalidate();
        }

        // ---------- Bàn phím ----------
        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up: case Keys.Down: case Keys.PageUp: case Keys.PageDown: case Keys.Home: case Keys.End:
                    return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_ideas.Count == 0) return;
            int page = Math.Max(1, Body.Height / RowH);
            int target = _selected;
            switch (e.KeyCode)
            {
                case Keys.Down: target = _selected < 0 ? 0 : Math.Min(_ideas.Count - 1, _selected + 1); break;
                case Keys.Up: target = _selected < 0 ? 0 : Math.Max(0, _selected - 1); break;
                case Keys.PageDown: target = _selected < 0 ? 0 : Math.Min(_ideas.Count - 1, _selected + page); break;
                case Keys.PageUp: target = _selected < 0 ? 0 : Math.Max(0, _selected - page); break;
                case Keys.Home: target = 0; break;
                case Keys.End: target = _ideas.Count - 1; break;
                default: return;
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
            SelectRow(target, true, true);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        // ---------- Vẽ ----------
        private static int MeasureTextW(Graphics g, string text, Font font) =>
            TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;

        private static void DrawTxt(Graphics g, string text, Font font, Rectangle bounds, Color color, TextFormatFlags extra = TextFormatFlags.Left) =>
            TextRenderer.DrawText(g, text, font, bounds, color,
                extra | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 4 || Height <= 4) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.Neutral50);

            int radius = S(12);
            using var outerPath = UITheme.CreateRoundedRectanglePath(new Rectangle(0, 0, Width - 1, Height - 1), radius);
            using (var fill = new SolidBrush(UITheme.White)) g.FillPath(fill, outerPath);

            using (var clipPath = UITheme.CreateRoundedRectanglePath(new Rectangle(1, 1, Width - 3, Height - 3), Math.Max(4, radius - 1)))
            {
                g.SetClip(clipPath, CombineMode.Replace);
                DrawBody(g);
                g.SetClip(clipPath, CombineMode.Replace);
                DrawHeader(g);
                DrawFooter(g);
                g.ResetClip();
            }

            using var border = new Pen(UITheme.Neutral200, 1F);
            g.DrawPath(border, outerPath);
        }

        private void DrawHeader(Graphics g)
        {
            var rect = new Rectangle(1, 1, Width - 2, HeaderH);
            using (var fill = new SolidBrush(UITheme.Neutral50)) g.FillRectangle(fill, rect);
            using (var line = new Pen(UITheme.Neutral200)) g.DrawLine(line, rect.Left, rect.Bottom - 1, rect.Right, rect.Bottom - 1);
            for (int i = 0; i < 6; i++)
            {
                var cell = new Rectangle(_colX[i], rect.Top, _colW[i], HeaderH - 1);
                DrawTxt(g, HeaderTexts[i], ContentLibraryControl.FontChip, cell, UITheme.Neutral600, i == 5 ? TextFormatFlags.Right : TextFormatFlags.Left);
            }
        }

        private void DrawFooter(Graphics g)
        {
            int fy = Height - 1 - FooterH;
            var rect = new Rectangle(1, fy, Width - 2, FooterH);
            using (var fill = new SolidBrush(UITheme.Neutral50)) g.FillRectangle(fill, rect);
            using (var line = new Pen(UITheme.Neutral200)) g.DrawLine(line, rect.Left, rect.Top, rect.Right, rect.Top);

            if (!string.IsNullOrEmpty(_footerSummary))
            {
                var textRect = new Rectangle(1 + PadLeft, fy + 1, Math.Max(1, Width - 2 - PadLeft * 2 - FooterH * 7), FooterH - 2);
                DrawTxt(g, _footerSummary, ContentLibraryControl.FontSubtle, textRect, UITheme.AuthTextSecondary);
            }
        }

        private void DrawBody(Graphics g)
        {
            Rectangle body = Body;
            if (body.Width <= 2 || body.Height <= 2) return;
            var rowsViewport = new Rectangle(1, body.Top, Math.Max(2, BodyClipW), body.Height);
            g.IntersectClip(rowsViewport);

            if (_ideas.Count == 0)
            {
                if (!HasLoadError) DrawEmptyState(g, rowsViewport);
                return;
            }

            int rowH = RowH;
            int first = Math.Max(0, _scrollY / rowH);
            int last = Math.Min(_ideas.Count - 1, (_scrollY + body.Height) / rowH);
            for (int i = first; i <= last; i++)
                DrawRow(g, i, body.Top + i * rowH - _scrollY, rowH);
        }

        private void DrawEmptyState(Graphics g, Rectangle body)
        {
            string message = EmptyMessage?.Invoke() ?? string.Empty;
            string[] lines = message.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0) return;
            int lineH = TextRenderer.MeasureText(g, "Ág", UITheme.FontAuthBody, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height + S(6);
            int y = body.Top + (body.Height - lines.Length * lineH) / 2;
            for (int i = 0; i < lines.Length; i++)
            {
                DrawTxt(g, lines[i], i == 0 ? ContentLibraryControl.FontRowTitle : UITheme.FontAuthBody,
                    new Rectangle(body.Left + PadLeft, y + i * lineH, Math.Max(S(40), body.Width - 2 * PadLeft), lineH),
                    i == 0 ? UITheme.AuthTextPrimary : UITheme.AuthTextSecondary, TextFormatFlags.HorizontalCenter);
            }
        }

        private void DrawRow(Graphics g, int index, int y, int rowH)
        {
            Idea idea = _ideas[index];
            bool selected = index == _selected;
            var rowRect = new Rectangle(1, y, BodyClipW, rowH);

            if (selected || index == _hover)
            {
                using var bg = new SolidBrush(selected ? UITheme.Neutral100 : UITheme.Neutral50);
                g.FillRectangle(bg, rowRect);
            }
            if (index < _ideas.Count - 1)
            {
                using var line = new Pen(UITheme.Neutral100);
                g.DrawLine(line, rowRect.Left + PadLeft, rowRect.Bottom - 1, Math.Max(rowRect.Left + PadLeft, rowRect.Right - PadRightInside), rowRect.Bottom - 1);
            }
            if (selected)
            {
                using var bar = new SolidBrush(UITheme.Neutral900);
                g.FillRectangle(bar, rowRect.Left, rowRect.Top, S(3), rowRect.Height);
            }

            bool archived = idea.Status == IdeaStatus.Archived;
            DrawTxt(g, idea.Code, ContentLibraryControl.FontChip, new Rectangle(_colX[0], y, _colW[0], rowH), UITheme.AuthTextSecondary);
            DrawTxt(g, idea.Title, ContentLibraryControl.FontRowTitle, new Rectangle(_colX[1], y, _colW[1], rowH),
                archived ? UITheme.AuthTextSecondary : UITheme.AuthTextPrimary);
            DrawStatus(g, idea, _colX[2], y, _colW[2], rowH);
            DrawTags(g, idea, _colX[3], y, _colW[3], rowH);
            DrawCreator(g, idea, _colX[4], y, _colW[4], rowH);
            DrawTxt(g, idea.UpdatedAt.ToString(Ui.DatePattern), ContentLibraryControl.FontCellText, new Rectangle(_colX[5], y, _colW[5], rowH),
                UITheme.Neutral600, TextFormatFlags.Right);

            if (selected && Focused && ShowFocusCues)
            {
                using var ringPath = UITheme.CreateRoundedRectanglePath(Rectangle.Inflate(rowRect, -S(2), -S(2)), S(8));
                using var pen = new Pen(UITheme.Neutral900, 1.8F);
                g.DrawPath(pen, ringPath);
            }
        }

        private void DrawStatus(Graphics g, Idea idea, int x, int y, int cellW, int rowH)
        {
            string text = Ui.IdeaStatusLabel(idea.Status);
            int pillH = S(28), padX = S(10), dot = S(8), dotGap = S(8);
            int textW = MeasureTextW(g, text, UITheme.FontAuthLabel);
            int pillW = Math.Min(cellW - S(2), padX + dot + dotGap + textW + padX);
            if (pillW <= S(16)) return;
            var pill = new Rectangle(x, y + (rowH - pillH) / 2, pillW, pillH);
            using (var path = UITheme.CreateRoundedRectanglePath(pill, S(6)))
            using (var fill = new SolidBrush(UITheme.Neutral100))
                g.FillPath(fill, path);
            Color dotColor = idea.Status switch
            {
                IdeaStatus.Converted => UITheme.Neutral900,
                IdeaStatus.Backlog => UITheme.AuthTextSecondary,
                _ => UITheme.Neutral400,
            };
            using (var dotBrush = new SolidBrush(dotColor))
                g.FillEllipse(dotBrush, pill.X + padX, pill.Y + (pill.Height - dot) / 2, dot, dot);
            int textLeft = pill.X + padX + dot + dotGap;
            DrawTxt(g, text, UITheme.FontAuthLabel, new Rectangle(textLeft, pill.Y, Math.Max(4, pill.Right - padX - textLeft), pill.Height), UITheme.Neutral600);
        }

        private (int ShownCount, int Overflow, int PlusW, int MaxFirstW, bool TruncatedFirst) ComputeTagsLayout(Graphics g, IReadOnlyList<string> tags, int cellW)
        {
            int chipGap = S(6), chipPadX = S(10);
            int MeasureChip(string name) => MeasureTextW(g, name, ContentLibraryControl.FontSubtle) + chipPadX * 2;
            int MeasureOverflow(int count) => MeasureTextW(g, $"+{count}", UITheme.FontAuthLabel) + S(16);

            int shownCount = 0;
            int usedW = 0;
            for (int i = 0; i < tags.Count; i++)
            {
                int cw = MeasureChip(tags[i]);
                int remaining = tags.Count - (i + 1);
                int reservePlus = remaining > 0 ? chipGap + MeasureOverflow(remaining) : 0;
                int nextUsed = (shownCount == 0 ? 0 : usedW + chipGap) + cw;

                if (nextUsed + reservePlus <= cellW || shownCount == 0)
                {
                    shownCount++;
                    usedW = nextUsed;
                    if (nextUsed + reservePlus > cellW) break;
                }
                else
                {
                    break;
                }
            }

            int overflow = tags.Count - shownCount;
            int plusW = overflow > 0 ? MeasureOverflow(overflow) : 0;
            int maxFirstW = overflow > 0 ? Math.Max(S(44), cellW - chipGap - plusW) : cellW;
            bool truncatedFirst = shownCount > 0 && MeasureChip(tags[0]) > maxFirstW;
            return (shownCount, overflow, plusW, maxFirstW, truncatedFirst);
        }

        private void DrawTags(Graphics g, Idea idea, int x, int y, int cellW, int rowH)
        {
            if (idea.Tags.Count == 0)
            {
                DrawTxt(g, "—", ContentLibraryControl.FontCellText, new Rectangle(x, y, cellW, rowH), UITheme.Neutral400);
                return;
            }

            int chipH = S(26);
            int chipY = y + (rowH - chipH) / 2;
            int chipR = S(6);
            int chipGap = S(6);
            int chipPadX = S(10);

            var layout = ComputeTagsLayout(g, idea.Tags, cellW);
            int curX = x;
            for (int i = 0; i < layout.ShownCount; i++)
            {
                string name = idea.Tags[i];
                int cw = MeasureTextW(g, name, ContentLibraryControl.FontSubtle) + chipPadX * 2;
                if (i == 0 && cw > layout.MaxFirstW) cw = layout.MaxFirstW;

                var chipRect = new Rectangle(curX, chipY, cw, chipH);
                using (var path = UITheme.CreateRoundedRectanglePath(chipRect, chipR))
                using (var fill = new SolidBrush(UITheme.Neutral100))
                {
                    g.FillPath(fill, path);
                }

                var textRect = new Rectangle(chipRect.X + S(6), chipRect.Y, Math.Max(4, chipRect.Width - S(12)), chipH);
                DrawTxt(g, name, ContentLibraryControl.FontSubtle, textRect, UITheme.Neutral600, TextFormatFlags.HorizontalCenter);
                curX = chipRect.Right + chipGap;
            }

            if (layout.Overflow > 0 && curX + layout.PlusW <= x + cellW + 2)
            {
                var plusRect = new Rectangle(curX, chipY, Math.Min(layout.PlusW, Math.Max(S(24), x + cellW - curX)), chipH);
                using (var path = UITheme.CreateRoundedRectanglePath(plusRect, chipR))
                using (var fill = new SolidBrush(UITheme.Neutral100))
                {
                    g.FillPath(fill, path);
                }
                TextRenderer.DrawText(
                    g,
                    $"+{layout.Overflow}",
                    UITheme.FontAuthLabel,
                    plusRect,
                    UITheme.Neutral600,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
        }

        private static string Initials(string name)
        {
            string[] words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return words.Length switch
            {
                0 => "?",
                1 => words[0][..Math.Min(2, words[0].Length)].ToUpperInvariant(),
                _ => string.Concat(words[0][0], words[^1][0]).ToUpperInvariant(),
            };
        }

        private void DrawCreator(Graphics g, Idea idea, int x, int y, int cellW, int rowH)
        {
            string name = idea.CreatedByName ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name))
            {
                DrawTxt(g, "—", ContentLibraryControl.FontCellText, new Rectangle(x, y, cellW, rowH), UITheme.Neutral400);
                return;
            }
            int d = S(32);
            var circle = new Rectangle(x, y + (rowH - d) / 2, d, d);
            using (var fill = new SolidBrush(UITheme.Neutral900)) g.FillEllipse(fill, circle);
            TextRenderer.DrawText(g, Initials(name), UITheme.FontAuthLabel, circle, UITheme.White,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            int nameX = circle.Right + S(10);
            DrawTxt(g, name, ContentLibraryControl.FontCellText, new Rectangle(nameX, y, Math.Max(0, x + cellW - nameX), rowH), UITheme.AuthTextPrimary);
        }

        // ---------- Trình đọc màn hình ----------
        protected override AccessibleObject CreateAccessibilityInstance() => new TableAccessibleObject(this);

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tip.Dispose();
            base.Dispose(disposing);
        }

        private sealed class TableAccessibleObject : ControlAccessibleObject
        {
            private readonly IdeaTable _owner;
            public TableAccessibleObject(IdeaTable owner) : base(owner) => _owner = owner;
            public override AccessibleRole Role => AccessibleRole.Table;
            public override int GetChildCount() => _owner._ideas.Count;
            public override AccessibleObject? GetChild(int index) =>
                index >= 0 && index < _owner._ideas.Count ? new RowAccessibleObject(this, _owner, index) : null;
        }

        private sealed class RowAccessibleObject : AccessibleObject
        {
            private readonly AccessibleObject _parent;
            private readonly IdeaTable _owner;
            private readonly int _index;

            public RowAccessibleObject(AccessibleObject parent, IdeaTable owner, int index)
            {
                _parent = parent;
                _owner = owner;
                _index = index;
            }

            public override string? Name
            {
                get
                {
                    Idea idea = _owner._ideas[_index];
                    return $"{idea.Code}, {idea.Title}, {Ui.IdeaStatusLabel(idea.Status)}, {idea.CreatedByName}";
                }
                set { }
            }

            public override AccessibleRole Role => AccessibleRole.Row;
            public override AccessibleObject? Parent => _parent;
            public override Rectangle Bounds => _owner.RectangleToScreen(_owner.RowRect(_index));
            public override AccessibleStates State =>
                AccessibleStates.Selectable | AccessibleStates.Focusable
                | (_owner._selected == _index ? AccessibleStates.Selected | AccessibleStates.Focused : AccessibleStates.None);

            public override void Select(AccessibleSelection flags)
            {
                if ((flags & AccessibleSelection.TakeSelection) != 0) _owner.SelectRow(_index, true, true);
            }
        }
    }

    private sealed class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
    }

    /// <summary>Nút bấm đồng bộ SecondaryActionButton của "Kho nội dung": nội suy mượt cả nền + viền 120ms, focus ring 2px bên trong, không padding rìa lệch mép.</summary>
    private sealed class SkinButton : Button
    {
        private readonly SkinKind _kind;
        private readonly bool _plus;
        private bool _hover, _pressed, _keyboardFocused;
        private Color _currentFill, _currentBorder, _targetFill, _targetBorder;

        public SkinButton(SkinKind kind, bool plus)
        {
            _kind = kind;
            _plus = plus;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Font = UITheme.FontAuthBodySemibold;
            Cursor = Cursors.Hand;
            _currentFill = _targetFill = ResolveFill();
            _currentBorder = _targetBorder = ResolveBorder();
        }

        public int PreferredVisualWidth
        {
            get
            {
                int tw = TextRenderer.MeasureText(Text, UITheme.FontAuthBodySemibold, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
                return tw + (int)Math.Round((_plus ? 56 : 36) * DeviceDpi / 96.0);
            }
        }

        private bool IsPrimary => _kind == SkinKind.Primary;

        private Color ResolveFill()
        {
            if (!Enabled) return IsPrimary ? UITheme.Neutral400 : UITheme.Neutral100;
            if (_pressed) return IsPrimary ? UITheme.Neutral700 : _kind == SkinKind.Danger ? ColorTranslator.FromHtml("#FEE2E2") : UITheme.Neutral200;
            if (_hover) return IsPrimary ? UITheme.Neutral800 : _kind == SkinKind.Danger ? UITheme.AuthBannerErrorBg : UITheme.Neutral100;
            return IsPrimary ? UITheme.Black : UITheme.White;
        }

        private Color ResolveBorder()
        {
            if (IsPrimary) return Color.Transparent;
            if (!Enabled) return UITheme.Neutral200;
            if (_hover || _pressed || _keyboardFocused) return _kind == SkinKind.Danger ? UITheme.Danger : UITheme.Neutral900;
            return _kind == SkinKind.Emphasis ? UITheme.Neutral900 : UITheme.Neutral300;
        }

        private Color ResolveFore()
        {
            if (IsPrimary) return UITheme.White;
            if (!Enabled) return UITheme.Neutral400;
            return _kind switch
            {
                SkinKind.Danger => UITheme.Danger,
                SkinKind.Quiet => UITheme.Neutral600,
                _ => UITheme.AuthTextPrimary,
            };
        }

        private void TransitionVisual(bool animate)
        {
            Color nextFill = ResolveFill();
            Color nextBorder = ResolveBorder();
            if (!animate || !IsHandleCreated)
            {
                _currentFill = _targetFill = nextFill;
                _currentBorder = _targetBorder = nextBorder;
                Invalidate();
                return;
            }
            if (nextFill.ToArgb() == _targetFill.ToArgb() && nextBorder.ToArgb() == _targetBorder.ToArgb()) return;

            Color fromFill = _currentFill;
            Color fromBorder = _currentBorder;
            _targetFill = nextFill;
            _targetBorder = nextBorder;
            UiTheme.AnimateColor(this, fromFill, nextFill, c =>
            {
                _currentFill = c;
                double ratio = ComputeProgress(fromFill, nextFill, c);
                _currentBorder = LerpColor(fromBorder, nextBorder, ratio);
                Invalidate();
            }, 120);
        }

        private static double ComputeProgress(Color a, Color b, Color cur)
        {
            int dr = Math.Abs(b.R - a.R), dg = Math.Abs(b.G - a.G), db = Math.Abs(b.B - a.B);
            if (dr >= dg && dr >= db && dr > 0) return Math.Clamp(Math.Abs(cur.R - a.R) / (double)dr, 0.0, 1.0);
            if (dg >= db && dg > 0) return Math.Clamp(Math.Abs(cur.G - a.G) / (double)dg, 0.0, 1.0);
            if (db > 0) return Math.Clamp(Math.Abs(cur.B - a.B) / (double)db, 0.0, 1.0);
            return 1.0;
        }

        private static Color LerpColor(Color a, Color b, double t) => Color.FromArgb(
            (int)Math.Round(a.A + (b.A - a.A) * t),
            (int)Math.Round(a.R + (b.R - a.R) * t),
            (int)Math.Round(a.G + (b.G - a.G) * t),
            (int)Math.Round(a.B + (b.B - a.B) * t));

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; TransitionVisual(animate: true); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; TransitionVisual(animate: true); }
        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            base.OnMouseDown(mevent);
            if (mevent.Button == MouseButtons.Left) { _pressed = true; TransitionVisual(animate: false); }
        }
        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            base.OnMouseUp(mevent);
            if (_pressed) { _pressed = false; TransitionVisual(animate: true); }
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); _keyboardFocused = ShowFocusCues || !_hover; TransitionVisual(animate: true); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); _keyboardFocused = false; TransitionVisual(animate: true); }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            _hover = _pressed = false;
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            TransitionVisual(animate: false);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.Neutral50);

            float scale = DeviceDpi / 96f;
            int radius = (int)Math.Round(8 * scale);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UITheme.CreateRoundedRectanglePath(rect, radius))
            {
                using (var fill = new SolidBrush(_currentFill)) g.FillPath(fill, path);
                if (!IsPrimary && _currentBorder.A > 0)
                {
                    using var pen = new Pen(_currentBorder, 1f);
                    g.DrawPath(pen, path);
                }
            }

            if (Focused && ShowFocusCues)
            {
                int inset = Math.Max(2, (int)Math.Round(2 * scale));
                var focusRect = new Rectangle(inset, inset, Math.Max(1, Width - 1 - inset * 2), Math.Max(1, Height - 1 - inset * 2));
                using var focusPath = UITheme.CreateRoundedRectanglePath(focusRect, Math.Max(4, radius - inset));
                using var focusPen = new Pen(IsPrimary ? UITheme.White : UITheme.Neutral900, Math.Max(1.5f, 1.8f * scale));
                g.DrawPath(focusPen, focusPath);
            }

            Color fore = ResolveFore();
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            if (_plus)
            {
                int textW = TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
                int icon = (int)Math.Round(12 * scale);
                int gap = (int)Math.Round(8 * scale);
                int startX = (Width - (icon + gap + textW)) / 2;
                int cy = Height / 2;
                using (var pen = new Pen(fore, 1.6F))
                {
                    g.DrawLine(pen, startX, cy, startX + icon, cy);
                    g.DrawLine(pen, startX + icon / 2, cy - icon / 2, startX + icon / 2, cy + icon / 2);
                }
                TextRenderer.DrawText(g, Text, Font, new Rectangle(startX + icon + gap, 0, textW + 4, Height), fore, flags);
            }
            else
            {
                TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), fore, flags | TextFormatFlags.HorizontalCenter);
            }
        }
    }

    /// <summary>Phần tử ComboBox lọc trạng thái: hiện tên tiếng Việt, giữ giá trị enum.</summary>
    private sealed class StatusOption
    {
        public IdeaStatus Status { get; }
        public StatusOption(IdeaStatus status) => Status = status;
        public override string ToString() => Ui.IdeaStatusLabel(Status);
    }
}
