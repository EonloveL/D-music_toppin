using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace MusicToppin;

internal sealed class TrayApp : ApplicationContext
{
    private readonly AppSettings _settings;
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu;
    private readonly HudForm _hud;
    private readonly SynchronizationContext _ui;
    private readonly int _uiThreadId;
    private readonly NowPlayingService? _service;
    private readonly System.Windows.Forms.Timer _idleTimer;
    private readonly System.Windows.Forms.Timer _relockTimer;
    private System.Windows.Forms.Timer _qqRefreshTimer;

    private readonly System.Windows.Forms.Timer? _demoTimer;
    private readonly bool _demo;
    private int _demoIndex;
    private DateTime _demoStart = DateTime.UtcNow;
    private string _demoPrevTitle = "";
    private string _demoPrevArtist = "";
    private int _demoPlayed;

    private NowPlaying _latest = NowPlaying.Empty;
    private DateTime _lastSessionUtc = DateTime.UtcNow;
    private TaskbarLyricsHost _taskbarLyrics;
    private readonly ViewerPresenceTracker _viewerPresence = new ViewerPresenceTracker();
    private long _presenceRoomId;
    private QueueManagerForm _queueManager;
    private BlacklistForm _blacklistForm;
    private readonly SongBlacklist _blacklist = new SongBlacklist();
    private RequestHistoryForm _requestHistoryForm;
    private RequestStatsForm _requestStatsForm;
    private readonly RequestHistoryStore _requestHistory = new RequestHistoryStore();
    private readonly RequestStatsLogStore _requestStatsLog = new RequestStatsLogStore();
    private string _currentLiveSessionId = "";
    private DateTime? _currentLiveStartUtc;
    private int _requestResultEpoch;
    private DateTime _lastBlacklistNoticeUtc = DateTime.MinValue;
    private ToolStripMenuItem _itemBlacklistMenu;
    private ToolStripMenuItem _itemBlacklistCurrent;
    private ToolStripMenuItem _itemDurationLimitMenu;
    private readonly LocalLibrary _localLibrary = new LocalLibrary();
    private LocalAudioServer _localAudioServer;
    private LocalLibraryForm _localLibraryForm;
    private ToolStripMenuItem _itemLocalLibraryMenu;
    private RequestCommandForm _requestCommandForm;
    private readonly VinylCoverCache _coverCache = new VinylCoverCache();
    private string _coverKey = "";
    private int _coverGeneration;
    private int _coverNonce;
private readonly CoverNonceSequence _coverNonceSeq = new CoverNonceSequence();
    private volatile byte[] _coverBytes;
    private QuickControlPanel _quickPanel;
    private readonly TrayClickState _trayClickState = new TrayClickState();
    private IMessageFilter _trayClickFilter;
    private LiveConsoleForm _liveConsole;
    private HudEditToolbar _editToolbar;
    private System.Windows.Forms.Timer _trayClickTimer;
    private ToolStripMenuItem _itemThemeDark;
    private ToolStripMenuItem _itemThemeLight;
    private ToolStripMenuItem _itemThemeSystem;
    private ThemeBroadcastWindow _themeBroadcastWindow;
    private bool _pendingSystemThemeSync;

    private readonly ToolStripMenuItem _itemShow;
    private readonly ToolStripMenuItem _itemLock;
    private readonly ToolStripMenuItem _itemGreen;
    private readonly ToolStripMenuItem _itemCompact;
    private readonly ToolStripMenuItem _itemKillfeed;
    private readonly ToolStripMenuItem _itemRing;
    private readonly ToolStripMenuItem _itemOverwatch;
    private readonly ToolStripMenuItem _itemVinyl;
    private readonly ToolStripMenuItem[] _extStyleItems = new ToolStripMenuItem[HudStyleInfo.StyleCount];
    private bool _extStyleTipShown;
    private ToolStripMenuItem _itemSafeMedia;
    private ToolStripMenuItem _itemTaskbarLyrics;
    private ToolStripMenuItem _taskbarLyricsMenu;
    private readonly ToolStripMenuItem _itemAutoStart;

    private static readonly (string Title, string Artist, int Seconds)[] DemoTracks =
    {
        ("夜に駆ける（向夜晚奔去／Yoru ni Kakeru）", "YOASOBI · Ayase / 幾田りら", 198),
        ("起风了", "买辣椒也用券", 325),
        ("Lemon", "米津玄師", 255),
        ("春不晚（完整版）", "张叶蕾", 214),
        ("群青", "YOASOBI", 264)
    };

    private readonly bool _demoFast;

    public TrayApp(bool demo, bool demoFast)
    {
        _demo = demo;
        _demoFast = demoFast;
        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _uiThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId;
        _settings = AppSettings.Load();
        UiTheme.SetThemeMode(_settings.UiThemeMode);
        _queue.MaxPerRequester = _settings.MaxPerRequester;
        _queue.StrictDedupe = _settings.StrictSongDedupe;
        SongRequestParser.ActiveCommands = RequestCommandConfig.FromPersisted(
            _settings.RequestPrimaryCommand, _settings.RequestCommandAliases);
        LoadMultiPlaylistFromSettings();
        Bilibili.VideoQuality = Bilibili.ClampVideoQuality(_settings.VideoQuality);
        _blacklist.LoadFromFile();
        _requestHistory.LoadFromFile();
        try
        {
            var statsLoadResult = _requestStatsLog.LoadFromFile();
            // 仅当磁盘日志本来就不存在（首次升级启用）才从滚动历史导入种子；读盘失败/损坏/空文件绝不覆盖原盘
            if (statsLoadResult == RequestStatsLoadResult.FileNotFound && _requestHistory.Count > 0)
            {
                _requestStatsLog.SeedFromHistoryIfEmpty(_requestHistory.Snapshot());
                _requestStatsLog.SaveToFile();
            }
        }
        catch (Exception ex)
        {
            Logger.Write("request stats startup load: " + ex.Message);
        }
        _localLibrary.LoadIndex();
        _localAudioServer = new LocalAudioServer(_localLibrary);
        SongResolvers.LocalLibrary = _localLibrary;
        SongResolvers.LocalUrlProvider = track =>
        {
            if (track == null || string.IsNullOrEmpty(track.Path) || !File.Exists(track.Path)) return "";
            return _localAudioServer != null ? _localAudioServer.UrlForTrack(track.Id) : "";
        };
        SongResolvers.LocalMode = _settings.LocalLibraryMode;
        SongResolvers.LocalFallbackExplicitPlatform = _settings.LocalFallbackExplicitPlatform;

        Logger.Write("args: " + string.Join(" | ", Environment.GetCommandLineArgs()));
        Logger.Write("version: " + Updater.CurrentVersionText + " (page v" + OverlayState.PageVersion + ")");
        VideoCache.CleanupOld();

        // 曲源登录态：cookie 存注册表，启动时装回静态字段
        Netease.Cookie = _settings.NeteaseCookie ?? "";
        QQMusic.Cookie = _settings.QQMusicCookie ?? "";
        QQMusic.Uin = _settings.QQMusicUin ?? "";
        QQMusic.ClientLoggedIn = false; // 延迟到后台检测，避免启动时同步读 cookie 库
        QQMusic.ClientPlayable = false;
        WindowPlayers.MediaKeysEnabled = !_settings.DisableMediaKeys;
        _noBiliLogin = Environment.GetCommandLineArgs().Any(a => a.Equals("--no-bili-login", StringComparison.OrdinalIgnoreCase));
        BilibiliLive.WsNoCookie = Environment.GetCommandLineArgs().Any(a => a.Equals("--ws-no-cookie", StringComparison.OrdinalIgnoreCase));
        BilibiliLive.Cookie = _noBiliLogin ? "" : (_settings.BilibiliCookie ?? "");
        Logger.Write("bilibili cookie: len=" + BilibiliLive.Cookie.Length + " uidSetting=" + (_settings.BilibiliUid ?? ""));

        if (!string.IsNullOrWhiteSpace(_settings.BilibiliCookie) && ParseUid(_settings.BilibiliUid) == 0)
        {
            var savedCookie = _settings.BilibiliCookie;
            Task.Run(() => FetchBilibiliUid(savedCookie)).ContinueWith(task =>
            {
                var uid = task.Result;
                Logger.Write("bilibili uid backfill: " + uid);
                if (uid <= 0) return;

                _settings.BilibiliUid = uid.ToString();
                _settings.Save();
                _ui.Post(_ => { if (_danmaku != null) _danmaku.Uid = uid; }, null);
            });
        }
        Logger.Write("sources: netease=" + (Netease.IsLoggedIn ? "logged in" : "guest") +
                     ", qq=" + (QQMusic.IsLoggedIn ? "logged in" : "guest"));

        _hud = new HudForm();
        UiToast.InvokeTarget = _hud;
        _themeBroadcastWindow = new ThemeBroadcastWindow(OnSystemThemeBroadcast);
        // 0–12 统一样式初始化：保证重启后桌面浮窗、菜单勾选与浏览器源一致
        _hud.SetStyle(_settings.Style);
        if (_settings.Style == 4 && string.IsNullOrEmpty(_settings.Anchor) && _settings.X < 0 && _settings.Y < 0)
        {
            _settings.Anchor = "top";
            _settings.Save();
        }
        _hud.SetGreen(_settings.Green);
        _hud.SetLocked(_settings.Locked);
        _hud.SetEditing(!_settings.Locked);
        _hud.PrevRequested += () => _ = SkipAsync(previous: true);
        _hud.NextRequested += () => _ = SkipAsync(previous: false);
        _hud.ToggleLockRequested += ToggleLock;
        _hud.MenuRequested += ShowMenuAtCursor;
        _hud.HotkeyPressed += OnHotkey;
        _hud.DragFinished += () =>
        {
            _anchor = "";
            _settings.Anchor = "";

            // 先夹回工作区，再按最终位置判断贴边方向
            var clamped = ClampToWorkArea(_hud.Bounds);
            _hud.Location = clamped.Location;
            UpdateRingSide();
            UpdateVinylDirection();

            // 环状方向可能改变窗口尺寸，再夹一次
            if (_hud.IsRing) _hud.Location = ClampToWorkArea(_hud.Bounds).Location;

            _settings.X = _hud.Left;
            _settings.Y = _hud.Top;
            _settings.Save();
            RefreshOverlaySnapshot();
        };
        _hud.SizeChanged += (_, _) =>
        {
            if (!string.IsNullOrEmpty(_anchor)) MoveHudTo(_anchor, fromUser: false);
            RepositionEditToolbar();
        };
        _hud.LocationChanged += (_, _) =>
        {
            RepositionEditToolbar();
            if (_overlay != null && !_hud.IsOffscreen && !_reanchoring &&
                HudStyleInfo.SupportsOverlayPositionSync(_settings.Style))
            {
                var nowUtc = DateTime.UtcNow;
                if ((nowUtc - _lastHudPosSyncUtc).TotalMilliseconds >= 80)
                {
                    _lastHudPosSyncUtc = nowUtc;
                    RefreshOverlaySnapshot();
                }
            }
        };

        PlaceHud();

        _itemShow = new ToolStripMenuItem("显示浮窗", null, (_, _) => ToggleVisible()) { Checked = _settings.Visible && !BrowserOnly(_settings.Style) };
        _itemLock = new ToolStripMenuItem("锁定浮窗（鼠标穿透）", null, (_, _) => ToggleLock()) { Checked = _settings.Locked };
        _itemGreen = new ToolStripMenuItem("绿幕模式（直播采集）", null, (_, _) => ToggleGreen()) { Checked = _settings.Green };
        _itemKillfeed = new ToolStripMenuItem("击杀播报", null, (_, _) => SetStyle(0)) { Checked = _settings.Style == 0 };
        _itemCompact = new ToolStripMenuItem("极简", null, (_, _) => SetStyle(1)) { Checked = _settings.Style == 1 };
        _itemRing = new ToolStripMenuItem("环状毛玻璃（新）", null, (_, _) => SetStyle(2)) { Checked = _settings.Style == 2 };
        _itemOverwatch = new ToolStripMenuItem("守望先锋模式（显示歌词）", null, (_, _) => SetStyle(3)) { Checked = _settings.Style == 3 };
        _itemVinyl = new ToolStripMenuItem("黑胶卡片", null, (_, _) => SetStyle(4)) { Checked = _settings.Style == 4 };
        _itemAutoStart = new ToolStripMenuItem("开机自启", null, (_, _) => ToggleAutoStart()) { Checked = _settings.AutoStart };

        _itemWizard = new ToolStripMenuItem("上屏向导…", null, (_, _) => ShowWizard());
        _itemCheckUpdate = new ToolStripMenuItem("检查更新…", null, (_, _) => CheckForUpdates(manual: true));
        _itemPlayBv = new ToolStripMenuItem("点歌测试（播放 BV）…", null, (_, _) => PromptAndPlayBv());
        _itemStopPlay = new ToolStripMenuItem("停止播放", null, (_, _) => StopAllPlayback());

        _liveStatus = new ToolStripMenuItem("未连接直播间") { Enabled = false };
        _itemLiveDiag = new ToolStripMenuItem("直播间状态…", null, (_, _) => ShowLiveStatus());
        _itemRequestPolicy = BuildRequestPolicyMenu();
        _itemSkipPolicy = BuildSkipPolicyMenu();
        _itemRemovePolicy = BuildRemovePolicyMenu();
        _itemSessionRefresh = BuildSessionRefreshMenu();
        _itemLiveConnect = new ToolStripMenuItem("连接直播间…", null, (_, _) => PromptLiveRoom());
        _itemLiveDisconnect = new ToolStripMenuItem("断开直播间", null, (_, _) => DisconnectLive()) { Enabled = false };
        _itemBiliLogin = new ToolStripMenuItem("B 站：登录（扫码，弹幕用）…", null, (_, _) => LoginBilibili());
        _itemBiliLogout = new ToolStripMenuItem("B 站：退出登录", null, (_, _) => LogoutBilibili());
        _itemQueueNext = new ToolStripMenuItem("队列：空", null, (_, _) => StartNextQueuedSong()) { Enabled = false };
        _itemQueueClear = new ToolStripMenuItem("清空点歌队列", null, (_, _) => ClearQueue()) { Enabled = false };
        _itemQueueList = new ToolStripMenuItem("点歌队列：空");
        _itemQueueList.DropDownOpening += (_, _) => RebuildQueueList();
        _itemLiveToast = new ToolStripMenuItem("点歌/播放时弹气泡提示（默认关闭）", null, (_, _) => ToggleLiveToast()) { Checked = _settings.LiveToast };
        _itemSuperChat = new ToolStripMenuItem("直播画面显示付费留言（SC）", null, (_, _) => ToggleSuperChat()) { Checked = _settings.SuperChatEnabled };
        _itemSuperChatRequest = new ToolStripMenuItem("付费留言可点歌（自动插队优先播放）", null, (_, _) => ToggleSuperChatRequest()) { Checked = _settings.SuperChatRequest };
        _itemGiftPriority = new ToolStripMenuItem("本场送礼观众下一次点歌自动插队", null, (_, _) => ToggleGiftPriority()) { Checked = _settings.GiftPriorityEnabled };

        var liveMenu = new ToolStripMenuItem("弹幕点歌");
        liveMenu.DropDownItems.AddRange(new ToolStripItem[]
        {
            _itemLiveConnect,
            _itemLiveDisconnect,
            _itemBiliLogin,
            _itemBiliLogout,
            new ToolStripSeparator(),
            _liveStatus,
            _itemLiveDiag,
            _itemQueueList,
            _itemBlacklistMenu = BuildBlacklistMenu(),
            new ToolStripMenuItem("点歌历史追溯（快捷拉黑）…", null, (_, _) => ShowRequestHistoryForm()),
            new ToolStripMenuItem("点歌数据统计与 AI 报告…", null, (_, _) => ShowRequestStatsForm()),
            _itemDurationLimitMenu = BuildDurationLimitMenu(),
            _itemLocalLibraryMenu = BuildLocalLibraryMenu(),
            new ToolStripMenuItem("点歌口令与别名设置…", null, (_, _) => ShowRequestCommandForm()),
            _itemRequestPolicy,
            _itemSkipPolicy,
            _itemRemovePolicy,
            _itemMaxPerRequesterMenu = BuildMaxPerRequesterMenu(),
            _itemAwaySkipMenu = BuildAwaySkipMenu(),
            _itemSessionRefresh,
            new ToolStripSeparator(),
            _itemSuperChat,
            _itemSuperChatRequest,
            _itemGiftPriority,
            _itemLiveToast
        });

        // 托盘根菜单也放一份权限入口：直播中不用展开两层就能随时切回「所有人」
        _permissionMenu = new ToolStripMenuItem("弹幕权限（点歌 / 切歌）");
        _permissionMenu.DropDownItems.Add(BuildRequestPolicyMenu());
        _permissionMenu.DropDownItems.Add(BuildSkipPolicyMenu());
        _permissionMenu.DropDownItems.Add(BuildVoteSkipMenu());
        _permissionMenu.DropDownOpening += (_, _) => UpdatePermissionMenuText();
        UpdatePermissionMenuText();

        _itemNeteaseLogin = new ToolStripMenuItem("网易云：登录（扫码 / 手机号）…", null, (_, _) => LoginNetease());
        _itemNeteaseLogout = new ToolStripMenuItem("网易云：退出登录", null, (_, _) => LogoutNetease());
        _itemQqSync = new ToolStripMenuItem("QQ 音乐：从官方客户端同步登录", null, (_, _) => SyncQQMusicFromClient());
        _itemQqLogin = new ToolStripMenuItem("QQ 音乐：登录（QQ / 微信扫码）…", null, (_, _) => LoginQQMusic());
        _itemQqLogout = new ToolStripMenuItem("QQ 音乐：退出登录", null, (_, _) => LogoutQQMusic());
        _neteaseStatus = new ToolStripMenuItem("网易云：未登录（游客曲库）") { Enabled = false };
        _qqStatus = new ToolStripMenuItem("QQ 音乐：未登录（只能搜索）") { Enabled = false };

        _itemNeteaseSync = new ToolStripMenuItem("网易云：从官方客户端同步登录（推荐）", null, (_, _) => SyncNeteaseFromClient());
        _itemPlayerCheck = new ToolStripMenuItem("播放器检查…", null, (_, _) => ShowPlayerCheck());

        var sourceMenu = new ToolStripMenuItem("曲源（登录）");
        sourceMenu.DropDownItems.AddRange(new ToolStripItem[]
        {
            _itemNeteaseSync,
            _itemNeteaseLogin,
            _neteaseStatus,
            _itemNeteaseLogout,
            new ToolStripSeparator(),
            _itemQqSync,
            _itemQqLogin,
            _qqStatus,
            _itemQqLogout,
            new ToolStripSeparator(),
            _itemPlayerCheck
        });
        _itemOverlay = new ToolStripMenuItem("直播叠加层（OBS 浏览器源）", null, (_, _) => ToggleOverlay()) { Checked = _settings.Overlay };
        _itemOffscreen = new ToolStripMenuItem("离屏采集（窗口采集用）", null, (_, _) => ToggleOffscreen()) { Checked = _settings.CaptureOffscreen };
        _itemOccluded = new ToolStripMenuItem("遮挡模式（压在其他窗口后面）", null, (_, _) => ToggleOccluded()) { Checked = _settings.CaptureOccluded };
        _itemCopyOverlay = new ToolStripMenuItem("复制叠加层地址", null, (_, _) => CopyOverlayUrl("")) { Enabled = false };
        _itemCopyVideo = new ToolStripMenuItem("复制视频小窗地址", null, (_, _) => CopyOverlayUrl("video")) { Enabled = false };
        _itemCopyCompact = new ToolStripMenuItem("复制守望先锋紧凑源地址（?ow=compact）", null, (_, _) => CopyOverlayUrl("?ow=compact")) { Enabled = false };


        var styleMenu = new ToolStripMenuItem("样式");
        styleMenu.DropDownItems.Add(_itemKillfeed);
        styleMenu.DropDownItems.Add(_itemCompact);
        styleMenu.DropDownItems.Add(_itemRing);
        styleMenu.DropDownItems.Add(_itemOverwatch);
        styleMenu.DropDownItems.Add(_itemVinyl);
        styleMenu.DropDownItems.Add(new ToolStripSeparator());
        for (var si = 5; si <= HudStyleInfo.MaxStyle; si++)
        {
            var styleId = si;
            var mi = new ToolStripMenuItem(HudStyleInfo.GetName(styleId), null, (_, _) => SetStyle(styleId))
            {
                Checked = _settings.Style == styleId
            };
            _extStyleItems[styleId] = mi;
            styleMenu.DropDownItems.Add(mi);
        }
        styleMenu.DropDownItems.Add(new ToolStripSeparator());
        styleMenu.DropDownItems.Add(BuildVinylDirectionMenu());
        styleMenu.DropDownItems.Add(new ToolStripMenuItem("下播感谢模式设置…", null, (_, _) => ShowOutroSettingsForm()));
        styleMenu.DropDownItems.Add(BuildLyricsThemeMenu());
        styleMenu.DropDownItems.Add(BuildAlignMenu());
        _itemLyricsEnabled = new ToolStripMenuItem("浏览器源显示歌词（极简除外）", null, (_, _) => ToggleLyricsEnabled()) { Checked = _settings.LyricsEnabled };
        _itemQueueListOverlay = new ToolStripMenuItem("浏览器源显示点歌列表", null, (_, _) => ToggleQueueList()) { Checked = _settings.QueueListEnabled };
        _itemOverlayHudPosSync = new ToolStripMenuItem("同步桌面浮窗位置到大画布源（守望先锋除外）", null, (_, _) => ToggleOverlayHudPosSync()) { Checked = _settings.OverlayHudPosSync };
        styleMenu.DropDownItems.Add(_itemLyricsEnabled);
        styleMenu.DropDownItems.Add(new ToolStripMenuItem("歌词样式…", null, (_, _) => ShowLyricStyleDialog()));
        styleMenu.DropDownItems.Add(_itemQueueListOverlay);
        styleMenu.DropDownItems.Add(_itemOverlayHudPosSync);
        styleMenu.DropDownItems.Add(BuildQueueListMenu());

        var interactMenu = new ToolStripMenuItem("击杀互动");
        _itemKillEnable = new ToolStripMenuItem("启用击杀互动", null, (_, _) => ToggleKillInteraction()) { Checked = _settings.KillInteraction };
        _itemKillRegion = new ToolStripMenuItem("框选击杀提示区域…", null, (_, _) => PickKillRegion());
        _itemKillTemplate = new ToolStripMenuItem("抓取击杀模板（击杀提示出现时点）", null, (_, _) => CaptureKillTemplate());
        var killTest = new ToolStripMenuItem("测试触发一次击杀互动", null, (_, _) => { if (_killDetector != null) _killDetector.Test(); else OnKillDetected(); });
        var killThresholdMenu = new ToolStripMenuItem("匹配灵敏度");
        foreach (var threshold in new[] { 60, 70, 80, 90 })
        {
            var value = threshold;
            var item = new ToolStripMenuItem(value + "%", null, (_, _) =>
            {
                _settings.KillThreshold = value;
                _settings.Save();
                if (_killDetector != null) _killDetector.ThresholdPercent = value;
                foreach (ToolStripMenuItem sibling in killThresholdMenu.DropDownItems) sibling.Checked = sibling.Text == value + "%";
            }) { Checked = _settings.KillThreshold == value };
            killThresholdMenu.DropDownItems.Add(item);
        }
        _itemBeatSync = new ToolStripMenuItem("音乐律动（呼吸/节拍跟随 BPM）", null, (_, _) => ToggleBeatSync()) { Checked = _settings.BeatSync };
        interactMenu.DropDownItems.Add(_itemBeatSync);
        interactMenu.DropDownItems.Add(_itemKillEnable);
        interactMenu.DropDownItems.Add(_itemKillRegion);
        interactMenu.DropDownItems.Add(_itemKillTemplate);
        interactMenu.DropDownItems.Add(killTest);
        interactMenu.DropDownItems.Add(killThresholdMenu);

        var spotifyMenu = new ToolStripMenuItem("Spotify 点歌");
        spotifyMenu.DropDownItems.Add(new ToolStripMenuItem("Spotify 设置 / 登录…", null, (_, _) => ShowSpotifySetup()));
        spotifyMenu.DropDownItems.Add(new ToolStripMenuItem("检查 Spotify 状态", null, async (_, _) => await CheckSpotifyStatusAsync()));
        spotifyMenu.DropDownItems.Add(new ToolStripMenuItem("退出 Spotify 登录", null, (_, _) => LogoutSpotify()));

        _colorMenu = BuildColorMenu();

        var positionMenu = new ToolStripMenuItem("位置");
        positionMenu.DropDownItems.Add(new ToolStripMenuItem("左上", null, (_, _) => MoveHudTo("tl")));
        positionMenu.DropDownItems.Add(new ToolStripMenuItem("右上", null, (_, _) => MoveHudTo("tr")));
        positionMenu.DropDownItems.Add(new ToolStripMenuItem("左下", null, (_, _) => MoveHudTo("bl")));
        positionMenu.DropDownItems.Add(new ToolStripMenuItem("右下", null, (_, _) => MoveHudTo("br")));
        positionMenu.DropDownItems.Add(new ToolStripMenuItem("顶部居中", null, (_, _) => MoveHudTo("top")));
        positionMenu.DropDownItems.Add(new ToolStripMenuItem("左侧", null, (_, _) => MoveHudTo("left")));
        positionMenu.DropDownItems.Add(new ToolStripMenuItem("右侧", null, (_, _) => MoveHudTo("right")));
        positionMenu.DropDownItems.Add(new ToolStripMenuItem("屏幕居中", null, (_, _) => MoveHudTo("center")));
        positionMenu.DropDownItems.Add(new ToolStripSeparator());
        positionMenu.DropDownItems.Add(new ToolStripMenuItem("自由拖动：先按快捷键解锁") { Enabled = false });

        var controlsMenu = new ToolStripMenuItem("播放控制");
        controlsMenu.DropDownItems.Add(new ToolStripMenuItem("切歌（下一首）", null, (_, _) => _ = SkipAsync(previous: false)));
        controlsMenu.DropDownItems.Add(new ToolStripMenuItem("上一首", null, (_, _) => _ = SkipAsync(previous: true)));
        controlsMenu.DropDownItems.Add(new ToolStripMenuItem("重播当前（本应用播放）", null, (_, _) => RestartOwnPlayback()));
        controlsMenu.DropDownItems.Add(new ToolStripSeparator());
        _volumeMenu = BuildVolumeMenu();
        controlsMenu.DropDownItems.Add(_volumeMenu);
        _itemLoudnessNormalize = new ToolStripMenuItem("响度均衡（动态压限平滑音量）", null, (_, _) => ToggleLoudnessNormalize()) { Checked = _settings.LoudnessNormalize };
        controlsMenu.DropDownItems.Add(_itemLoudnessNormalize);
        controlsMenu.DropDownItems.Add(BuildVideoAudioMenu());
        controlsMenu.DropDownItems.Add(BuildVideoQualityMenu());
        controlsMenu.DropDownItems.Add(BuildVideoVolumeMenu());
        controlsMenu.DropDownItems.Add(new ToolStripMenuItem("局域网手机遥控…", null, (_, _) => ShowRemoteControlForm()));
        _itemOutroMode = new ToolStripMenuItem("下播感谢模式（停接新单）", null, (_, _) => ToggleOutroModeFromMenu());
        controlsMenu.DropDownItems.Add(_itemOutroMode);
        _itemPlayerDevice = new ToolStripMenuItem("点歌播放设备：" + PlayerDeviceLabel(), null, (_, _) => ShowPlayerDeviceDialog());
        controlsMenu.DropDownItems.Add(_itemPlayerDevice);
        _itemVideoRequest = new ToolStripMenuItem("视频点播（BV 点歌）", null, (_, _) => ToggleVideoRequest()) { Checked = _settings.VideoRequestEnabled };
        controlsMenu.DropDownItems.Add(_itemVideoRequest);
        _taskbarLyricsMenu = new ToolStripMenuItem("任务栏歌词");
        _taskbarLyricsMenu.DropDownOpening += (_, _) => RebuildTaskbarLyricsMenu();
        controlsMenu.DropDownItems.Add(_taskbarLyricsMenu);
        _itemSafeMedia = new ToolStripMenuItem("反作弊保守模式（禁用媒体键切歌）", null, (_, _) => ToggleMediaKeys()) { Checked = _settings.DisableMediaKeys };
        controlsMenu.DropDownItems.Add(new ToolStripSeparator());
        controlsMenu.DropDownItems.Add(_itemSafeMedia);
        _hotkeyInfo = new ToolStripMenuItem("快捷键：…") { Enabled = false };
        controlsMenu.DropDownItems.Add(new ToolStripSeparator());
        controlsMenu.DropDownItems.Add(_hotkeyInfo);

        _defaultPlaylistMenu = BuildDefaultPlaylistMenu();

        _itemHotkey = new ToolStripMenuItem("锁定快捷键：…", null, (_, _) => ShowHotkeyDialog());

        _menu = new ContextMenuStrip();
        UiTheme.ApplyMenu(_menu);
        _menu.Items.Add(_itemHotkey);
        _menu.Items.Add(new ToolStripMenuItem("快捷控制台…", null, (_, _) => ShowQuickPanel()));
        _menu.Items.Add(new ToolStripMenuItem("直播点歌台…", null, (_, _) => ShowLiveConsole()));
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.AddRange(new ToolStripItem[]
        {
            _itemShow,
            _itemLock,
            _itemGreen,
            new ToolStripSeparator(),
            controlsMenu,
            _defaultPlaylistMenu,
            liveMenu,
            _permissionMenu,
            sourceMenu,
            styleMenu,
            interactMenu,
            spotifyMenu,
            _colorMenu,
            positionMenu,
            _itemWizard,
            _itemCheckUpdate,
            _itemPlayBv,
            _itemStopPlay,
            _itemOverlay,
            _itemCopyOverlay,
            _itemCopyVideo,
            _itemCopyCompact,
            _itemOffscreen,
            _itemOccluded,
            _itemAutoStart,
            new ToolStripSeparator(),
            new ToolStripMenuItem("退出", null, (_, _) => ExitApp())
        });

        _tray = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Music Toppin · 正在播放",
            Visible = true,
            ContextMenuStrip = _menu
        };
        // 单击延迟使用系统双击时间，避免慢双击（220–500ms）先弹面板再关闭闪烁
        _trayClickTimer = new System.Windows.Forms.Timer { Interval = Math.Max(200, SystemInformation.DoubleClickTime + 40) };
        _trayClickTimer.Tick += (_, _) =>
        {
            StopTrayClickTimer();
            if (!_exiting) ToggleQuickPanel();
        };
        _menu.Opening += (_, _) =>
        {
            StopTrayClickTimer();
            RetryPendingSystemTheme();
        };
        _tray.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Right || e.Button == MouseButtons.Middle)
            {
                StopTrayClickTimer();
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            StopTrayClickTimer(); // 第二次按下立即停止第一击延迟，双击不闪开面板
            if (_trayClickState.OnMouseDown(IsQuickPanelOpen(), DateTime.UtcNow) == TrayClickAction.ClosePanel)
                CloseQuickPanel();
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Left)
            {
                StopTrayClickTimer();
                return;
            }
            var action = _trayClickState.OnMouseClick(IsQuickPanelOpen(), DateTime.UtcNow);
            if (action == TrayClickAction.OpenAfterDelay)
                StartTrayClickTimer();
            else
            {
                StopTrayClickTimer();
                if (action == TrayClickAction.ClosePanel) CloseQuickPanel();
            }
        };
        _tray.MouseDoubleClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            StopTrayClickTimer();
            _trayClickState.OnDoubleClick();
            if (IsQuickPanelOpen()) CloseQuickPanel();
            ToggleVisible();
        };

        _idleTimer = new System.Windows.Forms.Timer { Interval = 2000 };
        _idleTimer.Tick += (_, _) =>
        {
            RetryPendingSystemTheme(); // 复用既有 2s 空闲计时器补刷模态期间错过的系统主题，不新增计时器
            CheckIdle();
        };
        _idleTimer.Start();

        // 编辑模式闲置 12 秒自动回锁，避免忘记锁回去后打游戏被吞点击
        _relockTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _relockTimer.Tick += (_, _) => CheckRelock();
        _relockTimer.Start();

        if (_demo)
        {
            _demoTimer = new System.Windows.Forms.Timer { Interval = 500 };
            _demoTimer.Tick += (_, _) => DemoTick();
            _demoTimer.Start();
        }
        else
        {
            _anchor = _settings.Anchor ?? "";
            _service = new NowPlayingService();
            _service.Updated += np => _ui.Post(_ => Apply(np), null);
            _service.ThumbnailUpdated += OnExternalThumbnail;
        }

        ApplyTheme();
        if (_settings.TaskbarLyricsEnabled) EnsureTaskbarLyrics();
        RefreshSourceStatus();

        // 装了官方客户端就每次启动都同步一次（客户端换账号也能跟上）；没装才用已保存的 cookie
        if (NeteaseClient.IsInstalled)
        {
            var importTimer = new System.Windows.Forms.Timer { Interval = 2200 };
            importTimer.Tick += (_, _) =>
            {
                importTimer.Stop();
                importTimer.Dispose();
                _ = ImportNeteaseFromClientAsync(report: false);
            };
            importTimer.Start();
        }
        else if (!string.IsNullOrWhiteSpace(Netease.Cookie))
        {
            var sourceTimer = new System.Windows.Forms.Timer { Interval = 2800 };
            sourceTimer.Tick += (_, _) =>
            {
                sourceTimer.Stop();
                sourceTimer.Dispose();
                _ = ValidateNeteaseAsync();
            };
            sourceTimer.Start();
        }

        // 应用内没登录 QQ 时，延迟到后台检测并导入一次客户端会话，避免启动卡顿
        if (!_settings.QQMusicClientDisabled && !QQMusic.IsLoggedIn)
        {
            var qqTimer = new System.Windows.Forms.Timer { Interval = 1600 };
            qqTimer.Tick += async (_, _) =>
            {
                qqTimer.Stop();
                qqTimer.Dispose();

                var probe = await Task.Run(() =>
                {
                    var session = SourceCheck.ImportQQMusicClientSession();
                    var loggedIn = session != null &&
                        (session.HasKey || !string.IsNullOrEmpty(session.Uin));
                    // 只读到 uin、没读到 key 时也提示“客户端已登录”，方便定位
                    if (!loggedIn && SourceCheck.IsQQMusicClientLoggedIn()) loggedIn = true;
                    return new { Session = session, LoggedIn = loggedIn };
                });

                _ui.Post(_ =>
                {
                    // 用户在延迟窗口里刚完成应用内登录时，以用户登录为准
                    if (QQMusic.IsLoggedIn) return;

                    QQMusic.ClientLoggedIn = probe.LoggedIn;

                    var qqSession = probe.Session;
                    if (qqSession == null || !qqSession.HasKey ||
                        string.IsNullOrWhiteSpace(qqSession.Uin) || string.IsNullOrWhiteSpace(qqSession.Cookie))
                    {
                        Logger.Write("qq: client session not importable");
                        RefreshSourceStatus();
                        return;
                    }

                    QQMusic.Cookie = qqSession.Cookie;
                    QQMusic.Uin = qqSession.Uin;
                    QQMusic.ClientPlayable = true;
                    Logger.Write("qq: imported client session");
                    RefreshSourceStatus();
                    StartQQClientRefresh();
                }, null);
            };
            qqTimer.Start();
        }

        var playBv = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--play-bv=", StringComparison.OrdinalIgnoreCase));
        if (playBv != null && _settings.VideoRequestEnabled)
        {
            var bvid = playBv.Substring("--play-bv=".Length).Trim();
            if (bvid.Length > 0)
            {
                var timer = new System.Windows.Forms.Timer { Interval = 1200 };
                timer.Tick += (_, _) => { timer.Stop(); timer.Dispose(); _ = PlayBvidAsync(bvid); };
                timer.Start();
            }
        }

        // 配置过默认歌单就自动续播；有手动点播/点歌正在放时会跳过，等它们结束再续
        if (!_demo && _settings.DefaultPlaylistEnabled && HasAnyDefaultPlaylist())
        {
            var playlistTimer = new System.Windows.Forms.Timer { Interval = 4500 };
            playlistTimer.Tick += (_, _) =>
            {
                playlistTimer.Stop();
                playlistTimer.Dispose();
                _ = StartDefaultPlaylistAsync();
            };
            playlistTimer.Start();
        }
        // 调试/自动化用：--room=5050 启动即连直播间；--fake-danmaku="点歌 BV…" 注入一条假弹幕
        var roomArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--room=", StringComparison.OrdinalIgnoreCase));
        if (roomArg != null)
        {
            var roomId = BilibiliLive.ParseRoomId(roomArg.Substring("--room=".Length));
            if (roomId > 0)
            {
                var roomTimer = new System.Windows.Forms.Timer { Interval = 1500 };
                roomTimer.Tick += (_, _) =>
                {
                    roomTimer.Stop();
                    roomTimer.Dispose();
                    ConnectLive(roomId, remember: false);
                };
                roomTimer.Start();
            }
        }
        else if (!_demo && _settings.LiveRoomId > 0 && _settings.LiveAutoConnect)
        {
            var liveTimer = new System.Windows.Forms.Timer { Interval = 2200 };
            liveTimer.Tick += (_, _) =>
            {
                liveTimer.Stop();
                liveTimer.Dispose();
                ConnectLive(_settings.LiveRoomId, remember: false);
            };
            liveTimer.Start();
        }

        // 调试用：--login-test=netease|qq 直接打开登录窗口
        var loginTest = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--login-test=", StringComparison.OrdinalIgnoreCase));
        if (loginTest != null)
        {
            var target = loginTest.Substring("--login-test=".Length).Trim().ToLowerInvariant();
            var loginTimer = new System.Windows.Forms.Timer { Interval = 1600 };
            loginTimer.Tick += (_, _) =>
            {
                loginTimer.Stop();
                loginTimer.Dispose();
                if (target == "qq") LoginQQMusic();
                else LoginNetease();
            };
            loginTimer.Start();
        }

        // 调试用：--live-status 打开「直播间状态」窗口
        if (Environment.GetCommandLineArgs().Any(a => a.Equals("--live-status", StringComparison.OrdinalIgnoreCase)))
        {
            var statusTimer = new System.Windows.Forms.Timer { Interval = 4500 };
            statusTimer.Tick += (_, _) =>
            {
                statusTimer.Stop();
                statusTimer.Dispose();
                ShowLiveStatus();
            };
            statusTimer.Start();
        }

        // 调试用：--skip-after=6 在 6 秒后自动切下一首（验证切歌链路）
        var skipArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--skip-after=", StringComparison.OrdinalIgnoreCase));
        int skipSeconds;
        if (skipArg != null &&
            int.TryParse(skipArg.Substring("--skip-after=".Length), out skipSeconds) &&
            skipSeconds > 0)
        {
            var skipTimer = new System.Windows.Forms.Timer { Interval = skipSeconds * 1000 };
            skipTimer.Tick += (_, _) =>
            {
                skipTimer.Stop();
                skipTimer.Dispose();
                _ = SkipAsync(previous: false);
            };
            skipTimer.Start();
        }

        // 调试用：--player-check 打开播放器检查对话框
        if (Environment.GetCommandLineArgs().Any(a => a.Equals("--player-check", StringComparison.OrdinalIgnoreCase)))
        {
            var checkTimer = new System.Windows.Forms.Timer { Interval = 1500 };
            checkTimer.Tick += (_, _) =>
            {
                checkTimer.Stop();
                checkTimer.Dispose();
                ShowPlayerCheck();
            };
            checkTimer.Start();
        }

        var fakeArguments = Environment.GetCommandLineArgs()
            .Where(a => a.StartsWith("--fake-danmaku=", StringComparison.OrdinalIgnoreCase))
            .Select(a => a.Substring("--fake-danmaku=".Length).Trim())
            .Where(t => t.Length > 0)
            .ToList();

        if (fakeArguments.Count > 0)
        {
            var fakeIndex = 0;
            var fakeTimer = new System.Windows.Forms.Timer { Interval = 2500 };
            fakeTimer.Tick += (_, _) =>
            {
                if (fakeIndex >= fakeArguments.Count)
                {
                    fakeTimer.Stop();
                    fakeTimer.Dispose();
                    return;
                }

                fakeIndex++;
                HandleDanmaku(new DanmakuMessage
                {
                    Text = fakeArguments[fakeIndex - 1],
                    UserName = "测试观众" + fakeIndex,
                    Uid = 10000 + fakeIndex,
                    IsLocalTest = true
                });
            };
            fakeTimer.Start();
        }

        // 调试/自动化用：--fake-gift=gift|up 注入一次礼物/上舰事件，验证宠物互动
        var fakeGiftArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--fake-gift=", StringComparison.OrdinalIgnoreCase));
        if (fakeGiftArg != null)
        {
            var kind = fakeGiftArg.Substring("--fake-gift=".Length).Trim().ToLowerInvariant();
            var giftTimer = new System.Windows.Forms.Timer { Interval = 3000 };
            giftTimer.Tick += (_, _) =>
            {
                giftTimer.Stop();
                giftTimer.Dispose();
                OnDanmakuGift(kind == "up"
                    ? new DanmakuGift { Kind = "up", UserName = "测试舰长", GuardLevel = 3 }
                    : new DanmakuGift { Kind = "gift", UserName = "测试观众", GiftName = "小心心", Count = 3 });
            };
            giftTimer.Start();
        }

        _killDetector = new KillDetector();
        _killDetector.ThresholdPercent = _settings.KillThreshold;
        _killDetector.LoadTemplate();
        var killRegion = ParseKillRegion(_settings.KillRegion);
        if (killRegion.HasValue) _killDetector.Region = killRegion.Value;
        _killDetector.Hit += OnKillDetected;
        _queue.Changed += () => _ui.Post(_ =>
        {
            SweepGiftPriorityItems();
            RefreshOverlaySnapshot();
            if (_queueManager != null && !_queueManager.IsDisposed) _queueManager.Reload();
            if (_liveConsole != null && !_liveConsole.IsDisposed) _liveConsole.ReloadQueue();
        }, null);

        _beatTracker = new BeatTracker();
        _beatTracker.Beat += OnBeatDetected;

        _spotify = new SpotifyClient
        {
            ClientId = _settings.SpotifyClientId ?? "",
            RefreshToken = _settings.SpotifyRefreshToken ?? ""
        };
        _spotify.RefreshTokenChanged += token =>
            _ui.Post(_ => SaveSpotifySettings(_spotify.ClientId, token), null);

        SyncInteractionTimers();

        // 调试/自动化用：--fake-kill 注入一次击杀互动
        if (Environment.GetCommandLineArgs().Any(a => a.Equals("--fake-kill", StringComparison.OrdinalIgnoreCase)))
        {
            var killTimer = new System.Windows.Forms.Timer { Interval = 3000 };
            killTimer.Tick += (_, _) => { killTimer.Stop(); killTimer.Dispose(); OnKillDetected(); };
            killTimer.Start();
        }

        // 调试/自动化用：--fake-external="歌名|歌手" 注入外部播放器歌词测试
        var fakeExternalArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--fake-external=", StringComparison.OrdinalIgnoreCase));
        if (fakeExternalArg != null)
        {
            var value = fakeExternalArg.Substring("--fake-external=".Length);
            var sep = value.IndexOf('|');
            _fakeExternalTitle = sep > 0 ? value.Substring(0, sep).Trim() : value.Trim();
            _fakeExternalArtist = sep > 0 ? value.Substring(sep + 1).Trim() : "";
        }

        if (_settings.Visible && !BrowserOnly(_settings.Style)) ShowHud();
        EnsureHotkeys();
        if (!_settings.WizardShown)
        {
            var wizardTimer = new System.Windows.Forms.Timer { Interval = 1400 };
            wizardTimer.Tick += (_, _) =>
            {
                wizardTimer.Stop();
                wizardTimer.Dispose();
                ShowWizard();
            };
            wizardTimer.Start();
        }

        // 启动时按保存的锚点重新贴边（屏幕分辨率/缩放变化后也能回到正确位置）
        if (!string.IsNullOrEmpty(_settings.Anchor) && !_settings.CaptureOffscreen) MoveHudTo(_settings.Anchor);
        if (BrowserOnly(_settings.Style) && !_settings.Overlay)
        {
            // 守望先锋模式依赖浏览器源：升级后保持设置与托盘勾选一致
            _settings.Overlay = true;
            _settings.Save();
        }
        if (_settings.Overlay || BrowserOnly(_settings.Style))
        {
            _itemOverlay.Checked = true;
            StartOverlay(notify: false);
        }
        RestoreQueueAfterUpdate();

        // 若用户曾确认并开启了局域网手机遥控，启动时重新监听（内存重新生成新 token）
        if (!_demo && _settings.RemoteControlEnabled && _settings.RemoteControlConfirmed)
        {
            var lanList = RemoteNetworkHelper.ListLanIpv4Addresses();
            var preferred = RemoteNetworkHelper.PickPreferredIp(lanList, _settings.RemoteControlBindIp);
            if (!string.IsNullOrEmpty(preferred))
            {
                string rErr;
                if (!EnsureRemoteServer().Start(preferred, out rErr))
                {
                    _remoteLastError = rErr;
                    Logger.Write("remote auto-start failed: " + rErr);
                    _settings.RemoteControlEnabled = false;
                    _settings.Save();
                }
                else
                {
                    _remoteLastError = "";
                    _settings.RemoteControlBindIp = preferred;
                    _settings.Save();
                }
            }
            else
            {
                _remoteLastError = "未找到可用的局域网 IPv4 地址";
                Logger.Write("remote auto-start skipped: no private IPv4");
                _settings.RemoteControlEnabled = false;
                _settings.Save();
            }
        }

        if (_settings.UpdateCheckOnStart)
        {
            var updateTimer = new System.Windows.Forms.Timer { Interval = 3200 };
            updateTimer.Tick += (_, _) =>
            {
                updateTimer.Stop();
                updateTimer.Dispose();
                CheckForUpdates(manual: false);
            };
            updateTimer.Start();
        }

        // 调试/自动化用：MUSICTOPPIN_ANCHOR=tl|tr|bl|br|center
        var anchor = Environment.GetEnvironmentVariable("MUSICTOPPIN_ANCHOR");
        if (!string.IsNullOrEmpty(anchor) && !_settings.CaptureOffscreen) MoveHudTo(anchor);

        if (_settings.CaptureOffscreen && _hud.Visible)
        {
            _hud.SetCaptureOffscreen(true);
        }
        else if (_settings.CaptureOccluded && _hud.Visible)
        {
            _hud.SetCaptureOccluded(true);
        }

        if (_settings.Migrated)
        {
            _tray.ShowBalloonTip(4000, "Music Toppin",
                "浮窗已锁定（鼠标穿透），打游戏不会误点。" + (_hotkeyLabel.Length > 0 ? _hotkeyLabel + " 解锁后可拖动和点按钮。" : "可从托盘菜单解锁。"),
                ToolTipIcon.Info);
        }
    }

    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_NOREPEAT = 0x4000;
    private const int HK_PREV = 1;
    private const int HK_NEXT = 2;
    private const int HK_LOCK = 3;
    private const int HK_STYLE = 4;
    private const int HK_VOL_UP = 5;
    private const int HK_VOL_DOWN = 6;
    private const uint VK_LEFT = 0x25;
    private const uint VK_UP = 0x26;
    private const uint VK_DOWN = 0x28;
    private const uint VK_RIGHT = 0x27;
    private const uint VK_M = 0x4D;
    private const uint VK_PRIOR = 0x21;
    private const uint VK_NEXT = 0x22;
    private const uint VK_S = 0x53;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private bool _hotkeysRegistered;
    private bool _extraHotkeysRegistered;
    private string _hotkeyLabel = "";
    private string _hotkeyNextLabel = "";
    private string _hotkeyPrevLabel = "";
    private string _hotkeyStyleLabel = "";
    private string _hotkeyVolUpLabel = "";
    private string _hotkeyVolDownLabel = "";
    private ToolStripMenuItem _hotkeyInfo;
    private ToolStripMenuItem _itemHotkey;
    private ToolStripMenuItem _itemWizard;
    private ToolStripMenuItem _itemCheckUpdate;
    private ToolStripMenuItem _itemPlayBv;
    private ToolStripMenuItem _itemStopPlay;
    private ToolStripMenuItem _itemVideoRequest;
    private ToolStripMenuItem _itemPlayerDevice;
    private ToolStripMenuItem _liveStatus;
    private ToolStripMenuItem _itemLiveConnect;
    private ToolStripMenuItem _itemLiveDisconnect;
    private ToolStripMenuItem _itemQueueNext;
    private ToolStripMenuItem _itemQueueClear;
    private ToolStripMenuItem _itemQueueList;
    private ToolStripMenuItem _itemLiveDiag;
    private ToolStripMenuItem _volumeMenu;
    private ToolStripMenuItem _itemLoudnessNormalize;
    private ToolStripMenuItem _itemOutroMode;
    private bool _outroMode; // 仅驻留内存，下次启动默认回到直播模式
    private bool _outroCurtainClosed; // 影院风格幕布开合状态（仅内存）
    private byte[] _outroBgBytes;
    private string _outroBgFilePath = "";
    private string _outroBgContentType = "";
    private string _outroBgKind = "";
    private int _outroBgNonce;
    private readonly object _outroVideoWarnLock = new object();
    private long _lastOutroVideoWarnTicks;
    private readonly List<OverlayDanmakuItem> _outroDanmaku = new List<OverlayDanmakuItem>();
    private OutroSettingsForm _outroSettingsForm;
    private ToolStripMenuItem _itemCopyOverlay;
    private ToolStripMenuItem _itemCopyVideo;
    private ToolStripMenuItem _itemCopyCompact;
    private ToolStripMenuItem _itemKillEnable;
    private ToolStripMenuItem _itemKillRegion;
    private ToolStripMenuItem _itemKillTemplate;
    private KillDetector _killDetector;
    private BeatTracker _beatTracker;
    private SpotifyClient _spotify;
    private readonly System.Collections.Generic.Dictionary<string, DateTime> _spotifyUserLastUtc =
        new System.Collections.Generic.Dictionary<string, DateTime>(StringComparer.Ordinal);
    private readonly System.Collections.Generic.Dictionary<string, DateTime> _spotifySongLastUtc =
        new System.Collections.Generic.Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
    private readonly object _spotifyCooldownGate = new object();
    private string _beatSongKey = "";
    private string _fakeExternalTitle = "";
    private string _fakeExternalArtist = "";
    private bool _beatWasPlaying;
    private ToolStripMenuItem _itemBeatSync;
    private ToolStripMenuItem _itemQueueListOverlay;
    private ToolStripMenuItem _itemOverlayHudPosSync;
    private ToolStripMenuItem _itemLyricsEnabled;
    private ToolStripMenuItem _itemSkipPolicy;
    private readonly VoteSkipTracker _voteSkip = new VoteSkipTracker();
    private string _voteSkipSongKey = "";
    private Action _refreshVoteSkipMenu;
    private ToolStripMenuItem _itemRequestPolicy;
    private ToolStripMenuItem _permissionMenu;
    private ToolStripMenuItem _itemRemovePolicy;
    private ToolStripMenuItem _itemMaxPerRequesterMenu;
    private ToolStripMenuItem _itemAwaySkipMenu;
    private ToolStripMenuItem _itemSessionRefresh;
    private bool _noBiliLogin;
    private ToolStripMenuItem _itemBiliLogin;
    private ToolStripMenuItem _itemBiliLogout;
    private ToolStripMenuItem _itemLiveToast;
    private ToolStripMenuItem _itemSuperChat;
    private ToolStripMenuItem _itemSuperChatRequest;
    private ToolStripMenuItem _itemGiftPriority;
    private readonly GiftPriorityTracker _giftPriority = new GiftPriorityTracker();
    private readonly List<QueueItem> _giftPriorityPendingItems = new List<QueueItem>();
    private ToolStripMenuItem _defaultPlaylistMenu;
    private ToolStripMenuItem _defaultPlaylistStatus;
    private ToolStripMenuItem _defaultPlaylistToggle;
    private ToolStripMenuItem _defaultPlaylistNext;
    private ToolStripMenuItem _defaultPlaylistClear;
    private ToolStripMenuItem _defaultPlaylistUseNetease;
    private ToolStripMenuItem _defaultPlaylistUseQQ;
    private ToolStripMenuItem _defaultPlaylistModeSeq;
    private ToolStripMenuItem _defaultPlaylistModeShuffle;
    private ToolStripMenuItem _defaultPlaylistModeTimeWeighted;
    private MultiPlaylistConfig _playlistConfig = new MultiPlaylistConfig();
    private readonly PlaylistTrackSelector _playlistSelector = new PlaylistTrackSelector();
    private PlaylistManagerForm _playlistManagerForm;
    private RemoteControlServer _remoteServer;
    private RemoteControlForm _remoteForm;
    private string _remoteLastError = "";
    private ToolStripMenuItem _itemNeteaseLogin;
    private ToolStripMenuItem _itemNeteaseLogout;
    private ToolStripMenuItem _itemNeteaseSync;
    private ToolStripMenuItem _itemPlayerCheck;
    private ToolStripMenuItem _itemQqSync;
    private ToolStripMenuItem _itemQqLogin;
    private ToolStripMenuItem _itemQqLogout;
    private ToolStripMenuItem _neteaseStatus;
    private ToolStripMenuItem _qqStatus;

    private readonly RequestQueue _queue = new RequestQueue();
    private readonly List<OverlaySuperChat> _superChats = new List<OverlaySuperChat>();
    private long _superChatLocalId;
    private DanmakuClient _danmaku;
    private bool _playingFromQueue;
    private bool _playingDefaultPlaylist;
    private readonly List<PlaylistTrack> _defaultPlaylistTracks = new List<PlaylistTrack>();
    private int _defaultPlaylistIndex;
    private string _defaultPlaylistLoadedKey = "";
    private string _defaultPlaylistLoadedName = "";
    private DateTime _defaultPlaylistPauseUntil;
    private int _defaultPlaylistFailStreak;
    private readonly object _playlistLoadSync = new object();
    private readonly Dictionary<string, Task<bool>> _playlistLoadingTasks = new Dictionary<string, Task<bool>>(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTime> _defaultPlaylistFailedUtcByKey = new Dictionary<string, DateTime>(StringComparer.Ordinal);
    private bool _playlistWarmupRunning;
    private ToolStripSeparator _defaultPlaylistLegacySep;
    private bool _manualPlaybackPending;

    /// <summary>是否有应用自己的播放（点歌 / 默认歌单 / 视频 / 手动 BV）。</summary>
    private bool HasOwnPlayback
    {
        get
        {
            return _manualPlaybackPending || _playingFromQueue || _playingDefaultPlaylist ||
                   _videoBvid.Length > 0 || _videoSong != null ||
                   (_player != null && _player.Current != null);
        }
    }
    private int _idleTicks;
    private int _danmakuReceived;
    private readonly List<string> _recentDanmaku = new List<string>();
    private int _recentDanmakuVersion;
    private string _lastRequestResult = "";
    private string _toastText = "";
    private int _toastId;
    private DateTime _toastUntilUtc = DateTime.MinValue;
    private string _videoBvid = "";
    private bool _videoFollowEffective;
    private System.Windows.Forms.Timer _videoTimer;
    private DateTime _videoStartedUtc;
    private TimeSpan _videoDuration;
    private ResolvedSong _videoSong;
    private int _videoNonce;
    private string _petEvent = "";
    private string _petEventText = "";
    private int _petEventId;
    private string _petEventAt = "";
    private int _playGeneration;
    private ResolvedSong _activeSong;
    private OwnHistoryEntry _currentOwnEntry;
    private readonly List<OwnHistoryEntry> _ownHistory = new List<OwnHistoryEntry>();
    private readonly List<OwnHistoryEntry> _forwardOwn = new List<OwnHistoryEntry>();
    private bool _suppressOwnHistory;
    private bool _ringReverseOnce;
    private int _ownPlayedCount;
    private volatile OverlayState _overlaySnapshot;
    private DateTime _lastHudPosSyncUtc;
    private volatile bool _exiting;
    private DateTime _lastSkipCommandUtc;
    private DateTime _lastSkipRemoveUtc;
    private double _resumeSeekSeconds;
    private DateTime _lastSkipNoticeUtc;
    private DateTime _lastRequestDeniedNoticeUtc;
    private DateTime _lastRemoveCommandUtc;
    private ToolStripMenuItem _itemOverlay;
    private ToolStripMenuItem _itemOffscreen;
    private ToolStripMenuItem _itemOccluded;
    private ToolStripMenuItem _colorMenu;
    private ToolStripMenuItem _itemAccentColor;
    private ToolStripMenuItem _itemTitleColor;
    private ToolStripMenuItem _itemArtistColor;
    private bool _wizardOpen;
    private bool _updateDialogOpen;
    private bool _checkingUpdate;
    private WebView2Player _player;
    private bool _playerDeviceDialogOpen;
    private OverlayServer _overlay;
    private DateTime _lastLockToggleUtc = DateTime.MinValue;
    private string _anchor = "";
    private bool _reanchoring;

    private enum OwnKind { Queue, DefaultPlaylist, Bilibili }

    /// <summary>应用自己播放过的一首，用于「上一首」真正回退（URL 过期时按需重解析）。</summary>
    private sealed class OwnHistoryEntry
    {
        public OwnKind Kind;
        public ResolvedSong Song;
        public QueueItem QueueItem;
        public PlaylistTrack Track;
        public int TrackIndex = -1;
        public string Bvid = "";
        public bool Started;
    }
    private void ApplyTheme()
    {
        var theme = new HudTheme
        {
            Accent = Color.FromArgb(_settings.AccentColor),
            Title = Color.FromArgb(_settings.TitleColor),
            Artist = Color.FromArgb(_settings.ArtistColor),
            Card = Color.FromArgb(_settings.CardColor),
            CardOpacity = _settings.CardOpacity / 100f
        };

        HudRenderer.Theme = theme;
        _hud.Render();
        if (_taskbarLyrics != null && !_taskbarLyrics.IsDisposed) _taskbarLyrics.InvalidateAll();
        // 非模态单例窗口开着时换配色也整窗刷新强调色按钮/滑块
        if (_queueManager != null && !_queueManager.IsDisposed) _queueManager.Invalidate(true);
        if (_requestHistoryForm != null && !_requestHistoryForm.IsDisposed) _requestHistoryForm.Invalidate(true);
        if (_requestStatsForm != null && !_requestStatsForm.IsDisposed) _requestStatsForm.Invalidate(true);
        if (_quickPanel != null && !_quickPanel.IsDisposed) _quickPanel.Invalidate(true);
        if (_liveConsole != null && !_liveConsole.IsDisposed) _liveConsole.Invalidate(true);
        if (_editToolbar != null && !_editToolbar.IsDisposed)
        {
            _editToolbar.RefreshOpacity();
            _editToolbar.Invalidate(true);
        }
    }

    private static Image Swatch(Color color)
    {
        var bmp = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(Color.FromArgb(255, color.R, color.G, color.B)))
                g.FillRectangle(fill, 2, 2, 12, 12);
            using (var pen = new Pen(Color.FromArgb(110, 0, 0, 0)))
                g.DrawRectangle(pen, 2, 2, 11, 11);
        }
        return bmp;
    }

    private ToolStripMenuItem MakeColorItem(string text, Color current, Action<Color> apply)
    {
        var item = new ToolStripMenuItem(text) { Image = Swatch(current) };
        item.Click += (_, _) =>
        {
            using (var dialog = new ColorDialog { Color = current, FullOpen = true, AnyColor = true })
            {
                if (dialog.ShowDialog() != DialogResult.OK) return;
                var picked = Color.FromArgb(255, dialog.Color.R, dialog.Color.G, dialog.Color.B);
                apply(picked);
                var old = item.Image;
                item.Image = Swatch(picked);
                if (old != null) old.Dispose();
            }
        };
        return item;
    }

    private ToolStripMenuItem BuildColorMenu()
    {
        var menu = new ToolStripMenuItem("颜色");
        menu.DropDownItems.Add(BuildUiThemeMenu());
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(BuildPresetMenu());
        menu.DropDownItems.Add(BuildOpacityMenu());
        menu.DropDownItems.Add(new ToolStripSeparator());

        _itemAccentColor = MakeColorItem(
            "主题色（红点 / 正在播放 / 进度条 / 强调竖条，贴左时在右）",
            Color.FromArgb(_settings.AccentColor),
            color => { _settings.AccentColor = color.ToArgb(); _settings.Save(); ApplyTheme(); });
        menu.DropDownItems.Add(_itemAccentColor);

        _itemTitleColor = MakeColorItem(
            "歌名",
            Color.FromArgb(_settings.TitleColor),
            color => { _settings.TitleColor = color.ToArgb(); _settings.Save(); ApplyTheme(); });
        menu.DropDownItems.Add(_itemTitleColor);

        _itemArtistColor = MakeColorItem(
            "歌手 / 次要文字",
            Color.FromArgb(_settings.ArtistColor),
            color => { _settings.ArtistColor = color.ToArgb(); _settings.Save(); ApplyTheme(); });
        menu.DropDownItems.Add(_itemArtistColor);


        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("恢复默认颜色", null, (_, _) =>
        {
            var defaults = AppSettings.Default();
            _settings.AccentColor = defaults.AccentColor;
            _settings.TitleColor = defaults.TitleColor;
            _settings.ArtistColor = defaults.ArtistColor;
            _settings.Save();
            ApplyTheme();

            RefreshColorSwatches();
        }));

        return menu;
    }

    private ToolStripMenuItem BuildOpacityMenu()
    {
        var menu = new ToolStripMenuItem("背景透明度");

        var presets = new[] { 100, 95, 90, 80, 70, 60, 40 };
        foreach (var percent in presets)
        {
            var value = percent;
            menu.DropDownItems.Add(new ToolStripMenuItem(percent + "%", null, (_, _) => SetOpacity(value)));
        }

        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("自定义…", null, (_, _) =>
        {
            using (var dialog = new OpacityDialog(_settings.CardOpacity, ApplyOpacity, SetOpacity))
            {
                dialog.ShowDialog();
            }
        }));

        return menu;
    }

    /// <summary>只改内存并重绘（滑块实时预览用，不落盘）。</summary>
    private void ApplyOpacity(int percent)
    {
        if (percent < 10) percent = 10;
        if (percent > 100) percent = 100;
        _settings.CardOpacity = percent;
        ApplyTheme();

    }

    private void SetOpacity(int percent)
    {
        ApplyOpacity(percent);
        _settings.Save();
    }
    private ToolStripMenuItem BuildUiThemeMenu()
    {
        var menu = new ToolStripMenuItem("界面主题");
        _itemThemeDark = new ToolStripMenuItem("深色（默认）", null, (_, _) => SetUiThemeMode(0)) { Checked = _settings.UiThemeMode == 0 };
        _itemThemeLight = new ToolStripMenuItem("浅色", null, (_, _) => SetUiThemeMode(1)) { Checked = _settings.UiThemeMode == 1 };
        _itemThemeSystem = new ToolStripMenuItem("跟随系统", null, (_, _) => SetUiThemeMode(2)) { Checked = _settings.UiThemeMode == 2 };
        menu.DropDownItems.Add(_itemThemeDark);
        menu.DropDownItems.Add(_itemThemeLight);
        menu.DropDownItems.Add(_itemThemeSystem);
        return menu;
    }

    private bool HasOpenModalDialog()
    {
        foreach (Form f in Application.OpenForms)
        {
            if (f != null && !f.IsDisposed && f.Modal) return true;
        }
        return false;
    }

    private void SyncUiThemeChecks(int mode)
    {
        mode = Math.Max(0, Math.Min(2, mode));
        if (_itemThemeDark != null) _itemThemeDark.Checked = mode == 0;
        if (_itemThemeLight != null) _itemThemeLight.Checked = mode == 1;
        if (_itemThemeSystem != null) _itemThemeSystem.Checked = mode == 2;
    }

    private void SetUiThemeMode(int mode)
    {
        mode = Math.Max(0, Math.Min(2, mode));
        // 模态窗（尤其含固化 RTF 字符色的向导/更新窗）开着时禁止热换肤，避免局部自绘混搭；托盘 Toast 不抢焦点
        if (HasOpenModalDialog())
        {
            SyncUiThemeChecks(_settings.UiThemeMode);
            ShowToast("请先关闭当前对话框后再切换界面主题", 2400, true);
            return;
        }
        ApplyUiThemeModeInternal(mode, true, BuildUiThemeToastText(mode));
    }

    private string BuildUiThemeToastText(int mode)
    {
        mode = Math.Max(0, Math.Min(2, mode));
        if (mode == 1) return "界面主题已切换：浅色";
        if (mode == 2) return "界面主题已切换：跟随系统（当前" + (UiTheme.SystemUsesLightTheme() ? "浅色" : "深色") + "）";
        return "界面主题已切换：深色";
    }

    private void ApplyUiThemeModeInternal(int mode, bool persistSettings, string feedbackToast)
    {
        mode = Math.Max(0, Math.Min(2, mode));
        if (persistSettings)
        {
            _settings.UiThemeMode = mode;
            _settings.Save();
        }

        var oldPalette = UiTheme.CapturePalette();
        UiTheme.SetThemeMode(mode);
        SyncUiThemeChecks(_settings.UiThemeMode);
        UiTheme.ApplyMenu(_menu);
        UiTheme.ApplyPaletteToOpenForms(oldPalette, _hud);

        if (!string.IsNullOrWhiteSpace(feedbackToast)) ShowToast(feedbackToast);
    }

    private void OnSystemThemeBroadcast()
    {
        if (_exiting || UiTheme.ThemeMode != 2 || _settings.UiThemeMode != 2) return;
        if (HasOpenModalDialog())
        {
            _pendingSystemThemeSync = true; // 模态开着先不换肤，记下待同步，模态关后由 2s Idle/菜单打开补刷
            return;
        }
        _pendingSystemThemeSync = false;
        var newIsDark = !UiTheme.SystemUsesLightTheme();
        if (newIsDark == UiTheme.IsDark) return;
        ApplyUiThemeModeInternal(2, false, "界面主题已跟随系统切换为" + (newIsDark ? "深色" : "浅色"));
    }

    private void RetryPendingSystemTheme()
    {
        if (!_pendingSystemThemeSync || _exiting || HasOpenModalDialog()) return;
        _pendingSystemThemeSync = false;
        OnSystemThemeBroadcast();
    }

    private static void ShowToast(string message, int durationMs = 2200, bool warn = false)
    {
        UiToast.ShowMessage(message, durationMs, warn);
    }

    private ToolStripMenuItem BuildPresetMenu()
    {
        var menu = new ToolStripMenuItem("配色预设");
        menu.DropDownItems.Add(MakePreset("默认（红）", unchecked((int)0xFFFF3B30), unchecked((int)0xFFF5F8FC), unchecked((int)0xFF9FB0C6)));
        menu.DropDownItems.Add(MakePreset("霓虹青", unchecked((int)0xFF00E5FF), unchecked((int)0xFFE8FBFF), unchecked((int)0xFF8BD8E8)));
        menu.DropDownItems.Add(MakePreset("薄荷绿", unchecked((int)0xFF00E676), unchecked((int)0xFFE8FFF1), unchecked((int)0xFF9BD9B8)));
        menu.DropDownItems.Add(MakePreset("紫罗兰", unchecked((int)0xFFB388FF), unchecked((int)0xFFF3EDFF), unchecked((int)0xFFC5B8E8)));
        menu.DropDownItems.Add(MakePreset("暖金", unchecked((int)0xFFFFC107), unchecked((int)0xFFFFF8E1), unchecked((int)0xFFD7C9A3)));
        return menu;
    }

    private ToolStripMenuItem MakePreset(string name, int accent, int title, int artist)
    {
        return new ToolStripMenuItem(name, null, (_, _) =>
        {
            _settings.AccentColor = accent;
            _settings.TitleColor = title;
            _settings.ArtistColor = artist;
            _settings.Save();
            ApplyTheme();

            RefreshColorSwatches();
        });
    }
    private void RefreshColorSwatches()
    {
        UpdateSwatch(_itemAccentColor, Color.FromArgb(_settings.AccentColor));
        UpdateSwatch(_itemTitleColor, Color.FromArgb(_settings.TitleColor));
        UpdateSwatch(_itemArtistColor, Color.FromArgb(_settings.ArtistColor));
    }

    private static void UpdateSwatch(ToolStripMenuItem item, Color color)
    {
        if (item == null) return;
        var old = item.Image;
        item.Image = Swatch(color);
        if (old != null) old.Dispose();
    }

    private void UpdateRingSide()
    {
        // 离屏采集时窗口在屏幕外，按屏幕坐标判方向没有意义；退出离屏时会重算
        if (_settings.CaptureOffscreen || _hud.IsOffscreen) return;

        int side;
        bool left;

        switch (_settings.Anchor)
        {
            case "tl":
                side = 0;
                left = true;
                break;
            case "tr":
                side = 0;
                left = false;
                break;
            case "bl":
                side = 1;
                left = true;
                break;
            case "br":
            case "center":
                side = 1;
                left = false;
                break;
            case "left":
                side = 2;
                left = true;
                break;
            case "right":
                side = 3;
                left = false;
                break;
            default:
                var bounds = _hud.Bounds;
                var area = Screen.FromRectangle(bounds).WorkingArea;
                side = NearestRingSide(bounds, area);
                left = bounds.Left + bounds.Width / 2f < area.Left + area.Width / 2f;
                break;
        }

        _hud.SetRingSide(side);
        _hud.SetClassicLeft(left);
    }

    private static int NearestRingSide(Rectangle bounds, Rectangle area)
    {
        var top = bounds.Top - area.Top;
        var bottom = area.Bottom - bounds.Bottom;
        var left = bounds.Left - area.Left;
        var right = area.Right - bounds.Right;
        var min = Math.Min(Math.Min(top, bottom), Math.Min(left, right));

        if (min == top) return 0;
        if (min == bottom) return 1;
        if (min == left) return 2;
        return 3;
    }

    private void MoveHudTo(string anchor, bool fromUser = true)
    {
        if (!_hud.IsHandleCreated) return;
        if (_reanchoring) return;

        // 尺寸变化（标题换行 / 下一首行出现）也会调用这里；不能因此退出离屏或遮挡
        if (!fromUser && (_settings.CaptureOffscreen || _settings.CaptureOccluded)) return;

        if (fromUser && _settings.CaptureOffscreen)
        {
            _settings.CaptureOffscreen = false;
            _itemOffscreen.Checked = false;
            _settings.Save();
            _hud.SetCaptureOffscreen(false);
        }

        if (!string.IsNullOrEmpty(anchor))
        {
            _anchor = anchor;
            _settings.Anchor = anchor;
        }

        _reanchoring = true;
        try
        {
            UpdateRingSide();
            UpdateVinylDirection();
            _hud.Render();

            var area = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.WorkingArea : new Rectangle(0, 0, 1920, 1080);
            var w = _hud.Width;
            var h = _hud.Height;
            const int margin = 24;

            int x, y;
            switch (anchor)
            {
                case "top": x = area.Left + (area.Width - w) / 2; y = area.Top + margin; break;
                case "tl": x = area.Left + margin; y = area.Top + 90; break;
                case "tr": x = area.Right - w - margin; y = area.Top + 90; break;
                case "bl": x = area.Left + margin; y = area.Bottom - h - margin; break;
                case "br": x = area.Right - w - margin; y = area.Bottom - h - margin; break;
                case "left": x = area.Left + margin; y = area.Top + (area.Height - h) / 2; break;
                case "right": x = area.Right - w - margin; y = area.Top + (area.Height - h) / 2; break;
                default: x = area.Left + (area.Width - w) / 2; y = area.Top + (area.Height - h) / 2; break;
            }

            var clamped = ClampToWorkArea(new Rectangle(x, y, w, h));
            _hud.Location = clamped.Location;
            _settings.X = clamped.X;
            _settings.Y = clamped.Y;
            _settings.Save();
            _hud.Render();
            RefreshOverlaySnapshot();
        }
        finally
        {
            _reanchoring = false;
        }
        // 托盘「位置」菜单会在这里退出离屏采集；补一次工具条同步，避免解锁态缺少编辑工具条
        SyncEditToolbar();
    }

    private static string UpdateManifestUrl(AppSettings settings)
    {
        if (settings != null && !string.IsNullOrWhiteSpace(settings.UpdateUrl)) return settings.UpdateUrl.Trim();
        return Updater.DefaultManifestUrl;
    }

    private void CheckForUpdates(bool manual)
    {
        if (_checkingUpdate) return;

        var url = UpdateManifestUrl(_settings);
        if (string.IsNullOrWhiteSpace(url))
        {
            if (manual)
            {
                _tray.ShowBalloonTip(2500, "Music Toppin", "尚未配置更新地址（发布版会内置）", ToolTipIcon.Info);
            }
            return;
        }

        _checkingUpdate = true;
        if (manual) _tray.ShowBalloonTip(1500, "Music Toppin", "正在检查更新…", ToolTipIcon.Info);

        Task.Run(() =>
        {
            UpdateInfo info = null;
            Exception error = null;
            try { info = Updater.Check(url); }
            catch (Exception ex) { error = ex; }

            _ui.Post(_ =>
            {
                _checkingUpdate = false;

                if (error != null)
                {
                    Logger.Write("update check: " + error.Message);
                    if (manual) _tray.ShowBalloonTip(3000, "Music Toppin", "检查更新失败：" + error.Message, ToolTipIcon.Warning);
                    return;
                }

                if (info == null)
                {
                    Logger.Write("update check: up to date (" + Updater.CurrentVersionText + ")");
                    if (manual)
                    {
                        _tray.ShowBalloonTip(2500, "Music Toppin",
                            "已是最新版本 " + Updater.CurrentVersionText, ToolTipIcon.Info);
                    }
                    return;
                }

                Logger.Write("update check: found " + info.VersionText);
                ShowUpdateDialog(info);
            }, null);
        });
    }

    /// <summary>热更新/重启前把待播队列落盘，安装重启后恢复，避免更新丢点歌。</summary>
    /// <summary>升级前把当前应用内播放转成可重新解析的请求（队列/默认歌单/手动 BV）。</summary>
    private SongRequest BuildResumeRequest()
    {
        var entry = _currentOwnEntry;
        if (entry == null) return null;

        if (entry.QueueItem != null && entry.QueueItem.Request != null)
        {
            return entry.QueueItem.Request;
        }

        if (entry.Track != null && !string.IsNullOrWhiteSpace(entry.Track.Id))
        {
            return new SongRequest
            {
                Raw = entry.Track.DisplayName,
                Source = entry.Track.Source == PlaylistSource.QQMusic ? SongSource.QQ : SongSource.Netease,
                Query = entry.Track.Id,
                IsId = true,
                HintTitle = entry.Track.Title,
                HintArtist = entry.Track.Artist
            };
        }

        if (!string.IsNullOrWhiteSpace(entry.Bvid))
        {
            return new SongRequest
            {
                Raw = entry.Bvid,
                Source = SongSource.Bilibili,
                Query = entry.Bvid,
                IsVideo = true
            };
        }

        return null;
    }

    private void SaveQueueForUpdate()
    {
        // Updater 在后台线程回调；队列只能在 UI 线程枚举。
        // 不依赖 HUD 句柄（HUD 可能从未显示），用启动时记录的 UI 线程 ID + SynchronizationContext。
        if (System.Threading.Thread.CurrentThread.ManagedThreadId != _uiThreadId)
        {
            try { _ui.Send(_ => SaveQueueForUpdate(), null); }
            catch (Exception ex) { Logger.Write("update queue marshal: " + ex.Message); }
            return;
        }

        var requests = new System.Collections.Generic.List<SongRequest>();
        var itemScIds = new System.Collections.Generic.List<long>();
        var itemLocalFlags = new System.Collections.Generic.List<bool>();
        var itemPriorityTiers = new System.Collections.Generic.List<int>();
        var itemPinnedFlags = new System.Collections.Generic.List<bool>();
        // 只保存还没播的待播队列：队列满 20 首时不会丢掉任何一首
        foreach (var item in _queue.Items)
        {
            if (item != null && item.Request != null)
            {
                requests.Add(item.Request);
                itemScIds.Add(item.SourceSuperChatId);
                itemLocalFlags.Add(item.IsLocalTestRequest);
                itemPriorityTiers.Add(item.PriorityTier);
                itemPinnedFlags.Add(item.Pinned);
            }
        }
        var current = BuildResumeRequest();
        var currentQueueItem = _currentOwnEntry != null && _currentOwnEntry.Kind == OwnKind.Queue
            ? _currentOwnEntry.QueueItem
            : null;
        var currentScId = currentQueueItem != null ? currentQueueItem.SourceSuperChatId : 0;
        var currentLocalFlag = currentQueueItem != null && currentQueueItem.IsLocalTestRequest;
        var position = HasOwnPlayback && _latest.HasSession ? Math.Max(0, _latest.Position.TotalSeconds) : 0;
        var saved = QueuePersistence.Save(requests, current, position, itemScIds, itemLocalFlags, currentScId, currentLocalFlag,
            itemPriorityTiers, itemPinnedFlags);
        Logger.Write("update queue " + (saved ? "saved: " : "save failed: ") + requests.Count + " pending" +
                     (current == null ? "" : " + current " + current.Query + " @" + position.ToString("0.0") + "s"));
        if (!saved) ShowOverlayToast("点歌队列保存失败，更新后可能无法恢复待播歌曲");
    }

    /// <summary>启动时恢复上次热更新前保存的队列，并自动接着播第一首。</summary>
    private void RestoreQueueAfterUpdate()
    {
        if (_demo) return;
        if (Environment.GetCommandLineArgs().Any(a => a.StartsWith("--fake-danmaku=", StringComparison.OrdinalIgnoreCase)))
        {
            QueuePersistence.Clear();
            return;
        }

        var snapshot = QueuePersistence.Load();
        if (snapshot == null) return;
        if (snapshot.Requests.Count == 0 && snapshot.CurrentRequest == null)
        {
            QueuePersistence.Clear();
            return;
        }

        var restored = 0;
        _resumeSeekSeconds = 0;
        var savedMaxSize = _queue.MaxSize;
        // 恢复时按文件里的实际数量临时放宽，避免普通 20 首 + 付费 3 首溢出被截断
        var restoreCount = snapshot.Requests.Count + (snapshot.CurrentRequest != null ? 1 : 0);
        _queue.MaxSize = Math.Max(savedMaxSize, restoreCount);

        // 先恢复升级瞬间正在播的那首，再恢复待播队列；这样它会第一个接着播
        if (snapshot.CurrentRequest != null && !string.IsNullOrWhiteSpace(snapshot.CurrentRequest.Query))
        {
            var currentResult = _queue.Enqueue(snapshot.CurrentRequest, ignoreLimits: true, ignoreRequesterLimit: true);
            if (currentResult.Accepted)
            {
                currentResult.Item.SkipBlacklistCheck = true; // 升级恢复队列按需求 4.3 不受黑名单拦截
                currentResult.Item.SkipDurationCheck = true; // 保住升级瞬间正在播的歌续播，不被时长上限中途打断
                currentResult.Item.SourceSuperChatId = snapshot.CurrentSuperChatId;
                currentResult.Item.IsLocalTestRequest = snapshot.CurrentIsLocalTest;
                restored++;
                _resumeSeekSeconds = Math.Max(0, snapshot.CurrentPositionSeconds);
            }
        }

        for (var i = 0; i < snapshot.Requests.Count; i++)
        {
            var request = snapshot.Requests[i];
            if (request == null || string.IsNullOrWhiteSpace(request.Query)) continue;
            var result = _queue.Enqueue(request, ignoreLimits: true, ignoreRequesterLimit: true);
            if (result.Accepted)
            {
                result.Item.SkipBlacklistCheck = true; // 升级恢复队列豁免黑名单
                result.Item.SourceSuperChatId = i < snapshot.ItemSuperChatIds.Count ? snapshot.ItemSuperChatIds[i] : 0;
                result.Item.PriorityTier = i < snapshot.ItemPriorityTiers.Count ? snapshot.ItemPriorityTiers[i] : 0;
                result.Item.Pinned = i < snapshot.ItemPinnedFlags.Count && snapshot.ItemPinnedFlags[i];
                if (result.Item.PriorityTier == QueueItem.PriorityGift && result.Item.SourceSuperChatId == 0)
                {
                    // 送礼插队项在热更新前已消费过资格：恢复后保持插队层级，若后续未播成被移除仍可凭同场次 epoch 退还
                    result.Item.UsedGiftPriority = true;
                    result.Item.GiftPriorityUid = result.Item.Request != null ? result.Item.Request.RequesterUid : 0;
                    result.Item.GiftPriorityUserName = result.Item.Requester ?? "";
                    result.Item.GiftPriorityEpoch = _giftPriority.CurrentEpoch;
                    _giftPriorityPendingItems.Add(result.Item);
                }
                result.Item.IsLocalTestRequest = i < snapshot.ItemLocalTestFlags.Count && snapshot.ItemLocalTestFlags[i];
                restored++;
            }
        }
        _queue.MaxSize = savedMaxSize;
        QueuePersistence.Clear();
        Logger.Write("update queue restored: " + restored);

        if (restored > 0)
        {
            _tray.ShowBalloonTip(3500, "Music Toppin", "更新完成，已恢复 " + restored + " 首点歌。", ToolTipIcon.Info);
            StartNextQueuedSong();
        }
    }

    private void ShowUpdateDialog(UpdateInfo info)
    {
        if (_updateDialogOpen) return;
        _updateDialogOpen = true;
        try
        {
            using (var dialog = new UpdateDialog(info, ExitApp))
            {
                dialog.BeforeInstall = SaveQueueForUpdate;
                dialog.ShowDialog(_hud);
            }
        }
        catch (Exception ex)
        {
            Logger.Write("dialog: " + ex.GetType().Name + " " + ex.Message + " | " + ex.StackTrace);
        }
        finally
        {
            _updateDialogOpen = false;
        }
    }
    private void PromptAndPlayBv()
    {
        if (!_settings.VideoRequestEnabled)
        {
            _tray.ShowBalloonTip(2600, "Music Toppin", "视频点播已关闭，可在托盘「播放控制 → 视频点播」里开启。", ToolTipIcon.Warning);
            return;
        }

        using (var prompt = new PromptDialog("播放 B 站视频", "输入 BV 号或视频链接（例如 BV1xx411c7mD）"))
        {
            if (prompt.ShowDialog(_hud) != DialogResult.OK) return;
            var text = prompt.Value;
            if (string.IsNullOrWhiteSpace(text)) return;

            string bvid;
            if (!Bilibili.TryExtractBvid(text, out bvid))
            {
                if (text.Trim().StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    bvid = Bilibili.ResolveShortLink(text.Trim());
                }
            }

            if (string.IsNullOrWhiteSpace(bvid))
            {
                _tray.ShowBalloonTip(2500, "Music Toppin", "没认出 BV 号", ToolTipIcon.Warning);
                return;
            }

            _ = PlayBvidAsync(bvid);
        }
    }

    private async Task PlayBvidAsync(string bvid)
    {
        var generation = 0;
        try
        {
            // 手动点播沿用基线语义：先停旧曲再解析，避免解析期间旧曲自然结束回调递增 _playGeneration 把本次手动 BV 静默作废
            if (HasOwnPlayback) StopOwnPlayback();
            _manualPlaybackPending = true;
            _ringReverseOnce = false;
            generation = ++_playGeneration;

            _tray.ShowBalloonTip(1500, "Music Toppin", "正在解析 " + bvid + " …", ToolTipIcon.Info);

            var song = await Task.Run(() => Bilibili.Resolve(bvid));
            if (generation != _playGeneration) return;
            if (song == null)
            {
                _tray.ShowBalloonTip(3000, "Music Toppin", "解析失败：视频不存在、需要登录或当前网络取不到直链", ToolTipIcon.Warning);
                // 先释放 _manualPlaybackPending 再续播，避免 StartNextQueuedSong 因 HasOwnPlayback=true 直接 return 造成空场
                _manualPlaybackPending = false;
                ContinuePlayback();
                return;
            }

            if (SongDurationLimit.ShouldEnforce(
                    _settings.MaxSongDurationMinutes,
                    isDefaultPlaylist: false,
                    isSuperChat: false,
                    isLocalTest: true, // 主播手动 BV / --play-bv 按「本地测试/遥控」开关口径
                    applyToSuperChat: _settings.MaxDurationApplyToSuperChat,
                    applyToLocalTest: _settings.MaxDurationApplyToLocalTest) &&
                SongDurationLimit.IsExceeded(song.Duration, _settings.MaxSongDurationMinutes))
            {
                var manualDurMsg = SongDurationLimit.FormatRejectMessage(song.Title, song.Duration, _settings.MaxSongDurationMinutes);
                NotifyManualDurationBlocked(manualDurMsg);
                // 拒绝后立刻接着播队列/默认歌单，避免空场，也不误清前进栈
                _manualPlaybackPending = false;
                ContinuePlayback();
                return;
            }

            // 放行后再清前进栈，拒绝场景保留前进历史
            _forwardOwn.Clear();
            _activeSong = song;
            _videoBvid = bvid;
            var videoClientActive = HasActiveVideoClientNow();
            if (videoClientActive) VideoCache.Prefetch(bvid);
            else Logger.Write("video cache: skip prefetch (no active /video source), audio-only");
            _currentOwnEntry = new OwnHistoryEntry
            {
                Kind = OwnKind.Bilibili,
                Song = song,
                Bvid = bvid
            };
            RecordRequestHistory(song, "手动点播", true, bvid, recordStats: false);

            _videoFollowEffective = (_settings.VideoAudio == 1 && videoClientActive);
            // 起播先把 _videoBvid 与声音标志推进叠加层快照，让小窗 <video> 与音频 PlayAsync 并行起步（减少懒加载画面滞后）
            RefreshOverlaySnapshot();
            if (_videoFollowEffective)
            {
                if (_currentOwnEntry != null) _currentOwnEntry.Started = true;
                _ownPlayedCount++;
                StartVideoPlayback(song);
                RecordStatsLogEntry(song, "手动点播", 0, true, bvid);
                return;
            }
            if (_settings.VideoAudio == 1)
            {
                Logger.Write("video audio: follow requested but no active /video client, fallback to app player audio");
            }

            var pl = EnsurePlayer();
            pl.Volume = EffectiveVolumePercentFor(song, _videoBvid) / 100f;
            await pl.PlayAsync(song);
            if (generation != _playGeneration) return;
            await ApplyResumeSeekAsync(song);
            if (_currentOwnEntry != null) _currentOwnEntry.Started = true;
            _ownPlayedCount++;
            RecordStatsLogEntry(song, "手动点播", 0, true, bvid);
            PushOwnState(song, new PlaybackState { Playing = true, Duration = song.Duration });
        }
        catch (Exception ex)
        {
            Logger.Write("play bv: " + ex.Message);
            if (generation == _playGeneration)
            {
                // 只有本次调用仍持有 pending 代次才清理标志并收尾，绝不清掉取代它的新一轮手动 BV 的 pending 标记
                _tray.ShowBalloonTip(4000, "Music Toppin", ex.Message, ToolTipIcon.Warning);
                _manualPlaybackPending = false;
                StopOwnPlayback();
                ContinuePlayback();
            }
        }
        finally
        {
            if (generation == _playGeneration) _manualPlaybackPending = false;
        }
    }

    private void OnOwnPlaybackState(PlaybackState state)
    {
        var song = _player == null ? null : _player.Current;

        if (state.Ended)
        {
            // 只处理「当前这首」的结束，避免重复 Ended 把下一首也切掉
            if (song == null || song != _activeSong) return;

            // 一首放完：点歌队列优先，空了再回默认歌单；切歌间隙保留上一份显示，避免 OBS 闪白
            StopOwnPlayback(keepDisplayed: true);
            ContinuePlayback();
            return;
        }

        if (song == null) return;
        PushOwnState(song, state);
    }

    private void PushOwnState(ResolvedSong song, PlaybackState state)
    {
        if (song == null) return;

        // 投票播放周期 key 在 _service 判空前维护：换歌（PlayedCount 变）清零，同周期轮询 key 不变不清票
        var voteRequester = _currentOwnEntry != null && _currentOwnEntry.QueueItem != null
            ? (_currentOwnEntry.QueueItem.Requester ?? "")
            : "";
        var voteSongKey = (song.Title ?? "") + "|" + (song.Artist ?? "") + "|" + voteRequester + "|" + _ownPlayedCount;
        if (!string.Equals(voteSongKey, _voteSkipSongKey, StringComparison.Ordinal))
        {
            _voteSkipSongKey = voteSongKey;
            _voteSkip.Reset();
        }

        if (_service == null) return;

        // 本应用播放时也把会话历史喂给 HUD/环状，让「上一首」显示真实曲目
        var prevTitles = new string[NowPlaying.HistorySlots];
        var prevArtists = new string[NowPlaying.HistorySlots];
        var prevCount = 0;
        for (var i = _ownHistory.Count - 1; i >= 0 && prevCount < NowPlaying.HistorySlots; i--)
        {
            var past = _ownHistory[i];
            if (past == null || past.Song == null || string.IsNullOrWhiteSpace(past.Song.Title)) continue;
            prevTitles[prevCount] = past.Song.Title;
            prevArtists[prevCount] = past.Song.Artist ?? "";
            prevCount++;
        }

        var np = new NowPlaying(
            true, song.Title, song.Artist, state.Position,
            state.Duration > TimeSpan.Zero ? state.Duration : song.Duration,
            state.Playing, true,
            prevTitles, prevArtists, prevCount, _ownPlayedCount);
        np.RingReverse = _ringReverseOnce;
        np.Requester = voteRequester;
        if (HudStyleInfo.HasBuiltInLyrics(_settings.Style))
        {
            HudStyleInfo.FillLyrics(LyricsService.Snapshot(), np.Position, np.HasTimeline, np.TimelineEstimated,
                out np.LyricLine, out np.NextLyricLine, out np.LyricProgress);
        }

        // 「下一首」必须先和点歌列表编号对齐：有点歌队列时总是显示/播放队列第 1 首。
        // 只有队列为空、且刚回过上一首时，才把前进栈里的歌作为下一首。
        var next = _queue.PeekNext();
        var forward = _forwardOwn.Count > 0 ? _forwardOwn[_forwardOwn.Count - 1] : null;
        if (next != null)
        {
            np.NextTitle = next.DisplayName;
            np.NextArtist = next.Artist;
            np.QueueCount = _queue.Count;
        }
        else if (forward != null && forward.Song != null)
        {
            np.NextTitle = forward.Song.Title;
            np.NextArtist = forward.Song.Artist;
            np.QueueCount = 1;
        }
        else if (_settings.DefaultPlaylistEnabled && HasAnyDefaultPlaylist() && !_outroMode)
        {
            var peek = _playlistSelector.PeekNext(_playlistConfig, DateTime.Now);
            if (peek != null && peek.Track != null)
            {
                np.NextTitle = peek.Track.Title;
                np.NextArtist = peek.Track.Artist;
                np.QueueCount = 1;
            }
            else
            {
                // 目标歌单尚未加载完成：绝不用无关旧歌单缓存兜底冒充下一首（F-H1），后台预热加载后再刷新锁定预告
                np.NextTitle = "";
                np.NextArtist = "";
                np.QueueCount = 0;
                KickDefaultPlaylistTargetWarmup();
            }
        }

        _service.SetOwnPlayback(np);
        UpdateLyrics(song);
        UpdateOwnCover(song);
        RefreshOverlaySnapshot();
    }

    private void KickDefaultPlaylistTargetWarmup()
    {
        if (_playlistWarmupRunning || _exiting) return;
        if (_playlistConfig.Playlists.Count == 0) return;
        var targetKey = _playlistConfig.ResolveActiveTargetKey(DateTime.Now);
        if (_playlistSelector.IsTargetScopeLoaded(_playlistConfig, targetKey)) return;
        _playlistWarmupRunning = true;
        _ = WarmupDefaultPlaylistAsync();
    }

    private async Task WarmupDefaultPlaylistAsync()
    {
        try
        {
            await EnsureDefaultPlaylistAsync();
            if (_exiting) return;
            if (_playlistSelector.PeekNext(_playlistConfig, DateTime.Now) == null) return;
            if (HasOwnPlayback && _activeSong != null)
            {
                PushOwnState(_activeSong, new PlaybackState { Playing = _latest.Playing, Position = _latest.Position, Duration = _latest.Duration });
            }
            else
            {
                RefreshOverlaySnapshot();
            }
        }
        catch (Exception ex)
        {
            Logger.Write("default playlist warmup: " + ex.Message);
        }
        finally
        {
            _playlistWarmupRunning = false;
        }
    }

    private ToolStripMenuItem BuildVinylDirectionMenu()
    {
        var menu = new ToolStripMenuItem("黑胶探出方向（仅黑胶卡片）");
        var labels = new[] { "自动（按屏幕象限，默认）", "左上", "右上", "左下", "右下" };
        var items = new ToolStripMenuItem[labels.Length];
        for (var i = 0; i < labels.Length; i++)
        {
            var mode = i;
            var item = new ToolStripMenuItem(labels[i], null, (_, _) =>
            {
                _settings.VinylPeekDirection = mode;
                _settings.Save();
                UpdateVinylDirection();
                RefreshOverlaySnapshot();
            });
            items[i] = item;
            menu.DropDownItems.Add(item);
        }
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("浏览器源 URL 参数：?vinylDir=tl|tr|bl|br") { Enabled = false });
        menu.DropDownOpening += (_, _) =>
        {
            for (var i = 0; i < items.Length; i++) items[i].Checked = _settings.VinylPeekDirection == i;
        };
        return menu;
    }

    private void UpdateVinylDirection()
    {
        if (_hud == null || _hud.IsDisposed) return;
        var setting = VinylCover.ClampSetting(_settings.VinylPeekDirection);
        var area = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.WorkingArea : new Rectangle(0, 0, 1920, 1080);
        try
        {
            if (_hud.IsHandleCreated) area = Screen.FromRectangle(_hud.Bounds).WorkingArea;
        }
        catch { }

        var dir = VinylCover.ResolveDesktopDirection(
            setting,
            _hud.Left, _hud.Top, _hud.Width, _hud.Height,
            area.Left, area.Top, area.Width, area.Height);
        _hud.SetVinylDirection(dir);
    }

    private void ClearCover()
    {
        _coverGeneration++;
        _coverKey = "";
        _coverBytes = null;
        _coverNonce = 0; // 无封面信号固定为 0；下一次有封面由 _coverNonceSeq.NextActiveNonce() 给全新单调序号
        if (_hud != null && !_hud.IsDisposed) _hud.SetVinylCover(null);
        RefreshOverlaySnapshot();
    }

    private void ApplyCoverBytes(int generation, string key, byte[] pngBytes)
    {
        if (_exiting || generation != _coverGeneration || !string.Equals(key, _coverKey, StringComparison.Ordinal)) return;
        if (pngBytes == null || pngBytes.Length == 0)
        {
            _coverBytes = null;
            _coverNonce = 0;
            if (_hud != null && !_hud.IsDisposed) _hud.SetVinylCover(null);
            RefreshOverlaySnapshot();
            return;
        }

        var bmp = VinylCoverBitmap.DecodeBitmap(pngBytes);
        if (bmp == null)
        {
            _coverBytes = null;
            _coverNonce = 0;
            if (_hud != null && !_hud.IsDisposed) _hud.SetVinylCover(null);
            RefreshOverlaySnapshot();
            return;
        }

        _coverBytes = pngBytes;
        _coverNonce = _coverNonceSeq.NextActiveNonce(); // 严格递增不复用，保证浏览器 400ms 轮询必检测到版本变化重拉新图
        if (_hud != null && !_hud.IsDisposed) _hud.SetVinylCover(bmp);
        else bmp.Dispose();
        RefreshOverlaySnapshot();
    }

    private void UpdateOwnCover(ResolvedSong song)
    {
        if (song == null || string.IsNullOrWhiteSpace(song.CoverUrl))
        {
            if (!string.IsNullOrEmpty(_coverKey) || _coverBytes != null || _coverNonce != 0)
                ClearCover();
            return;
        }

        var key = "url:" + song.CoverUrl.Trim();
        if (string.Equals(key, _coverKey, StringComparison.Ordinal)) return;

        // 切歌立刻清掉旧封面，避免「新歌名配旧封面」闪帧，并立即同步给浏览器源
        _coverKey = key;
        var generation = ++_coverGeneration;
        _coverBytes = null;
        _coverNonce = 0;
        if (_hud != null && !_hud.IsDisposed) _hud.SetVinylCover(null);
        RefreshOverlaySnapshot();

        byte[] cached;
        if (_coverCache.TryGet(key, out cached))
        {
            ApplyCoverBytes(generation, key, cached);
            return;
        }

        if (_coverCache.IsNegativelyCached(key, DateTime.UtcNow)) return;

        var url = song.CoverUrl.Trim();
        System.Threading.ThreadPool.QueueUserWorkItem(_ =>
        {
            var raw = VinylCover.DownloadImageBytes(url);
            var png = VinylCoverBitmap.NormalizeToSquarePng(raw);
            if (png != null) _coverCache.Put(key, png);
            else _coverCache.MarkFailed(key, DateTime.UtcNow);

            _ui.Post(__ => ApplyCoverBytes(generation, key, png), null);
        });
    }

    private void OnExternalThumbnail(string trackKey, byte[] rawBytes)
    {
        _ui.Post(_ =>
        {
            if (_exiting || HasOwnPlayback) return;
            if (string.IsNullOrEmpty(trackKey) || rawBytes == null || rawBytes.Length == 0)
            {
                // 切歌开始 / SMTC 无缩略图：立刻清空旧封面
                if (!string.IsNullOrEmpty(_coverKey) || _coverBytes != null || _coverNonce != 0)
                {
                    ClearCover();
                    RefreshOverlaySnapshot();
                }
                return;
            }

            var key = "smtc:" + trackKey;
            _coverKey = key;
            var generation = ++_coverGeneration;
            _coverBytes = null;
            _coverNonce = 0;
            if (_hud != null && !_hud.IsDisposed) _hud.SetVinylCover(null);
            RefreshOverlaySnapshot();

            System.Threading.ThreadPool.QueueUserWorkItem(__ =>
            {
                var png = VinylCoverBitmap.NormalizeToSquarePng(rawBytes);
                _ui.Post(___ => ApplyCoverBytes(generation, key, png), null);
            });
        }, null);
    }

    private void UpdateLyrics(ResolvedSong song)
    {
        if (song == null)
        {
            LyricsService.Clear();
            return;
        }

        if (string.Equals(song.SourceLabel, "本地", StringComparison.Ordinal) || !string.IsNullOrEmpty(song.LocalPath))
        {
            var localWanted = HudStyleInfo.ShouldLoadLocalLyrics(
                _settings.Style, _settings.Overlay, _settings.LyricsEnabled, _settings.TaskbarLyricsEnabled);
            if (!localWanted)
            {
                LyricsService.Clear();
                return;
            }
            LyricsService.SetLocalLyrics(song.LocalPath, song.Title, song.Artist);
            return;
        }

        if (!LyricsWanted)
        {
            LyricsService.Clear();
            return;
        }

        LyricsService.SetSong(song.Title, song.Artist, song.SourceLabel, song.PageUrl);
    }

    private void StopOwnPlayback(bool keepDisplayed = false)
    {
        if (!_suppressOwnHistory) RememberOwnEntry(_currentOwnEntry);
        _currentOwnEntry = null;
        _ringReverseOnce = false;

        _playingFromQueue = false;
        _playingDefaultPlaylist = false;
        _resumeSeekSeconds = 0;
        _voteSkip.Reset();
        _voteSkipSongKey = "";
        _manualPlaybackPending = false;
        _playGeneration++;
        _activeSong = null;
        _videoBvid = "";
        StopVideoTimer();
        _queue.ClearCurrent();
        try { if (_player != null) _ = _player.StopAsync(); } catch { }
        LyricsService.Clear();
        ClearCover();
        if (!keepDisplayed && _service != null) _service.SetOwnPlayback(null);
        UpdateQueueMenu();
        UpdateDefaultPlaylistMenu();
    }

    private void RememberOwnEntry(OwnHistoryEntry entry)
    {
        if (entry == null || entry.Song == null || !entry.Started) return;
        if (_ownHistory.Count > 0 && ReferenceEquals(_ownHistory[_ownHistory.Count - 1], entry)) return;

        _ownHistory.Add(entry);
        while (_ownHistory.Count > 12) _ownHistory.RemoveAt(0);
    }

    private WebView2Player EnsurePlayer()
    {
        if (_player == null)
        {
            _player = new WebView2Player
            {
                Volume = ClampVolume(_settings.PlayerVolume) / 100f,
                LoudnessNormalize = _settings.LoudnessNormalize,
                OutputDeviceId = _settings.PlayerOutputDevice ?? "",
                OutputDeviceName = _settings.PlayerOutputDeviceName ?? ""
            };
            _player.StateChanged += OnOwnPlaybackState;
            _player.Failed += OnPlayerFailed;
            _player.SinkFailed += OnPlayerSinkFailed;
            _player.Notice += OnPlayerNotice;
        }
        return _player;
    }

    // ---- 点歌音量 ----

    private ToolStripMenuItem BuildVolumeMenu()
    {
        var menu = new ToolStripMenuItem("点歌音量");

        foreach (var percent in new[] { 100, 80, 60, 50, 40, 20, 0 })
        {
            var value = percent;
            var item = new ToolStripMenuItem(percent == 0 ? "静音" : percent + "%", null, (_, _) => SetPlayerVolume(value));
            item.Tag = percent;
            menu.DropDownItems.Add(item);
        }

        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("自定义…", null, (_, _) =>
        {
            using (var dialog = new VolumeDialog(_settings.PlayerVolume, ApplyPlayerVolume, SetPlayerVolume))
            {
                dialog.ShowDialog(_hud);
            }
        }));

        menu.DropDownOpening += (_, _) => SyncVolumeMenu(menu);
        return menu;
    }

    private void SyncVolumeMenu(ToolStripMenuItem menu)
    {
        menu.Text = "点歌音量：" + _settings.PlayerVolume + "%";

        foreach (ToolStripItem item in menu.DropDownItems)
        {
            var menuItem = item as ToolStripMenuItem;
            if (menuItem == null || !(menuItem.Tag is int)) continue;

            menuItem.Checked = (int)menuItem.Tag == _settings.PlayerVolume;
        }
    }

    private static int ClampVolume(int percent)
    {
        return Math.Max(0, Math.Min(100, percent));
    }

    private int EffectiveVolumePercentFor(ResolvedSong song, string videoBvid)
    {
        return VideoVolumePolicy.IsBilibiliTrack(song, videoBvid)
            ? VideoVolumePolicy.ResolveEffectivePercent(_settings.VideoVolume, _settings.PlayerVolume)
            : ClampVolume(_settings.PlayerVolume);
    }

    private ToolStripMenuItem BuildVideoVolumeMenu()
    {
        var menu = new ToolStripMenuItem("视频点播音量");
        var presets = new[] { -1, 200, 150, 120, 100, 80, 60, 40, 0 };
        foreach (var preset in presets)
        {
            if (preset == 200) menu.DropDownItems.Add(new ToolStripSeparator());
            var value = preset;
            var label = preset == VideoVolumePolicy.FollowPlayerVolume
                ? "跟随点歌音量（默认）"
                : preset == 0 ? "静音（0%）"
                : preset > 100 ? preset + "%（增益）"
                : preset + "%";
            var item = new ToolStripMenuItem(label, null, (_, _) => SetVideoVolume(value)) { Tag = value };
            menu.DropDownItems.Add(item);
        }
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("自由调节（0%–200%）…", null, (_, _) =>
        {
            var initialSetting = _settings.VideoVolume;
            var currentEff = VideoVolumePolicy.ResolveEffectivePercent(initialSetting, _settings.PlayerVolume);
            using (var dialog = new VolumeDialog(
                "视频点播（BV）音量 · Music Toppin",
                "视频点播（BV）音量",
                "仅作用于 B 站 BV 视频点播；超过 100% 为带软限幅保护的增益",
                currentEff,
                VideoVolumePolicy.MaxPercent,
                ApplyVideoVolume,
                SetVideoVolume,
                onResetToFollow: () => SetVideoVolume(VideoVolumePolicy.FollowPlayerVolume),
                onCancelUnchanged: () => ApplyVideoVolume(initialSetting)))
            {
                dialog.ShowDialog(_hud);
            }
        }));
        menu.DropDownOpening += (_, _) => UpdateVideoVolumeMenu(menu);
        return menu;
    }

    private void UpdateVideoVolumeMenu(ToolStripMenuItem menu)
    {
        var setting = VideoVolumePolicy.ClampSetting(_settings.VideoVolume);
        menu.Text = VideoVolumePolicy.FormatMenuTitle(setting, _settings.PlayerVolume);
        foreach (ToolStripItem item in menu.DropDownItems)
        {
            var mi = item as ToolStripMenuItem;
            if (mi == null || !(mi.Tag is int)) continue;
            mi.Checked = (int)mi.Tag == setting;
        }
    }

    private void ApplyVideoVolume(int setting)
    {
        _settings.VideoVolume = VideoVolumePolicy.ClampSetting(setting);
        if (_player != null && VideoVolumePolicy.IsBilibiliTrack(_activeSong, _videoBvid))
        {
            _ = _player.SetVolumeAsync(EffectiveVolumePercentFor(_activeSong, _videoBvid) / 100f);
        }
        RefreshOverlaySnapshot();
    }

    private void SetVideoVolume(int setting)
    {
        ApplyVideoVolume(setting);
        _settings.Save();
        if (_settings.VideoVolume == VideoVolumePolicy.FollowPlayerVolume)
            ShowToast("视频点播音量已恢复跟随点歌音量（" + ClampVolume(_settings.PlayerVolume) + "%）");
        else if (_settings.VideoVolume == 0)
            ShowToast("视频点播已静音（0%）");
        else if (_settings.VideoVolume > 100)
            ShowToast("视频点播音量已设为 " + _settings.VideoVolume + "%（启用软件增益）");
        else
            ShowToast("视频点播音量已设为 " + _settings.VideoVolume + "%");
    }

    /// <summary>只改内存并立即生效（拖动滑块时实时听），不写注册表。</summary>
    private void ApplyPlayerVolume(int percent)
    {
        _settings.PlayerVolume = ClampVolume(percent);
        if (_player != null) _ = _player.SetVolumeAsync(EffectiveVolumePercentFor(_activeSong, _videoBvid) / 100f);
        if (_settings.VideoVolume == VideoVolumePolicy.FollowPlayerVolume) RefreshOverlaySnapshot();
    }

    private void SetPlayerVolume(int percent)
    {
        ApplyPlayerVolume(percent);
        _settings.Save();
    }

    private void AdjustPlayerVolume(int delta)
    {
        var next = ClampVolume(_settings.PlayerVolume + delta);
        SetPlayerVolume(next);
        ShowOverlayToast("点歌音量 " + next + "%");
        Logger.Write("hotkey volume: " + next + "%");
    }

    // ---- 默认歌单 ----

    private bool HasAnyDefaultPlaylist()
    {
        return _playlistConfig != null && _playlistConfig.Playlists.Count > 0;
    }

    private void LoadMultiPlaylistFromSettings()
    {
        var cfg = new MultiPlaylistConfig
        {
            PlayMode = (PlaylistPlayMode)Math.Max(0, Math.Min(2, _settings.PlaylistPlayMode)),
            ScheduleEnabled = _settings.PlaylistScheduleEnabled
        };
        LoadPlaylistLastPlayed();
        cfg.DeserializePlaylists(_settings.MultiPlaylistRaw);
        cfg.DeserializeSchedules(_settings.PlaylistScheduleRaw);

        // 仅在从未多歌单初始化过时才做旧单歌单迁移；用户主动清空列表后（MultiPlaylistInitialized=true）永不复活旧 ID（F-M2）
        if (!_settings.MultiPlaylistInitialized)
        {
            if (cfg.Playlists.Count == 0)
            {
                var migrated = MultiPlaylistConfig.MigrateFromLegacy(
                    _settings.DefaultPlaylistSource,
                    _settings.NeteasePlaylistId,
                    _settings.NeteasePlaylistName,
                    _settings.QQPlaylistId,
                    _settings.QQPlaylistName);
                foreach (var p in migrated.Playlists) cfg.Playlists.Add(p);
            }
            _settings.MultiPlaylistInitialized = true;
            _settings.MultiPlaylistRaw = cfg.SerializePlaylists();
            if (cfg.Playlists.Count > 0)
            {
                var first = cfg.Playlists[0];
                _settings.DefaultPlaylistSource = (int)first.Source;
                if (first.Source == PlaylistSource.Netease)
                {
                    _settings.NeteasePlaylistId = first.Id;
                    _settings.NeteasePlaylistName = first.Name;
                }
                else if (first.Source == PlaylistSource.QQMusic)
                {
                    _settings.QQPlaylistId = first.Id;
                    _settings.QQPlaylistName = first.Name;
                }
            }
            _settings.Save();
        }
        _playlistConfig = cfg;
    }

    private static bool PlaylistSelectionEquals(MultiPlaylistConfig a, MultiPlaylistConfig b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a == null || b == null) return false;
        if (a.PlayMode != b.PlayMode || a.ScheduleEnabled != b.ScheduleEnabled) return false;
        if (a.Playlists.Count != b.Playlists.Count) return false;
        for (var i = 0; i < a.Playlists.Count; i++)
        {
            if (!string.Equals(a.Playlists[i].Key, b.Playlists[i].Key, StringComparison.Ordinal)) return false;
        }
        return string.Equals(a.SerializeSchedules(), b.SerializeSchedules(), StringComparison.Ordinal);
    }

    private void SaveMultiPlaylistToSettings(MultiPlaylistConfig cfg)
    {
        var prev = _playlistConfig;
        var next = cfg ?? new MultiPlaylistConfig();
        var selectionChanged = !PlaylistSelectionEquals(prev, next);

        _playlistConfig = next;
        _settings.MultiPlaylistRaw = _playlistConfig.SerializePlaylists();
        _settings.MultiPlaylistInitialized = true;
        _settings.PlaylistPlayMode = Math.Max(0, Math.Min(2, (int)_playlistConfig.PlayMode));
        _settings.PlaylistScheduleEnabled = _playlistConfig.ScheduleEnabled;
        _settings.PlaylistScheduleRaw = _playlistConfig.SerializeSchedules();

        if (_playlistConfig.Playlists.Count > 0)
        {
            var first = _playlistConfig.Playlists[0];
            _settings.DefaultPlaylistSource = (int)first.Source;
            if (first.Source == PlaylistSource.Netease)
            {
                _settings.NeteasePlaylistId = first.Id;
                _settings.NeteasePlaylistName = first.Name;
            }
            else if (first.Source == PlaylistSource.QQMusic)
            {
                _settings.QQPlaylistId = first.Id;
                _settings.QQPlaylistName = first.Name;
            }
        }
        else
        {
            _settings.DefaultPlaylistSource = 0;
            _settings.DefaultPlaylistEnabled = false;
            _settings.NeteasePlaylistId = "";
            _settings.NeteasePlaylistName = "";
            _settings.QQPlaylistId = "";
            _settings.QQPlaylistName = "";
        }

        _settings.Save();
        if (_playlistManagerForm != null && !_playlistManagerForm.IsDisposed)
            _playlistManagerForm.SyncPlayMode(_playlistConfig.PlayMode); // F-M5：菜单改模式同步已开窗口

        if (selectionChanged)
        {
            // 仅当影响选曲的配置真正变化时才失效预告，并立即按新配置重新锁定（F-M6）
            _playlistSelector.InvalidatePreview();
            if (_settings.DefaultPlaylistEnabled && HasAnyDefaultPlaylist())
                _playlistSelector.PeekNext(_playlistConfig, DateTime.Now);
        }

        // 手动保存属于人工恢复动作：清除熔断暂停与加载失败冷却
        ResetDefaultPlaylistCircuitAndCooldown();
        UpdateDefaultPlaylistMenu();

        if (HasOwnPlayback && _activeSong != null)
        {
            PushOwnState(_activeSong, new PlaybackState { Playing = _latest.Playing, Position = _latest.Position, Duration = _latest.Duration });
        }
        else
        {
            RefreshOverlaySnapshot();
        }

        if (_settings.DefaultPlaylistEnabled && HasAnyDefaultPlaylist() && !HasOwnPlayback && _queue.Count == 0)
            _ = StartDefaultPlaylistAsync();
    }

    private void ShowPlaylistManagerForm()
    {
        if (_playlistManagerForm != null && !_playlistManagerForm.IsDisposed)
        {
            _playlistManagerForm.WindowState = FormWindowState.Normal;
            _playlistManagerForm.BringToFront();
            _playlistManagerForm.Activate();
            return;
        }
        _playlistManagerForm = new PlaylistManagerForm(
            _playlistConfig,
            BuildActivePlaylistStatusText,
            cfg =>
            {
                SaveMultiPlaylistToSettings(cfg);
                ShowToast("已保存多歌单设置（" + cfg.Playlists.Count + " 个歌单）");
            });
        _playlistManagerForm.FormClosed += (sender, _) =>
        {
            if (ReferenceEquals(_playlistManagerForm, sender)) _playlistManagerForm = null;
        };
        _playlistManagerForm.Show();
    }

    private string BuildActivePlaylistStatusText()
    {
        if (_playlistConfig.Playlists.Count == 0) return "默认歌单：未设置";
        var modeText = _playlistConfig.PlayMode == PlaylistPlayMode.TimeWeightedRandom ? "时间权重随机"
            : (_playlistConfig.PlayMode == PlaylistPlayMode.Shuffle ? "随机洗牌" : "顺序");
        bool missing;
        var targetKey = _playlistConfig.ResolveActiveTargetKey(DateTime.Now, out missing);
        var scopeText = "全部歌单";
        if (targetKey != MultiPlaylistConfig.AllTargetKey)
        {
            var entry = _playlistConfig.FindByKey(targetKey);
            if (entry != null) scopeText = entry.PlatformLabel + "·" + entry.DisplayName;
        }
        var paused = IsDefaultPlaylistPaused();
        var status = "默认歌单：" + _playlistConfig.Playlists.Count + " 个 · " + modeText + " · 当前：" + scopeText;
        if (missing) status += "（原时段目标已删，回落全部）";
        if (paused) status += " · 连续失败已暂停";
        else if (!_settings.DefaultPlaylistEnabled) status += " · 已暂停";
        else if (_playingDefaultPlaylist) status += " · 播放中";
        return status;
    }

    private void SetDefaultPlaylistPlayMode(PlaylistPlayMode mode)
    {
        if (_playlistConfig.PlayMode == mode)
        {
            UpdateDefaultPlaylistMenu();
            return;
        }
        var next = _playlistConfig.Clone();
        next.PlayMode = mode;
        SaveMultiPlaylistToSettings(next);
        var toast = mode == PlaylistPlayMode.TimeWeightedRandom
            ? "默认歌单：已切换为时间权重随机（越久未播权重越高）"
            : (mode == PlaylistPlayMode.Shuffle ? "默认歌单：已切换为随机洗牌（不短重复）" : "默认歌单：已切换为顺序播放");
        ShowToast(toast);
    }

    private static string PlaylistLastPlayedPath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MusicToppin", "playlist-last-played.tsv");
    }

    private void LoadPlaylistLastPlayed()
    {
        try
        {
            var path = PlaylistLastPlayedPath();
            if (File.Exists(path)) _playlistSelector.DeserializeLastPlayed(File.ReadAllText(path));
        }
        catch { }
    }

    private void SavePlaylistLastPlayed()
    {
        try
        {
            var path = PlaylistLastPlayedPath();
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, _playlistSelector.SerializeLastPlayed(), new System.Text.UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
        catch { }
    }

    private ToolStripMenuItem BuildDefaultPlaylistMenu()
    {
        var menu = new ToolStripMenuItem("默认歌单");

        _defaultPlaylistStatus = new ToolStripMenuItem("默认歌单：未设置") { Enabled = false };
        _defaultPlaylistUseNetease = new ToolStripMenuItem("使用网易云歌单", null, (_, _) => SetDefaultPlaylistSource(PlaylistSource.Netease)) { Tag = 1 };
        _defaultPlaylistUseQQ = new ToolStripMenuItem("使用 QQ 音乐歌单", null, (_, _) => SetDefaultPlaylistSource(PlaylistSource.QQMusic)) { Tag = 2 };
        _defaultPlaylistModeSeq = new ToolStripMenuItem("轮播模式：顺序播放", null, (_, _) => SetDefaultPlaylistPlayMode(PlaylistPlayMode.Sequential));
        _defaultPlaylistModeShuffle = new ToolStripMenuItem("轮播模式：随机洗牌（不短重复）", null, (_, _) => SetDefaultPlaylistPlayMode(PlaylistPlayMode.Shuffle));
        _defaultPlaylistModeTimeWeighted = new ToolStripMenuItem("轮播模式：时间权重随机（越久越易抽中）", null, (_, _) => SetDefaultPlaylistPlayMode(PlaylistPlayMode.TimeWeightedRandom));
        _defaultPlaylistToggle = new ToolStripMenuItem("暂停默认歌单", null, (_, _) => ToggleDefaultPlaylist());
        _defaultPlaylistNext = new ToolStripMenuItem("下一首（默认歌单）", null, (_, _) => SkipDefaultPlaylist());
        _defaultPlaylistClear = new ToolStripMenuItem("清除默认歌单", null, (_, _) => ClearDefaultPlaylist());

        menu.DropDownItems.Add(_defaultPlaylistStatus);
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("多歌单与轮播设置…", null, (_, _) => ShowPlaylistManagerForm()));
        menu.DropDownItems.Add(_defaultPlaylistModeSeq);
        menu.DropDownItems.Add(_defaultPlaylistModeShuffle);
        menu.DropDownItems.Add(_defaultPlaylistModeTimeWeighted);
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("设置网易云歌单…", null, (_, _) => PromptDefaultPlaylist(PlaylistSource.Netease)));
        menu.DropDownItems.Add(new ToolStripMenuItem("设置 QQ 音乐歌单…", null, (_, _) => PromptDefaultPlaylist(PlaylistSource.QQMusic)));
        _defaultPlaylistLegacySep = new ToolStripSeparator();
        menu.DropDownItems.Add(_defaultPlaylistLegacySep);
        menu.DropDownItems.Add(_defaultPlaylistUseNetease);
        menu.DropDownItems.Add(_defaultPlaylistUseQQ);
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(_defaultPlaylistToggle);
        menu.DropDownItems.Add(_defaultPlaylistNext);
        menu.DropDownItems.Add(_defaultPlaylistClear);
        menu.DropDownOpening += (_, _) => UpdateDefaultPlaylistMenu();

        return menu;
    }

    private void UpdateDefaultPlaylistMenu()
    {
        if (_defaultPlaylistStatus == null) return;

        var source = CurrentPlaylistSource;
        var id = PlaylistId(source);
        var hasAny = HasAnyDefaultPlaylist();
        var paused = IsDefaultPlaylistPaused();

        if (_playlistConfig.Playlists.Count > 1 || _playlistConfig.ScheduleEnabled)
        {
            _defaultPlaylistStatus.Text = BuildActivePlaylistStatusText();
        }
        else if (source == PlaylistSource.None || string.IsNullOrWhiteSpace(id))
        {
            _defaultPlaylistStatus.Text = "默认歌单：未设置";
        }
        else
        {
            var name = PlaylistName(source);
            var loaded = _defaultPlaylistTracks.Count > 0 &&
                         string.Equals(_defaultPlaylistLoadedKey, PlaylistKey(source, id), StringComparison.Ordinal);
            if (loaded && !string.IsNullOrWhiteSpace(_defaultPlaylistLoadedName)) name = _defaultPlaylistLoadedName;
            var label = source == PlaylistSource.Netease ? "网易云" : "QQ 音乐";
            var text = "默认歌单：" + label + " · " + (string.IsNullOrWhiteSpace(name) ? id : name);
            if (loaded) text += "（" + _defaultPlaylistTracks.Count + " 首）";
            if (paused) text += " · 连续失败已暂停";
            else if (!_settings.DefaultPlaylistEnabled) text += " · 已暂停";
            else if (_playingDefaultPlaylist) text += " · 播放中";
            _defaultPlaylistStatus.Text = text;
        }

        if (_defaultPlaylistModeSeq != null) _defaultPlaylistModeSeq.Checked = _playlistConfig.PlayMode == PlaylistPlayMode.Sequential;
        if (_defaultPlaylistModeShuffle != null) _defaultPlaylistModeShuffle.Checked = _playlistConfig.PlayMode == PlaylistPlayMode.Shuffle;
        if (_defaultPlaylistModeTimeWeighted != null) _defaultPlaylistModeTimeWeighted.Checked = _playlistConfig.PlayMode == PlaylistPlayMode.TimeWeightedRandom;

        // 多歌单（≥2 个）模式下隐藏旧单歌单「使用网易云/QQ 音乐歌单」项，避免与多歌单配置双fact源冲突（F-M3）
        var multiActive = _playlistConfig.Playlists.Count > 1;
        _defaultPlaylistUseNetease.Visible = !multiActive;
        _defaultPlaylistUseQQ.Visible = !multiActive;
        if (_defaultPlaylistLegacySep != null) _defaultPlaylistLegacySep.Visible = !multiActive;
        _defaultPlaylistUseNetease.Checked = !multiActive && source == PlaylistSource.Netease;
        _defaultPlaylistUseQQ.Checked = !multiActive && source == PlaylistSource.QQMusic;

        _defaultPlaylistToggle.Text = paused
            ? "恢复默认歌单（清除暂停）"
            : (_settings.DefaultPlaylistEnabled ? "暂停默认歌单" : "开始默认歌单");
        _defaultPlaylistToggle.Enabled = hasAny;
        _defaultPlaylistNext.Enabled = hasAny;
        _defaultPlaylistClear.Enabled = hasAny || !string.IsNullOrWhiteSpace(_settings.NeteasePlaylistId) ||
                                        !string.IsNullOrWhiteSpace(_settings.QQPlaylistId);
    }

    private PlaylistSource CurrentPlaylistSource
    {
        get
        {
            var value = _settings.DefaultPlaylistSource;
            return value == 1 ? PlaylistSource.Netease : value == 2 ? PlaylistSource.QQMusic : PlaylistSource.None;
        }
    }

    private string PlaylistId(PlaylistSource source)
    {
        return source == PlaylistSource.Netease ? (_settings.NeteasePlaylistId ?? "")
            : source == PlaylistSource.QQMusic ? (_settings.QQPlaylistId ?? "") : "";
    }

    private string PlaylistName(PlaylistSource source)
    {
        return source == PlaylistSource.Netease ? (_settings.NeteasePlaylistName ?? "")
            : source == PlaylistSource.QQMusic ? (_settings.QQPlaylistName ?? "") : "";
    }

    private static string PlaylistKey(PlaylistSource source, string id)
    {
        return (int)source + "|" + (id ?? "");
    }

    private void PromptDefaultPlaylist(PlaylistSource source)
    {
        var label = source == PlaylistSource.Netease ? "网易云" : "QQ 音乐";
        var hint = source == PlaylistSource.Netease
            ? "粘贴网易云歌单链接或 ID（例如 https://music.163.com/playlist?id=123456）"
            : "粘贴 QQ 音乐歌单链接或 ID（例如 https://y.qq.com/n/ryqq/playlist/123456）";
        var initial = PlaylistId(source);

        using (var prompt = new PromptDialog("导入默认歌单 · " + label, hint, initial))
        {
            if (prompt.ShowDialog(_hud) != DialogResult.OK) return;

            var id = ExtractPlaylistId(source, prompt.Value);
            if (string.IsNullOrWhiteSpace(id))
            {
                _tray.ShowBalloonTip(3000, "Music Toppin", "没认出歌单 ID，请粘贴完整歌单链接或数字 ID。", ToolTipIcon.Warning);
                return;
            }

            SetDefaultPlaylist(source, id);
        }
    }

    private void SetDefaultPlaylist(PlaylistSource source, string id)
    {
        if (source != PlaylistSource.Netease && source != PlaylistSource.QQMusic) return;
        var rebuilt = new MultiPlaylistConfig
        {
            PlayMode = _playlistConfig.PlayMode,
            ScheduleEnabled = false
        };
        string ignored;
        rebuilt.TryAddPlaylist(source, id, "", out ignored);
        _settings.DefaultPlaylistEnabled = true;
        ResetDefaultPlaylistCache();
        if (_playingDefaultPlaylist) StopOwnPlayback();
        SaveMultiPlaylistToSettings(rebuilt);
    }

    private void SetDefaultPlaylistSource(PlaylistSource source)
    {
        var id = PlaylistId(source);
        if (string.IsNullOrWhiteSpace(id))
        {
            PromptDefaultPlaylist(source);
            return;
        }

        if (_playlistConfig.Playlists.Count == 1 &&
            _playlistConfig.Playlists[0].Source == source &&
            string.Equals(_playlistConfig.Playlists[0].Id, id, StringComparison.Ordinal))
        {
            if (!_settings.DefaultPlaylistEnabled) ToggleDefaultPlaylist();
            else if (!_playingDefaultPlaylist && !_playingFromQueue && (_player == null || _player.Current == null))
                _ = StartDefaultPlaylistAsync();
            return;
        }

        var rebuilt = new MultiPlaylistConfig
        {
            PlayMode = _playlistConfig.PlayMode,
            ScheduleEnabled = false
        };
        string ignored;
        rebuilt.TryAddPlaylist(source, id, PlaylistName(source), out ignored);
        _settings.DefaultPlaylistEnabled = true;
        ResetDefaultPlaylistCache();
        if (_playingDefaultPlaylist) StopOwnPlayback();
        SaveMultiPlaylistToSettings(rebuilt);
    }

    private void ToggleDefaultPlaylist()
    {
        if (!HasAnyDefaultPlaylist()) return;

        // 暂停/熔断状态下点击一次即恢复：直接清除暂停与加载失败冷却并尝试起播（F-L4）
        if (IsDefaultPlaylistPaused())
        {
            _settings.DefaultPlaylistEnabled = true;
            _settings.Save();
            ResetDefaultPlaylistCircuitAndCooldown();
            UpdateDefaultPlaylistMenu();
            if (!_playingFromQueue && (_player == null || _player.Current == null))
                _ = StartDefaultPlaylistAsync();
            return;
        }

        _settings.DefaultPlaylistEnabled = !_settings.DefaultPlaylistEnabled;
        _settings.Save();
        if (_settings.DefaultPlaylistEnabled)
        {
            ResetDefaultPlaylistCircuitAndCooldown();
        }

        if (!_settings.DefaultPlaylistEnabled)
        {
            if (_playingDefaultPlaylist)
            {
                StopOwnPlayback();
                if (_queue.Count > 0) StartNextQueuedSong();
            }
        }
        else if (!_playingFromQueue && (_player == null || _player.Current == null))
        {
            _ = StartDefaultPlaylistAsync();
        }

        UpdateDefaultPlaylistMenu();
    }

    private void SkipDefaultPlaylist()
    {
        if (!HasAnyDefaultPlaylist()) return;

        ResetDefaultPlaylistCircuitAndCooldown();
        if (_playingDefaultPlaylist)
        {
            StopOwnPlayback();
            _ = StartNextDefaultSongAsync();
            return;
        }

        if (!_playingFromQueue && (_player == null || _player.Current == null))
            _ = StartDefaultPlaylistAsync();
    }

    private void ClearDefaultPlaylist()
    {
        _settings.DefaultPlaylistSource = 0;
        _settings.DefaultPlaylistEnabled = false;
        _settings.NeteasePlaylistId = "";
        _settings.NeteasePlaylistName = "";
        _settings.QQPlaylistId = "";
        _settings.QQPlaylistName = "";
        _playlistConfig.ClearPlaylists();
        _settings.MultiPlaylistRaw = "";
        _settings.MultiPlaylistInitialized = true; // 显式清空：重启后绝不由旧单歌单字段复活（F-M2）
        _settings.Save();

        if (_playlistManagerForm != null && !_playlistManagerForm.IsDisposed)
        {
            try { _playlistManagerForm.Close(); } catch { }
        }
        ResetDefaultPlaylistCache();
        ResetDefaultPlaylistCircuitAndCooldown();
        if (_playingDefaultPlaylist)
        {
            StopOwnPlayback();
            if (_queue.Count > 0) StartNextQueuedSong();
        }
        UpdateDefaultPlaylistMenu();
    }

    private static string ExtractPlaylistId(PlaylistSource source, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";

        var value = text.Trim();
        var patterns = source == PlaylistSource.Netease
            ? new[] { @"[?&#]id=(\d+)", @"playlist/(\d+)", @"^\s*(\d{3,})\s*$" }
            : new[] { @"disstid=(\d+)", @"playlist/(\d+)", @"[?&#]id=(\d+)", @"^\s*(\d{3,})\s*$" };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(value, pattern, RegexOptions.IgnoreCase);
            if (match.Success) return match.Groups[1].Value;
        }

        var digits = Regex.Match(value, @"\d{3,}");
        return digits.Success ? digits.Value : "";
    }

    private bool IsDefaultPlaylistPaused()
    {
        var now = DateTime.UtcNow;
        if (_defaultPlaylistPauseUntil > DateTime.MinValue)
        {
            if (PlaylistTrackSelector.IsPauseActive(_defaultPlaylistPauseUntil, now)) return true;
            // 5 分钟暂停到期：自动清除熔断与暂停标记，恢复默认歌单轮播（F-B1）
            _defaultPlaylistPauseUntil = DateTime.MinValue;
            _playlistSelector.ResetCircuit();
            _defaultPlaylistFailStreak = 0;
        }
        if (_playlistSelector.CircuitBroken)
        {
            _defaultPlaylistPauseUntil = now.AddMinutes(5);
            return true;
        }
        return false;
    }

    private void ResetDefaultPlaylistCircuitAndCooldown()
    {
        _playlistSelector.ResetCircuit();
        _defaultPlaylistPauseUntil = DateTime.MinValue;
        _defaultPlaylistFailStreak = 0;
        lock (_playlistLoadSync) { _defaultPlaylistFailedUtcByKey.Clear(); }
    }

    private void EnterDefaultPlaylistPause(string message)
    {
        _playlistSelector.MarkCircuitPaused();
        _defaultPlaylistPauseUntil = DateTime.UtcNow.AddMinutes(5);
        _lastRequestResult = message ?? "默认歌单连续失败已暂停";
        LiveNotify("Music Toppin", _lastRequestResult, ToolTipIcon.Warning);
        ShowOverlayToast("默认歌单已暂停（连续失败）");
        UpdateDefaultPlaylistMenu();
    }

    private void ResetDefaultPlaylistCache()
    {
        _defaultPlaylistTracks.Clear();
        _defaultPlaylistIndex = 0;
        _defaultPlaylistLoadedKey = "";
        _defaultPlaylistLoadedName = "";
        _defaultPlaylistPauseUntil = DateTime.MinValue;
        _defaultPlaylistFailStreak = 0;
        lock (_playlistLoadSync) { _defaultPlaylistFailedUtcByKey.Clear(); }
        _playlistSelector.ClearAllTracks();
        _forwardOwn.Clear();
    }

    private async Task<bool> EnsureDefaultPlaylistAsync()
    {
        if (_playlistConfig.Playlists.Count == 0)
        {
            var source = CurrentPlaylistSource;
            var id = PlaylistId(source);
            if (source == PlaylistSource.None || string.IsNullOrWhiteSpace(id)) return false;
            string ignored;
            _playlistConfig.TryAddPlaylist(source, id, PlaylistName(source), out ignored);
        }

        var targetKey = _playlistConfig.ResolveActiveTargetKey(DateTime.Now);
        var entries = string.Equals(targetKey, MultiPlaylistConfig.AllTargetKey, StringComparison.Ordinal)
            ? _playlistConfig.Playlists.ToList()
            : _playlistConfig.Playlists.Where(p => string.Equals(p.Key, targetKey, StringComparison.Ordinal)).ToList();

        if (entries.Count == 0) return false;

        var anyLoaded = false;
        foreach (var entry in entries)
        {
            if (_playlistSelector.HasTracks(entry.Key))
            {
                anyLoaded = true;
                continue;
            }
            var loaded = await LoadSinglePlaylistEntryAsync(entry);
            if (loaded) anyLoaded = true;
        }

        // 定时指定歌单为空/全部拉取失败时回落到整个歌单列表，避免该时段完全停声（PRD 5.4）
        if (!anyLoaded && !string.Equals(targetKey, MultiPlaylistConfig.AllTargetKey, StringComparison.Ordinal))
        {
            Logger.Write("default playlist: target " + targetKey + " unavailable, fallback to all playlists");
            foreach (var entry in _playlistConfig.Playlists.ToList())
            {
                if (_playlistSelector.HasTracks(entry.Key))
                {
                    anyLoaded = true;
                    continue;
                }
                var loaded = await LoadSinglePlaylistEntryAsync(entry);
                if (loaded) anyLoaded = true;
            }
        }
        return anyLoaded;
    }

    private async Task<bool> LoadSinglePlaylistEntryAsync(PlaylistEntry entry)
    {
        if (entry == null) return false;
        Task<bool> task;
        lock (_playlistLoadSync)
        {
            // 每个歌单独立的 60s 失败冷却（不再共用一个 key 互相覆盖，F-H2）
            DateTime failedAt;
            if (_defaultPlaylistFailedUtcByKey.TryGetValue(entry.Key, out failedAt) &&
                (DateTime.UtcNow - failedAt).TotalSeconds < 60)
            {
                return false;
            }
            // 同一歌单在途加载任务合并复用，避免并发重复请求（F-H2）
            if (!_playlistLoadingTasks.TryGetValue(entry.Key, out task) || task == null)
            {
                task = LoadSinglePlaylistEntryCoreAsync(entry);
                _playlistLoadingTasks[entry.Key] = task;
            }
        }

        try
        {
            return await task;
        }
        finally
        {
            lock (_playlistLoadSync)
            {
                Task<bool> cur;
                if (_playlistLoadingTasks.TryGetValue(entry.Key, out cur) && ReferenceEquals(cur, task))
                    _playlistLoadingTasks.Remove(entry.Key);
            }
        }
    }

    private async Task<bool> LoadSinglePlaylistEntryCoreAsync(PlaylistEntry entry)
    {
        var key = PlaylistKey(entry.Source, entry.Id);
        PlaylistData data = null;
        try
        {
            data = await Task.Run(() => DefaultPlaylist.Load(entry.Source, entry.Id));
        }
        catch (Exception ex)
        {
            Logger.Write("default playlist load: " + ex.Message);
        }

        if (data == null || data.Tracks.Count == 0)
        {
            lock (_playlistLoadSync) { _defaultPlaylistFailedUtcByKey[entry.Key] = DateTime.UtcNow; }
            Logger.Write("default playlist load failed: " + entry.Source + " " + entry.Id);
            return false;
        }

        _playlistSelector.SetPlaylistTracks(entry.Key, data.Tracks);
        if (!string.IsNullOrWhiteSpace(data.Name))
        {
            entry.Name = data.Name.Trim();
            _settings.MultiPlaylistRaw = _playlistConfig.SerializePlaylists();
        }
        // 兼容旧菜单文案缓存
        _defaultPlaylistTracks.Clear();
        _defaultPlaylistTracks.AddRange(data.Tracks);
        _defaultPlaylistIndex = 0;
        _defaultPlaylistLoadedKey = key;
        _defaultPlaylistLoadedName = string.IsNullOrWhiteSpace(data.Name) ? entry.Id : data.Name;
        lock (_playlistLoadSync) { _defaultPlaylistFailedUtcByKey.Remove(entry.Key); }
        _defaultPlaylistFailStreak = 0;

        if (entry.Source == PlaylistSource.Netease) _settings.NeteasePlaylistName = _defaultPlaylistLoadedName;
        else if (entry.Source == PlaylistSource.QQMusic) _settings.QQPlaylistName = _defaultPlaylistLoadedName;
        _settings.Save();

        Logger.Write("default playlist loaded: " + entry.Source + " " + _defaultPlaylistLoadedName + " (" + data.Tracks.Count + " tracks)");
        UpdateDefaultPlaylistMenu();
        return true;
    }

    private async Task StartDefaultPlaylistAsync()
    {
        if (_demo || !_settings.DefaultPlaylistEnabled) return;
        if (IsDefaultPlaylistPaused()) return;
        if (HasOwnPlayback) return;

        if (_queue.Count > 0)
        {
            StartNextQueuedSong();
            return;
        }

        if (!await EnsureDefaultPlaylistAsync())
        {
            if (!IsDefaultPlaylistPaused())
            {
                EnterDefaultPlaylistPause("默认歌单拉取失败或暂无可用歌单，已暂停 5 分钟（可点「恢复默认歌单」重试）");
            }
            return;
        }
        if (_queue.Count > 0 || HasOwnPlayback) return;

        await StartNextDefaultSongAsync();
    }

    private async Task StartNextDefaultSongAsync()
    {
        if (!_settings.DefaultPlaylistEnabled) return;
        if (IsDefaultPlaylistPaused()) return;
        _forwardOwn.Clear();
        _ringReverseOnce = false;

        if (_queue.Count > 0)
        {
            StartNextQueuedSong();
            return;
        }

        // 无论当前池是否已有曲目，都补齐当前生效目标下未加载的歌单（手动下一首/定时切目标，F-M1）
        var anyLoaded = await EnsureDefaultPlaylistAsync();
        if (_queue.Count > 0 || HasOwnPlayback) return;
        if (!anyLoaded)
        {
            if (!IsDefaultPlaylistPaused())
            {
                EnterDefaultPlaylistPause("默认歌单拉取失败或暂无可用歌单，已暂停 5 分钟（可点「恢复默认歌单」重试）");
            }
            return;
        }

        // 惰性按当前本地时刻判定定时歌单范围（绝不打断正在播放的歌）
        var targetKey = _playlistConfig.ResolveActiveTargetKey(DateTime.Now);
        var poolCount = _playlistSelector.BuildPool(_playlistConfig, targetKey).Count;
        if (poolCount == 0)
        {
            if (!IsDefaultPlaylistPaused())
            {
                EnterDefaultPlaylistPause("默认歌单没有可播曲目，已暂停 5 分钟（可点「恢复默认歌单」重试）");
            }
            return;
        }

        var maxAttempts = Math.Min(poolCount, PlaylistTrackSelector.MaxAttemptsPerPick);
        var triedThisPick = new HashSet<string>(StringComparer.Ordinal);
        var generation = ++_playGeneration;
        _playingDefaultPlaylist = true;
        _playingFromQueue = false;
        _videoBvid = "";
        StopVideoTimer();

        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            if (generation != _playGeneration) return;

            var pick = _playlistSelector.ConsumeNext(_playlistConfig, DateTime.Now, triedThisPick);
            if (pick == null || pick.Track == null) break;
            triedThisPick.Add(pick.TrackKey);
            var track = pick.Track;
            var index = pick.PoolIndex;

            ResolvedSong song = null;
            try
            {
                song = await Task.Run(() => DefaultPlaylist.Resolve(track));
            }
            catch (Exception ex)
            {
                Logger.Write("default playlist resolve: " + ex.Message);
            }

            if (generation != _playGeneration) return;
            if (song == null)
            {
                // 单曲取流失败（无版权/登录/接口）按既有规则跳过试下一首不同候选，不误触熔断（F-B1）
                Logger.Write("default playlist skip: " + track.DisplayName);
                continue;
            }

            _activeSong = song;
            _currentOwnEntry = new OwnHistoryEntry
            {
                Kind = OwnKind.DefaultPlaylist,
                Song = song,
                Track = track,
                TrackIndex = index
            };
            try
            {
                var pl = EnsurePlayer();
                pl.Volume = EffectiveVolumePercentFor(song, "") / 100f;
                await pl.PlayAsync(song);
                if (generation != _playGeneration) return;
                if (_currentOwnEntry != null) _currentOwnEntry.Started = true;
                _ownPlayedCount++;
                _playlistSelector.RecordLastPlayed(PlaylistTrackSelector.TrackKeyFor(track), DateTime.Now);
                _playlistSelector.RecordSuccess();
                SavePlaylistLastPlayed();
                _defaultPlaylistPauseUntil = DateTime.MinValue;
                _defaultPlaylistFailStreak = 0;
                PushOwnState(song, new PlaybackState { Playing = true, Duration = song.Duration });
                Logger.Write("default playlist play: " + song.Title +
                             (string.IsNullOrEmpty(song.Artist) ? "" : " - " + song.Artist));
                return;
            }
            catch (Exception ex)
            {
                Logger.Write("default playlist play failed: " + ex.Message);
                _defaultPlaylistFailStreak++;
                _activeSong = null;
                continue;
            }
        }

        if (generation != _playGeneration) return;

        _playingDefaultPlaylist = false;
        _activeSong = null;
        if (_service != null) _service.SetOwnPlayback(null);
        Logger.Write("default playlist: no playable track");
        EnterDefaultPlaylistPause("默认歌单连续多首取流失败已暂停，请检查曲源登录或手动恢复");

        if (_queue.Count > 0) StartNextQueuedSong();
    }

    private async Task ApplyResumeSeekAsync(ResolvedSong song)
    {
        var seconds = _resumeSeekSeconds;
        if (seconds <= 0) return;
        _resumeSeekSeconds = 0;

        if (song == null) return;
        if (song.Duration > TimeSpan.Zero && seconds >= song.Duration.TotalSeconds - 2) seconds = 0;
        if (seconds <= 0) return;

        try
        {
            await EnsurePlayer().SeekAsync(TimeSpan.FromSeconds(seconds));
            Logger.Write("resume seek: " + song.Title + " @ " + seconds.ToString("0.0") + "s");
        }
        catch (Exception ex)
        {
            Logger.Write("resume seek failed: " + ex.Message);
        }
    }

    private void ContinuePlayback()
    {
        if (_queue.Count > 0)
        {
            StartNextQueuedSong();
            return;
        }

        // 下播感谢模式：停接新单，剩余待播队列播完后收尾，不自动续播新的默认歌单曲目
        if (_outroMode)
        {
            if (_service != null) _service.SetOwnPlayback(null);
            RefreshOverlaySnapshot();
            return;
        }

        if (_settings.DefaultPlaylistEnabled && HasAnyDefaultPlaylist())
        {
            // 观众点歌队列播完回默认歌单：视为人工回切，清除熔断暂停与加载失败冷却后恢复（PRD 5.5 / F-B1）
            ResetDefaultPlaylistCircuitAndCooldown();
            _ = StartDefaultPlaylistAsync();
            return;
        }

        // 没有后续播放源：清掉切歌间隙保留的上一首显示
        if (_service != null) _service.SetOwnPlayback(null);
    }

    private void StopAllPlayback()
    {
        // 只停止当前曲目，不修改「默认歌单已启用」这个配置；
        // 要关闭自动续播请用「默认歌单 → 暂停」。
        _forwardOwn.Clear();
        StopOwnPlayback();
        UpdateDefaultPlaylistMenu();
    }

    // ---- 弹幕点歌 / 切歌权限 ----

    private ToolStripMenuItem BuildRequestPolicyMenu()
    {
        var menu = new ToolStripMenuItem("点歌权限");

        var everyone = new ToolStripMenuItem("所有人（普通观众也能点歌）", null, (_, _) => SetRequestPolicy(DanmakuPermissions.RequestAll)) { Tag = DanmakuPermissions.RequestAll };
        var fans = new ToolStripMenuItem("粉丝团灯牌 或 舰长（推荐）", null, (_, _) => SetRequestPolicy(DanmakuPermissions.RequestFansOrGuard)) { Tag = DanmakuPermissions.RequestFansOrGuard };
        var guard = new ToolStripMenuItem("仅舰长 / 大航海", null, (_, _) => SetRequestPolicy(DanmakuPermissions.RequestGuardOnly)) { Tag = DanmakuPermissions.RequestGuardOnly };
        var off = new ToolStripMenuItem("关闭点歌", null, (_, _) => SetRequestPolicy(DanmakuPermissions.RequestOff)) { Tag = DanmakuPermissions.RequestOff };

        menu.DropDownItems.Add(everyone);
        menu.DropDownItems.Add(fans);
        menu.DropDownItems.Add(guard);
        menu.DropDownItems.Add(off);

        menu.DropDownOpening += (_, _) =>
        {
            everyone.Checked = _settings.RequestPolicy == DanmakuPermissions.RequestAll;
            fans.Checked = _settings.RequestPolicy == DanmakuPermissions.RequestFansOrGuard;
            guard.Checked = _settings.RequestPolicy == DanmakuPermissions.RequestGuardOnly;
            off.Checked = _settings.RequestPolicy == DanmakuPermissions.RequestOff;

            menu.Text = "点歌权限：" + DescribeRequestPolicy(_settings.RequestPolicy);
        };

        return menu;
    }

    private void SetRequestPolicy(int policy)
    {
        _settings.RequestPolicy = policy < 0 || policy > 3 ? DanmakuPermissions.RequestFansOrGuard : policy;
        _settings.Save();
        Logger.Write("request policy: " + _settings.RequestPolicy);
        UpdatePermissionMenuText();
    }

    private void UpdatePermissionMenuText()
    {
        if (_permissionMenu == null) return;
        var voteText = DanmakuPermissions.IsVoteSkipActive(_settings.SkipPolicy)
            ? "开(" + _settings.VoteSkipThreshold + " 票)"
            : "关";
        _permissionMenu.Text = "弹幕权限：点歌 " + DescribeRequestPolicy(_settings.RequestPolicy) +
                               " / 切歌 " + DescribeSkipPolicy(_settings.SkipPolicy) +
                               " / 投票 " + voteText;
    }

    private static string DescribeRequestPolicy(int policy)
    {
        switch (policy)
        {
            case DanmakuPermissions.RequestFansOrGuard: return "粉丝团 / 舰长";
            case DanmakuPermissions.RequestGuardOnly: return "仅舰长";
            case DanmakuPermissions.RequestOff: return "关闭";
            default: return "所有人";
        }
    }

    private ToolStripMenuItem BuildVoteSkipMenu()
    {
        var menu = new ToolStripMenuItem("投票切歌");
        var threshold = new ToolStripMenuItem("通过票数");
        foreach (var value in new[] { 3, 5, 8, 10 })
        {
            var v = value;
            threshold.DropDownItems.Add(new ToolStripMenuItem(v + " 票", null, (_, _) => SetVoteSkipThreshold(v)) { Tag = v });
        }

        var hint = new ToolStripMenuItem("") { Enabled = false };
        menu.DropDownItems.Add(threshold);
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("同一观众每播放周期只能投一票，换歌/重播清零") { Enabled = false });
        menu.DropDownItems.Add(new ToolStripMenuItem("投票随切歌模式开关，无需单独开关") { Enabled = false });
        menu.DropDownItems.Add(hint);

        Action refresh = () =>
        {
            var effective = DanmakuPermissions.IsVoteSkipActive(_settings.SkipPolicy);
            menu.Text = effective
                ? "投票切歌：开启（" + _settings.VoteSkipThreshold + " 票通过）"
                : "投票切歌：关闭（在「仅房管」模式下开启）";
            hint.Text = effective
                ? "说明：非点歌人单独发「切歌」计 1 票，满票切当前歌"
                : (_settings.SkipPolicy == DanmakuPermissions.SkipAll
                    ? "说明：所有人模式人人可直切，无需投票"
                    : (_settings.SkipPolicy == DanmakuPermissions.SkipOff
                        ? "说明：关闭模式下切歌与投票全部关闭"
                        : "说明：仅点歌人模式下非点歌人不能切也不计票"));
            foreach (ToolStripMenuItem item in threshold.DropDownItems)
                item.Checked = (int)item.Tag == _settings.VoteSkipThreshold;
        };
        _refreshVoteSkipMenu = refresh;
        refresh();
        menu.DropDownOpening += (_, _) => refresh();
        return menu;
    }

    private void SetVoteSkipThreshold(int threshold)
    {
        _settings.VoteSkipThreshold = Math.Max(2, Math.Min(20, threshold));
        _settings.Save();
        _voteSkip.Reset();
        UpdatePermissionMenuText();
        if (_refreshVoteSkipMenu != null) _refreshVoteSkipMenu();
    }

    private static string VoteUserKey(DanmakuMessage message)
    {
        if (message == null) return "";
        if (message.Uid > 0) return "u:" + message.Uid;
        var name = (message.UserName ?? "").Trim().ToLowerInvariant();
        return name.Length == 0 ? "" : "n:" + name;
    }

    /// <summary>观众投票开启时（仅「仅房管」模式），无直切权限的观众发「切歌」累计票数；满设定票数切当前歌。</summary>
    private bool TryVoteSkip(DanmakuMessage message)
    {
        if (!DanmakuPermissions.IsVoteSkipActive(_settings.SkipPolicy)) return false;
        if (!HasOwnPlayback)
        {
            if ((DateTime.UtcNow - _lastSkipNoticeUtc).TotalSeconds >= 3)
            {
                _lastSkipNoticeUtc = DateTime.UtcNow;
                ShowOverlayToast("当前不是应用内播放，无法投票切歌");
            }
            return true;
        }

        var key = VoteUserKey(message);
        if (key.Length == 0) return false;
        // 切歌/换歌过渡期（还没有推送新歌）不计票，避免票串到下一首；给出限流提示避免观众疑惑
        if (_voteSkipSongKey.Length == 0)
        {
            if ((DateTime.UtcNow - _lastSkipNoticeUtc).TotalSeconds >= 3)
            {
                _lastSkipNoticeUtc = DateTime.UtcNow;
                ShowOverlayToast("正在切换歌曲，请稍后再投票");
            }
            return true;
        }

        var now = DateTime.UtcNow;
        int count;
        var added = _voteSkip.TryAdd(key, out count);
        if (!added)
        {
            Logger.Write("vote skip: duplicate | " + message.UserName);
            return true;
        }

        var threshold = Math.Max(2, Math.Min(20, _settings.VoteSkipThreshold));
        if (count >= threshold)
        {
            _voteSkip.Reset();
            _lastSkipCommandUtc = now;
            _lastRequestResult = "投票切歌通过（" + count + "/" + threshold + "）：" + message.UserName;
            Logger.Write("vote skip: passed " + count + "/" + threshold + " | " + message.UserName);
            ShowOverlayToast("投票切歌通过（" + count + "/" + threshold + "），切歌！");
            LiveNotify("投票切歌通过", count + "/" + threshold + " 票，切歌", ToolTipIcon.Info);
            TriggerPetEvent("voteskip", count + " 票切歌");
            _ = SkipAsync(previous: false, allowForward: false);
        }
        else
        {
            _lastRequestResult = "投票切歌 " + count + "/" + threshold + "：" + message.UserName;
            Logger.Write("vote skip: " + count + "/" + threshold + " | " + message.UserName);
            ShowOverlayToast("投票切歌 " + count + "/" + threshold + "：" + message.UserName);
        }
        return true;
    }

    private ToolStripMenuItem BuildSkipPolicyMenu()
    {
        var menu = new ToolStripMenuItem("弹幕切歌");

        var everyone = new ToolStripMenuItem("所有人（无切歌鉴权，人人可直切）", null, (_, _) => SetSkipPolicy(DanmakuPermissions.SkipAll)) { Tag = DanmakuPermissions.SkipAll };
        var requester = new ToolStripMenuItem("仅点歌人（房管/点歌人直切，投票关，默认）", null, (_, _) => SetSkipPolicy(DanmakuPermissions.SkipRequester)) { Tag = DanmakuPermissions.SkipRequester };
        var admin = new ToolStripMenuItem("仅房管（房管/点歌人直切，开启观众投票）", null, (_, _) => SetSkipPolicy(DanmakuPermissions.SkipAdmin)) { Tag = DanmakuPermissions.SkipAdmin };
        var off = new ToolStripMenuItem("关闭（弹幕切歌与投票全关）", null, (_, _) => SetSkipPolicy(DanmakuPermissions.SkipOff)) { Tag = DanmakuPermissions.SkipOff };

        menu.DropDownItems.Add(everyone);
        menu.DropDownItems.Add(requester);
        menu.DropDownItems.Add(admin);
        menu.DropDownItems.Add(off);
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("严格只认单独「切歌」二字切歌/计票（换歌/跳过等不触发）") { Enabled = false });
        menu.DropDownItems.Add(new ToolStripMenuItem("「切歌 N」移除待播第 N 首：房管任意 N，点歌人限自己点的 N") { Enabled = false });

        menu.DropDownOpening += (_, _) =>
        {
            everyone.Checked = _settings.SkipPolicy == DanmakuPermissions.SkipAll;
            requester.Checked = _settings.SkipPolicy == DanmakuPermissions.SkipRequester;
            admin.Checked = _settings.SkipPolicy == DanmakuPermissions.SkipAdmin;
            off.Checked = _settings.SkipPolicy == DanmakuPermissions.SkipOff;

            menu.Text = "弹幕切歌：" + DescribeSkipPolicy(_settings.SkipPolicy);
        };

        return menu;
    }

    private void SetSkipPolicy(int policy)
    {
        _settings.SkipPolicy = policy < 0 || policy > 3 ? DanmakuPermissions.SkipRequester : policy;
        _settings.Save();
        _voteSkip.Reset();
        Logger.Write("skip policy: " + _settings.SkipPolicy);
        UpdatePermissionMenuText();
        if (_refreshVoteSkipMenu != null) _refreshVoteSkipMenu();
    }

    private static string DescribeSkipPolicy(int policy)
    {
        switch (policy)
        {
            case DanmakuPermissions.SkipAll: return "所有人";
            case DanmakuPermissions.SkipAdmin: return "仅房管";
            case DanmakuPermissions.SkipOff: return "关闭";
            default: return "仅点歌人";
        }
    }

    private ToolStripMenuItem BuildRemovePolicyMenu()
    {
        var menu = new ToolStripMenuItem("弹幕撤回");

        var everyone = new ToolStripMenuItem("所有人（可按序号删）", null, (_, _) => SetRemovePolicy(0)) { Tag = 0 };
        var owner = new ToolStripMenuItem("仅本人（房管可撤全部，推荐）", null, (_, _) => SetRemovePolicy(1)) { Tag = 1 };
        var off = new ToolStripMenuItem("关闭", null, (_, _) => SetRemovePolicy(2)) { Tag = 2 };

        menu.DropDownItems.Add(everyone);
        menu.DropDownItems.Add(owner);
        menu.DropDownItems.Add(off);

        menu.DropDownOpening += (_, _) =>
        {
            everyone.Checked = _settings.RemovePolicy == 0;
            owner.Checked = _settings.RemovePolicy == 1;
            off.Checked = _settings.RemovePolicy == 2;

            menu.Text = "弹幕撤回：" + (_settings.RemovePolicy == 0 ? "所有人"
                : _settings.RemovePolicy == 1 ? "仅本人" : "关闭");
        };

        return menu;
    }

    private void SetRemovePolicy(int policy)
    {
        _settings.RemovePolicy = policy < 0 || policy > 2 ? 0 : policy;
        _settings.Save();
        Logger.Write("remove policy: " + _settings.RemovePolicy);
    }

    private static readonly int[] MaxPerRequesterPresets = { 1, 2, 3, 5, 10, 0 };
    private static readonly string[] MaxPerRequesterLabels = { "1 首", "2 首", "3 首（默认）", "5 首", "10 首", "不限" };

    private ToolStripMenuItem BuildMaxPerRequesterMenu()
    {
        var menu = new ToolStripMenuItem("每人点歌上限：" + (_settings.MaxPerRequester == 0 ? "不限" : _settings.MaxPerRequester + " 首（含正在播放）"));
        menu.DropDownOpening += (_, _) =>
        {
            menu.DropDownItems.Clear();
            menu.Text = "每人点歌上限：" + (_settings.MaxPerRequester == 0 ? "不限" : _settings.MaxPerRequester + " 首（含正在播放）");

            for (var i = 0; i < MaxPerRequesterPresets.Length; i++)
            {
                var value = MaxPerRequesterPresets[i];
                menu.DropDownItems.Add(new ToolStripMenuItem(MaxPerRequesterLabels[i], null, (_, _) => SetMaxPerRequester(value))
                {
                    Checked = _settings.MaxPerRequester == value
                });
            }

            menu.DropDownItems.Add(new ToolStripSeparator());
            menu.DropDownItems.Add(new ToolStripMenuItem("自定义…", null, (_, _) =>
            {
                string text;
                using (var dialog = new PromptDialog("每人点歌上限", "输入每人最多同时占用的歌曲数（包含正在播放）；0 = 不限（0-50）",
                           _settings.MaxPerRequester.ToString()))
                {
                    if (dialog.ShowDialog(_hud) != DialogResult.OK) return;
                    text = dialog.Value ?? "";
                }

                int value;
                if (!int.TryParse(text.Trim(), out value) || value < 0 || value > 50)
                {
                    _tray.ShowBalloonTip(3000, "Music Toppin", "请输入 0 到 50 之间的整数。", ToolTipIcon.Warning);
                    return;
                }
                SetMaxPerRequester(value);
            }));
        };
        return menu;
    }

    private void SetMaxPerRequester(int value)
    {
        _settings.MaxPerRequester = Math.Max(0, Math.Min(50, value));
        _queue.MaxPerRequester = _settings.MaxPerRequester;
        if (_itemMaxPerRequesterMenu != null)
            _itemMaxPerRequesterMenu.Text = "每人点歌上限：" + (_settings.MaxPerRequester == 0 ? "不限" : _settings.MaxPerRequester + " 首（含正在播放）");
        _settings.Save();
        Logger.Write("max per requester: " + _settings.MaxPerRequester);
    }

    private static readonly int[] AwayMinutesPresets = { 10, 15, 30, 60, 90 };

    private ToolStripMenuItem BuildAwaySkipMenu()
    {
        var menu = new ToolStripMenuItem("点歌人不在直播间");
        Action refreshTitle = () =>
        {
            menu.Text = "点歌人不在直播间：" + (_settings.SkipWhenRequesterAway
                ? "播放前跳过（" + _settings.RequesterAwayMinutes + " 分钟无互动）"
                : "不跳过");
        };
        refreshTitle();

        menu.DropDownOpening += (_, _) =>
        {
            refreshTitle();
            menu.DropDownItems.Clear();

            menu.DropDownItems.Add(new ToolStripMenuItem("播放前跳过不在直播间的点歌人", null, (_, _) =>
            {
                _settings.SkipWhenRequesterAway = !_settings.SkipWhenRequesterAway;
                _settings.Save();
                refreshTitle();
            }) { Checked = _settings.SkipWhenRequesterAway });

            menu.DropDownItems.Add(new ToolStripSeparator());
            var ttl = new ToolStripMenuItem("判定离开时间（按进场/弹幕/互动估算）");
            foreach (var minutes in AwayMinutesPresets)
            {
                var value = minutes;
                var label = minutes == 30 ? "30 分钟（默认）" : minutes + " 分钟";
                ttl.DropDownItems.Add(new ToolStripMenuItem(label, null, (_, _) => { SetRequesterAwayMinutes(value); refreshTitle(); })
                {
                    Checked = _settings.RequesterAwayMinutes == value
                });
            }
            ttl.DropDownItems.Add(new ToolStripMenuItem("自定义…", null, (_, _) =>
            {
                string text;
                using (var dialog = new PromptDialog("判定离开时间", "输入多少分钟没有进场/弹幕/礼物/互动视为不在直播间（3-120，默认 30）",
                           _settings.RequesterAwayMinutes.ToString()))
                {
                    if (dialog.ShowDialog(_hud) != DialogResult.OK) return;
                    text = dialog.Value ?? "";
                }

                int value;
                if (!int.TryParse(text.Trim(), out value) || value < 3 || value > 120)
                {
                    _tray.ShowBalloonTip(3000, "Music Toppin", "请输入 3 到 120 之间的整数。", ToolTipIcon.Warning);
                    return;
                }
                SetRequesterAwayMinutes(value);
                refreshTitle();
            }));
            menu.DropDownItems.Add(ttl);

            menu.DropDownItems.Add(new ToolStripSeparator());
            menu.DropDownItems.Add(new ToolStripMenuItem("说明：B 站不推普通离场，按互动估算；未连接/未开播不跳") { Enabled = false });
            menu.DropDownItems.Add(new ToolStripMenuItem("注意：人在但超时长未说话也会跳；回来发弹幕/重进房不跳") { Enabled = false });
        };
        return menu;
    }

    private void SetRequesterAwayMinutes(int minutes)
    {
        _settings.RequesterAwayMinutes = Math.Max(3, Math.Min(120, minutes));
        _settings.Save();
    }

    private ToolStripMenuItem BuildSessionRefreshMenu()
    {
        var menu = new ToolStripMenuItem("会话刷新");

        foreach (var seconds in new[] { 60, 120, 300, 0 })
        {
            var value = seconds;
            menu.DropDownItems.Add(new ToolStripMenuItem(
                seconds == 0 ? "关闭（不主动重连）" : seconds + " 秒",
                null,
                (_, _) => SetSessionRefresh(value)) { Tag = seconds });
        }

        menu.DropDownOpening += (_, _) =>
        {
            foreach (ToolStripItem item in menu.DropDownItems)
            {
                var menuItem = item as ToolStripMenuItem;
                if (menuItem != null && menuItem.Tag is int) menuItem.Checked = (int)menuItem.Tag == _settings.SessionRefreshSeconds;
            }

            menu.Text = "会话刷新：" + (_settings.SessionRefreshSeconds <= 0 ? "关闭" : _settings.SessionRefreshSeconds + " 秒");
        };

        return menu;
    }

    private void SetSessionRefresh(int seconds)
    {
        _settings.SessionRefreshSeconds = Math.Max(0, seconds);
        _settings.Save();

        if (_danmaku != null) _danmaku.SessionRefreshSeconds = _settings.SessionRefreshSeconds;
        Logger.Write("danmaku session refresh: " + _settings.SessionRefreshSeconds + "s");
    }

    // ---- 视频声音模式 ----

    /// <summary>视频自带声音：不在应用内播音频，用计时器推进 HUD 进度并在时长到点后切下一首。</summary>
    private void StartVideoPlayback(ResolvedSong song)
    {
        _videoSong = song;
        _activeSong = song;
        _videoNonce++;
        _videoStartedUtc = DateTime.UtcNow;
        _videoDuration = song.Duration > TimeSpan.Zero ? song.Duration : TimeSpan.FromMinutes(10);

        if (song.Duration <= TimeSpan.Zero)
        {
            Logger.Write("video: 没有时长信息，按 10 分钟兜底（可手动切歌）");
        }

        if (_videoTimer == null)
        {
            _videoTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _videoTimer.Tick += (_, _) => VideoTick();
        }
        _videoTimer.Start();

        PushOwnState(song, new PlaybackState { Playing = true, Position = TimeSpan.Zero, Duration = _videoDuration });
        Logger.Write("video play (sound from video): " + song.Title +
                     (_videoDuration > TimeSpan.Zero ? " / " + (int)_videoDuration.TotalSeconds + "s" : ""));
    }

    private void VideoTick()
    {
        if (_videoSong == null || _videoBvid.Length == 0)
        {
            StopVideoTimer();
            return;
        }

        var position = DateTime.UtcNow - _videoStartedUtc;

        if (_videoDuration > TimeSpan.Zero && position >= _videoDuration - TimeSpan.FromSeconds(1))
        {
            Logger.Write("video ended: " + _videoSong.Title);
            StopOwnPlayback(keepDisplayed: true);
            ContinuePlayback();
            return;
        }

        PushOwnState(_videoSong, new PlaybackState { Playing = true, Position = position, Duration = _videoDuration });
    }

    private void StopVideoTimer()
    {
        if (_videoTimer != null && _videoTimer.Enabled) _videoTimer.Stop();
        _videoSong = null;
        _videoFollowEffective = false;
    }

    private ToolStripMenuItem BuildLyricsThemeMenu()
    {
        var menu = new ToolStripMenuItem("主题");
        var pets = new[]
        {
            new KeyValuePair<string, string>("none", "无装饰"),
            new KeyValuePair<string, string>("siamese", "暹罗猫"),
            new KeyValuePair<string, string>("dachshund", "腊肠狗"),
            new KeyValuePair<string, string>("devon", "德文猫")
        };
        var festivals = new[]
        {
            new KeyValuePair<string, string>("spring", "春节"),
            new KeyValuePair<string, string>("xmas", "圣诞"),
            new KeyValuePair<string, string>("halloween", "万圣"),
            new KeyValuePair<string, string>("midautumn", "中秋"),
            new KeyValuePair<string, string>("valentine", "情人")
        };

        foreach (var pair in pets)
        {
            var key = pair.Key;
            var item = new ToolStripMenuItem(pair.Value, null, (_, _) => SetLyricsTheme(key));
            item.Tag = key;
            menu.DropDownItems.Add(item);
        }
        menu.DropDownItems.Add(new ToolStripSeparator());
        foreach (var pair in festivals)
        {
            var key = pair.Key;
            var item = new ToolStripMenuItem(pair.Value, null, (_, _) => SetLyricsTheme(key));
            item.Tag = key;
            menu.DropDownItems.Add(item);
        }

        menu.DropDownOpening += (_, _) =>
        {
            foreach (ToolStripItem item in menu.DropDownItems)
            {
                if (item is ToolStripMenuItem menuItem && menuItem.Tag is string tag)
                {
                    menuItem.Checked = string.Equals(_settings.LyricsTheme, tag, StringComparison.OrdinalIgnoreCase);
                }
            }
            menu.Text = "主题：" + DescribeLyricsTheme(_settings.LyricsTheme);
        };

        return menu;
    }

    private ToolStripMenuItem BuildAlignMenu()
    {
        var menu = new ToolStripMenuItem("守望先锋对位微调");
        menu.DropDownItems.Add(new ToolStripMenuItem("圆环上移 10px", null, (_, _) => AdjustRing(0, -10)));
        menu.DropDownItems.Add(new ToolStripMenuItem("圆环下移 10px", null, (_, _) => AdjustRing(0, 10)));
        menu.DropDownItems.Add(new ToolStripMenuItem("圆环放大 4px", null, (_, _) => AdjustRing(4, 0)));
        menu.DropDownItems.Add(new ToolStripMenuItem("圆环缩小 4px", null, (_, _) => AdjustRing(-4, 0)));
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("宠物上移 10px", null, (_, _) => AdjustPetOffset(-10)));
        menu.DropDownItems.Add(new ToolStripMenuItem("宠物下移 10px", null, (_, _) => AdjustPetOffset(10)));
        menu.DropDownItems.Add(new ToolStripMenuItem("宠物恢复默认位置", null, (_, _) => AdjustPetOffset(AppSettings.PetOffsetDefault - _settings.OverlayPetOffset)));
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("恢复默认（104px / Y 925）", null, (_, _) =>
            AdjustRing(104 - _settings.OverlayRingSize, 925 - _settings.OverlayRingY)));
        menu.DropDownOpening += (_, _) =>
        {
            menu.Text = "守望先锋对位：" + _settings.OverlayRingSize + "px · Y " + _settings.OverlayRingY + " · 宠物 " + (_settings.OverlayPetOffset >= 0 ? "+" : "") + _settings.OverlayPetOffset + "px";
        };
        return menu;
    }

    private void AdjustPetOffset(int delta)
    {
        _settings.OverlayPetOffset = Math.Max(-80, Math.Min(80, _settings.OverlayPetOffset + delta));
        _settings.Save();
        RefreshOverlaySnapshot();
        Logger.Write("overlay pet offset: " + _settings.OverlayPetOffset);
    }

    private void AdjustRing(int deltaSize, int deltaY)
    {
        _settings.OverlayRingSize = Math.Max(80, Math.Min(140, _settings.OverlayRingSize + deltaSize));
        _settings.OverlayRingY = Math.Max(820, Math.Min(1020, _settings.OverlayRingY + deltaY));
        _settings.Save();
        RefreshOverlaySnapshot();
        Logger.Write("overlay ring: size=" + _settings.OverlayRingSize + " y=" + _settings.OverlayRingY);
    }

    private static string DescribeLyricsTheme(string theme)
    {
        switch ((theme ?? "").ToLowerInvariant())
        {
            case "none": return "无装饰";
            case "dachshund": return "腊肠狗";
            case "devon": return "德文猫";
            case "spring": return "春节";
            case "xmas": return "圣诞";
            case "halloween": return "万圣";
            case "midautumn": return "中秋";
            case "valentine": return "情人";
            default: return "暹罗猫";
        }
    }

    private void SetLyricsTheme(string theme)
    {
        if (string.IsNullOrWhiteSpace(theme)) theme = "siamese";
        _settings.LyricsTheme = theme;
        _settings.Save();
        RefreshOverlaySnapshot();
        Logger.Write("overlay theme: " + theme);
        if (_settings.Style != 3)
        {
            _tray.ShowBalloonTip(3000, "Music Toppin",
                "主题只对「守望先锋模式」生效：托盘「样式 → 守望先锋模式（显示歌词）」。",
                ToolTipIcon.Info);
        }
    }

    private ToolStripMenuItem BuildVideoAudioMenu()
    {
        var menu = new ToolStripMenuItem("视频声音");

        var app = new ToolStripMenuItem("走应用播放器（默认，确保有声）", null, (_, _) => SetVideoAudio(0)) { Tag = 0 };
        var follow = new ToolStripMenuItem("跟随视频（OBS 允许带声播放时可用）", null, (_, _) => SetVideoAudio(1)) { Tag = 1 };

        menu.DropDownItems.Add(app);
        menu.DropDownItems.Add(follow);
        menu.DropDownOpening += (_, _) =>
        {
            follow.Checked = _settings.VideoAudio == 1;
            app.Checked = _settings.VideoAudio == 0;
            menu.Text = _settings.VideoAudio == 1 ? "视频声音：跟随视频" : "视频声音：应用播放器";
        };

        return menu;
    }

    private void ToggleLoudnessNormalize()
    {
        var next = !_settings.LoudnessNormalize;
        _settings.LoudnessNormalize = next;
        _settings.Save();
        if (!_settings.VerifyLoudnessNormalizeSettingSaved())
        {
            _settings.LoudnessNormalize = !next;
            if (_itemLoudnessNormalize != null) _itemLoudnessNormalize.Checked = _settings.LoudnessNormalize;
            if (_player != null) _ = _player.SetLoudnessNormalizeAsync(_settings.LoudnessNormalize);
            ShowToast("响度均衡设置保存失败（未写入注册表），已恢复原状态", 3400, true);
            return;
        }

        if (_itemLoudnessNormalize != null) _itemLoudnessNormalize.Checked = _settings.LoudnessNormalize;
        if (_player != null) _ = _player.SetLoudnessNormalizeAsync(_settings.LoudnessNormalize);
        ShowToast(_settings.LoudnessNormalize
            ? "已开启响度均衡（下首/重播起动态压限平滑音量）"
            : "已关闭响度均衡（下首/重播起恢复原始音量）", 3000);
    }

    private void ToggleVideoRequest()
    {
        _settings.VideoRequestEnabled = !_settings.VideoRequestEnabled;
        _itemVideoRequest.Checked = _settings.VideoRequestEnabled;
        _settings.Save();
        Logger.Write("video request: " + (_settings.VideoRequestEnabled ? "on" : "off"));

        _tray.ShowBalloonTip(2200, "Music Toppin",
            _settings.VideoRequestEnabled ? "已开启视频点播" : "已关闭视频点播（BV 点歌会被拒绝）",
            ToolTipIcon.Info);
    }

    private bool HasActiveVideoClientNow()
    {
        return _overlay != null && _overlay.HasActiveVideoClient();
    }

    private bool ShouldPrefetchVideo()
    {
        // 只有确实存在活跃 /video 浏览器源时才预下载视频；无源时不下载、不浪费带宽
        return HasActiveVideoClientNow();
    }

    private ToolStripMenuItem BuildVideoQualityMenu()
    {
        var menu = new ToolStripMenuItem("视频小窗画质");
        var q360 = new ToolStripMenuItem("360P 省流", null, (_, _) => SetVideoQuality(16));
        var q480 = new ToolStripMenuItem("480P 标清", null, (_, _) => SetVideoQuality(32));
        var q720 = new ToolStripMenuItem("720P 高清（默认）", null, (_, _) => SetVideoQuality(64));
        menu.DropDownItems.AddRange(new ToolStripItem[]
        {
            q360, q480, q720,
            new ToolStripSeparator(),
            new ToolStripMenuItem("未添加 /video 浏览器源时仅播音频（自动回退应用播放器）、不缓存视频") { Enabled = false }
        });
        Action syncMenu = () =>
        {
            var q = Bilibili.ClampVideoQuality(_settings.VideoQuality);
            q360.Checked = q == 16;
            q480.Checked = q == 32;
            q720.Checked = q == 64;
            menu.Text = "视频小窗画质：" + (q == 16 ? "360P" : (q == 32 ? "480P" : "720P"));
        };
        syncMenu();
        menu.DropDownOpening += (_, _) => syncMenu();
        return menu;
    }

    private void SetVideoQuality(int qn)
    {
        var clamped = Bilibili.ClampVideoQuality(qn);
        _settings.VideoQuality = clamped;
        Bilibili.VideoQuality = clamped;
        _settings.Save();
        VideoCache.OnQualityChanged();
        Logger.Write("video quality: qn=" + clamped);
        ShowToast("视频小窗画质已切换为 " + (clamped == 16 ? "360P 省流" : (clamped == 32 ? "480P 标清" : "720P 高清")) + "（下一首/重播视频时生效）", 3000, false);
    }

    private void SetVideoAudio(int mode)
    {
        _settings.VideoAudio = mode == 0 ? 0 : 1;
        _settings.Save();
        Logger.Write("video audio mode: " + (_settings.VideoAudio == 1 ? "follow video" : "app player"));

        // 正在播的这一首保持不变（避免丢歌），下一首按新模式走
    }

    private string PlayerDeviceLabel()
    {
        return string.IsNullOrWhiteSpace(_settings.PlayerOutputDeviceName)
            ? "跟随系统默认"
            : _settings.PlayerOutputDeviceName;
    }

    private async void ShowPlayerDeviceDialog()
    {
        if (_playerDeviceDialogOpen) return;
        _playerDeviceDialogOpen = true;
        try
        {
            var created = _player == null;
            var player = EnsurePlayer();
            using (var form = new PlayerDeviceForm(player, _settings.PlayerOutputDevice, _settings.PlayerOutputDeviceName))
            {
                if (form.ShowDialog(_hud) != DialogResult.OK)
                {
                    DisposeIdlePlayer(created, player);
                    return;
                }

            _settings.PlayerOutputDevice = form.SelectedId ?? "";
            _settings.PlayerOutputDeviceName = form.SelectedName ?? "";
            _settings.Save();

            player.OutputDeviceId = _settings.PlayerOutputDevice;
            player.OutputDeviceName = _settings.PlayerOutputDeviceName;
            var applied = await player.SetOutputDeviceAsync(
                _settings.PlayerOutputDevice,
                string.IsNullOrEmpty(_settings.PlayerOutputDevice) ? "" : _settings.PlayerOutputDeviceName,
                notifyFailure: false);
            if (!applied)
            {
                // 音频实际已经回退到系统默认：同步设置，避免误以为已经隔离
                _settings.PlayerOutputDevice = "";
                _settings.PlayerOutputDeviceName = "";
                _settings.Save();
                player.OutputDeviceId = "";
                player.OutputDeviceName = "";
                // 事件被 notifyFailure:false 抑制了，这里必须自己把 sink 切回默认
                await player.SetOutputDeviceAsync("", "", notifyFailure: false);
            }

            if (_itemPlayerDevice != null) _itemPlayerDevice.Text = "点歌播放设备：" + PlayerDeviceLabel();
            Logger.Write("player device: " + (string.IsNullOrEmpty(_settings.PlayerOutputDevice) ? "default" : _settings.PlayerOutputDeviceName));

            try
            {
                _tray.ShowBalloonTip(3500, "Music Toppin",
                    !applied
                        ? "这个输出设备不可用，点歌声音已回退系统默认。"
                        : (string.IsNullOrEmpty(_settings.PlayerOutputDevice)
                            ? "点歌声音已跟随系统默认设备"
                            : "点歌声音已送到：" + _settings.PlayerOutputDeviceName),
                    applied ? ToolTipIcon.Info : ToolTipIcon.Warning);
            }
            catch { }

            // 只是打开对话框看一眼/切换设备：如果没在播歌，释放隐藏 WebView2，保持低占用
            DisposeIdlePlayer(created, player);
        }
        }
        finally
        {
            _playerDeviceDialogOpen = false;
        }
    }

    /// <summary>设备对话框临时创建的播放器：没在播歌就释放，避免纯显示模式常驻 100+ MB。</summary>
    private void DisposeIdlePlayer(bool created, WebView2Player player)
    {
        if (!created || player == null || HasOwnPlayback) return;

        try { player.Dispose(); } catch { }
        if (ReferenceEquals(_player, player)) _player = null;
    }

    private void OnPlayerNotice(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        try
        {
            _ui.Post(_ =>
            {
                if (_exiting) return;
                ShowToast(message, 3800, true);
                Logger.Write("player notice: " + message);
            }, null);
        }
        catch { }
    }

    private void OnPlayerSinkFailed(string error)
    {
        _ui.Post(_ =>
        {
            if (_exiting) return;

            _settings.PlayerOutputDevice = "";
            _settings.PlayerOutputDeviceName = "";
            _settings.Save();
            if (_player != null)
            {
                _player.OutputDeviceId = "";
                _player.OutputDeviceName = "";
                _ = _player.SetOutputDeviceAsync("");
            }
            if (_itemPlayerDevice != null) _itemPlayerDevice.Text = "点歌播放设备：" + PlayerDeviceLabel();
            Logger.Write("player sink fallback: " + error);

            try
            {
                _tray.ShowBalloonTip(4000, "Music Toppin",
                    "点歌播放设备不可用，已回退系统默认：" + error, ToolTipIcon.Warning);
            }
            catch { }
        }, null);
    }

    private void OnPlayerFailed(string message)
    {
        Logger.Write("player failed: " + message);

        // 失败曲目不再写回「上一首」历史，避免反复重试同一首坏链
        if (_currentOwnEntry != null) _currentOwnEntry.Started = false;

        // 直播中点歌是自动流程，默认不弹气泡（避免右下角通知干扰直播/游戏输入）
        if (_playingFromQueue || _playingDefaultPlaylist) LiveNotify("Music Toppin", message, ToolTipIcon.Warning);
        else _tray.ShowBalloonTip(4000, "Music Toppin", message, ToolTipIcon.Warning);

        // 默认歌单连续失败时暂停一段时间，避免直链 403/版权问题无限重试
        var keepDisplayed = true;
        if (_playingDefaultPlaylist)
        {
            _defaultPlaylistFailStreak++;
            if (_defaultPlaylistFailStreak >= 3)
            {
                _defaultPlaylistFailStreak = 0;
                _defaultPlaylistPauseUntil = DateTime.UtcNow.AddMinutes(5);
                keepDisplayed = false;
                LiveNotify("Music Toppin", "默认歌单连续 3 首失败，已暂停 5 分钟；请检查歌单/登录状态。",
                    ToolTipIcon.Warning);
                ShowOverlayToast("默认歌单已暂停（连续失败）");
            }
        }
        else
        {
            _defaultPlaylistFailStreak = 0;
        }

        // 失败也按同一套顺序继续：点歌队列优先，空了回默认歌单
        StopOwnPlayback(keepDisplayed: keepDisplayed);
        ContinuePlayback();
    }

    /// <summary>
    /// 点歌/播放这类「自动发生」的提示：默认只写日志 + 更新托盘菜单状态，不弹 Windows 气泡。
    /// 气泡会在屏幕右下角弹窗，直播或游戏时可能干扰键鼠输入；想要提示可在
    /// 「弹幕点歌 → 点歌/播放时弹气泡提示」里打开。
    /// </summary>
    private void LiveNotify(string title, string text, ToolTipIcon icon)
    {
        Logger.Write("notify: " + title + " | " + (text ?? "").Replace("\n", " "));

        if (!_settings.LiveToast) return;

        try { _tray.ShowBalloonTip(2500, title, text, icon); } catch { }
    }

    private void ToggleLiveToast()
    {
        _settings.LiveToast = !_settings.LiveToast;
        _itemLiveToast.Checked = _settings.LiveToast;
        _settings.Save();
    }

    private void ToggleSuperChat()
    {
        _settings.SuperChatEnabled = !_settings.SuperChatEnabled;
        _settings.Save();
        if (_itemSuperChat != null) _itemSuperChat.Checked = _settings.SuperChatEnabled;
        RefreshOverlaySnapshot();
        try
        {
            _tray.ShowBalloonTip(2500, "Music Toppin",
                _settings.SuperChatEnabled ? "已在直播画面顶部显示付费留言" : "已关闭直播画面的付费留言",
                ToolTipIcon.Info);
        }
        catch { }
    }

    private void ToggleSuperChatRequest()
    {
        _settings.SuperChatRequest = !_settings.SuperChatRequest;
        _settings.Save();
        if (_itemSuperChatRequest != null) _itemSuperChatRequest.Checked = _settings.SuperChatRequest;
        try
        {
            _tray.ShowBalloonTip(3000, "Music Toppin",
                _settings.SuperChatRequest
                    ? "付费留言可点歌：发「点歌 歌名」自动插队优先播放"
                    : "已关闭付费留言点歌",
                ToolTipIcon.Info);
        }
        catch { }
    }

    private void ToggleGiftPriority()
    {
        _settings.GiftPriorityEnabled = !_settings.GiftPriorityEnabled;
        if (!_settings.GiftPriorityEnabled)
        {
            // 关闭时同时作废本场已累积但未消费的资格，重新开启后只认新收到的付费礼物/上舰
            _giftPriority.Reset();
            _giftPriorityPendingItems.Clear();
        }
        _settings.Save();
        if (_itemGiftPriority != null) _itemGiftPriority.Checked = _settings.GiftPriorityEnabled;
        ShowToast(_settings.GiftPriorityEnabled
            ? "已开启：本场付费礼物 / 上舰观众下一次点歌自动插队"
            : "已关闭：送礼观众点歌按普通队列顺序播放");
    }

    private void MarkGiftPriorityUsed(QueueItem item, DanmakuMessage message)
    {
        if (item == null) return;
        item.UsedGiftPriority = true;
        item.GiftPriorityUid = message != null ? message.Uid : 0;
        item.GiftPriorityUserName = message != null ? (message.UserName ?? "") : "";
        item.GiftPriorityEpoch = _giftPriority.CurrentEpoch;
        if (!_giftPriorityPendingItems.Contains(item)) _giftPriorityPendingItems.Add(item);
    }

    /// <summary>歌曲实际起播成功：送礼插队资格正式核销，不再参与后续退款。</summary>
    private void ConfirmGiftPriorityItem(QueueItem item)
    {
        if (item == null) return;
        item.UsedGiftPriority = false;
        _giftPriorityPendingItems.Remove(item);
    }

    /// <summary>幂等退还送礼插队资格（同一场次 epoch 内才恢复；已被核销或跨场次则仅清理追踪）。</summary>
    private void RefundGiftPriorityIfUsed(QueueItem item)
    {
        if (item == null || !item.UsedGiftPriority) return;
        item.UsedGiftPriority = false;
        _giftPriorityPendingItems.Remove(item);
        _giftPriority.Refund(item.GiftPriorityUid, item.GiftPriorityUserName, item.GiftPriorityEpoch);
    }

    /// <summary>扫描已被移出待播且不再是当前项的送礼插队项（队列管理窗/直播台/遥控/清空/撤回等路径统一兜底退还）。</summary>
    private void SweepGiftPriorityItems()
    {
        if (_giftPriorityPendingItems.Count == 0) return;
        var current = _queue.Current;
        var items = _queue.Items;
        for (var i = _giftPriorityPendingItems.Count - 1; i >= 0; i--)
        {
            var item = _giftPriorityPendingItems[i];
            if (item == null)
            {
                _giftPriorityPendingItems.RemoveAt(i);
                continue;
            }
            if (ReferenceEquals(current, item)) continue;
            var stillPending = false;
            for (var j = 0; j < items.Count; j++)
            {
                if (ReferenceEquals(items[j], item)) { stillPending = true; break; }
            }
            if (stillPending) continue;
            RefundGiftPriorityIfUsed(item);
        }
    }

    /// <summary>给观众看的一次性提示（叠加层网页顶部弹 4.5 秒），不影响主播的画面和键鼠。</summary>
    private void ShowOverlayToast(string text)
    {
        if (_exiting || string.IsNullOrWhiteSpace(text)) return;

        _toastText = text;
        _toastId++;
        _toastUntilUtc = DateTime.UtcNow.AddSeconds(6);
        Logger.Write("toast: " + text);
        RefreshOverlaySnapshot();
    }

    // ---- 曲源登录（S3）----

    private void LoginNetease()
    {
        using (var form = new WebLoginForm(
            "登录网易云音乐",
            "https://music.163.com/#/login",
            "https://music.163.com",
            cookies => cookies.ContainsKey("MUSIC_U") && !string.IsNullOrWhiteSpace(cookies["MUSIC_U"]),
            "扫码或用手机号登录；成功后窗口会自动关闭并保存"))
        {
            if (form.ShowDialog(_hud) != DialogResult.OK) return;

            _settings.NeteaseCookie = form.CookieHeader;
            _settings.NeteaseNick = "";
            _settings.Save();

            Netease.Cookie = _settings.NeteaseCookie;
            _neteaseStatus.Text = "网易云：已登录（校验中…）";
            _itemNeteaseLogout.Enabled = true;

            _ = ValidateNeteaseAsync();
        }
    }

    private void LogoutNetease()
    {
        _settings.NeteaseCookie = "";
        _settings.NeteaseNick = "";
        _settings.Save();

        Netease.Cookie = "";
        RefreshSourceStatus();
    }

    private async Task ValidateNeteaseAsync()
    {
        if (string.IsNullOrWhiteSpace(_settings.NeteaseCookie))
        {
            RefreshSourceStatus();
            return;
        }

        var cookie = Netease.Cookie;
        var probe = await Task.Run(() => Netease.ProbeAccount(cookie)).ConfigureAwait(false);
        var nickname = probe != null ? probe.Nickname : null;
        Logger.Write("netease account: " + (probe == null
            ? "network failed"
            : (probe.Valid == false ? "not logged in" : (nickname ?? "unknown"))));

        _ui.Post(_ =>
        {
            if (string.IsNullOrWhiteSpace(_settings.NeteaseCookie)) return;
            // 校验期间换了 cookie：旧结果不要覆盖新登录态
            if (!string.Equals(cookie, Netease.Cookie, StringComparison.Ordinal)) return;

            if (probe == null || !probe.Valid.HasValue)
            {
                _neteaseStatus.Text = "网易云：网络失败，稍后重试";
                return;
            }

            if (probe.Valid == false)
            {
                Netease.LoginValid = false;
                if (!string.IsNullOrEmpty(_settings.NeteaseNick))
                {
                    _settings.NeteaseNick = "";
                    _settings.Save();
                }
                _neteaseStatus.Text = "网易云：登录已失效，请重新登录";
                return;
            }

            Netease.LoginValid = true;
            if (_settings.NeteaseNick != nickname)
            {
                _settings.NeteaseNick = nickname;
                _settings.Save();
            }
            _neteaseStatus.Text = "网易云：已登录 " + nickname;
        }, null);
    }

    private void LoginQQMusic()
    {
        using (var form = new WebLoginForm(
            "登录 QQ 音乐",
            "https://y.qq.com/",
            "https://y.qq.com",
            cookies =>
            {
                string uin, key;
                if (!cookies.TryGetValue("uin", out uin) || string.IsNullOrWhiteSpace(uin)) return false;

                var normalized = QQMusic.NormalizeUin(uin);
                if (string.IsNullOrEmpty(normalized) || normalized == "0") return false;

                return (cookies.TryGetValue("qm_keyst", out key) && !string.IsNullOrWhiteSpace(key))
                    || (cookies.TryGetValue("qqmusic_key", out key) && !string.IsNullOrWhiteSpace(key));
            },
            "点右上角「登录」，扫码或 QQ / 微信授权；成功后窗口会自动关闭并保存"))
        {
            if (form.ShowDialog(_hud) != DialogResult.OK) return;

            var uin = "";
            string value;
            if (form.CookieValues.TryGetValue("uin", out value)) uin = QQMusic.NormalizeUin(value);
            if (string.IsNullOrEmpty(uin) && form.CookieValues.TryGetValue("p_uin", out value))
            {
                uin = QQMusic.NormalizeUin(value);
            }

            _settings.QQMusicCookie = form.CookieHeader;
            _settings.QQMusicUin = uin;
            _settings.QQMusicNick = "";
            _settings.QQMusicClientDisabled = false;
            _settings.Save();

            QQMusic.Cookie = _settings.QQMusicCookie;
            QQMusic.Uin = uin;
            QQMusic.ClientPlayable = false;
            RefreshSourceStatus();
        }
    }

    /// <summary>客户端会话可能中途过期或被客户端换号；只在使用客户端会话时定期后台重读。</summary>
    private void StartQQClientRefresh()
    {
        if (_settings.QQMusicClientDisabled || _qqRefreshTimer != null) return;

        var timer = new System.Windows.Forms.Timer { Interval = 600000 };
        _qqRefreshTimer = timer;
        var busy = false;
        timer.Tick += async (_, _) =>
        {
            if (busy) return;
            if (_settings.QQMusicClientDisabled ||
                !string.IsNullOrWhiteSpace(_settings.QQMusicCookie))
            {
                return;
            }

            busy = true;
            try
            {
                var session = await Task.Run(() => SourceCheck.ImportQQMusicClientSession());
                if (session == null || !session.HasKey ||
                    string.IsNullOrWhiteSpace(session.Uin) || string.IsNullOrWhiteSpace(session.Cookie))
                {
                    return;
                }

                _ui.Post(_ =>
                {
                    if (_settings.QQMusicClientDisabled ||
                        !string.IsNullOrWhiteSpace(_settings.QQMusicCookie))
                    {
                        return;
                    }

                    var changed = QQMusic.Uin != session.Uin || QQMusic.Cookie != session.Cookie;
                    QQMusic.Cookie = session.Cookie;
                    QQMusic.Uin = session.Uin;
                    QQMusic.ClientLoggedIn = true;
                    QQMusic.ClientPlayable = true;
                    if (changed)
                    {
                        Logger.Write("qq: refreshed client session");
                        RefreshSourceStatus();
                    }
                }, null);
            }
            catch (Exception ex)
            {
                Logger.Write("qq refresh: " + ex.Message);
            }
            finally
            {
                busy = false;
            }
        };
        timer.Start();
    }

    private async void SyncQQMusicFromClient()
    {
        try
        {
            var session = await Task.Run(() => SourceCheck.ImportQQMusicClientSession());
            if (session == null || !session.HasKey ||
                string.IsNullOrWhiteSpace(session.Uin) || string.IsNullOrWhiteSpace(session.Cookie))
            {
                _tray.ShowBalloonTip(3500, "Music Toppin",
                    "没读到 QQ 音乐客户端的可播放会话（可能未登录、key 已过期或版本不支持）。\n" +
                    "可以改用「QQ 音乐：登录」扫码一次。", ToolTipIcon.Warning);
                return;
            }

            _settings.QQMusicCookie = session.Cookie;
            _settings.QQMusicUin = session.Uin;
            _settings.QQMusicNick = "";
            _settings.QQMusicClientDisabled = false;
            _settings.Save();

            QQMusic.Cookie = session.Cookie;
            QQMusic.Uin = session.Uin;
            QQMusic.ClientPlayable = true;
            Logger.Write("qq: synced client session");
            RefreshSourceStatus();
            _tray.ShowBalloonTip(3000, "Music Toppin", "已从 QQ 音乐客户端同步登录", ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            Logger.Write("qq sync: " + ex.Message);
        }
    }

    private void LogoutQQMusic()
    {
        _settings.QQMusicCookie = "";
        _settings.QQMusicUin = "";
        _settings.QQMusicNick = "";
        _settings.QQMusicClientDisabled = true;
        _settings.Save();

        QQMusic.Cookie = "";
        QQMusic.Uin = "";
        QQMusic.ClientPlayable = false;
        RefreshSourceStatus();
    }

    private static long ParseUid(string text)
    {
        long uid;
        return long.TryParse(text, out uid) ? uid : 0;
    }

    /// <summary>B 站登录：部分直播间只给登录用户下发弹幕（游客只收到人气包）。</summary>
    private void LoginBilibili()
    {
        using (var form = new WebLoginForm(
            "登录 B 站（直播间弹幕用）",
            "https://passport.bilibili.com/login",
            "https://www.bilibili.com",
            cookies => cookies.ContainsKey("SESSDATA") && !string.IsNullOrWhiteSpace(cookies["SESSDATA"]),
            "扫码或用账号登录；登录后弹幕连接会带账号（部分房间只给登录用户下发弹幕）"))
        {
            if (form.ShowDialog(_hud) != DialogResult.OK) return;

            var cookie = form.CookieHeader;
            var uid = FetchBilibiliUid(cookie);

            _settings.BilibiliCookie = cookie;
            _settings.BilibiliUid = uid.ToString();
            _settings.Save();

            BilibiliLive.Cookie = cookie;
            BilibiliLive.ResetGuestBuvid();
            BilibiliLive.ResetEndpointCache();
            if (_danmaku != null) _danmaku.Uid = uid;

            Logger.Write("bilibili login: uid=" + uid);
            if (_settings.LiveRoomId > 0) ConnectLive(_settings.LiveRoomId, remember: false);
        }
    }

    private static long FetchBilibiliUid(string cookie)
    {
        try
        {
            var request = (HttpWebRequest)WebRequest.Create("https://api.bilibili.com/x/web-interface/nav");
            request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
            request.Timeout = 12000;
            request.ReadWriteTimeout = 12000;
            if (!string.IsNullOrEmpty(cookie)) request.Headers["Cookie"] = cookie;

            using (var response = (HttpWebResponse)request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                var root = Json.Parse(reader.ReadToEnd());
                var data = root != null ? root["data"] : null;
                if (data == null) return 0;

                // nav 接口返回的是 mid，不是 uid
                if (data["mid"] != null) return data["mid"].AsLong;
                return data["uid"] != null ? data["uid"].AsLong : 0;
            }
        }
        catch (Exception ex)
        {
            Logger.Write("bilibili uid: " + ex.Message);
            return 0;
        }
    }

    private void LogoutBilibili()
    {
        _settings.BilibiliCookie = "";
        _settings.BilibiliUid = "";
        _settings.Save();

        BilibiliLive.Cookie = "";
        BilibiliLive.ResetGuestBuvid();
        BilibiliLive.ResetEndpointCache();
        if (_danmaku != null) _danmaku.Uid = 0;
        if (_settings.LiveRoomId > 0) ConnectLive(_settings.LiveRoomId, remember: false);
    }

    private void RefreshSourceStatus()
    {
        if (_neteaseStatus != null)        {
            _neteaseStatus.Text = string.IsNullOrWhiteSpace(_settings.NeteaseCookie)
                ? "网易云：未登录（游客曲库）"
                : (Netease.LoginValid == false
                    ? "网易云：登录已失效，请重新登录"
                    : "网易云：已登录" + (string.IsNullOrWhiteSpace(_settings.NeteaseNick) ? "" : " " + _settings.NeteaseNick));
        }

        if (_qqStatus != null)
        {
            _qqStatus.Text = !QQMusic.IsLoggedIn
                ? ("QQ 音乐：未登录（只能搜索）" + (QQMusic.ClientLoggedIn
                    ? (_settings.QQMusicClientDisabled ? " · 客户端会话已停用" : " · 客户端已登录但未取到取流 key")
                    : ""))
                : (string.IsNullOrWhiteSpace(_settings.QQMusicCookie)
                    ? "QQ 音乐：已登录（客户端会话）"
                    : "QQ 音乐：已登录" + (string.IsNullOrWhiteSpace(_settings.QQMusicUin) ? "" : "（uin " + _settings.QQMusicUin + "）"));
        }

        if (_itemNeteaseLogout != null) _itemNeteaseLogout.Enabled = !string.IsNullOrWhiteSpace(_settings.NeteaseCookie);
        if (_itemQqLogout != null) _itemQqLogout.Enabled = QQMusic.IsLoggedIn || QQMusic.ClientPlayable;
    }

    private void SyncNeteaseFromClient()
    {
        _neteaseStatus.Text = "网易云：正在读取客户端登录…";
        _ = ImportNeteaseFromClientAsync(report: true);
    }

    /// <summary>从本机「网易云音乐」客户端读已登录的 cookie（客户端登录过就不用用户再操作）。</summary>
    private async Task ImportNeteaseFromClientAsync(bool report)
    {
        var cookie = await Task.Run(() => NeteaseClient.ImportCookie()).ConfigureAwait(false);

        _ui.Post(_ =>
        {
            if (string.IsNullOrEmpty(cookie))
            {
                if (report)
                {
                    _tray.ShowBalloonTip(3000, "Music Toppin",
                        "没读到网易云客户端的登录状态。请确认客户端已安装并登录，或用「应用内登录」。",
                        ToolTipIcon.Warning);
                }

                // 同步失败时，已保存的 cookie 还能继续用，顺便校验一下
                if (!string.IsNullOrWhiteSpace(_settings.NeteaseCookie)) _ = ValidateNeteaseAsync();
                else RefreshSourceStatus();
                return;
            }

            _settings.NeteaseCookie = cookie;
            _settings.Save();

            Netease.Cookie = cookie;
            _itemNeteaseLogout.Enabled = true;
            _neteaseStatus.Text = "网易云：已从客户端同步登录";
            _ = ValidateNeteaseAsync();
        }, null);
    }

    private void ShowPlayerCheck()
    {
        using (var form = new PlayerCheckForm())
        {
            form.ShowDialog(_hud);
        }
    }

    // ---- 弹幕点歌（S2）----

    private void PromptLiveRoom()
    {
        var initial = _settings.LiveRoomId > 0 ? _settings.LiveRoomId.ToString() : "";
        using (var prompt = new PromptDialog("连接直播间", "输入 B 直播间号（如 5050），或粘贴 live.bilibili.com 链接", initial))
        {
            if (prompt.ShowDialog(_hud) != DialogResult.OK) return;

            var roomId = BilibiliLive.ParseRoomId(prompt.Value);
            if (roomId <= 0)
            {
                if (BilibiliLive.IsDouyinLink(prompt.Value))
                {
                    _tray.ShowBalloonTip(3500, "Music Toppin",
                        "抖音直播间暂不支持：抖音弹幕要签名 + protobuf，后面再接。\n目前支持 B 站直播间（房间号或链接）。",
                        ToolTipIcon.Warning);
                    return;
                }

                _tray.ShowBalloonTip(2500, "Music Toppin", "没认出直播间号（支持 5050 或 live.bilibili.com 链接）", ToolTipIcon.Warning);
                return;
            }

            ConnectLive(roomId, remember: true);
        }
    }

    private void ConnectLive(long roomId, bool remember)
    {
        if (_presenceRoomId != roomId)
        {
            _presenceRoomId = roomId;
            _viewerPresence.Reset();
            _giftPriority.Reset();
            _voteSkip.Reset();
            _voteSkipSongKey = "";
        }

        // 换房间/重连时不残留上一个直播间的 SC（昵称/内容/长时长都不该跨房间）
        if (_superChats.Count > 0)
        {
            _superChats.Clear();
            RefreshOverlaySnapshot();
        }

        if (_danmaku == null)
        {
            _danmaku = new DanmakuClient();
            _danmaku.Uid = _noBiliLogin ? 0 : ParseUid(_settings.BilibiliUid);
            _danmaku.SessionRefreshSeconds = _settings.SessionRefreshSeconds;
            var protoArg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--protover=", StringComparison.OrdinalIgnoreCase));
            int proto;
            if (protoArg != null && int.TryParse(protoArg.Substring("--protover=".Length), out proto)) _danmaku.ProtoVersion = proto;
            _danmaku.Received += OnDanmaku;
        _danmaku.GiftReceived += OnDanmakuGift;
        _danmaku.FollowReceived += OnDanmakuFollow;
        _danmaku.SuperChatReceived += OnDanmakuSuperChat;
            _danmaku.ViewerActive += (uid, name) => _viewerPresence.Observe(uid, name, DateTime.UtcNow);
            _danmaku.LiveEnded += () =>
            {
                // 本场直播结束（下播/准备中）：作废本场未消费送礼插队资格并推进 epoch，隔场不残留；同时结束当前统计场次
                _giftPriority.Reset();
                if (_ui != null)
                {
                    _ui.Post(_ =>
                    {
                        try { _giftPriorityPendingItems.Clear(); } catch { }
                        _currentLiveSessionId = "";
                        _currentLiveStartUtc = null;
                    }, null);
                }
                Logger.Write("danmaku live ended: gift priority reset");
            };
            _danmaku.ConnectionChanged += connected => _ui.Post(_ => OnLiveConnectionChanged(connected), null);
            _danmaku.StatusChanged += status =>
            {
                Logger.Write("danmaku: " + status);
                _ui.Post(_ => UpdateLiveStatus(status), null);
            };
        }
        else
        {
            // 上次秒断可能把会话降级成游客；用户手动重连时从设置恢复登录态
            _danmaku.Uid = _noBiliLogin ? 0 : ParseUid(_settings.BilibiliUid);
            if (!_noBiliLogin) BilibiliLive.Cookie = _settings.BilibiliCookie ?? "";
            BilibiliLive.ResetEndpointCache();
        }

        _danmaku.Start(roomId);

        if (remember)
        {
            _settings.LiveRoomId = (int)roomId;
            _settings.LiveAutoConnect = true;
            _settings.Save();
        }

        _itemLiveDisconnect.Enabled = true;
        UpdateLiveStatus("正在连接直播间 " + roomId + " …");
        LiveNotify("Music Toppin", "正在连接直播间 " + roomId + " 的弹幕…", ToolTipIcon.Info);
    }

    private void DisconnectLive()
    {
        if (_danmaku != null) _danmaku.Stop();
        _giftPriority.Reset();
        _currentLiveSessionId = "";
        _currentLiveStartUtc = null;

        if (_superChats.Count > 0)
        {
            _superChats.Clear();
            RefreshOverlaySnapshot();
        }

        _settings.LiveAutoConnect = false;
        _settings.Save();

        _itemLiveDisconnect.Enabled = false;
        UpdateLiveStatus("未连接直播间");
    }

    private ToolStripMenuItem BuildBlacklistMenu()
    {
        var menu = new ToolStripMenuItem("点歌黑名单");
        menu.DropDownItems.Add(new ToolStripMenuItem("管理黑名单…", null, (_, _) => ShowBlacklistForm()));
        _itemBlacklistCurrent = new ToolStripMenuItem("把当前这首歌加入黑名单", null, (_, _) => BlacklistCurrentSong());
        menu.DropDownItems.Add(_itemBlacklistCurrent);
        menu.DropDownItems.Add(new ToolStripMenuItem("从点歌历史拉黑 / 移出…", null, (_, _) => ShowRequestHistoryForm()));
        menu.DropDownItems.Add(new ToolStripSeparator());

        var enabledItem = new ToolStripMenuItem("启用点歌黑名单", null);
        enabledItem.Click += (_, _) =>
        {
            _settings.BlacklistEnabled = !_settings.BlacklistEnabled;
            _settings.Save();
            ShowToast(_settings.BlacklistEnabled ? "点歌黑名单已启用" : "点歌黑名单已关闭");
        };

        var scItem = new ToolStripMenuItem("黑名单对付费留言（SC）生效", null);
        scItem.Click += (_, _) =>
        {
            _settings.BlacklistApplyToSuperChat = !_settings.BlacklistApplyToSuperChat;
            _settings.Save();
        };

        var localTestItem = new ToolStripMenuItem("黑名单对本地测试点歌生效", null);
        localTestItem.Click += (_, _) =>
        {
            _settings.BlacklistApplyToLocalTest = !_settings.BlacklistApplyToLocalTest;
            _settings.Save();
        };

        var hintItem = new ToolStripMenuItem("黑名单拦截时在画面上提示观众", null);
        hintItem.Click += (_, _) =>
        {
            _settings.BlacklistOverlayHint = !_settings.BlacklistOverlayHint;
            _settings.Save();
        };

        var strictItem = new ToolStripMenuItem("严格防止重复点同一首歌（跨关键词查重）", null);
        strictItem.Click += (_, _) =>
        {
            _settings.StrictSongDedupe = !_settings.StrictSongDedupe;
            _queue.StrictDedupe = _settings.StrictSongDedupe;
            _settings.Save();
            ShowToast(_settings.StrictSongDedupe ? "已开启严格同曲防重" : "已关闭严格同曲防重");
        };

        menu.DropDownItems.AddRange(new ToolStripItem[]
        {
            enabledItem, scItem, localTestItem, hintItem, new ToolStripSeparator(), strictItem
        });
        menu.DropDownOpening += (_, _) =>
        {
            enabledItem.Checked = _settings.BlacklistEnabled;
            scItem.Checked = _settings.BlacklistApplyToSuperChat;
            localTestItem.Checked = _settings.BlacklistApplyToLocalTest;
            hintItem.Checked = _settings.BlacklistOverlayHint;
            strictItem.Checked = _settings.StrictSongDedupe;

            var curTitle = CurrentBlacklistCandidateTitle();
            if (string.IsNullOrWhiteSpace(curTitle))
            {
                _itemBlacklistCurrent.Text = "把当前这首歌加入黑名单（暂无播放）";
                _itemBlacklistCurrent.Enabled = false;
            }
            else
            {
                var shortTitle = curTitle.Length > 20 ? curTitle.Substring(0, 20) + "…" : curTitle;
                _itemBlacklistCurrent.Text = "把「" + shortTitle + "」加入黑名单";
                _itemBlacklistCurrent.Enabled = true;
            }
        };
        return menu;
    }

    private ToolStripMenuItem BuildDurationLimitMenu()
    {
        var menu = new ToolStripMenuItem("单曲时长上限");
        var presets = new[] { 0, 5, 6, 8, 10, 15 };
        var presetItems = new List<(int minutes, ToolStripMenuItem item)>();
        foreach (var p in presets)
        {
            var minutes = p;
            var label = minutes == 0 ? "不限制（默认）" : (minutes + " 分钟");
            var item = new ToolStripMenuItem(label, null, (_, _) => SetMaxSongDuration(minutes));
            menu.DropDownItems.Add(item);
            presetItems.Add((minutes, item));
        }

        var customItem = new ToolStripMenuItem("自定义上限（0=不限，1–" + SongDurationLimit.MaxCustomMinutes + " 分钟）…", null, (_, _) => ShowCustomDurationDialog());
        var scItem = new ToolStripMenuItem("付费留言（SC）也受时长上限限制", null);
        scItem.Click += (_, _) =>
        {
            _settings.MaxDurationApplyToSuperChat = !_settings.MaxDurationApplyToSuperChat;
            _settings.Save();
            scItem.Checked = _settings.MaxDurationApplyToSuperChat;
            ShowToast(_settings.MaxDurationApplyToSuperChat
                ? "付费留言（SC）点歌将按上限拦截（整首不播）"
                : "付费留言（SC）点歌已豁免时长上限", 2600);
        };
        var localTestItem = new ToolStripMenuItem("本地测试/遥控/手动 BV 也受时长上限限制", null);
        localTestItem.Click += (_, _) =>
        {
            _settings.MaxDurationApplyToLocalTest = !_settings.MaxDurationApplyToLocalTest;
            _settings.Save();
            localTestItem.Checked = _settings.MaxDurationApplyToLocalTest;
            ShowToast(_settings.MaxDurationApplyToLocalTest
                ? "本地测试/遥控/手动 BV 将按上限拦截（整首不播）"
                : "本地测试/遥控/手动 BV 已豁免时长上限", 2600);
        };

        menu.DropDownItems.Add(customItem);
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(scItem);
        menu.DropDownItems.Add(localTestItem);

        Action syncMenuState = () =>
        {
            var cur = SongDurationLimit.ClampMinutes(_settings.MaxSongDurationMinutes);
            var matchedPreset = false;
            foreach (var pair in presetItems)
            {
                var isMatch = pair.minutes == cur;
                pair.item.Checked = isMatch;
                if (isMatch) matchedPreset = true;
            }
            customItem.Checked = cur > 0 && !matchedPreset;
            customItem.Text = cur > 0 && !matchedPreset
                ? "自定义上限（当前 " + cur + " 分钟）…"
                : "自定义上限（0=不限，1–" + SongDurationLimit.MaxCustomMinutes + " 分钟）…";
            scItem.Checked = _settings.MaxDurationApplyToSuperChat;
            localTestItem.Checked = _settings.MaxDurationApplyToLocalTest;
            menu.Text = cur <= 0 ? "单曲时长上限：不限制" : ("单曲时长上限：" + cur + " 分钟");
        };
        syncMenuState();
        menu.DropDownOpening += (_, _) => syncMenuState();
        return menu;
    }

    private void UpdateDurationLimitMenuText()
    {
        if (_itemDurationLimitMenu == null) return;
        var cur = SongDurationLimit.ClampMinutes(_settings.MaxSongDurationMinutes);
        _itemDurationLimitMenu.Text = cur <= 0 ? "单曲时长上限：不限制" : ("单曲时长上限：" + cur + " 分钟");
    }

    private void SetMaxSongDuration(int minutes)
    {
        _settings.MaxSongDurationMinutes = SongDurationLimit.ClampMinutes(minutes);
        _settings.Save();
        UpdateDurationLimitMenuText();
        ShowToast(_settings.MaxSongDurationMinutes <= 0
            ? "单曲时长上限已关闭（不限制）"
            : "单曲时长上限已设为 " + _settings.MaxSongDurationMinutes + " 分钟（超过整首不播，在播不追溯）", 3200);
    }

    private void ShowCustomDurationDialog()
    {
        using var form = new Form
        {
            Text = "自定义单曲时长上限",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            AutoScaleMode = AutoScaleMode.Dpi,
            AutoScaleDimensions = new SizeF(96F, 96F),
            ClientSize = new Size(420, 238)
        };
        UiTheme.ApplyForm(form);

        var hint = new Label
        {
            Text = "允许点歌的最大单曲时长（分钟）：超过上限整首不播、自动跳下一条；\n正在播放的歌曲不追溯，已在队列中的歌曲轮到起播前终检。\n0 = 不限制，自定义 1–" + SongDurationLimit.MaxCustomMinutes + " 分钟（未知时长不拦截）。",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(18, 16),
            Size = new Size(384, 58),
            AutoSize = false
        };

        var input = new TextBox
        {
            Text = _settings.MaxSongDurationMinutes.ToString(),
            BorderStyle = BorderStyle.None,
            BackColor = UiTheme.SurfaceAlt,
            ForeColor = UiTheme.TextPrimary
        };
        var inputWrap = UiTheme.WrapInput(input, new Point(18, 82), 384, 30);

        var errLbl = new Label
        {
            Text = "",
            ForeColor = UiTheme.Danger,
            BackColor = Color.Transparent,
            Location = new Point(18, 120),
            Size = new Size(384, 44),
            AutoSize = false,
            AutoEllipsis = false
        };

        var okBtn = UiTheme.MakeButton("保存", UiButtonKind.Primary, new Size(92, 32), new Point(218, 188));
        var cancelBtn = UiTheme.MakeButton("取消", UiButtonKind.Secondary, new Size(92, 32), new Point(310, 188));
        okBtn.Click += (_, _) =>
        {
            int mins;
            string err;
            if (!SongDurationLimit.TryParseMinutes(input.Text, out mins, out err))
            {
                errLbl.Text = err;
                input.Focus();
                input.SelectAll();
                return;
            }
            SetMaxSongDuration(mins);
            form.DialogResult = DialogResult.OK;
            form.Close();
        };
        cancelBtn.Click += (_, _) => { form.DialogResult = DialogResult.Cancel; form.Close(); };

        form.AcceptButton = okBtn;
        form.CancelButton = cancelBtn;
        form.Controls.AddRange(new Control[] { hint, inputWrap, errLbl, okBtn, cancelBtn });
        var owner = _hud != null && !_hud.IsDisposed ? _hud : null;
        form.ShowDialog(owner);
    }

    private string CurrentBlacklistCandidateTitle()
    {
        if (HasOwnPlayback && _activeSong != null && !string.IsNullOrWhiteSpace(_activeSong.Title))
            return _activeSong.Title;
        if (_latest.HasSession && !string.IsNullOrWhiteSpace(_latest.Title))
            return _latest.Title;
        return "";
    }

    private void ShowRequestCommandForm()
    {
        if (_requestCommandForm != null && !_requestCommandForm.IsDisposed)
        {
            _requestCommandForm.WindowState = FormWindowState.Normal;
            _requestCommandForm.Reload();
            _requestCommandForm.BringToFront();
            _requestCommandForm.Activate();
            return;
        }
        _requestCommandForm = new RequestCommandForm(
            () => SongRequestParser.ActiveCommands ?? RequestCommandConfig.Default,
            cfg =>
            {
                var prevCfg = SongRequestParser.ActiveCommands ?? RequestCommandConfig.Default;
                var prevPrimary = _settings.RequestPrimaryCommand;
                var prevAliases = _settings.RequestCommandAliases;

                _settings.RequestPrimaryCommand = cfg.PrimaryTrigger;
                _settings.RequestCommandAliases = cfg.SerializeAliases();
                _settings.Save();

                // Save 内部逐条吞异常，回读确认两个口令键确实写入；失败时回滚并保留旧配置（E-M2）
                if (!_settings.VerifyCommandSettingsSaved())
                {
                    _settings.RequestPrimaryCommand = prevPrimary;
                    _settings.RequestCommandAliases = prevAliases;
                    _settings.Save();
                    SongRequestParser.ActiveCommands = prevCfg;
                    return false;
                }

                SongRequestParser.ActiveCommands = cfg;
                ShowToast("点歌口令已更新：" + string.Join("、", cfg.GetActiveTriggers()));
                return true;
            });
        _requestCommandForm.FormClosed += (sender, _) =>
        {
            if (ReferenceEquals(_requestCommandForm, sender)) _requestCommandForm = null;
        };
        _requestCommandForm.Show();
    }

    private RemoteControlServer EnsureRemoteServer()
    {
        if (_remoteServer == null)
        {
            _remoteServer = new RemoteControlServer(BuildRemoteStateSafe, HandleRemoteActionSafe);
        }
        return _remoteServer;
    }

    private RemoteStateSnapshot BuildRemoteStateSafe()
    {
        if (System.Threading.Thread.CurrentThread.ManagedThreadId == _uiThreadId)
            return BuildRemoteStateOnUi();

        var tcs = new System.Threading.Tasks.TaskCompletionSource<RemoteStateSnapshot>();
        _ui.Post(_ =>
        {
            RemoteStateSnapshot snap = null;
            try { if (!_exiting) snap = BuildRemoteStateOnUi(); }
            catch (Exception ex) { Logger.Write("remote state: " + ex.Message); }
            tcs.TrySetResult(snap);
        }, null);
        var waitMs = Math.Max(100, RemoteControlServer.StateTimeoutMs - 200);
        if (!tcs.Task.Wait(waitMs)) return null;
        return tcs.Task.IsFaulted ? null : tcs.Task.Result;
    }

    private RemoteStateSnapshot BuildRemoteStateOnUi()
    {
        var np = _latest;
        var hasOwnAudio = HasOwnPlayback && _videoBvid.Length == 0 && _videoSong == null && _player != null && _player.Current != null;
        var isVideo = _videoBvid.Length > 0 || _videoSong != null;
        var userPaused = hasOwnAudio && _player != null && _player.IsUserPaused;

        var snap = new RemoteStateSnapshot
        {
            LiveConnected = _danmaku != null && _danmaku.IsConnected,
            LiveRoomId = _danmaku != null ? _danmaku.RoomId : 0,
            LiveStatus = _danmaku != null ? _danmaku.LiveStatus : 0,
            DanmakuCount = _danmaku != null ? _danmaku.MessageCount : 0,
            LastResult = _lastRequestResult ?? "",
            HasTrack = np.HasSession && !string.IsNullOrWhiteSpace(np.Title),
            Title = np.HasSession ? (np.Title ?? "") : "",
            Artist = np.HasSession ? (np.Artist ?? "") : "",
            Requester = np.HasSession ? (np.Requester ?? "") : "",
            Platform = _activeSong != null ? (_activeSong.SourceLabel ?? "") : (np.HasSession && !HasOwnPlayback ? "外部播放器" : ""),
            OwnPlayback = HasOwnPlayback,
            Playing = np.Playing && !userPaused,
            UserPaused = userPaused,
            CanPause = RemoteStateSnapshot.CanPausePlayback(hasOwnAudio, isVideo, np.HasSession),
            CanReplay = _videoSong != null || (_player != null && _player.Current != null),
            HasTimeline = np.HasTimeline && np.Duration > TimeSpan.Zero,
            Position = np.Position.TotalSeconds,
            Duration = np.Duration.TotalSeconds,
            Volume = ClampVolume(_settings.PlayerVolume),
            Style = _settings.Style,
            StyleName = RemoteStateSnapshot.StyleLabel(_settings.Style),
            PlaylistMode = (int)_playlistConfig.PlayMode,
            OutroMode = _outroMode,
            OutroStyle = OutroPolicy.ClampOutroStyle(_settings.OutroStyle),
            OutroCurtainClosed = _outroCurtainClosed,
            HudVisible = _hud != null && !_hud.IsDisposed && _hud.Visible,
            CanToggleHud = !BrowserOnly(_settings.Style)
        };

        var items = _queue.Items;
        for (var i = 0; i < items.Count; i++)
        {
            var it = items[i];
            if (it == null) continue;
            snap.Queue.Add(new RemoteQueueEntry
            {
                Id = it.Id,
                Index = i + 1,
                Name = it.DisplayName,
                Requester = it.Requester,
                Platform = it.Platform,
                Pinned = it.Pinned,
                PriorityTier = it.PriorityTier,
                Resolving = !it.Resolved && string.IsNullOrWhiteSpace(it.Title)
            });
        }

        for (var i = 0; i < _recentDanmaku.Count; i++)
            snap.RecentDanmaku.Add(_recentDanmaku[i]);

        return snap;
    }

    private sealed class RemoteActionGuard
    {
        public volatile bool Cancelled;
    }

    private RemoteActionResult HandleRemoteActionSafe(RemoteRole role, RemoteActionInput input)
    {
        if (input == null) return RemoteActionResult.Fail(400, "无效请求");
        if (System.Threading.Thread.CurrentThread.ManagedThreadId == _uiThreadId)
            return HandleRemoteActionOnUiAsync(role, input).GetAwaiter().GetResult();

        var tcs = new System.Threading.Tasks.TaskCompletionSource<RemoteActionResult>();
        var guard = new RemoteActionGuard();
        _ui.Post(async _ =>
        {
            RemoteActionResult result = null;
            try
            {
                if (_exiting)
                    result = RemoteActionResult.Fail(503, "应用正在退出");
                else if (guard.Cancelled)
                    result = RemoteActionResult.Fail(504, "操作已超时，请刷新状态确认");
                else if (input.ServerGeneration != 0 &&
                         (_remoteServer == null || !_remoteServer.IsRunning ||
                          input.ServerGeneration != _remoteServer.Generation))
                    result = RemoteActionResult.Fail(503, "服务状态已变化，请刷新重试");
                else if (input.DeadlineUtc != default(DateTime) && DateTime.UtcNow > input.DeadlineUtc)
                    result = RemoteActionResult.Fail(504, "操作已超时，请刷新状态确认");
                else
                    result = await HandleRemoteActionOnUiAsync(role, input);
            }
            catch (Exception ex)
            {
                Logger.Write("remote action error: " + ex.Message);
                result = RemoteActionResult.Fail(500, "执行失败");
            }
            tcs.TrySetResult(result ?? RemoteActionResult.Fail(500, "操作无响应"));
        }, null);
        var waitMs = Math.Max(1, RemoteControlServer.ActionTimeoutMs - 400);
        if (!tcs.Task.Wait(waitMs))
        {
            guard.Cancelled = true;
            return RemoteActionResult.Fail(504, "操作超时，请刷新状态确认");
        }
        if (tcs.Task.IsFaulted) return RemoteActionResult.Fail(500, "执行失败");
        return tcs.Task.Result ?? RemoteActionResult.Fail(500, "操作无响应");
    }

    private async System.Threading.Tasks.Task<RemoteActionResult> HandleRemoteActionOnUiAsync(RemoteRole role, RemoteActionInput input)
    {
        if (input == null) return RemoteActionResult.Fail(400, "无效请求");

        // UI 线程二次角色守卫
        if (role != RemoteRole.Host && RemoteValidation.IsHostOnlyRoute(input.Route))
            return RemoteActionResult.Fail(403, "房管链接无此权限");

        switch (input.Route)
        {
            case "/api/action/request":
                return HandleRemoteRequestSong(role, input.Query);

            case "/api/action/queue/move":
            {
                var idx = FindQueueIndexById(input.ItemId);
                if (idx < 0) return RemoteActionResult.Fail(409, "队列已变化，已刷新");
                var target = idx + input.Direction;
                if (target < 0 || target >= _queue.Count)
                    return RemoteActionResult.Success("已在边界位置");
                _queue.Move(idx, target);
                UpdateQueueMenu();
                return RemoteActionResult.Success(input.Direction < 0 ? "已上移" : "已下移");
            }

            case "/api/action/queue/promote":
            {
                if (FindQueueIndexById(input.ItemId) < 0) return RemoteActionResult.Fail(409, "队列已变化，已刷新");
                _queue.Promote(input.ItemId, pinned: null);
                UpdateQueueMenu();
                return RemoteActionResult.Success("已移到待播第 1 位");
            }

            case "/api/action/queue/remove":
            {
                var idx = FindQueueIndexById(input.ItemId);
                if (idx < 0) return RemoteActionResult.Fail(409, "队列已变化，已刷新");
                var name = _queue.Items[idx].DisplayName;
                _queue.Remove(input.ItemId);
                UpdateQueueMenu();
                return RemoteActionResult.Success("已移除：" + name);
            }

            case "/api/action/queue/clear":
                ClearQueue();
                return RemoteActionResult.Success("已清空待播队列");

            case "/api/action/playback/prev":
                if (!HasOwnPlayback && !_latest.HasSession && _ownHistory.Count == 0)
                    return RemoteActionResult.Fail(409, "当前没有可切歌的播放内容");
                _ = SkipAsync(previous: true);
                return RemoteActionResult.Success("已切到上一首");

            case "/api/action/playback/next":
                if (!HasOwnPlayback && !_latest.HasSession)
                    return RemoteActionResult.Fail(409, "当前没有可切歌的播放内容");
                _ = SkipAsync(previous: false);
                return RemoteActionResult.Success("已切到下一首");

            case "/api/action/playback/replay":
            {
                if (_videoSong == null && (_player == null || _player.Current == null))
                    return RemoteActionResult.Fail(409, "当前没有本应用播放内容可重播");
                RestartOwnPlayback();
                return RemoteActionResult.Success("已重播当前歌曲");
            }

            case "/api/action/playback/pause":
            {
                var hasOwnAudio = HasOwnPlayback && _videoBvid.Length == 0 && _videoSong == null && _player != null && _player.Current != null;
                if (!RemoteStateSnapshot.CanPausePlayback(hasOwnAudio, _videoBvid.Length > 0 || _videoSong != null, _latest.HasSession))
                    return RemoteActionResult.Fail(409, "当前内容不支持暂停（仅应用内音频生效）");
                var pausedOk = await _player.PauseAsync();
                if (!pausedOk) return RemoteActionResult.Fail(500, "暂停失败，请确认当前音频仍在播放");
                RefreshOverlaySnapshot();
                return RemoteActionResult.Success("已暂停播放");
            }

            case "/api/action/playback/resume":
            {
                var hasOwnAudio = HasOwnPlayback && _videoBvid.Length == 0 && _videoSong == null && _player != null && _player.Current != null;
                if (!RemoteStateSnapshot.CanPausePlayback(hasOwnAudio, _videoBvid.Length > 0 || _videoSong != null, _latest.HasSession))
                    return RemoteActionResult.Fail(409, "当前内容不支持继续播放（仅应用内音频生效）");
                var resumedOk = await _player.ResumeAsync();
                if (!resumedOk) return RemoteActionResult.Fail(500, "继续播放失败，请稍后重试");
                RefreshOverlaySnapshot();
                return RemoteActionResult.Success("已继续播放");
            }

            case "/api/action/volume":
                SetPlayerVolume(input.Volume);
                return RemoteActionResult.Success(input.Volume == 0 ? "已静音" : ("音量已设为 " + input.Volume + "%"));

            case "/api/action/style":
                _hud?.TouchInteraction();
                SetStyle(input.Style);
                return RemoteActionResult.Success("样式已切换为：" + RemoteStateSnapshot.StyleLabel(input.Style));

            case "/api/action/hud":
                if (BrowserOnly(_settings.Style))
                    return RemoteActionResult.Fail(409, "守望先锋模式只在 OBS 浏览器源显示");
                _hud?.TouchInteraction();
                SetHudVisible(input.Visible);
                return RemoteActionResult.Success(input.Visible ? "已显示桌面浮窗" : "已隐藏桌面浮窗");

            case "/api/action/playlist/mode":
                SetDefaultPlaylistPlayMode((PlaylistPlayMode)input.PlaylistMode);
                return RemoteActionResult.Success("默认歌单已切换为：" + OutroPolicy.PlaylistModeLabel(input.PlaylistMode));

            case "/api/action/outro":
                if (!input.Confirmed) return RemoteActionResult.Fail(400, "切换下播感谢模式需要二次确认");
                SetOutroMode(input.OutroEnabled);
                return RemoteActionResult.Success(input.OutroEnabled
                    ? "已开启下播感谢模式（停止接收新点歌）"
                    : "已退出下播感谢模式（恢复正常点歌）");

            case "/api/action/outro/style":
                SetOutroStyle(input.OutroStyle);
                return RemoteActionResult.Success("下播风格已切换为：" + OutroPolicy.OutroStyleLabel(input.OutroStyle));

            case "/api/action/outro/curtain":
                SetOutroCurtainClosed(input.OutroCurtainClosed);
                return RemoteActionResult.Success(input.OutroCurtainClosed ? "影院幕布已合上" : "影院幕布已拉开");

            default:
                return RemoteActionResult.Fail(404, "不支持的操作");
        }
    }

    private int FindQueueIndexById(string id)
    {
        if (string.IsNullOrEmpty(id)) return -1;
        var items = _queue.Items;
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i] != null && string.Equals(items[i].Id, id, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private RemoteActionResult HandleRemoteRequestSong(RemoteRole role, string query)
    {
        if (_outroMode)
            return RemoteActionResult.Fail(409, "当前为下播感谢模式，已停止接收新点歌");
        var requester = role == RemoteRole.Host ? "手机遥控" : "房管遥控";
        var raw = (query ?? "").Trim();
        if (RemoteValidation.IsForbiddenRequestQuery(raw))
            return RemoteActionResult.Fail(400, "手机遥控代点仅支持歌曲，切歌/撤回等操作请使用对应按钮");
        var cmdCfg = SongRequestParser.ActiveCommands ?? RequestCommandConfig.Default;
        SongRequest parsed;
        var text = raw;
        if (!SongRequestParser.TryParse(raw, requester, 0, cmdCfg, out parsed))
        {
            text = cmdCfg.EffectivePrimaryLabel() + " " + raw;
            if (!SongRequestParser.TryParse(text, requester, 0, cmdCfg, out parsed))
                return RemoteActionResult.Fail(400, "无法解析点歌内容，请输入歌名或 wy/qq/local/BV");
        }
        if (TryParseSpotifyQuery(raw, out _) || TryParseSpotifyQuery(text, out _))
            return RemoteActionResult.Fail(400, "手机遥控代点暂不支持 Spotify，请使用歌名或 wy/qq/local/BV");
        if (parsed.IsVideo && !_settings.VideoRequestEnabled)
            return RemoteActionResult.Fail(409, "视频点播已关闭");

        // 只走点歌解析/入队链路，不经过切歌/撤回/Spotify 等弹幕指令处理器
        _lastRequestResult = "";
        HandleDanmakuSongRequest(new DanmakuMessage { Text = text, UserName = requester, Uid = 0, IsLocalTest = true });
        var result = _lastRequestResult ?? "";
        if (result.StartsWith("被拒绝", StringComparison.Ordinal))
            return RemoteActionResult.Fail(409, result);
        if (string.IsNullOrEmpty(result))
            return RemoteActionResult.Success("已提交代点：" + raw);
        return RemoteActionResult.Success(result);
    }

    private void ShowOutroSettingsForm()
    {
        ReloadOutroBg();
        if (_outroSettingsForm != null && !_outroSettingsForm.IsDisposed)
        {
            _outroSettingsForm.RefreshStatus();
            _outroSettingsForm.BringToFront();
            _outroSettingsForm.Activate();
            return;
        }
        _outroSettingsForm = new OutroSettingsForm(
            _settings.OutroBgPath,
            _settings.OutroTitle,
            _settings.OutroMessage,
            _settings.OutroStyle,
            () => _outroMode,
            (bgPath, title, msg, style) =>
            {
                _settings.OutroBgPath = bgPath ?? "";
                _settings.OutroTitle = OutroPolicy.SanitizeTitle(title);
                _settings.OutroMessage = OutroPolicy.SanitizeMessage(msg);
                _settings.OutroStyle = OutroPolicy.ClampOutroStyle(style);
                _settings.Save();
                ReloadOutroBg();
                RefreshOverlaySnapshot();
            },
            SetOutroMode,
            _outroCurtainClosed,
            SetOutroCurtainClosed);
        _outroSettingsForm.FormClosed += (_, _) => _outroSettingsForm = null;
        _outroSettingsForm.Show();
    }

    private void SetOutroCurtainClosed(bool closed)
    {
        _outroCurtainClosed = closed;
        if (_outroSettingsForm != null && !_outroSettingsForm.IsDisposed) _outroSettingsForm.SyncCurtain(closed);
        RefreshOverlaySnapshot();
        ShowToast(closed ? "影院幕布已合上" : "影院幕布已拉开", 2200);
    }

    private void SetOutroStyle(int style)
    {
        var clamped = OutroPolicy.ClampOutroStyle(style);
        _settings.OutroStyle = clamped;
        _settings.Save();
        if (_outroSettingsForm != null && !_outroSettingsForm.IsDisposed) _outroSettingsForm.SyncStyle(clamped);
        RefreshOverlaySnapshot();
        ShowToast("下播风格：" + OutroPolicy.OutroStyleLabel(clamped), 2200);
    }

    private void AdvanceOutroBgNonce()
    {
        // 所有分支统一单调递增（不归 0）：避免清空后重载回 1 与旧背景 nonce 撞号导致前端漏换背景
        _outroBgNonce++;
        if (_outroBgNonce <= 0) _outroBgNonce = 1;
    }

    private void OnOutroBgVideoError(int code)
    {
        try
        {
            if (_outroBgKind != "video" || string.IsNullOrWhiteSpace(_outroBgFilePath)) return;
            var now = DateTime.UtcNow.Ticks;
            lock (_outroVideoWarnLock)
            {
                if (now - _lastOutroVideoWarnTicks < TimeSpan.FromSeconds(30).Ticks) return;
                _lastOutroVideoWarnTicks = now;
            }
            Logger.Write("outro video decode error (MediaError " + code + "): " + _outroBgFilePath + " -> fallback gradient");
            ShowToast("下播视频无法解码（已回落默认底色）。请转为 H.264 MP4 或 VP9 WebM 后重新保存", 5200, warn: true);
        }
        catch (Exception ex)
        {
            Logger.Write("outro video error notify: " + ex.Message);
        }
    }

    private void ReloadOutroBg()
    {
        var path = (_settings.OutroBgPath ?? "").Trim();
        string err = "";
        if (path.Length == 0 || !OutroPolicy.ValidateBgFile(path, out err))
        {
            if (path.Length > 0) Logger.Write("outro bg invalid: " + path + " | " + err);
            _outroBgBytes = null;
            _outroBgFilePath = "";
            _outroBgContentType = "";
            _outroBgKind = "";
            AdvanceOutroBgNonce();
            return;
        }
        if (OutroPolicy.IsVideoBg(path))
        {
            _outroBgBytes = null;
            _outroBgFilePath = path;
            _outroBgContentType = OutroPolicy.ContentTypeForExtension(path);
            _outroBgKind = "video";
            AdvanceOutroBgNonce();
            return;
        }
        try
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (fs.Length <= 0 || fs.Length > OutroPolicy.MaxBgImageBytes)
                {
                    _outroBgBytes = null;
                    _outroBgFilePath = "";
                    _outroBgContentType = "";
                    _outroBgKind = "";
                    AdvanceOutroBgNonce();
                    return;
                }
                var data = new byte[fs.Length];
                var read = 0;
                while (read < data.Length)
                {
                    var n = fs.Read(data, read, data.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
                if (read != data.Length) Array.Resize(ref data, read);
                _outroBgBytes = data;
                _outroBgFilePath = "";
                _outroBgContentType = OutroPolicy.ContentTypeForExtension(path);
                _outroBgKind = "image";
                AdvanceOutroBgNonce();
            }
        }
        catch (Exception ex)
        {
            Logger.Write("outro bg load: " + ex.Message);
            _outroBgBytes = null;
            _outroBgFilePath = "";
            _outroBgContentType = "";
            _outroBgKind = "";
            AdvanceOutroBgNonce();
        }
    }

    private void ToggleOutroModeFromMenu()
    {
        if (!_outroMode)
        {
            var dr = UiDialog.Show(
                _hud,
                "确定开启下播感谢模式吗？\n\n开启后：\n1. 立即停止接收新点歌（弹幕、SC、手机遥控）；\n2. OBS 浏览器源切换为当前所选下播画面（" + OutroPolicy.OutroStyleLabel(_settings.OutroStyle) + "）；\n3. 下次启动自动恢复为正常直播模式。",
                "开启下播感谢模式",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Warning,
                defaultCancel: true);
            if (dr != DialogResult.OK) return;
        }
        SetOutroMode(!_outroMode);
    }

    private void SetOutroMode(bool enabled)
    {
        _outroMode = enabled;
        if (_itemOutroMode != null) _itemOutroMode.Checked = _outroMode;
        if (_outroMode)
        {
            ReloadOutroBg();
            if (_overlay == null) StartOverlay(notify: false);
            if (HasOwnPlayback && _activeSong != null)
            {
                UpdateOwnCover(_activeSong);
                UpdateLyrics(_activeSong);
            }
            ShowToast("已开启下播感谢模式（停接新单，重启恢复直播）", 3200);
            Logger.Write("outro mode: on");
        }
        else
        {
            _outroCurtainClosed = false;
            if (_outroSettingsForm != null && !_outroSettingsForm.IsDisposed) _outroSettingsForm.SyncCurtain(false);
            ShowToast("已退出下播感谢模式（恢复正常直播点歌）", 2600);
            Logger.Write("outro mode: off");
        }
        if (_outroSettingsForm != null && !_outroSettingsForm.IsDisposed) _outroSettingsForm.RefreshStatus();
        RefreshOverlaySnapshot();
    }

    private void ShowRemoteControlForm()
    {
        if (_remoteForm != null && !_remoteForm.IsDisposed)
        {
            _remoteForm.WindowState = FormWindowState.Normal;
            _remoteForm.RefreshView(keepSelection: true);
            _remoteForm.BringToFront();
            _remoteForm.Activate();
            return;
        }

        _remoteForm = new RemoteControlForm(
            () => _remoteServer != null && _remoteServer.IsRunning,
            () =>
            {
                if (_remoteServer != null && _remoteServer.IsRunning)
                    return "运行中：" + _remoteServer.BaseUrl + "（仅局域网）";
                if (!string.IsNullOrEmpty(_remoteLastError))
                    return "启动失败：" + _remoteLastError;
                return "已关闭";
            },
            () => _remoteServer != null ? _remoteServer.HostUrl : "",
            () => _remoteServer != null ? _remoteServer.AdminUrl : "",
            () => _settings.RemoteControlBindIp ?? "",
            ToggleRemoteControl,
            ChangeRemoteControlIp,
            () => _remoteServer?.RotateTokens());
        _remoteForm.FormClosed += (sender, _) =>
        {
            if (ReferenceEquals(_remoteForm, sender)) _remoteForm = null;
        };
        _remoteForm.Show();
    }

    private bool ToggleRemoteControl(bool enable, string selectedIp)
    {
        if (!enable)
        {
            var oldEnabled = _settings.RemoteControlEnabled;
            _settings.RemoteControlEnabled = false;
            _settings.Save();
            if (!_settings.VerifyRemoteControlSettingsSaved())
            {
                _settings.RemoteControlEnabled = oldEnabled;
                _settings.Save();
                ShowToast("保存设置失败，局域网手机遥控仍保持原状态", 3200, true);
                return false;
            }
            _remoteServer?.Stop();
            _remoteLastError = "";
            ShowToast("局域网手机遥控已关闭");
            return true;
        }

        var wasConfirmed = _settings.RemoteControlConfirmed;
        if (!_settings.RemoteControlConfirmed)
        {
            var msg =
                "开启后，本机会在局域网内开放一个带随机令牌的遥控网页：\n\n" +
                "• 拿到「主机链接」的人可控制播放、音量、样式、浮窗和清空队列；\n" +
                "• 拿到「助播 / 受限链接」的人（仅同 Wi-Fi）只能代点歌和管理单曲队列；\n" +
                "• Windows 防火墙首次可能弹窗，请仅允许「专用/家庭网络」，不要在公用网络放行，也不要将端口映射到公网；\n" +
                "• 可随时关闭开关或点「换新链接」立即收回权限。\n\n" +
                "确定启用局域网手机遥控吗？";
            var answer = UiDialog.Show(_remoteForm ?? (IWin32Window)_hud, msg, "安全提示 · 启用局域网遥控",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, defaultCancel: true);
            if (answer != DialogResult.Yes) return false;
            _settings.RemoteControlConfirmed = true;
            _settings.Save();
        }

        var ip = selectedIp;
        if (!RemoteNetworkHelper.IsPrivateIpv4(ip))
        {
            var candidates = RemoteNetworkHelper.ListLanIpv4Addresses();
            ip = RemoteNetworkHelper.PickPreferredIp(candidates, _settings.RemoteControlBindIp);
        }

        var oldConfirmed = wasConfirmed;
        var oldBind = _settings.RemoteControlBindIp;
        string err;
        if (!EnsureRemoteServer().Start(ip, out err))
        {
            _remoteLastError = err;
            _settings.RemoteControlEnabled = false;
            _settings.Save();
            ShowToast(err, 3200, true);
            return false;
        }

        _settings.RemoteControlEnabled = true;
        _settings.RemoteControlConfirmed = true;
        _settings.RemoteControlBindIp = ip;
        _settings.Save();
        if (!_settings.VerifyRemoteControlSettingsSaved())
        {
            _remoteServer?.Stop();
            _settings.RemoteControlEnabled = false;
            _settings.RemoteControlConfirmed = oldConfirmed;
            _settings.RemoteControlBindIp = oldBind;
            _settings.Save();
            _remoteLastError = "";
            ShowToast("保存设置失败，已停止局域网手机遥控", 3200, true);
            return false;
        }

        _remoteLastError = "";
        ShowToast("局域网手机遥控已开启：" + _remoteServer.BaseUrl);
        return true;
    }

    private bool ChangeRemoteControlIp(string newIp)
    {
        if (!RemoteNetworkHelper.IsPrivateIpv4(newIp)) return false;
        var prevIp = _remoteServer != null ? _remoteServer.BindIp : "";
        if (string.Equals(prevIp, newIp, StringComparison.OrdinalIgnoreCase)) return true;

        string err;
        if (!EnsureRemoteServer().Start(newIp, out err))
        {
            // 新地址绑定失败：旧监听与旧 token 保持原样继续运行
            if (_remoteServer != null && _remoteServer.IsRunning) _remoteLastError = "";
            else _remoteLastError = err;
            ShowToast("切换地址失败：" + err, 3000, true);
            return false;
        }

        var oldBind = _settings.RemoteControlBindIp;
        _settings.RemoteControlBindIp = newIp;
        _settings.Save();
        if (!_settings.VerifyRemoteControlSettingsSaved())
        {
            _settings.RemoteControlBindIp = oldBind;
            _settings.Save();
            string restoreErr;
            if (!string.IsNullOrEmpty(prevIp) && EnsureRemoteServer().Start(prevIp, out restoreErr))
            {
                _remoteLastError = "";
                ShowToast("保存设置失败，已恢复到原地址", 3200, true);
                return false;
            }
            _remoteServer?.Stop();
            _settings.RemoteControlEnabled = false;
            _settings.Save();
            _remoteLastError = "保存设置失败且无法恢复原地址，已关闭遥控";
            ShowToast(_remoteLastError, 3200, true);
            return false;
        }

        _remoteLastError = "";
        ShowToast("遥控地址已切换至：" + _remoteServer.BaseUrl);
        return true;
    }

    private void ShowBlacklistForm()
    {
        if (_blacklistForm != null && !_blacklistForm.IsDisposed)
        {
            _blacklistForm.WindowState = FormWindowState.Normal;
            _blacklistForm.Reload();
            _blacklistForm.BringToFront();
            _blacklistForm.Activate();
            return;
        }
        _blacklistForm = new BlacklistForm(
            _blacklist,
            () => { PersistBlacklist(); _requestHistoryForm?.Reload(); },
            CleanBlacklistedQueueItems);
        _blacklistForm.FormClosed += (sender, _) =>
        {
            if (ReferenceEquals(_blacklistForm, sender)) _blacklistForm = null;
        };
        _blacklistForm.Show();
    }

    private static readonly object LiveSessionIdGate = new object();
    private static long s_lastLiveSessionUnix;

    private void EnsureLiveSessionStarted()
    {
        if (_danmaku == null || !_danmaku.IsConnected || _danmaku.LiveStatus != 1) return;
        var roomPrefix = _danmaku.RoomId + ":";
        if (!string.IsNullOrEmpty(_currentLiveSessionId) && _currentLiveSessionId.StartsWith(roomPrefix, StringComparison.Ordinal))
            return;
        long unix;
        lock (LiveSessionIdGate)
        {
            unix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            // 防止同秒内下播/重开产生完全相同 sessionId 把两场直播并成一场（保持 room:unixSec 格式）
            if (unix <= s_lastLiveSessionUnix) unix = s_lastLiveSessionUnix + 1;
            s_lastLiveSessionUnix = unix;
        }
        _currentLiveStartUtc = DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime;
        _currentLiveSessionId = roomPrefix + unix.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private bool _statsSaveScheduled;
    private bool _statsSaveDirty;
    private static readonly object StatsSaveGate = new object();

    private void ScheduleRequestStatsSave()
    {
        var startWorker = false;
        lock (StatsSaveGate)
        {
            _statsSaveDirty = true;
            if (!_statsSaveScheduled)
            {
                _statsSaveScheduled = true;
                startWorker = true;
            }
        }
        if (!startWorker) return;

        // 零常驻 Timer：单飞后台 Task 延迟合并多次点歌为一次全量原子落盘，不占 UI 线程
        System.Threading.Tasks.Task.Run((Action)(() =>
        {
            try
            {
                while (true)
                {
                    System.Threading.Tasks.Task.Delay(1500).GetAwaiter().GetResult();
                    lock (StatsSaveGate) { _statsSaveDirty = false; }

                    _requestStatsLog.SaveToFile();

                    lock (StatsSaveGate)
                    {
                        if (!_statsSaveDirty)
                        {
                            _statsSaveScheduled = false;
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Write("request stats background save: " + ex.Message);
                lock (StatsSaveGate) { _statsSaveScheduled = false; }
            }
        }));
    }

    private void RecordStatsLogEntry(ResolvedSong song, string requester, long requesterUid, bool isVideo, string fallbackBvid = "")
    {
        if (song == null) return;
        // 本地测试按钮不计入年度点歌统计（手机/房管遥控代点仍按正常请求计入总次数但不进 UID 观众榜）
        if (string.Equals((requester ?? "").Trim(), "本地测试", StringComparison.Ordinal)) return;
        try
        {
            EnsureLiveSessionStarted();
            var liveSid = (_danmaku != null && _danmaku.LiveStatus == 1) ? _currentLiveSessionId : "";
            var liveStart = (_danmaku != null && _danmaku.LiveStatus == 1) ? _currentLiveStartUtc : (DateTime?)null;
            var rec = _requestStatsLog.RecordSong(
                song,
                requester,
                requesterUid,
                DateTime.UtcNow,
                isVideo,
                fallbackBvid,
                liveSid,
                liveStart);
            if (rec == null) return;
            ScheduleRequestStatsSave();
            if (_requestStatsForm != null && !_requestStatsForm.IsDisposed)
            {
                if (_requestStatsForm.IsHandleCreated && _requestStatsForm.InvokeRequired)
                    _requestStatsForm.BeginInvoke(new Action(() => { if (_requestStatsForm != null && !_requestStatsForm.IsDisposed) _requestStatsForm.Reload(); }));
                else
                    _requestStatsForm.Reload();
            }
        }
        catch (Exception ex)
        {
            Logger.Write("request stats record: " + ex.Message);
        }
    }

    private void RecordRequestHistory(ResolvedSong song, string requester, bool isVideo, string fallbackBvid = "", long requesterUid = 0, bool recordStats = true)
    {
        if (song == null) return;
        try
        {
            var entry = _requestHistory.RecordSong(song, requester, DateTime.UtcNow, isVideo, fallbackBvid);
            if (entry == null) return;
            _requestHistory.SaveToFile();
            if (recordStats) RecordStatsLogEntry(song, requester, requesterUid, isVideo, fallbackBvid);
            _requestHistoryForm?.Reload();
        }
        catch (Exception ex)
        {
            Logger.Write("request history record: " + ex.Message);
        }
    }

    /// <summary>入队成功即记录点歌历史（含之后未播成/被跳过/被拒的请求），供主播追溯并一键拉黑。</summary>
    private void RecordEnqueuedRequestHistory(QueueItem item)
    {
        if (item == null || item.Request == null || item.HistoryEntry != null) return;
        try
        {
            var req = item.Request;
            var entry = _requestHistory.Record(
                string.IsNullOrWhiteSpace(req.Query) ? "" : req.Query.Trim(),
                "",
                req.SourceLabel ?? "",
                req.IsId ? (req.Query ?? "").Trim() : "",
                req.Requester ?? "",
                DateTime.UtcNow,
                req.IsVideo);
            if (entry == null) return;
            item.HistoryEntry = entry;
            _requestHistory.SaveToFile();
            _requestHistoryForm?.Reload();
        }
        catch (Exception ex)
        {
            Logger.Write("request history record: " + ex.Message);
        }
    }

    /// <summary>预览/正式解析后回填历史条目的真实歌名、歌手、平台与精确 ID/BV 号。</summary>
    private void UpdateRequestHistoryMetadata(QueueItem item, string title, string artist, string platform, string trackId, bool isVideo)
    {
        var entry = item != null ? item.HistoryEntry : null;
        if (entry == null) return;
        var newTitle = (title ?? "").Trim();
        var newArtist = (artist ?? "").Trim();
        var newPlatform = (platform ?? "").Trim();
        var newTrackId = (trackId ?? "").Trim();
        var changed = false;
        if (newTitle.Length > 0 && !string.Equals(entry.Title, newTitle, StringComparison.Ordinal)) { entry.Title = newTitle; changed = true; }
        if (!string.Equals(entry.Artist, newArtist, StringComparison.Ordinal)) { entry.Artist = newArtist; changed = true; }
        if (newPlatform.Length > 0 && !string.Equals(entry.Platform, newPlatform, StringComparison.Ordinal)) { entry.Platform = newPlatform; changed = true; }
        if (newTrackId.Length > 0 && !string.Equals(entry.TrackId, newTrackId, StringComparison.Ordinal)) { entry.TrackId = newTrackId; changed = true; }
        if (entry.IsVideo != isVideo) { entry.IsVideo = isVideo; changed = true; }
        if (!changed) return;
        try
        {
            _requestHistory.SaveToFile();
            _requestHistoryForm?.Reload();
        }
        catch (Exception ex)
        {
            Logger.Write("request history update: " + ex.Message);
        }
    }

    private void ShowRequestHistoryForm()
    {
        if (_requestHistoryForm != null && !_requestHistoryForm.IsDisposed)
        {
            _requestHistoryForm.WindowState = FormWindowState.Normal;
            _requestHistoryForm.Reload();
            _requestHistoryForm.BringToFront();
            _requestHistoryForm.Activate();
            return;
        }
        _requestHistoryForm = new RequestHistoryForm(
            _requestHistory,
            _blacklist,
            () => { PersistBlacklist(); _blacklistForm?.Reload(); },
            () => { _requestHistory.SaveToFile(); },
            ShowBlacklistForm,
            ShowRequestStatsForm);
        _requestHistoryForm.FormClosed += (sender, _) =>
        {
            if (ReferenceEquals(_requestHistoryForm, sender)) _requestHistoryForm = null;
        };
        _requestHistoryForm.Show();
    }

    private void ShowRequestStatsForm()
    {
        if (_requestStatsForm != null && !_requestStatsForm.IsDisposed)
        {
            _requestStatsForm.WindowState = FormWindowState.Normal;
            _requestStatsForm.Reload();
            _requestStatsForm.BringToFront();
            _requestStatsForm.Activate();
            return;
        }
        _requestStatsForm = new RequestStatsForm(_requestStatsLog, _requestHistory, ShowRequestHistoryForm);
        _requestStatsForm.FormClosed += (sender, _) =>
        {
            if (ReferenceEquals(_requestStatsForm, sender)) _requestStatsForm = null;
        };
        _requestStatsForm.Show();
    }

    private ToolStripMenuItem BuildLocalLibraryMenu()
    {
        var menu = new ToolStripMenuItem("本地音乐曲库");
        menu.DropDownItems.Add(new ToolStripMenuItem("本地曲库管理…", null, (_, _) => ShowLocalLibraryForm()));
        menu.DropDownItems.Add(new ToolStripMenuItem("重新扫描本地曲库", null, async (_, _) => await RescanLocalLibraryFromMenuAsync()));
        menu.DropDownItems.Add(new ToolStripSeparator());

        var m0 = new ToolStripMenuItem("模式：在线优先，失败本地兜底（默认）", null, (_, _) => SetLocalLibraryMode(0));
        var m1 = new ToolStripMenuItem("模式：优先本地，找不到再走在线", null, (_, _) => SetLocalLibraryMode(1));
        var m2 = new ToolStripMenuItem("模式：仅用本地曲库（忽略平台偏好）", null, (_, _) => SetLocalLibraryMode(2));
        var explicitFb = new ToolStripMenuItem("指定平台（wy/qq）失败时也用本地兜底", null, (_, _) =>
        {
            _settings.LocalFallbackExplicitPlatform = !_settings.LocalFallbackExplicitPlatform;
            SongResolvers.LocalFallbackExplicitPlatform = _settings.LocalFallbackExplicitPlatform;
            _settings.Save();
            ShowToast(_settings.LocalFallbackExplicitPlatform ? "已开启：指定平台失败也用本地兜底" : "已关闭：指定平台仅搜该平台");
        });

        menu.DropDownItems.AddRange(new ToolStripItem[]
        {
            m0, m1, m2,
            new ToolStripSeparator(),
            explicitFb,
            new ToolStripSeparator(),
            new ToolStripMenuItem("点本地歌发：点歌 local 歌名 或 点歌 本地 歌名") { Enabled = false }
        });

        menu.DropDownOpening += (_, _) =>
        {
            m0.Checked = _settings.LocalLibraryMode == 0;
            m1.Checked = _settings.LocalLibraryMode == 1;
            m2.Checked = _settings.LocalLibraryMode == 2;
            explicitFb.Checked = _settings.LocalFallbackExplicitPlatform;
        };
        return menu;
    }

    private void SetLocalLibraryMode(int mode)
    {
        mode = Math.Max(0, Math.Min(2, mode));
        _settings.LocalLibraryMode = mode;
        SongResolvers.LocalMode = mode;
        _settings.Save();
        var names = new[] { "在线优先，失败本地兜底", "优先本地，找不到再走在线", "仅用本地曲库" };
        ShowToast("本地曲库模式：" + names[mode]);
    }

    private void ShowLocalLibraryForm()
    {
        if (_localLibraryForm != null && !_localLibraryForm.IsDisposed)
        {
            _localLibraryForm.WindowState = FormWindowState.Normal;
            _localLibraryForm.ReloadTracks();
            _localLibraryForm.BringToFront();
            _localLibraryForm.Activate();
            return;
        }
        _localLibraryForm = new LocalLibraryForm(
            _localLibrary,
            _settings.GetLocalLibraryFolders(),
            () => _settings.LocalLibraryIncludeSubdirs,
            (folders, includeSubdirs) =>
            {
                _settings.SetLocalLibraryFolders(folders);
                _settings.LocalLibraryIncludeSubdirs = includeSubdirs;
                _settings.Save();
            },
            () => RefreshOverlaySnapshot());
        _localLibraryForm.FormClosed += (sender, _) =>
        {
            if (ReferenceEquals(_localLibraryForm, sender)) _localLibraryForm = null;
        };
        _localLibraryForm.Show();
    }

    private async Task RescanLocalLibraryFromMenuAsync()
    {
        var folders = _settings.GetLocalLibraryFolders();
        if (folders.Count == 0)
        {
            ShowLocalLibraryForm();
            return;
        }
        ShowToast("正在后台扫描本地音乐曲库…", 2000);
        try
        {
            var count = await _localLibrary.ScanAsync(folders, _settings.LocalLibraryIncludeSubdirs, System.Threading.CancellationToken.None);
            _localLibrary.SaveIndex();
            if (_localLibraryForm != null && !_localLibraryForm.IsDisposed) _localLibraryForm.ReloadTracks();
            ShowToast("本地曲库扫描完成：共 " + count + " 首");
        }
        catch (Exception ex)
        {
            Logger.Write("local library rescan: " + ex.Message);
            ShowToast("本地曲库扫描失败：" + ex.Message, 3000, true);
        }
    }

    private bool IsQueueItemBlacklisted(QueueItem item, ResolvedSong resolved)
    {
        if (item == null || item.SkipBlacklistCheck) return false;
        var req = item.Request;
        var isLocalTest = item.IsLocalTestRequest;
        if (isLocalTest && !_settings.BlacklistApplyToLocalTest) return false;
        if (item.SourceSuperChatId != 0 && !_settings.BlacklistApplyToSuperChat) return false;

        if (resolved != null)
        {
            if (_blacklist.MatchResolved(resolved.Title, resolved.Artist, resolved.SourceLabel, resolved.TrackId) != null)
                return true;
        }
        return _blacklist.MatchResolved(item.Title, item.Artist, item.Platform, item.TrackId) != null ||
               _blacklist.MatchRequest(req) != null;
    }

    private int FindPendingPosition(QueueItem target)
    {
        var items = _queue.Items;
        for (var i = 0; i < items.Count; i++)
        {
            if (ReferenceEquals(items[i], target)) return i + 1;
        }
        return -1;
    }

    private bool PersistBlacklist()
    {
        if (_blacklist.SaveToFile()) return true;
        // 保存失败只弹这一条完整警告，调用方不再追加成功 Toast 把警告关掉
        ShowToast("黑名单规则本次运行已生效，但保存到 blacklist.txt 失败（重启后将恢复原名单）", 4200, true);
        return false;
    }

    private void HandleBlacklistedQueueItemFeedback(QueueItem item, string reason, string sourceTag)
    {
        ++_requestResultEpoch; // 使先前排队的预览回调不再覆盖这条最新拒绝原因
        if (item != null && item.SourceSuperChatId != 0 && _settings.BlacklistApplyToSuperChat)
        {
            // SC 第二道防线被拒：与第一关格式一致直接提示（不受普通弹幕提示开关和 3s 节流影响），并清除画面横幅的置顶/点歌残留
            _lastRequestResult = "付费留言点歌未加入：" + reason + "（" + item.Requester + "）";
            foreach (var sc in _superChats)
            {
                if (sc != null && sc.RemoteId == item.SourceSuperChatId)
                {
                    sc.Pinned = false;
                    sc.Song = "";
                }
            }
            Logger.Write("blacklist " + sourceTag + " sc rejected: " + item.DisplayName + " | " + reason);
            ShowOverlayToast("付费留言点歌未加入：" + reason);
            RefreshOverlaySnapshot();
        }
        else if (item != null)
        {
            _lastRequestResult = "被拒绝（" + reason + "）：" + item.DisplayName;
            Logger.Write("blacklist " + sourceTag + " skip/remove: " + item.DisplayName + " | " + reason);
            NotifyBlacklistOverlay(reason, item.Requester);
        }
    }

    private int CleanBlacklistedQueueItems()
    {
        var toRemove = new List<int>();
        var items = _queue.Items;
        for (var i = 0; i < items.Count; i++)
        {
            if (IsQueueItemBlacklisted(items[i], null)) toRemove.Add(i + 1);
        }
        for (var i = toRemove.Count - 1; i >= 0; i--)
        {
            _queue.RemoveAt(toRemove[i]);
        }
        if (toRemove.Count > 0) UpdateQueueMenu();
        return toRemove.Count;
    }

    private void NotifyBlacklistOverlay(string reason, string user)
    {
        if (!_settings.BlacklistOverlayHint) return;
        if ((DateTime.UtcNow - _lastBlacklistNoticeUtc).TotalSeconds < 3) return;
        _lastBlacklistNoticeUtc = DateTime.UtcNow;
        var msg = string.IsNullOrWhiteSpace(user) ? reason : (reason + "：" + user);
        ShowOverlayToast(msg);
    }

    private void BlacklistCurrentSong()
    {
        if (HasOwnPlayback && _activeSong != null && !string.IsNullOrWhiteSpace(_activeSong.Title))
        {
            var platform = SongBlacklist.PlatformFromLabel(_activeSong.SourceLabel);
            if (!string.IsNullOrWhiteSpace(_activeSong.TrackId) && platform != BlacklistPlatform.Any)
            {
                var res = _blacklist.AddRule(BlacklistRuleType.ExactId, platform, _activeSong.TrackId);
                if (res.Duplicate) { ShowToast("这首歌已在黑名单中"); return; }
                if (res.Added)
                {
                    var savedExact = PersistBlacklist();
                    _blacklistForm?.Reload();
                    _requestHistoryForm?.Reload();
                    if (savedExact) ShowToast("已按精确 ID 加入黑名单（不切断当前播放）：" + _activeSong.Title);
                }
                else if (!string.IsNullOrEmpty(res.Error))
                {
                    ShowToast(res.Error, 2800, true);
                }
                return;
            }
            AddTitleKeywordWithConfirm(_activeSong.Title);
            return;
        }

        if (_latest.HasSession && !string.IsNullOrWhiteSpace(_latest.Title))
        {
            AddTitleKeywordWithConfirm(_latest.Title);
        }
    }

    private void AddTitleKeywordWithConfirm(string title)
    {
        var answer = UiDialog.Show(null,
            "无法获取当前歌曲的精确平台 ID，将按歌名关键字拉黑：\n\n「" + title + "」\n\n同名歌曲也会受影响；不会自动切断当前正在播放的歌。确定加入吗？",
            "加入黑名单", MessageBoxButtons.YesNo, MessageBoxIcon.Question, defaultCancel: true);
        if (answer != DialogResult.Yes) return;

        var res = _blacklist.AddRule(BlacklistRuleType.TitleKeyword, BlacklistPlatform.Any, title);
        if (res.Duplicate) { ShowToast("这首歌已在黑名单中"); return; }
        if (res.Added)
        {
            var savedTitle = PersistBlacklist();
            _blacklistForm?.Reload();
            _requestHistoryForm?.Reload();
            if (savedTitle) ShowToast("已按歌名加入黑名单（不切断当前播放）：" + title);
        }
        else if (!string.IsNullOrEmpty(res.Error))
        {
            ShowToast(res.Error, 2800, true);
        }
    }

    private void AddQueueItemToBlacklist(QueueItem item, bool removeFromQueue)
    {
        if (item == null) return;
        BlacklistAddResult res;
        var platform = SongBlacklist.PlatformFromLabel(item.Platform);
        if (!string.IsNullOrWhiteSpace(item.TrackId) && platform != BlacklistPlatform.Any)
            res = _blacklist.AddRule(BlacklistRuleType.ExactId, platform, item.TrackId);
        else
            res = _blacklist.AddRule(BlacklistRuleType.TitleKeyword, BlacklistPlatform.Any,
                !string.IsNullOrWhiteSpace(item.Title) ? item.Title : (item.Request != null ? item.Request.Query : ""));

        if (!string.IsNullOrEmpty(res.Error))
        {
            ShowToast(res.Error, 2800, true);
            return; // 加黑规则无效/失败时绝不移除队列项、不假报成功
        }
        var savedItem = true;
        if (res.Added || res.Duplicate)
        {
            savedItem = PersistBlacklist();
            _blacklistForm?.Reload();
            _requestHistoryForm?.Reload();
        }
        var removedOk = false;
        if (removeFromQueue)
        {
            var pos = FindPendingPosition(item);
            if (pos > 0) removedOk = _queue.RemoveAt(pos) != null;
            UpdateQueueMenu();
        }
        if (savedItem)
        {
            ShowToast(res.Duplicate
                ? (removedOk ? "已在黑名单中，已将该待播项移出队列" : "这首歌已在黑名单中")
                : (removeFromQueue ? (removedOk ? "已加入黑名单并移出待播队列" : "已加入黑名单") : "已加入黑名单"));
        }
    }

    private void ShowLiveStatus()
    {
        var sampleText = (SongRequestParser.ActiveCommands ?? RequestCommandConfig.Default).EffectivePrimaryLabel() + " 起风了";
        using (var form = new LiveStatusForm(BuildLiveSnapshot, () =>
        {
            var room = _settings.LiveRoomId > 0
                ? _settings.LiveRoomId
                : (int)(_danmaku != null ? _danmaku.RoomId : 0);
            if (room > 0) ConnectLive(room, remember: false);
        }, () => HandleDanmaku(new DanmakuMessage { Text = sampleText, UserName = "本地测试", Uid = 1, IsLocalTest = true }), sampleText))
        {
            form.ShowDialog(_hud);
        }
    }

    private LiveStatusSnapshot BuildLiveSnapshot()
    {
        var client = _danmaku;

        return new LiveStatusSnapshot
        {
            RoomId = client != null && client.RoomId > 0 ? client.RoomId : _settings.LiveRoomId,
            LiveStatus = client != null ? client.LiveStatus : -1,
            Connected = client != null && client.IsConnected,
            Running = client != null && client.IsRunning,
            MessageCount = client != null ? client.MessageCount : 0,
            LastMessageUtc = client != null ? client.LastMessageUtc : DateTime.MinValue,
            LastPacketUtc = client != null ? client.LastPacketUtc : DateTime.MinValue,
            PacketCount = client != null ? client.PacketCount : 0,
            LastError = client != null ? client.LastError : "",
            LastRequestResult = _lastRequestResult,
            RecentVersion = _recentDanmakuVersion,
            Recent = new List<string>(_recentDanmaku)
        };
    }

    private void OnLiveConnectionChanged(bool connected)
    {
        if (_danmaku == null) return;
        // 断连/自动重连期间保留投票与歌曲 key：换歌仍由 PushOwnState 的 key 变化清零，避免恢复窗口静默丢票

        if (connected)
        {
            if (_danmaku.LiveStatus == 0)
            {
                _currentLiveSessionId = "";
                _currentLiveStartUtc = null;
                // 连接是用户主动点的，这种情况值得弹一次气泡（平时点歌流程仍然静默）
                _tray.ShowBalloonTip(6000, "直播间未开播",
                    "直播间 " + _danmaku.RoomId + " 现在没有开播，B 站不会推送弹幕，点歌不会有反应。\n" +
                    "开播后在「直播间状态」里点「重新连接」。",
                    ToolTipIcon.Warning);
                UpdateLiveStatus("直播间 " + _danmaku.RoomId + " 未开播（收不到弹幕）");
            }
            else
            {
                EnsureLiveSessionStarted();
                LiveNotify("Music Toppin",
                    "弹幕已连接：直播间 " + _danmaku.RoomId + "\n观众发「点歌 BV…」即可入队。", ToolTipIcon.Info);
            }
        }

        UpdateQueueMenu();
    }

    /// <summary>更新一行状态（连接中/重连/断开这类瞬时文案）。</summary>
    private void UpdateLiveStatus(string status)
    {
        // 仅正在直播（LiveStatus==1）时保留场次；未开播(0)、轮播(2)等一律结束当前场次，WS 断线但 LiveStatus==1 重连不清
        if (_danmaku == null || _danmaku.LiveStatus != 1)
        {
            _currentLiveSessionId = "";
            _currentLiveStartUtc = null;
        }
        if (_liveStatus == null) return;
        _liveStatus.Text = status;
        UpdateTrayText();
    }

    /// <summary>按当前连接/队列状态重算那一行。</summary>
    private void RefreshLiveStatus()
    {
        if (_danmaku == null || _danmaku.LiveStatus != 1)
        {
            _currentLiveSessionId = "";
            _currentLiveStartUtc = null;
        }
        if (_liveStatus == null) return;

        if (_danmaku != null && _danmaku.IsConnected)
        {
            if (_danmaku.LiveStatus == 1) EnsureLiveSessionStarted();
            var live = _danmaku.LiveStatus == 0 ? "（未开播）" : "";
            _liveStatus.Text = "直播间 " + _danmaku.RoomId + live +
                               " · 弹幕 " + _danmaku.MessageCount + " 条 · 队列 " + _queue.Count + " 首";
        }
        else
        {
            _liveStatus.Text = "未连接直播间";
        }

        UpdateTrayText();
    }

    private void UpdateTrayText()
    {
        if (_exiting || _tray == null) return;

        var text = "Music Toppin";
        if (_danmaku != null && _danmaku.IsConnected) text += " · 直播间 " + _danmaku.RoomId;
        if (_queue.Count > 0) text += " · 点歌 " + _queue.Count;

        _tray.Text = text.Length > 63 ? text.Substring(0, 63) : text;
    }

    private void OnDanmakuGift(DanmakuGift gift)
    {
        if (_exiting || gift == null) return;
        // 仅付费礼物 / 上舰记入送礼插队资格（免费银瓜子礼物、price<=0 或缺少价格信息的包不算）
        if (_settings.GiftPriorityEnabled && gift.IsPaidGift)
            _giftPriority.RecordGift(gift.Uid, gift.UserName);

        var text = gift.Kind == "up"
            ? (string.IsNullOrEmpty(gift.UserName) ? "有人上舰" : gift.UserName + " 上舰")
            : ((string.IsNullOrEmpty(gift.UserName) ? "" : gift.UserName + " 送出 ") +
               (string.IsNullOrEmpty(gift.GiftName) ? "礼物" : gift.GiftName) +
               (gift.Count > 1 ? " ×" + gift.Count : ""));
        TriggerPetEvent(gift.Kind, text);
    }

    private void OnDanmakuFollow(DanmakuFollow follow)
    {
        if (_exiting || follow == null) return;
        var text = string.IsNullOrEmpty(follow.UserName) ? "有人关注" : follow.UserName + " 关注";
        TriggerPetEvent("follow", text);
    }

    private void OnDanmakuSuperChat(DanmakuSuperChat sc)
    {
        if (_exiting || sc == null) return;
        _ui.Post(_ => HandleSuperChat(sc), null);
    }

    private void HandleSuperChat(DanmakuSuperChat sc)
    {
        if (sc == null) return;

        if (sc.Deleted)
        {
            var ids = new HashSet<long>(sc.DeletedIds);
            var removed = _superChats.RemoveAll(x => x != null && x.RemoteId != 0 && ids.Contains(x.RemoteId));

            // 撤回 SC：同时撤掉由它产生的待播歌曲；如果已经在播，只清置顶标记，不强停
            var removedQueue = 0;
            for (var i = _queue.Items.Count - 1; i >= 0; i--)
            {
                var queued = _queue.Items[i];
                if (queued != null && queued.SourceSuperChatId != 0 && ids.Contains(queued.SourceSuperChatId) &&
                    _queue.Remove(queued.Id))
                {
                    removedQueue++;
                }
            }
            if (_queue.Current != null && _queue.Current.SourceSuperChatId != 0 &&
                ids.Contains(_queue.Current.SourceSuperChatId))
            {
                _queue.Current.Pinned = false;
            }

            if (removed > 0 || removedQueue > 0)
            {
                Logger.Write("superchat delete: display=" + removed + " queue=" + removedQueue);
                UpdateQueueMenu();
                RefreshOverlaySnapshot();
            }
            return;
        }

        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var seconds = sc.DurationSeconds > 0 ? sc.DurationSeconds : SuperChatPolicy.DurationSeconds(sc.Price);
        var item = new OverlaySuperChat
        {
            Id = ++_superChatLocalId,
            RemoteId = sc.Id,
            User = sc.UserName ?? "",
            Text = sc.Text ?? "",
            Price = sc.Price,
            Color = SuperChatPolicy.NormalizeColor(sc.BackgroundColor),
            StartMs = now,
            UntilMs = now + Math.Max(10, seconds) * 1000L
        };

        _superChats.RemoveAll(x => x == null || x.UntilMs < now - 120000);
        _superChats.Add(item);

        // 超出上限时优先淘汰最早结束的短 SC，且绝不淘汰刚收到的这一条
        while (_superChats.Count > 12)
        {
            var soonest = -1;
            var best = long.MaxValue;
            for (var i = 0; i < _superChats.Count; i++)
            {
                if (ReferenceEquals(_superChats[i], item)) continue;
                if (_superChats[i].UntilMs < best)
                {
                    best = _superChats[i].UntilMs;
                    soonest = i;
                }
            }
            if (soonest < 0) break;
            _superChats.RemoveAt(soonest);
        }

        AddRecentDanmaku("SC ¥" + item.Price + " " + item.User + "：" + item.Text);
        if (_settings.SuperChatRequest) TrySuperChatRequest(sc, item);
        RefreshOverlaySnapshot();
    }

    private void TrySuperChatRequest(DanmakuSuperChat sc, OverlaySuperChat item)
    {
        SongRequest request;
        bool pin;
        var scCmdCfg = SongRequestParser.ActiveCommands ?? RequestCommandConfig.Default;
        if (!SuperChatPolicy.TryParseRequest(sc.Text, sc.UserName, sc.Uid, out request, out pin, scCmdCfg))
        {
            // 输入里出现了任一当前口令但格式不合法时给提示（自定义口令失败不再静默吞掉）
            var hasCmdHint = !string.IsNullOrEmpty(sc.Text) &&
                scCmdCfg.GetActiveTriggers().Any(t => sc.Text.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0);
            if (hasCmdHint || (!string.IsNullOrEmpty(sc.Text) && (sc.Text.Contains("点歌") || sc.Text.Contains("點歌"))))
            {
                var prim = scCmdCfg.EffectivePrimaryLabel();
                ShowOverlayToast("付费留言点歌格式没认出来（发「" + prim + " 歌名」，自动插队）");
            }
            return;
        }

        if (_outroMode)
        {
            _lastRequestResult = "下播感谢模式中，已停止接收新点歌（" + sc.UserName + "）";
            ShowOverlayToast("即将下播，已停止接收新点歌");
            return;
        }

        if (request.IsVideo && !_settings.VideoRequestEnabled)
        {
            ShowOverlayToast("付费留言点了视频，但视频点播已关闭");
            return;
        }

        // 黑名单一票否决（默认对 SC 生效，可在菜单关闭）
        if (_settings.BlacklistEnabled && _settings.BlacklistApplyToSuperChat)
        {
            var blHit = _blacklist.MatchRequest(request);
            if (blHit != null)
            {
                var reason = SongBlacklist.FormatRejectMessage(blHit);
                ++_requestResultEpoch;
                _lastRequestResult = "付费留言点歌未加入：" + reason + "（" + sc.UserName + "）";
                Logger.Write("superchat request blacklisted: " + sc.UserName + " | " + request.Query + " | " + blHit.Key);
                ShowOverlayToast("付费留言点歌未加入：" + reason);
                return;
            }
        }

        // 付费留言跳过普通权限/冷却/去重与每人上限；队列满时允许少量溢出，避免付费已扣款却被配额拒绝
        var result = _queue.Enqueue(request, ignoreLimits: true, allowOverflow: true, ignoreRequesterLimit: true);
        if (!result.Accepted)
        {
            _lastRequestResult = "付费留言点歌未加入：" + result.Message + "（" + sc.UserName + "）";
            Logger.Write("superchat request rejected: " + sc.UserName + " uid=" + sc.Uid + " | " + result.Message);
            ShowOverlayToast("付费留言点歌未加入：" + result.Message);
            return;
        }

        result.Item.SourceSuperChatId = sc.Id;
        RecordEnqueuedRequestHistory(result.Item);
        // 所有 SC 点歌自动进入 SC 插队层（同级 FIFO）；只有原文显式含「置顶」才保留 📌 置顶标记
        var priorityPos = _queue.InsertByPriority(result.Item.Id, QueueItem.PrioritySuperChat, pinned: pin);

        item.Pinned = pin;
        item.PriorityTier = QueueItem.PrioritySuperChat;
        item.Song = result.Item.DisplayName;
        var position = priorityPos > 0 ? priorityPos : result.Position;
        var message = pin && position == 1
            ? "付费留言已置顶点歌：" + item.Song
            : "付费留言已插队（第 " + position + " 位）：" + item.Song;

        _lastRequestResult = message;
        Logger.Write("superchat request: " + sc.UserName + " -> " + request.SourceLabel + " " + request.Query +
                     " (sc-priority #" + position + ")");
        ShowOverlayToast(message);
        LiveNotify("付费留言点歌", message, ToolTipIcon.Info);
        TriggerPetEvent("request", sc.UserName + " 付费点歌");
        UpdateQueueMenu();
        StartNextQueuedSong();
        var scPreviewEpoch = ++_requestResultEpoch;
        _ = ResolveQueueDisplayAsync(result.Item, scPreviewEpoch);
    }

    /// <summary>触发一次宠物互动事件（礼物/上舰/击杀/点歌/切歌/投票切歌）。</summary>
    private void TriggerPetEvent(string kind, string text)
    {
        if (_exiting) return;
        _ui.Post(_ =>
        {
            _petEvent = kind;
            _petEventText = text ?? "";
            _petEventId++;
            _petEventAt = DateTime.UtcNow.ToString("o");
            Logger.Write("pet event: " + kind + " | " + _petEventText);
            RefreshOverlaySnapshot();
        }, null);
    }

    private void OnDanmaku(DanmakuMessage message)
    {
        if (_exiting || message == null) return;

        if (_danmakuReceived == 0)
        {
            Logger.Write("danmaku first: " + message.UserName + ": " + message.Text);
        }
        _danmakuReceived++;

        _ui.Post(_ => HandleDanmaku(message), null);
    }

    private void HandleDanmaku(DanmakuMessage message)
    {
        if (message == null) return;

        AddRecentDanmaku(message.UserName + "：" + message.Text);
        _outroDanmaku.Add(new OverlayDanmakuItem
        {
            User = message.UserName ?? "",
            Text = message.Text ?? "",
            Time = DateTime.Now.ToString("HH:mm")
        });
        while (_outroDanmaku.Count > 24) _outroDanmaku.RemoveAt(0);
        if (_outroMode) RefreshOverlaySnapshot();

        if (TryHandleSkipCommand(message))
        {
            RefreshLiveStatus();
            return;
        }

        if (TryHandleRemoveCommand(message))
        {
            RefreshLiveStatus();
            return;
        }

        if (TryHandleSpotifyRequest(message))
        {
            RefreshLiveStatus();
            return;
        }

        HandleDanmakuSongRequest(message);
    }

    /// <summary>点歌解析与入队（不含切歌/撤回/Spotify 等前置弹幕指令处理；手机遥控代点只走这里）。</summary>
    private void HandleDanmakuSongRequest(DanmakuMessage message)
    {
        if (message == null) return;
        SongRequest request;
        if (!SongRequestParser.TryParse(message.Text, message.UserName, message.Uid, out request))
        {
            var text = message.Text ?? "";
            var cmdCfg = SongRequestParser.ActiveCommands ?? RequestCommandConfig.Default;
            var prim = cmdCfg.EffectivePrimaryLabel();
            var looksLikeRequest = text.Contains("点歌") || text.Contains("點歌") ||
                                   cmdCfg.HasCommandPrefix(text) ||
                                   text.StartsWith("qq ", StringComparison.OrdinalIgnoreCase) ||
                                   text.StartsWith("wy ", StringComparison.OrdinalIgnoreCase) ||
                                   text.StartsWith("am ", StringComparison.OrdinalIgnoreCase) ||
                                   text.StartsWith("bv ", StringComparison.OrdinalIgnoreCase);

            if (looksLikeRequest)
            {
                _lastRequestResult = "格式没认出来（请以「" + prim + " 歌名」等口令开头）：" + text;
                Logger.Write("danmaku parse miss: " + message.UserName + ": " + text);

                var hint = text.Length > 24 ? text.Substring(0, 24) + "…" : text;
                ShowOverlayToast("没听懂这条点歌：" + hint + "（格式：" + prim + " + 空格 + 歌名）");
            }
            return;
        }

        // 点歌权限：所有人 / 粉丝团灯牌或舰长 / 仅舰长 / 关闭
        if (!CanUserRequestSong(message)) return;

        if (_outroMode)
        {
            _lastRequestResult = "下播感谢模式中，已停止接收新点歌";
            Logger.Write("song request denied: outro mode | " + message.UserName + ": " + message.Text);
            ShowOverlayToast("即将下播，已停止接收新点歌");
            return;
        }

        if (request.IsVideo && !_settings.VideoRequestEnabled)
        {
            _lastRequestResult = "视频点播已关闭";
            Logger.Write("song request denied: video off | " + message.UserName + ": " + message.Text);
            ShowOverlayToast("主播已关闭视频点播");
            return;
        }

        // 第一道防线：入队前黑名单预检（本地测试默认豁免，可单独开关检验规则）
        if (_settings.BlacklistEnabled && (!message.IsLocalTest || _settings.BlacklistApplyToLocalTest))
        {
            var blHit = _blacklist.MatchRequest(request);
            if (blHit != null)
            {
                var reason = SongBlacklist.FormatRejectMessage(blHit);
                ++_requestResultEpoch;
                _lastRequestResult = "被拒绝（" + reason + "）：" + request.Query;
                Logger.Write("song request blacklisted: " + message.UserName + " -> " + request.Query + " | " + blHit.Key);
                NotifyBlacklistOverlay(reason, message.UserName);
                return;
            }
        }

        var result = _queue.Enqueue(request, ignoreLimits: message.IsLocalTest, ignoreRequesterLimit: message.IsLocalTest);
        if (result.Accepted)
        {
            result.Item.IsLocalTestRequest = message.IsLocalTest;
            RecordEnqueuedRequestHistory(result.Item);
            var giftJump = !message.IsLocalTest && _settings.GiftPriorityEnabled &&
                           _giftPriority.TryConsume(message.Uid, message.UserName);
            var position = result.Position;
            if (giftJump)
            {
                MarkGiftPriorityUsed(result.Item, message);
                var pos = _queue.InsertByPriority(result.Item.Id, QueueItem.PriorityGift, pinned: false);
                if (pos > 0) position = pos;
            }
            _lastRequestResult = (giftJump ? "送礼插队（第 " : "已入队（第 ") + position + " 位）：" + request.SourceLabel + " " + request.Query;
            Logger.Write("song request: " + message.UserName + " -> " + request.SourceLabel + " " + request.Query +
                         (giftJump ? " (gift-priority #" + position + ")" : " (#" + position + ")"));
            var pendingPlatform = result.Item.Platform;
            var pendingText = (giftJump ? "感谢送礼，已插队（第 " : "已加入队列（第 ") + position + " 位）：正在解析歌名…" +
                              (string.IsNullOrWhiteSpace(pendingPlatform) ? "" : "（" + pendingPlatform + "）");
            _lastRequestResult = pendingText;
            ShowOverlayToast(pendingText);
            LiveNotify(giftJump ? "送礼观众插队点歌（第 " + position + " 位）" : "已加入点歌队列（第 " + position + " 位）", pendingText, ToolTipIcon.Info);
            TriggerPetEvent("request", message.UserName + " 点歌");
            UpdateQueueMenu();
            StartNextQueuedSong();
            // 无论是否开启点歌列表都解析一次歌名：成功提示要显示歌曲信息，不能回显弹幕原文
            var danmakuPreviewEpoch = ++_requestResultEpoch;
            _ = ResolveQueueDisplayAsync(result.Item, danmakuPreviewEpoch);
        }
        else
        {
            ++_requestResultEpoch;
            _lastRequestResult = "被拒绝（" + result.Message + "）：" + request.Query;
            Logger.Write("song request rejected: " + result.Message + " | " + message.UserName + ": " + message.Text);
        }

        RefreshLiveStatus();
    }

    private static string DescribeResolveFailure(SongRequest request)
    {
        return SongResolvers.DescribeResolveFailure(
            request,
            Netease.IsUsable,
            Netease.IsLoggedIn,
            Netease.LoginValid,
            QQMusic.IsLoggedIn,
            QQMusic.ClientLoggedIn,
            QQMusic.Available,
            SongResolvers.LocalMode,
            Netease.LastFailureHint);
    }

    private void AddRecentDanmaku(string line)
    {
        _recentDanmaku.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + line);
        while (_recentDanmaku.Count > 12) _recentDanmaku.RemoveAt(0);
        _recentDanmakuVersion++;
    }

    // ---- 弹幕切歌 ----

    /// <summary>点歌权限：所有人 / 粉丝团灯牌或舰长 / 仅舰长 / 关闭。</summary>
    private bool CanUserRequestSong(DanmakuMessage message)
    {
        if (message.IsLocalTest) return true;

        var policy = _settings.RequestPolicy;
        if (policy == DanmakuPermissions.RequestAll) return true;

        var hasThisRoomMedal = message.HasMedal && IsThisRoomMedal(message);
        if (DanmakuPermissions.CanRequest(policy, hasThisRoomMedal, message.IsGuard)) return true;

        var reason = DanmakuPermissions.RequestDeniedMessage(policy);
        if (policy == DanmakuPermissions.RequestFansOrGuard && message.HasMedal && !hasThisRoomMedal)
        {
            reason = "点歌需要本直播间的粉丝团灯牌（你挂的是其他直播间的灯牌）";
        }

        _lastRequestResult = "被拒绝（" + reason + "）：" + message.UserName;
        Logger.Write("song request denied: " + reason + " | " + message.UserName + " uid=" + message.Uid +
                     " medal=" + (message.HasMedal ? message.MedalLevel + "/" + message.MedalName + "@" + message.MedalRoomId : "none") +
                     " guard=" + message.GuardLevel + " admin=" + message.IsAdmin);
        LiveNotify("点歌被拒绝", reason + "：" + message.UserName, ToolTipIcon.Info);

        if ((DateTime.UtcNow - _lastRequestDeniedNoticeUtc).TotalSeconds >= 3)
        {
            _lastRequestDeniedNoticeUtc = DateTime.UtcNow;
            ShowOverlayToast(reason + "：" + message.UserName);
        }

        RefreshLiveStatus();
        return false;
    }

    /// <summary>粉丝牌是不是本直播间的（没有牌子房间号时按兼容处理，不误杀）。</summary>
    private bool IsThisRoomMedal(DanmakuMessage message)
    {
        var room = _danmaku != null ? _danmaku.RoomId : 0;
        var shortId = _danmaku != null ? _danmaku.ShortId : 0;
        if (message.MedalRoomId <= 0 || room <= 0) return true;
        return message.MedalRoomId == room || (shortId > 0 && message.MedalRoomId == shortId);
    }

    /// <summary>
    /// 观众发「切歌」按模式直切或计票；发「切歌 N」移除待播第 N 首。
    /// 严格只认「切歌」（仅 Trim 首尾空白，不去标点、不认换歌/跳过等别名）。返回 true 表示该弹幕已被切歌逻辑消费。
    /// </summary>
    private bool TryHandleSkipCommand(DanmakuMessage message)
    {
        var trimmed = (message.Text ?? "").Trim();
        var policy = _settings.SkipPolicy;

        // 1) 指定编号：切歌 N = 从待播列表移除第 N 首（提前切掉待播，不打断当前播放）
        int targetPosition;
        if (DanmakuPermissions.TryParseSkipToPosition(trimmed, out targetPosition))
        {
            // 移除防刷用独立时间戳（不与直切/投票共享），3 秒内只删一次并给出限流提示，避免静默吞指令后编号前移误删
            if ((DateTime.UtcNow - _lastSkipRemoveUtc).TotalSeconds < 3)
            {
                if ((DateTime.UtcNow - _lastSkipNoticeUtc).TotalSeconds >= 3)
                {
                    _lastSkipNoticeUtc = DateTime.UtcNow;
                    _lastRequestResult = "切歌 " + targetPosition + " 未执行：操作太频繁（3 秒防刷）";
                    ShowOverlayToast("操作太频繁，请稍后再移除");
                }
                Logger.Write("danmaku skip-to: throttled | " + message.UserName + " target=" + targetPosition);
                return true;
            }

            SkipToRemoveKind removeAction;
            var removed = DanmakuPermissions.ExecuteSkipToRemove(_queue, targetPosition, policy,
                message.IsAdmin, message.IsLocalTest, message.Uid, out removeAction);

            if (removeAction == SkipToRemoveKind.Disabled)
            {
                Logger.Write("danmaku skip-to: disabled | " + message.UserName);
                return true;
            }

            if (removeAction != SkipToRemoveKind.Remove || removed == null)
            {
                var denyText = removeAction == SkipToRemoveKind.DenyRange
                    ? (_queue.Count == 0 ? "点歌队列是空的，没有第 " + targetPosition + " 首"
                                         : "点歌队列只有 " + _queue.Count + " 首，没有第 " + targetPosition + " 首")
                    : "只能移除自己点的歌曲；房管可移除任意编号";
                if ((DateTime.UtcNow - _lastSkipNoticeUtc).TotalSeconds >= 3)
                {
                    _lastSkipNoticeUtc = DateTime.UtcNow;
                    _lastRequestResult = "切歌 " + targetPosition + " 被拒绝（" + denyText + "）：" + message.UserName;
                    ShowOverlayToast(denyText);
                }
                Logger.Write("danmaku skip-to denied (" + denyText + ") | " + message.UserName + " target=" + targetPosition);
                return true;
            }

            _lastSkipRemoveUtc = DateTime.UtcNow;
            var removedName = removed.DisplayName;
            _lastRequestResult = "已移除待播第 " + targetPosition + " 首：" + removedName + "（" + message.UserName + "）";
            Logger.Write("danmaku skip-to remove: #" + targetPosition + " " + removedName +
                         " | " + message.UserName + " (uid " + message.Uid + ")");
            ShowOverlayToast("已移除待播第 " + targetPosition + " 首：" + removedName);
            UpdateQueueMenu();
            return true;
        }

        // 2) 严格只认单独「切歌」二字
        if (!DanmakuPermissions.IsPlainSkipCommand(trimmed)) return false;

        // 用「已真正起播」的队列项判断点歌人；正在解析的下一首或默认歌单不算点歌人正在播的歌
        var playingQueueItem = _playingFromQueue && _currentOwnEntry != null && _currentOwnEntry.Started
            ? _currentOwnEntry.QueueItem
            : null;
        var ownerUid = playingQueueItem != null && playingQueueItem.Request != null ? playingQueueItem.Request.RequesterUid : 0;

        var action = DanmakuPermissions.EvaluateSkip(policy, message.IsAdmin, message.IsLocalTest,
            playingQueueItem != null, ownerUid, message.Uid, HasOwnPlayback);

        if (action == SkipActionKind.Disabled)
        {
            Logger.Write("danmaku skip: disabled | " + message.UserName);
            return true;
        }

        if (action == SkipActionKind.Deny)
        {
            var denyReason = DanmakuPermissions.SkipDeniedMessage(policy);
            if ((DateTime.UtcNow - _lastSkipNoticeUtc).TotalSeconds >= 3)
            {
                _lastSkipNoticeUtc = DateTime.UtcNow;
                _lastRequestResult = "切歌被拒绝（" + denyReason + "）：" + message.UserName;
                ShowOverlayToast(denyReason);
                LiveNotify("切歌被拒绝", denyReason + "：" + message.UserName, ToolTipIcon.Info);
            }
            Logger.Write("danmaku skip denied (" + denyReason + ") | " + message.UserName + " uid=" + message.Uid +
                         " admin=" + message.IsAdmin + " owner=" + ownerUid);
            return true;
        }

        // 观众投票开启（仅「仅房管」模式）且本人无直切权限：累计票数，满设定票数切当前歌
        if (action == SkipActionKind.Vote)
        {
            if (TryVoteSkip(message)) return true;
            var voteReason = DanmakuPermissions.SkipDeniedMessage(policy);
            if ((DateTime.UtcNow - _lastSkipNoticeUtc).TotalSeconds >= 3)
            {
                _lastSkipNoticeUtc = DateTime.UtcNow;
                _lastRequestResult = "投票切歌未执行（" + voteReason + "）：" + message.UserName;
                ShowOverlayToast(voteReason);
            }
            Logger.Write("danmaku skip: vote rejected (no voter key) | " + message.UserName);
            return true;
        }

        if (action == SkipActionKind.NeedPlayback)
        {
            if ((DateTime.UtcNow - _lastSkipNoticeUtc).TotalSeconds >= 3)
            {
                _lastSkipNoticeUtc = DateTime.UtcNow;
                _lastRequestResult = "切歌未执行：当前没有在播放的歌曲";
                ShowOverlayToast("当前没有在播放的歌曲");
            }
            Logger.Write("danmaku skip: nothing playing | " + message.UserName);
            return true;
        }

        // Direct：防刷 3 秒，切当前正在播的歌
        if ((DateTime.UtcNow - _lastSkipCommandUtc).TotalSeconds < 3)
        {
            Logger.Write("danmaku skip: throttled | " + message.UserName);
            return true;
        }

        _lastSkipCommandUtc = DateTime.UtcNow;
        _lastRequestResult = "弹幕切歌：" + message.UserName;
        Logger.Write("danmaku skip: " + message.UserName + " (uid " + message.Uid + ")");
        ShowOverlayToast("已切歌：" + message.UserName);
        TriggerPetEvent("skip", message.UserName + " 切歌");
        _ = SkipAsync(previous: false, allowForward: false);
        return true;
    }

    private static readonly Regex RemoveCommandPattern = new Regex(
        @"^(?:撤回|取消|删歌|删除|撤销|remove|del)(?:\s+(.+))?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// 观众撤掉队列里还没播的歌：
    ///   「撤回」= 自己的那首；「撤回 2」= 队列第 2 首；「撤回 起风了」= 按歌名（唯一匹配）。
    /// </summary>
    private bool TryHandleRemoveCommand(DanmakuMessage message)
    {
        var text = (message.Text ?? "").Trim().TrimEnd('。', '!', '！', '~', '～', ' ');
        var match = RemoveCommandPattern.Match(text);
        if (!match.Success) return false;

        var arg = match.Groups[1].Success ? match.Groups[1].Value.Trim() : "";

        if (_settings.RemovePolicy == 2)
        {
            Logger.Write("danmaku remove: disabled | " + message.UserName);
            return true;
        }

        if ((DateTime.UtcNow - _lastRemoveCommandUtc).TotalSeconds < 2)
        {
            Logger.Write("danmaku remove: throttled | " + message.UserName);
            return true;
        }
        _lastRemoveCommandUtc = DateTime.UtcNow;

        QueueItem removed = null;
        string error = null;

        if (arg.Length == 0)
        {
            removed = _queue.RemoveByRequesterUid(message.Uid);
            if (removed == null) error = "队列里没有你点的歌（可用「撤回 序号」删指定的一首）";
        }
        else if (int.TryParse(arg, out var position))
        {
            var target = position >= 1 && position <= _queue.Items.Count ? _queue.Items[position - 1] : null;

            if (target == null)
            {
                error = "队列里没有第 " + position + " 首";
            }
            else if (_settings.RemovePolicy == 1 && !message.IsAdmin && !IsOwnedBy(target, message))
            {
                error = "只能撤回自己的歌（「撤回」不带序号）";
            }
            else
            {
                removed = _queue.RemoveAt(position);
                if (removed == null) error = "队列里没有第 " + position + " 首";
            }
        }
        else
        {
            int matches;
            var target = _queue.FindByKeyword(arg, out matches);

            if (target != null && _settings.RemovePolicy == 1 && !message.IsAdmin && !IsOwnedBy(target, message))
            {
                error = "只能撤回自己的歌（「撤回」不带序号）";
            }
            else if (target != null)
            {
                _queue.Remove(target.Id);
                removed = target;
            }
            else
            {
                error = matches > 1
                    ? "有多首匹配「" + arg + "」，请用「撤回 序号」"
                    : "队列里没找到「" + arg + "」";
            }
        }

        if (removed == null)
        {
            Logger.Write("danmaku remove: " + error + " | " + message.UserName + ": " + text);
            _lastRequestResult = "弹幕撤回失败：" + error;
            ShowOverlayToast(error);
            return true;
        }

        Logger.Write("danmaku remove: " + removed.DisplayName + " by " + message.UserName);
        _lastRequestResult = "弹幕撤回：" + removed.DisplayName + "（" + message.UserName + "）";
        ShowOverlayToast("已移除：" + removed.DisplayName);
        UpdateQueueMenu();
        return true;
    }

    private static bool IsOwnedBy(QueueItem item, DanmakuMessage message)
    {
        return item != null && item.Request != null &&
               item.Request.RequesterUid > 0 &&
               item.Request.RequesterUid == message.Uid;
    }

    private void UpdateQueueMenu()
    {
        SweepGiftPriorityItems();
        if (_liveConsole != null && !_liveConsole.IsDisposed) _liveConsole.ReloadQueue();
        if (_itemQueueNext == null) return;

        var count = _queue.Count;
        _itemQueueNext.Text = count > 0 ? "队列：下一首（还有 " + count + " 首）" : "队列：空";
        _itemQueueNext.Enabled = count > 0;
        _itemQueueClear.Enabled = count > 0;
        if (_itemQueueList != null)
        {
            _itemQueueList.Text = count > 0 ? "点歌队列（" + count + " 首）" : "点歌队列：空";
        }

        // 列表内容在 DropDownOpening 时重建即可，避免每次队列变化都新建控件
        UpdateDefaultPlaylistMenu();
        RefreshLiveStatus();
        RefreshOverlaySnapshot();
    }

    /// <summary>托盘里的队列列表：每次展开时重建，最多列 10 首。</summary>
    private void RebuildQueueList()
    {
        if (_itemQueueList == null) return;

        _itemQueueList.DropDownItems.Clear();

        if (_queue.Count == 0)
        {
            _itemQueueList.DropDownItems.Add(new ToolStripMenuItem("队列是空的（观众发「点歌 歌名」）") { Enabled = false });
        }
        else
        {
            var index = 1;
            foreach (var item in _queue.Items.Take(10))
            {
                var position = index;
                var text = (item.Pinned ? "📌 " : (item.PriorityTier > 0 ? "⚡ " : "")) + position + ". " + item.DisplayName +
                           (string.IsNullOrWhiteSpace(item.Requester) ? "" : "  ·  " + item.Requester);
                var songItem = new ToolStripMenuItem(text);

                songItem.DropDownItems.Add(new ToolStripMenuItem("上移一位", null, (_, _) =>
                {
                    if (_queue.Move(position - 1, position - 2)) UpdateQueueMenu();
                }) { Enabled = position > 1 });

                songItem.DropDownItems.Add(new ToolStripMenuItem("下移一位", null, (_, _) =>
                {
                    if (_queue.Move(position - 1, position)) UpdateQueueMenu();
                }) { Enabled = position < _queue.Count });

                songItem.DropDownItems.Add(new ToolStripMenuItem("移除", null, (_, _) =>
                {
                    if (_queue.RemoveAt(position) != null) UpdateQueueMenu();
                }));

                var pendingRef = item;
                songItem.DropDownItems.Add(new ToolStripMenuItem("加入黑名单", null, (_, _) =>
                {
                    AddQueueItemToBlacklist(pendingRef, removeFromQueue: true);
                }));

                _itemQueueList.DropDownItems.Add(songItem);
                index++;
            }

            if (_queue.Count > 10)
            {
                _itemQueueList.DropDownItems.Add(new ToolStripMenuItem("… 还有 " + (_queue.Count - 10) + " 首") { Enabled = false });
            }
        }

        _itemQueueList.DropDownItems.Add(new ToolStripSeparator());
        _itemQueueList.DropDownItems.Add(new ToolStripMenuItem("管理队列…（拖动排序）", null, (_, _) => ShowQueueManager()));
        _itemQueueList.DropDownItems.Add(_itemQueueNext);
        _itemQueueList.DropDownItems.Add(_itemQueueClear);
    }

    private void ShowQueueManager()
    {
        if (_queueManager != null && !_queueManager.IsDisposed)
        {
            _queueManager.Reload();
            _queueManager.Activate();
            return;
        }
        _queueManager = new QueueManagerForm(_queue, () => UpdateQueueMenu());
        _queueManager.FormClosed += (_, _) => { _queueManager = null; };
        _queueManager.Show();
    }

    private async void StartNextQueuedSong()
    {
        if (HasOwnPlayback) return;
        _forwardOwn.Clear();
        _ringReverseOnce = false;

        var item = _queue.TakeNext();
        if (item == null) return;

        _playingFromQueue = true;
        _playingDefaultPlaylist = false;
        _videoBvid = "";
        StopVideoTimer();
        UpdateQueueMenu();

        var generation = ++_playGeneration;

        ResolvedSong song = null;
        try
        {
            song = await ResolveQueuedSongAsync(item);
        }
        catch (Exception ex)
        {
            Logger.Write("queue resolve: " + ex.Message);
        }

        // 解析期间可能已经被切歌/停止/又开始了新的一首：旧流程必须作废
        if (generation != _playGeneration)
        {
            Logger.Write("queue resolve: stale (generation " + generation + " != " + _playGeneration + "), discard");
            RefundGiftPriorityIfUsed(item);
            return;
        }

        if (song == null)
        {
            RefundGiftPriorityIfUsed(item);
            var label = item.Request != null ? item.Request.SourceLabel : "";
            if (label == "自动" || label == "未知来源") label = "";
            if (string.IsNullOrWhiteSpace(label) && !string.IsNullOrWhiteSpace(item.Platform) && item.Platform != "自动") label = item.Platform;
            var tag = string.IsNullOrWhiteSpace(label) ? "" : (label + " ");
            var query = item.Request != null ? item.Request.Query : item.DisplayName;
            var reason = DescribeResolveFailure(item.Request);

            _lastRequestResult = "已入队但放不了：" + tag + query + "（" + reason + "）";
            Logger.Write("queue skip: " + label + " " + item.DisplayName + " | " + reason);
            LiveNotify("Music Toppin",
                "这首放不了：" + tag + query + "\n" + reason,
                ToolTipIcon.Warning);
            ShowOverlayToast("放不了：" + tag + query);

            _resumeSeekSeconds = 0;
            _queue.ClearCurrent();
            _playingFromQueue = false;
            UpdateQueueMenu();
            ContinuePlayback();
            return;
        }

        item.ApplyResolved(song);
        var resolvedHistoryVideo = item.Request != null && item.Request.IsVideo;
        var resolvedHistoryId = !string.IsNullOrWhiteSpace(song.TrackId)
            ? song.TrackId
            : (resolvedHistoryVideo ? ExtractVideoBvid(item, song) : "");
        UpdateRequestHistoryMetadata(item, song.Title, song.Artist, song.SourceLabel, resolvedHistoryId, resolvedHistoryVideo);

        // 第二道防线（起播前终检）：按真实歌名、歌手、平台 ID 再核对一次黑名单
        if (_settings.BlacklistEnabled && IsQueueItemBlacklisted(item, song))
        {
            var blHit = _blacklist.MatchResolved(song.Title, song.Artist, song.SourceLabel, song.TrackId);
            var reason = SongBlacklist.FormatRejectMessage(blHit);
            HandleBlacklistedQueueItemFeedback(item, reason, "preplay");
            RefundGiftPriorityIfUsed(item);
            _resumeSeekSeconds = 0;
            _queue.ClearCurrent();
            _playingFromQueue = false;
            UpdateQueueMenu();
            ContinuePlayback();
            return;
        }

        // 单曲时长上限起播前终检（默认歌单不走队列；SC / 本地测试与遥控按开关控制，整首不播不追溯在播）
        if (IsQueueItemDurationBlocked(item, song.Duration))
        {
            HandleDurationRejectedQueueItem(item, song.Duration, "preplay");
            RefundGiftPriorityIfUsed(item);
            _resumeSeekSeconds = 0;
            _queue.ReleaseRejectedItem(item);
            _playingFromQueue = false;
            UpdateQueueMenu();
            ContinuePlayback();
            return;
        }
        // 热更新一次性时长豁免在终检通过后立即消费（视频跟随与普通 PlayAsync 共用，后续历史重播恢复正常口径）
        item.SkipDurationCheck = false;

        // 本地文件起播前再确认文件仍存在，避免播放中途删文件导致卡死
        if (!string.IsNullOrEmpty(song.LocalPath) && !File.Exists(song.LocalPath))
        {
            _lastRequestResult = "本地文件不存在，已跳过：" + song.Title;
            Logger.Write("queue skip missing local: " + song.LocalPath);
            ShowOverlayToast("本地文件已移动或删除，跳过：" + song.Title);
            RefundGiftPriorityIfUsed(item);
            _resumeSeekSeconds = 0;
            _queue.ClearCurrent();
            _playingFromQueue = false;
            UpdateQueueMenu();
            ContinuePlayback();
            return;
        }

        // 起播前最后确认一次点歌人是否还在直播间：排队期间临时离开、起播前回来了则正常播放不跳过
        if (ShouldSkipForAwayRequester(item))
        {
            _lastRequestResult = "点歌人不在直播间，已跳过：" + item.Requester + " · " + item.DisplayName;
            Logger.Write("queue skip away: " + item.Requester + " (uid=" + (item.Request != null ? item.Request.RequesterUid : 0) +
                         ") | " + item.DisplayName);
            ShowOverlayToast("点歌人不在直播间，跳过：" + item.DisplayName);
            LiveNotify("点歌人不在直播间，跳过", item.Requester + "：" + item.DisplayName, ToolTipIcon.Info);
            RefundGiftPriorityIfUsed(item);
            _resumeSeekSeconds = 0;
            _queue.ClearCurrent();
            _playingFromQueue = false;
            UpdateQueueMenu();
            ContinuePlayback();
            return;
        }

        // 视频点播：叠加层 /video 小窗里同步播放
        _videoBvid = item.Request != null && item.Request.IsVideo ? ExtractVideoBvid(item, song) : "";

        var videoClientActive = !string.IsNullOrEmpty(_videoBvid) && HasActiveVideoClientNow();
        if (!string.IsNullOrEmpty(_videoBvid))
        {
            if (videoClientActive) VideoCache.Prefetch(_videoBvid);
            else Logger.Write("video cache: skip prefetch (no active /video source), audio-only");
        }

        _activeSong = song;
        _currentOwnEntry = new OwnHistoryEntry
        {
            Kind = OwnKind.Queue,
            Song = song,
            QueueItem = item,
            Bvid = _videoBvid
        };

        _videoFollowEffective = (!string.IsNullOrEmpty(_videoBvid) && _settings.VideoAudio == 1 && videoClientActive);
        if (!string.IsNullOrEmpty(_videoBvid)) RefreshOverlaySnapshot();
        if (_videoFollowEffective)
        {
            _resumeSeekSeconds = 0;
            if (_currentOwnEntry != null) _currentOwnEntry.Started = true;
            ConfirmGiftPriorityItem(item);
            _ownPlayedCount++;
            StartVideoPlayback(song);
            RecordStatsLogEntry(song, item.Requester, item.Request != null ? item.Request.RequesterUid : 0, resolvedHistoryVideo, resolvedHistoryId);
            return;
        }
        if (_videoBvid.Length > 0 && _settings.VideoAudio == 1)
        {
            Logger.Write("video audio: follow requested but no active /video client, fallback to app player audio");
        }

        try
        {
            var pl = EnsurePlayer();
            pl.Volume = EffectiveVolumePercentFor(song, _videoBvid) / 100f;
            await pl.PlayAsync(song);
            if (generation != _playGeneration) return;
            await ApplyResumeSeekAsync(song);
            if (_currentOwnEntry != null) _currentOwnEntry.Started = true;
            ConfirmGiftPriorityItem(item);
            _ownPlayedCount++;
            RecordStatsLogEntry(song, item.Requester, item.Request != null ? item.Request.RequesterUid : 0, resolvedHistoryVideo, resolvedHistoryId);
            PushOwnState(song, new PlaybackState { Playing = true, Duration = song.Duration });
            Logger.Write("queue play: " + song.Title + (string.IsNullOrEmpty(song.Artist) ? "" : " - " + song.Artist));
            LiveNotify("正在播放点歌",
                item.Requester + "：" + song.Title + (string.IsNullOrEmpty(song.Artist) ? "" : " - " + song.Artist),
                ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            _resumeSeekSeconds = 0;
            RefundGiftPriorityIfUsed(item);
            Logger.Write("queue play failed: " + ex.Message);
            _lastRequestResult = "播放失败：" + song.Title + "（" + ex.Message + "）";
            LiveNotify("Music Toppin", ex.Message, ToolTipIcon.Warning);

            StopOwnPlayback(keepDisplayed: true);
            ContinuePlayback();
        }
    }

    /// <summary>点歌人是否被判定为不在直播间。未连接弹幕/未开播/未观测到点歌人时不跳过，避免误判。</summary>
    private bool ShouldSkipForAwayRequester(QueueItem item)
    {
        if (item == null || item.Request == null) return false;
        var client = _danmaku;
        return AwaySkipPolicy.ShouldSkip(_settings.SkipWhenRequesterAway,
            client != null && client.IsConnected, client != null ? client.LiveStatus : -1,
            item.Request.RequesterUid, item.Request.Requester, _viewerPresence,
            DateTime.UtcNow, _settings.RequesterAwayMinutes);
    }

    private static string ExtractVideoBvid(QueueItem item, ResolvedSong song)
    {
        string bvid;

        var pageUrl = song != null ? song.PageUrl : null;
        if (!string.IsNullOrEmpty(pageUrl) && Bilibili.TryExtractBvid(pageUrl, out bvid)) return bvid;

        var query = item != null && item.Request != null ? item.Request.Query : null;
        if (!string.IsNullOrEmpty(query) && Bilibili.TryExtractBvid(query, out bvid)) return bvid;

        return "";
    }

    /// <summary>入队后只搜元信息，更新列表并用「歌名 - 歌手（平台）」弹成功提示，不回显原始弹幕。</summary>
    private async Task ResolveQueueDisplayAsync(QueueItem item, int epochAtEnqueue = 0)
    {
        if (item == null) return;

        string previewTitle = null, previewArtist = null, previewLabel = null, previewId = "";
        var previewDuration = TimeSpan.Zero;
        var previewHasLocalPath = false;
        if (!item.Resolved)
        {
            try
            {
                var preview = await Task.Run(() => SongResolvers.Preview(item.Request));
                if (preview != null)
                {
                    previewTitle = preview.Title;
                    previewArtist = preview.Artist;
                    previewLabel = preview.SourceLabel;
                    previewId = preview.TrackId ?? "";
                    previewDuration = preview.Duration;
                    previewHasLocalPath = !string.IsNullOrEmpty(preview.LocalPath);
                }
            }
            catch (Exception ex)
            {
                Logger.Write("queue preview: " + ex.Message);
            }
        }

        _ui.Post(_ =>
        {
            // 与正式解析同在 UI 线程执行：迟到的预览绝不能覆盖已正式解析/正在播放的 QueueItem 元数据
            var previewApplied = item.ApplyPreview(previewTitle, previewArtist, previewLabel, previewId);
            if (previewApplied)
                UpdateRequestHistoryMetadata(item, previewTitle, previewArtist, previewLabel, previewId, item.Request != null && item.Request.IsVideo);

            // 第二道防线（预览阶段剔除）：仅对网易云数字 IsId（Preview 与 Resolve 指向同一唯一歌曲 ID，无多候选误删风险）提前剔除；
            // 普通关键词多候选（预览取候选1而正式解析会跳过无版权候选取候选2）不在这里不可逆删除，统一交给起播前终检精准拦截（绝不出声）。
            if (previewApplied && !item.Resolved && _settings.BlacklistEnabled &&
                item.Request != null && item.Request.IsId && item.Request.Source != SongSource.QQ &&
                !item.SkipBlacklistCheck && !ReferenceEquals(_queue.Current, item) && IsQueueItemBlacklisted(item, null))
            {
                var blHit = _blacklist.MatchResolved(item.Title, item.Artist, item.Platform, item.TrackId);
                var reason = SongBlacklist.FormatRejectMessage(blHit);
                var pos = FindPendingPosition(item);
                if (pos > 0)
                {
                    _queue.RemoveAt(pos);
                    RefundGiftPriorityIfUsed(item);
                    HandleBlacklistedQueueItemFeedback(item, reason, "preview-id");
                    UpdateQueueMenu();
                    return;
                }
            }

            // 预览阶段提前拦截精确匹配的时长超限（网易云精确 ID / BV 轻量预览 / 确定性本地匹配；普通关键词与在线优先回退本地留给起播前终检）
            if (!item.Resolved && item.Request != null &&
                SongDurationLimit.ShouldPreviewRemoveForDuration(
                    item.Request.IsId, item.Request.IsVideo,
                    item.Request.Source == SongSource.Local,
                    item.Request.Source == SongSource.Auto,
                    SongResolvers.LocalMode,
                    previewHasLocalPath) &&
                previewDuration > TimeSpan.Zero && !ReferenceEquals(_queue.Current, item) &&
                IsQueueItemDurationBlocked(item, previewDuration))
            {
                var pos = FindPendingPosition(item);
                if (pos > 0)
                {
                    if (!string.IsNullOrWhiteSpace(previewTitle)) item.Title = previewTitle;
                    _queue.ReleaseRejectedItem(item);
                    RefundGiftPriorityIfUsed(item);
                    HandleDurationRejectedQueueItem(item, previewDuration, "preview");
                    if (_queueManager != null && !_queueManager.IsDisposed) _queueManager.Reload();
                    return;
                }
            }

            // 解析出正式歌名后回写 SC 横幅上的「已点歌」
            if (item.SourceSuperChatId != 0)
            {
                foreach (var sc in _superChats)
                {
                    if (sc != null && sc.RemoteId == item.SourceSuperChatId) sc.Song = item.DisplayName;
                }
            }

            // 预览回填歌名/平台后，待播列表（直播点歌台/队列管理）也要即时显示真实歌名而不是原始查询串
            if (previewApplied)
            {
                UpdateQueueMenu();
                if (_queueManager != null && !_queueManager.IsDisposed) _queueManager.Reload();
            }
            else
            {
                RefreshOverlaySnapshot();
            }
            if (item.Resolved) return;
            // 若预览期间用户已经产生了新的点歌/拒绝结果（如黑名单拒绝），迟到的预览只更新列表歌名，不覆盖「最近点歌结果」也不弹过期成功提示
            if (epochAtEnqueue != 0 && epochAtEnqueue != _requestResultEpoch) return;
            var name = string.IsNullOrWhiteSpace(item.DisplayName) ? (item.Request != null ? item.Request.Query : "") : item.DisplayName;
            var platform = item.Platform;
            var text = "已加入队列：" + name + (string.IsNullOrWhiteSpace(platform) ? "" : "（" + platform + "）");
            _lastRequestResult = text;
            ShowOverlayToast(text);
        }, null);
    }

    private bool IsQueueItemDurationBlocked(QueueItem item, TimeSpan duration)
    {
        if (item == null) return false;
        return SongDurationLimit.ShouldBlockQueueItem(
            _settings.MaxSongDurationMinutes,
            item.SkipDurationCheck,
            isDefaultPlaylist: false,
            isSuperChat: item.SourceSuperChatId != 0,
            isLocalTest: item.IsLocalTestRequest,
            applyToSuperChat: _settings.MaxDurationApplyToSuperChat,
            applyToLocalTest: _settings.MaxDurationApplyToLocalTest,
            duration: duration);
    }

    private void HandleDurationRejectedQueueItem(QueueItem item, TimeSpan duration, string sourceTag)
    {
        var title = item != null && !string.IsNullOrWhiteSpace(item.Title)
            ? item.Title
            : (item != null ? item.DisplayName : "");
        var msg = SongDurationLimit.FormatRejectMessage(title, duration, _settings.MaxSongDurationMinutes);

        if (item != null && item.SourceSuperChatId != 0)
        {
            foreach (var sc in _superChats)
            {
                if (sc != null && sc.RemoteId == item.SourceSuperChatId)
                {
                    sc.Pinned = false;
                    sc.Song = "";
                }
            }
        }

        ++_requestResultEpoch;
        _lastRequestResult = msg;
        Logger.Write("duration reject " + sourceTag + ": " + msg);
        ShowOverlayToast(msg);
        RefreshOverlaySnapshot();
        UpdateQueueMenu();
    }

    private bool ShouldBlockHistoryDuration(OwnHistoryEntry entry, TimeSpan duration, out string msg)
    {
        msg = "";
        if (entry == null || entry.Song == null) return false;
        var qi = entry.QueueItem;
        if (qi != null && qi.SkipDurationCheck) return false;
        var isDefault = entry.Kind == OwnKind.DefaultPlaylist;
        var isSc = qi != null && qi.SourceSuperChatId != 0;
        var isLocalTest = qi != null ? qi.IsLocalTestRequest : entry.Kind == OwnKind.Bilibili;
        if (!SongDurationLimit.ShouldEnforce(
                _settings.MaxSongDurationMinutes,
                isDefault,
                isSc,
                isLocalTest,
                _settings.MaxDurationApplyToSuperChat,
                _settings.MaxDurationApplyToLocalTest))
        {
            return false;
        }
        if (!SongDurationLimit.IsExceeded(duration, _settings.MaxSongDurationMinutes)) return false;
        msg = SongDurationLimit.FormatRejectMessage(entry.Song.Title, duration, _settings.MaxSongDurationMinutes);
        return true;
    }

    private void NotifyManualDurationBlocked(string msg)
    {
        NotifyManualActionNotice(msg);
    }

    private void NotifyManualActionNotice(string msg)
    {
        if (string.IsNullOrWhiteSpace(msg)) return;
        ++_requestResultEpoch;
        _lastRequestResult = msg;
        Logger.Write("manual/history notice: " + msg);
        ShowOverlayToast(msg);
        ShowToast(msg, 3800, true);
    }

    private async Task<ResolvedSong> ResolveQueuedSongAsync(QueueItem item)
    {
        if (item == null || item.Request == null) return null;

        var request = item.Request;
        var song = await Task.Run(() => SongResolvers.Resolve(request));
        if (song != null)
        {
            Logger.Write("resolved: " + song.SourceLabel + " " + request.Query + " -> " + song.Title);
        }
        return song;
    }

    private void ClearQueue()
    {
        _queue.Clear();
        _forwardOwn.Clear();
        UpdateQueueMenu();
        ShowToast("点歌队列已清空", 1800);
    }

    private OverlayState BuildOverlayState()
    {
        // HTTP 线程只读快照：不要在非 UI 线程读 _latest / _hud.Visible
        return _overlaySnapshot ?? new OverlayState();
    }

    private (double x, double y) ResolveHudNormalizedPosition()
    {
        Rectangle rect;
        if (_hud != null && _hud.Width > 0 && _hud.Height > 0)
        {
            // 离屏采集期间优先用进入离屏前备份的真实逻辑位置，避免跟随屏幕外坐标或旧 _settings.X/Y 漂移
            var loc = _hud.LogicalLocation;
            rect = new Rectangle(loc.X, loc.Y, _hud.Width, _hud.Height);
        }
        else
        {
            var w = _hud != null && _hud.Width > 0 ? _hud.Width : (int)HudRenderer.DesignWidth;
            var h = _hud != null && _hud.Height > 0 ? _hud.Height : 180;
            var x = _settings.X;
            var y = _settings.Y;
            rect = new Rectangle(x, y, w, h);
            // (-1,-1) 表示从未保存坐标，按初始默认右上回退；其它不在屏坐标同样回退（不影响副屏合法负坐标）
            if ((x == -1 && y == -1) || !IsOnScreen(rect))
            {
                var primary = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.WorkingArea : new Rectangle(0, 0, 1920, 1080);
                rect = new Rectangle(primary.Right - w - 24, primary.Top + 110, w, h);
            }
            rect = ClampToWorkArea(rect);
        }

        var screen = Screen.FromRectangle(rect);
        var area = screen != null ? screen.WorkingArea : new Rectangle(0, 0, 1920, 1080);
        double nx, ny;
        HudStyleInfo.ComputeNormalizedPosition(rect.Left, rect.Top, rect.Width, rect.Height,
            area.Left, area.Top, area.Width, area.Height, out nx, out ny);
        return (nx, ny);
    }
    /// <summary>在 UI 线程生成不可变快照，供叠加层 HTTP 线程读取。</summary>
    private void RefreshOverlaySnapshot()
    {
        var np = _latest;
        var theme = HudRenderer.Theme;
        var hudPos = ResolveHudNormalizedPosition();

        _overlaySnapshot = new OverlayState
        {
            Title = np.HasSession ? np.Title : "",
            Artist = np.HasSession ? np.Artist : "",
            CurrentPlatform = _activeSong != null ? (_activeSong.SourceLabel ?? "") :
                (np.HasSession && !HasOwnPlayback ? "外部播放器" : ""),
            Requester = np.HasSession ? (np.Requester ?? "") : "",
            Playing = np.Playing,
            Position = np.Position.TotalSeconds,
            Duration = np.Duration.TotalSeconds,
            HasTimeline = np.HasTimeline && np.Duration > TimeSpan.Zero,
            TimelineEstimated = np.TimelineEstimated,
            PrevTitle = np.PrevTitles != null && np.PrevTitles.Length > 0 ? (np.PrevTitles[0] ?? "") : "",
            PrevArtist = np.PrevArtists != null && np.PrevArtists.Length > 0 ? (np.PrevArtists[0] ?? "") : "",
            Accent = ToHex(theme.Accent),
            TitleColor = ToHex(theme.Title),
            ArtistColor = ToHex(theme.Artist),
            Opacity = Math.Max(0.05f, Math.Min(1f, _settings.CardOpacity / 100f)),
            NextTitle = np.NextTitle ?? "",
            NextArtist = np.NextArtist ?? "",
            QueueCount = np.QueueCount,
            PlayedCount = np.PlayedCount,
            PendingQueueCount = _queue.Count,
            QueueListEnabled = _settings.QueueListEnabled,
            QueueListCorner = _settings.QueueListCorner ?? "tr",
            QueueListScale = _settings.QueueListScale / 100.0,
            QueueList = (_settings.QueueListEnabled || _outroMode) ? BuildQueueListSnapshot() : new System.Collections.Generic.List<OverlayQueueItem>(),
            SuperChatEnabled = _settings.SuperChatEnabled,
            SuperChats = new System.Collections.Generic.List<OverlaySuperChat>(_superChats),
            Toast = DateTime.UtcNow < _toastUntilUtc ? _toastText : "",
            ToastId = _toastId,
            VideoBvid = _videoBvid,
            VideoSound = _videoFollowEffective && !string.IsNullOrEmpty(_videoBvid),
            VideoQuality = Bilibili.ClampVideoQuality(_settings.VideoQuality),
            VideoVolume = VideoVolumePolicy.ResolveOverlayPercent(_settings.VideoVolume, _settings.PlayerVolume,
                _videoFollowEffective && !string.IsNullOrEmpty(_videoBvid)),
            VideoNonce = _videoNonce,
            PetEvent = _petEvent,
            PetEventText = _petEventText,
            PetEventId = _petEventId,
            PetEventAt = _petEventAt,
            Bpm = _beatTracker != null && _settings.BeatSync ? _beatTracker.Bpm : 0,
            BeatEpochMs = _beatTracker != null && _settings.BeatSync ? _beatTracker.BeatEpochMs : 0,
            BeatCount = _beatTracker != null && _settings.BeatSync ? _beatTracker.BeatCount : 0,
            LyricsTheme = _settings.LyricsTheme ?? "siamese",
            LyricsEnabled = _settings.LyricsEnabled,
            CoverNonce = _coverNonce,
            VinylDir = VinylCover.DirectionCode(VinylCover.ResolveBrowserDirection("", VinylCover.ClampSetting(_settings.VinylPeekDirection))),
            LyricFontScale = _settings.LyricFontScale,
            LyricWidth = _settings.LyricWidth,
            LyricRadius = _settings.LyricRadius,
            LyricAnimation = _settings.LyricAnimation,
            Lines = new System.Collections.Generic.List<LyricLine>(LyricsService.Snapshot().Lines),
            RingSize = _settings.OverlayRingSize,
            RingY = _settings.OverlayRingY,
            PetOffset = _settings.OverlayPetOffset,
            Style = _settings.Style,
            OutroMode = _outroMode,
            OutroTitle = OutroPolicy.SanitizeTitle(_settings.OutroTitle),
            OutroMessage = OutroPolicy.SanitizeMessage(_settings.OutroMessage),
            OutroBgNonce = _outroBgNonce,
            OutroBgKind = _outroBgKind,
            OutroStyle = OutroPolicy.ClampOutroStyle(_settings.OutroStyle),
            OutroCurtainClosed = _outroCurtainClosed,
            OutroDanmaku = new System.Collections.Generic.List<OverlayDanmakuItem>(_outroDanmaku),
            HudPosSync = _settings.OverlayHudPosSync && HudStyleInfo.SupportsOverlayPositionSync(_settings.Style),
            HudPosX = hudPos.x,
            HudPosY = hudPos.y,
            Show = np.HasSession && np.Title.Length > 0 && (_hud.Visible || _settings.Overlay)
        };

        RefreshTaskbarLyrics();
    }

    private static string ToHex(Color color)
    {
        return "#" + color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2");
    }

    private void ToggleOverlay()
    {
        SetOverlayEnabled(!_settings.Overlay);
    }

    /// <summary>托盘和上屏向导共用：显式开启/关闭浏览器源叠加层。</summary>
    private void SetOverlayEnabled(bool enabled)
    {
        if (!enabled && _settings.Style == 3)
        {
            // 守望先锋模式只在浏览器源渲染，关掉叠加层等于没有输出
            _itemOverlay.Checked = true;
            _tray.ShowBalloonTip(4000, "Music Toppin",
                "守望先锋模式需要浏览器源：关闭叠加层会没有任何画面输出。\n请先切回其它样式，再关闭叠加层。",
                ToolTipIcon.Warning);
            return;
        }

        if (_settings.Overlay == enabled)
        {
            if (enabled && _overlay == null) StartOverlay(notify: true);
            else if (!enabled && _overlay != null) StopOverlay();
            else if (enabled && _overlay != null)
            {
                try { Clipboard.SetText(_overlay.Url); } catch { }
            }
            _itemOverlay.Checked = enabled;
            return;
        }

        _settings.Overlay = enabled;
        _itemOverlay.Checked = enabled;
        _settings.Save();

        if (enabled) StartOverlay(notify: true);
        else StopOverlay();
    }

    private void StartOverlay(bool notify)
    {
        if (_overlay == null)
        {
            _overlay = new OverlayServer(BuildOverlayState);
            _overlay.CoverProvider = () => _coverBytes;
            _overlay.OutroBgProvider = () => (_outroBgBytes, _outroBgContentType);
            _overlay.OutroBgFileProvider = () => (_outroBgFilePath, _outroBgContentType);
            _overlay.OutroBgVideoError = OnOutroBgVideoError;
        }

        if (!_overlay.Start(_settings.OverlayPort))
        {
            try { _overlay.Dispose(); } catch { }
            _overlay = null;
            _settings.Overlay = false;
            _itemOverlay.Checked = false;
            _settings.Save();
            _tray.ShowBalloonTip(3000, "Music Toppin", "启动叠加层失败：4681-4750 端口都被占用", ToolTipIcon.Warning);
            return;
        }

        if (_settings.OverlayPort != _overlay.Port)
        {
            _settings.OverlayPort = _overlay.Port;
            _settings.Save();
        }

        _itemCopyOverlay.Enabled = true;
        _itemCopyVideo.Enabled = true;
        _itemCopyCompact.Enabled = true;
        _itemCopyOverlay.Text = "复制叠加层地址（端口 " + _overlay.Port + "）";
        RefreshOverlaySnapshot();

        var url = _overlay.Url;
        Logger.Write("overlay url: " + url);
        SyncInteractionTimers();

        // 启动时自动恢复的叠加层不弹气泡、也不覆盖剪贴板；手动开启才复制地址并提示
        if (!notify) return;

        try { Clipboard.SetText(url); } catch { }

        var sizeHint = _settings.Style == 3
            ? "守望先锋模式：全屏源宽 1920 高 1080；紧凑源宽 900 高 320（默认居中偏位宽 900 高 390）"
            : (HudStyleInfo.IsExtended(_settings.Style)
                ? "纯卡片建议宽 480 高 240；需同屏 SC/点歌列表建议宽 1920 高 1080（避免小源遮挡）"
                : "宽 400 高 320");
        var tail = _settings.Style == 3
            ? "守望先锋模式：桌面浮窗已自动隐藏，用这个浏览器源显示即可。"
            : "现在可以关掉桌面浮窗，观众仍能看到。";
        _tray.ShowBalloonTip(6000, "Music Toppin",
            "叠加层地址已复制：" + url + "\n在 OBS 添加「浏览器源」，" + sizeHint + "。\n" +
            "视频点播再加一个浏览器源：" + url + "video（480×270）。\n" + tail,
            ToolTipIcon.Info);
    }

    private void StopOverlay()
    {
        if (_overlay == null) return;
        _overlay.Dispose();
        _overlay = null;
        SyncInteractionTimers();
        _itemCopyOverlay.Enabled = false;
        _itemCopyVideo.Enabled = false;
        _itemCopyCompact.Enabled = false;
        _itemCopyOverlay.Text = "复制叠加层地址";
        Logger.Write("overlay server stopped");
    }

    private void CopyOverlayUrl(string suffix)
    {
        if (_overlay == null) return;

        var url = _overlay.Url + suffix;
        try
        {
            Clipboard.SetText(url);
            if (suffix == "?ow=compact")
                ShowToast("已复制紧凑源地址\n源尺寸 900×320；首次对位可加 &align=1", 3600);
            else
                ShowToast("已复制 OBS 叠加层地址到剪贴板", 2200);
        }
        catch
        {
            ShowToast("复制到剪贴板失败，请重试", 2400, true);
        }
    }

    /// <summary>复制 OBS 叠加层地址；返回 null 表示成功，非 null 为错误提示文案。</summary>
    private string CopyOverlayUrlSilent(string suffix)
    {
        if (_overlay == null) return "请先开启「OBS 叠加层」";
        var url = _overlay.Url + (suffix ?? "");
        try
        {
            Clipboard.SetText(url);
            return null;
        }
        catch
        {
            return "复制失败，请重试";
        }
    }

    private bool IsQuickPanelOpen()
    {
        return _quickPanel != null && !_quickPanel.IsDisposed && _quickPanel.Visible;
    }

    private void CloseQuickPanel()
    {
        var panel = _quickPanel;
        if (panel == null || panel.IsDisposed) return;
        try { panel.Close(); } catch { }
        if (ReferenceEquals(_quickPanel, panel) && panel.IsDisposed) _quickPanel = null;
    }

    private sealed class TrayClickEscapeFilter : IMessageFilter
    {
        private readonly Action _cancel;
        public TrayClickEscapeFilter(Action cancel) { _cancel = cancel; }

        public bool PreFilterMessage(ref Message m)
        {
            const int WM_KEYDOWN_MSG = 0x0100;
            if (m.Msg == WM_KEYDOWN_MSG && (int)m.WParam.ToInt64() == (int)Keys.Escape)
            {
                _cancel(); // 只取消延迟中的托盘单击，不吞 Esc（仍交给当前窗口处理）
            }
            return false;
        }
    }

    private void StartTrayClickTimer()
    {
        StopTrayClickTimer();
        if (_trayClickTimer == null || _exiting) return;
        var delay = SystemInformation.DoubleClickTime;
        if (delay < 200) delay = 200;
        _trayClickTimer.Interval = Math.Min(1200, delay + 40);
        _trayClickFilter = new TrayClickEscapeFilter(StopTrayClickTimer);
        try { Application.AddMessageFilter(_trayClickFilter); }
        catch { _trayClickFilter = null; }
        _trayClickTimer.Start();
    }

    private void StopTrayClickTimer()
    {
        if (_trayClickTimer != null) _trayClickTimer.Stop();
        if (_trayClickFilter != null)
        {
            try { Application.RemoveMessageFilter(_trayClickFilter); } catch { }
            _trayClickFilter = null;
        }
    }

    private void ToggleQuickPanel()
    {
        if (IsQuickPanelOpen()) CloseQuickPanel();
        else ShowQuickPanel();
    }

    private void ShowQuickPanel()
    {
        if (_quickPanel != null && !_quickPanel.IsDisposed)
        {
            _quickPanel.Activate();
            _quickPanel.RefreshState();
            return;
        }

        var ctx = new QuickPanelContext
        {
            GetNowPlaying = () => _latest,
            GetHudVisible = () => _hud != null && _hud.Visible,
            GetLocked = () => _settings.Locked,
            GetOverlay = () => _settings.Overlay && _overlay != null,
            GetTaskbarLyrics = () => _settings.TaskbarLyricsEnabled,
            GetGreen = () => _settings.Green,
            GetStyle = () => _settings.Style,
            GetOpacity = () => _settings.CardOpacity,
            GetVolume = () => _settings.PlayerVolume,
            GetAccentArgb = () => _settings.AccentColor,
            GetLiveConnected = () => _danmaku != null && _danmaku.IsConnected,
            GetLiveSummary = () =>
            {
                if (_danmaku != null && _danmaku.IsConnected)
                    return "房 " + _danmaku.RoomId;
                if (_danmaku != null && _danmaku.IsRunning)
                    return "重连中";
                return _settings.LiveRoomId > 0 ? "未连 " + _settings.LiveRoomId : "点击连接";
            },
            Prev = () => _ = SkipAsync(previous: true),
            Replay = () => RestartOwnPlayback(),
            Next = () => _ = SkipAsync(previous: false),
            PreviewVolume = v => ApplyPlayerVolume(v),
            CommitVolume = v => SetPlayerVolume(Math.Max(0, Math.Min(100, v))),
            ToggleVisible = () => { _hud?.TouchInteraction(); ToggleVisible(); },
            ToggleLock = ToggleLock,
            ToggleOverlay = ToggleOverlay,
            CopyOverlayUrlSilent = () => CopyOverlayUrlSilent(""),
            ToggleTaskbarLyrics = ToggleTaskbarLyrics,
            ToggleGreen = () => { _hud?.TouchInteraction(); ToggleGreen(); },
            SetStyle = s => { _hud?.TouchInteraction(); SetStyle(s); },
            ApplyColorPreset = (accent, title, artist) =>
            {
                _hud?.TouchInteraction();
                _settings.AccentColor = accent;
                _settings.TitleColor = title;
                _settings.ArtistColor = artist;
                _settings.Save();
                ApplyTheme();
                RefreshColorSwatches();
            },
            PreviewOpacity = v => { _hud?.TouchInteraction(); ApplyOpacity(v); },
            CommitOpacity = v => { _hud?.TouchInteraction(); SetOpacity(v); },
            OpenLiveConsole = ShowLiveConsole,
            OpenWizard = ShowWizard,
            OpenFullMenu = ShowMenuAtCursor,
            ConnectOrOpenLive = () =>
            {
                if (_danmaku != null && (_danmaku.IsConnected || _danmaku.IsRunning))
                    ShowLiveConsole();
                else
                    PromptLiveRoom();
            }
        };

        _quickPanel = new QuickControlPanel(ctx);
        _quickPanel.FormClosed += (sender, _) =>
        {
            StopTrayClickTimer();
            var panel = sender as QuickControlPanel;
            _trayClickState.OnPanelClosed(panel != null && panel.ClosedByDeactivate, DateTime.UtcNow);
            if (ReferenceEquals(_quickPanel, sender)) _quickPanel = null;
        };
        _quickPanel.Show();
    }

    private void ShowLiveConsole()
    {
        if (_liveConsole != null && !_liveConsole.IsDisposed)
        {
            _liveConsole.WindowState = FormWindowState.Normal;
            _liveConsole.ReloadQueue();
            _liveConsole.BringToFront();
            _liveConsole.Activate();
            return;
        }

        var ctx = new LiveConsoleContext
        {
            Queue = _queue,
            GetNowPlaying = () => _latest,
            GetLiveSnapshot = BuildLiveSnapshot,
            GetRequestPolicy = () => _settings.RequestPolicy,
            GetSkipPolicy = () => _settings.SkipPolicy,
            OnQueueChanged = UpdateQueueMenu,
            NextSong = () => _ = SkipAsync(previous: false),
            ReplaySong = () => RestartOwnPlayback(),
            StopPlay = () => StopAllPlayback(),
            SubmitLocalRequest = query =>
            {
                var q = (query ?? "").Trim();
                if (q.Length == 0) return "请输入歌名 / wy / qq / BV 号";
                var cmdCfg = SongRequestParser.ActiveCommands ?? RequestCommandConfig.Default;
                SongRequest parsed;
                string text = q;
                // 先按原文试解析：已带当前口令（点歌/DJ/听歌…）或平台前缀时原样送入，避免把别名拼进歌名
                if (!SongRequestParser.TryParse(q, "本地测试", 1, cmdCfg, out parsed))
                {
                    // 裸歌名 / 裸 BV / 裸 b23 输入：补当前生效主触发词（默认点歌）
                    text = cmdCfg.EffectivePrimaryLabel() + " " + q;
                    if (!SongRequestParser.TryParse(text, "本地测试", 1, cmdCfg, out parsed))
                        return "无法解析：请输入歌名、当前口令（" + cmdCfg.EffectivePrimaryLabel() + "）或 wy / qq 前缀";
                }
                if (parsed.IsVideo && !_settings.VideoRequestEnabled) return "视频点播已关闭";
                _lastRequestResult = "";
                HandleDanmaku(new DanmakuMessage { Text = text, UserName = "本地测试", Uid = 1, IsLocalTest = true });
                // Spotify 点歌是异步任务接管，不写同步结果，直接按已提交反馈
                if (TryParseSpotifyQuery(text, out _)) return null;
                var result = _lastRequestResult ?? "";
                if (result.Length == 0) return "未受理（请检查点歌内容）";
                return result.StartsWith("被拒绝", StringComparison.Ordinal) ? result : null;
            },
            ConnectRoom = PromptLiveRoom,
            ReconnectLive = () =>
            {
                // 优先重连当前实际连接/连接中的房间，避免「换房但 remember:false」后回到旧房间
                var current = _danmaku != null ? _danmaku.RoomId : 0;
                var room = current > 0 ? current : _settings.LiveRoomId;
                if (room > 0) ConnectLive(room, remember: false);
                else PromptLiveRoom();
            },
            SetRequestPolicy = SetRequestPolicy,
            SetSkipPolicy = SetSkipPolicy
        };

        _liveConsole = new LiveConsoleForm(ctx);
        _liveConsole.FormClosed += (sender, _) =>
        {
            if (ReferenceEquals(_liveConsole, sender)) _liveConsole = null;
        };
        _liveConsole.Show();
    }

    private bool EditToolbarAllowed()
    {
        return !_exiting && _hud != null && !_hud.IsDisposed &&
               !_settings.Locked && _hud.Visible && !BrowserOnly(_settings.Style) &&
               !_settings.CaptureOffscreen && !_settings.CaptureOccluded &&
               !_hud.IsOffscreen && !_hud.IsOccluded;
    }

    private void SyncEditToolbar()
    {
        if (!EditToolbarAllowed())
        {
            if (_editToolbar != null)
            {
                var old = _editToolbar;
                _editToolbar = null;
                try { old.Close(); old.Dispose(); } catch { }
            }
            return;
        }

        if (_editToolbar == null || _editToolbar.IsDisposed)
        {
            _editToolbar = new HudEditToolbar(
                () => _settings.CardOpacity,
                v =>
                {
                    SetOpacity(v);
                    _editToolbar?.RefreshOpacity();
                },
                CycleStyle,
                () => MoveHudTo("center"),
                ToggleLock,
                () => _hud?.TouchInteraction());
        }

        _editToolbar.RefreshOpacity();
        if (!_editToolbar.Visible) _editToolbar.Show();
        _editToolbar.PositionNear(_hud.Bounds); // Show 后已按 DPI 缩放，使用实际宽高定位
    }

    private void RepositionEditToolbar()
    {
        if (_editToolbar != null && !_editToolbar.IsDisposed && _editToolbar.Visible && EditToolbarAllowed())
        {
            _editToolbar.PositionNear(_hud.Bounds);
        }
    }
    private static readonly string[] SpotifyPrefixes =
    {
        "点歌 spotify ", "点歌 spotify：", "点歌 spotify:", "点歌 sp ", "点歌 sp：", "点歌 sp:",
        "spotify ", "sp "
    };

    private static bool TryParseSpotifyQuery(string text, out string query)
    {
        query = "";
        var value = (text ?? "").Trim();
        foreach (var prefix in SpotifyPrefixes)
        {
            if (!value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            query = value.Substring(prefix.Length).Trim();
            return query.Length > 0;
        }

        // 支持不带 sp 前缀直接「点歌 https://open.spotify.com/track/<id>」或「点歌 spotify:track:<id>」
        var active = SongRequestParser.ActiveCommands ?? RequestCommandConfig.Default;
        var triggers = active.GetActiveTriggers();
        for (var i = 0; i < triggers.Count; i++)
        {
            var trigger = triggers[i];
            if (!value.StartsWith(trigger, StringComparison.OrdinalIgnoreCase)) continue;
            if (value.Length <= trigger.Length) break;
            var rest = value.Substring(trigger.Length).TrimStart(' ', '\t', '\u3000', ':', '：');
            if ((rest.IndexOf("open.spotify.com/", StringComparison.OrdinalIgnoreCase) >= 0 &&
                 rest.IndexOf("/track/", StringComparison.OrdinalIgnoreCase) >= 0) ||
                rest.IndexOf("spotify:track:", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string ignored;
                if (SpotifyClient.TryExtractTrackId(rest, out ignored))
                {
                    query = rest;
                    return true;
                }
            }
            break;
        }
        return false;
    }

    private bool TryHandleSpotifyRequest(DanmakuMessage message)
    {
        string query;
        if (message == null || !TryParseSpotifyQuery(message.Text, out query)) return false;
        if (!CanUserRequestSong(message)) return true;

        if (!message.IsLocalTest)
        {
            var now = DateTime.UtcNow;
            var userKey = message.Uid > 0 ? "u:" + message.Uid : "n:" + (message.UserName ?? "");
            string spotifyTrackId;
            var songKey = SpotifyClient.TryExtractTrackId(query, out spotifyTrackId)
                ? "id:" + spotifyTrackId
                : query.Trim().ToLowerInvariant();
            lock (_spotifyCooldownGate)
            {
                DateTime lastUser;
                if (_spotifyUserLastUtc.TryGetValue(userKey, out lastUser) &&
                    (now - lastUser).TotalSeconds < 30)
                {
                    SpotifyToast("Spotify 点歌冷却中：同一观众 30 秒内只能点一次。");
                    return true;
                }
                DateTime lastSong;
                if (_spotifySongLastUtc.TryGetValue(songKey, out lastSong) &&
                    (now - lastSong).TotalMinutes < 5)
                {
                    SpotifyToast("这首歌刚刚点过，5 分钟内不能重复点。");
                    return true;
                }
                if (_spotifyUserLastUtc.Count > 200) _spotifyUserLastUtc.Clear();
                if (_spotifySongLastUtc.Count > 200) _spotifySongLastUtc.Clear();
                _spotifyUserLastUtc[userKey] = now;
                _spotifySongLastUtc[songKey] = now;
            }
        }

        _ = HandleSpotifyRequestAsync(message, query);
        return true;
    }

    private async Task HandleSpotifyRequestAsync(DanmakuMessage message, string query)
    {
        try
        {
            if (_spotify == null || string.IsNullOrWhiteSpace(_settings.SpotifyClientId))
            {
                Logger.Write("spotify request: not configured");
                SpotifyToast("Spotify 未配置：托盘「Spotify 点歌 → 设置 / 登录」。当前已保留外部播放器歌词显示。");
                return;
            }

            if (!_spotify.HasLogin)
            {
                Logger.Write("spotify request: not logged in");
                SpotifyToast("Spotify 未登录：托盘「Spotify 点歌 → 设置 / 登录」。守望先锋歌词仍会显示外部播放器歌词。");
                return;
            }

            var track = await _spotify.SearchTrackAsync(query);
            if (track.Error.Length > 0)
            {
                SpotifyToast(track.Error + "（网络/账号异常时会保留外部播放器歌词显示）");
                return;
            }

            var error = await _spotify.QueueAsync(track.Uri);
            if (error.Length > 0)
            {
                Logger.Write("spotify queue failed: " + error);
                SpotifyToast(error + "（如非 Premium，守望先锋仍显示外部播放器歌词）");
                return;
            }

            _lastRequestResult = "Spotify 已加入队列：" + track.Name + " - " + track.Artists;
            Logger.Write("spotify request: " + message.UserName + " -> " + track.Name + " - " + track.Artists);
            SpotifyToast("已加入 Spotify 队列：" + track.Name + " - " + track.Artists);
        }
        catch (Exception ex)
        {
            Logger.Write("spotify request: " + ex.Message);
            SpotifyToast("Spotify 点歌失败：" + ex.Message);
        }
    }

    private void SpotifyToast(string text)
    {
        _ui.Post(_ =>
        {
            ShowOverlayToast(text);
            LiveNotify("Spotify 点歌", text, ToolTipIcon.Info);
        }, null);
    }

    private void SaveSpotifySettings(string clientId, string refreshToken)
    {
        _settings.SpotifyClientId = clientId ?? "";
        _settings.SpotifyRefreshToken = refreshToken ?? "";
        _settings.Save();
        if (_spotify != null)
        {
            _spotify.ClientId = _settings.SpotifyClientId;
            _spotify.RefreshToken = _settings.SpotifyRefreshToken;
        }
    }

    private void ShowSpotifySetup()
    {
        if (_spotify == null) return;
        _spotify.ClientId = _settings.SpotifyClientId ?? "";
        _spotify.RefreshToken = _settings.SpotifyRefreshToken ?? "";
        using (var form = new SpotifySetupForm(_spotify, _settings.SpotifyClientId ?? "", SaveSpotifySettings))
            form.ShowDialog(_hud != null && _hud.Visible ? _hud : null);
    }

    private async Task CheckSpotifyStatusAsync()
    {
        if (_spotify == null || !_spotify.HasLogin)
        {
            SpotifyToast("还没有登录 Spotify：托盘「Spotify 点歌 → 设置 / 登录」。");
            return;
        }
        var status = await _spotify.GetStatusAsync();
        if (status.Error.Length > 0) { SpotifyToast("Spotify：" + status.Error); return; }
        SpotifyToast(status.IsPremium
            ? "Spotify：Premium，可以点歌。"
            : "Spotify：" + status.Product + "（非 Premium，只能显示外部歌词，不能控制播放）");
    }

    private void LogoutSpotify()
    {
        if (_spotify != null) _spotify.Logout();
        SaveSpotifySettings(_settings.SpotifyClientId ?? "", "");
        SpotifyToast("已退出 Spotify 登录。");
    }

    private static Rectangle? ParseKillRegion(string text)
    {
        int x, y, w, h;
        if (!KillMatch.TryParseRegion(text, out x, out y, out w, out h)) return null;
        return new Rectangle(x, y, w, h);
    }

    /// <summary>低占用：互动定时器只在守望先锋模式 + 对应开关开启时运行。</summary>
    private void SyncInteractionTimers()
    {
        if (_beatTracker != null)
            _beatTracker.Enabled = _settings.BeatSync && _settings.Overlay && _settings.Style == 3;

        if (_killDetector != null)
        {
            var region = ParseKillRegion(_settings.KillRegion);
            _killDetector.Enabled = _settings.KillInteraction && _settings.Style == 3 &&
                                    region.HasValue && _killDetector.HasTemplate;
        }
    }
    private System.Collections.Generic.List<OverlayQueueItem> BuildQueueListSnapshot()
    {
        var list = new System.Collections.Generic.List<OverlayQueueItem>();
        foreach (var row in QueueListSnapshot.Build(_queue, 8))
        {
            list.Add(new OverlayQueueItem
            {
                Current = row.Current,
                Title = row.Title,
                Requester = row.Requester,
                Platform = row.Platform,
                Pinned = row.Pinned,
                PriorityTier = row.PriorityTier
            });
        }
        return list;
    }

    private void ToggleLyricsEnabled()
    {
        _settings.LyricsEnabled = !_settings.LyricsEnabled;
        _settings.Save();
        if (_itemLyricsEnabled != null) _itemLyricsEnabled.Checked = _settings.LyricsEnabled;
        RefreshOverlaySnapshot();
        _tray.ShowBalloonTip(3000, "Music Toppin",
            _settings.LyricsEnabled ? "浏览器源歌词已开启：除极简样式外都会显示歌词。" : "浏览器源歌词已关闭。",
            ToolTipIcon.Info);
    }

    private bool LyricsWanted
    {
        get { return _outroMode || _settings.Style == 3 || HudStyleInfo.HasBuiltInLyrics(_settings.Style) || _settings.TaskbarLyricsEnabled; }
    }

    private void ShowLyricStyleDialog()
    {
        using (var dialog = new LyricStyleForm(_settings.LyricFontScale, _settings.LyricWidth,
                   _settings.LyricRadius, _settings.LyricAnimation,
                   (font, width, radius, animation) =>
                   {
                       _settings.LyricFontScale = font;
                       _settings.LyricWidth = width;
                       _settings.LyricRadius = radius;
                       _settings.LyricAnimation = animation;
                       RefreshOverlaySnapshot();
                   }))
        {
            dialog.ShowDialog(_hud);
        }
        _settings.Save();
        RefreshOverlaySnapshot();
    }

    private static readonly string[] TaskbarMonitorLabels = { "主屏", "鼠标所在屏", "所有屏幕" };
    private static readonly string[] TaskbarAlignLabels = { "居中", "靠左", "靠右" };
    private static readonly int[] TaskbarWidthValues = { 0, 360, 480, 600, 760 };
    private static readonly string[] TaskbarWidthLabels = { "自动", "360", "480", "600", "760" };
    private static readonly int[] TaskbarOpacityValues = { 100, 90, 80, 70, 50 };
    private static readonly string[] TaskbarOpacityLabels = { "100%", "90%", "80%", "70%", "50%" };

    private void RebuildTaskbarLyricsMenu()
    {
        if (_taskbarLyricsMenu == null) return;
        _taskbarLyricsMenu.DropDownItems.Clear();

        _itemTaskbarLyrics = new ToolStripMenuItem("开启任务栏歌词", null, (_, _) => ToggleTaskbarLyrics())
        {
            Checked = _settings.TaskbarLyricsEnabled
        };
        _taskbarLyricsMenu.DropDownItems.Add(_itemTaskbarLyrics);
        _taskbarLyricsMenu.DropDownItems.Add(new ToolStripSeparator());

        AddTaskbarLyricCheck("点击穿透（不挡任务栏点击）", _settings.TaskbarLyricsClickThrough,
            () => _settings.TaskbarLyricsClickThrough = !_settings.TaskbarLyricsClickThrough);

        AddTaskbarLyricChoice("显示器", TaskbarMonitorLabels,
            _settings.TaskbarLyricsMonitor, value => _settings.TaskbarLyricsMonitor = value);
        AddTaskbarLyricChoice("位置", TaskbarAlignLabels,
            _settings.TaskbarLyricsAlign, value => _settings.TaskbarLyricsAlign = value);
        AddTaskbarLyricChoice("宽度", TaskbarWidthLabels,
            WidthChoiceIndex(_settings.TaskbarLyricsWidth), value =>
                _settings.TaskbarLyricsWidth = TaskbarWidthValues[Math.Max(0, Math.Min(TaskbarWidthValues.Length - 1, value))]);
        AddTaskbarLyricChoice("透明度", TaskbarOpacityLabels,
            OpacityChoiceIndex(_settings.TaskbarLyricsOpacity), value =>
                _settings.TaskbarLyricsOpacity = TaskbarOpacityValues[Math.Max(0, Math.Min(TaskbarOpacityValues.Length - 1, value))]);
    }

    private static int WidthChoiceIndex(int width)
    {
        if (width <= 0) return 0;
        var best = 0;
        for (var i = 1; i < TaskbarWidthValues.Length; i++)
            if (Math.Abs(TaskbarWidthValues[i] - width) < Math.Abs(TaskbarWidthValues[best] - width)) best = i;
        return best;
    }

    private static int OpacityChoiceIndex(int opacity)
    {
        var best = 0;
        for (var i = 1; i < TaskbarOpacityValues.Length; i++)
            if (Math.Abs(TaskbarOpacityValues[i] - opacity) < Math.Abs(TaskbarOpacityValues[best] - opacity)) best = i;
        return best;
    }

    private void AddTaskbarLyricCheck(string text, bool isChecked, Action toggle)
    {
        var item = new ToolStripMenuItem(text, null, (_, _) =>
        {
            toggle();
            _settings.Save();
            RefreshOverlaySnapshot();
        }) { Checked = isChecked };
        _taskbarLyricsMenu.DropDownItems.Add(item);
    }

    private void AddTaskbarLyricChoice(string title, string[] labels, int current, Action<int> setter)
    {
        var sub = new ToolStripMenuItem(title);
        for (var i = 0; i < labels.Length; i++)
        {
            var value = i;
            sub.DropDownItems.Add(new ToolStripMenuItem(labels[i], null, (_, _) =>
            {
                setter(value);
                _settings.Save();
                RefreshOverlaySnapshot();
            }) { Checked = current == value });
        }
        _taskbarLyricsMenu.DropDownItems.Add(sub);
    }

    private void ToggleTaskbarLyrics()
    {
        _settings.TaskbarLyricsEnabled = !_settings.TaskbarLyricsEnabled;
        _settings.Save();
        if (_itemTaskbarLyrics != null) _itemTaskbarLyrics.Checked = _settings.TaskbarLyricsEnabled;

        if (_settings.TaskbarLyricsEnabled)
        {
            EnsureTaskbarLyrics();
            if (HasOwnPlayback && _activeSong != null)
                UpdateLyrics(_activeSong);
            else if (!HasOwnPlayback && _latest.HasSession && !string.IsNullOrWhiteSpace(_latest.Title))
                LyricsService.SetExternalSong(_latest.Title, _latest.Artist);
            RefreshOverlaySnapshot();
        }
        else
        {
            var bar = _taskbarLyrics;
            _taskbarLyrics = null;
            if (bar != null)
            {
                try { bar.Dispose(); } catch { }
            }
            if (_settings.Style != 3) UpdateLyrics(_activeSong);
            RefreshOverlaySnapshot();
        }

        _tray.ShowBalloonTip(2500, "Music Toppin",
            _settings.TaskbarLyricsEnabled
                ? "任务栏歌词已开启（会记住，下次启动继续显示）。"
                : "任务栏歌词已关闭。",
            ToolTipIcon.Info);
    }

    private void EnsureTaskbarLyrics()
    {
        if (_taskbarLyrics != null && !_taskbarLyrics.IsDisposed) return;
        _taskbarLyrics = new TaskbarLyricsHost();
    }

    private void RefreshTaskbarLyrics()
    {
        if (_taskbarLyrics == null || _taskbarLyrics.IsDisposed) return;
        var state = TaskbarLyricsModel.Build(_latest, LyricsService.Snapshot(), _settings.TaskbarLyricsEnabled);
        _taskbarLyrics.Update(state, _settings.TaskbarLyricsEnabled,
            _settings.TaskbarLyricsMonitor, _settings.TaskbarLyricsWidth, _settings.TaskbarLyricsAlign,
            _settings.TaskbarLyricsOpacity, _settings.TaskbarLyricsClickThrough);
    }

    private void ToggleOverlayHudPosSync()
    {
        _settings.OverlayHudPosSync = !_settings.OverlayHudPosSync;
        _settings.Save();
        if (_itemOverlayHudPosSync != null) _itemOverlayHudPosSync.Checked = _settings.OverlayHudPosSync;
        RefreshOverlaySnapshot();
        _tray.ShowBalloonTip(_settings.OverlayHudPosSync ? 7000 : 4500, "Music Toppin",
            _settings.OverlayHudPosSync
                ? "已开启位置同步：横向大画布源（≥1024×600，如 1920×1080 / 1280×720）跟随桌面浮窗位置（守望先锋与小卡片源除外）。\n请保持「显示浮窗」开启并「锁定浮窗」关闭即可拖动定位；单源可在地址后加 ?syncPos=1 或 ?syncPos=0 覆盖。"
                : "位置同步已关闭：浏览器源恢复原有居中/原位布局（单个地址仍可用 ?syncPos=1 单独开启）。",
            ToolTipIcon.Info);
    }

    private void ToggleQueueList()
    {
        _settings.QueueListEnabled = !_settings.QueueListEnabled;
        _settings.Save();
        if (_itemQueueListOverlay != null) _itemQueueListOverlay.Checked = _settings.QueueListEnabled;
        RefreshOverlaySnapshot();
        _tray.ShowBalloonTip(3000, "Music Toppin",
            _settings.QueueListEnabled ? "点歌列表已开启：只显示在浏览器源，桌面浮窗不显示。" : "点歌列表已关闭。",
            ToolTipIcon.Info);
    }

    private ToolStripMenuItem BuildQueueListMenu()
    {
        var menu = new ToolStripMenuItem("点歌列表");
        var position = new ToolStripMenuItem("位置");
        var positions = new[]
        {
            new { Key = "tl", Label = "左上" },
            new { Key = "tr", Label = "右上" },
            new { Key = "bl", Label = "左下" },
            new { Key = "br", Label = "右下" }
        };
        foreach (var item in positions)
        {
            var key = item.Key;
            position.DropDownItems.Add(new ToolStripMenuItem(item.Label, null, (_, _) => SetQueueListCorner(key)) { Tag = key });
        }
        var size = new ToolStripMenuItem("大小");
        var sizes = new[] { 80, 100, 120, 150 };
        var labels = new[] { "小 80%", "标准 100%", "大 120%", "特大 150%" };
        for (var i = 0; i < sizes.Length; i++)
        {
            var value = sizes[i];
            size.DropDownItems.Add(new ToolStripMenuItem(labels[i], null, (_, _) => SetQueueListScale(value)) { Tag = value });
        }
        menu.DropDownItems.Add(position);
        menu.DropDownItems.Add(size);
        menu.DropDownOpening += (_, _) =>
        {
            foreach (ToolStripMenuItem item in position.DropDownItems)
                item.Checked = string.Equals((string)item.Tag, _settings.QueueListCorner ?? "tr", StringComparison.Ordinal);
            foreach (ToolStripMenuItem item in size.DropDownItems)
                item.Checked = (int)item.Tag == _settings.QueueListScale;
            menu.Text = "点歌列表：" + DescribeQueueListCorner(_settings.QueueListCorner) + " / " + _settings.QueueListScale + "%";
        };
        return menu;
    }

    private static string DescribeQueueListCorner(string key)
    {
        switch (key)
        {
            case "tl": return "左上";
            case "bl": return "左下";
            case "br": return "右下";
            default: return "右上";
        }
    }

    private void SetQueueListCorner(string key)
    {
        _settings.QueueListCorner = key;
        _settings.Save();
        RefreshOverlaySnapshot();
    }

    private void SetQueueListScale(int percent)
    {
        _settings.QueueListScale = Math.Max(60, Math.Min(180, percent));
        _settings.Save();
        RefreshOverlaySnapshot();
    }

    private void ToggleKillInteraction()
    {
        if (!_settings.KillInteraction)
        {
            var region = ParseKillRegion(_settings.KillRegion);
            if (!region.HasValue)
            {
                _tray.ShowBalloonTip(4000, "Music Toppin",
                    "先「框选击杀提示区域」，再在击杀提示出现时点「抓取击杀模板」。", ToolTipIcon.Info);
                return;
            }
            if (_killDetector == null || !_killDetector.HasTemplate)
            {
                _tray.ShowBalloonTip(4000, "Music Toppin",
                    "还没有击杀模板：击杀提示出现时，点「抓取击杀模板」。", ToolTipIcon.Info);
                return;
            }
        }

        _settings.KillInteraction = !_settings.KillInteraction;
        _settings.Save();
        SyncInteractionTimers();
        if (_itemKillEnable != null) _itemKillEnable.Checked = _settings.KillInteraction;
        _tray.ShowBalloonTip(3000, "Music Toppin",
            _settings.KillInteraction ? "击杀互动已开启（区域模板匹配，不 OCR）。" : "击杀互动已关闭。",
            ToolTipIcon.Info);
    }

    private void PickKillRegion()
    {
        var region = ScreenRegionSelector.Select();
        if (!region.HasValue) return;

        _settings.KillRegion = region.Value.X + "," + region.Value.Y + "," + region.Value.Width + "," + region.Value.Height;
        _settings.KillInteraction = false;
        _settings.Save();
        if (_killDetector != null)
        {
            _killDetector.Region = region.Value;
            SyncInteractionTimers();
        }
        if (_itemKillEnable != null) _itemKillEnable.Checked = false;
        _tray.ShowBalloonTip(5000, "Music Toppin",
            "击杀区域已保存：" + region.Value.Width + "×" + region.Value.Height +
            "\n请等击杀提示出现时，点「抓取击杀模板」，之后自动开启。", ToolTipIcon.Info);
    }

    private void CaptureKillTemplate()
    {
        var region = ParseKillRegion(_settings.KillRegion);
        if (!region.HasValue)
        {
            _tray.ShowBalloonTip(4000, "Music Toppin", "请先「框选击杀提示区域」。", ToolTipIcon.Info);
            return;
        }
        if (_killDetector == null) return;

        _killDetector.Region = region.Value;
        if (!_killDetector.CaptureTemplate())
        {
            _tray.ShowBalloonTip(4000, "Music Toppin", "抓取模板失败，请重新框选区域后再试。", ToolTipIcon.Warning);
            return;
        }

        _settings.KillInteraction = true;
        _settings.Save();
        SyncInteractionTimers();
        if (_itemKillEnable != null) _itemKillEnable.Checked = true;
        _tray.ShowBalloonTip(4000, "Music Toppin",
            "击杀模板已抓取，击杀互动已开启。\n可在「击杀互动 → 匹配灵敏度」调整误判/漏判。", ToolTipIcon.Info);
    }

    private void OnBeatDetected()
    {
        // 只重建共享快照（轻量，2~3 次/秒），让页面拿到准确的 beatEpoch 做相位校正
        if (_beatTracker != null && _overlay != null && _settings.Style == 3 && _settings.BeatSync)
            RefreshOverlaySnapshot();
    }

    private void ToggleBeatSync()
    {
        _settings.BeatSync = !_settings.BeatSync;
        _settings.Save();
        SyncInteractionTimers();
        if (_itemBeatSync != null) _itemBeatSync.Checked = _settings.BeatSync;
        RefreshOverlaySnapshot();
        _tray.ShowBalloonTip(3000, "Music Toppin",
            _settings.BeatSync ? "音乐律动已开启：宠物呼吸/节拍会跟随系统输出音乐的 BPM。" : "音乐律动已关闭。",
            ToolTipIcon.Info);
    }

    private void OnKillDetected()
    {
        TriggerPetEvent("kill", "击杀！");
    }

    private void ToggleOccluded()
    {
        if (!_settings.CaptureOccluded && _settings.Style == 3)
        {
            _tray.ShowBalloonTip(4000, "Music Toppin",
                "守望先锋模式不使用桌面浮窗（遮挡模式不可用）。\n请在 OBS 用浏览器源显示，宽 1920 高 1080。",
                ToolTipIcon.Info);
            return;
        }

        _settings.CaptureOccluded = !_settings.CaptureOccluded;
        _itemOccluded.Checked = _settings.CaptureOccluded;

        // 两种采集模式互斥
        if (_settings.CaptureOccluded && _settings.CaptureOffscreen)
        {
            _settings.CaptureOffscreen = false;
            _itemOffscreen.Checked = false;
            _hud.SetCaptureOffscreen(false);
        }

        _settings.Save();

        if (_settings.CaptureOccluded)
        {
            if (!_hud.Visible)
            {
                _settings.Visible = true;
                _itemShow.Checked = true;
                _settings.Save();
                ShowHud();
            }

            _hud.SetCaptureOccluded(true);
            SyncEditToolbar();
            _tray.ShowBalloonTip(7000, "Music Toppin",
                "已进入遮挡模式：浮窗压在其它窗口后面。\n全屏/无边框游戏会盖住它；切回桌面时可能露出来。\n直播软件里用「窗口采集」选 Music Toppin。\n想恢复：再点一次这个菜单。",
                ToolTipIcon.Info);
            return;
        }

        _hud.SetCaptureOccluded(false);
        SyncEditToolbar();
        _tray.ShowBalloonTip(2500, "Music Toppin", "已退出遮挡模式", ToolTipIcon.Info);
    }
    private void ToggleOffscreen()
    {
        SetOffscreenEnabled(!_settings.CaptureOffscreen);
    }

    private void SetOffscreenEnabled(bool enabled)
    {
        if (enabled && _settings.Style == 3)
        {
            _tray.ShowBalloonTip(4000, "Music Toppin",
                "守望先锋模式不使用桌面浮窗（离屏采集不可用）。\n请在 OBS 用浏览器源显示，宽 1920 高 1080。",
                ToolTipIcon.Info);
            _itemOffscreen.Checked = false;
            return;
        }

        if (_settings.CaptureOffscreen == enabled) return;

        _settings.CaptureOffscreen = enabled;
        _itemOffscreen.Checked = enabled;

        if (enabled && _settings.CaptureOccluded)
        {
            _settings.CaptureOccluded = false;
            _itemOccluded.Checked = false;
            _hud.SetCaptureOccluded(false);
        }

        _settings.Save();

        if (enabled)
        {
            if (!_hud.Visible) SetHudVisible(true);
            _hud.SetCaptureOffscreen(true);
            SyncEditToolbar();

            _tray.ShowBalloonTip(7000, "Music Toppin",
                "浮窗已移到屏幕外。\n在直播姬/直播伴侣里添加「窗口采集」，选择窗口「Music Toppin」。\n想恢复：再点一次这个菜单。",
                ToolTipIcon.Info);
            RefreshOverlaySnapshot();
            return;
        }

        _hud.SetCaptureOffscreen(false);
        UpdateRingSide();
        SyncEditToolbar();
        _tray.ShowBalloonTip(2500, "Music Toppin", "浮窗已回到屏幕", ToolTipIcon.Info);
        RefreshOverlaySnapshot();
    }
    private void ShowWizard()
    {
        if (_wizardOpen) return;
        _wizardOpen = true;
        _settings.WizardShown = true;
        _settings.Save();

        try
        {
            var context = new WizardContext
            {
                Settings = _settings,
                OverlayRunning = () => _overlay != null,
                SetOverlay = SetOverlayEnabled,
                HudVisible = () => _hud.Visible,
                SetHudVisible = SetHudVisible,
                SetGreen = SetGreenEnabled,
                Offscreen = () => _settings.CaptureOffscreen,
                SetOffscreen = SetOffscreenEnabled,
                Occluded = () => _settings.CaptureOccluded,
                SetOccluded = enabled => { if (_settings.CaptureOccluded != enabled) ToggleOccluded(); },
                OverwatchMode = () => _settings.Style == 3,
                ConnectLive = PromptLiveRoom,
                SyncNetease = SyncNeteaseFromClient,
                LoginNetease = LoginNetease,
                LoginQQ = LoginQQMusic,
                ShowPlayerCheck = ShowPlayerCheck,
                OpenLogFolder = OpenLogFolder,
                LiveStatusText = BuildLiveStatusText,
                SourceStatusText = BuildSourceStatusText,
                SetRequestPolicy = SetRequestPolicy,
                SetSkipPolicy = SetSkipPolicy
            };

            using (var wizard = new WizardForm(context))
            {
                wizard.ShowDialog(_hud);
            }
        }
        catch (Exception ex)
        {
            Logger.Write("wizard: " + ex.GetType().Name + " " + ex.Message + " | " + ex.StackTrace);
        }
        finally
        {
            _wizardOpen = false;
        }
    }

    private string BuildLiveStatusText()
    {
        if (_danmaku == null) return "未连接直播间";

        if (_danmaku.IsConnected)
        {
            var live = _danmaku.LiveStatus == 0 ? "（未开播，收不到弹幕）" : "";
            return "直播间 " + _danmaku.RoomId + live + " · 已收到 " + _danmaku.MessageCount + " 条弹幕 · 队列 " + _queue.Count + " 首";
        }

        if (_danmaku.IsRunning) return "直播间 " + _danmaku.RoomId + " · 正在连接 / 重连中…";
        return _settings.LiveRoomId > 0 ? "上次直播间 " + _settings.LiveRoomId + " · 当前未连接" : "未连接直播间";
    }

    private string BuildSourceStatusText()
    {
        var parts = new List<string>();
        parts.Add("网易云：" + (Netease.IsLoggedIn
            ? (string.IsNullOrWhiteSpace(_settings.NeteaseNick) ? "已登录" : "已登录 " + _settings.NeteaseNick)
            : "游客"));
        parts.Add("QQ 音乐：" + (QQMusic.IsLoggedIn
            ? (string.IsNullOrWhiteSpace(_settings.QQMusicCookie) ? "已登录（客户端会话）" : "已登录")
            : (QQMusic.ClientLoggedIn
                ? (_settings.QQMusicClientDisabled ? "客户端会话已停用" : "客户端已登录（未取到 key）")
                : "未登录")));
        return string.Join("　·　", parts);
    }

    private void OpenLogFolder()
    {
        try
        {
            if (File.Exists(Logger.FilePath))
            {
                Process.Start("explorer.exe", "/select,\"" + Logger.FilePath + "\"");
            }
            else
            {
                Process.Start("explorer.exe", Path.GetTempPath());
            }
        }
        catch (Exception ex)
        {
            Logger.Write("open log folder: " + ex.Message);
        }
    }
    private static Icon LoadIcon()
    {
        try
        {
            var path = AppPaths.ExePath;
            if (!string.IsNullOrEmpty(path))
            {
                var icon = Icon.ExtractAssociatedIcon(path);
                if (icon is not null) return icon;
            }
        }
        catch { }
        return SystemIcons.Application;
    }

    /// <summary>把矩形夹回它所在显示器的工作区。负坐标是合法的副屏坐标，不能当非法值。</summary>
    private static Rectangle ClampToWorkArea(Rectangle rect)
    {
        var screen = Screen.FromRectangle(rect);
        var area = screen != null ? screen.WorkingArea : new Rectangle(0, 0, 1920, 1080);

        var width = Math.Min(rect.Width, area.Width);
        var height = Math.Min(rect.Height, area.Height);

        var x = Math.Max(area.Left, Math.Min(rect.X, area.Right - width));
        var y = Math.Max(area.Top, Math.Min(rect.Y, area.Bottom - height));
        return new Rectangle(x, y, width, height);
    }

    private static bool IsOnScreen(Rectangle rect)
    {
        foreach (var screen in Screen.AllScreens)
        {
            if (screen.WorkingArea.IntersectsWith(rect)) return true;
        }
        return false;
    }

    /// <summary>按窗口实际像素尺寸定位，避免高 DPI 下用设计宽度算位置导致右侧被裁掉。</summary>
    private void PlaceHud()
    {
        var width = _hud.Width > 0 ? _hud.Width : (int)HudRenderer.DesignWidth;
        var height = _hud.Height > 0 ? _hud.Height : 180;

        var x = _settings.X;
        var y = _settings.Y;

        if (!IsOnScreen(new Rectangle(x, y, width, height)))
        {
            var area = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.WorkingArea : new Rectangle(0, 0, 1920, 1080);
            x = area.Right - width - 24;
            y = area.Top + 110;
        }

        var clamped = ClampToWorkArea(new Rectangle(x, y, width, height));
        _hud.Location = clamped.Location;
    }

    private void ShowHud()
    {
        if (!_hud.Visible)
        {
            _hud.Show();
        }

        // 先按最终位置落位，再判断贴边方向（自由拖动时方向取决于落位后的中心）
        if (!_settings.CaptureOffscreen) PlaceHud();
        UpdateRingSide();
        _hud.Render();

        // 环状方向可能改变窗口尺寸，再落位一次
        if (!_settings.CaptureOffscreen && _hud.IsRing) PlaceHud();

        if (_settings.CaptureOccluded) _hud.SetCaptureOccluded(true);
        else _hud.TopMost = true;

        if (_settings.CaptureOffscreen) _hud.SetCaptureOffscreen(true);

        SyncEditToolbar();
        EnsureHotkeys();
        if (!_settings.Locked) _hud.TouchInteraction();
        RefreshOverlaySnapshot();
    }

    private void HideHud()
    {
        _hud.CancelDrag();
        _hud.Hide();
        SyncEditToolbar();
        RefreshOverlaySnapshot();
    }

    private void ToggleVisible()
    {
        SetHudVisible(!_hud.Visible);
    }

    /// <summary>托盘/向导共用：显式显示或隐藏桌面浮窗（不影响浏览器源叠加层）。</summary>
    private void SetHudVisible(bool visible)
    {
        if (visible && _settings.Style == 3)
        {
            _itemShow.Checked = false;
            _tray.ShowBalloonTip(4000, "Music Toppin",
                "守望先锋模式在浏览器源里显示：OBS 加「浏览器源」，宽 1920 高 1080。\n桌面浮窗在该样式下保持隐藏，避免遮住游戏。",
                ToolTipIcon.Info);
            SyncEditToolbar();
            return;
        }

        if (visible == _hud.Visible)
        {
            _settings.Visible = visible;
            _itemShow.Checked = visible;
            _settings.Save();
            SyncEditToolbar();
            return;
        }

        if (visible)
        {
            _settings.Visible = true;
            ShowHud();
            _hud.SetState(_latest, animate: false);
        }
        else
        {
            _settings.Visible = false;
            HideHud();
        }

        _itemShow.Checked = _hud.Visible;
        _settings.Save();
        RefreshOverlaySnapshot();
        SyncEditToolbar();
    }

    private void ToggleLock()
    {
        _lastLockToggleUtc = DateTime.UtcNow;
        _settings.Locked = !_settings.Locked;
        _hud.SetLocked(_settings.Locked);
        _hud.SetEditing(!_settings.Locked);
        _itemLock.Checked = _settings.Locked;
        _settings.Save();
        SyncEditToolbar();
        if (!_settings.Locked && !_hud.Visible && !BrowserOnly(_settings.Style))
        {
            ShowToast("已解锁桌面浮窗，但浮窗当前隐藏：请勾选「显示浮窗」后拖动定位（显示后 12 秒内无操作自动回锁）", 4200);
        }
        RefreshOverlaySnapshot();
    }

    private void ToggleGreen()
    {
        SetGreenEnabled(!_settings.Green);
    }

    private void SetGreenEnabled(bool green)
    {
        _settings.Green = green;
        _hud.SetGreen(green);
        _itemGreen.Checked = green;
        _settings.Save();
        RefreshOverlaySnapshot();
    }

    private void ToggleMediaKeys()
    {
        _settings.DisableMediaKeys = !_settings.DisableMediaKeys;
        WindowPlayers.MediaKeysEnabled = !_settings.DisableMediaKeys;
        _itemSafeMedia.Checked = _settings.DisableMediaKeys;
        _settings.Save();

        ShowToast(_settings.DisableMediaKeys
            ? "已开启反作弊保守模式：禁用系统媒体键"
            : "已关闭反作弊保守模式：恢复媒体键切歌", 2500);
    }

    private void ToggleAutoStart()
    {
        _settings.ApplyAutoStart(!_settings.AutoStart);
        _itemAutoStart.Checked = _settings.AutoStart;
        _settings.Save();
    }

    private static bool BrowserOnly(int style)
    {
        return HudStyleInfo.IsBrowserOnly(style);
    }

    private void SetStyle(int style)
    {
        style = HudStyleInfo.Clamp(style);
        _settings.Style = style;
        _hud.SetStyle(style);
        SyncInteractionTimers();
        _itemCompact.Checked = style == 1;
        _itemKillfeed.Checked = style == 0;
        _itemRing.Checked = style == 2;
        _itemOverwatch.Checked = style == 3;
        _itemVinyl.Checked = style == 4;
        for (var si = 5; si <= HudStyleInfo.MaxStyle; si++)
        {
            if (_extStyleItems[si] != null) _extStyleItems[si].Checked = style == si;
        }
        _settings.Save();

        if (BrowserOnly(style))
        {
            // 浏览器源样式：桌面浮窗保持隐藏，避免继续显示击杀播报
            if (_hud.Visible) HideHud();
            _itemShow.Checked = false;
            if (_settings.CaptureOccluded)
            {
                _settings.CaptureOccluded = false;
                _itemOccluded.Checked = false;
                _hud.SetCaptureOccluded(false);
            }
            if (_settings.CaptureOffscreen)
            {
                _settings.CaptureOffscreen = false;
                _itemOffscreen.Checked = false;
                _hud.SetCaptureOffscreen(false);
            }
            var overlayAlreadyOn = _settings.Overlay && _overlay != null;
            if (!_settings.Overlay) SetOverlayEnabled(true);
            else if (_overlay == null) StartOverlay(notify: false);
            if (style == 3)
            {
                if (_activeSong != null && HasOwnPlayback)
                    UpdateLyrics(_activeSong);
                else if (_latest.HasSession && !HasOwnPlayback && !string.IsNullOrWhiteSpace(_latest.Title))
                    LyricsService.SetExternalSong(_latest.Title, _latest.Artist);
            }
            if (overlayAlreadyOn)
            {
                _tray.ShowBalloonTip(4000, "Music Toppin",
                    "守望先锋模式：桌面浮窗已自动隐藏。\n请在 OBS 用浏览器源显示（宽 1920 高 1080）：" + (_overlay != null ? _overlay.Url : ""),
                    ToolTipIcon.Info);
            }
        }
        else
        {
            if (!LyricsWanted) UpdateLyrics(_activeSong);
            else if (HasOwnPlayback && _activeSong != null) UpdateLyrics(_activeSong);
            // 离开浏览器源样式后，若没显式开「直播叠加层」就停掉服务器，不白占端口
            if (!_settings.Overlay && _overlay != null) StopOverlay();
            if (_settings.Visible && !_hud.Visible)
            {
                ShowHud();
                _hud.SetState(_latest, animate: false);
            }
        }

        if (HudStyleInfo.NeedsCover(style) && HasOwnPlayback && _activeSong != null)
        {
            UpdateOwnCover(_activeSong);
        }

        if (HudStyleInfo.IsExtended(style) && !_extStyleTipShown)
        {
            _extStyleTipShown = true;
            _tray.ShowBalloonTip(6000, "Music Toppin",
                HudStyleInfo.GetName(style) + " 已切换（桌面直接显示）。浏览器源请开启「直播叠加层」：纯卡片源建议 480×240，需同屏 SC/点歌列表建议 1920×1080；本系列使用内置配色（配色/透明度菜单不改其底色），位置/锁定有效；「浏览器源显示歌词」开关控制浏览器源歌词（桌面歌词随样式显示）。",
                ToolTipIcon.Info);
        }

        if (style == 4)
        {
            // 黑胶卡片是桌面浮窗样式：默认放在屏幕上方，可拖动；同时叠加层页面也能显示同一个卡片
            if (!_settings.Visible)
            {
                _settings.Visible = true;
                _settings.Save();
            }
            if (string.IsNullOrEmpty(_settings.Anchor) || _settings.Anchor == "center")
            {
                // 只有从未定位过（没有保存 X/Y）才默认到顶部；拖动过就保留用户位置
                if (_settings.X < 0 && _settings.Y < 0)
                {
                    _settings.Anchor = "top";
                    _settings.Save();
                }
            }
            if (!_hud.Visible) ShowHud();
            UpdateVinylDirection();
            _hud.SetState(_latest, animate: false);
            if (_settings.Anchor == "top" && _settings.X < 0 && _settings.Y < 0)
                MoveHudTo("top", fromUser: false);
            _tray.ShowBalloonTip(4000, "Music Toppin",
                "黑胶卡片：桌面浮窗在屏幕上方，先在托盘关闭「锁定浮窗」即可拖动换位置；如需浏览器源，开启「直播叠加层」后用同一地址，源宽 440 高 240。",
                ToolTipIcon.Info);
        }

        _itemShow.Checked = _hud.Visible;
        SyncEditToolbar();

        if (!string.IsNullOrEmpty(_anchor))
        {
            MoveHudTo(_anchor, fromUser: false);
        }
        else if (!_settings.CaptureOffscreen)
        {
            var clamped = ClampToWorkArea(_hud.Bounds);
            _hud.Location = clamped.Location;
            UpdateRingSide();
            UpdateVinylDirection();
            if (_hud.IsRing) _hud.Location = ClampToWorkArea(_hud.Bounds).Location;
        }

        // 在最终尺寸/贴边方向与位置调整全部完成后再发布快照，避免节流窗口内同步位置滞后
        RefreshOverlaySnapshot();
    }

    /// <summary>
    /// 只注册一个「锁定/解锁」热键。不同机器占用情况差别很大（本机 Ctrl+Alt+M 就被占了），
    /// 按顺序挑第一个能注册成功的组合，并把结果写进托盘菜单。
    /// </summary>
    private void EnsureHotkeys()
    {
        if (!_settings.Hotkeys || _hud == null) return;
        // 守望先锋/黑胶样式下桌面浮窗可能隐藏，但热键消息窗口仍需创建
        if (!_hud.IsHandleCreated) { var unused = _hud.Handle; }

        if (!_hotkeysRegistered)
        {
            _hotkeysRegistered = true;
            _hotkeyLabel = "";

            // 用户自定义的锁定键优先
            if (!string.IsNullOrWhiteSpace(_settings.Hotkey))
            {
                uint customMods, customVk;
                string customDisplay;
                if (TryParseHotkey(_settings.Hotkey, out customMods, out customVk, out customDisplay) &&
                    RegisterHotKey(_hud.Handle, HK_LOCK, customMods | MOD_NOREPEAT, customVk))
                {
                    _hotkeyLabel = customDisplay;
                    Log("registered custom " + customDisplay);
                }
                else
                {
                    Log("custom hotkey busy: " + _settings.Hotkey);
                }
            }

            if (string.IsNullOrEmpty(_hotkeyLabel))
            {
                var modsList = new[]
                {
                    MOD_ALT | MOD_SHIFT | MOD_NOREPEAT,
                    MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT,
                    MOD_CONTROL | MOD_ALT | MOD_NOREPEAT,
                    MOD_CONTROL | MOD_ALT | MOD_SHIFT | MOD_NOREPEAT
                };
                var names = new[] { "Alt+Shift+M", "Ctrl+Shift+M", "Ctrl+Alt+M", "Ctrl+Alt+Shift+M" };
                for (var i = 0; i < modsList.Length; i++)
                {
                    if (RegisterHotKey(_hud.Handle, HK_LOCK, modsList[i], VK_M))
                    {
                        _hotkeyLabel = names[i];
                        Log("registered " + names[i]);
                        break;
                    }
                }
            }

            if (string.IsNullOrEmpty(_hotkeyLabel))
            {
                _hotkeyLabel = "注册失败（快捷键都被占用）";
                Log("hotkey registration failed");
            }
        }

        EnsureExtraHotkeys();
        UpdateHotkeyLabel();
    }

    private void EnsureExtraHotkeys()
    {
        if (_extraHotkeysRegistered || !_hud.IsHandleCreated) return;
        _extraHotkeysRegistered = true;

        _hotkeyNextLabel = RegisterHotkeyChoice(HK_NEXT, VK_NEXT,
            new[] { "Ctrl+Alt+PageDown", "Ctrl+Shift+PageDown", "Alt+Shift+PageDown" });
        _hotkeyPrevLabel = RegisterHotkeyChoice(HK_PREV, VK_PRIOR,
            new[] { "Ctrl+Alt+PageUp", "Ctrl+Shift+PageUp", "Alt+Shift+PageUp" });
        _hotkeyStyleLabel = RegisterHotkeyChoice(HK_STYLE, VK_S,
            new[] { "Ctrl+Alt+S", "Ctrl+Shift+S", "Alt+Shift+S" });
        _hotkeyVolUpLabel = RegisterHotkeyChoice(HK_VOL_UP, VK_UP,
            new[] { "Ctrl+Alt+↑", "Ctrl+Shift+↑", "Alt+Shift+↑" });
        _hotkeyVolDownLabel = RegisterHotkeyChoice(HK_VOL_DOWN, VK_DOWN,
            new[] { "Ctrl+Alt+↓", "Ctrl+Shift+↓", "Alt+Shift+↓" });

        Log("extra hotkeys: next=" + _hotkeyNextLabel + " prev=" + _hotkeyPrevLabel + " style=" + _hotkeyStyleLabel +
            " volUp=" + _hotkeyVolUpLabel + " volDown=" + _hotkeyVolDownLabel);
        UpdateHotkeyLabel();
    }

    private string RegisterHotkeyChoice(int id, uint vk, string[] names)
    {
        var mods = new[]
        {
            MOD_CONTROL | MOD_ALT | MOD_NOREPEAT,
            MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT,
            MOD_ALT | MOD_SHIFT | MOD_NOREPEAT
        };
        for (var i = 0; i < mods.Length; i++)
        {
            if (RegisterHotKey(_hud.Handle, id, mods[i], vk))
                return names[i];
        }
        return "";
    }
    private static bool TryParseHotkey(string text, out uint modifiers, out uint vk, out string display)
    {
        modifiers = 0;
        vk = 0;
        display = "";

        if (string.IsNullOrWhiteSpace(text)) return false;

        Keys key = Keys.None;
        var parts = text.Split('+');
        foreach (var raw in parts)
        {
            var token = raw.Trim();
            if (token.Length == 0) continue;

            switch (token.ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    modifiers |= MOD_CONTROL;
                    continue;
                case "alt":
                    modifiers |= MOD_ALT;
                    continue;
                case "shift":
                    modifiers |= MOD_SHIFT;
                    continue;
            }

            Keys parsed;
            if (!Enum.TryParse(token, true, out parsed) || parsed == Keys.None) return false;
            key = parsed;
        }

        if (key == Keys.None || modifiers == 0) return false;

        vk = (uint)key;
        display = FormatHotkey(modifiers, key);
        return true;
    }

    private static string FormatHotkey(uint modifiers, Keys key)
    {
        var parts = new List<string>();
        if ((modifiers & MOD_CONTROL) != 0) parts.Add("Ctrl");
        if ((modifiers & MOD_ALT) != 0) parts.Add("Alt");
        if ((modifiers & MOD_SHIFT) != 0) parts.Add("Shift");
        parts.Add(key.ToString());
        return string.Join("+", parts);
    }

    private void ShowHotkeyDialog()
    {
        using (var dialog = new HotkeyDialog(_settings.Hotkey))
        {
            if (dialog.ShowDialog(_hud) != DialogResult.OK) return;

            var result = dialog.Result;
            if (result == null) return;

            if (result.Length == 0)
            {
                ReleaseHotkeys();
                _settings.Hotkeys = false;
                _settings.Hotkey = "";
                _hotkeyLabel = "已禁用";
                _hotkeyNextLabel = _hotkeyPrevLabel = _hotkeyStyleLabel = _hotkeyVolUpLabel = _hotkeyVolDownLabel = "";
                UpdateHotkeyLabel();
                _settings.Save();
                _tray.ShowBalloonTip(2000, "Music Toppin", "快捷键已禁用（托盘菜单仍可解锁）", ToolTipIcon.Info);
                return;
            }

            ApplyCustomHotkey(result);
        }
    }

    /// <summary>尝试注册自定义组合；失败则回滚到原来的（自动挑选的）组合。</summary>
    private void ApplyCustomHotkey(string combo)
    {
        var previous = _settings.Hotkey;
        var previousHotkeys = _settings.Hotkeys;

        ReleaseHotkeys();
        _hotkeysRegistered = false;

        uint modifiers, vk;
        string display;
        if (TryParseHotkey(combo, out modifiers, out vk, out display) &&
            RegisterHotKey(_hud.Handle, HK_LOCK, modifiers | MOD_NOREPEAT, vk))
        {
            _hotkeysRegistered = true;
            _hotkeyLabel = display;
            _settings.Hotkey = display;
            _settings.Hotkeys = true;
            _settings.Save();
            EnsureExtraHotkeys();
            UpdateHotkeyLabel();
            Log("registered custom " + display);
            _tray.ShowBalloonTip(2000, "Music Toppin", "锁定快捷键已改为 " + display, ToolTipIcon.Info);
            return;
        }

        _settings.Hotkey = previous;
        _settings.Hotkeys = previousHotkeys;
        EnsureHotkeys();
        _settings.Save();
        _tray.ShowBalloonTip(2500, "Music Toppin",
            "这个组合已被其它程序占用，仍使用 " + _hotkeyLabel, ToolTipIcon.Warning);
    }
    private void UpdateHotkeyLabel()
    {
        if (_itemHotkey != null)
            _itemHotkey.Text = "锁定快捷键：" + _hotkeyLabel + "（点击修改）";
        if (_hotkeyInfo != null)
        {
            var next = string.IsNullOrEmpty(_hotkeyNextLabel) ? "未注册" : _hotkeyNextLabel;
            var prev = string.IsNullOrEmpty(_hotkeyPrevLabel) ? "未注册" : _hotkeyPrevLabel;
            var style = string.IsNullOrEmpty(_hotkeyStyleLabel) ? "未注册" : _hotkeyStyleLabel;
            var volUp = string.IsNullOrEmpty(_hotkeyVolUpLabel) ? "未注册" : _hotkeyVolUpLabel;
            var volDown = string.IsNullOrEmpty(_hotkeyVolDownLabel) ? "未注册" : _hotkeyVolDownLabel;
            _hotkeyInfo.Text = "快捷键：" + next + " 切歌 / " + prev + " 上一首 / " + style + " 切换样式 / " +
                               volUp + " 音量+ / " + volDown + " 音量-";
        }
    }

    private void ReleaseHotkeys()
    {
        if (_hud == null || !_hud.IsHandleCreated) return;
        foreach (var id in new[] { HK_LOCK, HK_NEXT, HK_PREV, HK_STYLE, HK_VOL_UP, HK_VOL_DOWN })
            UnregisterHotKey(_hud.Handle, id);
        _hotkeysRegistered = false;
        _extraHotkeysRegistered = false;
    }

    private static void Log(string message)
    {
        Logger.Write(message);
    }

    private void OnHotkey(int id)
    {
        switch (id)
        {
            case HK_LOCK: ToggleLock(); break;
            case HK_NEXT: _ = SkipAsync(previous: false); break;
            case HK_PREV: _ = SkipAsync(previous: true); break;
            case HK_STYLE: CycleStyle(); break;
            case HK_VOL_UP: AdjustPlayerVolume(5); break;
            case HK_VOL_DOWN: AdjustPlayerVolume(-5); break;
        }
    }

    private void CycleStyle()
    {
        var next = (_settings.Style + 1) % HudStyleInfo.StyleCount;
        SetStyle(next);
        ShowToast("样式：" + HudStyleInfo.GetName(next), 1500);
    }

    private void CheckRelock()
    {
        if (_settings.Locked || !_hud.IsEditing || !_hud.Visible) return;
        if ((DateTime.UtcNow - _lastLockToggleUtc).TotalSeconds < 3) return;   // 解锁后的宽限
        if ((DateTime.UtcNow - _hud.LastInteractionUtc).TotalSeconds < 12) return;
        ToggleLock();
    }

    private void ShowMenuAtCursor()
    {
        _menu.Show(Cursor.Position);
    }

    private async Task SkipAsync(bool previous, bool allowForward = true)
    {
        if (previous)
        {
            // 手动 BV 还在解析：按上一首先取消这次待起播，避免随后又突然开播
            if (_manualPlaybackPending)
            {
                _manualPlaybackPending = false;
                _playGeneration++;
            }

            // 历史非空就优先回退；播放已停止/自然播完时也能恢复上一首
            if ((HasOwnPlayback || ShouldResumeOwnHistory()) && await PlayPreviousOwnAsync()) return;

            if (HasOwnPlayback)
            {
                // 还没有历史：把当前曲目重头播
                if (_videoSong != null)
                {
                    Logger.Write("skip: restart video (no history)");
                    RestartVideo();
                    return;
                }

                if (_player != null && _player.Current != null)
                {
                    Logger.Write("skip: restart track (no history)");
                    _voteSkip.Reset();
                    _ = _player.RewindAsync(RefreshOwnAudioForRewindAsync);
                    return;
                }
            }

            if (_service is null) return;
            await _service.SkipPreviousAsync();
            return;
        }

        // 下一首：有点歌队列时先播队列第 1 首（与点歌列表编号一致）；
        // 只有队列为空、且刚回过上一首时，才前进回退前那首
        if (allowForward && HasOwnPlayback && _queue.Count == 0 && await PlayForwardOwnAsync()) return;

        _forwardOwn.Clear();

        if (HasOwnPlayback)
        {
            // 切歌：停掉当前（视频/音乐），点歌队列优先，空了回默认歌单
            Logger.Write("skip: next (own playback)");
            StopOwnPlayback(keepDisplayed: true);
            ContinuePlayback();
            return;
        }

        if (_service is null) return;
        await _service.SkipNextAsync();
    }

    /// <summary>本应用已停止播放时，如果历史顶部的标题仍是当前外部状态，说明是刚停掉的那首。</summary>
    private bool ShouldResumeOwnHistory()
    {
        if (_ownHistory.Count == 0) return false;
        if (!_latest.HasSession) return true;

        var entry = _ownHistory[_ownHistory.Count - 1];
        return entry != null && entry.Song != null &&
               string.Equals(_latest.Title, entry.Song.Title, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<bool> PlayPreviousOwnAsync()
    {
        // 只读预选（不改栈）：找出跳过栈顶不可用历史项后的第一条可播项；只有后台终检通过才在提交点弹出
        var peeked = SongDurationLimit.PeekFirstAllowedFromTop(
            _ownHistory,
            e => e == null || e.Song == null ||
                 ShouldBlockHistoryDuration(e, e.Song != null ? e.Song.Duration : TimeSpan.Zero, out _),
            out var popCount);

        if (peeked == null)
        {
            // 剩余历史全部超限：这些栈项本身不可播，弹出它们并合并提示一次，再交回外层「重播当前 / 外部切歌」兜底
            // 清栈时同步递增 _playGeneration，作废任何仍在途的历史重解析（防其随后按旧 popCount 二次弹栈）
            ++_playGeneration;
            SongDurationLimit.CommitRemoveTop(_ownHistory, popCount);
            if (popCount > 0)
            {
                NotifyManualActionNotice("已跳过 " + popCount + " 首超过单曲时长上限（" +
                    SongDurationLimit.ClampMinutes(_settings.MaxSongDurationMinutes) + " 分钟）的历史歌曲");
            }
            return false;
        }

        return await PlayOwnHistoryEntryAsync(peeked, goingBack: true, popCount: popCount);
    }

    private async Task<bool> PlayForwardOwnAsync()
    {
        var peeked = SongDurationLimit.PeekFirstAllowedFromTop(
            _forwardOwn,
            e => e == null || e.Song == null ||
                 ShouldBlockHistoryDuration(e, e.Song != null ? e.Song.Duration : TimeSpan.Zero, out _),
            out var popCount);

        if (peeked == null)
        {
            // 前进栈全部超限：弹出这些不可用项后返回 false，外层「下一首」继续走正常切队列/默认歌单，不会卡住
            ++_playGeneration;
            SongDurationLimit.CommitRemoveTop(_forwardOwn, popCount);
            if (popCount > 0)
            {
                NotifyManualActionNotice("已跳过 " + popCount + " 首超过单曲时长上限（" +
                    SongDurationLimit.ClampMinutes(_settings.MaxSongDurationMinutes) + " 分钟）的前进记录");
            }
            return false;
        }

        return await PlayOwnHistoryEntryAsync(peeked, goingBack: false, popCount: popCount);
    }

    private async Task<bool> PlayOwnHistoryEntryAsync(OwnHistoryEntry entry, bool goingBack, int popCount)
    {
        if (entry == null || entry.Song == null) return false;

        // 阶段 1：后台重解析与 fresh 时长终检（期间不弹栈、不改 entry.Started、不停旧曲、不动队列 Current）；
        // 用户连点/停止/切歌导致代次变化、或重解析后无流/超长时直接保留当前播放返回，两栈内容零变化。
        var resolveGen = ++_playGeneration;
        ResolvedSong fresh = null;
        try
        {
            if (entry.Kind == OwnKind.DefaultPlaylist && entry.Track != null)
                fresh = await Task.Run(() => DefaultPlaylist.Resolve(entry.Track));
            else if (entry.Kind == OwnKind.Bilibili && !string.IsNullOrEmpty(entry.Bvid))
                fresh = await Task.Run(() => Bilibili.Resolve(entry.Bvid));
            else if (entry.Kind == OwnKind.Queue && entry.QueueItem != null && entry.QueueItem.Request != null)
                fresh = await Task.Run(() => SongResolvers.Resolve(entry.QueueItem.Request));
        }
        catch (Exception ex)
        {
            Logger.Write("history resolve: " + ex.Message);
        }

        if (resolveGen != _playGeneration) return true;
        var targetSong = fresh ?? entry.Song;

        if (targetSong == null || string.IsNullOrWhiteSpace(targetSong.AudioUrl))
        {
            NotifyManualActionNotice("这首歌暂时放不了，已保留当前播放");
            return true;
        }

        if (ShouldBlockHistoryDuration(entry, targetSong.Duration, out string freshDurMsg))
        {
            NotifyManualDurationBlocked(freshDurMsg);
            return true;
        }

        // 阶段 2：所有检查全部通过，在同一个同步块内一次性提交栈变更与 Started 标记（此后不再有任何早退跳过提交）
        SongDurationLimit.CommitRemoveTarget(goingBack ? _ownHistory : _forwardOwn, entry, popCount);
        if (goingBack)
        {
            var current = _currentOwnEntry;
            if (current != null && current.Started && !ReferenceEquals(current, entry))
            {
                if (_forwardOwn.Count == 0 || !ReferenceEquals(_forwardOwn[_forwardOwn.Count - 1], current))
                    _forwardOwn.Add(current);
                while (_forwardOwn.Count > 12) _forwardOwn.RemoveAt(0);
            }
        }
        if (popCount > 1)
        {
            var skipped = popCount - 1;
            NotifyManualActionNotice("已跳过 " + skipped + " 首超过单曲时长上限（" +
                SongDurationLimit.ClampMinutes(_settings.MaxSongDurationMinutes) + " 分钟）的" +
                (goingBack ? "历史歌曲" : "前进记录"));
        }
        entry.Started = false;
        if (fresh != null) entry.Song = fresh;
        if (entry.Kind == OwnKind.Queue && entry.QueueItem != null) entry.QueueItem.ApplyResolved(entry.Song);

        if (goingBack)
        {
            _suppressOwnHistory = true;
            try { StopOwnPlayback(keepDisplayed: true); }
            finally { _suppressOwnHistory = false; }
        }
        else
        {
            StopOwnPlayback(keepDisplayed: true);
        }

        // StopOwnPlayback 会递增 _playGeneration 并清方向；在停止之后再推进本次 generation 与起播方向
        var generation = ++_playGeneration;
        _ringReverseOnce = goingBack;
        _activeSong = entry.Song;
        _currentOwnEntry = entry;
        _videoBvid = entry.Bvid ?? "";
        _playingFromQueue = entry.Kind == OwnKind.Queue;
        _playingDefaultPlaylist = entry.Kind == OwnKind.DefaultPlaylist;
        StopVideoTimer();

        if (entry.Kind == OwnKind.Queue && entry.QueueItem != null)
        {
            _queue.RestoreCurrent(entry.QueueItem);
            entry.QueueItem.SkipDurationCheck = false;
        }

        if (entry.Kind == OwnKind.DefaultPlaylist && entry.Track != null &&
            entry.Track.Source == CurrentPlaylistSource &&
            entry.TrackIndex >= 0 && entry.TrackIndex < _defaultPlaylistTracks.Count &&
            string.Equals(_defaultPlaylistTracks[entry.TrackIndex].Id, entry.Track.Id, StringComparison.Ordinal))
        {
            _defaultPlaylistIndex = (entry.TrackIndex + 1) % _defaultPlaylistTracks.Count;
        }

        var historyVideoClientActive = _videoBvid.Length > 0 && HasActiveVideoClientNow();
        if (historyVideoClientActive) VideoCache.Prefetch(_videoBvid);

        if (_videoBvid.Length > 0 && _settings.VideoAudio == 1 && historyVideoClientActive)
        {
            _videoFollowEffective = true;
            entry.Started = true;
            _ownPlayedCount++;
            StartVideoPlayback(entry.Song);
            return true;
        }
        if (_videoBvid.Length > 0 && _settings.VideoAudio == 1)
        {
            Logger.Write("video audio: follow requested but no active /video client, fallback to app player audio");
        }

        try
        {
            var pl = EnsurePlayer();
            pl.Volume = EffectiveVolumePercentFor(entry.Song, _videoBvid) / 100f;
            await pl.PlayAsync(entry.Song);
            if (generation != _playGeneration) return true;
            entry.Started = true;
            _ownPlayedCount++;
            PushOwnState(entry.Song, new PlaybackState { Playing = true, Duration = entry.Song.Duration });
            if (entry.Kind == OwnKind.DefaultPlaylist)
            {
                _defaultPlaylistFailStreak = 0;
                if (entry.Track != null)
                {
                    _playlistSelector.RecordLastPlayed(PlaylistTrackSelector.TrackKeyFor(entry.Track), DateTime.Now);
                    SavePlaylistLastPlayed();
                }
            }
            Logger.Write((goingBack ? "previous" : "forward") + " play: " + entry.Song.Title +
                         (string.IsNullOrEmpty(entry.Song.Artist) ? "" : " - " + entry.Song.Artist));
        }
        catch (Exception ex)
        {
            Logger.Write("history play failed: " + ex.Message);
            entry.Started = false;
            _ringReverseOnce = false;
            StopOwnPlayback();
            LiveNotify("Music Toppin", "这首歌暂时放不了：" + entry.Song.Title, ToolTipIcon.Warning);

            // 回退失败不再自动前进，避免点「上一首」却跳到下一首
        }

        return true;
    }

    /// <summary>仅在重播需要换响度路由重拉流时，按当前条目来源后台重新解析最新直链（避免签名 URL 过期）；失败返回 null 由调用方回退旧对象。</summary>
    private async Task<ResolvedSong> RefreshOwnAudioForRewindAsync()
    {
        var entry = _currentOwnEntry;
        try
        {
            if (entry == null) return null;
            if (entry.Kind == OwnKind.DefaultPlaylist && entry.Track != null)
                return await Task.Run(() => DefaultPlaylist.Resolve(entry.Track));
            if (entry.Kind == OwnKind.Bilibili && !string.IsNullOrWhiteSpace(entry.Bvid))
                return await Task.Run(() => Bilibili.Resolve(entry.Bvid));
            if (entry.Kind == OwnKind.Queue && entry.QueueItem != null && entry.QueueItem.Request != null)
                return await Task.Run(() => SongResolvers.Resolve(entry.QueueItem.Request));
        }
        catch (Exception ex)
        {
            Logger.Write("rewind fresh resolve: " + ex.Message);
        }
        return null;
    }

    private void RestartOwnPlayback()
    {
        // 手动重播当前也开启新一轮投票，避免快满票的歌重播后一票即被切掉
        _voteSkip.Reset();

        if (_videoSong != null)
        {
            RestartVideo();
            return;
        }

        if (_player != null && _player.Current != null)
        {
            _ = RewindAndTrackLastPlayedAsync();
            return;
        }

        Logger.Write("restart current: no own playback");
    }

    private async Task RewindAndTrackLastPlayedAsync()
    {
        var entry = _currentOwnEntry;
        await _player.RewindAsync(RefreshOwnAudioForRewindAsync);
        if (entry != null && entry.Kind == OwnKind.DefaultPlaylist && entry.Track != null && ReferenceEquals(entry, _currentOwnEntry))
        {
            _playlistSelector.RecordLastPlayed(PlaylistTrackSelector.TrackKeyFor(entry.Track), DateTime.Now);
            SavePlaylistLastPlayed();
        }
    }

    private void RestartVideo()
    {
        if (_videoBvid.Length == 0 || _videoSong == null) return;

        _voteSkip.Reset();
        _videoNonce++;
        _videoStartedUtc = DateTime.UtcNow;
        PushOwnState(_videoSong, new PlaybackState { Playing = true, Position = TimeSpan.Zero, Duration = _videoDuration });
    }

    private void Apply(NowPlaying np)
    {
        if (_exiting) return;

        _latest = np;
        if (HudStyleInfo.HasBuiltInLyrics(_settings.Style) && np.HasSession)
        {
            HudStyleInfo.FillLyrics(LyricsService.Snapshot(), np.Position, np.HasTimeline, np.TimelineEstimated,
                out np.LyricLine, out np.NextLyricLine, out np.LyricProgress);
            _latest = np;
        }
        if (_beatTracker != null)
        {
            var songKey = np.HasSession ? np.Title + "|" + np.Artist : "";
            if (songKey != _beatSongKey || (np.HasSession && !np.Playing && _beatWasPlaying))
                _beatTracker.Reset();
            _beatSongKey = songKey;
            _beatWasPlaying = np.HasSession && np.Playing;
        }
        if (np.HasSession)
        {
            _lastSessionUtc = DateTime.UtcNow;
            if (_settings.Visible && !BrowserOnly(_settings.Style) && !_hud.Visible) ShowHud();
            if (_hud.Visible) _hud.SetState(np, animate: true);
        }
        else if (_hud.Visible)
        {
            _hud.SetState(np, animate: false);
        }

        if (LyricsWanted)
        {
            if (!string.IsNullOrEmpty(_fakeExternalTitle))
                LyricsService.SetExternalSong(_fakeExternalTitle, _fakeExternalArtist);
            else if (np.HasSession && !HasOwnPlayback)
                LyricsService.SetExternalSong(np.Title, np.Artist);
            else if (!np.HasSession && !HasOwnPlayback)
                LyricsService.Clear();
        }

        RefreshOverlaySnapshot();
    }

    private void CheckIdle()
    {
        if (_demo) return;

        // 2 秒一次，约每分钟清一次过期的冷却记录；顺手记一下弹幕计数，方便排查
        if (++_idleTicks % 30 == 0)
        {
            _queue.TrimCooldowns();

            if (_danmaku != null && _danmaku.IsConnected)
            {
                var packetAge = _danmaku.LastPacketUtc == DateTime.MinValue
                    ? -1
                    : (int)(DateTime.UtcNow - _danmaku.LastPacketUtc).TotalSeconds;

                Logger.Write("danmaku tick: room " + _danmaku.RoomId + " live=" + _danmaku.LiveStatus +
                             " messages=" + _danmaku.MessageCount + " queue=" + _queue.Count +
                             " lastPacket=" + packetAge + "s");

                // 「先连上、后开播」的情况：每分钟重新拉一次开播状态
                if (_danmaku.LiveStatus != 1)
                {
                    _ = _danmaku.RefreshLiveStatusAsync();
                }
            }

            // Apply() 已每 500ms 刷新一次快照，这里不需要再刷；保留 TrimCooldowns 和开播状态检查即可
        }

        if (_latest.HasSession || !_hud.Visible) return;

        // 离屏/遮挡是给采集软件用的：窗口一旦真 Hide，采集源会从列表里消失，
        // 再 Show 时 PlaceHud 也会把窗口搬回桌面，采集模式实际失效。
        if (_settings.CaptureOffscreen || _settings.CaptureOccluded) return;

        if ((DateTime.UtcNow - _lastSessionUtc).TotalSeconds < 4) return;
        HideHud();
    }

    private void DemoTick()
    {
        var track = DemoTracks[_demoIndex % DemoTracks.Length];
        var elapsed = (DateTime.UtcNow - _demoStart).TotalSeconds;

        var trackSeconds = _demoFast ? 12 : track.Seconds;
        if (elapsed >= trackSeconds)
        {
            _demoPrevTitle = track.Title;
            _demoPrevArtist = track.Artist;
            _demoPlayed++;
            _demoIndex++;
            _demoStart = DateTime.UtcNow;
            track = DemoTracks[_demoIndex % DemoTracks.Length];
            elapsed = 0;
        }

        var titles = new string[NowPlaying.HistorySlots];
        var artists = new string[NowPlaying.HistorySlots];
        var historyCount = 0;
        var total = DemoTracks.Length;
        if (_demoIndex > 0)
        {
            var prev1 = DemoTracks[(_demoIndex - 1 + total) % total];
            titles[0] = prev1.Title;
            artists[0] = prev1.Artist;
            historyCount = 1;
        }
        if (_demoIndex > 1)
        {
            var prev2 = DemoTracks[(_demoIndex - 2 + total) % total];
            titles[1] = prev2.Title;
            artists[1] = prev2.Artist;
            historyCount = 2;
        }

        var np = new NowPlaying(
            true, track.Title, track.Artist,
            TimeSpan.FromSeconds(elapsed), TimeSpan.FromSeconds(trackSeconds),
            true, true, titles, artists, historyCount, Math.Max(1, _demoPlayed));

        // 演示数据也带上「下一首」，方便上屏预览
        var nextTrack = DemoTracks[(_demoIndex + 1) % DemoTracks.Length];
        np.NextTitle = nextTrack.Title;
        np.NextArtist = nextTrack.Artist;
        np.QueueCount = 2;

        Apply(np);
    }

    private void ExitApp()
    {
        _exiting = true;
        SavePlaylistLastPlayed();
        _requestHistory.SaveToFile();
        _requestStatsLog.SaveToFile();
        try { if (_outroSettingsForm != null && !_outroSettingsForm.IsDisposed) { _outroSettingsForm.Close(); _outroSettingsForm.Dispose(); } } catch { }

        try
        {
            _idleTimer.Stop();
            _relockTimer.Stop();
            _idleTimer.Dispose();
            _relockTimer.Dispose();
            StopTrayClickTimer();
            _trayClickTimer?.Dispose();
            _trayClickTimer = null;
            UiToast.InvokeTarget = null;
            _themeBroadcastWindow?.Dispose();
            _themeBroadcastWindow = null;
            _demoTimer?.Stop();
            _demoTimer?.Dispose();
            StopVideoTimer();
            if (_videoTimer != null)
            {
                _videoTimer.Dispose();
                _videoTimer = null;
            }
            ReleaseHotkeys();
            // 先关闭三个非模态窗口（快捷面板关闭时会提交音量/透明度，必须在播放器释放前完成）
            var editToolbar = _editToolbar; _editToolbar = null;
            var quickPanel = _quickPanel; _quickPanel = null;
            var liveConsole = _liveConsole; _liveConsole = null;
            var blacklistForm = _blacklistForm; _blacklistForm = null;
            var requestHistoryForm = _requestHistoryForm; _requestHistoryForm = null;
            var requestStatsForm = _requestStatsForm; _requestStatsForm = null;
            var localLibraryForm = _localLibraryForm; _localLibraryForm = null;
            var requestCommandForm = _requestCommandForm; _requestCommandForm = null;
            var playlistManagerForm = _playlistManagerForm; _playlistManagerForm = null;
            var remoteForm = _remoteForm; _remoteForm = null;
            try { remoteForm?.Close(); remoteForm?.Dispose(); } catch { }
            try { _remoteServer?.Dispose(); } catch { }
            _remoteServer = null;
            try { playlistManagerForm?.Close(); playlistManagerForm?.Dispose(); } catch { }
            try { requestCommandForm?.Close(); requestCommandForm?.Dispose(); } catch { }
            try { localLibraryForm?.Close(); localLibraryForm?.Dispose(); } catch { }
            try { requestStatsForm?.Close(); requestStatsForm?.Dispose(); } catch { }
            try { requestHistoryForm?.Close(); requestHistoryForm?.Dispose(); } catch { }
            try { blacklistForm?.Close(); blacklistForm?.Dispose(); } catch { }
            try { _localAudioServer?.Dispose(); } catch { }
            _localAudioServer = null;
            try { editToolbar?.Close(); editToolbar?.Dispose(); } catch { }
            try { quickPanel?.Close(); quickPanel?.Dispose(); } catch { }
            try { liveConsole?.Close(); liveConsole?.Dispose(); } catch { }
            try { _danmaku?.Dispose(); } catch { }
            try { _player?.Dispose(); } catch { }
            try { _taskbarLyrics?.Dispose(); } catch { }
            _taskbarLyrics = null;
            _service?.Dispose();
            StopOverlay();

            foreach (Form form in Application.OpenForms)
            {
                if (ReferenceEquals(form, _hud)) continue;
                try { form.Close(); } catch { }
            }

            _tray.Visible = false;
            _tray.Dispose();
            _menu.Dispose();
            _settings.X = _hud.Left;
            _settings.Y = _hud.Top;
            _settings.Save();
            _hud.Dispose();
            HudStylesRenderer.ReleaseResources();
        }
        catch (Exception ex)
        {
            Logger.Write("exit: " + ex.Message);
        }

        ExitThread();
    }
}

/// <summary>接收系统深浅色变更广播（WM_SETTINGCHANGE / WM_THEMECHANGED）的常驻轻量消息窗口，由 ExitApp 销毁。</summary>
internal sealed class ThemeBroadcastWindow : NativeWindow, IDisposable
{
    private readonly Action _callback;

    public ThemeBroadcastWindow(Action callback)
    {
        _callback = callback;
        CreateHandle(new CreateParams { Caption = "MusicToppinThemeNotify", Style = 0, ExStyle = 0 });
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_SETTINGCHANGE = 0x001A;
        const int WM_THEMECHANGED = 0x031A;
        if (m.Msg == WM_SETTINGCHANGE || m.Msg == WM_THEMECHANGED)
        {
            try { _callback?.Invoke(); } catch { }
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        try { if (Handle != IntPtr.Zero) DestroyHandle(); } catch { }
    }
}
