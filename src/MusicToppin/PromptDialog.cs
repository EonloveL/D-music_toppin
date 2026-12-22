namespace MusicToppin;

/// <summary>通用单行输入框（点歌测试等场景）。</summary>
internal sealed class PromptDialog : Form
{
    private readonly TextBox _input;
    public string Value { get; private set; }

    public PromptDialog(string title, string hint, string initial = null)
    {
        Text = title + " · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(460, 178);
        TopMost = true;
        UiTheme.ApplyForm(this);

        var label = new Label
        {
            Text = hint,
            ForeColor = UiTheme.TextSecondary,
            AutoSize = false,
            AutoEllipsis = true,
            Location = new Point(22, 22),
            Size = new Size(416, 22)
        };

        _input = new TextBox
        {
            Text = initial ?? "",
            Font = new Font("Microsoft YaHei UI", 9.5f)
        };
        var inputHost = UiTheme.WrapInput(_input, new Point(22, 52), 416, 36);

        var ok = UiTheme.MakeButton("确定", UiButtonKind.Primary, new Size(106, 34), new Point(332, 122));
        ok.Click += (_, _) =>
        {
            Value = _input.Text.Trim();
            DialogResult = DialogResult.OK;
            Close();
        };

        var cancel = UiTheme.MakeButton("取消", UiButtonKind.Secondary, new Size(84, 34), new Point(238, 122));
        cancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        AcceptButton = ok;
        CancelButton = cancel;
        Controls.AddRange(new Control[] { label, inputHost, ok, cancel });
    }
}
