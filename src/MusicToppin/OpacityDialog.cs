namespace MusicToppin;

/// <summary>背景透明度调节：滑块 + 实时预览（主窗已经开着，改完立刻能看到）。</summary>
internal sealed class OpacityDialog : Form
{
    private readonly UiSlider _slider;
    private readonly Label _value;
    private readonly Action<int> _preview;
    private readonly Action<int> _commit;

    public OpacityDialog(int current, Action<int> preview, Action<int> commit)
    {
        _preview = preview;
        _commit = commit;

        Text = "背景透明度 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(380, 164);
        TopMost = true;
        UiTheme.ApplyForm(this);

        var title = new Label
        {
            Text = "背景透明度",
            Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold),
            ForeColor = UiTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(22, 18)
        };

        _value = new Label
        {
            Text = Math.Max(10, Math.Min(100, current)) + "%",
            Font = new Font("Consolas", 13f, FontStyle.Bold),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = UiTheme.AccentTextOnSurface,
            Location = new Point(280, 18),
            Size = new Size(78, 24)
        };

        _slider = new UiSlider
        {
            Minimum = 10,
            Maximum = 100,
            SmallChange = 1,
            LargeChange = 10,
            Value = Math.Max(10, Math.Min(100, current)),
            Location = new Point(20, 56),
            Size = new Size(340, 30)
        };

        var hint = new Label
        {
            Text = "数值越小，游戏画面透出越多",
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Location = new Point(22, 96)
        };

        var ok = UiTheme.MakeButton("确定", UiButtonKind.Primary, new Size(92, 32), new Point(266, 118));
        ok.Click += (_, _) => Close();
        AcceptButton = ok;
        CancelButton = ok; // 本窗为「实时预览、关闭即提交」模型：Esc 与点 X/确定一致保存当前值（FormClosed 统一 _commit）

        _slider.ValueChanged += (_, _) =>
        {
            _value.Text = _slider.Value + "%";
            if (_preview != null) _preview(_slider.Value);
        };

        Controls.AddRange(new Control[] { title, _value, _slider, hint, ok });

        // 拖动过程中只改内存里的值（实时预览），关闭时才写注册表，避免每动一格写一次盘
        FormClosed += (_, _) =>
        {
            if (_commit != null) _commit(_slider.Value);
        };
    }
}
