using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using CreatorFlow.Controls;
using CreatorFlow.Theme;

namespace CreatorFlow.Helpers;

internal enum AuthBannerKind
{
    Info,
    Success,
    Error
}

internal static class UiTheme
{
    public static readonly Color Heading = UITheme.AuthTextPrimary;
    public static readonly Color Muted = UITheme.AuthTextSecondary;
    public static readonly Color Border = UITheme.Neutral200;
    public static readonly Color FieldBorder = UITheme.Neutral300;
    public static readonly Color Surface = UITheme.Neutral50;
    public static readonly Color Error = UITheme.Danger;

    private static readonly ConditionalWeakTable<Control, System.Windows.Forms.Timer> ActiveColorTimers = new();
    private static readonly ConditionalWeakTable<Label, System.Windows.Forms.Timer> BannerHideTimers = new();

    /// <summary>
    /// Nội suy màu dùng chung (120ms, ease-out, Timer ~15ms).
    /// Nếu SystemInformation.UIEffectsEnabled = false thì đổi màu tức thì.
    /// </summary>
    public static void AnimateColor(Control owner, Color from, Color to, Action<Color> apply, int durationMs = 120)
    {
        if (owner.IsDisposed) return;

        if (ActiveColorTimers.TryGetValue(owner, out System.Windows.Forms.Timer? existing))
        {
            existing.Stop();
            existing.Dispose();
            ActiveColorTimers.Remove(owner);
        }

        if (!SystemInformation.UIEffectsEnabled || from.ToArgb() == to.ToArgb() || durationMs <= 0)
        {
            apply(to);
            return;
        }

        long startTick = Environment.TickCount64;
        var timer = new System.Windows.Forms.Timer { Interval = 15 };
        ActiveColorTimers.Add(owner, timer);

        EventHandler? disposedHandler = null;
        void StopAndCleanup()
        {
            timer.Stop();
            timer.Dispose();
            ActiveColorTimers.Remove(owner);
            if (disposedHandler is not null && !owner.IsDisposed)
                owner.Disposed -= disposedHandler;
        }

        disposedHandler = (_, _) => StopAndCleanup();
        owner.Disposed += disposedHandler;

        timer.Tick += (_, _) =>
        {
            if (owner.IsDisposed)
            {
                StopAndCleanup();
                return;
            }

            float t = Math.Clamp((Environment.TickCount64 - startTick) / (float)durationMs, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 3f); // ease-out cubic
            Color c = Color.FromArgb(
                (int)Math.Round(from.A + (to.A - from.A) * ease),
                (int)Math.Round(from.R + (to.R - from.R) * ease),
                (int)Math.Round(from.G + (to.G - from.G) * ease),
                (int)Math.Round(from.B + (to.B - from.B) * ease));
            apply(c);

            if (t >= 1f) StopAndCleanup();
        };

        timer.Start();
    }

    public static TableLayoutPanel CreateFormBody() => new()
    {
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Dock = DockStyle.Top,
        ColumnCount = 1,
        RowCount = 0,
        Margin = Padding.Empty
    };

    public static void AddRow(TableLayoutPanel body, Control control, int bottomGap = 16)
    {
        int row = body.RowCount++;
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        control.Dock = DockStyle.Top;
        control.TabIndex = row;
        control.Margin = new Padding(0, 0, 0, bottomGap);
        body.Controls.Add(control, 0, row);
    }

    public static Panel AddField(TableLayoutPanel body, string caption, TextBox textBox)
    {
        var field = CreateFormBody();
        field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var label = new Label
        {
            Text = caption,
            AutoSize = true,
            ForeColor = UITheme.Neutral600,
            Font = UITheme.FontAuthLabel
        };
        var border = new Panel
        {
            Name = "fieldBorder",
            Height = 44,
            BackColor = UITheme.White,
            Padding = new Padding(14, 0, 14, 0)
        };
        textBox.BorderStyle = BorderStyle.None;
        textBox.Font = UITheme.FontAuthBody;
        textBox.ForeColor = Heading;
        textBox.BackColor = UITheme.White;
        textBox.AccessibleName = caption;
        border.Controls.Add(textBox);
        var error = new Label
        {
            Name = "fieldError",
            AutoSize = true,
            Visible = false,
            ForeColor = Error,
            Font = UITheme.FontAuthError
        };
        field.SizeChanged += (_, _) => error.MaximumSize = new Size(Math.Max(1, field.ClientSize.Width), 0);
        AddRow(field, label, 8);
        AddRow(field, border, 4);
        AddRow(field, error, 0);
        AddRow(body, field, 20);
        StyleField(border, textBox);
        textBox.TextChanged += (_, _) => error.Visible = false;
        return field;
    }

