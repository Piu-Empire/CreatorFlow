namespace CreatorFlow.Forms.Board;

public partial class BoardForm
{
    private const int DrawerBorderWidth = 1;
    private const int DrawerOpenDurationMs = 240;
    private const int DrawerCloseDurationMs = 180;

    private System.Windows.Forms.Timer? _drawerAnimationTimer;
    private long _drawerAnimationStartMs;
    private int _drawerAnimationDurationMs;
    private int _drawerAnimationFromLeft;
    private int _drawerAnimationToLeft;
    private int _drawerTargetWidth;
    private bool _drawerAnimationOpening;
    private bool _layingOutDrawer;
    private Action? _drawerAfterHidden;
    private Action? _drawerAfterShown;

    private void InitializeDrawerAnimation()
    {
        _pnlDrawerHost.Padding = Padding.Empty;
        _pnlDrawerHost.Width = 0;
        _contentDetailPanel.Dock = DockStyle.None;
        _drawerAnimationTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _drawerAnimationTimer.Tick += (_, _) => AdvanceDrawerAnimation();
        _pnlDrawerHost.Resize += (_, _) =>
        {
            if (_layingOutDrawer || _drawerAnimationTimer?.Enabled == true || !_pnlDrawerHost.Visible) return;
            int target = GetDrawerTargetWidth();
            _drawerTargetWidth = target;
            if (_pnlDrawerHost.Width != target)
            {
                _layingOutDrawer = true;
                try { _pnlDrawerHost.Width = target; }
                finally { _layingOutDrawer = false; }
            }
            PositionDrawerContent(DrawerBorderWidth, target);
        };
    }

    private int GetDrawerTargetWidth()
    {
        float scale = (DeviceDpi > 0 ? DeviceDpi : 96) / 96f;
        int preferred = (int)Math.Round(620 * scale);
        int sidebar = _sidebarControl.Visible ? _sidebarControl.Width : 0;
        int minMain = (int)Math.Round(200 * scale);
        int max = Math.Max((int)Math.Round(420 * scale), ClientSize.Width - sidebar - minMain);
        return Math.Max(1, Math.Min(preferred, max));
    }

    /// <summary>
    /// Chỉ di chuyển nội dung bên trong host có width cố định. Không đổi width host trong lúc animation
    /// để tránh WinForms layout lại toàn bộ Board/cột/thẻ mỗi frame.
    /// </summary>
    private void PositionDrawerContent(int contentLeft, int targetWidth)
    {
        int contentWidth = Math.Max(1, targetWidth - DrawerBorderWidth);
        int contentHeight = Math.Max(1, _pnlDrawerHost.ClientSize.Height);
        int left = Math.Clamp(contentLeft, DrawerBorderWidth, targetWidth);
        _contentDetailPanel.Dock = DockStyle.None;
        _contentDetailPanel.SetBounds(left, 0, contentWidth, contentHeight);
    }

    private void ShowDetailDrawer(Action? afterShown = null)
    {
        if (IsDisposed) return;

        int target = GetDrawerTargetWidth();
        _drawerTargetWidth = target;
        _drawerAfterHidden = null;
        _contentDetailPanel.Enabled = true;

        bool wasVisible = _pnlDrawerHost.Visible;
        bool animating = _drawerAnimationTimer?.Enabled == true;
        int restLeft = DrawerBorderWidth;

        if (wasVisible && animating && _drawerAnimationOpening && _drawerAnimationToLeft == restLeft)
        {
            _drawerAfterShown = afterShown;
            return;
        }

        int fromLeft = wasVisible ? Math.Clamp(_contentDetailPanel.Left, restLeft, target) : target;

        if (wasVisible && !animating && _pnlDrawerHost.Width == target && fromLeft == restLeft)
        {
            _drawerAfterShown = null;
            afterShown?.Invoke();
            return;
        }

        _drawerAfterShown = afterShown;

        // Đặt host đúng width cuối một lần duy nhất; sau đó chỉ trượt nội dung bên trong.
        if (_pnlDrawerHost.Width != target)
        {
            _layingOutDrawer = true;
            try { _pnlDrawerHost.Width = target; }
            finally { _layingOutDrawer = false; }
        }

        if (!wasVisible)
        {
            int contentWidth = Math.Max(1, target - DrawerBorderWidth);
            int contentHeight = Math.Max(1, _pnlDrawerHost.Height);
            _contentDetailPanel.SetBounds(target, 0, contentWidth, contentHeight);
            _pnlDrawerHost.Visible = true;
        }

        if (!SystemInformation.UIEffectsEnabled || !IsHandleCreated)
        {
            StopDrawerAnimation();
            PositionDrawerContent(restLeft, target);
            InvokeDrawerAfterShown();
            return;
        }

        StartDrawerAnimation(fromLeft, restLeft, opening: true, DrawerOpenDurationMs);
    }

