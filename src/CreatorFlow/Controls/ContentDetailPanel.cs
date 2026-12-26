using CreatorFlow.Models.Enums;
using CreatorFlow.ApiClients;
using System.Drawing.Drawing2D;
using CreatorFlow.Forms.Board;
using CreatorFlow.Models;
using CreatorFlow.Repositories.Interfaces;
using CreatorFlow.Services;
using CreatorFlow.Services.AI;
using CreatorFlow.Services.Backends;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Drawer chi tiết bên phải (theo mẫu AI Studio):
/// Header chip [Mã] [Nền tảng] [Sprint] + nút đóng → Tab (Overview / Script / Checklist / Activity)
/// → nội dung → Footer [mã] + "Done &amp; Close".
/// Toàn bộ logic Workflow (Submit Review / Approve / Reject / chuyển bước) giữ nguyên như cũ.
/// </summary>
public partial class ContentDetailPanel : UserControl
{
    private const int PadX = 28;
    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);

    private WorkflowService? _workflowService;
    private IActivityRepository? _activityRepo;
    private IProjectMemberRepository? _memberRepo;
    private ContentService? _contentService;
    private IContentDetailBackend? _detailBackend;       // chế độ API: chi tiết/sửa/script/activity/workflow chạy qua CreatorFlow.Api
    private IAssignmentBackend? _assignmentBackend;      // chế độ API: giao việc
    private IRepurposeAiService? _repurposeAi;
    private bool _apiPlatformsLoaded;
    private readonly Dictionary<long, ProjectRole?> _roleCache = new(); // chế độ API: 1 lần gọi vai trò cho mỗi lần mở Content (xoá ở đầu LoadContent)

    private ContentBoardCard? _current;
    private Content? _currentDetail;
    private List<ProjectMemberInfo> _members = new();
    private int _selectedTabIndex = 0; // 0: Overview, 1: Script, 2: Checklist, 3: Activity, 4: References, 5: Metrics
    private bool _isDirty;
    private bool _deadlineEdited; // true khi người dùng thật sự đổi ô Deadline (tránh vô tình ghi deadline mặc định khi chỉ sửa tiêu đề)
    private bool _isLoading; // true trong lúc LoadContent() đang gán giá trị → bỏ qua sự kiện TextChanged/SelectedIndexChanged
    private bool _detailLoaded; // false nếu đọc chi tiết (script, loại, ngày đăng) từ DB thất bại → chặn Lưu để không ghi đè dữ liệu bằng giá trị rỗng

    public event EventHandler? ContentChanged;
    public event EventHandler? CloseRequested;

    // Khung chính

    // Tab 1: Overview
    private readonly List<(Control Ctl, int GapAfter)> _overviewRows = new();
    private readonly Label _lblSourceContent = new()
    {
        Font = UITheme.FontLabel,
        ForeColor = UITheme.Neutral600,
        AutoSize = false,
        Height = 20,
        BackColor = UITheme.White,
        UseMnemonic = false,
        Visible = false,
    };

    // Index: 0 Pipeline Stage (chỉ đọc) · 1 Platform · 2 Priority · 3 Sprint · 4 Target Week · 5 Estimated Duration · 6 Content Type · 7 Planned Publish Date

    private string _leadName = "";
    private string _leadCaption = Ui.T("Assignee2");

    // Tab 2: Script
    private string _persistedScript = string.Empty; // script đang lưu trong DB; "Lưu thay đổi" ghi lại đúng bản này để không đụng tới script (script lưu riêng ở tab Script)

    // Tab 3: Checklist

    // Tab 4: Activity

    // Tab 5: References

    // Tab 6: Metrics (theo ContentPlatform, qua IMetricBackend; null = chưa đấu nối API)
    private IMetricBackend? _metricBackend;
    private long? _metricsLoadedFor; // ContentId đã nạp Metrics; null = cần nạp lại khi mở tab

    // Empty state

    // Mảng tham chiếu tới các control meta (khai báo từng control nằm trong Designer.cs)
    private Label[] _metaCaptions = null!;
    private RoundedPanel[] _metaBoxes = null!;

    public ContentDetailPanel()
    {
        InitializeComponent();   // dựng control: xem ContentDetailPanel.Designer.cs (kéo thả được)
        SetupRuntime();          // phần chỉ chạy lúc chạy app: nạp dữ liệu, gắn sự kiện, thứ tự dòng Overview
        ShowEmptyState();
    }

    /// <summary>
    /// Mọi thứ Designer không biểu diễn được (lambda, danh sách động, SetStyle...) đặt ở đây,
    /// nên InitializeComponent trong Designer.cs giữ nguyên dạng đơn giản, Designer đọc được.
    /// </summary>
    private void SetupRuntime()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        DoubleBuffered = true;
        BackColor = UITheme.White;
        _pnlEmptyState.BringToFront();   // Empty state phủ lên trên khi chưa chọn thẻ

        _metaCaptions = new[] { _lblMeta0, _lblMeta1, _lblMeta2, _lblMeta3, _lblMeta4, _lblMeta5, _lblMeta6, _lblMeta7 };
        _metaBoxes = new[] { _cellMeta0, _cellMeta1, _cellMeta2, _cellMeta3, _cellMeta4, _cellMeta5, _cellMeta6, _cellMeta7 };

        // Đồng bộ Monochrome Editorial y hệt CreateContentDialog (chỉ đổi UI, giữ nguyên logic & tên control)
        if (_layoutRoot.RowStyles.Count >= 4)
        {
            _layoutRoot.RowStyles[0] = new RowStyle(SizeType.Absolute, S(76));
            _layoutRoot.RowStyles[1] = new RowStyle(SizeType.Absolute, S(38));
            _layoutRoot.RowStyles[3] = new RowStyle(SizeType.Absolute, S(64));
        }

        Ui.Observe(this, () =>
        {
            _lblSecTitle.Text = Ui.T("ContentTitle");
            _lblSecHook.Text = Ui.T("OpeningIdea");
            _lblSecLead.Text = Ui.T("Assignee2");
            _lblSecWorkflow.Text = Ui.T("WorkflowActions");
            _lblMeta0.Text = Ui.T("Stage");
            _lblMeta1.Text = Ui.T("Platforms");
            _lblMeta2.Text = Ui.T("Priority");
            _lblMeta3.Text = Ui.T("Sprint");
            _lblMeta4.Text = Ui.T("DueDate");
            _lblMeta5.Text = Ui.T("EstimatedDuration");
            _lblMeta6.Text = Ui.T("ContentType2");
            _lblMeta7.Text = Ui.T("ScheduledDate");
            _btnDone.Text = Ui.T("Close");
            _btnSave.Text = Ui.T("SaveChanges");
            _lblEmpty.Text = Ui.T("NoSelection");
            _txtTitleVal.PlaceholderText = Ui.T("EnterContentTitle");
            _txtHookVal.PlaceholderText = Ui.T("ShortDescriptionOrOpeningIdea");
            _txtDurationEdit.PlaceholderText = Ui.T("EG24Min");
            _dtpTargetWeek.CustomFormat = _dtpPlannedPublish.CustomFormat = Ui.DatePattern;
        });

        foreach (Label sec in new[] { _lblSecTitle, _lblSecHook, _lblSecLead, _lblSecWorkflow })
        {
            sec.Font = UITheme.FontAuthLabel;
            sec.ForeColor = UITheme.Neutral600;
            sec.BackColor = UITheme.White;
            sec.UseMnemonic = false;
        }
        foreach (Label cap in _metaCaptions)
        {
            cap.Font = UITheme.FontAuthLabel;
            cap.ForeColor = UITheme.Neutral600;
            cap.BackColor = UITheme.White;
            cap.UseMnemonic = false;
        }

        _lblSourceContent.Font = UITheme.FontAuthError;
        _lblSourceContent.ForeColor = UITheme.AuthTextSecondary;

        // 1. Production Title (1 dòng cao 40px, căn giữa dọc, không đè viền bo 8px)
        _padTitle.Dock = DockStyle.None;
        _padTitle.Padding = Padding.Empty;
        _padTitle.BackColor = UITheme.White;
        _txtTitleVal.Dock = DockStyle.None;
        _txtTitleVal.Multiline = false;
        _txtTitleVal.Font = UITheme.FontAuthBody;
        _txtTitleVal.ForeColor = UITheme.AuthTextPrimary;
        _txtTitleVal.BackColor = UITheme.White;
        WireAnimatedFieldBox(_boxTitle, _txtTitleVal, S(38), UITheme.White);

        // 2. Concept Hook (nhiều dòng cao 62px gọn đẹp, không đè viền bo 8px)
        _padHook.Dock = DockStyle.None;
        _padHook.Padding = Padding.Empty;
        _padHook.BackColor = UITheme.White;
        _txtHookVal.Dock = DockStyle.Fill;
        _txtHookVal.Multiline = true;
        _txtHookVal.ScrollBars = ScrollBars.None;
        _txtHookVal.Font = UITheme.FontAuthBody;
        _txtHookVal.ForeColor = UITheme.AuthTextPrimary;
        _txtHookVal.BackColor = UITheme.White;
        WireAnimatedFieldBox(_boxHook, _txtHookVal, S(62), UITheme.White);

        // 3. Lưới 8 ô Metadata phẳng trên nền trắng (y hệt CreateContentDialog, bỏ khung xám to bọc ngoài)
        _boxMeta.Radius = 0;
        _boxMeta.FillColor = UITheme.White;
        _boxMeta.BorderColor = UITheme.White;
        _boxMeta.BackColor = UITheme.White;

        // Meta 0: Pipeline Stage (chỉ đọc)
        _cellMeta0.Radius = S(8);
        _cellMeta0.FillColor = UITheme.Neutral100;
        _cellMeta0.BorderColor = UITheme.Neutral200;
        _lblStageVal.Dock = DockStyle.None;
        _lblStageVal.Padding = Padding.Empty;
        _lblStageVal.Font = UITheme.FontAuthBody;
        _lblStageVal.ForeColor = UITheme.Neutral600;
        _lblStageVal.BackColor = UITheme.Neutral100;

        // Meta 1: Platform (nút mở menu + chevron GDI+)
        _cellMeta1.ShowChevron = true;
        _cellMeta1.Cursor = Cursors.Hand;
        _padPlatforms.Dock = DockStyle.None;
        _padPlatforms.Padding = Padding.Empty;
        _btnPlatforms.Font = UITheme.FontAuthBody;
        _btnPlatforms.ForeColor = UITheme.AuthTextPrimary;
        _btnPlatforms.FlatAppearance.MouseOverBackColor = UITheme.White;
        _btnPlatforms.FlatAppearance.MouseDownBackColor = UITheme.White;
        _btnPlatforms.Cursor = Cursors.Hand;
        WireAnimatedFieldBox(_cellMeta1, _btnPlatforms, S(40), UITheme.White);
        _cellMeta1.Click += (_, _) => _mnuPlatforms.Show(_cellMeta1, new Point(0, _cellMeta1.Height + 2));

        // Meta 2, 3, 6: ComboBox (giấu nút vuông xám gốc của WinForms, vẽ chevron GDI+ y hệt CreateContentDialog)
        PrepareComboCell(_cellMeta2, _padPriority, _cboPriorityEdit);
        PrepareComboCell(_cellMeta3, _padSprint, _cboSprintEdit);
        PrepareComboCell(_cellMeta6, _padType, _cboTypeEdit);

        // Meta 4, 7: DateTimePicker
        PrepareDateCell(_cellMeta4, _padTargetWeek, _dtpTargetWeek);
        PrepareDateCell(_cellMeta7, _padPublish, _dtpPlannedPublish);

        // Meta 5: Estimated Duration
        _padDuration.Dock = DockStyle.None;
        _padDuration.Padding = Padding.Empty;
        _txtDurationEdit.Dock = DockStyle.None;
        _txtDurationEdit.Font = UITheme.FontAuthBody;
        _txtDurationEdit.ForeColor = UITheme.AuthTextPrimary;
        _txtDurationEdit.BackColor = UITheme.White;
        WireAnimatedFieldBox(_cellMeta5, _txtDurationEdit, S(40), UITheme.White);

        // 4. Director & Creator Lead
        _boxLead.Radius = S(8);
        _boxLead.FillColor = UITheme.Neutral50;
        _boxLead.BorderColor = UITheme.Neutral200;
        _boxLead.Height = S(52);

        // 5. Đồng bộ lề 28px cho các tab còn lại & Footer
        int pad = S(PadX);
        _pnlTabScript.Padding = new Padding(pad, S(20), pad, S(20));
        _pnlTabChecklist.Padding = new Padding(pad, S(20), pad, S(20));
        _pnlTabChecklist.BackColor = UITheme.White;
        _chkChecklist.BorderStyle = BorderStyle.None;
        _chkChecklist.Font = UITheme.FontAuthBody;
        _chkChecklist.BackColor = UITheme.White;
        _chkChecklist.ForeColor = UITheme.AuthTextPrimary;
        _pnlTabActivity.Padding = new Padding(pad, S(20), pad, S(20));
        _pnlTabMetrics.Padding = new Padding(pad, S(20), pad, S(20));

        _btnSave.Style = RoundButtonStyle.Primary;
        _btnSave.Font = UITheme.FontAuthBodySemibold;
        _btnSave.Size = new Size(S(136), S(40));
        _btnDone.Style = RoundButtonStyle.Secondary;
        _btnDone.Font = UITheme.FontAuthBodySemibold;
        _btnDone.Size = new Size(S(126), S(40));
        _lblFooterCode.Font = UITheme.FontAuthLabel;
        _lblFooterCode.ForeColor = UITheme.AuthTextSecondary;
        _lblSaveHint.Font = UITheme.FontAuthError;
        _lblSaveHint.ForeColor = UITheme.Danger;

        // Thứ tự + khoảng cách các dòng của tab Overview (gọn để hiện trọn 100% toàn form không cần cuộn dọc trên màn hình laptop)
        _overviewRows.Clear();
        AddOverviewRow(_lblSecTitle, S(4));
        AddOverviewRow(_boxTitle, S(10));
        _overviewHost.Controls.Add(_lblSourceContent);
        AddOverviewRow(_lblSourceContent, 0);
        AddOverviewRow(_lblSecHook, S(4));
        AddOverviewRow(_boxHook, S(10));
        AddOverviewRow(_boxMeta, S(10));
        AddOverviewRow(_lblSecLead, S(4));
        AddOverviewRow(_boxLead, S(10));
        AddOverviewRow(_lblSecWorkflow, S(4));
        AddOverviewRow(_flowActions, 0);

        // Dữ liệu cho các ComboBox
        _cboPriorityEdit.Items.AddRange(new object[] { Priority.High, Priority.Medium, Priority.Low });
        _cboSprintEdit.Items.AddRange(ContentService.AvailableSprints);
        _cboTypeEdit.Items.AddRange(ContentService.AvailableContentTypes);
        ApplyMonochromeComboBox(_cboPriorityEdit);
        ApplyMonochromeComboBox(_cboSprintEdit);
        ApplyMonochromeComboBox(_cboTypeEdit);
        ApplyMonochromeComboBox(_cboAssigneeEdit);
        _chkChecklist.SetItemChecked(0, true);
        _chkChecklist.SetItemChecked(1, true);
        UpdatePlatformButtonText();

        // Sự kiện
        _pnlHeader.CloseClicked += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);

        _pnlTabBar.LabelsProvider = GetTabLabels;
        _pnlTabBar.SelectedTabProvider = () => _selectedTabIndex;
        _pnlTabBar.TabSelected += idx => SwitchTab(idx);

        _pnlFooter.Paint += (_, e) =>
        {
            using var pen = new Pen(UITheme.Neutral200, 1f);
            e.Graphics.DrawLine(pen, 0, 0, _pnlFooter.Width, 0);
        };
        _btnDone.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
        _btnSave.Click += (_, _) => SaveChanges();
        _contentReferences.PendingChangesChanged += (_, _) => UpdateSaveButtonForPendingReferences();
        RepositionFooterButtons();
        _pnlFooter.Resize += (_, _) => RepositionFooterButtons();

        _txtTitleVal.TextChanged += (_, _) => MarkDirty();
        _txtHookVal.TextChanged += (_, _) => MarkDirty();

        _mnuPlatforms.Renderer = new MonochromeMenuRenderer();
        _mnuPlatforms.Font = UITheme.FontAuthBody;
        _mnuPlatforms.BackColor = UITheme.White;
        _mnuPlatforms.ShowImageMargin = false;
        _mnuPlatforms.ShowCheckMargin = false;
        _mnuPlatforms.Padding = new Padding(0, 2, 0, 2);
        _mnuPlatforms.Closing += (_, e) =>
        {
            if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true;
        };
        _btnPlatforms.Click += (_, _) =>
        {
            int itemW = Math.Max(S(120), _cellMeta1.Width - 2);
            int itemH = S(30);
            foreach (ToolStripItem item in _mnuPlatforms.Items)
            {
                item.AutoSize = false;
                item.Size = new Size(itemW, itemH);
            }
            _mnuPlatforms.MinimumSize = new Size(_cellMeta1.Width, 0);
            _mnuPlatforms.Show(_cellMeta1, new Point(0, _cellMeta1.Height + 2));
        };

        _cboPriorityEdit.SelectedIndexChanged += (_, _) => MarkDirty();
        _cboSprintEdit.SelectedIndexChanged += (_, _) => OnSprintSelectionChanged();
        _dtpTargetWeek.ValueChanged += (_, _) =>
        {
            if (!_isLoading) _deadlineEdited = true;
            MarkDirty();
        };
        _txtDurationEdit.TextChanged += (_, _) => MarkDirty();
        _cboTypeEdit.SelectedIndexChanged += (_, _) => MarkDirty();
        _dtpPlannedPublish.ValueChanged += (_, _) => MarkDirty();

        _boxLead.Paint += PaintLeadCard;
        _boxLead.Resize += (_, _) => PositionAssigneeCombo();
        _cboAssigneeEdit.SelectedIndexChanged += (_, _) =>
        {
            _leadName = (_cboAssigneeEdit.SelectedItem as ProjectMemberInfo)?.Name ?? "";
            _boxLead.Invalidate();
            MarkDirty();
        };

        // Tab Tổng quan luôn co giãn vừa khung nhìn, tuyệt đối không dùng thanh cuộn.
        _pnlTabOverview.AutoScroll = false;
        _pnlTabOverview.HorizontalScroll.Enabled = false;
        _pnlTabOverview.HorizontalScroll.Visible = false;
        _pnlTabOverview.VerticalScroll.Enabled = false;
        _pnlTabOverview.VerticalScroll.Visible = false;
        _pnlTabOverview.Resize += (_, _) => LayoutOverview();
        _scriptEditor.ScriptSaved += (_, text) => _persistedScript = text;
        // ItemCheck xảy ra TRƯỚC khi trạng thái đổi → cập nhật nhãn tab sau đó
        _chkChecklist.ItemCheck += (_, _) => BeginInvoke(new Action(() => _pnlTabBar.Invalidate()));
    }

    private void ApplyMonochromeComboBox(ComboBox cbo)
    {
        cbo.DrawMode = DrawMode.OwnerDrawFixed;
        cbo.ItemHeight = S(26);
        cbo.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool isComboEdit = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
            Color bg = (!isComboEdit && isSelected) ? UITheme.Neutral100 : UITheme.White;
            using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, e.Bounds);

            object? rawItem = cbo.Items[e.Index];
            string text = rawItem switch
            {
                Priority.High => Ui.T("High"),
                Priority.Medium => Ui.T("Medium"),
                Priority.Low => Ui.T("Low"),
                string type when cbo == _cboTypeEdit => Ui.Label(type),
                _ => cbo.GetItemText(rawItem) ?? string.Empty
            };
            int padX = isComboEdit ? 2 : S(10);
            var textRect = new Rectangle(e.Bounds.X + padX, e.Bounds.Y, Math.Max(0, e.Bounds.Width - padX - S(6)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text, UITheme.FontAuthBody, textRect,
                cbo.Enabled ? UITheme.AuthTextPrimary : UITheme.AuthTextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };
    }

    private void RepositionFooterButtons()
    {
        int pad = S(PadX);
        int btnY = Math.Max(4, (_pnlFooter.Height - _btnDone.Height) / 2);
        _btnDone.Location = new Point(_pnlFooter.Width - pad - _btnDone.Width, btnY);
        _btnSave.Location = new Point(_btnDone.Left - S(12) - _btnSave.Width, btnY);
        _lblFooterCode.SetBounds(pad, 2, S(86), Math.Max(16, _pnlFooter.Height - 2));
        _lblSaveHint.SetBounds(pad + S(92), 2, Math.Max(S(80), _btnSave.Left - pad - S(100)), Math.Max(16, _pnlFooter.Height - 2));
        _pnlFooter.Invalidate();
    }

    // ---------- Helpers dựng Overview ----------

    private static Label MakeSectionLabel(string text) => new Label
    {
        Text = text,
        Font = UITheme.FontLabelBold,
        ForeColor = UITheme.Neutral600,
        AutoSize = false,
        Height = 18,
        BackColor = UITheme.White, // Luôn nằm trực tiếp trên _overviewHost (nền trắng)
        UseMnemonic = false, // Label coi "&" là ký tự phím tắt và ẩn nó đi (VD "DIRECTOR & CREATOR LEAD" mất dấu &) — tắt để hiện đúng
    };

    private static RoundedPanel MakeBox(int height, Control inner)
    {
        var box = new RoundedPanel { Height = height };
        box.Controls.Add(inner);
        return box;
    }

    /// <summary>
    /// Bọc control trong 1 Panel đệm lề (RoundedPanel.Controls.Add trực tiếp sẽ dán sát viền).
    /// LƯU Ý: WinForms không cho Panel/TextBox/ComboBox có BackColor = Color.Transparent
    /// (ném ArgumentException "Control does not support transparent background colors").
    /// Mọi RoundedPanel cha ở đây đều giữ màu nền mặc định (White), nên tô đặc màu White thay vì Transparent.
    /// </summary>
    private static Panel Pad(Control inner, int horizontal, int vertical)
    {
        var wrap = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.White, Padding = new Padding(horizontal, vertical, horizontal, vertical) };
        inner.Dock = DockStyle.Fill;
        wrap.Controls.Add(inner);
        return wrap;
    }

    private static ComboBox MakeFlatCombo() => new ComboBox
    {
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 10F),
        DropDownStyle = ComboBoxStyle.DropDownList,
        FlatStyle = FlatStyle.Flat,
    };

    private void PositionAssigneeCombo()
    {
        int w = Math.Min(220, _boxLead.Width - 90 - 18);
        if (w < 100) w = 100;
        _cboAssigneeEdit.SetBounds(_boxLead.Width - w - 18, (_boxLead.Height - 29) / 2, w, 29);
    }

    private void MarkDirty()
    {
        if (_isLoading || _current == null) return;
        bool wasDirty = _isDirty;
        _isDirty = true;
        _btnSave.Enabled = true;
        _lblSaveHint.Text = Ui.T("UnsavedChanges");
        _lblSaveHint.ForeColor = UITheme.Danger;
        if (!wasDirty) RebuildActionButtons();
    }

    private void UpdateSaveButtonForPendingReferences()
    {
        if (_isLoading || _current == null) return;
        bool hasPendingChanges = _isDirty || _contentReferences.HasPendingChanges;
        _btnSave.Enabled = hasPendingChanges;
        _lblSaveHint.Text = hasPendingChanges ? Ui.T("UnsavedChanges") : string.Empty;
        _lblSaveHint.ForeColor = hasPendingChanges ? UITheme.Danger : UITheme.Neutral600;
        RebuildActionButtons();
    }

    private void OnSprintSelectionChanged()
    {
        if (_isLoading || _current == null) return;

        string sprint = _cboSprintEdit.SelectedItem as string ?? _current.Sprint;
        _pnlHeader.SetData(_current.Code, SelectedPlatformNames(), sprint);
        MarkDirty();
        _lblSaveHint.Text = string.Format(Ui.T("ContentDetailPanel_SelectedUnsaved"), sprint);
    }

    private void AddOverviewRow(Control ctl, int gapAfter)
    {
        _overviewRows.Add((ctl, gapAfter)); // control đã được thêm vào _overviewHost trong Designer.cs
    }

    /// <summary>Xếp các dòng của tab Overview theo chiều dọc (đơn giản, không phụ thuộc AutoSize của TableLayoutPanel).</summary>
    // Số lần đã tự lên lịch chạy lại LayoutOverview() do panel chưa đủ rộng — chặn vòng lặp vô hạn.
    private int _layoutRetryCount;
    private const int MaxLayoutRetries = 10;

    private void LayoutOverview()
    {
        bool isDesignTime = System.ComponentModel.LicenseManager.UsageMode == System.ComponentModel.LicenseUsageMode.Designtime;

        int padX = S(PadX);
        int rawPanelW = _pnlTabOverview.ClientSize.Width;
        int rawPanelH = _pnlTabOverview.ClientSize.Height;
        if (rawPanelW - padX * 2 < S(240) || rawPanelH <= 0)
        {
            if (!isDesignTime && IsHandleCreated && _layoutRetryCount < MaxLayoutRetries)
            {
                _layoutRetryCount++;
                BeginInvoke(new Action(LayoutOverview));
            }
            return;
        }
        _layoutRetryCount = 0;

        bool hasSource = _currentDetail?.SourceContentId is not null;
        int w = rawPanelW - padX * 2;
        bool singleCol = w < S(420);
        int colGap = S(16);
        int colW = singleCol ? w : (w - colGap) / 2;
        int metaRows = singleCol ? _metaBoxes.Length : (_metaBoxes.Length + 1) / 2;

        int actionPreferred = Math.Max(S(32), _flowActions.GetPreferredSize(new Size(w, 0)).Height);

        // Bộ kích thước thoáng (t = 1) và gọn (t = 0); nội suy theo chiều cao thực tế để luôn hiện trọn form.
        int Measure(
            int padTop, int padBottom, int labelH, int gapLabel, int gapGroup,
            int titleH, int hookH, int capH, int capGap, int rowGap, int cellH, int leadH, int sourceH)
        {
            int metaH = S(4) + metaRows * (capH + capGap + cellH) + (metaRows - 1) * rowGap;
            int total = padTop + padBottom;
            foreach (var (ctl, _) in _overviewRows)
            {
                int h;
                int gap;
                if (ReferenceEquals(ctl, _boxMeta)) { h = metaH; gap = gapGroup; }
                else if (ReferenceEquals(ctl, _boxTitle)) { h = titleH; gap = hasSource ? gapLabel : gapGroup; }
                else if (ReferenceEquals(ctl, _lblSourceContent)) { h = hasSource ? sourceH : 0; gap = hasSource ? gapGroup : 0; }
                else if (ReferenceEquals(ctl, _boxHook)) { h = hookH; gap = gapGroup; }
                else if (ReferenceEquals(ctl, _boxLead)) { h = leadH; gap = gapGroup; }
                else if (ReferenceEquals(ctl, _flowActions)) { h = actionPreferred; gap = 0; }
                else { h = labelH; gap = gapLabel; }
                total += h + gap;
            }
            return total;
        }

        int comfortableH = Measure(S(12), S(12), S(18), S(4), S(10), S(38), S(62), S(18), S(4), S(10), S(38), S(52), S(18));
        int compactH = Measure(S(6), S(6), S(15), S(2), S(5), S(32), S(44), S(14), S(2), S(6), S(30), S(42), S(15));
        double t = comfortableH <= compactH
            ? 1d
            : Math.Clamp((rawPanelH - compactH) / (double)(comfortableH - compactH), 0d, 1d);

        int Lerp(int compact, int comfortable) => (int)Math.Round(compact + (comfortable - compact) * t);
        int padTop = Lerp(S(6), S(12));
        int labelH = Lerp(S(15), S(18));
        int gapLabel = Lerp(S(2), S(4));
        int gapGroup = Lerp(S(5), S(10));
        int titleH = Lerp(S(32), S(38));
        int hookH = Lerp(S(44), S(62));
        int capH = Lerp(S(14), S(18));
        int capGap = Lerp(S(2), S(4));
        int rowGap = Lerp(S(6), S(10));
        int cellH = Lerp(S(30), S(38));
        int leadH = Lerp(S(42), S(52));
        int sourceH = Lerp(S(15), S(18));
        int metaPadY = S(2);
        int metaH = metaPadY * 2 + metaRows * (capH + capGap + cellH) + (metaRows - 1) * rowGap;

        int y = padTop;
        foreach (var (ctl, _) in _overviewRows)
        {
            int h;
            int gap;
            if (ReferenceEquals(ctl, _boxMeta)) { h = metaH; gap = gapGroup; }
            else if (ReferenceEquals(ctl, _boxTitle)) { h = titleH; gap = hasSource ? gapLabel : gapGroup; }
            else if (ReferenceEquals(ctl, _lblSourceContent)) { h = hasSource ? sourceH : 0; gap = hasSource ? gapGroup : 0; ctl.Visible = hasSource; }
            else if (ReferenceEquals(ctl, _boxHook)) { h = hookH; gap = gapGroup; }
            else if (ReferenceEquals(ctl, _boxLead)) { h = leadH; gap = gapGroup; }
            else if (ReferenceEquals(ctl, _flowActions)) { h = actionPreferred; gap = 0; }
            else { h = labelH; gap = gapLabel; }
            ctl.SetBounds(padX, y, w, h);
            y += h + gap;
        }
        int contentBottom = y + Lerp(S(6), S(12));

        // Căn các ô bên trong _boxTitle & _boxHook để không bao giờ đè lên viền bo góc 8px
        int titleTh = Math.Min(_txtTitleVal.PreferredHeight, Math.Max(S(18), titleH - S(8)));
        _padTitle.SetBounds(S(12), Math.Max(0, (titleH - titleTh) / 2), Math.Max(40, w - S(24)), titleTh);
        _txtTitleVal.SetBounds(0, 0, _padTitle.Width, titleTh);
        _padHook.SetBounds(S(12), S(5), Math.Max(40, w - S(24)), Math.Max(18, hookH - S(10)));

        // Xếp 8 ô Metadata phẳng full-width (0..w), căn thẳng tắp với Production Title & Concept Hook
        _boxMeta.Height = metaH;
        int metaY = metaPadY;
        for (int i = 0; i < _metaBoxes.Length; i++)
        {
            int col = singleCol ? 0 : (i % 2);
            int row = singleCol ? i : (i / 2);
            int x = col * (colW + colGap);
            int cy = metaY + row * (capH + capGap + cellH + rowGap);
            _metaCaptions[i].SetBounds(x, cy, colW, capH);
            _metaBoxes[i].SetBounds(x, cy + capH + capGap, colW, cellH);
        }

        // Căn ruột của từng ô Metadata để giấu viền/mũi tên xám WinForms và không đè viền bo 8px
        int innerH = Math.Max(S(18), cellH - S(8));
        _lblStageVal.SetBounds(S(12), S(4), Math.Max(40, colW - S(24)), innerH);
        _padPlatforms.SetBounds(S(8), S(4), Math.Max(40, colW - S(34)), innerH);
        LayoutComboInCell(_padPriority, _cboPriorityEdit, colW, cellH);
        LayoutComboInCell(_padSprint, _cboSprintEdit, colW, cellH);
        LayoutComboInCell(_padType, _cboTypeEdit, colW, cellH);
        LayoutDateInCell(_padTargetWeek, _dtpTargetWeek, colW, cellH);
        LayoutDateInCell(_padPublish, _dtpPlannedPublish, colW, cellH);

        int durTh = Math.Min(_txtDurationEdit.PreferredHeight, Math.Max(S(18), cellH - S(6)));
        _padDuration.SetBounds(S(12), Math.Max(0, (cellH - durTh) / 2), Math.Max(40, colW - S(24)), durTh);
        _txtDurationEdit.SetBounds(0, 0, _padDuration.Width, durTh);

        _overviewHost.SetBounds(0, 0, rawPanelW, Math.Max(rawPanelH, contentBottom));
        PositionAssigneeCombo();
        _overviewHost.Invalidate(true);
    }

    private void PaintLeadCard(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        string name = string.IsNullOrWhiteSpace(_leadName) ? Ui.T("Unassigned2") : _leadName;
        string initials = "--";
        if (!string.IsNullOrWhiteSpace(_leadName))
        {
            var parts = _leadName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            initials = parts.Length >= 2 ? $"{parts[0][0]}{parts[^1][0]}".ToUpperInvariant() : (parts[0].Length >= 2 ? parts[0].Substring(0, 2).ToUpperInvariant() : parts[0].ToUpperInvariant());
        }

        int avSize = S(28);
        int avX = S(14);
        int avY = (_boxLead.Height - avSize) / 2;
        using (var avBrush = new SolidBrush(UITheme.Neutral900))
            g.FillEllipse(avBrush, avX, avY, avSize, avSize);
        TextRenderer.DrawText(g, initials, UITheme.FontAuthLabel, new Rectangle(avX, avY, avSize, avSize), UITheme.White,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        const TextFormatFlags tf = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        int textX = avX + avSize + S(12);
        int textW = Math.Max(40, _boxLead.Width - textX - S(14));
        int nameH = S(20);
        int capH = S(16);
        int blockTop = (_boxLead.Height - (nameH + S(2) + capH)) / 2;
        TextRenderer.DrawText(g, name, UITheme.FontAuthBodySemibold, new Rectangle(textX, blockTop, textW, nameH), UITheme.AuthTextPrimary, tf);
        TextRenderer.DrawText(g, _leadCaption, UITheme.FontAuthError, new Rectangle(textX, blockTop + nameH + S(2), textW, capH), UITheme.AuthTextSecondary, tf);
    }

    private string[] GetTabLabels()
    {
        int total = _chkChecklist?.Items.Count ?? 0;
        int done = _chkChecklist?.CheckedItems.Count ?? 0;
        return new[] { Ui.T("Overview"), Ui.T("Script"), string.Format(Ui.T("ContentDetailPanel_Checklist"), done, total), Ui.Label("Hoạt động"), Ui.Label("Tham khảo"), Ui.Label("Số liệu") };
    }

    // ---------- API công khai ----------

    public event EventHandler<ContentRepurposedEventArgs>? ContentRepurposed;

    public void Initialize(WorkflowService workflowService, IActivityRepository activityRepo, IProjectMemberRepository memberRepo, ContentService contentService, ScriptService scriptService, IMetricBackend? metricBackend = null, bool loadLocalPlatforms = true, IContentDetailBackend? detailBackend = null, IAssignmentBackend? assignmentBackend = null, IRepurposeAiService? repurposeAi = null)
    {
        _scriptEditor.Initialize(scriptService, detailBackend);
        _detailBackend = detailBackend;
        _contentReferences.Initialize(detailBackend);
        _assignmentBackend = assignmentBackend;
        _repurposeAi = repurposeAi;
        _apiPlatformsLoaded = false;
        _workflowService = workflowService;
        _activityRepo = activityRepo;
        _memberRepo = memberRepo;
        _contentService = contentService;
        _metricBackend = metricBackend;

        _mnuPlatforms.Items.Clear();
        if (detailBackend != null) return; // chế độ API: danh sách platform nạp ở lần LoadContent đầu tiên (EnsureApiPlatforms)
        if (!loadLocalPlatforms) return;
        foreach (string name in contentService.GetAvailablePlatforms())
            AddPlatformMenuItem(name);
    }

    private void AddPlatformMenuItem(string name)
    {
        var item = new ToolStripMenuItem(name) { CheckOnClick = true };
        item.CheckedChanged += (_, _) =>
        {
            UpdatePlatformButtonText();
            MarkDirty();
        };
        _mnuPlatforms.Items.Add(item);
    }

    /// <summary>Chế độ API: nạp menu platform từ API một lần (lỗi thì thử lại ở lần mở sau, không chặn việc mở drawer).</summary>
    private void EnsureApiPlatforms()
    {
        if (_detailBackend == null || _apiPlatformsLoaded) return;
        try
        {
            foreach (string name in _detailBackend.GetAvailablePlatforms())
                AddPlatformMenuItem(name);
            _apiPlatformsLoaded = true;
        }
        catch (Exception ex) when (ex is ContentValidationException or UnauthorizedWorkflowActionException or InvalidOperationException)
        {
            _mnuPlatforms.Items.Clear();
        }
    }

    /// <summary>Vai trò của người đăng nhập trong Project: qua API ở chế độ API, ngược lại đọc từ repository cục bộ.</summary>
    private ProjectRole? GetMyRole(long projectId)
    {
        if (_detailBackend == null)
            return _memberRepo!.GetRole(projectId, CurrentSession.CurrentUserId);

        if (_roleCache.TryGetValue(projectId, out var cached)) return cached;
        try
        {
            var role = _detailBackend.GetMyRole(projectId);
            _roleCache[projectId] = role;
            return role;
        }
        catch (Exception ex) when (ex is ContentValidationException or UnauthorizedWorkflowActionException or InvalidOperationException) { return null; }
    }

    private List<string> SelectedPlatformNames() =>
        _mnuPlatforms.Items.OfType<ToolStripMenuItem>().Where(i => i.Checked).Select(i => i.Text ?? string.Empty).ToList();

    private void UpdatePlatformButtonText()
    {
        var names = SelectedPlatformNames();
        _btnPlatforms.Text = names.Count == 0 ? Ui.T("ChoosePlatform") : string.Join(", ", names);
    }

    public void LoadContent(ContentBoardCard card)
    {
        if (_detailBackend == null && (_workflowService == null || _activityRepo == null || _memberRepo == null || _contentService == null))
            throw new InvalidOperationException("Phải gọi Initialize() trước khi LoadContent().");

        _isLoading = true;
        _current = card;
        _metricsLoadedFor = null;
        _metricsHost.Controls.Clear();
        _roleCache.Clear();
        EnsureApiPlatforms();
        _members = LoadMembers(card.ProjectId);

        _pnlEmptyState.Visible = false;
        _pnlHeader.Visible = true;
        _pnlTabBar.Visible = true;
        _pnlContent.Visible = true;
        _pnlFooter.Visible = true;

        _pnlHeader.SetData(card.Code, card.Platforms, card.Sprint);
        _lblFooterCode.Text = card.Code;

        _txtTitleVal.Text = card.Title;
        _txtHookVal.Text = card.Description;

        _lblStageVal.Text = UITheme.GetStageDisplayName(card.Status);

        foreach (var item in _mnuPlatforms.Items.OfType<ToolStripMenuItem>())
            item.Checked = card.Platforms.Contains(item.Text, StringComparer.OrdinalIgnoreCase);
        UpdatePlatformButtonText();

        _cboPriorityEdit.SelectedItem = card.Priority;

        _cboSprintEdit.SelectedItem = card.Sprint;
        if (_cboSprintEdit.SelectedIndex < 0) _cboSprintEdit.SelectedIndex = 0;

        _dtpTargetWeek.Value = (card.Deadline ?? DateTime.Today.AddDays(7)).Date;
        // Phân quyền deadline: chỉ Owner/Manager được sửa; Creator chỉ xem.
        _dtpTargetWeek.Enabled = TaskRules.CanChangeDeadline(GetMyRole(card.ProjectId));
        _deadlineEdited = false;

        _txtDurationEdit.Text = card.EstimatedDuration;

        // Script, loại nội dung và ngày dự kiến đăng không nằm trong thẻ Board nên đọc riêng từ DB khi mở Content Detail.
        var detail = TryLoadDetail(card.ContentId);
        _currentDetail = detail;
        UpdateSourceContentLabel();
        _detailLoaded = detail != null;
        _persistedScript = detail?.Script ?? string.Empty;
        _contentReferences.LoadReferences(card.ContentId);
        _scriptEditor.LoadScript(card.ContentId, CurrentSession.CurrentUserId);
        SelectContentType(detail?.ContentType);
        SetPlannedPublish(detail?.PlannedPublishAt);

        // Gán lại DataSource = null rồi DataSource mới đôi khi làm ComboBox quên mất DisplayMember đã đặt
        // (WinForms quirk), khiến nó tự hiện Object.ToString() — tức tên đầy đủ của class thay vì tên người.
        // Đặt lại DisplayMember tường minh ngay trước khi gán DataSource mới để chắc chắn không bị mất.
        _cboAssigneeEdit.DataSource = null;
        _cboAssigneeEdit.DisplayMember = "Name";
        var currentMember = _members.FirstOrDefault(m => m.UserId == card.AssigneeUserId);
        _cboAssigneeEdit.DataSource = _members;
        _cboAssigneeEdit.Enabled = false; // chỉ hiển thị người đang phụ trách; giao việc dùng nút "Giao việc cho Creator" ở Workflow Actions
        _cboAssigneeEdit.SelectedItem = currentMember;
        // Nhiều Creator: hiện tất cả tên; caption cho biết bao nhiêu người đã hoàn thành.
        _leadName = card.Assignees.Count > 0
            ? string.Join(", ", card.Assignees.Select(a => a.Name))
            : currentMember?.Name ?? card.AssigneeName ?? "";
        _leadCaption = card.Assignees.Count switch
        {
            0 or 1 => Ui.T("Assignee2"),
            _ => card.IsTeamCompleted
                ? string.Format(Ui.T("ContentDetailPanel_AssigneesAllCompleted"), card.TeamTotal)
                : string.Format(Ui.T("ContentDetailPanel_AssigneesCompleted"), card.TeamDone, card.TeamTotal),
        };
        _cboAssigneeEdit.Visible = false; // chỉ để lưu dữ liệu; giao việc dùng nút "Giao việc cho Creator"
        _boxLead.Invalidate();

        RebuildActionButtons();
        LayoutOverview();
        RefreshActivity();
        if (_selectedTabIndex == 5) LoadMetricsIfNeeded();
        _pnlTabBar.Invalidate();

        _isLoading = false;
        _isDirty = false;
        _btnSave.Enabled = false;
        _lblSaveHint.Text = "";
    }

    /// <summary>Danh sách thành viên để hiển thị người phụ trách. Chế độ API lấy từ danh sách có thể giao việc (lỗi → rỗng, không chặn mở drawer).</summary>
    private List<ProjectMemberInfo> LoadMembers(long projectId)
    {
        if (_detailBackend == null)
            return _memberRepo!.GetMembers(projectId);
        if (_assignmentBackend == null) return new List<ProjectMemberInfo>();

        try { return _assignmentBackend.GetAssignableMembers(projectId); }
        catch (Exception ex) when (ex is ContentValidationException or UnauthorizedWorkflowActionException or InvalidOperationException) { return new List<ProjectMemberInfo>(); }
    }

    /// <summary>Đọc chi tiết Content qua ContentService. Lỗi (không có quyền, không tìm thấy, lỗi DB) được báo cho người dùng và trả về null.</summary>
    private Content? TryLoadDetail(long contentId)
    {
        try
        {
            return _detailBackend != null
                ? _detailBackend.GetDetail(contentId)
                : _contentService!.GetDetail(contentId, CurrentSession.CurrentUserId);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CouldNotLoadContentDetails"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }
    }

    /// <summary>Chọn loại nội dung; để trống → loại mặc định; loại lạ (dữ liệu cũ) được thêm tạm vào danh sách để không bị đổi âm thầm.</summary>
    private void SelectContentType(string? contentType)
    {
        string type = string.IsNullOrWhiteSpace(contentType) ? ContentService.DefaultContentType : contentType.Trim();

        int index = _cboTypeEdit.FindStringExact(type);
        if (index < 0)
            index = _cboTypeEdit.Items.Add(type);

        _cboTypeEdit.SelectedIndex = index;
    }

    /// <summary>Gán Value trước rồi mới đặt Checked, vì WinForms có thể tự bật tick khi gán Value.</summary>
    private void SetPlannedPublish(DateTime? plannedPublishAt)
    {
        _dtpPlannedPublish.Value = (plannedPublishAt ?? DateTime.Today).Date;
        _dtpPlannedPublish.Checked = plannedPublishAt.HasValue;
    }

    /// <summary>Hiển thị trạng thái chờ ngắn để animation mở drawer không bị chặn bởi lúc nạp dữ liệu chi tiết.</summary>
    public void ShowLoadingState()
    {
        _current = null;
        _currentDetail = null;
        UpdateSourceContentLabel();
        _isDirty = false;
        _detailLoaded = false;
        _scriptEditor.Reset();
        _lblEmpty.Text = Ui.T("LoadingContentDetails");
        ShowEmptyState();
    }

    /// <summary>Hỏi xác nhận nếu có thay đổi chưa lưu. Trả về false khi người dùng chọn giữ lại.</summary>
    public bool ConfirmDiscardChanges()
    {
        if (!HasUnsavedChanges || _current == null) return true;

        var result = MessageBox.Show(this,
            Ui.T("DiscardUnsavedChangesAndClose"),
            Ui.T("UnsavedChanges"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        return result == DialogResult.Yes;
    }

    /// <summary>Xoá trạng thái chi tiết sau khi đã xác nhận (dùng sau khi drawer đóng xong).</summary>
    public void ClearAfterConfirmedClose()
    {
        _current = null;
        _currentDetail = null;
        UpdateSourceContentLabel();
        _isDirty = false;
        _scriptEditor.Reset();
        ShowEmptyState();
    }

    /// <summary>Trả về false (và không xoá gì) nếu người dùng chọn giữ lại thay đổi chưa lưu.</summary>
    public bool Clear()
    {
        if (!ConfirmDiscardChanges()) return false;
        ClearAfterConfirmedClose();
        return true;
    }

    /// <summary>true nếu có thay đổi chưa lưu — BoardForm dùng để hỏi trước khi reload/đóng.</summary>
    public bool CanLeaveScript(long contentId)
    {
        if (_current?.ContentId != contentId || !_scriptEditor.IsDirty) return true;
        MessageBox.Show(this, Ui.T("SaveScriptFirst"), Ui.T("WorkingCopy"));
        return false;
    }

    public bool HasUnsavedChanges => _isDirty || _scriptEditor.IsDirty || _contentReferences.HasPendingChanges;

    public void ResetProject()
    {
        InvalidateProjectPermissions();
        _current = null;
        _currentDetail = null;
        UpdateSourceContentLabel();
        _isDirty = false;
        _detailLoaded = false;
        _scriptEditor.Reset();
        _metricsLoadedFor = null;
        _metricsHost.Controls.Clear();
        ShowEmptyState();
    }

    public void InvalidateProjectPermissions()
    {
        _roleCache.Clear();
        _flowActions.Controls.Clear();
        _dtpTargetWeek.Enabled = false;
    }

    public void RefreshProjectPermissions()
    {
        if (_current is null) return;
        _roleCache.Clear();
        _dtpTargetWeek.Enabled = TaskRules.CanChangeDeadline(GetMyRole(_current.ProjectId));
        RebuildActionButtons();
    }

    private void SaveChanges()
    {
        if (_current == null || (_contentService == null && _detailBackend == null)) return;

        if (_isDirty && !_detailLoaded)
        {
            MessageBox.Show(this, Ui.T("CouldNotLoadTheScriptTypeOr"),
                Ui.T("CannotSave"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var draft = new ContentDraft
        {
            Title = _txtTitleVal.Text,
            Description = _txtHookVal.Text,
            Script = _persistedScript, // không sửa script ở đây: tab Script lưu riêng qua ScriptService
            ContentType = _cboTypeEdit.SelectedItem as string ?? string.Empty,
            PlannedPublishAt = _dtpPlannedPublish.Checked ? _dtpPlannedPublish.Value.Date : null,
            Priority = _cboPriorityEdit.SelectedItem is Priority p ? p : _current.Priority,
            Platforms = SelectedPlatformNames(),
            Sprint = _cboSprintEdit.SelectedItem as string ?? _current.Sprint,
            Deadline = _dtpTargetWeek.Enabled && _deadlineEdited ? _dtpTargetWeek.Value.Date : _current.Deadline,
            EstimatedDuration = _txtDurationEdit.Text,
            AssigneeUserId = _current.AssigneeUserId, // giữ nguyên; đổi người phụ trách chỉ qua nút "Giao việc cho Creator"
        };

        try
        {
            if (_isDirty)
            {
                if (_detailBackend != null)
                    _detailBackend.Update(_current.ContentId, draft);
                else
                    _contentService.Update(_current.ContentId, draft, CurrentSession.CurrentUserId);
                _current.Sprint = draft.Sprint;
                _pnlHeader.SetData(_current.Code, draft.Platforms, draft.Sprint);
            }

            _contentReferences.SavePendingChanges();
            _deadlineEdited = false;
            _isDirty = false;
            _btnSave.Enabled = false;
            _lblSaveHint.Text = Ui.T("Saved");
            _lblSaveHint.ForeColor = UITheme.Neutral600;
            RebuildActionButtons();
            ContentChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (ContentValidationException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T(ex.Code == "published_schedule_locked" ? "Published2" : "InvalidInput"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("PermissionDenied"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CouldNotSaveContent"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (ApiBusinessException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CouldNotSaveChanges"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (ApiException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("ServerUnavailable"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ShowEmptyState()
    {
        _pnlHeader.Visible = false;
        _pnlTabBar.Visible = false;
        _pnlContent.Visible = false;
        _pnlFooter.Visible = false;
        _pnlEmptyState.Visible = true;
        _activityTimeline.Clear();
        _contentReferences.ClearReferences();
    }

    private void SwitchTab(int tabIndex)
    {
        _selectedTabIndex = tabIndex;
        _pnlTabOverview.Visible = (tabIndex == 0);
        _pnlTabScript.Visible = (tabIndex == 1);
        _pnlTabChecklist.Visible = (tabIndex == 2);
        _pnlTabActivity.Visible = (tabIndex == 3);
        _pnlTabReferences.Visible = (tabIndex == 4);
        _pnlTabMetrics.Visible = (tabIndex == 5);
        _pnlTabBar.Invalidate();
        if (tabIndex == 0) LayoutOverview();
        if (tabIndex == 5) LoadMetricsIfNeeded();
    }

    private void RefreshActivity()
    {
        if (_current == null) return;
        if (_detailBackend == null)
        {
            _activityTimeline.LoadActivity(_activityRepo!.GetActivity(_current.ContentId));
            return;
        }

        try
        {
            _activityTimeline.LoadActivity(_detailBackend.GetActivity(_current.ContentId));
        }
        catch (Exception ex) when (ex is ContentValidationException or UnauthorizedWorkflowActionException or InvalidOperationException)
        {
            _activityTimeline.LoadActivity(new List<ActivityItem>()); // không tải được: để trống, không chặn mở drawer
        }
    }

    // ---------- Tab Metrics (theo ContentPlatform, qua API) ----------

    /// <summary>Nạp Metrics khi mở tab lần đầu cho mỗi Content. Quyền/nút Lưu lấy từ cờ CanRecord của API, không tự suy ở client.</summary>
    private void LoadMetricsIfNeeded()
    {
        if (_current == null || _metricsLoadedFor == _current.ContentId) return;
        _metricsHost.Controls.Clear();
        if (_metricBackend == null)
        {
            _metricsHost.Controls.Add(MakeMetricsInfo(Ui.T("ConnectToTheServerToLoadMetrics")));
            return;
        }
        try
        {
            var rows = _metricBackend.GetContentMetrics(_current.ContentId).Platforms
                .Select(ContentMetric.FromResponse).ToList();
            if (rows.Count == 0)
                _metricsHost.Controls.Add(MakeMetricsInfo(Ui.T("NoPlatformsLinked")));
            else
                foreach (var row in rows) // Dock=Top: thêm trước hiện trước, giữ đúng thứ tự API
                    _metricsHost.Controls.Add(MakeMetricRow(row));
            _metricsLoadedFor = _current.ContentId;
        }
        catch (Exception ex)
        {
            _metricsHost.Controls.Add(MakeMetricsInfo(Ui.T("CouldNotLoadMetrics3") + Ui.Error(ex)));
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CouldNotLoadMetrics2"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static Label MakeMetricsInfo(string text) => new Label
    {
        Text = text,
        Font = UITheme.FontBody,
        ForeColor = UITheme.Neutral600,
        AutoSize = true,
        Dock = DockStyle.Top,
        Padding = new Padding(0, 8, 0, 8),
        UseMnemonic = false,
    };

    private sealed class MetricRowState
    {
        public ContentMetric Metric = null!;
        public TextBox TxtViews = null!;
        public TextBox TxtLikes = null!;
        public TextBox TxtComments = null!;
        public TextBox TxtShares = null!;
        public Label LblUpdated = null!;
    }

    /// <summary>Mỗi platform một thẻ Monochrome Editorial: tên + trạng thái ở trên, 4 ô số bo 8px, nút Lưu + trạng thái ở dưới.</summary>
    private Panel MakeMetricRow(ContentMetric metric)
    {
        var state = new MetricRowState { Metric = metric };
        var outer = new Panel { Dock = DockStyle.Top, Height = S(188), BackColor = UITheme.White, Padding = new Padding(0, 0, 0, S(12)) };
        var card = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            Radius = S(12),
            FillColor = UITheme.Neutral50,
            BorderColor = UITheme.Neutral200,
            Padding = new Padding(S(16), S(14), S(16), S(14)),
        };

        var header = new Label
        {
            Text = $"{metric.PlatformName} · {Ui.Label(metric.PublicationStatus)}",
            Font = UITheme.FontAuthBodySemibold,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.Neutral50,
            AutoSize = false,
            Height = S(24),
            Dock = DockStyle.Top,
            UseMnemonic = false,
        };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = S(72),
            ColumnCount = 4,
            RowCount = 2,
            BackColor = UITheme.Neutral50,
            Padding = new Padding(0, S(6), 0, S(6)),
        };
        for (int i = 0; i < 4; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(20)));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(38)));
        string[] names = { "Views", "Likes", "Comments", "Shares" };
        TextBox[] boxes = new TextBox[4];
        for (int i = 0; i < 4; i++)
        {
            grid.Controls.Add(new Label
            {
                Text = Ui.Label(names[i]),
                Font = UITheme.FontAuthLabel,
                ForeColor = UITheme.Neutral600,
                BackColor = UITheme.Neutral50,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.BottomLeft,
                UseMnemonic = false,
            }, i, 0);

            var fieldWrap = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Radius = S(8),
                FillColor = UITheme.White,
                BorderColor = UITheme.Neutral300,
                Margin = new Padding(0, S(2), i < 3 ? S(10) : 0, 0),
                Padding = new Padding(S(10), S(7), S(10), S(5)),
            };
            boxes[i] = new TextBox
            {
                Font = UITheme.FontAuthBody,
                BorderStyle = BorderStyle.None,
                BackColor = UITheme.White,
                ForeColor = UITheme.AuthTextPrimary,
                Dock = DockStyle.Fill,
            };
            fieldWrap.Controls.Add(boxes[i]);
            grid.Controls.Add(fieldWrap, i, 1);
        }
        state.TxtViews = boxes[0];
        state.TxtLikes = boxes[1];
        state.TxtComments = boxes[2];
        state.TxtShares = boxes[3];

        var bottom = new Panel { Dock = DockStyle.Top, Height = S(44), BackColor = UITheme.Neutral50, Padding = new Padding(0, S(6), 0, 0) };
        var btnSave = new ProjectActionButton
        {
            Text = Ui.T("Save"),
            Style = RoundButtonStyle.Primary,
            Font = UITheme.FontAuthBodySemibold,
            Size = new Size(S(96), S(36)),
            Location = new Point(0, S(4)),
            Enabled = metric.CanRecord && _metricBackend != null,
        };
        btnSave.Click += (_, _) => OnMetricSave(state);
        bottom.Controls.Add(btnSave);
        state.LblUpdated = new Label
        {
            Font = UITheme.FontAuthError,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.Neutral50,
            AutoSize = false,
            Location = new Point(S(108), S(4)),
            Size = new Size(S(380), S(36)),
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false,
        };
        bottom.Controls.Add(state.LblUpdated);

        // WinForms Dock=Top xếp ngược Z-order: Add bottom trước, rồi grid, rồi header → hiển thị đúng thứ tự Header → Grid → Bottom
        card.Controls.Add(bottom);
        card.Controls.Add(grid);
        card.Controls.Add(header);
        outer.Controls.Add(card);
        RefreshMetricLabel(state);
        return outer;
    }

    internal sealed class MonochromeMenuRenderer : ToolStripProfessionalRenderer
    {
        public MonochromeMenuRenderer() : base(new MonochromeColorTable()) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            bool isChecked = e.Item is ToolStripMenuItem mi && mi.Checked;
            if (e.Item.Selected || isChecked)
            {
                int w = Math.Max(e.Item.Width, (e.ToolStrip?.ClientSize.Width ?? e.Item.Width) - 2);
                using var brush = new SolidBrush(UITheme.Neutral100);
                e.Graphics.FillRectangle(brush, new Rectangle(0, 0, w, e.Item.Height));
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = UITheme.AuthTextPrimary;
            e.TextFont = UITheme.FontAuthBody;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = e.ImageRectangle;
            using var pen = new Pen(UITheme.Black, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            e.Graphics.DrawLines(pen, new[]
            {
                new Point(r.Left + 3, r.Top + r.Height / 2),
                new Point(r.Left + r.Width / 2 - 1, r.Bottom - 4),
                new Point(r.Right - 3, r.Top + 4),
            });
        }

        private sealed class MonochromeColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => UITheme.White;
            public override Color MenuBorder => UITheme.Neutral200;
            public override Color ImageMarginGradientBegin => UITheme.White;
            public override Color ImageMarginGradientMiddle => UITheme.White;
            public override Color ImageMarginGradientEnd => UITheme.White;
        }
    }

    private static void RefreshMetricLabel(MetricRowState state)
    {
        string text = ContentMetric.UpdatedLabel(state.Metric);
        if (!state.Metric.CanRecord && state.Metric.HasData)
            text += Ui.T("OnlyOwnersAndManagersCanEnterMetrics");
        else if (!state.Metric.CanRecord)
            text = Ui.T("NoMetricsYetOnlyOwnersAndManagers");
        state.LblUpdated.Text = text;
    }

    private void OnMetricSave(MetricRowState state)
    {
        if (_current == null || _metricBackend == null) return;
        if (!ContentMetric.TryParseField(state.TxtViews.Text, out long? views))
        { WarnMetric(string.Format(Ui.T("InvalidMetric"), Ui.Label("Views"))); return; }
        if (!ContentMetric.TryParseField(state.TxtLikes.Text, out long? likes))
        { WarnMetric(string.Format(Ui.T("InvalidMetric"), Ui.Label("Likes"))); return; }
        if (!ContentMetric.TryParseField(state.TxtComments.Text, out long? comments))
        { WarnMetric(string.Format(Ui.T("InvalidMetric"), Ui.Label("Comments"))); return; }
        if (!ContentMetric.TryParseField(state.TxtShares.Text, out long? shares))
        { WarnMetric(string.Format(Ui.T("InvalidMetric"), Ui.Label("Shares"))); return; }
        if (views is null && likes is null && comments is null && shares is null)
        { WarnMetric(Ui.T("EnterAtLeastOneMetric")); return; }
        try
        {
            var saved = _metricBackend.RecordMetric(_current.ContentId, state.Metric.PlatformId, views, likes, comments, shares);
            state.Metric = ContentMetric.FromResponse(saved);
            state.TxtViews.Text = state.TxtLikes.Text = state.TxtComments.Text = state.TxtShares.Text = "";
            RefreshMetricLabel(state);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CouldNotSaveMetrics"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void WarnMetric(string message) =>
        MessageBox.Show(this, message, Ui.T("InvalidMetrics"), MessageBoxButtons.OK, MessageBoxIcon.Warning);

    // ---------- Logic Workflow (GIỮ NGUYÊN) ----------

    private void RebuildActionButtons()
    {
        _flowActions.Controls.Clear();
        if (_current == null) return;

        var role = GetMyRole(_current.ProjectId);
        if (role is null) return;
        var canReview = role == ProjectRole.Owner || role == ProjectRole.Manager;

        if (_detailBackend is not null && _repurposeAi is not null && _current.Status != ContentStatus.Archived)
            AddActionButton(Ui.T("RepurposeAI"), RoundButtonStyle.Secondary, OnRepurposeClicked);

        if (TaskRules.CanAssign(role) && _current.Status is not (ContentStatus.Published or ContentStatus.Archived))
            AddActionButton(Ui.T("AssignToCreator"), RoundButtonStyle.Secondary, OnAssignClicked);

        // Quy tắc tối đa 1 nút đen: khi có thay đổi chưa lưu, nút "Lưu thay đổi" là nút đen duy nhất
        RoundButtonStyle primaryWorkflowStyle = _isDirty ? RoundButtonStyle.Secondary : RoundButtonStyle.Primary;

        switch (_current.Status)
        {
            case ContentStatus.Editing:
                AddActionButton(Ui.T("SubmitForReview2"), primaryWorkflowStyle, OnSubmitReviewClicked);
                break;

            case ContentStatus.Review:
                if (canReview)
                {
                    // Một nút duy nhất: quyết định Duyệt/Từ chối nằm trong dialog kiểm duyệt.
                    AddActionButton(Ui.T("ReviewTitle"), primaryWorkflowStyle, OnReviewDecisionClicked);
                }
                else
                {
                    AddInfoLabel(Ui.T("WaitingForAnOwnerOrManager"));
                }
                break;

            default:
                var next = ContentWorkflowPolicy.GetNextSimpleStatus(_current.Status);
                if (next.HasValue)
                {
                    string targetName = UITheme.GetStageDisplayName(next.Value);
                    AddActionButton(string.Format(Ui.T("ContentDetailPanel_MoveTo"), targetName), primaryWorkflowStyle, OnMoveNextClicked);
                }
                break;
        }
    }

    private void PrepareComboCell(RoundedPanel cell, Panel clipHost, ComboBox cb)
    {
        cell.ShowChevron = true;
        cell.Cursor = Cursors.Hand;
        clipHost.Dock = DockStyle.None;
        clipHost.Padding = Padding.Empty;
        clipHost.BackColor = UITheme.White;
        cb.Dock = DockStyle.None;
        cb.FlatStyle = FlatStyle.Flat;
        cb.Font = UITheme.FontAuthBody;
        cb.BackColor = UITheme.White;
        cb.ForeColor = UITheme.AuthTextPrimary;
        WireAnimatedFieldBox(cell, cb, S(40), UITheme.White);
        cell.Click += (_, _) => { cb.Focus(); cb.DroppedDown = true; };
    }

    private void LayoutComboInCell(Panel clipHost, ComboBox cb, int colW, int cellH)
    {
        int cbH = cb.PreferredHeight;
        clipHost.SetBounds(S(10), (cellH - cbH) / 2, Math.Max(40, colW - S(36)), cbH);
        cb.SetBounds(-2, -1, clipHost.Width + S(24), cbH + 2);
    }

    private void PrepareDateCell(RoundedPanel cell, Panel padHost, DateTimePicker dtp)
    {
        padHost.Dock = DockStyle.None;
        padHost.Padding = Padding.Empty;
        padHost.BackColor = UITheme.White;
        dtp.Dock = DockStyle.None;
        dtp.Font = UITheme.FontAuthBody;
        WireAnimatedFieldBox(cell, dtp, S(40), UITheme.White);
    }

    private void LayoutDateInCell(Panel padHost, DateTimePicker dtp, int colW, int cellH)
    {
        int dh = dtp.PreferredHeight;
        padHost.SetBounds(S(10), (cellH - dh) / 2, Math.Max(60, colW - S(20)), dh);
        dtp.SetBounds(0, 0, padHost.Width, dh);
    }

    private void WireAnimatedFieldBox(RoundedPanel box, Control input, int height, Color fill)
    {
        box.Radius = S(8);
        box.Height = height;
        box.FillColor = fill;
        box.BorderColor = UITheme.Neutral300;
        box.BorderWidth = 1f;

        bool focused = false;
        bool hovered = false;
        Color startColor = UITheme.Neutral300;
        Color targetColor = UITheme.Neutral300;
        long animStartMs = 0;
        System.Windows.Forms.Timer? animTimer = null;

        void AnimateTo(Color target, float borderWidth)
        {
            box.BorderWidth = borderWidth;
            if (!SystemInformation.UIEffectsEnabled)
            {
                animTimer?.Stop();
                box.BorderColor = target;
                return;
            }
            startColor = box.BorderColor;
            targetColor = target;
            animStartMs = Environment.TickCount64;
            if (animTimer is null)
            {
                animTimer = new System.Windows.Forms.Timer { Interval = 15 };
                animTimer.Tick += (_, _) =>
                {
                    if (box.IsDisposed) { animTimer.Stop(); animTimer.Dispose(); return; }
                    double t = Math.Clamp((Environment.TickCount64 - animStartMs) / 120.0, 0.0, 1.0);
                    double ease = 1.0 - Math.Pow(1.0 - t, 3.0);
                    box.BorderColor = Color.FromArgb(
                        (int)Math.Round(startColor.A + (targetColor.A - startColor.A) * ease),
                        (int)Math.Round(startColor.R + (targetColor.R - startColor.R) * ease),
                        (int)Math.Round(startColor.G + (targetColor.G - startColor.G) * ease),
                        (int)Math.Round(startColor.B + (targetColor.B - startColor.B) * ease));
                    if (t >= 1.0) animTimer.Stop();
                };
                box.Disposed += (_, _) => { animTimer.Stop(); animTimer.Dispose(); };
            }
            animTimer.Start();
        }

        void UpdateVisual()
        {
            if (!input.Enabled)
            {
                box.FillColor = UITheme.Neutral100;
                AnimateTo(UITheme.Neutral200, 1f);
                return;
            }
            box.FillColor = fill;
            if (focused) AnimateTo(UITheme.Neutral900, 1.5f);
            else if (hovered) AnimateTo(UITheme.Neutral400, 1f);
            else AnimateTo(UITheme.Neutral300, 1f);
        }

        box.Click += (_, _) => { if (input.Enabled) input.Focus(); };
        box.MouseEnter += (_, _) => { hovered = true; UpdateVisual(); };
        box.MouseLeave += (_, _) => { hovered = false; UpdateVisual(); };
        input.MouseEnter += (_, _) => { hovered = true; UpdateVisual(); };
        input.MouseLeave += (_, _) => { hovered = false; UpdateVisual(); };
        input.GotFocus += (_, _) => { focused = true; UpdateVisual(); };
        input.LostFocus += (_, _) => { focused = false; UpdateVisual(); };
        input.EnabledChanged += (_, _) => UpdateVisual();
    }

    private void AddActionButton(string text, RoundButtonStyle style, EventHandler onClick)
    {
        var button = new ProjectActionButton
        {
            Text = text,
            Style = style,
            Font = UITheme.FontAuthBodySemibold,
            AutoSize = true,
            Height = 40,
            Margin = new Padding(0, 0, 8, 8),
        };
        button.Click += onClick;
        _flowActions.Controls.Add(button);
    }

    private void AddInfoLabel(string text)
    {
        _flowActions.Controls.Add(new Label
        {
            Text = text,
            ForeColor = UITheme.Neutral600,
            AutoSize = true,
            Padding = new Padding(0, 8, 0, 0),
        });
    }

    private void UpdateSourceContentLabel()
    {
        _lblSourceContent.Text = _currentDetail?.SourceContentId is long sourceContentId
            ? string.Format(Ui.T("ContentDetailPanel_ReusedFromCNT"), sourceContentId)
            : string.Empty;
        _lblSourceContent.Visible = _currentDetail?.SourceContentId is not null;
    }

    private void OnRepurposeClicked(object? sender, EventArgs e)
    {
        if (_current is null || _detailBackend is null || _repurposeAi is null ||
            _current.Status == ContentStatus.Archived || _currentDetail is null)
            return;

        string sourceScript = string.Empty;
        bool scriptLoadFailed = false;
        try
        {
            sourceScript = _detailBackend.OpenScript(_current.ContentId).Text;
        }
        catch (Exception ex) when (ex is ContentValidationException or UnauthorizedWorkflowActionException or
                                   InvalidOperationException or ApiBusinessException or ApiException or TimeoutException)
        {
            scriptLoadFailed = true;
        }

        List<string> platforms;
        try
        {
            platforms = _detailBackend.GetAvailablePlatforms();
        }
        catch (Exception ex) when (ex is ContentValidationException or UnauthorizedWorkflowActionException or
                                   InvalidOperationException or ApiBusinessException or ApiException or TimeoutException)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CouldNotLoadPlatforms"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new RepurposeDialog(_current, _currentDetail, sourceScript, scriptLoadFailed,
            platforms, _repurposeAi, _detailBackend, CurrentSession.CurrentUserId);
        Form? owner = FindForm();
        if (dialog.ShowDialog(owner ?? (IWin32Window)this) == DialogResult.OK)
            ContentRepurposed?.Invoke(this, new ContentRepurposedEventArgs(dialog.CreatedContentId, _current.ContentId));
    }

    private void OnAssignClicked(object? sender, EventArgs e)
    {
        if (_current == null || (_contentService == null && _detailBackend == null)) return;
        if (!TaskRules.CanAssign(GetMyRole(_current.ProjectId))) return;
        if (_detailBackend != null && _assignmentBackend == null) return;

        // Sau khi giao, drawer được tải lại → thay đổi chưa lưu sẽ mất, nên hỏi trước.
        if (HasUnsavedChanges && MessageBox.Show(this,
                Ui.T("AssigningWillReloadThisItemAndDiscard"),
                Ui.T("Assign"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        List<ProjectMemberInfo> creators;
        List<MyTaskItem> assignments;
        try
        {
            if (_assignmentBackend != null)
            {
                creators = _assignmentBackend.GetAssignableMembers(_current.ProjectId);
                assignments = _assignmentBackend.GetAssignments(_current.ContentId);
            }
            else
            {
                creators = _contentService.GetAssignableMembers(_current.ProjectId, CurrentSession.CurrentUserId);
                assignments = _contentService.GetAssignments(_current.ContentId);
            }
        }
        catch (ContentValidationException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CouldNotLoadAssignments"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("PermissionDenied"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CouldNotLoadAssignments"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dlg = new AssignContentDialog(
            $"CNT-{_current.ContentId:000}", _current.Title, creators,
            assignments, _current.Deadline);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;

        try
        {
            if (_assignmentBackend != null)
                _assignmentBackend.AssignContent(_current.ContentId, dlg.Assignments);
            else
                _contentService.AssignContent(_current.ContentId, dlg.Assignments, CurrentSession.CurrentUserId);
            ContentChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (ContentValidationException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("InvalidInput"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("PermissionDenied"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CouldNotSaveAssignment"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OnMoveNextClicked(object? sender, EventArgs e)
    {
        if (_current == null) return;
        var next = ContentWorkflowPolicy.GetNextSimpleStatus(_current.Status);
        if (!next.HasValue || (next == ContentStatus.Production && !CanLeaveScript(_current.ContentId))) return;

        bool confirmPublish = next == ContentStatus.Published &&
            (_currentDetail is null ? _current.PlannedPublishAt : _currentDetail.PlannedPublishAt) is null;
        string targetName = UITheme.GetStageDisplayName(next.Value);
        if (confirmPublish)
        {
            if (!PublishConfirmation.Show(this, _current.Title)) return;
        }
        else if (MessageBox.Show(
            this,
            string.Format(Ui.T("ContentDetailPanel_MoveToDetails"), _current.Title, _current.Code, targetName),
            Ui.T("ConfirmStageChange"),
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) != DialogResult.OK) return;

        var contentId = _current.ContentId;
        RunWorkflowAction(() =>
        {
            if (_detailBackend != null) _detailBackend.ChangeStatus(contentId, next.Value, confirmPublish);
            else _workflowService!.ChangeStatus(contentId, next.Value, CurrentSession.CurrentUserId, publishedConfirmed: confirmPublish);
        });
    }

    private void OnSubmitReviewClicked(object? sender, EventArgs e)
    {
        if (_current == null) return;

        DialogResult confirm = MessageBox.Show(
            this,
            string.Format(Ui.T("ContentDetailPanel_SubmitForReview"), _current.Title, _current.Code),
            Ui.T("ConfirmSubmission"),
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.OK) return;

        var contentId = _current.ContentId;
        RunWorkflowAction(() =>
        {
            if (_detailBackend != null) _detailBackend.SubmitForReview(contentId);
            else _workflowService!.SubmitForReview(contentId, CurrentSession.CurrentUserId);
        });
    }

    private void OnReviewDecisionClicked(object? sender, EventArgs e)
    {
        if (_current == null) return;
        if (GetMyRole(_current.ProjectId) is not (ProjectRole.Owner or ProjectRole.Manager)) return;

        using var dialog = new Forms.Board.ReviewDecisionDialog(
            $"{_current.Code} — {_current.Title}",
            Ui.T("SeeTheActivityTabForReviewDetails"));

        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var contentId = _current.ContentId;
        if (dialog.Approved)
        {
            RunWorkflowAction(() =>
            {
                if (_detailBackend != null) _detailBackend.DecideReview(contentId, true, dialog.Feedback);
                else _workflowService!.ApproveReview(contentId, CurrentSession.CurrentUserId, dialog.Feedback);
            });
        }
        else
        {
            RunWorkflowAction(() =>
            {
                if (_detailBackend != null) _detailBackend.DecideReview(contentId, false, dialog.Feedback);
                else _workflowService!.RejectReview(contentId, CurrentSession.CurrentUserId, dialog.Feedback);
            });
        }
    }

    private void RunWorkflowAction(Action action)
    {
        try
        {
            action();
            ContentChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (InvalidWorkflowTransitionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CannotChangeStage"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (ContentValidationException ex) // chế độ API: lỗi nghiệp vụ/mạng từ Backend
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CannotChangeStage"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("PermissionDenied"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CannotChangeStage"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}

// ---------- Header Monochrome Editorial đồng bộ 100% với CreateContentDialog ----------
public sealed class ContentDetailHeaderPanel : Panel
{
    private const int PadX = 28;
    private string _code = "";
    private IReadOnlyList<string> _platforms = Array.Empty<string>();
    private string _sprint = "";

    public event EventHandler? CloseClicked;

    public ContentDetailHeaderPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = UITheme.White;
    }

    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);

    public void SetData(string code, IReadOnlyList<string> platforms, string sprint)
    {
        _code = code;
        _platforms = platforms;
        _sprint = sprint;
        Invalidate();
    }

    internal void RaiseClose() => CloseClicked?.Invoke(this, EventArgs.Empty);

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 2 || Height <= 2) return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(UITheme.White);

        int padX = S(PadX);
        int topY = S(14);

        // 1. Tiêu đề "Chi tiết nội dung" (24pt Semibold #0A0A0A — đồng bộ 100% CreateContentDialog)
        Size titleSz = TextRenderer.MeasureText(g, Ui.T("ContentDetails"), UITheme.FontAuthTitle, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(
            g,
            Ui.T("ContentDetails"),
            UITheme.FontAuthTitle,
            new Rectangle(padX - S(2), topY, titleSz.Width + S(6), titleSz.Height),
            UITheme.AuthTextPrimary,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        // 2. Các chip đơn sắc bên phải (Mã · Nền tảng · Sprint — nền #F5F5F5, chữ #525252, bo 6px, KHÔNG có nút X thừa hay màu xanh tím)
        var chips = new List<string>();
        if (!string.IsNullOrWhiteSpace(_code)) chips.Add(_code);
        if (_platforms.Count > 0)
        {
            string plat = _platforms.Count > 1 ? $"{_platforms[0]} +{_platforms.Count - 1}" : _platforms[0];
            chips.Add(plat);
        }
        if (!string.IsNullOrWhiteSpace(_sprint)) chips.Add(_sprint);

        int rightX = Width - padX;
        int chipH = S(24);
        int chipY = topY + (titleSz.Height - chipH) / 2;
        for (int i = chips.Count - 1; i >= 0; i--)
        {
            string text = chips[i];
            Size cSz = TextRenderer.MeasureText(g, text, UITheme.FontAuthLabel, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int cW = cSz.Width + S(16);
            if (rightX - cW < padX + titleSz.Width + S(16)) break;

            var r = new Rectangle(rightX - cW, chipY, cW, chipH);
            using var path = UITheme.CreateRoundedRectanglePath(r, S(6));
            using var brush = new SolidBrush(UITheme.Neutral100);
            g.FillPath(brush, path);
            TextRenderer.DrawText(
                g,
                text,
                UITheme.FontAuthLabel,
                r,
                UITheme.Neutral600,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            rightX -= cW + S(8);
        }

        // 3. Mô tả phụ (10pt #737373, cách tiêu đề 4px — y hệt CreateContentDialog)
        int subY = topY + titleSz.Height + S(2);
        TextRenderer.DrawText(
            g,
            Ui.T("ViewDetailsEditContentAndUpdateProgress"),
            UITheme.FontAuthBody,
            new Rectangle(padX, subY, Math.Max(S(120), Width - padX * 2), S(22)),
            UITheme.AuthTextSecondary,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}

// ---------- Tab bar Monochrome Editorial: căn trái 28px, gạch chân đen 2px ----------
public sealed class ContentDetailTabBar : Panel
{
    private const int PadX = 28;
    private const int Gap = 24;
    private static readonly string[] DefaultLabels = { "Overview", "Script", "Checklist", "Activity", "References", "Metrics" };
    private int _hoverTab = -1;

    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<string[]>? LabelsProvider { get; set; }

    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<int>? SelectedTabProvider { get; set; }

    public event Action<int>? TabSelected;

    public ContentDetailTabBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = UITheme.White;
        Cursor = Cursors.Hand;
    }

    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);

    private string[] Labels => LabelsProvider?.Invoke() ?? DefaultLabels;
    private int SelectedTab => SelectedTabProvider?.Invoke() ?? 0;

    private List<Rectangle> GetRects(Graphics g, string[] labels)
    {
        var list = new List<Rectangle>(labels.Length);
        int x = S(PadX);
        int gap = S(Gap);
        for (int i = 0; i < labels.Length; i++)
        {
            var font = i == SelectedTab ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;
            int w = TextRenderer.MeasureText(g, labels[i], font, new Size(int.MaxValue, S(24)), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            list.Add(new Rectangle(x, 0, w, Height));
            x += w + gap;
        }
        return list;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        using var g = CreateGraphics();
        var rects = GetRects(g, Labels);
        int hitIdx = -1;
        int halfGap = S(Gap) / 2;
        for (int i = 0; i < rects.Count; i++)
        {
            if (Rectangle.Inflate(rects[i], halfGap, 0).Contains(e.Location))
            {
                hitIdx = i;
                break;
            }
        }
        if (hitIdx != _hoverTab)
        {
            _hoverTab = hitIdx;
            Cursor = hitIdx >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverTab != -1)
        {
            _hoverTab = -1;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        using var g = CreateGraphics();
        var rects = GetRects(g, Labels);
        int halfGap = S(Gap) / 2;
        for (int i = 0; i < rects.Count; i++)
        {
            if (Rectangle.Inflate(rects[i], halfGap, 0).Contains(e.Location))
            {
                TabSelected?.Invoke(i);
                return;
            }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 2 || Height <= 2) return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(UITheme.White);

        using (var borderPen = new Pen(UITheme.Neutral200, 1f))
            g.DrawLine(borderPen, S(PadX), Height - 1, Math.Max(S(PadX), Width - S(PadX)), Height - 1);

        var labels = Labels;
        var rects = GetRects(g, labels);
        int selected = SelectedTab;

        for (int i = 0; i < labels.Length; i++)
        {
            bool active = i == selected;
            Color fg = active
                ? UITheme.AuthTextPrimary
                : (i == _hoverTab ? UITheme.AuthTextPrimary : UITheme.AuthTextSecondary);

            TextRenderer.DrawText(
                g,
                labels[i],
                active ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody,
                rects[i],
                fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            if (active)
            {
                using var pen = new Pen(UITheme.Black, 2f);
                g.DrawLine(pen, rects[i].Left, Height - 2, rects[i].Right, Height - 2);
            }
        }
    }
}

public sealed class ContentRepurposedEventArgs(long derivedContentId, long sourceContentId) : EventArgs
{
    public long DerivedContentId { get; } = derivedContentId;

    public long SourceContentId { get; } = sourceContentId;
}
