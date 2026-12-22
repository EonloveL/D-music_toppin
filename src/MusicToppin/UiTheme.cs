using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MusicToppin;

internal enum UiButtonKind
{
    Primary,
    Secondary,
    Danger
}

/// <summary>
/// 轻量深色电竞/直播风 UI 主题与自绘基础控件。
/// 纯 WinForms + GDI+ + 原生 DWM API，零外部依赖、无后台计时器、无常驻负载。
/// </summary>
internal static class UiTheme
{
    public static readonly Color Bg = Color.FromArgb(15, 17, 23);
    public static readonly Color Surface = Color.FromArgb(23, 26, 35);
    public static readonly Color SurfaceAlt = Color.FromArgb(30, 34, 46);
    public static readonly Color SurfaceHover = Color.FromArgb(40, 46, 61);
    public static readonly Color SurfacePressed = Color.FromArgb(20, 23, 31);
    public static readonly Color Border = Color.FromArgb(46, 53, 68);
    public static readonly Color BorderStrong = Color.FromArgb(72, 82, 104);
    public static readonly Color TextPrimary = Color.FromArgb(242, 245, 250);
    public static readonly Color TextSecondary = Color.FromArgb(164, 173, 190);
    public static readonly Color TextMuted = Color.FromArgb(112, 122, 140);
    public static readonly Color Success = Color.FromArgb(52, 211, 153);
    public static readonly Color Warning = Color.FromArgb(251, 191, 36);
    public static readonly Color Danger = Color.FromArgb(248, 113, 113);

    /// <summary>跟随 HUD 主题强调色，保持桌面弹窗与浮窗视觉统一。</summary>
    public static Color Accent
    {
        get
        {
            var t = HudRenderer.Theme;
            var c = t != null ? t.Accent : Color.FromArgb(255, 59, 48);
            return Color.FromArgb(255, c.R, c.G, c.B);
        }
    }

    public static Color AccentHover => Blend(Accent, Color.White, 0.12f);
    public static Color AccentPressed => Blend(Accent, Color.Black, 0.18f);

    private static double LinearChannel(int channel)
    {
        var v = channel / 255.0;
        return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }

    /// <summary>WCAG 2.1 相对亮度（0..1），用于自动选高对比度文字色。</summary>
    public static double Luminance(Color c) =>
        0.2126 * LinearChannel(c.R) + 0.7152 * LinearChannel(c.G) + 0.0722 * LinearChannel(c.B);

    /// <summary>主按钮文字色：按 Accent 相对亮度选深字或白字（WCAG 黑白对比度交叉阈值 0.1791），不随 hover 翻转。</summary>
    public static Color TextOnAccent(Color accent) =>
        Luminance(accent) >= 0.1791 ? Color.FromArgb(15, 17, 23) : Color.White;

    /// <summary>深色面板 Surface 上的强调色文字：若主题色过暗（如纯黑自定义）则向白混合到可读对比度 ≥4.5。</summary>
    public static Color AccentTextOnSurface
    {
        get
        {
            var c = Accent;
            var bgLum = Luminance(Surface);
            for (var i = 0; i < 10; i++)
            {
                var l = Luminance(c);
                var ratio = (Math.Max(l, bgLum) + 0.05) / (Math.Min(l, bgLum) + 0.05);
                if (ratio >= 4.5) break;
                c = Blend(c, Color.White, 0.25f);
            }
            return c;
        }
    }

    public static Color Blend(Color a, Color b, float t)
    {
        if (t < 0f) t = 0f;
        if (t > 1f) t = 1f;
        return Color.FromArgb(
            255,
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_BORDER_COLOR = 34;
    private const int DWMWA_CAPTION_COLOR = 35;

    private static int ToColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);

    public static void ApplyWindowChrome(Form form)
    {
        if (form == null) return;
        void Apply()
        {
            if (form.IsDisposed || !form.IsHandleCreated) return;
            try
            {
                var dark = 1;
                if (DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref dark, sizeof(int));
                }

                var corner = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(form.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));

                var caption = ToColorRef(Bg);
                DwmSetWindowAttribute(form.Handle, DWMWA_CAPTION_COLOR, ref caption, sizeof(int));

                var border = ToColorRef(Border);
                DwmSetWindowAttribute(form.Handle, DWMWA_BORDER_COLOR, ref border, sizeof(int));
            }
            catch
            {
                // 旧版 Windows 忽略即可
            }
        }

