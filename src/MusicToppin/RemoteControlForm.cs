using System.Drawing.Drawing2D;

namespace MusicToppin;

/// <summary>局域网手机遥控设置与二维码窗口（非模态单例、深浅主题自适应、白底黑码离线生成）。</summary>
internal sealed class RemoteControlForm : Form
{
    private readonly Func<bool> _isRunning;
    private readonly Func<string> _getStatusText;
    private readonly Func<string> _getHostUrl;
    private readonly Func<string> _getAdminUrl;
    private readonly Func<string> _getSelectedIp;
    private readonly Func<bool, string, bool> _onToggle;
    private readonly Func<string, bool> _onChangeIp;
    private readonly Action _onRotate;

    private readonly CheckBox _enableCheck;
    private readonly UiComboBox _ipCombo;
    private readonly Label _statusLabel;
    private readonly PictureBox _hostQrBox;
    private readonly PictureBox _adminQrBox;
    private readonly TextBox _hostUrlBox;
    private readonly TextBox _adminUrlBox;
    private readonly UiButton _copyHostBtn;
    private readonly UiButton _copyAdminBtn;
    private readonly UiButton _rotateBtn;

    private Bitmap _hostQrBmp;
    private Bitmap _adminQrBmp;
    private string _hostQrText = "";
    private string _adminQrText = "";
    private bool _syncing;
    private readonly List<Font> _ownedFonts = new List<Font>();

