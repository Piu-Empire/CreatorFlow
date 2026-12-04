using CreatorFlow.Controls;
using CreatorFlow.Helpers;
using CreatorFlow.Services;

namespace CreatorFlow.Forms;

public partial class RegisterForm : Form
{
    private AuthApiFacade? _authService;
    private CancellationTokenSource? _pending;
    private bool _closing;
    private bool _verificationAvailable;
    private CancellationTokenSource? _readiness;
    private readonly Dictionary<string, Panel> fields = new();
    public event EventHandler? LoginRequested;
    public event Action<string>? Registered;

    public RegisterForm()
    {
        InitializeComponent();
        ConfigureDesignableControls();
    }

    public RegisterForm(AuthApiFacade authService) : this()
    {
        _authService = authService;
        registerButton.Enabled = false;
    }

    private void ConfigureDesignableControls()
    {
        UiTheme.StyleAuthCard(formColumn);
        UiTheme.StyleAuthBanner(messageLabel);
        AuthenticationLayout.ConfigureResponsiveLayout(columns, brandingPanel, formArea, formColumn);

        UiTheme.StyleField(nameFieldBorder, nameTextBox);
        UiTheme.StyleField(emailFieldBorder, emailTextBox);
        UiTheme.StyleField(passwordFieldBorder, passwordTextBox, isPassword: true);
        UiTheme.StyleField(confirmFieldBorder, confirmTextBox, isPassword: true);
        UiTheme.StyleAuthLink(loginLink, bold: true);

        fields.Add("DisplayName", nameField);
        fields.Add("Email", emailField);
        fields.Add("Password", passwordField);
        fields.Add("ConfirmPassword", confirmField);

        registerButton.Click += RegisterButton_Click;
        loginLink.LinkClicked += LoginLink_LinkClicked;

        nameTextBox.TextChanged += (_, _) => ClearFieldAndBanner(nameField);
        emailTextBox.TextChanged += (_, _) => ClearFieldAndBanner(emailField);
        passwordTextBox.TextChanged += (_, _) => ClearFieldAndBanner(passwordField);
        confirmTextBox.TextChanged += (_, _) => ClearFieldAndBanner(confirmField);

        registerButton.Enabled = false;
    }

    private void ClearFieldAndBanner(Panel field)
    {
        UiTheme.SetFieldError(field, null);
        if (messageLabel.Tag is AuthBannerKind.Error) UiTheme.ShowBanner(messageLabel, null, AuthBannerKind.Info);
    }

    private void LoginLink_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e) =>
        LoginRequested?.Invoke(this, EventArgs.Empty);

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        nameTextBox.Focus();

        if (_authService is null) return;
        using var cancellation = new CancellationTokenSource();
        _readiness = cancellation;
        try
        {
            _verificationAvailable = await _authService.IsEmailVerificationAvailableAsync(cancellation.Token);
            if (_closing || IsDisposed) return;
            registerButton.Enabled = _verificationAvailable && _pending is null;
            if (!_verificationAvailable)
                UiTheme.ShowBanner(messageLabel, "Đăng ký chưa sẵn sàng: cần cấu hình email và schema xác minh.", AuthBannerKind.Error);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        finally { _readiness = null; }
    }

    private async void RegisterButton_Click(object? sender, EventArgs e)
    {
        if (_pending is not null || _closing || !_verificationAvailable || _authService is null) return;
        using var cancellation = new CancellationTokenSource();
        _pending = cancellation;
        SetBusy(true);
        foreach (Panel field in fields.Values) UiTheme.SetFieldError(field, null);
        UiTheme.ShowBanner(messageLabel, null, AuthBannerKind.Info);
        try
        {
            UserOperationResult result = await _authService.RegisterAsync(
                nameTextBox.Text, emailTextBox.Text, passwordTextBox.Text, confirmTextBox.Text, cancellation.Token);
            if (_closing || IsDisposed || cancellation.IsCancellationRequested) return;
            if (result.Succeeded)
            {
                passwordTextBox.Clear();
                confirmTextBox.Clear();
                Registered?.Invoke(emailTextBox.Text.Trim());
                return;
            }
            UiTheme.ShowBanner(messageLabel, result.ErrorMessage, AuthBannerKind.Error);
            if (result.ErrorField is { } key && fields.TryGetValue(key, out Panel? field))
                UiTheme.SetFieldError(field, result.ErrorMessage);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        finally
        {
            _pending = null;
            if (!_closing && !IsDisposed) SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        foreach (TextBox field in new[] { nameTextBox, emailTextBox, passwordTextBox, confirmTextBox })
            field.Enabled = !busy;
        registerButton.SetLoading(busy, "Đang tạo tài khoản…");
        if (!busy) registerButton.Enabled = _verificationAvailable;
        loginLink.Enabled = !busy;
        UseWaitCursor = busy;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.Cancel) return;
        _closing = true;
        _pending?.Cancel();
        _readiness?.Cancel();
        passwordTextBox.Clear();
        confirmTextBox.Clear();
    }
}
