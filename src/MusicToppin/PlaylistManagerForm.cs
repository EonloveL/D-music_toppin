namespace MusicToppin;

/// <summary>多歌单合并 / 随机播放 / 定时换歌单管理窗口（单例、深浅主题自适应、零常驻 Timer）。</summary>
internal sealed class PlaylistManagerForm : Form
{
    private readonly MultiPlaylistConfig _working;
    private readonly Func<string> _getActiveStatus;
    private readonly Action<MultiPlaylistConfig> _onSave;

    private readonly UiComboBox _platformCombo;
    private readonly TextBox _inputBox;
    private readonly UiListView _list;
    private readonly UiScrollableListView _listHost;
    private readonly Panel _emptyState;
    private readonly UiComboBox _modeCombo;
    private readonly CheckBox _scheduleCheck;
    private readonly TextBox[] _timeBoxes = new TextBox[MultiPlaylistConfig.MaxScheduleRules];
    private readonly UiComboBox[] _targetCombos = new UiComboBox[MultiPlaylistConfig.MaxScheduleRules];
    private readonly Label _statusLabel;
    private readonly UiCard _cfgCard;
    private readonly List<Font> _ownedFonts = new List<Font>();
    private bool _adjustingCols;

    public PlaylistManagerForm(
        MultiPlaylistConfig current,
        Func<string> getActiveStatus,
        Action<MultiPlaylistConfig> onSave)
    {
        _working = (current ?? new MultiPlaylistConfig()).Clone();
        _getActiveStatus = getActiveStatus;
        _onSave = onSave;

        Text = "多歌单与轮播设置 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(780, 640);
        MinimumSize = new Size(740, 604);
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader("多歌单与轮播设置", "支持最多 10 个网易云/QQ 歌单混排、随机不短重复与最多 4 条定时换歌单（惰性生效）", 62);

        // 添加栏
        var addWrap = new Panel { Dock = DockStyle.Top, Height = 82, Padding = new Padding(16, 10, 16, 4), BackColor = UiTheme.Bg };
        var addCard = new UiCard { Dock = DockStyle.Fill, HeaderText = "添加歌单（自动识别链接平台）", ShowAccentBar = true };
        _platformCombo = new UiComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(14, 30), Width = 104 };
        _platformCombo.Items.AddRange(new object[] { "网易云", "QQ音乐" });
        _platformCombo.SelectedIndex = 0;
        UiTheme.StyleComboBox(_platformCombo);

        _inputBox = new TextBox { Font = OwnedFont(9f) };
        var inputHost = UiTheme.WrapInput(_inputBox, new Point(126, 28), 470, 30);
        var addBtn = UiTheme.MakeButton("添加歌单", UiButtonKind.Primary, new Size(100, 30), new Point(606, 28));
        addBtn.Click += async (_, _) => await AddPlaylistAsync();

        addCard.Resize += (_, _) =>
        {
            addBtn.Left = addCard.ClientSize.Width - 14 - addBtn.Width;
            inputHost.Width = Math.Max(140, addBtn.Left - inputHost.Left - 8);
        };
        addCard.Controls.AddRange(new Control[] { _platformCombo, inputHost, addBtn });
        addWrap.Controls.Add(addCard);

