using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services;
using CreatorFlow.Services.AI;
using CreatorFlow.Services.Backends;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Khu vực nhập/chỉnh sửa kịch bản (tab Script của Content Detail). Toàn bộ nghiệp vụ nằm ở <see cref="ScriptService"/>;
/// control chỉ hiển thị, theo dõi thay đổi chưa lưu và gọi service.
///   - Lưu riêng bằng nút "Lưu kịch bản" / Ctrl+S, độc lập với nút "Lưu thay đổi" của drawer.
///   - Chỉ đọc (kèm lý do) khi User không có quyền sửa hoặc Content đã Published/Archived.
///   - SCRUM-58: "Trợ lý AI" sinh/gợi ý Outline hoặc Script từ thông tin Content. Kết quả chỉ nằm ở vùng
///     xem trước (không tự ghi đè kịch bản); người dùng bấm "Chèn vào cuối"/"Thay thế toàn bộ" (có xác nhận)
///     rồi mới "Lưu kịch bản". AI không tự lưu.
/// </summary>
public class ScriptEditorControl : UserControl
{
    private readonly TextBox _txtScript;
    private readonly Label _lblNotice;
    private readonly Label _lblStats;
    private readonly ProjectActionButton _btnSave;
    private readonly ProjectActionButton _btnAi;

    // SCRUM-58: vùng trợ lý AI (xem trước + chèn/thay thế). Gán trong BuildAiPanel() nên không readonly.
    private Panel _pnlAi = null!;
    private ComboBox _cboAiType = null!;
    private TextBox _txtAiInstruction = null!;
    private ProjectActionButton _btnAiGenerate = null!;
    private Label _lblAiStatus = null!;
    private TextBox _txtAiPreview = null!;
    private ProjectActionButton _btnAiAppend = null!;
    private ProjectActionButton _btnAiReplace = null!;

    private ScriptService? _service;
    private IContentDetailBackend? _backend; // chế độ API: mở/lưu script qua CreatorFlow.Api
    private ScriptDocument? _document;
    private long _userId;
    private bool _loading;
    private bool _dirty;
    private bool _aiBusy;
    private bool _aiContentApplied; // kịch bản có nội dung do AI đưa vào (để xác nhận khi lưu)
    private CancellationTokenSource? _aiCancellation;
    private int _documentGeneration;

    /// <summary>Phát sinh sau khi lưu thành công, kèm nội dung script đã chuẩn hóa vừa lưu.</summary>
    public event EventHandler<string>? ScriptSaved;

    /// <summary>true nếu trong ô đang có thay đổi chưa lưu.</summary>
    public bool IsDirty => _dirty;

