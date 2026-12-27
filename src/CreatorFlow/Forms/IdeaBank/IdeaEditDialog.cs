using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Controls;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Helpers;
using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.IdeaBank;

/// <summary>
/// Dialog thêm / sửa một Idea. Giao diện nằm trong IdeaEditDialog.Designer.cs,
/// file này chỉ nạp dữ liệu, báo lỗi nhập ngay trong dialog (dùng chung quy tắc với IdeaService) và đóng gói IdeaDraft.
/// Phần ApplyMonochromeEditorialLayout chỉ dựng lại bố cục/hiển thị cho đồng bộ CreateContentDialog, không đổi nghiệp vụ.
/// </summary>
public partial class IdeaEditDialog : Form
{
    /// <summary>Kết quả nhập, đọc sau khi ShowDialog() trả về DialogResult.OK.</summary>
    public IdeaDraft Draft { get; private set; } = new();

    private RoundedFieldBox? _titleBox;
    private readonly List<TagPillToggle> _tagChips = new();

    /// <summary>Constructor không tham số CHỈ để Visual Studio Designer mở được form.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public IdeaEditDialog()
    {
        InitializeComponent();
    }

    /// <param name="projectTags">Các tag đã có trong Project (hiện làm gợi ý).</param>
    /// <param name="existing">Idea đang sửa; null = thêm mới.</param>
    public IdeaEditDialog(List<string> projectTags, Idea? existing = null)
    {
        InitializeComponent();

        lblHeader.UseMnemonic = false;
        lblHeader.Text = existing is null ? Ui.T("AddIdea") : string.Format(Ui.T("IdeaEditDialog_EditIdea"), existing.Code);
        lblTagHint.Text = projectTags.Count == 0
            ? Ui.T("NewTagsWillBeCreatedOnSave")
            : Ui.T("ExistingTags") + string.Join(", ", projectTags);

        foreach (var status in IdeaRules.SelectableStatuses)
            cboStatus.Items.Add(new StatusItem(status));

        if (existing?.Status == IdeaStatus.Converted)
        {
            // Idea đã chuyển thành Content: giữ nguyên trạng thái, không cho đổi tay.
            cboStatus.Items.Add(new StatusItem(IdeaStatus.Converted));
        }

        if (existing is null)
        {
            SelectStatus(IdeaStatus.Draft);
        }
        else
        {
            txtTitle.Text = existing.Title;
            txtDescription.Text = existing.Description;
            txtNote.Text = existing.Note;
            txtTags.Text = string.Join(", ", existing.Tags);
            SelectStatus(existing.Status);
            cboStatus.Enabled = existing.Status != IdeaStatus.Converted;
        }

        AcceptButton = btnSave;
        ApplyMonochromeEditorialLayout(projectTags, existing is null);
        Shown += (_, _) => txtTitle.Focus();
    }

    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);

    private void ApplyMonochromeEditorialLayout(List<string> projectTags, bool isNew)
    {
        SuspendLayout();
        DoubleBuffered = true;
        Text = isNew ? Ui.T("CreatorFlowAddIdea") : Ui.T("CreatorFlowEditIdea");
        BackColor = UITheme.White;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        int padX = S(28);
        int padTop = S(24);
        int innerW = S(544);
        int colGap = S(16);
        int colW = (innerW - colGap) / 2; // 264px
        int rowGap = S(16);
        int labelGap = S(6);
        int fieldH = S(40);

        // Chuẩn hóa toàn bộ nhãn trường: 9pt Semibold #525252
        foreach (Label lbl in new[] { lblTitle, lblDescription, lblTags, lblStatus, lblNote })
        {
            lbl.Font = UITheme.FontAuthLabel;
            lbl.ForeColor = UITheme.Neutral600;
            lbl.UseMnemonic = false;
            lbl.AutoSize = true;
        }

        // 1. Header: tiêu đề + dòng phụ chú + đường kẻ phân tách
        lblHeader.Font = UITheme.FontAuthTitle;
        lblHeader.ForeColor = UITheme.AuthTextPrimary;
        lblHeader.AutoSize = true;
        lblHeader.Location = new Point(padX - S(2), padTop);

        Size hdrSz = TextRenderer.MeasureText(lblHeader.Text, lblHeader.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

        var lblSub = new Label
        {
            Text = isNew
                ? Ui.T("SaveTagOrConvertANewIdea")
                : Ui.T("EditTheIdeaTagsAndStatus"),
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            UseMnemonic = false,
            AutoSize = true,
            Location = new Point(padX, padTop + hdrSz.Height + S(4)),
        };
        Controls.Add(lblSub);
        int subH = TextRenderer.MeasureText(lblSub.Text, lblSub.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;

        int y = lblSub.Top + subH + S(16);
        var headerDivider = new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(padX, y, innerW, 1),
        };
        Controls.Add(headerDivider);
        y += 1 + S(16);

        int labelH = TextRenderer.MeasureText("Ág", UITheme.FontAuthLabel, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;

        // 2. Tiêu đề / chủ đề * (full-width)
        lblTitle.Location = new Point(padX, y);
        y += labelH + labelGap;
        _titleBox = WrapTextBox(txtTitle, padX, y, innerW, fieldH, multiline: false);
        txtTitle.TextChanged += (_, _) =>
        {
            if (!string.IsNullOrEmpty(lblError.Text)) lblError.Text = string.Empty;
            _titleBox?.SetError(false);
        };
        y += fieldH + rowGap;

        // 3. Mô tả (full-width, 84px)
        lblDescription.Location = new Point(padX, y);
        y += labelH + labelGap;
        WrapTextBox(txtDescription, padX, y, innerW, S(84), multiline: true);
        y += S(84) + rowGap;

        // 4. Hàng 2 cột đối xứng: Tag | Trạng thái
        int rightX = padX + colW + colGap;
        lblTags.Location = new Point(padX, y);
        lblStatus.Location = new Point(rightX, y);
        y += labelH + labelGap;
        WrapTextBox(txtTags, padX, y, colW, fieldH, multiline: false);
        WrapStatusCombo(rightX, y, colW, fieldH);
        y += fieldH + S(12);

        // 5. Gợi ý tag của Project dạng pill toggle chip (đồng bộ 2 chiều với txtTags)
        if (projectTags.Count > 0)
        {
            lblTagHint.Visible = false;
            var lblTagSuggestion = new Label
            {
                Text = Ui.T("ExistingTags2"),
                Font = UITheme.FontAuthError,
                ForeColor = UITheme.AuthTextSecondary,
                UseMnemonic = false,
                AutoSize = true,
                Location = new Point(padX, y),
            };
            Controls.Add(lblTagSuggestion);
            int hintLabelH = TextRenderer.MeasureText(lblTagSuggestion.Text, lblTagSuggestion.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            y += hintLabelH + S(6);

            var tagFlow = new FlowLayoutPanel
            {
                Location = new Point(padX, y),
                AutoSize = false,
                Size = new Size(innerW, 0),
                BackColor = UITheme.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                WrapContents = true,
                TabStop = false,
            };
            foreach (string tag in projectTags)
            {
                var chip = new TagPillToggle(tag, S, () => ToggleTag(tag), () => IsTagActive(tag));
                _tagChips.Add(chip);
                tagFlow.Controls.Add(chip);
            }
            Controls.Add(tagFlow);
            int flowH = MeasureTagFlowHeight(tagFlow, innerW);
            tagFlow.SetBounds(padX, y, innerW, flowH);
            txtTags.TextChanged += (_, _) => RefreshTagChips();

            y += flowH + rowGap;
        }
        else
        {
            lblTagHint.Font = UITheme.FontAuthError;
            lblTagHint.ForeColor = UITheme.AuthTextSecondary;
            lblTagHint.UseMnemonic = false;
            lblTagHint.AutoSize = false;
            lblTagHint.SetBounds(padX, y, innerW, labelH);
            y += labelH + rowGap;
        }

        // 6. Ghi chú (full-width, 76px)
        lblNote.Location = new Point(padX, y);
        y += labelH + labelGap;
        WrapTextBox(txtNote, padX, y, innerW, S(76), multiline: true);
        y += S(76) + S(16);

        // 7. Vùng lỗi cố định + đường kẻ + footer
        lblError.Font = UITheme.FontAuthError;
        lblError.ForeColor = UITheme.Danger;
        lblError.UseMnemonic = false;
        lblError.AutoSize = false;
        lblError.SetBounds(padX, y, innerW, S(18));
        y += S(18) + S(12);

        var footerDivider = new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(padX, y, innerW, 1),
        };
        Controls.Add(footerDivider);
        y += 1 + S(16);

        int btnH = S(40);
        int saveW = S(130);
        int cancelW = S(100);
        btnSave.Style = RoundButtonStyle.Primary;
        btnSave.Font = UITheme.FontAuthBodySemibold;
        btnSave.SetBounds(padX + innerW - saveW, y, saveW, btnH);

        btnCancel.Style = RoundButtonStyle.Secondary;
        btnCancel.Font = UITheme.FontAuthBodySemibold;
        btnCancel.SetBounds(btnSave.Left - S(12) - cancelW, y, cancelW, btnH);

        int totalH = y + btnH + padTop;
        ClientSize = new Size(padX * 2 + innerW, totalH);
        ResumeLayout(true);
    }

    /// <summary>Đo chiều cao thực của flow chip khi đã cố định chiều rộng; fallback xếp dòng thủ công nếu flow trả về rỗng.</summary>
    private int MeasureTagFlowHeight(FlowLayoutPanel tagFlow, int innerW)
    {
        Size preferred = tagFlow.GetPreferredSize(new Size(innerW, 0));
        if (preferred.Height > 0) return preferred.Height;

        int rows = 1;
        int lineW = 0;
        int rowH = 0;
        int totalH = 0;
        foreach (Control chip in tagFlow.Controls)
        {
            int chipW = chip.Width + chip.Margin.Horizontal;
            int chipH = chip.Height + chip.Margin.Vertical;
            if (lineW > 0 && lineW + chipW > innerW)
            {
                totalH += rowH;
                rows++;
                lineW = 0;
                rowH = 0;
            }
            lineW += chipW;
            rowH = Math.Max(rowH, chipH);
        }
        totalH += rowH;
        return rows > 0 ? totalH : S(38);
    }

    private RoundedFieldBox WrapTextBox(TextBox tb, int x, int y, int w, int h, bool multiline)
    {
        var box = new RoundedFieldBox(S)
        {
            Bounds = new Rectangle(x, y, w, h),
            TabIndex = tb.TabIndex,
        };
        Controls.Remove(tb);
        tb.BorderStyle = BorderStyle.None;
        tb.BackColor = UITheme.White;
        tb.ForeColor = UITheme.AuthTextPrimary;
        tb.Font = UITheme.FontAuthBody;
        tb.TabIndex = 0;

        int px = S(12);
        if (multiline)
        {
            int py = S(10);
            tb.Multiline = true;
            tb.ScrollBars = ScrollBars.Vertical;
            tb.SetBounds(px, py, Math.Max(40, w - px * 2), Math.Max(20, h - py * 2));
        }
        else
        {
            int th = tb.PreferredHeight;
            tb.SetBounds(px, (h - th) / 2, Math.Max(40, w - px * 2), th);
        }

        box.AttachChild(tb);
        Controls.Add(box);
        return box;
    }

    private void WrapStatusCombo(int x, int y, int w, int h)
    {
        var clipHost = new Panel { BackColor = UITheme.White };
        Controls.Remove(cboStatus);
        int tabIndex = cboStatus.TabIndex;
        cboStatus.TabIndex = 0;

        var surface = new RoundedSurfacePanel
        {
            Bounds = new Rectangle(x, y, w, h),
            TabIndex = tabIndex,
        };
        surface.AttachSprintStyleCombo(clipHost, cboStatus);
        surface.FillColor = UITheme.White;
        surface.BackColor = UITheme.White;
        surface.Radius = 8;

        bool focused = false;
        bool hovered = false;
        Color currentBorder = UITheme.Neutral300;
        Color targetBorder = UITheme.Neutral300;

        Color ResolveBorderColor()
        {
            if (!cboStatus.Enabled) return UITheme.Neutral200;
            if (focused && ShowFocusCues) return UITheme.Neutral900;
            if (hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        void UpdateVisual(bool animate)
        {
            Color fill = cboStatus.Enabled ? UITheme.White : UITheme.Neutral100;
            if (surface.FillColor != fill) surface.FillColor = fill;

            Color next = ResolveBorderColor();
            if (!animate || !surface.IsHandleCreated)
            {
                targetBorder = next;
                currentBorder = next;
                surface.BorderColor = next;
                surface.BorderWidth = cboStatus.Enabled && focused && ShowFocusCues ? 1.5f : 1f;
                surface.Invalidate();
                return;
            }

            surface.BorderWidth = cboStatus.Enabled && focused && ShowFocusCues ? 1.5f : 1f;
            if (next.ToArgb() != targetBorder.ToArgb())
            {
                targetBorder = next;
                UiTheme.AnimateColor(surface, currentBorder, next, c =>
                {
                    currentBorder = c;
                    surface.BorderColor = c;
                }, 120);
            }
            else
            {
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

        surface.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateVisual(animate: true); } };
        surface.MouseLeave += (_, _) => CheckHoverLeave();
        cboStatus.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateVisual(animate: true); } };
        cboStatus.MouseLeave += (_, _) => CheckHoverLeave();
        cboStatus.GotFocus += (_, _) => { focused = true; UpdateVisual(animate: true); };
        cboStatus.LostFocus += (_, _) => { focused = false; UpdateVisual(animate: true); };
        cboStatus.EnabledChanged += (_, _) =>
        {
            surface.Cursor = cboStatus.Enabled ? Cursors.Hand : Cursors.Default;
            UpdateVisual(animate: false);
        };

        surface.Cursor = cboStatus.Enabled ? Cursors.Hand : Cursors.Default;
        UpdateVisual(animate: false);
        Controls.Add(surface);
    }

    private static string NormalizeTagKey(string tag) =>
        tag.Trim().TrimStart('#').Trim();

    private List<string> ParseCurrentTags() =>
        txtTags.Text
            .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => t.Length > 0)
            .ToList();

    private bool IsTagActive(string tag)
    {
        string key = NormalizeTagKey(tag);
        return ParseCurrentTags().Any(t => string.Equals(NormalizeTagKey(t), key, StringComparison.OrdinalIgnoreCase));
    }

    private void ToggleTag(string tag)
    {
        string key = NormalizeTagKey(tag);
        var tags = ParseCurrentTags();
        int idx = tags.FindIndex(t => string.Equals(NormalizeTagKey(t), key, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
            tags.RemoveAt(idx);
        else
            tags.Add(tag);
        txtTags.Text = string.Join(", ", tags);
    }

    private void RefreshTagChips()
    {
        foreach (TagPillToggle chip in _tagChips)
            chip.Invalidate();
    }

    private void SelectStatus(IdeaStatus status)
    {
        for (int i = 0; i < cboStatus.Items.Count; i++)
        {
            if (((StatusItem)cboStatus.Items[i]!).Status == status)
            {
                cboStatus.SelectedIndex = i;
                return;
            }
        }
        cboStatus.SelectedIndex = 0;
    }

    private void btnSave_Click(object? sender, EventArgs e)
    {
        var draft = new IdeaDraft
        {
            Title = txtTitle.Text,
            Description = txtDescription.Text,
            Note = txtNote.Text,
            Status = (cboStatus.SelectedItem as StatusItem)?.Status ?? IdeaStatus.Draft,
            Tags = txtTags.Text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).ToList(),
        };

        // Cùng bộ quy tắc với IdeaService để báo lỗi ngay trong dialog (không đóng dialog, không mất dữ liệu đã nhập).
        IdeaService.Normalize(draft);
        string? error = IdeaService.GetValidationError(draft);
        if (error != null)
        {
            lblError.Text = error;
            bool titleErr = draft.Title.Length == 0 || draft.Title.Length > IdeaService.MaxTitleLength;
            _titleBox?.SetError(titleErr);
            if (titleErr)
                txtTitle.Focus();
            return;
        }

        lblError.Text = string.Empty;
        _titleBox?.SetError(false);
        Draft = draft;
        DialogResult = DialogResult.OK;
        Close();
    }

    /// <summary>Phần tử ComboBox: hiện tên trạng thái tiếng Việt nhưng giữ giá trị enum.</summary>
    private sealed class StatusItem
    {
        public IdeaStatus Status { get; }
        public StatusItem(IdeaStatus status) => Status = status;
        public override string ToString() => Ui.IdeaStatusLabel(Status);
    }

    /// <summary>Khung bo 8px bọc TextBox: viền #D4D4D4 → hover #A3A3A3 → focus 1.5px #171717, lỗi #DC2626.</summary>
    private sealed class RoundedFieldBox : Panel
    {
        private readonly Func<int, int> _s;
        private Control? _child;
        private bool _focused;
        private bool _hovered;
        private bool _hasError;
        private Color _borderColor = UITheme.Neutral300;
        private Color _targetBorder = UITheme.Neutral300;

        public RoundedFieldBox(Func<int, int> scale)
        {
            _s = scale;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            Cursor = Cursors.IBeam;
        }

        public void AttachChild(Control child)
        {
            _child = child;
            Controls.Add(child);
            WireFocusEvents(child);
        }

        private void WireFocusEvents(Control child)
        {
            _child = child;
            child.GotFocus += (_, _) => { _focused = true; UpdateBorder(animate: true); };
            child.LostFocus += (_, _) => { _focused = false; UpdateBorder(animate: true); };
            child.MouseEnter += (_, _) => { _hovered = true; UpdateBorder(animate: true); };
            child.MouseLeave += (_, _) => { _hovered = false; UpdateBorder(animate: true); };
        }

        public void SetError(bool hasError)
        {
            if (_hasError == hasError) return;
            _hasError = hasError;
            if (hasError)
            {
                _targetBorder = UITheme.Danger;
                _borderColor = UITheme.Danger;
            }
            else
            {
                UpdateBorder(animate: false);
                return;
            }
            Invalidate();
        }

        private Color ResolveBorderColor()
        {
            if (_hasError) return UITheme.Danger;
            if (_focused) return UITheme.Neutral900;
            if (_hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        private void UpdateBorder(bool animate)
        {
            if (_hasError) { Invalidate(); return; }
            Color next = ResolveBorderColor();
            if (!animate || !IsHandleCreated)
            {
                _targetBorder = next;
                _borderColor = next;
                Invalidate();
                return;
            }
            if (next.ToArgb() != _targetBorder.ToArgb())
            {
                _targetBorder = next;
                UiTheme.AnimateColor(this, _borderColor, next, c =>
                {
                    _borderColor = c;
                    Invalidate();
                }, 120);
            }
            else
            {
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; UpdateBorder(animate: true); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; UpdateBorder(animate: true); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); _child?.Focus(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UITheme.White);

            Color fill = Enabled ? UITheme.White : UITheme.Neutral100;
            Color border = _hasError ? UITheme.Danger : _borderColor;
            float bw = _focused && !_hasError ? 1.5f : 1f;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = UITheme.CreateRoundedRectanglePath(rect, _s(8));
            using (var bg = new SolidBrush(fill)) g.FillPath(bg, path);
            using (var pen = new Pen(border, bw)) g.DrawPath(pen, path);
        }
    }

    /// <summary>Pill toggle chip bo 8px cho tag gợi ý của Project (đồng bộ PlatformPillToggle của CreateContentDialog).</summary>
    private sealed class TagPillToggle : Control
    {
        private readonly Func<int, int> _s;
        private readonly Action _toggle;
        private readonly Func<bool> _isActive;
        private bool _hovered;

        public TagPillToggle(string tag, Func<int, int> scale, Action toggle, Func<bool> isActive)
        {
            _s = scale;
            _toggle = toggle;
            _isActive = isActive;
            Text = tag;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            DoubleBuffered = true;
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleName = tag;
            Margin = new Padding(0, 0, _s(8), _s(8));

            Size textSz = TextRenderer.MeasureText(tag, UITheme.FontAuthBodySemibold, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            Size = new Size(textSz.Width + _s(28), _s(30));
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); _toggle(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                _toggle();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UITheme.White);

            bool active = _isActive();
            Color bg = active ? UITheme.Black : (_hovered ? UITheme.Neutral100 : UITheme.White);
            Color fg = active ? UITheme.White : (_hovered ? UITheme.AuthTextPrimary : UITheme.Neutral600);
            Color border = active ? UITheme.Black : (_hovered ? UITheme.Neutral900 : UITheme.Neutral300);

            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UITheme.CreateRoundedRectanglePath(r, _s(8)))
            using (var fill = new SolidBrush(bg))
            using (var pen = new Pen(border, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            if (Focused && ShowFocusCues)
            {
                using var fp = UITheme.CreateRoundedRectanglePath(new Rectangle(2, 2, Width - 5, Height - 5), _s(6));
                using var fpen = new Pen(active ? UITheme.White : UITheme.Neutral900, 2f);
                g.DrawPath(fpen, fp);
            }

            TextRenderer.DrawText(g, Text, active ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody,
                new Rectangle(0, 0, Width, Height), fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }
}
