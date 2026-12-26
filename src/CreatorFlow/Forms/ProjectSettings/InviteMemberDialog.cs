using CreatorFlow.Controls;
using CreatorFlow.Services.Backends;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.ProjectSettings;

/// <summary>
/// Wrapper mỏng của InviteMemberDialog cũ (SCRUM-26); nội dung và logic dùng chung nằm trong ProjectInvitationsPanel.
/// Luồng legacy ở BoardForm khi chưa có ProjectApiFacade vẫn mở được dialog này.
/// </summary>
public partial class InviteMemberDialog : Form
{
    private readonly ProjectInvitationsPanel invitationsPanel;
    private readonly CancellationTokenSource lifetime = new();

    /// <summary>Constructor không tham số CHỈ để Visual Studio Designer mở được form.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public InviteMemberDialog()
    {
        InitializeComponent();
        invitationsPanel = new ProjectInvitationsPanel(null) { Name = "invitationsPanel" };
        invitationsPanel.EnsureOwnerFormForStandalone();
        Controls.Add(invitationsPanel);
        ApplyMonochromeEditorialLayout();
    }

    public InviteMemberDialog(IInvitationBackend service, long projectId, string projectName)
    {
        InitializeComponent();
        invitationsPanel = new ProjectInvitationsPanel(service) { Name = "invitationsPanel" };
        invitationsPanel.EnsureOwnerFormForStandalone();
        Controls.Add(invitationsPanel);
        ApplyMonochromeEditorialLayout();
        Shown += async (_, _) => await invitationsPanel.LoadAsync(Models.Enums.ProjectRole.Owner, projectId, lifetime.Token);
    }

    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);

    private void ApplyMonochromeEditorialLayout()
    {
        if (IsDisposed) return;
        SuspendLayout();
        DoubleBuffered = true;
        Text = Ui.T("CreatorFlowInviteMember");
        BackColor = UITheme.White;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;

        int padX = S(24);
        int padTop = S(20);
        int innerW = S(680);
        int panelH = Math.Max(S(480), invitationsPanel.PreferredHeight(innerW));
        invitationsPanel.SetBounds(padX, padTop, innerW, panelH);
        invitationsPanel.ApplyLayout();
        btnClose.Location = new Point(padX + innerW - btnClose.Width, padTop + panelH + S(14));
        ClientSize = new Size(padX * 2 + innerW, btnClose.Bottom + padTop);
        ResumeLayout(true);
        PerformLayout();
        Invalidate(true);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        lifetime.Cancel();
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) lifetime.Dispose();
        base.Dispose(disposing);
    }
}
