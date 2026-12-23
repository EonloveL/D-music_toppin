using System.Threading;

namespace MusicToppin;

/// <summary>本地音乐曲库管理窗口（单例、深浅主题自适应、复用 UiListView + 自绘滚动条）。</summary>
internal sealed class LocalLibraryForm : Form
{
    private readonly LocalLibrary _library;
    private readonly List<string> _folders;
    private readonly Func<bool> _getIncludeSubdirs;
    private readonly Action<List<string>, bool> _saveFolders;
    private readonly Action _onIndexChanged;

    private readonly ListBox _folderList;
    private readonly CheckBox _includeSubdirs;
    private readonly TextBox _filterBox;
    private readonly UiListView _trackList;
    private readonly UiScrollableListView _trackHost;
    private readonly Panel _emptyState;
    private readonly Label _statusLabel;
    private readonly UiButton _scanBtn;
    private readonly UiButton _cancelBtn;

    private CancellationTokenSource _scanCts;
    private List<LocalTrack> _allTracks = new List<LocalTrack>();
    private bool _adjustingCols;
    private bool _fitPending;

    public LocalLibraryForm(
        LocalLibrary library,
        List<string> folders,
        Func<bool> getIncludeSubdirs,
        Action<List<string>, bool> saveFolders,
        Action onIndexChanged)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _folders = new List<string>(folders ?? new List<string>());
        _getIncludeSubdirs = getIncludeSubdirs;
        _saveFolders = saveFolders;
        _onIndexChanged = onIndexChanged;

        Text = "本地音乐曲库 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(780, 560);
        MinimumSize = new Size(640, 440);
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader("本地音乐曲库", "支持 MP3 / FLAC / WAV / M4A；扫描不加载 WebView2，不删硬盘文件", 64);

        // 目录区
        var dirWrap = new Panel { Dock = DockStyle.Top, Height = 152, Padding = new Padding(16, 12, 16, 4), BackColor = UiTheme.Bg };
        var dirCard = new UiCard { Dock = DockStyle.Fill, HeaderText = "音乐文件夹", ShowAccentBar = true };

        _folderList = new ListBox
        {
            Location = new Point(14, 30),
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };
        UiTheme.StyleListBox(_folderList, 22);

        var addDirBtn = UiTheme.MakeButton("添加文件夹…", UiButtonKind.Secondary, new Size(134, 30), new Point(0, 30));
        addDirBtn.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        addDirBtn.Click += (_, _) => AddFolder();

        var remDirBtn = UiTheme.MakeButton("移除选中目录", UiButtonKind.Danger, new Size(134, 30), new Point(0, 66));
        remDirBtn.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        remDirBtn.Click += (_, _) => RemoveSelectedFolder();

        _includeSubdirs = new CheckBox
        {
            Text = "包含子文件夹",
            Checked = _getIncludeSubdirs == null || _getIncludeSubdirs(),
            AutoSize = true,
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };
        _includeSubdirs.CheckedChanged += (_, _) => _saveFolders?.Invoke(new List<string>(_folders), _includeSubdirs.Checked);

        dirCard.Controls.AddRange(new Control[] { _folderList, addDirBtn, remDirBtn, _includeSubdirs });
        // 统一由 Resize 按最终客户区尺寸排版（避免先加 Anchor 后 Dock 拉伸导致按钮被平移出界）
        void LayoutDirCard()
        {
            var cw = dirCard.ClientSize.Width;
            var ch = dirCard.ClientSize.Height;
            if (cw <= 0 || ch <= 0) return;
            var bx = Math.Max(160, cw - 14 - addDirBtn.Width);
            addDirBtn.Location = new Point(bx, 30);
            remDirBtn.Location = new Point(bx, 66);
            _includeSubdirs.Location = new Point(bx + 2, 102);
            var listW = Math.Max(80, bx - 14 - 10);
            _folderList.SetBounds(14, 30, listW, Math.Max(40, ch - 30 - 8));
        }
        dirCard.Resize += (_, _) => LayoutDirCard();
        dirCard.HandleCreated += (_, _) => LayoutDirCard();
        dirWrap.Controls.Add(dirCard);
        LayoutDirCard();

