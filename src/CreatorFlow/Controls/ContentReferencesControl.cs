using CreatorFlow.ApiClients;
using CreatorFlow.Models;
using CreatorFlow.Services.Backends;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Theme;
using System.Diagnostics;

namespace CreatorFlow.Controls;

/// <summary>Hiển thị và quản lý URL tham khảo của Content qua backend API.</summary>
public sealed partial class ContentReferencesControl : UserControl
{
    private readonly List<ContentReference> _pendingAdditions = new();
    private readonly HashSet<long> _pendingDeletions = new();
    private IContentDetailBackend? _backend;
    private long? _contentId;
    private bool _canManage;
    private long _nextDraftReferenceId = -1;

    public event EventHandler? PendingChangesChanged;

    public bool HasPendingChanges => _pendingAdditions.Count > 0 || _pendingDeletions.Count > 0;

    public ContentReferencesControl()
    {
        InitializeComponent(); // dựng control: xem ContentReferencesControl.Designer.cs (kéo thả được)
        ApplyMonochromeStyle();
        WireEvents();
    }

    private void ApplyMonochromeStyle()
    {
        BackColor = UITheme.White;
        Padding = new Padding(28, 20, 28, 20);

        _lblTitle.Text = "LIÊN KẾT THAM KHẢO";
        _lblTitle.Font = UITheme.FontAuthLabel;
        _lblTitle.ForeColor = UITheme.AuthTextSecondary;

        _txtName.Font = UITheme.FontAuthBody;
        _txtName.ForeColor = UITheme.AuthTextPrimary;
        _txtName.BackColor = UITheme.White;
        _txtName.BorderStyle = BorderStyle.None;

        _txtUrl.Font = UITheme.FontAuthBody;
        _txtUrl.ForeColor = UITheme.AuthTextPrimary;
        _txtUrl.BackColor = UITheme.White;
        _txtUrl.BorderStyle = BorderStyle.None;

        var nameHost = WrapRoundedInput(_txtName);
        var urlHost = WrapRoundedInput(_txtUrl);
        _editor.Controls.Remove(_txtName);
        _editor.Controls.Remove(_txtUrl);
        _editor.Controls.Add(nameHost, 0, 0);
        _editor.Controls.Add(urlHost, 0, 1);
        _editor.RowStyles[0] = new RowStyle(SizeType.Absolute, 48F);
        _editor.RowStyles[1] = new RowStyle(SizeType.Absolute, 48F);
        _editor.RowStyles[2] = new RowStyle(SizeType.Absolute, 48F);
        _root.RowStyles[1] = new RowStyle(SizeType.Absolute, 152F);

        _lblStatus.Font = UITheme.FontAuthError;
        _lblStatus.ForeColor = UITheme.AuthTextSecondary;

        _references.Font = UITheme.FontAuthBody;
        _references.ForeColor = UITheme.AuthTextPrimary;
        _references.BackColor = UITheme.White;
        _references.BorderStyle = BorderStyle.None;
        _references.GridLines = false;

        var listCard = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            Radius = 10,
            FillColor = UITheme.White,
            BorderColor = UITheme.Neutral200,
            Padding = new Padding(6),
        };
        _listHost.Controls.Remove(_references);
        listCard.Controls.Add(_references);
        _listHost.Controls.Add(listCard);
        listCard.BringToFront();

        _btnAdd.Font = UITheme.FontAuthBodySemibold;
        _btnAdd.Style = RoundButtonStyle.Primary;
        _btnAdd.Size = new Size(156, 38);

        _btnOpen.Font = UITheme.FontAuthBodySemibold;
        _btnOpen.Style = RoundButtonStyle.Secondary;
        _btnOpen.Size = new Size(116, 38);
        _btnOpen.Margin = new Padding(0, 0, 8, 0);

