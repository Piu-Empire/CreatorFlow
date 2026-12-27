using CreatorFlow.Controls;
using CreatorFlow.Helpers;
using CreatorFlow.Services;

namespace CreatorFlow.Forms;

public partial class LoginForm : Form
{
    private readonly AuthApiFacade? _authService;
    private CancellationTokenSource? _loginCancellation;
    private bool _isClosing;
    private bool _resetAvailable;
    private CancellationTokenSource? _readinessCancellation;

    public event EventHandler? LoginSucceeded;
    public event EventHandler? RegisterRequested;
    public event Action<string>? ForgotPasswordRequested;
    public event Action<string>? EmailVerificationRequested;

    public LoginForm()
    {
        InitializeComponent();
        ConfigureDesignableControls();
        Ui.BindCaptions(this);
        Ui.Observe(this, () =>
        {
            passwordTextBox.AccessibleName = Ui.T("Password");
            loginButton.AccessibleName = Ui.T("SignIn");
        });
        var picker = Ui.LanguagePicker();
        Controls.Add(picker);
        picker.BringToFront();
        void PlacePicker() => picker.Location = new Point(Math.Max(0, ClientSize.Width - picker.Width - 24), 16);
        SizeChanged += (_, _) => PlacePicker();
        picker.SizeChanged += (_, _) => PlacePicker();
        PlacePicker();
    }

    public LoginForm(AuthApiFacade authService, string? email = null, string? message = null) : this()
    {
        _authService = authService;
        emailTextBox.Text = email ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(message))
        {
            UiTheme.ShowBanner(messageLabel, message, AuthBannerKind.Success);
        }
    }

    private void ConfigureDesignableControls()
    {
        UiTheme.StyleAuthCard(formColumn);
        UiTheme.StyleAuthBanner(messageLabel);
        AuthenticationLayout.ConfigureResponsiveLayout(columns, brandingPanel, formArea, formColumn);

        UiTheme.StyleField(emailBorder, emailTextBox);
        UiTheme.StyleField(passwordBorder, passwordTextBox, isPassword: true);
        UiTheme.StyleAuthLink(forgotLink, bold: false);
        UiTheme.StyleAuthLink(registerLink, bold: true);

        forgotLink.LinkClicked += ForgotLink_LinkClicked;
        registerLink.LinkClicked += RegisterLink_LinkClicked;
        loginButton.Click += LoginButton_Click;

        emailTextBox.TextChanged += (_, _) =>
        {
            UiTheme.SetFieldError(emailField, null);
            if (messageLabel.Tag is AuthBannerKind.Error) UiTheme.ShowBanner(messageLabel, null, AuthBannerKind.Info);
        };
        passwordTextBox.TextChanged += (_, _) =>
        {
            UiTheme.SetFieldError(passwordField, null);
            if (messageLabel.Tag is AuthBannerKind.Error) UiTheme.ShowBanner(messageLabel, null, AuthBannerKind.Info);
        };
    }

    private void ForgotLink_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e) =>
        ForgotPasswordRequested?.Invoke(emailTextBox.Text.Trim());

    private void RegisterLink_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e) =>
        RegisterRequested?.Invoke(this, EventArgs.Empty);

    private async void LoginButton_Click(object? sender, EventArgs e) =>
        await SubmitLoginAsync(token => _authService!.LoginAsync(emailTextBox.Text, passwordTextBox.Text, token));

    private async Task SubmitLoginAsync(Func<CancellationToken, Task<LoginResult>> login)
    {
        if (_loginCancellation is not null || _isClosing)
        {
            return;
        }

        using var cancellation = new CancellationTokenSource();
        _loginCancellation = cancellation;
        SetBusy(true);
        UiTheme.SetFieldError(emailField, null);
        UiTheme.SetFieldError(passwordField, null);
        UiTheme.ShowBanner(messageLabel, null, AuthBannerKind.Info);

        try
        {
            if (_authService is null) return;
            LoginResult result = await login(cancellation.Token);

            if (_isClosing || IsDisposed || cancellation.IsCancellationRequested)
            {
                return;
            }

            passwordTextBox.Clear();
            if (result.VerificationEmail is { } verificationEmail)
            {
                EmailVerificationRequested?.Invoke(verificationEmail);
                return;
            }
            if (result.Succeeded)
            {
                LoginSucceeded?.Invoke(this, EventArgs.Empty);
                return;
            }

            UiTheme.ShowBanner(messageLabel, result.ErrorMessage, AuthBannerKind.Error);
            UiTheme.SetFieldError(emailField, string.Empty);
            UiTheme.SetFieldError(passwordField, string.Empty);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // Closing the form cancels the pending login without showing an error.
        }
        finally
        {
            _loginCancellation = null;
            if (!_isClosing && !IsDisposed)
            {
                SetBusy(false);
                passwordTextBox.Focus();
            }
        }
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (string.IsNullOrWhiteSpace(emailTextBox.Text)) emailTextBox.Focus();
        else passwordTextBox.Focus();

        if (_authService is null) return;
        using var cancellation = new CancellationTokenSource();
        _readinessCancellation = cancellation;
        try
        {
            bool available = await _authService.IsPasswordResetAvailableAsync(cancellation.Token);
            if (!_isClosing && !IsDisposed && !cancellation.IsCancellationRequested)
            {
                _resetAvailable = available;
                forgotLink.Enabled = available && _loginCancellation is null;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        finally { _readinessCancellation = null; }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (!e.Cancel)
        {
            _isClosing = true;
            _loginCancellation?.Cancel();
            _readinessCancellation?.Cancel();
            passwordTextBox.Clear();
        }
    }

    private void SetBusy(bool busy)
    {
        loginButton.SetLoading(busy, Ui.T("SigningIn"));
#if DEBUG
        if (_devActions is not null) _devActions.Enabled = !busy;
#endif
        emailTextBox.Enabled = !busy;
        passwordTextBox.Enabled = !busy;
        registerLink.Enabled = !busy;
        forgotLink.Enabled = !busy && _resetAvailable;
        UseWaitCursor = busy;
    }
}
