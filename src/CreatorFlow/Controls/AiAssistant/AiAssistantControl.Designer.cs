#nullable enable
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Helpers;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls.AiAssistant;

partial class AiAssistantControl
{
    private const int CardHeaderHeight = 44;

    private readonly TextBox _txtTopic = new();
    private readonly BufferedCheckedListBox _clbPlatforms = new();
    private readonly TextBox _txtGoal = new();
    private readonly SettingsActionButton _btnSuggest = new();
    private readonly SettingsActionButton _btnRetry = new();
    private readonly StatusBanner _lblStatus = new();
    private readonly BufferedListBox _lstSuggestions = new();
    private readonly TextBox _txtTitle = new();
    private readonly TextBox _txtDescription = new();
    private readonly TextBox _txtTags = new();
    private readonly SettingsActionButton _btnSaveIdea = new();
    private readonly SettingsActionButton _btnSaveContent = new();

    private Label _titleLabel = null!, _subtitleLabel = null!;
    private Label _topicCaption = null!, _platformCaption = null!, _goalCaption = null!;
    private Label _suggestionCaption = null!, _editCaption = null!;
    private SettingsActionButton _closeButton = null!;
    private AiCard _inputCard = null!, _resultCard = null!;
    private InputSurface _topicSurface = null!, _platformSurface = null!, _goalSurface = null!;
    private InputSurface _suggestionSurface = null!, _titleSurface = null!, _descriptionSurface = null!, _tagsSurface = null!;
    private ActionRow _actions = null!;

    private int _platformHoverIndex = -1;
    private int _suggestionHoverIndex = -1;
    private bool arranging;
    private bool pendingLayout;
    private bool scrollSyncScheduled;
    private int layoutRetryBudget;

    private void InitializeComponent()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SuspendLayout();
        Dock = DockStyle.Fill;
        BackColor = UITheme.Neutral50;
        Font = UITheme.FontAuthBody;
        Padding = Padding.Empty;
        AutoScroll = true;
        DoubleBuffered = true;

