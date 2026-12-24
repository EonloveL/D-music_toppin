namespace MusicToppin;

/// <summary>「直播间状态」窗口用的快照。</summary>
internal sealed class LiveStatusSnapshot
{
    public long RoomId;
    public int LiveStatus = -1;      // 1 直播中 / 0 未开播 / -1 未知
    public bool Connected;
    public bool Running;
    public int MessageCount;
    public DateTime LastMessageUtc;
    public string LastError = "";
    public string LastRequestResult = "";
    public DateTime LastPacketUtc;
    public int PacketCount;
    public int RecentVersion;
    public List<string> Recent = new List<string>();
}

/// <summary>
/// 直播间状态：房间号、开播状态、弹幕连接、收到多少条、最后一条、最近错误、
/// 最近 12 条弹幕原文、最近一次点歌解析结果。
/// 「发点歌没反应」时先看这里：有没有收到弹幕、有没有解析成点歌。
/// </summary>
internal sealed class LiveStatusForm : Form
{
    private readonly Func<LiveStatusSnapshot> _snapshot;
    private readonly Action _reconnect;
    private readonly Action _testPlay;

    private readonly Label _room;
    private readonly Label _live;
    private readonly Label _connection;
    private readonly Label _count;
    private readonly Label _last;
    private readonly Label _error;
    private readonly Label _request;
    private readonly Label _packet;
    private readonly ListBox _recent;

    private int _lastRecentVersion = -1;
    private readonly System.Windows.Forms.Timer _timer;

    public LiveStatusForm(Func<LiveStatusSnapshot> snapshot, Action reconnect, Action testPlay, string sampleRequestText = null)
    {
        if (string.IsNullOrWhiteSpace(sampleRequestText)) sampleRequestText = "点歌 起风了";
        _snapshot = snapshot;
        _reconnect = reconnect;
        _testPlay = testPlay;

        Text = "直播间状态 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        ClientSize = new Size(580, 560);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader("直播间状态", "实时诊断弹幕连接、收包与最近点歌解析", 66);

        var statusCard = new UiCard
        {
            Location = new Point(20, 80),
            Size = new Size(540, 238)
        };

        _room = AddRow(statusCard, "直播间", 0);
        _live = AddRow(statusCard, "开播状态", 1);
        _connection = AddRow(statusCard, "弹幕连接", 2);
        _count = AddRow(statusCard, "收到弹幕", 3);
        _last = AddRow(statusCard, "最后一条", 4);
        _error = AddRow(statusCard, "最近错误", 5);
        _request = AddRow(statusCard, "最近点歌", 6);
        _packet = AddRow(statusCard, "最后收包", 7);

        var recentLabel = new Label
        {
            Text = "最近弹幕（最新 12 条，含没解析成点歌的）",
            Location = new Point(22, 328),
            Size = new Size(480, 20),
            ForeColor = UiTheme.TextSecondary
        };

        _recent = new ListBox
        {
            Location = new Point(20, 350),
            Size = new Size(540, 122),
            Font = new Font("Microsoft YaHei UI", 8.5f)
        };
        UiTheme.StyleListBox(_recent, 22);

        var hint = new Label
        {
            Text = "没收到弹幕 → 看「开播状态」和「弹幕连接」；收到了但没入队 → 看「最近点歌」的解析结果。\n" +
                   "「测试点歌」会在本地模拟发一条「" + sampleRequestText + "」，用来单独验证播放链路。",
            Location = new Point(22, 478),
            Size = new Size(536, 34),
            ForeColor = UiTheme.TextMuted
        };

        var test = UiTheme.MakeButton("测试点歌", UiButtonKind.Primary, new Size(100, 32), new Point(244, 518));
        test.Click += (_, _) => _testPlay();

        var reconnectButton = UiTheme.MakeButton("重新连接", UiButtonKind.Secondary, new Size(100, 32), new Point(352, 518));
        reconnectButton.Click += (_, _) => _reconnect();

        var close = UiTheme.MakeButton("关闭", UiButtonKind.Secondary, new Size(96, 32), new Point(460, 518));
        close.DialogResult = DialogResult.Cancel;

        AcceptButton = test;
        CancelButton = close;
        Controls.AddRange(new Control[] { statusCard, recentLabel, _recent, hint, test, reconnectButton, close, header });

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += (_, _) => RefreshStatus();
        _timer.Start();
        RefreshStatus();
    }

