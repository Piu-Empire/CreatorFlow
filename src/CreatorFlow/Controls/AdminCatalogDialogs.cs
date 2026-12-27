using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Contracts.Admin;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Helpers;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>Dialog tạo/sửa gói dịch vụ (SCRUM-23) theo phong cách Monochrome Editorial.</summary>
public sealed class PlanEditorDialog : Form
{
    private readonly TextBox _txtCode = NewText();
    private readonly TextBox _txtName = NewText();
    private readonly TextBox _txtDescription = NewText();
    private readonly NumericUpDown _numPrice = new();
    private readonly TextBox _txtMaxProjects = NewText();
    private readonly TextBox _txtMaxMembers = NewText();
    private readonly TextBox _txtAiLimit = NewText();
    private readonly MonochromeCheckBox _chkActive;

    public PlanEditorDialog(AdminPlanResponse? existing)
    {
        _chkActive = new MonochromeCheckBox(S) { Text = Ui.T("EnabledForAssignment") };

        SuspendLayout();
        DoubleBuffered = true;
        string title = existing is null ? Ui.T("CreatePlan") : Ui.T("EditPlan");
        Text = "CreatorFlow - " + title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;
        BackColor = UITheme.White;
        Font = UITheme.FontAuthBody;

        _numPrice.DecimalPlaces = 0;
        _numPrice.Maximum = 1_000_000_000;
        _numPrice.ThousandsSeparator = true;
        _numPrice.Font = UITheme.FontAuthBody;
        _numPrice.ForeColor = UITheme.AuthTextPrimary;
        _numPrice.BackColor = UITheme.White;
        _numPrice.BorderStyle = BorderStyle.None;

        if (existing is not null)
        {
            ConfigureReadOnly(_txtCode, existing.Code);
            ConfigureReadOnly(_txtName, existing.Name);
            _txtDescription.Text = existing.Description ?? string.Empty;
            _numPrice.Value = Math.Clamp(existing.PriceMonthly, 0, _numPrice.Maximum);
            _txtMaxProjects.Text = existing.MaxProjects?.ToString() ?? string.Empty;
            _txtMaxMembers.Text = existing.MaxMembers?.ToString() ?? string.Empty;
            _txtAiLimit.Text = existing.AiRequestLimit?.ToString() ?? string.Empty;
            _chkActive.Checked = existing.IsActive;
        }
        else
        {
            _chkActive.Checked = true;
        }

        int padX = S(28);
        int padTop = S(24);
        int innerW = S(520);
        int rowGap = S(16);
        int colGap = S(16);
        int labelGap = S(6);
        int fieldH = S(40);
        int y = padTop;

        var lblHeader = new Label
        {
            Text = title,
            Font = UITheme.FontAuthTitle,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            AutoSize = false,
        };
        int hdrH = TextRenderer.MeasureText(lblHeader.Text, lblHeader.Font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height + S(4);
        lblHeader.SetBounds(padX - S(2), y, innerW + S(2), hdrH);
        Controls.Add(lblHeader);
        y += hdrH + S(8);

        var topDivider = new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(padX, y, innerW, 1),
        };
        Controls.Add(topDivider);
        y += 1 + rowGap;

        int labelH = TextRenderer.MeasureText("Ag", UITheme.FontAuthLabel, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;

        void AddLabel(string text, int x, int yPos, int width, int? height = null)
        {
            var label = new Label
            {
                Text = text,
                Font = UITheme.FontAuthLabel,
                ForeColor = UITheme.Neutral600,
                BackColor = UITheme.White,
                UseMnemonic = false,
                AutoSize = false,
                AutoEllipsis = height is null,
            };
            label.SetBounds(x, yPos, width, height ?? labelH);
            Controls.Add(label);
        }

        FieldBox AddField(Control child, int x, int yPos, int width, bool readOnly, int tabIndex)
        {
            var box = new FieldBox(S)
            {
                Bounds = new Rectangle(x, yPos, width, fieldH),
                ReadOnlyMode = readOnly,
                TabIndex = tabIndex,
            };
            box.SuspendLayout();
            int fx = S(12);
            int childH = child switch
            {
                TextBoxBase textBox => textBox.PreferredHeight,
                UpDownBase upDown => upDown.PreferredHeight,
                _ => child.Height,
            };
            child.SetBounds(fx, Math.Max(S(4), (fieldH - childH) / 2), Math.Max(S(20), width - fx * 2), childH);
            child.TabIndex = 0;
            box.AttachChild(child);
            box.ResumeLayout(false);
            Controls.Add(box);
            return box;
        }

        void AddLabeledField(string labelText, Control child, int x, int yPos, int width, bool readOnly, int tabIndex, int? labelHeight = null)
        {
            AddLabel(labelText, x, yPos, width, labelHeight);
            AddField(child, x, yPos + (labelHeight ?? labelH) + labelGap, width, readOnly, tabIndex);
        }

        int col2W = (innerW - colGap) / 2;
        bool lockIdentity = existing is not null;

        // Hàng 1: Mã gói và Tên gói.
        AddLabeledField(Ui.T("PlanCode"), _txtCode, padX, y, col2W, lockIdentity, 0);
        AddLabeledField(Ui.T("PlanName"), _txtName, padX + col2W + colGap, y, innerW - col2W - colGap, lockIdentity, 1);
        y += labelH + labelGap + fieldH + rowGap;

        // Hàng 2: Mô tả.
        AddLabeledField(Ui.T("Description"), _txtDescription, padX, y, innerW, false, 2);
        y += labelH + labelGap + fieldH + rowGap;

        // Hàng 3: Giá theo tháng.
        AddLabeledField(Ui.T("MonthlyPrice"), _numPrice, padX, y, innerW, false, 3);
        y += labelH + labelGap + fieldH + rowGap;

        // Hàng 4: Ba giới hạn (nhãn có thể xuống 2 dòng).
        int limitLabelH = labelH * 2;
        int col3W = (innerW - colGap * 2) / 3;
        int col3LastW = innerW - (col3W + colGap) * 2;
        AddLabeledField(Ui.T("ProjectLimit"), _txtMaxProjects, padX, y, col3W, false, 4, limitLabelH);
        AddLabeledField(Ui.T("MemberLimit"), _txtMaxMembers, padX + col3W + colGap, y, col3W, false, 5, limitLabelH);
        AddLabeledField(Ui.T("AiLimit"), _txtAiLimit, padX + (col3W + colGap) * 2, y, col3LastW, false, 6, limitLabelH);
        y += limitLabelH + labelGap + fieldH + rowGap;

        // Hàng 5: Cho phép gán gói (chỉ khi sửa).
        if (existing is not null)
        {
            _chkActive.SetBounds(padX, y, innerW, S(26));
            _chkActive.TabIndex = 7;
            Controls.Add(_chkActive);
            y += S(26) + rowGap;
        }

        var bottomDivider = new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(padX, y, innerW, 1),
        };
        Controls.Add(bottomDivider);
        y += 1 + rowGap;

        int btnH = S(40);
        int btnGap = S(12);
        int cancelW = S(96);
        int saveW = S(112);
        var btnSave = new ProjectActionButton
        {
            Text = Ui.T("Save"),
            Style = RoundButtonStyle.Primary,
            Font = UITheme.FontAuthBodySemibold,
            TabIndex = existing is not null ? 9 : 8,
        };
        btnSave.SetBounds(padX + innerW - saveW, y, saveW, btnH);
        btnSave.Click += (_, _) => Confirm();

        var btnCancel = new ProjectActionButton
        {
            Text = Ui.T("Cancel2"),
            Style = RoundButtonStyle.Secondary,
            Font = UITheme.FontAuthBodySemibold,
            TabIndex = existing is not null ? 8 : 7,
            DialogResult = DialogResult.Cancel,
        };
        btnCancel.SetBounds(btnSave.Left - btnGap - cancelW, y, cancelW, btnH);

        Controls.Add(btnSave);
        Controls.Add(btnCancel);
        AcceptButton = btnSave;
        CancelButton = btnCancel;

        ClientSize = new Size(padX * 2 + innerW, y + btnH + padTop);
        ResumeLayout(true);
        Shown += (_, _) =>
        {
            if (existing is null) _txtCode.Focus();
            else _numPrice.Focus();
        };
    }

