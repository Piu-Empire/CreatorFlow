using CreatorFlow.Controls;
using CreatorFlow.Controls.IdeaBank;
using CreatorFlow.Models;
using CreatorFlow.Services;
using CreatorFlow.Services.AI;
using CreatorFlow.Services.Backends;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls.AiAssistant;

/// <summary>
/// Trang Trợ lý AI (SCRUM-57): người dùng nhập chủ đề / nền tảng / mục tiêu, nhận gợi ý Idea/Title,
/// chỉnh sửa rồi lưu thành Idea hoặc Content. Có trạng thái đang gợi ý và trạng thái lỗi (nút Thử lại).
/// UI đồng bộ Monochrome Editorial; cổng AI do BoardForm truyền vào.
/// </summary>
public sealed partial class AiAssistantControl : UserControl
{
    private readonly IdeaAssistService _assist;
    private readonly Func<List<string>> _platformProvider;
    private readonly IIdeaBackend? _ideaBackend;
    private readonly ToastNotification _toast;

    private IdeaSuggestRequest _lastRequest = new();
    private CancellationTokenSource? _requestCts;

    /// <summary>Phát khi có Idea/Content mới được lưu (BoardForm dùng để làm mới số Backlog).</summary>
    public event EventHandler? IdeasChanged;

    public event EventHandler? CloseRequested;

    public AiAssistantControl(
        IdeaAssistService assist,
        Func<List<string>> platformProvider,
        IIdeaBackend? ideaBackend)
    {
        _assist = assist;
        _platformProvider = platformProvider;
        _ideaBackend = ideaBackend;

        InitializeComponent();

        _toast = new ToastNotification();
        Controls.Add(_toast);
        _toast.BringToFront();

        Load += (_, _) => LoadPlatforms();
        Disposed += (_, _) => _requestCts?.Cancel();
    }

    private static long ProjectId => CurrentSession.CurrentProjectId;
    private static long UserId => CurrentSession.CurrentUserId;

    private void LoadPlatforms()
    {
        _clbPlatforms.Items.Clear();
        try
        {
            foreach (string platform in _platformProvider())
            {
                _clbPlatforms.Items.Add(platform, false);
            }
        }
        catch
        {
            // Không lấy được danh sách nền tảng: vẫn cho phép gợi ý (không chọn nền tảng nào).
        }

        _clbPlatforms.Invalidate();
        UpdateButtons();
    }

    private IdeaSuggestRequest BuildRequest() => new()
    {
        Topic = _txtTopic.Text.Trim(),
        Goal = _txtGoal.Text.Trim(),
        Platforms = _clbPlatforms.CheckedItems.Cast<string>().ToList(),
    };

    private async Task RunSuggestAsync()
    {
        IdeaSuggestRequest request = BuildRequest();
        if (request.Topic.Length == 0)
        {
            ShowStatus("Vui lòng nhập chủ đề.", isError: true);
            _txtTopic.Focus();
            return;
        }

        if (request.Goal.Length == 0)
        {
            ShowStatus("Vui lòng nhập mục tiêu.", isError: true);
            _txtGoal.Focus();
            return;
        }

        _requestCts?.Cancel();
        _requestCts = new CancellationTokenSource();
        ShowStatus("Đang gợi ý…", isError: false);
        SetBusy(true);
        _lstSuggestions.Items.Clear();
        _txtTitle.Clear();
        _txtDescription.Clear();
        _lstSuggestions.Invalidate();

        IdeaAssistResult result;
        try
        {
            result = await _assist.SuggestAsync(request, _requestCts.Token);
        }
        catch (Exception)
        {
            result = IdeaAssistResult.Failure("Có lỗi xảy ra khi gọi AI. Vui lòng thử lại.");
        }

        if (IsDisposed)
        {
            return;
        }

        SetBusy(false);
        if (!result.Succeeded)
        {
            ShowStatus(result.ErrorMessage ?? "Không nhận được gợi ý.", isError: true);
            _btnRetry.Visible = true;
            return;
        }

        _lastRequest = request;
        foreach (IdeaSuggestion suggestion in result.Suggestions)
        {
            _lstSuggestions.Items.Add(new SuggestionEntry(suggestion));
        }

        _lstSuggestions.Invalidate();
        _btnRetry.Visible = false;
        ShowStatus($"Đã nhận {result.Suggestions.Count} gợi ý. Chọn một gợi ý để chỉnh sửa.", isError: false);
        if (_lstSuggestions.Items.Count > 0)
        {
            _lstSuggestions.SelectedIndex = 0;
        }
        RequestLayout();
    }

