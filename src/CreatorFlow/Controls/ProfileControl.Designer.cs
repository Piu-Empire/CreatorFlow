#nullable enable
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Helpers;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

partial class ProfileControl
{
    private TextBox nameTextBox = null!, avatarTextBox = null!, emailTextBox = null!;
    private TextBox currentPassword = null!, newPassword = null!, confirmPassword = null!;
    private Label initialsLabel = null!, accountLabel = null!;
    private ProfileBanner messageLabel = null!;
    private PictureBox avatarPicture = null!;
    private SettingsActionButton saveButton = null!, cancelButton = null!, changeButton = null!, logoutButton = null!;
    private SettingsActionButton chooseAvatarButton = null!, removeAvatarButton = null!;
    private CheckBox showPassword = null!;
    private readonly Dictionary<string, ProfileFieldBox> fields = new();

    private readonly FlowLayoutPanel language = Ui.LanguagePicker();
    private Label titleLabel = null!, subtitleLabel = null!;
    private Panel avatarPanel = null!;
    private Panel cardsHost = null!;
    private ProfileCard profileCard = null!, passwordCard = null!;
    private ProfileFieldBox avatarUrlField = null!, displayNameField = null!, emailField = null!;
    private ProfileFieldBox currentPasswordField = null!, newPasswordField = null!, confirmPasswordField = null!;

    private bool arranging;
    private bool pendingLayout;
    private int layoutRetryBudget;