    public ScriptEditorControl()
    {
        BackColor = UITheme.White;

        _txtScript = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.White,
            BorderStyle = BorderStyle.None,
            AcceptsReturn = true,
            WordWrap = true,
            // TextBox mặc định chỉ nhận 32.767 ký tự và sẽ cắt âm thầm khi dán script dài.
            // Nới rộng gấp đôi giới hạn nghiệp vụ vì mỗi dấu xuống dòng của TextBox chiếm 2 ký tự (\r\n);
            // giới hạn thật do ScriptService kiểm tra và báo lỗi rõ ràng.
            MaxLength = ScriptService.MaxScriptLength * 2,
            PlaceholderText = Ui.T("ScriptHook03sBodyCallTo"),
            ReadOnly = true,
        };
        var scriptCard = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            Radius = 10,
            FillColor = UITheme.White,
            BorderColor = UITheme.Neutral300,
            Padding = new Padding(12, 10, 12, 10),
        };
        scriptCard.Controls.Add(_txtScript);
        _txtScript.Enter += (_, _) => { scriptCard.BorderColor = UITheme.Neutral900; scriptCard.BorderWidth = 1.5f; scriptCard.Invalidate(); };
        _txtScript.Leave += (_, _) => { scriptCard.BorderColor = UITheme.Neutral300; scriptCard.BorderWidth = 1f; scriptCard.Invalidate(); };
        _txtScript.TextChanged += (_, _) => OnScriptTextChanged();
        _txtScript.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.S)
            {
                e.SuppressKeyPress = true;
                SaveScript();
            }
        };

        _lblNotice = new Label
        {
            Dock = DockStyle.Top,
            Height = 30,
            Padding = new Padding(10, 0, 10, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UITheme.FontAuthError,
            BackColor = UITheme.Neutral100,
            ForeColor = UITheme.AuthTextSecondary,
            Visible = false,
        };

        _lblStats = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UITheme.FontAuthError,
            ForeColor = UITheme.AuthTextSecondary,
        };

        _btnAi = new ProjectActionButton
        {
            Text = Ui.T("AIAssistant"),
            Style = RoundButtonStyle.Secondary,
            Font = UITheme.FontAuthBodySemibold,
            Size = new Size(124, 38),
            Margin = new Padding(8, 0, 0, 0),
            Enabled = false,
        };
        _btnAi.Click += (_, _) => ToggleAiPanel();

        _btnSave = new ProjectActionButton
        {
            Text = Ui.T("SaveScript"),
            Style = RoundButtonStyle.Primary,
            Font = UITheme.FontAuthBodySemibold,
            Size = new Size(134, 38),
            Margin = new Padding(8, 0, 0, 0),
            Enabled = false,
            Visible = false,
        };
        _btnSave.Click += (_, _) => SaveScript();

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = UITheme.White,
            Padding = new Padding(0, 8, 0, 8),
        };
        buttons.Controls.Add(_btnAi);
        buttons.Controls.Add(_btnSave);

        var bottomBar = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = UITheme.White };
        bottomBar.Controls.Add(_lblStats);
        bottomBar.Controls.Add(buttons);

        BuildAiPanel();

        // Control Fill thêm đầu tiên để các thanh dock Top/Bottom được chia chỗ trước.
        Controls.Add(scriptCard);
        Controls.Add(_lblNotice);
        Controls.Add(_pnlAi);
        Controls.Add(bottomBar);

        var versions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        versions.Controls.Add(new Label { Text = Ui.T("WorkingCopy"), AutoSize = true, Margin = new Padding(0, 8, 12, 4) });
        var original = new ProjectActionButton { Text = Ui.T("Original"), Size = new Size(248, 34), Style = RoundButtonStyle.Secondary };
        Ui.Observe(this, () =>
        {
            original.Text = Ui.T("Original");
            versions.Controls[0].Text = Ui.T("WorkingCopy");
            _btnSave.Text = Ui.T("SaveScript");
            _btnAi.Text = Ui.T("AIAssistant");
            _txtAiPreview.PlaceholderText = Ui.T("DraftHint");
            _txtScript.PlaceholderText = Ui.T("ScriptHook03sBodyCallTo");
        });
        original.Click += (_, _) => ShowOriginal();
        versions.Controls.Add(original);
        Controls.Add(versions);
    }

    private void ShowOriginal()
    {
        if (_document?.OriginalText is not string text)
        {
            MessageBox.Show(this, Ui.T("NoOriginal"), Ui.T("Original"));
            return;
        }
        using var viewer = new Form
        {
            Text = Ui.T("Original") + " • " + _document.CapturedAt?.ToString("g"),
            StartPosition = FormStartPosition.CenterParent, Size = new Size(720, 520),
            Padding = new Padding(16), BackColor = UITheme.White, ShowInTaskbar = false
        };
        viewer.Controls.Add(new TextBox
        {
            Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, Font = _txtScript.Font,
            BackColor = UITheme.White, ScrollBars = ScrollBars.Vertical,
            Text = text.ReplaceLineEndings(), PlaceholderText = text.Length == 0 ? Ui.T("EmptyOriginal") : string.Empty
        });
        viewer.ShowDialog(this);
    }

    /// <summary>Dựng vùng xem trước của trợ lý AI.</summary>
    private void BuildAiPanel()
    {
        _pnlAi = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 250,
            Visible = false,
            BackColor = UITheme.Neutral100,
            Padding = new Padding(10, 6, 10, 10),
        };

        _txtAiPreview = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Segoe UI", 10F),
            BorderStyle = BorderStyle.FixedSingle,
            AcceptsReturn = true,
            WordWrap = true,
        };
        _txtAiPreview.PlaceholderText = Ui.T("DraftHint");
        _txtAiPreview.TextChanged += (_, _) => UpdateState();

        var aiActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 180,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = UITheme.Neutral100,
            Padding = new Padding(8, 0, 0, 0),
        };

        _btnAiAppend = new ProjectActionButton
        {
            Text = Ui.T("Append"),
            Style = RoundButtonStyle.Secondary,
            Font = UITheme.FontAuthBodySemibold,
            Size = new Size(160, 34),
            Margin = new Padding(0, 0, 0, 8),
            Enabled = false,
        };
        _btnAiAppend.Click += (_, _) => ApplyAiText(replace: false);

        _btnAiReplace = new ProjectActionButton
        {
            Text = Ui.T("ReplaceAll"),
            Style = RoundButtonStyle.Secondary,
            Font = UITheme.FontAuthBodySemibold,
            Size = new Size(160, 34),
            Margin = new Padding(0, 0, 0, 8),
            Enabled = false,
        };
        _btnAiReplace.Click += (_, _) => ApplyAiText(replace: true);

        var btnClose = new ProjectActionButton
        {
            Text = Ui.T("Close"),
            Style = RoundButtonStyle.Secondary,
            Font = UITheme.FontAuthBodySemibold,
            Size = new Size(160, 34),
            Margin = new Padding(0, 0, 0, 0),
        };
        btnClose.Click += (_, _) => _pnlAi.Visible = false;

        aiActions.Controls.Add(_btnAiAppend);
        aiActions.Controls.Add(_btnAiReplace);
        aiActions.Controls.Add(btnClose);

        _lblAiStatus = new Label
        {
            Dock = DockStyle.Top,
            Height = 26,
            Padding = new Padding(2, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UITheme.FontAuthError,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.Neutral100,
        };

        // Dùng TableLayoutPanel để ô nhập AI tự co giãn theo chiều rộng, không bao giờ cắt nút "Gợi ý"
        var aiHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = UITheme.Neutral100,
            Padding = new Padding(0, 4, 0, 4),
            Margin = Padding.Empty,
        };
        aiHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        aiHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 146F));
        aiHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        aiHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92F));
        aiHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblType = new Label
        {
            Text = Ui.T("Generate"),
            AutoSize = true,
            Font = UITheme.FontAuthLabel,
            ForeColor = UITheme.Neutral600,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 8, 0),
        };

        _cboAiType = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            Font = UITheme.FontAuthBody,
            BackColor = UITheme.White,
            ForeColor = UITheme.AuthTextPrimary,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 26,
            Margin = new Padding(0, 4, 10, 0),
        };
        _cboAiType.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool isComboEdit = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
            Color bg = (!isComboEdit && isSelected) ? UITheme.Neutral100 : UITheme.White;
            using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, e.Bounds);
            string text = _cboAiType.GetItemText(_cboAiType.Items[e.Index]) ?? string.Empty;
            var textRect = new Rectangle(e.Bounds.X + (isComboEdit ? 4 : 10), e.Bounds.Y, Math.Max(0, e.Bounds.Width - 14), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text, UITheme.FontAuthBody, textRect, UITheme.AuthTextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };
        _cboAiType.Items.AddRange([Ui.T("Outline"), Ui.T("Script2")]);
        _cboAiType.SelectedIndex = 0;

        _txtAiInstruction = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = UITheme.FontAuthBody,
            PlaceholderText = Ui.T("ExtraInstructionsForAIOptional2"),
            Margin = new Padding(0, 4, 10, 0),
        };

        _btnAiGenerate = new ProjectActionButton
        {
            Text = Ui.T("Suggest"),
            Style = RoundButtonStyle.Primary,
            Font = UITheme.FontAuthBodySemibold,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 1, 0, 1),
        };
        _btnAiGenerate.Click += async (_, _) => await GenerateAiAsync();

        aiHeader.Controls.Add(lblType, 0, 0);
        aiHeader.Controls.Add(_cboAiType, 1, 0);
        aiHeader.Controls.Add(_txtAiInstruction, 2, 0);
        aiHeader.Controls.Add(_btnAiGenerate, 3, 0);

        // Thứ tự add quyết định thứ tự dock (add sau dock trước): header trên, status dưới, actions phải, preview phần còn lại.
        _pnlAi.Controls.Add(_txtAiPreview);
        _pnlAi.Controls.Add(aiActions);
        var draftLabel = new Label { Dock = DockStyle.Top, AutoSize = true };
        _pnlAi.Controls.Add(draftLabel);
        Ui.Observe(_pnlAi, () =>
        {
            draftLabel.Text = Ui.T("AiDraft");
            _btnAiAppend.Text = Ui.T("Append");
            _btnAiReplace.Text = Ui.T("ReplaceAll");
            btnClose.Text = Ui.T("Close");
            lblType.Text = Ui.T("Generate");
            _txtAiInstruction.PlaceholderText = Ui.T("ExtraInstructionsForAIOptional2");
            _btnAiGenerate.Text = Ui.T("Suggest");
            _cboAiType.Items[0] = Ui.T("Outline");
            _cboAiType.Items[1] = Ui.T("Script2");
        });
        _pnlAi.Controls.Add(_lblAiStatus);
        _pnlAi.Controls.Add(aiHeader);
    }

    public void Initialize(ScriptService service, IContentDetailBackend? backend = null)
    {
        _service = service;
        _backend = backend;
    }

    // ---------- API công khai ----------

    /// <summary>Nạp script của Content. Lỗi (không phải thành viên, không tìm thấy, lỗi DB) hiện ngay trên control và khóa ô nhập.</summary>
    public void LoadScript(long contentId, long userId)
    {
        if (_service == null)
            throw new InvalidOperationException("Phải gọi Initialize() trước khi LoadScript().");

        _userId = userId;
        try
        {
            ApplyDocument(_backend != null ? _backend.OpenScript(contentId) : _service.Open(contentId, userId));
        }
        catch (Exception ex) when (ex is UnauthorizedWorkflowActionException or InvalidOperationException
                                       or ContentValidationException
                                       or TimeoutException)
        {
            _document = null;
            SetText(string.Empty);
            _dirty = false;
            SetNotice(ex is TimeoutException
                ? Ui.T("CouldNotLoadTheScriptCheckYour")
                : Ui.Error(ex), UITheme.Danger);
            UpdateState();
        }
    }

    /// <summary>Xóa nội dung và bỏ trạng thái "chưa lưu" (gọi khi drawer đóng).</summary>
    public void Reset()
    {
        _documentGeneration++;
        _aiCancellation?.Cancel();
        _document = null;
        SetText(string.Empty);
        _dirty = false;
        _aiContentApplied = false;
        _pnlAi.Visible = false;
        _txtAiPreview.Text = string.Empty;
        SetAiStatus(string.Empty, UITheme.Neutral600);
        SetNotice(null, UITheme.Neutral700);
        UpdateState();
    }

    // ---------- Nội bộ ----------

    private void ApplyDocument(ScriptDocument document)
    {
        _documentGeneration++;
        _aiCancellation?.Cancel();
        _txtAiPreview.Clear();
        SetAiStatus(string.Empty, UITheme.Neutral600);
        _document = document;
        SetText(document.Text);
        _dirty = false;
        _aiContentApplied = false;
        SetNotice(document.CanEdit ? null : document.Access.ReadOnlyReason, UITheme.Neutral700);
        UpdateState();
    }

    private void SetText(string normalizedText)
    {
        _loading = true;
        try
        {
            // TextBox cần "\r\n" để xuống dòng; script lưu bằng "\n".
            _txtScript.Text = normalizedText.Replace("\n", Environment.NewLine);
            _txtScript.SelectionStart = 0;
            _txtScript.SelectionLength = 0;
        }
        finally
        {
            _loading = false;
        }
    }

    private void OnScriptTextChanged()
    {
        if (_loading || _document == null)
            return;

        _dirty = true;
        if (_lblNotice.ForeColor == UITheme.Success)
            SetNotice(null, UITheme.Neutral700); // bỏ dòng "Đã lưu" cũ khi bắt đầu sửa tiếp
        UpdateState();
    }

    private void SaveScript()
    {
        if (_service == null || _document == null || !_document.CanEdit || !_dirty)
            return;

        // AC2: nội dung do AI đưa vào phải được người dùng xác nhận trước khi lưu.
        if (_aiContentApplied)
        {
            var confirm = MessageBox.Show(this,
                Ui.T("ThisScriptIncludesAISuggestionsSaveIt"),
                Ui.T("ConfirmScriptSave"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes)
                return;
        }

        try
        {
            ScriptDocument saved = _backend != null
                ? _backend.SaveScript(_document.ContentId, _txtScript.Text, _document.Version)
                : _service.Save(_document.ContentId, _txtScript.Text, _document.Version, _userId);
            ApplyDocument(saved);
            SetNotice(Ui.T("ScriptSaved"), UITheme.Success);
            ScriptSaved?.Invoke(this, saved.Text);
        }
        catch (ScriptConflictException)
        {
            var answer = MessageBox.Show(this,
                Ui.T("ReloadScript"),
                Ui.T("ScriptConflict"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer == DialogResult.Yes)
                LoadScript(_document.ContentId, _userId);
        }
        catch (ContentValidationException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CannotSaveScript"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("PermissionDenied"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(this, Ui.Error(ex), Ui.T("CannotSaveScript"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex) when (ex is TimeoutException)
        {
            MessageBox.Show(this, Ui.T("CouldNotSaveScriptCheckYourConnection"),
                Ui.T("ConnectionError"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ---------- Trợ lý AI (SCRUM-58) ----------

    private void ToggleAiPanel()
    {
        if (_pnlAi.Visible)
        {
            _pnlAi.Visible = false;
            return;
        }

        _pnlAi.Visible = true;
        if (_cboAiType.SelectedIndex < 0)
            _cboAiType.SelectedIndex = 0;
        _txtAiInstruction.Focus();
    }

    /// <summary>Loại yêu cầu AI theo lựa chọn trên UI (mặc định Outline).</summary>
    private AiRequestType SelectedAiType =>
        _cboAiType.SelectedIndex == 1 ? AiRequestType.Script : AiRequestType.Outline;

    private async Task GenerateAiAsync()
    {
        if (_service == null || _document == null || _aiBusy)
            return;

        if (_dirty)
        {
            MessageBox.Show(this, Ui.T("SaveFirstAIUsesYourSavedScript"),
                Ui.T("AIAssistant"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _aiCancellation?.Dispose();
        _aiCancellation = new CancellationTokenSource();
        int generation = _documentGeneration;
        _aiBusy = true;
        UpdateState();
        SetAiStatus(Ui.T("GeneratingSuggestions"), UITheme.Neutral600);

        try
        {
            // Bản Script đã lưu và ngữ cảnh Content được đọc qua API trước khi gọi AI.
            var response = await _service.SendToAiAsync(_document.ContentId, _userId,
                SelectedAiType, _txtAiInstruction.Text, _aiCancellation.Token);
            if (IsDisposed || generation != _documentGeneration)
                return;

            if (response.Succeeded)
            {
                _txtAiPreview.Text = (response.Text ?? string.Empty).Replace("\n", Environment.NewLine);
                _btnAiGenerate.Text = Ui.T("Suggest");
                SetAiStatus(Ui.T("ReviewOrEditTheDraftBeforeAdding"), UITheme.Success);
            }
            else
            {
                _btnAiGenerate.Text = Ui.T("Retry");
                SetAiStatus(response.ErrorMessage ?? Ui.T("NoAISuggestionsReceived"), UITheme.Danger);
            }
        }
        catch (OperationCanceledException)
        {
            // Control đã bị đóng: bỏ qua kết quả.
        }
        catch (ContentValidationException ex)
        {
            if (!IsDisposed && generation == _documentGeneration)
            {
                _btnAiGenerate.Text = Ui.T("Retry");
                SetAiStatus(Ui.Error(ex), UITheme.Danger);
            }
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            if (!IsDisposed && generation == _documentGeneration)
            {
                _btnAiGenerate.Text = Ui.T("Retry");
                SetAiStatus(Ui.Error(ex), UITheme.Danger);
            }
        }
        finally
        {
            _aiBusy = false;
            if (!IsDisposed)
                UpdateState();
        }
    }

    /// <summary>
    /// Đưa kết quả AI vào ô kịch bản khi người dùng bấm nút. AC1: không bao giờ tự ghi đè;
    /// "thay thế toàn bộ" phải qua hộp xác nhận khi kịch bản đang có nội dung.
    /// </summary>
    private void ApplyAiText(bool replace)
    {
        if (_document == null || !_document.CanEdit)
            return;

        string addition = _txtAiPreview.Text;
        if (ScriptTextAnalyzer.Normalize(addition).Length == 0)
        {
            MessageBox.Show(this, Ui.T("NoAIContentToInsert"),
                Ui.T("AIAssistant"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (replace && ScriptTextAnalyzer.Normalize(_txtScript.Text).Length > 0)
        {
            var confirm = MessageBox.Show(this,
                Ui.T("ReplaceTheEntireScriptWithThisDraft"),
                Ui.T("ReplaceScript"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes)
                return;
        }

        string combined = replace
            ? ScriptAiApply.Replace(addition)
            : ScriptAiApply.Append(_txtScript.Text, addition);

        SetText(combined);
        _dirty = true;
        _aiContentApplied = true;
        SetNotice(replace ? Ui.T("ScriptReplacedWithAIDraftUnsaved") : Ui.T("AIDraftInsertedUnsaved"),
            UITheme.Neutral700);
        UpdateState();
    }

    private void SetAiStatus(string? text, Color color)
    {
        _lblAiStatus.Text = text ?? string.Empty;
        _lblAiStatus.ForeColor = color;
    }

    private void SetNotice(string? text, Color color)
    {
        _lblNotice.Text = text ?? string.Empty;
        _lblNotice.ForeColor = color;
        _lblNotice.Visible = !string.IsNullOrEmpty(text);
    }

    private void UpdateState()
    {
        bool loaded = _document != null;
        bool canEdit = loaded && _document!.CanEdit;

        _txtScript.ReadOnly = !canEdit;
        _btnSave.Visible = canEdit;
        _btnSave.Enabled = canEdit && _dirty;
        _btnAi.Enabled = loaded;
        _btnAiGenerate.Enabled = loaded && !_aiBusy;

        bool hasPreview = ScriptTextAnalyzer.Normalize(_txtAiPreview.Text).Length > 0;
        _btnAiAppend.Enabled = canEdit && hasPreview && !_aiBusy;
        _btnAiReplace.Enabled = canEdit && hasPreview && !_aiBusy;

        ScriptStatistics stats = ScriptTextAnalyzer.Analyze(_txtScript.Text);
        bool overLimit = stats.Characters > ScriptService.MaxScriptLength;
        _lblStats.ForeColor = overLimit ? UITheme.Danger : UITheme.Neutral600;
        _lblStats.Text = (stats.Words == 1
            ? string.Format(Ui.T("OneWord"), stats.Characters, ScriptService.MaxScriptLength)
            : string.Format(Ui.T("ScriptEditorControl_WordsNCharactersNN"), stats.Words, stats.Characters, ScriptService.MaxScriptLength)) +
                         $"~{FormatDuration(stats.EstimatedSpeakingSeconds)}" +
                         (_dirty ? Ui.T("Unsaved") : string.Empty);
    }

    private static string FormatDuration(int seconds) =>
        seconds < 60 ? string.Format(Ui.T("ScriptEditorControl_Sec"), seconds) : string.Format(Ui.T("ScriptEditorControl_MinSec"), seconds / 60, seconds % 60);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _aiCancellation?.Cancel();
            _aiCancellation?.Dispose();
        }
        base.Dispose(disposing);
    }
}
