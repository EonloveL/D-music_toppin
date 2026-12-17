namespace MusicToppin;

/// <summary>点歌队列管理：显示顺序、点歌人、平台，可拖动行排序或按钮上移/下移/置顶/移除。</summary>
internal sealed class QueueManagerForm : Form
{
    private readonly RequestQueue _queue;
    private readonly Action _onChanged;
    private readonly ListView _list;
    private readonly Label _hint;
    private QueueItem _dragItem;

    public QueueManagerForm(RequestQueue queue, Action onChanged)
    {
        _queue = queue;
        _onChanged = onChanged;

        Text = "点歌队列 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(680, 440);
        MinimumSize = new Size(520, 320);
        BackColor = Color.FromArgb(250, 250, 252);
        Font = new Font("Microsoft YaHei UI", 9f);

        _hint = new Label
        {
            Text = "拖动行可调整待播顺序（当前正在播放的歌曲不受影响）",
            ForeColor = Color.FromArgb(110, 118, 132),
            Dock = DockStyle.Top,
            Height = 28,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 0, 0)
        };

        _list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false,
            AllowDrop = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.White
        };
        _list.Columns.Add("#", 42);
        _list.Columns.Add("歌曲", 320);
        _list.Columns.Add("点歌人", 120);
        _list.Columns.Add("平台", 90);
        _list.Columns.Add("置顶", 55);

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

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(8, 7, 8, 7),
            BackColor = Color.FromArgb(240, 242, 246)
        };

        buttons.Controls.Add(MakeButton("上移", () => MoveSelected(-1)));
        buttons.Controls.Add(MakeButton("下移", () => MoveSelected(1)));
        buttons.Controls.Add(MakeButton("置顶", () => MoveSelectedTo(0)));
        buttons.Controls.Add(MakeButton("移除", RemoveSelected));
        var spacer = new Panel { Width = 220, Height = 1 };
        buttons.Controls.Add(spacer);
        var close = MakeButton("关闭", Close);
        buttons.Controls.Add(close);

        Controls.Add(_list);
        Controls.Add(buttons);
        Controls.Add(_hint);

        Reload();
    }

    private Button MakeButton(string text, Action click)
    {
        var button = new Button
        {
            Text = text,
            Width = 78,
            Height = 30,
            BackColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 0, 6, 0)
        };
        button.FlatAppearance.BorderColor = Color.FromArgb(205, 211, 222);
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
                row.SubItems.Add((item.Pinned ? "📌 " : "") + item.DisplayName);
                row.SubItems.Add(item.Requester ?? "");
                row.SubItems.Add(item.Platform ?? "");
                row.SubItems.Add(item.Pinned ? "置顶" : "");
                if (item.Pinned) row.ForeColor = Color.FromArgb(150, 100, 0);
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
            ? "共 " + _queue.Count + " 首；拖动行可调整待播顺序（当前播放不受影响）"
            : "队列是空的（观众发「点歌 歌名」）";
    }
}
