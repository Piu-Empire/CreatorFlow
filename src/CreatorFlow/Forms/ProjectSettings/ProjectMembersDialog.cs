using CreatorFlow.Contracts.Projects;
using CreatorFlow.Controls;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.ProjectSettings;

/// <summary>
/// Wrapper mỏng giữ tương thích cho luồng mở popup cũ; toàn bộ nội dung và nghiệp vụ nằm trong ProjectMembersPanel.
/// </summary>
public sealed partial class ProjectMembersDialog : Form
{
    private readonly ProjectApiFacade projects;
    private readonly long projectId;
    private readonly ProjectMembersPanel membersPanel;
    private readonly CancellationTokenSource lifetime = new();

    public ProjectMembersDialog(ProjectApiFacade projects, long projectId, string projectName)
    {
        this.projects = projects;
        this.projectId = projectId;
        InitializeComponent();
        Font = UITheme.FontBody;
        BackColor = UITheme.White;

        membersPanel = new ProjectMembersPanel(projects) { Name = "membersPanel" };
        Controls.Add(membersPanel);

        ApplyMonochromeEditorialLayout();
        AccessibleName = Text;

        reload.Click += async (_, _) => await LoadMembersAsync();
        close.Click += (_, _) => Close();
        Shown += async (_, _) => await LoadMembersAsync();
        FormClosed += (_, _) => lifetime.Cancel();
    }

    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);

    private void ApplyMonochromeEditorialLayout()
    {
        if (IsDisposed) return;
        SuspendLayout();
        DoubleBuffered = true;
        Text = Ui.T("CreatorFlowProjectMembers");
        BackColor = UITheme.White;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;

        int padX = S(24);
        int padTop = S(20);
        int innerW = S(680);
        membersPanel.SetBounds(padX, padTop, innerW, S(440));
        membersPanel.ApplyLayout();
        int btnY = padTop + membersPanel.Height + S(16);
        reload.Location = new Point(padX + innerW - S(100) - S(12) - reload.Width, btnY);
        close.Location = new Point(padX + innerW - close.Width, btnY);
        ClientSize = new Size(padX * 2 + innerW, btnY + reload.Height + padTop);
        ResumeLayout(true);
        PerformLayout();
        Invalidate(true);
    }

    private void AddMember(ProjectMemberResponse member) => membersPanel.AddMember(member);

    private async Task LoadMembersAsync()
    {
        if (projects is null) return;
        var current = projects.Context.Current;
        var role = current is { } ctx && ctx.ProjectId == projectId ? ctx.Role : Models.Enums.ProjectRole.Creator;
        await membersPanel.LoadAsync(role, projectId, lifetime.Token);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) lifetime.Cancel();
        base.Dispose(disposing);
    }
}