    public string Code => _txtCode.Text.Trim();

    public string PlanName => _txtName.Text.Trim();

    public string? Description => string.IsNullOrWhiteSpace(_txtDescription.Text) ? null : _txtDescription.Text.Trim();

    public decimal Price => _numPrice.Value;

    public int? MaxProjects => ParseOptional(_txtMaxProjects.Text);

    public int? MaxMembers => ParseOptional(_txtMaxMembers.Text);

    public int? AiRequestLimit => ParseOptional(_txtAiLimit.Text);

    public bool IsActive => _chkActive.Checked;

    private int S(int px) => (int)Math.Round(px * DeviceDpi / 96f);

    private static void ConfigureReadOnly(TextBox textBox, string value)
    {
        textBox.Text = value;
        textBox.ReadOnly = true;
        textBox.BackColor = UITheme.Neutral100;
        textBox.ForeColor = UITheme.Neutral600;
        textBox.TabStop = false;
    }

    private static TextBox NewText() => new()
    {
        Font = UITheme.FontAuthBody,
        BorderStyle = BorderStyle.None,
        BackColor = UITheme.White,
        ForeColor = UITheme.AuthTextPrimary,
    };

    private static int? ParseOptional(string text) =>
        int.TryParse(text.Trim(), out int value) ? value : null;

