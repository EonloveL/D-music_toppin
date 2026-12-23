using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MusicToppin;

/// <summary>
/// 保留 OwnerDraw 自绘选中行/强调竖条/置顶色的 ListView，
/// 通过隐藏原生滚动条并配合 <see cref="UiVScrollBar"/> 实现深浅主题统一滚动条。
/// 不调用 SetWindowTheme，不改变原有单选/拖动排序/键盘行为。
/// </summary>
internal sealed class UiListView : ListView
{
    private const int SB_BOTH = 3;
    private const int WM_PAINT = 0x000F;
    private const int WM_SIZE = 0x0005;
    private const int WM_WINDOWPOSCHANGED = 0x0047;
    private const int WM_NCCALCSIZE = 0x0083;
    private const int WM_HSCROLL = 0x0114;
    private const int WM_VSCROLL = 0x0115;
    private const int WM_MOUSEWHEEL = 0x020A;
    private const int WM_KEYUP = 0x0101;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_LBUTTONDOWN = 0x0201;

    private const int LVM_FIRST = 0x1000;
    private const int LVM_SCROLL = LVM_FIRST + 20;
    private const int LVM_GETTOPINDEX = LVM_FIRST + 39;
    private const int LVM_GETCOUNTPERPAGE = LVM_FIRST + 40;

    [DllImport("user32.dll")]
    private static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    public event EventHandler ViewportChanged;

    private int _lastTop = -1;
    private int _lastVisible = -1;
    private int _lastCount = -1;
    private bool _suppressNotify;
    private int _wheelRemainder;

    public int GetTopIndex()
    {
        if (!IsHandleCreated || Items.Count == 0) return 0;
        var v = SendMessage(Handle, LVM_GETTOPINDEX, IntPtr.Zero, IntPtr.Zero).ToInt32();
        return v < 0 ? 0 : v;
    }

    public int GetVisibleRowCount()
    {
        if (!IsHandleCreated) return 0;
        var v = SendMessage(Handle, LVM_GETCOUNTPERPAGE, IntPtr.Zero, IntPtr.Zero).ToInt32();
        return v < 0 ? 0 : v;
    }

    public int GetRowHeight()
    {
        if (Items.Count > 0)
        {
            var h = Items[0].Bounds.Height;
            if (h > 4) return h;
        }
        return Math.Max(16, Font.Height + 6);
    }

    public void HideNativeScrollBars()
    {
        if (!IsHandleCreated || IsDisposed) return;
        // 隐藏原生纵/横滚动条：滚轮已由 WndProc 的 WM_MOUSEWHEEL 手动按行驱动，不依赖原生滚动条可见性
        try { ShowScrollBar(Handle, SB_BOTH, false); } catch { }
    }

    public void ScrollToTopIndex(int targetTop)
    {
        if (!IsHandleCreated || Items.Count == 0) return;
        var visible = Math.Max(1, GetVisibleRowCount());
        var maxTop = Math.Max(0, Items.Count - visible);
        if (targetTop < 0) targetTop = 0;
        if (targetTop > maxTop) targetTop = maxTop;

        var current = GetTopIndex();
        var deltaRows = targetTop - current;
        if (deltaRows == 0) return;

        var rowH = GetRowHeight();
        var dy = deltaRows * rowH;
        _suppressNotify = true;
        try
        {
            SendMessage(Handle, LVM_SCROLL, IntPtr.Zero, new IntPtr(dy));
            HideNativeScrollBars();
        }
        finally
        {
            _suppressNotify = false;
        }
        NotifyViewport(force: true);
    }

    public void ScrollByRows(int deltaRows)
    {
        if (!IsHandleCreated || Items.Count == 0 || deltaRows == 0) return;
        ScrollToTopIndex(GetTopIndex() + deltaRows);
    }

    public void NotifyViewport(bool force = false)
    {
        if (_suppressNotify || IsDisposed) return;
        var top = GetTopIndex();
        var vis = GetVisibleRowCount();
        var cnt = Items.Count;
        if (!force && top == _lastTop && vis == _lastVisible && cnt == _lastCount) return;
        _lastTop = top;
        _lastVisible = vis;
        _lastCount = cnt;
        ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        HideNativeScrollBars();
        NotifyViewport(force: true);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        HideNativeScrollBars();
        NotifyViewport(force: true);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_NCCALCSIZE)
        {
            // 避免在 WM_NCCALCSIZE 处理前调用 ShowScrollBar 造成非客户区重入重算
            base.WndProc(ref m);
            HideNativeScrollBars();
            return;
        }

