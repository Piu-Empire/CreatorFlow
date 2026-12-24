using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.ApiClients;
using CreatorFlow.Contracts.Projects;
using CreatorFlow.Forms.Projects;
using CreatorFlow.Helpers;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

public sealed class ProjectPickerControl : UserControl
{
    private readonly ProjectApiFacade projects;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Label errorBanner = new();
    private readonly Panel listHeaderRow = new();
    private readonly Label sectionLabel = new();
    private readonly RefreshIconButton refreshButton = new();
    private readonly CustomScrollViewport scrollViewport = new();
    private readonly CreateProjectDashedItem createProjectButton = new();
    private readonly Panel emptyPanel = new();
    private readonly List<Control> focusableItems = new();

    private int sequence;
    private bool activationQueued;
    private bool restoreInProgress;
    private bool released;
    private bool hasLoadedOnce;
    private bool interactionLocked;
    private long? openingProjectId;
    private List<ProjectListItem> cachedItems = new();

    public event Action<long>? SelectRequested;
    public event Action<ProjectResponse>? ProjectCreated;
    public event EventHandler? ContentHeightChanged;

    public ProjectPickerControl(ProjectApiFacade projects)
    {
        this.projects = projects;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        BackColor = UITheme.White;
        Font = UITheme.FontAuthBody;
        Dock = DockStyle.Top;
        Margin = Padding.Empty;

        // 1. Banner lỗi đặt ngay trên danh sách
        errorBanner.Name = "projectErrorBanner";
        errorBanner.Dock = DockStyle.None;
        UiTheme.StyleAuthBanner(errorBanner);

        // 2. Hàng nhãn nhóm + icon Làm mới
        listHeaderRow.Dock = DockStyle.None;
        listHeaderRow.Height = 28;
        listHeaderRow.BackColor = UITheme.White;

        sectionLabel.AutoSize = true;
        sectionLabel.Font = UITheme.FontAuthLabel;
        sectionLabel.ForeColor = UITheme.Neutral600;
        sectionLabel.Text = Ui.T("ActiveProjects0");
        sectionLabel.Location = new Point(0, 4);

        refreshButton.TabIndex = 0;
        refreshButton.Click += async (_, _) =>
        {
            if (interactionLocked) return;
            await ReloadAsync();
        };

        listHeaderRow.Controls.Add(sectionLabel);
        listHeaderRow.Controls.Add(refreshButton);
        listHeaderRow.SizeChanged += (_, _) =>
        {
            sectionLabel.Top = (listHeaderRow.ClientSize.Height - sectionLabel.Height) / 2;
            refreshButton.Location = new Point(listHeaderRow.ClientSize.Width - refreshButton.Width, (listHeaderRow.ClientSize.Height - refreshButton.Height) / 2);
        };

        // 3. Vùng cuộn tự vẽ (chỉ chứa Project, tối đa 5 project không thanh cuộn, từ thứ 6 mới cuộn)
        scrollViewport.Dock = DockStyle.None;
        scrollViewport.BackColor = UITheme.White;

        // 3b. Nút "+ Tạo project mới" đứng yên bên ngoài vùng cuộn
        createProjectButton.Dock = DockStyle.None;
        createProjectButton.Visible = false;
        createProjectButton.Click += (_, _) => OpenCreateProjectDialog();
        createProjectButton.KeyDown += HandleItemKeyDown;

        // 4. Trạng thái rỗng (0 project)
        BuildEmptyState();
        emptyPanel.Dock = DockStyle.None;
        emptyPanel.Visible = false;

        Controls.Add(emptyPanel);
        Controls.Add(createProjectButton);
        Controls.Add(scrollViewport);
        Controls.Add(listHeaderRow);
        Controls.Add(errorBanner);

        SizeChanged += (_, _) => LayoutAll();
        ShowLoadingPlaceholders();
    }

    public void ShowSelectionError(string text)
    {
        UiTheme.ShowBanner(errorBanner, text, AuthBannerKind.Error);
        LayoutAll();
    }

    public void SetOpeningProject(long? projectId)
    {
        openingProjectId = projectId;
        interactionLocked = projectId.HasValue;
        refreshButton.Enabled = !interactionLocked;
        foreach (Control c in focusableItems)
        {
            if (c is ProjectCardItem card)
            {
                card.SetLoading(projectId.HasValue && card.ProjectId == projectId.Value);
                card.Enabled = !interactionLocked;
            }
            else
            {
                c.Enabled = !interactionLocked;
            }
        }
    }