    private void Confirm()
    {
        if (string.IsNullOrWhiteSpace(_txtCode.Text))
        {
            Warn(Ui.T("EnterAPlanCode"));
            return;
        }

        if (string.IsNullOrWhiteSpace(_txtName.Text))
        {
            Warn(Ui.T("EnterAPlanName"));
            return;
        }

        if (!string.IsNullOrWhiteSpace(_txtMaxProjects.Text) && MaxProjects is null)
        {
            Warn(Ui.T("EnterAWholeNumberForTheProject"));
            return;
        }

        if (!string.IsNullOrWhiteSpace(_txtMaxMembers.Text) && MaxMembers is null)
        {
            Warn(Ui.T("EnterAWholeNumberForTheMember"));
            return;
        }

        if (!string.IsNullOrWhiteSpace(_txtAiLimit.Text) && AiRequestLimit is null)
        {
            Warn(Ui.T("EnterAWholeNumberForTheAI"));
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private void Warn(string message) =>
        MessageBox.Show(this, message, Ui.T("Plans"), MessageBoxButtons.OK, MessageBoxIcon.Warning);

    /// <summary>Khung bo 8px bọc ô nhập: viền Neutral300 -> hover Neutral400 -> focus 1.5px Neutral900.</summary>
    private sealed class FieldBox : Panel
    {
        private readonly Func<int, int> _s;
        private Control? _child;
        private bool _focused;
        private bool _hovered;
        private Color _borderColor = UITheme.Neutral300;
        private Color _targetBorder = UITheme.Neutral300;

        public bool ReadOnlyMode { get; set; }

        public FieldBox(Func<int, int> scale)
        {
            _s = scale;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            Cursor = Cursors.IBeam;
            TabStop = false;
        }

        public void AttachChild(Control child)
        {
            _child = child;
            Controls.Add(child);
            if (ReadOnlyMode)
            {
                Cursor = Cursors.Default;
                _borderColor = _targetBorder = UITheme.Neutral200;
                return;
            }
            child.GotFocus += (_, _) => { _focused = true; UpdateBorder(animate: true); };
            child.LostFocus += (_, _) => { _focused = false; UpdateBorder(animate: true); };
            child.MouseEnter += (_, _) => { _hovered = true; UpdateBorder(animate: true); };
            child.MouseLeave += (_, _) => { _hovered = false; UpdateBorder(animate: true); };
        }

        private Color ResolveBorderColor()
        {
            if (ReadOnlyMode) return UITheme.Neutral200;
            if (_focused) return UITheme.Neutral900;
            if (_hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        private void UpdateBorder(bool animate)
        {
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

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (ReadOnlyMode) return;
            _hovered = true;
            UpdateBorder(animate: true);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (ReadOnlyMode) return;
            _hovered = false;
            UpdateBorder(animate: true);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!ReadOnlyMode) _child?.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? UITheme.White);

            Color fill = ReadOnlyMode ? UITheme.Neutral100 : UITheme.White;
            float bw = !ReadOnlyMode && _focused ? 1.5f : 1f;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = UITheme.CreateRoundedRectanglePath(rect, _s(8));
            using (var bg = new SolidBrush(fill)) g.FillPath(bg, path);
            using (var pen = new Pen(_borderColor, bw)) g.DrawPath(pen, path);
        }
    }

    /// <summary>Checkbox đồng bộ Monochrome: ô vuông bo góc, nền đen dấu kiểm trắng khi chọn.</summary>
    private sealed class MonochromeCheckBox : Control
    {
        private readonly Func<int, int> _s;
        private bool _checked;
        private bool _hovered;

        public event EventHandler? CheckedChanged;

        public MonochromeCheckBox(Func<int, int> scale)
        {
            _s = scale;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            Font = UITheme.FontAuthBody;
            ForeColor = UITheme.AuthTextPrimary;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void Toggle() => Checked = !Checked;

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) Focus();
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Toggle();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space)
            {
                Toggle();
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData == Keys.Space || base.IsInputKey(keyData);

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.White);

            int box = _s(18);
            int boxX = _s(2);
            int boxY = (Height - box) / 2;
            var boxRect = new Rectangle(boxX, boxY, box - 1, box - 1);
            using var path = UITheme.CreateRoundedRectanglePath(boxRect, _s(4));
            Color fill = _checked ? UITheme.Black : UITheme.White;
            Color border = _checked ? UITheme.Black : (_hovered ? UITheme.Neutral600 : UITheme.Neutral400);
            using (var fillBrush = new SolidBrush(fill)) g.FillPath(fillBrush, path);
            using (var pen = new Pen(border, 1f)) g.DrawPath(pen, path);

            if (_checked)
            {
                using var checkPen = new Pen(UITheme.White, Math.Max(1.6f, _s(2) * 0.9f))
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round,
                };
                Point[] pts =
                [
                    new Point(boxRect.Left + (int)(boxRect.Width * 0.24), boxRect.Top + (int)(boxRect.Height * 0.52)),
                    new Point(boxRect.Left + (int)(boxRect.Width * 0.43), boxRect.Top + (int)(boxRect.Height * 0.71)),
                    new Point(boxRect.Left + (int)(boxRect.Width * 0.78), boxRect.Top + (int)(boxRect.Height * 0.30)),
                ];
                g.DrawLines(checkPen, pts);
            }
            else if (Focused && ShowFocusCues)
            {
                using var focusPen = new Pen(UITheme.Neutral400, 1f) { DashStyle = DashStyle.Dot };
                g.DrawRectangle(focusPen, boxRect);
            }

            int textX = boxX + box + _s(10);
            var textRect = new Rectangle(textX, 0, Math.Max(0, Width - textX), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }
}

/// <summary>Dialog gán gói cho một người dùng (SCRUM-23) theo phong cách Monochrome Editorial.</summary>
public sealed class SubscriptionDialog : Form
{
    private readonly AuthApiFacade _auth;
    private readonly CancellationToken _token;
    private readonly TextBox _txtEmail = new()
    {
        Font = UITheme.FontAuthBody,
        BorderStyle = BorderStyle.None,
        BackColor = UITheme.White,
        ForeColor = UITheme.AuthTextPrimary,
    };
    private readonly ListBox _lstUsers = new()
    {
        Font = UITheme.FontAuthBody,
        BorderStyle = BorderStyle.None,
        BackColor = UITheme.White,
        ForeColor = UITheme.AuthTextPrimary,
        DrawMode = DrawMode.OwnerDrawFixed,
        IntegralHeight = false,
    };
    private readonly ComboBox _cboPlan = new()
    {
        Font = UITheme.FontAuthBody,
        DropDownStyle = ComboBoxStyle.DropDownList,
    };
    private readonly CatalogCheckBox _chkExpires;
    private readonly DateTimePicker _dtExpires = new()
    {
        Font = UITheme.FontAuthBody,
        Format = DateTimePickerFormat.Custom,
        CustomFormat = Ui.DatePattern,
    };
    private readonly Label _hint = new()
    {
        Font = UITheme.FontAuthFeatureSub,
        ForeColor = UITheme.AuthTextSecondary,
        BackColor = UITheme.White,
        AutoSize = false,
        UseMnemonic = false,
    };
    private readonly CatalogFieldBox _expiresBox;
    private readonly SettingsActionButton _btnFind;
    private readonly ProjectActionButton _okButton;
    private List<AdminUserSummaryResponse> _users = [];