    public static void SetFieldError(Panel field, string? message)
    {
        if (field.Controls["fieldError"] is Label label)
        {
            label.Text = message ?? string.Empty;
            label.Visible = !string.IsNullOrEmpty(message);
        }

        if (field.Controls["fieldBorder"] is Panel border)
        {
            border.Tag = message is not null ? "error" : null;
            border.ForeColor = message is not null ? Error : FieldBorder;
            border.Invalidate();
        }
    }

    public static LinkLabel CreateLink(string text)
    {
        var link = new LinkLabel { Text = text, AutoSize = true };
        StyleAuthLink(link, bold: false);
        return link;
    }

    public static void StyleAuthLink(LinkLabel link, bool bold = false)
    {
        Color normalColor = bold ? UITheme.AuthTextPrimary : UITheme.AuthTextSecondary;
        link.Font = bold ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;
        link.LinkColor = normalColor;
        link.VisitedLinkColor = normalColor;
        link.ActiveLinkColor = UITheme.Neutral700;
        link.DisabledLinkColor = UITheme.Neutral400;
        link.LinkBehavior = LinkBehavior.HoverUnderline;
        link.Cursor = link.Enabled ? Cursors.Hand : Cursors.Default;

        bool focusedByMouse = false;
        link.MouseDown += (_, _) => focusedByMouse = true;
        link.MouseEnter += (_, _) =>
        {
            if (!link.Enabled) return;
            AnimateColor(link, link.LinkColor, UITheme.Black, c =>
            {
                link.LinkColor = c;
                link.VisitedLinkColor = c;
            });
        };
        link.MouseLeave += (_, _) =>
        {
            if (!link.Enabled) return;
            AnimateColor(link, link.LinkColor, normalColor, c =>
            {
                link.LinkColor = c;
                link.VisitedLinkColor = c;
            });
        };
        link.EnabledChanged += (_, _) =>
        {
            link.Cursor = link.Enabled ? Cursors.Hand : Cursors.Default;
            if (!link.Enabled)
            {
                link.LinkColor = UITheme.Neutral400;
                link.VisitedLinkColor = UITheme.Neutral400;
            }
            else
            {
                link.LinkColor = normalColor;
                link.VisitedLinkColor = normalColor;
            }
        };
        link.GotFocus += (_, _) => link.Invalidate();
        link.LostFocus += (_, _) => { focusedByMouse = false; link.Invalidate(); };
        link.Paint += (_, e) =>
        {
            if (link.Focused && !focusedByMouse)
            {
                using var pen = new Pen(UITheme.Neutral900, 2f);
                using GraphicsPath path = RoundedRectangle(new RectangleF(1, 1, link.Width - 3, link.Height - 3), 4f);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.DrawPath(pen, path);
            }
        };
    }

    public static void StyleAuthCard(Panel card)
    {
        card.BackColor = UITheme.White;
        card.Padding = new Padding(40);
        RoundCorners(card, 12);
        card.Paint += (_, e) => DrawBorder(e.Graphics, card, Border, 12, 1f);
    }

