using System.Drawing.Drawing2D;
using System.Net;
using System.Runtime.InteropServices;
using CreatorFlow.ApiClients;
using CreatorFlow.Controls.ContentLibrary;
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
    private const int WmSetRedraw = 0x000B;

    [DllImport("user32.dll")]
    internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    protected readonly Panel Body;
    protected readonly TableLayoutPanel Rows;
    private readonly ThinScrollBarControl scrollBar;
    private readonly List<Label> wrapLabels = [];
    private readonly List<Action<int>> widthBinders = [];
    private bool arranging;
    private int batchDepth;
    private int headerCount = -1;
    private int scrollY;
    private int rowsHeight;
    private int bodyHeight;
    private readonly string TitleTextKey;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    protected int HeaderCount
    {
        get => headerCount;
        set
        {
            if (headerCount == value) return;
            headerCount = value;
            Invalidate();
        }
    }

    protected bool IsBatching => batchDepth > 0;

    protected void BeginRowsUpdate()
    {
        if (batchDepth++ == 0)
        {
            Rows.SuspendLayout();
            Body.SuspendLayout();
            if (IsHandleCreated && !IsDisposed)
                SendMessage(Handle, WmSetRedraw, IntPtr.Zero, IntPtr.Zero);
        }
    }

    protected void EndRowsUpdate()
    {
        if (batchDepth <= 0) return;
        if (--batchDepth == 0)
        {
            Rows.ResumeLayout(true);
            Body.ResumeLayout(true);
            if (IsHandleCreated && !IsDisposed)
            {
                SendMessage(Handle, WmSetRedraw, new IntPtr(1), IntPtr.Zero);
                ApplyLayout();
                Invalidate(true);
            }
            else
            {
                ApplyLayout();
            }
        }
    }

    protected ProjectSettingsCardPanel(string titleKey)
    {
        TitleTextKey = titleKey;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = UITheme.Neutral50;
        Margin = Padding.Empty;
        Padding = Padding.Empty;

        Body = new BufferedPanel { BackColor = UITheme.White, AutoScroll = false, Margin = Padding.Empty, Padding = Padding.Empty };
        Rows = new BufferedTablePanel
        {
            AutoSize = false,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.None,
            ColumnCount = 1,
            RowCount = 0,
            Margin = Padding.Empty,
            Padding = new Padding(S(20), S(16), S(20), S(16)),
            BackColor = UITheme.White
        };
        Rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        scrollBar = new ThinScrollBarControl();
        scrollBar.ScrollRequested += ScrollTo;

        Body.Controls.Add(Rows);
        Controls.Add(Body);
        Controls.Add(scrollBar);
        scrollBar.BringToFront();

        WireCardScroll(this);
        Ui.Observe(this, () => { Invalidate(); ApplyLayout(); });
    }

    private void WireCardScroll(Control control)
    {
        control.MouseWheel += CardMouseWheel;
        control.MouseEnter += (_, _) => UpdateScrollHover();
        control.MouseMove += (_, _) => UpdateScrollHover();
        control.MouseLeave += (_, _) => UpdateScrollHover();
        control.Enter += (_, _) => EnsureChildVisible(control);
        control.ControlAdded += (_, e) => { if (e.Control is { } child) WireCardScroll(child); };
        foreach (Control child in control.Controls) WireCardScroll(child);
    }

    private void CardMouseWheel(object? sender, MouseEventArgs e)
    {
        if (e.Delta == 0 || IsDisposed) return;
        int lines = SystemInformation.MouseWheelScrollLines;
        if (lines <= 0) lines = 3;
        int step = Math.Max(S(48), S(18) * lines);
        ScrollTo(scrollY - (int)Math.Round(e.Delta / 120.0 * step));
        scrollBar.SetHostHovered(true);
    }

    private void UpdateScrollHover()
    {
        if (IsDisposed || !IsHandleCreated) return;
        bool inside = ClientRectangle.Contains(PointToClient(Cursor.Position));
        scrollBar.SetHostHovered(inside);
    }

    private void ScrollTo(int value)
    {
        if (arranging || IsDisposed) return;
        int max = Math.Max(0, rowsHeight - bodyHeight);
        int next = Math.Clamp(value, 0, max);
        if (next != scrollY)
        {
            scrollY = next;
            if (Rows.Top != -scrollY) Rows.Top = -scrollY;
        }
        scrollBar.UpdateMetrics(rowsHeight, bodyHeight, scrollY);
    }

    private void EnsureChildVisible(Control control)
    {
        if (arranging || rowsHeight <= 0 || bodyHeight <= 0) return;
        int y = 0;
        Control? current = control;
        if (current is ComboBox && current.Parent?.Parent is RoundedSurfacePanel surface)
            current = surface;
        while (current is not null && current != Rows)
        {
            y += current.Top;
            current = current.Parent;
        }
        if (current != Rows) return;
        int bottom = y + control.Height;
        int pad = S(8);
        if (y - scrollY < 0) ScrollTo(y - pad);
        else if (bottom - scrollY > bodyHeight) ScrollTo(bottom - bodyHeight + pad);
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
        int pillW = 0;
        if (headerCount >= 0)
        {
            string countLabel = headerCount.ToString();
            Size sz = TextRenderer.MeasureText(countLabel, UITheme.FontAuthLabel, Size.Empty, TextFormatFlags.NoPadding);
            pillW = Math.Max(S(26), sz.Width + S(16));
            int pillH = S(22);
            var pillRect = new Rectangle(Width - pad - pillW, (headerH - pillH) / 2, pillW, pillH);
            using var pillPath = UITheme.CreateRoundedRectanglePath(pillRect, S(6));
            using var pillFill = new SolidBrush(UITheme.Neutral100);
            g.FillPath(pillFill, pillPath);
            TextRenderer.DrawText(g, countLabel, UITheme.FontAuthLabel, pillRect, UITheme.Neutral600,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        int titleW = Math.Max(1, Width - pad * 2 - (pillW > 0 ? pillW + S(12) : 0));
        TextRenderer.DrawText(g, Ui.T(TitleTextKey), UITheme.FontAuthBodySemibold,
            new Rectangle(pad, 0, titleW, headerH), UITheme.AuthTextPrimary,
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
        Ui.Observe(label, () => { label.Text = Ui.T(key); if (!IsBatching) ApplyLayout(); });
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

    /// <summary>Đăng ký control tự co giãn theo bề rộng lòng card (bảng, dòng danh sách...).</summary>
    protected void OnContentWidth(Action<int> apply)
    {
        widthBinders.Add(apply);
        int rowsW = Math.Max(1, Rows.Width);
        apply(Math.Max(60, rowsW - Rows.Padding.Horizontal));
    }

    protected void AddNoticeBannerRow(string textKey, int bottomGap = 12)
    {
        var banner = new NoticeBannerControl(textKey, S);
        OnContentWidth(banner.ApplyWidth);
        AddRow(banner, bottomGap);
    }

    private sealed class NoticeBannerControl : Control
    {
        private readonly string textKey;
        private readonly Func<int, int> scale;

        public NoticeBannerControl(string textKey, Func<int, int> scale)
        {
            this.textKey = textKey;
            this.scale = scale;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            Font = UITheme.FontAuthError;
            TabStop = false;
            Height = scale(46);
            Ui.Observe(this, () => { ApplyWidth(Width); Invalidate(); });
        }

        public void ApplyWidth(int width)
        {
            if (width <= 2 || IsDisposed) return;
            int textLeft = scale(44);
            int textRight = scale(16);
            int textW = Math.Max(scale(80), width - textLeft - textRight);
            int textH = TextRenderer.MeasureText(
                Ui.T(textKey),
                UITheme.FontAuthError,
                new Size(textW, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            int wanted = Math.Max(scale(46), textH + scale(20));
            if (Height != wanted) Height = wanted;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(UITheme.White);

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UITheme.CreateRoundedRectanglePath(rect, scale(8)))
            using (var fill = new SolidBrush(UITheme.Neutral50))
            using (var pen = new Pen(UITheme.Neutral200, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            int iconSz = scale(18);
            UIIcons.Shield(g, new Rectangle(scale(14), (Height - iconSz) / 2, iconSz, iconSz), UITheme.Neutral700);

            int textLeft = scale(44);
            var textRect = new Rectangle(textLeft, 0, Math.Max(1, Width - textLeft - scale(16)), Height);
            TextRenderer.DrawText(
                g,
                Ui.T(textKey),
                UITheme.FontAuthError,
                textRect,
                UITheme.Neutral600,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    protected void ClearRows()
    {
        scrollY = 0;
        foreach (Control child in Rows.Controls.Cast<Control>().ToArray())
        {
            Rows.Controls.Remove(child);
            child.Dispose();
        }
        Rows.RowStyles.Clear();
        Rows.RowCount = 0;
        wrapLabels.Clear();
        widthBinders.Clear();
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
        foreach (var bind in widthBinders) bind(innerW);
    }

    public int PreferredHeight(int width)
    {
        if (IsDisposed || width <= 2) return S(200);
        int rowsW = Math.Max(1, width - 2);
        ApplyWrapWidths(rowsW);
        Rows.Width = rowsW;
        int content = MeasureRowsHeight(rowsW);
        return S(HeaderHeight) + content + 1;
    }

    /// <summary>Đo chiều cao nội dung các dòng; panel con có thể ghi đè khi một dòng tự co giãn theo chiều cao thẻ.</summary>
    protected virtual int MeasureRowsHeight(int rowsW) =>
        Rows.GetPreferredSize(new Size(rowsW, 0)).Height;

    public void ApplyLayout()
    {
        if (IsBatching || arranging || IsDisposed || Width <= 2 || Height <= 2) return;
        arranging = true;
        try
        {
            int headerH = S(HeaderHeight);
            int innerW = Math.Max(1, Width - 2);
            bodyHeight = Math.Max(0, Height - headerH - 1);
            Body.SetBounds(1, headerH, innerW, Math.Max(1, bodyHeight));
            // Bo góc khớp 100% kích thước (innerW, bodyHeight) giống SectionCard ở tab Quản lý dự án
            // để không hở viền trắng 1px sát cạnh phải/đáy và không cắt đường cong anti-alias của khung card.
            Region? oldBodyRegion = Body.Region;
            Body.Region = null;
            if (bodyHeight > 0)
            {
                using var bodyPath = ProjectSettingsControl.CreateBottomRoundedPath(
                    new Rectangle(0, 0, innerW, bodyHeight), Math.Max(1, S(12) - 1));
                Body.Region = new Region(bodyPath);
            }
            oldBodyRegion?.Dispose();

            Rows.Padding = new Padding(S(20), S(16), S(20), S(16));
            ApplyWrapWidths(innerW);
            rowsHeight = Math.Max(1, Rows.GetPreferredSize(new Size(innerW, 0)).Height);
            int maxScroll = Math.Max(0, rowsHeight - bodyHeight);
            scrollY = Math.Clamp(scrollY, 0, maxScroll);
            Rows.SetBounds(0, -scrollY, innerW, Math.Max(bodyHeight, rowsHeight));

            int gutter = S(12);
            scrollBar.SetBounds(1 + innerW - gutter, headerH + S(4), gutter, Math.Max(0, bodyHeight - S(8)));
            scrollBar.UpdateMetrics(rowsHeight, bodyHeight, scrollY);
            Invalidate();
        }
        finally { arranging = false; }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        ApplyLayout();
    }

    private sealed class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }
    }

    private sealed class BufferedTablePanel : TableLayoutPanel
    {
        public BufferedTablePanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }
    }
}
