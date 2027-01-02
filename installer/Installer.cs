using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Program
{
    internal const string AppName = "Music Toppin";
    internal const string AppExe = "MusicToppin.exe";
    internal const string Version = "1.12.10";

    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MusicToppin";

    internal static string DefaultInstallDir
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "MusicToppin");
        }
    }

    /// <summary>升级时沿用上次装的位置，否则用默认目录。</summary>
    internal static string SuggestInstallDir()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(UninstallKey))
            {
                var existing = key == null ? null : key.GetValue("InstallLocation") as string;
                if (!string.IsNullOrWhiteSpace(existing)) return existing;
            }
        }
        catch { }
        return DefaultInstallDir;
    }

    internal static string ParseDirArgument(string[] args)
    {
        foreach (var arg in args)
        {
            if (arg.StartsWith("/DIR=", StringComparison.OrdinalIgnoreCase))
            {
                var value = arg.Substring(5).Trim().Trim('"');
                if (value.Length > 0) return value;
            }
        }
        return null;
    }

    /// <summary>
    /// 安装目录安全校验：静默安装和 GUI 都必须过这一关。
    /// 拒绝磁盘根、系统目录、用户目录本身；已存在且非空的目录必须是本程序自己的安装目录
    /// （含 MusicToppin.exe 或 Uninstall.exe），避免 /S /DIR 把别的目录整删。
    /// </summary>
    internal static bool ValidateInstallDir(string dir, out string error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(dir))
        {
            error = "安装目录为空";
            return false;
        }

        string full;
        try
        {
            full = Path.GetFullPath(dir.Trim().Trim('"'))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (Exception ex)
        {
            error = "安装路径无效：" + ex.Message;
            return false;
        }

        var root = Path.GetPathRoot(full);
        if (!string.IsNullOrEmpty(root))
        {
            root = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        if (string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
        {
            error = "不能直接装到磁盘根目录：" + full;
            return false;
        }

        var protectedRoots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Path.GetTempPath()
        };

        foreach (var protectedRoot in protectedRoots)
        {
            if (string.IsNullOrWhiteSpace(protectedRoot)) continue;

            var normalized = protectedRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (string.Equals(full, normalized, StringComparison.OrdinalIgnoreCase))
            {
                error = "不能装到系统/用户目录本身：" + full;
                return false;
            }

            // Windows / Program Files 下面不允许随便建；用户目录只拦「本身」，默认装到 LocalAppData\Programs 是允许的
            var systemLike = string.Equals(protectedRoot, Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(protectedRoot, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(protectedRoot, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), StringComparison.OrdinalIgnoreCase);

            if (systemLike && full.StartsWith(normalized + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                error = "不支持装到 Program Files / Windows 等系统目录，请选择用户目录或 D:\\MusicToppin：" + full;
                return false;
            }
        }

        if (Directory.Exists(full))
        {
            bool empty;
            try
            {
                empty = Directory.GetFileSystemEntries(full).Length == 0;
            }
            catch (Exception ex)
            {
                error = "无法读取目标目录，已拒绝安装：" + full + "（" + ex.Message + "）";
                return false;
            }

            if (!empty && !IsOurInstallDir(full))
            {
                error = "目标目录不是空的，而且不像 MusicToppin 的安装目录，已拒绝安装：" + full;
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 只认「真正的 MusicToppin 安装目录」：必须存在 MusicToppin.exe，且文件产品名匹配，
    /// 或注册表登记的就是这个目录。不能仅凭一个同名 Uninstall.exe 就整目录删除。
    /// </summary>
    internal static bool IsOurInstallDir(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return false;

        var exe = Path.Combine(dir, AppExe);
        if (!File.Exists(exe)) return false;

        try
        {
            var info = FileVersionInfo.GetVersionInfo(exe);
            if (string.Equals((info.ProductName ?? "").Trim(), AppName, StringComparison.OrdinalIgnoreCase)) return true;
        }
        catch { }

        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(UninstallKey))
            {
                var existing = key == null ? null : key.GetValue("InstallLocation") as string;
                if (!string.IsNullOrWhiteSpace(existing) &&
                    string.Equals(Path.GetFullPath(existing).TrimEnd('\\'), Path.GetFullPath(dir).TrimEnd('\\'),
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch { }

        return false;
    }

    internal static bool IsEmptyOrOurInstallDir(string dir)
    {
        if (!Directory.Exists(dir)) return true;
        try
        {
            if (Directory.GetFileSystemEntries(dir).Length == 0) return true;
        }
        catch
        {
            return false;
        }
        return IsOurInstallDir(dir);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        bool silent = Array.Exists(args, a => a.Equals("/S", StringComparison.OrdinalIgnoreCase));
        var dirArgument = ParseDirArgument(args);
        var targetDir = string.IsNullOrWhiteSpace(dirArgument) ? SuggestInstallDir() : dirArgument;

        string dirError;
        if (!ValidateInstallDir(targetDir, out dirError))
        {
            Fail(new InvalidOperationException(dirError), silent);
            return 2;
        }

        if (silent)
        {
            try
            {
                DoInstall(targetDir, null);
                return 0;
            }
            catch (Exception ex)
            {
                Fail(ex, silent: true);
                return 1;
            }
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (_, e) => Fail(e.Exception, silent: false);
        Application.Run(new InstallForm(targetDir));
        return 0;
    }

    internal static void Fail(Exception ex, bool silent = false)
    {
        var log = Path.Combine(Path.GetTempPath(), "musictoppin-install-error.log");
        try { File.WriteAllText(log, ex.ToString()); } catch { }

        if (silent) return;
        InstallForm.ShowDarkMessage("安装失败：" + ex.Message + "\n\n日志：" + log, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    internal static bool IsDirectoryWritable(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            var probe = Path.Combine(dir, ".write-test-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(probe, "x");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>目录需要管理员权限时，用 runas 重新拉起自己（带上选中的目录）。</summary>
    internal static bool RelaunchElevated(string dir)
    {
        try
        {
            var exe = Application.ExecutablePath;
            var info = new ProcessStartInfo(exe, "/DIR=\"" + dir + "\"")
            {
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(info);
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal static void DoInstall(string targetDir, IProgress<string> status)
    {
        if (string.IsNullOrWhiteSpace(targetDir)) targetDir = DefaultInstallDir;
        targetDir = Path.GetFullPath(targetDir.Trim().TrimEnd('\\'));

        Report(status, "正在关闭已运行的程序…");
        KillRunning();

        Report(status, "正在解压文件…");

        var parent = Path.GetDirectoryName(targetDir);
        if (string.IsNullOrEmpty(parent)) throw new InvalidOperationException("安装路径无效：" + targetDir);
        var folderName = Path.GetFileName(targetDir);
        var newDir = Path.Combine(parent, "." + folderName + ".new-" + Guid.NewGuid().ToString("N"));
        var backupDir = Path.Combine(parent, "." + folderName + ".old-" + Guid.NewGuid().ToString("N"));

        var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip");
        if (payload == null) throw new InvalidOperationException("安装包数据缺失");

        var tempZip = Path.Combine(Path.GetTempPath(), "musictoppin-payload.zip");
        using (var fs = File.Create(tempZip)) payload.CopyTo(fs);
        payload.Dispose();

        try
        {
            // 先解压到同盘临时目录；成功后再替换，避免解压失败把旧版本删成半残
            Directory.CreateDirectory(newDir);
            ZipFile.ExtractToDirectory(tempZip, newDir);

            if (Directory.Exists(targetDir))
            {
                if (!IsEmptyOrOurInstallDir(targetDir))
                    throw new InvalidOperationException("拒绝替换非 MusicToppin 目录：" + targetDir);

                if (Directory.Exists(backupDir)) DeleteDirectoryBestEffort(backupDir);
                Directory.Move(targetDir, backupDir);
            }

            try
            {
                Directory.Move(newDir, targetDir);
            }
            catch
            {
                // 替换失败：把旧目录放回去
                if (!Directory.Exists(targetDir) && Directory.Exists(backupDir))
                {
                    try { Directory.Move(backupDir, targetDir); } catch { }
                }
                throw;
            }

            DeleteDirectoryBestEffort(backupDir);

            // 只清掉已知的历史残留（被占用后改名遗留的 {guid}_MusicToppin.exe）。
            try
            {
                foreach (var file in Directory.GetFiles(targetDir, "*_MusicToppin.exe"))
                {
                    try { File.Delete(file); } catch { }
                }
            }
            catch { }
        }
        finally
        {
            try { File.Delete(tempZip); } catch { }
            DeleteDirectoryBestEffort(newDir);
        }

        Report(status, "正在创建快捷方式…");
        var exe = Path.Combine(targetDir, AppExe);
        CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk"), exe);
        CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk"), exe);

        Report(status, "正在注册卸载信息…");
        WriteUninstallRegistry(exe, targetDir);

        Report(status, "安装完成");
    }

    private static void Report(IProgress<string> progress, string text)
    {
        if (progress != null) progress.Report(text);
    }

    private static void DeleteDirectoryBestEffort(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return;

        try
        {
            Directory.Delete(dir, true);
            return;
        }
        catch { }

        try
        {
            foreach (var file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                try { File.SetAttributes(file, FileAttributes.Normal); File.Delete(file); } catch { }
            }
            foreach (var sub in Directory.GetDirectories(dir))
            {
                try { Directory.Delete(sub, true); } catch { }
            }
            try { Directory.Delete(dir, true); } catch { }
        }
        catch { }
    }

    internal static void KillRunning()
    {
        foreach (var p in Process.GetProcessesByName("MusicToppin"))
        {
            try { p.Kill(); p.WaitForExit(3000); } catch { }
        }
    }

    internal static void CreateShortcut(string lnkPath, string target)
    {
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type == null) return;
            dynamic shell = Activator.CreateInstance(type);
            dynamic lnk = shell.CreateShortcut(lnkPath);
            lnk.TargetPath = target;
            lnk.WorkingDirectory = Path.GetDirectoryName(target);
            lnk.IconLocation = target + ",0";
            lnk.Description = AppName;
            lnk.Save();
        }
        catch { }
    }

    internal static void WriteUninstallRegistry(string exe, string installDir)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            if (key == null) return;
            key.SetValue("DisplayName", AppName);
            key.SetValue("DisplayVersion", Version);
            key.SetValue("Publisher", AppName);
            key.SetValue("InstallLocation", installDir);
            key.SetValue("DisplayIcon", exe + ",0");
            key.SetValue("UninstallString", "\"" + Path.Combine(installDir, "Uninstall.exe") + "\"");
            key.SetValue("QuietUninstallString", "\"" + Path.Combine(installDir, "Uninstall.exe") + "\" /S");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            try
            {
                long size = 0;
                foreach (var f in new DirectoryInfo(installDir).GetFiles("*", SearchOption.AllDirectories))
                    size += f.Length;
                key.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord);
            }
            catch { }
        }
    }
}

internal sealed class InstallForm : Form
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

    private static void ApplyDarkChrome(Form form)
    {
        if (form == null || form.IsDisposed || !form.IsHandleCreated) return;
        try
        {
            var dark = 1;
            if (DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int)) != 0)
                DwmSetWindowAttribute(form.Handle, 19, ref dark, sizeof(int));
            var corner = 2;
            DwmSetWindowAttribute(form.Handle, 33, ref corner, sizeof(int));
            var caption = 15 | (17 << 8) | (23 << 16);
            DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
            var border = 46 | (53 << 8) | (68 << 16);
            DwmSetWindowAttribute(form.Handle, 34, ref border, sizeof(int));
        }
        catch { }
    }

    internal static DialogResult ShowDarkMessage(
        string message,
        string title,
        MessageBoxButtons buttons = MessageBoxButtons.OK,
        MessageBoxIcon icon = MessageBoxIcon.Information)
    {
        var bg = Color.FromArgb(15, 17, 23);
        var surface = Color.FromArgb(23, 26, 35);
        var accent = icon == MessageBoxIcon.Warning ? Color.FromArgb(251, 191, 36)
            : icon == MessageBoxIcon.Error ? Color.FromArgb(248, 113, 113)
            : Color.FromArgb(255, 59, 48);
        var font = new Font("Microsoft YaHei UI", 9f);
        var headerFont = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);

        using (var form = new Form
        {
            Text = title ?? "Music Toppin",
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
            form.HandleCreated += delegate { ApplyDarkChrome(form); };

            var header = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = surface };
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var b = new SolidBrush(accent)) e.Graphics.FillRectangle(b, 0, 0, 4, header.Height);
                using (var p = new Pen(Color.FromArgb(46, 53, 68), 1f))
                    e.Graphics.DrawLine(p, 0, header.Height - 1, header.Width, header.Height - 1);
            };
            header.Controls.Add(new Label
            {
                Text = title ?? "Music Toppin",
                Font = headerFont,
                ForeColor = Color.FromArgb(242, 245, 250),
                AutoSize = true,
                Location = new Point(18, 12),
                BackColor = Color.Transparent
            });

            if (buttons != MessageBoxButtons.OK && buttons != MessageBoxButtons.OKCancel && buttons != MessageBoxButtons.YesNo)
                throw new ArgumentOutOfRangeException(nameof(buttons));

            var text = message ?? "";
            // 短消息用 Label 按自身排版精确测量（永不加滚动条、不裁字）；超长文本才用带深色滚动条的 RichTextBox
            var label = new Label
            {
                Text = text,
                Font = font,
                ForeColor = Color.FromArgb(242, 245, 250),
                BackColor = Color.Transparent,
                AutoSize = false,
                Location = new Point(22, 62)
            };
            var pref = label.GetPreferredSize(new Size(396, 0));
            var maxTextH = Math.Max(80, Math.Min(260, Screen.FromPoint(Cursor.Position).WorkingArea.Height - 240));
            Control textBox;
            int textAreaHeight;
            if (pref.Height + 6 <= maxTextH)
            {
                textAreaHeight = Math.Max(28, pref.Height + 6);
                label.Size = new Size(396, textAreaHeight);
                textBox = label;
            }
            else
            {
                textAreaHeight = maxTextH;
                var rtb = new RichTextBox
                {
                    Location = new Point(22, 62),
                    Size = new Size(396, textAreaHeight),
                    ReadOnly = true,
                    TabStop = false,
                    BorderStyle = BorderStyle.None,
                    BackColor = bg,
                    ForeColor = Color.FromArgb(242, 245, 250),
                    Font = font,
                    ScrollBars = RichTextBoxScrollBars.Vertical,
                    WordWrap = true,
                    Text = text
                };
                rtb.HandleCreated += delegate
                {
                    try { SetWindowTheme(rtb.Handle, "DarkMode_Explorer", null); } catch { }
                };
                textBox = rtb;
            }

            var footerY = 62 + textAreaHeight + 14;
            form.ClientSize = new Size(440, footerY + 52);

            if (buttons == MessageBoxButtons.YesNo || buttons == MessageBoxButtons.OKCancel)
            {
                var isOkCancel = buttons == MessageBoxButtons.OKCancel;
                var yesText = isOkCancel ? "确定" : "是";
                var noText = isOkCancel ? "取消" : "否";
                var yes = new DarkButton(yesText, true)
                {
                    DialogResult = isOkCancel ? DialogResult.OK : DialogResult.Yes,
                    Location = new Point(236, footerY + 10),
                    Size = new Size(88, 32)
                };
                var cancel = new DarkButton(noText, false)
                {
                    DialogResult = isOkCancel ? DialogResult.Cancel : DialogResult.No,
                    Location = new Point(336, footerY + 10),
                    Size = new Size(84, 32)
                };
                form.AcceptButton = yes;
                form.CancelButton = cancel;
                form.Shown += delegate { try { cancel.Focus(); } catch { } };
                form.Controls.AddRange(new Control[] { textBox, cancel, yes, header });
            }
            else
            {
                var ok = new DarkButton("确定", true)
                {
                    DialogResult = DialogResult.OK,
                    Location = new Point(328, footerY + 10),
                    Size = new Size(92, 32)
                };
                form.AcceptButton = ok;
                form.CancelButton = ok;
                form.Shown += delegate { try { ok.Focus(); } catch { } };
                form.Controls.AddRange(new Control[] { textBox, ok, header });
            }

            form.Disposed += delegate
            {
                try { font.Dispose(); } catch { }
                try { headerFont.Dispose(); } catch { }
            };
            return form.ShowDialog();
        }
    }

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
                // 与主程序 UiButton 一致：亮红底用深色字，WCAG 对比度 > 5:1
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

    private sealed class DarkProgressBar : Control
    {
        private readonly System.Windows.Forms.Timer _anim;
        private int _pos;
        private bool _marquee;
        private int _value;

        public bool Marquee
        {
            get { return _marquee; }
            set
            {
                _marquee = value;
                if (_marquee && Visible) _anim.Start(); else _anim.Stop();
                Invalidate();
            }
        }

        public int Value
        {
            get { return _value; }
            set { _value = Math.Max(0, Math.Min(100, value)); Invalidate(); }
        }

        public DarkProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            _anim = new System.Windows.Forms.Timer { Interval = 24 };
            _anim.Tick += delegate { _pos = (_pos + 4) % 140; Invalidate(); };
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (_marquee && Visible) _anim.Start(); else _anim.Stop();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(15, 17, 23));

            var rect = new RectangleF(0, 0, Math.Max(1f, Width - 1f), Math.Max(1f, Height - 1f));
            var rad = rect.Height / 2f;
            using (var track = RoundPath(rect, rad))
            using (var tb = new SolidBrush(Color.FromArgb(40, 46, 61)))
                g.FillPath(tb, track);

            using (var clip = RoundPath(rect, rad))
            using (var old = g.Clip)
            {
                g.SetClip(clip);
                using (var fb = new SolidBrush(Color.FromArgb(255, 59, 48)))
                {
                    if (_marquee)
                    {
                        var segW = rect.Width * 0.28f;
                        var x = (_pos / 140f) * (rect.Width + segW) - segW;
                        g.FillRectangle(fb, x, 0, segW, rect.Height);
                    }
                    else if (_value > 0)
                    {
                        g.FillRectangle(fb, 0, 0, rect.Width * (_value / 100f), rect.Height);
                    }
                }
                g.Clip = old;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _anim.Stop(); _anim.Dispose(); }
            base.Dispose(disposing);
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

    private readonly TextBox _path;
    private readonly DarkButton _action;
    private readonly DarkButton _close;
    private readonly DarkButton _browse;
    private readonly DarkProgressBar _bar;
    private readonly Label _status;
    private readonly CheckBox _run;
    private bool _done;
    private volatile bool _installing;

    public InstallForm(string suggestedDir)
    {
        var bg = Color.FromArgb(15, 17, 23);
        var surface = Color.FromArgb(23, 26, 35);
        var surfaceAlt = Color.FromArgb(30, 34, 46);
        var border = Color.FromArgb(46, 53, 68);
        var textPrimary = Color.FromArgb(242, 245, 250);
        var textSecondary = Color.FromArgb(176, 185, 202);
        var textMuted = Color.FromArgb(138, 148, 166);
        var accent = Color.FromArgb(255, 59, 48);

        Text = Program.AppName + " 安装程序";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(560, 336);
        BackColor = bg;
        ForeColor = textPrimary;
        Font = new Font("Microsoft YaHei UI", 9f);
        HandleCreated += delegate { ApplyDarkChrome(this); };

        var header = new Panel { Dock = DockStyle.Top, Height = 88, BackColor = surface };
        header.Paint += delegate(object s, PaintEventArgs e)
        {
            using (var ab = new SolidBrush(accent)) e.Graphics.FillRectangle(ab, 0, 0, 4, header.Height);
            using (var pen = new Pen(border, 1f)) e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };

        var title = new Label
        {
            Text = Program.AppName,
            Font = new Font("Microsoft YaHei UI", 18f, FontStyle.Bold),
            ForeColor = textPrimary,
            AutoSize = true,
            Location = new Point(26, 16)
        };

        var ver = new Label
        {
            Text = "v" + Program.Version,
            Font = new Font("Consolas", 9f, FontStyle.Bold),
            ForeColor = accent,
            AutoSize = true,
            Location = new Point(222, 26)
        };

        var subtitle = new Label
        {
            Text = "在游戏和直播画面上，用击杀播报的方式显示系统正在播放的歌。",
            ForeColor = textSecondary,
            AutoSize = true,
            Location = new Point(28, 54)
        };
        header.Controls.AddRange(new Control[] { title, ver, subtitle });

        var pathLabel = new Label
        {
            Text = "安装目录（可以改成 D 盘等其他位置）",
            ForeColor = textSecondary,
            AutoSize = true,
            Location = new Point(28, 108)
        };

        var pathHost = new Panel
        {
            Location = new Point(28, 132),
            Size = new Size(404, 34),
            BackColor = Color.Transparent,
            Padding = new Padding(10, 7, 10, 6)
        };
        pathHost.Paint += delegate(object s, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = RoundPath(new RectangleF(0.5f, 0.5f, pathHost.Width - 1f, pathHost.Height - 1f), 6f))
            {
                using (var fb = new SolidBrush(surfaceAlt)) e.Graphics.FillPath(fb, p);
                using (var pen = new Pen(border, 1f)) e.Graphics.DrawPath(pen, p);
            }
        };
        _path = new TextBox
        {
            Text = suggestedDir,
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            BackColor = surfaceAlt,
            ForeColor = textPrimary
        };
        pathHost.Controls.Add(_path);

        _browse = new DarkButton("浏览…", false)
        {
            Location = new Point(440, 132),
            Size = new Size(92, 34)
        };
        _browse.Click += delegate { BrowseFolder(); };

        var hint = new Label
        {
            Text = "不支持 Program Files / Windows 等系统目录；请装到用户目录或 D:\\MusicToppin。",
            ForeColor = textMuted,
            AutoSize = true,
            Location = new Point(28, 174)
        };

        _bar = new DarkProgressBar
        {
            Location = new Point(28, 210),
            Width = 504,
            Height = 8,
            Visible = false
        };

        _status = new Label
        {
            Text = "点击「开始安装」，默认装到当前用户目录，不需要管理员权限。",
            ForeColor = textSecondary,
            AutoSize = false,
            Location = new Point(28, 226),
            Width = 504,
            Height = 22
        };

        _run = new CheckBox
        {
            Text = "安装完成后立即启动",
            Checked = true,
            AutoSize = true,
            ForeColor = textPrimary,
            BackColor = Color.Transparent,
            Location = new Point(28, 254),
            Visible = false
        };

        _action = new DarkButton("开始安装", true)
        {
            Location = new Point(404, 282),
            Size = new Size(128, 34)
        };
        _action.Click += delegate { OnAction(); };

        _close = new DarkButton("取消", false)
        {
            Location = new Point(314, 282),
            Size = new Size(80, 34)
        };
        _close.Click += delegate { Close(); };

        Controls.AddRange(new Control[] { pathLabel, pathHost, _browse, hint, _bar, _status, _run, _action, _close, header });

        FormClosing += delegate(object s, FormClosingEventArgs e)
        {
            if (_installing && !_done) e.Cancel = true;
        };
    }

    private void BrowseFolder()
    {
        using (var dialog = new FolderBrowserDialog())
        {
            dialog.Description = "选择 " + Program.AppName + " 的安装位置";
            dialog.ShowNewFolderButton = true;
            try
            {
                var current = _path.Text.Trim();
                if (current.Length > 0)
                {
                    var parent = Path.GetDirectoryName(current);
                    dialog.SelectedPath = Directory.Exists(current) ? current : (parent ?? current);
                }
            }
            catch { }

            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                // 选中的目录下再建一层应用名，避免直接装进用户选中的文件夹根
                _path.Text = Path.Combine(dialog.SelectedPath, Program.AppName);
            }
        }
    }

    private void OnAction()
    {
        if (_done)
        {
            if (_run.Checked) StartApp(_path.Text.Trim());
            Close();
            return;
        }

        string target;
        try
        {
            target = Path.GetFullPath(_path.Text.Trim().TrimEnd('\\'));
        }
        catch (Exception ex)
        {
            ShowDarkMessage("安装路径无效：" + ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string dirError;
        if (!Program.ValidateInstallDir(target, out dirError))
        {
            ShowDarkMessage(dirError, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!Program.IsDirectoryWritable(target))
        {
            var answer = ShowDarkMessage(
                "这个目录需要管理员权限才能写入：\n" + target + "\n\n是否以管理员身份重新运行安装程序？\n（也可以换一个普通目录，例如 D:\\MusicToppin）",
                Program.AppName,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (answer == DialogResult.Yes)
            {
                if (!Program.RelaunchElevated(target))
                {
                    ShowDarkMessage("提权失败，请右键安装包选择「以管理员身份运行」。", Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                Close();
            }
            return;
        }

        _installing = true;
        _path.ReadOnly = true;
        _browse.Enabled = false;
        _action.Enabled = false;
        _close.Enabled = false;
        _bar.Visible = true;
        _bar.Marquee = true;

        var progress = new Progress<string>(text => _status.Text = text);

        var thread = new Thread(() =>
        {
            try
            {
                Program.DoInstall(target, progress);
                Post(Finish);
            }
            catch (Exception ex)
            {
                Post(() =>
                {
                    _installing = false;
                    Program.Fail(ex);
                    _path.ReadOnly = false;
                    _browse.Enabled = true;
                    _action.Enabled = true;
                    _close.Enabled = true;
                    _bar.Visible = false;
                    _status.Text = "安装失败，详情见日志。";
                });
            }
        });
        thread.IsBackground = true;
        thread.Start();
    }

    /// <summary>窗体可能已被关闭，回调前必须确认句柄还在。</summary>
    private void Post(Action action)
    {
        try
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(action);
        }
        catch { }
    }

    private void Finish()
    {
        _done = true;
        _installing = false;
        _bar.Marquee = false;
        _bar.Value = 100;
        _status.Text = "安装完成：" + _path.Text.Trim();
        _run.Visible = true;
        _action.Text = "完成";
        _action.Enabled = true;
        _close.Enabled = true;
        _close.Text = "关闭";
        if (_run.Checked) StartApp(_path.Text.Trim());
    }

    private static void StartApp(string dir)
    {
        try
        {
            var exe = Path.Combine(dir, Program.AppExe);
            if (!File.Exists(exe)) return;
            Process.Start(new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                WorkingDirectory = dir
            });
        }
        catch { }
    }
}
