namespace MusicToppin;

/// <summary>歌词样式编辑器：字号 / 宽度 / 圆角 / 动画，改动实时预览，关闭时落盘。</summary>
internal sealed class LyricStyleForm : Form
{
    private readonly TrackBar _font;
    private readonly TrackBar _width;
    private readonly TrackBar _radius;
    private readonly ComboBox _animation;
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
        ClientSize = new Size(470, 348);
        BackColor = Color.FromArgb(250, 250, 252);
        Font = new Font("Microsoft YaHei UI", 9f);
        TopMost = true;

        var title = new Label
        {
            Text = "歌词样式（浏览器源歌词）",
            Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold),
            ForeColor = Color.FromArgb(22, 24, 30),
            AutoSize = true,
            Location = new Point(20, 16)
        };

        _font = MakeSlider(80, 160, 5, fontScale, 20, 64);
        _fontValue = MakeValueLabel(336, 68);
        var fontLabel = MakeLabel("字号", 20, 42);

        _width = MakeSlider(240, 1200, 20, width, 20, 132);
        _widthValue = MakeValueLabel(336, 136);
        var widthLabel = MakeLabel("宽度", 20, 110);

        _radius = MakeSlider(0, 32, 1, radius, 20, 200);
        _radiusValue = MakeValueLabel(336, 204);
        var radiusLabel = MakeLabel("圆角", 20, 178);

        var animLabel = MakeLabel("动画", 20, 246);
        _animation = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(86, 242),
            Width = 160
        };
        _animation.Items.AddRange(new object[] { "无", "淡入", "滚动", "逐字高亮" });
        _animation.SelectedIndex = Math.Max(0, Math.Min(3, animation));

        var hint = new Label
        {
            Text = "字号/宽度/圆角影响浏览器源歌词；逐字为按行进度高亮，滚动为换行上滑淡入",
            ForeColor = Color.FromArgb(140, 146, 158),
            AutoSize = false,
            Location = new Point(22, 286),
            Size = new Size(426, 20)
        };

        var close = new Button
        {
            Text = "确定",
            Location = new Point(360, 306),
            Size = new Size(90, 30),
            BackColor = Color.FromArgb(22, 24, 30),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        close.FlatAppearance.BorderSize = 0;
        close.Click += (_, _) => Close();

        _font.ValueChanged += (_, _) => { UpdateValues(); FirePreview(); };
        _width.ValueChanged += (_, _) => { UpdateValues(); FirePreview(); };
        _radius.ValueChanged += (_, _) => { UpdateValues(); FirePreview(); };
        _animation.SelectedIndexChanged += (_, _) => FirePreview();

        Controls.AddRange(new Control[]
        {
            title, fontLabel, _font, _fontValue, widthLabel, _width, _widthValue,
            radiusLabel, _radius, _radiusValue, animLabel, _animation, hint, close
        });

        UpdateValues();
    }

    private static Label MakeLabel(string text, int x, int y)
    {
        return new Label
        {
            Text = text,
            ForeColor = Color.FromArgb(60, 66, 78),
            AutoSize = true,
            Location = new Point(x, y)
        };
    }

    private static TrackBar MakeSlider(int min, int max, int step, int value, int x, int y)
    {
        return new TrackBar
        {
            Minimum = min,
            Maximum = max,
            SmallChange = step,
            LargeChange = step * 4,
            TickFrequency = Math.Max(1, (max - min) / 8),
            Value = Math.Max(min, Math.Min(max, value)),
            Location = new Point(x - 4, y),
            Width = 316
        };
    }

    private static Label MakeValueLabel(int x, int y)
    {
        return new Label
        {
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Color.FromArgb(60, 66, 78),
            Location = new Point(x, y),
            Size = new Size(110, 24)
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

    public int FontScale { get { return _font.Value; } }
    public int LyricWidth { get { return _width.Value; } }
    public int Radius { get { return _radius.Value; } }
    public int Animation { get { return Math.Max(0, _animation.SelectedIndex); } }
}
