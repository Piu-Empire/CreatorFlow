using System.Drawing.Drawing2D;
using System.Net;
using CreatorFlow.ApiClients;
using CreatorFlow.Models.Enums;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Hợp đồng chung cho các panel nội dung inline bên dưới tab bar của Cài đặt dự án.
/// Host chỉ chịu trách nhiệm chọn tab, kiểm cache và bố trí; mỗi panel tự quản trạng thái hiển thị bên trong.
/// </summary>
internal interface IProjectSettingsTabPanel
{
    bool IsLoadedFor(long projectId, ProjectRole role);
    event Action<string>? MessageRequested;
    event Action? ContentChanged;
    Task LoadAsync(ProjectRole role, long projectId, CancellationToken token);
    void ClearContent();
    void InvalidateCache();
    int PreferredHeight(int width);
    void ApplyLayout();
}

internal enum ProjectSettingsErrorKind
{
    PermissionDenied,
    SchemaNotReady,
    ProjectNotFound,
    ApiNotDeployed,
    Other
}

/// <summary>
/// Phân loại lỗi settings theo đúng ngữ nghĩa API: 403 phân quyền, thiếu bảng/schema chưa sẵn sàng,
/// project không tồn tại (business code project_not_found) và endpoint chưa deploy (404 không có business code).
/// </summary>
internal static class ProjectSettingsErrorClassifier
{
    public static ProjectSettingsErrorKind Classify(Exception error) => error switch
    {
        ApiBusinessException business when business.StatusCode == HttpStatusCode.Forbidden ||
            business.Code is "forbidden" or "not_member" => ProjectSettingsErrorKind.PermissionDenied,
        ApiBusinessException business when business.Code == "schema_not_ready" => ProjectSettingsErrorKind.SchemaNotReady,
        ApiBusinessException business when business.StatusCode == HttpStatusCode.NotFound &&
            business.Code == "project_not_found" => ProjectSettingsErrorKind.ProjectNotFound,
        ApiBusinessException business when business.StatusCode == HttpStatusCode.NotFound &&
            business.Code is "http_error" or "" => ProjectSettingsErrorKind.ApiNotDeployed,
        _ => ProjectSettingsErrorKind.Other
    };

    public static string Message(Exception error, string? permissionKey = null, string? schemaKey = null)
    {
        return Classify(error) switch
        {
            ProjectSettingsErrorKind.PermissionDenied => Ui.T(permissionKey ?? "NoAccess"),
            ProjectSettingsErrorKind.SchemaNotReady => Ui.T(schemaKey ?? "SettingsSchemaNotReady"),
            ProjectSettingsErrorKind.ProjectNotFound => Ui.T("SettingsProjectNotFound"),
            ProjectSettingsErrorKind.ApiNotDeployed => Ui.T("SettingsApiNotDeployed"),
            _ => Ui.Error(error)
        };
    }

    public static bool IsRetryable(ProjectSettingsErrorKind kind) =>
        kind is ProjectSettingsErrorKind.SchemaNotReady or ProjectSettingsErrorKind.ApiNotDeployed or ProjectSettingsErrorKind.Other;
}

/// <summary>
/// Khung card bo góc chung (header 48px + body cuộn riêng + rows co giãn theo chiều ngang) cho panel inline mới.
/// </summary>
internal abstract class ProjectSettingsCardPanel : Panel
{
    private const int HeaderHeight = 48;
    protected readonly Panel Body;
    protected readonly TableLayoutPanel Rows;
    private readonly List<Label> wrapLabels = [];
    private bool arranging;
    private readonly string TitleTextKey;

    protected ProjectSettingsCardPanel(string titleKey)
    {
        TitleTextKey = titleKey;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = UITheme.Neutral50;
        Margin = Padding.Empty;
        Padding = Padding.Empty;

        Body = new Panel { BackColor = UITheme.White, AutoScroll = true, Margin = Padding.Empty, Padding = Padding.Empty };
        Rows = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Top,
            ColumnCount = 1,
            RowCount = 0,
            Margin = Padding.Empty,
            Padding = new Padding(S(20), S(16), S(20), S(16)),
            BackColor = UITheme.White
        };
        Rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Body.Controls.Add(Rows);
        Controls.Add(Body);
        Ui.Observe(this, () => { Invalidate(); ApplyLayout(); });
    }

    protected override void OnPaint(PaintEventArgs e) => PaintCard(e.Graphics);

    private void PaintCard(Graphics g)
    {
        if (Width <= 2 || Height <= 2) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(UITheme.Neutral50);
        int headerH = S(HeaderHeight);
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
        TextRenderer.DrawText(g, Ui.T(TitleTextKey), UITheme.FontAuthBodySemibold,
            new Rectangle(pad, 0, Math.Max(1, Width - pad * 2), headerH), UITheme.AuthTextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }

    protected int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    protected void AddRow(Control control, int bottomGap = 12)
    {
        control.Margin = new Padding(0, 0, 0, S(bottomGap));
        control.Dock = DockStyle.Top;
        int index = Rows.RowCount;
        Rows.RowCount = index + 1;
        Rows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Rows.Controls.Add(control, 0, index);
    }

    protected Label AddTextRow(string key, Color? color = null, Font? font = null, int bottomGap = 12)
    {
        var label = new Label
        {
            AutoSize = true,
            Font = font ?? UITheme.FontAuthBody,
            ForeColor = color ?? UITheme.AuthTextSecondary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, S(4))
        };
        wrapLabels.Add(label);
        Ui.Observe(label, () => { label.Text = Ui.T(key); ApplyLayout(); });
        AddRow(label, bottomGap);
        return label;
    }

    protected Label TrackLabel(Label label, string? initialText = null)
    {
        label.AutoSize = true;
        label.UseMnemonic = false;
        if (initialText is not null) label.Text = initialText;
        wrapLabels.Add(label);
        return label;
    }

    protected void ClearRows()
    {
        foreach (Control child in Rows.Controls.Cast<Control>().ToArray())
        {
            Rows.Controls.Remove(child);
            child.Dispose();
        }
        Rows.RowStyles.Clear();
        Rows.RowCount = 0;
        wrapLabels.Clear();
    }

    private void ApplyWrapWidths(int rowsW)
    {
        int innerW = Math.Max(60, rowsW - Rows.Padding.Horizontal);
        foreach (var label in wrapLabels)
        {
            if (label.IsDisposed) continue;
            label.MaximumSize = new Size(innerW, 0);
            label.Width = innerW;
        }
    }

    public int PreferredHeight(int width)
    {
        if (IsDisposed || width <= 2) return S(200);
        int rowsW = Math.Max(1, width - 2);
        ApplyWrapWidths(rowsW);
        Rows.Width = rowsW;
        int content = Rows.GetPreferredSize(new Size(rowsW, 0)).Height;
        return S(HeaderHeight) + content + 1;
    }

    public void ApplyLayout()
    {
        if (arranging || IsDisposed || Width <= 2 || Height <= 2) return;
        arranging = true;
        try
        {
            int headerH = S(HeaderHeight);
            Region?.Dispose();
            using var path = UITheme.CreateRoundedRectanglePath(new Rectangle(0, 0, Width - 1, Height - 1), S(12));
            Region = new Region(path);
            Body.SetBounds(1, headerH, Math.Max(1, Width - 2), Math.Max(1, Height - headerH - 1));
            int scrollbar = Body.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0;
            int rowsW = Math.Max(1, Body.ClientSize.Width - scrollbar);
            ApplyWrapWidths(rowsW);
            Rows.Width = rowsW;
            Invalidate();
        }
        finally { arranging = false; }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        ApplyLayout();
    }
}
