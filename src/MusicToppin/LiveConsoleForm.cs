using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MusicToppin;

/// <summary>直播点歌台和主程序之间的回调集合。</summary>
internal sealed class LiveConsoleContext
{
    public RequestQueue Queue;
    public Func<NowPlaying> GetNowPlaying;
    public Func<LiveStatusSnapshot> GetLiveSnapshot;
    public Func<int> GetRequestPolicy;
    public Func<int> GetSkipPolicy;

    public Action OnQueueChanged;
    public Action NextSong;
    public Action ReplaySong;
    public Action StopPlay;
    /// <summary>提交本地点歌测试；返回 null 表示已受理，非 null 为错误提示。</summary>
    public Func<string, string> SubmitLocalRequest;
    public Action ConnectRoom;
    public Action ReconnectLive;
    public Action<int> SetRequestPolicy;
    public Action<int> SetSkipPolicy;
}

/// <summary>
/// 双栏深色「直播点歌台」：左栏管当前播放 + 快捷点歌 + 待播队列，
/// 右栏看直播间状态 + 快捷权限 + 实时弹幕流。关闭即销毁，不占后台内存。
/// </summary>
internal sealed class LiveConsoleForm : Form
{
    private const int SB_HORZ = 0;

    [DllImport("user32.dll")]
    private static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

    private readonly LiveConsoleContext _ctx;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly System.Windows.Forms.Timer _feedbackTimer;

    // 左栏控件
    private readonly Label _npTitle;
    private readonly Label _npSub;
    private readonly TextBox _reqInput;
    private readonly Label _reqFeedback;
    private readonly UiListView _list;
    private readonly UiScrollableListView _listHost;
    private readonly Label _queueHint;
    private QueueItem _dragItem;

    // 右栏控件
    private readonly Label _room;
    private readonly Label _live;
    private readonly Label _connection;
    private readonly Label _count;
    private readonly Label _error;
    private readonly Label _request;
    private readonly UiComboBox _requestPolicy;
    private readonly UiComboBox _skipPolicy;
    private readonly ListBox _recent;
    private readonly Panel _queueEmpty;
    private readonly Panel _danmakuEmpty;
    private readonly Label _danmakuEmptyLabel;
    private readonly UiButton _danmakuEmptyBtn;
    private readonly List<Font> _ownedFonts = new List<Font>();
    private int _lastRecentVersion = -1;
    private bool _syncingPolicy;
    private bool _reloading;
    private bool _adjustingColumns;
    private bool _fitPending;
    private bool _runtimeDisposed;
    private bool _timerStarted;
    private bool _recentNeedsBottom;