        _titleLabel = new Label
        {
            Text = "Trợ lý AI",
            AutoSize = false,
            Font = UITheme.FontAuthTitle,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.Neutral50,
            UseMnemonic = false,
        };
        _subtitleLabel = new Label
        {
            Text = "Nhập chủ đề, nền tảng và mục tiêu để nhận gợi ý ý tưởng; chỉnh sửa trước khi lưu thành Idea hoặc Content.",
            AutoSize = false,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.Neutral50,
            UseMnemonic = false,
        };
        _closeButton = new SettingsActionButton
        {
            Name = "aiClose",
            AccessibleName = "Đóng",
            Text = "Đóng",
            Kind = SettingsButtonKind.Secondary,
            Height = 40,
            TabIndex = 0,
        };
        _closeButton.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);

        _txtTopic.Name = "aiTopic";
        _txtTopic.Font = UITheme.FontAuthBody;
        _txtTopic.PlaceholderText = "Ví dụ: mẹo học tiếng Anh cho người mới";
        _txtTopic.BorderStyle = BorderStyle.None;

        _clbPlatforms.Name = "aiPlatforms";
        _clbPlatforms.Font = UITheme.FontAuthBody;
        _clbPlatforms.BackColor = UITheme.White;
        _clbPlatforms.ForeColor = UITheme.AuthTextPrimary;
        _clbPlatforms.CheckOnClick = true;
        _clbPlatforms.IntegralHeight = false;
        _clbPlatforms.BorderStyle = BorderStyle.None;
        _clbPlatforms.DrawMode = DrawMode.OwnerDrawFixed;
        _clbPlatforms.DrawItem += DrawPlatformItem;
        _clbPlatforms.MouseMove += (_, e) => UpdatePlatformHover(e.Location);
        _clbPlatforms.MouseLeave += (_, _) => ClearPlatformHover();

        _txtGoal.Name = "aiGoal";
        _txtGoal.Font = UITheme.FontAuthBody;
        _txtGoal.Multiline = true;
        _txtGoal.ScrollBars = ScrollBars.Vertical;
        _txtGoal.PlaceholderText = "Ví dụ: tăng lượt theo dõi, giới thiệu sản phẩm mới…";
        _txtGoal.BorderStyle = BorderStyle.None;

        _lblStatus.Name = "aiStatus";
        _lblStatus.Font = UITheme.FontAuthBody;
        _lblStatus.Visible = false;

        _lstSuggestions.Name = "aiSuggestions";
        _lstSuggestions.Font = UITheme.FontAuthBody;
        _lstSuggestions.BackColor = UITheme.White;
        _lstSuggestions.ForeColor = UITheme.AuthTextPrimary;
        _lstSuggestions.BorderStyle = BorderStyle.None;
        _lstSuggestions.IntegralHeight = false;
        _lstSuggestions.DrawMode = DrawMode.OwnerDrawFixed;
        _lstSuggestions.SelectedIndexChanged += (_, _) => OnSuggestionSelected();
        _lstSuggestions.DrawItem += DrawSuggestionItem;
        _lstSuggestions.MouseMove += (_, e) => UpdateSuggestionHover(e.Location);
        _lstSuggestions.MouseLeave += (_, _) => ClearSuggestionHover();

        _txtTitle.Name = "aiTitle";
        _txtTitle.Font = UITheme.FontAuthBody;
        _txtTitle.PlaceholderText = "Tiêu đề";
        _txtTitle.BorderStyle = BorderStyle.None;

        _txtDescription.Name = "aiDescription";
        _txtDescription.Font = UITheme.FontAuthBody;
        _txtDescription.Multiline = true;
        _txtDescription.ScrollBars = ScrollBars.Vertical;
        _txtDescription.PlaceholderText = "Mô tả";
        _txtDescription.BorderStyle = BorderStyle.None;

        _txtTags.Name = "aiTags";
        _txtTags.Font = UITheme.FontAuthBody;
        _txtTags.PlaceholderText = "Tags, cách nhau bởi dấu phẩy (bỏ trống = dùng nền tảng đã chọn)";
        _txtTags.BorderStyle = BorderStyle.None;

        _topicCaption = CreateCaption("Chủ đề *");
        _platformCaption = CreateCaption("Nền tảng");
        _goalCaption = CreateCaption("Mục tiêu *");
        _suggestionCaption = CreateCaption("Gợi ý từ AI");
        _editCaption = new Label
        {
            Text = "Chỉnh sửa trước khi lưu",
            AutoSize = false,
            Font = UITheme.FontAuthBodySemibold,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.White,
            UseMnemonic = false,
        };

        _topicSurface = new InputSurface(_txtTopic);
        _platformSurface = new InputSurface(_clbPlatforms);
        _goalSurface = new InputSurface(_txtGoal);
        _suggestionSurface = new InputSurface(_lstSuggestions);
        _titleSurface = new InputSurface(_txtTitle);
        _descriptionSurface = new InputSurface(_txtDescription);
        _tagsSurface = new InputSurface(_txtTags);

        _btnSuggest.Text = "Gợi ý";
        _btnSuggest.Kind = SettingsButtonKind.Primary;
        _btnSuggest.ShowPlusIcon = true;
        _btnSuggest.Height = 40;
        _btnSuggest.Click += async (_, _) => await RunSuggestAsync();

        _btnRetry.Text = "Thử lại";
        _btnRetry.Kind = SettingsButtonKind.Secondary;
        _btnRetry.Height = 40;
        _btnRetry.Visible = false;
        _btnRetry.Click += async (_, _) => await RunSuggestAsync();

        _btnSaveIdea.Text = "Lưu thành Idea";
        _btnSaveIdea.Kind = SettingsButtonKind.Primary;
        _btnSaveIdea.Height = 40;
        _btnSaveIdea.Click += (_, _) => SaveSuggestion(convertToContent: false);

        _btnSaveContent.Text = "Lưu thành Content";
        _btnSaveContent.Kind = SettingsButtonKind.Secondary;
        _btnSaveContent.Height = 40;
        _btnSaveContent.Click += (_, _) => SaveSuggestion(convertToContent: true);

        _actions = new ActionRow(_btnSaveIdea, _btnSaveContent, _btnRetry);

        _inputCard = new AiCard("Thông tin gợi ý");
        _inputCard.Controls.AddRange([
            _topicCaption, _topicSurface,
            _platformCaption, _platformSurface,
            _goalCaption, _goalSurface,
            _btnSuggest, _lblStatus,
        ]);

        _resultCard = new AiCard("Gợi ý & chỉnh sửa");
        _resultCard.Controls.AddRange([
            _suggestionCaption, _suggestionSurface,
            _editCaption,
            _titleSurface, _descriptionSurface, _tagsSurface,
            _actions,
        ]);

        Controls.AddRange([_titleLabel, _subtitleLabel, _closeButton, _inputCard, _resultCard]);
        _closeButton.BringToFront();
        ResumeLayout(true);

        SizeChanged += (_, _) => RequestLayout();
        HandleCreated += (_, _) => RequestLayout();
        VisibleChanged += (_, _) => { if (Visible) RequestLayout(); };
        DpiChangedAfterParent += (_, _) => { UpdateScaledMetrics(); RequestLayout(); };
        _lblStatus.TextChanged += (_, _) => RequestLayout();
        _lblStatus.VisibleChanged += (_, _) => RequestLayout();
        _btnRetry.VisibleChanged += (_, _) => RequestLayout();
        UpdateScaledMetrics();
        RequestLayout();
    }

    private void UpdateScaledMetrics()
    {
        int platformItemH = S(30);
        if (_clbPlatforms.ItemHeight != platformItemH) _clbPlatforms.ItemHeight = platformItemH;
        int suggestionItemH = S(52);
        if (_lstSuggestions.ItemHeight != suggestionItemH) _lstSuggestions.ItemHeight = suggestionItemH;
    }

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

    private static Label CreateCaption(string text) => new()
    {
        Text = text,
        AutoSize = false,
        Font = UITheme.FontAuthLabel,
        ForeColor = UITheme.Neutral600,
        BackColor = UITheme.White,
        UseMnemonic = false,
    };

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
        try
        {
            pendingLayout = false;
            int marginX = S(32);
            int marginTop = S(14);
            int contentW = Math.Max(S(280), Math.Min(S(1440), ClientSize.Width - marginX * 2));
            int left = marginX + Math.Max(0, (ClientSize.Width - marginX * 2 - contentW) / 2);
            int scrollY = AutoScrollPosition.Y;
            int y = marginTop;

            int titleH = MeasureLine(_titleLabel.Text, _titleLabel.Font);
            int closeW = Math.Max(S(88), _closeButton.PreferredWidth);
            int closeH = S(40);
            int titleRowH = Math.Max(titleH, closeH);
            _closeButton.SetBounds(left + contentW - closeW, y + (titleRowH - closeH) / 2 + scrollY, closeW, closeH);
            _titleLabel.SetBounds(left, y + (titleRowH - titleH) / 2 + scrollY, Math.Max(1, contentW - closeW - S(12)), titleH);
            y += titleRowH + S(2);

            int subtitleH = Math.Max(S(18), MeasureWrapped(_subtitleLabel.Text, _subtitleLabel.Font, contentW));
            _subtitleLabel.SetBounds(left, y + scrollY, contentW, subtitleH);
            y += subtitleH + S(12);

            int availH = Math.Max(0, ClientSize.Height - y - S(28));
            int totalHeight;
            bool wide = contentW >= S(960);
            if (wide)
            {
                int gap = S(20);
                int leftW = Math.Clamp(contentW * 36 / 100, S(320), S(420));
                int rightW = Math.Max(S(320), contentW - gap - leftW);
                int leftNatural = InputCardNaturalHeight(leftW, S(140));
                int rightNatural = ResultCardNaturalHeight(rightW);
                int cardH = Math.Max(Math.Max(leftNatural, rightNatural), availH);
                _inputCard.SetBounds(left, y + scrollY, leftW, cardH);
                _resultCard.SetBounds(left + leftW + gap, y + scrollY, rightW, cardH);
                ArrangeInputCard(leftW, cardH, S(140));
                ArrangeResultCard(rightW, cardH);
                totalHeight = y + cardH + S(28);
            }
            else
            {
                int gap = S(16);
                int leftNatural = InputCardNaturalHeight(contentW, S(120));
                int rightNatural = ResultCardNaturalHeight(contentW);
                int leftH = leftNatural;
                int rightH = rightNatural;
                if (availH > leftH + gap + rightH)
                {
                    int extra = availH - leftH - gap - rightH;
                    leftH += extra / 2;
                    rightH += extra - extra / 2;
                }
                _inputCard.SetBounds(left, y + scrollY, contentW, leftH);
                ArrangeInputCard(contentW, leftH, S(120));
                int rightTop = y + leftH + gap;
                _resultCard.SetBounds(left, rightTop + scrollY, contentW, rightH);
                ArrangeResultCard(contentW, rightH);
                totalHeight = rightTop + rightH + S(28);
            }

            var target = new Size(0, totalHeight);
            if (AutoScrollMinSize != target)
            {
                AutoScrollMinSize = target;
                ScheduleScrollSync();
            }
        }
        finally
        {
            arranging = false;
            if (pendingLayout && !IsDisposed)
            {
                pendingLayout = false;
                if (IsHandleCreated) BeginInvoke(new Action(RequestLayout));
                else if (layoutRetryBudget++ < 8) RequestLayout();
                else layoutRetryBudget = 0;
            }
            else
            {
                layoutRetryBudget = 0;
            }
        }
    }

    private void ScheduleScrollSync()
    {
        if (scrollSyncScheduled || IsDisposed || !IsHandleCreated) return;
        scrollSyncScheduled = true;
        BeginInvoke(new Action(() =>
        {
            scrollSyncScheduled = false;
            if (IsDisposed) return;
            AdjustFormScrollbars(AutoScroll);
        }));
    }

    private int CaptionHeight() => Math.Max(S(16), MeasureLine("Chủ đề *", UITheme.FontAuthLabel));

    private int InputCardNaturalHeight(int width, int platformHeight)
    {
        int x = S(20);
        int innerW = Math.Max(1, width - x * 2);
        int capH = CaptionHeight();
        int height = S(CardHeaderHeight) + S(14)
            + capH + S(4) + S(40) + S(10)
            + capH + S(4) + platformHeight + S(10)
            + capH + S(4) + S(60)
            + S(10) + S(40)
            + S(20);
        if (_lblStatus.Visible) height += _lblStatus.MeasureHeight(innerW) + S(10);
        return height;
    }

    private int ResultCardNaturalHeight(int width)
    {
        int x = S(20);
        int innerW = Math.Max(1, width - x * 2);
        int capH = Math.Max(S(16), MeasureLine("Gợi ý từ AI", UITheme.FontAuthLabel));
        int editH = Math.Max(S(18), MeasureLine(_editCaption.Text, _editCaption.Font));
        int actionsH = _actions.MeasureRow(innerW);
        return S(CardHeaderHeight) + S(14)
            + capH + S(4)
            + S(110) + S(10)
            + editH + S(6)
            + S(40) + S(8)
            + S(120) + S(8)
            + S(40) + S(10)
            + actionsH
            + S(20);
    }

    private void ArrangeInputCard(int width, int height, int platformHeight)
    {
        int x = S(20);
        int innerW = Math.Max(1, width - x * 2);
        int y = S(CardHeaderHeight) + S(14);
        int capH = CaptionHeight();

        _topicCaption.SetBounds(x, y, innerW, capH);
        y += capH + S(4);
        _topicSurface.SetBounds(x, y, innerW, S(40));
        y += S(40) + S(10);

        _platformCaption.SetBounds(x, y, innerW, capH);
        y += capH + S(4);
        _platformSurface.SetBounds(x, y, innerW, platformHeight);
        y += platformHeight + S(10);

        _goalCaption.SetBounds(x, y, innerW, capH);
        y += capH + S(4);

        int bottom = height - S(20);
        if (_lblStatus.Visible)
        {
            int statusH = _lblStatus.MeasureHeight(innerW);
            _lblStatus.SetBounds(x, bottom - statusH, innerW, statusH);
            bottom -= statusH + S(10);
        }
        else
        {
            _lblStatus.SetBounds(x, bottom, innerW, 1);
        }

        int btnH = S(40);
        _btnSuggest.SetBounds(x, bottom - btnH, innerW, btnH);
        bottom -= btnH + S(10);

        int goalH = Math.Max(S(60), bottom - y);
        _goalSurface.SetBounds(x, y, innerW, goalH);
    }

    private void ArrangeResultCard(int width, int height)
    {
        int x = S(20);
        int innerW = Math.Max(1, width - x * 2);
        int y = S(CardHeaderHeight) + S(14);
        int capH = Math.Max(S(16), MeasureLine("Gợi ý từ AI", UITheme.FontAuthLabel));

        _suggestionCaption.SetBounds(x, y, innerW, capH);
        y += capH + S(4);

        int bottom = height - S(20);
        int actionsH = _actions.MeasureRow(innerW);
        int actionsTop = bottom - actionsH;
        _actions.SetBounds(x, actionsTop, innerW, actionsH);
        _actions.ArrangeRow(innerW);
        bottom = actionsTop - S(10);

        _tagsSurface.SetBounds(x, bottom - S(40), innerW, S(40));
        bottom -= S(40) + S(8);

        int editH = Math.Max(S(18), MeasureLine(_editCaption.Text, _editCaption.Font));
        int availableForListAndDesc = bottom - y - S(10) - editH - S(6) - S(40) - S(8);
        int listH = Math.Clamp(availableForListAndDesc * 30 / 100, S(110), S(180));
        const int minDesc = 100;
        int minDescH = S(minDesc);
        if (availableForListAndDesc - listH < minDescH)
            listH = Math.Max(S(60), availableForListAndDesc - minDescH);
        _suggestionSurface.SetBounds(x, y, innerW, Math.Max(1, listH));
        y += Math.Max(1, listH) + S(10);

        _editCaption.SetBounds(x, y, innerW, editH);
        y += editH + S(6);

        _titleSurface.SetBounds(x, y, innerW, S(40));
        y += S(40) + S(8);

        int descH = Math.Max(S(70), bottom - y);
        _descriptionSurface.SetBounds(x, y, innerW, descH);
    }

    private static int MeasureLine(string text, Font font) =>
        TextRenderer.MeasureText(text, font, Size.Empty,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Height + 2;

    private static int MeasureWrapped(string text, Font font, int width)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        return TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), 0),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
    }

    // ---------- Owner-draw cho danh sách nền tảng & gợi ý ----------

    private void UpdatePlatformHover(Point location)
    {
        int index = _clbPlatforms.IndexFromPoint(location);
        if (index == _platformHoverIndex) return;
        _platformHoverIndex = index;
        _clbPlatforms.Invalidate();
    }

    private void ClearPlatformHover()
    {
        if (_platformHoverIndex == -1) return;
        _platformHoverIndex = -1;
        _clbPlatforms.Invalidate();
    }

    private void DrawPlatformItem(object? sender, DrawItemEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var rect = e.Bounds;
        using (var bg = new SolidBrush(_clbPlatforms.BackColor))
            g.FillRectangle(bg, rect);
        if (e.Index < 0 || e.Index >= _clbPlatforms.Items.Count) return;

        bool enabled = _clbPlatforms.Enabled;
        if (enabled && e.Index == _platformHoverIndex)
        {
            var hoverRect = Rectangle.Inflate(rect, -S(2), -S(1));
            using var hoverPath = UITheme.CreateRoundedRectanglePath(hoverRect, S(6));
            using var hoverFill = new SolidBrush(UITheme.Neutral50);
            g.FillPath(hoverFill, hoverPath);
        }

        int box = S(16);
        int boxX = rect.X + S(10);
        int boxY = rect.Y + (rect.Height - box) / 2;
        var boxRect = new Rectangle(boxX, boxY, box, box);
        bool isChecked = _clbPlatforms.GetItemChecked(e.Index);
        using (var boxPath = UITheme.CreateRoundedRectanglePath(boxRect, S(4)))
        {
            if (isChecked)
            {
                using var fill = new SolidBrush(enabled ? UITheme.Black : UITheme.Neutral300);
                g.FillPath(fill, boxPath);
                using var checkPen = new Pen(UITheme.White, Math.Max(1.5f, S(2)));
                checkPen.StartCap = checkPen.EndCap = LineCap.Round;
                checkPen.LineJoin = LineJoin.Round;
                g.DrawLines(checkPen,
                [
                    new PointF(boxX + box * 0.24f, boxY + box * 0.52f),
                    new PointF(boxX + box * 0.43f, boxY + box * 0.70f),
                    new PointF(boxX + box * 0.76f, boxY + box * 0.31f),
                ]);
            }
            else
            {
                using var fill = new SolidBrush(UITheme.White);
                g.FillPath(fill, boxPath);
                using var border = new Pen(enabled ? UITheme.Neutral400 : UITheme.Neutral200, 1f);
                g.DrawPath(border, boxPath);
            }
        }

        int textX = boxX + box + S(8);
        var textRect = new Rectangle(textX, rect.Y, Math.Max(1, rect.Right - textX - S(8)), rect.Height);
        string text = _clbPlatforms.Items[e.Index]?.ToString() ?? string.Empty;
        TextRenderer.DrawText(g, text, UITheme.FontAuthBody, textRect,
            enabled ? UITheme.AuthTextPrimary : UITheme.Neutral400,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }

    private void UpdateSuggestionHover(Point location)
    {
        int index = _lstSuggestions.IndexFromPoint(location);
        if (index == _suggestionHoverIndex) return;
        _suggestionHoverIndex = index;
        _lstSuggestions.Invalidate();
    }

    private void ClearSuggestionHover()
    {
        if (_suggestionHoverIndex == -1) return;
        _suggestionHoverIndex = -1;
        _lstSuggestions.Invalidate();
    }

    private void DrawSuggestionItem(object? sender, DrawItemEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var rect = e.Bounds;
        using (var bg = new SolidBrush(_lstSuggestions.BackColor))
            g.FillRectangle(bg, rect);
        if (e.Index < 0 || e.Index >= _lstSuggestions.Items.Count) return;

        bool enabled = _lstSuggestions.Enabled;
        bool selected = e.Index == _lstSuggestions.SelectedIndex;
        bool hovered = enabled && e.Index == _suggestionHoverIndex;
        if (selected || hovered)
        {
            var fillRect = Rectangle.Inflate(rect, -S(2), -S(2));
            using var fillPath = UITheme.CreateRoundedRectanglePath(fillRect, S(6));
            using var fill = new SolidBrush(selected ? UITheme.Neutral100 : UITheme.Neutral50);
            g.FillPath(fill, fillPath);
            if (selected)
            {
                var barRect = new Rectangle(rect.X + S(2), rect.Y + S(10), S(3), Math.Max(1, rect.Height - S(20)));
                using var barPath = UITheme.CreateRoundedRectanglePath(barRect, S(2));
                using var bar = new SolidBrush(enabled ? UITheme.Black : UITheme.Neutral300);
                g.FillPath(bar, barPath);
            }
        }

        string title;
        string description;
        if (_lstSuggestions.Items[e.Index] is SuggestionEntry entry)
        {
            title = entry.Suggestion.Title;
            description = entry.Suggestion.Description;
        }
        else
        {
            title = _lstSuggestions.Items[e.Index]?.ToString() ?? string.Empty;
            description = string.Empty;
        }

        int textX = rect.X + S(14);
        int textW = Math.Max(1, rect.Right - textX - S(10));
        Color titleColor = enabled ? UITheme.AuthTextPrimary : UITheme.Neutral400;
        Color descColor = enabled ? UITheme.Neutral600 : UITheme.Neutral400;
        if (string.IsNullOrWhiteSpace(description))
        {
            var oneLine = new Rectangle(textX, rect.Y, textW, rect.Height);
            TextRenderer.DrawText(g, title, UITheme.FontAuthBodySemibold, oneLine, titleColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
        else
        {
            int lineH = Math.Max(S(18), MeasureLine(title, UITheme.FontAuthBodySemibold));
            int top = rect.Y + S(6);
            var titleRect = new Rectangle(textX, top, textW, lineH);
            TextRenderer.DrawText(g, title, UITheme.FontAuthBodySemibold, titleRect, titleColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            var descRect = new Rectangle(textX, top + lineH + S(1), textW,
                Math.Max(1, rect.Bottom - (top + lineH + S(1)) - S(4)));
            TextRenderer.DrawText(g, description, UITheme.FontAuthBody, descRect, descColor,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }

    // ---------- Thành phần UI private ----------

    private sealed class BufferedCheckedListBox : CheckedListBox
    {
        public BufferedCheckedListBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }
    }

    private sealed class BufferedListBox : ListBox
    {
        public BufferedListBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }
    }

    private sealed class AiCard : Panel
    {
        private readonly string title;

        public AiCard(string title)
        {
            this.title = title;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.Neutral50);

            int radius = S(12);
            int headerH = S(CardHeaderHeight);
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

            TextRenderer.DrawText(g, title, UITheme.FontAuthBodySemibold,
                new Rectangle(S(20), 0, Math.Max(1, Width - S(40)), headerH),
                UITheme.AuthTextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    private sealed class InputSurface : Panel
    {
        private readonly Control child;
        private bool hovered;
        private bool hasError;
        private Color currentBorder = UITheme.Neutral300;
        private Color targetBorder = UITheme.Neutral300;

        public InputSurface(Control child)
        {
            this.child = child;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            Margin = Padding.Empty;
            UpdatePadding();

            child.Dock = DockStyle.Fill;
            child.Margin = Padding.Empty;
            child.Enter += (_, _) => { hovered = false; TransitionVisual(true); };
            child.Leave += (_, _) => { hovered = false; TransitionVisual(true); };
            child.EnabledChanged += (_, _) => SyncVisual();
            child.MouseEnter += (_, _) => SetHover(true);
            child.MouseLeave += (_, _) => CheckHoverLeave();
            MouseEnter += (_, _) => SetHover(true);
            MouseLeave += (_, _) => CheckHoverLeave();
            Click += (_, _) => { if (child.Enabled && child.CanFocus) child.Focus(); };
            DpiChangedAfterParent += (_, _) => { UpdatePadding(); Invalidate(); };
            Controls.Add(child);
            SyncVisual();
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        private bool HasFocus => child.Enabled && child.Focused;

        public void SetError(bool value)
        {
            if (hasError == value) return;
            hasError = value;
            TransitionVisual(false);
        }

        private void UpdatePadding()
        {
            bool multiline = child is TextBox { Multiline: true };
            bool list = child is ListBox;
            Padding next = list
                ? new Padding(S(4), S(6), S(4), S(6))
                : multiline
                    ? new Padding(S(12), S(10), S(6), S(10))
                    : new Padding(S(12), S(7), S(12), S(7));
            if (Padding != next) Padding = next;
        }

        private void CheckHoverLeave()
        {
            if (IsDisposed) return;
            bool inside = IsHandleCreated && ClientRectangle.Contains(PointToClient(Cursor.Position));
            if (!inside) SetHover(false);
        }

        private void SetHover(bool value)
        {
            if (hovered == value) return;
            hovered = value;
            TransitionVisual(true);
        }

        public void SyncVisual()
        {
            Color bg = child.Enabled ? UITheme.White : UITheme.Neutral100;
            Color fg = child.Enabled ? UITheme.AuthTextPrimary : UITheme.Neutral400;
            if (BackColor != bg) BackColor = bg;
            if (child.BackColor != bg) child.BackColor = bg;
            if (child.ForeColor != fg) child.ForeColor = fg;
            child.Invalidate();
            TransitionVisual(false);
        }

        private Color ResolveBorder()
        {
            if (hasError) return UITheme.Danger;
            if (!child.Enabled) return UITheme.Neutral200;
            if (HasFocus) return UITheme.Neutral900;
            if (hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        private void TransitionVisual(bool animate)
        {
            Color next = ResolveBorder();
            if (next.ToArgb() == targetBorder.ToArgb())
            {
                Invalidate();
                return;
            }
            Color from = currentBorder;
            targetBorder = next;
            if (!animate || !IsHandleCreated)
            {
                currentBorder = targetBorder;
                Invalidate();
                return;
            }
            UiTheme.AnimateColor(this, from, next, c =>
            {
                currentBorder = c;
                Invalidate();
            }, 120);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Parent?.BackColor ?? UITheme.White);

            float scale = DeviceDpi / 96f;
            float strokeWidth = !hasError && HasFocus ? 1.5f : 1f;
            float stroke = Math.Max(1f, strokeWidth * scale);
            int inset = strokeWidth > 1f ? 2 : 1;
            int radius = Math.Max(1, S(8));
            var rect = new Rectangle(inset, inset,
                Math.Max(1, Width - inset * 2 - 1), Math.Max(1, Height - inset * 2 - 1));
            using GraphicsPath path = UITheme.CreateRoundedRectanglePath(rect, radius);
            using (var fill = new SolidBrush(BackColor)) g.FillPath(fill, path);
            using (var pen = new Pen(hasError ? UITheme.Danger : currentBorder, stroke)) g.DrawPath(pen, path);
        }
    }

    private sealed class StatusBanner : Label
    {
        private bool isError;

        public StatusBanner()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            AutoSize = false;
            BackColor = UITheme.White;
            Font = UITheme.FontAuthBody;
            UseMnemonic = false;
            TabStop = false;
        }

        public bool IsError
        {
            get => isError;
            set
            {
                if (isError == value) return;
                isError = value;
                Invalidate();
            }
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        public int MeasureHeight(int width)
        {
            if (string.IsNullOrWhiteSpace(Text)) return 0;
            int textW = Math.Max(S(40), width - S(28));
            int textH = TextRenderer.MeasureText(Text, Font, new Size(textW, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            return Math.Max(S(40), textH + S(20));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.White);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UITheme.CreateRoundedRectanglePath(rect, S(8)))
            using (var fill = new SolidBrush(isError ? UITheme.AuthBannerErrorBg : UITheme.White))
            using (var pen = new Pen(isError ? UITheme.AuthBannerErrorBorder : UITheme.Neutral200, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(S(14), 0, Math.Max(1, Width - S(28)), Height),
                isError ? UITheme.Danger : UITheme.Neutral600,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    private sealed class ActionRow : Panel
    {
        private readonly SettingsActionButton[] buttons;

        public ActionRow(params SettingsActionButton[] buttons)
        {
            this.buttons = buttons;
            BackColor = UITheme.White;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
            Controls.AddRange(buttons);
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        private List<SettingsActionButton> VisibleButtons() =>
            buttons.Where(b => b.Visible).ToList();

        public int MeasureRow(int width)
        {
            var visible = VisibleButtons();
            if (visible.Count == 0) return 0;
            int btnH = S(40);
            int gap = S(8);
            int total = visible.Sum(b => Math.Max(S(88), b.PreferredWidth)) + gap * (visible.Count - 1);
            return total <= width ? btnH : visible.Count * (btnH + gap) - gap;
        }

        public void ArrangeRow(int width)
        {
            var visible = VisibleButtons();
            if (visible.Count == 0) return;
            int btnH = S(40);
            int gap = S(8);
            var widths = visible.Select(b => Math.Max(S(88), b.PreferredWidth)).ToArray();
            int total = widths.Sum() + gap * (visible.Count - 1);
            if (total <= width)
            {
                int bx = Math.Max(0, width - total);
                for (int i = 0; i < visible.Count; i++)
                {
                    visible[i].SetBounds(bx, 0, widths[i], btnH);
                    bx += widths[i] + gap;
                }
                return;
            }

            int y = 0;
            foreach (SettingsActionButton button in visible)
            {
                int w = Math.Min(width, Math.Max(S(88), button.PreferredWidth));
                button.SetBounds(width - w, y, w, btnH);
                y += btnH + gap;
            }
        }
    }

    private static GraphicsPath CreateTopRoundedPath(Rectangle bounds, int radius)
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
}