    public SubscriptionDialog(AuthApiFacade auth, CancellationToken token, IReadOnlyList<AdminPlanResponse> plans)
    {
        _auth = auth;
        _token = token;
        _chkExpires = new CatalogCheckBox(S) { Text = Ui.T("HasExpiryDate") };
        _expiresBox = new CatalogFieldBox(S);
        _btnFind = new SettingsActionButton
        {
            Text = Ui.T("Search2"),
            Kind = SettingsButtonKind.Secondary,
            Margin = Padding.Empty,
        };
        _okButton = new ProjectActionButton
        {
            Text = Ui.T("AssignPlan2"),
            Style = RoundButtonStyle.Primary,
            Font = UITheme.FontAuthBodySemibold,
            Enabled = false,
        };

        SuspendLayout();
        DoubleBuffered = true;
        string title = Ui.T("AssignPlan");
        Text = "CreatorFlow - " + title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;
        BackColor = UITheme.White;
        Font = UITheme.FontAuthBody;

        int padX = S(28);
        int padTop = S(24);
        int innerW = S(464);
        int rowGap = S(16);
        int labelGap = S(6);
        int fieldH = S(40);
        int y = padTop;

        var lblHeader = new Label
        {
            Text = title,
            Font = UITheme.FontAuthTitle,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            AutoSize = false,
        };
        int hdrH = TextRenderer.MeasureText(lblHeader.Text, lblHeader.Font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height + S(4);
        lblHeader.SetBounds(padX - S(2), y, innerW + S(2), hdrH);
        Controls.Add(lblHeader);
        y += hdrH + S(8);

        Controls.Add(new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(padX, y, innerW, 1),
        });
        y += 1 + rowGap;

        int labelH = TextRenderer.MeasureText("Ág", UITheme.FontAuthLabel, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;

        void AddSectionLabel(string text, int x, int yPos, int width)
        {
            var label = new Label
            {
                Text = text,
                Font = UITheme.FontAuthLabel,
                ForeColor = UITheme.Neutral600,
                BackColor = UITheme.White,
                UseMnemonic = false,
                AutoSize = false,
                AutoEllipsis = true,
            };
            label.SetBounds(x, yPos, width, labelH);
            Controls.Add(label);
        }

        // 1. Tìm người dùng theo email + nút Tìm đồng bộ cao 40px
        AddSectionLabel(Ui.T("FindAUserByEmail"), padX, y, innerW);
        y += labelH + labelGap;

        int findW = Math.Max(S(88), _btnFind.PreferredWidth);
        int searchGap = S(10);
        int emailW = innerW - findW - searchGap;
        var emailBox = new CatalogFieldBox(S)
        {
            Bounds = new Rectangle(padX, y, emailW, fieldH),
            TabIndex = 0,
        };
        int fx = S(12);
        int emailInnerH = _txtEmail.PreferredHeight;
        _txtEmail.SetBounds(fx, Math.Max(S(4), (fieldH - emailInnerH) / 2), Math.Max(S(40), emailW - fx * 2), emailInnerH);
        _txtEmail.TabIndex = 0;
        _txtEmail.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await SearchUsersAsync();
        };
        emailBox.AttachChild(_txtEmail);
        Controls.Add(emailBox);

        _btnFind.SetBounds(padX + emailW + searchGap, y, findW, fieldH);
        _btnFind.TabIndex = 1;
        _btnFind.Click += async (_, _) => await SearchUsersAsync();
        Controls.Add(_btnFind);
        y += fieldH + S(12);

        // 2. Danh sách kết quả owner-drawn (không highlight xanh Windows)
        int listH = S(132);
        var listBoxFrame = new CatalogFieldBox(S)
        {
            Bounds = new Rectangle(padX, y, innerW, listH),
            Cursor = Cursors.Default,
            TabIndex = 2,
        };
        _lstUsers.ItemHeight = S(32);
        _lstUsers.SetBounds(S(4), S(4), innerW - S(8), listH - S(8));
        _lstUsers.TabIndex = 0;
        _lstUsers.SelectedIndexChanged += (_, _) =>
        {
            _lstUsers.Invalidate();
            UpdateState();
        };
        _lstUsers.DrawItem += DrawUserListItem;
        listBoxFrame.AttachChild(_lstUsers);
        Controls.Add(listBoxFrame);
        y += listH + S(8);

        _hint.Text = Ui.T("SelectOneUserFromTheResults");
        int hintH = TextRenderer.MeasureText(_hint.Text, _hint.Font, new Size(innerW, 0),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + S(4);
        _hint.SetBounds(padX, y, innerW, Math.Max(S(20), hintH));
        Controls.Add(_hint);
        y += _hint.Height + S(12);

        // 3. Gói dịch vụ (dropdown bo góc kiểu Sprint)
        AddSectionLabel(Ui.T("Plans"), padX, y, innerW);
        y += labelH + labelGap;

        _cboPlan.Items.AddRange([.. plans.Where(p => p.IsActive).Select(p => new PlanItem(p)).ToArray()]);
        _cboPlan.SelectedIndexChanged += (_, _) => UpdateState();
        if (_cboPlan.Items.Count > 0) _cboPlan.SelectedIndex = 0;
        RoundedSurfacePanel planSurface = CatalogDialogUi.WrapCombo(this, _cboPlan, padX, y, innerW, fieldH, S);
        planSurface.TabIndex = 3;
        y += fieldH + rowGap;

        // 4. Có hạn dùng + bộ chọn ngày bọc khung bo góc 8px cao 40px
        int chkTextW = TextRenderer.MeasureText(_chkExpires.Text, _chkExpires.Font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
        int chkW = Math.Min(innerW / 2, S(34) + chkTextW + S(8));
        _chkExpires.SetBounds(padX, y + (fieldH - S(26)) / 2, chkW, S(26));
        _chkExpires.Checked = false;
        _chkExpires.TabIndex = 4;
        Controls.Add(_chkExpires);

        int dateX = padX + chkW + S(12);
        int dateW = Math.Max(S(150), innerW - chkW - S(12));
        _dtExpires.Enabled = false;
        _dtExpires.Value = DateTime.Today.AddMonths(1);
        _expiresBox.Bounds = new Rectangle(dateX, y, dateW, fieldH);
        _expiresBox.ReadOnlyMode = true;
        _expiresBox.Cursor = Cursors.Default;
        _expiresBox.TabIndex = 5;
        int dtH = _dtExpires.PreferredHeight;
        _dtExpires.SetBounds(S(10), Math.Max(S(4), (fieldH - dtH) / 2), Math.Max(S(60), dateW - S(20)), dtH);
        _dtExpires.TabIndex = 0;
        _expiresBox.AttachChild(_dtExpires);
        Controls.Add(_expiresBox);

        _chkExpires.CheckedChanged += (_, _) =>
        {
            bool enabled = _chkExpires.Checked;
            _dtExpires.Enabled = enabled;
            _expiresBox.SetDisabledLook(!enabled);
        };
        y += fieldH + rowGap;

        // 5. Đường kẻ + footer: Hủy bên trái, Gán gói (nút đen duy nhất) bên phải
        Controls.Add(new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(padX, y, innerW, 1),
        });
        y += 1 + rowGap;

        int btnH = S(40);
        int btnGap = S(12);
        int cancelW = S(96);
        int okW = Math.Max(S(124), TextRenderer.MeasureText(_okButton.Text, _okButton.Font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + S(40));
        _okButton.TabIndex = 7;
        _okButton.SetBounds(padX + innerW - okW, y, okW, btnH);
        _okButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };

        var cancel = new ProjectActionButton
        {
            Text = Ui.T("Cancel2"),
            Style = RoundButtonStyle.Secondary,
            Font = UITheme.FontAuthBodySemibold,
            TabIndex = 6,
            DialogResult = DialogResult.Cancel,
        };
        cancel.SetBounds(_okButton.Left - btnGap - cancelW, y, cancelW, btnH);
        cancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        Controls.Add(_okButton);
        Controls.Add(cancel);
        CancelButton = cancel;

        ClientSize = new Size(padX * 2 + innerW, y + btnH + padTop);
        ResumeLayout(true);
        Shown += (_, _) => _txtEmail.Focus();
    }

    public long? SelectedUserId =>
        _lstUsers.SelectedIndex >= 0 && _lstUsers.SelectedIndex < _users.Count
            ? _users[_lstUsers.SelectedIndex].UserId
            : null;

    public long? SelectedPlanId => (_cboPlan.SelectedItem as PlanItem)?.Plan.PlanId;

    public DateTimeOffset? ExpiresAt => _chkExpires.Checked
        ? new DateTimeOffset(_dtExpires.Value.Date.AddDays(1).AddSeconds(-1))
        : null;

    private int S(int px) => (int)Math.Round(px * DeviceDpi / 96f);

    private void DrawUserListItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _lstUsers.Items.Count) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        using (var clearBrush = new SolidBrush(UITheme.White))
            g.FillRectangle(clearBrush, e.Bounds);

