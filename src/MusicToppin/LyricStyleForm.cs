namespace MusicToppin;

/// <summary>歌词样式编辑器：字号 / 宽度 / 圆角 / 动画，改动实时预览，关闭时落盘。</summary>
internal sealed class LyricStyleForm : Form
{
    private readonly UiSlider _font;
    private readonly UiSlider _width;
    private readonly UiSlider _radius;
    private readonly UiComboBox _animation;
    private readonly Label _fontValue;
    private readonly Label _widthValue;
    private readonly Label _radiusValue;
    private readonly Action<int, int, int, int> _preview;

    public LyricStyleForm(int fontScale, int width, int radius, int animation,
        Action<int, int, int, int> preview)
    {
        _preview = preview;

        Text = "歌词样式 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(480, 368);
        TopMost = true;
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader("歌词样式", "浏览器源歌词外观与动效，拖动滑块实时预览", 66);

        var card = new UiCard
        {
            Location = new Point(20, 82),
            Size = new Size(440, 212)
        };

        var fontLabel = MakeLabel("字号缩放", 16, 16);
        _fontValue = MakeValueLabel(326, 14);
        _font = MakeSlider(80, 160, 5, fontScale, 14, 38);

        var widthLabel = MakeLabel("歌词宽度", 16, 74);
        _widthValue = MakeValueLabel(326, 72);
        _width = MakeSlider(240, 1200, 20, width, 14, 96);

        var radiusLabel = MakeLabel("背景圆角", 16, 132);
        _radiusValue = MakeValueLabel(326, 130);
        _radius = MakeSlider(0, 32, 1, radius, 14, 154);

        card.Controls.AddRange(new Control[]
        {
            fontLabel, _fontValue, _font,
            widthLabel, _widthValue, _width,
            radiusLabel, _radiusValue, _radius
        });

        var animLabel = MakeLabel("切换动画", 22, 310);
        _animation = new UiComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(92, 305),
            Width = 160
        };
        _animation.Items.AddRange(new object[] { "无", "淡入", "滚动", "逐字高亮" });
        _animation.SelectedIndex = Math.Max(0, Math.Min(3, animation));
        UiTheme.StyleComboBox(_animation);

        var close = UiTheme.MakeButton("确定", UiButtonKind.Primary, new Size(94, 34), new Point(366, 304));
        close.Click += (_, _) => Close();
        AcceptButton = close;
        CancelButton = close;

        var hint = new Label
        {
            Text = "逐字高亮按行进度推进，滚动为换行上滑淡入",
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Location = new Point(22, 344)
        };

        _font.ValueChanged += (_, _) => { UpdateValues(); FirePreview(); };
        _width.ValueChanged += (_, _) => { UpdateValues(); FirePreview(); };
        _radius.ValueChanged += (_, _) => { UpdateValues(); FirePreview(); };
        _animation.SelectedIndexChanged += (_, _) => FirePreview();

        Controls.AddRange(new Control[]
        {
            card, animLabel, _animation, close, hint, header
        });

        UpdateValues();
    }

    private static Label MakeLabel(string text, int x, int y)
    {
        return new Label
        {
            Text = text,
            ForeColor = UiTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(x, y)
        };
    }

    private static UiSlider MakeSlider(int min, int max, int step, int value, int x, int y)
    {
        return new UiSlider
        {
            Minimum = min,
            Maximum = max,
            SmallChange = step,
            LargeChange = step * 4,
            Value = Math.Max(min, Math.Min(max, value)),
            Location = new Point(x, y),
            Size = new Size(412, 26),
            BackColor = UiTheme.Surface
        };
    }

    private static Label MakeValueLabel(int x, int y)
    {
        return new Label
        {
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleRight,
            Font = new Font("Consolas", 9.5f, FontStyle.Bold),
            ForeColor = UiTheme.AccentTextOnSurface,
            Location = new Point(x, y),
            Size = new Size(96, 20)
        };
    }

    private void UpdateValues()
    {
        _fontValue.Text = _font.Value + "%";
        _widthValue.Text = _width.Value + " px";
        _radiusValue.Text = _radius.Value + " px";
    }

    private void FirePreview()
    {
        if (_preview != null) _preview(_font.Value, _width.Value, _radius.Value, _animation.SelectedIndex);
    }
}