        // 过滤栏
        var filterBar = new Panel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(16, 8, 16, 4), BackColor = UiTheme.Bg };
        var filterLabel = new Label
        {
            Text = "本地搜索",
            ForeColor = UiTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(16, 15)
        };
        _filterBox = new TextBox { Font = new Font("Microsoft YaHei UI", 9f) };
        var filterHost = UiTheme.WrapInput(_filterBox, new Point(82, 8), 440, 30);
        _filterBox.TextChanged += (_, _) => ApplyFilter();

        _scanBtn = UiTheme.MakeButton("立即重新扫描", UiButtonKind.Primary, new Size(116, 30), new Point(536, 8));
        _scanBtn.Click += async (_, _) => await RescanAsync();

        _cancelBtn = UiTheme.MakeButton("取消扫描", UiButtonKind.Secondary, new Size(88, 30), new Point(660, 8));
        _cancelBtn.Enabled = false;
        _cancelBtn.Click += (_, _) => _scanCts?.Cancel();

        filterBar.Resize += (_, _) =>
        {
            _cancelBtn.Left = filterBar.ClientSize.Width - 16 - _cancelBtn.Width;
            _scanBtn.Left = _cancelBtn.Left - 8 - _scanBtn.Width;
            filterHost.Width = Math.Max(120, _scanBtn.Left - filterHost.Left - 10);
        };
        filterBar.Controls.AddRange(new Control[] { filterLabel, filterHost, _scanBtn, _cancelBtn });

        // 曲目列表
        _trackList = new UiListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false,
            HeaderStyle = ColumnHeaderStyle.Nonclickable
        };
        _trackList.Columns.Add("歌名", 260);
        _trackList.Columns.Add("歌手", 160);
        _trackList.Columns.Add("所在目录", 280);
        UiTheme.StyleListView(_trackList);
        _trackList.HandleCreated += (_, _) => ScheduleFitColumns();
        _trackList.ClientSizeChanged += (_, _) => ScheduleFitColumns();
        _trackList.Resize += (_, _) => ScheduleFitColumns();

        _emptyState = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Visible = false };
        _emptyState.Controls.Add(new Label
        {
            Text = "本地曲库为空\n\n点击上方「添加文件夹…」选择音乐目录，再点「立即重新扫描」\n支持格式：.mp3 / .flac / .wav / .m4a（观众发：点歌 local 歌名）",
            ForeColor = UiTheme.TextMuted,
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        });

        _trackHost = new UiScrollableListView(_trackList, _emptyState);
        var listWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 4, 16, 8), BackColor = UiTheme.Bg };
        listWrap.Controls.Add(_trackHost);

        // 底栏
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 46, BackColor = UiTheme.Surface, Padding = new Padding(16, 7, 16, 7) };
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
        var closeBtn = UiTheme.MakeButton("关闭", UiButtonKind.Primary, new Size(82, 30));
        closeBtn.Dock = DockStyle.Right;
        closeBtn.Click += (_, _) => Close();
        CancelButton = closeBtn;
        bottom.Controls.Add(_statusLabel);
        bottom.Controls.Add(closeBtn);

        Controls.Add(listWrap);
        Controls.Add(filterBar);
        Controls.Add(dirWrap);
        Controls.Add(bottom);
        Controls.Add(header);

        ReloadFolders();
        ReloadTracks();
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
        if (_adjustingCols || _trackList.Columns.Count < 3 || _trackList.ClientSize.Width <= 0) return;
        _adjustingCols = true;
        try
        {
            var fixedW = _trackList.Columns[0].Width + _trackList.Columns[1].Width;
            _trackList.Columns[2].Width = Math.Max(100, _trackList.ClientSize.Width - fixedW);
        }
        finally
        {
            _adjustingCols = false;
        }
    }

    private void AddFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "选择包含 MP3 / FLAC / WAV / M4A 音乐的文件夹",
            ShowNewFolderButton = false
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var path = (dialog.SelectedPath ?? "").Trim();
        if (path.Length == 0) return;
        if (_folders.Exists(x => string.Equals(x, path, StringComparison.OrdinalIgnoreCase)))
        {
            _statusLabel.Text = "该目录已在列表中";
            return;
        }
        _folders.Add(path);
        _saveFolders?.Invoke(new List<string>(_folders), _includeSubdirs.Checked);
        ReloadFolders();
        _statusLabel.Text = "已添加目录，请点击「立即重新扫描」建立索引";
    }

    private void RemoveSelectedFolder()
    {
        var idx = _folderList.SelectedIndex;
        if (idx < 0 || idx >= _folders.Count) return;
        var folder = _folders[idx];
        var answer = UiDialog.Show(this,
            "确定从曲库移除以下目录吗？\n\n" + folder + "\n\n（只移除索引，绝不会删除硬盘上的任何音乐文件）",
            "移除目录", MessageBoxButtons.YesNo, MessageBoxIcon.Question, defaultCancel: true);
        if (answer != DialogResult.Yes) return;

        _folders.RemoveAt(idx);
        var pruned = _library.RemoveFolder(folder);
        _library.SaveIndex();
        _saveFolders?.Invoke(new List<string>(_folders), _includeSubdirs.Checked);
        _onIndexChanged?.Invoke();
        ReloadFolders();
        ReloadTracks();
        _statusLabel.Text = "已移除目录并移出 " + pruned + " 条索引记录（未删除硬盘文件）";
    }

    private async Task RescanAsync()
    {
        if (_scanCts != null) return;
        _scanCts = new CancellationTokenSource();
        _scanBtn.Enabled = false;
        _cancelBtn.Enabled = true;
        _statusLabel.Text = "正在后台扫描本地音乐文件…";
        _statusLabel.ForeColor = UiTheme.TextSecondary;

        try
        {
            var count = await _library.ScanAsync(_folders, _includeSubdirs.Checked, _scanCts.Token);
            _library.SaveIndex();
            _onIndexChanged?.Invoke();
            if (!IsDisposed)
            {
                ReloadTracks();
                _statusLabel.Text = "✓ 扫描完成，共索引 " + count + " 首歌曲";
                _statusLabel.ForeColor = UiTheme.Success;
            }
        }
        catch (OperationCanceledException)
        {
            if (!IsDisposed)
            {
                _statusLabel.Text = "已取消扫描，保留上一份完整索引";
                _statusLabel.ForeColor = UiTheme.Warning;
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                _statusLabel.Text = "扫描失败：" + ex.Message;
                _statusLabel.ForeColor = UiTheme.Danger;
            }
        }
        finally
        {
            _scanCts?.Dispose();
            _scanCts = null;
            if (!IsDisposed)
            {
                _scanBtn.Enabled = true;
                _cancelBtn.Enabled = false;
            }
        }
    }

    private void ReloadFolders()
    {
        _folderList.BeginUpdate();
        try
        {
            _folderList.Items.Clear();
            foreach (var f in _folders) _folderList.Items.Add(f);
        }
        finally
        {
            _folderList.EndUpdate();
        }
    }

    public void ReloadTracks()
    {
        if (IsDisposed) return;
        _allTracks = _library.Snapshot();
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var kw = LocalLibrary.Normalize(_filterBox.Text);
        var shown = 0;
        _trackList.BeginUpdate();
        try
        {
            _trackList.Items.Clear();
            foreach (var t in _allTracks)
            {
                var dirDisplay = Path.GetDirectoryName(t.Path);
                if (string.IsNullOrEmpty(dirDisplay)) dirDisplay = t.Folder ?? "";
                if (kw.Length > 0 &&
                    !LocalLibrary.Normalize(t.Title).Contains(kw) &&
                    !LocalLibrary.Normalize(t.Artist).Contains(kw) &&
                    !LocalLibrary.Normalize(dirDisplay).Contains(kw))
                {
                    continue;
                }
                var row = new ListViewItem(t.Title);
                row.SubItems.Add(t.Artist);
                row.SubItems.Add(dirDisplay);
                row.Tag = t;
                _trackList.Items.Add(row);
                shown++;
            }
        }
        finally
        {
            _trackList.EndUpdate();
        }

        _emptyState.Visible = shown == 0;
        if (_emptyState.Visible) _emptyState.BringToFront();
        _statusLabel.Text = kw.Length > 0
            ? "筛选显示 " + shown + " / " + _allTracks.Count + " 首"
            : "共索引 " + _allTracks.Count + " 首本地歌曲";
        _trackHost?.SyncScrollBar();
        FitColumns();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _scanCts?.Cancel();
        base.OnFormClosing(e);
    }
}