        Rectangle pill = Rectangle.Inflate(e.Bounds, -S(4), -S(2));
        if (selected && pill.Width > 4 && pill.Height > 4)
        {
            using var path = UITheme.CreateRoundedRectanglePath(pill, S(6));
            using var selFill = new SolidBrush(UITheme.Neutral100);
            g.FillPath(selFill, path);
        }

        string text = _lstUsers.Items[e.Index]?.ToString() ?? string.Empty;
        var textRect = new Rectangle(e.Bounds.X + S(12), e.Bounds.Y, Math.Max(0, e.Bounds.Width - S(24)), e.Bounds.Height);
        Font itemFont = selected ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;
        TextRenderer.DrawText(g, text, itemFont, textRect, UITheme.AuthTextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private async Task SearchUsersAsync()
    {
        string? search = string.IsNullOrWhiteSpace(_txtEmail.Text) ? null : _txtEmail.Text.Trim();
        _btnFind.Enabled = false;
        try
        {
            AdminUsersResult result = await _auth.GetAdminUsersAsync(search, null, 20, 0, _token);
            if (IsDisposed || _token.IsCancellationRequested) return;

            _lstUsers.Items.Clear();
            _users = [];
            if (!result.Succeeded || result.Response is null)
            {
                _hint.ForeColor = UITheme.Danger;
                _hint.Text = result.ErrorMessage ?? Ui.T("UserNotFound");
                UpdateState();
                return;
            }

            _hint.ForeColor = UITheme.AuthTextSecondary;
            _users = [.. result.Response.Items];
            foreach (AdminUserSummaryResponse user in _users)
            {
                _lstUsers.Items.Add($"{user.Email} — {user.DisplayName}");
            }

            _hint.Text = _users.Count == 0
                ? Ui.T("NoMatchingUsers")
                : Ui.T("SelectOneUserFromTheResults");
            if (_users.Count > 0) _lstUsers.SelectedIndex = 0;
            UpdateState();
        }
        finally
        {
            if (!IsDisposed) _btnFind.Enabled = true;
        }
    }

    private void UpdateState()
    {
        _okButton.Enabled = SelectedUserId is not null && SelectedPlanId is not null;
    }

    private sealed record PlanItem(AdminPlanResponse Plan)
    {
        public override string ToString() => $"{Plan.Code} — {Plan.Name}";
    }
}

/// <summary>Dialog đổi trạng thái/gia hạn một đăng ký gói (SCRUM-23) theo phong cách Monochrome Editorial.</summary>
public sealed class SubscriptionStatusDialog : Form
{
    private readonly ComboBox _cboStatus = new()
    {
        Font = UITheme.FontAuthBody,
        DropDownStyle = ComboBoxStyle.DropDownList,
    };
    private readonly CatalogCheckBox _chkExpires;
    private readonly DateTimePicker _dtExpires = new()
    {
        Font = UITheme.FontAuthBody,
        Format = DateTimePickerFormat.Custom,
        CustomFormat = Ui.DatePattern,
        Enabled = false,
    };
    private readonly CatalogFieldBox _expiresBox;