        if (form.IsHandleCreated) Apply();
        form.HandleCreated += (_, _) => Apply();
    }

    public static void ApplyForm(Form form, float fontSize = 9f)
    {
        form.BackColor = Bg;
        form.ForeColor = TextPrimary;
        form.Font = new Font("Microsoft YaHei UI", fontSize);
        ApplyWindowChrome(form);
    }

    public static void ApplyMenu(ContextMenuStrip menu)
    {
        if (menu == null) return;
        menu.Renderer = new DarkMenuRenderer();
        menu.BackColor = Surface;
        menu.ForeColor = TextPrimary;
        menu.ShowImageMargin = true;
        menu.ShowCheckMargin = false;
        menu.Font = new Font("Microsoft YaHei UI", 9f);
        menu.Padding = new Padding(4, 5, 4, 5);
    }

    public static UiButton MakeButton(string text, UiButtonKind kind, Size size, Point location = default)
    {
        return new UiButton
        {
            Text = text,
            Kind = kind,
            Size = size,
            Location = location
        };
    }

    public static Panel WrapInput(TextBox box, Point location, int width, int height = 34)
    {
        var focused = false;
        var host = new Panel
        {
            Location = location,
            Size = new Size(width, height),
            BackColor = Color.Transparent, // 让圆角外的四个角透出父窗体背景，避免直角方块底色
            Padding = new Padding(10, 8, 10, 8)
        };
        box.BorderStyle = BorderStyle.None;
        box.BackColor = SurfaceAlt;
        box.ForeColor = TextPrimary;
        box.Dock = DockStyle.Fill;
        box.GotFocus += (_, _) => { focused = true; host.Invalidate(); };
        box.LostFocus += (_, _) => { focused = false; host.Invalidate(); };
        host.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new RectangleF(0.5f, 0.5f, host.Width - 1f, host.Height - 1f);
            using var path = RoundRect(rect, 6f);
            using var fill = new SolidBrush(SurfaceAlt);
            using var pen = new Pen(focused ? Accent : Border, 1f);
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(pen, path);
        };
        host.Click += (_, _) => box.Focus();
        host.Controls.Add(box);
        return host;
    }

    public static void StyleComboBox(UiComboBox box)
    {
        if (box == null) return;
        box.FlatStyle = FlatStyle.Flat;
        box.BackColor = SurfaceAlt;
        box.ForeColor = TextPrimary;
        box.DrawMode = DrawMode.OwnerDrawFixed;
        box.ItemHeight = 24;
        // 绘制已在 UiComboBox.OnDrawItem 中完成，勿再叠加 DrawItem 事件订阅
    }

    public static void StyleListBox(ListBox box, int itemHeight = 26)
    {
        box.BackColor = Surface;
        box.ForeColor = TextPrimary;
        box.BorderStyle = BorderStyle.FixedSingle;
        box.IntegralHeight = false;
        box.DrawMode = DrawMode.OwnerDrawFixed;
        box.ItemHeight = itemHeight;
        box.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= box.Items.Count) return;
            var selected = (e.State & DrawItemState.Selected) != 0;
            var bg = selected
                ? Color.FromArgb(46, 52, 68)
                : (e.Index % 2 == 0 ? Surface : Color.FromArgb(26, 30, 40));

            using (var bgBrush = new SolidBrush(bg))
                e.Graphics.FillRectangle(bgBrush, e.Bounds);

            if (selected)
            {
                using var bar = new SolidBrush(Accent);
                e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 3, 3, e.Bounds.Height - 6);
            }

            var text = box.GetItemText(box.Items[e.Index]);
            var textRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text, box.Font, textRect,
                selected ? TextPrimary : TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };
    }

    public static void StyleListView(ListView list)
    {
        list.BackColor = Surface;
        list.ForeColor = TextPrimary;
        list.BorderStyle = BorderStyle.None;
        list.OwnerDraw = true;
        list.DrawColumnHeader += (_, e) =>
        {
            using var bg = new SolidBrush(SurfaceAlt);
            e.Graphics.FillRectangle(bg, e.Bounds);
            using var border = new Pen(Border, 1f);
            e.Graphics.DrawLine(border, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, list.Font, textRect, TextMuted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        };
        list.DrawItem += (_, e) =>
        {
            var selected = e.Item.Selected;
            var bg = selected
                ? Color.FromArgb(46, 52, 68)
                : (e.ItemIndex % 2 == 0 ? Surface : Color.FromArgb(26, 30, 40));
            using var brush = new SolidBrush(bg);
            e.Graphics.FillRectangle(brush, e.Bounds);
            if (selected)
            {
                using var bar = new SolidBrush(Accent);
                e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 3, 3, e.Bounds.Height - 6);
            }
            using var line = new Pen(Color.FromArgb(34, 39, 51), 1f);
            e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        };
        list.DrawSubItem += (_, e) =>
        {
            var color = e.Item.ForeColor != list.ForeColor && e.Item.ForeColor != SystemColors.WindowText
                ? e.Item.ForeColor
                : (e.ColumnIndex == 0 ? TextMuted : (e.ColumnIndex == 1 ? TextPrimary : TextSecondary));
            var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, list.Font, textRect, color,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };
    }

    private static readonly Font HeaderTitleFont = new Font("Microsoft YaHei UI", 13.5f, FontStyle.Bold);
    private static readonly Font HeaderSubFont = new Font("Microsoft YaHei UI", 8.8f);

    public static Panel MakeHeader(string titleText, string subtitleText, int height = 74)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Top,
            Height = height,
            BackColor = Surface
        };
        panel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var accent = new SolidBrush(Accent);
            e.Graphics.FillRectangle(accent, 0, 0, 4, panel.Height);
            using var line = new Pen(Border, 1f);
            e.Graphics.DrawLine(line, 0, panel.Height - 1, panel.Width, panel.Height - 1);
        };

        var title = new Label
        {
            Text = titleText,
            Font = HeaderTitleFont,
            ForeColor = TextPrimary,
            AutoSize = true,
            Location = new Point(20, string.IsNullOrEmpty(subtitleText) ? (height - 26) / 2 : 14)
        };
        panel.Controls.Add(title);

        if (!string.IsNullOrEmpty(subtitleText))
        {
            var sub = new Label
            {
                Text = subtitleText,
                Font = HeaderSubFont,
                ForeColor = TextSecondary,
                AutoSize = true,
                Location = new Point(21, 44)
            };
            panel.Controls.Add(sub);
        }

        return panel;
    }

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0.1f || r.Width <= 0f || r.Height <= 0f)
        {
            path.AddRectangle(r);
            return path;
        }
        var d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