        // 列表区
        _list = new UiListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false,
            HeaderStyle = ColumnHeaderStyle.Nonclickable
        };
        _list.Columns.Add("#", 42);
        _list.Columns.Add("平台", 84);
        _list.Columns.Add("歌单名 / ID", 400);
        _list.Columns.Add("歌单 ID", 140);
        UiTheme.StyleListView(_list);
        _list.HandleCreated += (_, _) => FitColumns();
        _list.ClientSizeChanged += (_, _) => FitColumns();

        _emptyState = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Visible = false };
        _emptyState.Controls.Add(new Label
        {
            Text = "尚未添加默认歌单\n\n粘贴网易云或 QQ 音乐歌单链接/数字 ID 后点击「添加歌单」",
            ForeColor = UiTheme.TextMuted,
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        });
        _listHost = new UiScrollableListView(_list, _emptyState);

        var opBar = new Panel { Dock = DockStyle.Right, Width = 112, Padding = new Padding(8, 0, 0, 0), BackColor = UiTheme.Bg };
        var upBtn = UiTheme.MakeButton("上移", UiButtonKind.Secondary, new Size(96, 30), new Point(8, 0));
        var downBtn = UiTheme.MakeButton("下移", UiButtonKind.Secondary, new Size(96, 30), new Point(8, 36));
        var delBtn = UiTheme.MakeButton("移除", UiButtonKind.Danger, new Size(96, 30), new Point(8, 72));
        var clrBtn = UiTheme.MakeButton("清空列表", UiButtonKind.Danger, new Size(96, 30), new Point(8, 108));
        upBtn.Click += (_, _) => MoveSelected(-1);
        downBtn.Click += (_, _) => MoveSelected(1);
        delBtn.Click += (_, _) => RemoveSelected();
        clrBtn.Click += (_, _) => ClearAll();
        opBar.Controls.AddRange(new Control[] { upBtn, downBtn, delBtn, clrBtn });

        var listWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 4, 16, 6), BackColor = UiTheme.Bg };
        listWrap.Controls.Add(_listHost);
        listWrap.Controls.Add(opBar);

        // 轮播与定时区
        var cfgWrap = new Panel { Dock = DockStyle.Bottom, Height = 214, Padding = new Padding(16, 4, 16, 8), BackColor = UiTheme.Bg };
        var cfgCard = new UiCard { Dock = DockStyle.Fill, HeaderText = "轮播模式与定时换歌单", ShowAccentBar = true };
        var cfgCardRef = cfgCard;

        var modeLbl = new Label { Text = "轮播模式", ForeColor = UiTheme.TextPrimary, BackColor = Color.Transparent, AutoSize = true, Location = new Point(14, 34) };
        _modeCombo = new UiComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(84, 30), Width = 228 };
        _modeCombo.Items.AddRange(new object[] { "顺序播放（跨歌单循环）", "随机播放（洗牌不短重复）", "时间权重随机（越久越易抽中）" });
        _modeCombo.SelectedIndex = Math.Max(0, Math.Min(2, (int)_working.PlayMode));
        UiTheme.StyleComboBox(_modeCombo);

        _scheduleCheck = new CheckBox
        {
            Text = "定时换歌单（切下一首时判定，默认关）",
            Checked = _working.ScheduleEnabled,
            AutoSize = true,
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            Location = new Point(324, 33)
        };
        cfgCard.Controls.AddRange(new Control[] { modeLbl, _modeCombo, _scheduleCheck });

        for (var i = 0; i < MultiPlaylistConfig.MaxScheduleRules; i++)
        {
            var y = 66 + i * 32;
            var rowLbl = new Label { Text = "时段 " + (i + 1) + "  开始", ForeColor = UiTheme.TextSecondary, BackColor = Color.Transparent, AutoSize = true, Location = new Point(14, y + 6) };
            var tb = new TextBox { Font = OwnedFont(9.5f, "Consolas") };
            var thost = UiTheme.WrapInput(tb, new Point(108, y), 76, 26);
            var toLbl = new Label { Text = "→ 目标", ForeColor = UiTheme.TextSecondary, BackColor = Color.Transparent, AutoSize = true, Location = new Point(194, y + 6) };
            var combo = new UiComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(252, y), Width = 340 };
            UiTheme.StyleComboBox(combo);
            _timeBoxes[i] = tb;
            _targetCombos[i] = combo;
            cfgCard.Controls.AddRange(new Control[] { rowLbl, thost, toLbl, combo });
        }

        cfgWrap.Controls.Add(cfgCard);
        _cfgCard = cfgCard;
        cfgCard.Resize += (_, _) => LayoutCfgCard();

        // 底栏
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
        var closeBtn = UiTheme.MakeButton("关闭", UiButtonKind.Secondary, new Size(76, 30));
        closeBtn.Dock = DockStyle.Right;
        closeBtn.Click += (_, _) => Close();
        CancelButton = closeBtn;
        var gap = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
        var saveBtn = UiTheme.MakeButton("保存设置", UiButtonKind.Primary, new Size(92, 30));
        saveBtn.Dock = DockStyle.Right;
        saveBtn.Click += (_, _) => Save();
        bottom.Controls.Add(_statusLabel);
        bottom.Controls.Add(saveBtn);
        bottom.Controls.Add(gap);
        bottom.Controls.Add(closeBtn);

        Controls.Add(listWrap);
        Controls.Add(cfgWrap);
        Controls.Add(addWrap);
        Controls.Add(bottom);
        Controls.Add(header);

        ReloadList();
        RebuildTargetCombos();
        LoadScheduleInputs();
        LayoutCfgCard();
    }

    private Font OwnedFont(float size, string family = "Microsoft YaHei UI")
    {
        var f = new Font(family, size);
        _ownedFonts.Add(f);
        return f;
    }

    /// <summary>按 cfgCard 实际客户区宽度收口定时区控件，避免最小窗口下复选框/目标下拉被裁切（F-M4）。</summary>
    private void LayoutCfgCard()
    {
        if (_cfgCard == null || _cfgCard.IsDisposed) return;
        var w = _cfgCard.ClientSize.Width;
        if (w <= 0) return;
        if (_scheduleCheck != null && _modeCombo != null)
        {
            _scheduleCheck.Location = new Point(Math.Min(_modeCombo.Right + 20, Math.Max(0, w - _scheduleCheck.Width - 12)), 33);
        }
        var comboW = Math.Max(160, w - 252 - 14);
        for (var i = 0; i < _targetCombos.Length; i++)
        {
            if (_targetCombos[i] != null) _targetCombos[i].Width = comboW;
        }
    }

    /// <summary>托盘菜单切换轮播模式时同步已打开的设置窗，避免窗口保存把菜单选择覆盖回去（F-M5）。</summary>
    public void SyncPlayMode(PlaylistPlayMode mode)
    {
        _working.PlayMode = mode;
        var idx = Math.Max(0, Math.Min(2, (int)mode));
        if (_modeCombo.SelectedIndex != idx) _modeCombo.SelectedIndex = idx;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        foreach (var f in _ownedFonts)
        {
            try { f.Dispose(); } catch { }
        }
        _ownedFonts.Clear();
    }

    private sealed class TargetOption
    {
        public string Key = "";
        public string Label = "";
        public override string ToString() => Label;
    }

    private void FitColumns()
    {
        if (_adjustingCols || _list.Columns.Count < 4 || _list.ClientSize.Width <= 0) return;
        _adjustingCols = true;
        try
        {
            var fixedW = _list.Columns[0].Width + _list.Columns[1].Width + _list.Columns[3].Width;
            _list.Columns[2].Width = Math.Max(140, _list.ClientSize.Width - fixedW);
            // 改列宽后系统可能重新露出原生横向滚动条，立即再次隐藏（与队列/黑名单同一收口）
            _list.HideNativeScrollBars();
        }
        finally { _adjustingCols = false; }
    }

    private async Task AddPlaylistAsync()
    {
        var preferred = _platformCombo.SelectedIndex == 1 ? PlaylistSource.QQMusic : PlaylistSource.Netease;
        PlaylistSource source;
        string id, err;
        if (!MultiPlaylistConfig.ParsePlaylistInput(_inputBox.Text, preferred, out source, out id, out err))
        {
            SetStatus(err, UiTheme.Danger);
            return;
        }
        if (!_working.TryAddPlaylist(source, id, "", out err))
        {
            SetStatus(err, UiTheme.Warning);
            return;
        }
        _inputBox.Text = "";
        ReloadList();
        RebuildTargetCombos();
        var selectedIdx = _list.SelectedIndices.Count > 0 ? _list.SelectedIndices[0] : -1;
        SetStatus("已添加 " + (source == PlaylistSource.QQMusic ? "QQ音乐" : "网易云") + " 歌单 " + id + "，正在后台读取名称…（点击「保存设置」生效）", UiTheme.TextSecondary);

        var entry = _working.Playlists.FirstOrDefault(p => p.Source == source && p.Id == id);
        try
        {
            var data = await Task.Run(() => DefaultPlaylist.Load(source, id));
            if (IsDisposed || entry == null) return;
            if (data != null && !string.IsNullOrWhiteSpace(data.Name))
            {
                entry.Name = data.Name.Trim();
                ReloadList(selectedIdx, updateStatus: false);
                RebuildTargetCombos();
                SetStatus("✓ 已获取歌单名：" + entry.Name + "（" + data.Tracks.Count + " 首）· 点击「保存设置」生效", UiTheme.Success);
            }
            else
            {
                SetStatus("歌单名获取失败，已按 ID 加入（点击「保存设置」生效），轮播时自动重试", UiTheme.Warning);
            }
        }
        catch
        {
            if (!IsDisposed) SetStatus("歌单名获取失败，已按 ID 加入（点击「保存设置」生效），轮播时自动重试", UiTheme.Warning);
        }
    }

    private void MoveSelected(int delta)
    {
        if (_list.SelectedIndices.Count == 0) return;
        var idx = _list.SelectedIndices[0];
        var next = idx + delta;
        if (next < 0 || next >= _working.Playlists.Count) return;
        _working.Move(idx, next);
        ReloadList(next);
        RebuildTargetCombos();
    }

    private void RemoveSelected()
    {
        if (_list.SelectedIndices.Count == 0) return;
        var idx = _list.SelectedIndices[0];
        if (!_working.RemoveAt(idx)) return;
        ReloadList(Math.Min(idx, _working.Playlists.Count - 1));
        RebuildTargetCombos();
        SetStatus("已移除歌单（点击「保存设置」生效）", UiTheme.TextSecondary);
    }

    private void ClearAll()
    {
        if (_working.Playlists.Count == 0) return;
        var answer = UiDialog.Show(this, "确定清空全部默认歌单吗？", "清空歌单列表",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, defaultCancel: true);
        if (answer != DialogResult.Yes) return;
        _working.ClearPlaylists();
        ReloadList();
        RebuildTargetCombos();
        SetStatus("已清空列表（点击「保存设置」生效）", UiTheme.Warning);
    }

    private void ReloadList(int selectIdx = -1, bool updateStatus = true)
    {
        _list.BeginUpdate();
        try
        {
            _list.Items.Clear();
            for (var i = 0; i < _working.Playlists.Count; i++)
            {
                var p = _working.Playlists[i];
                var row = new ListViewItem((i + 1).ToString());
                row.SubItems.Add(p.PlatformLabel);
                row.SubItems.Add(p.DisplayName);
                row.SubItems.Add(p.Id);
                _list.Items.Add(row);
            }
            if (selectIdx >= 0 && selectIdx < _list.Items.Count)
                _list.Items[selectIdx].Selected = true;
        }
        finally { _list.EndUpdate(); }

        _emptyState.Visible = _working.Playlists.Count == 0;
        if (_emptyState.Visible) _emptyState.BringToFront();
        FitColumns();
        _listHost?.SyncScrollBar();

        if (!updateStatus) return;
        var st = _getActiveStatus != null ? _getActiveStatus() : "";
        if (!string.IsNullOrEmpty(st)) SetStatus(st, UiTheme.TextSecondary);
    }

    private void RebuildTargetCombos()
    {
        var prevKeys = new string[_targetCombos.Length];
        for (var i = 0; i < _targetCombos.Length; i++)
        {
            var opt = _targetCombos[i].SelectedItem as TargetOption;
            prevKeys[i] = opt != null ? opt.Key : MultiPlaylistConfig.AllTargetKey;
        }

        for (var i = 0; i < _targetCombos.Length; i++)
        {
            var combo = _targetCombos[i];
            combo.Items.Clear();
            combo.Items.Add(new TargetOption { Key = MultiPlaylistConfig.AllTargetKey, Label = "整个歌单列表" });
            foreach (var p in _working.Playlists)
                combo.Items.Add(new TargetOption { Key = p.Key, Label = p.PlatformLabel + " · " + p.DisplayName });

            var sel = 0;
            for (var j = 0; j < combo.Items.Count; j++)
            {
                var o = combo.Items[j] as TargetOption;
                if (o != null && string.Equals(o.Key, prevKeys[i], StringComparison.Ordinal)) { sel = j; break; }
            }
            combo.SelectedIndex = sel;
        }
    }

    private void LoadScheduleInputs()
    {
        for (var i = 0; i < MultiPlaylistConfig.MaxScheduleRules; i++)
        {
            if (i < _working.ScheduleRules.Count)
            {
                var r = _working.ScheduleRules[i];
                _timeBoxes[i].Text = r.TimeText;
                var combo = _targetCombos[i];
                var found = 0;
                for (var j = 0; j < combo.Items.Count; j++)
                {
                    var o = combo.Items[j] as TargetOption;
                    if (o != null && string.Equals(o.Key, r.TargetKey, StringComparison.Ordinal)) { found = j; break; }
                }
                combo.SelectedIndex = found;
            }
            else
            {
                _timeBoxes[i].Text = "";
                _targetCombos[i].SelectedIndex = 0;
            }
        }
    }

    private void Save()
    {
        var rules = new List<PlaylistScheduleRule>();
        for (var i = 0; i < MultiPlaylistConfig.MaxScheduleRules; i++)
        {
            var raw = (_timeBoxes[i].Text ?? "").Trim();
            if (raw.Length == 0) continue;
            int min;
            if (!MultiPlaylistConfig.TryParseTime(raw, out min))
            {
                SetStatus("时段 " + (i + 1) + " 时间格式无效，请使用 24 小时制 HH:mm（例如 09:00）。", UiTheme.Danger);
                return;
            }
            var opt = _targetCombos[i].SelectedItem as TargetOption;
            rules.Add(new PlaylistScheduleRule
            {
                StartMinutes = min,
                TargetKey = opt != null ? opt.Key : MultiPlaylistConfig.AllTargetKey
            });
        }

        string err;
        if (!_working.TrySetScheduleRules(rules, out err))
        {
            SetStatus(err, UiTheme.Danger);
            return;
        }

        _working.PlayMode = (PlaylistPlayMode)Math.Max(0, Math.Min(2, _modeCombo.SelectedIndex));
        _working.ScheduleEnabled = _scheduleCheck.Checked;
        _onSave?.Invoke(_working.Clone());
        var modeLabel = _working.PlayMode == PlaylistPlayMode.TimeWeightedRandom ? "时间权重随机"
            : (_working.PlayMode == PlaylistPlayMode.Shuffle ? "随机洗牌" : "顺序播放");
        SetStatus("✓ 已保存（" + _working.Playlists.Count + " 个歌单 · " + modeLabel + "）", UiTheme.Success);
    }

    private void SetStatus(string text, Color color)
    {
        _statusLabel.Text = text ?? "";
        _statusLabel.ForeColor = color;
    }
}