        if (m.Msg == WM_MOUSEWHEEL)
        {
            // 实测：ShowScrollBar 隐藏原生纵滚动条后原生 ListView 不再处理滚轮，必须自行按行滚动
            var rawDelta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
            if (rawDelta != 0)
            {
                var lines = SystemInformation.MouseWheelScrollLines;
                if (lines == -1) lines = Math.Max(1, GetVisibleRowCount() - 1); // 系统设为整页滚动
                if (lines <= 0) lines = 3;
                _wheelRemainder += rawDelta;
                var steps = _wheelRemainder / 120; // 向上滚 rawDelta>0 → steps>0 → TopIndex 减小
                _wheelRemainder %= 120;
                if (steps != 0) ScrollByRows(-steps * lines);
            }
            HideNativeScrollBars();
            NotifyViewport(force: true);
            m.Result = IntPtr.Zero;
            return;
        }

        base.WndProc(ref m);

        switch (m.Msg)
        {
            case WM_PAINT:
            case WM_SIZE:
            case WM_WINDOWPOSCHANGED:
                HideNativeScrollBars();
                NotifyViewport();
                break;
            case WM_VSCROLL:
            case WM_HSCROLL:
            case WM_KEYUP:
            case WM_KEYDOWN:
            case WM_LBUTTONDOWN:
                HideNativeScrollBars();
                NotifyViewport();
                break;
        }
    }
}

/// <summary>主题跟随的自绘纵向滚动条（无计时器、仅交互与同步时重绘）。</summary>
internal sealed class UiVScrollBar : Control
{
    private UiListView _target;
    private ScrollThumbMetrics _metrics;
    private bool _hoverThumb;
    private bool _dragging;
    private int _dragStartY;
    private int _dragStartThumbTop;

    public UiVScrollBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Default;
        Width = 12;
        Height = 100;
        // 初始保持可见交由 Sync() 按内容决定显隐，避免 Visible=false → Dock 跳过 → Height=0 的死锁
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) Sync();
    }

    public void Attach(UiListView target)
    {
        if (ReferenceEquals(_target, target)) return;
        if (_target != null)
        {
            _target.ViewportChanged -= OnTargetViewportChanged;
            _target.SizeChanged -= OnTargetViewportChanged;
        }
        _target = target;
        if (_target != null)
        {
            _target.ViewportChanged += OnTargetViewportChanged;
            _target.SizeChanged += OnTargetViewportChanged;
        }
        Sync();
    }

    private void OnTargetViewportChanged(object sender, EventArgs e)
    {
        Sync();
    }

    private int TrackTopPad()
    {
        // 避开 ListView 表头高度，让轨道视觉上从首行开始贴合列表内容区
        if (_target != null && _target.HeaderStyle != ColumnHeaderStyle.None && _target.IsHandleCreated)
        {
            var scale = DeviceDpi / 96f;
            return Math.Max(20, (int)Math.Round(24 * scale));
        }
        return 2;
    }

    private int TrackBottomPad() => 2;

    private int TrackHeight()
    {
        return Math.Max(0, Height - TrackTopPad() - TrackBottomPad());
    }

    private int MinThumbHeight()
    {
        return Math.Max(22, (int)Math.Round(24 * DeviceDpi / 96f));
    }

    public void Sync()
    {
        if (IsDisposed || _target == null || _target.IsDisposed) return;

        var total = _target.Items.Count;
        var visible = _target.GetVisibleRowCount();
        var top = _target.GetTopIndex();

        // needed 依据目标 ListView（Dock=Fill 可见）的真实高度计算，绝不依赖自身可能因隐藏而未布局的高度
        var targetH = _target.Height;
        var availTrackH = Math.Max(0, targetH - TrackTopPad() - TrackBottomPad());
        var needed = _target.IsHandleCreated && total > 0 && visible > 0 && total > visible && availTrackH > 12;
        if (Visible != needed)
        {
            Visible = needed;
            if (Parent != null) Parent.PerformLayout();
        }

        var trackH = TrackHeight();
        if (!needed || trackH <= 12)
        {
            _metrics = new ScrollThumbMetrics();
            Invalidate();
            return;
        }

        var next = UiScrollMath.ComputeThumb(total, visible, top, trackH, MinThumbHeight());
        if (next.Needed != _metrics.Needed ||
            next.ThumbTop != _metrics.ThumbTop ||
            next.ThumbHeight != _metrics.ThumbHeight ||
            next.MaxTopIndex != _metrics.MaxTopIndex)
        {
            _metrics = next;
            Invalidate();
        }
    }

    private Rectangle ThumbRect()
    {
        var s = DeviceDpi / 96f;
        var inset = Math.Max(2, (int)Math.Round(2.5f * s));
        var w = Math.Max(4, Width - inset * 2);
        return new Rectangle(inset, TrackTopPad() + _metrics.ThumbTop, w, Math.Max(8, _metrics.ThumbHeight));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragging && _target != null && _metrics.Needed)
        {
            var deltaY = e.Y - _dragStartY;
            var newTop = _dragStartThumbTop + deltaY;
            var total = _target.Items.Count;
            var visible = Math.Max(1, _target.GetVisibleRowCount());
            var targetIdx = UiScrollMath.TopIndexFromThumbTop(newTop, TrackHeight(), _metrics.ThumbHeight, total, visible);
            _target.ScrollToTopIndex(targetIdx);
            return;
        }

        var hover = _metrics.Needed && ThumbRect().Contains(e.Location);
        if (hover != _hoverThumb)
        {
            _hoverThumb = hover;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (!_dragging && _hoverThumb)
        {
            _hoverThumb = false;
            Invalidate();
        }
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || _target == null || !_metrics.Needed)
        {
            base.OnMouseDown(e);
            return;
        }

        var thumb = ThumbRect();
        if (thumb.Contains(e.Location))
        {
            _dragging = true;
            _dragStartY = e.Y;
            _dragStartThumbTop = _metrics.ThumbTop;
            Capture = true;
            Invalidate();
            return;
        }

        var total = _target.Items.Count;
        var visible = Math.Max(1, _target.GetVisibleRowCount());
        var current = _target.GetTopIndex();
        var dir = e.Y < thumb.Top ? -1 : 1;
        _target.ScrollToTopIndex(UiScrollMath.PageDelta(current, visible, total, dir));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_dragging)
        {
            _dragging = false;
            Capture = false;
            _hoverThumb = ThumbRect().Contains(e.Location);
            Invalidate();
        }
        base.OnMouseUp(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (_target != null && _metrics.Needed && e.Delta != 0)
        {
            var lines = SystemInformation.MouseWheelScrollLines;
            if (lines == -1) lines = Math.Max(1, _target.GetVisibleRowCount() - 1);
            if (lines <= 0) lines = 3;
            _target.ScrollByRows(e.Delta > 0 ? -lines : lines);
        }
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Sync();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // 轨道底色：与列表 Surface 一致，顶部留出表头色带保持表头齐平
        using (var bg = new SolidBrush(UiTheme.Surface))
            g.FillRectangle(bg, ClientRectangle);

        var headerH = TrackTopPad();
        if (headerH > 4)
        {
            using (var hb = new SolidBrush(UiTheme.SurfaceAlt))
                g.FillRectangle(hb, 0, 0, Width, headerH);
            using (var sep = new Pen(UiTheme.Border, 1f))
                g.DrawLine(sep, 0, headerH - 1, Width, headerH - 1);
        }

        if (!_metrics.Needed) return;

        var thumb = ThumbRect();
        // 滑块对比度非文字 ≥3.0 保底；hover 朝 TextPrimary 混合使深色变亮、浅色变深（修复 hover 反向变淡变暗）
        Color color;
        if (_dragging)
        {
            color = UiTheme.EnsureContrast(UiTheme.Accent, UiTheme.Surface, 3.2);
        }
        else
        {
            var blendBase = UiTheme.Blend(UiTheme.TextMuted, UiTheme.TextPrimary, _hoverThumb ? 0.45f : 0f);
            color = UiTheme.EnsureContrast(blendBase, UiTheme.Surface, _hoverThumb ? 4.2 : 3.3);
        }

        var radius = Math.Min(thumb.Width / 2f, 4f);
        var rectF = new RectangleF(thumb.X, thumb.Y, thumb.Width, thumb.Height);
        using (var path = UiTheme.RoundRect(rectF, radius))
        using (var brush = new SolidBrush(Color.FromArgb(255, color)))
        {
            g.FillPath(brush, path);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _target != null)
        {
            _target.ViewportChanged -= OnTargetViewportChanged;
            _target.SizeChanged -= OnTargetViewportChanged;
            _target = null;
        }
        base.Dispose(disposing);
    }
}

