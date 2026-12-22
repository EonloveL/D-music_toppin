using System.Collections.Generic;
using System.Drawing.Drawing2D;

namespace MusicToppin;

/// <summary>托盘左键快捷控制面板和主程序的解耦回调集合。</summary>
internal sealed class QuickPanelContext
{
    public Func<NowPlaying> GetNowPlaying;
    public Func<bool> GetHudVisible;
    public Func<bool> GetLocked;
    public Func<bool> GetOverlay;
    public Func<bool> GetTaskbarLyrics;
    public Func<bool> GetGreen;
    public Func<int> GetStyle;
    public Func<int> GetOpacity;
    public Func<int> GetVolume;
    public Func<int> GetAccentArgb;
    public Func<string> GetLiveSummary;
    public Func<bool> GetLiveConnected;

    public Action Prev;
    public Action Replay;
    public Action Next;
    public Action<int> PreviewVolume;
    public Action<int> CommitVolume;
    public Action ToggleVisible;
    public Action ToggleLock;
    public Action ToggleOverlay;
    /// <summary>复制 OBS 叠加层地址；返回 null 表示成功，非 null 为错误提示文案。</summary>
    public Func<string> CopyOverlayUrlSilent;
    public Action ToggleTaskbarLyrics;
    public Action ToggleGreen;
    public Action<int> SetStyle;
    public Action<int, int, int> ApplyColorPreset;
    public Action<int> PreviewOpacity;
    public Action<int> CommitOpacity;
    public Action OpenLiveConsole;
    public Action OpenWizard;
    public Action OpenFullMenu;
    public Action ConnectOrOpenLive;
}

/// <summary>
/// 托盘左键弹出的轻量深色快捷控制面板（失焦自动关闭并销毁，平时 0 常驻占用）。
/// </summary>
internal sealed class QuickControlPanel : Form
{
    private readonly QuickPanelContext _ctx;
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private readonly System.Windows.Forms.Timer _copyResetTimer;
    private readonly Label _titleLabel;
    private readonly Label _artistLabel;
    private readonly Label _volumeValue;
    private readonly UiSlider _volumeSlider;
    private readonly Label _opacityValue;
    private readonly UiSlider _opacitySlider;
    private readonly Panel _dotPanel;
    private readonly QuickToggleTile _tileShow;
    private readonly QuickToggleTile _tileLock;
    private readonly QuickToggleTile _tileOverlay;
    private readonly QuickToggleTile _tileLyrics;
    private readonly QuickToggleTile _tileGreen;
    private readonly QuickToggleTile _tileLive;
    private readonly UiButton _copyBtn;
    private readonly StylePreviewCard[] _styleCards = new StylePreviewCard[5];
    private readonly ColorSwatch[] _swatches = new ColorSwatch[5];

    private readonly List<Font> _ownedFonts = new List<Font>();
    private bool _volumeDirty;
    private bool _opacityDirty;
    private bool _syncingSliders;
    private bool _closingForMenu;
    private bool _closing;
    private bool _runtimeDisposed;

    private static readonly (string Name, int Accent, int Title, int Artist)[] ColorPresets =
    {
        ("默认红", unchecked((int)0xFFFF3B30), unchecked((int)0xFFF5F8FC), unchecked((int)0xFF9FB0C6)),
        ("霓虹青", unchecked((int)0xFF00E5FF), unchecked((int)0xFFE8FBFF), unchecked((int)0xFF8BD8E8)),
        ("薄荷绿", unchecked((int)0xFF00E676), unchecked((int)0xFFE8FFF1), unchecked((int)0xFF9BD9B8)),
        ("紫罗兰", unchecked((int)0xFFB388FF), unchecked((int)0xFFF3EDFF), unchecked((int)0xFFC5B8E8)),
        ("暖金",   unchecked((int)0xFFFFC107), unchecked((int)0xFFFFF8E1), unchecked((int)0xFFD7C9A3))
    };

