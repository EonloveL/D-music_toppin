using System.Runtime.InteropServices;
using System.Text;

namespace MusicToppin;

/// <summary>
/// 管理主屏 / 副屏任务栏上的歌词条窗口：枚举 Shell_TrayWnd / Shell_SecondaryTrayWnd，
/// 按设置选择显示器，每个任务栏一个贴靠覆盖窗口，任务栏重建时自动清理。
/// </summary>
internal sealed class TaskbarLyricsHost : IDisposable
{
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder buffer, int max);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    private sealed class TaskbarInfo
    {
        public IntPtr Handle;
        public bool Primary;
        public string DeviceName = "";
    }

    private readonly Dictionary<IntPtr, TaskbarLyricsForm> _forms = new Dictionary<IntPtr, TaskbarLyricsForm>();
    private List<TaskbarInfo> _taskbars = new List<TaskbarInfo>();
    private DateTime _taskbarsAtUtc = DateTime.MinValue;
    private bool _disposed;

    public bool IsDisposed { get { return _disposed; } }

    public void Update(TaskbarLyricsState state, bool enabled, int monitorMode, int width, int align,
        int opacity, bool clickThrough)
    {
        if (_disposed) return;

        if (!enabled)
        {
            DisposeAll();
            return;
        }

        if (state == null || !state.Visible)
        {
            var hidden = new TaskbarLyricsState();
            foreach (var form in _forms.Values)
            {
                try { form.UpdateState(hidden); } catch { }
            }
            return;
        }

        var taskbars = GetTaskbars();
        var selected = new List<TaskbarInfo>();
        if (monitorMode == 2)
        {
            selected.AddRange(taskbars);
        }
        else if (monitorMode == 1)
        {
            var mouseScreen = Screen.FromPoint(Cursor.Position).DeviceName;
            foreach (var tb in taskbars)
            {
                if (string.Equals(tb.DeviceName, mouseScreen, StringComparison.OrdinalIgnoreCase)) selected.Add(tb);
            }
            if (selected.Count == 0)
            {
                foreach (var tb in taskbars) if (tb.Primary) selected.Add(tb);
            }
        }
        else
        {
            foreach (var tb in taskbars) if (tb.Primary) selected.Add(tb);
        }

        var keep = new HashSet<IntPtr>();
        foreach (var tb in selected)
        {
            keep.Add(tb.Handle);
            TaskbarLyricsForm form;
            if (!_forms.TryGetValue(tb.Handle, out form) || form.IsDisposed)
            {
                form = new TaskbarLyricsForm(tb.Handle);
                _forms[tb.Handle] = form;
            }
            form.WidthSetting = width;
            form.Align = align;
            form.OpacityPercent = opacity;
            form.ClickThrough = clickThrough;
            try { form.UpdateState(state); } catch { }
        }

        if (_forms.Count > keep.Count)
        {
            var remove = new List<IntPtr>();
            foreach (var kv in _forms)
            {
                if (!keep.Contains(kv.Key)) remove.Add(kv.Key);
            }
            foreach (var h in remove)
            {
                TaskbarLyricsForm form;
                if (!_forms.TryGetValue(h, out form)) continue;
                _forms.Remove(h);
                try { form.Dispose(); } catch { }
            }
        }
    }

    /// <summary>任务栏窗口列表缓存 2 秒，避免每次 500ms 刷新都枚举全系统窗口。</summary>
    private List<TaskbarInfo> GetTaskbars()
    {
        if (DateTime.UtcNow - _taskbarsAtUtc < TimeSpan.FromSeconds(2)) return _taskbars;
        _taskbars = EnumerateTaskbars();
        _taskbarsAtUtc = DateTime.UtcNow;
        return _taskbars;
    }

    private static List<TaskbarInfo> EnumerateTaskbars()
    {
        var result = new List<TaskbarInfo>();
        try
        {
            EnumWindows((h, l) =>
            {
                try
                {
                    var sb = new StringBuilder(64);
                    GetClassName(h, sb, sb.Capacity);
                    var cls = sb.ToString();
                    var primary = cls == "Shell_TrayWnd";
                    if (!primary && cls != "Shell_SecondaryTrayWnd") return true;
                    if (!IsWindowVisible(h)) return true;

                    RECT r;
                    if (!GetWindowRect(h, out r)) return true;
                    var rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                    if (rect.Width <= 0 || rect.Height <= 0) return true;
                    var screen = Screen.FromRectangle(rect);
                    result.Add(new TaskbarInfo
                    {
                        Handle = h,
                        Primary = primary,
                        DeviceName = screen != null ? (screen.DeviceName ?? "") : ""
                    });
                }
                catch { }
                return true;
            }, IntPtr.Zero);
        }
        catch { }
        return result;
    }

    public void InvalidateAll()
    {
        if (_disposed) return;
        foreach (var form in _forms.Values)
        {
            try { if (!form.IsDisposed) form.Invalidate(); } catch { }
        }
    }

    private void DisposeAll()
    {
        foreach (var form in _forms.Values)
        {
            try { form.Dispose(); } catch { }
        }
        _forms.Clear();
    }

    public void Dispose()
    {
        _disposed = true;
        DisposeAll();
    }
}
