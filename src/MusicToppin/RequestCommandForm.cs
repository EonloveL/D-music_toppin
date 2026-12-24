namespace MusicToppin;

/// <summary>自定义点歌口令与触发词别名设置窗口（单例、深浅主题自适应、仅点歌口令）。</summary>
internal sealed class RequestCommandForm : Form
{
    private readonly Func<RequestCommandConfig> _getCurrent;
    private readonly Action<RequestCommandConfig> _onSaved;
    private readonly TextBox _primaryBox;
    private readonly TextBox _aliasBox;
    private readonly Label _statusLabel;

    public RequestCommandForm(Func<RequestCommandConfig> getCurrent, Action<RequestCommandConfig> onSaved)
    {
        _getCurrent = getCurrent;
        _onSaved = onSaved;

        Text = "点歌口令与别名 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(520, 410);
        MinimumSize = new Size(460, 380);
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader("点歌口令与别名", "仅自定义「点歌」触发词（不影响切歌、撤回与平台前缀）", 62);

        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 8), BackColor = UiTheme.Bg };
        var card = new UiCard { Dock = DockStyle.Fill, HeaderText = "口令配置", ShowAccentBar = true };

        var pLabel = new Label
        {
            Text = "主触发词（留空 = 默认「点歌 / 點歌」，填写后将替换默认主触发词）",
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            Location = new Point(14, 30),
            Size = new Size(456, 20),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        _primaryBox = new TextBox { Font = new Font("Microsoft YaHei UI", 9.5f) };
        var pHost = UiTheme.WrapInput(_primaryBox, new Point(14, 54), 456, 32);
        pHost.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        var aLabel = new Label
        {
            Text = "额外别名（最多 5 个，每行一个，或用逗号/顿号分隔；须带空格或冒号触发）",
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            Location = new Point(14, 98),
            Size = new Size(456, 20),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        _aliasBox = new TextBox
        {
            Font = new Font("Microsoft YaHei UI", 9.5f),
            Multiline = true,
            AcceptsReturn = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = UiTheme.SurfaceAlt,
            ForeColor = UiTheme.TextPrimary
        };
        var aHost = new Panel
        {
            Location = new Point(14, 122),
            Size = new Size(456, 108),
            Padding = new Padding(8),
            BackColor = UiTheme.SurfaceAlt,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
        };
        aHost.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, aHost.Width - 1, aHost.Height - 1);
        };
        _aliasBox.Dock = DockStyle.Fill;
        aHost.Controls.Add(_aliasBox);

        var tip = new Label
        {
            Text = "禁用冲突词：wy / qq / am / local / 本地 / id / bv / b站 / 切歌 / 撤回。\n单字别名（如「点」）仅在后接空格或冒号时生效，避免「点关注 / 点的炸鸡」误触。",
            ForeColor = UiTheme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(14, 238),
            Size = new Size(456, 36),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };

        card.Controls.AddRange(new Control[] { pLabel, pHost, aLabel, aHost, tip });
        body.Controls.Add(card);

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

        Reload();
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
        var rawAliases = RequestCommandConfig.SplitAliasInput(_aliasBox.Text);
        RequestCommandConfig config;
        string error;
        if (!RequestCommandConfig.Validate(_primaryBox.Text, rawAliases, out config, out error))
        {
            _statusLabel.Text = error;
            _statusLabel.ForeColor = UiTheme.Danger;
            return;
        }

        _onSaved?.Invoke(config);
        _statusLabel.Text = "✓ 已保存，生效：" + string.Join("、", config.GetActiveTriggers());
        _statusLabel.ForeColor = UiTheme.Success;
    }
}