    public void SetLocked(bool locked)
    {
        interactionLocked = locked;
        refreshButton.Enabled = !locked;
        foreach (Control c in focusableItems) c.Enabled = !locked;
        foreach (Control c in emptyPanel.Controls) c.Enabled = !locked;
    }

    private void BuildEmptyState()
    {
        emptyPanel.BackColor = UITheme.White;
        var title = new Label
        {
            Text = Ui.T("YouHaveNoProjects"),
            Font = UITheme.FontAuthBodySemibold,
            ForeColor = UITheme.AuthTextPrimary,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Height = 22
        };
        var sub = new Label
        {
            Text = Ui.T("CreateAProjectOrCheckTeamInvitations"),
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            AutoSize = false,
            TextAlign = ContentAlignment.TopCenter,
            Height = 40
        };
        var createBtn = new AuthPrimaryButton
        {
            Text = Ui.T("CreateFirstProject"),
            Height = 44,
            TabIndex = 1
        };
        createBtn.Click += (_, _) => OpenCreateProjectDialog();

        emptyPanel.Controls.Add(title);
        emptyPanel.Controls.Add(sub);
        emptyPanel.Controls.Add(createBtn);
        emptyPanel.SizeChanged += (_, _) =>
        {
            int w = emptyPanel.ClientSize.Width;
            title.SetBounds(0, 12, w, 22);
            sub.SetBounds(0, 12 + 22 + 8, w, 40);
            createBtn.SetBounds(0, 12 + 22 + 8 + 40 + 24, w, 44);
            emptyPanel.Height = createBtn.Bottom + 4;
        };
    }

    private void OpenCreateProjectDialog()
    {
        if (interactionLocked) return;
        using var dialog = new CreateProjectDialog(projects);
        if (dialog.ShowProjectDialog(this) == DialogResult.OK && dialog.CreatedProject is { } result)
            ProjectCreated?.Invoke(result);
    }

    private void ShowLoadingPlaceholders()
    {
        UiTheme.ShowBanner(errorBanner, null, AuthBannerKind.Info);
        emptyPanel.Visible = false;
        listHeaderRow.Visible = true;
        scrollViewport.Visible = true;
        sectionLabel.Text = Ui.T("ActiveProjects");
        focusableItems.Clear();

        var controls = new List<Control>();
        for (int i = 0; i < 3; i++)
        {
            controls.Add(new PlaceholderCard());
        }
        scrollViewport.SetItems(controls, itemGap: 8);
        LayoutAll();
    }