    private void HideDetailDrawer(Action? afterHidden)
    {
        _drawerAfterHidden = afterHidden;
        _drawerAfterShown = null;
        if (!_pnlDrawerHost.Visible)
        {
            InvokeDrawerAfterHidden();
            return;
        }

        if (!SystemInformation.UIEffectsEnabled || !IsHandleCreated)
        {
            HideDetailDrawerImmediately();
            return;
        }

        int target = Math.Max(1, _drawerTargetWidth > 0 ? _drawerTargetWidth : _pnlDrawerHost.Width);
        int fromLeft = Math.Clamp(_contentDetailPanel.Left, DrawerBorderWidth, target);
        _contentDetailPanel.Enabled = false;
        StartDrawerAnimation(fromLeft, target, opening: false, DrawerCloseDurationMs);
    }

    private void HideDetailDrawerImmediately()
    {
        StopDrawerAnimation();
        _drawerAfterShown = null;
        _pnlDrawerHost.Visible = false;
        _pnlDrawerHost.Width = 0;
        _contentDetailPanel.Enabled = true;
        _contentDetailPanel.Dock = DockStyle.None;
        InvokeDrawerAfterHidden();
    }

    private void StartDrawerAnimation(int fromLeft, int toLeft, bool opening, int durationMs)
    {
        _drawerAnimationFromLeft = Math.Clamp(fromLeft, DrawerBorderWidth, _drawerTargetWidth);
        _drawerAnimationToLeft = Math.Clamp(toLeft, DrawerBorderWidth, _drawerTargetWidth);
        _drawerAnimationOpening = opening;
        _drawerAnimationDurationMs = Math.Max(1, durationMs);
        _drawerAnimationStartMs = Environment.TickCount64;

        if (_drawerAnimationTimer is null)
        {
            _drawerAnimationTimer = new System.Windows.Forms.Timer { Interval = 16 };
            _drawerAnimationTimer.Tick += (_, _) => AdvanceDrawerAnimation();
        }
        if (!_drawerAnimationTimer.Enabled) _drawerAnimationTimer.Start();
        AdvanceDrawerAnimation();
    }

    private void AdvanceDrawerAnimation()
    {
        if (_drawerAnimationTimer is null) return;
        double elapsed = Environment.TickCount64 - _drawerAnimationStartMs;
        double t = Math.Clamp(elapsed / _drawerAnimationDurationMs, 0d, 1d);
        double eased = _drawerAnimationOpening
            ? 1d - Math.Pow(1d - t, 3d)
            : t * t * t;
        int left = (int)Math.Round(_drawerAnimationFromLeft + (_drawerAnimationToLeft - _drawerAnimationFromLeft) * eased);
        PositionDrawerContent(left, _drawerTargetWidth);

        if (t < 1d) return;

        _drawerAnimationTimer.Stop();
        if (_drawerAnimationOpening)
        {
            PositionDrawerContent(DrawerBorderWidth, _drawerTargetWidth);
            InvokeDrawerAfterShown();
            return;
        }

        _pnlDrawerHost.Visible = false;
        _pnlDrawerHost.Width = 0;
        _contentDetailPanel.Enabled = true;
        _contentDetailPanel.Dock = DockStyle.None;
        InvokeDrawerAfterHidden();
    }

    private void InvokeDrawerAfterShown()
    {
        var pending = _drawerAfterShown;
        _drawerAfterShown = null;
        pending?.Invoke();
    }

    private void InvokeDrawerAfterHidden()
    {
        var pending = _drawerAfterHidden;
        _drawerAfterHidden = null;
        pending?.Invoke();
    }

    private void StopDrawerAnimation() => _drawerAnimationTimer?.Stop();
}
