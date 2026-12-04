using CreatorFlow.Controls;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms;

partial class ForgotPasswordForm
{
    private TableLayoutPanel columns = null!, formColumn = null!, emailField = null!;
    private AuthBrandingPanel brandingPanel = null!;
    private Panel formArea = null!, emailFieldBorder = null!, footerRow = null!;
    private Label formTitle = null!, formSubtitle = null!, messageLabel = null!, emailCaption = null!, emailError = null!;
    private TextBox emailTextBox = null!;
    private AuthPrimaryButton sendButton = null!;
    private LinkLabel backLink = null!;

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
        emailFieldBorder = new Panel();
        emailTextBox = new TextBox();
        emailError = new Label();
        sendButton = new AuthPrimaryButton();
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
        columns.Name = "columns";
        columns.RowCount = 1;
        columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        brandingPanel.Name = "brandingPanel";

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
        formColumn.RowCount = 6;
        for (int i = 0; i < 6; i++) formColumn.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        formTitle.AutoSize = true;
        formTitle.Dock = DockStyle.Top;
        formTitle.Font = UITheme.FontAuthTitle;
        formTitle.ForeColor = UITheme.AuthTextPrimary;
        formTitle.Margin = new Padding(-3, 0, 0, 8);
        formTitle.Text = "Quên mật khẩu";

        formSubtitle.AutoSize = true;
        formSubtitle.Dock = DockStyle.Top;
        formSubtitle.Font = UITheme.FontAuthBody;
        formSubtitle.ForeColor = UITheme.AuthTextSecondary;
        formSubtitle.Margin = new Padding(0, 0, 0, 32);
        formSubtitle.Text = "Nhập email tài khoản để nhận mã xác nhận";

        messageLabel.AutoSize = true;
        messageLabel.Dock = DockStyle.Top;
        messageLabel.Margin = new Padding(0, 0, 0, 16);
        messageLabel.MaximumSize = new Size(340, 0);
        messageLabel.Visible = false;

        emailField.AutoSize = true;
        emailField.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        emailField.ColumnCount = 1;
        emailField.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        emailField.Dock = DockStyle.Top;
        emailField.Margin = new Padding(0, 0, 0, 28);
        emailField.RowCount = 3;
        emailField.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        emailField.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        emailField.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        emailCaption.AutoSize = true;
        emailCaption.Dock = DockStyle.Top;
        emailCaption.Font = UITheme.FontAuthLabel;
        emailCaption.ForeColor = UITheme.Neutral600;
        emailCaption.Margin = new Padding(0, 0, 0, 8);
        emailCaption.Text = "Email";

        emailFieldBorder.Controls.Add(emailTextBox);
        emailFieldBorder.Dock = DockStyle.Top;
        emailFieldBorder.Height = 44;
        emailFieldBorder.Margin = Padding.Empty;
        emailFieldBorder.Name = "fieldBorder";

        emailTextBox.AccessibleName = "Email";
        emailTextBox.BorderStyle = BorderStyle.None;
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
        emailField.Controls.Add(emailFieldBorder, 0, 1);
        emailField.Controls.Add(emailError, 0, 2);

        sendButton.AccessibleName = "Gửi mã xác nhận";
        sendButton.Dock = DockStyle.Top;
        sendButton.Height = 44;
        sendButton.Margin = new Padding(0, 0, 0, 24);
        sendButton.Name = "sendButton";
        sendButton.TabIndex = 1;
        sendButton.Text = "Gửi mã xác nhận";

        footerRow.AutoSize = true;
        footerRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        footerRow.Dock = DockStyle.Top;
        footerRow.Margin = Padding.Empty;

        backLink.AutoSize = true;
        backLink.Name = "backLink";
        backLink.TabIndex = 2;
        backLink.TabStop = true;
        backLink.Text = "← Quay lại đăng nhập";
        footerRow.Controls.Add(backLink);
        footerRow.SizeChanged += (_, _) =>
        {
            backLink.Left = Math.Max(0, (footerRow.ClientSize.Width - backLink.Width) / 2);
        };

        formColumn.Controls.Add(formTitle, 0, 0);
        formColumn.Controls.Add(formSubtitle, 0, 1);
        formColumn.Controls.Add(messageLabel, 0, 2);
        formColumn.Controls.Add(emailField, 0, 3);
        formColumn.Controls.Add(sendButton, 0, 4);
        formColumn.Controls.Add(footerRow, 0, 5);

        AcceptButton = sendButton;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = UITheme.Neutral50;
        ClientSize = new Size(1120, 700);
        Controls.Add(columns);
        Font = UITheme.FontAuthBody;
        Name = "ForgotPasswordForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "CreatorFlow — Quên mật khẩu";

        columns.ResumeLayout(false);
        formArea.ResumeLayout(false);
        formArea.PerformLayout();
        formColumn.ResumeLayout(false);
        formColumn.PerformLayout();
        ResumeLayout(false);
    }
}
