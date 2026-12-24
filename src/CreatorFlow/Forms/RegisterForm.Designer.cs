using CreatorFlow.Controls;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms;

partial class RegisterForm
{
    private TableLayoutPanel columns = null!, formColumn = null!, nameField = null!, emailField = null!, passwordField = null!, confirmField = null!;
    private AuthBrandingPanel brandingPanel = null!;
    private Panel formArea = null!, nameFieldBorder = null!, emailFieldBorder = null!, passwordFieldBorder = null!, confirmFieldBorder = null!, footerRow = null!;
    private FlowLayoutPanel footerFlow = null!;
    private Label formTitle = null!, formSubtitle = null!, messageLabel = null!, loginPrompt = null!;
    private Label nameCaption = null!, emailCaption = null!, passwordCaption = null!, confirmCaption = null!;
    private Label nameError = null!, emailError = null!, passwordError = null!, confirmError = null!;
    private TextBox nameTextBox = null!, emailTextBox = null!, passwordTextBox = null!, confirmTextBox = null!;
    private AuthPrimaryButton registerButton = null!;
    private LinkLabel loginLink = null!;

    private void InitializeComponent()
    {
        columns = new TableLayoutPanel();
        brandingPanel = new AuthBrandingPanel();
        formArea = new Panel();
        formColumn = new TableLayoutPanel();
        formTitle = new Label();
        formSubtitle = new Label();
        messageLabel = new Label();
        nameField = new TableLayoutPanel();
        nameCaption = new Label();
        nameFieldBorder = new Panel();
        nameTextBox = new TextBox();
        nameError = new Label();
        emailField = new TableLayoutPanel();
        emailCaption = new Label();
        emailFieldBorder = new Panel();
        emailTextBox = new TextBox();
        emailError = new Label();
        passwordField = new TableLayoutPanel();
        passwordCaption = new Label();
        passwordFieldBorder = new Panel();
        passwordTextBox = new TextBox();
        passwordError = new Label();
        confirmField = new TableLayoutPanel();
        confirmCaption = new Label();
        confirmFieldBorder = new Panel();
        confirmTextBox = new TextBox();
        confirmError = new Label();
        registerButton = new AuthPrimaryButton();
        footerRow = new Panel();
        footerFlow = new FlowLayoutPanel();
        loginPrompt = new Label();
        loginLink = new LinkLabel();

        columns.SuspendLayout();
        formArea.SuspendLayout();
        formColumn.SuspendLayout();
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

        brandingPanel.Name = "brandingPanel";

        formArea.AutoScroll = true;
        formArea.BackColor = UITheme.Neutral50;
        formArea.Controls.Add(formColumn);
        formArea.Dock = DockStyle.Fill;
        formArea.Margin = Padding.Empty;
        formArea.Name = "formArea";

        formColumn.AutoSize = true;
        formColumn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        formColumn.BackColor = UITheme.White;
        formColumn.ColumnCount = 1;
        formColumn.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        formColumn.Name = "formColumn";
        formColumn.Padding = new Padding(40);
        formColumn.RowCount = 9;
        for (int i = 0; i < 9; i++) formColumn.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        formTitle.AutoSize = true;
        formTitle.Dock = DockStyle.Top;
        formTitle.Font = UITheme.FontAuthTitle;
        formTitle.ForeColor = UITheme.AuthTextPrimary;
        formTitle.Margin = new Padding(-3, 0, 0, 8);
        formTitle.Text = Ui.T("CreateAccount");

        formSubtitle.AutoSize = true;
        formSubtitle.Dock = DockStyle.Top;
        formSubtitle.Font = UITheme.FontAuthBody;
        formSubtitle.ForeColor = UITheme.AuthTextSecondary;
        formSubtitle.Margin = new Padding(0, 0, 0, 32);
        formSubtitle.Text = Ui.T("StartYourCreativeWorkspace");

        messageLabel.AutoSize = true;
        messageLabel.Dock = DockStyle.Top;
        messageLabel.Margin = new Padding(0, 0, 0, 16);
        messageLabel.MaximumSize = new Size(340, 0);
        messageLabel.Name = "messageLabel";
        messageLabel.Visible = false;

        BuildField(nameField, nameCaption, Ui.T("FullName"), nameFieldBorder, nameTextBox, Ui.T("AlexSmith"), false, 0, nameError, 20);
        BuildField(emailField, emailCaption, "Email", emailFieldBorder, emailTextBox, "ten@example.com", false, 1, emailError, 20);
        BuildField(passwordField, passwordCaption, Ui.T("Password"), passwordFieldBorder, passwordTextBox, Ui.T("AtLeast8Characters"), true, 2, passwordError, 20);
        BuildField(confirmField, confirmCaption, Ui.T("ConfirmPassword"), confirmFieldBorder, confirmTextBox, Ui.T("RepeatPassword"), true, 3, confirmError, 28);

        registerButton.AccessibleName = Ui.T("CreateAccount");
        registerButton.Dock = DockStyle.Top;
        registerButton.Height = 44;
        registerButton.Margin = new Padding(0, 0, 0, 24);
        registerButton.Name = "registerButton";
        registerButton.TabIndex = 4;
        registerButton.Text = Ui.T("CreateAccount");

        footerRow.AutoSize = true;
        footerRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        footerRow.Dock = DockStyle.Top;
        footerRow.Margin = Padding.Empty;

        footerFlow.AutoSize = true;
        footerFlow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        footerFlow.Margin = Padding.Empty;
        footerFlow.WrapContents = false;

        loginPrompt.AutoSize = true;
        loginPrompt.Font = UITheme.FontAuthBody;
        loginPrompt.ForeColor = UITheme.AuthTextSecondary;
        loginPrompt.Margin = new Padding(0, 0, 4, 0);
        loginPrompt.Text = Ui.T("AlreadyHaveAnAccount");

        loginLink.AutoSize = true;
        loginLink.Margin = Padding.Empty;
        loginLink.Name = "loginLink";
        loginLink.TabIndex = 5;
        loginLink.TabStop = true;
        loginLink.Text = Ui.T("SignIn");

        footerFlow.Controls.Add(loginPrompt);
        footerFlow.Controls.Add(loginLink);
        footerRow.Controls.Add(footerFlow);
        footerRow.SizeChanged += (_, _) =>
        {
            footerFlow.Left = Math.Max(0, (footerRow.ClientSize.Width - footerFlow.Width) / 2);
        };

        formColumn.Controls.Add(formTitle, 0, 0);
        formColumn.Controls.Add(formSubtitle, 0, 1);
        formColumn.Controls.Add(messageLabel, 0, 2);
        formColumn.Controls.Add(nameField, 0, 3);
        formColumn.Controls.Add(emailField, 0, 4);
        formColumn.Controls.Add(passwordField, 0, 5);
        formColumn.Controls.Add(confirmField, 0, 6);
        formColumn.Controls.Add(registerButton, 0, 7);
        formColumn.Controls.Add(footerRow, 0, 8);

        AcceptButton = registerButton;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = UITheme.Neutral50;
        ClientSize = new Size(1120, 700);
        Controls.Add(columns);
        Font = UITheme.FontAuthBody;
        Name = "RegisterForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = Ui.T("CreatorFlowSignUp");

        columns.ResumeLayout(false);
        formArea.ResumeLayout(false);
        formArea.PerformLayout();
        formColumn.ResumeLayout(false);
        formColumn.PerformLayout();
        ResumeLayout(false);
    }