    public async Task ReloadAsync()
    {
        int version = ++sequence;
        long generation = projects.Context.Generation;
        refreshButton.SetSpinning(true);
        if (!hasLoadedOnce) ShowLoadingPlaceholders();
        else UiTheme.ShowBanner(errorBanner, null, AuthBannerKind.Info);

        long startTick = Environment.TickCount64;
        try
        {
            var result = await projects.ListAsync(lifetime.Token);
            long elapsed = Environment.TickCount64 - startTick;
            if (elapsed < 220) await Task.Delay((int)(220 - elapsed), lifetime.Token);
            if (IsDisposed || lifetime.IsCancellationRequested || version != sequence || generation != projects.Context.Generation) return;
            hasLoadedOnce = true;
            cachedItems = result.Items.ToList();
            RenderItems(cachedItems);
        }
        catch (OperationCanceledException) when (IsDisposed || lifetime.IsCancellationRequested) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (!IsDisposed && version == sequence && generation == projects.Context.Generation)
            {
                if (cachedItems.Count == 0) RenderItems(cachedItems);
                string suffix = cachedItems.Count > 0 ? Ui.T("ShowingPreviousResults") : "";
                ShowSelectionError(Ui.T("CouldNotLoadProjects") + Ui.Error(error) + suffix);
            }
        }
        finally
        {
            if (!IsDisposed && version == sequence) refreshButton.SetSpinning(false);
        }
    }

    private void RenderItems(List<ProjectListItem> items)
    {
        focusableItems.Clear();
        List<ProjectListItem> active = items.Where(i => i.Status == "ACTIVE").ToList();
        List<ProjectListItem> archived = items.Where(i => i.Status == "ARCHIVED").ToList();

        if (active.Count == 0 && archived.Count == 0)
        {
            listHeaderRow.Visible = false;
            scrollViewport.Visible = false;
            createProjectButton.Visible = false;
            emptyPanel.Visible = true;
            LayoutAll();
            return;
        }

        emptyPanel.Visible = false;
        listHeaderRow.Visible = true;
        scrollViewport.Visible = true;
        createProjectButton.Visible = true;
        sectionLabel.Text = string.Format(Ui.T("ProjectPickerControl_ActiveProjects"), active.Count);

        var rows = new List<Control>();
        int tabIdx = 1;

        foreach (ProjectListItem item in active)
        {
            var card = new ProjectCardItem(item.ProjectId, item.Name, item.CurrentUserRole, archived: false)
            {
                TabIndex = tabIdx++
            };
            card.Click += (_, _) => QueueSelection(item.ProjectId);
            card.KeyDown += HandleItemKeyDown;
            rows.Add(card);
            focusableItems.Add(card);
        }

        if (archived.Count > 0)
        {
            var archivedHeader = new Label
            {
                Text = string.Format(Ui.T("ProjectPickerControl_ArchivedProjects"), archived.Count),
                Font = UITheme.FontAuthLabel,
                ForeColor = UITheme.Neutral600,
                AutoSize = false,
                Height = 28,
                Padding = new Padding(0, 12, 0, 0),
                BackColor = UITheme.White
            };
            rows.Add(archivedHeader);

            foreach (ProjectListItem item in archived)
            {
                var card = new ProjectCardItem(item.ProjectId, item.Name, item.CurrentUserRole, archived: true, canRestore: item.CurrentUserRole == "OWNER")
                {
                    TabIndex = tabIdx++
                };
                if (item.CurrentUserRole == "OWNER")
                {
                    card.Click += async (_, _) => await RestoreProjectAsync(item);
                    card.KeyDown += HandleItemKeyDown;
                    focusableItems.Add(card);
                }
                rows.Add(card);
            }
        }

        createProjectButton.TabIndex = tabIdx++;
        focusableItems.Add(createProjectButton);

        scrollViewport.SetItems(rows, itemGap: 8);
        LayoutAll();

        // Khi vào trang: focus tự đặt vào item project đầu tiên
        if (focusableItems.Count > 0 && focusableItems[0].CanFocus)
            focusableItems[0].Focus();
    }

    private void HandleItemKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not Control current) return;
        int idx = focusableItems.IndexOf(current);
        if (idx < 0) return;

        if (e.KeyCode == Keys.Down && idx < focusableItems.Count - 1)
        {
            focusableItems[idx + 1].Focus();
            scrollViewport.EnsureVisible(focusableItems[idx + 1]);
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Up && idx > 0)
        {
            focusableItems[idx - 1].Focus();
            scrollViewport.EnsureVisible(focusableItems[idx - 1]);
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
        {
            if (current is ProjectCardItem card)
            {
                if (!card.IsArchived) QueueSelection(card.ProjectId);
                else if (card.CanRestore)
                {
                    ProjectListItem? found = cachedItems.FirstOrDefault(x => x.ProjectId == card.ProjectId);
                    if (found is not null) _ = RestoreProjectAsync(found);
                }
            }
            else if (current is CreateProjectDashedItem)
            {
                OpenCreateProjectDialog();
            }
            e.Handled = true;
        }
    }

    private void LayoutAll()
    {
        float scale = DeviceDpi / 96f;
        int S(int px) => (int)Math.Round(px * scale);

        int y = 0;
        int w = Math.Max(100, ClientSize.Width);

        if (errorBanner.Visible)
        {
            errorBanner.MinimumSize = new Size(w, 0);
            errorBanner.MaximumSize = new Size(w, 0);
            errorBanner.Location = new Point(0, y);
            y += errorBanner.PreferredSize.Height + S(16);
        }

        if (emptyPanel.Visible)
        {
            emptyPanel.Width = w;
            emptyPanel.Location = new Point(0, y);
            y += emptyPanel.Height;
        }
        else
        {
            listHeaderRow.SetBounds(0, y, w, S(24));
            y += listHeaderRow.Height + S(12);

            int maxViewportH = S(68 * 5 + 8 * 4); // Tối đa 5 project mới hiện thanh kéo
            scrollViewport.Width = w;
            int contentH = scrollViewport.LayoutItems();
            int viewportH = Math.Min(maxViewportH, Math.Max(S(68), contentH));
            scrollViewport.SetBounds(0, y, w, viewportH);
            y += viewportH;

            if (createProjectButton.Visible)
            {
                y += S(8);
                int createH = S(64);
                createProjectButton.SetBounds(0, y, w, createH);
                y += createH;
            }
        }

        if (Height != y)
        {
            Height = y;
            ContentHeightChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task RestoreProjectAsync(ProjectListItem item)
    {
        if (restoreInProgress || interactionLocked || IsDisposed || lifetime.IsCancellationRequested) return;
        using (var confirm = new RestoreProjectDialog(item.Name))
        {
            if (confirm.ShowProjectDialog(this) != DialogResult.OK || IsDisposed || lifetime.IsCancellationRequested) return;
        }

        restoreInProgress = true;
        try
        {
            await projects.RestoreAsync(item.ProjectId, lifetime.Token);
            if (!IsDisposed && !lifetime.IsCancellationRequested) await ReloadAsync();
        }
        catch (OperationCanceledException) when (IsDisposed || lifetime.IsCancellationRequested) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (!IsDisposed && !lifetime.IsCancellationRequested) ShowSelectionError(Ui.T("CouldNotRestoreProject") + Ui.Error(error));
        }
        finally { restoreInProgress = false; }
    }

    private void QueueSelection(long id)
    {
        if (activationQueued || interactionLocked || !IsHandleCreated) return;
        int version = sequence;
        long generation = projects.Context.Generation;
        activationQueued = true;
        BeginInvoke(new Action(() =>
        {
            activationQueued = false;
            if (!IsDisposed && !lifetime.IsCancellationRequested && version == sequence && generation == projects.Context.Generation)
                SelectRequested?.Invoke(id);
        }));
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

    // =========================================================================
    // CUSTOM SCROLL VIEWPORT (Không dùng thanh cuộn mặc định WinForms)
    // =========================================================================
    private sealed class CustomScrollViewport : Panel
    {
        private readonly List<Control> _items = new();
        private int _itemGap = 8;
        private int _scrollY;
        private int _contentHeight;
        private bool _hoveringBar;
        private bool _draggingBar;
        private int _dragStartY;
        private int _dragStartScrollY;
        private Rectangle _thumbRect;

        public CustomScrollViewport()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            AutoScroll = false;
            BackColor = UITheme.White;
        }

        public void SetItems(List<Control> items, int itemGap)
        {
            SuspendLayout();
            foreach (Control c in _items)
            {
                Controls.Remove(c);
                c.Dispose();
            }
            _items.Clear();
            _itemGap = itemGap;
            _scrollY = 0;

            foreach (Control c in items)
            {
                _items.Add(c);
                Controls.Add(c);
                c.MouseWheel += (_, e) => HandleWheel(e.Delta);
            }
            ResumeLayout(true);
            LayoutItems();
        }

        public int LayoutItems()
        {
            float scale = DeviceDpi / 96f;
            int gap = (int)Math.Round(_itemGap * scale);
            int itemH = (int)Math.Round(68 * scale);

            // Tính tổng chiều cao trước để biết có cần thanh cuộn hay không
            int totalH = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                Control c = _items[i];
                if (c is ProjectCardItem or CreateProjectDashedItem or PlaceholderCard)
                    c.Height = itemH;
                totalH += c.Height + (i < _items.Count - 1 ? gap : 0);
            }

            int maxViewportH = (int)Math.Round((68 * 5 + 8 * 4) * scale);
            bool needsScroll = totalH > maxViewportH;
            int rightReserve = needsScroll ? (int)Math.Round(10 * scale) : 0;
            int w = Math.Max(60, ClientSize.Width - rightReserve);

            int y = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                Control c = _items[i];
                c.Width = w;
                c.Location = new Point(0, y - _scrollY);
                y += c.Height + (i < _items.Count - 1 ? gap : 0);
            }

            _contentHeight = y;
            int maxScroll = Math.Max(0, _contentHeight - ClientSize.Height);
            if (_scrollY > maxScroll)
            {
                _scrollY = maxScroll;
                UpdatePositions();
            }
            Invalidate();
            return _contentHeight;
        }

        public void EnsureVisible(Control target)
        {
            int top = target.Top + _scrollY;
            int bottom = top + target.Height;
            if (top < _scrollY) _scrollY = top;
            else if (bottom > _scrollY + ClientSize.Height) _scrollY = bottom - ClientSize.Height;
            _scrollY = Math.Clamp(_scrollY, 0, Math.Max(0, _contentHeight - ClientSize.Height));
            UpdatePositions();
        }

        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); HandleWheel(e.Delta); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_draggingBar)
            {
                int trackH = Math.Max(1, ClientSize.Height - 4 - _thumbRect.Height);
                int maxScroll = Math.Max(0, _contentHeight - ClientSize.Height);
                int deltaY = e.Y - _dragStartY;
                _scrollY = Math.Clamp(_dragStartScrollY + (int)Math.Round(deltaY * (maxScroll / (float)trackH)), 0, maxScroll);
                UpdatePositions();
                return;
            }

            bool over = _contentHeight > ClientSize.Height && _thumbRect.Contains(e.Location);
            if (_hoveringBar != over)
            {
                _hoveringBar = over;
                Cursor = over ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!_draggingBar && _hoveringBar)
            {
                _hoveringBar = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || _contentHeight <= ClientSize.Height) return;
            if (_thumbRect.Contains(e.Location))
            {
                _draggingBar = true;
                _dragStartY = e.Y;
                _dragStartScrollY = _scrollY;
                Capture = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_draggingBar)
            {
                _draggingBar = false;
                Capture = false;
                Invalidate();
            }
        }

        private void HandleWheel(int delta)
        {
            int maxScroll = Math.Max(0, _contentHeight - ClientSize.Height);
            if (maxScroll <= 0) return;
            int step = (int)Math.Round(36 * (DeviceDpi / 96f));
            _scrollY = Math.Clamp(_scrollY - Math.Sign(delta) * step, 0, maxScroll);
            UpdatePositions();
        }

        private void UpdatePositions()
        {
            float scale = DeviceDpi / 96f;
            int gap = (int)Math.Round(_itemGap * scale);
            int y = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                _items[i].Top = y - _scrollY;
                y += _items[i].Height + (i < _items.Count - 1 ? gap : 0);
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_contentHeight <= ClientSize.Height)
            {
                _thumbRect = Rectangle.Empty;
                return;
            }

            float scale = DeviceDpi / 96f;
            int barW = Math.Max(4, (int)Math.Round(5 * scale));
            int trackH = ClientSize.Height - 4;
            int thumbH = Math.Max((int)Math.Round(28 * scale), (int)(trackH * (ClientSize.Height / (float)_contentHeight)));
            int maxScroll = Math.Max(1, _contentHeight - ClientSize.Height);
            int thumbY = 2 + (int)((trackH - thumbH) * (_scrollY / (float)maxScroll));

            _thumbRect = new Rectangle(ClientSize.Width - barW - 1, thumbY, barW, thumbH);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = UITheme.CreateRoundedRectanglePath(_thumbRect, barW / 2);
            using var brush = new SolidBrush(_draggingBar || _hoveringBar ? UITheme.Neutral400 : UITheme.Neutral300);
            e.Graphics.FillPath(brush, path);
        }
    }

    // =========================================================================
    // ICON LÀM MỚI 16px VẼ GDI+
    // =========================================================================
    private sealed class RefreshIconButton : Control
    {
        private readonly ToolTip _toolTip = new();
        private readonly System.Windows.Forms.Timer _spinTimer = new() { Interval = 16 };
        private Color _iconColor = UITheme.AuthTextSecondary;
        private bool _focusedByMouse;
        private bool _spinning;
        private float _angle;

        public RefreshIconButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            Size = new Size(28, 28);
            Cursor = Cursors.Hand;
            BackColor = UITheme.White;
            AccessibleName = Ui.T("Refresh");
            _toolTip.SetToolTip(this, Ui.T("Refresh"));
            _spinTimer.Tick += (_, _) =>
            {
                _angle = (_angle + 14f) % 360f;
                Invalidate();
            };
        }

        public void SetSpinning(bool spinning)
        {
            if (_spinning == spinning) return;
            _spinning = spinning;
            if (spinning) _spinTimer.Start();
            else { _spinTimer.Stop(); _angle = 0f; }
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (!Enabled) return;
            UiTheme.AnimateColor(this, _iconColor, UITheme.Neutral900, c => { _iconColor = c; Invalidate(); });
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!Enabled) return;
            UiTheme.AnimateColor(this, _iconColor, UITheme.AuthTextSecondary, c => { _iconColor = c; Invalidate(); });
        }

        protected override void OnMouseDown(MouseEventArgs e) { _focusedByMouse = true; base.OnMouseDown(e); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); _focusedByMouse = false; Invalidate(); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Enabled && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)) { OnClick(EventArgs.Empty); e.Handled = true; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UITheme.White);

            float scale = DeviceDpi / 96f;
            Color color = Enabled ? (_spinning ? UITheme.Neutral900 : _iconColor) : UITheme.Neutral400;
            float r = 6.2f * scale;
            float cx = Width / 2f;
            float cy = Height / 2f;

            GraphicsState state = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(_angle);

            using var pen = new Pen(color, 1.8f * scale) { StartCap = LineCap.Flat, EndCap = LineCap.Flat };
            using var arrowBrush = new SolidBrush(color);

            // Vẽ 2 cung mũi tên đối xứng 180° giống chuẩn Sync/Refresh
            for (int half = 0; half < 2; half++)
            {
                GraphicsState halfState = g.Save();
                if (half == 1) g.RotateTransform(180f);

                // Cung trên từ -145° quét +120° đến -25°
                g.DrawArc(pen, -r, -r, r * 2f, r * 2f, -145f, 120f);

                // Đầu mũi tên tam giác đặc đặt tại góc -25° hướng theo tiếp tuyến (+65°)
                float endRad = -25f * MathF.PI / 180f;
                float ex = r * MathF.Cos(endRad);
                float ey = r * MathF.Sin(endRad);

                // Vector tiếp tuyến (chiều kim đồng hồ tại góc θ: (-sin θ, cos θ))
                float tx = -MathF.Sin(endRad);
                float ty = MathF.Cos(endRad);
                // Vector pháp tuyến hướng ra ngoài (cos θ, sin θ)
                float nx = MathF.Cos(endRad);
                float ny = MathF.Sin(endRad);

                float headLen = 3.6f * scale;
                float headHalfW = 2.6f * scale;
                PointF[] tri =
                {
                    new(ex + tx * headLen, ey + ty * headLen),
                    new(ex + nx * headHalfW - tx * (0.4f * scale), ey + ny * headHalfW - ty * (0.4f * scale)),
                    new(ex - nx * headHalfW - tx * (0.4f * scale), ey - ny * headHalfW - ty * (0.4f * scale))
                };
                g.FillPolygon(arrowBrush, tri);

                g.Restore(halfState);
            }

            g.Restore(state);

            if (Focused && ShowFocusCues && !_focusedByMouse)
            {
                using var focusPen = new Pen(UITheme.Neutral900, 2f);
                using GraphicsPath fp = UITheme.CreateRoundedRectanglePath(new Rectangle(1, 1, Width - 3, Height - 3), 5);
                g.DrawPath(focusPen, fp);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _spinTimer.Dispose();
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // ITEM PROJECT (64px, bo 8px, viền 1px #E5E5E5, hover #171717)
    // =========================================================================
    private sealed class ProjectCardItem : Control
    {
        public long ProjectId { get; }
        public bool IsArchived { get; }
        public bool CanRestore { get; }

        private readonly string _name;
        private readonly string _role;
        private Color _borderColor = UITheme.Neutral200;
        private Color _arrowColor = UITheme.Neutral400;
        private bool _focusedByMouse;
        private bool _loading;
        private float _spinnerAngle;
        private readonly System.Windows.Forms.Timer _spinnerTimer;

        public ProjectCardItem(long projectId, string name, string role, bool archived, bool canRestore = false)
        {
            ProjectId = projectId;
            Tag = projectId;
            _name = name;
            _role = Ui.Label(role);
            IsArchived = archived;
            CanRestore = canRestore;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            Height = 64;
            BackColor = UITheme.White;
            Cursor = (!archived || canRestore) ? Cursors.Hand : Cursors.Default;
            TabStop = !archived || canRestore;
            AccessibleName = $"{name} ({_role})";

            _spinnerTimer = new System.Windows.Forms.Timer { Interval = 16 };
            _spinnerTimer.Tick += (_, _) =>
            {
                _spinnerAngle = (_spinnerAngle + 10f) % 360f;
                Invalidate();
            };
        }

        public void SetLoading(bool loading)
        {
            if (_loading == loading) return;
            _loading = loading;
            if (loading) _spinnerTimer.Start();
            else _spinnerTimer.Stop();
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = (Enabled && (!IsArchived || CanRestore)) ? Cursors.Hand : Cursors.Default;
            if (!Enabled && !_loading)
            {
                _borderColor = UITheme.Neutral200;
                _arrowColor = UITheme.Neutral400;
            }
            else if (Enabled && !ClientRectangle.Contains(PointToClient(Cursor.Position)))
            {
                _borderColor = UITheme.Neutral200;
                _arrowColor = UITheme.Neutral400;
            }
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (!Enabled || (IsArchived && !CanRestore)) return;
            UiTheme.AnimateColor(this, _borderColor, UITheme.Neutral900, c => { _borderColor = c; _arrowColor = c; Invalidate(); });
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_loading) return;
            UiTheme.AnimateColor(this, _borderColor, UITheme.Neutral200, c => { _borderColor = c; Invalidate(); });
            _arrowColor = UITheme.Neutral400;
        }

        protected override void OnMouseDown(MouseEventArgs e) { _focusedByMouse = true; base.OnMouseDown(e); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); _focusedByMouse = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UITheme.White);

            float scale = DeviceDpi / 96f;
            int S(int px) => (int)Math.Round(px * scale);
            bool showFocus = Focused && ShowFocusCues && !_focusedByMouse;
            int inset = showFocus ? S(3) : 0;

            var rect = new Rectangle(inset, inset, Width - 1 - inset * 2, Height - 1 - inset * 2);
            using (GraphicsPath path = UITheme.CreateRoundedRectanglePath(rect, S(8)))
            {
                using var bg = new SolidBrush(UITheme.White);
                g.FillPath(bg, path);
                using var pen = new Pen(_borderColor, 1f);
                g.DrawPath(pen, path);
            }

            if (showFocus)
            {
                using GraphicsPath fp = UITheme.CreateRoundedRectanglePath(new Rectangle(1, 1, Width - 3, Height - 3), S(9));
                using var fpen = new Pen(UITheme.Neutral900, 2f);
                g.DrawPath(fpen, fp);
            }

            // Ô viết tắt 36x36 bo 8px
            int padX = S(14);
            int avatarSize = S(36);
            var avatarRect = new Rectangle(rect.Left + padX, rect.Top + (rect.Height - avatarSize) / 2, avatarSize, avatarSize);
            using (GraphicsPath avPath = UITheme.CreateRoundedRectanglePath(avatarRect, S(8)))
            using (var avBrush = new SolidBrush(IsArchived ? UITheme.Neutral400 : UITheme.Black))
            {
                g.FillPath(avBrush, avPath);
            }
            string initial = string.IsNullOrWhiteSpace(_name) ? "P" : _name.Trim()[0].ToString().ToUpperInvariant();
            TextRenderer.DrawText(g, initial, UITheme.FontAuthBodySemibold, avatarRect, UITheme.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            // Tên project + pill vai trò căn giữa dọc chuẩn xác theo mọi DPI
            int textX = avatarRect.Right + S(12);
            int rightReserve = S(36);
            int textW = Math.Max(40, rect.Right - textX - rightReserve);

            int nameH = TextRenderer.MeasureText(g, _name, UITheme.FontAuthBodySemibold, new Size(textW, 0), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            string pillText = IsArchived && CanRestore ? string.Format(Ui.T("ProjectPickerControl_Restore"), _role) : _role;
            Size pillSize = TextRenderer.MeasureText(g, pillText, UITheme.FontAuthError, Size.Empty, TextFormatFlags.NoPadding);
            int pillH = pillSize.Height + S(4);
            int gapBetween = S(4);
            int contentBlockH = nameH + gapBetween + pillH;
            int contentTop = rect.Top + Math.Max(S(6), (rect.Height - contentBlockH) / 2);

            TextRenderer.DrawText(
                g, _name, UITheme.FontAuthBodySemibold,
                new Rectangle(textX, contentTop, textW, nameH),
                IsArchived ? UITheme.AuthTextSecondary : UITheme.AuthTextPrimary,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            var pillRect = new Rectangle(textX, contentTop + nameH + gapBetween, pillSize.Width + S(12), pillH);
            using (GraphicsPath pillPath = UITheme.CreateRoundedRectanglePath(pillRect, S(4)))
            using (var pillBrush = new SolidBrush(UITheme.Neutral100))
            {
                g.FillPath(pillBrush, pillPath);
            }
            TextRenderer.DrawText(g, pillText, UITheme.FontAuthError, pillRect, UITheme.Neutral600,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            // Phải: spinner 14px khi đang mở, hoặc mũi tên → vẽ GDI+
            int rightCenterX = rect.Right - S(20);
            int rightCenterY = rect.Top + rect.Height / 2;
            if (_loading)
            {
                int sp = S(14);
                using var trackPen = new Pen(UITheme.Neutral200, 2f);
                g.DrawEllipse(trackPen, rightCenterX - sp / 2, rightCenterY - sp / 2, sp, sp);
                using var arcPen = new Pen(UITheme.Neutral900, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawArc(arcPen, rightCenterX - sp / 2, rightCenterY - sp / 2, sp, sp, _spinnerAngle, 100f);
            }
            else if (!IsArchived || CanRestore)
            {
                using var arrowPen = new Pen(_arrowColor, 1.5f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                float r = 4.5f * scale;
                g.DrawLine(arrowPen, rightCenterX - r, rightCenterY, rightCenterX + r, rightCenterY);
                g.DrawLine(arrowPen, rightCenterX + r - 3.5f * scale, rightCenterY - 3.5f * scale, rightCenterX + r, rightCenterY);
                g.DrawLine(arrowPen, rightCenterX + r - 3.5f * scale, rightCenterY + 3.5f * scale, rightCenterX + r, rightCenterY);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _spinnerTimer.Dispose();
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // ITEM "+ TẠO PROJECT MỚI" (64px, viền nét đứt 1px #D4D4D4)
    // =========================================================================
    private sealed class CreateProjectDashedItem : Control
    {
        private Color _borderColor = UITheme.Neutral300;
        private Color _textColor = UITheme.Neutral600;
        private bool _focusedByMouse;

        public CreateProjectDashedItem()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            Height = 64;
            BackColor = UITheme.White;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleName = Ui.T("CreateProject2");
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (!Enabled) return;
            UiTheme.AnimateColor(this, _borderColor, UITheme.Neutral900, c => { _borderColor = c; _textColor = UITheme.AuthTextPrimary; Invalidate(); });
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!Enabled) return;
            UiTheme.AnimateColor(this, _borderColor, UITheme.Neutral300, c => { _borderColor = c; _textColor = UITheme.Neutral600; Invalidate(); });
        }

        protected override void OnMouseDown(MouseEventArgs e) { _focusedByMouse = true; base.OnMouseDown(e); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); _focusedByMouse = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UITheme.White);

            float scale = DeviceDpi / 96f;
            int S(int px) => (int)Math.Round(px * scale);
            int inset = (Focused && !_focusedByMouse) ? S(3) : 0;

            var rect = new Rectangle(inset, inset, Width - 1 - inset * 2, Height - 1 - inset * 2);
            using (GraphicsPath path = UITheme.CreateRoundedRectanglePath(rect, S(8)))
            using (var pen = new Pen(Enabled ? _borderColor : UITheme.Neutral200, 1f) { DashStyle = DashStyle.Dash })
            {
                g.DrawPath(pen, path);
            }

            if (inset > 0)
            {
                using GraphicsPath fp = UITheme.CreateRoundedRectanglePath(new Rectangle(1, 1, Width - 3, Height - 3), S(9));
                using var fpen = new Pen(UITheme.Neutral900, 2f);
                g.DrawPath(fpen, fp);
            }

            TextRenderer.DrawText(
                g, Ui.T("CreateProject3"), UITheme.FontAuthBody, rect,
                Enabled ? _textColor : UITheme.Neutral400,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // =========================================================================
    // PLACEHOLDER ĐANG TẢI (64px, nền #F5F5F5, bo 8px, không animation)
    // =========================================================================
    private sealed class PlaceholderCard : Control
    {
        public PlaceholderCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Height = 64;
            TabStop = false;
            BackColor = UITheme.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(UITheme.White);
            int r = (int)Math.Round(8 * (DeviceDpi / 96f));
            using GraphicsPath path = UITheme.CreateRoundedRectanglePath(new Rectangle(0, 0, Width - 1, Height - 1), r);
            using var brush = new SolidBrush(UITheme.Neutral100);
            e.Graphics.FillPath(brush, path);
        }
    }
}
