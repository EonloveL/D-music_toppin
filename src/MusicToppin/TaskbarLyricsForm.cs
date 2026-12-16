using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;

namespace MusicToppin;

/// <summary>
/// Windows 11 任务栏贴靠歌词条。
/// Win11 任务栏是 XAML，不开放第三方内嵌接口；这里用无边框置顶覆盖窗口贴在主任务栏
/// 应用图标区和系统托盘之间的空白区，视觉上像嵌在任务栏里。
/// </summary>
internal sealed class TaskbarLyricsForm : Form
{
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const int WM_NCHITTEST = 0x0084;
    private const int HTTRANSPARENT = -1;
    private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string windowName);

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
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    private TaskbarLyricsState _state = new TaskbarLyricsState();
    private string _stateKey = "";
    private bool _shown;
    private Rectangle _lastBounds;
    private float _fontScale;
    private Font _titleFont;
    private Font _artistFont;
    private Font _lyricFont;

    public TaskbarLyricsForm()
    {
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
            cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT;
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        // WS_EX_TRANSPARENT 在顶层窗口上不足以保证点击穿透，显式把命中测试交给下层任务栏
        if (m.Msg == WM_NCHITTEST)
        {
            m.Result = new IntPtr(HTTRANSPARENT);
            return;
        }
        base.WndProc(ref m);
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

    /// <summary>由 TrayApp 每 500ms 推入一次（和 NowPlayingService 轮询同频）。</summary>
    public void UpdateState(TaskbarLyricsState state)
    {
        if (IsDisposed) return;
        _state = state ?? new TaskbarLyricsState();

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

        var rect = placement.Value;
        var boundsChanged = rect != _lastBounds;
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

        var key = BuildStateKey(_state, rect);
        if (boundsChanged || !string.Equals(key, _stateKey, StringComparison.Ordinal))
        {
            _stateKey = key;
            Invalidate();
        }
    }

    private static string BuildStateKey(TaskbarLyricsState s, Rectangle rect)
    {
        return rect.X + "," + rect.Y + "," + rect.Width + "," + rect.Height + "|" +
               s.Visible + "|" + s.Playing + "|" + s.HasProgress + "|" +
               s.Progress.ToString("0.###") + "|" + s.HasLyric + "|" + s.LyricsLoading + "|" +
               (s.Title ?? "") + "|" + (s.Artist ?? "") + "|" + (s.Lyric ?? "") + "|" +
               (s.NextLyric ?? "");
    }

    /// <summary>找主屏 Shell_TrayWnd 的空白区；全屏/自动隐藏/竖排时返回 null（隐藏歌词条）。</summary>
    private Rectangle? FindPlacement()
    {
        var taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero || !IsWindow(taskbar) || !IsWindowVisible(taskbar)) return null;

        RECT tr;
        if (!GetWindowRect(taskbar, out tr)) return null;
        var taskbarRect = Rectangle.FromLTRB(tr.Left, tr.Top, tr.Right, tr.Bottom);
        if (taskbarRect.Width < 200 || taskbarRect.Height < 24) return null;

        // 竖排任务栏暂不处理
        if (taskbarRect.Width < taskbarRect.Height * 3) return null;

        var screen = Screen.FromRectangle(taskbarRect);
        var screenBounds = screen.Bounds;
        if (taskbarRect.IntersectsWith(screenBounds) == false) return null;

        var fg = GetForegroundWindow();
        if (fg != IntPtr.Zero && fg != taskbar && IsFullscreenWindow(fg, screenBounds, taskbar)) return null;

        var scale = GetScale(taskbar);
        var margin = (int)Math.Round(6 * scale);
        var taskbarMidY = taskbarRect.Top + (taskbarRect.Height - 2) / 2;

        // 系统托盘左边界
        var tray = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        RECT trayRect = default(RECT);
        var hasTray = tray != IntPtr.Zero && GetWindowRect(tray, out trayRect) && trayRect.Right > trayRect.Left;
        var rightBound = hasTray ? Math.Min(trayRect.Left, taskbarRect.Right) - margin : taskbarRect.Right - (int)(180 * scale);

        // 居中/左对齐的应用图标区右边界
        var reBar = FindWindowEx(taskbar, IntPtr.Zero, "ReBarWindow32", null);
        RECT reBarRect = default(RECT);
        var hasReBar = reBar != IntPtr.Zero && GetWindowRect(reBar, out reBarRect) && reBarRect.Right > reBarRect.Left;
        var leftBound = hasReBar ? Math.Max(reBarRect.Right, taskbarRect.Left) + margin : taskbarRect.Left + (int)(200 * scale);

        var gapStart = leftBound;
        var gapEnd = rightBound;
        if (gapEnd - gapStart < 160 * scale)
        {
            // 右对齐/左对齐布局兜底：尝试应用图标区左侧的空白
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

        var maxWidth = Math.Min(gap, (int)(760 * scale));
        var width = Math.Max((int)(160 * scale), maxWidth);
        var x = gapStart + (gap - width) / 2;
        var height = Math.Max((int)(24 * scale), taskbarRect.Height - (int)(8 * scale));
        var y = taskbarMidY - height / 2;

        return new Rectangle(x, y, width, height);
    }

    private static bool IsFullscreenWindow(IntPtr fg, Rectangle screenBounds, IntPtr taskbar)
    {
        if (fg == taskbar) return false;

        var sb = new StringBuilder(64);
        GetClassName(fg, sb, sb.Capacity);
        var cls = sb.ToString();
        if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return false;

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

        var theme = HudRenderer.Theme ?? HudTheme.Default;
        var bounds = ClientRectangle;
        using (var bg = new SolidBrush(Color.FromArgb(240, 24, 26, 32)))
            g.FillRectangle(bg, bounds);
        using (var border = new Pen(Color.FromArgb(70, theme.Accent), Math.Max(1f, scale)))
            g.DrawRectangle(border, 0.5f, 0.5f, Math.Max(0, Width - 1f), Math.Max(0, Height - 1f));

        var pad = (int)Math.Round(10 * scale);
        var dotSize = (int)Math.Round(6 * scale);
        var dotX = pad;
        var titleX = pad + dotSize + (int)Math.Round(6 * scale);
        var titleH = (int)Math.Round(Height * 0.44f);

        using (var dot = new SolidBrush(_state.Playing ? theme.Accent : Color.FromArgb(180, 150, 155, 165)))
            g.FillEllipse(dot, dotX, Math.Max(1, (titleH - dotSize) / 2), dotSize, dotSize);

        var title = _state.Title ?? "";
        var artist = _state.Artist ?? "";
        var fullRight = Width - pad;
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
        var lyricColor = lyricHasContent ? HudTheme.Blend(theme.Accent, Color.White, 0.25f) : theme.Artist;
        var progressPad = _state.HasProgress ? (int)Math.Round(3 * scale) : 0;
        var lyricRect = new RectangleF(pad, titleH, Math.Max(0, Width - pad * 2),
            Math.Max(0, Height - titleH - progressPad));
        DrawTrimmed(g, lyricText, _lyricFont, lyricColor, lyricRect);

        if (_state.HasProgress)
        {
            var barW = Math.Max(0, Width - pad * 2);
            var barY = Height - (int)Math.Round(3 * scale);
            var barH = Math.Max(1, (int)Math.Round(2 * scale));
            using (var track = new SolidBrush(Color.FromArgb(55, 255, 255, 255)))
                g.FillRectangle(track, pad, barY, barW, barH);
            using (var fill = new SolidBrush(theme.Accent))
                g.FillRectangle(fill, pad, barY, (int)Math.Round(barW * _state.Progress), barH);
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
