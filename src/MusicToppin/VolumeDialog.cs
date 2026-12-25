namespace MusicToppin;

/// <summary>点歌音量调节：内置播放器的音量，滑块实时预览，确定后落盘。</summary>
internal sealed class VolumeDialog : Form
{
    private readonly UiSlider _slider;
    private readonly Label _value;
    private readonly Action<int> _preview;
    private readonly Action<int> _commit;
    private readonly Action _onCancelUnchanged;
    private readonly int _initialValue;
    private bool _skipCommit;

    public VolumeDialog(int current, Action<int> preview, Action<int> commit, Action onCancelUnchanged = null)
        : this(
            "点歌音量 · Music Toppin",
            "点歌音量",
            "内置播放器的音量；游戏直播建议 40%–70%，0 为静音",
            current,
            100,
            preview,
            commit,
            onResetToFollow: null,
            onCancelUnchanged: onCancelUnchanged)
    {
    }

    public VolumeDialog(
        string caption,
        string titleText,
        string hintText,
        int current,
        int maxPercent,
        Action<int> preview,
        Action<int> commit,
        Action onResetToFollow = null,
        Action onCancelUnchanged = null)
    {
        _preview = preview;
        _commit = commit;
        _onCancelUnchanged = onCancelUnchanged;
        var max = Math.Max(100, maxPercent);
        var initVal = Math.Max(0, Math.Min(max, current));
        _initialValue = initVal;

        Text = caption;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(416, 168);
        TopMost = true;
        UiTheme.ApplyForm(this);

        var title = new Label
        {
            Text = titleText,
            Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold),
            ForeColor = UiTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(22, 18)
        };

        _value = new Label
        {
            Text = initVal + "%",
            Font = new Font("Consolas", 13f, FontStyle.Bold),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = UiTheme.AccentTextOnSurface,
            Location = new Point(304, 18),
            Size = new Size(90, 24)
        };

        _slider = new UiSlider
        {
            Minimum = 0,
            Maximum = max,
            SmallChange = 5,
            LargeChange = max > 100 ? 20 : 10,
            SnapOnDrag = true, // 音量鼠标按 5% 步进，减少拖动中实时 SetVolume 脚本与日志频率
            Value = initVal,
            Location = new Point(20, 56),
            Size = new Size(376, 30)
        };

        var hint = new Label
        {
            Text = hintText,
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Location = new Point(22, 96)
        };

        var ok = UiTheme.MakeButton("确定", UiButtonKind.Primary, new Size(92, 32), new Point(302, 120));
        ok.Click += (_, _) => Close();
        AcceptButton = ok;
        CancelButton = ok; // 本窗为「实时预览、关闭即提交」模型：Esc 与点 X/确定一致保存当前值（FormClosed 统一 _commit）

        _slider.ValueChanged += (_, _) =>
        {
            _value.Text = _slider.Value + "%";
            if (_preview != null) _preview(_slider.Value);
        };

        Controls.AddRange(new Control[] { title, _value, _slider, hint, ok });

        if (onResetToFollow != null)
        {
            var followBtn = UiTheme.MakeButton("跟随点歌音量", UiButtonKind.Secondary, new Size(118, 32), new Point(22, 120));
            followBtn.Click += (_, _) =>
            {
                _skipCommit = true;
                onResetToFollow();
                Close();
            };
            Controls.Add(followBtn);
        }

        // 拖动只改内存（实时听效果），关闭时才写注册表；值未改动（如「跟随点歌音量」直接 Esc/关闭）不提交固定值
        FormClosed += (_, _) =>
        {
            if (_skipCommit) return;
            if (_slider.Value != _initialValue)
            {
                if (_commit != null) _commit(_slider.Value);
            }
            else if (_onCancelUnchanged != null)
            {
                _onCancelUnchanged();
            }
        };
    }
}