    private static readonly string[] StyleNames = { "击杀播报", "极简", "环状", "守望先锋", "黑胶" };

    public QuickControlPanel(QuickPanelContext ctx)
    {
        _ctx = ctx ?? throw new ArgumentNullException(nameof(ctx));

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        DoubleBuffered = true;
        KeyPreview = true;
        BackColor = UiTheme.Bg;
        ForeColor = UiTheme.TextPrimary;
        Font = OwnedFont("Microsoft YaHei UI", 9f);
        ClientSize = new Size(372, 520);

        var initialVolume = Math.Max(0, Math.Min(100, _ctx.GetVolume != null ? _ctx.GetVolume() : 60));
        var initialOpacity = Math.Max(10, Math.Min(100, _ctx.GetOpacity != null ? _ctx.GetOpacity() : 96));

        // 1. 正在播放卡片
        var npCard = new UiCard
        {
            Location = new Point(14, 14),
            Size = new Size(344, 130)
        };

        _dotPanel = new Panel
        {
            Location = new Point(14, 19),
            Size = new Size(10, 10),
            BackColor = Color.Transparent
        };
        _dotPanel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var np = _ctx.GetNowPlaying != null ? _ctx.GetNowPlaying() : NowPlaying.Empty;
            var playing = np.HasSession && np.Playing;
            using var brush = new SolidBrush(playing ? UiTheme.Accent : UiTheme.TextMuted);
            e.Graphics.FillEllipse(brush, 1, 1, 8, 8);
        };

        _titleLabel = new Label
        {
            Text = "暂无播放",
            Font = OwnedFont(10.5f, FontStyle.Bold),
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            Location = new Point(30, 12),
            Size = new Size(300, 22)
        };

        _artistLabel = new Label
        {
            Text = "等待音乐播放或弹幕点歌…",
            Font = OwnedFont(8.5f),
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            Location = new Point(30, 34),
            Size = new Size(300, 18)
        };

        var prevBtn = UiTheme.MakeButton("⏮ 上一首", UiButtonKind.Secondary, new Size(100, 28), new Point(14, 60));
        SetButtonFont(prevBtn, 8.5f);
        prevBtn.Click += (_, _) => { _ctx.Prev?.Invoke(); RefreshState(); };

        var replayBtn = UiTheme.MakeButton("↻ 重播", UiButtonKind.Secondary, new Size(100, 28), new Point(122, 60));
        SetButtonFont(replayBtn, 8.5f);
        replayBtn.Click += (_, _) => { _ctx.Replay?.Invoke(); RefreshState(); };

        var nextBtn = UiTheme.MakeButton("下一首 ⏭", UiButtonKind.Primary, new Size(100, 28), new Point(230, 60));
        SetButtonFont(nextBtn, 8.5f);
        nextBtn.Click += (_, _) => { _ctx.Next?.Invoke(); RefreshState(); };

