namespace MusicToppin;

/// <summary>下播感谢模式设置窗：自定义画面风格、背景图/静音循环视频、感谢主标题/正文与手动启停（下播状态本身不落盘，重启自动恢复直播）。</summary>
internal sealed class OutroSettingsForm : Form
{
    private readonly Func<bool> _isOutroActive;
    private readonly Action<string, string, string, int> _onSave;
    private readonly Action<bool> _onToggleOutro;

    private readonly Label _statusLabel;
    private readonly UiComboBox _styleCombo;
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
        Action<bool> onToggleOutro)
    {
        _isOutroActive = isOutroActive;
        _onSave = onSave;
        _onToggleOutro = onToggleOutro;

        Text = "下播感谢模式设置";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(640, 560);
        MinimumSize = new Size(580, 520);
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
            Location = new Point(14, 60),
            AutoSize = true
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

        var bgLbl = new Label
        {
            Text = "背景图片或循环视频（支持图片与 MP4/WebM/MOV 静音循环，建议 16:9）",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(14, 92),
            AutoSize = true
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
            Text = "不选文件时使用默认底色；\n视频默认静音循环播放，\n支持 5 套风格实时切换。\n下次启动默认回到直播模式。",
            ForeColor = UiTheme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(14, 270),
            Size = new Size(196, 86)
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

        void LayoutCard()
        {
            var cw = card.ClientSize.Width;
            var ch = card.ClientSize.Height;
            if (cw <= 0 || ch <= 0) return;
            _statusLabel.Width = Math.Max(120, cw - 28);
            clearBtn.Left = cw - 14 - clearBtn.Width;
            pickBtn.Left = clearBtn.Left - 8 - pickBtn.Width;
            bgHost.Width = Math.Max(140, pickBtn.Left - 14 - 8);
            var rightW = Math.Max(180, cw - 14 - 220);
            titleHost.Width = rightW;
            msgHost.Width = rightW;
            msgHost.Height = Math.Max(80, ch - 234 - 38);
            _feedbackLabel.Top = ch - 26;
            _feedbackLabel.Width = Math.Max(120, cw - 28);
        }
        card.Resize += (_, _) => LayoutCard();
        card.HandleCreated += (_, _) => LayoutCard();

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
                    SetFeedback(
                        OutroPolicy.IsVideoBg(ofd.FileName)
                            ? "已选循环视频，请点击「保存设置」应用到叠加层。"
                            : "已选背景图片，请点击「保存设置」应用到叠加层。",
                        UiTheme.TextSecondary);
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
            _statusLabel, styleLbl, _styleCombo, bgLbl, bgHost, pickBtn, clearBtn,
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
    }

    public void SyncStyle(int style)
    {
        if (IsDisposed) return;
        var clamped = OutroPolicy.ClampOutroStyle(style);
        if (_styleCombo.SelectedIndex != clamped) _styleCombo.SelectedIndex = clamped;
    }

    private bool SaveCore(bool showSuccess)
    {
        var path = (_bgPathBox.Text ?? "").Trim();
        string err;
        if (!OutroPolicy.ValidateBgFile(path, out err))
        {
            SetFeedback(err, UiTheme.Danger);
            return false;
        }
        var title = OutroPolicy.SanitizeTitle(_titleBox.Text);
        var msg = OutroPolicy.SanitizeMessage(_messageBox.Text);
        var style = OutroPolicy.ClampOutroStyle(_styleCombo.SelectedIndex);
        _titleBox.Text = title;
        _messageBox.Text = msg.Replace("\n", Environment.NewLine);
        _onSave?.Invoke(path, title, msg, style);
        if (showSuccess) SetFeedback("✓ 已保存下播感谢设置（当前风格：" + OutroPolicy.OutroStyleLabel(style) + "）", UiTheme.Success);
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
                var bmp = new Bitmap(192, 108);
                using (var g = Graphics.FromImage(bmp))
                using (var bg = new System.Drawing.Drawing2D.LinearGradientBrush(
                    new Rectangle(0, 0, 192, 108),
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
                _previewBmp = new Bitmap(img);
                _previewBox.Image = _previewBmp;
            }
        }
        catch
        {
            _previewBox.Image = null;
        }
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
