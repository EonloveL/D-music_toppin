using Microsoft.Win32;

namespace MusicToppin;

/// <summary>
/// 设置存注册表（HKCU），避免额外 JSON 依赖，也让产物保持几十 KB。
/// 默认「锁定」= 鼠标穿透：打游戏时准星扫过浮窗不会吞掉点击。
/// </summary>
internal sealed class AppSettings
{
    private const string KeyPath = @"Software\MusicToppin";
    private const int CurrentSchema = 7;

    public int X = -1;
    public int Y = -1;
    public bool Green;
    public bool Locked = true;

    /// <summary>卡片样式：0=击杀播报, 1=极简, 2=环状毛玻璃, 3=守望先锋模式, 4=黑胶卡片, 5..12=扩展样式。</summary>
    public int Style;

    public bool Compact
    {
        get { return Style == 1; }
    }

    public bool Ring
    {
        get { return Style == 2; }
    }

    public bool AutoStart;
    public bool Visible = true;
    public bool Hotkeys = true;

    /// <summary>自定义的锁定/解锁快捷键（如 "Ctrl+Alt+F9"）；空 = 自动挑选。</summary>
    public string Hotkey = "";
    public bool WizardShown;

    /// <summary>更新清单地址（留空则用编译期默认值）。</summary>
    public string UpdateUrl = "";

    /// <summary>启动时是否自动检查更新。</summary>
    public bool UpdateCheckOnStart = true;

    /// <summary>弹幕点歌：上次连接的直播间号（0 = 未配置）。</summary>
    public int LiveRoomId;

    /// <summary>启动时是否自动重连上次的直播间。</summary>
    public bool LiveAutoConnect = true;

    /// <summary>点歌/播放时是否弹 Windows 气泡（默认关闭：直播中弹窗会干扰键鼠输入）。</summary>
    public bool LiveToast;

    /// <summary>在直播画面（浏览器源）顶部显示付费留言（醒目留言 / SC）。</summary>
    public bool SuperChatEnabled = true;

    /// <summary>付费留言里的「点歌 歌名」也接受（自动插队优先播放）。</summary>
    public bool SuperChatRequest = true;

    /// <summary>本场送过礼物 / 上舰的观众，下一次成功点歌自动插队（单次消耗，默认开启）。</summary>
    public bool GiftPriorityEnabled = true;

    /// <summary>内置播放器音量（0-100）。默认 60，避免直播时盖过游戏/人声。</summary>
    public int PlayerVolume = 60;

    /// <summary>视频点播（BV）独立音量：-1 = 跟随点歌音量（默认），0–200 = 独立音量百分比（>100% 走软件增益）。</summary>
    public int VideoVolume = VideoVolumePolicy.FollowPlayerVolume;

    /// <summary>响度均衡（Web Audio 动态压限 + 适度增益，默认关闭）。仅作用于应用内播放器音频。</summary>
    public bool LoudnessNormalize;

    /// <summary>点歌播放器输出设备（Chromium 设备 id；空 = 跟随系统默认）。</summary>
    public string PlayerOutputDevice = "";
    public string PlayerOutputDeviceName = "";

    /// <summary>视频点播的声音：1 = 跟随视频（音画同步），0 = 走应用播放器（默认，确保 OBS 有声）。</summary>
    public int VideoAudio;

    /// <summary>视频小窗缓存画质：16 = 360P 省流，32 = 480P 标清，64 = 720P 高清（默认）。</summary>
    public int VideoQuality = 64;
    /// <summary>局域网手机遥控：默认关闭（token 不落盘，每次启动重新生成）。</summary>
    public bool RemoteControlEnabled;
    /// <summary>是否已确认首次开启局域网遥控的安全与防火墙提示。</summary>
    public bool RemoteControlConfirmed;
    /// <summary>上次选择的局域网 IPv4 绑定地址（失效自动回退）。</summary>
    public string RemoteControlBindIp = "";

    /// <summary>是否允许 BV 视频点播（弹幕点歌 BV / 手动 BV 测试）。默认开启。</summary>
    public bool VideoRequestEnabled = true;

    /// <summary>守望先锋模式主题：none / siamese / dachshund / devon / spring / xmas / halloween / midautumn / valentine。默认 siamese。</summary>
    public string LyricsTheme = "siamese";

    /// <summary>是否在浏览器源叠层显示歌词（Style 1 极简除外）。默认开启。</summary>
    public bool LyricsEnabled = true;

    /// <summary>界面主题模式：0=深色（默认），1=浅色，2=跟随系统。</summary>
    public int UiThemeMode;

    /// <summary>禁歌黑名单开关（默认开启，空名单零影响）。</summary>
    public bool BlacklistEnabled = true;
    /// <summary>黑名单是否对付费留言（SC）点歌生效（默认开启）。</summary>
    public bool BlacklistApplyToSuperChat = true;
    /// <summary>黑名单是否对本地测试点歌生效（默认关闭，方便测试链路）。</summary>
    public bool BlacklistApplyToLocalTest;
    /// <summary>黑名单拦截时是否在浏览器源画面显示温和提示（默认开启，3 秒节流）。</summary>
    public bool BlacklistOverlayHint = true;
    /// <summary>严格防重复点同一首歌（跨关键词/跨平台查重，默认关闭）。</summary>
    public bool StrictSongDedupe;
    /// <summary>单曲时长上限（分钟，0 = 不限制，自定义范围 1–120）。</summary>
    public int MaxSongDurationMinutes;
    /// <summary>单曲时长上限是否对付费留言（SC）点歌生效（默认关闭）。</summary>
    public bool MaxDurationApplyToSuperChat;
    /// <summary>单曲时长上限是否对本地测试/遥控点歌生效（默认关闭）。</summary>
    public bool MaxDurationApplyToLocalTest;
    /// <summary>自定义主点歌触发词（留空 = 默认「点歌 / 點歌」）。</summary>
    public string RequestPrimaryCommand = "";
    /// <summary>额外点歌别名（竖线分隔，最多 5 个）。</summary>
    public string RequestCommandAliases = "";