        var volCaption = new Label
        {
            Text = "音量",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Font = OwnedFont(8.5f),
            Location = new Point(14, 98),
            Size = new Size(34, 22),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _volumeSlider = new UiSlider
        {
            Minimum = 0,
            Maximum = 100,
            SmallChange = 5,
            LargeChange = 10,
            SnapOnDrag = true, // 音量按 5% 步进，减少拖动中实时 SetVolume 脚本调用
            Value = initialVolume,
            Location = new Point(48, 96),
            Size = new Size(236, 26),
            BackColor = UiTheme.Surface
        };
        _volumeValue = new Label
        {
            Text = _volumeSlider.Value + "%",
            ForeColor = UiTheme.AccentTextOnSurface,
            BackColor = Color.Transparent,
            Font = OwnedFont("Consolas", 8.8f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleRight,
            Location = new Point(286, 98),
            Size = new Size(44, 22)
        };
        _volumeSlider.ValueChanged += (_, _) =>
        {
            if (_syncingSliders) return;
            _volumeDirty = true;
            _volumeValue.Text = _volumeSlider.Value + "%";
            _ctx.PreviewVolume?.Invoke(_volumeSlider.Value);
        };

        npCard.Controls.AddRange(new Control[]
        {
            _dotPanel, _titleLabel, _artistLabel,
            prevBtn, replayBtn, nextBtn,
            volCaption, _volumeSlider, _volumeValue
        });

        // 2. 快捷开关 2x3 网格
        const int tileW = 109;
        const int tileH = 54;
        const int gapX = 8;
        const int gridY = 156;

        _tileShow = new QuickToggleTile("显示浮窗", "桌面悬浮") { Location = new Point(14, gridY), Size = new Size(tileW, tileH) };
        _tileShow.Click += (_, _) => { if (_tileShow.Blocked) return; _ctx.ToggleVisible?.Invoke(); RefreshState(); };

        _tileLock = new QuickToggleTile("锁定穿透", "游戏不吞鼠") { Location = new Point(14 + tileW + gapX, gridY), Size = new Size(tileW, tileH) };
        _tileLock.Click += (_, _) => { _ctx.ToggleLock?.Invoke(); RefreshState(); };

        _tileOverlay = new QuickToggleTile("OBS 叠加层", "浏览器源") { Location = new Point(14 + (tileW + gapX) * 2, gridY), Size = new Size(tileW, tileH) };
        _tileOverlay.Click += (_, _) => { if (_tileOverlay.Blocked) return; _ctx.ToggleOverlay?.Invoke(); RefreshState(); };

        var gridY2 = gridY + tileH + 8;
        _tileLyrics = new QuickToggleTile("任务栏歌词", "底部嵌入") { Location = new Point(14, gridY2), Size = new Size(tileW, tileH) };
        _tileLyrics.Click += (_, _) => { _ctx.ToggleTaskbarLyrics?.Invoke(); RefreshState(); };

        _tileGreen = new QuickToggleTile("绿幕模式", "色度抠像") { Location = new Point(14 + tileW + gapX, gridY2), Size = new Size(tileW, tileH) };
        _tileGreen.Click += (_, _) => { _ctx.ToggleGreen?.Invoke(); RefreshState(); };

        _tileLive = new QuickToggleTile("直播弹幕", "未连接") { Location = new Point(14 + (tileW + gapX) * 2, gridY2), Size = new Size(tileW, tileH) };
        _tileLive.Click += (_, _) =>
        {
            _closing = true;
            Close();
            _ctx.ConnectOrOpenLive?.Invoke();
        };

        // OBS 复制地址轻反馈按钮条
        _copyBtn = UiTheme.MakeButton("复制 OBS 叠加层地址", UiButtonKind.Secondary, new Size(344, 28), new Point(14, gridY2 + tileH + 8));
        SetButtonFont(_copyBtn, 8.5f);
        _copyBtn.Click += (_, _) =>
        {
            var error = _ctx.CopyOverlayUrlSilent != null ? _ctx.CopyOverlayUrlSilent() : "复制失败，请重试";
            _copyBtn.Text = error == null ? "✓ 已复制到剪贴板" : "✗ " + error;
            _copyResetTimer.Stop();
            _copyResetTimer.Start();
        };

        // 3. 所见即所得样式快选
        var styleLabel = new Label
        {
            Text = "外观样式",
            ForeColor = UiTheme.TextSecondary,
            Font = OwnedFont(8.8f, FontStyle.Bold),
            Location = new Point(16, 316),
            Size = new Size(120, 18)
        };

        for (var i = 0; i < 5; i++)
        {
            var styleIdx = i;
            var card = new StylePreviewCard(styleIdx, StyleNames[i])
            {
                Location = new Point(14 + i * 70, 338),
                Size = new Size(64, 54)
            };
            card.Click += (_, _) =>
            {
                _ctx.SetStyle?.Invoke(styleIdx);
                RefreshState();
            };
            _styleCards[i] = card;
            Controls.Add(card);
        }

        // 4. 主题色圆点 + 透明度滑块
        var colorCard = new UiCard
        {
            Location = new Point(14, 404),
            Size = new Size(344, 56)
        };

        var colorLabel = new Label
        {
            Text = "配色",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Font = OwnedFont(8.5f),
            Location = new Point(12, 17),
            Size = new Size(34, 22),
            TextAlign = ContentAlignment.MiddleLeft
        };
        colorCard.Controls.Add(colorLabel);

        for (var i = 0; i < ColorPresets.Length; i++)
        {
            var preset = ColorPresets[i];
            var swatch = new ColorSwatch(Color.FromArgb(preset.Accent), preset.Name)
            {
                Location = new Point(46 + i * 26, 16),
                Size = new Size(22, 22)
            };
            swatch.Click += (_, _) =>
            {
                _ctx.ApplyColorPreset?.Invoke(preset.Accent, preset.Title, preset.Artist);
                RefreshState();
                Invalidate(true);
            };
            _swatches[i] = swatch;
            colorCard.Controls.Add(swatch);
        }

        var opLabel = new Label
        {
            Text = "透明",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Font = OwnedFont(8.5f),
            Location = new Point(182, 17),
            Size = new Size(34, 22),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _opacitySlider = new UiSlider
        {
            Minimum = 10,
            Maximum = 100,
            SmallChange = 5,
            LargeChange = 10,
            Value = initialOpacity,
            Location = new Point(214, 15),
            Size = new Size(78, 26),
            BackColor = UiTheme.Surface
        };
        _opacityValue = new Label
        {
            Text = _opacitySlider.Value + "%",
            ForeColor = UiTheme.AccentTextOnSurface,
            BackColor = Color.Transparent,
            Font = OwnedFont("Consolas", 8.5f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleRight,
            Location = new Point(294, 17),
            Size = new Size(40, 22)
        };
        _opacitySlider.ValueChanged += (_, _) =>
        {
            if (_syncingSliders) return;
            _opacityDirty = true;
            _opacityValue.Text = _opacitySlider.Value + "%";
            _ctx.PreviewOpacity?.Invoke(_opacitySlider.Value);
        };
        colorCard.Controls.AddRange(new Control[] { opLabel, _opacitySlider, _opacityValue });

        // 5. 底栏入口
        var liveConsoleBtn = UiTheme.MakeButton("直播点歌台", UiButtonKind.Primary, new Size(122, 34), new Point(14, 472));
        liveConsoleBtn.Click += (_, _) =>
        {
            _closing = true;
            Close();
            _ctx.OpenLiveConsole?.Invoke();
        };

        var wizardBtn = UiTheme.MakeButton("上屏向导", UiButtonKind.Secondary, new Size(106, 34), new Point(144, 472));
        wizardBtn.Click += (_, _) =>
        {
            _closing = true;
            Close();
            _ctx.OpenWizard?.Invoke();
        };

        var moreBtn = UiTheme.MakeButton("更多菜单…", UiButtonKind.Secondary, new Size(100, 34), new Point(258, 472));
        moreBtn.Click += (_, _) =>
        {
            _closingForMenu = true;
            _closing = true;
            Close();
            _ctx.OpenFullMenu?.Invoke();
        };

        Controls.AddRange(new Control[]
        {
            npCard,
            _tileShow, _tileLock, _tileOverlay,
            _tileLyrics, _tileGreen, _tileLive,
            _copyBtn,
            styleLabel,
            colorCard,
            liveConsoleBtn, wizardBtn, moreBtn
        });

        _refreshTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _refreshTimer.Tick += (_, _) => RefreshState();

        _copyResetTimer = new System.Windows.Forms.Timer { Interval = 1500 };
        _copyResetTimer.Tick += (_, _) =>
        {
            _copyResetTimer.Stop();
            if (!IsDisposed) _copyBtn.Text = "复制 OBS 叠加层地址";
        };

        UiTheme.ApplyWindowChrome(this);
        PositionNearTray();
        RefreshState();
    }

    private Font OwnedFont(string family, float size, FontStyle style = FontStyle.Regular)
    {
        var f = new Font(family, size, style);
        _ownedFonts.Add(f);
        return f;
    }

    private Font OwnedFont(float size, FontStyle style = FontStyle.Regular)
    {
        return OwnedFont("Microsoft YaHei UI", size, style);
    }

    private void SetButtonFont(UiButton button, float size, FontStyle style = FontStyle.Regular)
    {
        if (button == null) return;
        var old = button.Font;
        var f = OwnedFont(size, style);
        button.Font = f;
        // UiButton 构造函数创建了自己的默认字体，覆盖前释放避免反复开面板累积 GDI 字体
        if (old != null && !ReferenceEquals(old, f) && !ReferenceEquals(old, Font) && !ReferenceEquals(old, Control.DefaultFont))
        {
            try { old.Dispose(); } catch { }
        }
    }

    private void PositionNearTray()
    {
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        var x = Math.Max(wa.Left + 8, wa.Right - Width - 12);
        var y = Math.Max(wa.Top + 8, wa.Bottom - Height - 12);
        Location = new Point(x, y);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        PositionNearTray(); // DPI 缩放后按实际窗口尺寸重新贴右下角
        Activate();
        _refreshTimer.Start();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (!_closingForMenu && !_closing && Visible && !IsDisposed) Close();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            _closing = true;
            Close();
            e.Handled = true;
            e.SuppressKeyPress = true;
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _closing = true;
        base.OnFormClosing(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.Bg);
        using var pen = new Pen(UiTheme.Border, 1f);
        g.DrawRectangle(pen, 0.5f, 0.5f, Width - 1f, Height - 1f);
    }

    public void RefreshState()
    {
        if (IsDisposed) return;

        _volumeValue.ForeColor = UiTheme.AccentTextOnSurface;
        _opacityValue.ForeColor = UiTheme.AccentTextOnSurface;

        // 外部快捷键/工具条改了音量或透明度时回填滑块；关闭时若检测到外部新值则不回写旧滑块值
        if (!_syncingSliders && _ctx.GetVolume != null && !_volumeSlider.Capture)
        {
            var v = Math.Max(0, Math.Min(100, _ctx.GetVolume()));
            if (_volumeSlider.Value != v)
            {
                _syncingSliders = true;
                try { _volumeSlider.Value = v; } finally { _syncingSliders = false; }
                _volumeDirty = false;
            }
            _volumeValue.Text = _volumeSlider.Value + "%";
        }
        if (!_syncingSliders && _ctx.GetOpacity != null && !_opacitySlider.Capture)
        {
            var o = Math.Max(10, Math.Min(100, _ctx.GetOpacity()));
            if (_opacitySlider.Value != o)
            {
                _syncingSliders = true;
                try { _opacitySlider.Value = o; } finally { _syncingSliders = false; }
                _opacityDirty = false;
            }
            _opacityValue.Text = _opacitySlider.Value + "%";
        }

        var np = _ctx.GetNowPlaying != null ? _ctx.GetNowPlaying() : NowPlaying.Empty;
        if (np.HasSession && !string.IsNullOrWhiteSpace(np.Title))
        {
            _titleLabel.Text = np.Title;
            var sub = string.IsNullOrWhiteSpace(np.Artist) ? "" : np.Artist;
            if (!string.IsNullOrWhiteSpace(np.Requester))
            {
                sub = string.IsNullOrEmpty(sub) ? ("点歌：" + np.Requester) : (sub + " · 点歌：" + np.Requester);
            }
            if (string.IsNullOrEmpty(sub)) sub = np.Playing ? "正在播放" : "已暂停";
            _artistLabel.Text = sub;
        }
        else
        {
            _titleLabel.Text = "暂无播放";
            _artistLabel.Text = "等待音乐播放或弹幕点歌…";
        }
        _dotPanel.Invalidate();

        var overlayOn = _ctx.GetOverlay != null && _ctx.GetOverlay();
        var liveOn = _ctx.GetLiveConnected != null && _ctx.GetLiveConnected();
        var liveText = _ctx.GetLiveSummary != null ? _ctx.GetLiveSummary() : "未连接";
        var curStyle = _ctx.GetStyle != null ? _ctx.GetStyle() : 0;
        var browserOnly = curStyle == 3;

        // 守望先锋模式只在浏览器源显示：浮窗开关与关闭叠加层都会被主程序拦截，改成明确禁用/说明态
        _tileShow.Blocked = browserOnly;
        _tileOverlay.Blocked = browserOnly;
        _tileShow.Active = !browserOnly && _ctx.GetHudVisible != null && _ctx.GetHudVisible();
        _tileShow.Subtitle = browserOnly ? "由浏览器源显示" : (_tileShow.Active ? "显示中" : "已隐藏");

        _tileLock.Active = _ctx.GetLocked != null && _ctx.GetLocked();
        _tileLock.Subtitle = _tileLock.Active ? "穿透锁定" : "编辑解锁";

        _tileOverlay.Active = overlayOn;
        _tileOverlay.Subtitle = browserOnly ? "守望先锋必需" : (overlayOn ? "运行中" : "已关闭");

        _tileLyrics.Active = _ctx.GetTaskbarLyrics != null && _ctx.GetTaskbarLyrics();
        _tileLyrics.Subtitle = _tileLyrics.Active ? "已开启" : "已关闭";

        _tileGreen.Active = _ctx.GetGreen != null && _ctx.GetGreen();
        _tileGreen.Subtitle = _tileGreen.Active ? "已开启" : "已关闭";

        _tileLive.Active = liveOn;
        _tileLive.Subtitle = string.IsNullOrWhiteSpace(liveText) ? (liveOn ? "已连接" : "点击连接") : liveText;

        for (var i = 0; i < _styleCards.Length; i++)
        {
            _styleCards[i].Selected = i == curStyle;
        }

        var curAccent = _ctx.GetAccentArgb != null ? _ctx.GetAccentArgb() : unchecked((int)0xFFFF3B30);
        for (var i = 0; i < _swatches.Length; i++)
        {
            _swatches[i].Selected = ColorPresets[i].Accent == curAccent;
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _refreshTimer.Stop();
        _copyResetTimer.Stop();

        if (_volumeDirty)
        {
            // 面板开着期间可能被音量热键等外部入口改过；检测到外部新值时不回写旧滑块值
            var current = _ctx.GetVolume != null ? _ctx.GetVolume() : _volumeSlider.Value;
            if (current == _volumeSlider.Value) _ctx.CommitVolume?.Invoke(_volumeSlider.Value);
        }
        if (_opacityDirty)
        {
            var current = _ctx.GetOpacity != null ? _ctx.GetOpacity() : _opacitySlider.Value;
            if (current == _opacitySlider.Value) _ctx.CommitOpacity?.Invoke(_opacitySlider.Value);
        }
        base.OnFormClosed(e);
    }

    private void StopRuntimeResources()
    {
        if (_runtimeDisposed) return;
        _runtimeDisposed = true;
        try { _refreshTimer?.Stop(); _refreshTimer?.Dispose(); } catch { }
        try { _copyResetTimer?.Stop(); _copyResetTimer?.Dispose(); } catch { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) StopRuntimeResources();
        base.Dispose(disposing);
        if (!disposing) return;
        foreach (var f in _ownedFonts)
        {
            try { f.Dispose(); } catch { }
        }
        _ownedFonts.Clear();
    }

    /// <summary>快捷开关胶囊卡片。</summary>
    private sealed class QuickToggleTile : Control
    {
        private bool _active;
        private bool _hover;
        private bool _blocked;
        private string _subtitle;

        public string TitleText { get; }
        public string Subtitle { get => _subtitle; set { if (_subtitle == value) return; _subtitle = value; Invalidate(); } }
        public bool Active { get => _active; set { if (_active == value) return; _active = value; Invalidate(); } }
        public bool Blocked
        {
            get => _blocked;
            set
            {
                if (_blocked == value) return;
                _blocked = value;
                _hover = false;
                Cursor = value ? Cursors.Default : Cursors.Hand;
                Invalidate();
            }
        }

        public QuickToggleTile(string title, string subtitle)
        {
            TitleText = title;
            _subtitle = subtitle;
            Cursor = Cursors.Hand;
            AccessibleName = title;
            AccessibleRole = AccessibleRole.PushButton;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e) { if (!_blocked) { _hover = true; Invalidate(); } base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : UiTheme.Bg);

            Color bg, border, fg, subFg, dotColor;
            if (_blocked)
            {
                bg = UiTheme.Surface;
                border = UiTheme.Border;
                fg = UiTheme.TextMuted;
                subFg = UiTheme.TextMuted;
                dotColor = UiTheme.TextMuted;
            }
            else if (_active)
            {
                bg = UiTheme.Blend(UiTheme.Accent, UiTheme.Surface, 0.16f);
                var accentOnSurface = UiTheme.AccentTextOnSurface;
                border = UiTheme.Blend(accentOnSurface, UiTheme.Border, 0.45f);
                // 按最终底色选深/浅文字，亮色主题（青/绿/金）上自动用深字，避免白字不可读
                fg = UiTheme.TextOnAccent(bg);
                subFg = fg;
                dotColor = fg;
            }
            else
            {
                bg = _hover ? UiTheme.SurfaceHover : UiTheme.SurfaceAlt;
                border = _hover ? UiTheme.BorderStrong : UiTheme.Border;
                fg = UiTheme.TextPrimary;
                subFg = UiTheme.TextSecondary;
                dotColor = UiTheme.TextMuted;
            }

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = UiTheme.RoundRect(rect, 7f))
            {
                using (var fill = new SolidBrush(bg)) g.FillPath(fill, path);
                using (var pen = new Pen(border, 1f)) g.DrawPath(pen, path);
            }

            using (var dot = new SolidBrush(dotColor))
                g.FillEllipse(dot, 10, 12, 6, 6);

            using var titleFont = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold);
            using var subFont = new Font("Microsoft YaHei UI", 7.8f);
            TextRenderer.DrawText(g, TitleText, titleFont, new Rectangle(20, 7, Width - 26, 18),
                fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, _subtitle ?? "", subFont, new Rectangle(10, 29, Width - 18, 17),
                subFg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>纯 GDI+ 绘制的微型样式示意缩略卡（零图片资源）。</summary>
    private sealed class StylePreviewCard : Control
    {
        private readonly int _style;
        private readonly string _label;
        private bool _selected;
        private bool _hover;

        public bool Selected { get => _selected; set { if (_selected == value) return; _selected = value; Invalidate(); } }

        public StylePreviewCard(int style, string label)
        {
            _style = style;
            _label = label;
            Cursor = Cursors.Hand;
            AccessibleName = label;
            AccessibleRole = AccessibleRole.ListItem;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : UiTheme.Bg);

            var accent = UiTheme.AccentTextOnSurface;
            var bg = _selected ? UiTheme.SurfaceAlt : (_hover ? UiTheme.SurfaceAlt : UiTheme.Surface);
            var border = _selected ? accent : (_hover ? UiTheme.BorderStrong : UiTheme.Border);

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = UiTheme.RoundRect(rect, 6f))
            {
                using (var fill = new SolidBrush(bg)) g.FillPath(fill, path);
                using (var pen = new Pen(border, _selected ? 1.5f : 1f)) g.DrawPath(pen, path);
            }
            using var accentBrush = new SolidBrush(accent);
            using var cardBrush = new SolidBrush(Color.FromArgb(62, 72, 92));
            using var dimBrush = new SolidBrush(Color.FromArgb(44, 52, 68));

            switch (_style)
            {
                case 0: // 击杀播报：主卡 + 左强调条 + 下方两张灰卡
                    g.FillRectangle(cardBrush, 10, 8, 44, 13);
                    g.FillRectangle(accentBrush, 10, 8, 3, 13);
                    g.FillRectangle(dimBrush, 18, 23, 36, 5);
                    g.FillRectangle(dimBrush, 26, 30, 28, 4);
                    break;
                case 1: // 极简：单条卡片
                    g.FillRectangle(cardBrush, 8, 16, 48, 12);
                    g.FillRectangle(accentBrush, 8, 16, 3, 12);
                    g.FillRectangle(dimBrush, 14, 20, 28, 4);
                    break;
                case 2: // 环状：弧形 + 三张小卡
                    using (var arcPen = new Pen(Color.FromArgb(80, accent), 1.5f))
                        g.DrawArc(arcPen, 6, 12, 52, 34, 200, 140);
                    g.FillRectangle(dimBrush, 7, 19, 13, 8);
                    g.FillRectangle(cardBrush, 23, 11, 18, 10);
                    g.FillRectangle(accentBrush, 23, 11, 18, 2);
                    g.FillRectangle(dimBrush, 44, 19, 13, 8);
                    break;
                case 3: // 守望先锋：底部圆环 + 左右卡片 + 歌词线
                    using (var ringPen = new Pen(accent, 1.8f))
                        g.DrawEllipse(ringPen, 25, 13, 14, 14);
                    g.FillRectangle(cardBrush, 8, 16, 14, 8);
                    g.FillRectangle(cardBrush, 42, 16, 14, 8);
                    g.FillRectangle(dimBrush, 16, 30, 32, 3);
                    break;
                case 4: // 黑胶：黑胶盘 + 信息条
                    g.FillRectangle(cardBrush, 8, 9, 48, 24);
                    using (var disc = new SolidBrush(Color.FromArgb(20, 22, 28)))
                        g.FillEllipse(disc, 12, 13, 16, 16);
                    g.FillEllipse(accentBrush, 17, 18, 6, 6);
                    g.FillRectangle(dimBrush, 32, 15, 18, 3);
                    g.FillRectangle(dimBrush, 32, 21, 14, 3);
                    g.FillRectangle(accentBrush, 32, 27, 12, 2);
                    break;
            }

            using var font = new Font("Microsoft YaHei UI", 7.5f, _selected ? FontStyle.Bold : FontStyle.Regular);
            TextRenderer.DrawText(g, _label, font, new Rectangle(2, 35, Width - 4, 16),
                _selected ? Color.White : UiTheme.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>圆形配色预设按钮。</summary>
    private sealed class ColorSwatch : Control
    {
        private readonly Color _color;
        private bool _selected;
        private bool _hover;

        public bool Selected { get => _selected; set { if (_selected == value) return; _selected = value; Invalidate(); } }

        public ColorSwatch(Color color, string name)
        {
            _color = color;
            AccessibleName = name;
            AccessibleRole = AccessibleRole.PushButton;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : UiTheme.Surface);

            if (_selected || _hover)
            {
                using var ring = new Pen(_selected ? Color.White : UiTheme.BorderStrong, 1.5f);
                g.DrawEllipse(ring, 1.5f, 1.5f, Width - 3f, Height - 3f);
            }
            using var fill = new SolidBrush(_color);
            g.FillEllipse(fill, 4.5f, 4.5f, Width - 9f, Height - 9f);
        }
    }
}
