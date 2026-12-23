namespace MusicToppin;

using System.Text.RegularExpressions;

/// <summary>发现新版本时的确认窗：版本对比 + 更新说明 + 下载进度。</summary>
internal sealed class UpdateDialog : Form
{
    private readonly UpdateInfo _info;
    private readonly Action _onInstall;
    public Action BeforeInstall;
    private volatile bool _closed;
    private readonly Label _status;
    private readonly UiProgressBar _bar;
    private readonly WebBrowser _notesBrowser;
    private readonly Button _primary;
    private readonly Button _secondary;
    private bool _busy;

    public UpdateDialog(UpdateInfo info, Action onInstall)
    {
        _info = info;
        _onInstall = onInstall;

        Text = "发现新版本 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(540, 360);
        TopMost = true;
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader(
            "发现新版本 " + info.VersionText,
            "当前版本 " + Updater.CurrentVersionText + "  →  新版本 " + info.VersionText,
            68);

        var browserWrap = new Panel
        {
            Location = new Point(20, 82),
            Size = new Size(500, 174),
            Padding = new Padding(1),
            BackColor = UiTheme.Border
        };

        var notesBrowser = new WebBrowser
        {
            Dock = DockStyle.Fill,
            ScrollBarsEnabled = true,
            AllowNavigation = false,
            AllowWebBrowserDrop = false,
            IsWebBrowserContextMenuEnabled = false,
            WebBrowserShortcutsEnabled = false
        };
        notesBrowser.DocumentText = BuildNotesHtml(info.Notes);
        browserWrap.Controls.Add(notesBrowser);
        _notesBrowser = notesBrowser;

        _bar = new UiProgressBar
        {
            Location = new Point(20, 268),
            Size = new Size(500, 10),
            Visible = false
        };

        _status = new Label
        {
            Text = "",
            ForeColor = UiTheme.TextSecondary,
            AutoSize = false,
            Location = new Point(20, 284),
            Size = new Size(500, 20)
        };

        _primary = UiTheme.MakeButton("立即更新", UiButtonKind.Primary, new Size(130, 34), new Point(390, 310));
        _primary.Click += (_, _) => StartInstall();

        _secondary = UiTheme.MakeButton("稍后", UiButtonKind.Secondary, new Size(84, 34), new Point(296, 310));
        _secondary.Click += (_, _) => Close();

        // 不设 AcceptButton：避免阅读更新说明或启动自动更新弹窗抢焦时按 Enter 误触发下载安装并重启
        CancelButton = _secondary;
        Controls.AddRange(new Control[] { browserWrap, _bar, _status, _primary, _secondary, header });

        FormClosing += (_, _) => _closed = true;
    }

    /// <summary>界面主题切换时重绘窗口并重新加载当前主题的更新说明 HTML。</summary>
    public void ApplyUiTheme()
    {
        if (IsDisposed || _notesBrowser == null || _notesBrowser.IsDisposed) return;
        try
        {
            UiTheme.RefreshWindowChrome(this);
            _notesBrowser.DocumentText = BuildNotesHtml(_info.Notes);
        }
        catch { }
        Invalidate(true);
    }

    private void StartInstall()
    {
        if (_busy) return;
        _busy = true;

        _primary.Enabled = false;
        _secondary.Enabled = false;
        _bar.Visible = true;
        _status.Text = "正在下载…";

        // 在 UI 线程构造 Progress，确保 ProgressChanged 回到 UI 线程更新进度条
        var progress = new Progress<int>(percent =>
        {
            Post(() =>
            {
                if (IsDisposed || _bar == null || _bar.IsDisposed) return;
                _bar.Value = Math.Max(0, Math.Min(100, percent));
            });
        });

        var thread = new Thread(() =>
        {
            try
            {
                var path = Updater.Download(_info, progress);

                if (_closed)
                {
                    try { File.Delete(path); } catch { }
                    return;
                }

                Post(() => _status.Text = "正在校验安装包…");

                if (string.IsNullOrWhiteSpace(_info.Sha256))
                {
                    try { File.Delete(path); } catch { }
                    Post(() =>
                    {
                        _busy = false;
                        _bar.Visible = false;
                        _primary.Enabled = true;
                        _secondary.Enabled = true;
                        _status.Text = "更新包没有校验值，已取消自动安装；请到 Releases 手动下载。";
                    });
                    return;
                }

                if (!Updater.VerifySha256(path, _info.Sha256))
                {
                    try { File.Delete(path); } catch { }
                    Post(() =>
                    {
                        _busy = false;
                        _bar.Visible = false;
                        _primary.Enabled = true;
                        _secondary.Enabled = true;
                        _status.Text = "安装包校验失败，已丢弃。请稍后重试或手动下载。";
                    });
                    return;
                }

                Post(() =>
                {
                    _status.Text = "正在安装，程序会自动重启…";
                    _bar.Value = 100;
                });

                if (_closed)
                {
                    try { File.Delete(path); } catch { }
                    return;
                }

                // 先保存点歌队列，安装重启后恢复
                try { if (BeforeInstall != null) BeforeInstall(); } catch (Exception ex) { Logger.Write("update queue save: " + ex.Message); }

                // 交给延迟批处理：等本进程退出 → /S 安装 → 重新拉起
                try
                {
                    Updater.ApplyAndRestart(path);
                }
                catch
                {
                    // 启动安装失败时程序还在跑，清掉快照，避免下次普通重启重复恢复
                    QueuePersistence.Clear();
                    throw;
                }
                Thread.Sleep(300);

                Post(() =>
                {
                    if (_onInstall != null) _onInstall();
                });
            }
            catch (Exception ex)
            {
                Logger.Write("update: " + ex.Message);
                Post(() =>
                {
                    _busy = false;
                    _bar.Visible = false;
                    _primary.Enabled = true;
                    _secondary.Enabled = true;
                    _status.Text = "更新失败：" + ex.Message;
                });
            }
        });

        thread.IsBackground = true;
        thread.Start();
    }