    public SubscriptionStatusDialog(AdminSubscriptionResponse subscription)
    {
        _chkExpires = new CatalogCheckBox(S) { Text = Ui.T("ExtendUntil") };
        _expiresBox = new CatalogFieldBox(S);

        SuspendLayout();
        DoubleBuffered = true;
        string title = Ui.T("UpdateSubscription");
        Text = "CreatorFlow - " + title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;
        BackColor = UITheme.White;
        Font = UITheme.FontAuthBody;

        int padX = S(28);
        int padTop = S(24);
        int innerW = S(440);
        int rowGap = S(16);
        int labelGap = S(6);
        int fieldH = S(40);
        int y = padTop;

        var lblHeader = new Label
        {
            Text = title,
            Font = UITheme.FontAuthTitle,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            AutoSize = false,
        };
        int hdrH = TextRenderer.MeasureText(lblHeader.Text, lblHeader.Font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height + S(4);
        lblHeader.SetBounds(padX - S(2), y, innerW + S(2), hdrH);
        Controls.Add(lblHeader);

        var lblSub = new Label
        {
            Text = $"{subscription.UserEmail} · {subscription.PlanCode} — {subscription.PlanName}",
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            AutoSize = false,
            AutoEllipsis = true,
        };
        int subH = TextRenderer.MeasureText("Ág", lblSub.Font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height + S(4);
        lblSub.SetBounds(padX, lblHeader.Bottom + S(4), innerW, subH);
        Controls.Add(lblSub);
        y = lblSub.Bottom + rowGap;

        Controls.Add(new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(padX, y, innerW, 1),
        });
        y += 1 + rowGap;

        int labelH = TextRenderer.MeasureText("Ág", UITheme.FontAuthLabel, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;

        var statusLabel = new Label
        {
            Text = Ui.T("Status"),
            Font = UITheme.FontAuthLabel,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            UseMnemonic = false,
            AutoSize = false,
            Bounds = new Rectangle(padX, y, innerW, labelH),
        };
        Controls.Add(statusLabel);
        y += labelH + labelGap;

        foreach (string code in new[] { "ACTIVE", "EXPIRED", "CANCELLED" })
            _cboStatus.Items.Add(new Ui.Choice(code, Ui.AdminStatus(code)));
        _cboStatus.SelectedItem = _cboStatus.Items.Cast<Ui.Choice>().FirstOrDefault(item => item.Code == subscription.Status);
        if (_cboStatus.SelectedIndex < 0) _cboStatus.SelectedIndex = 0;

        RoundedSurfacePanel statusSurface = CatalogDialogUi.WrapCombo(this, _cboStatus, padX, y, innerW, fieldH, S);
        statusSurface.TabIndex = 0;
        y += fieldH + rowGap;

        int chkTextW = TextRenderer.MeasureText(_chkExpires.Text, _chkExpires.Font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
        int chkW = Math.Min(innerW / 2, S(34) + chkTextW + S(8));
        _chkExpires.SetBounds(padX, y + (fieldH - S(26)) / 2, chkW, S(26));
        _chkExpires.TabIndex = 1;
        Controls.Add(_chkExpires);

        int dateX = padX + chkW + S(12);
        int dateW = Math.Max(S(150), innerW - chkW - S(12));
        _dtExpires.Value = subscription.ExpiresAt?.LocalDateTime ?? DateTime.Today.AddMonths(1);
        _expiresBox.Bounds = new Rectangle(dateX, y, dateW, fieldH);
        _expiresBox.ReadOnlyMode = true;
        _expiresBox.Cursor = Cursors.Default;
        _expiresBox.TabIndex = 2;
        int dtH = _dtExpires.PreferredHeight;
        _dtExpires.SetBounds(S(10), Math.Max(S(4), (fieldH - dtH) / 2), Math.Max(S(60), dateW - S(20)), dtH);
        _dtExpires.TabIndex = 0;
        _expiresBox.AttachChild(_dtExpires);
        Controls.Add(_expiresBox);

        _chkExpires.CheckedChanged += (_, _) =>
        {
            bool enabled = _chkExpires.Checked;
            _dtExpires.Enabled = enabled;
            _expiresBox.SetDisabledLook(!enabled);
        };
        y += fieldH + rowGap;

        Controls.Add(new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(padX, y, innerW, 1),
        });
        y += 1 + rowGap;

        int btnH = S(40);
        int btnGap = S(12);
        int cancelW = S(96);
        int okW = S(112);
        var ok = new ProjectActionButton
        {
            Text = Ui.T("Save"),
            Style = RoundButtonStyle.Primary,
            Font = UITheme.FontAuthBodySemibold,
            TabIndex = 4,
            DialogResult = DialogResult.OK,
        };
        ok.SetBounds(padX + innerW - okW, y, okW, btnH);
        ok.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };

        var cancel = new ProjectActionButton
        {
            Text = Ui.T("Cancel2"),
            Style = RoundButtonStyle.Secondary,
            Font = UITheme.FontAuthBodySemibold,
            TabIndex = 3,
            DialogResult = DialogResult.Cancel,
        };
        cancel.SetBounds(ok.Left - btnGap - cancelW, y, cancelW, btnH);
        cancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;

        ClientSize = new Size(padX * 2 + innerW, y + btnH + padTop);
        ResumeLayout(true);
        Shown += (_, _) => _cboStatus.Focus();
    }

    public string Status => (_cboStatus.SelectedItem as Ui.Choice)?.Code ?? "ACTIVE";

    public DateTimeOffset? ExpiresAt => _chkExpires.Checked
        ? new DateTimeOffset(_dtExpires.Value.Date.AddDays(1).AddSeconds(-1))
        : null;

    private int S(int px) => (int)Math.Round(px * DeviceDpi / 96f);
}

internal static class CatalogDialogUi
{
    public static RoundedSurfacePanel WrapCombo(Form host, ComboBox combo, int x, int y, int w, int h, Func<int, int> scale)
    {
        var clipHost = new Panel { BackColor = UITheme.White };
        var surface = new RoundedSurfacePanel
        {
            Bounds = new Rectangle(x, y, w, h),
        };
        surface.AttachSprintStyleCombo(clipHost, combo);
        surface.FillColor = UITheme.White;
        surface.BackColor = UITheme.White;
        surface.Radius = scale(8);

        bool focused = false;
        bool hovered = false;
        Color currentBorder = UITheme.Neutral300;
        Color targetBorder = UITheme.Neutral300;

        Color ResolveBorderColor()
        {
            if (!combo.Enabled) return UITheme.Neutral200;
            if (focused) return UITheme.Neutral900;
            if (hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        void UpdateVisual(bool animate)
        {
            Color fill = combo.Enabled ? UITheme.White : UITheme.Neutral100;
            if (surface.FillColor != fill) surface.FillColor = fill;

            Color next = ResolveBorderColor();
            surface.BorderWidth = combo.Enabled && focused ? 1.5f : 1f;
            if (!animate || !surface.IsHandleCreated)
            {
                targetBorder = next;
                currentBorder = next;
                surface.BorderColor = next;
                surface.Invalidate();
                return;
            }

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
        combo.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateVisual(animate: true); } };
        combo.MouseLeave += (_, _) => CheckHoverLeave();
        combo.GotFocus += (_, _) => { focused = true; UpdateVisual(animate: true); };
        combo.LostFocus += (_, _) => { focused = false; UpdateVisual(animate: true); };
        combo.EnabledChanged += (_, _) =>
        {
            surface.Cursor = combo.Enabled ? Cursors.Hand : Cursors.Default;
            UpdateVisual(animate: false);
        };

        surface.Cursor = combo.Enabled ? Cursors.Hand : Cursors.Default;
        UpdateVisual(animate: false);
        host.Controls.Add(surface);
        return surface;
    }
}

internal sealed class CatalogFieldBox : Panel
{
    private readonly Func<int, int> _s;
    private Control? _child;
    private bool _focused;
    private bool _hovered;
    private Color _borderColor = UITheme.Neutral300;
    private Color _targetBorder = UITheme.Neutral300;

