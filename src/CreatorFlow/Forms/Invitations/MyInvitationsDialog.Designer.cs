#nullable disable
using CreatorFlow.Controls;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Invitations;

partial class MyInvitationsDialog
{
    private System.ComponentModel.IContainer components = null;

    private System.Windows.Forms.Panel pnlHeader;
    private System.Windows.Forms.Label lblHeader;
    private System.Windows.Forms.Label lblSub;
    private System.Windows.Forms.Panel pnlBody;
    private System.Windows.Forms.Label lblList;
    private System.Windows.Forms.Panel pnlListFrame;
    private System.Windows.Forms.ListView lvInvitations;
    private System.Windows.Forms.ColumnHeader colProject;
    private System.Windows.Forms.ColumnHeader colRole;
    private System.Windows.Forms.ColumnHeader colInvitedBy;
    private System.Windows.Forms.ColumnHeader colStatus;
    private System.Windows.Forms.ColumnHeader colExpires;
    private System.Windows.Forms.Panel pnlEmptyState;
    private System.Windows.Forms.Label _lblMessage;
    private System.Windows.Forms.Panel pnlFooter;
    private System.Windows.Forms.FlowLayoutPanel flpButtons;
    private CreatorFlow.Controls.ProjectActionButton btnReject;
    private CreatorFlow.Controls.ProjectActionButton btnAccept;
    private CreatorFlow.Controls.ProjectActionButton btnClose;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        this.pnlHeader = new System.Windows.Forms.Panel();
        this.lblHeader = new System.Windows.Forms.Label();
        this.lblSub = new System.Windows.Forms.Label();
        this.pnlBody = new System.Windows.Forms.Panel();
        this.lblList = new System.Windows.Forms.Label();
        this.pnlListFrame = new System.Windows.Forms.Panel();
        this.lvInvitations = new System.Windows.Forms.ListView();
        this.colProject = new System.Windows.Forms.ColumnHeader();
        this.colRole = new System.Windows.Forms.ColumnHeader();
        this.colInvitedBy = new System.Windows.Forms.ColumnHeader();
        this.colStatus = new System.Windows.Forms.ColumnHeader();
        this.colExpires = new System.Windows.Forms.ColumnHeader();
        this.pnlEmptyState = new System.Windows.Forms.Panel();
        this._lblMessage = new System.Windows.Forms.Label();
        this.pnlFooter = new System.Windows.Forms.Panel();
        this.flpButtons = new System.Windows.Forms.FlowLayoutPanel();
        this.btnReject = new CreatorFlow.Controls.ProjectActionButton();
        this.btnAccept = new CreatorFlow.Controls.ProjectActionButton();
        this.btnClose = new CreatorFlow.Controls.ProjectActionButton();

        this.pnlHeader.SuspendLayout();
        this.pnlBody.SuspendLayout();
        this.pnlListFrame.SuspendLayout();
        this.pnlFooter.SuspendLayout();
        this.flpButtons.SuspendLayout();
        this.SuspendLayout();

        // pnlHeader
        this.pnlHeader.BackColor = UITheme.White;
        this.pnlHeader.Dock = System.Windows.Forms.DockStyle.Top;
        this.pnlHeader.Height = 108;
        this.pnlHeader.Padding = new System.Windows.Forms.Padding(28, 20, 28, 16);
        this.pnlHeader.Controls.Add(this.lblHeader);
        this.pnlHeader.Controls.Add(this.lblSub);

        this.lblHeader.AutoSize = true;
        this.lblHeader.Font = UITheme.FontAuthTitle;
        this.lblHeader.ForeColor = UITheme.AuthTextPrimary;
        this.lblHeader.Location = new System.Drawing.Point(25, 18);
        this.lblHeader.Name = "lblHeader";
        this.lblHeader.Text = Ui.T("MyInvitations");

        this.lblSub.AutoSize = true;
        this.lblSub.Font = UITheme.FontAuthBody;
        this.lblSub.ForeColor = UITheme.AuthTextSecondary;
        this.lblSub.Location = new System.Drawing.Point(28, 68);
        this.lblSub.Name = "lblSub";
        this.lblSub.Text = Ui.T("InvitationsSentToYourAccountEmail");
        this.lblSub.UseMnemonic = false;

        // pnlFooter
        this.pnlFooter.BackColor = UITheme.Neutral50;
        this.pnlFooter.Dock = System.Windows.Forms.DockStyle.Bottom;
        this.pnlFooter.Height = 76;
        this.pnlFooter.Padding = new System.Windows.Forms.Padding(28, 17, 28, 17);
        this.pnlFooter.Controls.Add(this.flpButtons);

        this.flpButtons.AutoSize = true;
        this.flpButtons.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
        this.flpButtons.BackColor = UITheme.Neutral50;
        this.flpButtons.Dock = System.Windows.Forms.DockStyle.Right;
        this.flpButtons.FlowDirection = System.Windows.Forms.FlowDirection.LeftToRight;
        this.flpButtons.WrapContents = false;
        this.flpButtons.Margin = System.Windows.Forms.Padding.Empty;

        this.btnReject.Name = "btnReject";
        this.btnReject.Text = Ui.T("Reject2");
        this.btnReject.Style = RoundButtonStyle.DangerGhost;
        this.btnReject.Size = new System.Drawing.Size(108, 42);
        this.btnReject.Margin = new System.Windows.Forms.Padding(0, 0, 10, 0);
        this.btnReject.TabIndex = 1;
        this.btnReject.Click += new System.EventHandler(this.btnReject_Click);

