using System.IO;
using System.Text;

namespace MusicToppin;

/// <summary>禁歌黑名单管理窗口（单例、深浅主题自适应、复用 UiListView + 自绘滚动条）。</summary>
internal sealed class BlacklistForm : Form
{
    private readonly SongBlacklist _blacklist;
    private readonly Action _onChanged;
    private readonly Func<int> _cleanQueue;

    private readonly UiComboBox _typeCombo;
    private readonly UiComboBox _platformCombo;
    private readonly TextBox _input;
    private readonly UiListView _list;
    private readonly UiScrollableListView _listHost;
    private readonly Label _statusLabel;
    private readonly Panel _emptyState;
    private bool _adjustingCols;
    private bool _fitPending;

    public BlacklistForm(SongBlacklist blacklist, Action onChanged, Func<int> cleanQueue)
    {
        _blacklist = blacklist ?? throw new ArgumentNullException(nameof(blacklist));
        _onChanged = onChanged;
        _cleanQueue = cleanQueue;

        Text = "点歌黑名单 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(700, 480);
        MinimumSize = new Size(640, 380);
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader("点歌黑名单", "屏蔽指定歌名、歌手或精确平台歌曲 ID（不干预默认歌单与手动 BV）", 64);

        // 添加规则栏
        var addPanel = new UiCard
        {
            Dock = DockStyle.Top,
            Height = 76,
            HeaderText = "添加规则",
            ShowAccentBar = true
        };

        _typeCombo = new UiComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(14, 34), Width = 118 };
        _typeCombo.Items.AddRange(new object[] { "歌名关键字", "歌手关键字", "精确歌曲 ID" });
        _typeCombo.SelectedIndex = 0;
        UiTheme.StyleComboBox(_typeCombo);