/// <summary>深色自绘下拉框：统一绘制收起编辑区、下拉箭头按钮区与外边框，避免原生 Flat 白框/浅灰按钮。</summary>
internal sealed class UiComboBox : ComboBox
{
    private const int WM_PAINT = 0x000F;
    private const int WM_NCPAINT = 0x0085;
    private const int WM_PRINT = 0x0317;
    private const int WM_PRINTCLIENT = 0x0318;

    public UiComboBox()
    {
        FlatStyle = FlatStyle.Flat;
        BackColor = UiTheme.SurfaceAlt;
        ForeColor = UiTheme.TextPrimary;
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 24;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        base.OnDrawItem(e);

        bool isEdit = (e.State & DrawItemState.ComboBoxEdit) != 0;
        bool sel = !isEdit && Enabled && (e.State & DrawItemState.Selected) != 0;

        Color bg = !Enabled
            ? UiTheme.Surface
            : (sel ? UiTheme.SurfaceHover : UiTheme.SurfaceAlt);
        using (var b = new SolidBrush(bg))
            e.Graphics.FillRectangle(b, e.Bounds);

        if (sel)
        {
            using (var bar = new SolidBrush(UiTheme.Accent))
                e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 4, 3, Math.Max(0, e.Bounds.Height - 8));
        }

        string text = isEdit
            ? Text
            : (e.Index >= 0 && e.Index < Items.Count ? GetItemText(Items[e.Index]) : Text);