    private void InitializeComponent()
    {
        Dock = DockStyle.Fill;
        AutoScroll = true;
        AutoScrollMargin = new Size(0, S(28));
        BackColor = UITheme.Neutral50;
        Font = UITheme.FontAuthBody;
        Padding = Padding.Empty;
        DoubleBuffered = true;

        titleLabel = new Label
        {
            Name = "profileTitle",
            Text = "Hồ sơ cá nhân",
            AutoSize = false,
            Font = UITheme.FontAuthTitle,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.Neutral50,
            UseMnemonic = false
        };
        subtitleLabel = new Label
        {
            Text = "Quản lý thông tin cá nhân, ảnh đại diện và bảo mật tài khoản.",
            AutoSize = false,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.Neutral50,
            UseMnemonic = false
        };
        messageLabel = new ProfileBanner { Name = "profileMessage", Text = string.Empty, Visible = false };

        emailTextBox = new TextBox { Name = "profileEmail", ReadOnly = true, TabStop = false };
        nameTextBox = new TextBox { Name = "profileDisplayName", MaxLength = 150 };
        avatarTextBox = new TextBox { Name = "profileAvatarUrl" };
        avatarTextBox.TextChanged += (_, _) =>
        {
            if (_busy || _loaded is null) return;
            _avatarRequest?.Cancel();
            _pendingAvatar = null;
            _avatarChange = CreatorFlow.Models.AvatarChange.Url;
        };
        currentPassword = new TextBox { Name = "currentPassword", UseSystemPasswordChar = true };
        newPassword = new TextBox { Name = "newPassword", UseSystemPasswordChar = true };
        confirmPassword = new TextBox { Name = "confirmPassword", UseSystemPasswordChar = true };

        initialsLabel = new Label
        {
            Text = "?",
            Visible = false,
            Font = new Font("Segoe UI Semibold", 13F, FontStyle.Regular),
            UseMnemonic = false
        };
        avatarPicture = new AvatarView(initialsLabel)
        {
            Name = "profileAvatar",
            Size = new Size(48, 48),
            Margin = Padding.Empty,
            TabStop = false
        };
        avatarPanel = new Panel
        {
            Name = "profileAvatarHost",
            Size = new Size(48, 48),
            BackColor = UITheme.White,
            Margin = Padding.Empty,
            TabStop = false
        };
        avatarPanel.Controls.Add(avatarPicture);
        avatarPicture.Dock = DockStyle.Fill;

        chooseAvatarButton = new SettingsActionButton
        {
            Text = "Chọn ảnh từ máy",
            Kind = SettingsButtonKind.Secondary,
            Height = 40,
            TabIndex = 0
        };
        removeAvatarButton = new SettingsActionButton
        {
            Text = "Xóa ảnh",
            Kind = SettingsButtonKind.Secondary,
            Height = 40,
            TabIndex = 1
        };
        chooseAvatarButton.Click += ChooseAvatarButton_Click;
        removeAvatarButton.Click += RemoveAvatarButton_Click;

        saveButton = new SettingsActionButton
        {
            Text = "Lưu thay đổi",
            Kind = SettingsButtonKind.Primary,
            Height = 40,
            TabIndex = 1
        };
        cancelButton = new SettingsActionButton
        {
            Text = "Hủy thay đổi",
            Kind = SettingsButtonKind.Secondary,
            Height = 40,
            TabIndex = 0
        };
        saveButton.Click += SaveButton_Click;
        cancelButton.Click += (_, _) =>
        {
            RenderProfile();
            ClearPasswords();
            ClearFieldErrors();
            SetMessage(string.Empty);
        };

        changeButton = new SettingsActionButton
        {
            Text = "Đổi mật khẩu và đăng xuất",
            Kind = SettingsButtonKind.Primary,
            Height = 40,
            TabIndex = 0
        };
        changeButton.Click += ChangeButton_Click;
        logoutButton = new SettingsActionButton
        {
            Name = "profileLogout",
            Text = "Đăng xuất",
            Kind = SettingsButtonKind.Secondary,
            Height = 40,
            TabIndex = 0
        };
        logoutButton.Click += (_, _) => LogoutRequested?.Invoke(this, EventArgs.Empty);

        showPassword = new CheckBox
        {
            Text = "Hiện mật khẩu",
            AutoSize = false,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            TabStop = true
        };
        showPassword.CheckedChanged += (_, _) => currentPassword.UseSystemPasswordChar =
            newPassword.UseSystemPasswordChar = confirmPassword.UseSystemPasswordChar = !showPassword.Checked;

        accountLabel = new Label
        {
            AutoSize = false,
            ForeColor = UITheme.Neutral600,
            Font = UITheme.FontAuthLabel,
            BackColor = UITheme.White,
            UseMnemonic = false
        };
        accountLabel.TextChanged += (_, _) => RequestLayout();

        avatarUrlField = new ProfileFieldBox("Hoặc dùng URL ảnh (tùy chọn)", avatarTextBox);
        displayNameField = new ProfileFieldBox("Tên hiển thị", nameTextBox);
        emailField = new ProfileFieldBox("Email (chỉ đọc)", emailTextBox, readOnlyStyle: true);
        currentPasswordField = new ProfileFieldBox("Mật khẩu hiện tại", currentPassword);
        newPasswordField = new ProfileFieldBox("Mật khẩu mới", newPassword);
        confirmPasswordField = new ProfileFieldBox("Xác nhận mật khẩu mới", confirmPassword);
        fields.Add("AvatarUrl", avatarUrlField);
        fields.Add("DisplayName", displayNameField);
        fields.Add("CurrentPassword", currentPasswordField);
        fields.Add("NewPassword", newPasswordField);
        fields.Add("ConfirmPassword", confirmPasswordField);
        foreach (ProfileFieldBox field in fields.Values) field.LayoutChanged += (_, _) => RequestLayout();

        profileCard = new ProfileCard("Thông tin cá nhân") { Name = "personalInformationCard" };
        passwordCard = new ProfileCard("Bảo mật") { Name = "securityCard" };
        cardsHost = new Panel { Name = "profileCards", BackColor = UITheme.Neutral50, Margin = Padding.Empty };

        var avatarRow = new AvatarActionRow(avatarPanel, chooseAvatarButton, removeAvatarButton);
        var profileActions = new ActionRow(cancelButton, saveButton);
        var securityActions = new ActionRow(changeButton);
        var sessionActions = new ActionRow(logoutButton);

        var nameEmailRow = new FieldColumnsRow(displayNameField, emailField);
        var passwordPairRow = new FieldColumnsRow(newPasswordField, confirmPasswordField);

        profileCard.AddText("Cập nhật ảnh đại diện và tên hiển thị của bạn.", UITheme.FontAuthBody, UITheme.AuthTextSecondary, 8);
        profileCard.AddRow(avatarRow, 6, w => avatarRow.ArrangeRow(w));
        profileCard.AddText("JPEG hoặc PNG, tối đa 2 MiB. Ảnh chưa được lưu cho đến khi bạn bấm Lưu thay đổi.", UITheme.FontAuthBody, UITheme.AuthTextSecondary, 8);
        profileCard.AddField(avatarUrlField, 6);
        profileCard.AddText("Dùng URL HTTP/HTTPS. Nếu không có ảnh hoặc ảnh lỗi, hiển thị chữ viết tắt.", UITheme.FontAuthBody, UITheme.AuthTextSecondary, 10);
        profileCard.AddRow(nameEmailRow, 10, w => nameEmailRow.LayoutWidth(w));
        profileCard.AddRow(accountLabel, 10, w => Math.Max(S(20), MeasureWrapped(accountLabel.Text, accountLabel.Font, w)));
        profileCard.AddRow(profileActions, 0, w => profileActions.ArrangeRow(w));

        passwordCard.AddText("Đổi mật khẩu thành công sẽ đăng xuất và yêu cầu bạn đăng nhập lại.", UITheme.FontAuthBody, UITheme.AuthTextSecondary, 12);
        passwordCard.AddText("Đổi mật khẩu", UITheme.FontAuthBodySemibold, UITheme.AuthTextPrimary, 8);
        passwordCard.AddField(currentPasswordField, 10);
        passwordCard.AddRow(passwordPairRow, 8, w => passwordPairRow.LayoutWidth(w));
        passwordCard.AddRow(showPassword, 6, w => Math.Max(S(24), MeasureWrapped(showPassword.Text, showPassword.Font, w)));
        passwordCard.AddText(AuthUiHints.PasswordPolicyDescription, UITheme.FontAuthBody, UITheme.AuthTextSecondary, 10);
        passwordCard.AddRow(securityActions, 0, w => securityActions.ArrangeRow(w));
        passwordCard.AddDivider(12, 12);
        passwordCard.AddText("Phiên đăng nhập", UITheme.FontAuthBodySemibold, UITheme.AuthTextPrimary, 6);
        passwordCard.AddText("Đăng xuất khỏi CreatorFlow trên thiết bị này.", UITheme.FontAuthBody, UITheme.AuthTextSecondary, 8);
        passwordCard.AddRow(sessionActions, 0, w => sessionActions.ArrangeRow(w));

        cardsHost.Controls.Add(profileCard);
        cardsHost.Controls.Add(passwordCard);
        Controls.AddRange([titleLabel, subtitleLabel, messageLabel, cardsHost]);
        Ui.BindCaptions(this);
        Controls.Add(language);

        messageLabel.TextChanged += (_, _) =>
        {
            bool show = !string.IsNullOrWhiteSpace(messageLabel.Text);
            if (messageLabel.Visible != show) messageLabel.Visible = show;
            RequestLayout();
        };
        messageLabel.VisibleChanged += (_, _) => RequestLayout();
        SizeChanged += (_, _) => RequestLayout();
        HandleCreated += (_, _) => RequestLayout();
        DpiChangedAfterParent += (_, _) => RequestLayout();
        RequestLayout();
    }

