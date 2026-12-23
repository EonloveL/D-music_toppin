using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MusicToppin;

internal enum UiButtonKind
{
    Primary,
    Secondary,
    Danger
}

/// <summary>
/// 轻量双主题（深色电竞 / 浅色极简 / 跟随系统）UI 主题与自绘基础控件。
/// 纯 WinForms + GDI+ + 原生 DWM/UxTheme API，零外部依赖、无后台计时器、无常驻负载。
/// </summary>
internal static class UiTheme
{
    public static int ThemeMode { get; private set; }
    public static bool IsDark { get; private set; } = true;

    public static void SetThemeMode(int mode)
    {
        ThemeMode = Math.Max(0, Math.Min(2, mode));
        if (ThemeMode == 0) IsDark = true;
        else if (ThemeMode == 1) IsDark = false;
        else IsDark = !SystemUsesLightTheme();
    }

    public static bool SystemUsesLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key == null) return false;
            var val = key.GetValue("AppsUseLightTheme");
            return val is int i && i != 0;
        }
        catch
        {
            return false;
        }
    }

    // 深浅色板（语义色与弱化文字在 Bg/Surface/SurfaceAlt/SurfaceHover/选中行底色上均 ≥ 4.5:1）
    public static Color Bg => IsDark ? Color.FromArgb(15, 17, 23) : Color.FromArgb(244, 246, 250);
    public static Color Surface => IsDark ? Color.FromArgb(23, 26, 35) : Color.FromArgb(255, 255, 255);
    public static Color SurfaceAlt => IsDark ? Color.FromArgb(30, 34, 46) : Color.FromArgb(238, 241, 247);
    public static Color SurfaceHover => IsDark ? Color.FromArgb(40, 46, 61) : Color.FromArgb(228, 233, 242);
    public static Color SurfacePressed => IsDark ? Color.FromArgb(20, 23, 31) : Color.FromArgb(218, 224, 235);
    public static Color Border => IsDark ? Color.FromArgb(46, 53, 68) : Color.FromArgb(212, 218, 229);
    public static Color BorderStrong => IsDark ? Color.FromArgb(72, 82, 104) : Color.FromArgb(168, 178, 196);
    public static Color TextPrimary => IsDark ? Color.FromArgb(242, 245, 250) : Color.FromArgb(22, 26, 34);
    public static Color TextSecondary => IsDark ? Color.FromArgb(176, 185, 202) : Color.FromArgb(74, 82, 98);
    public static Color TextMuted => IsDark ? Color.FromArgb(150, 160, 178) : Color.FromArgb(90, 98, 114);
    public static Color Success => IsDark ? Color.FromArgb(52, 211, 153) : Color.FromArgb(10, 115, 78);
    public static Color Warning => IsDark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(130, 84, 0);
    public static Color Danger => IsDark ? Color.FromArgb(255, 123, 123) : Color.FromArgb(190, 35, 35);
    public static Color ListSelectionBg => IsDark ? Color.FromArgb(46, 52, 68) : Color.FromArgb(224, 231, 244);
    public static Color ListAltBg => IsDark ? Color.FromArgb(26, 30, 40) : Color.FromArgb(248, 250, 253);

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

    public static double ContrastRatio(Color a, Color b)
    {
        var la = Luminance(a);
        var lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static readonly Color DarkText = Color.FromArgb(15, 17, 23);

    /// <summary>在指定底色上从白字 / 深字 (15,17,23) 中选对比度更高的一方。</summary>
    public static Color TextOnAccent(Color background) =>
        ContrastRatio(DarkText, background) >= ContrastRatio(Color.White, background) ? DarkText : Color.White;

    /// <summary>微调前景色使对背景对比度 ≥ minRatio（用于文字、图标圆点、描边等非纯装饰色）。</summary>
    public static Color EnsureContrast(Color color, Color background, double minRatio)
    {
        color = Color.FromArgb(255, color.R, color.G, color.B);
        var target = ContrastRatio(Color.White, background) >= ContrastRatio(DarkText, background) ? Color.White : DarkText;
        for (var i = 0; i < 24 && ContrastRatio(color, background) < minRatio; i++)
            color = Blend(color, target, 0.22f);
        return color;
    }

    /// <summary>微调填充色并给出文字色，保证文字与填充对比度 ≥ 4.5（Primary 按钮 normal/hover/pressed 各自调用）。</summary>
    public static Color EnsureFillContrast(Color fill, out Color text)
    {
        fill = Color.FromArgb(255, fill.R, fill.G, fill.B);
        var useDarkText = ContrastRatio(DarkText, fill) >= ContrastRatio(Color.White, fill);
        text = useDarkText ? DarkText : Color.White;
        var adjustTarget = useDarkText ? Color.White : Color.Black;
        for (var i = 0; i < 24 && ContrastRatio(text, fill) < 4.5; i++)
            fill = Blend(fill, adjustTarget, 0.16f);
        return fill;
    }

    /// <summary>当前 Surface 上的强调色文字：保证对 Surface 对比度 ≥ 4.5。</summary>
    public static Color AccentTextOnSurface => EnsureContrast(Accent, Surface, 4.5);

    public static Color OpaqueParentBackColor(Control parent, Color fallback)
    {
        var p = parent;
        while (p != null)
        {
            if (p.BackColor.A == 255) return p.BackColor;
            p = p.Parent;
        }
        return fallback.A == 255 ? fallback : Bg;
    }

    public static float ScaleOf(float dpi) => dpi > 0f ? dpi / 96f : 1f;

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

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_BORDER_COLOR = 34;
    private const int DWMWA_CAPTION_COLOR = 35;

    private static int ToColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);

    public static void RefreshWindowChrome(Form form)
    {
        if (form == null || form.IsDisposed || !form.IsHandleCreated) return;
        try
        {
            var dark = IsDark ? 1 : 0;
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

    public static void ApplyWindowChrome(Form form)
    {
        if (form == null) return;
        if (form.IsHandleCreated) RefreshWindowChrome(form);
        form.HandleCreated += (_, _) => RefreshWindowChrome(form);
    }

    // 绝不对 ListView 本体 SetWindowTheme：会触发原生 Explorer 选中样式覆盖自绘选中行/红色强调条（T-107 结论）。
    private static readonly List<Control> TrackedScrollbarControls = new List<Control>();

    private static bool CanThemeScrollbar(Control control) => control is ListBox || control is RichTextBox;

    public static void RefreshScrollbarTheme(Control control)
    {
        if (!CanThemeScrollbar(control) || control == null || control.IsDisposed || !control.IsHandleCreated) return;
        try
        {
            SetWindowTheme(control.Handle, IsDark ? "DarkMode_Explorer" : "Explorer", null);
            control.Invalidate(true);
        }
        catch { }
    }

    /// <summary>让 ListBox / RichTextBox 滚动条跟随深浅主题（明确排除 ListView 本体）。</summary>
    public static void ApplyScrollbarTheme(Control control)
    {
        if (!CanThemeScrollbar(control)) return;
        var register = false;
        lock (TrackedScrollbarControls)
        {
            if (!TrackedScrollbarControls.Contains(control))
            {
                TrackedScrollbarControls.Add(control);
                register = true;
            }
        }
        RefreshScrollbarTheme(control);
        if (!register) return;
        control.HandleCreated += (_, _) => RefreshScrollbarTheme(control);
        control.Disposed += (_, _) =>
        {
            lock (TrackedScrollbarControls) TrackedScrollbarControls.Remove(control);
        };
    }

    public static void RefreshTrackedScrollbars()
    {
        Control[] copy;
        lock (TrackedScrollbarControls) copy = TrackedScrollbarControls.ToArray();
        foreach (var c in copy) RefreshScrollbarTheme(c);
    }

    /// <summary>主题化悬停提示（OwnerDraw，像素字体保证目标屏测量与绘制一致）。</summary>
    public static ToolTip CreateToolTip()
    {
        var tip = new ToolTip
        {
            OwnerDraw = true,
            InitialDelay = 350,
            AutoPopDelay = 4000,
            ReshowDelay = 120,
            ShowAlways = true
        };
        const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;
        tip.Popup += (_, e) =>
        {
            var scale = e.AssociatedControl != null ? e.AssociatedControl.DeviceDpi / 96f : 1f;
            using var font = new Font("Microsoft YaHei UI", Math.Max(10f, 11.5f * scale), GraphicsUnit.Pixel);
            var text = tip.GetToolTip(e.AssociatedControl) ?? "";
            var maxW = Math.Max(120, (int)Math.Round(420 * scale));
            var sz = TextRenderer.MeasureText(text, font, new Size(maxW, 0), flags);
            e.ToolTipSize = new Size(Math.Min(maxW, sz.Width) + (int)Math.Round(16 * scale), sz.Height + (int)Math.Round(10 * scale));
        };
        tip.Draw += (_, e) =>
        {
            var g = e.Graphics;
            var scale = g.DpiX / 96f;
            using (var bg = new SolidBrush(Surface)) g.FillRectangle(bg, e.Bounds);
            using (var pen = new Pen(Border, 1f))
                g.DrawRectangle(pen, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
            using var font = new Font("Microsoft YaHei UI", Math.Max(10f, 11.5f * scale), GraphicsUnit.Pixel);
            var padX = (int)Math.Round(8 * scale);
            var inner = new Rectangle(padX, (int)Math.Round(4 * scale), Math.Max(10, e.Bounds.Width - padX * 2), Math.Max(10, e.Bounds.Height - (int)Math.Round(8 * scale)));
            TextRenderer.DrawText(g, e.ToolTipText, font, inner, TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | flags);
        };
        return tip;
    }

    public static void ApplyForm(Form form, float fontSize = 9f)
    {
        form.BackColor = Bg;
        form.ForeColor = TextPrimary;
        form.Font = new Font("Microsoft YaHei UI", fontSize);
        ApplyWindowChrome(form);
    }

    private static readonly Font SharedMenuFont = new Font("Microsoft YaHei UI", 9f);

    public static void ApplyMenu(ContextMenuStrip menu)
    {
        if (menu == null) return;
        menu.Renderer = new DarkMenuRenderer();
        menu.BackColor = Surface;
        menu.ForeColor = TextPrimary;
        menu.ShowImageMargin = true;
        menu.ShowCheckMargin = false;
        menu.Font = SharedMenuFont;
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
        ApplyScrollbarTheme(box);
        box.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= box.Items.Count) return;
            var selected = (e.State & DrawItemState.Selected) != 0;
            var bg = selected ? ListSelectionBg : (e.Index % 2 == 0 ? Surface : ListAltBg);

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
        // 禁止对 ListView 本体调用 SetWindowTheme；原生纵向滚动条外观作为已知系统控件限制保留
        list.DrawColumnHeader += (_, e) =>
        {
            using var bg = new SolidBrush(SurfaceAlt);
            e.Graphics.FillRectangle(bg, e.Bounds);
            using var border = new Pen(Border, 1f);
            e.Graphics.DrawLine(border, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, list.Font, textRect, TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };
        list.DrawItem += (_, e) =>
        {
            var selected = e.Item.Selected;
            var bg = selected ? ListSelectionBg : (e.ItemIndex % 2 == 0 ? Surface : ListAltBg);
            using var brush = new SolidBrush(bg);
            e.Graphics.FillRectangle(brush, e.Bounds);
            if (selected)
            {
                using var bar = new SolidBrush(Accent);
                e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 3, 3, e.Bounds.Height - 6);
            }
            var rowLine = IsDark ? Color.FromArgb(34, 39, 51) : Color.FromArgb(232, 236, 244);
            using var line = new Pen(rowLine, 1f);
            e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        };
        list.DrawSubItem += (_, e) =>
        {
            var color = e.Item.ForeColor != list.ForeColor && e.Item.ForeColor != SystemColors.WindowText
                ? e.Item.ForeColor
                : (e.ColumnIndex == 0 ? TextSecondary : (e.ColumnIndex == 1 ? TextPrimary : TextSecondary));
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

    /// <summary>主题切换前的色板快照：用于把已打开非模态窗中构造期固化的旧色精确映射到新色板。</summary>
    public sealed class PaletteSnapshot
    {
        public Color Bg, Surface, SurfaceAlt, SurfaceHover, SurfacePressed, Border, BorderStrong;
        public Color TextPrimary, TextSecondary, TextMuted, Success, Warning, Danger, Accent, AccentText, SelBg, ListAlt;
    }

    public static PaletteSnapshot CapturePalette() => new PaletteSnapshot
    {
        Bg = Bg, Surface = Surface, SurfaceAlt = SurfaceAlt, SurfaceHover = SurfaceHover, SurfacePressed = SurfacePressed,
        Border = Border, BorderStrong = BorderStrong,
        TextPrimary = TextPrimary, TextSecondary = TextSecondary, TextMuted = TextMuted,
        Success = Success, Warning = Warning, Danger = Danger, Accent = Accent, AccentText = AccentTextOnSurface,
        SelBg = ListSelectionBg, ListAlt = ListAltBg
    };

    private static bool SameArgb(Color a, Color b) => a.ToArgb() == b.ToArgb();

    private static Color MapBackColor(Color c, PaletteSnapshot old)
    {
        if (SameArgb(c, old.Bg)) return Bg;
        if (SameArgb(c, old.Surface)) return Surface;
        if (SameArgb(c, old.SurfaceAlt)) return SurfaceAlt;
        if (SameArgb(c, old.SurfaceHover)) return SurfaceHover;
        if (SameArgb(c, old.SurfacePressed)) return SurfacePressed;
        if (SameArgb(c, old.Border)) return Border;
        if (SameArgb(c, old.BorderStrong)) return BorderStrong;
        if (SameArgb(c, old.SelBg)) return ListSelectionBg;
        if (SameArgb(c, old.ListAlt)) return ListAltBg;
        return c;
    }

    private static Color MapForeColor(Color c, PaletteSnapshot old)
    {
        if (c.A != 255) return c;
        if (SameArgb(c, old.TextPrimary)) return TextPrimary;
        if (SameArgb(c, old.TextSecondary)) return TextSecondary;
        if (SameArgb(c, old.TextMuted)) return TextMuted;
        if (SameArgb(c, old.Success)) return Success;
        if (SameArgb(c, old.Warning)) return Warning;
        if (SameArgb(c, old.Danger)) return Danger;
        if (SameArgb(c, old.AccentText) || SameArgb(c, old.Accent)) return AccentTextOnSurface;
        return c;
    }

    public static void ApplyPaletteToForm(Form form, PaletteSnapshot old)
    {
        if (form == null || old == null || form.IsDisposed) return;
        ApplyPaletteWalk(form, old);
        RefreshWindowChrome(form);
        if (form is UpdateDialog ud) ud.ApplyUiTheme();
        form.Invalidate(true);
    }

    public static void ApplyPaletteToOpenForms(PaletteSnapshot old, Form hudToSkip)
    {
        if (old == null) return;
        RefreshTrackedScrollbars();
        var forms = new List<Form>();
        foreach (Form f in Application.OpenForms) forms.Add(f);
        foreach (var f in forms)
        {
            if (f == null || f.IsDisposed || f.Modal) continue;
            if (ReferenceEquals(f, hudToSkip) || f is TaskbarLyricsForm) continue;
            var fullName = f.GetType().FullName ?? "";
            if (fullName.Contains("KillDetector")) continue;

            ApplyPaletteToForm(f, old);
            if (f is QuickControlPanel qp) qp.RefreshState();
            else if (f is QueueManagerForm qm) qm.Reload();
            else if (f is LiveConsoleForm lc) lc.ReloadQueue();
            else if (f is HudEditToolbar toolbar) toolbar.RefreshOpacity();
        }
    }

    private static void ApplyPaletteWalk(Control control, PaletteSnapshot old)
    {
        if (control == null || control.IsDisposed) return;

        if (control.BackColor.A == 255)
        {
            var mappedBg = control is UiCard ? Surface : MapBackColor(control.BackColor, old);
            if (!SameArgb(control.BackColor, mappedBg)) control.BackColor = mappedBg;
        }

        var mappedFg = MapForeColor(control.ForeColor, old);
        if (control.ForeColor.A == 255 && !SameArgb(control.ForeColor, mappedFg))
            control.ForeColor = mappedFg;

        if (control is ListView list)
        {
            for (var i = 0; i < list.Items.Count; i++)
            {
                var item = list.Items[i];
                var itemColor = MapForeColor(item.ForeColor, old);
                if (!SameArgb(item.ForeColor, itemColor)) item.ForeColor = itemColor;
            }
            // 不重跑 StyleListView（会叠加事件），也不改 ListView 主题类
        }
        else if (control is UiVScrollBar sb)
        {
            sb.Invalidate();
        }
        else if (control is UiScrollableListView host)
        {
            host.BackColor = Border;
            host.SyncScrollBar();
        }
        else if (CanThemeScrollbar(control))
        {
            RefreshScrollbarTheme(control);
            if (control is RichTextBox rtb) RemapRichTextColors(rtb, old);
        }

        foreach (Control child in control.Controls) ApplyPaletteWalk(child, old);
    }

    private const int EM_GETSCROLLPOS = 0x4DD;
    private const int EM_SETSCROLLPOS = 0x4DE;

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref POINT lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    private static void RemapRichTextColors(RichTextBox box, PaletteSnapshot old)
    {
        if (box == null || box.IsDisposed || !box.IsHandleCreated) return;
        try
        {
            var pt = new POINT();
            SendMessage(box.Handle, EM_GETSCROLLPOS, IntPtr.Zero, ref pt);
            var selection = box.SelectionStart;
            var rtf = box.Rtf;
            var replaced = Regex.Replace(rtf, @"\\red(\d+)\\green(\d+)\\blue(\d+);", m =>
            {
                var r = int.Parse(m.Groups[1].Value);
                var g = int.Parse(m.Groups[2].Value);
                var b = int.Parse(m.Groups[3].Value);
                if (r > 255 || g > 255 || b > 255) return m.Value;
                var oldColor = Color.FromArgb(255, r, g, b);
                var mapped = MapForeColor(oldColor, old);
                if (SameArgb(oldColor, mapped)) return m.Value;
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                return "\\red" + mapped.R.ToString(inv) + "\\green" + mapped.G.ToString(inv) + "\\blue" + mapped.B.ToString(inv) + ";";
            });
            if (!string.Equals(replaced, rtf, StringComparison.Ordinal))
            {
                box.Rtf = replaced;
                box.SelectionStart = Math.Min(selection, box.TextLength);
                SendMessage(box.Handle, EM_SETSCROLLPOS, IntPtr.Zero, ref pt);
            }
        }
        catch { }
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

        // 1px 外边框：聚焦用高对比强调色（≥3:1），非聚焦用 Border
        g.SmoothingMode = SmoothingMode.None;
        using (var bp = new SolidBrush(Focused && Enabled
            ? UiTheme.EnsureContrast(UiTheme.Accent, UiTheme.SurfaceAlt, 3.0)
            : UiTheme.Border))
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
        g.Clear(UiTheme.OpaqueParentBackColor(Parent, UiTheme.Bg));

        Color fill;
        Color border;
        Color text;
        var accent = UiTheme.Accent;

        if (!Enabled)
        {
            fill = UiTheme.Surface;
            border = UiTheme.Border;
            text = UiTheme.TextMuted;
        }
        else if (Kind == UiButtonKind.Primary)
        {
            fill = _pressed
                ? UiTheme.Blend(accent, Color.Black, 0.06f)
                : (_hover ? UiTheme.Blend(accent, Color.White, 0.12f) : accent);
            // normal/hover/pressed 各自保证填充与文字 ≥ 4.5（含阈值附近自定义 Accent）
            fill = UiTheme.EnsureFillContrast(fill, out text);
            border = fill;
        }
        else if (Kind == UiButtonKind.Danger)
        {
            if (UiTheme.IsDark)
            {
                fill = _pressed
                    ? Color.FromArgb(120, 36, 40)
                    : (_hover ? Color.FromArgb(160, 46, 52) : Color.FromArgb(52, 28, 34));
                border = Color.FromArgb(145, 56, 62);
                text = Color.FromArgb(255, 200, 200);
            }
            else
            {
                fill = _pressed
                    ? Color.FromArgb(246, 212, 212)
                    : (_hover ? Color.FromArgb(250, 224, 224) : Color.FromArgb(253, 236, 236));
                border = Color.FromArgb(224, 150, 150);
                text = Color.FromArgb(180, 35, 35);
            }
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
                var focusColor = Kind == UiButtonKind.Primary
                    ? Color.FromArgb(170, text)
                    : (UiTheme.IsDark ? Color.FromArgb(160, Color.White) : Color.FromArgb(200, 22, 26, 34));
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
        g.Clear(UiTheme.OpaqueParentBackColor(Parent, UiTheme.Bg));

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
        var pad = PadX * UiTheme.ScaleOf(DeviceDpi);
        var trackW = Math.Max(1f, Width - pad * 2f);
        var ratio = Math.Max(0f, Math.Min(1f, (x - pad) / trackW));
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
        var bg = UiTheme.OpaqueParentBackColor(Parent, BackColor);
        g.Clear(bg);

        var pad = PadX * UiTheme.ScaleOf(DeviceDpi);
        var trackW = Math.Max(1f, Width - pad * 2f);
        var cy = Height / 2f;
        var trackH = 5f * UiTheme.ScaleOf(DeviceDpi);
        var trackRect = new RectangleF(pad, cy - trackH / 2f, trackW, trackH);
        var trackFill = UiTheme.SurfacePressed;

        using (var trackPath = UiTheme.RoundRect(trackRect, trackH / 2f))
        {
            using (var trackBrush = new SolidBrush(trackFill))
                g.FillPath(trackBrush, trackPath);
            using (var trackBorder = new Pen(UiTheme.EnsureContrast(UiTheme.TextSecondary, bg, 3.0), Math.Max(1f, UiTheme.ScaleOf(DeviceDpi))))
                g.DrawPath(trackBorder, trackPath);
        }

        var fillW = trackW * Ratio;
        var accentVisible = UiTheme.EnsureContrast(UiTheme.Accent, trackFill, 3.0);
        if (fillW > 0.5f)
        {
            var fillRect = new RectangleF(pad, cy - trackH / 2f, Math.Min(trackW, Math.Max(trackH, fillW)), trackH);
            using var fillPath = UiTheme.RoundRect(fillRect, trackH / 2f);
            using var fillBrush = new SolidBrush(accentVisible);
            g.FillPath(fillBrush, fillPath);
        }

        var thumbX = pad + fillW;
        var thumbR = (_dragging ? 8f : (_hover ? 7.5f : 6.5f)) * UiTheme.ScaleOf(DeviceDpi);
        if (_hover || _dragging)
        {
            using var halo = new SolidBrush(Color.FromArgb(52, accentVisible));
            g.FillEllipse(halo, thumbX - thumbR - 3.5f, cy - thumbR - 3.5f, (thumbR + 3.5f) * 2f, (thumbR + 3.5f) * 2f);
        }
        using (var thumb = new SolidBrush(Color.White))
            g.FillEllipse(thumb, thumbX - thumbR, cy - thumbR, thumbR * 2f, thumbR * 2f);
        using (var ring = new Pen(accentVisible, 2f))
            g.DrawEllipse(ring, thumbX - thumbR + 0.5f, cy - thumbR + 0.5f, (thumbR - 0.5f) * 2f, (thumbR - 0.5f) * 2f);

        if (Focused)
        {
            var fr = new RectangleF(1.5f, 1.5f, Math.Max(4f, Width - 3.5f), Math.Max(4f, Height - 3.5f));
            using var fp = UiTheme.RoundRect(fr, 5f);
            using var focusPen = new Pen(UiTheme.EnsureContrast(UiTheme.Accent, bg, 3.0), 1f);
            g.DrawPath(focusPen, fp);
        }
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
            using var bar = new SolidBrush(UiTheme.EnsureContrast(UiTheme.Accent, UiTheme.SurfaceHover, 3.0));
            g.FillRectangle(bar, 4f, 5f, 2.5f, Math.Max(4f, e.Item.Height - 10f));
        }
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = !e.Item.Enabled ? UiTheme.TextMuted : UiTheme.TextPrimary;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var cx = e.ImageRectangle.X + e.ImageRectangle.Width / 2f;
        var cy = e.ImageRectangle.Y + e.ImageRectangle.Height / 2f;
        var bg = e.Item != null && e.Item.Selected ? UiTheme.SurfaceHover : UiTheme.Surface;
        var dotColor = e.Item.Enabled ? UiTheme.EnsureContrast(UiTheme.Accent, bg, 3.5) : UiTheme.TextMuted;
        using var halo = new SolidBrush(Color.FromArgb(32, dotColor));
        g.FillEllipse(halo, cx - 5.5f, cy - 5.5f, 11f, 11f);
        using var dot = new SolidBrush(dotColor);
        g.FillEllipse(dot, cx - 3f, cy - 3f, 6f, 6f);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = e.Item.Enabled
            ? (e.Item.Selected ? UiTheme.TextPrimary : UiTheme.TextSecondary)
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

/// <summary>轻量主题化圆角进度条（替代原生绿色 ProgressBar）。</summary>
internal sealed class UiProgressBar : Control
{
    private int _min = 0;
    private int _max = 100;
    private int _value = 0;

    public int Minimum { get => _min; set { _min = value; if (_max < _min) _max = _min; Value = _value; Invalidate(); } }
    public int Maximum { get => _max; set { _max = value; if (_min > _max) _min = _max; Value = _value; Invalidate(); } }
    public int Value
    {
        get => _value;
        set
        {
            var clamped = Math.Max(_min, Math.Min(_max, value));
            if (clamped == _value) return;
            _value = clamped;
            Invalidate();
        }
    }

    public UiProgressBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        Height = 8;
        Width = 300;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var bg = UiTheme.OpaqueParentBackColor(Parent, UiTheme.Bg);
        g.Clear(bg);

        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1.5f), Math.Max(1f, Height - 1.5f));
        var radius = rect.Height / 2f;
        var trackColor = UiTheme.SurfaceAlt;
        using (var trackPath = UiTheme.RoundRect(rect, radius))
        {
            using (var trackBrush = new SolidBrush(trackColor))
                g.FillPath(trackBrush, trackPath);
            using (var trackPen = new Pen(UiTheme.EnsureContrast(UiTheme.TextSecondary, bg, 3.0), 1f))
                g.DrawPath(trackPen, trackPath);
        }

        if (_max > _min && _value > _min)
        {
            var ratio = (float)(_value - _min) / (_max - _min);
            var fillW = Math.Min(rect.Width, Math.Max(rect.Height, rect.Width * ratio));
            var fillRect = new RectangleF(rect.X, rect.Y, fillW, rect.Height);
            using (var fillPath = UiTheme.RoundRect(fillRect, radius))
            using (var fillBrush = new SolidBrush(UiTheme.EnsureContrast(UiTheme.Accent, trackColor, 3.0)))
                g.FillPath(fillBrush, fillPath);
        }
    }
}

/// <summary>主题化轻量确认/提示对话框，替代浅色系统 MessageBox。</summary>
internal static class UiDialog
{
    public static DialogResult Show(
        IWin32Window owner,
        string message,
        string title = "Music Toppin",
        MessageBoxButtons buttons = MessageBoxButtons.OK,
        MessageBoxIcon icon = MessageBoxIcon.Information,
        bool defaultCancel = false)
    {
        if (buttons != MessageBoxButtons.OK && buttons != MessageBoxButtons.OKCancel && buttons != MessageBoxButtons.YesNo)
            throw new ArgumentOutOfRangeException(nameof(buttons));

        using var form = new Form
        {
            Text = title ?? "Music Toppin",
            AutoScaleMode = AutoScaleMode.Dpi,
            AutoScaleDimensions = new SizeF(96F, 96F),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
            ClientSize = new Size(420, 160)
        };
        UiTheme.ApplyForm(form, 9f);
        var ownedFormFont = form.Font;
        var fontDisposed = false;
        form.Disposed += (_, _) =>
        {
            if (fontDisposed) return;
            fontDisposed = true;
            try { ownedFormFont?.Dispose(); } catch { }
        };

        Color badgeBase = icon switch
        {
            MessageBoxIcon.Warning => UiTheme.Warning,
            MessageBoxIcon.Error => UiTheme.Danger,
            _ => UiTheme.Accent
        };
        string badgeGlyph = icon switch
        {
            MessageBoxIcon.Warning => "!",
            MessageBoxIcon.Error => "×",
            MessageBoxIcon.Question => "?",
            _ => "i"
        };
        var haloBg = UiTheme.Blend(UiTheme.Bg, badgeBase, 40f / 255f);
        var badgeTextColor = UiTheme.EnsureContrast(badgeBase, haloBg, 4.5);
        var badgeRingColor = UiTheme.EnsureContrast(badgeBase, haloBg, 3.0);

        var badge = new Panel
        {
            Location = new Point(22, 24),
            Size = new Size(28, 28),
            BackColor = Color.Transparent
        };
        badge.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var bg = new SolidBrush(Color.FromArgb(40, badgeBase)))
                g.FillEllipse(bg, 0, 0, 27, 27);
            using (var pen = new Pen(badgeRingColor, 1.5f))
                g.DrawEllipse(pen, 0.5f, 0.5f, 26, 26);
            using var font = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
            TextRenderer.DrawText(g, badgeGlyph, font, new Rectangle(0, 0, 28, 28), badgeTextColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        };

        var text = message ?? "";
        var waForSize = Screen.FromPoint(Cursor.Position).WorkingArea;
        var maxTextHeight = Math.Max(80, Math.Min(320, waForSize.Height - 230));

        // 短消息用 Label 按自身排版精确测量（不触发滚动条、绝不裁字）；超长文本才用带主题滚动条的只读 RichTextBox
        var shortLabel = new Label
        {
            Text = text,
            Font = form.Font,
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            AutoSize = false,
            Location = new Point(62, 24)
        };
        var pref = shortLabel.GetPreferredSize(new Size(336, 0));
        Control msgBox;
        int textHeight;
        if (pref.Height + 6 <= maxTextHeight)
        {
            textHeight = Math.Max(28, pref.Height + 6);
            shortLabel.Size = new Size(336, textHeight);
            msgBox = shortLabel;
        }
        else
        {
            textHeight = maxTextHeight;
            var rtb = new RichTextBox
            {
                Text = text,
                ReadOnly = true,
                TabStop = false,
                BorderStyle = BorderStyle.None,
                WordWrap = true,
                DetectUrls = false,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                BackColor = UiTheme.Bg,
                ForeColor = UiTheme.TextPrimary,
                Font = form.Font,
                Location = new Point(62, 24),
                Size = new Size(336, textHeight)
            };
            UiTheme.ApplyScrollbarTheme(rtb);
            msgBox = rtb;
        }

        var footerY = 24 + textHeight + 14;
        form.ClientSize = new Size(420, footerY + 52);
        form.Load += (_, _) =>
        {
            var work = Screen.FromRectangle(form.Bounds).WorkingArea;
            var x = Math.Max(work.Left, Math.Min(form.Left, work.Right - form.Width));
            var y = Math.Max(work.Top, Math.Min(form.Top, work.Bottom - form.Height));
            form.Location = new Point(x, y);
        };

        Control focusTarget;
        if (buttons == MessageBoxButtons.YesNo)
        {
            var yesBtn = UiTheme.MakeButton("是", UiButtonKind.Primary, new Size(76, 32), new Point(236, footerY + 8));
            yesBtn.DialogResult = DialogResult.Yes;
            var noBtn = UiTheme.MakeButton("否", UiButtonKind.Secondary, new Size(80, 32), new Point(324, footerY + 8));
            noBtn.DialogResult = DialogResult.No;
            focusTarget = defaultCancel ? noBtn : yesBtn;
            form.AcceptButton = (IButtonControl)focusTarget; // 与初始焦点一致：回车行为和焦点高亮不矛盾
            form.CancelButton = noBtn;
            form.Shown += (_, _) => { try { focusTarget.Focus(); } catch { } };
            form.Controls.AddRange(new Control[] { badge, msgBox, noBtn, yesBtn });
        }
        else if (buttons == MessageBoxButtons.OKCancel)
        {
            var okBtn = UiTheme.MakeButton("确定", UiButtonKind.Primary, new Size(88, 32), new Point(228, footerY + 8));
            okBtn.DialogResult = DialogResult.OK;
            var cancelBtn = UiTheme.MakeButton("取消", UiButtonKind.Secondary, new Size(80, 32), new Point(324, footerY + 8));
            cancelBtn.DialogResult = DialogResult.Cancel;
            focusTarget = defaultCancel ? cancelBtn : okBtn;
            form.AcceptButton = (IButtonControl)focusTarget;
            form.CancelButton = cancelBtn;
            form.Shown += (_, _) => { try { focusTarget.Focus(); } catch { } };
            form.Controls.AddRange(new Control[] { badge, msgBox, cancelBtn, okBtn });
        }
        else
        {
            var okBtn = UiTheme.MakeButton("确定", UiButtonKind.Primary, new Size(92, 32), new Point(308, footerY + 8));
            okBtn.DialogResult = DialogResult.OK;
            form.AcceptButton = okBtn;
            form.CancelButton = okBtn;
            focusTarget = okBtn;
            form.Shown += (_, _) => { try { focusTarget.Focus(); } catch { } };
            form.Controls.AddRange(new Control[] { badge, msgBox, okBtn });
        }

        // 初始位置在合理工作区居中（避免 CenterParent 跟随隐藏/离屏 owner 贴左上角）
        var workInit = (owner != null && owner is Control oc && oc.Visible && !oc.IsDisposed)
            ? Screen.FromControl(oc).WorkingArea
            : waForSize;
        form.Location = new Point(workInit.Left + Math.Max(0, (workInit.Width - form.Width) / 2),
                                  workInit.Top + Math.Max(0, (workInit.Height - form.Height) / 2));
        return owner != null ? form.ShowDialog(owner) : form.ShowDialog();
    }
}

/// <summary>非阻塞右下角轻提示条（点击穿透、不抢焦点、自动销毁、零常驻占用）。</summary>
internal sealed class UiToast : Form
{
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WM_NCHITTEST = 0x0084;
    private const int HTTRANSPARENT = -1;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;

    private static readonly TextFormatFlags TextFlags =
        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;

    private static UiToast _current;
    /// <summary>主 UI 线程句柄宿主，后台调用时封送回主消息循环。</summary>
    public static Control InvokeTarget;

    private readonly System.Windows.Forms.Timer _timer;
    private readonly string _message;
    private readonly Color _stripeColor;
    private readonly Font _font;
    private readonly float _stripeW;
    private readonly Rectangle _textRect;

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Point pt, uint dwFlags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    public static void ShowMessage(string message, int durationMs = 2200, bool isWarning = false)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        var target = ResolveInvokeTarget();
        if (target != null && target.IsHandleCreated && target.InvokeRequired)
        {
            try { target.BeginInvoke(new Action(() => ShowMessage(message, durationMs, isWarning))); }
            catch (Exception ex) { Logger.Write("toast invoke: " + ex.Message); }
            return;
        }
        // 没有主消息循环的裸工作线程不创建（否则 WinForms Timer 永不触发，窗口永久残留）
        if ((target == null || !target.IsHandleCreated) && System.Threading.SynchronizationContext.Current is not System.Windows.Forms.WindowsFormsSynchronizationContext)
        {
            Logger.Write("toast skipped: no UI message loop");
            return;
        }

        try
        {
            // 先摘出局部引用再关闭旧 Toast：旧窗 Close/Dispose 会把 _current 置 null，直接重复解引用会 NRE 丢新提示
            var old = _current;
            _current = null;
            if (old != null)
            {
                try { old.Close(); } catch { }
                try { if (!old.IsDisposed) old.Dispose(); } catch { }
            }

            var toast = new UiToast(message, Math.Max(800, durationMs), isWarning);
            _current = toast;
            toast.Show();
        }
        catch (Exception ex)
        {
            Logger.Write("toast show: " + ex.Message);
        }
    }

    private static Control ResolveInvokeTarget()
    {
        if (InvokeTarget != null && !InvokeTarget.IsDisposed) return InvokeTarget;
        foreach (Form f in Application.OpenForms)
        {
            if (f != null && !f.IsDisposed && f.IsHandleCreated && !(f is UiToast)) return f;
        }
        return null;
    }

    private UiToast(string message, int durationMs, bool isWarning)
    {
        _message = message;
        _stripeColor = isWarning ? UiTheme.Warning : UiTheme.Accent;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        // 不在构造里设置 TopMost：CreateHandle 内部 SetWindowPos 不带 SWP_NOACTIVATE 会抢走快捷面板焦点
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        BackColor = UiTheme.Surface;
        ForeColor = UiTheme.TextPrimary;

        var targetPoint = Cursor.Position;
        var wa = Screen.FromPoint(targetPoint).WorkingArea;
        var scale = 1f;
        try
        {
            var hmon = MonitorFromPoint(targetPoint, 2);
            uint dpiX, dpiY;
            if (hmon != IntPtr.Zero && GetDpiForMonitor(hmon, 0, out dpiX, out dpiY) == 0 && dpiX > 0)
                scale = dpiX / 96f;
        }
        catch { }

        // 测量与绘制共用同一个「像素单位」字体和同一组 flags，跨屏异 DPI 也一致
        _font = new Font("Microsoft YaHei UI", Math.Max(12f, (float)Math.Round(12f * scale)), FontStyle.Regular, GraphicsUnit.Pixel);
        var padX = (int)Math.Round(14 * scale);
        var padY = (int)Math.Round(9 * scale);
        _stripeW = Math.Max(3f, (float)Math.Round(3.5f * scale));
        var margin = (int)Math.Round(12 * scale);

        var maxOuterW = Math.Max(160, Math.Min(wa.Width - margin * 2, (int)Math.Round(380 * scale)));
        var textLeft = (int)_stripeW + padX;
        var maxTextW = Math.Max(60, maxOuterW - textLeft - padX);
        var sz = TextRenderer.MeasureText(_message, _font, new Size(maxTextW, 0), TextFlags);
        var outerW = Math.Min(maxOuterW, Math.Max((int)Math.Round(160 * scale), sz.Width + textLeft + padX));
        var outerH = Math.Min(Math.Max(40, wa.Height - margin * 2), Math.Max((int)Math.Round(34 * scale), sz.Height + padY * 2));
        ClientSize = new Size(outerW, outerH);
        _textRect = new Rectangle(textLeft, padY, Math.Max(20, Width - textLeft - padX), Math.Max(20, sz.Height));

        var x = Math.Max(wa.Left + margin, wa.Right - Width - margin);
        var y = Math.Max(wa.Top + margin, wa.Bottom - Height - margin);
        // 快捷面板开着且同在右下角时避让到它上方或屏幕顶部右侧，不遮住面板按钮
        foreach (Form f in Application.OpenForms)
        {
            if (f is not QuickControlPanel || f.IsDisposed || !f.Visible) continue;
            var candidate = new Rectangle(x, y, Width, Height);
            if (!candidate.IntersectsWith(f.Bounds)) continue;
            if (f.Top - Height - margin >= wa.Top + margin)
            {
                y = f.Top - Height - margin;
            }
            else
            {
                y = wa.Top + margin;
            }
            break;
        }
        Location = new Point(x, y);

        UiTheme.ApplyWindowChrome(this);

        _timer = new System.Windows.Forms.Timer { Interval = durationMs };
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            if (!IsDisposed) Close();
        };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            // 句柄建好后用带 SWP_NOACTIVATE 的方式置顶，不改变前台激活窗口
            SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
        catch { }
    }

    protected override void WndProc(ref Message m)
    {
        // 普通非分层窗口仅靠 WS_EX_TRANSPARENT 不穿透鼠标，必须返回 HTTRANSPARENT 让底层窗口收到点击
        if (m.Msg == WM_NCHITTEST)
        {
            m.Result = (IntPtr)HTTRANSPARENT;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _timer.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.Surface);
        using (var stripe = new SolidBrush(_stripeColor))
            g.FillRectangle(stripe, 0, 0, _stripeW, Height);
        using (var pen = new Pen(UiTheme.Border, 1f))
            g.DrawRectangle(pen, 0.5f, 0.5f, Width - 1f, Height - 1f);

        TextRenderer.DrawText(g, _message, _font, _textRect, UiTheme.TextPrimary, TextFlags);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer?.Stop();
            _timer?.Dispose();
            _font?.Dispose();
            if (ReferenceEquals(_current, this)) _current = null;
        }
        base.Dispose(disposing);
    }
}
