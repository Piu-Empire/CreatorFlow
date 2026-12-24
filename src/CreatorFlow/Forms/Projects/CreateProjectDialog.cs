using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.ApiClients;
using CreatorFlow.Contracts.Projects;
using CreatorFlow.Helpers;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Projects;

public sealed class CreateProjectDialog : ProjectModalForm
{
    private readonly ProjectApiFacade projects;
    private readonly CancellationTokenSource lifetime = new();
    private readonly TextBox name = new()
    {
        MaxLength = 0,
        AccessibleName = Ui.T("ProjectName"),
        PlaceholderText = Ui.T("ExampleTechReviewChannel")
    };
    private readonly TextBox description = new()
    {
        MaxLength = 0,
        Multiline = true,
        AcceptsReturn = true,
        ScrollBars = ScrollBars.None,
        AccessibleName = Ui.T("Description"),
        PlaceholderText = Ui.T("BrieflyDescribeTheProjectTopicOrGoal")
    };
    private readonly Label message = new() { AutoSize = true, Visible = false };
    private readonly LiveProjectPreviewCard previewCard = new();
    private readonly Panel nameField;
    private readonly Panel descriptionField;
    private bool released;

    public ProjectResponse? CreatedProject { get; private set; }

    public CreateProjectDialog(ProjectApiFacade projects, bool discardDraft = false)
        : base(
            Ui.T("CreateProject"),
            discardDraft
                ? Ui.T("TheNewProjectWillOpenUnsavedDrafts")
                : Ui.T("CreateAWorkspaceForYourContentAnd"),
            Ui.T("CreateProject"),
            bodyHeight: 416)
    {
        this.projects = projects;
        Body.AutoScroll = false;

        var layout = UiTheme.CreateFormBody();
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // 1. Live Preview Card (cập nhật theo thời gian thực khi gõ)
        previewCard.Height = 76;
        UiTheme.AddRow(layout, previewCard, 20);

        // 2. Banner lỗi chung (ẩn khi không có lỗi)
        UiTheme.StyleAuthBanner(message);
        UiTheme.AddRow(layout, message, 12);

        // 3. Trường Tên Project & Mô tả
        nameField = UiTheme.AddField(layout, Ui.T("ProjectName"), name);
        descriptionField = UiTheme.AddField(layout, Ui.T("DescriptionOptional"), description);

        if (descriptionField.Controls["fieldBorder"] is Panel descBorder)
        {
            descBorder.Height = 96;
            descBorder.SizeChanged += (_, _) =>
            {
                float scale = descBorder.DeviceDpi / 96f;
                int padX = (int)Math.Round(14 * scale);
                int padY = (int)Math.Round(10 * scale);
                description.SetBounds(padX, padY, Math.Max(10, descBorder.ClientSize.Width - padX * 2), Math.Max(20, descBorder.ClientSize.Height - padY * 2));
            };
        }

        name.TextChanged += (_, _) =>
        {
            previewCard.UpdatePreview(name.Text, description.Text);
            if (message.Tag is AuthBannerKind.Error) UiTheme.ShowBanner(message, null, AuthBannerKind.Info);
        };
        description.TextChanged += (_, _) =>
        {
            previewCard.UpdatePreview(name.Text, description.Text);
        };

        Body.Controls.Add(layout);
        Confirm.Click += Save;
        Shown += (_, _) => name.Focus();
    }

    private async void Save(object? sender, EventArgs e)
    {
        if (!Confirm.Enabled) return;
        UiTheme.SetFieldError(nameField, null);
        UiTheme.SetFieldError(descriptionField, null);
        UiTheme.ShowBanner(message, null, AuthBannerKind.Info);
        Confirm.Enabled = false;
        Confirm.Text = Ui.T("Creating");

        try
        {
            CreatedProject = await projects.CreateAsync(name.Text, description.Text, lifetime.Token);
            if (!IsDisposed && !lifetime.IsCancellationRequested)
            {
                DialogResult = DialogResult.OK;
                Close();
            }
        }
        catch (OperationCanceledException) when (IsDisposed || lifetime.IsCancellationRequested) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (IsDisposed) return;
            if (error is ApiBusinessException business && business.ErrorField is "Name" or "Description")
            {
                UiTheme.SetFieldError(business.ErrorField == "Name" ? nameField : descriptionField, Ui.Error(business));
            }
            else
            {
                UiTheme.ShowBanner(message, Ui.Error(error), AuthBannerKind.Error);
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                Confirm.Text = Ui.T("CreateProject");
                Confirm.Enabled = true;
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !released)
        {
            released = true;
            lifetime.Cancel();
            lifetime.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class LiveProjectPreviewCard : Panel
    {
        private string _projectName = string.Empty;
        private string _projectDesc = string.Empty;

        public LiveProjectPreviewCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UITheme.White;
            TabStop = false;
        }

        public void UpdatePreview(string nameText, string descText)
        {
            _projectName = nameText.Trim();
            _projectDesc = descText.Trim();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UITheme.White);

            float scale = DeviceDpi / 96f;
            int S(int px) => (int)Math.Round(px * scale);

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = UITheme.CreateRoundedRectanglePath(rect, S(10)))
            {
                using var bg = new SolidBrush(UITheme.Neutral50);
                g.FillPath(bg, path);
                using var pen = new Pen(UITheme.Neutral200, 1f);
                g.DrawPath(pen, path);
            }

            int avSize = S(42);
            var avRect = new Rectangle(S(14), (Height - avSize) / 2, avSize, avSize);
            using (GraphicsPath avPath = UITheme.CreateRoundedRectanglePath(avRect, S(10)))
            using (var avBrush = new SolidBrush(string.IsNullOrEmpty(_projectName) ? UITheme.Neutral300 : UITheme.Black))
            {
                g.FillPath(avBrush, avPath);
            }

            string initial = string.IsNullOrEmpty(_projectName) ? "P" : _projectName[0].ToString().ToUpperInvariant();
            TextRenderer.DrawText(g, initial, UITheme.FontAuthBodySemibold, avRect, UITheme.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            int textX = avRect.Right + S(14);
            int textW = Math.Max(40, Width - textX - S(14));

            string displayTitle = string.IsNullOrEmpty(_projectName) ? Ui.T("NewProjectName") : _projectName;
            string displaySub = string.IsNullOrEmpty(_projectDesc) ? Ui.T("OwnerProjectPreview") : $"{Ui.T("Owner")} · {_projectDesc}";

            int titleH = TextRenderer.MeasureText(g, displayTitle, UITheme.FontAuthBodySemibold, new Size(textW, 0), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            int subH = TextRenderer.MeasureText(g, displaySub, UITheme.FontAuthError, new Size(textW, 0), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            int top = (Height - (titleH + S(4) + subH)) / 2;

            TextRenderer.DrawText(
                g, displayTitle, UITheme.FontAuthBodySemibold,
                new Rectangle(textX, top, textW, titleH),
                string.IsNullOrEmpty(_projectName) ? UITheme.Neutral400 : UITheme.AuthTextPrimary,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(
                g, displaySub, UITheme.FontAuthError,
                new Rectangle(textX, top + titleH + S(4), textW, subH),
                UITheme.AuthTextSecondary,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }
}