    private static Label AddRow(Control parent, string caption, int index)
    {
        var y = 14 + index * 27;

        var label = new Label
        {
            Text = caption,
            Location = new Point(16, y),
            Size = new Size(86, 22),
            ForeColor = UiTheme.TextMuted,
            BackColor = Color.Transparent
        };

        var value = new Label
        {
            Text = "—",
            Location = new Point(108, y),
            Size = new Size(416, 22),
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            AutoEllipsis = true
        };

        parent.Controls.Add(label);
        parent.Controls.Add(value);
        return value;
    }

    private void RefreshStatus()
    {
        var s = _snapshot();

        _room.Text = s.RoomId > 0 ? s.RoomId.ToString() : "未连接";
        _room.ForeColor = s.RoomId > 0 ? UiTheme.TextPrimary : UiTheme.TextMuted;

        _live.Text = s.LiveStatus == 1 ? "● 直播中" : s.LiveStatus == 0 ? "未开播（收不到弹幕）" : "未知";
        _live.ForeColor = s.LiveStatus == 1 ? UiTheme.Success : (s.LiveStatus == 0 ? UiTheme.Warning : UiTheme.TextMuted);

        _connection.Text = s.Connected ? "● 已连接" : (s.Running ? "连接中 / 重连中" : "未连接");
        _connection.ForeColor = s.Connected ? UiTheme.Success : (s.Running ? UiTheme.Warning : UiTheme.TextMuted);

        _count.Text = s.MessageCount + " 条";

        if (s.LastMessageUtc == DateTime.MinValue)
        {
            _last.Text = "还没收到过";
            _last.ForeColor = UiTheme.TextMuted;
        }
        else
        {
            var seconds = Math.Max(0, (int)(DateTime.UtcNow - s.LastMessageUtc).TotalSeconds);
            _last.Text = s.LastMessageUtc.ToLocalTime().ToString("HH:mm:ss") + "（" + seconds + " 秒前）";
            _last.ForeColor = UiTheme.TextPrimary;
        }

        var hasError = !string.IsNullOrWhiteSpace(s.LastError);
        _error.Text = hasError ? s.LastError : "无";
        _error.ForeColor = hasError ? UiTheme.Danger : UiTheme.TextMuted;

        var hasReq = !string.IsNullOrWhiteSpace(s.LastRequestResult);
        _request.Text = hasReq ? s.LastRequestResult : "还没收到点歌";
        _request.ForeColor = hasReq ? UiTheme.TextPrimary : UiTheme.TextMuted;

        if (s.LastPacketUtc == DateTime.MinValue)
        {
            _packet.Text = "还没收到过";
            _packet.ForeColor = UiTheme.TextMuted;
        }
        else
        {
            var age = Math.Max(0, (int)(DateTime.UtcNow - s.LastPacketUtc).TotalSeconds);
            _packet.Text = s.LastPacketUtc.ToLocalTime().ToString("HH:mm:ss") + "（" + age + " 秒前）· 共 " + s.PacketCount + " 个包";
            _packet.ForeColor = UiTheme.TextSecondary;
        }

        // 最近弹幕：只在变化时重建，避免每秒闪
        if (s.RecentVersion != _lastRecentVersion)
        {
            _lastRecentVersion = s.RecentVersion;
            _recent.BeginUpdate();
            _recent.Items.Clear();
            foreach (var line in s.Recent) _recent.Items.Add(line);
            if (_recent.Items.Count > 0) _recent.TopIndex = _recent.Items.Count - 1;
            _recent.EndUpdate();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();
        base.OnFormClosing(e);
    }
}