        _btnDelete.Font = UITheme.FontAuthBodySemibold;
        _btnDelete.Style = RoundButtonStyle.Secondary;
        _btnDelete.Size = new Size(148, 38);
        _btnDelete.Margin = new Padding(0);

        _actions.Height = 50;
        _actions.Padding = new Padding(0, 8, 0, 0);
    }

    private static RoundedPanel WrapRoundedInput(TextBox input)
    {
        var box = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            Radius = 8,
            FillColor = UITheme.White,
            BorderColor = UITheme.Neutral300,
            Margin = new Padding(0, 0, 0, 8),
        };
        input.Dock = DockStyle.None;
        box.Controls.Add(input);
        void LayoutInput()
        {
            int padX = 12;
            int h = input.PreferredHeight;
            input.SetBounds(padX, Math.Max(4, (box.ClientSize.Height - h) / 2), Math.Max(40, box.ClientSize.Width - padX * 2), h);
        }
        box.Resize += (_, _) => LayoutInput();
        box.Click += (_, _) => { if (input.Enabled) input.Focus(); };
        input.Enter += (_, _) => { box.BorderColor = UITheme.Neutral900; box.BorderWidth = 1.5f; box.Invalidate(); };
        input.Leave += (_, _) => { box.BorderColor = UITheme.Neutral300; box.BorderWidth = 1f; box.Invalidate(); };
        box.MouseEnter += (_, _) => { if (!input.Focused) { box.BorderColor = UITheme.Neutral400; box.Invalidate(); } };
        box.MouseLeave += (_, _) => { if (!input.Focused) { box.BorderColor = UITheme.Neutral300; box.Invalidate(); } };
        LayoutInput();
        return box;
    }

    /// <summary>Các sự kiện dùng lambda — đặt ngoài InitializeComponent vì Designer không đọc được lambda.</summary>
    private void WireEvents()
    {
        _btnAdd.Click += (_, _) => AddReference();
        _addButtonHost.Resize += (_, _) => _btnAdd.Location = new Point(Math.Max(0, _addButtonHost.ClientSize.Width - _btnAdd.Width), 0);
        _references.SelectedIndexChanged += (_, _) => UpdateActions();
        _references.DoubleClick += (_, _) => OpenSelectedReference();
        _btnDelete.Click += (_, _) => DeleteSelectedReference();
        _btnOpen.Click += (_, _) => OpenSelectedReference();
    }

    public void Initialize(IContentDetailBackend? backend) => _backend = backend;

    public void LoadReferences(long contentId)
    {
        _contentId = contentId;
        _pendingAdditions.Clear();
        _pendingDeletions.Clear();
        _nextDraftReferenceId = -1;
        _references.Items.Clear();
        _canManage = false;
        _lblStatus.Text = "Đang tải reference...";
        UpdateActions();

        if (_backend is null)
        {
            _lblStatus.Text = "References cần kết nối API.";
            return;
        }

        try
        {
            ContentReferenceList result = _backend.GetReferences(contentId);
            _canManage = result.CanManage;
            DisplayReferences(result.References);
            _lblStatus.Text = result.References.Count == 0 ? "Chưa có reference." : $"{result.References.Count} reference";
        }
        catch (Exception ex) when (IsExpectedApiError(ex))
        {
            _lblStatus.Text = "Không tải được reference. Content vẫn được giữ nguyên; hãy thử tải lại Content Detail.";
        }
        UpdateActions();
    }

    public void ClearReferences()
    {
        _contentId = null;
        _canManage = false;
        _pendingAdditions.Clear();
        _pendingDeletions.Clear();
        _nextDraftReferenceId = -1;
        _references.Items.Clear();
        _lblStatus.Text = string.Empty;
        UpdateActions();
        PendingChangesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void AddReference()
    {
        if (_backend is null || _contentId is not long contentId) return;
        string displayName = _txtName.Text.Trim();
        if (displayName.Length is 0 or > 255)
        {
            _lblStatus.Text = "Tên reference phải từ 1 đến 255 ký tự.";
            return;
        }

        string rawUrl = _txtUrl.Text.Trim();
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            _lblStatus.Text = "URL phải bắt đầu bằng http:// hoặc https://.";
            return;
        }

        var reference = new ContentReference(_nextDraftReferenceId--, contentId, displayName,
            uri.AbsoluteUri, null, DateTime.UtcNow);
        _pendingAdditions.Add(reference);
        AddReferenceRow(reference);
        _txtName.Clear();
        _txtUrl.Clear();
        UpdatePendingState();
    }

    private void DeleteSelectedReference()
    {
        if (_backend is null || _contentId is null || SelectedReference() is not { } reference) return;
        if (MessageBox.Show(this, $"Xóa reference ‘{reference.DisplayName}’?", "Xác nhận xóa",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

        if (reference.ReferenceId < 0)
            _pendingAdditions.RemoveAll(item => item.ReferenceId == reference.ReferenceId);
        else
            _pendingDeletions.Add(reference.ReferenceId);

        _references.Items.Remove(_references.SelectedItems[0]);
        UpdatePendingState();
    }

    public void SavePendingChanges()
    {
        if (!HasPendingChanges) return;
        if (_backend is null || _contentId is not long contentId)
            throw new InvalidOperationException("References are not connected to the API.");

        ContentReferenceList saved = _backend.SaveReferenceChanges(contentId,
            _pendingAdditions.Select(item => new ContentReferenceAddition(item.DisplayName, item.ResourceUrl)).ToList(),
            _pendingDeletions.ToList());
        _canManage = saved.CanManage;
        _pendingAdditions.Clear();
        _pendingDeletions.Clear();
        _nextDraftReferenceId = -1;
        DisplayReferences(saved.References);
        _lblStatus.Text = saved.References.Count == 0 ? "Chưa có reference." : $"{saved.References.Count} reference";
        UpdateActions();
        PendingChangesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void DisplayReferences(IEnumerable<ContentReference> references)
    {
        _references.Items.Clear();
        foreach (ContentReference reference in references) AddReferenceRow(reference);
    }

    private void AddReferenceRow(ContentReference reference)
    {
        var item = new ListViewItem(reference.DisplayName) { Tag = reference };
        item.SubItems.Add(reference.ResourceUrl);
        _references.Items.Add(item);
    }

    private void UpdatePendingState()
    {
        if (HasPendingChanges)
            _lblStatus.Text = $"Có thay đổi reference chưa lưu ({_pendingAdditions.Count} thêm, {_pendingDeletions.Count} xóa).";
        else
            _lblStatus.Text = _references.Items.Count == 0 ? "Chưa có reference." : $"{_references.Items.Count} reference";
        UpdateActions();
        PendingChangesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OpenSelectedReference()
    {
        if (SelectedReference() is not { } reference) return;
        if (!Uri.TryCreate(reference.ResourceUrl, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            _lblStatus.Text = "URL reference không hợp lệ. Reference và Content vẫn được giữ nguyên.";
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            _lblStatus.Text = "Đã gửi link tới trình duyệt mặc định.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or UriFormatException)
        {
            _lblStatus.Text = "Không mở được link. Reference và Content vẫn được giữ nguyên.";
        }
    }

    private ContentReference? SelectedReference() =>
        _references.SelectedItems.Count == 0 ? null : _references.SelectedItems[0].Tag as ContentReference;

    private void UpdateActions()
    {
        bool selected = SelectedReference() is not null;
        _btnAdd.Enabled = _canManage && _contentId.HasValue;
        _btnDelete.Enabled = _canManage && selected;
        _btnOpen.Enabled = selected;
        _txtName.Enabled = _canManage;
        _txtUrl.Enabled = _canManage;
    }

    private static bool IsExpectedApiError(Exception error) => error is ContentValidationException or
        UnauthorizedWorkflowActionException or InvalidOperationException or ApiException or ApiBusinessException;
}
