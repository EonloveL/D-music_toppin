using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class UninstallProgram
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

    private sealed class DarkButton : Button
    {
        private readonly bool _primary;
        private readonly Font _font;
        private bool _hover;
        private bool _pressed;

        public DarkButton(string text, bool primary)
        {
            _primary = primary;
            Text = text;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            _font = new Font("Microsoft YaHei UI", 9f, primary ? FontStyle.Bold : FontStyle.Regular);
            Font = _font;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { try { _font.Dispose(); } catch { } }
            base.Dispose(disposing);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : Color.FromArgb(15, 17, 23));
            Color fill, border, text;
            if (!Enabled)
            {
                fill = Color.FromArgb(23, 26, 35);
                border = Color.FromArgb(46, 53, 68);
                text = Color.FromArgb(138, 148, 166);
            }
            else if (_primary)
            {
                fill = _pressed ? Color.FromArgb(240, 55, 45) : (_hover ? Color.FromArgb(255, 82, 72) : Color.FromArgb(255, 59, 48));
                border = fill;
                text = Color.FromArgb(15, 17, 23);
            }
            else
            {
                fill = _pressed ? Color.FromArgb(20, 23, 31) : (_hover ? Color.FromArgb(40, 46, 61) : Color.FromArgb(30, 34, 46));
                border = _hover ? Color.FromArgb(72, 82, 104) : Color.FromArgb(46, 53, 68);
                text = Color.FromArgb(242, 245, 250);
            }

            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = RoundPath(r, 6f))
            {
                using (var fb = new SolidBrush(fill)) g.FillPath(fb, path);
                if (!_primary || !Enabled)
                {
                    using (var pen = new Pen(border, 1f)) g.DrawPath(pen, path);
                }
                if (Focused && Enabled)
                {
                    var fr = new RectangleF(2f, 2f, Width - 4.5f, Height - 4.5f);
                    using (var fp = RoundPath(fr, 4.5f))
                    using (var pen = new Pen(_primary ? Color.FromArgb(170, 15, 17, 23) : Color.FromArgb(180, 242, 245, 250), 1f))
                        g.DrawPath(pen, fp);
                }
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    private static GraphicsPath RoundPath(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        var d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static DialogResult ShowUninstallDialog(string message, string title, string confirmText, bool yesNo, MessageBoxIcon icon)
    {
        var bg = Color.FromArgb(15, 17, 23);
        var surface = Color.FromArgb(23, 26, 35);
        var border = Color.FromArgb(46, 53, 68);
        var accent = icon == MessageBoxIcon.Warning ? Color.FromArgb(251, 191, 36)
            : icon == MessageBoxIcon.Error ? Color.FromArgb(248, 113, 113)
            : Color.FromArgb(255, 59, 48);
        var font = new Font("Microsoft YaHei UI", 9f);
        var headerFont = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);

        using (var form = new Form
        {
            Text = title ?? (AppName + " 卸载"),
            AutoScaleMode = AutoScaleMode.Dpi,
            AutoScaleDimensions = new SizeF(96F, 96F),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = bg,
            ForeColor = Color.FromArgb(242, 245, 250),
            Font = font,
            ClientSize = new Size(440, 200)
        })
        {
            form.HandleCreated += delegate
            {
                try
                {
                    var dark = 1;
                    if (DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int)) != 0)
                        DwmSetWindowAttribute(form.Handle, 19, ref dark, sizeof(int));
                    var corner = 2;
                    DwmSetWindowAttribute(form.Handle, 33, ref corner, sizeof(int));
                    var caption = 15 | (17 << 8) | (23 << 16);
                    DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
                    var bdr = 46 | (53 << 8) | (68 << 16);
                    DwmSetWindowAttribute(form.Handle, 34, ref bdr, sizeof(int));
                }
                catch { }
            };

            var header = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = surface };
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var ab = new SolidBrush(accent)) e.Graphics.FillRectangle(ab, 0, 0, 4, header.Height);
                using (var pen = new Pen(border, 1f)) e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };
            header.Controls.Add(new Label
            {
                Text = title ?? (AppName + " 卸载"),
                Font = headerFont,
                ForeColor = Color.FromArgb(242, 245, 250),
                AutoSize = true,
                Location = new Point(20, 14),
                BackColor = Color.Transparent
            });

            var msgText = message ?? "";
            // 短消息用 Label 精确排版（默认卸载确认必须完整显示、无滚动条）；超长才用深色滚动条 RichTextBox
            var label = new Label
            {
                Text = msgText,
                Font = font,
                ForeColor = Color.FromArgb(176, 185, 202),
                BackColor = Color.Transparent,
                AutoSize = false,
                Location = new Point(22, 66)
            };
            var pref = label.GetPreferredSize(new Size(396, 0));
            var maxTextH = Math.Max(80, Math.Min(240, Screen.FromPoint(Cursor.Position).WorkingArea.Height - 260));
            Control msgBox;
            int textAreaHeight;
            if (pref.Height + 6 <= maxTextH)
            {
                textAreaHeight = Math.Max(30, pref.Height + 6);
                label.Size = new Size(396, textAreaHeight);
                msgBox = label;
            }
            else
            {
                textAreaHeight = maxTextH;
                var rtb = new RichTextBox
                {
                    Location = new Point(22, 66),
                    Size = new Size(396, textAreaHeight),
                    ReadOnly = true,
                    TabStop = false,
                    BorderStyle = BorderStyle.None,
                    BackColor = bg,
                    ForeColor = Color.FromArgb(176, 185, 202),
                    Font = font,
                    ScrollBars = RichTextBoxScrollBars.Vertical,
                    WordWrap = true,
                    Text = msgText
                };
                rtb.HandleCreated += delegate
                {
                    try { SetWindowTheme(rtb.Handle, "DarkMode_Explorer", null); } catch { }
                };
                msgBox = rtb;
            }
            var footerY = 66 + textAreaHeight + 14;
            form.ClientSize = new Size(440, footerY + 54);

            if (yesNo)
            {
                var yes = new DarkButton(confirmText ?? "是", true)
                {
                    DialogResult = DialogResult.Yes,
                    Location = new Point(232, footerY + 10),
                    Size = new Size(96, 32)
                };
                var cancel = new DarkButton("取消", false)
                {
                    DialogResult = DialogResult.No,
                    Location = new Point(336, footerY + 10),
                    Size = new Size(84, 32)
                };
                // 初始焦点在取消：默认直接按 Enter 返回取消避免误触卸载；Tab 切到确认后回车仍可执行
                form.AcceptButton = yes;
                form.CancelButton = cancel;
                form.Shown += delegate { try { cancel.Focus(); } catch { } };
                form.Controls.AddRange(new Control[] { msgBox, cancel, yes, header });
            }
            else
            {
                var ok = new DarkButton(confirmText ?? "确定", true)
                {
                    DialogResult = DialogResult.OK,
                    Location = new Point(328, footerY + 10),
                    Size = new Size(92, 32)
                };
                form.AcceptButton = ok;
                form.CancelButton = ok;
                form.Shown += delegate { try { ok.Focus(); } catch { } };
                form.Controls.AddRange(new Control[] { msgBox, ok, header });
            }

            form.Disposed += delegate
            {
                try { font.Dispose(); } catch { }
                try { headerFont.Dispose(); } catch { }
            };
            return form.ShowDialog();
        }
    }

    private static bool ConfirmUninstallDark()
    {
        return ShowUninstallDialog(
            "确定要卸载 " + AppName + " 吗？\n\nHKCU\\Software\\MusicToppin 中的颜色、位置等设置也会一并清除。",
            "卸载 " + AppName,
            "确认卸载",
            true,
            MessageBoxIcon.Question) == DialogResult.Yes;
    }
    private const string AppName = "Music Toppin";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MusicToppin";

    [STAThread]
    private static int Main(string[] args)
    {
        bool silent = Array.Exists(args, a => a.Equals("/S", StringComparison.OrdinalIgnoreCase));
        bool elevated = Array.Exists(args, a => a.Equals("/ELEVATED", StringComparison.OrdinalIgnoreCase));

        if (!silent)
        {
            if (!ConfirmUninstallDark()) return 0;
        }

        try
        {
            var dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            if (!CanWriteDirectory(dir))
            {
                if (!elevated && RelaunchElevated(silent)) return 0;

                const string permissionMessage = "没有权限删除安装目录，请右键卸载程序选择「以管理员身份运行」。";
                WriteLog(permissionMessage);
                if (!silent) ShowUninstallDialog(permissionMessage, AppName, "确定", false, MessageBoxIcon.Warning);
                return 1;
            }

            Run(silent);
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            // 装在 Program Files 这类受保护目录时，普通权限删不掉
            if (!elevated && RelaunchElevated(silent))
            {
                return 0;
            }

            const string message = "没有权限删除安装目录，请右键卸载程序选择「以管理员身份运行」。";
            WriteLog(message);
            if (!silent) ShowUninstallDialog(message, AppName, "确定", false, MessageBoxIcon.Warning);
            return 1;
        }
        catch (Exception ex)
        {
            WriteLog(ex.ToString());
            if (!silent) ShowUninstallDialog("卸载失败：" + ex.Message, AppName, "确定", false, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static void Run(bool silent)
    {
        var dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');

        // 只允许卸载真正的安装目录：装有本产品 MusicToppin.exe，或注册表登记的 InstallLocation。
        // 卸载器被复制/挪到别处运行时直接退出，避免误删任意目录。
        if (!IsOurInstallDir(dir))
        {
            WriteLog("拒绝卸载：不是 Music Toppin 安装目录：" + dir);
            if (!silent)
            {
                ShowUninstallDialog("这个目录不是 Music Toppin 的安装目录，已停止卸载。", AppName,
                    "确定", false, MessageBoxIcon.Warning);
            }
            return;
        }

        foreach (var p in Process.GetProcessesByName("MusicToppin"))
        {
            try { p.Kill(); p.WaitForExit(3000); } catch { }
        }

        TryDelete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk"));
        TryDelete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk"));

        // 先确认安装目录里的文件能删掉，再删卸载注册项；否则用户会在「设置→应用」里失去重试入口
        if (!TryDeleteInstallFiles(dir))
        {
            throw new UnauthorizedAccessException("安装目录里有文件删不掉：" + dir);
        }

        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        }
        catch { }

        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (key != null) key.DeleteValue("MusicToppin", false);
            }
        }
        catch { }

        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\MusicToppin", false);
        }
        catch { }

        // 旧版本留下的数据目录（历史遗留）
        try
        {
            var appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MusicToppin");
            if (Directory.Exists(appData)) Directory.Delete(appData, true);
        }
        catch { }

        // WebView2 播放器/登录窗口的数据目录（通常几十 MB）
        try
        {
            var localData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MusicToppin");
            if (Directory.Exists(localData)) Directory.Delete(localData, true);
        }
        catch { }

        if (!silent)
        {
            ShowUninstallDialog("已卸载。", AppName, "确定", false, MessageBoxIcon.Information);
        }

        // 自删除：cmd 等本进程退出后清目录（提权运行时 cmd 也继承管理员权限）
        try
        {
            var root = Path.GetPathRoot(dir);
            var isRoot = !string.IsNullOrEmpty(root) &&
                         string.Equals(dir.TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

            if (isRoot)
            {
                WriteLog("跳过删除目录（磁盘根）：" + dir);
                return;
            }

            var command = "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + dir + "\"";
            Process.Start(new ProcessStartInfo("cmd.exe", command)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WorkingDirectory = Path.GetTempPath()
            });
        }
        catch { }
    }

    /// <summary>安装目录判定：必须有本产品 exe，或与卸载注册项登记的 InstallLocation 一致。</summary>
    private static bool IsOurInstallDir(string dir)
    {
        try
        {
            var exe = Path.Combine(dir, "MusicToppin.exe");
            if (File.Exists(exe))
            {
                var info = FileVersionInfo.GetVersionInfo(exe);
                if (string.Equals((info.ProductName ?? "").Trim(), AppName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        catch { }

        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(UninstallKey))
            {
                var location = key == null ? null : key.GetValue("InstallLocation") as string;
                if (!string.IsNullOrWhiteSpace(location))
                {
                    var a = Path.GetFullPath(location).TrimEnd('\\');
                    var b = Path.GetFullPath(dir).TrimEnd('\\');
                    if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
        }
        catch { }

        return false;
    }

    private static bool CanWriteDirectory(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return true;
            var probe = Path.Combine(dir, ".uninstall-test-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(probe, "x");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool RelaunchElevated(bool silent)
    {
        try
        {
            var exe = Application.ExecutablePath;
            var arguments = "/ELEVATED" + (silent ? " /S" : "");
            Process.Start(new ProcessStartInfo(exe, arguments)
            {
                UseShellExecute = true,
                Verb = "runas"
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void WriteLog(string message)
    {
        try
        {
            File.WriteAllText(
                Path.Combine(Path.GetTempPath(), "musictoppin-uninstall-error.log"),
                DateTime.Now + "  " + message);
        }
        catch { }
    }

    private static bool TryDeleteInstallFiles(string dir)
    {
        if (!Directory.Exists(dir)) return true;

        var ok = true;
        try
        {
            foreach (var file in Directory.GetFiles(dir))
            {
                if (string.Equals(Path.GetFileName(file), "Uninstall.exe", StringComparison.OrdinalIgnoreCase)) continue;
                try { File.SetAttributes(file, FileAttributes.Normal); File.Delete(file); }
                catch { ok = false; }
            }

            foreach (var sub in Directory.GetDirectories(dir))
            {
                try { Directory.Delete(sub, true); } catch { ok = false; }
            }
        }
        catch
        {
            ok = false;
        }

        return ok;
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