    private void Post(Action action)
    {
        try
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(action);
        }
        catch { }
    }

    /// <summary>把 Markdown 更新说明包进跟随深浅主题的 HTML 页。</summary>
    private static string BuildNotesHtml(string markdown)
    {
        var dark = UiTheme.IsDark;
        var emptyColor = dark ? "#8a94a6" : "#6a7282";
        var body = string.IsNullOrWhiteSpace(markdown)
            ? "<p style=\"color:" + emptyColor + ";\">（此版本没有提供更新说明）</p>"
            : MarkdownToHtml(markdown);
        var css = dark
            ? @"body{margin:0;padding:12px 14px;font-family:'Microsoft YaHei UI',sans-serif;font-size:13px;line-height:1.65;color:#d6dce8;background:#171a23;}
h1{font-size:16px;margin:0 0 10px;color:#f2f5fa;border-bottom:1px solid #2e3544;padding-bottom:6px;}
h2{font-size:14.5px;margin:14px 0 8px;color:#f2f5fa;}
h3{font-size:13.5px;margin:10px 0 6px;color:#e2e8f4;}
p{margin:0 0 8px;}
ul,ol{margin:6px 0 10px 18px;padding:0;}
li{margin:3px 0;}
a{color:#ff6b61;text-decoration:none;}
a:hover{text-decoration:underline;}
code{font-family:Consolas,monospace;background:#242938;color:#f2f5fa;padding:1px 5px;border-radius:3px;font-size:12px;}
pre{background:#1e2230;padding:8px 10px;border-radius:6px;overflow:auto;margin:6px 0;border:1px solid #2e3544;}
pre code{background:transparent;padding:0;}
strong{font-weight:700;color:#ffffff;}
hr{border:0;border-top:1px solid #2e3544;margin:12px 0;}
blockquote{margin:8px 0;padding:8px 12px;border-left:3px solid #ff3b30;background:#1e2230;color:#b0b9ca;border-radius:0 4px 4px 0;}"
            : @"body{margin:0;padding:12px 14px;font-family:'Microsoft YaHei UI',sans-serif;font-size:13px;line-height:1.65;color:#2c3340;background:#ffffff;}
h1{font-size:16px;margin:0 0 10px;color:#161a22;border-bottom:1px solid #d4dae5;padding-bottom:6px;}
h2{font-size:14.5px;margin:14px 0 8px;color:#161a22;}
h3{font-size:13.5px;margin:10px 0 6px;color:#2c3340;}
p{margin:0 0 8px;}
ul,ol{margin:6px 0 10px 18px;padding:0;}
li{margin:3px 0;}
a{color:#d93025;text-decoration:none;}
a:hover{text-decoration:underline;}
code{font-family:Consolas,monospace;background:#eef1f7;color:#161a22;padding:1px 5px;border-radius:3px;font-size:12px;}
pre{background:#f4f6fa;padding:8px 10px;border-radius:6px;overflow:auto;margin:6px 0;border:1px solid #d4dae5;}
pre code{background:transparent;padding:0;}
strong{font-weight:700;color:#161a22;}
hr{border:0;border-top:1px solid #d4dae5;margin:12px 0;}
blockquote{margin:8px 0;padding:8px 12px;border-left:3px solid #ff3b30;background:#f4f6fa;color:#4a5262;border-radius:0 4px 4px 0;}";
        return "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><style>" + css + "</style></head><body>" + body + "</body></html>";
    }

    /// <summary>极简 Markdown → HTML：标题、列表、粗体、斜体、链接、代码块、分隔线。</summary>
    private static string MarkdownToHtml(string md)
    {
        if (string.IsNullOrWhiteSpace(md)) return "";
        // 先转义 HTML 特殊字符，但保留代码块中的原始内容
        var sb = new System.Text.StringBuilder();
        var lines = md.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
        var inCode = false;
        var inList = false;
        var orderedList = false;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var trimmed = line.Trim();
            if (trimmed.StartsWith("```"))
            {
                if (inCode)
                {
                    sb.Append("</code></pre>");
                    inCode = false;
                }
                else
                {
                    sb.Append("<pre><code>");
                    inCode = true;
                }
                continue;
            }
            if (inCode)
            {
                sb.Append(System.Net.WebUtility.HtmlEncode(line)).Append('\n');
                continue;
            }
            // 分隔线
            if (trimmed == "---" || trimmed == "***" || trimmed == "___")
            {
                CloseList(sb, ref inList, orderedList);
                sb.Append("<hr>");
                continue;
            }
            // 标题
            var heading = ParseHeading(trimmed);
            if (heading != null)
            {
                CloseList(sb, ref inList, orderedList);
                sb.Append(heading);
                continue;
            }
            // 列表
            var listItem = ParseListItem(trimmed);
            if (listItem != null)
            {
                var isOrdered = char.IsDigit(trimmed[0]);
                if (!inList || orderedList != isOrdered)
                {
                    CloseList(sb, ref inList, orderedList);
                    sb.Append(isOrdered ? "<ol>" : "<ul>");
                    inList = true;
                    orderedList = isOrdered;
                }
                sb.Append(listItem);
                continue;
            }
            // 引用块
            if (trimmed.StartsWith(">"))
            {
                var quoteText = trimmed.Length > 1 ? trimmed.Substring(1).TrimStart() : "";
                sb.Append("<blockquote>").Append(InlineMarkdownToHtml(System.Net.WebUtility.HtmlEncode(quoteText))).Append("</blockquote>");
                continue;
            }
            // 空行：忽略，用 CSS 控制段落间距
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                continue;
            }
            // 普通段落
            sb.Append("<p>").Append(InlineMarkdownToHtml(System.Net.WebUtility.HtmlEncode(line))).Append("</p>");
        }
        CloseList(sb, ref inList, orderedList);
        return sb.ToString();
    }

    private static string ParseHeading(string line)
    {
        var level = 0;
        while (level < line.Length && line[level] == '#') level++;
        if (level == 0 || level > 3 || level >= line.Length || line[level] != ' ') return null;
        var text = line.Substring(level + 1).Trim();
        var tag = "h" + level;
        return "<" + tag + ">" + InlineMarkdownToHtml(System.Net.WebUtility.HtmlEncode(text)) + "</" + tag + ">";
    }

    private static string ParseListItem(string line)
    {
        var trimmed = line.Trim();
        // 无序列表 - / * / +
        if (trimmed.StartsWith("- ") || trimmed.StartsWith("* ") || trimmed.StartsWith("+ "))
        {
            var text = trimmed.Substring(2).Trim();
            return "<li>" + InlineMarkdownToHtml(System.Net.WebUtility.HtmlEncode(text)) + "</li>";
        }
        // 有序列表 1. / 2. 等
        var dot = trimmed.IndexOf(". ");
        if (dot > 0 && dot < 5)
        {
            var prefix = trimmed.Substring(0, dot);
            if (int.TryParse(prefix, out _))
            {
                var text = trimmed.Substring(dot + 2).Trim();
                return "<li>" + InlineMarkdownToHtml(System.Net.WebUtility.HtmlEncode(text)) + "</li>";
            }
        }
        return null;
    }

    private static void CloseList(System.Text.StringBuilder sb, ref bool inList, bool ordered)
    {
        if (!inList) return;
        sb.Append(ordered ? "</ol>" : "</ul>");
        inList = false;
    }

    private static string InlineMarkdownToHtml(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        // 代码 `code`
        text = Regex.Replace(text, "`([^`]+)`", "<code>$1</code>");
        // 粗体 **text**
        text = Regex.Replace(text, "\\*\\*([^\\*]+)\\*\\*", "<strong>$1</strong>");
        text = Regex.Replace(text, "__([^_]+)__", "<strong>$1</strong>");
        // 斜体 *text*（已在粗体之后，不会误匹配 **）
        text = Regex.Replace(text, "\\*([^\\*]+)\\*", "<em>$1</em>");
        text = Regex.Replace(text, "_([^_]+)_", "<em>$1</em>");
        // 链接 [text](url)：只放行 http/https，并对 URL 做 HTML 编码防注入
        text = Regex.Replace(text, "\\[([^\\]]+)\\]\\(([^\\)]+)\\)", m =>
        {
            var url = m.Groups[2].Value.Trim();
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return m.Groups[1].Value + " (" + url + ")";
            }
            return "<a href=\"" + System.Net.WebUtility.HtmlEncode(url) + "\" target=\"_blank\">" + m.Groups[1].Value + "</a>";
        });
        return text;
    }
}