    private void OnSuggestionSelected()
    {
        if (_lstSuggestions.SelectedItem is SuggestionEntry entry)
        {
            _txtTitle.Text = entry.Suggestion.Title;
            _txtDescription.Text = entry.Suggestion.Description;
        }

        _lstSuggestions.Invalidate();
        UpdateButtons();
    }

    private void SaveSuggestion(bool convertToContent)
    {
        if (_ideaBackend is null)
        {
            ShowStatus("Không có nguồn dữ liệu để lưu.", isError: true);
            return;
        }

        string title = _txtTitle.Text.Trim();
        if (title.Length == 0)
        {
            ShowStatus("Vui lòng nhập tiêu đề trước khi lưu.", isError: true);
            _txtTitle.Focus();
            return;
        }

        IdeaSuggestRequest request = BuildRequest();
        List<string>? tags = ParseTags();
        IdeaDraft draft = IdeaSuggestionDraftMapper.ToDraft(request, title, _txtDescription.Text, tags);

        try
        {
            long ideaId = _ideaBackend.Create(ProjectId, draft, UserId);
            if (convertToContent)
            {
                _ideaBackend.ConvertToContent(ideaId, UserId);
            }
        }
        catch (IdeaValidationException ex)
        {
            ShowStatus(ex.Message, isError: true);
            return;
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            ShowStatus(ex.Message, isError: true);
            return;
        }
        catch (Exception)
        {
            ShowStatus("Không lưu được. Vui lòng thử lại.", isError: true);
            return;
        }

        ShowStatus(convertToContent ? "Đã lưu Idea và chuyển thành Content." : "Đã lưu thành Idea.", isError: false);
        IdeasChanged?.Invoke(this, EventArgs.Empty);
        _toast.ShowToast(this, convertToContent ? "Da luu thanh Content" : "Da luu thanh Idea");
    }

    private List<string>? ParseTags()
    {
        List<string> tags = _txtTags.Text
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        return tags.Count == 0 ? null : tags;
    }

    private void SetBusy(bool busy)
    {
        _btnSuggest.Enabled = !busy;
        _txtTopic.Enabled = !busy;
        _clbPlatforms.Enabled = !busy;
        _txtGoal.Enabled = !busy;
        UseWaitCursor = busy;
        _clbPlatforms.Invalidate();
        _lstSuggestions.Invalidate();
    }

    private void UpdateButtons()
    {
        bool canCreate = _ideaBackend?.CanCreate(ProjectId, UserId) == true && _lstSuggestions.Items.Count > 0;
        _btnSaveIdea.Enabled = canCreate;
        _btnSaveContent.Enabled = canCreate;
    }

    private void ShowStatus(string message, bool isError)
    {
        _lblStatus.IsError = isError;
        _lblStatus.Text = message;
        _lblStatus.Visible = !string.IsNullOrWhiteSpace(message);
        if (!isError)
        {
            _btnRetry.Visible = false;
        }
        RequestLayout();
    }

    /// <summary>Một dòng trong danh sách gợi ý: hiện tiêu đề kèm mô tả ngắn.</summary>
    private sealed class SuggestionEntry
    {
        public SuggestionEntry(IdeaSuggestion suggestion) => Suggestion = suggestion;

        public IdeaSuggestion Suggestion { get; }

        public override string ToString() =>
            string.IsNullOrWhiteSpace(Suggestion.Description)
                ? Suggestion.Title
                : $"{Suggestion.Title} — {Suggestion.Description}";
    }
}
