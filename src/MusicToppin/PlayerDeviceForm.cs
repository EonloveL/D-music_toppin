namespace MusicToppin;

/// <summary>
/// 选点歌播放设备：把应用内播放器的声音送到指定输出（例如 VB-CABLE 的 CABLE Input），
/// 这样 OBS 只把这一路混进直播，本地扬声器不受影响。
/// </summary>
internal sealed class PlayerDeviceForm : Form
{
    private readonly WebView2Player _player;
    private readonly ListBox _list;
    private readonly Label _status;
    private readonly UiButton _refresh;
    private readonly UiButton _ok;
    private readonly string _initialId;
    private readonly string _initialName;
    private bool _initialMissing;

    public string SelectedId { get; private set; } = "";
    public string SelectedName { get; private set; } = "";

    public PlayerDeviceForm(WebView2Player player, string currentId, string currentName)
    {
        _player = player;
        _initialId = currentId ?? "";
        _initialName = currentName ?? "";

        Text = "点歌播放设备 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(576, 476);
        TopMost = true;
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader("点歌播放设备", "可将内置播放器音频单独输出到虚拟声卡，不影响本地扬声器", 66);

        var hint = new Label
        {
            Text = "想让点歌只在直播里出声：先装虚拟声卡（如 VB-CABLE），这里选「CABLE Input」，\r\n" +
                   "再到 OBS 添加「音频输入采集 → CABLE Output」。\r\n" +
                   "第一次扫描会授权一次麦克风权限，只用于读取设备名称，不会录音。",
            ForeColor = UiTheme.TextSecondary,
            AutoSize = false,
            Location = new Point(20, 78),
            Size = new Size(536, 56)
        };

        _list = new ListBox
        {
            Location = new Point(20, 140),
            Size = new Size(536, 232),
            DisplayMember = "Name"
        };
        UiTheme.StyleListBox(_list, 28);
        _list.DoubleClick += (_, _) => Accept();
        // 扫描完成前先放默认项：避免用户直接按 Enter 把已保存设备清空
        _list.Items.Add(new AudioOutputDevice { Id = "", Name = "跟随系统默认" });
        _list.SelectedIndex = 0;

        _status = new Label
        {
            Text = currentName ?? "",
            ForeColor = UiTheme.TextMuted,
            AutoSize = false,
            Location = new Point(22, 382),
            Size = new Size(532, 22)
        };

        _refresh = UiTheme.MakeButton("刷新设备…", UiButtonKind.Secondary, new Size(106, 34), new Point(20, 420));
        _refresh.Click += async (_, _) => await LoadAsync(true);

        _ok = UiTheme.MakeButton("确定", UiButtonKind.Primary, new Size(108, 34), new Point(448, 420));
        _ok.Click += (_, _) => Accept();

        var cancel = UiTheme.MakeButton("取消", UiButtonKind.Secondary, new Size(84, 34), new Point(354, 420));
        cancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        AcceptButton = _ok;
        CancelButton = cancel;
        Controls.AddRange(new Control[] { hint, _list, _status, _refresh, _ok, cancel, header });
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await LoadAsync(true);
    }

    private async Task LoadAsync(bool requestPermission)
    {
        _refresh.Enabled = false;
        _ok.Enabled = false;
        _status.Text = "正在扫描输出设备…";
        var failed = false;

        try
        {
            var devices = await _player.ListAudioOutputsAsync(requestPermission);
            if (IsDisposed) return;

            _list.Items.Clear();
            _list.Items.Add(new AudioOutputDevice { Id = "", Name = "跟随系统默认" });

            var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var device in devices)
            {
                var name = device.Name ?? "";
                int count;
                if (seen.TryGetValue(name, out count))
                {
                    seen[name] = count + 1;
                    name = name + " (" + (count + 1) + ")";
                }
                else
                {
                    seen[name] = 1;
                }

                _list.Items.Add(new AudioOutputDevice { Id = device.Id, Name = name, MatchName = device.Name ?? "" });
            }

            var selected = 0;
            var matched = false;
            if (!string.IsNullOrEmpty(_initialId))
            {
                for (var i = 0; i < _list.Items.Count; i++)
                {
                    var item = _list.Items[i] as AudioOutputDevice;
                    if (item != null && string.Equals(item.Id, _initialId, StringComparison.Ordinal))
                    {
                        selected = i;
                        matched = true;
                        break;
                    }
                }
            }

            // deviceId 会随页面 origin/端口变化；旧 id 找不到时按保存的设备名匹配
            var initialName = string.Equals(_initialName, "跟随系统默认", StringComparison.Ordinal)
                ? ""
                : _initialName;
            if (!matched && !string.IsNullOrEmpty(initialName))
            {
                for (var i = 0; i < _list.Items.Count; i++)
                {
                    var item = _list.Items[i] as AudioOutputDevice;
                    if (item == null || string.IsNullOrEmpty(item.Id)) continue;
                    if (string.Equals(item.MatchName, initialName, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(item.Name, initialName, StringComparison.OrdinalIgnoreCase))
                    {
                        selected = i;
                        matched = true;
                        break;
                    }
                }
            }

            _initialMissing = !matched && (!string.IsNullOrEmpty(_initialId) || !string.IsNullOrEmpty(initialName));
            if (_list.Items.Count > 0) _list.SelectedIndex = selected;

            _status.Text = devices.Count == 0
                ? "没读到设备名：可点「刷新设备…」授权后再试；也可以先用「跟随系统默认」。"
                : _initialMissing
                    ? "原来选的设备没找到（可能被拔掉/改名）；选一个新设备，或确认改用系统默认。"
                    : "共 " + devices.Count + " 个输出设备；选虚拟声卡可只让直播听到。";
        }
        catch (Exception ex)
        {
            failed = true;
            if (!IsDisposed) _status.Text = "扫描失败：" + ex.Message;
            Logger.Write("player device dialog: " + ex.Message);
        }
        finally
        {
            if (!IsDisposed)
            {
                _refresh.Enabled = true;
                // 扫描失败时列表只有默认项，不能让确定静默清掉原设备
                _ok.Enabled = !failed;
            }
        }
    }

    private void Accept()
    {
        if (_ok != null && !_ok.Enabled) return;

        var item = _list.SelectedItem as AudioOutputDevice;
        if (item == null) return;

        if (_initialMissing && string.IsNullOrEmpty(item.Id))
        {
            var answer = UiDialog.Show(this,
                "原来选的播放设备没找到（可能被拔掉/改名）。\r\n要改为「跟随系统默认」吗？",
                "点歌播放设备", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                defaultCancel: true); // 默认焦点与 AcceptButton 都落在「否」，回车/Esc 不会误改设备
            if (answer != DialogResult.Yes) return;
        }

        SelectedId = item.Id ?? "";
        SelectedName = string.IsNullOrEmpty(item.MatchName) ? (item.Name ?? "") : item.MatchName;
        DialogResult = DialogResult.OK;
        Close();
    }
}
