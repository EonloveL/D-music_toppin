namespace MusicToppin;

/// <summary>自定义点歌口令与触发词别名设置窗口（单例、深浅主题自适应、仅点歌口令）。</summary>
internal sealed class RequestCommandForm : Form
{
    private readonly Func<RequestCommandConfig> _getCurrent;
    private readonly Func<RequestCommandConfig, bool> _onSaveTry;
    private readonly TextBox _primaryBox;
    private readonly TextBox _aliasBox;
    private readonly Label _statusLabel;
    private readonly Label _tipLabel;
    private readonly UiCard _card;
    private readonly Panel _aHost;
    private readonly List<Font> _ownedFonts = new List<Font>();

    public RequestCommandForm(Func<RequestCommandConfig> getCurrent, Func<RequestCommandConfig, bool> onSaveTry)
    {
        _getCurrent = getCurrent;
        _onSaveTry = onSaveTry;

        Text = "点歌口令与别名 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(560, 450);
        MinimumSize = new Size(520, 420);
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader("点歌口令与别名", "仅自定义「点歌」触发词（弹幕与 SC 均生效，不影响切歌/撤回）", 62);

        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 10, 14, 8), BackColor = UiTheme.Bg };
        _card = new UiCard { Dock = DockStyle.Fill, HeaderText = "口令配置", ShowAccentBar = true };

        var pLabel = new Label
        {
            Name = "pLabel",
            Text = "主触发词（留空 = 默认「点歌 / 點歌」，填写后替换默认）",
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Left,
            AutoEllipsis = true
        };
        _primaryBox = new TextBox { Font = OwnedFont(9.5f) };
        var pHost = UiTheme.WrapInput(_primaryBox, new Point(0, 0), 100, 32);
        pHost.Name = "pHost";
        pHost.Anchor = AnchorStyles.Top | AnchorStyles.Left;

        var aLabel = new Label
        {
            Name = "aLabel",
            Text = "额外别名（最多 5 个，每行一个或逗号/顿号分隔）",
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Left,
            AutoEllipsis = true
        };
        _aliasBox = new TextBox
        {
            Font = OwnedFont(9.5f),
            Multiline = true,
            AcceptsReturn = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = UiTheme.SurfaceAlt,
            ForeColor = UiTheme.TextPrimary
        };
        _aHost = new Panel
        {
            Name = "aHost",
            Padding = new Padding(8),
            BackColor = UiTheme.SurfaceAlt,
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };
        _aHost.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _aHost.Width - 1, _aHost.Height - 1);
        };
        _aliasBox.Dock = DockStyle.Fill;
        _aHost.Controls.Add(_aliasBox);

        _tipLabel = new Label
        {
            Name = "tip",
            Font = OwnedFont(8.5f),
            Text = "禁用：平台前缀(wy/qq/am等)、切歌/撤回及同义词、sp/spotify、|和逗号\n后接空格/冒号/逗号触发（紧贴平台前缀或 BV 也可），防单字误触",
            ForeColor = UiTheme.TextMuted,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };

        // 所有子控件只设 Top|Left 锚点，位置统一由 LayoutCardContent 按 card.ClientSize 计算，
        // 杜绝「先加子控件后拉伸父卡片」造成 WinForms Anchor 偏移累积（E-B1）
        _card.SuspendLayout();
        _card.Controls.AddRange(new Control[] { pLabel, pHost, aLabel, _aHost, _tipLabel });
        _card.ResumeLayout(false);
        _card.Resize += (_, _) => LayoutCardContent();

        body.Controls.Add(_card);

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 50, BackColor = UiTheme.Surface, Padding = new Padding(16, 9, 16, 9) };
        bottom.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border, 1f);
            e.Graphics.DrawLine(pen, 0, 0, bottom.Width, 0);
        };

        _statusLabel = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };

        var resetBtn = UiTheme.MakeButton("恢复默认", UiButtonKind.Secondary, new Size(84, 30));
        resetBtn.Dock = DockStyle.Right;
        resetBtn.Click += (_, _) =>
        {
            _primaryBox.Text = "";
            _aliasBox.Text = "";
            _statusLabel.Text = "已填入默认配置，点击「保存」生效";
            _statusLabel.ForeColor = UiTheme.TextSecondary;
        };

        var gap1 = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
        var closeBtn = UiTheme.MakeButton("关闭", UiButtonKind.Secondary, new Size(72, 30));
        closeBtn.Dock = DockStyle.Right;
        closeBtn.Click += (_, _) => Close();
        CancelButton = closeBtn;

        var gap2 = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
        var saveBtn = UiTheme.MakeButton("保存", UiButtonKind.Primary, new Size(76, 30));
        saveBtn.Dock = DockStyle.Right;
        saveBtn.Click += (_, _) => Save();

        bottom.Controls.Add(_statusLabel);
        bottom.Controls.Add(saveBtn);
        bottom.Controls.Add(gap2);
        bottom.Controls.Add(resetBtn);
        bottom.Controls.Add(gap1);
        bottom.Controls.Add(closeBtn);

        Controls.Add(body);
        Controls.Add(bottom);
        Controls.Add(header);

        LayoutCardContent();
        Reload();
    }

    private Font OwnedFont(float size)
    {
        var f = new Font("Microsoft YaHei UI", size);
        _ownedFonts.Add(f);
        return f;
    }

    private void LayoutCardContent()
    {
        if (_card == null || _card.IsDisposed) return;
        var clientW = _card.ClientSize.Width;
        var clientH = _card.ClientSize.Height;
        if (clientW <= 0 || clientH <= 0) return;

        var w = Math.Max(200, clientW - 24);
        Control pLabel = null, pHost = null, aLabel = null;
        foreach (Control c in _card.Controls)
        {
            if (c.Name == "pLabel") pLabel = c;
            else if (c.Name == "pHost") pHost = c;
            else if (c.Name == "aLabel") aLabel = c;
        }
        if (pLabel != null) pLabel.Bounds = new Rectangle(12, 30, w, 20);
        if (pHost != null) pHost.Bounds = new Rectangle(12, 54, w, 32);
        if (aLabel != null) aLabel.Bounds = new Rectangle(12, 94, w, 20);

        var aH = Math.Max(48, clientH - 174);
        _aHost.Bounds = new Rectangle(12, 118, w, aH);
        var tipY = 118 + aH + 8;
        _tipLabel.Bounds = new Rectangle(12, tipY, w, 38);
    }

    public void Reload()
    {
        var cur = _getCurrent != null ? _getCurrent() : RequestCommandConfig.Default;
        if (cur == null) cur = RequestCommandConfig.Default;
        _primaryBox.Text = cur.PrimaryTrigger;
        _aliasBox.Text = string.Join(Environment.NewLine, cur.Aliases);
        _statusLabel.Text = "当前生效：" + string.Join("、", cur.GetActiveTriggers());
        _statusLabel.ForeColor = UiTheme.TextSecondary;
    }

    private void Save()
    {
        var rawAliases = RequestCommandConfig.SplitUserAliasInput(_aliasBox.Text);
        RequestCommandConfig config;
        string error;
        if (!RequestCommandConfig.Validate(_primaryBox.Text, rawAliases, out config, out error))
        {
            _statusLabel.Text = error;
            _statusLabel.ForeColor = UiTheme.Danger;
            return;
        }

        var saved = _onSaveTry != null && _onSaveTry(config);
        if (saved)
        {
            _statusLabel.Text = "✓ 已保存，生效：" + string.Join("、", config.GetActiveTriggers());
            _statusLabel.ForeColor = UiTheme.Success;
        }
        else
        {
            _statusLabel.Text = "保存失败：未写入配置目录，已保留旧设置";
            _statusLabel.ForeColor = UiTheme.Danger;
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        foreach (var f in _ownedFonts)
        {
            try { f.Dispose(); } catch { }
        }
        _ownedFonts.Clear();
    }
}