    public RemoteControlForm(
        Func<bool> isRunning,
        Func<string> getStatusText,
        Func<string> getHostUrl,
        Func<string> getAdminUrl,
        Func<string> getSelectedIp,
        Func<bool, string, bool> onToggle,
        Func<string, bool> onChangeIp,
        Action onRotate)
    {
        _isRunning = isRunning;
        _getStatusText = getStatusText;
        _getHostUrl = getHostUrl;
        _getAdminUrl = getAdminUrl;
        _getSelectedIp = getSelectedIp;
        _onToggle = onToggle;
        _onChangeIp = onChangeIp;
        _onRotate = onRotate;

        Text = "局域网手机遥控";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(740, 580);
        MinimumSize = new Size(680, 580);
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader("局域网手机遥控", "仅限同一 Wi-Fi / 局域网扫码使用，默认关闭；Token 仅驻留内存，重启自动换新", 62);

        // 顶部开关与网卡选择
        var topWrap = new Panel { Dock = DockStyle.Top, Height = 96, Padding = new Padding(16, 10, 16, 4), BackColor = UiTheme.Bg };
        var topCard = new UiCard { Dock = DockStyle.Fill, HeaderText = "服务状态与网卡", ShowAccentBar = true };

        _enableCheck = new CheckBox
        {
            Text = "启用局域网手机遥控（默认关闭）",
            AutoSize = true,
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            Location = new Point(14, 30)
        };
        _enableCheck.CheckedChanged += (_, _) =>
        {
            if (_syncing) return;
            var target = _enableCheck.Checked;
            var ip = SelectedIpValue();
            var ok = _onToggle != null && _onToggle(target, ip);
            RefreshView(keepSelection: true);
            if (!ok)
            {
                _syncing = true;
                try { _enableCheck.Checked = _isRunning != null && _isRunning(); }
                finally { _syncing = false; }
            }
        };

        var ipLbl = new Label
        {
            Text = "局域网地址",
            AutoSize = true,
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(282, 33)
        };
        _ipCombo = new UiComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(358, 28), Width = 240 };
        UiTheme.StyleComboBox(_ipCombo);
        _ipCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_syncing || _isRunning == null || !_isRunning()) return;
            var ip = SelectedIpValue();
            var ok = true;
            if (!string.IsNullOrEmpty(ip)) ok = _onChangeIp != null && _onChangeIp(ip);
            // 失败时重新按已保存地址填充下拉，避免界面停留在未生效的新地址
            RefreshView(keepSelection: ok);
        };

        var refreshIpBtn = UiTheme.MakeButton("刷新网卡", UiButtonKind.Secondary, new Size(84, 28), new Point(608, 28));
        refreshIpBtn.Click += (_, _) => PopulateIps();

        _statusLabel = new Label
        {
            Text = "已关闭",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(14, 60),
            Size = new Size(680, 20),
            AutoEllipsis = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };

        topCard.Resize += (_, _) =>
        {
            refreshIpBtn.Left = topCard.ClientSize.Width - 14 - refreshIpBtn.Width;
            _ipCombo.Width = Math.Max(150, refreshIpBtn.Left - _ipCombo.Left - 8);
        };
        topCard.Controls.AddRange(new Control[] { _enableCheck, ipLbl, _ipCombo, refreshIpBtn, _statusLabel });
        topWrap.Controls.Add(topCard);

        // 中部左右两张二维码卡片
        var midWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 4, 16, 4), BackColor = UiTheme.Bg };
        var hostCard = BuildQrCard("主机链接（全部权限）", "可切歌 / 重播 / 暂停 / 音量 / 样式 / 浮窗 / 清空队列", "复制主机链接",
            out _hostQrBox, out _hostUrlBox, out _copyHostBtn,
            () => CopyUrl(_hostUrlBox.Text, "已复制主机链接"),
            () => UpdateQrImage(ref _hostQrBmp, _hostQrBox, _hostQrBox.Visible ? _hostQrText : ""));
        var adminCard = BuildQrCard("助播 / 受限链接（同 Wi-Fi，仅队列与点歌）", "只可查看、代点歌及单曲上移 / 下移 / 置顶 / 移除", "复制受限链接",
            out _adminQrBox, out _adminUrlBox, out _copyAdminBtn,
            () => CopyUrl(_adminUrlBox.Text, "已复制助播/受限链接"),
            () => UpdateQrImage(ref _adminQrBmp, _adminQrBox, _adminQrBox.Visible ? _adminQrText : ""));

        midWrap.Resize += (_, _) =>
        {
            var innerW = midWrap.ClientSize.Width - 32;
            var gap = 12;
            var cardW = Math.Max(260, (innerW - gap) / 2);
            var cardH = Math.Max(240, midWrap.ClientSize.Height - 8);
            hostCard.SetBounds(16, 4, cardW, cardH);
            adminCard.SetBounds(16 + cardW + gap, 4, cardW, cardH);
        };
        midWrap.Controls.Add(hostCard);
        midWrap.Controls.Add(adminCard);

        // 底部安全提示 + 操作按钮
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 88, BackColor = UiTheme.Surface, Padding = new Padding(16, 8, 16, 8) };
        bottom.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border, 1f);
            e.Graphics.DrawLine(pen, 0, 0, bottom.Width, 0);
        };

        var warnLabel = new Label
        {
            Text = "安全提示：仅限同一局域网，勿映射公网；防火墙仅允许「专用/家庭网络」；两张链接权限不同。\n受限链接仅限同 Wi-Fi 助播/副设备；只发给信任的人，泄露请点「换新链接」。",
            ForeColor = UiTheme.Warning,
            BackColor = Color.Transparent,
            Dock = DockStyle.Top,
            Height = 40
        };

        var btnBar = new Panel { Dock = DockStyle.Bottom, Height = 32, BackColor = Color.Transparent };
        _rotateBtn = UiTheme.MakeButton("换新链接", UiButtonKind.Secondary, new Size(92, 30));
        _rotateBtn.Dock = DockStyle.Left;
        _rotateBtn.Click += (_, _) =>
        {
            if (_isRunning == null || !_isRunning()) return;
            _onRotate?.Invoke();
            RefreshView(keepSelection: true);
            UiToast.ShowMessage("已换新主机与受限链接，旧二维码立即失效");
        };

        var closeBtn = UiTheme.MakeButton("关闭窗口（不停止服务）", UiButtonKind.Primary, new Size(168, 30));
        closeBtn.Dock = DockStyle.Right;
        closeBtn.Click += (_, _) => Close();
        CancelButton = closeBtn;

        btnBar.Controls.Add(_rotateBtn);
        btnBar.Controls.Add(closeBtn);
        bottom.Controls.Add(btnBar);
        bottom.Controls.Add(warnLabel);

        Controls.Add(midWrap);
        Controls.Add(topWrap);
        Controls.Add(bottom);
        Controls.Add(header);

        PopulateIps();
        RefreshView(keepSelection: true);
    }

    private UiCard BuildQrCard(
        string title,
        string desc,
        string copyText,
        out PictureBox qrBox,
        out TextBox urlBox,
        out UiButton copyBtn,
        Action onCopy,
        Action onLayout)
    {
        var card = new UiCard { HeaderText = title, ShowAccentBar = true };
        var descLbl = new Label
        {
            Text = desc,
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(14, 25),
            Size = new Size(300, 32),
            AutoEllipsis = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };

        var box = new PictureBox
        {
            Location = new Point(14, 60),
            Size = new Size(200, 200),
            SizeMode = PictureBoxSizeMode.CenterImage,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle
        };

        var urlFont = new Font("Consolas", 7.5f);
        _ownedFonts.Add(urlFont);
        var tb = new TextBox
        {
            ReadOnly = true,
            Multiline = true,
            WordWrap = true,
            ScrollBars = ScrollBars.None,
            Font = urlFont,
            BorderStyle = BorderStyle.None,
            BackColor = UiTheme.SurfaceAlt,
            ForeColor = UiTheme.TextPrimary
        };
        var urlHost = UiTheme.WrapInput(tb, new Point(14, 230), 260, 44);

        var btn = UiTheme.MakeButton(copyText, UiButtonKind.Secondary, new Size(96, 28), new Point(230, 268));
        btn.Click += (_, _) => onCopy?.Invoke();

        card.Resize += (_, _) =>
        {
            var cw = card.ClientSize.Width;
            var ch = card.ClientSize.Height;
            const int top = 60;
            const int urlH = 44;
            const int btnH = 28;
            const int bottomPad = 8;
            var avail = ch - top - urlH - btnH - bottomPad - 10;
            var qrSide = Math.Max(120, Math.Min(220, Math.Min(cw - 36, avail)));
            box.SetBounds(Math.Max(0, (cw - qrSide) / 2), top, qrSide, qrSide);
            btn.Location = new Point(cw - 14 - btn.Width, ch - bottomPad - btn.Height);
            var urlY = Math.Max(top + 40, ch - bottomPad - btnH - 4 - urlH);
            urlHost.SetBounds(14, urlY, Math.Max(120, cw - 28), urlH);
            descLbl.Width = Math.Max(120, cw - 28);
            onLayout?.Invoke();
        };

        card.Controls.AddRange(new Control[] { descLbl, box, urlHost, btn });
        qrBox = box;
        urlBox = tb;
        copyBtn = btn;
        return card;
    }

    private void PopulateIps()
    {
        var saved = _getSelectedIp != null ? _getSelectedIp() : "";
        var list = RemoteNetworkHelper.ListLanIpv4Addresses();
        _syncing = true;
        try
        {
            _ipCombo.Items.Clear();
            foreach (var item in list) _ipCombo.Items.Add(item);
            if (list.Count > 0)
            {
                var preferred = RemoteNetworkHelper.PickPreferredIp(list, saved);
                var idx = list.FindIndex(x => string.Equals(x.Ip, preferred, StringComparison.Ordinal));
                _ipCombo.SelectedIndex = idx >= 0 ? idx : 0;
            }
        }
        finally { _syncing = false; }
    }

    private string SelectedIpValue()
    {
        var item = _ipCombo.SelectedItem as RemoteLanAddress;
        return item != null ? item.Ip : "";
    }

    public void RefreshView(bool keepSelection = false)
    {
        if (IsDisposed) return;
        if (!keepSelection) PopulateIps();

        var running = _isRunning != null && _isRunning();
        var status = _getStatusText != null ? _getStatusText() : (running ? "运行中" : "已关闭");
        var hostUrl = running && _getHostUrl != null ? (_getHostUrl() ?? "") : "";
        var adminUrl = running && _getAdminUrl != null ? (_getAdminUrl() ?? "") : "";

        _syncing = true;
        try
        {
            _enableCheck.Checked = running;
        }
        finally { _syncing = false; }

        _statusLabel.Text = status;
        _statusLabel.ForeColor = running ? UiTheme.Success : (status.StartsWith("启动失败", StringComparison.Ordinal) ? UiTheme.Danger : UiTheme.TextSecondary);

        _hostUrlBox.Text = running ? hostUrl : "（服务未开启）";
        _adminUrlBox.Text = running ? adminUrl : "（服务未开启）";
        _copyHostBtn.Enabled = running && hostUrl.Length > 0;
        _copyAdminBtn.Enabled = running && adminUrl.Length > 0;
        _rotateBtn.Enabled = running;
        _hostQrText = running ? hostUrl : "";
        _adminQrText = running ? adminUrl : "";
        _hostQrBox.Visible = running;
        _adminQrBox.Visible = running;

        UpdateQrImage(ref _hostQrBmp, _hostQrBox, _hostQrText);
        UpdateQrImage(ref _adminQrBmp, _adminQrBox, _adminQrText);
    }

    private static void UpdateQrImage(ref Bitmap slot, PictureBox box, string content)
    {
        if (string.IsNullOrEmpty(content))
        {
            var oldSlot = slot;
            slot = null;
            box.Image = null;
            box.Tag = null;
            if (oldSlot != null) oldSlot.Dispose();
            return;
        }

        try
        {
            var matrix = QrCode.Encode(content);
            var n = matrix.GetLength(0);
            var quiet = QrCode.QuietZoneModules;
            var totalModules = n + quiet * 2;
            var targetPx = Math.Max(120, Math.Min(box.ClientSize.Width, box.ClientSize.Height));
            var scale = Math.Max(2, targetPx / totalModules);
            var side = totalModules * scale;
            if (slot != null && slot.Width == side && string.Equals(box.Tag as string, content, StringComparison.Ordinal))
                return;

            var bmp = new Bitmap(side, side);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.None;
                g.PixelOffsetMode = PixelOffsetMode.None;
                g.Clear(Color.White);
                using (var dark = new SolidBrush(Color.Black))
                {
                    for (var y = 0; y < n; y++)
                    {
                        for (var x = 0; x < n; x++)
                        {
                            if (matrix[y, x])
                                g.FillRectangle(dark, (x + quiet) * scale, (y + quiet) * scale, scale, scale);
                        }
                    }
                }
            }
            var old = slot;
            slot = bmp;
            box.Image = bmp;
            box.Tag = content;
            if (old != null) old.Dispose();
        }
        catch
        {
            box.Image = null;
            box.Tag = null;
        }
    }

    private static void CopyUrl(string url, string toast)
    {
        if (string.IsNullOrWhiteSpace(url) || url.StartsWith("（", StringComparison.Ordinal)) return;
        try
        {
            Clipboard.SetText(url);
            UiToast.ShowMessage(toast);
        }
        catch
        {
            UiToast.ShowMessage("复制失败，请手动选中文本复制", 2400, true);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (_hostQrBmp != null) { _hostQrBmp.Dispose(); _hostQrBmp = null; }
            if (_adminQrBmp != null) { _adminQrBmp.Dispose(); _adminQrBmp = null; }
            foreach (var f in _ownedFonts) { try { f.Dispose(); } catch { } }
            _ownedFonts.Clear();
        }
        base.Dispose(disposing);
    }
}
