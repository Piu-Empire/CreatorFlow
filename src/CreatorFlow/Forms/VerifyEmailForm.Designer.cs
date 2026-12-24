#nullable enable
using CreatorFlow.Controls;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms;

partial class VerifyEmailForm
{
    private System.ComponentModel.IContainer? components;
    private System.Windows.Forms.Timer cooldownTimer = null!;
    private TableLayoutPanel columns = null!, formColumn = null!, emailField = null!, codeField = null!;
    private AuthBrandingPanel brandingPanel = null!;
    private Panel formArea = null!, emailFieldBorder = null!, codeFieldBorder = null!, footerRow = null!;
    private FlowLayoutPanel resendRow = null!;
    private Label formTitle = null!, formSubtitle = null!, messageLabel = null!;
    private Label emailCaption = null!, emailError = null!, codeCaption = null!, codeError = null!;
    private TextBox emailTextBox = null!, codeTextBox = null!;
    private AuthPrimaryButton resetButton = null!;
    private LinkLabel resendLink = null!, backLink = null!;

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        cooldownTimer = new System.Windows.Forms.Timer(components) { Interval = 1000 };
        columns = new TableLayoutPanel();
        brandingPanel = new AuthBrandingPanel();
        formArea = new Panel();
        formColumn = new TableLayoutPanel();
        formTitle = new Label();
        formSubtitle = new Label();
        messageLabel = new Label();
        emailField = new TableLayoutPanel();
        emailCaption = new Label();
        emailFieldBorder = new Panel();
        emailTextBox = new TextBox();
        emailError = new Label();
        codeField = new TableLayoutPanel();
        codeCaption = new Label();
        codeFieldBorder = new Panel();
        codeTextBox = new TextBox();
        codeError = new Label();
        resendRow = new FlowLayoutPanel();
        resendLink = new LinkLabel();
        resetButton = new AuthPrimaryButton();
        footerRow = new Panel();
        backLink = new LinkLabel();

        columns.SuspendLayout();
        formArea.SuspendLayout();
        formColumn.SuspendLayout();
        SuspendLayout();

        columns.ColumnCount = 2;
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        columns.Controls.Add(brandingPanel, 0, 0);
        columns.Controls.Add(formArea, 1, 0);
        columns.Dock = DockStyle.Fill;
        columns.Margin = Padding.Empty;
        columns.RowCount = 1;
        columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        formArea.AutoScroll = true;
        formArea.BackColor = UITheme.Neutral50;
        formArea.Controls.Add(formColumn);
        formArea.Dock = DockStyle.Fill;
        formArea.Margin = Padding.Empty;

        formColumn.AutoSize = true;
        formColumn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        formColumn.BackColor = UITheme.White;
        formColumn.ColumnCount = 1;
        formColumn.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        formColumn.Padding = new Padding(40);
        formColumn.RowCount = 8;
        for (int i = 0; i < 8; i++) formColumn.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        formTitle.AutoSize = true;
        formTitle.Dock = DockStyle.Top;
        formTitle.Font = UITheme.FontAuthTitle;
        formTitle.ForeColor = UITheme.AuthTextPrimary;
        formTitle.Margin = new Padding(-3, 0, 0, 8);
        formTitle.Text = Ui.T("VerifyEmail");

        formSubtitle.AutoSize = true;
        formSubtitle.Dock = DockStyle.Top;
        formSubtitle.Font = UITheme.FontAuthBody;
        formSubtitle.ForeColor = UITheme.AuthTextSecondary;
        formSubtitle.Margin = new Padding(0, 0, 0, 32);
        formSubtitle.Text = Ui.T("EnterTheCodeSentToYourEmail");

        messageLabel.AutoSize = true;
        messageLabel.Dock = DockStyle.Top;
        messageLabel.Margin = new Padding(0, 0, 0, 16);
        messageLabel.MaximumSize = new Size(340, 0);
        messageLabel.Visible = false;

        // emailField (read-only) -> 20px
        BuildField(emailField, emailCaption, "Email", emailFieldBorder, emailTextBox, "", false, 0, emailError, 20);
        emailTextBox.ReadOnly = true;
        emailTextBox.Enabled = false;

        // codeField (OTP) -> 8px đến link gửi lại mã
        BuildField(codeField, codeCaption, Ui.T("VerificationCodeOTP"), codeFieldBorder, codeTextBox, "000000", true, 1, codeError, 8);
        codeTextBox.MaxLength = 12;

        // resendRow -> 28px đến nút chính
        resendRow.AutoSize = true;
        resendRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        resendRow.Dock = DockStyle.Top;
        resendRow.FlowDirection = FlowDirection.RightToLeft;
        resendRow.Margin = new Padding(0, 0, 0, 28);
        resendRow.WrapContents = false;

        resendLink.AutoSize = true;
        resendLink.Margin = Padding.Empty;
        resendLink.TabIndex = 2;
        resendLink.TabStop = true;
        resendLink.Text = Ui.T("ResendCode");
        resendRow.Controls.Add(resendLink);

        resetButton.AccessibleName = Ui.T("VerifyEmail");
        resetButton.Dock = DockStyle.Top;
        resetButton.Height = 44;
        resetButton.Margin = new Padding(0, 0, 0, 24);
        resetButton.TabIndex = 3;
        resetButton.Text = Ui.T("VerifyEmail");

        footerRow.AutoSize = true;
        footerRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        footerRow.Dock = DockStyle.Top;
        footerRow.Margin = Padding.Empty;

        backLink.AutoSize = true;
        backLink.TabIndex = 4;
        backLink.TabStop = true;
        backLink.Text = Ui.T("BackToSignIn");
        footerRow.Controls.Add(backLink);
        footerRow.SizeChanged += (_, _) =>
        {
            backLink.Left = Math.Max(0, (footerRow.ClientSize.Width - backLink.Width) / 2);
        };

        formColumn.Controls.Add(formTitle, 0, 0);
        formColumn.Controls.Add(formSubtitle, 0, 1);
        formColumn.Controls.Add(messageLabel, 0, 2);
        formColumn.Controls.Add(emailField, 0, 3);
        formColumn.Controls.Add(codeField, 0, 4);
        formColumn.Controls.Add(resendRow, 0, 5);
        formColumn.Controls.Add(resetButton, 0, 6);
        formColumn.Controls.Add(footerRow, 0, 7);

        AcceptButton = resetButton;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = UITheme.Neutral50;
        ClientSize = new Size(1120, 700);
        Controls.Add(columns);
        Font = UITheme.FontAuthBody;
        Name = "VerifyEmailForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = Ui.T("CreatorFlowVerifyEmail");

        columns.ResumeLayout(false);
        formArea.ResumeLayout(false);
        formArea.PerformLayout();
        formColumn.ResumeLayout(false);
        formColumn.PerformLayout();
        ResumeLayout(false);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) components?.Dispose();
        base.Dispose(disposing);
    }

    private static void BuildField(
        TableLayoutPanel field, Label caption, string labelText,
        Panel border, TextBox textBox, string placeholder, bool isOtp, int tabIndex,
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
        border.Height = isOtp ? 56 : 44;
        border.Margin = Padding.Empty;
        border.Name = "fieldBorder";

        textBox.AccessibleName = labelText;
        textBox.BorderStyle = BorderStyle.None;
        textBox.PlaceholderText = placeholder;
        textBox.TabIndex = tabIndex;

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