    private static void BuildField(
        TableLayoutPanel field, Label caption, string labelText,
        Panel border, TextBox textBox, string placeholder, bool isPassword, int tabIndex,
        Label errorLabel, int bottomGap)
    {
        field.AutoSize = true;
        field.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        field.ColumnCount = 1;
        field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        field.Dock = DockStyle.Top;
        field.Margin = new Padding(0, 0, 0, bottomGap);
        field.RowCount = 3;
        field.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        field.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        field.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        caption.AutoSize = true;
        caption.Dock = DockStyle.Top;
        caption.Font = UITheme.FontAuthLabel;
        caption.ForeColor = UITheme.Neutral600;
        caption.Margin = new Padding(0, 0, 0, 8);
        caption.Text = labelText;

        border.Controls.Add(textBox);
        border.Dock = DockStyle.Top;
        border.Height = 44;
        border.Margin = Padding.Empty;
        border.Name = "fieldBorder";

        textBox.AccessibleName = labelText;
        textBox.BorderStyle = BorderStyle.None;
        textBox.PlaceholderText = placeholder;
        textBox.TabIndex = tabIndex;
        textBox.UseSystemPasswordChar = isPassword;

        errorLabel.AutoSize = true;
        errorLabel.Dock = DockStyle.Top;
        errorLabel.Font = UITheme.FontAuthError;
        errorLabel.ForeColor = UITheme.Danger;
        errorLabel.Margin = new Padding(0, 4, 0, 0);
        errorLabel.MaximumSize = new Size(340, 0);
        errorLabel.Name = "fieldError";
        errorLabel.Visible = false;

        field.Controls.Add(caption, 0, 0);
        field.Controls.Add(border, 0, 1);
        field.Controls.Add(errorLabel, 0, 2);
    }
}