        Color fg = !Enabled
            ? UiTheme.TextMuted
            : (isEdit || sel ? UiTheme.TextPrimary : UiTheme.TextSecondary);

        var textRect = new Rectangle(
            e.Bounds.X + 8,
            e.Bounds.Y,
            Math.Max(0, e.Bounds.Width - 12),
            e.Bounds.Height);

        TextRenderer.DrawText(e.Graphics, text, Font, textRect, fg,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override void WndProc(ref Message m)
    {
        // WM_PRINT / WM_PRINTCLIENT 的 m.WParam 是调用方（含 PrintWindow）传入的目标 HDC，
        // 必须画进这个 HDC；用 Graphics.FromHwnd 会画到屏幕 DC，导致 PrintWindow 截不到覆盖层。
        if (m.Msg == WM_PRINT || m.Msg == WM_PRINTCLIENT)
        {
            base.WndProc(ref m);
            if (m.WParam != IntPtr.Zero)
            {
                using (var g = Graphics.FromHdc(m.WParam))
                    PaintChrome(g);
            }
            return;
        }

        base.WndProc(ref m);

        if (m.Msg == WM_PAINT)
        {
            using (var g = Graphics.FromHwnd(Handle))
                PaintChrome(g);
        }
        else if (m.Msg == WM_NCPAINT)
        {
            IntPtr dc = GetWindowDC(Handle);
            try
            {
                using (var g = Graphics.FromHdc(dc))
                    PaintChrome(g);
            }
            finally
            {
                ReleaseDC(Handle, dc);
            }
        }
    }

    private void PaintChrome(Graphics g)
    {
        if (!IsHandleCreated || Width < 4 || Height < 4) return;

        var info = new COMBOBOXINFO { cbSize = Marshal.SizeOf(typeof(COMBOBOXINFO)) };
        if (!GetComboBoxInfo(Handle, ref info)) return;

        Color btnBg = Enabled ? UiTheme.SurfaceAlt : UiTheme.Surface;

        // 填充矩形与外框线使用 SmoothingMode.None，避免 GDI+ 对 FillRectangle 边缘做半透明羽化
        g.SmoothingMode = SmoothingMode.None;

        // 从编辑区右缘一直填到按钮区右缘，覆盖原生分隔线与浅灰箭头按钮底色
        int stripLeft = Math.Max(1, info.rcItem.Right);
        int stripWidth = Math.Max(0, Width - 1 - stripLeft);
        if (stripWidth > 0)
        {
            using (var sbg = new SolidBrush(btnBg))
                g.FillRectangle(sbg, stripLeft, 1, stripWidth, Height - 2);
        }

        // 编辑区与下拉按钮之间的细分隔线（1px 深色）
        int divX = Math.Min(Math.Max(stripLeft, info.rcButton.Left), Width - 2);
        using (var dp = new SolidBrush(UiTheme.Border))
            g.FillRectangle(dp, divX, 1, 1, Height - 2);

        // 自绘下拉三角箭头（居中于按钮区域）
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float cx = (Math.Max(divX + 1, info.rcButton.Left) + (Width - 2)) / 2f;
        float cy = (Height - 1) / 2f;
        PointF[] tri =
        {
            new PointF(cx - 3.5f, cy - 1.5f),
            new PointF(cx + 3.5f, cy - 1.5f),
            new PointF(cx, cy + 2.5f)
        };
        using (var ab = new SolidBrush(Enabled ? UiTheme.TextSecondary : UiTheme.TextMuted))
            g.FillPolygon(ab, tri);

        // 1px 外边框：聚焦用 BorderStrong，非聚焦用 Border
        g.SmoothingMode = SmoothingMode.None;
        using (var bp = new SolidBrush(Focused && Enabled ? UiTheme.BorderStrong : UiTheme.Border))
        {
            g.FillRectangle(bp, 0, 0, Width, 1);
            g.FillRectangle(bp, 0, Height - 1, Width, 1);
            g.FillRectangle(bp, 0, 0, 1, Height);
            g.FillRectangle(bp, Width - 1, 0, 1, Height);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool GetComboBoxInfo(IntPtr hwnd, ref COMBOBOXINFO info);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct COMBOBOXINFO
    {
        public int cbSize;
        public RECT rcItem;
        public RECT rcButton;
        public int stateButton;
        public IntPtr hwndCombo;
        public IntPtr hwndEdit;
        public IntPtr hwndList;
    }
}

/// <summary>轻量自绘圆角按钮（无动画循环，仅交互状态重绘）。</summary>
internal sealed class UiButton : Button
{
    private bool _hover;
    private bool _pressed;
    private readonly Font _baseFont;

    public UiButtonKind Kind { get; set; } = UiButtonKind.Secondary;

    public UiButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        BackColor = UiTheme.SurfaceAlt;
        ForeColor = UiTheme.TextPrimary;
        _baseFont = new Font("Microsoft YaHei UI", 9f);
        Font = _baseFont;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        try { _baseFont?.Dispose(); } catch { }
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent != null ? Parent.BackColor : UiTheme.Bg);

        Color fill;
        Color border;
        Color text;
        var accent = UiTheme.Accent;
        var primaryDarkText = Kind == UiButtonKind.Primary && UiTheme.Luminance(accent) >= 0.1791;

        if (!Enabled)
        {
            fill = UiTheme.Surface;
            border = UiTheme.Border;
            text = UiTheme.TextMuted;
        }
        else if (Kind == UiButtonKind.Primary)
        {
            fill = _pressed
                ? (primaryDarkText ? UiTheme.Blend(accent, Color.Black, 0.06f) : UiTheme.Blend(accent, Color.Black, 0.18f))
                : (_hover ? UiTheme.Blend(accent, Color.White, 0.12f) : accent);
            border = fill;
            text = primaryDarkText ? Color.FromArgb(15, 17, 23) : Color.White;
        }
        else if (Kind == UiButtonKind.Danger)
        {
            fill = _pressed
                ? Color.FromArgb(120, 36, 40)
                : (_hover ? Color.FromArgb(160, 46, 52) : Color.FromArgb(52, 28, 34));
            border = Color.FromArgb(145, 56, 62);
            text = Color.FromArgb(255, 200, 200);
        }
        else
        {
            fill = _pressed ? UiTheme.SurfacePressed : (_hover ? UiTheme.SurfaceHover : UiTheme.SurfaceAlt);
            border = _hover ? UiTheme.BorderStrong : UiTheme.Border;
            text = UiTheme.TextPrimary;
        }

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = UiTheme.RoundRect(rect, 6f))
        {
            using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
            if (Kind != UiButtonKind.Primary || !Enabled)
            {
                using var pen = new Pen(border, 1f);
                g.DrawPath(pen, path);
            }
            if (Focused && Enabled)
            {
                var focusRect = new RectangleF(2f, 2f, Width - 4.5f, Height - 4.5f);
                using var focusPath = UiTheme.RoundRect(focusRect, 5f);
                var focusColor = Kind == UiButtonKind.Primary ? Color.FromArgb(170, text) : Color.FromArgb(140, Color.White);
                using var focusPen = new Pen(focusColor, 1f);
                g.DrawPath(focusPen, focusPath);
            }
        }

        var font = Kind == UiButtonKind.Primary
            ? new Font(Font.FontFamily, Font.Size, FontStyle.Bold)
            : Font;
        try
        {
            TextRenderer.DrawText(g, Text, font, ClientRectangle, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        finally
        {
            if (Kind == UiButtonKind.Primary) font.Dispose();
        }
    }
}

/// <summary>轻量圆角卡片容器，替代原生深色下难看的 GroupBox。</summary>
internal sealed class UiCard : Panel
{
    public string HeaderText { get; set; }
    public bool ShowAccentBar { get; set; }

    public UiCard()
    {
        DoubleBuffered = true;
        BackColor = UiTheme.Surface;
        ForeColor = UiTheme.TextPrimary;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent != null ? Parent.BackColor : UiTheme.Bg);

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = UiTheme.RoundRect(rect, 8f);
        using (var fill = new SolidBrush(BackColor)) g.FillPath(fill, path);
        using (var border = new Pen(UiTheme.Border, 1f)) g.DrawPath(border, path);

        if (!string.IsNullOrEmpty(HeaderText))
        {
            var x = 14;
            if (ShowAccentBar)
            {
                using var bar = new SolidBrush(UiTheme.Accent);
                g.FillRectangle(bar, x, 9, 3, 12);
                x += 9;
            }
            using var headerFont = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            TextRenderer.DrawText(g, HeaderText, headerFont,
                new Rectangle(x, 6, Width - x - 12, 18), UiTheme.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}

/// <summary>轻量深色自绘滑块（替代原生白底 TrackBar）。</summary>
internal sealed class UiSlider : Control
{
    private int _min = 0;
    private int _max = 100;
    private int _value = 50;
    private bool _dragging;
    private bool _hover;

    private const float PadX = 12f;

    public int Minimum { get => _min; set { _min = value; if (_max < _min) _max = _min; Value = _value; Invalidate(); } }
    public int Maximum { get => _max; set { _max = value; if (_min > _max) _min = _max; Value = _value; Invalidate(); } }
    public int SmallChange { get; set; } = 1;
    public int LargeChange { get; set; } = 10;

    /// <summary>鼠标拖动是否吸附 SmallChange（音量设 true 减少实时脚本调用；透明度/歌词默认 false 保持 TrackBar 连续微调）。</summary>
    public bool SnapOnDrag { get; set; }

    protected override Size DefaultSize => new Size(200, 28);

    public int Value
    {
        get => _value;
        set
        {
            var clamped = Math.Max(_min, Math.Min(_max, value));
            if (clamped == _value) return;
            _value = clamped;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler ValueChanged;

    public UiSlider()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        Cursor = Cursors.Hand;
        Height = 28;
        Width = 200;
        TabStop = true;
        BackColor = UiTheme.Bg;
    }

    private float Ratio => _max > _min ? (float)(_value - _min) / (_max - _min) : 0f;

    private void SetFromX(int x)
    {
        var trackW = Math.Max(1f, Width - PadX * 2f);
        var ratio = Math.Max(0f, Math.Min(1f, (x - PadX) / trackW));
        var raw = _min + (int)Math.Round(ratio * (_max - _min), MidpointRounding.AwayFromZero);
        if (SnapOnDrag && SmallChange > 1)
        {
            raw = _min + (int)Math.Round((double)(raw - _min) / SmallChange, MidpointRounding.AwayFromZero) * SmallChange;
        }
        Value = raw;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            Focus();
            _dragging = true;
            Capture = true;
            SetFromX(e.X);
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragging)
        {
            if ((e.Button & MouseButtons.Left) != 0) SetFromX(e.X);
            else { _dragging = false; Invalidate(); }
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _dragging = false;
        base.OnMouseUp(e);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        _dragging = false;
        Invalidate();
        base.OnMouseCaptureChanged(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        _dragging = false;
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        Value += e.Delta > 0 ? SmallChange : -SmallChange;
        var hme = e as HandledMouseEventArgs;
        if (hme != null) hme.Handled = true;
        base.OnMouseWheel(e);
    }

    protected override bool IsInputKey(Keys keyData)
    {
        return keyData == Keys.Left || keyData == Keys.Right ||
               keyData == Keys.Up || keyData == Keys.Down ||
               keyData == Keys.PageUp || keyData == Keys.PageDown ||
               keyData == Keys.Home || keyData == Keys.End || base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // 对齐原生水平 TrackBar：Left/Up 减、Right/Down 增，PageUp 减 LargeChange、PageDown 增，Home/End 跳两端
        var handled = true;
        switch (e.KeyCode)
        {
            case Keys.Left:
            case Keys.Up: Value -= SmallChange; break;
            case Keys.Right:
            case Keys.Down: Value += SmallChange; break;
            case Keys.PageUp: Value -= LargeChange; break;
            case Keys.PageDown: Value += LargeChange; break;
            case Keys.Home: Value = _min; break;
            case Keys.End: Value = _max; break;
            default: handled = false; break;
        }
        if (handled)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent != null ? Parent.BackColor : BackColor);

        var pad = PadX;
        var trackW = Math.Max(1f, Width - pad * 2f);
        var cy = Height / 2f;
        var trackH = 5f;
        var trackRect = new RectangleF(pad, cy - trackH / 2f, trackW, trackH);

        using (var trackPath = UiTheme.RoundRect(trackRect, trackH / 2f))
        using (var trackBrush = new SolidBrush(UiTheme.SurfaceHover))
            g.FillPath(trackBrush, trackPath);

        var fillW = trackW * Ratio;
        if (fillW > 0.5f)
        {
            var fillRect = new RectangleF(pad, cy - trackH / 2f, Math.Max(trackH, fillW), trackH);
            using var fillPath = UiTheme.RoundRect(fillRect, trackH / 2f);
            using var fillBrush = new SolidBrush(UiTheme.Accent);
            g.FillPath(fillBrush, fillPath);
        }

        var thumbX = pad + fillW;
        var thumbR = _dragging ? 8f : (_hover ? 7.5f : 6.5f);
        if (_hover || _dragging)
        {
            using var halo = new SolidBrush(Color.FromArgb(52, UiTheme.Accent));
            g.FillEllipse(halo, thumbX - thumbR - 3.5f, cy - thumbR - 3.5f, (thumbR + 3.5f) * 2f, (thumbR + 3.5f) * 2f);
        }
        using (var thumb = new SolidBrush(Color.White))
            g.FillEllipse(thumb, thumbX - thumbR, cy - thumbR, thumbR * 2f, thumbR * 2f);
        using (var ring = new Pen(UiTheme.Accent, 2f))
            g.DrawEllipse(ring, thumbX - thumbR + 0.5f, cy - thumbR + 0.5f, (thumbR - 0.5f) * 2f, (thumbR - 0.5f) * 2f);
    }
}

/// <summary>托盘右键深色菜单渲染器。</summary>
internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    private sealed class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => UiTheme.Surface;
        public override Color MenuBorder => UiTheme.Border;
        public override Color MenuItemBorder => Color.Transparent;
        public override Color MenuItemSelected => UiTheme.SurfaceHover;
        public override Color ImageMarginGradientBegin => UiTheme.Surface;
        public override Color ImageMarginGradientMiddle => UiTheme.Surface;
        public override Color ImageMarginGradientEnd => UiTheme.Surface;
        public override Color SeparatorDark => UiTheme.Border;
        public override Color SeparatorLight => Color.Transparent;
    }

    public DarkMenuRenderer() : base(new DarkColorTable())
    {
        RoundedEdges = false;
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var bg = new SolidBrush(UiTheme.Surface);
        e.Graphics.FillRectangle(bg, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        var r = new Rectangle(0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
        using var pen = new Pen(UiTheme.Border, 1f);
        e.Graphics.DrawRectangle(pen, r);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(4f, 1f, e.Item.Width - 8f, e.Item.Height - 2f);
        if (e.Item.Selected && e.Item.Enabled)
        {
            using var path = UiTheme.RoundRect(rect, 5f);
            using var brush = new SolidBrush(UiTheme.SurfaceHover);
            g.FillPath(brush, path);
            using var bar = new SolidBrush(UiTheme.Accent);
            g.FillRectangle(bar, 5f, 5f, 2.5f, Math.Max(4f, e.Item.Height - 10f));
        }
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = !e.Item.Enabled
            ? UiTheme.TextMuted
            : (e.Item.Selected ? Color.White : UiTheme.TextPrimary);
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var cx = e.ImageRectangle.X + e.ImageRectangle.Width / 2f;
        var cy = e.ImageRectangle.Y + e.ImageRectangle.Height / 2f;
        using var halo = new SolidBrush(Color.FromArgb(46, UiTheme.Accent));
        g.FillEllipse(halo, cx - 7f, cy - 7f, 14f, 14f);
        var dotBrush = e.Item.Enabled ? UiTheme.Accent : UiTheme.TextMuted;
        using var dot = new SolidBrush(dotBrush);
        g.FillEllipse(dot, cx - 3.5f, cy - 3.5f, 7f, 7f);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = e.Item.Enabled
            ? (e.Item.Selected ? Color.White : UiTheme.TextSecondary)
            : UiTheme.TextMuted;
        base.OnRenderArrow(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        var y = e.Item.Height / 2;
        using var pen = new Pen(UiTheme.Border, 1f);
        e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
    }
}