/// <summary>带 1px 边框与主题跟随自绘纵向滚动条的 ListView 容器。</summary>
internal sealed class UiScrollableListView : Panel
{
    public UiListView List { get; }
    public UiVScrollBar ScrollBar { get; }

    public UiScrollableListView(UiListView list, Control emptyState = null)
    {
        List = list ?? throw new ArgumentNullException(nameof(list));
        Dock = DockStyle.Fill;
        Padding = new Padding(1);
        BackColor = UiTheme.Border;

        var s = DeviceDpi / 96f;
        ScrollBar = new UiVScrollBar
        {
            Dock = DockStyle.Right,
            Width = Math.Max(10, (int)Math.Round(12 * s))
        };

        List.Dock = DockStyle.Fill;
        ScrollBar.Attach(List);

        if (emptyState != null)
        {
            Controls.Add(emptyState);
        }
        Controls.Add(List);
        Controls.Add(ScrollBar);
    }

    public void SyncScrollBar()
    {
        if (IsDisposed) return;
        List.HideNativeScrollBars();
        ScrollBar.Sync();
        List.NotifyViewport(force: true);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (ScrollBar != null && !ScrollBar.IsDisposed)
        {
            var s = DeviceDpi / 96f;
            var w = Math.Max(10, (int)Math.Round(12 * s));
            if (ScrollBar.Width != w) ScrollBar.Width = w;
            ScrollBar.Sync();
        }
    }
}
