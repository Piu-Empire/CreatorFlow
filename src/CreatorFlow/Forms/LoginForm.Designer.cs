using CreatorFlow.Controls;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms;

partial class LoginForm
{
    private TableLayoutPanel columns = null!, formColumn = null!, emailField = null!, passwordField = null!;
    private AuthBrandingPanel brandingPanel = null!;
    private Panel formArea = null!, emailBorder = null!, passwordBorder = null!, footerRow = null!;
    private FlowLayoutPanel forgotRow = null!, footerFlow = null!;
    private Label formTitle = null!, formSubtitle = null!, emailCaption = null!, passwordCaption = null!, emailError = null!, passwordError = null!;
    private Label messageLabel = null!, registerPrompt = null!;
    private TextBox emailTextBox = null!, passwordTextBox = null!;
    private AuthPrimaryButton loginButton = null!;
    private LinkLabel registerLink = null!, forgotLink = null!;

    private void InitializeComponent()
    {
        columns = new TableLayoutPanel();
        brandingPanel = new AuthBrandingPanel();
        formArea = new Panel();
        formColumn = new TableLayoutPanel();
        formTitle = new Label();
        formSubtitle = new Label();
        messageLabel = new Label();
        emailField = new TableLayoutPanel();
        emailCaption = new Label();
        emailBorder = new Panel();
        emailTextBox = new TextBox();
        emailError = new Label();
        passwordField = new TableLayoutPanel();
        passwordCaption = new Label();
        passwordBorder = new Panel();
        passwordTextBox = new TextBox();
        passwordError = new Label();
        forgotRow = new FlowLayoutPanel();
        forgotLink = new LinkLabel();
        loginButton = new AuthPrimaryButton();
        footerRow = new Panel();
        footerFlow = new FlowLayoutPanel();
        registerPrompt = new Label();
        registerLink = new LinkLabel();

        columns.SuspendLayout();
        formArea.SuspendLayout();
        formColumn.SuspendLayout();
        emailField.SuspendLayout();
        passwordField.SuspendLayout();
        forgotRow.SuspendLayout();
        footerRow.SuspendLayout();
        footerFlow.SuspendLayout();
        SuspendLayout();

        // columns (50 / 50)
        columns.ColumnCount = 2;
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        columns.Controls.Add(brandingPanel, 0, 0);
        columns.Controls.Add(formArea, 1, 0);
        columns.Dock = DockStyle.Fill;
        columns.Margin = Padding.Empty;
        columns.Name = "columns";
        columns.RowCount = 1;
        columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // brandingPanel
        brandingPanel.Name = "brandingPanel";
        brandingPanel.TabIndex = 0;

        // formArea (#FAFAFA)
        formArea.AutoScroll = true;
        formArea.BackColor = UITheme.Neutral50;
        formArea.Controls.Add(formColumn);
        formArea.Dock = DockStyle.Fill;
        formArea.Margin = Padding.Empty;
        formArea.Name = "formArea";

        // formColumn (Card 420px, padding 40px)
        formColumn.AutoSize = true;
        formColumn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        formColumn.BackColor = UITheme.White;
        formColumn.ColumnCount = 1;
        formColumn.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        formColumn.Name = "formColumn";
        formColumn.Padding = new Padding(40);
        formColumn.RowCount = 8;
        for (int i = 0; i < 8; i++) formColumn.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // formTitle -> 8px
        formTitle.AutoSize = true;
        formTitle.Dock = DockStyle.Top;
        formTitle.Font = UITheme.FontAuthTitle;
        formTitle.ForeColor = UITheme.AuthTextPrimary;
        formTitle.Margin = new Padding(-3, 0, 0, 8);
        formTitle.Name = "formTitle";
        formTitle.Padding = Padding.Empty;
        formTitle.Text = "Chào mừng trở lại";

        // formSubtitle -> 32px
        formSubtitle.AutoSize = true;
        formSubtitle.Dock = DockStyle.Top;
        formSubtitle.Font = UITheme.FontAuthBody;
        formSubtitle.ForeColor = UITheme.AuthTextSecondary;
        formSubtitle.Margin = new Padding(0, 0, 0, 32);
        formSubtitle.Name = "formSubtitle";
        formSubtitle.Padding = Padding.Empty;
        formSubtitle.Text = "Đăng nhập vào không gian làm việc của bạn";

        // messageLabel (banner trên trường đầu)
        messageLabel.AutoSize = true;
        messageLabel.Dock = DockStyle.Top;
        messageLabel.Margin = new Padding(0, 0, 0, 16);
        messageLabel.MaximumSize = new Size(340, 0);
        messageLabel.Name = "messageLabel";
        messageLabel.Visible = false;

        // emailField -> 20px
        emailField.AutoSize = true;
        emailField.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        emailField.ColumnCount = 1;
        emailField.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        emailField.Dock = DockStyle.Top;
        emailField.Margin = new Padding(0, 0, 0, 20);
        emailField.Name = "emailField";
        emailField.RowCount = 3;
        emailField.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        emailField.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        emailField.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        emailCaption.AutoSize = true;
        emailCaption.Dock = DockStyle.Top;
        emailCaption.Font = UITheme.FontAuthLabel;
        emailCaption.ForeColor = UITheme.Neutral600;
        emailCaption.Margin = new Padding(0, 0, 0, 8);
        emailCaption.Name = "emailCaption";
        emailCaption.Text = "Email";

        emailBorder.Controls.Add(emailTextBox);
        emailBorder.Dock = DockStyle.Top;
        emailBorder.Height = 44;
        emailBorder.Margin = Padding.Empty;
        emailBorder.Name = "fieldBorder";

        emailTextBox.AccessibleName = "Email";
        emailTextBox.BorderStyle = BorderStyle.None;
        emailTextBox.Name = "emailTextBox";
        emailTextBox.PlaceholderText = "ten@example.com";
        emailTextBox.TabIndex = 0;

        emailError.AutoSize = true;
        emailError.Dock = DockStyle.Top;
        emailError.Font = UITheme.FontAuthError;
        emailError.ForeColor = UITheme.Danger;
        emailError.Margin = new Padding(0, 4, 0, 0);
        emailError.MaximumSize = new Size(340, 0);
        emailError.Name = "fieldError";
        emailError.Visible = false;

        emailField.Controls.Add(emailCaption, 0, 0);
        emailField.Controls.Add(emailBorder, 0, 1);
        emailField.Controls.Add(emailError, 0, 2);

        // passwordField -> 8px (đến Quên mật khẩu?)
        passwordField.AutoSize = true;
        passwordField.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        passwordField.ColumnCount = 1;
        passwordField.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        passwordField.Dock = DockStyle.Top;
        passwordField.Margin = new Padding(0, 0, 0, 8);
        passwordField.Name = "passwordField";
        passwordField.RowCount = 3;
        passwordField.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        passwordField.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        passwordField.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        passwordCaption.AutoSize = true;
        passwordCaption.Dock = DockStyle.Top;
        passwordCaption.Font = UITheme.FontAuthLabel;
        passwordCaption.ForeColor = UITheme.Neutral600;
        passwordCaption.Margin = new Padding(0, 0, 0, 8);
        passwordCaption.Name = "passwordCaption";
        passwordCaption.Text = "Mật khẩu";

        passwordBorder.Controls.Add(passwordTextBox);
        passwordBorder.Dock = DockStyle.Top;
        passwordBorder.Height = 44;
        passwordBorder.Margin = Padding.Empty;
        passwordBorder.Name = "fieldBorder";

        passwordTextBox.AccessibleName = Ui.T("Password");
        passwordTextBox.BorderStyle = BorderStyle.None;
        passwordTextBox.Name = "passwordTextBox";
        passwordTextBox.PlaceholderText = "Nhập mật khẩu";
        passwordTextBox.TabIndex = 1;
        passwordTextBox.UseSystemPasswordChar = true;

        passwordError.AutoSize = true;
        passwordError.Dock = DockStyle.Top;
        passwordError.Font = UITheme.FontAuthError;
        passwordError.ForeColor = UITheme.Danger;
        passwordError.Margin = new Padding(0, 4, 0, 0);
        passwordError.MaximumSize = new Size(340, 0);
        passwordError.Name = "fieldError";
        passwordError.Visible = false;

        passwordField.Controls.Add(passwordCaption, 0, 0);
        passwordField.Controls.Add(passwordBorder, 0, 1);
        passwordField.Controls.Add(passwordError, 0, 2);

        // forgotRow (căn phải) -> 28px đến nút chính
        forgotRow.AutoSize = true;
        forgotRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        forgotRow.Dock = DockStyle.Top;
        forgotRow.FlowDirection = FlowDirection.RightToLeft;
        forgotRow.Margin = new Padding(0, 0, 0, 28);
        forgotRow.Name = "forgotRow";
        forgotRow.WrapContents = false;

        forgotLink.AutoSize = true;
        forgotLink.Enabled = false;
        forgotLink.Margin = Padding.Empty;
        forgotLink.Name = "forgotLink";
        forgotLink.TabIndex = 2;
        forgotLink.TabStop = true;
        forgotLink.Text = "Quên mật khẩu?";
        forgotRow.Controls.Add(forgotLink);

        // loginButton (full-width 44px) -> 24px đến dòng link cuối
        loginButton.AccessibleName = Ui.T("SignIn");
        loginButton.Dock = DockStyle.Top;
        loginButton.Height = 44;
        loginButton.Margin = new Padding(0, 0, 0, 24);
        loginButton.Name = "loginButton";
        loginButton.TabIndex = 3;
        loginButton.Text = "Đăng nhập";

        // footerRow ("Chưa có tài khoản? Đăng ký" căn giữa card)
        footerRow.AutoSize = true;
        footerRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        footerRow.Dock = DockStyle.Top;
        footerRow.Margin = Padding.Empty;
        footerRow.Name = "footerRow";

        footerFlow.AutoSize = true;
        footerFlow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        footerFlow.Margin = Padding.Empty;
        footerFlow.Name = "footerFlow";
        footerFlow.WrapContents = false;

        registerPrompt.AutoSize = true;
        registerPrompt.Font = UITheme.FontAuthBody;
        registerPrompt.ForeColor = UITheme.AuthTextSecondary;
        registerPrompt.Margin = new Padding(0, 0, 4, 0);
        registerPrompt.Text = "Chưa có tài khoản?";

        registerLink.AutoSize = true;
        registerLink.Margin = Padding.Empty;
        registerLink.Name = "registerLink";
        registerLink.TabIndex = 4;
        registerLink.TabStop = true;
        registerLink.Text = "Đăng ký";

        footerFlow.Controls.Add(registerPrompt);
        footerFlow.Controls.Add(registerLink);
        footerRow.Controls.Add(footerFlow);
        footerRow.SizeChanged += (_, _) =>
        {
            footerFlow.Left = Math.Max(0, (footerRow.ClientSize.Width - footerFlow.Width) / 2);
        };

        formColumn.Controls.Add(formTitle, 0, 0);
        formColumn.Controls.Add(formSubtitle, 0, 1);
        formColumn.Controls.Add(messageLabel, 0, 2);
        formColumn.Controls.Add(emailField, 0, 3);
        formColumn.Controls.Add(passwordField, 0, 4);
        formColumn.Controls.Add(forgotRow, 0, 5);
        formColumn.Controls.Add(loginButton, 0, 6);
        formColumn.Controls.Add(footerRow, 0, 7);

        // LoginForm
        AcceptButton = loginButton;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = UITheme.Neutral50;
        ClientSize = new Size(1120, 700);
        Controls.Add(columns);
        Font = UITheme.FontAuthBody;
        Name = "LoginForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "CreatorFlow — Đăng nhập";

        columns.ResumeLayout(false);
        formArea.ResumeLayout(false);
        formArea.PerformLayout();
        formColumn.ResumeLayout(false);
        formColumn.PerformLayout();
        emailField.ResumeLayout(false);
        emailField.PerformLayout();
        passwordField.ResumeLayout(false);
        passwordField.PerformLayout();
        forgotRow.ResumeLayout(false);
        forgotRow.PerformLayout();
        footerRow.ResumeLayout(false);
        footerRow.PerformLayout();
        footerFlow.ResumeLayout(false);
        footerFlow.PerformLayout();
        ResumeLayout(false);
    }
}
