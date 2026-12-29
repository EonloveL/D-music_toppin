namespace MusicToppin;

/// <summary>下播感谢模式设置窗：自定义画面风格、背景图/静音循环视频、感谢主标题/正文与手动启停（下播状态本身不落盘，重启自动恢复直播）。</summary>
internal sealed class OutroSettingsForm : Form
{
    private readonly Func<bool> _isOutroActive;
    private readonly Action<string, string, string, int> _onSave;
    private readonly Action<bool> _onToggleOutro;
    private readonly Action<bool> _onToggleCurtain;
    private readonly string _initialBgPath;
    private bool _curtainClosed;

    private readonly Label _statusLabel;
    private readonly UiComboBox _styleCombo;
    private readonly UiButton _curtainBtn;
    private readonly TextBox _bgPathBox;
    private readonly PictureBox _previewBox;
    private readonly TextBox _titleBox;
    private readonly TextBox _messageBox;
    private readonly Label _feedbackLabel;
    private readonly UiButton _toggleBtn;
    private Bitmap _previewBmp;
    private readonly List<Font> _ownedFonts = new List<Font>();

    public OutroSettingsForm(
        string bgPath,
        string title,
        string message,
        int outroStyle,
        Func<bool> isOutroActive,
        Action<string, string, string, int> onSave,
        Action<bool> onToggleOutro,
        bool initialCurtainClosed = false,
        Action<bool> onToggleCurtain = null)
    {
        _isOutroActive = isOutroActive;
        _onSave = onSave;
        _onToggleOutro = onToggleOutro;
        _onToggleCurtain = onToggleCurtain;
        _curtainClosed = initialCurtainClosed;
        _initialBgPath = (bgPath ?? "").Trim();

        Text = "下播感谢模式设置";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(660, 580);
        MinimumSize = new Size(632, 560);
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader(
            "下播感谢模式",
            "自定义画面风格、图片/循环视频背景与感谢文字；开启后停接新单，下次启动默认回到直播模式",
            62);

        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 10, 16, 6), BackColor = UiTheme.Bg };
        var card = new UiCard { Dock = DockStyle.Fill, HeaderText = "外观与感谢内容", ShowAccentBar = true };

        _statusLabel = new Label
        {
            Text = "",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(14, 30),
            Size = new Size(520, 20),
            AutoEllipsis = true
        };

        var styleLbl = new Label
        {
            Text = "下播画面风格",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(14, 56),
            Size = new Size(94, 20),
            AutoSize = false
        };

        _styleCombo = new UiComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(112, 55),
            Width = 230
        };
        for (var i = 0; i < OutroPolicy.OutroStyleCount; i++)
        {
            _styleCombo.Items.Add(i + " · " + OutroPolicy.OutroStyleLabel(i));
        }
        _styleCombo.SelectedIndex = OutroPolicy.ClampOutroStyle(outroStyle);
        UiTheme.StyleComboBox(_styleCombo);

        _curtainBtn = UiTheme.MakeButton(_curtainClosed ? "拉开幕布" : "合上幕布", UiButtonKind.Secondary, new Size(104, 28), new Point(350, 54));
        _curtainBtn.Visible = _styleCombo.SelectedIndex == 1;
        _curtainBtn.Click += (_, _) =>
        {
            _curtainClosed = !_curtainClosed;
            _curtainBtn.Text = _curtainClosed ? "拉开幕布" : "合上幕布";
            _onToggleCurtain?.Invoke(_curtainClosed);
            var activeNow = false;
            try { activeNow = _isOutroActive != null && _isOutroActive(); } catch { }
            SetFeedback(_curtainClosed
                ? (activeNow ? "影院幕布已合上（平滑过渡动画）" : "影院幕布已设为合上，开启「复古影院」下播画面后生效")
                : (activeNow ? "影院幕布已拉开" : "影院幕布已设为拉开，开启「复古影院」下播画面后生效"), UiTheme.TextSecondary);
        };
        _styleCombo.SelectedIndexChanged += (_, _) =>
        {
            var isTheater = _styleCombo.SelectedIndex == 1;
            _curtainBtn.Visible = isTheater;
            if (OutroPolicy.ShouldClearCurtainFeedback(isTheater, _feedbackLabel != null ? _feedbackLabel.Text : null))
            {
                SetFeedback("", UiTheme.TextSecondary);
            }
        };

        var bgLbl = new Label
        {
            Text = "背景图片 / 循环视频（图 ≤20MB · 视频 ≤300MB，MP4/M4V/WebM/MOV）",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(14, 88),
            Size = new Size(560, 20),
            AutoSize = false
        };

        var monoFont = new Font("Consolas", 9f);
        _ownedFonts.Add(monoFont);
        _bgPathBox = new TextBox
        {
            ReadOnly = true,
            Text = bgPath ?? "",
            Font = monoFont,
            BorderStyle = BorderStyle.None,
            BackColor = UiTheme.SurfaceAlt,
            ForeColor = UiTheme.TextPrimary
        };
        var bgHost = UiTheme.WrapInput(_bgPathBox, new Point(14, 114), 382, 28);

        var pickBtn = UiTheme.MakeButton("选择文件…", UiButtonKind.Secondary, new Size(92, 28), new Point(404, 114));
        var clearBtn = UiTheme.MakeButton("清除背景", UiButtonKind.Secondary, new Size(88, 28), new Point(504, 114));

        _previewBox = new PictureBox
        {
            Location = new Point(14, 152),
            Size = new Size(192, 108),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = UiTheme.SurfaceAlt,
            BorderStyle = BorderStyle.FixedSingle
        };

        var titleLbl = new Label
        {
            Text = "感谢主标题（最多 80 字）",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(220, 152),
            AutoSize = true
        };
        _titleBox = new TextBox
        {
            Text = string.IsNullOrWhiteSpace(title) ? OutroPolicy.DefaultTitle : title,
            MaxLength = OutroPolicy.MaxTitleLength,
            BorderStyle = BorderStyle.None,
            BackColor = UiTheme.SurfaceAlt,
            ForeColor = UiTheme.TextPrimary
        };
        var titleHost = UiTheme.WrapInput(_titleBox, new Point(220, 174), 372, 28);

        var msgLbl = new Label
        {
            Text = "自定义感谢内容（支持换行，最多 320 字）",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(220, 212),
            AutoSize = true
        };
        _messageBox = new TextBox
        {
            Text = (string.IsNullOrWhiteSpace(message) ? OutroPolicy.DefaultMessage : message).Replace("\n", Environment.NewLine),
            Multiline = true,
            AcceptsReturn = true,
            ScrollBars = ScrollBars.Vertical,
            MaxLength = OutroPolicy.MaxMessageLength,
            BorderStyle = BorderStyle.None,
            BackColor = UiTheme.SurfaceAlt,
            ForeColor = UiTheme.TextPrimary
        };
        var msgHost = UiTheme.WrapInput(_messageBox, new Point(220, 234), 372, 118);

        var tipLbl = new Label
        {
            Text = "不选文件用默认底色\n视频静音循环播放\n重启回直播模式",
            ForeColor = UiTheme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(14, 268),
            Size = new Size(192, 52)
        };

        _feedbackLabel = new Label
        {
            Text = "",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(14, 362),
            Size = new Size(520, 20),
            AutoEllipsis = true
        };

        void ApplyRect(Control c, OutroRect r)
        {
            var b = new Rectangle(r.X, r.Y, r.W, r.H);
            if (c.Bounds != b) c.Bounds = b;
        }

        var layoutGuardBox = new bool[1];
        void LayoutCard()
        {
            if (layoutGuardBox[0]) return;
            var cw = card.ClientSize.Width;
            var ch = card.ClientSize.Height;
            if (cw <= 0 || ch <= 0) return;
            layoutGuardBox[0] = true;
            card.SuspendLayout();
            try
            {
                var l = OutroPolicy.ComputeCardLayout(cw, ch, DeviceDpi, clearBtn.Width, pickBtn.Width);
                ApplyRect(_statusLabel, l.Status);
                ApplyRect(styleLbl, l.StyleLbl);
                ApplyRect(_styleCombo, l.StyleCombo);
                ApplyRect(_curtainBtn, l.CurtainBtn);
                ApplyRect(bgLbl, l.BgLbl);
                ApplyRect(bgHost, l.BgHost);
                ApplyRect(pickBtn, l.PickBtn);
                ApplyRect(clearBtn, l.ClearBtn);
                ApplyRect(_previewBox, l.Preview);
                ApplyRect(tipLbl, l.Tip);
                ApplyRect(titleLbl, l.TitleLbl);
                ApplyRect(titleHost, l.TitleHost);
                ApplyRect(msgLbl, l.MsgLbl);
                ApplyRect(msgHost, l.MsgHost);
                ApplyRect(_feedbackLabel, l.Feedback);
            }
            finally
            {
                card.ResumeLayout(false);
                layoutGuardBox[0] = false;
            }
        }
        card.Resize += (_, _) => LayoutCard();
        card.ClientSizeChanged += (_, _) => LayoutCard();
        card.Layout += (_, _) => LayoutCard();
        SizeChanged += (_, _) => LayoutCard();
        card.HandleCreated += (_, _) => LayoutCard();
        DpiChanged += (_, _) => LayoutCard();
        Shown += (_, _) => LayoutCard();

        pickBtn.Click += (_, _) =>
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = "选择下播感谢背景图片或视频";
                ofd.Filter = "图片或视频 (*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.mp4;*.webm;*.mov;*.m4v)|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.mp4;*.webm;*.mov;*.m4v|图片文件 (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp|视频文件 (*.mp4;*.webm;*.mov;*.m4v)|*.mp4;*.webm;*.mov;*.m4v";
                ofd.CheckFileExists = true;
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    string err;
                    if (!OutroPolicy.ValidateBgFile(ofd.FileName, out err))
                    {
                        SetFeedback(err, UiTheme.Danger);
                        return;
                    }
                    _bgPathBox.Text = ofd.FileName;
                    LoadPreview(ofd.FileName);
                    var fbText = OutroPolicy.IsVideoBg(ofd.FileName)
                        ? "已选循环视频（推荐 H.264 MP4 或 VP9 WebM 编码），请点击「保存设置」应用。"
                        : (string.Equals(OutroPolicy.SafeExtensionOrEmpty(ofd.FileName), ".webp", StringComparison.OrdinalIgnoreCase)
                            ? "已选 WebP 图片（不支持本地缩略预览，OBS 中正常显示），请点击「保存设置」。"
                            : "已选背景图片，请点击「保存设置」应用到叠加层。");
                    SetFeedback(fbText, UiTheme.TextSecondary);
                }
            }
        };

        clearBtn.Click += (_, _) =>
        {
            _bgPathBox.Text = "";
            LoadPreview("");
            SetFeedback("已清除背景文件，点击「保存设置」后回落默认底色。", UiTheme.TextSecondary);
        };

        card.Controls.AddRange(new Control[]
        {
            _statusLabel, styleLbl, _styleCombo, _curtainBtn, bgLbl, bgHost, pickBtn, clearBtn,
            _previewBox, tipLbl, titleLbl, titleHost, msgLbl, msgHost, _feedbackLabel
        });
        body.Controls.Add(card);

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 54, BackColor = UiTheme.Surface, Padding = new Padding(16, 10, 16, 10) };
        bottom.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border, 1f);
            e.Graphics.DrawLine(pen, 0, 0, bottom.Width, 0);
        };

        _toggleBtn = UiTheme.MakeButton("开启下播感谢模式", UiButtonKind.Danger, new Size(156, 32));
        _toggleBtn.Dock = DockStyle.Left;
        _toggleBtn.Click += (_, _) =>
        {
            var cur = _isOutroActive != null && _isOutroActive();
            if (!cur)
            {
                var dr = UiDialog.Show(
                    this,
                    "确定开启下播感谢模式吗？\n\n开启后：\n1. 将立即停止接收新点歌（观众弹幕、SC、手机遥控）；\n2. OBS 浏览器源将切换为下播感谢画面；\n3. 下次启动软件会自动恢复为正常直播模式。",
                    "开启下播感谢模式",
                    MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Warning,
                    defaultCancel: true);
                if (dr != DialogResult.OK) return;
                if (!SaveCore(showSuccess: false)) return;
            }
            _onToggleOutro?.Invoke(!cur);
            RefreshStatus();
        };

        var rightBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        var saveBtn = UiTheme.MakeButton("保存设置", UiButtonKind.Primary, new Size(96, 32));
        saveBtn.Margin = new Padding(0, 0, 8, 0);
        saveBtn.Click += (_, _) => SaveCore(showSuccess: true);
        var closeBtn = UiTheme.MakeButton("关闭", UiButtonKind.Secondary, new Size(80, 32));
        closeBtn.Margin = Padding.Empty;
        closeBtn.Click += (_, _) => Close();
        CancelButton = closeBtn;
        rightBar.Controls.Add(saveBtn);
        rightBar.Controls.Add(closeBtn);

        bottom.Controls.Add(_toggleBtn);
        bottom.Controls.Add(rightBar);

        Controls.Add(body);
        Controls.Add(bottom);
        Controls.Add(header);

        LoadPreview(bgPath);
        RefreshStatus();
        LayoutCard();
    }

    public void SyncStyle(int style)
    {
        if (IsDisposed) return;
        var clamped = OutroPolicy.ClampOutroStyle(style);
        if (_styleCombo.SelectedIndex != clamped) _styleCombo.SelectedIndex = clamped;
        _curtainBtn.Visible = clamped == 1;
    }

    public void SyncCurtain(bool closed)
    {
        if (IsDisposed) return;
        _curtainClosed = closed;
        _curtainBtn.Text = closed ? "拉开幕布" : "合上幕布";
    }

    private bool SaveCore(bool showSuccess)
    {
        var path = (_bgPathBox.Text ?? "").Trim();
        var clearedMissingBg = false;
        string err;
        if (!OutroPolicy.ValidateBgFile(path, out err))
        {
            // 仅当背景路径仍是打开窗口时的原路径且文件已被移动/删除时，自动清掉失效背景后继续保存标题/风格
            if (path.Length > 0 &&
                string.Equals(path, _initialBgPath, StringComparison.OrdinalIgnoreCase) &&
                !File.Exists(path))
            {
                path = "";
                _bgPathBox.Text = "";
                LoadPreview("");
                clearedMissingBg = true;
            }
            else
            {
                SetFeedback(err, UiTheme.Danger);
                return false;
            }
        }
        var title = OutroPolicy.SanitizeTitle(_titleBox.Text);
        var msg = OutroPolicy.SanitizeMessage(_messageBox.Text);
        var style = OutroPolicy.ClampOutroStyle(_styleCombo.SelectedIndex);
        _titleBox.Text = title;
        _messageBox.Text = msg.Replace("\n", Environment.NewLine);
        _onSave?.Invoke(path, title, msg, style);
        if (clearedMissingBg)
            SetFeedback("原背景文件已失效并自动清空，其余设置已保存（当前风格：" + OutroPolicy.OutroStyleLabel(style) + "）", UiTheme.Success);
        else if (showSuccess)
        {
            var tip = OutroPolicy.IsVideoBg(path)
                ? "；若下播未出现视频画面，请将编码转为 H.264 MP4 / VP9 WebM"
                : "";
            SetFeedback("✓ 已保存下播感谢设置（当前风格：" + OutroPolicy.OutroStyleLabel(style) + "）" + tip, UiTheme.Success);
        }
        return true;
    }

    public void RefreshStatus()
    {
        if (IsDisposed) return;
        var active = _isOutroActive != null && _isOutroActive();
        _statusLabel.Text = active
            ? "当前状态：🌙 下播感谢模式中（已停止接新单，重启自动切回直播模式）"
            : "当前状态：正常直播模式（未开启下播感谢）";
        _statusLabel.ForeColor = active ? UiTheme.Warning : UiTheme.Success;
        _toggleBtn.Text = active ? "退出下播感谢模式" : "开启下播感谢模式";
    }

    private void LoadPreview(string path)
    {
        var old = _previewBmp;
        _previewBmp = null;
        _previewBox.Image = null;
        if (old != null) old.Dispose();

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
        if (OutroPolicy.IsVideoBg(path))
        {
            try
            {
                var fi = new FileInfo(path);
                var sizeMb = fi.Length / (1024.0 * 1024.0);
                var vw = Math.Max(64, (int)Math.Round(192.0 * DeviceDpi / 96.0));
                var vh = Math.Max(36, (int)Math.Round(108.0 * DeviceDpi / 96.0));
                var bmp = new Bitmap(vw, vh);
                using (var g = Graphics.FromImage(bmp))
                using (var bg = new System.Drawing.Drawing2D.LinearGradientBrush(
                    new Rectangle(0, 0, vw, vh),
                    Color.FromArgb(24, 34, 62),
                    Color.FromArgb(52, 28, 74),
                    System.Drawing.Drawing2D.LinearGradientMode.ForwardDiagonal))
                using (var circleBrush = new SolidBrush(Color.FromArgb(62, 255, 255, 255)))
                using (var circlePen = new Pen(Color.FromArgb(145, 255, 255, 255), 1.5f))
                using (var triBrush = new SolidBrush(Color.White))
                using (var badgeFont = new Font("Microsoft YaHei UI", 8f, FontStyle.Bold))
                using (var metaFont = new Font("Microsoft YaHei UI", 7.5f))
                using (var whiteBrush = new SolidBrush(Color.FromArgb(240, 245, 255)))
                using (var mutedBrush = new SolidBrush(Color.FromArgb(190, 204, 224)))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.ScaleTransform(vw / 192f, vh / 108f);
                    g.FillRectangle(bg, 0, 0, 192, 108);

                    var cx = 96;
                    var cy = 38;
                    g.FillEllipse(circleBrush, cx - 18, cy - 18, 36, 36);
                    g.DrawEllipse(circlePen, cx - 18, cy - 18, 36, 36);
                    g.FillPolygon(triBrush, new[]
                    {
                        new Point(cx - 5, cy - 8),
                        new Point(cx - 5, cy + 8),
                        new Point(cx + 8, cy)
                    });

                    var sf = new StringFormat
                    {
                        Alignment = StringAlignment.Center,
                        LineAlignment = StringAlignment.Center,
                        Trimming = StringTrimming.EllipsisCharacter,
                        FormatFlags = StringFormatFlags.NoWrap
                    };
                    g.DrawString("循环视频背景", badgeFont, whiteBrush, new RectangleF(6, 61, 180, 16), sf);
                    var info = Path.GetFileName(path) + " · " + sizeMb.ToString("0.#") + " MB";
                    g.DrawString(info, metaFont, mutedBrush, new RectangleF(8, 80, 176, 18), sf);
                    sf.Dispose();
                }
                _previewBmp = bmp;
                _previewBox.Image = _previewBmp;
            }
            catch
            {
                _previewBox.Image = null;
            }
            return;
        }
        try
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var img = Image.FromStream(fs))
            {
                var maxW = Math.Max(64, (int)Math.Round(192.0 * DeviceDpi / 96.0));
                var maxH = Math.Max(36, (int)Math.Round(108.0 * DeviceDpi / 96.0));
                var scale = Math.Min(maxW / (double)Math.Max(1, img.Width), maxH / (double)Math.Max(1, img.Height));
                if (scale > 1) scale = 1;
                var tw = Math.Max(1, (int)Math.Round(img.Width * scale));
                var th = Math.Max(1, (int)Math.Round(img.Height * scale));
                var bmp = new Bitmap(tw, th);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(img, new Rectangle(0, 0, tw, th));
                }
                _previewBmp = bmp;
                _previewBox.Image = _previewBmp;
            }
        }
        catch
        {
            // GDI+ 不支持 WebP（如 .webp 在 OBS Chromium 中可正常显示）或图片解码失败：给出说明占位，绝不显示误导性空框
            var isWebp = string.Equals(OutroPolicy.SafeExtensionOrEmpty(path), ".webp", StringComparison.OrdinalIgnoreCase);
            var pw = Math.Max(64, (int)Math.Round(192.0 * DeviceDpi / 96.0));
            var ph = Math.Max(36, (int)Math.Round(108.0 * DeviceDpi / 96.0));
            _previewBmp = BuildImagePreviewPlaceholder(pw, ph, isWebp ? "WebP 背景" : "图片背景", isWebp ? "不支持本地缩略预览\n在 OBS 中正常显示" : "无法生成本地缩略预览\n保存后在 OBS 中查看");
            _previewBox.Image = _previewBmp;
        }
    }

    private static Bitmap BuildImagePreviewPlaceholder(int bw, int bh, string title, string subtitle)
    {
        var bmp = new Bitmap(bw, bh);
        using (var g = Graphics.FromImage(bmp))
        using (var bg = new System.Drawing.Drawing2D.LinearGradientBrush(
            new Rectangle(0, 0, bw, bh), Color.FromArgb(34, 46, 66), Color.FromArgb(22, 34, 52),
            System.Drawing.Drawing2D.LinearGradientMode.ForwardDiagonal))
        using (var framePen = new Pen(Color.FromArgb(160, 190, 220, 240), 1.6f))
        using (var titleFont = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold))
        using (var subFont = new Font("Microsoft YaHei UI", 7.5f))
        using (var titleBrush = new SolidBrush(Color.FromArgb(240, 248, 255)))
        using (var subBrush = new SolidBrush(Color.FromArgb(195, 212, 232)))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.ScaleTransform(bw / 192f, bh / 108f);
            g.FillRectangle(bg, 0, 0, 192, 108);
            g.DrawRectangle(framePen, 74, 10, 44, 28);
            g.DrawLine(framePen, 78, 32, 89, 22);
            g.DrawLine(framePen, 89, 22, 98, 30);
            g.DrawLine(framePen, 98, 30, 113, 20);

            using (var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter
            })
            {
                g.DrawString(title, titleFont, titleBrush, new RectangleF(6, 42, 180, 20), sf);
                g.DrawString(subtitle, subFont, subBrush, new RectangleF(6, 64, 180, 36), sf);
            }
        }
        return bmp;
    }

    private void SetFeedback(string text, Color color)
    {
        _feedbackLabel.Text = text ?? "";
        _feedbackLabel.ForeColor = color;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (_previewBmp != null) { _previewBmp.Dispose(); _previewBmp = null; }
            foreach (var f in _ownedFonts) { try { f.Dispose(); } catch { } }
            _ownedFonts.Clear();
        }
        base.Dispose(disposing);
    }
}
