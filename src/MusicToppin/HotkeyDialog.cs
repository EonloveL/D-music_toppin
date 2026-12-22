namespace MusicToppin;

/// <summary>锁定/解锁快捷键设置：按下即录制，至少需要一个修饰键。</summary>
internal sealed class HotkeyDialog : Form
{
    private readonly Label _value;
    private readonly UiButton _ok;
    private readonly Label _hint;

    private uint _modifiers;
    private Keys _key = Keys.None;

    /// <summary>确定后的组合（例如 "Ctrl+Alt+F9"）；取消时为 null；禁用时为空字符串。</summary>
    public string Result { get; private set; }

    public HotkeyDialog(string current)
    {
        Text = "锁定快捷键 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(430, 224);
        TopMost = true;
        KeyPreview = true;
        UiTheme.ApplyForm(this);

        var title = new Label
        {
            Text = "按下你想用的快捷键",
            Font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold),
            ForeColor = UiTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(22, 18)
        };

        var currentLabel = new Label
        {
            Text = string.IsNullOrEmpty(current) ? "当前：自动选择" : "当前：" + current,
            ForeColor = UiTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(23, 50)
        };

        var keyCard = new UiCard
        {
            Location = new Point(22, 78),
            Size = new Size(386, 56),
            BackColor = UiTheme.SurfaceAlt
        };

        _value = new Label
        {
            Text = "等待按键…",
            Font = new Font("Consolas", 15f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill
        };
        keyCard.Controls.Add(_value);

        _hint = new Label
        {
            Text = "需要至少一个 Ctrl / Alt / Shift；Esc 取消",
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Location = new Point(22, 144)
        };

        _ok = UiTheme.MakeButton("确定", UiButtonKind.Primary, new Size(106, 34), new Point(302, 174));
        _ok.Enabled = false;
        _ok.Click += (_, _) => Accept();

        var clear = UiTheme.MakeButton("不用快捷键", UiButtonKind.Secondary, new Size(108, 34), new Point(184, 174));
        clear.Click += (_, _) =>
        {
            Result = "";
            DialogResult = DialogResult.OK;
            Close();
        };

        var cancel = UiTheme.MakeButton("取消", UiButtonKind.Secondary, new Size(74, 34), new Point(100, 174));
        cancel.Click += (_, _) =>
        {
            Result = null;
            DialogResult = DialogResult.Cancel;
            Close();
        };

        Controls.AddRange(new Control[] { title, currentLabel, keyCard, _hint, cancel, clear, _ok });

        KeyDown += OnCaptureKeyDown;
    }

    private void OnCaptureKeyDown(object sender, KeyEventArgs e)
    {
        // 单独的修饰键不算，等主键
        if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.Menu ||
            e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin)
        {
            return;
        }

        if (e.KeyCode == Keys.Escape)
        {
            Result = null;
            DialogResult = DialogResult.Cancel;
            Close();
            return;
        }

        uint modifiers = 0;
        var parts = new List<string>();
        if ((e.Modifiers & Keys.Control) != 0) { modifiers |= 0x0002; parts.Add("Ctrl"); }
        if ((e.Modifiers & Keys.Alt) != 0) { modifiers |= 0x0001; parts.Add("Alt"); }
        if ((e.Modifiers & Keys.Shift) != 0) { modifiers |= 0x0004; parts.Add("Shift"); }

        if (modifiers == 0)
        {
            _value.Text = "需要加一个修饰键";
            _value.ForeColor = UiTheme.Danger;
            _ok.Enabled = false;
            _modifiers = 0;
            _key = Keys.None;
            e.SuppressKeyPress = true;
            return;
        }

        _modifiers = modifiers;
        _key = e.KeyCode;

        parts.Add(e.KeyCode.ToString());
        _value.Text = string.Join(" + ", parts);
        _value.ForeColor = UiTheme.AccentTextOnSurface;
        _ok.Enabled = true;
        e.SuppressKeyPress = true;
    }

    private void Accept()
    {
        if (_modifiers == 0 || _key == Keys.None) return;
        Result = _value.Text.Replace(" + ", "+");
        DialogResult = DialogResult.OK;
        Close();
    }
}
