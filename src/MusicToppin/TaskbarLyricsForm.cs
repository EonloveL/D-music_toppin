using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;

namespace MusicToppin;

/// <summary>
/// Windows 11 任务栏贴靠歌词条。
/// Win11 任务栏是 XAML，不开放第三方内嵌接口；这里用无边框置顶覆盖窗口贴在
/// 指定任务栏（主/副屏）应用图标区与系统托盘之间的空白区，视觉上像嵌在任务栏里。
/// 竖排任务栏会把内容旋转 90° 贴靠。
/// </summary>
internal sealed class TaskbarLyricsForm : Form
{
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int GWL_EXSTYLE = -20;
    private const uint LWA_ALPHA = 0x00000002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    private struct Placement
    {
        public Rectangle Bounds;
        public bool Vertical;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string windowName);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder buffer, int max);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hWnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    private readonly IntPtr _taskbar;
    private TaskbarLyricsState _state = new TaskbarLyricsState();
    private string _stateKey = "";
    private bool _shown;
    private bool _vertical;
    private Rectangle _lastBounds;
    private float _fontScale;
    private Font _titleFont;
    private Font _artistFont;
    private Font _lyricFont;

    // 由 TaskbarLyricsHost 在每次 UpdateState 前设置
    public int WidthSetting;
    public int Align;
    public int OpacityPercent = 100;

    private int _appliedOpacity = -1;

    private bool _clickThrough = true;
    public bool ClickThrough
    {
        get { return _clickThrough; }
        set
        {
            if (_clickThrough == value) return;
            _clickThrough = value;
            ApplyClickThroughStyle();
        }
    }

    public TaskbarLyricsForm(IntPtr taskbar)
    {
        _taskbar = taskbar;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(-10000, -10000);
        Size = new Size(10, 10);
        BackColor = Color.FromArgb(24, 26, 32);
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint, true);
    }

    protected override bool ShowWithoutActivation
    {
        get { return true; }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            if (_clickThrough) cp.ExStyle |= WS_EX_TRANSPARENT;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyClickThroughStyle();
        ApplyLayeredOpacity();
    }

    /// <summary>用 SetWindowLong 实时切换 WS_EX_TRANSPARENT（不触发 UpdateStyles，和 HudForm 一致）。</summary>
    private void ApplyClickThroughStyle()
    {
        if (!IsHandleCreated || IsDisposed) return;
        var ex = GetWindowLong(Handle, GWL_EXSTYLE);
        ex = _clickThrough ? (ex | WS_EX_TRANSPARENT) : (ex & ~WS_EX_TRANSPARENT);
        SetWindowLong(Handle, GWL_EXSTYLE, ex);
    }

    /// <summary>窗口始终带 WS_EX_LAYERED，必须显式设置 alpha，否则默认 100% 时可能不渲染。</summary>
    private void ApplyLayeredOpacity()
    {
        if (!IsHandleCreated || IsDisposed) return;
        var pct = Math.Max(40, Math.Min(100, OpacityPercent));
        _appliedOpacity = pct;
        var alpha = (byte)Math.Round(pct * 255.0 / 100.0);
        SetLayeredWindowAttributes(Handle, 0, alpha, LWA_ALPHA);
    }

    private float GetScale(IntPtr hwnd)
    {
        try
        {
            if (hwnd != IntPtr.Zero)
            {
                var dpi = GetDpiForWindow(hwnd);
                if (dpi >= 96) return dpi / 96f;
            }
        }
        catch { }
        return Math.Max(1f, DeviceDpi / 96f);
    }

    /// <summary>由 TaskbarLyricsHost 每 500ms 推入一次（和 NowPlayingService 轮询同频）。</summary>
    public void UpdateState(TaskbarLyricsState state)
    {
        if (IsDisposed) return;
        _state = state ?? new TaskbarLyricsState();

        var opacityPct = Math.Max(40, Math.Min(100, OpacityPercent));
        if (opacityPct != _appliedOpacity) ApplyLayeredOpacity();

        var placement = FindPlacement();
        var shouldShow = _state.Visible && placement.HasValue;

        if (!shouldShow)
        {
            if (_shown)
            {
                Hide();
                _shown = false;
            }
            return;
        }

        var p = placement.Value;
        var rect = p.Bounds;
        var orientationChanged = p.Vertical != _vertical;
        _vertical = p.Vertical;
        var boundsChanged = rect != _lastBounds || orientationChanged;
        var wasShown = _shown;
        if (!_shown)
        {
            Show();
            _shown = true;
        }

        if (!wasShown || boundsChanged || !Visible)
        {
            SetWindowPos(Handle, HWND_TOPMOST, rect.X, rect.Y, rect.Width, rect.Height,
                SWP_NOACTIVATE | SWP_SHOWWINDOW);
            _lastBounds = rect;
        }

        var key = BuildStateKey(_state, rect, _vertical);
        if (boundsChanged || !string.Equals(key, _stateKey, StringComparison.Ordinal))
        {
            _stateKey = key;
            Invalidate();
        }
    }

    private static string BuildStateKey(TaskbarLyricsState s, Rectangle rect, bool vertical)
    {
        return (vertical ? "v" : "h") + "|" + rect.X + "," + rect.Y + "," + rect.Width + "," + rect.Height + "|" +
               s.Visible + "|" + s.Playing + "|" + s.HasProgress + "|" +
               s.Progress.ToString("0.###") + "|" + s.HasLyric + "|" + s.LyricsLoading + "|" +
               (s.Title ?? "") + "|" + (s.Artist ?? "") + "|" + (s.Lyric ?? "") + "|" +
               (s.NextLyric ?? "");
    }

    /// <summary>找指定任务栏的空白区；全屏/自动隐藏/容不下时返回 null（隐藏歌词条）。</summary>
    private Placement? FindPlacement()
    {
        if (_taskbar == IntPtr.Zero || !IsWindow(_taskbar) || !IsWindowVisible(_taskbar)) return null;

        RECT tr;
        if (!GetWindowRect(_taskbar, out tr)) return null;
        var taskbarRect = Rectangle.FromLTRB(tr.Left, tr.Top, tr.Right, tr.Bottom);
        var horizontal = taskbarRect.Width > taskbarRect.Height * 3;
        var vertical = taskbarRect.Height > taskbarRect.Width * 3;
        if (!horizontal && !vertical) return null;
        if (horizontal && (taskbarRect.Width < 200 || taskbarRect.Height < 24)) return null;
        if (vertical && (taskbarRect.Height < 200 || taskbarRect.Width < 24)) return null;

        var screen = Screen.FromRectangle(taskbarRect);
        var screenBounds = screen.Bounds;
        if (!taskbarRect.IntersectsWith(screenBounds)) return null;

        var fg = GetForegroundWindow();
        if (fg != IntPtr.Zero && fg != _taskbar && IsFullscreenWindow(fg, screenBounds, _taskbar)) return null;

        var scale = GetScale(_taskbar);
        var margin = (int)Math.Round(6 * scale);

        var tray = FindWindowEx(_taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        RECT trayRect = default(RECT);
        var hasTray = tray != IntPtr.Zero && GetWindowRect(tray, out trayRect) && trayRect.Right > trayRect.Left;
        var reBar = FindWindowEx(_taskbar, IntPtr.Zero, "ReBarWindow32", null);
        RECT reBarRect = default(RECT);
        var hasReBar = reBar != IntPtr.Zero && GetWindowRect(reBar, out reBarRect) && reBarRect.Right > reBarRect.Left;

        if (horizontal)
        {
            var rightBound = hasTray ? Math.Min(trayRect.Left, taskbarRect.Right) - margin : taskbarRect.Right - (int)(180 * scale);
            var leftBound = hasReBar ? Math.Max(reBarRect.Right, taskbarRect.Left) + margin : taskbarRect.Left + (int)(200 * scale);

            var gapStart = leftBound;
            var gapEnd = rightBound;
            if (gapEnd - gapStart < 160 * scale)
            {
                var leftStart = taskbarRect.Left + margin;
                var leftEnd = hasReBar ? reBarRect.Left - margin : taskbarRect.Left;
                if (leftEnd - leftStart > gapEnd - gapStart && leftEnd - leftStart >= 180 * scale)
                {
                    gapStart = leftStart;
                    gapEnd = leftEnd;
                }
            }

            var gap = gapEnd - gapStart;
            if (gap < 160 * scale) return null;

            var maxWidth = WidthSetting > 0 ? WidthSetting * scale : 760 * scale;
            var width = Math.Min(gap, (int)Math.Max(160 * scale, maxWidth));
            var x = Align == 1 ? gapStart : (Align == 2 ? gapEnd - width : gapStart + (gap - width) / 2);
            var height = Math.Max((int)(24 * scale), taskbarRect.Height - (int)(8 * scale));
            var y = taskbarRect.Top + (taskbarRect.Height - height) / 2;
            return new Placement { Bounds = new Rectangle(x, y, width, height), Vertical = false };
        }

        // 竖排任务栏：优先用应用图标区和托盘之间的那段空白
        if (!hasTray || !hasReBar) return null;
        int vStart, vEnd;
        if (trayRect.Top >= reBarRect.Bottom)
        {
            vStart = reBarRect.Bottom + margin;
            vEnd = trayRect.Top - margin;
        }
        else if (reBarRect.Top >= trayRect.Bottom)
        {
            vStart = trayRect.Bottom + margin;
            vEnd = reBarRect.Top - margin;
        }
        else
        {
            return null;
        }

        var vGap = vEnd - vStart;
        if (vGap < 180 * scale) return null;

        var vMax = WidthSetting > 0 ? WidthSetting * scale : 760 * scale;
        var vHeight = Math.Min(vGap, (int)Math.Max(180 * scale, vMax));
        var vy = Align == 1 ? vStart : (Align == 2 ? vEnd - vHeight : vStart + (vGap - vHeight) / 2);
        var vWidth = Math.Max((int)(24 * scale), taskbarRect.Width - (int)(8 * scale));
        var vx = taskbarRect.Left + (taskbarRect.Width - vWidth) / 2;
        return new Placement { Bounds = new Rectangle(vx, vy, vWidth, vHeight), Vertical = true };
    }

    private static bool IsFullscreenWindow(IntPtr fg, Rectangle screenBounds, IntPtr taskbar)
    {
        if (fg == taskbar) return false;

        var sb = new StringBuilder(64);
        GetClassName(fg, sb, sb.Capacity);
        var cls = sb.ToString();
        if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return false;

        RECT r;
        if (!GetWindowRect(fg, out r)) return false;
        return r.Left <= screenBounds.Left + 2 && r.Top <= screenBounds.Top + 2 &&
               r.Right >= screenBounds.Right - 2 && r.Bottom >= screenBounds.Bottom - 2;
    }

    private void EnsureFonts(float scale)
    {
        if (Math.Abs(scale - _fontScale) < 0.01f && _titleFont != null) return;

        _titleFont?.Dispose();
        _artistFont?.Dispose();
        _lyricFont?.Dispose();

        _fontScale = scale;
        _titleFont = new Font("Microsoft YaHei UI", Math.Max(9f, 12.5f * scale), FontStyle.Bold, GraphicsUnit.Pixel);
        _artistFont = new Font("Microsoft YaHei UI", Math.Max(8.5f, 11.5f * scale), FontStyle.Regular, GraphicsUnit.Pixel);
        _lyricFont = new Font("Microsoft YaHei UI", Math.Max(9.5f, 13f * scale), FontStyle.Regular, GraphicsUnit.Pixel);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width <= 0 || Height <= 0) return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var scale = GetScale(Handle);
        EnsureFonts(scale);

        var vw = _vertical ? Height : Width;
        var vh = _vertical ? Width : Height;
        var state = g.Save();
        if (_vertical)
        {
            // 竖排任务栏：把横向两行布局顺时针旋转 90° 放进窄条
            g.TranslateTransform(Width, 0);
            g.RotateTransform(90);
        }

        try
        {
            PaintContent(g, vw, vh, scale);
        }
        finally
        {
            g.Restore(state);
        }
    }

    private void PaintContent(Graphics g, int width, int height, float scale)
    {
        var theme = HudRenderer.Theme ?? HudTheme.Default;
        using (var bg = new SolidBrush(Color.FromArgb(20, 22, 29)))
            g.FillRectangle(bg, 0, 0, width, height);

        // 左侧精致强调条 + 顶部微光高光线
        var accentW = Math.Max(2f, 2.5f * scale);
        using (var accentBar = new SolidBrush(theme.Accent))
            g.FillRectangle(accentBar, 0, 0, accentW, height);
        using (var topSheen = new Pen(Color.FromArgb(20, 255, 255, 255), Math.Max(1f, scale)))
            g.DrawLine(topSheen, accentW, 0.5f, width - 1f, 0.5f);
        using (var border = new Pen(Color.FromArgb(46, 53, 68), Math.Max(1f, scale)))
            g.DrawRectangle(border, 0.5f, 0.5f, Math.Max(0, width - 1f), Math.Max(0, height - 1f));

        var pad = (int)Math.Round(10 * scale);
        var dotSize = (int)Math.Round(6 * scale);
        var dotX = pad + (int)Math.Round(2 * scale);
        var titleX = dotX + dotSize + (int)Math.Round(6 * scale);
        var titleH = (int)Math.Round(height * 0.44f);
        var dotY = Math.Max(1, (titleH - dotSize) / 2);

        if (_state.Playing)
        {
            var haloPad = (int)Math.Round(2.5f * scale);
            using (var halo = new SolidBrush(Color.FromArgb(54, theme.Accent)))
                g.FillEllipse(halo, dotX - haloPad, dotY - haloPad, dotSize + haloPad * 2, dotSize + haloPad * 2);
        }
        using (var dot = new SolidBrush(_state.Playing ? theme.Accent : Color.FromArgb(180, 150, 155, 165)))
            g.FillEllipse(dot, dotX, dotY, dotSize, dotSize);

        var title = _state.Title ?? "";
        var artist = _state.Artist ?? "";
        var fullRight = width - pad;
        var titleRect = new RectangleF(titleX, 0, Math.Max(0, fullRight - titleX), titleH);
        if (title.Length > 0)
        {
            var titleW = g.MeasureString(title, _titleFont, int.MaxValue, StringFormat.GenericTypographic).Width;
            var artistText = string.IsNullOrEmpty(artist) ? "" : " · " + artist;
            if (titleW + 12 * scale < titleRect.Width && artistText.Length > 0)
            {
                DrawTrimmed(g, title, _titleFont, theme.Title,
                    new RectangleF(titleRect.X, titleRect.Y, titleW + 2 * scale, titleRect.Height));
                DrawTrimmed(g, artistText, _artistFont, theme.Artist,
                    new RectangleF(titleRect.X + titleW + 2 * scale, titleRect.Y,
                        Math.Max(0, titleRect.Right - titleRect.X - titleW - 2 * scale), titleRect.Height));
            }
            else
            {
                var text = string.IsNullOrEmpty(artist) ? title : title + " · " + artist;
                DrawTrimmed(g, text, _titleFont, theme.Title, titleRect);
            }
        }

        var lyricText = TaskbarLyricsModel.LyricDisplayText(_state);
        var lyricHasContent = !string.IsNullOrEmpty(_state.Lyric) || !string.IsNullOrEmpty(_state.NextLyric);
        var lyricColor = lyricHasContent ? HudTheme.Blend(theme.Accent, Color.White, 0.30f) : theme.Artist;
        var progressPad = _state.HasProgress ? (int)Math.Round(4 * scale) : 0;
        var lyricRect = new RectangleF(dotX, titleH, Math.Max(0, width - dotX - pad),
            Math.Max(0, height - titleH - progressPad));
        DrawTrimmed(g, lyricText, _lyricFont, lyricColor, lyricRect);

        if (_state.HasProgress)
        {
            var barW = Math.Max(0, width - dotX - pad);
            var barH = Math.Max(2f, 2.5f * scale);
            var barY = height - barH - Math.Max(1f, 1.5f * scale);
            var barRect = new RectangleF(dotX, barY, barW, barH);
            using (var trackPath = HudRenderer.RoundRect(barRect, barH / 2f))
            using (var track = new SolidBrush(Color.FromArgb(46, 255, 255, 255)))
                g.FillPath(track, trackPath);

            var fillW = barW * (float)_state.Progress;
            if (fillW > 0.5f)
            {
                var fillRect = new RectangleF(dotX, barY, Math.Min(barW, Math.Max(barH, fillW)), barH);
                using (var fillPath = HudRenderer.RoundRect(fillRect, barH / 2f))
                using (var fill = new SolidBrush(theme.Accent))
                    g.FillPath(fill, fillPath);
            }
        }
    }

    private static void DrawTrimmed(Graphics g, string text, Font font, Color color, RectangleF rect)
    {
        if (string.IsNullOrEmpty(text) || rect.Width <= 0 || rect.Height <= 0) return;
        using (var brush = new SolidBrush(color))
        using (var format = new StringFormat())
        {
            format.Trimming = StringTrimming.EllipsisCharacter;
            format.FormatFlags = StringFormatFlags.NoWrap;
            format.LineAlignment = StringAlignment.Center;
            format.Alignment = StringAlignment.Near;
            g.DrawString(text, font, brush, rect, format);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont?.Dispose();
            _artistFont?.Dispose();
            _lyricFont?.Dispose();
            _titleFont = null;
            _artistFont = null;
            _lyricFont = null;
        }
        base.Dispose(disposing);
    }
}