    public bool ReadOnlyMode { get; set; }

    public CatalogFieldBox(Func<int, int> scale)
    {
        _s = scale;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = UITheme.White;
        Cursor = Cursors.IBeam;
        TabStop = false;
    }

    public void AttachChild(Control child)
    {
        _child = child;
        Controls.Add(child);
        if (ReadOnlyMode)
        {
            _borderColor = _targetBorder = UITheme.Neutral200;
        }
        child.GotFocus += (_, _) => { _focused = true; UpdateBorder(animate: true); };
        child.LostFocus += (_, _) => { _focused = false; UpdateBorder(animate: true); };
        child.MouseEnter += (_, _) => { _hovered = true; UpdateBorder(animate: true); };
        child.MouseLeave += (_, _) => { _hovered = false; UpdateBorder(animate: true); };
    }

    public void SetDisabledLook(bool disabled)
    {
        ReadOnlyMode = disabled;
        UpdateBorder(animate: false);
    }

    private Color ResolveBorderColor()
    {
        if (ReadOnlyMode) return UITheme.Neutral200;
        if (_focused) return UITheme.Neutral900;
        if (_hovered) return UITheme.Neutral400;
        return UITheme.Neutral300;
    }

    private void UpdateBorder(bool animate)
    {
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

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (ReadOnlyMode) return;
        _hovered = true;
        UpdateBorder(animate: true);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (ReadOnlyMode) return;
        _hovered = false;
        UpdateBorder(animate: true);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (!ReadOnlyMode && _child is { Enabled: true }) _child.Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 2 || Height <= 2) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? UITheme.White);

