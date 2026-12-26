namespace MusicToppin;

/// <summary>点歌历史追溯窗口（单例、深浅主题自适应）：检索已成功点播的歌曲 / BV 号，一键拉进或移出黑名单。</summary>
internal sealed class RequestHistoryForm : Form
{
    private readonly RequestHistoryStore _history;
    private readonly SongBlacklist _blacklist;
    private readonly Action _onBlacklistChanged;
    private readonly Action _onHistoryChanged;
    private readonly Action _openBlacklist;

    private readonly TextBox _searchBox;
    private readonly CheckBox _onlyBlacklistedCheck;
    private readonly UiListView _list;
    private readonly UiScrollableListView _listHost;
    private readonly Panel _emptyState;
    private readonly Label _emptyLabel;
    private readonly Label _statusLabel;
    private readonly UiButton _addBtn;
    private readonly UiButton _removeBtn;
    private readonly UiButton _clearBtn;
    private readonly ToolStripMenuItem _ctxAdd;
    private readonly ToolStripMenuItem _ctxRemove;
    private readonly ToolStripMenuItem _ctxCopyId;

    private bool _adjustingCols;
    private bool _fitPending;

    public RequestHistoryForm(
        RequestHistoryStore history,
        SongBlacklist blacklist,
        Action onBlacklistChanged,
        Action onHistoryChanged,
        Action openBlacklist,
        Action openStats = null)
    {
        _history = history ?? throw new ArgumentNullException(nameof(history));
        _blacklist = blacklist ?? throw new ArgumentNullException(nameof(blacklist));
        _onBlacklistChanged = onBlacklistChanged;
        _onHistoryChanged = onHistoryChanged;
        _openBlacklist = openBlacklist;

        Text = "点歌历史追溯 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(820, 520);
        MinimumSize = new Size(680, 440);
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader(
            "点歌历史追溯",
            "追溯入队的点歌与 B 站 BV 号（含未播成/被跳过记录，不含未命中弹幕与默认歌单），可一键拉进或移出黑名单",
            64);

        // 筛选卡片
        var filterCard = new UiCard
        {
            Dock = DockStyle.Top,
            Height = 76,
            HeaderText = "筛选历史（歌名 / 歌手 / BV 号 / 歌曲 ID / 点歌人）",
            ShowAccentBar = true
        };

        _searchBox = new TextBox();
        var searchHost = UiTheme.WrapInput(_searchBox, new Point(14, 31), 430, 32);
        _searchBox.TextChanged += (_, _) => Reload();

        var clearFilterBtn = UiTheme.MakeButton("清空", UiButtonKind.Secondary, new Size(68, 32), new Point(452, 31));
        clearFilterBtn.Click += (_, _) =>
        {
            if (_searchBox.Text.Length > 0) _searchBox.Clear();
            if (_onlyBlacklistedCheck.Checked) _onlyBlacklistedCheck.Checked = false;
            _searchBox.Focus();
        };

        _onlyBlacklistedCheck = new CheckBox
        {
            Text = "仅看已拉黑",
            AutoSize = true,
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            Location = new Point(536, 37)
        };
        _onlyBlacklistedCheck.CheckedChanged += (_, _) => Reload();

        var filterCardGuard = new bool[1];
        void LayoutFilterCard()
        {
            if (filterCardGuard[0]) return;
            var cw = filterCard.ClientSize.Width;
            if (cw <= 0) return;
            filterCardGuard[0] = true;
            try
            {
                filterCard.SuspendLayout();
                var chkW = Math.Max(80, _onlyBlacklistedCheck.PreferredSize.Width);
                var chkLeft = cw - chkW - 14;
                var clearLeft = chkLeft - clearFilterBtn.Width - 10;
                if (clearLeft < searchHost.Left + 100)
                {
                    clearLeft = searchHost.Left + 100;
                    chkLeft = Math.Min(cw - chkW - 4, clearLeft + clearFilterBtn.Width + 10);
                }
                if (_onlyBlacklistedCheck.Left != chkLeft) _onlyBlacklistedCheck.Left = chkLeft;
                if (clearFilterBtn.Left != clearLeft) clearFilterBtn.Left = clearLeft;
                var searchW = Math.Max(80, clearFilterBtn.Left - searchHost.Left - 8);
                if (searchHost.Width != searchW) searchHost.Width = searchW;
            }
            finally
            {
                filterCard.ResumeLayout(false);
                filterCardGuard[0] = false;
            }
        }
        filterCard.Resize += (_, _) => LayoutFilterCard();
        filterCard.ClientSizeChanged += (_, _) => LayoutFilterCard();
        filterCard.Layout += (_, _) => LayoutFilterCard();
        filterCard.HandleCreated += (_, _) => LayoutFilterCard();
        filterCard.Controls.AddRange(new Control[] { searchHost, clearFilterBtn, _onlyBlacklistedCheck });
        LayoutFilterCard();

        var topWrap = new Panel
        {
            Dock = DockStyle.Top,
            Height = 92,
            Padding = new Padding(16, 12, 16, 4),
            BackColor = UiTheme.Bg
        };
        topWrap.Controls.Add(filterCard);

        // 历史列表
        _list = new UiListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable
        };
        _list.Columns.Add("时间", 96);
        _list.Columns.Add("曲目", 290);
        _list.Columns.Add("平台 / ID（BV）", 204);
        _list.Columns.Add("点歌人", 84);
        _list.Columns.Add("黑名单状态", 104);
        UiTheme.StyleListView(_list);
        _list.HandleCreated += (_, _) => ScheduleFitColumns();
        _list.ClientSizeChanged += (_, _) => ScheduleFitColumns();
        _list.Resize += (_, _) => ScheduleFitColumns();
        _list.SelectedIndexChanged += (_, _) => UpdateActionState();
        _list.MouseDoubleClick += (_, _) => ToggleFocusedEntry();

