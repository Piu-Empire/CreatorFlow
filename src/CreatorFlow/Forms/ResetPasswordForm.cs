using CreatorFlow.Controls;
using CreatorFlow.Helpers;
using CreatorFlow.Services;

namespace CreatorFlow.Forms;

public partial class ResetPasswordForm : Form
{
    private AuthApiFacade? _authService;
    private string _email = string.Empty;
    private Guid _requestId;
    private CancellationTokenSource? _pending;
    private bool _closing;
    private long _resendAt;
    private readonly Dictionary<string, Panel> fields = new();
    public event Action<string>? LoginRequested;
    public event Action<string, string>? PasswordReset;

    public ResetPasswordForm()
    {
        InitializeComponent();
        ConfigureDesignableControls();
    }

    public ResetPasswordForm(AuthApiFacade authService, string email, Guid requestId) : this()
    {
        _authService = authService;
        _email = email;
        _requestId = requestId;
        emailTextBox.Text = email;
        StartCooldown();
    }

    private void ConfigureDesignableControls()
    {
        UiTheme.StyleAuthCard(formColumn);
        UiTheme.StyleAuthBanner(messageLabel);
        AuthenticationLayout.ConfigureResponsiveLayout(columns, brandingPanel, formArea, formColumn);

        UiTheme.StyleField(emailFieldBorder, emailTextBox);
        UiTheme.StyleField(codeFieldBorder, codeTextBox, isOtp: true);
        UiTheme.StyleField(passwordFieldBorder, passwordTextBox, isPassword: true);
        UiTheme.StyleField(confirmFieldBorder, confirmTextBox, isPassword: true);
        UiTheme.StyleAuthLink(resendLink, bold: false);
        UiTheme.StyleAuthLink(backLink, bold: false);

        fields.Add("Code", codeField);
        fields.Add("NewPassword", passwordField);
        fields.Add("ConfirmPassword", confirmField);

        resetButton.Click += ResetButton_Click;
        resendLink.LinkClicked += ResendLink_Click;
        backLink.LinkClicked += BackLink_LinkClicked;
        cooldownTimer.Tick += CooldownTimer_Tick;

        emailTextBox.TextChanged += (_, _) => ClearFieldAndBanner(emailField);
        codeTextBox.TextChanged += (_, _) => ClearFieldAndBanner(fields["Code"]);
        passwordTextBox.TextChanged += (_, _) => ClearFieldAndBanner(fields["NewPassword"]);
        confirmTextBox.TextChanged += (_, _) => ClearFieldAndBanner(fields["ConfirmPassword"]);
    }

    private void ClearFieldAndBanner(Panel field)
    {
        UiTheme.SetFieldError(field, null);
        if (messageLabel.Tag is AuthBannerKind.Error) UiTheme.ShowBanner(messageLabel, null, AuthBannerKind.Info);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        codeTextBox.Focus();
    }

    private void BackLink_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e) =>
        LoginRequested?.Invoke(_email);

    private void CooldownTimer_Tick(object? sender, EventArgs e) => UpdateCooldown();

    private async void ResetButton_Click(object? sender, EventArgs e)
    {
        if (_closing || _pending is not null || _authService is null) return;
        using var cancellation = new CancellationTokenSource();
        _pending = cancellation;
        SetBusy(true);
        foreach (Panel field in fields.Values) UiTheme.SetFieldError(field, null);
        UiTheme.ShowBanner(messageLabel, null, AuthBannerKind.Info);
        try
        {
            PasswordResetResult result = await _authService.ResetPasswordAsync(_requestId,
                codeTextBox.Text, passwordTextBox.Text, confirmTextBox.Text, cancellation.Token);
            if (_closing || IsDisposed || cancellation.IsCancellationRequested) return;
            if (result.Succeeded)
            {
                ClearSecrets();
                PasswordReset?.Invoke(_email, result.Message);
                return;
            }
            UiTheme.ShowBanner(messageLabel, result.Message, AuthBannerKind.Error);
            if (result.ErrorField is { } key && fields.TryGetValue(key, out Panel? field))
                UiTheme.SetFieldError(field, result.Message);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        finally { _pending = null; if (!_closing && !IsDisposed) SetBusy(false); }
    }

    private async void ResendLink_Click(object? sender, LinkLabelLinkClickedEventArgs e)
    {
        if (_closing || _pending is not null || Environment.TickCount64 < _resendAt || _authService is null) return;
        using var cancellation = new CancellationTokenSource();
        _pending = cancellation;
        SetBusy(true);
        UiTheme.ShowBanner(messageLabel, null, AuthBannerKind.Info);
        try
        {
            PasswordResetResult result = await _authService.ResendPasswordResetAsync(_email, cancellation.Token);
            if (_closing || IsDisposed || cancellation.IsCancellationRequested) return;
            UiTheme.ShowBanner(messageLabel, result.Message, result.Succeeded ? AuthBannerKind.Success : AuthBannerKind.Error);
            if (result.Succeeded && result.RequestId is { } requestId)
            {
                _requestId = requestId;
                codeTextBox.Clear();
                UiTheme.SetFieldError(fields["Code"], null);
                StartCooldown();
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        finally { _pending = null; if (!_closing && !IsDisposed) SetBusy(false); }
    }

    private void StartCooldown()
    {
        _resendAt = Environment.TickCount64 + AuthUiHints.ResendSeconds * 1000L;
        cooldownTimer.Start();
        UpdateCooldown();
    }

    private void UpdateCooldown()
    {
        long seconds = Math.Max(0, (_resendAt - Environment.TickCount64 + 999) / 1000);
        resendLink.Text = seconds > 0 ? string.Format(Ui.T("ResetPasswordForm_ResendInS"), seconds) : "Gửi lại mã";
        resendLink.Enabled = seconds == 0 && _pending is null;
        if (seconds == 0) cooldownTimer.Stop();
    }

    private void SetBusy(bool busy)
    {
        resetButton.SetLoading(busy, Ui.T("Resetting"));
        backLink.Enabled = !busy;
        codeTextBox.Enabled = passwordTextBox.Enabled = confirmTextBox.Enabled = !busy;
        UseWaitCursor = busy;
        UpdateCooldown();
    }

    private void ClearSecrets()
    {
        codeTextBox.Clear();
        passwordTextBox.Clear();
        confirmTextBox.Clear();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.Cancel) return;
        _closing = true;
        _pending?.Cancel();
        cooldownTimer.Stop();
        ClearSecrets();
    }
}