    public static void StyleAuthBanner(Label label)
    {
        label.AutoSize = true;
        label.Visible = false;
        label.Font = UITheme.FontAuthError;
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.Padding = new Padding(36, 10, 14, 10);

        void SyncBannerWidth()
        {
            if (label.Parent is not Control parent) return;
            int innerW = Math.Max(100, parent.ClientSize.Width - parent.Padding.Horizontal);
            if (label.MinimumSize.Width != innerW || label.MaximumSize.Width != innerW)
            {
                label.MinimumSize = new Size(innerW, 0);
                label.MaximumSize = new Size(innerW, 0);
            }
        }

        if (label.Parent is Control initialParent)
        {
            initialParent.SizeChanged += (_, _) => SyncBannerWidth();
            initialParent.Layout += (_, _) => SyncBannerWidth();
            SyncBannerWidth();
        }

        label.ParentChanged += (_, _) =>
        {
            if (label.Parent is Control p)
            {
                p.SizeChanged += (_, _) => SyncBannerWidth();
                p.Layout += (_, _) => SyncBannerWidth();
                SyncBannerWidth();
            }
        };

        label.Paint += (_, e) =>
        {
            if (!label.Visible || string.IsNullOrWhiteSpace(label.Text)) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            AuthBannerKind kind = label.Tag is AuthBannerKind k ? k : AuthBannerKind.Info;
            Color borderColor = kind == AuthBannerKind.Error
                ? UITheme.AuthBannerErrorBorder
                : kind == AuthBannerKind.Success
                    ? UITheme.AuthBannerSuccessBorder
                    : UITheme.Neutral200;
            DrawBorder(g, label, borderColor, 8, 1f);

            // Vẽ icon trạng thái 16px căn giữa dọc ở mép trái banner
            float scale = label.DeviceDpi / 96f;
            float iconSize = 15f * scale;
            float ix = 12f * scale;
            float iy = (label.Height - iconSize) / 2f;
            Color iconColor = kind == AuthBannerKind.Error
                ? UITheme.Danger
                : kind == AuthBannerKind.Success
                    ? UITheme.AuthBannerSuccessText
                    : UITheme.AuthTextSecondary;

            using var pen = new Pen(iconColor, 1.5f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawEllipse(pen, ix, iy, iconSize, iconSize);

            float cx = ix + iconSize / 2f;
            float cy = iy + iconSize / 2f;
            if (kind == AuthBannerKind.Error)
            {
                g.DrawLine(pen, cx, cy - 3.4f * scale, cx, cy + 0.8f * scale);
                using var dot = new SolidBrush(iconColor);
                float d = 1.8f * scale;
                g.FillEllipse(dot, cx - d / 2f, cy + 2.6f * scale - d / 2f, d, d);
            }
            else if (kind == AuthBannerKind.Success)
            {
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - 3.2f * scale, cy + 0.2f * scale),
                    new PointF(cx - 0.8f * scale, cy + 2.6f * scale),
                    new PointF(cx + 3.4f * scale, cy - 2.2f * scale)
                });
            }
            else
            {
                g.DrawLine(pen, cx, cy - 0.5f * scale, cx, cy + 3.4f * scale);
                using var dot = new SolidBrush(iconColor);
                float d = 1.8f * scale;
                g.FillEllipse(dot, cx - d / 2f, cy - 3.0f * scale - d / 2f, d, d);
            }
        };
        RoundCorners(label, 8);
    }

    public static void ShowBanner(Label label, string? message, AuthBannerKind kind)
    {
        if (BannerHideTimers.TryGetValue(label, out System.Windows.Forms.Timer? prev))
        {
            prev.Stop();
            prev.Dispose();
            BannerHideTimers.Remove(label);
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            label.Text = string.Empty;
            label.Visible = false;
            return;
        }

        label.Tag = kind;
        label.Text = message;
        switch (kind)
        {
            case AuthBannerKind.Error:
                label.BackColor = UITheme.AuthBannerErrorBg;
                label.ForeColor = UITheme.Danger;
                break;
            case AuthBannerKind.Success:
                label.BackColor = UITheme.AuthBannerSuccessBg;
                label.ForeColor = UITheme.AuthBannerSuccessText;
                break;
            default:
                label.BackColor = UITheme.Neutral100;
                label.ForeColor = UITheme.AuthTextSecondary;
                break;
        }

        label.Visible = true;
        label.Invalidate();

        // Banner thành công tự ẩn sau 4 giây
        if (kind == AuthBannerKind.Success)
        {
            var timer = new System.Windows.Forms.Timer { Interval = 4000 };
            BannerHideTimers.Add(label, timer);
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                timer.Dispose();
                BannerHideTimers.Remove(label);
                if (!label.IsDisposed && label.Tag is AuthBannerKind.Success)
                {
                    label.Visible = false;
                    label.Text = string.Empty;
                }
            };
            timer.Start();
        }
    }

    public static void StyleButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = UITheme.Neutral800;
        button.FlatAppearance.MouseDownBackColor = UITheme.Neutral700;
        button.BackColor = UITheme.Black;
        button.ForeColor = UITheme.White;
        button.Font = UITheme.FontAuthBodySemibold;
        button.Cursor = Cursors.Hand;
        button.UseVisualStyleBackColor = false;
        RoundCorners(button, 8);
    }

    public static void StyleAvatar(Control avatar) => RoundCorners(avatar, 20);

    public static void StyleCard(Panel card)
    {
        RoundCorners(card, 12);
        card.Paint += (_, e) => DrawBorder(e.Graphics, card, Border, 12, 1f);
    }

    public static AuthEyeToggleButton? StyleField(Panel container, TextBox textBox, bool isPassword = false, TextBox? pairedPassword = null, bool isOtp = false)
    {
        container.Height = isOtp ? 56 : 44;
        container.BackColor = textBox.Enabled ? UITheme.White : UITheme.Neutral100;
        container.ForeColor = FieldBorder;
        container.Cursor = Cursors.IBeam;

        textBox.BorderStyle = BorderStyle.None;
        textBox.Dock = DockStyle.None;
        textBox.Font = isOtp ? UITheme.FontAuthOtp : UITheme.FontAuthBody;
        textBox.ForeColor = textBox.Enabled ? Heading : UITheme.Neutral400;
        textBox.BackColor = container.BackColor;
        if (isOtp) textBox.TextAlign = HorizontalAlignment.Center;

        AuthEyeToggleButton? eyeButton = null;
        if (isPassword)
        {
            eyeButton = new AuthEyeToggleButton(textBox, pairedPassword);
            container.Controls.Add(eyeButton);
        }

        void PositionInnerControls()
        {
            float scale = container.DeviceDpi / 96f;
            int padX = (int)Math.Round(14 * scale);
            int rightReserve = padX;
            if (eyeButton is not null)
            {
                // Giữ icon con mắt nhỏ hơn chiều cao lọt lòng ít nhất 10px để không bao giờ đè lên viền trên/dưới
                int eyeSize = Math.Min((int)Math.Round(28 * scale), Math.Max(18, container.ClientSize.Height - (int)Math.Round(10 * scale)));
                eyeButton.Size = new Size(eyeSize, eyeSize);
                eyeButton.Location = new Point(
                    container.ClientSize.Width - eyeSize - (int)Math.Round(8 * scale),
                    (container.ClientSize.Height - eyeSize) / 2);
                rightReserve = eyeSize + (int)Math.Round(12 * scale);
            }

            textBox.Width = Math.Max(10, container.ClientSize.Width - padX - rightReserve);
            int top = Math.Max(4, (container.ClientSize.Height - textBox.Height) / 2);
            textBox.Location = new Point(padX, top);
        }

        Color currentBorder = FieldBorder;
        Color targetBorder = FieldBorder;
        bool hovered = false;

        Color ResolveBorderColor()
        {
            if (container.Tag as string == "error" || container.ForeColor == Error) return Error;
            if (textBox.Focused) return UITheme.Neutral900;
            if (hovered && textBox.Enabled) return UITheme.Neutral400;
            return FieldBorder;
        }

        void UpdateBorderAnimated()
        {
            Color next = ResolveBorderColor();
            if (next.ToArgb() == targetBorder.ToArgb()) return;
            targetBorder = next;
            AnimateColor(container, currentBorder, next, c =>
            {
                currentBorder = c;
                container.Invalidate();
            });
        }

        void CheckHoverLeave()
        {
            if (container.IsDisposed) return;
            bool stillInside = container.ClientRectangle.Contains(container.PointToClient(Cursor.Position));
            if (!stillInside && hovered)
            {
                hovered = false;
                UpdateBorderAnimated();
            }
        }

        container.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Color parentBg = container.Parent?.BackColor ?? UITheme.White;
            e.Graphics.Clear(parentBg);

            float scale = container.DeviceDpi / 96f;
            bool isError = container.Tag as string == "error" || container.ForeColor == Error;
            Color drawColor = isError ? Error : currentBorder;
            float strokeWidth = (!isError && textBox.Focused) ? 1.5f : 1f;
            float stroke = Math.Max(1f, strokeWidth * scale);
            float inset = MathF.Ceiling(stroke / 2f) + 0.5f;

            using GraphicsPath fillPath = RoundedRectangle(
                new RectangleF(inset, inset, container.Width - inset * 2f - 1f, container.Height - inset * 2f - 1f),
                8f * scale);
            using (var bgBrush = new SolidBrush(container.BackColor))
            {
                e.Graphics.FillPath(bgBrush, fillPath);
            }
            using (var pen = new Pen(drawColor, stroke))
            {
                e.Graphics.DrawPath(pen, fillPath);
            }
        };

        // Click bất kỳ đâu trong Panel bọc ô đều focus TextBox
        container.Click += (_, _) => { if (textBox.Enabled && textBox.CanFocus) textBox.Focus(); };
        container.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateBorderAnimated(); } };
        container.MouseLeave += (_, _) => CheckHoverLeave();
        textBox.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateBorderAnimated(); } };
        textBox.MouseLeave += (_, _) => CheckHoverLeave();
        if (eyeButton is not null)
        {
            eyeButton.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateBorderAnimated(); } };
            eyeButton.MouseLeave += (_, _) => CheckHoverLeave();
        }
        textBox.Enter += (_, _) => UpdateBorderAnimated();
        textBox.Leave += (_, _) => UpdateBorderAnimated();
        textBox.TextChanged += (_, _) =>
        {
            container.Tag = null;
            container.ForeColor = FieldBorder;
            UpdateBorderAnimated();
        };
        textBox.EnabledChanged += (_, _) =>
        {
            Color bg = textBox.Enabled ? UITheme.White : UITheme.Neutral100;
            container.BackColor = bg;
            textBox.BackColor = bg;
            textBox.ForeColor = textBox.Enabled ? Heading : UITheme.Neutral400;
            if (eyeButton is not null)
            {
                eyeButton.Enabled = textBox.Enabled;
                eyeButton.BackColor = bg;
            }
            UpdateBorderAnimated();
        };

        container.SizeChanged += (_, _) => PositionInnerControls();
        container.DpiChangedAfterParent += (_, _) => PositionInnerControls();
        PositionInnerControls();

        return eyeButton;
    }

    private static void RoundCorners(Control control, int radius)
    {
        void UpdateRegion()
        {
            if (control.Width <= 0 || control.Height <= 0) return;
            using GraphicsPath path = RoundedRectangle(
                new RectangleF(0, 0, control.Width, control.Height),
                radius * control.DeviceDpi / 96f);
            Region? previous = control.Region;
            control.Region = new Region(path);
            previous?.Dispose();
        }

        control.SizeChanged += (_, _) => UpdateRegion();
        control.DpiChangedAfterParent += (_, _) => UpdateRegion();
        UpdateRegion();
    }

    private static void DrawBorder(Graphics graphics, Control control, Color color, int radius, float width)
    {
        float scale = control.DeviceDpi / 96f;
        float stroke = width * scale;
        using GraphicsPath path = RoundedRectangle(
            new RectangleF(stroke / 2, stroke / 2,
                control.Width - stroke, control.Height - stroke),
            radius * scale);
        using var pen = new Pen(color, stroke);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.DrawPath(pen, path);
    }

    private static GraphicsPath RoundedRectangle(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        if (bounds.Width <= 0.5f || bounds.Height <= 0.5f) return path;
        float diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
        if (diameter <= 0.5f)
        {
            path.AddRectangle(bounds);
            return path;
        }
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