        Color fill = ReadOnlyMode ? UITheme.Neutral100 : UITheme.White;
        float bw = !ReadOnlyMode && _focused ? 1.5f : 1f;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UITheme.CreateRoundedRectanglePath(rect, _s(8));
        using (var bg = new SolidBrush(fill)) g.FillPath(bg, path);
        using (var pen = new Pen(_borderColor, bw)) g.DrawPath(pen, path);
    }
}

internal sealed class CatalogCheckBox : Control
{
    private readonly Func<int, int> _s;
    private bool _checked;
    private bool _hovered;

    public event EventHandler? CheckedChanged;

    public CatalogCheckBox(Func<int, int> scale)
    {
        _s = scale;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.Selectable, true);
        DoubleBuffered = true;
        BackColor = UITheme.White;
        Font = UITheme.FontAuthBody;
        ForeColor = UITheme.AuthTextPrimary;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Toggle() => Checked = !Checked;

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) Focus();
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Toggle();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space)
        {
            Toggle();
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData == Keys.Space || base.IsInputKey(keyData);

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 2 || Height <= 2) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Parent?.BackColor ?? UITheme.White);

        int box = _s(18);
        int boxX = _s(2);
        int boxY = (Height - box) / 2;
        var boxRect = new Rectangle(boxX, boxY, box - 1, box - 1);
        using var path = UITheme.CreateRoundedRectanglePath(boxRect, _s(4));
        Color fill = _checked ? UITheme.Black : UITheme.White;
        Color border = _checked ? UITheme.Black : (_hovered ? UITheme.Neutral600 : UITheme.Neutral400);
        using (var fillBrush = new SolidBrush(fill)) g.FillPath(fillBrush, path);
        using (var pen = new Pen(border, 1f)) g.DrawPath(pen, path);

        if (_checked)
        {
            using var checkPen = new Pen(UITheme.White, Math.Max(1.6f, _s(2) * 0.9f))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round,
            };
            Point[] pts =
            [
                new Point(boxRect.Left + (int)(boxRect.Width * 0.24), boxRect.Top + (int)(boxRect.Height * 0.52)),
                new Point(boxRect.Left + (int)(boxRect.Width * 0.43), boxRect.Top + (int)(boxRect.Height * 0.71)),
                new Point(boxRect.Left + (int)(boxRect.Width * 0.78), boxRect.Top + (int)(boxRect.Height * 0.30)),
            ];
            g.DrawLines(checkPen, pts);
        }
        else if (Focused && ShowFocusCues)
        {
            using var focusPen = new Pen(UITheme.Neutral400, 1f) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(focusPen, boxRect);
        }

        int textX = boxX + box + _s(10);
        var textRect = new Rectangle(textX, 0, Math.Max(0, Width - textX), Height);
        TextRenderer.DrawText(g, Text, Font, textRect, ForeColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}