        var ctx = new ContextMenuStrip();
        UiTheme.ApplyMenu(ctx);
        _ctxAdd = new ToolStripMenuItem("拉进黑名单", null, (_, _) => AddSelectedToBlacklist());
        _ctxRemove = new ToolStripMenuItem("移出黑名单", null, (_, _) => RemoveSelectedFromBlacklist());
        _ctxCopyId = new ToolStripMenuItem("复制 ID / BV 号", null, (_, _) => CopySelectedTrackId());
        ctx.Items.AddRange(new ToolStripItem[] { _ctxAdd, _ctxRemove, new ToolStripSeparator(), _ctxCopyId });
        ctx.Opening += (_, _) => UpdateContextMenuState();
        _list.ContextMenuStrip = ctx;

        _emptyState = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Visible = false };
        _emptyLabel = new Label
        {
            Text = "暂无点歌历史\n\n观众发弹幕点歌、SC 点歌或手动点播 BV 入队后会自动记录在这里",
            ForeColor = UiTheme.TextMuted,
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };
        _emptyState.Controls.Add(_emptyLabel);

        _listHost = new UiScrollableListView(_list, _emptyState);
        var listWrap = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 6, 16, 8),
            BackColor = UiTheme.Bg
        };
        listWrap.Controls.Add(_listHost);

        // 底部状态与按钮栏
        _statusLabel = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 22,
            ForeColor = UiTheme.TextSecondary,
            BackColor = UiTheme.Bg,
            Padding = new Padding(18, 0, 16, 0),
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var bottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 54,
            BackColor = UiTheme.Surface,
            Padding = new Padding(14, 10, 14, 10)
        };
        bottom.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border, 1f);
            e.Graphics.DrawLine(pen, 0, 0, bottom.Width, 0);
        };

        var leftBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            Width = 520,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = UiTheme.Surface
        };
        _addBtn = MakeBarBtn("拉进黑名单", UiButtonKind.Danger, 96, AddSelectedToBlacklist);
        _removeBtn = MakeBarBtn("移出黑名单", UiButtonKind.Primary, 96, RemoveSelectedFromBlacklist);
        var manageBtn = MakeBarBtn("黑名单管理…", UiButtonKind.Secondary, 106, () => _openBlacklist?.Invoke());
        _clearBtn = MakeBarBtn("清空历史", UiButtonKind.Secondary, 82, ClearAllHistory);
        leftBar.Controls.AddRange(new Control[] { _addBtn, _removeBtn, manageBtn, _clearBtn });
        if (openStats != null)
        {
            leftBar.Controls.Add(MakeBarBtn("统计 / AI 报告…", UiButtonKind.Secondary, 118, () => openStats()));
        }

        var closeBtn = MakeBarBtn("关闭", UiButtonKind.Secondary, 76, Close);
        closeBtn.Margin = new Padding(0);
        closeBtn.Dock = DockStyle.Right;
        CancelButton = closeBtn;

        var bottomBarGuard = new bool[1];
        void LayoutBottomBar()
        {
            if (bottomBarGuard[0]) return;
            var avail = bottom.ClientSize.Width - bottom.Padding.Horizontal;
            if (avail <= 0) return;
            bottomBarGuard[0] = true;
            try
            {
                bottom.SuspendLayout();
                var maxLeftW = Math.Max(120, avail - closeBtn.Width - closeBtn.Margin.Horizontal - 8);
                if (leftBar.Width != maxLeftW) leftBar.Width = maxLeftW;
            }
            finally
            {
                bottom.ResumeLayout(false);
                bottomBarGuard[0] = false;
            }
        }
        bottom.Resize += (_, _) => LayoutBottomBar();
        bottom.ClientSizeChanged += (_, _) => LayoutBottomBar();
        bottom.Layout += (_, _) => LayoutBottomBar();
        bottom.HandleCreated += (_, _) => LayoutBottomBar();
        bottom.Controls.Add(leftBar);
        bottom.Controls.Add(closeBtn);
        LayoutBottomBar();

        Layout += (_, _) => { LayoutBottomBar(); LayoutFilterCard(); };
        SizeChanged += (_, _) => { LayoutBottomBar(); LayoutFilterCard(); };
        Shown += (_, _) => { LayoutBottomBar(); LayoutFilterCard(); };

        Controls.Add(listWrap);
        Controls.Add(_statusLabel);
        Controls.Add(topWrap);
        Controls.Add(bottom);
        Controls.Add(header);

        Reload();
    }

    private static UiButton MakeBarBtn(string text, UiButtonKind kind, int width, Action onClick)
    {
        var btn = UiTheme.MakeButton(text, kind, new Size(width, 32));
        btn.Margin = new Padding(0, 0, 8, 0);
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private void ScheduleFitColumns()
    {
        FitColumns();
        if (_fitPending || IsDisposed || !IsHandleCreated) return;
        _fitPending = true;
        try
        {
            BeginInvoke(new Action(() =>
            {
                _fitPending = false;
                if (!IsDisposed) FitColumns();
            }));
        }
        catch { _fitPending = false; }
    }

    private void FitColumns()
    {
        if (_adjustingCols || _list.Columns.Count < 5 || _list.ClientSize.Width <= 0) return;
        _adjustingCols = true;
        try
        {
            var fixedW = _list.Columns[0].Width + _list.Columns[2].Width + _list.Columns[3].Width + _list.Columns[4].Width;
            _list.Columns[1].Width = Math.Max(110, _list.ClientSize.Width - fixedW - 1);
        }
        finally
        {
            _adjustingCols = false;
        }
    }

    private List<RequestHistoryEntry> SelectedEntries()
    {
        var result = new List<RequestHistoryEntry>();
        foreach (ListViewItem item in _list.SelectedItems)
        {
            var entry = item.Tag as RequestHistoryEntry;
            if (entry != null) result.Add(entry);
        }
        return result;
    }

    private void UpdateActionState()
    {
        var selected = SelectedEntries();
        var canAdd = false;
        var canRemove = false;
        for (var i = 0; i < selected.Count; i++)
        {
            BlacklistRule hit;
            if (RequestHistoryBlacklist.IsBlacklisted(_blacklist, selected[i], out hit)) canRemove = true;
            else canAdd = true;
        }
        _addBtn.Enabled = canAdd;
        _removeBtn.Enabled = canRemove;
        _clearBtn.Enabled = _history.Count > 0;
    }

    private void UpdateContextMenuState()
    {
        var selected = SelectedEntries();
        var canAdd = false;
        var canRemove = false;
        for (var i = 0; i < selected.Count; i++)
        {
            BlacklistRule hit;
            if (RequestHistoryBlacklist.IsBlacklisted(_blacklist, selected[i], out hit)) canRemove = true;
            else canAdd = true;
        }
        _ctxAdd.Enabled = canAdd;
        _ctxRemove.Enabled = canRemove;

        var copyable = selected.Count == 1 &&
                       !string.IsNullOrWhiteSpace(selected[0].TrackId) &&
                       SongBlacklist.PlatformFromLabel(selected[0].Platform) != BlacklistPlatform.Local;
        _ctxCopyId.Enabled = copyable;
    }

    private void ToggleFocusedEntry()
    {
        var selected = SelectedEntries();
        if (selected.Count != 1) return;
        BlacklistRule hit;
        if (RequestHistoryBlacklist.IsBlacklisted(_blacklist, selected[0], out hit))
            RemoveSelectedFromBlacklist();
        else
            AddSelectedToBlacklist();
    }

    private void AddSelectedToBlacklist()
    {
        var selected = SelectedEntries();
        if (selected.Count == 0) return;

        var added = 0;
        var duplicates = 0;
        string lastError = null;
        string lastSummary = null;

        for (var i = 0; i < selected.Count; i++)
        {
            var entry = selected[i];
            BlacklistRule hit;
            if (RequestHistoryBlacklist.IsBlacklisted(_blacklist, entry, out hit))
            {
                duplicates++;
                continue;
            }
            var res = RequestHistoryBlacklist.AddEntry(_blacklist, entry);
            if (res.Added)
            {
                added++;
                lastSummary = res.Rule.TypeLabel + " · " + res.Rule.Value;
            }
            else if (res.Duplicate)
            {
                duplicates++;
            }
            else if (!string.IsNullOrEmpty(res.Error))
            {
                lastError = res.Error;
            }
        }

        if (added > 0)
        {
            _onBlacklistChanged?.Invoke();
            Reload();
            SetStatus(
                added == 1 && !string.IsNullOrEmpty(lastSummary)
                    ? ("✓ 已拉进黑名单：" + lastSummary + "（不切断当前播放）")
                    : ("✓ 已将 " + added + " 条记录拉进黑名单（不切断当前播放）"),
                UiTheme.Success);
        }
        else if (!string.IsNullOrEmpty(lastError))
        {
            SetStatus(lastError, UiTheme.Danger);
        }
        else if (duplicates > 0)
        {
            SetStatus("所选曲目已在黑名单中", UiTheme.Warning);
        }
    }

    private void RemoveSelectedFromBlacklist()
    {
        var selected = SelectedEntries();
        if (selected.Count == 0) return;

        var broadMap = new Dictionary<string, BlacklistRule>(StringComparer.Ordinal);
        var toProcess = new List<RequestHistoryEntry>();
        for (var i = 0; i < selected.Count; i++)
        {
            var entry = selected[i];
            var matches = RequestHistoryBlacklist.FindMatchingRules(_blacklist, entry);
            if (matches.Count == 0) continue;
            toProcess.Add(entry);
            for (var m = 0; m < matches.Count; m++)
            {
                if (RequestHistoryBlacklist.IsBroadRule(matches[m], entry))
                    broadMap[matches[m].Key] = matches[m];
            }
        }
        if (toProcess.Count == 0)
        {
            SetStatus("所选曲目当前未命中任何黑名单规则", UiTheme.TextSecondary);
            return;
        }

        if (broadMap.Count > 0)
        {
            var lines = new List<string>();
            foreach (var r in broadMap.Values)
            {
                lines.Add("• " + r.TypeLabel + "：" + r.Value + "（" + r.PlatformLabel + "）");
                if (lines.Count >= 6) break;
            }
            if (broadMap.Count > 6) lines.Add("• ……共 " + broadMap.Count + " 条范围较宽的规则");

            var confirm = UiDialog.Show(
                this,
                "移出所选曲目将同时删除以下范围较宽的黑名单规则（可能影响其他歌曲或歌手）：\n\n" +
                string.Join("\n", lines) + "\n\n确定继续移出吗？",
                "确认移出黑名单",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                defaultCancel: true);
            if (confirm != DialogResult.Yes) return;
        }

        var removedKeys = new HashSet<string>(StringComparer.Ordinal);
        string singleDesc = null;
        for (var i = 0; i < toProcess.Count; i++)
        {
            List<BlacklistRule> removed;
            if (RequestHistoryBlacklist.RemoveEntry(_blacklist, toProcess[i], out removed) > 0)
            {
                for (var r = 0; r < removed.Count; r++)
                {
                    removedKeys.Add(removed[r].Key);
                    singleDesc = removed[r].TypeLabel + " " + removed[r].Value;
                }
            }
        }

        if (removedKeys.Count > 0)
        {
            _onBlacklistChanged?.Invoke();
            Reload();
            SetStatus(
                removedKeys.Count == 1 && !string.IsNullOrEmpty(singleDesc)
                    ? ("✓ 已移出黑名单（移除规则：" + singleDesc + "）")
                    : ("✓ 已移出黑名单（共移除 " + removedKeys.Count + " 条规则）"),
                UiTheme.Success);
        }
    }

    private void CopySelectedTrackId()
    {
        var selected = SelectedEntries();
        if (selected.Count != 1) return;
        var id = selected[0].TrackId;
        if (string.IsNullOrWhiteSpace(id)) return;
        try
        {
            Clipboard.SetText(id);
            SetStatus("✓ 已复制 ID / BV 号：" + id, UiTheme.Success);
        }
        catch (Exception ex)
        {
            SetStatus("复制失败：" + ex.Message, UiTheme.Danger);
        }
    }

    private void ClearAllHistory()
    {
        if (_history.Count == 0) return;
        var answer = UiDialog.Show(
            this,
            "确定要清空全部 " + _history.Count + " 条点歌历史记录吗？\n\n此操作不会影响已有的黑名单规则。",
            "清空点歌历史",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            defaultCancel: true);
        if (answer != DialogResult.Yes) return;

        _history.Clear();
        _onHistoryChanged?.Invoke();
        Reload();
        SetStatus("已清空点歌历史（黑名单规则保持不变）", UiTheme.TextSecondary);
    }

    private void SetStatus(string text, Color color)
    {
        _statusLabel.Text = text;
        _statusLabel.ForeColor = color;
    }

    public void Reload()
    {
        if (IsDisposed) return;

        var filter = _searchBox.Text;
        var onlyBlacklisted = _onlyBlacklistedCheck.Checked;
        var entries = _history.Snapshot(filter);

        var totalBlacklisted = 0;
        var visibleCount = 0;

        _list.BeginUpdate();
        try
        {
            _list.Items.Clear();
            for (var i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                BlacklistRule hit;
                var blocked = RequestHistoryBlacklist.IsBlacklisted(_blacklist, e, out hit);
                if (blocked) totalBlacklisted++;
                if (onlyBlacklisted && !blocked) continue;

                var row = new ListViewItem(e.RequestedAtUtc.ToLocalTime().ToString("MM-dd HH:mm"));
                row.SubItems.Add(e.DisplayTitle);
                row.SubItems.Add(e.PlatformSummary);
                row.SubItems.Add(string.IsNullOrWhiteSpace(e.Requester) ? "—" : e.Requester);
                row.SubItems.Add(RequestHistoryBlacklist.DescribeStatus(hit));
                row.ForeColor = blocked ? UiTheme.Danger : _list.ForeColor;
                row.Tag = e;
                _list.Items.Add(row);
                visibleCount++;
            }
        }
        finally
        {
            _list.EndUpdate();
        }

        var isFiltered = !string.IsNullOrWhiteSpace(filter) || onlyBlacklisted;
        _emptyLabel.Text = isFiltered
            ? "没有符合当前筛选条件的记录"
            : "暂无点歌历史\n\n观众发弹幕点歌、SC 点歌或手动点播 BV 入队后会自动记录在这里";
        _emptyState.Visible = visibleCount == 0;
        if (_emptyState.Visible) _emptyState.BringToFront();

        SetStatus(
            isFiltered
                ? ("显示 " + visibleCount + " / " + _history.Count + " 条记录（筛选命中已拉黑 " + totalBlacklisted + " 条）")
                : ("共 " + _history.Count + " 条点歌历史，其中 " + totalBlacklisted + " 条已拉黑（双击或右键可快速切换）"),
            UiTheme.TextSecondary);

        UpdateActionState();
        _listHost?.SyncScrollBar();
        FitColumns();
    }
}