    // ---------- Bố cục trang ----------

    private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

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
            int y = marginTop + AutoScrollPosition.Y;

            int titleH = MeasureLine(titleLabel.Text, titleLabel.Font);
            titleLabel.SetBounds(left, y, contentW, titleH);
            bool stacked = contentW < titleLabel.PreferredWidth + language.Width + S(16);
            language.Location = new Point(stacked ? left : left + contentW - language.Width, stacked ? y + titleH : y);
            language.BringToFront();
            y += (stacked ? titleH + language.Height : Math.Max(titleH, language.Height)) + S(2);
            int subtitleH = Math.Max(S(18), MeasureWrapped(subtitleLabel.Text, subtitleLabel.Font, contentW));
            subtitleLabel.SetBounds(left, y, contentW, subtitleH);
            y += subtitleH + S(12);

            if (!string.IsNullOrWhiteSpace(messageLabel.Text))
            {
                int msgH = messageLabel.MeasureHeight(contentW);
                messageLabel.SetBounds(left, y, contentW, msgH);
                y += msgH + S(12);
            }
            else
            {
                messageLabel.SetBounds(left, y, contentW, 1);
            }

            int gap = S(12);
            // Chừa chân trang 28px giống trang Bảng sản xuất (cột cao h - 16 + đệm dưới 12).
            int availH = Math.Max(0, ClientSize.Height - (y - AutoScrollPosition.Y) - S(28));
            bool wide = contentW >= S(960);
            if (wide)
            {
                int columnGap = S(20);
                int leftW = (int)Math.Round((contentW - columnGap) * 0.6);
                int rightW = contentW - columnGap - leftW;
                int h1 = profileCard.NaturalHeight(leftW);
                int h2 = passwordCard.NaturalHeight(rightW);
                int cardH = Math.Max(Math.Max(h1, h2), availH);
                cardsHost.SetBounds(left, y, contentW, cardH);
                profileCard.SetBounds(0, 0, leftW, cardH);
                passwordCard.SetBounds(leftW + columnGap, 0, rightW, cardH);
                profileCard.LayoutCard(leftW, cardH);
                passwordCard.LayoutCard(rightW, cardH);
                y += cardH;
            }
            else
            {
                int h1 = profileCard.NaturalHeight(contentW);
                int h2 = passwordCard.NaturalHeight(contentW);
                int totalH = h1 + gap + h2;
                if (availH > totalH)
                {
                    int extra = availH - totalH;
                    h1 += extra / 2;
                    h2 += extra - extra / 2;
                    totalH = availH;
                }
                cardsHost.SetBounds(left, y, contentW, totalH);
                profileCard.SetBounds(0, 0, contentW, h1);
                passwordCard.SetBounds(0, h1 + gap, contentW, h2);
                profileCard.LayoutCard(contentW, h1);
                passwordCard.LayoutCard(contentW, h2);
                y += totalH;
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
            else layoutRetryBudget = 0;
        }
    }

    private static int MeasureLine(string text, Font font)
    {
        return TextRenderer.MeasureText(text, font, Size.Empty,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Height + 2;
    }

    private static int MeasureWrapped(string text, Font font, int width)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        return TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), 0),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
    }

    private sealed class AvatarView : PictureBox
    {
        private readonly Label initialsSource;

        public AvatarView(Label sourceLabel)
        {
            initialsSource = sourceLabel;
            initialsSource.TextChanged += (_, _) => Invalidate();
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            SizeMode = PictureBoxSizeMode.Normal;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Parent?.BackColor ?? UITheme.White);

            int inset = Math.Max(1, DeviceDpi / 192);
            var bounds = new Rectangle(inset, inset,
                Math.Max(1, Width - inset * 2 - 1), Math.Max(1, Height - inset * 2 - 1));
            using (var fill = new SolidBrush(UITheme.Black))
                g.FillEllipse(fill, bounds);

            Image? image = Image;
            if (image is not null)
            {
                var state = g.Save();
                using var circle = new GraphicsPath();
                circle.AddEllipse(bounds);
                g.SetClip(circle, CombineMode.Intersect);
                g.DrawImage(image, bounds, new Rectangle(0, 0, image.Width, image.Height), GraphicsUnit.Pixel);
                g.Restore(state);
            }
            else
            {
                string initials = initialsSource.Text;
                if (string.IsNullOrEmpty(initials)) initials = "?";
                float emSize = Math.Max(8f, Height * 0.34f * 72f / DeviceDpi);
                using var font = new Font("Segoe UI Semibold", emSize, FontStyle.Regular, GraphicsUnit.Point);
                using var textBrush = new SolidBrush(UITheme.White);
                using var sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap
                };
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                var textRect = new RectangleF(bounds.X, bounds.Y - Height * 0.02f, bounds.Width, bounds.Height);
                g.DrawString(initials.ToUpperInvariant(), font, textBrush, textRect, sf);
            }

            using var pen = new Pen(UITheme.Neutral200, 1f);
            g.DrawEllipse(pen, bounds);
        }
    }

    private sealed class FieldColumnsRow : Panel
    {
        private readonly ProfileFieldBox left;
        private readonly ProfileFieldBox right;

        public FieldColumnsRow(ProfileFieldBox left, ProfileFieldBox right)
        {
            this.left = left;
            this.right = right;
            BackColor = UITheme.White;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
            Controls.Add(left);
            Controls.Add(right);
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        public int LayoutWidth(int width)
        {
            if (width <= 2) return 1;
            int gap = S(12);
            bool sideBySide = width >= S(380);
            if (sideBySide)
            {
                int colW = Math.Max(1, (width - gap) / 2);
                int lh = left.LayoutWidth(colW);
                int rh = right.LayoutWidth(width - gap - colW);
                left.SetBounds(0, 0, colW, lh);
                right.SetBounds(colW + gap, 0, width - gap - colW, rh);
                return Math.Max(lh, rh);
            }
            int topH = left.LayoutWidth(width);
            int bottomH = right.LayoutWidth(width);
            left.SetBounds(0, 0, width, topH);
            right.SetBounds(0, topH + S(10), width, bottomH);
            return topH + S(10) + bottomH;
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

    // ---------- Thành phần UI ----------

    private sealed class ProfileBanner : Label
    {
        private bool isError;

        public ProfileBanner()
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
            g.Clear(Parent?.BackColor ?? UITheme.Neutral50);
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

    private sealed class ProfileCard : Panel
    {
        private sealed class Row
        {
            public Control Control = null!;
            public Func<int, int>? Measure;
            public int TopGap;
            public int BottomGap;
        }

        private readonly string title;
        private readonly List<Row> rows = [];

        public ProfileCard(string title)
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

        public void AddRow(Control control, int bottomGap, Func<int, int>? measure = null, int topGap = 0)
        {
            rows.Add(new Row { Control = control, Measure = measure, TopGap = topGap, BottomGap = bottomGap });
            Controls.Add(control);
        }

        public void AddText(string text, Font font, Color color, int bottomGap)
        {
            var label = new Label
            {
                Text = text,
                AutoSize = false,
                Font = font,
                ForeColor = color,
                BackColor = UITheme.White,
                UseMnemonic = false
            };
            AddRow(label, bottomGap, w => MeasureWrapped(label.Text, font, w));
        }

        public void AddField(ProfileFieldBox field, int bottomGap)
        {
            AddRow(field, bottomGap, w => field.LayoutWidth(w));
        }

        public void AddDivider(int topGap, int bottomGap)
        {
            var line = new Panel { BackColor = UITheme.Neutral200, Margin = Padding.Empty, TabStop = false };
            AddRow(line, bottomGap, _ => Math.Max(1, S(1)), topGap);
        }

        public int NaturalHeight(int width) => ComputeLayout(width, apply: false, targetHeight: 0);

        public int LayoutCard(int width, int targetHeight = 0) => ComputeLayout(width, apply: true, targetHeight);

        private int ComputeLayout(int width, bool apply, int targetHeight)
        {
            if (width <= 2) return 1;
            int headerH = S(44);
            int padX = S(20);
            int padTop = S(14);
            int padBottom = S(20);
            int innerW = width - 2;
            int contentW = Math.Max(1, innerW - padX * 2);

            var visible = new List<Row>();
            foreach (Row row in rows)
                if (row.Control.Visible) visible.Add(row);

            int gapTotal = 0;
            for (int i = 0; i < visible.Count; i++)
                gapTotal += visible[i].TopGap + visible[i].BottomGap;
            int natural = headerH + padTop + padBottom + 1 + S(gapTotal);
            var heights = new int[visible.Count];
            for (int i = 0; i < visible.Count; i++)
            {
                Row row = visible[i];
                heights[i] = row.Measure is not null ? Math.Max(1, row.Measure(contentW)) : Math.Max(1, row.Control.Height);
                natural += heights[i];
            }
            if (!apply) return natural;

            int extra = Math.Max(0, targetHeight - natural);
            int gapCount = Math.Max(0, visible.Count - 1);
            int perGap = gapCount > 0 ? extra / gapCount : 0;
            int remainder = gapCount > 0 ? extra % gapCount : 0;

            int y = headerH + padTop;
            for (int i = 0; i < visible.Count; i++)
            {
                Row row = visible[i];
                if (i > 0)
                {
                    int add = perGap + (i <= remainder ? 1 : 0);
                    y += add;
                }
                y += S(row.TopGap);
                row.Control.SetBounds(padX, y, contentW, heights[i]);
                y += heights[i] + S(row.BottomGap);
            }
            Invalidate();
            return Math.Max(natural, targetHeight);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.Neutral50);

            int radius = S(12);
            int headerH = S(44);
            int pad = S(20);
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

            TextRenderer.DrawText(g, Ui.Label(title), UITheme.FontAuthBodySemibold,
                new Rectangle(pad, 0, Math.Max(1, Width - pad * 2), headerH),
                UITheme.AuthTextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    private sealed class AvatarActionRow : Panel
    {
        private readonly Control avatar;
        private readonly SettingsActionButton choose;
        private readonly SettingsActionButton remove;

        public AvatarActionRow(Control avatar, SettingsActionButton choose, SettingsActionButton remove)
        {
            this.avatar = avatar;
            this.choose = choose;
            this.remove = remove;
            BackColor = UITheme.White;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
            Controls.AddRange([avatar, choose, remove]);
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        public int ArrangeRow(int width)
        {
            int avatarSize = S(48);
            int btnH = S(40);
            int gap = S(8);
            int chooseW = Math.Max(S(96), choose.PreferredWidth);
            int removeW = Math.Max(S(76), remove.PreferredWidth);
            int buttonsX = avatarSize + S(16);
            avatar.SetBounds(0, 0, avatarSize, avatarSize);

            if (buttonsX + chooseW + gap + removeW > width)
            {
                int top = avatarSize + S(10);
                choose.SetBounds(0, top, chooseW, btnH);
                remove.SetBounds(chooseW + gap, top, removeW, btnH);
                return top + btnH;
            }

            int by = (avatarSize - btnH) / 2;
            choose.SetBounds(buttonsX, by, chooseW, btnH);
            remove.SetBounds(buttonsX + chooseW + gap, by, removeW, btnH);
            return avatarSize;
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

        public int ArrangeRow(int width)
        {
            int btnH = S(40);
            int gap = S(8);
            var widths = new int[buttons.Length];
            int total = 0;
            for (int i = 0; i < buttons.Length; i++)
            {
                widths[i] = Math.Max(S(88), buttons[i].PreferredWidth);
                total += widths[i] + (i > 0 ? gap : 0);
            }

            if (total > width)
            {
                int y = 0;
                for (int i = 0; i < buttons.Length; i++)
                {
                    buttons[i].SetBounds(Math.Max(0, width - widths[i]), y, widths[i], btnH);
                    y += btnH + gap;
                }
                return Math.Max(btnH, y - gap);
            }

            int x = Math.Max(0, width - total);
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].SetBounds(x, 0, widths[i], btnH);
                x += widths[i] + gap;
            }
            return btnH;
        }
    }

    private sealed class ProfileFieldBox : Panel
    {
        private readonly Label caption;
        private readonly InputSurface surface;
        private readonly Label error;
        private readonly TextBox textBox;
        private string errorText = string.Empty;

        public event EventHandler? LayoutChanged;

        public ProfileFieldBox(string captionText, TextBox box, bool readOnlyStyle = false)
        {
            textBox = box;
            BackColor = UITheme.White;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
            caption = new Label
            {
                Text = captionText,
                AutoSize = false,
                Font = UITheme.FontAuthLabel,
                ForeColor = UITheme.Neutral600,
                BackColor = UITheme.White,
                UseMnemonic = false
            };
            surface = new InputSurface(box, readOnlyStyle);
            error = new Label
            {
                AutoSize = false,
                Visible = false,
                Font = UITheme.FontAuthError,
                ForeColor = UITheme.Danger,
                BackColor = UITheme.White,
                UseMnemonic = false
            };
            Controls.AddRange([caption, surface, error]);
            textBox.TextChanged += (_, _) =>
            {
                if (errorText.Length > 0) SetError(null);
            };
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        public void SetError(string? message)
        {
            string next = message ?? string.Empty;
            if (next == errorText) return;
            errorText = next;
            error.Text = next;
            error.Visible = next.Length > 0;
            surface.SetError(next.Length > 0);
            LayoutChanged?.Invoke(this, EventArgs.Empty);
        }

        public int LayoutWidth(int width)
        {
            if (width <= 2) return 1;
            int captionH = Math.Max(S(16), MeasureLine(caption.Text, caption.Font));
            int hostH = S(40);
            caption.SetBounds(0, 0, width, captionH);
            int hostTop = captionH + S(4);
            surface.SetBounds(0, hostTop, width, hostH);
            int y = hostTop + hostH;
            if (errorText.Length > 0)
            {
                int eh = Math.Max(S(16), MeasureWrapped(errorText, error.Font, width));
                error.SetBounds(0, y + S(6), width, eh);
                y += S(6) + eh;
            }
            else
            {
                error.SetBounds(0, y, width, 1);
            }
            return y;
        }
    }

    private sealed class InputSurface : Panel
    {
        private readonly TextBox box;
        private readonly bool readOnly;
        private bool hovered;
        private bool hasError;
        private Color currentBorder = UITheme.Neutral300;
        private Color targetBorder = UITheme.Neutral300;

        public InputSurface(TextBox textBox, bool readOnlyStyle)
        {
            box = textBox;
            readOnly = readOnlyStyle;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
            Controls.Add(box);
            box.BorderStyle = BorderStyle.None;
            box.Font = UITheme.FontAuthBody;
            if (readOnly) box.TabStop = false;

            box.Enter += (_, _) => TransitionVisual(true);
            box.Leave += (_, _) => TransitionVisual(true);
            box.MouseEnter += (_, _) => { if (!hovered) { hovered = true; TransitionVisual(true); } };
            box.MouseLeave += (_, _) => { if (!ClientRectangle.Contains(PointToClient(Cursor.Position))) { hovered = false; TransitionVisual(true); } };
            box.EnabledChanged += (_, _) => SyncState();
            box.TextChanged += (_, _) => { if (hasError) SetError(false); };
            Click += (_, _) => { if (box.Enabled && box.CanFocus) box.Focus(); };
            MouseEnter += (_, _) => { if (!hovered) { hovered = true; TransitionVisual(true); } };
            MouseLeave += (_, _) => { if (!ClientRectangle.Contains(PointToClient(Cursor.Position))) { hovered = false; TransitionVisual(true); } };
            SizeChanged += (_, _) => PositionBox();
            DpiChangedAfterParent += (_, _) => { PositionBox(); Invalidate(); };
            SyncState();
            PositionBox();
        }

        private int S(int value) => (int)Math.Round(value * DeviceDpi / 96f);

        public void SetError(bool value)
        {
            if (hasError == value) return;
            hasError = value;
            TransitionVisual(false);
        }

        private Color BackgroundColor => !box.Enabled ? UITheme.Neutral100 : readOnly ? UITheme.Neutral50 : UITheme.White;
        private Color TextColor => !box.Enabled ? UITheme.Neutral400 : readOnly ? UITheme.Neutral600 : UITheme.AuthTextPrimary;

        private Color ResolveBorder()
        {
            if (hasError) return UITheme.Danger;
            if (readOnly) return UITheme.Neutral200;
            if (!box.Enabled) return UITheme.Neutral200;
            if (box.Focused) return UITheme.Neutral900;
            if (hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        public void SyncState()
        {
            Color bg = BackgroundColor;
            if (BackColor != bg) BackColor = bg;
            if (box.BackColor != bg) box.BackColor = bg;
            Color fg = TextColor;
            if (box.ForeColor != fg) box.ForeColor = fg;
            box.Cursor = readOnly ? Cursors.Default : Cursors.IBeam;
            TransitionVisual(false);
            PositionBox();
            Invalidate();
        }

        private void TransitionVisual(bool animate)
        {
            Color next = ResolveBorder();
            if (next.ToArgb() == targetBorder.ToArgb()) return;
            Color from = currentBorder;
            targetBorder = next;
            if (!animate || !IsHandleCreated)
            {
                currentBorder = targetBorder;
                Invalidate();
                return;
            }
            UiTheme.AnimateColor(this, from, next, c => { currentBorder = c; Invalidate(); }, 120);
        }

        private void PositionBox()
        {
            int padX = S(14);
            box.Width = Math.Max(10, ClientSize.Width - padX * 2);
            int top = Math.Max(2, (ClientSize.Height - box.Height) / 2);
            box.Location = new Point(padX, top);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Parent?.BackColor ?? UITheme.White);

            float scale = DeviceDpi / 96f;
            bool focused = !readOnly && box.Enabled && box.Focused;
            float strokeWidth = !hasError && focused ? 1.5f : 1f;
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
}