        _platformCombo = new UiComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(140, 34), Width = 104 };
        _platformCombo.Items.AddRange(new object[] { "全部平台", "网易云", "QQ音乐", "B站" });
        _platformCombo.SelectedIndex = 0;
        UiTheme.StyleComboBox(_platformCombo);

        _typeCombo.SelectedIndexChanged += (_, _) =>
        {
            // 歌手关键字跨平台通用，禁用平台下拉避免误解
            _platformCombo.Enabled = _typeCombo.SelectedIndex != 1;
            if (_typeCombo.SelectedIndex == 1) _platformCombo.SelectedIndex = 0;
        };

        _input = new TextBox(); // 继承窗体字体（由窗体统一管理生命周期），避免每次开窗额外 new Font 泄漏 GDI 句柄
        var inputHost = UiTheme.WrapInput(_input, new Point(252, 31), 300, 32);
        var addBtn = UiTheme.MakeButton("添加", UiButtonKind.Primary, new Size(78, 32), new Point(560, 31));
        addBtn.Click += (_, _) => AddCurrentRule();
        _input.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                AddCurrentRule();
            }
        };

        addPanel.Resize += (_, _) =>
        {
            addBtn.Left = Math.Max(340, addPanel.ClientSize.Width - addBtn.Width - 14);
            inputHost.Width = Math.Max(120, addBtn.Left - inputHost.Left - 8);
        };
        addPanel.Controls.AddRange(new Control[] { _typeCombo, _platformCombo, inputHost, addBtn });

        var topWrap = new Panel
        {
            Dock = DockStyle.Top,
            Height = 92,
            Padding = new Padding(16, 12, 16, 4),
            BackColor = UiTheme.Bg
        };
        topWrap.Controls.Add(addPanel);

        // 列表区
        _list = new UiListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable
        };
        _list.Columns.Add("类型", 110);
        _list.Columns.Add("内容", 360);
        _list.Columns.Add("适用平台", 100);
        UiTheme.StyleListView(_list);
        _list.HandleCreated += (_, _) => ScheduleFitColumns();
        _list.ClientSizeChanged += (_, _) => ScheduleFitColumns();
        _list.Resize += (_, _) => ScheduleFitColumns();

        _emptyState = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Visible = false };
        _emptyState.Controls.Add(new Label
        {
            Text = "黑名单目前为空\n\n可在上方添加歌名关键字、歌手关键字或精确歌曲 ID / BV 号",
            ForeColor = UiTheme.TextMuted,
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        });

        _listHost = new UiScrollableListView(_list, _emptyState);
        var listWrap = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 6, 16, 8),
            BackColor = UiTheme.Bg
        };
        listWrap.Controls.Add(_listHost);

        // 底部状态与按钮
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
        var delBtn = MakeBarBtn("删除选中", UiButtonKind.Danger, 82, DeleteSelected);
        var importBtn = MakeBarBtn("导入…", UiButtonKind.Secondary, 74, ImportRules);
        var exportBtn = MakeBarBtn("导出…", UiButtonKind.Secondary, 74, ExportRules);
        var cleanBtn = MakeBarBtn("清理待播队列", UiButtonKind.Secondary, 104, CleanQueueHits);
        var clearBtn = MakeBarBtn("清空全部", UiButtonKind.Danger, 82, ClearAllRules);
        leftBar.Controls.AddRange(new Control[] { delBtn, importBtn, exportBtn, cleanBtn, clearBtn });

        var closeBtn = MakeBarBtn("关闭", UiButtonKind.Primary, 78, Close);
        closeBtn.Dock = DockStyle.Right;
        CancelButton = closeBtn;
        // 动态约束 leftBar 宽度，保证任何窗口尺寸下都不与右侧「关闭」按钮重叠
        void LayoutBottomBar()
        {
            var avail = bottom.ClientSize.Width - bottom.Padding.Horizontal;
            var maxLeftW = Math.Max(120, avail - closeBtn.Width - closeBtn.Margin.Horizontal - 10);
            if (leftBar.Width != maxLeftW) leftBar.Width = maxLeftW;
        }
        bottom.Resize += (_, _) => LayoutBottomBar();
        bottom.HandleCreated += (_, _) => LayoutBottomBar();
        bottom.Controls.Add(leftBar);
        bottom.Controls.Add(closeBtn);
        LayoutBottomBar();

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
        if (_adjustingCols || _list.Columns.Count < 3 || _list.ClientSize.Width <= 0) return;
        _adjustingCols = true;
        try
        {
            var fixedW = _list.Columns[0].Width + _list.Columns[2].Width;
            _list.Columns[1].Width = Math.Max(120, _list.ClientSize.Width - fixedW);
        }
        finally
        {
            _adjustingCols = false;
        }
    }

    private void AddCurrentRule()
    {
        var type = (BlacklistRuleType)Math.Max(0, Math.Min(2, _typeCombo.SelectedIndex));
        var platform = (BlacklistPlatform)Math.Max(0, Math.Min(3, _platformCombo.SelectedIndex));
        var res = _blacklist.AddRule(type, platform, _input.Text);
        if (!string.IsNullOrEmpty(res.Error))
        {
            _statusLabel.Text = res.Error;
            _statusLabel.ForeColor = UiTheme.Danger;
            return;
        }
        if (res.Duplicate)
        {
            _statusLabel.Text = "该规则已存在，未重复添加";
            _statusLabel.ForeColor = UiTheme.Warning;
            return;
        }

        _input.Clear();
        _onChanged?.Invoke();
        Reload();
        _statusLabel.Text = "✓ 已添加规则：" + res.Rule.TypeLabel + " · " + res.Rule.Value;
        _statusLabel.ForeColor = UiTheme.Success;
    }

    private void DeleteSelected()
    {
        if (_list.SelectedItems.Count == 0) return;
        var keys = new List<string>();
        foreach (ListViewItem item in _list.SelectedItems)
        {
            var rule = item.Tag as BlacklistRule;
            if (rule != null) keys.Add(rule.Key);
        }
        var removed = _blacklist.RemoveMany(keys);
        if (removed > 0)
        {
            _onChanged?.Invoke();
            Reload();
            _statusLabel.Text = "已删除 " + removed + " 条规则";
            _statusLabel.ForeColor = UiTheme.TextSecondary;
        }
    }

    private void ImportRules()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "导入黑名单（UTF-8 / GBK 文本）",
            Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var content = SongBlacklist.ReadTextAutoEncoding(dialog.FileName);
            var res = _blacklist.ImportText(content);
            _onChanged?.Invoke();
            Reload();
            _statusLabel.Text = "导入完成：新增 " + res.Added + " 条，忽略重复 " + res.Duplicates + " 条，无效跳过 " + res.Invalid + " 条";
            _statusLabel.ForeColor = UiTheme.Success;
        }
        catch (Exception ex)
        {
            UiDialog.Show(this, "导入失败：" + ex.Message, "点歌黑名单", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ExportRules()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "导出黑名单",
            Filter = "UTF-8 文本文件 (*.txt)|*.txt",
            FileName = "blacklist.txt"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllText(dialog.FileName, _blacklist.ExportText(), new UTF8Encoding(false));
            _statusLabel.Text = "✓ 已导出到：" + dialog.FileName;
            _statusLabel.ForeColor = UiTheme.Success;
        }
        catch (Exception ex)
        {
            UiDialog.Show(this, "导出失败：" + ex.Message, "点歌黑名单", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void CleanQueueHits()
    {
        var removed = _cleanQueue != null ? _cleanQueue() : 0;
        _statusLabel.Text = removed > 0
            ? "✓ 已从待播队列移除 " + removed + " 首命中黑名单的歌曲（当前播放不受影响）"
            : "当前待播队列中没有命中黑名单的歌曲";
        _statusLabel.ForeColor = removed > 0 ? UiTheme.Success : UiTheme.TextSecondary;
        UiToast.ShowMessage(removed > 0 ? "已从待播队列移除 " + removed + " 首黑名单歌曲" : "待播队列中没有命中黑名单的歌曲", 2200, false);
    }

    private void ClearAllRules()
    {
        if (_blacklist.Count == 0) return;
        var answer = UiDialog.Show(this,
            "确定要清空全部 " + _blacklist.Count + " 条黑名单规则吗？\n\n此操作无法撤销。",
            "清空黑名单", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, defaultCancel: true);
        if (answer != DialogResult.Yes) return;

        _blacklist.Clear();
        _onChanged?.Invoke();
        Reload();
        _statusLabel.Text = "已清空全部黑名单规则";
        _statusLabel.ForeColor = UiTheme.TextSecondary;
    }

    public void Reload()
    {
        if (IsDisposed) return;
        var rules = _blacklist.Snapshot();
        _list.BeginUpdate();
        try
        {
            _list.Items.Clear();
            foreach (var r in rules)
            {
                var row = new ListViewItem(r.TypeLabel);
                row.SubItems.Add(r.Value);
                row.SubItems.Add(r.PlatformLabel);
                row.Tag = r;
                _list.Items.Add(row);
            }
        }
        finally
        {
            _list.EndUpdate();
        }
        _emptyState.Visible = rules.Count == 0;
        if (_emptyState.Visible) _emptyState.BringToFront();
        _statusLabel.Text = "共 " + rules.Count + " 条规则";
        _statusLabel.ForeColor = UiTheme.TextSecondary;
        _listHost?.SyncScrollBar();
        FitColumns();
    }
}
