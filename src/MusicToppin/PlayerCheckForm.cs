namespace MusicToppin;

/// <summary>
/// 「播放器检查」对话框：列出网易云 / QQ 音乐的
/// 已安装 / 运行中 / 登录状态，可「再次检查」，也能直接启动没开的客户端。
/// </summary>
internal sealed class PlayerCheckForm : Form
{
    private const int Rows = 2;

    private bool _refreshing;
    private readonly System.Windows.Forms.Timer _delay = new System.Windows.Forms.Timer { Interval = 3000 };
    private readonly Label[] _names = new Label[Rows];
    private readonly Label[] _status = new Label[Rows];
    private readonly UiButton[] _start = new UiButton[Rows];
    private List<ClientStatus> _clients = new List<ClientStatus>();

    public PlayerCheckForm()
    {
        Text = "播放器检查 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        ClientSize = new Size(572, 314);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader("播放器检查", "检测网易云音乐 / QQ 音乐客户端安装与登录状态", 66);

        for (var i = 0; i < Rows; i++)
        {
            var y = 82 + i * 82;
            var index = i;

            var card = new UiCard
            {
                Location = new Point(20, y),
                Size = new Size(532, 72)
            };

            _names[i] = new Label
            {
                Location = new Point(16, 12),
                Size = new Size(200, 20),
                Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent
            };

            _status[i] = new Label
            {
                Location = new Point(16, 34),
                Size = new Size(406, 32),
                ForeColor = UiTheme.TextSecondary,
                BackColor = Color.Transparent,
                AutoEllipsis = true // 超长昵称显示省略号，不硬切半字也不越过右侧按钮
            };

            _start[i] = UiTheme.MakeButton("启动", UiButtonKind.Secondary, new Size(84, 30), new Point(432, 21));
            _start[i].Enabled = false;
            _start[i].Click += (_, _) => Launch(index);

            card.Controls.Add(_names[i]);
            card.Controls.Add(_status[i]);
            card.Controls.Add(_start[i]);
            Controls.Add(card);
        }

        var hint = new Label
        {
            Text = "登录请在各客户端里完成（扫码/账号登录）；状态每次打开或点「再次检查」都会重测。",
            Location = new Point(22, 248),
            Size = new Size(528, 18),
            ForeColor = UiTheme.TextMuted
        };

        var refresh = UiTheme.MakeButton("再次检查", UiButtonKind.Primary, new Size(98, 32), new Point(348, 272));
        refresh.Click += (_, _) => RefreshStatus();

        var close = UiTheme.MakeButton("关闭", UiButtonKind.Secondary, new Size(96, 32), new Point(456, 272));
        close.DialogResult = DialogResult.Cancel;

        AcceptButton = refresh;
        CancelButton = close;
        Controls.AddRange(new Control[] { hint, refresh, close, header });

        _delay.Tick += (_, _) =>
        {
            _delay.Stop();
            RefreshStatus();
        };

        RefreshStatus();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _delay.Stop();
        _delay.Dispose();
        base.OnFormClosing(e);
    }

    private async void RefreshStatus()
    {
        if (_refreshing || IsDisposed) return;
        _refreshing = true;

        try
        {
            // 读 cookie 库/联网检查会慢，别卡住 UI 线程
            var clients = await Task.Run(() => SourceCheck.CheckAll());
            if (IsDisposed) return;

            _clients = clients;

            for (var i = 0; i < Rows && i < _clients.Count; i++)
            {
                var client = _clients[i];
                _names[i].Text = client.Name;
                _status[i].Text = SourceCheck.StateText(client) + " · 登录：" + client.LoginText;
                var loggedIn = client.LoginText != null && client.LoginText.StartsWith("已登录", StringComparison.Ordinal);
                _status[i].ForeColor = loggedIn ? UiTheme.Success : (client.Installed ? UiTheme.TextSecondary : UiTheme.TextMuted);
                _start[i].Enabled = client.Installed && !client.Running && !string.IsNullOrEmpty(client.ExePath);
            }
        }
        catch (Exception ex)
        {
            Logger.Write("playercheck: " + ex.Message);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void Launch(int index)
    {
        if (index < 0 || index >= _clients.Count) return;

        var client = _clients[index];
        if (string.IsNullOrEmpty(client.ExePath)) return;

        try
        {
            Process.Start(client.ExePath);
            Logger.Write("playercheck: started " + client.ExePath);
        }
        catch (Exception ex)
        {
            Logger.Write("playercheck start: " + ex.Message);
            MessageBox.Show(this, "启动失败：" + ex.Message, "Music Toppin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // 客户端启动要几秒，稍等再刷新一次状态
        _delay.Stop();
        _delay.Start();
    }
}
