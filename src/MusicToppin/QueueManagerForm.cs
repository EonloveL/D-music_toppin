namespace MusicToppin;

/// <summary>点歌队列管理：显示顺序、点歌人、平台，可拖动行排序或按钮上移/下移/置顶/移除。</summary>
internal sealed class QueueManagerForm : Form
{
    private readonly RequestQueue _queue;
    private readonly Action _onChanged;
    private readonly UiListView _list;
    private readonly UiScrollableListView _listHost;
    private readonly Label _hint;
    private readonly Panel _emptyState;
    private QueueItem _dragItem;

    public QueueManagerForm(RequestQueue queue, Action onChanged)
    {
        _queue = queue;
        _onChanged = onChanged;

        Text = "点歌队列 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(700, 460);
        MinimumSize = new Size(540, 340);
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader("点歌队列", "拖动行可调整待播顺序，当前正在播放的歌曲不受影响", 64);

        _hint = new Label
        {
            Text = "拖动行可调整待播顺序（当前正在播放的歌曲不受影响）",
            ForeColor = UiTheme.TextSecondary,
            BackColor = UiTheme.Bg,
            Dock = DockStyle.Top,
            Height = 30,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(18, 0, 0, 0)
        };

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
        _list.Columns.Add("#", 36);
        _list.Columns.Add("歌曲", 320);
        _list.Columns.Add("点歌人", 120);
        _list.Columns.Add("平台", 84);
        _list.Columns.Add("置顶", 44);
        UiTheme.StyleListView(_list);

        // 歌曲列弹性伸缩铺满剩余客户宽度：延迟一帧合并收口，避免自绘滚动条显隐/Dock 过程中按中间宽度计算导致末列被裁
        _list.HandleCreated += (_, _) => ScheduleFitColumns();
        _list.ClientSizeChanged += (_, _) => ScheduleFitColumns();
        _list.Resize += (_, _) => ScheduleFitColumns();

        var listWrap = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 4, 16, 10),
            BackColor = UiTheme.Bg
        };
        _emptyState = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Surface,
            Visible = false
        };
        var emptyInner = new Label
        {
            Text = "暂无待播歌曲\n\n观众在直播间发「点歌 歌名」即可自动入队\n入队后支持拖动行调整播放顺序",
            ForeColor = UiTheme.TextMuted,
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };
        _emptyState.Controls.Add(emptyInner);
        _listHost = new UiScrollableListView(_list, _emptyState);
        listWrap.Controls.Add(_listHost);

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
            var insertBefore = DropInsertIndex(ClientY(e));
            _list.InsertionMark.Index = insertBefore;
            _list.InsertionMark.AppearsAfterItem = false;
        };
        _list.DragLeave += (_, _) => { _list.InsertionMark.Index = -1; _dragItem = null; };
        _list.DragDrop += (_, e) =>
        {
            _list.InsertionMark.Index = -1;
            var dragged = e.Data.GetData(typeof(ListViewItem)) as ListViewItem;
            var dragItem = _dragItem ?? (dragged != null ? dragged.Tag as QueueItem : null);
            _dragItem = null;
            if (dragItem == null) return;

            var from = -1;
            for (var i = 0; i < _queue.Items.Count; i++)
            {
                if (ReferenceEquals(_queue.Items[i], dragItem)) { from = i; break; }
            }
            if (from < 0) return;

            var insertBefore = DropInsertIndex(ClientY(e));
            if (insertBefore < 0) insertBefore = _queue.Count;
            var to = insertBefore;
            if (to > from) to--;
            if (to < 0) to = 0;
            if (to >= _queue.Count) to = _queue.Count - 1;
            if (to >= 0 && from != to && _queue.Move(from, to))
            {
                Reload();
                _onChanged?.Invoke();
            }
        };

        var bottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            BackColor = UiTheme.Surface,
            Padding = new Padding(16, 11, 16, 11)
        };
        bottom.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border, 1f);
            e.Graphics.DrawLine(pen, 0, 0, bottom.Width, 0);
        };

        var leftActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            Width = 380,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = UiTheme.Surface
        };
        leftActions.Controls.Add(MakeButton("上移", UiButtonKind.Secondary, () => MoveSelected(-1)));
        leftActions.Controls.Add(MakeButton("下移", UiButtonKind.Secondary, () => MoveSelected(1)));
        leftActions.Controls.Add(MakeButton("置顶", UiButtonKind.Secondary, () => MoveSelectedTo(0)));
        leftActions.Controls.Add(MakeButton("移除", UiButtonKind.Danger, RemoveSelected));

        var close = MakeButton("关闭", UiButtonKind.Primary, Close);
        close.Dock = DockStyle.Right;
        close.Width = 88;
        CancelButton = close;

        bottom.Controls.Add(leftActions);
        bottom.Controls.Add(close);

        Controls.Add(listWrap);
        Controls.Add(_hint);
        Controls.Add(bottom);
        Controls.Add(header);

        FitLastColumnWidth();
        Reload();
    }

    private bool _adjustingColumns;

    private bool _fitPending;

    private void ScheduleFitColumns()
    {
        FitLastColumnWidth();
        if (_fitPending || IsDisposed || !IsHandleCreated) return;
        _fitPending = true;
        try
        {
            BeginInvoke(new Action(() =>
            {
                _fitPending = false;
                if (!IsDisposed) FitLastColumnWidth();
            }));
        }
        catch { _fitPending = false; }
    }

    private void FitLastColumnWidth()
    {
        if (_adjustingColumns || _list == null || _list.Columns.Count < 2 || _list.ClientSize.Width <= 0) return;
        _adjustingColumns = true;
        try
        {
            var others = 0;
            for (var i = 0; i < _list.Columns.Count; i++)
            {
                if (i != 1) others += _list.Columns[i].Width; // 索引 1「歌曲」列为弹性列
            }
            var w = Math.Max(100, _list.ClientSize.Width - others);
            var songCol = _list.Columns[1];
            if (songCol.Width != w)
            {
                songCol.Width = w;
            }
            _list.HideNativeScrollBars();
        }
        finally
        {
            _adjustingColumns = false;
        }
    }

    private static UiButton MakeButton(string text, UiButtonKind kind, Action click)
    {
        var button = UiTheme.MakeButton(text, kind, new Size(76, 32));
        button.Margin = new Padding(0, 0, 8, 0);
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>DragEventArgs 的坐标是屏幕坐标，比较 ListViewItem.Bounds（客户区）前必须转换。</summary>
    private int ClientY(DragEventArgs e)
    {
        return _list.PointToClient(new Point(e.X, e.Y)).Y;
    }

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
        if (_list.SelectedIndices.Count == 0) return;
        var from = _list.SelectedIndices[0];
        var to = from + delta;
        if (to < 0 || to >= _queue.Count) return;
        if (_queue.Move(from, to))
        {
            Reload();
            if (to < _list.Items.Count) _list.Items[to].Selected = true;
            _onChanged?.Invoke();
        }
    }

    private void MoveSelectedTo(int target)
    {
        if (_list.SelectedIndices.Count == 0) return;
        var from = _list.SelectedIndices[0];
        if (from == target) return;
        if (_queue.Move(from, target))
        {
            Reload();
            if (target < _list.Items.Count) _list.Items[target].Selected = true;
            _onChanged?.Invoke();
        }
    }

    private void RemoveSelected()
    {
        if (_list.SelectedIndices.Count == 0) return;
        var index = _list.SelectedIndices[0];
        if (_queue.RemoveAt(index + 1) != null)
        {
            Reload();
            if (_list.Items.Count > 0)
                _list.Items[Math.Min(index, _list.Items.Count - 1)].Selected = true;
            _onChanged?.Invoke();
        }
    }

    public void Reload()
    {
        if (IsDisposed) return;
        var selected = _list.SelectedIndices.Count > 0 ? _list.SelectedIndices[0] : -1;
        _list.BeginUpdate();
        try
        {
            _list.Items.Clear();
            var index = 1;
            foreach (var item in _queue.Items)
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
        if (selected >= 0 && selected < _list.Items.Count) _list.Items[selected].Selected = true;
        _hint.Text = _queue.Count > 0
            ? "共 " + _queue.Count + " 首待播；拖动行或使用下方按钮调整顺序"
            : "队列是空的（观众发「点歌 歌名」即可入队）";
        _emptyState.Visible = _queue.Count == 0;
        if (_emptyState.Visible) _emptyState.BringToFront();
        _listHost?.SyncScrollBar();
        FitLastColumnWidth();
    }
}
