using System.Net.Mail;
using CreatorFlow.Contracts.Invitations;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services.Backends;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Helpers;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Tab LờI mờI inline: chỉ Owner gọi API lịch sử lờI mờI và gửi mờI; non-owner thấy giải thích rõ lý do,
/// không gọi endpoint chỉ-Owner (tránh 403 làm lỗi phiên). Backend null hiển thị trạng thái dịch vụ không khả dụng.
/// </summary>
internal sealed class ProjectInvitationsPanel : ProjectSettingsCardPanel, IProjectSettingsTabPanel
{
    private enum MessageKind { Info, Success, Error }

    private readonly IInvitationBackend? service;
    private CancellationTokenSource loadTokens = new();
    private long projectId;
    private int loadVersion;
    private bool isOwner = true;
    private bool canInvite = true;
    private bool mutating;
    private bool loadedOnce;
    private bool cacheInvalidated;
    private long loadedProjectId;
    private ProjectRole loadedRole;

    private TextBox? txtEmail;
    private Panel? emailBorder;
    private ComboBox? cboRole;
    private ProjectActionButton? btnInvite;
    private Label? formMessage;
    private Label? listTitle;
    private ListView? lvInvitations;
    private bool disposingState;

    public event Action<string>? MessageRequested;
    public event Action? ContentChanged;

    public ProjectInvitationsPanel(IInvitationBackend? service) : base("Invitations")
    {
        this.service = service;
    }

    // Chỉ wrapper InviteMemberDialog dùng để dựng sẵn form khi chưa chạy LoadAsync (test layout / Designer).
    internal void EnsureOwnerFormForStandalone()
    {
        if (IsDisposed || lvInvitations is not null) return;
        isOwner = true;
        ClearRows();
        BuildOwnerForm();
    }

    public bool IsLoadedFor(long id, ProjectRole role) =>
        loadedOnce && !cacheInvalidated && loadedProjectId == id && loadedRole == role;

    public void InvalidateCache() => cacheInvalidated = true;

    public void ClearContent()
    {
        loadTokens.Cancel();
        loadTokens.Dispose();
        loadTokens = new CancellationTokenSource();
        loadVersion++;
        loadedOnce = false;
        cacheInvalidated = false;
        loadedProjectId = 0;
        projectId = 0;
        ClearRows();
    }