    /// <summary>本地曲库模式：0=在线优先失败本地兜底（默认），1=本地优先找不到再走在线，2=仅用本地曲库。</summary>
    public int LocalLibraryMode;
    /// <summary>指定平台（wy/qq）失败时也允许本地兜底（默认关闭）。</summary>
    public bool LocalFallbackExplicitPlatform;
    /// <summary>扫描本地目录时是否包含子文件夹（默认开启）。</summary>
    public bool LocalLibraryIncludeSubdirs = true;
    /// <summary>黑胶斜探方向：0=自动（默认），1=左上，2=右上，3=左下，4=右下。</summary>
    public int VinylPeekDirection;
    /// <summary>已添加的本地音乐文件夹（以 '|' 分隔存储）。</summary>
    public string LocalLibraryFoldersRaw = "";

    public List<string> GetLocalLibraryFolders()
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(LocalLibraryFoldersRaw)) return list;
        foreach (var part in LocalLibraryFoldersRaw.Split(new[] { '|', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var p = part.Trim();
            if (p.Length == 0) continue;
            if (!list.Exists(x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase))) list.Add(p);
        }
        return list;
    }

    public void SetLocalLibraryFolders(IEnumerable<string> folders)
    {
        var list = new List<string>();
        if (folders != null)
        {
            foreach (var raw in folders)
            {
                var p = (raw ?? "").Trim();
                if (p.Length == 0) continue;
                if (!list.Exists(x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase))) list.Add(p);
            }
        }
        LocalLibraryFoldersRaw = string.Join("|", list);
    }

    /// <summary>任务栏歌词条：默认关闭；用户开启后持久化，下次启动继续生效。</summary>
    public bool TaskbarLyricsEnabled;

    /// <summary>任务栏歌词显示器：0=主屏，1=鼠标所在屏，2=所有屏幕。</summary>
    public int TaskbarLyricsMonitor;
    /// <summary>任务栏歌词宽度：0=自动铺满空白区，否则像素宽度 200-900（菜单预设 360/480/600/760）。</summary>
    public int TaskbarLyricsWidth;
    /// <summary>任务栏歌词在空白区内的对齐：0=居中，1=靠左，2=靠右。</summary>
    public int TaskbarLyricsAlign;
    /// <summary>任务栏歌词不透明度 40-100。</summary>
    public int TaskbarLyricsOpacity = 100;
    /// <summary>任务栏歌词是否点击穿透（默认开启，不挡任务栏操作）。</summary>
    public bool TaskbarLyricsClickThrough = true;

    /// <summary>浏览器源歌词字号缩放（80-160，百分比）。</summary>
    public int LyricFontScale = 100;
    /// <summary>全局歌词最大宽度（240-1200 像素）。</summary>
    public int LyricWidth = 480;
    /// <summary>歌词卡片圆角（0-32 像素）。</summary>
    public int LyricRadius = 18;
    /// <summary>歌词动画：0=无，1=淡入，2=滚动，3=逐字高亮。</summary>
    public int LyricAnimation;

    /// <summary>守望先锋对位：圆环直径（1920×1080 画布像素），默认 104。</summary>
    public int OverlayRingSize = 104;

    /// <summary>守望先锋对位：圆环中心 Y（1920×1080 画布像素），默认 925。</summary>
    public int OverlayRingY = 925;

    /// <summary>守望先锋模式宠物整体上下偏移（px，正数=下移）。</summary>
    public const int PetOffsetDefault = 20;

    public int OverlayPetOffset = PetOffsetDefault;

    /// <summary>叠加层上次用的端口（0 = 没记录）。</summary>
    public int OverlayPort;

    /// <summary>击杀互动：屏幕区域模板匹配（不 OCR）。</summary>
    public bool KillInteraction;

    /// <summary>击杀提示屏幕区域（x,y,w,h）；空 = 未框选。</summary>
    public string KillRegion = "";

    /// <summary>击杀模板匹配阈值（百分比 50-99）。</summary>
    public int KillThreshold = 80;

    /// <summary>音乐律动：宠物呼吸/节拍脉冲跟随音乐 BPM。</summary>
    public bool BeatSync = true;

    /// <summary>Spotify Developer App 的 Client ID（PKCE，无 Secret）。</summary>
    public string SpotifyClientId = "";

    /// <summary>Spotify refresh token（DPAPI 加密保存）。</summary>
    public string SpotifyRefreshToken = "";

    /// <summary>守望先锋浏览器源显示点歌列表（桌面浮窗不显示）。</summary>
    public bool QueueListEnabled;
    public bool OverlayHudPosSync;

    /// <summary>点歌列表位置：tl / tr / bl / br。</summary>
    public string QueueListCorner = "tr";

    /// <summary>点歌列表大小（百分比 60-180）。</summary>
    public int QueueListScale = 100;

    /// <summary>弹幕点歌权限：0 = 所有人，1 = 粉丝团灯牌或舰长（默认），2 = 仅舰长，3 = 关闭。</summary>
    public int RequestPolicy = 1;

    /// <summary>
    /// 弹幕切歌模式：0 = 所有人（无鉴权直切），1 = 仅点歌人（默认，房管/点歌人直切、观众投票关），
    /// 2 = 仅房管（房管/点歌人直切、开启观众投票），3 = 关闭（切歌与投票全关）。
    /// </summary>
    public int SkipPolicy = 1;

    /// <summary>兼容旧注册表保留字段：v1.11.6 起观众投票是否开启由切歌模式决定（IsVoteSkipActive(SkipPolicy)），不再读取此开关。</summary>
    public bool VoteSkipEnabled;

    /// <summary>投票切歌通过票数。</summary>
    public int VoteSkipThreshold = 5;

    /// <summary>每个点歌人在队列中的最大歌曲数（包含正在播放）；0 = 不限，默认 3。</summary>
    public int MaxPerRequester = 3;

    /// <summary>点歌人不在直播间（按近期互动估算）时，播放前跳过其歌曲。默认开启，未连接/未开播不跳。</summary>
    public bool SkipWhenRequesterAway = true;

    /// <summary>多久没有进场/弹幕/礼物/互动视为离开（分钟，3-120）。默认 30（用户指定）。</summary>
    public int RequesterAwayMinutes = 30;


    /// <summary>弹幕撤回队列权限：0 = 所有人，1 = 仅本人（默认，房管可撤全部），2 = 关闭。</summary>
    public int RemovePolicy = 1;

    /// <summary>是否允许发送系统媒体键（上一首/下一首）。关闭后只影响外部播放器的切歌，不影响点歌。</summary>
    public bool DisableMediaKeys;

    /// <summary>默认歌单来源：0 = 未设置，1 = 网易云，2 = QQ 音乐（二选一）。</summary>
    public int DefaultPlaylistSource;

    /// <summary>默认歌单是否启用（导入后自动开，可手动暂停）。</summary>
    public bool DefaultPlaylistEnabled;

    public string NeteasePlaylistId = "";
    public string NeteasePlaylistName = "";
    public string QQPlaylistId = "";
    public string QQPlaylistName = "";
    /// <summary>多歌单列表序列化（最多 10 个，平台|ID|Base64歌单名，换行分隔）。</summary>
    public string MultiPlaylistRaw = "";
    /// <summary>是否已执行过多歌单初始化/旧单歌单迁移（用于区分「从未迁移」与「用户主动清空列表」，F-M2）。</summary>
    public bool MultiPlaylistInitialized;
    /// <summary>默认歌单轮播模式：0=顺序播放，1=随机洗牌，2=时间权重随机（默认）。</summary>
    public int PlaylistPlayMode = (int)MusicToppin.PlaylistPlayMode.TimeWeightedRandom;
    /// <summary>是否启用定时换歌单（惰性判定，默认关闭）。</summary>
    public bool PlaylistScheduleEnabled;
    /// <summary>定时换歌单规则序列化（最多 4 条，分钟数|目标Key，换行分隔）。</summary>
    public string PlaylistScheduleRaw = "";

    /// <summary>下播感谢模式背景图片路径（空 = 默认夜空渐变；下播开启状态本身永不落盘）。</summary>
    public string OutroBgPath = "";
    /// <summary>下播感谢主标题。</summary>
    public string OutroTitle = OutroPolicy.DefaultTitle;
    /// <summary>下播感谢正文（支持换行）。</summary>
    public string OutroMessage = OutroPolicy.DefaultMessage;
    /// <summary>下播感谢 UI 风格：0=苹果液态玻璃，1=复古影院剧场，2=深夜黑胶电台，3=全画幅留白，4=日系明信片/拍立得。</summary>
    public int OutroStyle;

    /// <summary>网易云登录 cookie（MUSIC_U 等；空 = 游客）。</summary>
    public string NeteaseCookie = "";
    public string NeteaseNick = "";

    /// <summary>QQ 音乐登录 cookie + uin（空 = 只能搜索不能播）。</summary>
    public string QQMusicCookie = "";
    public string QQMusicUin = "";
    public string QQMusicNick = "";
    /// <summary>用户主动退出/停用 QQ 客户端会话后，不再自动导入。</summary>
    public bool QQMusicClientDisabled;

    /// <summary>是否开启浏览器源叠加层（给 OBS 用，桌面浮窗可以隐藏）。</summary>
    public bool Overlay;

    /// <summary>把浮窗移到屏幕外（配合只能做窗口采集的直播软件）。</summary>
    public bool CaptureOffscreen;

    /// <summary>遮挡模式：浮窗压在其它窗口后面（主播看不到，窗口采集仍可抓到）。</summary>
    public bool CaptureOccluded;
    public int Schema;

    /// <summary>弹幕会话刷新间隔（秒，0 = 关闭）。B 站 token 久了会静默失效，定期换连接。</summary>
    public int SessionRefreshSeconds = 300;

    /// <summary>B 站登录（SESSDATA 等），部分房间只给登录用户下发弹幕。</summary>
    public string BilibiliCookie = "";
    public string BilibiliUid = "";
    public string BilibiliNick = "";

    // 颜色（ARGB），默认值与设计稿一致
    public int AccentColor = unchecked((int)0xFFFF3B30);
    public int TitleColor = unchecked((int)0xFFF5F8FC);
    public int ArtistColor = unchecked((int)0xFF9FB0C6);
    public int CardColor = unchecked((int)0xF60E1117);

    /// <summary>背景不透明度（10~100），默认 96 接近不透明。</summary>
    public int CardOpacity = 96;

    /// <summary>位置锚点：空=自由拖动；tl/tr/bl/br/center=自动贴边。</summary>
    public string Anchor = "";
    public bool Migrated;

    /// <summary>一套默认值（用于「恢复默认颜色」）。</summary>
    public static AppSettings Default()
    {
        return new AppSettings();
    }

    public static AppSettings Load()
    {
        var s = new AppSettings();
        var legacyLyrics = -1;
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(KeyPath))
            {
                if (key == null) return s;
                var existingUserRegistry = key.ValueCount > 0 || key.SubKeyCount > 0;
                s.X = ReadInt(key, "X", -1);
                s.Y = ReadInt(key, "Y", -1);
                s.Green = ReadInt(key, "Green", 0) == 1;
                s.Locked = ReadInt(key, "Locked", 1) == 1;
                s.Style = ReadInt(key, "Style", ReadInt(key, "Compact", 0) == 1 ? 1 : 0);
                if (s.Style < 0 || s.Style > HudStyleInfo.MaxStyle) s.Style = 0;
                s.AutoStart = ReadInt(key, "AutoStart", 0) == 1;
                s.Visible = ReadInt(key, "Visible", 1) == 1;
                s.Hotkeys = ReadInt(key, "Hotkeys", 1) == 1;
                s.Hotkey = ReadString(key, "Hotkey", "");
                s.WizardShown = ReadInt(key, "WizardShown", 0) == 1;
                s.UpdateUrl = ReadString(key, "UpdateUrl", "");
                s.UpdateCheckOnStart = ReadInt(key, "UpdateCheckOnStart", 1) == 1;
                s.LiveRoomId = ReadInt(key, "LiveRoomId", 0);
                s.LiveAutoConnect = ReadInt(key, "LiveAutoConnect", 1) == 1;
                s.LiveToast = ReadInt(key, "LiveToast", 0) == 1;
                s.SuperChatEnabled = ReadInt(key, "SuperChatEnabled", 1) == 1;
                s.SuperChatRequest = ReadInt(key, "SuperChatRequest", 1) == 1;
                s.GiftPriorityEnabled = ReadInt(key, "GiftPriorityEnabled", 1) == 1;
                s.PlayerVolume = ReadInt(key, "PlayerVolume", 60);
                s.VideoVolume = VideoVolumePolicy.ClampSetting(ReadInt(key, "VideoVolume", VideoVolumePolicy.FollowPlayerVolume));
                s.LoudnessNormalize = ReadInt(key, "LoudnessNormalize", 0) == 1;
                s.PlayerOutputDevice = ReadString(key, "PlayerOutputDevice", "");
                s.PlayerOutputDeviceName = ReadString(key, "PlayerOutputDeviceName", "");
                s.VideoAudio = ReadInt(key, "VideoAudio", 0);
                s.VideoQuality = Bilibili.ClampVideoQuality(ReadInt(key, "VideoQuality", 64));
                s.RemoteControlEnabled = ReadInt(key, "RemoteControlEnabled", 0) == 1;
                s.RemoteControlConfirmed = ReadInt(key, "RemoteControlConfirmed", 0) == 1;
                s.RemoteControlBindIp = ReadString(key, "RemoteControlBindIp", "");
                s.VideoRequestEnabled = ReadInt(key, "VideoRequestEnabled", 1) == 1;
                legacyLyrics = ReadInt(key, "LyricsOverlayEnabled", -1);
                s.LyricsTheme = ReadString(key, "LyricsTheme", "siamese");
                s.LyricsEnabled = ReadInt(key, "LyricsEnabled", 1) == 1;
                s.UiThemeMode = Math.Max(0, Math.Min(2, ReadInt(key, "UiThemeMode", 0)));
                s.BlacklistEnabled = ReadInt(key, "BlacklistEnabled", 1) == 1;
                s.BlacklistApplyToSuperChat = ReadInt(key, "BlacklistApplyToSuperChat", 1) == 1;
                s.BlacklistApplyToLocalTest = ReadInt(key, "BlacklistApplyToLocalTest", 0) == 1;
                s.BlacklistOverlayHint = ReadInt(key, "BlacklistOverlayHint", 1) == 1;
                s.StrictSongDedupe = ReadInt(key, "StrictSongDedupe", 0) == 1;
                s.MaxSongDurationMinutes = SongDurationLimit.ClampMinutes(ReadInt(key, "MaxSongDurationMinutes", 0));
                s.MaxDurationApplyToSuperChat = ReadInt(key, "MaxDurationApplyToSuperChat", 0) == 1;
                s.MaxDurationApplyToLocalTest = ReadInt(key, "MaxDurationApplyToLocalTest", 0) == 1;
                s.RequestPrimaryCommand = ReadString(key, "RequestPrimaryCommand", "");
                s.RequestCommandAliases = ReadString(key, "RequestCommandAliases", "");
                s.LocalLibraryMode = Math.Max(0, Math.Min(2, ReadInt(key, "LocalLibraryMode", 0)));
                s.LocalFallbackExplicitPlatform = ReadInt(key, "LocalFallbackExplicitPlatform", 0) == 1;
                s.LocalLibraryIncludeSubdirs = ReadInt(key, "LocalLibraryIncludeSubdirs", 1) == 1;
                s.VinylPeekDirection = Math.Max(0, Math.Min(4, ReadInt(key, "VinylPeekDirection", 0)));
                s.LocalLibraryFoldersRaw = ReadString(key, "LocalLibraryFoldersRaw", "");
                s.TaskbarLyricsEnabled = ReadInt(key, "TaskbarLyricsEnabled", 0) == 1;
                s.TaskbarLyricsMonitor = Math.Max(0, Math.Min(2, ReadInt(key, "TaskbarLyricsMonitor", 0)));
                s.TaskbarLyricsWidth = Math.Max(0, Math.Min(900, ReadInt(key, "TaskbarLyricsWidth", 0)));
                s.TaskbarLyricsAlign = Math.Max(0, Math.Min(2, ReadInt(key, "TaskbarLyricsAlign", 0)));
                s.TaskbarLyricsOpacity = Math.Max(40, Math.Min(100, ReadInt(key, "TaskbarLyricsOpacity", 100)));
                s.TaskbarLyricsClickThrough = ReadInt(key, "TaskbarLyricsClickThrough", 1) == 1;
                s.LyricFontScale = Math.Max(80, Math.Min(160, ReadInt(key, "LyricFontScale", 100)));
                s.LyricWidth = Math.Max(240, Math.Min(1200, ReadInt(key, "LyricWidth", 480)));
                s.LyricRadius = Math.Max(0, Math.Min(32, ReadInt(key, "LyricRadius", 18)));
                s.LyricAnimation = Math.Max(0, Math.Min(3, ReadInt(key, "LyricAnimation", 0)));
                s.OverlayRingSize = Math.Max(80, Math.Min(140, ReadInt(key, "OverlayRingSize", 104)));
                s.OverlayRingY = Math.Max(820, Math.Min(1020, ReadInt(key, "OverlayRingY", 925)));
                s.OverlayPetOffset = Math.Max(-80, Math.Min(80, ReadInt(key, "OverlayPetOffset", PetOffsetDefault)));
                s.OverlayPort = ReadInt(key, "OverlayPort", 0);
                s.KillInteraction = ReadInt(key, "KillInteraction", 0) == 1;
                s.KillRegion = ReadString(key, "KillRegion", "");
                s.KillThreshold = Math.Max(50, Math.Min(99, ReadInt(key, "KillThreshold", 80)));
                s.BeatSync = ReadInt(key, "BeatSync", 1) == 1;
                s.SpotifyClientId = ReadString(key, "SpotifyClientId", "");
                s.SpotifyRefreshToken = Secrets.Unprotect(ReadString(key, "SpotifyRefreshToken", ""));
                s.QueueListEnabled = ReadInt(key, "QueueListEnabled", 0) == 1;
                s.OverlayHudPosSync = ReadInt(key, "OverlayHudPosSync", 0) == 1;
                s.QueueListCorner = ReadString(key, "QueueListCorner", "tr");
                s.QueueListScale = Math.Max(60, Math.Min(180, ReadInt(key, "QueueListScale", 100)));

                s.SkipPolicy = ReadInt(key, "SkipPolicy", 1);
                s.RequestPolicy = ReadInt(key, "RequestPolicy", 1);
                if (s.SkipPolicy < 0 || s.SkipPolicy > 3) s.SkipPolicy = 1;
                if (s.RequestPolicy < 0 || s.RequestPolicy > 3) s.RequestPolicy = 1;
                s.RemovePolicy = ReadInt(key, "RemovePolicy", 1);
                s.VoteSkipEnabled = ReadInt(key, "VoteSkipEnabled", 0) == 1; // 仅兼容读取，逻辑不再使用
                s.VoteSkipThreshold = Math.Max(2, Math.Min(20, ReadInt(key, "VoteSkipThreshold", 5)));
                s.MaxPerRequester = Math.Max(0, Math.Min(50, ReadInt(key, "MaxPerRequester", 3)));
                s.SkipWhenRequesterAway = ReadInt(key, "SkipWhenRequesterAway", 1) == 1;
                s.RequesterAwayMinutes = Math.Max(3, Math.Min(120, ReadInt(key, "RequesterAwayMinutes", 30)));
                s.DisableMediaKeys = ReadInt(key, "DisableMediaKeys", 0) == 1;
                s.DefaultPlaylistSource = ReadInt(key, "DefaultPlaylistSource", 0);
                if (s.DefaultPlaylistSource < 0 || s.DefaultPlaylistSource > 2) s.DefaultPlaylistSource = 0;
                s.DefaultPlaylistEnabled = ReadInt(key, "DefaultPlaylistEnabled", 0) == 1;
                s.NeteasePlaylistId = ReadString(key, "NeteasePlaylistId", "");
                s.NeteasePlaylistName = ReadString(key, "NeteasePlaylistName", "");
                s.QQPlaylistId = ReadString(key, "QQPlaylistId", "");
                s.QQPlaylistName = ReadString(key, "QQPlaylistName", "");
                s.MultiPlaylistRaw = ReadString(key, "MultiPlaylistRaw", "");
                s.MultiPlaylistInitialized = ReadInt(key, "MultiPlaylistInitialized", 0) == 1;
                var storedPlaylistMode = ReadInt(key, "PlaylistPlayMode", -1);
                s.PlaylistPlayMode = PlaylistDefaults.ResolvePlaylistMode(
                    existingUserRegistry,
                    storedPlaylistMode >= 0 ? (int?)storedPlaylistMode : null);
                s.PlaylistScheduleEnabled = ReadInt(key, "PlaylistScheduleEnabled", 0) == 1;
                s.PlaylistScheduleRaw = ReadString(key, "PlaylistScheduleRaw", "");
                s.OutroBgPath = ReadString(key, "OutroBgPath", "");
                s.OutroTitle = OutroPolicy.SanitizeTitle(ReadString(key, "OutroTitle", OutroPolicy.DefaultTitle));
                s.OutroMessage = OutroPolicy.SanitizeMessage(ReadString(key, "OutroMessage", OutroPolicy.DefaultMessage));
                s.OutroStyle = OutroPolicy.ClampOutroStyle(ReadInt(key, "OutroStyle", 0));
                s.SessionRefreshSeconds = ReadInt(key, "SessionRefreshSeconds", 300);
                s.BilibiliCookie = Secrets.Unprotect(ReadString(key, "BilibiliCookie", ""));
                s.BilibiliUid = ReadString(key, "BilibiliUid", "");
                s.BilibiliNick = ReadString(key, "BilibiliNick", "");
                s.NeteaseCookie = Secrets.Unprotect(ReadString(key, "NeteaseCookie", ""));
                s.NeteaseNick = ReadString(key, "NeteaseNick", "");
                s.QQMusicCookie = Secrets.Unprotect(ReadString(key, "QQMusicCookie", ""));
                s.QQMusicUin = ReadString(key, "QQMusicUin", "");
                s.QQMusicNick = ReadString(key, "QQMusicNick", "");
                s.QQMusicClientDisabled = ReadInt(key, "QQMusicClientDisabled", 0) == 1;
                s.Overlay = ReadInt(key, "Overlay", 0) == 1;
                s.CaptureOffscreen = ReadInt(key, "CaptureOffscreen", 0) == 1;
                s.CaptureOccluded = ReadInt(key, "CaptureOccluded", 0) == 1;
                s.Schema = ReadInt(key, "Schema", 0);
                s.AccentColor = ReadInt(key, "AccentColor", unchecked((int)0xFFFF3B30));
                s.TitleColor = ReadInt(key, "TitleColor", unchecked((int)0xFFF5F8FC));
                s.ArtistColor = ReadInt(key, "ArtistColor", unchecked((int)0xFF9FB0C6));
                s.CardColor = ReadInt(key, "CardColor", unchecked((int)0xF60E1117));
                s.CardOpacity = ReadInt(key, "CardOpacity", 96);
                var anchorValue = key.GetValue("Anchor") as string;
                s.Anchor = anchorValue ?? "";
            }
        }
        // 读取中途异常时不能迁移：此时 s 是半成品，Save 会用默认值覆写注册表
        catch { return s; }

        // v1.5：独立歌词叠层并入「守望先锋模式」样式。开过歌词叠层的用户一次性迁到 Style=3，
        // 落盘成功后再删旧键，避免「键删了但新值没存」或「反复强制切回样式 3」。
        var legacyDelete = legacyLyrics >= 0;
        if (legacyDelete)
        {
            if (legacyLyrics == 1) s.Style = 3;
            Logger.Write("legacy lyrics migrated: style=" + s.Style);
            // Schema 迁移块随后会 Save；只有 Schema 已最新时才需要这里单独落盘
            if (s.Schema >= CurrentSchema) s.Save();
        }

        // 旧版本默认是可交互的，升级后统一改成穿透，避免打游戏被吞点击
        if (s.Schema < CurrentSchema)
        {
            if (s.Schema < 2)
            {
                s.Locked = true;
                s.Hotkeys = true;
                s.Migrated = true;
            }

            // 旧版默认「跟随视频」，OBS 浏览器源可能不允许带声自动播放；升级后先保证有声
            if (s.Schema < 3) s.VideoAudio = 0;

            // v1.3：切歌权限新增「仅房管」；旧版 2 = 关闭，映射到新版 3，避免升级后反而放宽权限。
            // 旧版默认 0 = 所有人，升级后改成推荐值 1（普通观众只能切自己点的，房管可切全部）。
            if (s.Schema < 4)
            {
                if (s.SkipPolicy == 2) s.SkipPolicy = 3;
                else if (s.SkipPolicy == 0) s.SkipPolicy = 1;
            }

            // v1.11.6：切歌四档与投票开关关系按用户确认规则固定（仅房管开投票、仅点歌人关投票、关闭全禁、所有人无鉴权）；
            // 从 Schema<6 升级的原「所有人」收紧为默认「仅点歌人」，Schema 6 用户保留已选档位。
            DanmakuPermissions.MigrateSkipPolicyForSchema7(s.Schema, ref s.SkipPolicy);

            // v1.4：旧 Compact 已在读取时映射成 Style；这里统一落盘
            Logger.Write("settings migrated: style=" + s.Style + " request=" + s.RequestPolicy +
                         " skip=" + s.SkipPolicy + " remove=" + s.RemovePolicy);
            s.Save();
        }

        if (legacyDelete)
        {
            try
            {
                using (var wkey = Registry.CurrentUser.OpenSubKey(KeyPath, true))
                {
                    if (wkey != null) wkey.DeleteValue("LyricsOverlayEnabled", false);
                }
            }
            catch { }
        }

        return s;
    }

    private static int ReadInt(RegistryKey key, string name, int fallback)
    {
        try
        {
            var v = key.GetValue(name);
            if (v is int) return (int)v;
        }
        catch { }
        return fallback;
    }

    private static string ReadString(RegistryKey key, string name, string fallback)
    {
        try
        {
            var value = key.GetValue(name) as string;
            if (value != null) return value;
        }
        catch { }
        return fallback;
    }

    private static void WriteInt(RegistryKey key, string name, int value)
    {
        try { key.SetValue(name, value, RegistryValueKind.DWord); } catch { }
    }

    private static void WriteString(RegistryKey key, string name, string value)
    {
        try { key.SetValue(name, value ?? "", RegistryValueKind.String); } catch { }
    }

    /// <summary>验证口令配置两个键是否真实落盘（Save 内部逐条吞异常，需回读确认写入未失败）。</summary>
    public bool VerifyCommandSettingsSaved()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(KeyPath, false))
            {
                if (key == null) return false;
                var p = ReadString(key, "RequestPrimaryCommand", null);
                var a = ReadString(key, "RequestCommandAliases", null);
                return p != null && a != null &&
                       string.Equals(p, RequestPrimaryCommand ?? "", StringComparison.Ordinal) &&
                       string.Equals(a, RequestCommandAliases ?? "", StringComparison.Ordinal);
            }
        }
        catch { return false; }
    }

    /// <summary>回读校验遥控开关/确认标记/绑定地址确实落盘（写盘失败时供调用方回滚）。</summary>
    public bool VerifyRemoteControlSettingsSaved()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(KeyPath, false))
            {
                if (key == null) return false;
                var en = ReadInt(key, "RemoteControlEnabled", -1);
                var cf = ReadInt(key, "RemoteControlConfirmed", -1);
                var ip = ReadString(key, "RemoteControlBindIp", null);
                return en == (RemoteControlEnabled ? 1 : 0) &&
                       cf == (RemoteControlConfirmed ? 1 : 0) &&
                       ip != null &&
                       string.Equals(ip, RemoteControlBindIp ?? "", StringComparison.Ordinal);
            }
        }
        catch { return false; }
    }

    /// <summary>回读校验响度均衡开关确实落盘（Save 内部吞写盘异常，失败时供调用方回滚）。</summary>
    public bool VerifyLoudnessNormalizeSettingSaved()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(KeyPath, false))
            {
                if (key == null) return false;
                return ReadInt(key, "LoudnessNormalize", -1) == (LoudnessNormalize ? 1 : 0);
            }
        }
        catch { return false; }
    }

    public void Save()
    {
        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(KeyPath))
            {
                if (key == null) return;
                WriteInt(key, "X", X);
                WriteInt(key, "Y", Y);
                WriteInt(key, "Green", Green ? 1 : 0);
                WriteInt(key, "Locked", Locked ? 1 : 0);
                WriteInt(key, "Style", Style);
                WriteInt(key, "Compact", Compact ? 1 : 0);
                WriteInt(key, "AutoStart", AutoStart ? 1 : 0);
                WriteInt(key, "Visible", Visible ? 1 : 0);
                WriteInt(key, "Hotkeys", Hotkeys ? 1 : 0);
                try { key.SetValue("Hotkey", Hotkey ?? "", RegistryValueKind.String); } catch { }
                WriteInt(key, "WizardShown", WizardShown ? 1 : 0);
                WriteInt(key, "UpdateCheckOnStart", UpdateCheckOnStart ? 1 : 0);
                WriteInt(key, "LiveRoomId", LiveRoomId);
                WriteInt(key, "LiveAutoConnect", LiveAutoConnect ? 1 : 0);
                WriteInt(key, "LiveToast", LiveToast ? 1 : 0);
                WriteInt(key, "SuperChatEnabled", SuperChatEnabled ? 1 : 0);
                WriteInt(key, "SuperChatRequest", SuperChatRequest ? 1 : 0);
                WriteInt(key, "GiftPriorityEnabled", GiftPriorityEnabled ? 1 : 0);
                WriteInt(key, "PlayerVolume", PlayerVolume);
                WriteInt(key, "VideoVolume", VideoVolumePolicy.ClampSetting(VideoVolume));
                WriteInt(key, "LoudnessNormalize", LoudnessNormalize ? 1 : 0);
                try { key.SetValue("PlayerOutputDevice", PlayerOutputDevice ?? "", RegistryValueKind.String); } catch { }
                try { key.SetValue("PlayerOutputDeviceName", PlayerOutputDeviceName ?? "", RegistryValueKind.String); } catch { }
                WriteInt(key, "VideoAudio", VideoAudio);
                WriteInt(key, "VideoQuality", Bilibili.ClampVideoQuality(VideoQuality));
                WriteInt(key, "RemoteControlEnabled", RemoteControlEnabled ? 1 : 0);
                WriteInt(key, "RemoteControlConfirmed", RemoteControlConfirmed ? 1 : 0);
                WriteString(key, "RemoteControlBindIp", RemoteControlBindIp ?? "");
                WriteInt(key, "VideoRequestEnabled", VideoRequestEnabled ? 1 : 0);
                try { key.SetValue("LyricsTheme", LyricsTheme ?? "siamese", RegistryValueKind.String); } catch { }
                WriteInt(key, "LyricsEnabled", LyricsEnabled ? 1 : 0);
                WriteInt(key, "UiThemeMode", Math.Max(0, Math.Min(2, UiThemeMode)));
                WriteInt(key, "BlacklistEnabled", BlacklistEnabled ? 1 : 0);
                WriteInt(key, "BlacklistApplyToSuperChat", BlacklistApplyToSuperChat ? 1 : 0);
                WriteInt(key, "BlacklistApplyToLocalTest", BlacklistApplyToLocalTest ? 1 : 0);
                WriteInt(key, "BlacklistOverlayHint", BlacklistOverlayHint ? 1 : 0);
                WriteInt(key, "StrictSongDedupe", StrictSongDedupe ? 1 : 0);
                WriteInt(key, "MaxSongDurationMinutes", SongDurationLimit.ClampMinutes(MaxSongDurationMinutes));
                WriteInt(key, "MaxDurationApplyToSuperChat", MaxDurationApplyToSuperChat ? 1 : 0);
                WriteInt(key, "MaxDurationApplyToLocalTest", MaxDurationApplyToLocalTest ? 1 : 0);
                WriteString(key, "RequestPrimaryCommand", RequestPrimaryCommand ?? "");
                WriteString(key, "RequestCommandAliases", RequestCommandAliases ?? "");
                WriteInt(key, "LocalLibraryMode", Math.Max(0, Math.Min(2, LocalLibraryMode)));
                WriteInt(key, "LocalFallbackExplicitPlatform", LocalFallbackExplicitPlatform ? 1 : 0);
                WriteInt(key, "LocalLibraryIncludeSubdirs", LocalLibraryIncludeSubdirs ? 1 : 0);
                WriteInt(key, "VinylPeekDirection", Math.Max(0, Math.Min(4, VinylPeekDirection)));
                WriteString(key, "LocalLibraryFoldersRaw", LocalLibraryFoldersRaw ?? "");
                WriteInt(key, "TaskbarLyricsEnabled", TaskbarLyricsEnabled ? 1 : 0);
                WriteInt(key, "TaskbarLyricsMonitor", TaskbarLyricsMonitor);
                WriteInt(key, "TaskbarLyricsWidth", TaskbarLyricsWidth);
                WriteInt(key, "TaskbarLyricsAlign", TaskbarLyricsAlign);
                WriteInt(key, "TaskbarLyricsOpacity", TaskbarLyricsOpacity);
                WriteInt(key, "TaskbarLyricsClickThrough", TaskbarLyricsClickThrough ? 1 : 0);
                WriteInt(key, "LyricFontScale", LyricFontScale);
                WriteInt(key, "LyricWidth", LyricWidth);
                WriteInt(key, "LyricRadius", LyricRadius);
                WriteInt(key, "LyricAnimation", LyricAnimation);
                WriteInt(key, "OverlayRingSize", OverlayRingSize);
                WriteInt(key, "OverlayRingY", OverlayRingY);
        WriteInt(key, "OverlayPetOffset", OverlayPetOffset);
                WriteInt(key, "OverlayPort", OverlayPort);
                WriteInt(key, "KillInteraction", KillInteraction ? 1 : 0);
                WriteString(key, "KillRegion", KillRegion ?? "");
                WriteInt(key, "KillThreshold", KillThreshold);
                WriteInt(key, "BeatSync", BeatSync ? 1 : 0);
                WriteString(key, "SpotifyClientId", SpotifyClientId ?? "");
                WriteString(key, "SpotifyRefreshToken", Secrets.Protect(SpotifyRefreshToken ?? ""));
                WriteInt(key, "QueueListEnabled", QueueListEnabled ? 1 : 0);
                WriteInt(key, "OverlayHudPosSync", OverlayHudPosSync ? 1 : 0);
                WriteString(key, "QueueListCorner", QueueListCorner ?? "tr");
                WriteInt(key, "QueueListScale", QueueListScale);
                WriteInt(key, "SkipPolicy", SkipPolicy);
                WriteInt(key, "VoteSkipEnabled", VoteSkipEnabled ? 1 : 0);
                WriteInt(key, "MaxPerRequester", MaxPerRequester);
                WriteInt(key, "SkipWhenRequesterAway", SkipWhenRequesterAway ? 1 : 0);
                WriteInt(key, "RequesterAwayMinutes", RequesterAwayMinutes);
                WriteInt(key, "VoteSkipThreshold", VoteSkipThreshold);
                WriteInt(key, "RequestPolicy", RequestPolicy);
                WriteInt(key, "RemovePolicy", RemovePolicy);
                WriteInt(key, "DisableMediaKeys", DisableMediaKeys ? 1 : 0);
                WriteInt(key, "DefaultPlaylistSource", DefaultPlaylistSource);
                WriteInt(key, "DefaultPlaylistEnabled", DefaultPlaylistEnabled ? 1 : 0);
                try { key.SetValue("NeteasePlaylistId", NeteasePlaylistId ?? "", RegistryValueKind.String); } catch { }
                try { key.SetValue("NeteasePlaylistName", NeteasePlaylistName ?? "", RegistryValueKind.String); } catch { }
                try { key.SetValue("QQPlaylistId", QQPlaylistId ?? "", RegistryValueKind.String); } catch { }
                try { key.SetValue("QQPlaylistName", QQPlaylistName ?? "", RegistryValueKind.String); } catch { }
                WriteString(key, "MultiPlaylistRaw", MultiPlaylistRaw ?? "");
                WriteInt(key, "MultiPlaylistInitialized", MultiPlaylistInitialized ? 1 : 0);
                WriteInt(key, "PlaylistPlayMode", Math.Max(0, Math.Min(2, PlaylistPlayMode)));
                WriteInt(key, "PlaylistScheduleEnabled", PlaylistScheduleEnabled ? 1 : 0);
                WriteString(key, "PlaylistScheduleRaw", PlaylistScheduleRaw ?? "");
                WriteString(key, "OutroBgPath", OutroBgPath ?? "");
                WriteString(key, "OutroTitle", OutroPolicy.SanitizeTitle(OutroTitle));
                WriteString(key, "OutroMessage", OutroPolicy.SanitizeMessage(OutroMessage));
                WriteInt(key, "OutroStyle", OutroPolicy.ClampOutroStyle(OutroStyle));
                WriteInt(key, "SessionRefreshSeconds", SessionRefreshSeconds);
                try { key.SetValue("BilibiliCookie", Secrets.Protect(BilibiliCookie ?? ""), RegistryValueKind.String); } catch { }
                try { key.SetValue("BilibiliUid", BilibiliUid ?? "", RegistryValueKind.String); } catch { }
                try { key.SetValue("BilibiliNick", BilibiliNick ?? "", RegistryValueKind.String); } catch { }
                try { key.SetValue("NeteaseCookie", Secrets.Protect(NeteaseCookie ?? ""), RegistryValueKind.String); } catch { }
                try { key.SetValue("NeteaseNick", NeteaseNick ?? "", RegistryValueKind.String); } catch { }
                try { key.SetValue("QQMusicCookie", Secrets.Protect(QQMusicCookie ?? ""), RegistryValueKind.String); } catch { }
                try { key.SetValue("QQMusicUin", QQMusicUin ?? "", RegistryValueKind.String); } catch { }
                try { key.SetValue("QQMusicNick", QQMusicNick ?? "", RegistryValueKind.String); } catch { }
                WriteInt(key, "QQMusicClientDisabled", QQMusicClientDisabled ? 1 : 0);
                WriteInt(key, "Overlay", Overlay ? 1 : 0);
                WriteInt(key, "CaptureOffscreen", CaptureOffscreen ? 1 : 0);
                WriteInt(key, "CaptureOccluded", CaptureOccluded ? 1 : 0);
                try { key.SetValue("UpdateUrl", UpdateUrl ?? "", RegistryValueKind.String); } catch { }
                WriteInt(key, "Schema", CurrentSchema);
                WriteInt(key, "AccentColor", AccentColor);
                WriteInt(key, "TitleColor", TitleColor);
                WriteInt(key, "ArtistColor", ArtistColor);
                WriteInt(key, "CardColor", CardColor);
                WriteInt(key, "CardOpacity", CardOpacity);
                try { key.SetValue("Anchor", Anchor ?? "", RegistryValueKind.String); } catch { }
            }
        }
        catch { }
    }

    public void ApplyAutoStart(bool enabled)
    {
        AutoStart = enabled;
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (key == null) return;
                if (enabled) key.SetValue("MusicToppin", "\"" + AppPaths.ExePath + "\"");
                else key.DeleteValue("MusicToppin", false);
            }
        }
        catch { }
    }
}

internal static class AppPaths
{
    public static string ExePath
    {
        get
        {
            try
            {
                var path = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                if (!string.IsNullOrEmpty(path)) return path;
            }
            catch { }
            return System.Windows.Forms.Application.ExecutablePath;
        }
    }
}