        this.btnAccept.Name = "btnAccept";
        this.btnAccept.Text = Ui.T("Accept");
        this.btnAccept.Style = RoundButtonStyle.Primary;
        this.btnAccept.Size = new System.Drawing.Size(128, 42);
        this.btnAccept.Margin = new System.Windows.Forms.Padding(0, 0, 10, 0);
        this.btnAccept.TabIndex = 2;
        this.btnAccept.Click += new System.EventHandler(this.btnAccept_Click);

        this.btnClose.Name = "btnClose";
        this.btnClose.Text = Ui.T("Close");
        this.btnClose.Style = RoundButtonStyle.Secondary;
        this.btnClose.Size = new System.Drawing.Size(96, 42);
        this.btnClose.Margin = System.Windows.Forms.Padding.Empty;
        this.btnClose.DialogResult = System.Windows.Forms.DialogResult.Cancel;
        this.btnClose.TabIndex = 3;

        this.flpButtons.Controls.Add(this.btnReject);
        this.flpButtons.Controls.Add(this.btnAccept);
        this.flpButtons.Controls.Add(this.btnClose);

        // pnlBody
        this.pnlBody.BackColor = UITheme.White;
        this.pnlBody.Dock = System.Windows.Forms.DockStyle.Fill;
        this.pnlBody.Padding = new System.Windows.Forms.Padding(28, 20, 28, 20);

        this._lblMessage.AutoSize = true;
        this._lblMessage.Dock = System.Windows.Forms.DockStyle.Top;
        this._lblMessage.Name = "_lblMessage";
        this._lblMessage.Visible = false;

        this.lblList.AutoSize = true;
        this.lblList.Dock = System.Windows.Forms.DockStyle.Top;
        this.lblList.Font = UITheme.FontAuthLabel;
        this.lblList.ForeColor = UITheme.Neutral600;
        this.lblList.Name = "lblList";
        this.lblList.Padding = new System.Windows.Forms.Padding(0, 0, 0, 10);
        this.lblList.Text = Ui.T("Invitations0Pending0");

        this.pnlListFrame.BackColor = UITheme.White;
        this.pnlListFrame.Dock = System.Windows.Forms.DockStyle.Fill;
        this.pnlListFrame.Padding = new System.Windows.Forms.Padding(1);

        this.lvInvitations.BorderStyle = System.Windows.Forms.BorderStyle.None;
        this.lvInvitations.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] {
            this.colProject, this.colRole, this.colInvitedBy, this.colStatus, this.colExpires});
        this.lvInvitations.Dock = System.Windows.Forms.DockStyle.Fill;
        this.lvInvitations.Font = UITheme.FontAuthBody;
        this.lvInvitations.FullRowSelect = true;
        this.lvInvitations.HeaderStyle = System.Windows.Forms.ColumnHeaderStyle.Nonclickable;
        this.lvInvitations.HideSelection = false;
        this.lvInvitations.MultiSelect = false;
        this.lvInvitations.Name = "lvInvitations";
        this.lvInvitations.TabIndex = 0;
        this.lvInvitations.UseCompatibleStateImageBehavior = false;
        this.lvInvitations.View = System.Windows.Forms.View.Details;
        this.lvInvitations.Visible = false;

        this.colProject.Text = Ui.T("Project");
        this.colProject.Width = 175;
        this.colRole.Text = Ui.T("Role");
        this.colRole.Width = 84;
        this.colInvitedBy.Text = Ui.T("InvitedBy");
        this.colInvitedBy.Width = 135;
        this.colStatus.Text = Ui.T("Status");
        this.colStatus.Width = 104;
        this.colExpires.Text = Ui.T("InviteExpiryHeading");
        this.colExpires.Width = 130;

        this.pnlEmptyState.BackColor = UITheme.Neutral50;
        this.pnlEmptyState.Dock = System.Windows.Forms.DockStyle.Fill;
        this.pnlEmptyState.Visible = true;

        this.pnlListFrame.Controls.Add(this.pnlEmptyState);
        this.pnlListFrame.Controls.Add(this.lvInvitations);

        this.pnlBody.Controls.Add(this.pnlListFrame);
        this.pnlBody.Controls.Add(this.lblList);
        this.pnlBody.Controls.Add(this._lblMessage);

        // MyInvitationsDialog
        this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
        this.BackColor = UITheme.White;
        this.ClientSize = new System.Drawing.Size(760, 490);
        this.Controls.Add(this.pnlBody);
        this.Controls.Add(this.pnlFooter);
        this.Controls.Add(this.pnlHeader);
        this.Font = UITheme.FontAuthBody;
        this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
        this.MaximizeBox = false;
        this.MinimizeBox = false;
        this.Name = "MyInvitationsDialog";
        this.ShowIcon = true;
        this.ShowInTaskbar = false;
        this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
        this.Text = Ui.T("CreatorFlowMyInvitations");

        this.pnlHeader.ResumeLayout(false);
        this.pnlHeader.PerformLayout();
        this.pnlBody.ResumeLayout(false);
        this.pnlBody.PerformLayout();
        this.pnlListFrame.ResumeLayout(false);
        this.pnlFooter.ResumeLayout(false);
        this.pnlFooter.PerformLayout();
        this.flpButtons.ResumeLayout(false);
        this.ResumeLayout(false);
    }
}