    public async Task LoadAsync(ProjectRole role, long id, CancellationToken token)
    {
        loadTokens.Cancel();
        loadTokens.Dispose();
        loadTokens = CancellationTokenSource.CreateLinkedTokenSource(token);
        CancellationToken loadToken = loadTokens.Token;
        projectId = id;
        isOwner = role == ProjectRole.Owner;
        canInvite = isOwner && service is not null;
        int version = ++loadVersion;
        loadedProjectId = id;
        loadedRole = role;

        ClearRows();
        if (!isOwner)
        {
            // Non-owner không gọi GetInvitations: hiển thị rõ lý do tab chưa dùng được cho vai trò này.
            AddTextRow("SettingsInvitationsOwnerOnlyReason", UITheme.AuthTextSecondary, UITheme.FontAuthBody, 0);
            loadedOnce = true;
            cacheInvalidated = false;
            ApplyLayout();
            ContentChanged?.Invoke();
            return;
        }

        BuildOwnerForm();
        SetFormEnabled(false);
        ShowMessage(Ui.T("LoadingInvitations2"), MessageKind.Info);

        if (service is null)
        {
            ShowUnavailable();
            loadedOnce = true;
            cacheInvalidated = false;
            ApplyLayout();
            ContentChanged?.Invoke();
            return;
        }

        try
        {
            var invitations = await Task.Run(() => service.GetInvitations(id));
            if (IsDisposed || loadToken.IsCancellationRequested || version != loadVersion || id != projectId || !isOwner) return;
            PopulateInvitations(invitations);
            ShowMessage(null, MessageKind.Info);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            if (!IsCurrentLoad(version, id)) return;
            canInvite = false;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (ContentValidationException ex)
        {
            if (!IsCurrentLoad(version, id)) return;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (InvalidOperationException)
        {
            if (!IsCurrentLoad(version, id)) return;
            ShowMessage(Ui.T("SettingsInvitationsLoadFailed"), MessageKind.Error);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!IsCurrentLoad(version, id)) return;
            ShowMessage(Ui.T("CouldNotLoadInvitations") + Ui.Error(ex), MessageKind.Error);
        }
        finally
        {
            if (IsCurrentLoad(version, id))
            {
                SetFormEnabled(canInvite && service is not null);
                loadedOnce = true;
                cacheInvalidated = false;
                ApplyLayout();
                ContentChanged?.Invoke();
            }
        }
    }

    private bool IsCurrentLoad(int version, long id) =>
        !IsDisposed && version == loadVersion && id == projectId && isOwner;

    private void ShowUnavailable()
    {
        AddTextRow("SettingsInvitationsUnavailable", UITheme.Danger);
        if (lvInvitations is not null) lvInvitations.Items.Clear();
        UpdateListTitle();
        ShowMessage(Ui.T("SettingsInvitationsUnavailable"), MessageKind.Error);
        SetFormEnabled(false);
    }

    private void BuildOwnerForm()
    {
        AddTextRow("SettingsInvitationsIntro", UITheme.AuthTextSecondary, UITheme.FontAuthBody, 10);

        AddTextRow("InviteeEmail", UITheme.Neutral600, UITheme.FontAuthLabel, 4);
        txtEmail = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.White,
            MaxLength = 255,
            Enabled = canInvite && service is not null
        };
        emailBorder = new Panel { Height = S(40), MinimumSize = new Size(0, S(40)), BackColor = UITheme.White, Padding = new Padding(S(10), S(10), S(10), 0) };
        emailBorder.Controls.Add(txtEmail);
        UiTheme.StyleField(emailBorder, txtEmail);
        emailBorder.Height = S(40);
        AddRow(emailBorder, 12);

        AddTextRow("ProjectRole", UITheme.Neutral600, UITheme.FontAuthLabel, 4);
        cboRole = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            IntegralHeight = false,
            Size = new Size(S(220), S(40)),
            Enabled = canInvite && service is not null
        };
        cboRole.Items.Add(new Ui.Choice("Creator", RoleText("Creator")));
        cboRole.Items.Add(new Ui.Choice("Manager", RoleText("Manager")));
        cboRole.SelectedIndex = 0;
        btnInvite = new ProjectActionButton
        {
            Text = Ui.T("SendInvitation"),
            Size = new Size(S(148), S(40)),
            Style = RoundButtonStyle.Primary,
            Font = UITheme.FontAuthBodySemibold,
            Enabled = canInvite && service is not null,
            Margin = Padding.Empty
        };
        btnInvite.Click += async (_, _) => await SendInvitationAsync();
        txtEmail.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SendInvitationAsync();
            }
        };
        var actionRow = new Panel { Height = S(40), MinimumSize = new Size(0, S(40)), BackColor = UITheme.White };
        var roleSurface = new RoundedSurfacePanel
        {
            Size = new Size(S(220), S(40)),
            Location = new Point(0, 0),
            Radius = S(8),
            FillColor = UITheme.White,
            BackColor = UITheme.White,
            BorderColor = UITheme.Neutral300,
            BorderWidth = 1f
        };
        roleSurface.AttachSprintStyleCombo(new Panel { BackColor = UITheme.White }, cboRole);
        btnInvite.Location = new Point(S(236), 0);
        actionRow.Controls.Add(roleSurface);
        actionRow.Controls.Add(btnInvite);
        AddRow(actionRow, 10);

        formMessage = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(S(760), 0),
            Font = UITheme.FontAuthError,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            UseMnemonic = false
        };
        TrackLabel(formMessage, string.Empty);
        formMessage.Text = string.Empty;
        AddRow(formMessage, 12);

        listTitle = new Label
        {
            AutoSize = true,
            Font = UITheme.FontAuthLabel,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            UseMnemonic = false,
            Text = string.Format(Ui.T("InviteMemberDialog_SentInvitations"), 0)
        };
        AddRow(listTitle, 6);

        lvInvitations = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            Font = UITheme.FontAuthBody,
            BackColor = UITheme.White,
            ForeColor = UITheme.AuthTextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Height = S(190),
            MinimumSize = new Size(0, S(190)),
            UseCompatibleStateImageBehavior = false
        };
        lvInvitations.Columns.Add("Email", S(210));
        lvInvitations.Columns.Add(Ui.T("Role"), S(110));
        lvInvitations.Columns.Add(Ui.T("Status"), S(110));
        lvInvitations.Columns.Add(Ui.T("InviteExpiryHeading"), S(150));
        AddRow(lvInvitations, 0);
        SetFormEnabled(canInvite && service is not null && !mutating);
    }

    private void PopulateInvitations(IReadOnlyList<InvitationResponse> invitations)
    {
        if (lvInvitations is null) return;
        lvInvitations.Items.Clear();
        foreach (var invitation in invitations) lvInvitations.Items.Add(ToItem(invitation));
        UpdateListTitle();
    }

    private async Task SendInvitationAsync()
    {
        ShowMessage(null, MessageKind.Info);
        if (!isOwner || mutating || service is null || IsDisposed || projectId <= 0 ||
            txtEmail is null || cboRole?.SelectedItem is not Ui.Choice selected) return;

        string email = txtEmail.Text.Trim();
        if (email.Length == 0 || !MailAddress.TryCreate(email, out MailAddress? parsed) ||
            !string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase))
        {
            ShowMessage(Ui.T(email.Length == 0 ? "EnterAnInvitationEmail" : "InvalidEmailAddress"), MessageKind.Error);
            txtEmail.Focus();
            return;
        }

        mutating = true;
        int version = loadVersion;
        long targetProject = projectId;
        SetFormEnabled(false);
        ShowMessage(Ui.T("SavingChanges"), MessageKind.Info);
        try
        {
            InvitationResponse created = await Task.Run(() => service.Invite(targetProject, email, selected.Code));
            if (!IsCurrentLoad(version, targetProject)) return;
            lvInvitations?.Items.Insert(0, ToItem(created));
            UpdateListTitle();
            txtEmail.Clear();
            ShowMessage(string.Format(Ui.T("InviteMemberDialog_InvitationSentToStatus"), created.InvitedEmail,
                RoleText(created.Role), StatusText(created.Status)), MessageKind.Success);
            string successText = formMessage?.Text ?? string.Empty;
            if (successText.Length > 0) MessageRequested?.Invoke(successText);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            if (!IsCurrentLoad(version, targetProject)) return;
            canInvite = false;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (ContentValidationException ex)
        {
            if (!IsCurrentLoad(version, targetProject)) return;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (InvalidOperationException)
        {
            if (!IsCurrentLoad(version, targetProject)) return;
            ShowMessage(Ui.T("SettingsInvitationsLoadFailed"), MessageKind.Error);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!IsCurrentLoad(version, targetProject)) return;
            ShowMessage(Ui.T("CouldNotSendInvitation") + Ui.Error(ex), MessageKind.Error);
        }
        finally
        {
            mutating = false;
            if (IsCurrentLoad(version, targetProject)) SetFormEnabled(canInvite && service is not null);
        }
    }

    private void SetFormEnabled(bool enabled)
    {
        if (txtEmail is { IsDisposed: false }) txtEmail.Enabled = enabled && !mutating;
        if (cboRole is { IsDisposed: false }) cboRole.Enabled = enabled && !mutating;
        if (btnInvite is { IsDisposed: false }) btnInvite.Enabled = enabled && !mutating;
    }

    private void UpdateListTitle()
    {
        if (listTitle is { IsDisposed: false } && lvInvitations is not null)
            listTitle.Text = string.Format(Ui.T("InviteMemberDialog_SentInvitations"), lvInvitations.Items.Count);
    }

    private void ShowMessage(string? text, MessageKind kind)
    {
        if (formMessage is null || formMessage.IsDisposed) return;
        formMessage.ForeColor = kind switch
        {
            MessageKind.Error => UITheme.Danger,
            MessageKind.Success => UITheme.Success,
            _ => UITheme.Neutral600
        };
        formMessage.Text = text ?? string.Empty;
    }

    private static ListViewItem ToItem(InvitationResponse invitation)
    {
        var item = new ListViewItem(invitation.InvitedEmail);
        item.SubItems.Add(RoleText(invitation.Role));
        item.SubItems.Add(StatusText(invitation.Status));
        item.SubItems.Add(invitation.ExpiresAt.ToLocalTime().ToString(Ui.DatePattern + " HH:mm"));
        return item;
    }

    private static string RoleText(string role) => role switch
    {
        "Manager" => Ui.T("Manager"),
        "Creator" => Ui.T("Creator"),
        _ => role
    };

    private static string StatusText(string status) => status switch
    {
        "Pending" => Ui.T("Pending"),
        "Accepted" => Ui.T("Accepted"),
        "Rejected" => Ui.T("Declined"),
        "Expired" => Ui.T("Expired"),
        "Cancelled" => Ui.T("Cancelled"),
        _ => status
    };

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (disposingState) return;
            disposingState = true;
            try { loadTokens.Cancel(); } catch (ObjectDisposedException) { }
            loadTokens.Dispose();
        }
        base.Dispose(disposing);
    }
}
