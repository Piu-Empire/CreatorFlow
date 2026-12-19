#nullable disable
using CreatorFlow.Controls;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.ProjectSettings;

partial class ProjectMembersDialog
{
    // Dispose(bool) đã có trong ProjectMembersDialog.cs nên không khai báo lại ở đây.

    #region Windows Form Designer generated code

    private void InitializeComponent()
    {
        headingLabel = new Label();
        projectLabel = new Label();
        headerDivider = new Panel();
        noticePanel = new Panel();
        noticeText = new Label();
        listLabel = new Label();
        listHost = new Panel();
        listViewport = new Panel();
        members = new TableLayoutPanel();
        membersScrollBar = new ThinScrollBarControl();
        message = new Label();
        footerDivider = new Panel();
        reload = new ProjectActionButton();
        close = new ProjectActionButton();
        noticePanel.SuspendLayout();
        listHost.SuspendLayout();
        listViewport.SuspendLayout();
        SuspendLayout();
        //
        // headingLabel
        //
        headingLabel.AutoSize = true;
        headingLabel.Location = new Point(26, 24);
        headingLabel.Name = "headingLabel";
        headingLabel.TabIndex = 0;
        headingLabel.Text = "Thành viên Project";
        //
        // projectLabel
        //
        projectLabel.AutoEllipsis = true;
        projectLabel.Location = new Point(28, 76);
        projectLabel.Name = "projectLabel";
        projectLabel.TabIndex = 1;
        projectLabel.UseMnemonic = false;
        //
        // headerDivider
        //
        headerDivider.BackColor = UITheme.Neutral200;
        headerDivider.Location = new Point(28, 108);
        headerDivider.Name = "headerDivider";
        headerDivider.Size = new Size(544, 1);
        headerDivider.TabIndex = 2;
        //
        // noticePanel
        //
        noticePanel.BackColor = UITheme.White;
        noticePanel.Controls.Add(noticeText);
        noticePanel.Location = new Point(28, 125);
        noticePanel.Name = "noticePanel";
        noticePanel.Size = new Size(544, 44);
        noticePanel.TabIndex = 3;
        noticePanel.Paint += NoticePanel_Paint;
        //
        // noticeText
        //
        noticeText.BackColor = UITheme.Neutral50;
        noticeText.Location = new Point(44, 1);
        noticeText.Name = "noticeText";
        noticeText.Size = new Size(486, 42);
        noticeText.TabIndex = 0;
        noticeText.Text = "Chỉ Owner có thể đổi vai trò hoặc gỡ thành viên. Mỗi Project lưu vai trò riêng và phải luôn giữ ít nhất một Owner.";
        noticeText.TextAlign = ContentAlignment.MiddleLeft;
        noticeText.UseMnemonic = false;
        //
        // listLabel
        //
        listLabel.AutoSize = true;
        listLabel.Location = new Point(28, 185);
        listLabel.Name = "listLabel";
        listLabel.TabIndex = 4;
        listLabel.Text = "Danh sách thành viên (0)";
        listLabel.UseMnemonic = false;
        //
        // listHost
        //
        listHost.BackColor = UITheme.White;
        listHost.Controls.Add(listViewport);
        listHost.Location = new Point(28, 211);
        listHost.Name = "listHost";
        listHost.Size = new Size(544, 160);
        listHost.TabIndex = 5;
        listHost.Paint += ListHost_Paint;
        //
        // listViewport
        //
        listViewport.BackColor = UITheme.White;
        listViewport.Controls.Add(members);
        listViewport.Controls.Add(membersScrollBar);
        listViewport.Location = new Point(1, 1);
        listViewport.Name = "listViewport";
        listViewport.Size = new Size(542, 158);
        listViewport.TabIndex = 0;
        //
        // members
        //
        members.BackColor = UITheme.White;
        members.ColumnCount = 1;
        members.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        members.Location = new Point(0, 0);
        members.Margin = new Padding(0);
        members.Name = "members";
        members.RowCount = 0;
        members.Size = new Size(528, 1);
        members.TabIndex = 0;
        //
        // membersScrollBar
        //
        membersScrollBar.BackColor = UITheme.White;
        membersScrollBar.Location = new Point(529, 4);
        membersScrollBar.Name = "membersScrollBar";
        membersScrollBar.Size = new Size(12, 150);
        membersScrollBar.TabIndex = 1;
        membersScrollBar.TabStop = false;
        //
        // message
        //
        message.AutoEllipsis = true;
        message.Location = new Point(28, 385);
        message.Name = "message";
        message.Size = new Size(544, 18);
        message.TabIndex = 6;
        message.TextAlign = ContentAlignment.MiddleLeft;
        message.UseMnemonic = false;
        message.Visible = false;
        //
        // footerDivider
        //
        footerDivider.BackColor = UITheme.Neutral200;
        footerDivider.Location = new Point(28, 415);
        footerDivider.Name = "footerDivider";
        footerDivider.Size = new Size(544, 1);
        footerDivider.TabIndex = 7;
        //
        // reload
        //
        reload.AccessibleName = "Tải lại danh sách thành viên";
        reload.Location = new Point(360, 432);
        reload.Name = "reload";
        reload.Size = new Size(100, 40);
        reload.Style = RoundButtonStyle.Secondary;
        reload.TabIndex = 8;
        reload.Text = "Tải lại";
        //
        // close
        //
        close.DialogResult = DialogResult.Cancel;
        close.Location = new Point(472, 432);
        close.Name = "close";
        close.Size = new Size(100, 40);
        close.Style = RoundButtonStyle.Primary;
        close.TabIndex = 9;
        close.Text = "Đóng";
        //
        // ProjectMembersDialog
        //
        AutoScaleMode = AutoScaleMode.None;
        BackColor = UITheme.White;
        CancelButton = close;
        ClientSize = new Size(600, 500);
        Controls.Add(headingLabel);
        Controls.Add(projectLabel);
        Controls.Add(headerDivider);
        Controls.Add(noticePanel);
        Controls.Add(listLabel);
        Controls.Add(listHost);
        Controls.Add(message);
        Controls.Add(footerDivider);
        Controls.Add(reload);
        Controls.Add(close);
        Font = UITheme.FontBody;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "ProjectMembersDialog";
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Text = "CreatorFlow - Thành viên Project";
        noticePanel.ResumeLayout(false);
        listHost.ResumeLayout(false);
        listViewport.ResumeLayout(false);
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private Label headingLabel;
    private Label projectLabel;
    private Panel headerDivider;
    private Panel noticePanel;
    private Label noticeText;
    private Label listLabel;
    private Panel listHost;
    private Panel listViewport;
    private TableLayoutPanel members;
    private ThinScrollBarControl membersScrollBar;
    private Label message;
    private Panel footerDivider;
    private ProjectActionButton reload;
    private ProjectActionButton close;
}