    public LiveConsoleForm(LiveConsoleContext ctx)
    {
        _ctx = ctx ?? throw new ArgumentNullException(nameof(ctx));

        Text = "直播点歌台 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        // 默认高度收敛到 544（100% 外框约 583px），比 586 更适合 1366×768@125% 笔记本工作区
        ClientSize = new Size(920, 544);
        MinimumSize = new Size(820, 560);
        UiTheme.ApplyForm(this);
        _ownedFonts.Add(Font);

        var header = UiTheme.MakeHeader("直播点歌台", "一站式管理待播队列、实时弹幕、直播间连接与点歌权限", 64);

        var split = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(16, 12, 16, 14),
            BackColor = UiTheme.Bg
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // ---- 左栏 ----
        var left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 8, 0), BackColor = UiTheme.Bg };

        var npCard = new UiCard
        {
            Dock = DockStyle.Top,
            Height = 76,
            HeaderText = "当前播放",
            ShowAccentBar = true
        };
        _npTitle = new Label
        {
            Text = "暂无播放",
            Font = OwnedFont(10f, FontStyle.Bold),
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Left,
            Location = new Point(14, 28),
            Size = new Size(216, 20)
        };
        _npSub = new Label
        {
            Text = "—",
            Font = OwnedFont(8.5f),
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Left,
            Location = new Point(14, 49),
            Size = new Size(216, 18)
        };

        var npActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 204,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 26, 10, 0),
            WrapContents = false,
            BackColor = Color.Transparent
        };
        var stopBtn = UiTheme.MakeButton("停止", UiButtonKind.Danger, new Size(56, 30));
        stopBtn.Margin = new Padding(6, 0, 0, 0);
        stopBtn.Click += (_, _) => _ctx.StopPlay?.Invoke();
        var replayBtn = UiTheme.MakeButton("重播", UiButtonKind.Secondary, new Size(56, 30));
        replayBtn.Margin = new Padding(6, 0, 0, 0);
        replayBtn.Click += (_, _) => _ctx.ReplaySong?.Invoke();
        var nextBtn = UiTheme.MakeButton("切歌", UiButtonKind.Primary, new Size(64, 30));
        nextBtn.Margin = new Padding(0);
        nextBtn.Click += (_, _) => _ctx.NextSong?.Invoke();
        npActions.Controls.AddRange(new Control[] { stopBtn, replayBtn, nextBtn });

        npCard.Controls.AddRange(new Control[] { _npTitle, _npSub, npActions });
        npActions.BringToFront(); // 按钮始终在透明标签之上，可点击
        npCard.Resize += (_, _) => LayoutNpCard(npActions);
        LayoutNpCard(npActions);

        // 快捷点歌栏
        var reqPanel = new Panel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(0, 10, 0, 0), BackColor = UiTheme.Bg };
        _reqInput = new TextBox { Font = OwnedFont(9.2f) };
        var reqInputHost = UiTheme.WrapInput(_reqInput, new Point(0, 10), 344, 32);
        reqInputHost.Anchor = AnchorStyles.Top | AnchorStyles.Left;

        var reqBtn = UiTheme.MakeButton("点歌", UiButtonKind.Primary, new Size(76, 32), new Point(352, 10));
        reqBtn.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        reqBtn.Click += (_, _) => SubmitQuickRequest();
        _reqInput.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                SubmitQuickRequest();
            }
        };

        _reqFeedback = new Label
        {
            Text = "输入歌名 / wy / qq / BV 号，回车即可本地点歌测试（本地测试绕过权限/冷却/上限）",
            ForeColor = UiTheme.TextMuted,
            Font = OwnedFont(8f),
            AutoEllipsis = true,
            Location = new Point(2, 43),
            Size = new Size(426, 15),
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };
        reqPanel.Resize += (_, _) =>
        {
            var rightMargin = Dp(2);
            var btnLeft = Math.Max(0, reqPanel.ClientSize.Width - reqBtn.Width - rightMargin);
            reqBtn.Left = btnLeft;
            reqInputHost.Width = Math.Max(Dp(120), btnLeft - Dp(8));
            _reqFeedback.Width = Math.Max(Dp(100), reqPanel.ClientSize.Width - Dp(4));
        };
        reqPanel.Controls.AddRange(new Control[] { reqInputHost, reqBtn, _reqFeedback });

        // 队列标题与操作行
        _queueHint = new Label
        {
            Text = "待播队列",
            Dock = DockStyle.Top,
            Height = 24,
            ForeColor = UiTheme.TextSecondary,
            Font = OwnedFont(8.8f),
            TextAlign = ContentAlignment.BottomLeft,
            Padding = new Padding(2, 0, 0, 4)
        };

        var queueBar = new Panel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(0, 8, 0, 0), BackColor = UiTheme.Bg };
        var queueBtns = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = UiTheme.Bg };
        queueBtns.Controls.Add(MakeQueueButton("上移", UiButtonKind.Secondary, () => MoveSelected(-1)));
        queueBtns.Controls.Add(MakeQueueButton("下移", UiButtonKind.Secondary, () => MoveSelected(1)));
        queueBtns.Controls.Add(MakeQueueButton("置顶", UiButtonKind.Secondary, () => MoveSelectedTo(0)));
        queueBtns.Controls.Add(MakeQueueButton("移除", UiButtonKind.Danger, RemoveSelected));
        queueBar.Controls.Add(queueBtns);

        _list = new UiListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false,
            AllowDrop = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable
        };
        _list.Columns.Add("#", 34);
        _list.Columns.Add("歌曲", 180); // 弹性列，按客户区宽度收缩/伸展
        _list.Columns.Add("点歌人", 86);
        _list.Columns.Add("平台", 62);
        _list.Columns.Add("置顶", 44);
        UiTheme.StyleListView(_list);
        _list.HandleCreated += (_, _) => QueueFitColumns();
        _list.ClientSizeChanged += (_, _) => QueueFitColumns();
        _list.Resize += (_, _) => QueueFitColumns();
        WireDragDrop();

        _queueEmpty = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Visible = false };
        _queueEmpty.Controls.Add(new Label
        {
            Text = "待播队列为空\n\n观众发「点歌 歌名」自动入队\n也可在上方输入框回车本地点歌",
            ForeColor = UiTheme.TextMuted,
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        });

        _listHost = new UiScrollableListView(_list, _queueEmpty);

        left.Controls.Add(_listHost);
        left.Controls.Add(_queueHint);
        left.Controls.Add(reqPanel);
        left.Controls.Add(npCard);
        left.Controls.Add(queueBar);

        // ---- 右栏 ----
        var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 0, 0), BackColor = UiTheme.Bg };

        var liveCard = new UiCard
        {
            Dock = DockStyle.Top,
            Height = 198,
            HeaderText = "直播间状态",
            ShowAccentBar = true
        };
        _room = AddStatusRow(liveCard, "直播间", 0);
        _live = AddStatusRow(liveCard, "开播状态", 1);
        _connection = AddStatusRow(liveCard, "弹幕连接", 2);
        _count = AddStatusRow(liveCard, "收到弹幕", 3);
        _error = AddStatusRow(liveCard, "最近错误", 4);
        _request = AddStatusRow(liveCard, "最近点歌", 5);

        var connBtn = UiTheme.MakeButton("连接 / 换房…", UiButtonKind.Secondary, new Size(106, 28), new Point(14, 160));
        SetButtonFont(connBtn, 8.5f);
        connBtn.Click += (_, _) => { _ctx.ConnectRoom?.Invoke(); RefreshAll(); };
        var reconnBtn = UiTheme.MakeButton("重新连接", UiButtonKind.Secondary, new Size(90, 28), new Point(128, 160));
        SetButtonFont(reconnBtn, 8.5f);
        reconnBtn.Click += (_, _) => { _ctx.ReconnectLive?.Invoke(); RefreshAll(); };
        liveCard.Controls.AddRange(new Control[] { connBtn, reconnBtn });

        var policyWrap = new Panel { Dock = DockStyle.Top, Height = 96, Padding = new Padding(0, 10, 0, 0), BackColor = UiTheme.Bg };
        var policyCard = new UiCard
        {
            Dock = DockStyle.Fill,
            HeaderText = "快捷权限",
            ShowAccentBar = true
        };

        var reqPolLabel = new Label { Text = "点歌", ForeColor = UiTheme.TextMuted, BackColor = Color.Transparent, Location = new Point(14, 31), Size = new Size(38, 22), TextAlign = ContentAlignment.MiddleLeft };
        _requestPolicy = new UiComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(54, 28), Width = 140 };
        _requestPolicy.Items.AddRange(new object[] { "所有人可点", "灯牌或舰长", "仅舰长", "关闭点歌" });
        UiTheme.StyleComboBox(_requestPolicy);
        _requestPolicy.SelectedIndexChanged += (_, _) =>
        {
            if (_syncingPolicy) return;
            var idx = _requestPolicy.SelectedIndex;
            if (idx >= 0 && idx <= 3) _ctx.SetRequestPolicy?.Invoke(idx);
        };

        var skipPolLabel = new Label { Text = "切歌", ForeColor = UiTheme.TextMuted, BackColor = Color.Transparent, Location = new Point(208, 31), Size = new Size(38, 22), TextAlign = ContentAlignment.MiddleLeft };
        _skipPolicy = new UiComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(248, 28), Width = 140 };
        _skipPolicy.Items.AddRange(new object[] { "所有人可切", "仅点歌人", "仅房管·投票开", "关闭切歌" });
        UiTheme.StyleComboBox(_skipPolicy);
        _skipPolicy.SelectedIndexChanged += (_, _) =>
        {
            if (_syncingPolicy) return;
            var idx = _skipPolicy.SelectedIndex;
            if (idx >= 0 && idx <= 3) _ctx.SetSkipPolicy?.Invoke(idx);
        };

        policyCard.Resize += (_, _) =>
        {
            // 自定义布局常量按 DPI 缩放，避免 125%/150% 下压住标签或间距过小
            var margin = Dp(14);
            var labelW = Dp(38);
            var gap = Dp(14);
            var comboLeft = Dp(54);
            var labelTop = Dp(31);
            var comboTop = Dp(28);
            reqPolLabel.Left = margin; reqPolLabel.Width = labelW; reqPolLabel.Top = labelTop;
            _requestPolicy.Left = comboLeft; _requestPolicy.Top = comboTop;
            var avail = Math.Max(Dp(160), policyCard.ClientSize.Width - comboLeft - gap - labelW - Dp(4) - margin);
            var half = Math.Max(Dp(80), avail / 2);
            _requestPolicy.Width = half;
            skipPolLabel.Left = _requestPolicy.Right + gap; skipPolLabel.Width = labelW; skipPolLabel.Top = labelTop;
            _skipPolicy.Left = skipPolLabel.Right + Dp(4); _skipPolicy.Top = comboTop;
            _skipPolicy.Width = Math.Max(Dp(80), policyCard.ClientSize.Width - _skipPolicy.Left - margin);
        };
        policyCard.Controls.AddRange(new Control[] { reqPolLabel, _requestPolicy, skipPolLabel, _skipPolicy });
        policyWrap.Controls.Add(policyCard);

        var recentHeader = new Label
        {
            Text = "实时弹幕（最新 12 条）",
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = UiTheme.TextSecondary,
            Font = OwnedFont(8.8f),
            TextAlign = ContentAlignment.BottomLeft,
            Padding = new Padding(2, 0, 0, 4)
        };

        _recent = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = OwnedFont(8.5f)
        };
        UiTheme.StyleListBox(_recent, 22);
        _recent.HandleCreated += (_, _) => { if (_recentNeedsBottom) ScrollRecentToBottom(); };
        _recent.Resize += (_, _) => ScrollRecentToBottom();

        _danmakuEmpty = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Visible = true };
        var dmEmptyLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.Transparent
        };
        dmEmptyLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        dmEmptyLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        dmEmptyLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        dmEmptyLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        _danmakuEmptyLabel = new Label
        {
            Text = "暂未收到弹幕\n连接已开播的 B 站直播间后，弹幕会实时显示在这里",
            ForeColor = UiTheme.TextMuted,
            BackColor = Color.Transparent,
            AutoSize = true,
            Anchor = AnchorStyles.None,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(12, 0, 12, 10)
        };
        _danmakuEmptyBtn = UiTheme.MakeButton("连接直播间…", UiButtonKind.Secondary, new Size(112, 30));
        _danmakuEmptyBtn.Anchor = AnchorStyles.None;
        _danmakuEmptyBtn.Click += (_, _) => { _ctx.ConnectRoom?.Invoke(); RefreshAll(); };
        dmEmptyLayout.Controls.Add(_danmakuEmptyLabel, 0, 1);
        dmEmptyLayout.Controls.Add(_danmakuEmptyBtn, 0, 2);
        _danmakuEmpty.Controls.Add(dmEmptyLayout);

        var recentWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(1), BackColor = UiTheme.Border };
        recentWrap.Controls.Add(_danmakuEmpty);
        recentWrap.Controls.Add(_recent);

        right.Controls.Add(recentWrap);
        right.Controls.Add(recentHeader);
        right.Controls.Add(policyWrap);
        right.Controls.Add(liveCard);

        split.Controls.Add(left, 0, 0);
        split.Controls.Add(right, 1, 0);

        Controls.Add(split);
        Controls.Add(header);

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += (_, _) =>
        {
            try { RefreshAll(); }
            catch (Exception ex) { Logger.Write("live console refresh: " + ex.Message); }
        };

        _feedbackTimer = new System.Windows.Forms.Timer { Interval = 1800 };
        _feedbackTimer.Tick += (_, _) =>
        {
            _feedbackTimer.Stop();
            if (!IsDisposed)
            {
                _reqFeedback.Text = "输入歌名 / wy / qq / BV 号，回车即可本地点歌测试（本地测试绕过权限/冷却/上限）";
                _reqFeedback.ForeColor = UiTheme.TextMuted;
            }
        };

        ReloadQueue();
        RefreshAll();
        FitColumns();
    }

    private int Dp(int value) => (int)Math.Round(value * DeviceDpi / 96.0);

    private Font OwnedFont(float size, FontStyle style = FontStyle.Regular)
    {
        var f = new Font("Microsoft YaHei UI", size, style);
        _ownedFonts.Add(f);
        return f;
    }

    private void SetButtonFont(UiButton button, float size, FontStyle style = FontStyle.Regular)
    {
        if (button == null) return;
        var old = button.Font;
        var f = OwnedFont(size, style);
        button.Font = f;
        if (old != null && !ReferenceEquals(old, f) && !ReferenceEquals(old, Font) && !ReferenceEquals(old, Control.DefaultFont))
        {
            try { old.Dispose(); } catch { }
        }
    }

    private void LayoutNpCard(Control actions)
    {
        if (IsDisposed || _npTitle == null || _npSub == null || actions == null) return;
        var w = Math.Max(Dp(70), _npTitle.Parent.ClientSize.Width - _npTitle.Left - actions.Width - Dp(10));
        if (_npTitle.Width != w) _npTitle.Width = w;
        if (_npSub.Width != w) _npSub.Width = w;
    }

    private void QueueFitColumns()
    {
        FitColumns();
        // 纵向滚动条出现/消失会改变客户区宽度；延后一帧再按最终客户区宽度收口，避免刚出现横向滚动条
        if (_fitPending || _list == null || _list.IsDisposed || !_list.IsHandleCreated || !IsHandleCreated) return;
        _fitPending = true;
        try
        {
            BeginInvoke(new Action(() =>
            {
                _fitPending = false;
                if (!IsDisposed) FitColumns();
            }));
        }
        catch
        {
            _fitPending = false;
        }
    }

    private void FitColumns()
    {
        if (_adjustingColumns || _list == null || _list.Columns.Count < 5 || _list.ClientSize.Width <= 0) return;
        _adjustingColumns = true;
        try
        {
            var others = 0;
            for (var i = 0; i < _list.Columns.Count; i++)
            {
                if (i == 1) continue;
                others += _list.Columns[i].Width;
            }
            var songWidth = Math.Max(Dp(72), _list.ClientSize.Width - others);
            if (_list.Columns[1].Width != songWidth)
            {
                _list.BeginUpdate();
                try { _list.Columns[1].Width = songWidth; }
                finally { _list.EndUpdate(); }
            }
            // 从大窗拖小后 ListView 可能残留原生横向滚动条；列宽已收口到客户区时强制隐藏
            if (_list.IsHandleCreated && others + songWidth <= _list.ClientSize.Width + 1)
                ShowScrollBar(_list.Handle, SB_HORZ, false);
        }
        finally
        {
            _adjustingColumns = false;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ScrollRecentToBottom();
        if (!_timerStarted)
        {
            _timerStarted = true;
            _timer.Start();
        }
    }

    private void ScrollRecentToBottom()
    {
        if (_recent == null || _recent.IsDisposed || _recent.Items.Count == 0) return;
        if (!_recent.IsHandleCreated || _recent.ClientSize.Height <= 0) return;
        var itemH = Math.Max(1, _recent.ItemHeight);
        var visibleRows = Math.Max(1, _recent.ClientSize.Height / itemH);
        var top = Math.Max(0, _recent.Items.Count - visibleRows);
        if (_recent.TopIndex != top) _recent.TopIndex = top;
        _recentNeedsBottom = false;
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        // 工作区兜底：高 DPI 小屏下不让标题栏/底部操作栏超出屏幕
        var wa = Screen.FromControl(this).WorkingArea;
        if (Height > wa.Height)
        {
            if (MinimumSize.Height > wa.Height) MinimumSize = new Size(MinimumSize.Width, wa.Height);
            Height = wa.Height;
        }
        if (Width > wa.Width)
        {
            if (MinimumSize.Width > wa.Width) MinimumSize = new Size(wa.Width, MinimumSize.Height);
            Width = wa.Width;
        }
        if (Top < wa.Top) Top = wa.Top;
        if (Bottom > wa.Bottom) Top = Math.Max(wa.Top, wa.Bottom - Height);
        if (Left < wa.Left) Left = wa.Left;
        if (Right > wa.Right) Left = Math.Max(wa.Left, wa.Right - Width);
    }

    private static UiButton MakeQueueButton(string text, UiButtonKind kind, Action click)
    {
        var btn = UiTheme.MakeButton(text, kind, new Size(74, 30));
        btn.Margin = new Padding(0, 0, 8, 0);
        btn.Click += (_, _) => click();
        return btn;
    }

    private Label AddStatusRow(Control parent, string caption, int index)
    {
        var y = 30 + index * 21;
        var label = new Label
        {
            Text = caption,
            Location = new Point(14, y),
            Size = new Size(72, 19),
            Font = OwnedFont(8.5f),
            ForeColor = UiTheme.TextMuted,
            BackColor = Color.Transparent
        };
        var value = new Label
        {
            Text = "—",
            Location = new Point(90, y),
            Size = new Size(96, 19),
            Font = OwnedFont(8.5f),
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };
        parent.Controls.Add(label);
        parent.Controls.Add(value);
        parent.Resize += (_, _) =>
        {
            if (!value.IsDisposed) value.Width = Math.Max(Dp(60), parent.ClientSize.Width - value.Left - Dp(14));
        };
        return value;
    }

    private void SubmitQuickRequest()
    {
        var text = (_reqInput.Text ?? "").Trim();
        if (text.Length == 0) return;
        string error = null;
        try { error = _ctx.SubmitLocalRequest != null ? _ctx.SubmitLocalRequest(text) : "本地点歌未接通"; }
        catch (Exception ex) { error = "提交失败：" + ex.Message; }
        if (error != null)
        {
            _reqFeedback.Text = "✗ " + error;
            _reqFeedback.ForeColor = UiTheme.Danger;
        }
        else
        {
            _reqInput.Clear();
            _reqFeedback.Text = "✓ 已提交点歌：" + text;
            _reqFeedback.ForeColor = UiTheme.Success;
        }
        _feedbackTimer.Stop();
        _feedbackTimer.Start();
    }

    private void WireDragDrop()
    {
        _list.ItemDrag += (_, e) =>
        {
            var dragged = e.Item as ListViewItem;
            if (dragged == null) return;
            _dragItem = dragged.Tag as QueueItem;
            _list.DoDragDrop(dragged, DragDropEffects.Move);
        };
        _list.DragOver += (_, e) =>
        {
            e.Effect = DragDropEffects.Move;
            _list.InsertionMark.Index = DropInsertIndex(ClientY(e));
            _list.InsertionMark.AppearsAfterItem = false;
        };
        _list.DragLeave += (_, _) => { _list.InsertionMark.Index = -1; _dragItem = null; };
        _list.DragDrop += (_, e) =>
        {
            _list.InsertionMark.Index = -1;
            if (_ctx.Queue == null) return;
            var dragged = e.Data.GetData(typeof(ListViewItem)) as ListViewItem;
            var dragItem = _dragItem ?? (dragged != null ? dragged.Tag as QueueItem : null);
            _dragItem = null;
            if (dragItem == null) return;

            var from = -1;
            for (var i = 0; i < _ctx.Queue.Items.Count; i++)
            {
                if (ReferenceEquals(_ctx.Queue.Items[i], dragItem)) { from = i; break; }
            }
            if (from < 0) return;

            var insertBefore = DropInsertIndex(ClientY(e));
            if (insertBefore < 0) insertBefore = _ctx.Queue.Count;
            var to = insertBefore;
            if (to > from) to--;
            if (to < 0) to = 0;
            if (to >= _ctx.Queue.Count) to = _ctx.Queue.Count - 1;
            if (to >= 0 && from != to && _ctx.Queue.Move(from, to))
            {
                ReloadQueue(dragItem);
                _ctx.OnQueueChanged?.Invoke();
            }
        };
    }

    private int ClientY(DragEventArgs e) => _list.PointToClient(new Point(e.X, e.Y)).Y;

    private int DropInsertIndex(int y)
    {
        for (var i = 0; i < _list.Items.Count; i++)
        {
            var bounds = _list.Items[i].Bounds;
            if (y < bounds.Top + bounds.Height / 2) return i;
        }
        return _list.Items.Count;
    }

    private void MoveSelected(int delta)
    {
        if (_ctx.Queue == null || _list.SelectedIndices.Count == 0) return;
        var from = _list.SelectedIndices[0];
        var to = from + delta;
        if (to < 0 || to >= _ctx.Queue.Count) return;
        if (_ctx.Queue.Move(from, to))
        {
            ReloadQueue();
            _ctx.OnQueueChanged?.Invoke();
        }
    }

    private void MoveSelectedTo(int target)
    {
        if (_ctx.Queue == null || _list.SelectedIndices.Count == 0) return;
        var from = _list.SelectedIndices[0];
        if (from == target) return;
        if (_ctx.Queue.Move(from, target))
        {
            ReloadQueue();
            _ctx.OnQueueChanged?.Invoke();
        }
    }

    private void RemoveSelected()
    {
        if (_ctx.Queue == null || _list.SelectedIndices.Count == 0) return;
        var index = _list.SelectedIndices[0];
        if (_ctx.Queue.RemoveAt(index + 1) != null)
        {
            QueueItem next = null;
            if (_ctx.Queue.Count > 0) next = _ctx.Queue.Items[Math.Min(index, _ctx.Queue.Count - 1)];
            ReloadQueue(next);
            _ctx.OnQueueChanged?.Invoke();
        }
    }

    public void ReloadQueue()
    {
        ReloadQueue(null);
    }

    private void ReloadQueue(QueueItem preferred)
    {
        if (IsDisposed || _ctx.Queue == null || _reloading) return;
        _reloading = true;
        try
        {
            // 按 QueueItem 引用保持选中：拖动/上移/下移后仍选中同一首歌，而不是旧索引上的另一首
            var selectedItem = preferred ?? (_list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as QueueItem : null);
            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                var index = 1;
                foreach (var item in _ctx.Queue.Items)
                {
                    var row = new ListViewItem(index.ToString());
                    row.SubItems.Add((item.Pinned ? "📌 " : (item.PriorityTier > 0 ? "⚡ " : "")) + item.DisplayName);
                    row.SubItems.Add(item.Requester ?? "");
                    row.SubItems.Add(item.Platform ?? "");
                    row.SubItems.Add(item.Pinned ? "置顶" : (item.PriorityTier > 0 ? "插队" : ""));
                    if (item.Pinned || item.PriorityTier > 0) row.ForeColor = UiTheme.Warning;
                    row.Tag = item;
                    _list.Items.Add(row);
                    index++;
                }
            }
            finally
            {
                _list.EndUpdate();
            }
            if (selectedItem != null)
            {
                for (var i = 0; i < _list.Items.Count; i++)
                {
                    if (!ReferenceEquals(_list.Items[i].Tag, selectedItem)) continue;
                    _list.SelectedItems.Clear();
                    _list.Items[i].Selected = true;
                    _list.Items[i].EnsureVisible();
                    break;
                }
            }
            _queueHint.Text = _ctx.Queue.Count > 0
                ? "待播队列（" + _ctx.Queue.Count + " 首）· 拖动行可排序"
                : "待播队列（空）· 观众发「点歌 歌名」即可入队";
            _queueEmpty.Visible = _ctx.Queue.Count == 0;
            if (_queueEmpty.Visible) _queueEmpty.BringToFront();
            _listHost?.SyncScrollBar();
            QueueFitColumns();
        }
        finally
        {
            _reloading = false;
        }
    }

    private void RefreshAll()
    {
        if (IsDisposed) return;

        var np = _ctx.GetNowPlaying != null ? _ctx.GetNowPlaying() : NowPlaying.Empty;
        if (np.HasSession && !string.IsNullOrWhiteSpace(np.Title))
        {
            _npTitle.Text = np.Title;
            var sub = string.IsNullOrWhiteSpace(np.Artist) ? "" : np.Artist;
            if (!string.IsNullOrWhiteSpace(np.Requester))
            {
                sub = string.IsNullOrEmpty(sub) ? ("点歌：" + np.Requester) : (sub + " · 点歌：" + np.Requester);
            }
            _npSub.Text = string.IsNullOrEmpty(sub) ? (np.Playing ? "正在播放" : "已暂停") : sub;
        }
        else
        {
            _npTitle.Text = "暂无播放";
            _npSub.Text = "等待播放或弹幕点歌";
        }

        var s = _ctx.GetLiveSnapshot != null ? _ctx.GetLiveSnapshot() : null;
        if (s != null)
        {
            _room.Text = s.RoomId > 0 ? s.RoomId.ToString() : "未连接";
            _room.ForeColor = s.RoomId > 0 ? UiTheme.TextPrimary : UiTheme.TextMuted;

            _live.Text = s.LiveStatus == 1 ? "● 直播中" : (s.LiveStatus == 0 ? "未开播（收不到弹幕）" : "未知");
            _live.ForeColor = s.LiveStatus == 1 ? UiTheme.Success : (s.LiveStatus == 0 ? UiTheme.Warning : UiTheme.TextMuted);

            _connection.Text = s.Connected ? "● 已连接" : (s.Running ? "连接中 / 重连中" : "未连接");
            _connection.ForeColor = s.Connected ? UiTheme.Success : (s.Running ? UiTheme.Warning : UiTheme.TextMuted);

            _count.Text = s.MessageCount + " 条";

            var hasError = !string.IsNullOrWhiteSpace(s.LastError);
            _error.Text = hasError ? s.LastError : "无";
            _error.ForeColor = hasError ? UiTheme.Danger : UiTheme.TextMuted;

            var hasReq = !string.IsNullOrWhiteSpace(s.LastRequestResult);
            _request.Text = hasReq ? s.LastRequestResult : "还没收到点歌";
            _request.ForeColor = hasReq ? UiTheme.TextPrimary : UiTheme.TextMuted;

            if (s.RecentVersion != _lastRecentVersion)
            {
                _lastRecentVersion = s.RecentVersion;
                _recent.BeginUpdate();
                _recent.Items.Clear();
                foreach (var line in s.Recent) _recent.Items.Add(line);
                _recent.EndUpdate();
                _recentNeedsBottom = true;
                // 按整行数滚到底：只显示完整行，避免最后一条半裁切；句柄未创建时等 OnShown 再滚
                ScrollRecentToBottom();
            }
            _danmakuEmpty.Visible = _recent.Items.Count == 0;
            if (_danmakuEmpty.Visible)
            {
                var canConnect = !s.Connected && !s.Running;
                _danmakuEmptyBtn.Visible = canConnect;
                if (canConnect)
                {
                    _danmakuEmptyLabel.Text = "暂未收到弹幕\n连接已开播的 B 站直播间后，弹幕会实时显示在这里";
                }
                else if (s.Running && !s.Connected)
                {
                    _danmakuEmptyLabel.Text = "正在连接弹幕服务器…\n连接成功后会在这里显示实时弹幕";
                }
                else if (s.Connected && s.LiveStatus == 0)
                {
                    _danmakuEmptyLabel.Text = "当前直播间未开播\n未开播时 B 站不会推送弹幕";
                }
                else
                {
                    _danmakuEmptyLabel.Text = "已连接直播间，暂未收到弹幕\n有新弹幕发言时会实时显示在这里";
                }
                _danmakuEmpty.BringToFront();
            }
        }

        var rp = Math.Max(0, Math.Min(3, _ctx.GetRequestPolicy != null ? _ctx.GetRequestPolicy() : 1));
        var sp = Math.Max(0, Math.Min(3, _ctx.GetSkipPolicy != null ? _ctx.GetSkipPolicy() : 1));
        if (_requestPolicy.SelectedIndex != rp || _skipPolicy.SelectedIndex != sp)
        {
            _syncingPolicy = true;
            try
            {
                _requestPolicy.SelectedIndex = rp;
                _skipPolicy.SelectedIndex = sp;
            }
            finally
            {
                _syncingPolicy = false;
            }
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _timer.Stop();
        _feedbackTimer.Stop();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_runtimeDisposed)
        {
            _runtimeDisposed = true;
            try { _timer?.Stop(); _timer?.Dispose(); } catch { }
            try { _feedbackTimer?.Stop(); _feedbackTimer?.Dispose(); } catch { }
        }
        base.Dispose(disposing);
        if (!disposing) return;
        foreach (var f in _ownedFonts)
        {
            try { f.Dispose(); } catch { }
        }
        _ownedFonts.Clear();
    }
}
