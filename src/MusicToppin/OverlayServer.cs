using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MusicToppin;

/// <summary>给浏览器源用的数据快照。</summary>
internal sealed class OverlayState
{
    public string Title = "";
    public string Artist = "";
    public string Requester = "";
    public string CurrentPlatform = "";
    public string LyricsTheme = "siamese";
    /// <summary>是否在浏览器源叠层显示歌词（Style 1 极简除外）。</summary>
    public bool LyricsEnabled = true;
    /// <summary>歌词字号缩放（百分比）、全局歌词宽度、圆角、动画模式。</summary>
    public int LyricFontScale = 100;
    public int LyricWidth = 480;
    public int LyricRadius = 18;
    public int LyricAnimation;
    /// <summary>歌词行（全局可用，不仅限于守望先锋模式）。</summary>
    public List<LyricLine> Lines = new List<LyricLine>();
    /// <summary>守望先锋对位：圆环直径 / 中心 Y（1920×1080 画布像素）。</summary>
    public int RingSize = 104;
    public int RingY = 925;

    /// <summary>宠物整体上下偏移（px，正数=下移）。</summary>
    public int PetOffset = 20;
    public int Style;
    public bool Playing;
    public double Position;
    public double Duration;
    public bool HasTimeline;
    public bool TimelineEstimated;
    public string PrevTitle = "";
    public string PrevArtist = "";
    public string Accent = "#FF3B30";
    public string TitleColor = "#F5F8FC";
    public string ArtistColor = "#9FB0C6";
    public double Opacity = 0.96;
    public bool Show;

    /// <summary>点歌队列：下一首 + 排队数。</summary>
    public string NextTitle = "";
    public string NextArtist = "";
    public int QueueCount;
    public int PlayedCount;
    /// <summary>待播队列真实长度（不含当前播放，也不含默认歌单下一首），供点歌列表显示编号和「还有 N 首」。</summary>
    public int PendingQueueCount;

    /// <summary>浏览器源点歌列表（OW 紧凑源 ?ow=compact 与桌面浮窗不显示）。</summary>
    public bool QueueListEnabled;
    public string QueueListCorner = "tr";
    public double QueueListScale = 1.0;
    public List<OverlayQueueItem> QueueList = new List<OverlayQueueItem>();

    /// <summary>付费留言（醒目留言 / SC）：在直播画面顶部按金额时长显示。</summary>
    public bool SuperChatEnabled = true;
    public List<OverlaySuperChat> SuperChats = new List<OverlaySuperChat>();

    /// <summary>给观众看的提示（点歌成功 / 放不了），6 秒内有效；ToastId 变化时前端才重新弹。</summary>
    public string Toast = "";
    public int ToastId;

    /// <summary>视频点播：要显示在直播画面小窗里的 B 站视频（空 = 不显示）。</summary>
    public string VideoBvid = "";

    /// <summary>视频声音是否跟随视频（true = iframe 出声、音画同步；false = 静音，声音走应用播放器）。</summary>
    public bool VideoSound;

    /// <summary>当前选择的视频小窗画质（16/32/64），供小窗回退播放器按同一省流档位请求。</summary>
    public int VideoQuality = 64;

    /// <summary>视频小窗音量百分比（0–200；超过 100 时前端用 Web Audio 增益 + 软限幅）。</summary>
    public int VideoVolume = 100;

    /// <summary>视频重开标记：变一次就强制前端重建 iframe（用于「上一首」重播视频）。</summary>
    public int VideoNonce;
    public string PetEvent = "";
    public string PetEventText = "";
    public int PetEventId;
    public string PetEventAt = "";

    /// <summary>下播感谢模式（仅内存运行态，重启自动切回正常直播模式）。</summary>
    public bool OutroMode;
    public string OutroTitle = "";
    public string OutroMessage = "";
    public int OutroBgNonce;
    public string OutroBgKind = ""; // "" | "image" | "video"
    public int OutroStyle; // 0=液态玻璃, 1=复古影院剧场, 2=深夜黑胶电台, 3=全画幅留白, 4=日系明信片, 5=中古奇幻冬日壁炉, 6=白大理石鎏金浮雕, 7=赛博朋克雨夜霓虹, 8=夏日清凉午后, 9=治愈猫咖喵呜茶话会
    public bool OutroCurtainClosed;
    public List<OverlayDanmakuItem> OutroDanmaku = new List<OverlayDanmakuItem>();

    /// <summary>页面结构版本：页面内常量不一致时自动 reload，避免旧页面一直跑。</summary>
    public const int PageVersion = 31;

    /// <summary>桌面 HUD 归一化位置（0..1，按工作区可移动范围映射）；大画布浏览器源同步定位用，样式 3（守望先锋）始终关闭。</summary>
    public bool HudPosSync;
    public double HudPosX = 0.5;
    public double HudPosY = 0.5;

    /// <summary>黑胶专辑封面：变更时 /cover 刷新，0 表示无封面（回退经典黑胶）。</summary>
    public int CoverNonce;
    /// <summary>黑胶斜探方向：tl / tr / bl / br（浏览器 auto 默认 tr）。</summary>
    public string VinylDir = "tr";

    /// <summary>音乐律动：BPM 与最近鼓点时间（UTC ms），页面据此本地对齐节拍。</summary>
    public int Bpm;
    public long BeatEpochMs;
    public int BeatCount;

    /// <summary>手写 JSON（.NET Framework 4.8 没有 System.Text.Json）。</summary>
    public string ToJson()
    {
        var builder = new StringBuilder();
        builder.Append('{');
        AppendString(builder, "title", Title);
        AppendString(builder, "artist", Artist);
        AppendString(builder, "currentPlatform", CurrentPlatform);
        AppendString(builder, "requester", Requester);
        builder.Append(",\"lyricsEnabled\":").Append(LyricsEnabled ? "true" : "false");
        builder.Append(",\"lyricFontScale\":").Append(LyricFontScale);
        builder.Append(",\"lyricWidth\":").Append(LyricWidth);
        builder.Append(",\"lyricRadius\":").Append(LyricRadius);
        builder.Append(",\"lyricAnimation\":").Append(LyricAnimation);
        AppendString(builder, "accent", Accent);
        AppendString(builder, "titleColor", TitleColor);
        AppendString(builder, "artistColor", ArtistColor);
        AppendString(builder, "prevTitle", PrevTitle);
        AppendString(builder, "prevArtist", PrevArtist);
        AppendString(builder, "nextTitle", NextTitle);
        AppendString(builder, "nextArtist", NextArtist);
        AppendString(builder, "toast", Toast);
        AppendString(builder, "videoBvid", VideoBvid);
        builder.Append(",\"videoSound\":").Append(VideoSound ? "true" : "false");
        builder.Append(",\"videoQuality\":").Append(VideoQuality);
        builder.Append(",\"videoVolume\":").Append(Math.Max(0, Math.Min(200, VideoVolume)));
        builder.Append(",\"videoNonce\":").Append(VideoNonce);
        AppendString(builder, "petEvent", PetEvent);
        AppendString(builder, "petEventText", PetEventText);
        builder.Append(",\"petEventId\":").Append(PetEventId);
        AppendString(builder, "petEventAt", PetEventAt);
        builder.Append(",\"pageVersion\":").Append(PageVersion);
        builder.Append(",\"coverNonce\":").Append(CoverNonce);
        AppendString(builder, "vinylDir", VinylDir ?? "tr");
        builder.Append(",\"bpm\":").Append(Bpm);
        builder.Append(",\"beatEpochMs\":").Append(BeatEpochMs);
        builder.Append(",\"beatCount\":").Append(BeatCount);
        builder.Append(",\"queueCount\":").Append(QueueCount);
        builder.Append(",\"playedCount\":").Append(Math.Max(0, PlayedCount));
        builder.Append(",\"timelineEstimated\":").Append(TimelineEstimated ? "true" : "false");
        builder.Append(",\"pendingQueueCount\":").Append(PendingQueueCount);
        builder.Append(",\"queueListEnabled\":").Append(QueueListEnabled ? "true" : "false");
        AppendString(builder, "queueListCorner", QueueListCorner ?? "tr");
        builder.Append(",\"queueListScale\":").Append(QueueListScale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        QueueJson.AppendTo(builder, QueueList);
        builder.Append(",\"scEnabled\":").Append(SuperChatEnabled ? "true" : "false");
        SuperChatJson.AppendTo(builder, SuperChats);
        builder.Append(',');
        OverlayState.AppendLyricLines(builder, Lines);
        builder.Append(",\"toastId\":").Append(ToastId);
        builder.Append(",\"style\":").Append(Style);
        builder.Append(",\"playing\":").Append(Playing ? "true" : "false");
        builder.Append(",\"hudPosSync\":").Append((HudPosSync && HudStyleInfo.SupportsOverlayPositionSync(Style)) ? "true" : "false");
        builder.Append(",\"hudPosX\":").Append(ClampUnit(HudPosX).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
        builder.Append(",\"hudPosY\":").Append(ClampUnit(HudPosY).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
        builder.Append(",\"hasTimeline\":").Append(HasTimeline ? "true" : "false");
        builder.Append(",\"show\":").Append(Show ? "true" : "false");
        builder.Append(",\"position\":").Append(Position.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        builder.Append(",\"duration\":").Append(Duration.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        builder.Append(",\"opacity\":").Append(Opacity.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        builder.Append(",\"outroMode\":").Append(OutroMode ? "true" : "false");
        AppendString(builder, "outroTitle", OutroTitle ?? "");
        AppendString(builder, "outroMessage", OutroMessage ?? "");
        builder.Append(",\"outroBgNonce\":").Append(OutroBgNonce);
        AppendString(builder, "outroBgKind", OutroBgKind ?? "");
        builder.Append(",\"outroStyle\":").Append(OutroPolicy.ClampOutroStyle(OutroStyle));
        builder.Append(",\"outroCurtainClosed\":").Append(OutroCurtainClosed ? "true" : "false");
        builder.Append(",\"outroDanmaku\":[");
        if (OutroDanmaku != null)
        {
            for (var i = 0; i < OutroDanmaku.Count; i++)
            {
                var dm = OutroDanmaku[i];
                if (dm == null) continue;
                if (i > 0) builder.Append(',');
                builder.Append('{');
                AppendString(builder, "user", dm.User ?? "", false);
                AppendString(builder, "text", dm.Text ?? "", true);
                AppendString(builder, "time", dm.Time ?? "", true);
                builder.Append('}');
            }
        }
        builder.Append(']');
        builder.Append('}');
        return builder.ToString();
    }

    private static double ClampUnit(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return 0.5;
        if (value < 0.0) return 0.0;
        if (value > 1.0) return 1.0;
        return value;
    }

    internal static void AppendString(StringBuilder builder, string key, string value)
    {
        AppendString(builder, key, value, builder.Length > 1);
    }

    /// <summary>显式控制前导逗号，用于嵌套对象（内部已有 `{` 时不能再用 Length 判断）。</summary>
    internal static void AppendString(StringBuilder builder, string key, string value, bool leadingComma)
    {
        if (leadingComma) builder.Append(',');
        builder.Append('"').Append(key).Append("\":\"");
        var text = value ?? "";
        foreach (var ch in text)
        {
            switch (ch)
            {
                case '"': builder.Append("\\\""); break;
                case '\\': builder.Append("\\\\"); break;
                case '\n': builder.Append("\\n"); break;
                case '\r': builder.Append("\\r"); break;
                case '\t': builder.Append("\\t"); break;
                default:
                    if (ch < 32) builder.Append("\\u").Append(((int)ch).ToString("x4"));
                    else builder.Append(ch);
                    break;
            }
        }
        builder.Append('"');
    }

    /// <summary>
    /// 追加 "lines":[{"t":秒,"text":"..."}]。AppendString 自带前导逗号，行内不能再手动加逗号，
    /// 否则会输出 ,, 让浏览器 JSON.parse 直接失败（旧版本的歌词不显示就是这个原因）。
    /// </summary>
    internal static void AppendLyricLines(StringBuilder builder, System.Collections.Generic.IList<LyricLine> lines)
    {
        builder.Append("\"lines\":[");
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (i > 0) builder.Append(',');
            builder.Append("{\"t\":").Append(line.Time.TotalSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            AppendString(builder, "text", line.Text);
            builder.Append('}');
        }
        builder.Append(']');
    }
}

/// <summary>
/// 本地 HTTP 叠加层：给 OBS「浏览器源」用。
/// 桌面浮窗可以随时隐藏，浏览器源仍然独立显示——正好满足"主播看不到、观众看得到"。
/// 用 TcpListener 自己实现最小 HTTP，避免 HttpListener 需要 URL ACL（普通权限跑不起来）。
/// </summary>
internal sealed class OverlayDanmakuItem
{
    public string User = "";
    public string Text = "";
    public string Time = "";
}

internal sealed class OverlayQueueItem
{
    public string Title = "";
    public string Requester = "";
    public string Platform = "";
    public bool Pinned;
    /// <summary>插队层级：0=普通，1=送礼插队，2=SC 插队（用于显示 ⚡，与显式置顶 📌 区分）。</summary>
    public int PriorityTier;
    /// <summary>true = 当前播放/正在起播行（显示 ▶）；false = 待播行（编号 1..N，与「切歌 N」一致）。</summary>
    public bool Current;
}

/// <summary>画面上要显示的付费留言（醒目留言 / SC）。</summary>
internal sealed class OverlaySuperChat
{
    /// <summary>本地自增 id（只用于前端判断是否换了一条；B 站 id 可能超过 JS 安全整数）。</summary>
    public long Id;
    /// <summary>B 站留言 id，撤回时用来匹配。</summary>
    public long RemoteId;
    public string User = "";
    public string Text = "";
    public int Price;
    public long StartMs;
    public long UntilMs;
    public string Color = "";
    public string Song = "";
    public bool Pinned;
    /// <summary>SC 点歌已自动插队（2）时用于横幅显示 ⚡ 已插队；显式含「置顶」才显示 📌 已置顶。</summary>
    public int PriorityTier;
}

internal static class SuperChatJson
{
    internal static void AppendTo(StringBuilder builder, List<OverlaySuperChat> items)
    {
        builder.Append(",\"scList\":[");
        if (items != null)
        {
            var first = true;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null) continue;
                if (!first) builder.Append(',');
                first = false;
                builder.Append('{');
                builder.Append("\"id\":").Append(item.Id);
                OverlayState.AppendString(builder, "user", item.User ?? "", true);
                OverlayState.AppendString(builder, "text", item.Text ?? "", true);
                builder.Append(",\"price\":").Append(item.Price);
                builder.Append(",\"start\":").Append(item.StartMs);
                builder.Append(",\"until\":").Append(item.UntilMs);
                OverlayState.AppendString(builder, "color", item.Color ?? "", true);
                OverlayState.AppendString(builder, "song", item.Song ?? "", true);
                builder.Append(",\"pinned\":").Append(item.Pinned ? "true" : "false");
                builder.Append(",\"priorityTier\":").Append(Math.Max(0, Math.Min(2, item.PriorityTier)));
                builder.Append('}');
            }
        }
        builder.Append(']');
    }
}

internal static class QueueJson
{
    internal static void AppendTo(StringBuilder builder, List<OverlayQueueItem> items)
    {
        builder.Append(",\"queueList\":[");
        if (items != null)
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (i > 0) builder.Append(',');
                builder.Append('{');
                OverlayState.AppendString(builder, "title", items[i].Title ?? "", false);
                OverlayState.AppendString(builder, "requester", items[i].Requester ?? "", true);
                OverlayState.AppendString(builder, "platform", items[i].Platform ?? "", true);
                builder.Append(",\"pinned\":").Append(items[i].Pinned ? "true" : "false");
                builder.Append(",\"priorityTier\":").Append(Math.Max(0, Math.Min(2, items[i].PriorityTier)));
                builder.Append(",\"current\":").Append(items[i].Current ? "true" : "false");
                builder.Append('}');
            }
        }
        builder.Append(']');
    }
}

internal sealed class OverlayServer : IDisposable
{
    private readonly Func<OverlayState> _stateProvider;
    public Func<byte[]> CoverProvider;
    public Func<(byte[] Bytes, string ContentType)> OutroBgProvider;
    public Func<(string FilePath, string ContentType)> OutroBgFileProvider;
    /// <summary>下播视频背景在浏览器内核解码失败时回调（参数为 MediaError.code 2–4；HTTP 线程触发，调用方自行封送 UI）。</summary>
    public Action<int> OutroBgVideoError;
    private readonly object _outroVideoErrLock = new object();
    private string _lastOutroVideoErrKey = "";
    private long _lastOutroVideoErrUtcTicks;
    private long _lastVideoClientUtcTicks;
    private TcpListener _listener;

    // 长阻塞的本地 MP4 流放到独立的限量工作线程，避免占满 ThreadPool 导致 /state 心跳被饿死
    private const int MaxConcurrentVideoStreamWorkers = 16;
    private int _activeVideoStreamWorkers;
    private readonly object _videoStreamThreadsLock = new object();
    private readonly HashSet<Thread> _videoStreamThreads = new HashSet<Thread>();
    private readonly HashSet<TcpClient> _videoStreamClients = new HashSet<TcpClient>();

    internal void MarkVideoClientSeen(DateTime utcNow)
    {
        var utc = utcNow.Kind == DateTimeKind.Utc ? utcNow : utcNow.ToUniversalTime();
        var newTicks = utc.Ticks;
        while (true)
        {
            var cur = Interlocked.Read(ref _lastVideoClientUtcTicks);
            // 只前进不后退：乱序到达的旧心跳不会把活跃时间刷回过去
            if (newTicks <= cur) return;
            if (Interlocked.CompareExchange(ref _lastVideoClientUtcTicks, newTicks, cur) == cur) return;
        }
    }

    public bool HasActiveVideoClient(DateTime? utcNow = null, int ttlSeconds = 15)
    {
        var ticks = Interlocked.Read(ref _lastVideoClientUtcTicks);
        if (ticks <= 0) return false;
        var rawNow = utcNow ?? DateTime.UtcNow;
        var now = rawNow.Kind == DateTimeKind.Utc ? rawNow : rawNow.ToUniversalTime();
        var last = new DateTime(ticks, DateTimeKind.Utc);
        var delta = now - last;
        if (delta < TimeSpan.Zero) delta = TimeSpan.Zero;
        return delta <= TimeSpan.FromSeconds(Math.Max(1, ttlSeconds));
    }
    private Thread _thread;
    private volatile bool _running;

    public int Port { get; private set; }
    public string Url { get { return "http://127.0.0.1:" + Port + "/"; } }

    public OverlayServer(Func<OverlayState> stateProvider)
    {
        _stateProvider = stateProvider;
    }

    /// <summary>启动本地 HTTP 服务（`/` 和 `/video` 共用同一个端口）；优先上次的端口，被占用就自动往后找。</summary>
    public bool Start(int preferredPort = 0)
    {
        if (_running) return true;

        var ports = new List<int>();
        if (preferredPort >= 1024 && preferredPort <= 65535) ports.Add(preferredPort);
        for (var port = 4681; port <= 4750; port++)
        {
            if (!ports.Contains(port)) ports.Add(port);
        }

        foreach (var port in ports)
        {
            try
            {
                var listener = new TcpListener(IPAddress.Loopback, port);
                listener.Start();
                _listener = listener;
                Port = port;
                _running = true;

                _thread = new Thread(AcceptLoop) { IsBackground = true, Name = "OverlayServer" };
                _thread.Start();
                Logger.Write("overlay server started at " + Url);
                return true;
            }
            catch (SocketException)
            {
                // 端口被占，换下一个
            }
            catch (Exception ex)
            {
                Logger.Write("overlay start: " + ex.Message);
                break;
            }
        }

        return false;
    }

    private void AcceptLoop()
    {
        while (_running)
        {
            TcpClient client = null;
            try
            {
                client = _listener.AcceptTcpClient();
                ThreadPool.QueueUserWorkItem(_ => Handle(client));
            }
            catch
            {
                if (!_running) return;
            }
        }
    }

    private void Handle(TcpClient client)
    {
        Stream stream = null;
        bool streamHandedOff = false;
        try
        {
            stream = client.GetStream();
            stream.ReadTimeout = 3000;
            stream.WriteTimeout = 15000;
            {
                var request = ReadRequest(stream);
                if (request == null) return;

                // 轮询端点每 400ms 一次，不能写日志（query 必须先剥掉，否则过滤永远不命中）
                var path = request.Path;
                var queryIndex = path.IndexOf('?');
                if (queryIndex >= 0) path = path.Substring(0, queryIndex);

                if (path != "/state" && path != "/state.json" && path != "/lyrics/state" && path != "/cover" && path != "/outro-bg" && path != "/outro-video-error")
                {
                    Logger.Write("overlay req: " + request.Method + " " + path + " host=" + request.Host);
                }

                // 只接受本机回环 Host，挡住 DNS rebinding（外部页面把域名解析到 127.0.0.1 来读 /state）
                if (!IsAllowedHost(request.Host) ||
                    (string.IsNullOrWhiteSpace(request.Host) && path.StartsWith("/assets/outro/", StringComparison.OrdinalIgnoreCase)))
                {
                    WriteResponse(stream, "403 Forbidden", "text/plain; charset=utf-8", "forbidden",
                        !string.Equals(request.Method, "HEAD", StringComparison.OrdinalIgnoreCase));
                    return;
                }

                if (!string.Equals(request.Method, "GET", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(request.Method, "HEAD", StringComparison.OrdinalIgnoreCase))
                {
                    WriteResponse(stream, "405 Method Not Allowed", "text/plain; charset=utf-8", "method not allowed",
                        !string.Equals(request.Method, "HEAD", StringComparison.OrdinalIgnoreCase));
                    return;
                }

                var includeBody = !string.Equals(request.Method, "HEAD", StringComparison.OrdinalIgnoreCase);

                string body;
                string contentType;

                if (path == "/state" || path == "/state.json")
                {
                    if (includeBody && (string.Equals(ExtractQueryValue(request.Path, "from"), "video", StringComparison.OrdinalIgnoreCase) ||
                                        IsVideoPageReferer(request.Referer)))
                        MarkVideoClientSeen(DateTime.UtcNow);
                    body = CurrentStateJson();
                    contentType = "application/json; charset=utf-8";
                }
                else if (path == "/" || path == "/index.html")
                {
                    body = Page;
                    contentType = "text/html; charset=utf-8";
                }
                else if (path == "/video/stream")
                {
                    // 非法 BV 直接快速 400，不占流 worker 配额、不打活跃心跳
                    if (!IsValidBvid(ExtractQueryValue(request.Path, "bvid")))
                    {
                        ProxyVideo(stream, request, null);
                        return;
                    }

                    int active = Interlocked.Increment(ref _activeVideoStreamWorkers);
                    if (active > MaxConcurrentVideoStreamWorkers || !_running)
                    {
                        Interlocked.Decrement(ref _activeVideoStreamWorkers);
                        WriteResponse(stream, "503 Service Unavailable", "text/plain; charset=utf-8", "too many video streams", includeBody);
                        return;
                    }

                    var reqSnapshot = request;
                    var sockStream = stream;
                    var sockClient = client;
                    var worker = new Thread(() =>
                    {
                        try
                        {
                            try { ProxyVideo(sockStream, reqSnapshot, sockClient.Client); } catch { }
                        }
                        finally
                        {
                            try { sockStream.Dispose(); } catch { }
                            try { sockClient.Close(); } catch { }
                            Interlocked.Decrement(ref _activeVideoStreamWorkers);
                            lock (_videoStreamThreadsLock)
                            {
                                _videoStreamThreads.Remove(Thread.CurrentThread);
                                _videoStreamClients.Remove(sockClient);
                            }
                        }
                    });
                    worker.IsBackground = true;
                    worker.Name = "MusicToppinVideoStream";
                    try
                    {
                        lock (_videoStreamThreadsLock)
                        {
                            if (!_running) throw new ObjectDisposedException("OverlayServer");
                            _videoStreamThreads.Add(worker);
                            _videoStreamClients.Add(sockClient);
                        }
                        worker.Start();
                        streamHandedOff = true; // Start 成功后才移交 socket 所有权（B-L6）
                    }
                    catch
                    {
                        lock (_videoStreamThreadsLock)
                        {
                            _videoStreamThreads.Remove(worker);
                            _videoStreamClients.Remove(sockClient);
                        }
                        Interlocked.Decrement(ref _activeVideoStreamWorkers);
                        throw;
                    }
                    return;
                }
                else if (path == "/video")
                {
                    if (includeBody) MarkVideoClientSeen(DateTime.UtcNow);
                    body = GetVideoPageHtml();
                    contentType = "text/html; charset=utf-8";
                }
                else if (path == "/lyrics/state")
                {
                    // 端点名是历史沿用：独立歌词页已移除，此数据端点供守望先锋模式取歌词
                    if (request.Path.IndexOf("v=2", StringComparison.Ordinal) >= 0)
                    {
                        Logger.Write("old OW page detected (v=2): refresh browser source");
                    }
                    if (request.Path.IndexOf("boot=1", StringComparison.Ordinal) >= 0)
                    {
                        Logger.Write("ow page: loaded v" + OverlayState.PageVersion);
                    }
                    body = CurrentLyricsJson();
                    contentType = "application/json; charset=utf-8";
                }
                else if (path.StartsWith("/assets/themes/", StringComparison.OrdinalIgnoreCase))
                {
                    var name = path.Substring("/assets/themes/".Length);
                    ServeThemeAsset(stream, name, includeBody);
                    return;
                }
                else if (path.StartsWith("/assets/outro/", StringComparison.OrdinalIgnoreCase))
                {
                    var name = path.Substring("/assets/outro/".Length);
                    ServeOutroAsset(stream, name, includeBody);
                    return;
                }
                else if (path == "/cover")
                {
                    byte[] img = null;
                    try { img = CoverProvider != null ? CoverProvider() : null; } catch { }
                    if (img == null || img.Length == 0)
                    {
                        WriteResponse(stream, "404 Not Found", "text/plain; charset=utf-8", "no cover", includeBody);
                        return;
                    }
                    WriteBinaryResponse(stream, "200 OK", "image/png", img, includeBody);
                    return;
                }
                else if (path == "/outro-bg")
                {
                    string videoPath = null;
                    string videoCt = null;
                    try
                    {
                        if (OutroBgFileProvider != null)
                        {
                            var fp = OutroBgFileProvider();
                            if (!string.IsNullOrWhiteSpace(fp.FilePath) &&
                                OutroPolicy.IsAllowedBgVideoExtension(fp.FilePath) &&
                                File.Exists(fp.FilePath))
                            {
                                videoPath = fp.FilePath;
                                videoCt = !string.IsNullOrWhiteSpace(fp.ContentType)
                                    ? fp.ContentType
                                    : OutroPolicy.ContentTypeForExtension(fp.FilePath);
                            }
                        }
                    }
                    catch { }

                    if (!string.IsNullOrEmpty(videoPath))
                    {
                        if (!includeBody)
                        {
                            try { ServeLocalOutroVideo(stream, videoPath, videoCt, request.Range, false, null); } catch { }
                            return;
                        }

                        int active = Interlocked.Increment(ref _activeVideoStreamWorkers);
                        if (active > MaxConcurrentVideoStreamWorkers || !_running)
                        {
                            Interlocked.Decrement(ref _activeVideoStreamWorkers);
                            WriteResponse(stream, "503 Service Unavailable", "text/plain; charset=utf-8", "too many video streams", includeBody);
                            return;
                        }

                        var rangeHeader = request.Range;
                        var sockStream = stream;
                        var sockClient = client;
                        var localPath = videoPath;
                        var localCt = videoCt;
                        var worker = new Thread(() =>
                        {
                            try
                            {
                                try { ServeLocalOutroVideo(sockStream, localPath, localCt, rangeHeader, true, sockClient.Client); } catch { }
                            }
                            finally
                            {
                                try { sockStream.Dispose(); } catch { }
                                try { sockClient.Close(); } catch { }
                                Interlocked.Decrement(ref _activeVideoStreamWorkers);
                                lock (_videoStreamThreadsLock)
                                {
                                    _videoStreamThreads.Remove(Thread.CurrentThread);
                                    _videoStreamClients.Remove(sockClient);
                                }
                            }
                        });
                        worker.IsBackground = true;
                        worker.Name = "MusicToppinOutroVideoStream";
                        try
                        {
                            lock (_videoStreamThreadsLock)
                            {
                                if (!_running) throw new ObjectDisposedException("OverlayServer");
                                _videoStreamThreads.Add(worker);
                                _videoStreamClients.Add(sockClient);
                            }
                            worker.Start();
                            streamHandedOff = true;
                        }
                        catch
                        {
                            lock (_videoStreamThreadsLock)
                            {
                                _videoStreamThreads.Remove(worker);
                                _videoStreamClients.Remove(sockClient);
                            }
                            Interlocked.Decrement(ref _activeVideoStreamWorkers);
                            throw;
                        }
                        return;
                    }

                    byte[] img = null;
                    string ct = "image/png";
                    try
                    {
                        if (OutroBgProvider != null)
                        {
                            var pair = OutroBgProvider();
                            img = pair.Bytes;
                            if (!string.IsNullOrWhiteSpace(pair.ContentType)) ct = pair.ContentType;
                        }
                    }
                    catch { }
                    if (img == null || img.Length == 0)
                    {
                        WriteResponse(stream, "404 Not Found", "text/plain; charset=utf-8", "no outro background", includeBody);
                        return;
                    }
                    WriteBinaryResponse(stream, "200 OK", ct, img, includeBody);
                    return;
                }
                else if (path == "/outro-video-error")
                {
                    int code;
                    var codeText = ExtractQueryValue(request.Path, "c");
                    if (!int.TryParse(codeText, out code) || code < 2 || code > 4)
                    {
                        WriteResponse(stream, "400 Bad Request", "application/json; charset=utf-8", "{\"ok\":false}", includeBody);
                        return;
                    }
                    var nText = ExtractQueryValue(request.Path, "n") ?? "";
                    var errKey = nText + ":" + code;
                    var nowTicks = DateTime.UtcNow.Ticks;
                    var fire = false;
                    lock (_outroVideoErrLock)
                    {
                        if (errKey != _lastOutroVideoErrKey || (nowTicks - _lastOutroVideoErrUtcTicks) > TimeSpan.FromSeconds(30).Ticks)
                        {
                            _lastOutroVideoErrKey = errKey;
                            _lastOutroVideoErrUtcTicks = nowTicks;
                            fire = true;
                        }
                    }
                    if (fire)
                    {
                        try { if (OutroBgVideoError != null) OutroBgVideoError(code); } catch { }
                    }
                    body = "{\"ok\":true}";
                    contentType = "application/json; charset=utf-8";
                }
                else if (path == "/ping")
                {
                    body = "ok";
                    contentType = "text/plain; charset=utf-8";
                }
                else if (path == "/check")
                {
                    body = CheckPage;
                    contentType = "text/html; charset=utf-8";
                }
                else
                {
                    WriteResponse(stream, "404 Not Found", "text/plain; charset=utf-8", "not found", includeBody);
                    return;
                }

                WriteResponse(stream, "200 OK", contentType, body, includeBody);
            }
        }
        catch
        {
        }
        finally
        {
            if (!streamHandedOff)
            {
                try { if (stream != null) stream.Dispose(); } catch { }
                try { client?.Close(); } catch { }
            }
        }
    }

    // ---- 纯净视频：/video/stream?bvid=... 本地缓存代理 ----

    private static string ExtractQueryValue(string path, string name)
    {
        if (string.IsNullOrEmpty(path)) return "";
        var index = path.IndexOf('?');
        if (index < 0) return "";

        foreach (var part in path.Substring(index + 1).Split('&'))
        {
            var eq = part.IndexOf('=');
            if (eq <= 0) continue;

            if (string.Equals(part.Substring(0, eq), name, StringComparison.OrdinalIgnoreCase))
            {
                try { return Uri.UnescapeDataString(part.Substring(eq + 1)); }
                catch { return part.Substring(eq + 1); }
            }
        }

        return "";
    }

    /// <summary>把 B 站 CDN 的 MP4 原样转发给页面（带 Referer / Range），页面只看到纯净画面，没有 B 站播放器 UI。</summary>
    private void ProxyVideo(Stream client, HttpRequestInfo request)
    {
        ProxyVideo(client, request, null);
    }

    private void ProxyVideo(Stream client, HttpRequestInfo request, System.Net.Sockets.Socket socket)
    {
        var bvid = ExtractQueryValue(request.Path, "bvid");
        if (string.IsNullOrWhiteSpace(bvid))
        {
            WriteResponse(client, "400 Bad Request", "text/plain; charset=utf-8", "bvid required");
            return;
        }

        if (!IsValidBvid(bvid))
        {
            WriteResponse(client, "400 Bad Request", "text/plain; charset=utf-8", "invalid bvid");
            return;
        }

        var isHead = string.Equals(request.Method, "HEAD", StringComparison.OrdinalIgnoreCase);
        if (!isHead) MarkVideoClientSeen(DateTime.UtcNow);

        // 来自 /video/stream 的请求是前台实际播放流：优先按 URL 显式会话画质 qn 读取（切档后未重播前手动 seek 也不换文件）；
        // 旧链接无 qn 参数时用当前画质；优先级高于后台预下载
        int reqQn;
        var quality = int.TryParse(ExtractQueryValue(request.Path, "qn"), out reqQn)
            ? Bilibili.ClampVideoQuality(reqQn)
            : Bilibili.ClampVideoQuality(Bilibili.VideoQuality);
        var entry = VideoCache.Get(bvid, true, quality);
        if (entry == null || entry.Failed)
        {
            VideoCache.RemoveIfSame(bvid, entry);
            WriteResponse(client, "404 Not Found", "text/plain; charset=utf-8", "video not found");
            return;
        }

        // 等解析出总长度（或失败/被取代）；下载本身在后台继续，页面可以先播已缓存的部分
        var wait = Stopwatch.StartNew();
        while (!entry.Failed && !entry.Superseded && !entry.Complete && entry.Total <= 0 &&
               wait.Elapsed < TimeSpan.FromSeconds(20) && !IsClientDisconnected(socket))
        {
            lock (entry.Gate) Monitor.Wait(entry.Gate, 100);
        }

        if (IsClientDisconnected(socket)) return;

        if (entry.Failed || entry.Superseded)
        {
            VideoCache.RemoveIfSame(bvid, entry);
            WriteResponse(client, "404 Not Found", "text/plain; charset=utf-8", "video not found");
            return;
        }

        var total = entry.Total > 0 ? entry.Total : entry.Downloaded;
        if (total <= 0)
        {
            // 长时间拿不到长度：标记废弃并清出字典，避免后续请求一直卡同一个空条目
            VideoCache.CancelEntry(entry);
            WriteResponse(client, "503 Service Unavailable", "text/plain; charset=utf-8", "video not ready");
            return;
        }

        // Range 起点越界/不可满足后缀：不要回 200 从头重发，按 416 拒绝并告知总长度
        long start;
        long end;
        var rangeDecision = ResolveRange(request.Range, total, out start, out end);
        if (rangeDecision == RangeDecision.Unsatisfiable)
        {
            var rangeHeader = "HTTP/1.1 416 Requested Range Not Satisfiable\r\n" +
                              "Content-Length: 0\r\n" +
                              "Content-Range: bytes */" + total + "\r\n" +
                              "Cache-Control: no-store\r\n" +
                              "Connection: close\r\n\r\n";
            var rangeBytes = Encoding.ASCII.GetBytes(rangeHeader);
            client.Write(rangeBytes, 0, rangeBytes.Length);
            client.Flush();
            return;
        }

        // 先缓冲一小段再开始回包：游戏抢带宽时，播放端拿到的是已落盘的稳定数据
        if (!isHead)
        {
            var minBuffer = Math.Min(total, 8L * 1024 * 1024);
            while (!entry.Failed && !entry.Superseded && entry.Downloaded < minBuffer &&
                   wait.Elapsed < TimeSpan.FromSeconds(25) && !IsClientDisconnected(socket))
            {
                lock (entry.Gate) Monitor.Wait(entry.Gate, 100);
            }
            if (IsClientDisconnected(socket)) return;
            if (entry.Failed || entry.Superseded)
            {
                VideoCache.RemoveIfSame(bvid, entry);
                WriteResponse(client, "404 Not Found", "text/plain; charset=utf-8", "video unavailable");
                return;
            }
        }

        // 先确保本地缓存文件能成功打开，再发 200/206 响应头，避免先发 200 后写 0 字节
        FileStream file = null;
        if (!isHead)
        {
            file = OpenCacheFileWithRetry(entry, TimeSpan.FromSeconds(2));
            if (file == null)
            {
                VideoCache.RemoveIfSame(bvid, entry);
                WriteResponse(client, "503 Service Unavailable", "text/plain; charset=utf-8", "video cache unavailable");
                return;
            }
        }
        else if (!File.Exists(entry.Path))
        {
            WriteResponse(client, "503 Service Unavailable", "text/plain; charset=utf-8", "video cache unavailable");
            return;
        }

        var hasRange = rangeDecision == RangeDecision.Partial;
        Logger.Write("video serve: qn=" + entry.Quality + " range=" + request.Range + " total=" + total + " start=" + start + " end=" + end + " downloaded=" + entry.Downloaded + " rangeResp=" + hasRange);

        var header = new StringBuilder();
        header.Append(hasRange ? "HTTP/1.1 206 Partial Content\r\n" : "HTTP/1.1 200 OK\r\n");
        header.Append("Content-Type: video/mp4\r\n");
        header.Append("Content-Length: ").Append(end - start + 1).Append("\r\n");
        if (hasRange)
        {
            header.Append("Content-Range: bytes ").Append(start).Append('-').Append(end).Append('/').Append(total).Append("\r\n");
        }
        header.Append("Accept-Ranges: bytes\r\n");
        header.Append("Cache-Control: no-store\r\n");
        header.Append("Connection: close\r\n\r\n");

        var headerBytes = Encoding.ASCII.GetBytes(header.ToString());
        try
        {
            client.Write(headerBytes, 0, headerBytes.Length);
        }
        catch
        {
            // 写响应头失败时立即释放已打开的缓存文件句柄（N-L2）
            try { if (file != null) file.Dispose(); } catch { }
            throw;
        }

        if (isHead) return;

        ServeCachedVideo(client, entry, file, start, end, socket);
    }

    private static FileStream OpenCacheFileWithRetry(VideoCacheEntry entry, TimeSpan timeout)
    {
        FileStream file = null;
        var openWait = Stopwatch.StartNew();
        while (file == null && openWait.Elapsed < timeout)
        {
            if (entry.Failed || entry.Superseded || (entry.Complete && !File.Exists(entry.Path))) return null;
            try
            {
                file = new FileStream(entry.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            }
            catch (FileNotFoundException)
            {
                lock (entry.Gate) Monitor.Wait(entry.Gate, 50);
            }
            catch (IOException)
            {
                lock (entry.Gate) Monitor.Wait(entry.Gate, 50);
            }
        }
        return file;
    }

    /// <summary>兼容旧签名的包装：从本地缓存文件按区间输出。</summary>
    private static void ServeCachedVideo(Stream client, VideoCacheEntry entry, long start, long end)
    {
        var file = OpenCacheFileWithRetry(entry, TimeSpan.FromSeconds(5));
        if (file == null) return;
        ServeCachedVideo(client, entry, file, start, end, null);
    }

    private static void ServeCachedVideo(Stream client, VideoCacheEntry entry, FileStream file, long start, long end)
    {
        ServeCachedVideo(client, entry, file, start, end, null);
    }

    private static void ServeCachedVideo(Stream client, VideoCacheEntry entry, FileStream file, long start, long end, System.Net.Sockets.Socket socket)
    {
        var buffer = new byte[64 * 1024];
        var deadline = Stopwatch.StartNew();

        try
        {
            file.Seek(start, SeekOrigin.Begin);
            var position = start;

            while (position <= end)
            {
                if (entry.Superseded) break;
                if (deadline.Elapsed > TimeSpan.FromMinutes(3)) break;

                long available;
                lock (entry.Gate) available = entry.Downloaded;

                if (position < available)
                {
                    var want = (int)Math.Min(buffer.Length, Math.Min(available - position, end - position + 1));
                    var read = file.Read(buffer, 0, want);
                    if (read <= 0)
                    {
                        Thread.Sleep(15);
                        continue;
                    }

                    client.Write(buffer, 0, read);
                    position += read;
                }
                else if (entry.Complete || entry.Failed || entry.Superseded)
                {
                    break;
                }
                else
                {
                    if (IsClientDisconnected(socket)) break;
                    lock (entry.Gate) Monitor.Wait(entry.Gate, 100);
                }
            }

            client.Flush();
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
        finally
        {
            try { if (file != null) file.Dispose(); } catch { }
        }
    }

    private enum RangeDecision
    {
        Full = 0,
        Partial = 1,
        Unsatisfiable = 2
    }

    private static bool TryParseDigitsUlong(string text, out ulong value)
    {
        value = 0;
        if (string.IsNullOrEmpty(text)) return false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c < '0' || c > '9') return false; // 严格 1*DIGIT，拒绝 +、空白、符号或小数
        }
        return ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    /// 单区间 Range 统一解析（供 /video/stream 与 /outro-bg 共用，避免 pre-check 与解析不一致）：
    /// - 不支持多区间（含逗号）与重复 Range 合并后的多区间：忽略整个 Range 回 200 全量（RFC 7233）；
    /// - start &gt; end、非 bytes 单位、含 +/非数字、溢出演算：视为畸形忽略回 200；
    /// - 合法语法但不可满足（start &gt;= total，或 bytes=-0）：回 416。
    /// </summary>
    private static RangeDecision ResolveRange(string range, long total, out long start, out long end)
    {
        start = 0;
        end = total > 0 ? total - 1 : 0;
        if (total <= 0 || string.IsNullOrWhiteSpace(range)) return RangeDecision.Full;

        var text = range.Trim();
        if (!text.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) return RangeDecision.Full;
        var spec = text.Substring("bytes=".Length).Trim();
        if (spec.IndexOf(',') >= 0) return RangeDecision.Full; // 多区间忽略整个 Range

        var dash = spec.IndexOf('-');
        if (dash < 0) return RangeDecision.Full;

        var startText = spec.Substring(0, dash).Trim();
        var endText = spec.Substring(dash + 1).Trim();

        if (startText.Length == 0)
        {
            ulong suffixLen;
            if (!TryParseDigitsUlong(endText, out suffixLen)) return RangeDecision.Full;
            if (suffixLen == 0) return RangeDecision.Unsatisfiable; // bytes=-0
            var s = suffixLen >= (ulong)total ? 0UL : (ulong)total - suffixLen;
            start = (long)s;
            end = total - 1;
            return RangeDecision.Partial;
        }

        ulong startVal, endVal = 0;
        if (!TryParseDigitsUlong(startText, out startVal)) return RangeDecision.Full;
        if (endText.Length > 0 && !TryParseDigitsUlong(endText, out endVal)) return RangeDecision.Full;
        if (endText.Length > 0 && endVal < startVal) return RangeDecision.Full; // start>end 统一忽略回 200

        if (startVal >= (ulong)total)
        {
            start = total > 0 ? total : 0;
            return RangeDecision.Unsatisfiable;
        }

        start = (long)startVal;
        end = (endText.Length == 0 || endVal >= (ulong)total) ? (total - 1) : (long)endVal;
        return RangeDecision.Partial;
    }

    internal static bool TryGetRangeStart(string range, out long start)
    {
        start = 0;
        if (string.IsNullOrWhiteSpace(range)) return false;
        var text = range.Trim();
        if (!text.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) return false;
        var spec = text.Substring("bytes=".Length).Trim();
        if (spec.IndexOf(',') >= 0) return false;
        var dash = spec.IndexOf('-');
        if (dash <= 0) return false;
        var st = spec.Substring(0, dash).Trim();
        ulong u;
        if (!TryParseDigitsUlong(st, out u) || u > long.MaxValue) return false;
        start = (long)u;
        return true;
    }

    internal static bool TryParseRange(string range, long total, out long start, out long end)
    {
        return ResolveRange(range, total, out start, out end) == RangeDecision.Partial;
    }

    /// <summary>直接从本地磁盘按 HTTP Range 流式输出下播背景视频（零整文件内存缓冲，支持 loop seek 与 HEAD）。</summary>
    private void ServeLocalOutroVideo(Stream client, string filePath, string contentType, string range, bool includeBody, Socket socket)
    {
        FileStream file = null;
        try
        {
            file = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var total = file.Length;
            if (total <= 0 || total > OutroPolicy.MaxBgVideoBytes)
            {
                WriteResponse(client, "404 Not Found", "text/plain; charset=utf-8", "no outro video", includeBody);
                return;
            }

            long start;
            long end;
            var decision = ResolveRange(range, total, out start, out end);
            if (decision == RangeDecision.Unsatisfiable)
            {
                var rangeHeader = "HTTP/1.1 416 Requested Range Not Satisfiable\r\n" +
                                  "Content-Range: bytes */" + total + "\r\n" +
                                  "Content-Length: 0\r\n" +
                                  "Connection: close\r\n\r\n";
                var rangeBytes = Encoding.ASCII.GetBytes(rangeHeader);
                client.Write(rangeBytes, 0, rangeBytes.Length);
                client.Flush();
                return;
            }
            var hasRange = decision == RangeDecision.Partial;
            var safeCt = string.IsNullOrWhiteSpace(contentType) ? "" : contentType.Replace("\r", "").Replace("\n", "");
            if (safeCt.Length == 0) safeCt = OutroPolicy.ContentTypeForExtension(filePath);

            var header = new StringBuilder();
            header.Append(hasRange ? "HTTP/1.1 206 Partial Content\r\n" : "HTTP/1.1 200 OK\r\n");
            header.Append("Content-Type: ").Append(safeCt).Append("\r\n");
            header.Append("Content-Length: ").Append(end - start + 1).Append("\r\n");
            if (hasRange)
            {
                header.Append("Content-Range: bytes ").Append(start).Append('-').Append(end).Append('/').Append(total).Append("\r\n");
            }
            header.Append("Accept-Ranges: bytes\r\n");
            header.Append("Cache-Control: no-store\r\n");
            header.Append("X-Content-Type-Options: nosniff\r\n");
            header.Append("Connection: close\r\n\r\n");

            var headerBytes = Encoding.ASCII.GetBytes(header.ToString());
            client.Write(headerBytes, 0, headerBytes.Length);
            if (!includeBody)
            {
                client.Flush();
                return;
            }

            file.Seek(start, SeekOrigin.Begin);
            var buffer = new byte[64 * 1024];
            var position = start;
            while (_running && position <= end)
            {
                if (socket != null && IsClientDisconnected(socket)) break;
                var want = (int)Math.Min(buffer.Length, end - position + 1);
                var read = file.Read(buffer, 0, want);
                if (read <= 0) break;
                client.Write(buffer, 0, read);
                position += read;
            }
            client.Flush();
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
        catch (Exception ex)
        {
            Logger.Write("outro video serve: " + ex.Message);
        }
        finally
        {
            try { if (file != null) file.Dispose(); } catch { }
        }
    }

    /// <summary>只接受 BV1 + 10 位字母数字，避免任意字符串拼进 B 站接口。</summary>
    internal static bool IsValidBvid(string bvid)
    {
        if (bvid == null || bvid.Length != 12) return false;
        if (bvid[0] != 'B' && bvid[0] != 'b') return false;
        if (bvid[1] != 'V' && bvid[1] != 'v') return false;

        for (var i = 2; i < bvid.Length; i++)
        {
            var c = bvid[i];
            if (!char.IsLetterOrDigit(c) || c > 127) return false;
        }

        return true;
    }

    private static void WriteBinaryResponse(Stream stream, string status, string contentType, byte[] bytes, bool includeBody = true)
    {
        var data = bytes ?? Array.Empty<byte>();
        var header =
            "HTTP/1.1 " + status + "\r\n" +
            "Content-Type: " + contentType + "\r\n" +
            "Content-Length: " + data.Length + "\r\n" +
            "Cache-Control: no-store\r\n" +
            "X-Content-Type-Options: nosniff\r\n" +
            "Connection: close\r\n\r\n";
        var headerBytes = Encoding.ASCII.GetBytes(header);
        stream.Write(headerBytes, 0, headerBytes.Length);
        if (includeBody && data.Length > 0) stream.Write(data, 0, data.Length);
        stream.Flush();
    }

    private static void WriteResponse(Stream stream, string status, string contentType, string body, bool includeBody = true)
    {
        var bytes = Encoding.UTF8.GetBytes(body ?? "");
        var header =
            "HTTP/1.1 " + status + "\r\n" +
            "Content-Type: " + contentType + "\r\n" +
            "Content-Length: " + bytes.Length + "\r\n" +
            "Cache-Control: no-store\r\n" +
            "X-Content-Type-Options: nosniff\r\n" +
            "Connection: close\r\n\r\n";
        var headerBytes = Encoding.ASCII.GetBytes(header);
        stream.Write(headerBytes, 0, headerBytes.Length);
        if (includeBody) stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }

    private static bool IsAllowedHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host)) return true;   // HTTP/1.0 不带 Host

        var value = host.Trim().ToLowerInvariant();
        var colon = value.LastIndexOf(':');
        var name = colon > 0 ? value.Substring(0, colon) : value;

        return name == "127.0.0.1" || name == "localhost" || name == "[::1]";
    }

    private static readonly string EmptyStateJson = new OverlayState().ToJson();

    private string CurrentStateJson()
    {
        try
        {
            var provider = _stateProvider;
            var state = provider == null ? null : provider();
            return state == null ? EmptyStateJson : state.ToJson();
        }
        catch (Exception ex)
        {
            Logger.Write("overlay state: " + ex.Message);
            return EmptyStateJson;
        }
    }


    private string CurrentLyricsJson()
    {
        OverlayState state = null;
        try
        {
            state = _stateProvider == null ? null : _stateProvider();
        }
        catch (Exception ex)
        {
            Logger.Write("overlay lyrics state: " + ex.Message);
        }
        return BuildLyricsStateJson(state ?? new OverlayState(), LyricsService.Snapshot());
    }

    /// <summary>歌词轮询状态 JSON（纯序列化，供 CurrentLyricsJson 与离线测试共用）。</summary>
    internal static string BuildLyricsStateJson(OverlayState state, LyricsSnapshot snap)
    {
        if (state == null) state = new OverlayState();
        if (snap == null) snap = new LyricsSnapshot();
        var builder = new StringBuilder();
        builder.Append('{');
        OverlayState.AppendString(builder, "key", snap.Key);
        OverlayState.AppendString(builder, "title", string.IsNullOrEmpty(state.Title) ? snap.Title : state.Title);
        OverlayState.AppendString(builder, "artist", string.IsNullOrEmpty(state.Artist) ? snap.Artist : state.Artist);
        OverlayState.AppendString(builder, "currentPlatform", state.CurrentPlatform ?? "");
        OverlayState.AppendString(builder, "prevTitle", state.PrevTitle ?? "");
        OverlayState.AppendString(builder, "prevArtist", state.PrevArtist ?? "");
        OverlayState.AppendString(builder, "requester", state.Requester ?? "");
        OverlayState.AppendString(builder, "nextTitle", state.NextTitle ?? "");
        OverlayState.AppendString(builder, "nextArtist", state.NextArtist ?? "");
        OverlayState.AppendString(builder, "theme", state.LyricsTheme ?? "siamese");
        builder.Append(",\"lyricsEnabled\":").Append(state.LyricsEnabled ? "true" : "false");
        builder.Append(",\"lyricFontScale\":").Append(state.LyricFontScale);
        builder.Append(",\"lyricWidth\":").Append(state.LyricWidth);
        builder.Append(",\"lyricRadius\":").Append(state.LyricRadius);
        builder.Append(",\"lyricAnimation\":").Append(state.LyricAnimation);
        builder.Append(",\"ringSize\":").Append(state.RingSize);
        builder.Append(",\"ringY\":").Append(state.RingY);
        builder.Append(",\"petOffset\":").Append(state.PetOffset);
        OverlayState.AppendString(builder, "petEvent", state.PetEvent ?? "");
        OverlayState.AppendString(builder, "petEventText", state.PetEventText ?? "");
        builder.Append(",\"petEventId\":").Append(state.PetEventId);
        OverlayState.AppendString(builder, "petEventAt", state.PetEventAt ?? "");
        builder.Append(",\"pageVersion\":").Append(OverlayState.PageVersion);
        builder.Append(",\"bpm\":").Append(state.Bpm);
        builder.Append(",\"beatEpochMs\":").Append(state.BeatEpochMs);
        builder.Append(",\"beatCount\":").Append(state.BeatCount);
        OverlayState.AppendString(builder, "accent", state.Accent ?? "#FF3B30");
        OverlayState.AppendString(builder, "titleColor", state.TitleColor ?? "#F5F8FC");
        OverlayState.AppendString(builder, "artistColor", state.ArtistColor ?? "#9FB0C6");
        builder.Append(",\"opacity\":").Append(state.Opacity.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        builder.Append(",\"style\":").Append(state.Style);
        builder.Append(",\"playing\":").Append(state.Playing ? "true" : "false");
        builder.Append(",\"hasTimeline\":").Append(state.HasTimeline ? "true" : "false");
        builder.Append(",\"timelineEstimated\":").Append(state.TimelineEstimated ? "true" : "false");
        builder.Append(",\"playedCount\":").Append(Math.Max(0, state.PlayedCount));
        builder.Append(",\"show\":").Append(snap.Lines.Count > 0 ? "true" : "false");
        builder.Append(",\"position\":").Append(state.Position.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        builder.Append(",\"duration\":").Append(state.Duration.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        builder.Append(",\"queueCount\":").Append(state.QueueCount);
        builder.Append(",\"pendingQueueCount\":").Append(state.PendingQueueCount);
        builder.Append(",\"queueListEnabled\":").Append(state.QueueListEnabled ? "true" : "false");
        OverlayState.AppendString(builder, "queueListCorner", state.QueueListCorner ?? "tr");
        builder.Append(",\"queueListScale\":").Append(state.QueueListScale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        QueueJson.AppendTo(builder, state.QueueList);
        builder.Append(",\"version\":").Append(snap.Version);
        builder.Append(',');
        OverlayState.AppendLyricLines(builder, snap.Lines);
        builder.Append('}');
        return builder.ToString();
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> AssetCache =
        new System.Collections.Concurrent.ConcurrentDictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
    private const int MaxCachedAssets = 512;

    private static void ServeThemeAsset(Stream client, string name, bool includeBody)
    {
        if (name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            name = name.Substring(0, name.Length - 4);
        }

        var file = ThemeAssetPath(name);
        if (file == null || !File.Exists(file))
        {
            WriteResponse(client, "404 Not Found", "text/plain; charset=utf-8", "not found", includeBody);
            return;
        }

        byte[] bytes;
        if (!AssetCache.TryGetValue(file, out bytes))
        {
            try { bytes = File.ReadAllBytes(file); }
            catch
            {
                WriteResponse(client, "404 Not Found", "text/plain; charset=utf-8", "not found", includeBody);
                return;
            }
            if (AssetCache.Count < MaxCachedAssets) AssetCache.TryAdd(file, bytes);
        }
        var header =
            "HTTP/1.1 200 OK\r\n" +
            "Content-Type: image/png\r\n" +
            "Content-Length: " + bytes.Length + "\r\n" +
            "Cache-Control: public, max-age=86400\r\n" +
            "X-Content-Type-Options: nosniff\r\n" +
            "Connection: close\r\n\r\n";
        var headerBytes = Encoding.ASCII.GetBytes(header);
        client.Write(headerBytes, 0, headerBytes.Length);
        if (!includeBody) return;
        client.Write(bytes, 0, bytes.Length);
    }

    private static string ThemeAssetPath(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        name = name.Trim();
        if (name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || name.Contains("..")) return null;
        if (!RegexSafeName(name)) return null;

        var baseDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "themes");
        var path = Path.Combine(baseDir, name + ".png");
        return path;
    }

    private static void ServeOutroAsset(Stream client, string name, bool includeBody)
    {
        var file = OutroAssetPath(name);
        if (file == null || !File.Exists(file))
        {
            WriteResponse(client, "404 Not Found", "text/plain; charset=utf-8", "not found", includeBody);
            return;
        }

        byte[] bytes;
        if (!AssetCache.TryGetValue(file, out bytes))
        {
            // 冷读竞争/独占锁/半截文件：回干净 404（no-store）且不污染缓存，绝不 0 字节空断连
            try { bytes = File.ReadAllBytes(file); }
            catch
            {
                WriteResponse(client, "404 Not Found", "text/plain; charset=utf-8", "not found", includeBody);
                return;
            }
            if (!IsCompleteOutroImage(file, bytes))
            {
                WriteResponse(client, "404 Not Found", "text/plain; charset=utf-8", "not found", includeBody);
                return;
            }
            if (AssetCache.Count < MaxCachedAssets) AssetCache.TryAdd(file, bytes);
        }

        var ct = OutroPolicy.ContentTypeForExtension(file);
        var header =
            "HTTP/1.1 200 OK\r\n" +
            "Content-Type: " + ct + "\r\n" +
            "Content-Length: " + bytes.Length + "\r\n" +
            "Cache-Control: public, max-age=86400\r\n" +
            "X-Content-Type-Options: nosniff\r\n" +
            "Connection: close\r\n\r\n";
        var headerBytes = Encoding.ASCII.GetBytes(header);
        client.Write(headerBytes, 0, headerBytes.Length);
        if (!includeBody) return;
        client.Write(bytes, 0, bytes.Length);
        client.Flush();
    }

    private static bool IsCompleteOutroImage(string path, byte[] b)
    {
        if (b == null || b.Length < 16) return false;
        var ext = Path.GetExtension(path ?? "").ToLowerInvariant();
        if (ext == ".jpg" || ext == ".jpeg")
        {
            if (b.Length < 128 || b[0] != 0xFF || b[1] != 0xD8 || b[2] != 0xFF) return false;
            var start = Math.Max(0, b.Length - 32);
            for (var i = start; i + 1 < b.Length; i++)
                if (b[i] == 0xFF && b[i + 1] == 0xD9) return true;
            return false;
        }
        if (ext == ".png")
        {
            if (b.Length < 64 || b[0] != 0x89 || b[1] != 0x50 || b[2] != 0x4E || b[3] != 0x47) return false;
            var pStart = Math.Max(0, b.Length - 24);
            for (var i = pStart; i + 3 < b.Length; i++)
                if (b[i] == (byte)'I' && b[i + 1] == (byte)'E' && b[i + 2] == (byte)'N' && b[i + 3] == (byte)'D') return true;
            return false;
        }
        if (ext == ".webp")
        {
            return b.Length >= 16 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' &&
                   b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P';
        }
        return false;
    }

    internal static string OutroAssetPath(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (!string.Equals(name, name.Trim(), StringComparison.Ordinal)) return null;
        if (name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || name.Contains("..")) return null;
        var ext = OutroPolicy.SafeExtensionOrEmpty(name).ToLowerInvariant();
        if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".webp") return null;
        var baseName = name.Substring(0, name.Length - ext.Length);
        if (!RegexSafeName(baseName)) return null;

        var baseDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "outro");
        return Path.Combine(baseDir, baseName + ext);
    }

    private static bool RegexSafeName(string name)
    {
        if (name.Length == 0 || name.Length > 40) return false;
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (!char.IsLetterOrDigit(c) && c != '-' && c != '_') return false;
        }
        return true;
    }

    private sealed class HttpRequestInfo
    {
        public string Method = "GET";
        public string Path = "/";
        public string Host = "";
        public string Range = "";
        public string Referer = "";
    }

    /// <summary>
    /// 读完整个请求头再回包：只读第一行就关闭连接，内核会发 RST，
    /// 客户端报 "connection was forcibly closed"。
    /// </summary>
    private static HttpRequestInfo ReadRequest(Stream stream)
    {
        var buffer = new byte[8192];
        var length = 0;
        while (length < buffer.Length)
        {
            var oldLength = length;
            var read = stream.Read(buffer, length, Math.Min(512, buffer.Length - length));
            if (read <= 0) break;
            length += read;
            // 滑窗检查本次新增与上次末尾交界区域，防止头与 body 一次到达时漏判 \r\n\r\n
            var scanStart = Math.Max(0, oldLength - 3);
            var headerEnd = false;
            for (var i = scanStart; i + 3 < length; i++)
            {
                if (buffer[i] == (byte)'\r' && buffer[i + 1] == (byte)'\n' &&
                    buffer[i + 2] == (byte)'\r' && buffer[i + 3] == (byte)'\n')
                {
                    length = i + 4;
                    headerEnd = true;
                    break;
                }
            }
            if (headerEnd) break;
        }

        if (length == 0) return null;

        var text = Encoding.ASCII.GetString(buffer, 0, length);
        var lines = text.Split(new[] { "\r\n" }, StringSplitOptions.None);
        if (lines.Length == 0 || lines[0].Length == 0) return null;

        var info = new HttpRequestInfo();
        var parts = lines[0].Split(' ');
        if (parts.Length >= 2)
        {
            info.Method = parts[0];
            info.Path = parts[1];
        }

        foreach (var line in lines)
        {
            if (line.StartsWith("Host:", StringComparison.OrdinalIgnoreCase))
            {
                info.Host = line.Substring(5).Trim();
                continue;
            }

            if (line.StartsWith("Range:", StringComparison.OrdinalIgnoreCase))
            {
                var rv = line.Substring(6).Trim();
                info.Range = string.IsNullOrEmpty(info.Range) ? rv : (info.Range + "," + rv);
                continue;
            }

            if (line.StartsWith("Referer:", StringComparison.OrdinalIgnoreCase))
            {
                info.Referer = line.Substring(8).Trim();
            }
        }

        return info;
    }

    /// <summary>叠加层页面：透明背景 + 和桌面浮窗一致的卡片刻法。</summary>
    private const string Page = @"<!DOCTYPE html>
<html lang=""zh-CN"">
<head>
<meta charset=""utf-8"">
<title>Music Toppin Overlay</title>
<style>
  html,body{margin:0;padding:0;width:100%;height:100%;background:transparent;overflow:hidden;
    font-family:'Microsoft YaHei UI','Microsoft YaHei',sans-serif;-webkit-font-smoothing:antialiased;}
  #wrap{display:none;padding:6px 6px 2px 6px;width:388px;box-sizing:border-box;}
  #wrap.on{display:block;}
  .card{position:relative;border-radius:10px;padding:12px 14px 17px 16px;
    background:rgba(14,17,23,.96);border:1px solid rgba(255,255,255,.14);
    box-shadow:0 10px 30px rgba(0,0,0,.45);overflow:hidden;}
  .accent{position:absolute;left:0;top:0;bottom:0;width:3px;background:var(--accent);}
  .row1{display:flex;align-items:center;gap:8px;margin-bottom:8px;}
  .dot{width:7px;height:7px;border-radius:50%;background:var(--accent);box-shadow:0 0 0 3px rgba(255,59,48,.16),0 0 10px var(--accent);}
  .tag{font-size:11px;font-weight:700;letter-spacing:.14em;color:var(--accent);}
  .time{margin-left:auto;font-family:Consolas,monospace;font-size:11px;color:rgba(159,176,198,.62);}
  .title{font-size:19px;line-height:1.36;font-weight:600;color:var(--title);word-break:break-word;}
  .artist{margin-top:5px;font-size:14px;line-height:1.4;color:var(--artist);word-break:break-word;}
  .req{margin-top:4px;font-size:11.5px;line-height:1.4;color:rgba(159,176,198,.78);word-break:break-word;}
  .req:empty{display:none;}
  .divider{height:1px;background:rgba(255,255,255,.08);margin:11px 0 9px;}
  .nav{display:flex;align-items:baseline;gap:7px;font-size:12.5px;color:rgba(245,248,252,.86);}
  .nav .k{font-size:10px;letter-spacing:.1em;color:rgba(159,176,198,.62);}
  .nav .v{white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .nav.next{margin-top:4px;display:none;}
  .nav.next.on{display:flex;}
  #toast{display:none;margin-top:8px;padding:8px 14px;border-radius:999px;
    background:rgba(14,17,23,.94);border:1px solid rgba(255,255,255,.16);color:#F5F8FC;font-size:13px;
    text-align:center;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  #toast.on{display:block;}
  .bar{position:absolute;left:0;right:0;bottom:0;height:2px;background:rgba(255,255,255,.08);}
  .bar i{display:block;height:100%;width:0;background:linear-gradient(90deg,var(--accent),#FF7A45);}
  .prev{margin-top:9px;border-radius:10px;padding:10px 14px;
    background:rgba(16,19,25,.9);border:1px solid rgba(255,255,255,.1);opacity:.66;display:none;}
  .prev.on{display:block;}
  .prev .tag2{font-size:10.5px;color:rgba(159,176,198,.62);}
  .prev .t2{margin-top:6px;font-size:16px;font-weight:700;color:rgba(245,248,252,.55);word-break:break-word;}
  .prev .a2{margin-top:3px;font-size:12.5px;color:rgba(159,176,198,.55);word-break:break-word;}

  /* 守望先锋模式（显示歌词）：1920×1080 画布，中央圆圈留空，左右卡片 */
  .hidden{display:none!important;}
  #ow{display:none;position:fixed;left:0;top:0;right:0;bottom:0;}
  #ow.on{display:block;}
  .ow-stage{position:absolute;left:50%;top:50%;width:1920px;height:1080px;transform-origin:center;--accent:#8fb8ff;}
  /* 紧凑模式：?ow=compact。900×320 的浏览器源，按 1920×1080 的 1:1 像素裁出「圆环 + 左右卡片」区域，
     用户直接把源拖到大招圆环上对齐即可，不需要铺满全屏，也不需要缩放 */
  .ow-stage.compact{left:-510px;top:-767px;transform:none!important;}
  /* ?ow=compact&align=1：对位辅助线，套准游戏大招圆环后去掉 &align=1 */
  .ow-stage.align .ow-halo{border:2px dashed rgba(255,110,110,.95);box-shadow:0 0 18px rgba(255,90,90,.75);}
  .ow-stage.align .ow-circle::after{content:' ';position:absolute;left:-28px;right:-28px;top:-1px;height:2px;background:#ff6b6b;box-shadow:0 0 8px #ff6b6b;}
  .ow-stage.align::before{content:""对齐：红圈套住大招圆环（非卡片），对好后去掉 &align=1"";position:fixed;right:8px;top:6px;color:#fff;background:rgba(0,0,0,.7);padding:4px 10px;border-radius:8px;font-size:11px;white-space:nowrap;}
  .ow-stage.compact .ow-toast{position:fixed;left:50%;top:10px;bottom:auto;transform:translateX(-50%);}
  /* 圆圈对齐守望先锋大招圆环（1280×720 实测：中心 640,627、直径约 70px → 1920 画布中心 960,940、直径 104px） */
  .ow-hud{position:absolute;left:0;right:0;bottom:var(--ow-ring-bottom,103px);height:var(--ow-ring,104px);display:flex;align-items:center;justify-content:center;}
  .ow-circle{position:relative;width:var(--ow-ring,104px);height:var(--ow-ring,104px);border-radius:50%;}
  /* 发光圆环画在宠物上面：猫趴在上沿，圈内始终完整可见 */
  .ow-halo{position:absolute;left:0;top:0;width:100%;height:100%;border-radius:50%;border:1px solid rgba(255,255,255,.20);box-shadow:0 0 10px rgba(143,184,255,.30);z-index:2;}
  .ow-pet{position:absolute;left:50%;top:calc(var(--ow-ring,104px) * -0.9);transform:translateX(-50%);z-index:1;
    width:calc(var(--ow-ring,104px) * 1.31);height:calc(var(--ow-ring,104px) * 1.31);pointer-events:none;}
  .ow-pet.hidden{display:none;}
  .ow-pet-inner{position:absolute;left:0;top:0;width:100%;height:100%;transform-origin:50% 95%;animation:owBreathe var(--ow-breathe-dur,3.8s) ease-in-out infinite;}
  .ow-pet-img,.ow-pet-tail{display:block;position:absolute;left:0;top:0;width:100%;height:100%;filter:drop-shadow(0 4px 8px rgba(0,0,0,.35));}
  .ow-pet-img{z-index:2;}
  .ow-pet-tail{z-index:1;animation:owWag 2.8s ease-in-out infinite;}
  .ow-pet[data-pet-theme=""siamese""] .ow-pet-tail{transform-origin:77% 51%;}
  .ow-pet[data-pet-theme=""dachshund""] .ow-pet-tail{transform-origin:78% 42%;}
  .ow-pet[data-pet-theme=""devon""] .ow-pet-tail{transform-origin:78% 43%;}
  .ow-pet.pet-beat .ow-pet-inner{animation:owBeat .22s ease-out;}
  @keyframes owBeat{0%{transform:scale(1);}35%{transform:scale(1.09,1.06);}100%{transform:scale(1);}}
  .ow-pet.pet-glow .ow-pet-img,.ow-pet.pet-glow .ow-pet-tail{filter:drop-shadow(0 0 14px rgba(143,184,255,.95)) drop-shadow(0 4px 8px rgba(0,0,0,.35));}
  .ow-pet.pet-hop .ow-pet-inner{animation:owHop .5s cubic-bezier(.3,1.5,.4,1);}
  @keyframes owWag{0%,100%{transform:rotate(0deg);}50%{transform:rotate(-6deg);}}
  @keyframes owBreathe{0%,100%{transform:translateY(0) scale(1,1);}50%{transform:translateY(-4px) scale(1.025,1.045);}}
  @keyframes owHop{0%,100%{transform:translateY(0);}40%{transform:translateY(-10px) scale(1.03);}}
  .ow-fx{position:absolute;left:50%;top:-6%;width:0;height:0;z-index:4;pointer-events:none;}
  .ow-fx span{position:absolute;font-size:18px;animation:owFloat 1.5s ease-out forwards;font-family:'Segoe UI Emoji','Apple Color Emoji',sans-serif;}
  .ow-halo.beat{animation:owHaloBeat .30s ease-out;}
  @keyframes owHaloBeat{0%{box-shadow:0 0 10px rgba(143,184,255,.30);}40%{box-shadow:0 0 26px rgba(143,184,255,.95);}100%{box-shadow:0 0 10px rgba(143,184,255,.30);}}
  @keyframes owFloat{0%{transform:translate(-50%,0) scale(.7);opacity:0}20%{opacity:1}100%{transform:translate(calc(-50% + var(--dx,0px)),-46px) scale(1.1);opacity:0}}
  .ow-deco span{position:absolute;left:50%;top:50%;font-size:17px;pointer-events:none;z-index:3;font-family:'Segoe UI Emoji','Apple Color Emoji',sans-serif;filter:drop-shadow(0 2px 4px rgba(0,0,0,.35));}
  .ow-toast{position:absolute;left:50%;bottom:400px;transform:translateX(-50%);padding:10px 20px;border-radius:10px;
    background:rgba(14,17,23,.92);color:#eaf2ff;font-size:18px;white-space:nowrap;opacity:0;transition:opacity .2s;pointer-events:none;}
  .ow-toast.on{opacity:1;}
  .ow-card{position:absolute;bottom:34px;width:340px;padding:16px 18px;box-sizing:border-box;border-radius:var(--lyric-radius,18px);background:rgba(14,17,23,.96);
    box-shadow:0 0 0 1px rgba(255,255,255,.10),0 0 0 1px rgba(143,184,255,.16),0 10px 26px rgba(0,0,0,.38);
    backdrop-filter:blur(4px);color:#eaf2ff;text-shadow:0 1px 4px rgba(0,0,0,.75);transition:opacity .2s;}
  /* 卡片避开天使（技能图标最多）的左右 UI：左卡 0.277-0.454，右卡 0.546-0.723；右下技能区从 0.744 开始 */
  .ow-left{left:532px;text-align:right;}
  .ow-right{left:1048px;text-align:left;}
  .ow-tag{font-size:12px;color:#a9bdd9;letter-spacing:1px;margin-bottom:6px;overflow-wrap:anywhere;}
  .ow-title{font-size:25px;font-weight:700;line-height:1.25;margin-bottom:4px;overflow-wrap:anywhere;}
  .ow-artist{font-size:16px;color:#a9bcd3;margin-bottom:10px;overflow-wrap:anywhere;}
  .ow-meta{font-size:12px;color:#8ea1b8;margin-bottom:8px;overflow-wrap:anywhere;}
  .ow-bar{height:4px;border-radius:2px;background:rgba(255,255,255,.14);overflow:hidden;margin:8px 0 6px;}
  .ow-fill{height:100%;width:0;background:linear-gradient(90deg,var(--accent),#ff8a5c);}
  .ow-time{font-size:12px;color:#9fb0c6;display:flex;justify-content:space-between;}
  .ow-lyric{font-size:calc(18px * var(--lyric-scale,1));line-height:1.6;color:#eaf2ff;transition:opacity .18s;overflow-wrap:anywhere;}
  .ow-lyric.next{opacity:.72;font-size:calc(16px * var(--lyric-scale,1));margin-top:6px;}
  /* 取不到歌词时：右侧降级成浅色「上一首」卡片 */
  .ow-right.fallback{opacity:.72;}
  .ow-right.fallback .ow-fb-title{font-size:19px;font-weight:600;line-height:1.35;color:#dfe7f3;overflow-wrap:anywhere;}
  .ow-right.fallback .ow-fb-artist{font-size:14px;color:#9fb0c6;margin-top:5px;overflow-wrap:anywhere;}
  .ow-fallback.hidden{display:none;}
  /* 点歌列表（仅浏览器源；位置和大小可配） */
  #owQueue{position:fixed;z-index:9;width:340px;max-width:calc(100vw - 48px);padding:10px 14px;border-radius:12px;background:rgba(14,17,23,.82);
    box-shadow:0 0 0 1px rgba(255,255,255,.10);color:#eaf2ff;font-family:'Microsoft YaHei UI',sans-serif;pointer-events:none;}
  #owQueue.hidden{display:none;}
  #owQueue.q-tl{left:24px;top:24px;}
  #owQueue.q-tr{right:24px;top:24px;}
  #owQueue.q-bl{left:24px;bottom:24px;}
  #owQueue.q-br{right:24px;bottom:24px;}
  #owQueue .q-title{font-size:calc(var(--q-scale,1) * 12px);color:#a9bdd9;letter-spacing:1px;margin-bottom:6px;}
  #owQueue .q-row{display:flex;align-items:center;gap:8px;font-size:calc(var(--q-scale,1) * 14px);line-height:1.35;color:#dfe7f3;white-space:nowrap;overflow:hidden;}
  #owQueue .q-idx{color:#8ea1b8;width:calc(var(--q-scale,1) * 20px);flex:none;text-align:center;}
  #owQueue .q-name{flex:1;line-height:1.35;overflow:hidden;text-overflow:ellipsis;}
  #owQueue .q-who{color:#9fb0c6;font-size:calc(var(--q-scale,1) * 12px);line-height:1.35;flex:none;max-width:calc(var(--q-scale,1) * 120px);overflow:hidden;text-overflow:ellipsis;white-space:nowrap;}
  #owQueue .q-current .q-idx{color:var(--accent,#FF3B30);}
  #owQueue .q-current .q-name{color:#ffffff;font-weight:600;}
  #owQueue .q-pinned .q-name{color:#FFD166;font-weight:700;}
  #owQueue .q-empty{color:#8ea1b8;font-size:calc(var(--q-scale,1) * 12px);opacity:.88;}

  /* 付费留言（醒目留言 / SC）：所有样式共用，固定在直播画面顶部 */
  .sc-banner{position:fixed;left:50%;top:20px;transform:translate(-50%,-12px);z-index:30;display:none;
    min-width:280px;max-width:92vw;box-sizing:border-box;padding:10px 16px 12px;border-radius:14px;
    background:rgba(14,17,23,.94);border:1px solid var(--sc-color,#FFD166);
    box-shadow:0 10px 30px rgba(0,0,0,.45),0 0 0 1px rgba(255,255,255,.06);
    color:#fff;opacity:0;transition:opacity .25s ease,transform .25s ease;pointer-events:none;
    font-family:'Microsoft YaHei UI','Microsoft YaHei',sans-serif;}
  .sc-banner.sc-pos-top{top:20px;bottom:auto;transform:translate(-50%,-12px);}
  .sc-banner.sc-pos-bottom{top:auto;bottom:16px;transform:translate(-50%,12px);}
  .sc-banner.on{display:block;opacity:1;transform:translate(-50%,0);}
  .sc-head{display:flex;align-items:center;gap:8px;font-size:12px;color:rgba(255,255,255,.72);}
  .sc-price{flex:none;font-weight:800;font-size:14px;line-height:1.2;color:#1b1500;background:var(--sc-color,#FFD166);border-radius:999px;padding:2px 9px;}
  .sc-user{font-weight:700;font-size:13px;color:#fff;max-width:240px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;}
  .sc-kind{margin-left:auto;flex:none;font-size:11px;letter-spacing:.08em;color:rgba(255,255,255,.55);}
  .sc-text{margin-top:6px;font-size:16px;line-height:1.45;color:#fff;word-break:break-word;white-space:pre-wrap;}
  .sc-song{margin-top:6px;font-size:11.5px;color:var(--sc-color,#FFD166);word-break:break-word;}
  .sc-song:empty{display:none;}
  .sc-bar{margin-top:8px;height:3px;border-radius:2px;background:rgba(255,255,255,.16);overflow:hidden;}
  .sc-bar i{display:block;height:100%;width:100%;background:var(--sc-color,#FFD166);transition:width .2s linear;}
  @media (max-height:340px){
    .sc-banner{min-width:240px;padding:7px 11px 9px;border-radius:11px;}
    .sc-head{font-size:11px;}
    .sc-price{font-size:12.5px;padding:1px 7px;}
    .sc-text{font-size:13.5px;}
    .sc-song{font-size:10.5px;}
    /* 小源里卡片 + 歌词 + SC 抢同一块地方：SC 显示时先让歌词避让 */
    body.has-sc #lyricsGlobal{opacity:0;}
  }
  /* 440×240 黑胶源几乎没有空白：歌词、SC、点歌列表与黑胶卡协调避让互不重叠 */
  @media (max-height:260px){
    .sc-banner{width:94vw;min-width:0;max-width:96vw;padding:2px 8px 3px;border-radius:8px;}
    .sc-banner.sc-pos-bottom{bottom:2px;}
    .sc-banner.sc-pos-top{top:2px;}
    .sc-head{font-size:9.5px;gap:4px;line-height:1.2;}
    .sc-price{font-size:10px;padding:0 4px;}
    .sc-user{font-size:10px;max-width:140px;}
    .sc-kind{font-size:8.5px;}
    .sc-text{font-size:11.5px;margin-top:1px;line-height:1.25;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
    .sc-song{display:none;}
    .sc-bar{margin-top:2px;height:2px;}
    #lyricsGlobal.below-vinyl{top:auto;bottom:3px;width:min(var(--lyric-width,480px),94vw);padding:3px 10px;border-radius:10px;}
    #lyricsGlobal.below-vinyl .gl-lyric{font-size:13px;line-height:1.3;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
    #lyricsGlobal.below-vinyl .gl-lyric.next{font-size:10.5px;margin-top:1px;}
    body.style-vinyl.has-vinyl-lyrics #vinyl .vcard,
    body.style-vinyl.has-vinyl-lyrics #vinyl .vpeek{transform:scale(.78) translateY(-28px);}
    body.style-vinyl.has-sc #vinyl .vcard,
    body.style-vinyl.has-sc #vinyl .vpeek{transform:scale(.80) translateY(-22px);}
    body.style-vinyl.has-sc.sc-top #vinyl .vcard,
    body.style-vinyl.has-sc.sc-top #vinyl .vpeek{transform:scale(.80) translateY(22px);}
    body.style-vinyl.has-small-q #lyricsGlobal{opacity:0;}
    body.style-vinyl #owQueue{width:154px !important;padding:6px 8px;border-radius:10px;background:rgba(14,17,23,.90);border:1px solid rgba(255,255,255,.10);max-height:106px;overflow:hidden;box-sizing:border-box;}
    body.style-vinyl #owQueue.q-tl{left:6px;top:6px;right:auto;bottom:auto;}
    body.style-vinyl #owQueue.q-tr{right:6px;top:6px;left:auto;bottom:auto;}
    body.style-vinyl #owQueue.q-bl{left:6px;bottom:6px;right:auto;top:auto;}
    body.style-vinyl #owQueue.q-br{right:6px;bottom:6px;left:auto;top:auto;}
    body.style-vinyl #owQueue .q-title{font-size:10px;margin-bottom:3px;}
    body.style-vinyl #owQueue .q-row{font-size:10.5px;gap:4px;}
    body.style-vinyl #owQueue .q-idx{width:14px;}
    body.style-vinyl #owQueue .q-who{display:none;}
    body.style-vinyl.has-small-q.sq-tl #vinyl .vcard,
    body.style-vinyl.has-small-q.sq-tl #vinyl .vpeek{transform:scale(.62) translate(122px,62px);}
    body.style-vinyl.has-small-q.sq-tr #vinyl .vcard,
    body.style-vinyl.has-small-q.sq-tr #vinyl .vpeek{transform:scale(.62) translate(-122px,62px);}
    body.style-vinyl.has-small-q.sq-bl #vinyl .vcard,
    body.style-vinyl.has-small-q.sq-bl #vinyl .vpeek{transform:scale(.62) translate(122px,-62px);}
    body.style-vinyl.has-small-q.sq-br #vinyl .vcard,
    body.style-vinyl.has-small-q.sq-br #vinyl .vpeek{transform:scale(.62) translate(-122px,-62px);}
  }

  /* 全局歌词浮层（样式 0/2/4 用；样式 3 仍用 ow-right 内歌词） */
  #lyricsGlobal{position:fixed;left:50%;top:50%;transform:translate(-50%,-50%);z-index:8;width:var(--lyric-width,480px);box-sizing:border-box;padding:10px 14px;border-radius:var(--lyric-radius,18px);background:rgba(10,12,18,.30);text-align:center;font-family:'Microsoft YaHei UI',sans-serif;pointer-events:none;text-shadow:0 2px 6px rgba(0,0,0,.55);}
  #lyricsGlobal.hidden{display:none;}
  #lyricsGlobal.below-card{top:calc(50% + 125px);}
  #lyricsGlobal.below-vinyl{top:calc(50% + 135px);}
  .gl-lyric{font-size:calc(20px * var(--lyric-scale,1));font-weight:600;line-height:1.5;color:#eaf2ff;overflow-wrap:anywhere;}
  .gl-lyric.next{font-size:calc(15px * var(--lyric-scale,1));font-weight:400;opacity:.72;margin-top:4px;}
  @keyframes lyricFade{from{opacity:0;transform:translateY(4px);}to{opacity:1;transform:translateY(0);}}
  @keyframes lyricUp{from{opacity:0;transform:translateY(10px);}to{opacity:1;transform:translateY(0);}}
  .anim-fade{animation:lyricFade .28s ease;}
  .anim-scroll{animation:lyricUp .34s ease;}
  .karaoke{background:linear-gradient(90deg,var(--lyric-hi,#ffffff) 0%,var(--lyric-hi,#ffffff) var(--lyric-fill,0%),var(--lyric-dim,rgba(234,242,255,.38)) var(--lyric-fill,0%),var(--lyric-dim,rgba(234,242,255,.38)) 100%);-webkit-background-clip:text;background-clip:text;color:transparent;}

  /* 黑胶卡片（样式 4，浏览器源 440×240 1:1 像素；有封面切换斜探构图，无封面回退经典黑胶） */
  #vinyl{display:none;position:fixed;left:0;top:0;right:0;bottom:0;align-items:center;justify-content:center;font-family:'Microsoft YaHei UI',sans-serif;}
  #vinyl.on{display:flex;}
  .vcard{width:400px;height:200px;box-sizing:border-box;border-radius:24px;padding:14px 16px;display:flex;gap:14px;overflow:hidden;transition:transform .2s ease;
    background:rgba(15,17,22,.96);box-shadow:0 0 0 1px rgba(255,255,255,.08),0 18px 48px rgba(0,0,0,.45);color:#eaf2ff;}
  .vdisc{width:140px;height:140px;border-radius:50%;flex:0 0 auto;align-self:center;position:relative;
    background:
      conic-gradient(from 0deg, rgba(255,255,255,0) 0deg 28deg, rgba(255,255,255,.16) 44deg 62deg, rgba(255,255,255,0) 78deg 208deg, rgba(255,255,255,.14) 224deg 242deg, rgba(255,255,255,0) 258deg 360deg),
      radial-gradient(circle at 50% 50%, #2a2e37 0 18%, #14171d 19% 22%, #1d2129 23% 38%, #12151a 39% 58%, #1b1f27 59% 74%, #101319 75% 100%);
    box-shadow:inset 0 0 0 2px rgba(255,255,255,.08),inset 0 0 22px rgba(0,0,0,.8);
    animation:vinylspin 9s linear infinite;animation-play-state:paused;}
  #vinyl.playing .vdisc{animation-play-state:running;}
  .vlabel{position:absolute;left:50%;top:50%;width:54px;height:54px;margin:-27px 0 0 -27px;border-radius:50%;background:var(--accent,#FF3B30);box-shadow:inset 0 0 0 3px rgba(0,0,0,.18);}
  .vhole{position:absolute;left:50%;top:50%;width:8px;height:8px;margin:-4px 0 0 -4px;border-radius:50%;background:#0b0d11;}
  .vtext{flex:1;min-width:0;display:flex;flex-direction:column;justify-content:center;}
  .vtitle{font-size:20px;font-weight:700;line-height:1.25;max-height:2.5em;overflow:hidden;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;}
  .vartist{font-size:13px;color:#9fb0c6;margin-top:4px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;}
  .vreq{font-size:11px;color:#7f8ea4;margin-top:2px;min-height:14px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;}
  .veq{display:flex;gap:3px;align-items:flex-end;height:12px;margin-top:6px;}
  .veq i{display:block;width:3px;background:var(--accent,#FF3B30);height:30%;border-radius:2px;animation:veq 1.1s ease-in-out infinite;}
  .veq i:nth-child(2){animation-delay:.15s}.veq i:nth-child(3){animation-delay:.3s}.veq i:nth-child(4){animation-delay:.45s}
  .vbar{height:4px;border-radius:2px;background:rgba(255,255,255,.14);overflow:hidden;margin-top:8px;}
  .vfill{height:100%;width:0;background:var(--accent,#FF3B30);}
  .vtimes{display:flex;justify-content:space-between;font-size:11px;color:#9fb0c6;margin-top:6px;}
  .vnext{font-size:11px;color:#8ea1b8;margin-top:6px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .vnext:empty{display:none;}
  .vpeek{display:none;position:relative;width:424px;height:212px;box-sizing:border-box;background:transparent;transition:transform .2s ease;}
  #vinyl.has-cover .vcard{display:none;}
  #vinyl.has-cover .vpeek{display:block;}
  .vpeek .vdisc{position:absolute;width:124px;height:124px;margin:0;z-index:1;}
  .vpeek .vlabel{width:46px;height:46px;margin:-23px 0 0 -23px;}
  .vpeek .vhole{width:7px;height:7px;margin:-3.5px 0 0 -3.5px;}
  .vsleeve{position:absolute;width:124px;height:124px;border-radius:14px;overflow:hidden;z-index:2;background:#101319;
    box-shadow:inset 0 0 0 1px rgba(255,255,255,.28),0 0 0 1px rgba(255,255,255,.22);}
  .vsleeve img{width:100%;height:100%;object-fit:cover;display:block;}
  .vpanel{position:absolute;left:186px;top:30px;width:228px;height:152px;box-sizing:border-box;border-radius:16px;padding:12px 14px;z-index:3;
    display:flex;flex-direction:column;justify-content:center;background:rgba(15,17,22,.96);border:1px solid rgba(255,255,255,.12);color:#eaf2ff;}
  .vpanel .vtitle{font-size:16.5px;}
  .vpanel .vartist{font-size:12px;margin-top:3px;}
  .vpanel .veq{display:none;}
  .vpanel .vbar{margin-top:7px;}
  .vpanel .vtimes{margin-top:4px;}
  .vpanel .vnext{margin-top:4px;}
  #vinyl.dir-tl .vpeek .vdisc{left:10px;top:18px;}
  #vinyl.dir-tl .vpeek .vsleeve{left:48px;top:56px;box-shadow:inset 4px 4px 10px rgba(0,0,0,.35),0 0 0 1px rgba(255,255,255,.28);}
  #vinyl.dir-tl .vpeek .vpanel{left:186px;}
  #vinyl.dir-bl .vpeek .vdisc{left:10px;top:70px;}
  #vinyl.dir-bl .vpeek .vsleeve{left:48px;top:32px;box-shadow:inset 4px -4px 10px rgba(0,0,0,.35),0 0 0 1px rgba(255,255,255,.28);}
  #vinyl.dir-bl .vpeek .vpanel{left:186px;}
  #vinyl.dir-tr .vpeek .vdisc{left:290px;top:18px;}
  #vinyl.dir-tr .vpeek .vsleeve{left:252px;top:56px;box-shadow:inset -4px 4px 10px rgba(0,0,0,.35),0 0 0 1px rgba(255,255,255,.28);}
  #vinyl.dir-tr .vpeek .vpanel{left:10px;}
  #vinyl.dir-br .vpeek .vdisc{left:290px;top:70px;}
  #vinyl.dir-br .vpeek .vsleeve{left:252px;top:32px;box-shadow:inset -4px -4px 10px rgba(0,0,0,.35),0 0 0 1px rgba(255,255,255,.28);}
  #vinyl.dir-br .vpeek .vpanel{left:10px;}
  @keyframes vinylspin{to{transform:rotate(360deg)}}
  @keyframes veq{0%,100%{height:25%}50%{height:95%}}
  /* 放在样式表末尾 + 更高特异性，防止后面的 #lyricsGlobal.below-vinyl{top:calc(50%+135px)} 覆盖小源歌词定位 */
  @media (max-height:260px){
    body.style-vinyl #lyricsGlobal.below-vinyl{top:auto;bottom:6px;transform:translateX(-50%);width:min(var(--lyric-width,480px),94vw);padding:3px 10px;border-radius:10px;}
    body.style-vinyl #lyricsGlobal.below-vinyl .gl-lyric{font-size:13px;line-height:1.3;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
    body.style-vinyl #lyricsGlobal.below-vinyl .gl-lyric.next{font-size:10.5px;margin-top:1px;}
    body.style-vinyl #owQueue{max-height:122px;}
  }
  /* ---- 扩展样式 5..12（与桌面浮窗同构，零外链）---- */
  #extStyle{position:fixed;inset:0;display:none;align-items:center;justify-content:center;padding:12px;pointer-events:none;font-family:""Microsoft YaHei UI"",""PingFang SC"",system-ui,sans-serif;transition:transform .18s ease;}
  #overlayToast{display:none;position:fixed;left:50%;transform:translateX(-50%);bottom:10px;max-width:90vw;z-index:80;padding:6px 12px;border-radius:999px;background:rgba(14,17,23,.95);border:1px solid rgba(255,255,255,.18);color:#F5F8FC;font-size:12.5px;line-height:1.35;text-align:center;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;pointer-events:none;}
  #overlayToast.on{display:block;}
  body.style-ext #overlayToast{top:10px;bottom:auto;}
  body.style-ext.sc-top #overlayToast{top:auto;bottom:10px;}
  @media (max-height:340px){
    body.style-ext.has-sc:not(.sc-top) #extStyle{transform:translateY(-16px) scale(.78);}
    body.style-ext.has-sc.sc-top #extStyle{transform:translateY(16px) scale(.78);}
    body.style-ext.has-ext-toast #extStyle{transform:translateY(16px) scale(.76);}
    body.style-ext.has-sc:not(.sc-top).has-ext-toast #extStyle,
    body.style-ext.has-sc.sc-top.has-ext-toast #extStyle{transform:translateY(0) scale(.7);}
  }
  @media (max-height:300px){
    body.style-ext #owQueue{width:158px !important;max-width:calc(100vw - 12px);padding:6px 8px;border-radius:10px;background:rgba(14,17,23,.90);border:1px solid rgba(255,255,255,.10);max-height:122px;overflow:hidden;box-sizing:border-box;}
    body.style-ext #owQueue.q-tl{left:6px;top:6px;right:auto;bottom:auto;}
    body.style-ext #owQueue.q-tr{right:6px;top:6px;left:auto;bottom:auto;}
    body.style-ext #owQueue.q-bl{left:6px;bottom:6px;right:auto;top:auto;}
    body.style-ext #owQueue.q-br{right:6px;bottom:6px;left:auto;top:auto;}
    body.style-ext #owQueue .q-title{font-size:10px;margin-bottom:3px;}
    body.style-ext #owQueue .q-row{font-size:10.5px;gap:4px;}
    body.style-ext #owQueue .q-idx{width:14px;}
    body.style-ext #owQueue .q-who{display:none;}
    body.style-ext #owQueue .q-empty{font-size:10px;}
    body.style-ext.has-small-q.sq-tl #extStyle{transform:translate(76px,22px) scale(.68);}
    body.style-ext.has-small-q.sq-tr #extStyle{transform:translate(-76px,22px) scale(.68);}
    body.style-ext.has-small-q.sq-bl #extStyle{transform:translate(76px,-22px) scale(.68);}
    body.style-ext.has-small-q.sq-br #extStyle{transform:translate(-76px,-22px) scale(.68);}
    body.style-ext.has-small-q.has-sc.sq-tl #extStyle,
    body.style-ext.has-small-q.has-ext-toast.sq-tl #extStyle{transform:translate(78px,0) scale(.64);}
    body.style-ext.has-small-q.has-sc.sq-tr #extStyle,
    body.style-ext.has-small-q.has-ext-toast.sq-tr #extStyle{transform:translate(-78px,0) scale(.64);}
    body.style-ext.has-small-q.has-sc.sq-bl #extStyle,
    body.style-ext.has-small-q.has-ext-toast.sq-bl #extStyle{transform:translate(78px,0) scale(.64);}
    body.style-ext.has-small-q.has-sc.sq-br #extStyle,
    body.style-ext.has-small-q.has-ext-toast.sq-br #extStyle{transform:translate(-78px,0) scale(.64);}
    /* OpenCode hotfix 边界收紧：通用矮源紧凑点歌列表（覆盖普通样式 0–3 在 ≤300px 高小源与高缩放下多行放大超出视口底部的问题；与上方扩展样式规则同值，并加视口高度封顶） */
    body #owQueue{width:158px !important;max-width:calc(100vw - 12px);padding:6px 8px;border-radius:10px;background:rgba(14,17,23,.90);border:1px solid rgba(255,255,255,.10);max-height:min(122px,calc(100vh - 12px));overflow:hidden;box-sizing:border-box;}
    body #owQueue.q-tl{left:6px;top:6px;right:auto;bottom:auto;}
    body #owQueue.q-tr{right:6px;top:6px;left:auto;bottom:auto;}
    body #owQueue.q-bl{left:6px;bottom:6px;right:auto;top:auto;}
    body #owQueue.q-br{right:6px;bottom:6px;left:auto;top:auto;}
    body #owQueue .q-title{font-size:10px;margin-bottom:3px;}
    body #owQueue .q-row{font-size:10.5px;gap:4px;}
    body #owQueue .q-idx{width:14px;}
    body #owQueue .q-who{display:none;}
    body #owQueue .q-empty{font-size:10px;}
    /* 水平区间硬隔离避让：flex 容器限制在列表外侧剩余区域并缩放居中，不依赖卡片具体宽度，面积重叠恒为 0（避开位置同步定位） */
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-tl #extStyle,
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-bl #extStyle{left:170px;right:0px;top:0;bottom:0;transform:scale(.62);transition:none !important;}
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-tr #extStyle,
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-br #extStyle{left:0px;right:170px;top:0;bottom:0;transform:scale(.62);transition:none !important;}
  }
  @media (max-height:300px) and (max-width:430px){
    /* ≤430px 超窄矮源：列表再收窄到 128px，卡片容器让开至 140px 外并缩放 .48，保证双侧均不出视口且零重叠 */
    body.style-ext #owQueue{width:128px !important;}
    body #owQueue{width:128px !important;}
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-tl #extStyle,
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-bl #extStyle{left:140px;right:0px;top:0;bottom:0;transform:scale(.48);transition:none !important;}
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-tr #extStyle,
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-br #extStyle{left:0px;right:140px;top:0;bottom:0;transform:scale(.48);transition:none !important;}
  }
  @media (min-height:301px) and (max-height:360px) and (max-width:1000px){
    /* RA-R129-M2：扩展样式 301–360px 窄源（如 ?ow=compact 900×320、640×360）默认 100% 缩放下的紧凑列表与水平硬隔离（与 ≤300px 区间不重叠，值保持一致） */
    body.style-ext #owQueue{width:158px !important;max-width:calc(100vw - 12px);padding:6px 8px;border-radius:10px;background:rgba(14,17,23,.90);border:1px solid rgba(255,255,255,.10);max-height:min(122px,calc(100vh - 12px));overflow:hidden;box-sizing:border-box;}
    body.style-ext #owQueue.q-tl{left:6px;top:6px;right:auto;bottom:auto;}
    body.style-ext #owQueue.q-tr{right:6px;top:6px;left:auto;bottom:auto;}
    body.style-ext #owQueue.q-bl{left:6px;bottom:6px;right:auto;top:auto;}
    body.style-ext #owQueue.q-br{right:6px;bottom:6px;left:auto;top:auto;}
    body.style-ext #owQueue .q-title{font-size:10px;margin-bottom:3px;}
    body.style-ext #owQueue .q-row{font-size:10.5px;gap:4px;}
    body.style-ext #owQueue .q-idx{width:14px;}
    body.style-ext #owQueue .q-who{display:none;}
    body.style-ext #owQueue .q-empty{font-size:10px;}
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-tl #extStyle,
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-bl #extStyle{left:170px;right:0px;top:0;bottom:0;transform:scale(.62);transition:none !important;}
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-tr #extStyle,
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-br #extStyle{left:0px;right:170px;top:0;bottom:0;transform:scale(.62);transition:none !important;}
  }
  @media (min-height:301px) and (max-height:360px) and (max-width:430px){
    body.style-ext #owQueue{width:128px !important;}
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-tl #extStyle,
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-bl #extStyle{left:140px;right:0px;top:0;bottom:0;transform:scale(.48);transition:none !important;}
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-tr #extStyle,
    body.style-ext:not(.hud-pos-sync).has-small-q.sq-br #extStyle{left:0px;right:140px;top:0;bottom:0;transform:scale(.48);transition:none !important;}
  }
  @media (min-height:301px) and (max-height:360px) and (max-width:1000px){
    /* 顶部 SC（?sc=top）在场时容器下移 96px 给顶部横幅让位，保持水平硬隔离且卡片自身不碰横幅 */
    body.style-ext:not(.hud-pos-sync).has-sc.sc-top.has-small-q.sq-tl #extStyle,
    body.style-ext:not(.hud-pos-sync).has-sc.sc-top.has-small-q.sq-bl #extStyle{top:96px;}
    body.style-ext:not(.hud-pos-sync).has-sc.sc-top.has-small-q.sq-tr #extStyle,
    body.style-ext:not(.hud-pos-sync).has-sc.sc-top.has-small-q.sq-br #extStyle{top:96px;}
  }
  #extStyle.on{display:flex;}
  #extStyle .ext-card{display:none;}
  #extStyle .ext-card.on{display:block;}
  @keyframes extEq{0%,100%{transform:scaleY(.28)}50%{transform:scaleY(1)}}
  @keyframes extBlink{0%,49%{opacity:1}50%,100%{opacity:.28}}
  @keyframes extPx{0%,100%{height:22%}50%{height:96%}}
  @keyframes extVfd{0%,100%{transform:scaleY(.28)}35%{transform:scaleY(.92)}68%{transform:scaleY(.55)}}
  #extStyle.is-paused .ext-anim{animation-play-state:paused !important;}
  #extStyle.is-paused .ext-eq-bar{transform:scaleY(.2) !important;}
  /* 5: 液态玻璃封面卡 */
  .ext-lg{position:relative;isolation:isolate;width:388px;max-width:96vw;border-radius:24px;padding:15px 16px 14px;background:linear-gradient(145deg,rgba(18,26,46,.82),rgba(22,24,44,.78));border:1px solid rgba(255,255,255,.36);box-shadow:0 20px 46px rgba(6,10,24,.48),inset 0 1.5px 0 rgba(255,255,255,.78),inset 0 -1px 0 rgba(255,255,255,.20),inset 1px 0 0 rgba(255,255,255,.30);overflow:hidden;color:#fff;}
  .ext-lg-bg{position:absolute;inset:-24px;z-index:0;pointer-events:none;overflow:hidden;}
  .ext-lg-bg img{width:100%;height:100%;object-fit:cover;transform:scale(1.36);opacity:0;transition:opacity .45s ease;filter:saturate(140%) contrast(1.04) brightness(.88);}
  .ext-lg-bg img.ok{opacity:.95;}
  .ext-lg-glow{position:absolute;inset:-35%;z-index:0;background:radial-gradient(circle at 24% 30%,rgba(96,165,250,.50),transparent 44%),radial-gradient(circle at 80% 72%,rgba(244,114,182,.40),transparent 46%),radial-gradient(circle at 52% 95%,rgba(56,189,248,.28),transparent 40%);filter:blur(26px);pointer-events:none;transition:opacity .45s ease;}
  #ext5.has-cov-bg .ext-lg-glow{opacity:.24;}
  .ext-lg-lens{position:absolute;inset:0;z-index:1;pointer-events:none;border-radius:inherit;background:linear-gradient(150deg,rgba(14,20,36,.34) 0%,rgba(14,20,36,.42) 48%,rgba(8,12,24,.56) 100%);-webkit-backdrop-filter:blur(14px) saturate(195%) brightness(.95);backdrop-filter:url(#hudLiquidRefract) blur(12px) saturate(195%) brightness(.95);}
  #ext5.has-cov-bg .ext-lg-lens{background:linear-gradient(155deg,rgba(10,15,28,.66) 0%,rgba(10,15,28,.72) 50%,rgba(8,12,24,.80) 100%);}
  .ext-lg::before{content:"""";position:absolute;left:-14%;right:-14%;top:-52%;height:96%;border-radius:50%;background:radial-gradient(ellipse at 50% 80%,rgba(255,255,255,.20) 0%,rgba(255,255,255,.07) 42%,rgba(255,255,255,0) 70%);z-index:2;pointer-events:none;}
  .ext-lg::after{content:"""";position:absolute;inset:0;border-radius:inherit;padding:1.5px;background:linear-gradient(140deg,rgba(255,255,255,.78),rgba(255,255,255,.10) 34%,rgba(125,211,252,.38) 68%,rgba(244,114,182,.42));-webkit-mask:linear-gradient(#000 0 0) content-box,linear-gradient(#000 0 0);-webkit-mask-composite:xor;mask-composite:exclude;z-index:3;pointer-events:none;}
  .ext-lg-top{position:relative;z-index:4;display:flex;align-items:center;gap:13px;text-shadow:0 1px 10px rgba(0,0,0,.72),0 0 2px rgba(0,0,0,.45);}
  .ext-lg-cov{width:62px;height:62px;border-radius:14px;overflow:hidden;flex-shrink:0;background:linear-gradient(135deg,#38bdf8,#6366f1 55%,#ec4899);box-shadow:0 8px 20px rgba(0,0,0,.35);border:1px solid rgba(255,255,255,.4);}
  .ext-lg-cov img,.ext-di-cov img,.ext-k-cov img{width:100%;height:100%;object-fit:cover;display:none;}
  .ext-lg-cov img.ok,.ext-di-cov img.ok,.ext-k-cov img.ok{display:block;}
  .ext-lg-meta{min-width:0;flex:1;}
  .ext-lg-tag{font-size:11px;color:rgba(224,242,254,.94);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-lg-title{font-size:17px;font-weight:700;margin-top:2px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-lg-artist{font-size:12.5px;color:rgba(241,245,249,.92);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-lg-lyr{position:relative;z-index:4;margin-top:12px;text-shadow:0 1px 10px rgba(0,0,0,.72),0 0 2px rgba(0,0,0,.45);}
  .ext-lg-l1{font-size:13.5px;font-weight:600;color:#fff;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-lg-l2{font-size:11.5px;color:rgba(255,255,255,.86);margin-top:2px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;min-height:16px;}
  .ext-lg-bar{position:relative;z-index:4;height:5px;border-radius:99px;background:rgba(255,255,255,.24);overflow:hidden;margin-top:11px;}
  .ext-lg-bar i{display:block;height:100%;width:0;border-radius:99px;background:linear-gradient(90deg,#e0f2fe,#fff);}
  .ext-lg-times{position:relative;z-index:4;display:flex;justify-content:space-between;font-size:11px;font-family:Consolas,monospace;color:rgba(241,245,249,.92);margin-top:4px;text-shadow:0 1px 10px rgba(0,0,0,.72),0 0 2px rgba(0,0,0,.45);}
  /* 6: 灵动岛音浪胶囊 */
  .ext-di{position:relative;display:none;align-items:center;gap:11px;width:336px;max-width:96vw;height:62px;padding:0 15px 0 11px;border-radius:999px;background:rgba(11,13,19,.94);border:1px solid rgba(255,255,255,.16);box-shadow:0 14px 32px rgba(0,0,0,.48),inset 0 1px 0 rgba(255,255,255,.16);color:#f8fafc;overflow:hidden;}
  .ext-di.on{display:flex !important;}
  .ext-di-cov{width:40px;height:40px;border-radius:50%;overflow:hidden;flex-shrink:0;background:linear-gradient(135deg,#f97316,#ec4899);border:1px solid rgba(255,255,255,.25);}
  .ext-di-mid{min-width:0;flex:1;}
  .ext-di-title{font-size:14px;font-weight:700;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-di-sub{font-size:11.5px;color:rgba(125,211,252,.92);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;margin-top:1px;}
  .ext-di-eq{display:flex;align-items:flex-end;gap:3px;height:20px;flex-shrink:0;}
  .ext-di-eq span{width:3px;height:20px;border-radius:99px;transform-origin:bottom;animation:extEq .95s ease-in-out infinite;}
  .ext-di-prog{position:absolute;left:24px;right:24px;bottom:0;height:2.5px;background:rgba(255,255,255,.14);border-radius:99px;overflow:hidden;}
  .ext-di-prog i{display:block;height:100%;width:0;background:linear-gradient(90deg,#60a5fa,#a78bfa,#f472b6);}
  /* 7: 极简电影字幕 */
  .ext-cine{width:400px;max-width:96vw;text-align:center;color:#f8fafc;text-shadow:0 2px 14px rgba(0,0,0,.78);}
  .ext-cine-pill{display:inline-flex;align-items:center;gap:6px;padding:4px 12px;border-radius:99px;background:rgba(15,23,42,.54);border:1px solid rgba(255,255,255,.24);font-size:11.5px;color:#f1f5f9;max-width:92%;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-cine-dot{width:6px;height:6px;border-radius:50%;background:#38bdf8;flex-shrink:0;animation:extBlink 1.2s steps(2,end) infinite;}
  .ext-cine-l1{font-size:21px;font-weight:700;margin-top:10px;line-height:1.3;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-cine-l2{font-size:13.5px;color:rgba(241,245,249,.76);margin-top:4px;min-height:20px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-cine-foot{display:flex;align-items:center;justify-content:center;gap:9px;margin-top:10px;font-size:11px;font-family:Consolas,monospace;color:rgba(241,245,249,.82);}
  .ext-cine-bar{width:160px;height:2.5px;border-radius:99px;background:rgba(255,255,255,.28);overflow:hidden;}
  .ext-cine-bar i{display:block;height:100%;width:0;background:linear-gradient(90deg,#7dd3fc,#fff);}
  /* 8: 日系杂志侧标 */
  .ext-ed{display:none;align-items:stretch;gap:14px;width:392px;max-width:96vw;color:#f8fafc;text-shadow:0 2px 12px rgba(0,0,0,.72);}
  .ext-ed.on{display:flex !important;}
  .ext-ed-rail{display:flex;flex-direction:column;align-items:center;padding:2px 0;flex-shrink:0;}
  .ext-ed-dot{width:8px;height:8px;border-radius:50%;background:#fb7185;box-shadow:0 0 8px rgba(251,113,133,.8);}
  .ext-ed-line{width:2px;flex:1;margin:6px 0;background:linear-gradient(180deg,rgba(251,113,133,.88),rgba(255,255,255,.12));}
  .ext-ed-no{font-size:10.5px;font-family:Consolas,monospace;font-weight:700;color:rgba(248,250,252,.86);}
  .ext-ed-body{min-width:0;flex:1;}
  .ext-ed-eye{font-size:10.5px;font-weight:700;letter-spacing:1.2px;color:#fda4af;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-ed-l1{font-size:21px;font-weight:700;margin-top:4px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-ed-l2{font-size:13px;color:rgba(241,245,249,.78);margin-top:5px;padding-left:10px;border-left:2px solid rgba(255,255,255,.45);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;min-height:18px;}
  .ext-ed-bar{height:2.5px;border-radius:99px;background:rgba(255,255,255,.26);overflow:hidden;margin-top:11px;}
  .ext-ed-bar i{display:block;height:100%;width:0;background:linear-gradient(90deg,#fb7185,#fda4af);}
  .ext-ed-foot{display:flex;justify-content:space-between;gap:10px;font-size:11.5px;margin-top:5px;color:rgba(248,250,252,.88);}
  .ext-ed-foot span:first-child{white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-ed-foot span:last-child{font-family:Consolas,monospace;flex-shrink:0;}
  /* 9: 逐字流光歌词 */
  .ext-karaoke{width:392px;max-width:96vw;color:#f8fafc;}
  .ext-k-top{display:flex;align-items:center;gap:10px;}
  .ext-k-cov{width:28px;height:28px;border-radius:7px;overflow:hidden;flex-shrink:0;background:linear-gradient(135deg,#38bdf8,#818cf8);border:1px solid rgba(255,255,255,.35);}
  .ext-k-info{min-width:0;flex:1;text-shadow:0 1px 10px rgba(0,0,0,.72);}
  .ext-k-title{font-size:12px;font-weight:700;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-k-meta{font-size:10.5px;color:rgba(226,232,240,.82);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-k-l1{font-size:23px;font-weight:700;margin-top:9px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;background-image:linear-gradient(90deg,#38bdf8 0%,#e0f2fe var(--k-fill,0%),rgba(255,255,255,.46) var(--k-fill,0%),rgba(255,255,255,.46) 100%);-webkit-background-clip:text;background-clip:text;color:transparent;filter:drop-shadow(0 2px 10px rgba(0,0,0,.72));}
  .ext-k-l2{font-size:13px;color:rgba(241,245,249,.76);margin-top:4px;min-height:19px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;text-shadow:0 1px 10px rgba(0,0,0,.72);}
  .ext-k-bar{height:2.5px;border-radius:99px;background:rgba(255,255,255,.26);overflow:hidden;margin-top:10px;}
  .ext-k-bar i{display:block;height:100%;width:0;background:linear-gradient(90deg,#38bdf8,#bae6fd);}
  /* 10: 无框 LED 点阵灯牌 */
  .ext-led{width:342px;max-width:96vw;border-radius:12px;padding:13px 16px;background:rgba(5,7,12,.80);border:1px solid rgba(255,176,0,.32);color:#ffb000;font-family:Consolas,ui-monospace,monospace;text-shadow:0 0 8px rgba(255,176,0,.45);}
  .ext-led-top{display:flex;justify-content:space-between;font-size:10.5px;opacity:.9;}
  .ext-led-dot{display:inline-block;width:7px;height:7px;border-radius:50%;background:#ffb000;margin-right:6px;animation:extBlink 1.2s steps(2,end) infinite;}
  .ext-led-mid{display:flex;align-items:center;gap:12px;margin-top:9px;}
  .ext-led-eq{display:flex;align-items:flex-end;gap:4px;height:28px;flex-shrink:0;}
  .ext-led-eq span{width:6px;background:#ffb000;animation:extPx .78s steps(4,end) infinite;}
  .ext-led-info{min-width:0;flex:1;font-family:""Microsoft YaHei UI"",sans-serif;}
  .ext-led-title{font-size:16px;font-weight:700;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-led-sub{font-size:11px;font-family:Consolas,monospace;opacity:.82;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-led-lyr{font-size:12px;margin-top:8px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;font-family:""Microsoft YaHei UI"",sans-serif;}
  .ext-led-dots{display:grid;grid-template-columns:repeat(16,1fr);gap:4px;margin-top:10px;}
  .ext-led-dots i{width:6px;height:6px;border-radius:50%;background:rgba(255,176,0,.24);display:block;}
  .ext-led-dots i.on{background:#ffb000;box-shadow:0 0 7px rgba(255,176,0,.6);}
  /* 11: 经典 GameBoy LCD */
  .ext-gb{width:326px;max-width:96vw;border-radius:10px 10px 24px 10px;padding:12px 14px 14px;background:linear-gradient(160deg,#646b77,#4b515c);border:1.5px solid rgba(255,255,255,.24);box-shadow:0 18px 34px rgba(0,0,0,.48);}
  .ext-gb-hdr{display:flex;justify-content:space-between;font-size:10px;font-family:Consolas,monospace;color:#e2e8f0;margin-bottom:7px;letter-spacing:.6px;}
  .ext-gb-batt{display:inline-block;width:7px;height:7px;border-radius:50%;background:#ef4444;box-shadow:0 0 6px #ef4444;margin-right:5px;animation:extBlink 1.2s steps(2,end) infinite;}
  .ext-gb-lcd{border-radius:4px;padding:10px 11px;background:#9bbc0f;border:2px solid #306230;color:#0f380f;font-family:Consolas,ui-monospace,monospace;}
  .ext-gb-top{display:flex;justify-content:space-between;font-size:11px;font-weight:700;border-bottom:2px solid rgba(15,56,15,.38);padding-bottom:4px;}
  .ext-gb-title{font-size:14.5px;font-weight:700;margin-top:7px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;font-family:""Microsoft YaHei UI"",sans-serif;}
  .ext-gb-artist{font-size:11px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;font-family:""Microsoft YaHei UI"",sans-serif;}
  .ext-gb-lyr{font-size:11.5px;margin-top:5px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;font-family:""Microsoft YaHei UI"",sans-serif;}
  .ext-gb-bar{display:grid;grid-template-columns:repeat(14,1fr);gap:2px;border:2px solid #0f380f;padding:2px;background:#8bac0f;margin-top:8px;}
  .ext-gb-bar i{height:7px;background:rgba(15,56,15,.18);display:block;}
  .ext-gb-bar i.on{background:#0f380f;}
  .ext-gb-foot{display:flex;justify-content:space-between;font-size:10px;font-weight:700;margin-top:5px;}
  /* 12: Hi-Fi 荧光管功放屏 */
  .ext-vfd{width:342px;max-width:96vw;border-radius:10px;padding:8px;background:linear-gradient(180deg,#1d2129,#0d1014);border:1px solid rgba(148,163,184,.3);box-shadow:0 18px 34px rgba(0,0,0,.55);}
  .ext-vfd-scr{border-radius:6px;padding:11px 13px;background:linear-gradient(180deg,#030a0c,#071316);border:1px solid rgba(56,249,215,.25);color:#38f9d7;font-family:Consolas,ui-monospace,monospace;text-shadow:0 0 8px rgba(56,249,215,.45);}
  .ext-vfd-top{display:flex;justify-content:space-between;align-items:center;font-size:10.5px;border-bottom:1px solid rgba(56,249,215,.25);padding-bottom:5px;}
  .ext-vfd-badge{background:#38f9d7;color:#041214;font-weight:700;padding:0 4px;border-radius:2px;margin-right:5px;text-shadow:none;}
  .ext-vfd-mid{display:flex;align-items:flex-end;justify-content:space-between;gap:10px;margin-top:8px;}
  .ext-vfd-info{min-width:0;flex:1;font-family:""Microsoft YaHei UI"",sans-serif;}
  .ext-vfd-title{font-size:15.5px;font-weight:700;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-vfd-artist{font-size:11.5px;opacity:.82;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-vfd-lyr{font-size:11.5px;opacity:.92;margin-top:3px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ext-vfd-eq{display:flex;align-items:flex-end;gap:3px;flex-shrink:0;}
  .ext-vfd-bar{width:9px;height:36px;border-radius:1px;transform-origin:bottom;background:linear-gradient(180deg,#ef4444 0%,#ef4444 16%,#fbbf24 18%,#fbbf24 38%,#38f9d7 40%,#10b981 100%);animation:extVfd .9s steps(6,end) infinite;}
  .ext-vfd-prog{height:5px;background:rgba(56,249,215,.16);margin-top:9px;border-radius:1px;overflow:hidden;}
  .ext-vfd-prog i{display:block;height:100%;width:0;background:linear-gradient(90deg,#10b981,#38f9d7,#a5f3fc);}
  .ext-vfd-foot{display:flex;justify-content:space-between;font-size:10px;opacity:.8;margin-top:5px;}
  /* ---- 下播感谢模式 · 苹果液态玻璃折射叠层 ---- */
  #outroOverlay{position:fixed;inset:0;display:none;overflow:hidden;font-family:""Microsoft YaHei UI"",""PingFang SC"",system-ui,sans-serif;color:#fff;z-index:100;background:radial-gradient(circle at 20% 25%,rgba(56,189,248,.30),transparent 45%),radial-gradient(circle at 80% 70%,rgba(167,139,250,.32),transparent 48%),linear-gradient(135deg,#0b1020 0%,#161c34 50%,#0e1629 100%);}
  #outroOverlay.on{display:block;}
  #outroBgWrap{position:absolute;inset:-24px;overflow:hidden;pointer-events:none;}
  #outroBgImg,#outroBgVid{width:100%;height:100%;object-fit:cover;display:none;transform:scale(1.04);}
  #outroBgImg.ok,#outroBgVid.ok{display:block;}
  #outroBgScrim{position:absolute;inset:0;background:radial-gradient(circle at 50% 45%,rgba(10,14,26,.30),rgba(6,9,18,.56));pointer-events:none;display:none;}
  #outroOverlay[data-ostyle=""0""] #outroBgScrim{display:block;}
  .o-theme{position:relative;z-index:2;width:100%;height:100%;display:none;}
  #outroOverlay[data-ostyle=""0""] .o-theme[data-ot=""0""],
  #outroOverlay[data-ostyle=""1""] .o-theme[data-ot=""1""],
  #outroOverlay[data-ostyle=""2""] .o-theme[data-ot=""2""],
  #outroOverlay[data-ostyle=""3""] .o-theme[data-ot=""3""],
  #outroOverlay[data-ostyle=""4""] .o-theme[data-ot=""4""],
  #outroOverlay[data-ostyle=""5""] .o-theme[data-ot=""5""],
  #outroOverlay[data-ostyle=""6""] .o-theme[data-ot=""6""],
  #outroOverlay[data-ostyle=""7""] .o-theme[data-ot=""7""],
  #outroOverlay[data-ostyle=""8""] .o-theme[data-ot=""8""],
  #outroOverlay[data-ostyle=""9""] .o-theme[data-ot=""9""]{display:block;}
  .outro-grid{position:relative;z-index:2;width:100%;height:100%;box-sizing:border-box;padding:38px 46px;display:grid;grid-template-columns:minmax(260px,26%) minmax(340px,1fr) minmax(290px,27%);gap:28px;align-items:center;}
  /* 苹果液态玻璃材质：真背景折射 (backdrop-filter + SVG displacement 反射层) + 边缘高光 */
  .apple-glass{position:relative;border-radius:28px;background:linear-gradient(145deg,rgba(255,255,255,.22) 0%,rgba(255,255,255,.08) 46%,rgba(255,255,255,.15) 100%);backdrop-filter:url(#liquidRefract) blur(22px) saturate(185%) brightness(1.08);-webkit-backdrop-filter:blur(24px) saturate(185%) brightness(1.08);border:1px solid rgba(255,255,255,.42);box-shadow:0 24px 64px rgba(0,0,0,.38),inset 0 1.5px 0 rgba(255,255,255,.72),inset 0 -1px 0 rgba(255,255,255,.18),inset 1px 0 0 rgba(255,255,255,.26);overflow:hidden;}
  .apple-glass::before{content:"""";position:absolute;inset:-40% -20% auto -20%;height:60%;background:linear-gradient(118deg,rgba(255,255,255,.38) 0%,rgba(255,255,255,.08) 38%,transparent 65%);transform:rotate(-5deg);pointer-events:none;}
  .apple-glass::after{content:"""";position:absolute;inset:0;border-radius:inherit;padding:1.5px;background:linear-gradient(140deg,rgba(255,255,255,.68),rgba(255,255,255,.08) 35%,rgba(125,211,252,.28) 70%,rgba(244,114,182,.35));-webkit-mask:linear-gradient(#000 0 0) content-box,linear-gradient(#000 0 0);-webkit-mask-composite:xor;mask-composite:exclude;pointer-events:none;}
  /* 左侧：竖向且带 3D 折叠倾角的液态玻璃弹幕墙 */
  .outro-dm-persp{height:84vh;max-height:860px;perspective:1200px;display:flex;align-items:stretch;}
  .outro-dm-panel{width:100%;height:100%;padding:20px 18px;box-sizing:border-box;display:flex;flex-direction:column;transform:rotateY(16deg) translateZ(0);transform-origin:left center;transform-style:preserve-3d;}
  .outro-sec-head{position:relative;z-index:1;font-size:13px;font-weight:700;letter-spacing:1.2px;color:rgba(255,255,255,.88);display:flex;align-items:center;justify-content:space-between;padding-bottom:12px;border-bottom:1px solid rgba(255,255,255,.22);text-shadow:0 1px 6px rgba(0,0,0,.35);}
  .outro-dm-list{position:relative;z-index:1;flex:1;min-height:0;overflow:hidden;display:flex;flex-direction:column;justify-content:flex-end;gap:8px;margin-top:12px;}
  .outro-dm-item{flex-shrink:0;padding:7px 12px;border-radius:14px;background:rgba(255,255,255,.12);border:1px solid rgba(255,255,255,.20);font-size:14px;line-height:1.42;color:#fff;text-shadow:0 1px 6px rgba(0,0,0,.42);word-break:break-word;}
  .outro-dm-user{font-weight:700;color:#bae6fd;margin-right:6px;}
  .outro-dm-time{font-size:11px;font-family:Consolas,monospace;color:rgba(255,255,255,.65);margin-left:6px;}
  /* 中央：下播感谢主视觉液态玻璃卡片 */
  .outro-center{padding:40px 44px;text-align:center;max-width:740px;margin:0 auto;width:100%;box-sizing:border-box;max-height:84vh;overflow:hidden;}
  .outro-pill{position:relative;z-index:1;display:inline-flex;align-items:center;gap:8px;padding:7px 16px;border-radius:999px;background:rgba(255,255,255,.16);border:1px solid rgba(255,255,255,.32);font-size:13px;font-weight:600;color:rgba(255,255,255,.94);text-shadow:0 1px 6px rgba(0,0,0,.32);}
  .outro-dot{width:8px;height:8px;border-radius:50%;background:#fbbf24;box-shadow:0 0 10px rgba(251,191,36,.85);}
  .outro-title{position:relative;z-index:1;font-size:clamp(26px,2.3vw,44px);font-weight:800;line-height:1.25;display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden;margin-top:22px;letter-spacing:.5px;color:#fff;text-shadow:0 4px 22px rgba(0,0,0,.42);word-break:break-word;}
  .outro-msg{position:relative;z-index:1;font-size:clamp(15px,1.1vw,21px);line-height:1.6;max-height:calc(1.6em * 5);overflow:hidden;margin-top:16px;color:rgba(255,255,255,.92);white-space:pre-wrap;text-shadow:0 2px 14px rgba(0,0,0,.40);word-break:break-word;}
  .outro-note{position:relative;z-index:1;font-size:13px;color:rgba(255,255,255,.76);margin-top:26px;padding-top:16px;border-top:1px solid rgba(255,255,255,.20);}
  /* 右侧：液态玻璃播放器 + 待播点歌列表 */
  .outro-right{display:flex;flex-direction:column;gap:18px;max-height:84vh;min-width:0;overflow:hidden;}
  .outro-player{flex:0 0 auto;padding:20px 20px 18px;box-sizing:border-box;}
  .outro-pl-top{position:relative;z-index:1;display:flex;align-items:center;gap:14px;}
  .outro-cov{width:66px;height:66px;border-radius:16px;overflow:hidden;flex-shrink:0;background:linear-gradient(135deg,#38bdf8,#818cf8 55%,#ec4899);border:1px solid rgba(255,255,255,.45);box-shadow:0 10px 24px rgba(0,0,0,.32);}
  .outro-cov img{width:100%;height:100%;object-fit:cover;display:none;}
  .outro-cov img.ok{display:block;}
  .outro-pl-meta{min-width:0;flex:1;text-shadow:0 1px 8px rgba(0,0,0,.38);}
  .outro-pl-tag{font-size:11.5px;color:#e0f2fe;font-weight:600;}
  .outro-pl-title{font-size:19px;font-weight:700;margin-top:2px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .outro-pl-artist{font-size:13px;color:rgba(255,255,255,.84);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .outro-pl-lyr{position:relative;z-index:1;margin-top:13px;text-shadow:0 1px 8px rgba(0,0,0,.38);}
  .outro-pl-l1{font-size:14px;font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .outro-pl-l2{font-size:12px;color:rgba(255,255,255,.72);margin-top:2px;min-height:16px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .outro-pl-bar{position:relative;z-index:1;height:5px;border-radius:99px;background:rgba(255,255,255,.24);overflow:hidden;margin-top:12px;}
  .outro-pl-bar i{display:block;height:100%;width:0;border-radius:99px;background:linear-gradient(90deg,#e0f2fe,#fff);}
  .outro-pl-times{position:relative;z-index:1;display:flex;justify-content:space-between;font-size:11.5px;font-family:Consolas,monospace;color:rgba(255,255,255,.82);margin-top:5px;}
  .outro-queue{padding:18px 20px;box-sizing:border-box;display:flex;flex-direction:column;min-height:0;max-height:46vh;overflow:hidden;}
  .outro-q-list{position:relative;z-index:1;min-height:0;margin-top:10px;display:flex;flex-direction:column;gap:7px;overflow:hidden;}
  .outro-q-row{flex-shrink:0;display:flex;align-items:center;justify-content:space-between;gap:10px;padding:7px 11px;border-radius:12px;background:rgba(255,255,255,.11);border:1px solid rgba(255,255,255,.18);font-size:13px;text-shadow:0 1px 6px rgba(0,0,0,.35);}
  .outro-q-row.cur{background:rgba(56,189,248,.22);border-color:rgba(186,230,253,.48);}
  .outro-q-name{min-width:0;flex:1;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;font-weight:600;}
  .outro-q-req{font-size:11.5px;color:rgba(255,255,255,.78);flex-shrink:0;max-width:42%;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  /* ---- 样式 1：复古影院剧场（写实天鹅绒幕布可拉开/合上 + 经典放映厅底景） ---- */
  .ot1-default-bg{position:absolute;inset:0;background:url('/assets/outro/theater-bg.jpg?v=31') center/cover no-repeat;z-index:0;pointer-events:none;transition:opacity .6s ease;}
  #outroOverlay.has-custom-bg .ot1-default-bg{opacity:0;}
  .ot1-vignette{position:absolute;inset:0;background:radial-gradient(ellipse at 50% 48%,rgba(14,8,6,.10) 30%,rgba(6,2,2,.62) 100%);pointer-events:none;z-index:1;}
  .ot1-screen-frame{position:absolute;top:76px;bottom:84px;left:10%;right:10%;border:1px solid rgba(226,178,86,.34);box-shadow:inset 0 0 90px rgba(0,0,0,.58);pointer-events:none;z-index:1;}
  .ot1-curtain{position:absolute;top:64px;bottom:76px;width:58%;z-index:4;pointer-events:none;overflow:hidden;background:transparent;transition:transform 1.6s cubic-bezier(.42,0,.18,1),box-shadow 1.2s ease;will-change:transform;}
  .ot1-curtain::before{content:"""";position:absolute;inset:0;background:url('/assets/outro/theater-curtain.jpg?v=31') right center/cover no-repeat;}
  .ot1-curtain::after{content:"""";position:absolute;inset:0;pointer-events:none;background:linear-gradient(180deg,rgba(0,0,0,.58) 0%,rgba(0,0,0,0) 20%,rgba(0,0,0,0) 76%,rgba(0,0,0,.64) 100%),linear-gradient(90deg,rgba(0,0,0,.46) 0%,transparent 18%,transparent 86%,rgba(0,0,0,.22) 100%);}
  .ot1-curtain-l{left:-7%;transform:translateX(-72%);box-shadow:18px 0 48px rgba(0,0,0,.78);}
  .ot1-curtain-r{right:-7%;transform:translateX(72%);box-shadow:-18px 0 48px rgba(0,0,0,.78);}
  .ot1-curtain-r::before{transform:scaleX(-1);}
  .ot1-curtain-r::after{background:linear-gradient(180deg,rgba(0,0,0,.58) 0%,rgba(0,0,0,0) 20%,rgba(0,0,0,0) 76%,rgba(0,0,0,.64) 100%),linear-gradient(270deg,rgba(0,0,0,.46) 0%,transparent 18%,transparent 86%,rgba(0,0,0,.22) 100%);}
  .ot1-closed-glow{position:absolute;inset:64px 0 76px 0;z-index:4;pointer-events:none;opacity:0;background:#2b060b;transition:opacity 1.2s ease;}
  .ot1-closed-glow::before,.ot1-closed-glow::after{content:"""";position:absolute;top:0;bottom:0;width:50%;background-image:radial-gradient(ellipse at 50% 50%,rgba(120,24,32,.24) 0%,rgba(92,14,20,.22) 100%),linear-gradient(270deg,rgba(28,4,8,.34) 0%,rgba(0,0,0,0) 8%),linear-gradient(180deg,rgba(0,0,0,.50) 0%,rgba(0,0,0,0) 18%,rgba(0,0,0,0) 78%,rgba(0,0,0,.56) 100%),url('/assets/outro/theater-curtain.jpg?v=31');background-position:center center,right center,center center,left center;background-size:100% 100%,100% 100%,100% 100%,150.6% auto;background-repeat:no-repeat;}
  .ot1-closed-glow::before{left:0;}
  .ot1-closed-glow::after{right:0;transform:scaleX(-1);}
  #outroOverlay[data-curtain=""closed""] .ot1-curtain-l{transform:translateX(12%);}
  #outroOverlay[data-curtain=""closed""] .ot1-curtain-r{transform:translateX(-12%);}
  #outroOverlay[data-curtain=""closed""] .ot1-closed-glow{opacity:1;}
  #outroOverlay[data-curtain=""closed""] .ot1-dm{opacity:0;pointer-events:none;}
  #outroOverlay[data-curtain=""closed""] .ot1-center{left:14%;width:72%;bottom:124px;}
  .ot1-top{position:absolute;top:0;left:0;right:0;height:78px;z-index:6;background:linear-gradient(180deg,#140406 0%,#2d080d 62%,#1b0407 100%);border-bottom:2px solid #b8893a;display:flex;flex-direction:column;align-items:center;justify-content:center;box-shadow:0 12px 36px rgba(0,0,0,.82),inset 0 -1px 0 rgba(254,240,138,.45);}
  .ot1-bulbs{position:absolute;top:6px;left:24px;right:24px;height:12px;background:radial-gradient(circle,#fffbeb 0 2px,#fde68a 3.2px,rgba(245,158,11,.36) 5px,transparent 6.8px) repeat-x;background-size:34px 12px;opacity:.95;}
  .ot1-bulbs-bot{top:auto;bottom:5px;}
  .ot1-marquee{font-family:""Georgia"",""Songti SC"",serif;font-size:16px;font-weight:700;letter-spacing:4.8px;color:#fef3c7;text-shadow:0 0 18px rgba(251,191,36,.78),0 2px 6px rgba(0,0,0,.92);}
  .ot1-marquee-sub{font-family:Consolas,monospace;font-size:10.5px;letter-spacing:2.4px;color:rgba(253,230,138,.78);margin-top:2px;}
  .ot1-dm{position:absolute;left:13.5%;top:102px;bottom:104px;width:20%;max-width:300px;min-height:0;z-index:3;display:flex;flex-direction:column;justify-content:flex-end;gap:8px;overflow:hidden;transition:opacity .65s ease;-webkit-mask-image:linear-gradient(180deg,transparent 0%,#000 28%,#000 100%);mask-image:linear-gradient(180deg,transparent 0%,#000 28%,#000 100%);}
  .ot1-dm-row{flex-shrink:0;font-size:13.5px;line-height:1.42;color:#fffbeb;text-shadow:0 2px 10px rgba(0,0,0,.92);word-break:break-word;overflow:hidden;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;}
  .ot1-dm-row b{color:#fde68a;margin-right:6px;font-weight:700;}
  .ot1-center{position:absolute;left:34%;top:90px;bottom:96px;z-index:5;display:flex;flex-direction:column;align-items:center;justify-content:center;text-align:center;width:51%;max-width:none;padding:8px 24px;overflow:hidden;box-sizing:border-box;transition:left 1.15s cubic-bezier(.42,0,.18,1),width 1.15s cubic-bezier(.42,0,.18,1);}
  .ot1-kicker{font-family:""Georgia"",serif;font-size:13.5px;letter-spacing:6px;color:#fde68a;text-shadow:0 2px 14px rgba(0,0,0,.92);}
  .ot1-rule{width:96px;height:1px;background:linear-gradient(90deg,transparent,#e6b85c,transparent);margin:16px auto;}
  .ot1-title{font-family:""Songti SC"",""STSong"",""Georgia"",serif;font-size:clamp(28px,2.5vw,52px);font-weight:700;letter-spacing:2px;line-height:1.26;display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden;color:#fffdf5;text-shadow:0 6px 32px rgba(0,0,0,.94),0 2px 8px rgba(0,0,0,.85);word-break:break-word;}
  .ot1-msg{font-size:clamp(15px,1.05vw,20px);line-height:1.64;max-height:calc(1.64em * 5);overflow:hidden;color:rgba(255,248,232,.95);margin-top:16px;white-space:pre-wrap;text-shadow:0 3px 20px rgba(0,0,0,.95);word-break:break-word;}
  .ot1-note{display:inline-block;margin-top:16px;padding:6px 15px;border-radius:999px;background:rgba(16,5,5,.66);border:1px solid rgba(217,169,89,.36);font-size:12.5px;letter-spacing:2px;color:#fde68a;text-shadow:0 2px 10px rgba(0,0,0,.85);}
  .ot1-bot{position:absolute;left:0;right:0;bottom:0;height:86px;z-index:6;background:linear-gradient(180deg,#1c0608 0%,#0d0304 100%);border-top:2px solid #b8893a;padding:0 44px;box-sizing:border-box;display:flex;align-items:center;justify-content:space-between;gap:28px;box-shadow:0 -12px 36px rgba(0,0,0,.82),inset 0 1px 0 rgba(254,240,138,.42);}
  .ot1-pbox{display:flex;align-items:center;gap:14px;min-width:260px;max-width:34%;}
  .ot1-cov{width:54px;height:54px;border-radius:6px;overflow:hidden;flex-shrink:0;background:linear-gradient(135deg,#b45309,#7c1622);border:1.5px solid #d9a959;box-shadow:0 4px 14px rgba(0,0,0,.68);}
  .ot1-cov img,.ot2-cov img,.ot2-dlabel img,.ot3-cov img,.ot4-pcov img,.ot5-medallion img{width:100%;height:100%;object-fit:cover;display:none;}
  .ot1-cov img.ok,.ot2-cov img.ok,.ot2-dlabel img.ok,.ot3-cov img.ok,.ot4-pcov img.ok,.ot5-medallion img.ok{display:block;}
  .ot1-pmeta{min-width:0;flex:1;}
  .ot1-psong{font-size:16px;font-weight:700;color:#fffdf5;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot1-part{font-size:12px;color:rgba(253,230,138,.78);margin-top:2px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot1-prog{flex:1;max-width:520px;min-width:200px;}
  .ot1-lyr{font-size:13px;color:#fef3c7;text-align:center;margin-bottom:7px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot1-bar{height:3px;background:rgba(253,230,138,.22);border-radius:99px;overflow:hidden;}
  .ot1-bar i{display:block;height:100%;width:0;background:linear-gradient(90deg,#f59e0b,#fef3c7);}
  .ot1-trow{display:flex;justify-content:space-between;font-family:Consolas,monospace;font-size:11px;color:rgba(253,230,138,.72);margin-top:5px;}
  .ot1-next{min-width:220px;max-width:28%;text-align:right;font-size:11.5px;color:rgba(253,230,138,.76);}
  .ot1-next strong{display:block;font-size:13.5px;color:#fffdf5;margin-top:3px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  /* ---- 样式 2：深夜黑胶电台 ---- */
  .ot2-scrim{position:absolute;inset:0;background:radial-gradient(circle at 28% 46%,rgba(245,158,11,.15),transparent 42%),linear-gradient(125deg,rgba(14,10,8,.56) 0%,rgba(12,10,16,.38) 50%,rgba(10,8,14,.62) 100%);pointer-events:none;}
  .ot2-wrap{position:relative;z-index:2;width:100%;height:100%;box-sizing:border-box;padding:34px 44px;display:grid;grid-template-columns:minmax(0,1fr) minmax(320px,38%);gap:32px;align-items:center;}
  .ot2-left{display:flex;flex-direction:column;height:100%;max-height:calc(100vh - 68px);min-width:0;overflow:hidden;justify-content:space-between;gap:20px;}
  .ot2-stage{flex:0 0 auto;display:flex;align-items:center;gap:34px;margin-top:16px;max-width:100%;}
  .ot2-vwrap{position:relative;width:270px;height:270px;flex-shrink:0;}
  .ot2-cov{position:absolute;left:-14px;top:14px;width:242px;height:242px;border-radius:14px;overflow:hidden;z-index:2;background:linear-gradient(135deg,#f59e0b,#be185d);box-shadow:0 24px 60px rgba(0,0,0,.62);border:1px solid rgba(255,235,200,.28);}
  .ot2-disc{position:absolute;right:-34px;top:12px;width:246px;height:246px;border-radius:50%;z-index:1;background:radial-gradient(circle,#111 0 12%,#e7c27d 12.5% 13.5%,#1d1917 14% 28%,rgba(255,255,255,.06) 29%,transparent 30%),repeating-radial-gradient(circle,#161312 0 4px,#221d1a 4.5px 6px);box-shadow:0 18px 46px rgba(0,0,0,.65);animation:otSpin 16s linear infinite;display:flex;align-items:center;justify-content:center;}
  .ot2-dlabel{width:82px;height:82px;border-radius:50%;overflow:hidden;background:linear-gradient(135deg,#fbbf24,#9f1239);border:2px solid rgba(255,236,196,.68);}
  @keyframes otSpin{from{transform:rotate(0deg);}to{transform:rotate(360deg);}}
  .ot2-sbox{min-width:0;flex:1;padding-left:20px;}
  .ot2-onair{display:inline-flex;align-items:center;gap:7px;font-size:11.5px;letter-spacing:2px;color:#fcd34d;margin-bottom:10px;}
  .ot2-onair i{width:7px;height:7px;border-radius:50%;background:#f59e0b;box-shadow:0 0 10px #f59e0b;}
  .ot2-song{font-size:34px;font-weight:800;color:#fff8ed;text-shadow:0 4px 18px rgba(0,0,0,.55);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot2-art{font-size:15px;color:rgba(255,237,213,.84);margin-top:5px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot2-lyr{font-size:16px;color:#fde68a;margin-top:18px;line-height:1.5;text-shadow:0 2px 12px rgba(0,0,0,.65);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot2-bar{height:3px;background:rgba(255,237,213,.22);border-radius:99px;overflow:hidden;margin-top:14px;}
  .ot2-bar i{display:block;height:100%;width:0;background:linear-gradient(90deg,#f59e0b,#fde68a);}
  .ot2-times{display:flex;justify-content:space-between;font-family:Consolas,monospace;font-size:11.5px;color:rgba(255,237,213,.70);margin-top:6px;}
  .ot2-dm{flex:0 1 auto;min-height:0;overflow:hidden;box-sizing:border-box;border-radius:20px;padding:16px 20px;background:rgba(28,20,16,.50);backdrop-filter:blur(16px);border:1px solid rgba(253,230,138,.22);}
  .ot2-dm-head{font-size:11.5px;letter-spacing:1.8px;color:#fcd34d;margin-bottom:10px;display:flex;justify-content:space-between;}
  .ot2-dm-grid{display:grid;grid-template-columns:1fr 1fr;gap:8px 18px;}
  .ot2-dm-item{font-size:13px;color:#fff7ed;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot2-dm-item b{color:#fdba74;margin-right:6px;}
  .ot2-right{display:flex;flex-direction:column;gap:14px;max-height:calc(100vh - 68px);min-width:0;overflow:hidden;justify-content:center;}
  .ot2-letter{flex:0 1 auto;min-height:0;overflow:hidden;box-sizing:border-box;border-radius:24px;padding:24px 28px;background:linear-gradient(155deg,rgba(48,34,26,.72),rgba(24,18,16,.66));backdrop-filter:blur(22px) saturate(140%);border:1px solid rgba(253,224,171,.32);box-shadow:0 24px 60px rgba(0,0,0,.45),inset 0 1px 0 rgba(255,243,214,.32);}
  .ot2-badge{font-size:11.5px;letter-spacing:2.4px;color:#fde68a;}
  .ot2-title{font-family:""Songti SC"",""SimSun"",serif;font-size:clamp(22px,2vw,36px);font-weight:700;display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden;color:#fffaf0;margin-top:10px;line-height:1.25;word-break:break-word;}
  .ot2-msg{font-size:clamp(13px,1vw,17px);line-height:1.6;max-height:calc(1.6em * 4);overflow:hidden;color:rgba(255,247,237,.92);margin-top:10px;white-space:pre-wrap;word-break:break-word;}
  .ot2-sign{margin-top:10px;padding-top:8px;border-top:1px dashed rgba(253,230,138,.28);font-size:12px;color:rgba(253,230,138,.78);display:flex;justify-content:space-between;}
  .ot2-queue{flex:0 0 auto;box-sizing:border-box;overflow:hidden;border-radius:20px;padding:14px 18px;background:rgba(22,16,14,.58);backdrop-filter:blur(18px);border:1px solid rgba(253,224,171,.22);}
  .ot2-qhead{font-size:11.5px;letter-spacing:1.6px;color:#fcd34d;margin-bottom:10px;display:flex;justify-content:space-between;}
  .ot2-qrow{flex-shrink:0;display:flex;justify-content:space-between;gap:10px;padding:5px 0;border-bottom:1px solid rgba(255,237,213,.09);font-size:13px;color:#fff7ed;}
  .ot2-qrow:last-child{border-bottom:none;}
  .ot2-qrow span:first-child{white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot2-qrow small{color:rgba(255,237,213,.66);flex-shrink:0;}
  /* ---- 样式 3：全画幅留白 ---- */
  .ot3-scrim-bl{position:absolute;left:0;bottom:0;width:62%;height:58%;background:radial-gradient(ellipse at 0% 100%,rgba(6,9,18,.80) 0%,rgba(6,9,18,.48) 42%,rgba(6,9,18,.18) 68%,transparent 88%);pointer-events:none;}
  .ot3-scrim-r{position:absolute;right:0;top:0;bottom:0;width:28%;background:linear-gradient(270deg,rgba(6,9,18,.52),transparent);pointer-events:none;}
  .ot3-pill{position:absolute;top:36px;right:44px;z-index:2;width:340px;padding:13px 15px;border-radius:18px;background:rgba(12,16,28,.42);backdrop-filter:blur(18px) saturate(160%);border:1px solid rgba(255,255,255,.22);box-shadow:0 12px 32px rgba(0,0,0,.32);box-sizing:border-box;}
  .ot3-ptop{display:flex;align-items:center;gap:11px;}
  .ot3-cov{width:44px;height:44px;border-radius:10px;overflow:hidden;flex-shrink:0;background:linear-gradient(135deg,#38bdf8,#818cf8);}
  .ot3-meta{min-width:0;flex:1;}
  .ot3-meta b{display:block;font-size:14.5px;color:#fff;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot3-meta span{display:block;font-size:11.5px;color:rgba(255,255,255,.76);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot3-qchip{font-size:11px;padding:4px 9px;border-radius:99px;background:rgba(255,255,255,.15);color:#e2e8f0;white-space:nowrap;flex-shrink:0;}
  .ot3-bar{height:2px;background:rgba(255,255,255,.20);border-radius:99px;overflow:hidden;margin-top:9px;}
  .ot3-bar i{display:block;height:100%;width:0;background:#fff;}
  .ot3-peek{margin-top:8px;padding-top:8px;border-top:1px solid rgba(255,255,255,.12);font-size:11.5px;color:rgba(255,255,255,.78);display:flex;justify-content:space-between;gap:8px;}
  .ot3-bl{position:absolute;left:48px;bottom:42px;z-index:2;max-width:58%;max-height:calc(100vh - 96px);overflow:hidden;box-sizing:border-box;}
  .ot3-eye{display:flex;align-items:center;gap:10px;font-size:12px;letter-spacing:3.2px;color:rgba(255,255,255,.84);text-shadow:0 2px 10px rgba(0,0,0,.65);}
  .ot3-eye i{width:28px;height:1px;background:rgba(255,255,255,.72);}
  .ot3-title{font-size:clamp(28px,3vw,56px);font-weight:800;line-height:1.18;display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden;margin-top:10px;color:#fff;letter-spacing:1px;text-shadow:0 6px 28px rgba(0,0,0,.68);word-break:break-word;}
  .ot3-msg{font-size:clamp(15px,1.1vw,20px);line-height:1.6;max-height:calc(1.6em * 4);overflow:hidden;margin-top:12px;color:rgba(255,255,255,.94);white-space:pre-wrap;text-shadow:0 3px 16px rgba(0,0,0,.72);word-break:break-word;}
  .ot3-status{margin-top:12px;font-size:12.5px;color:rgba(255,255,255,.72);display:flex;align-items:center;gap:10px;}
  .ot3-status i{width:7px;height:7px;border-radius:50%;background:#fbbf24;}
  .ot3-dm{position:absolute;right:46px;bottom:52px;top:168px;width:24%;max-width:320px;z-index:2;display:flex;flex-direction:column;align-items:flex-end;justify-content:flex-end;gap:8px;text-align:right;overflow:hidden;}
  .ot3-dm-row{flex-shrink:0;box-sizing:border-box;max-width:100%;font-size:13px;color:rgba(255,255,255,.96);background:rgba(12,16,28,.50);backdrop-filter:blur(8px);padding:0 11px;border-top:7px solid transparent;border-bottom:7px solid transparent;border-radius:12px;overflow:hidden;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;word-break:break-word;}
  .ot3-dm-row b{color:#bae6fd;margin-left:6px;}
  /* ---- 样式 4：日系明信片 / 拍立得 ---- */
  .ot4-scrim{position:absolute;inset:0;background:radial-gradient(circle at 50% 45%,rgba(255,248,240,.06),rgba(18,16,28,.40));pointer-events:none;}
  .ot4-notes{position:absolute;left:44px;top:52px;bottom:52px;width:22%;max-width:320px;z-index:2;display:flex;flex-direction:column;justify-content:center;gap:12px;overflow:hidden;}
  .ot4-note{flex-shrink:0;padding:0 5px;border-top:11px solid transparent;border-bottom:11px solid transparent;border-left:10px solid transparent;border-right:10px solid transparent;border-radius:14px;font-size:13px;color:#2c2520;background:rgba(255,250,242,.85);backdrop-filter:blur(10px);box-shadow:0 10px 26px rgba(0,0,0,.22),0 0 0 1px rgba(255,255,255,.9);word-break:break-word;overflow:hidden;display:-webkit-box;-webkit-line-clamp:3;-webkit-box-orient:vertical;box-sizing:border-box;max-width:100%;}
  .ot4-note:nth-child(odd){transform:rotate(-1.4deg);}
  .ot4-note:nth-child(even){transform:rotate(1.3deg);margin-left:8px;background:rgba(240,249,255,.85);width:calc(100% - 8px);}
  .ot4-note b{color:#0369a1;margin-right:6px;}
  .ot4-note:nth-child(odd) b{color:#be123c;}
  .ot4-card{position:absolute;left:50%;top:50%;transform:translate(-52%,-50%) rotate(-1.3deg);z-index:3;width:44%;max-width:620px;max-height:calc(100vh - 76px);overflow:hidden;padding:24px 28px 22px;border-radius:10px;background:rgba(255,251,244,.92);backdrop-filter:blur(14px);color:#292524;box-shadow:0 28px 70px rgba(0,0,0,.40),0 0 0 1px rgba(255,255,255,.95);box-sizing:border-box;}
  .ot4-tape{position:absolute;top:-13px;left:50%;transform:translateX(-50%) rotate(1.8deg);width:120px;height:26px;background:rgba(253,224,71,.62);border:1px solid rgba(234,179,8,.30);}
  .ot4-srow{display:flex;justify-content:space-between;align-items:flex-start;gap:14px;}
  .ot4-date{font-family:Consolas,monospace;font-size:12px;letter-spacing:1.4px;color:#78716c;}
  .ot4-stamp{width:58px;height:70px;flex-shrink:0;border:2px dashed #fda4af;border-radius:6px;padding:5px;display:flex;flex-direction:column;align-items:center;justify-content:center;background:linear-gradient(135deg,#fff1f2,#e0f2fe);font-size:10px;color:#9f1239;font-weight:700;transform:rotate(5deg);}
  .ot4-stamp i{font-style:normal;font-size:20px;margin-bottom:2px;}
  .ot4-title{font-family:""Songti SC"",""SimSun"",serif;font-size:clamp(22px,1.9vw,36px);font-weight:700;display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden;color:#1c1917;margin-top:8px;line-height:1.3;word-break:break-word;}
  .ot4-msg{font-size:clamp(13px,0.95vw,17px);line-height:1.65;max-height:calc(1.65em * 4);overflow:hidden;color:#44403c;margin-top:12px;white-space:pre-wrap;border-left:3px solid #fb7185;padding-left:14px;word-break:break-word;}
  .ot4-foot{margin-top:12px;padding-top:9px;border-top:1px dashed #d6d3d1;font-size:12px;color:#78716c;display:flex;justify-content:space-between;}
  .ot4-sticky{position:absolute;right:48px;top:52px;width:270px;padding:16px 18px;z-index:2;background:rgba(254,249,195,.92);color:#292524;border-radius:4px;transform:rotate(2deg);box-shadow:0 16px 36px rgba(0,0,0,.30);box-sizing:border-box;}
  .ot4-sticky h4{margin:0 0 9px;font-size:12.5px;letter-spacing:1.2px;color:#854d0e;display:flex;justify-content:space-between;}
  .ot4-sq{font-size:12.5px;padding:5px 0;border-bottom:1px dashed rgba(133,77,14,.25);display:flex;justify-content:space-between;gap:8px;}
  .ot4-sq span:first-child{white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot4-sq span:last-child{flex-shrink:0;color:#78716c;font-size:11.5px;}
  .ot4-sq:last-child{border-bottom:none;}
  .ot4-polaroid{position:absolute;right:48px;bottom:50px;width:258px;padding:12px 12px 16px;z-index:3;background:#fffdf9;color:#292524;border-radius:4px;transform:rotate(-2.4deg);box-shadow:0 22px 52px rgba(0,0,0,.42);box-sizing:border-box;}
  .ot4-pcov{width:100%;height:158px;border-radius:2px;overflow:hidden;background:linear-gradient(135deg,#38bdf8,#f472b6);}
  .ot4-ptit{font-size:15px;font-weight:700;margin-top:10px;display:flex;justify-content:space-between;align-items:baseline;gap:8px;}
  .ot4-ptit span:first-child{white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot4-ptit span:last-child{font-size:11.5px;font-weight:400;color:#78716c;flex-shrink:0;}
  .ot4-pbar{height:3px;background:#e7e5e4;border-radius:99px;overflow:hidden;margin-top:8px;}
  .ot4-pbar i{display:block;height:100%;width:0;background:#fb7185;}
  /* ---- 样式 5：中古奇幻 · 冬日壁炉（近景暖光红砖石墙烟囱 + 红砖 D&D 壁炉/武器/魔法器具 + 火漆羊皮卷 + 附魔留音匣） ---- */
  .ot5-default-bg{position:absolute;inset:0;background:url('/assets/outro/hearth-cabin-bg.jpg?v=31') center/cover no-repeat;z-index:0;pointer-events:none;transition:opacity .6s ease;}
  #outroOverlay.has-custom-bg .ot5-default-bg{opacity:0;}
  .ot5-scrim{position:absolute;inset:0;z-index:1;pointer-events:none;background:radial-gradient(ellipse at 50% 80%,rgba(255,154,42,.36) 0%,rgba(186,68,14,.18) 42%,rgba(28,12,5,.26) 74%,rgba(14,6,2,.54) 100%),linear-gradient(180deg,rgba(20,9,4,.30) 0%,rgba(255,172,64,.06) 50%,rgba(16,7,2,.32) 100%);}
  .ot5-motes{position:absolute;inset:0;pointer-events:none;overflow:hidden;z-index:2;}
  .ot5-motes i{position:absolute;bottom:14%;width:4px;height:4px;border-radius:50%;background:rgba(254,232,150,.72);box-shadow:0 0 10px rgba(245,130,32,.75);animation:ot5Mote 10s ease-in-out infinite;}
  .ot5-motes i:nth-child(1){left:26%;animation-duration:11s;animation-delay:-1s;width:3.5px;height:3.5px;}
  .ot5-motes i:nth-child(2){left:36%;animation-duration:13s;animation-delay:-4s;width:4.5px;height:4.5px;opacity:.55;}
  .ot5-motes i:nth-child(3){left:46%;animation-duration:9s;animation-delay:-6s;width:3px;height:3px;}
  .ot5-motes i:nth-child(4){left:56%;animation-duration:12s;animation-delay:-2s;width:4px;height:4px;opacity:.62;}
  .ot5-motes i:nth-child(5){left:65%;animation-duration:11.5s;animation-delay:-5s;width:3.5px;height:3.5px;}
  .ot5-motes i:nth-child(6){left:74%;animation-duration:14s;animation-delay:-8s;width:4px;height:4px;opacity:.45;}
  @keyframes ot5Mote{0%{transform:translateY(0) translateX(0);opacity:0;}18%{opacity:.78;}80%{opacity:.36;}100%{transform:translateY(-64vh) translateX(22px);opacity:0;}}
  .ot5-scroll-wrap{position:absolute;left:max(16px,1.25vw);top:50%;transform:translateY(-50%);width:min(570px,30vw,calc(50vw - 38px - min(20.75vw,330px)),calc((100vh - 72px)*0.6407));aspect-ratio:551 / 860;z-index:3;box-sizing:border-box;background:url('/assets/outro/hearth-parchment.png?v=31') center/100% 100% no-repeat;filter:drop-shadow(0 24px 44px rgba(0,0,0,.64)) drop-shadow(0 0 18px rgba(245,148,38,.14));color:#2f1b0e;}
  .ot5-scroll-inner{position:absolute;left:15%;right:15%;top:21.8%;bottom:9%;display:flex;flex-direction:column;overflow:hidden;}
  .ot5-shead{font-family:""Songti SC"",""STSong"",""Georgia"",serif;font-size:15px;font-weight:700;letter-spacing:1.6px;color:#5a2810;padding-bottom:8px;padding-right:0;border-bottom:1.5px solid rgba(110,58,18,.34);flex-shrink:0;}
  .ot5-dm-list{flex:1;min-height:0;overflow:hidden;display:flex;flex-direction:column;justify-content:flex-end;gap:10px;margin-top:12px;}
  .ot5-dm-row{flex-shrink:0;font-size:14.5px;line-height:1.48;color:#301b0e;padding:0 10px;border-top:7px solid transparent;border-bottom:7px solid transparent;border-radius:5px;background:rgba(120,66,18,.08);border-left:2.5px solid rgba(138,34,20,.52);word-break:break-word;overflow:hidden;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;}
  .ot5-dm-row b{color:#7c2314;font-weight:700;margin-right:6px;}
  .ot5-plaque{position:absolute;left:50%;top:40px;transform:translateX(-50%);width:41.5%;max-width:660px;max-height:calc(100vh - 615px);z-index:3;box-sizing:border-box;padding:24px 34px 20px;text-align:center;border-radius:14px;background:linear-gradient(160deg,rgba(26,13,7,.76) 0%,rgba(16,9,6,.72) 100%);backdrop-filter:blur(10px);border:1.5px solid rgba(217,169,89,.68);box-shadow:0 24px 58px rgba(0,0,0,.62),0 0 42px rgba(245,148,38,.18),inset 0 0 0 4px rgba(18,10,5,.56),inset 0 0 0 5px rgba(251,191,36,.32);overflow:hidden;}
  .ot5-kicker{font-family:""Georgia"",""Songti SC"",serif;font-size:12px;letter-spacing:3.2px;color:#fcd34d;text-shadow:0 2px 10px rgba(0,0,0,.8);}
  .ot5-title{font-family:""Songti SC"",""STSong"",""Georgia"",serif;font-size:clamp(24px,2.1vw,40px);font-weight:700;line-height:1.24;letter-spacing:1.4px;display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden;color:#fff7e6;margin-top:12px;text-shadow:0 4px 18px rgba(0,0,0,.84);word-break:break-word;}
  .ot5-rule{width:130px;height:1.5px;margin:13px auto;background:linear-gradient(90deg,transparent,#d9a959,#fef08a,#d9a959,transparent);}
  .ot5-msg{font-size:clamp(14px,1.0vw,18.5px);line-height:1.6;max-height:calc(1.6em * 5);overflow:hidden;color:rgba(255,244,220,.94);white-space:pre-wrap;text-shadow:0 2px 12px rgba(0,0,0,.82);word-break:break-word;}
  .ot5-pfoot{margin-top:14px;padding-top:9px;border-top:1px dashed rgba(217,169,89,.38);font-size:12px;letter-spacing:1px;color:rgba(253,224,171,.84);display:flex;justify-content:space-between;gap:12px;}
  .ot5-hearth{position:absolute;left:50%;bottom:0;transform:translateX(-50%);width:51.5%;max-width:960px;height:55.5vh;max-height:605px;z-index:3;pointer-events:none;display:flex;align-items:flex-end;justify-content:center;}
  .ot5-hearth-img{position:relative;z-index:1;width:100%;height:100%;object-fit:contain;object-position:bottom center;filter:drop-shadow(0 8px 34px rgba(0,0,0,.62));}
  .ot5-fire-pulse{position:absolute;left:50%;bottom:8%;width:76%;height:66%;transform:translateX(-50%);z-index:2;pointer-events:none;mix-blend-mode:screen;background:radial-gradient(ellipse at 50% 66%,rgba(255,196,76,.58) 0%,rgba(245,112,24,.32) 44%,transparent 74%);animation:ot5Pulse 2.4s ease-in-out infinite alternate;}
  @keyframes ot5Pulse{0%{opacity:.45;transform:translateX(-50%) scale(.94);}50%{opacity:.82;transform:translateX(-50%) scale(1.04);}100%{opacity:.56;transform:translateX(-50%) scale(.98);}}
  .ot5-sparks{position:absolute;left:50%;bottom:24%;width:32%;height:44%;transform:translateX(-50%);z-index:2;pointer-events:none;overflow:visible;}
  .ot5-sparks i{position:absolute;bottom:0;width:4px;height:4px;border-radius:50%;background:#fef08a;box-shadow:0 0 8px #fb923c;animation:ot5Spark 3.4s ease-out infinite;}
  .ot5-sparks i:nth-child(1){left:24%;animation-duration:3.2s;animation-delay:-0.4s;}
  .ot5-sparks i:nth-child(2){left:42%;animation-duration:4.1s;animation-delay:-1.7s;width:3px;height:3px;}
  .ot5-sparks i:nth-child(3){left:58%;animation-duration:3.6s;animation-delay:-2.4s;}
  .ot5-sparks i:nth-child(4){left:74%;animation-duration:4.5s;animation-delay:-0.9s;width:3px;height:3px;}
  .ot5-sparks i:nth-child(5){left:34%;animation-duration:3.9s;animation-delay:-2.8s;width:2.5px;height:2.5px;}
  .ot5-sparks i:nth-child(6){left:64%;animation-duration:4.3s;animation-delay:-1.2s;width:2.5px;height:2.5px;}
  @keyframes ot5Spark{0%{transform:translateY(0) translateX(0);opacity:0;}18%{opacity:.95;}78%{opacity:.6;}100%{transform:translateY(-150px) translateX(18px);opacity:0;}}
  .ot5-right{position:absolute;right:28px;top:52px;bottom:52px;width:23.2%;max-width:396px;z-index:3;display:flex;flex-direction:column;justify-content:center;gap:18px;overflow:hidden;}
  .ot5-musicbox{position:relative;flex:0 0 auto;border-radius:15px;padding:15px 17px 15px;box-sizing:border-box;background:linear-gradient(155deg,rgba(42,24,14,.88) 0%,rgba(20,12,8,.86) 100%);backdrop-filter:blur(12px);border:1.5px solid rgba(217,169,89,.62);box-shadow:0 22px 54px rgba(0,0,0,.64),inset 0 1px 0 rgba(254,240,138,.28);}
  .ot5-mtag{font-family:""Georgia"",""Songti SC"",serif;font-size:11px;letter-spacing:.9px;color:#fcd34d;margin-bottom:9px;display:flex;justify-content:space-between;align-items:center;gap:6px;}
  .ot5-mtag small{font-family:""Microsoft YaHei UI"",sans-serif;font-size:10.5px;letter-spacing:.6px;color:rgba(253,224,171,.78);white-space:nowrap;}
  .ot5-mb-stage{position:relative;width:100%;aspect-ratio:1/1;max-height:290px;margin:0 auto 12px;border-radius:10px;overflow:hidden;border:1.5px solid rgba(217,169,89,.58);box-shadow:inset 0 0 28px rgba(0,0,0,.65),0 10px 26px rgba(0,0,0,.55);background:#1a0f09;}
  .ot5-mb-bg{width:100%;height:100%;object-fit:cover;display:block;}
  .ot5-rune-wrap{position:absolute;left:49.5%;top:47.5%;width:43%;aspect-ratio:1/1;transform:translate(-50%,-50%) scaleY(0.67);pointer-events:none;z-index:2;}
  .ot5-rune-ring{width:100%;height:100%;border-radius:50%;border:1.5px dashed rgba(254,240,138,.78);box-shadow:0 0 16px rgba(251,191,36,.52),inset 0 0 12px rgba(251,191,36,.36);animation:otSpin 24s linear infinite;}
  .ot5-medallion{position:absolute;left:49.5%;top:45.6%;width:24.5%;aspect-ratio:1/1;transform:translate(-50%,-50%);border-radius:50%;overflow:hidden;z-index:3;background:radial-gradient(circle at 32% 28%,#fde68a 0%,#d97706 42%,#78350f 100%);border:2.5px solid #fef08a;box-shadow:0 0 22px rgba(251,191,36,.72),0 8px 18px rgba(0,0,0,.78);animation:ot5Hover 3.8s ease-in-out infinite alternate;}
  @keyframes ot5Hover{0%{transform:translate(-50%,-50%) translateY(0);}100%{transform:translate(-50%,-50%) translateY(-5px);}}
  .ot5-song{font-family:""Songti SC"",""Microsoft YaHei UI"",serif;font-size:18px;font-weight:700;color:#fff7e6;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot5-art{font-size:12.5px;color:rgba(253,224,171,.82);margin-top:3px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot5-lyr{font-size:13px;color:#fde68a;margin-top:8px;min-height:18px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot5-bar{height:4px;border-radius:99px;background:rgba(217,169,89,.22);overflow:hidden;margin-top:9px;}
  .ot5-bar i{display:block;height:100%;width:0;border-radius:99px;background:linear-gradient(90deg,#b45309,#fbbf24,#fef08a);box-shadow:0 0 8px rgba(251,191,36,.55);}
  .ot5-times{display:flex;justify-content:space-between;font-family:Consolas,monospace;font-size:11.5px;color:rgba(253,224,171,.74);margin-top:5px;}
  .ot5-queue{flex:0 1 auto;min-height:0;max-height:310px;overflow:hidden;border-radius:14px;padding:14px 17px;box-sizing:border-box;background:linear-gradient(160deg,rgba(30,17,10,.86) 0%,rgba(16,9,6,.84) 100%);backdrop-filter:blur(12px);border:1.5px solid rgba(180,130,62,.52);box-shadow:0 18px 44px rgba(0,0,0,.58),inset 0 0 0 2px rgba(10,6,3,.5);display:flex;flex-direction:column;}
  .ot5-qhead{font-family:""Songti SC"",""Georgia"",serif;font-size:13px;font-weight:700;letter-spacing:1.4px;color:#fcd34d;padding-bottom:8px;border-bottom:1px solid rgba(217,169,89,.28);display:flex;justify-content:space-between;flex-shrink:0;}
  .ot5-qlist{flex:0 1 auto;min-height:0;overflow:hidden;margin-top:7px;display:flex;flex-direction:column;gap:4px;}
  .ot5-qrow{flex-shrink:0;display:flex;justify-content:space-between;gap:8px;padding:6px 0;border-bottom:1px dashed rgba(217,169,89,.18);font-size:13.5px;color:#fef3c7;}
  .ot5-qrow:last-child{border-bottom:none;}
  .ot5-qrow span:first-child{white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot5-qrow small{color:rgba(253,224,171,.66);flex-shrink:0;max-width:40%;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  /* ---- 样式 6：白大理石 · 鎏金浮雕（卡拉卡塔暖白大理石 + 24K 鎏金脉络 + 阳雕金字 / 阴刻石雕） ---- */
  .ot6-default-bg{position:absolute;inset:0;background:url('/assets/outro/marble-gold-bg.jpg?v=31') center/cover no-repeat;z-index:0;pointer-events:none;transition:opacity .6s ease;}
  #outroOverlay.has-custom-bg .ot6-default-bg{opacity:0;}
  .ot6-scrim{position:absolute;inset:0;z-index:1;pointer-events:none;background:radial-gradient(ellipse at 50% 42%,rgba(255,252,245,.14) 0%,rgba(232,222,204,.16) 58%,rgba(128,108,78,.28) 100%);}
  #outroOverlay.has-custom-bg[data-ostyle=""6""] .ot6-scrim{background:radial-gradient(ellipse at 50% 48%,rgba(24,20,16,.28) 0%,rgba(18,14,10,.52) 100%);}
  .ot6-dust{position:absolute;inset:0;z-index:2;pointer-events:none;overflow:hidden;}
  .ot6-dust i{position:absolute;bottom:10%;width:4px;height:4px;border-radius:50%;background:radial-gradient(circle,#fff7d6 0%,#d4a546 65%,transparent 100%);box-shadow:0 0 10px rgba(212,165,70,.55);animation:ot6Drift 14s ease-in-out infinite;}
  .ot6-dust i:nth-child(1){left:14%;animation-duration:15s;animation-delay:-2s;}
  .ot6-dust i:nth-child(2){left:32%;animation-duration:18s;animation-delay:-7s;width:3px;height:3px;}
  .ot6-dust i:nth-child(3){left:48%;animation-duration:13s;animation-delay:-4s;opacity:.6;}
  .ot6-dust i:nth-child(4){left:63%;animation-duration:16s;animation-delay:-9s;width:3.5px;height:3.5px;}
  .ot6-dust i:nth-child(5){left:79%;animation-duration:17s;animation-delay:-3s;opacity:.55;}
  .ot6-dust i:nth-child(6){left:88%;animation-duration:14s;animation-delay:-11s;width:3px;height:3px;}
  @keyframes ot6Drift{0%{transform:translateY(0) translateX(0);opacity:0;}20%{opacity:.72;}80%{opacity:.35;}100%{transform:translateY(-68vh) translateX(18px);opacity:0;}}
  .ot6-panel{position:absolute;z-index:3;box-sizing:border-box;border-radius:16px;background:linear-gradient(155deg,rgba(253,251,247,.93) 0%,rgba(244,238,228,.90) 54%,rgba(235,227,213,.92) 100%);backdrop-filter:blur(10px);border:1.5px solid rgba(196,154,68,.54);box-shadow:0 24px 54px rgba(68,52,26,.22),0 4px 12px rgba(68,52,26,.10),inset 1.5px 1.5px 0 rgba(255,255,255,.95),inset -1.5px -1.5px 0 rgba(168,142,98,.26),inset 0 0 0 6px rgba(255,255,255,.42),inset 0 0 0 7px rgba(196,154,68,.26);color:#3a2d1d;}
  .ot6-dm-panel{left:36px;top:64px;bottom:64px;width:23.5%;max-width:410px;padding:24px 22px;display:flex;flex-direction:column;overflow:hidden;}
  .ot6-shead{font-family:""Songti SC"",""STSong"",""Georgia"",serif;font-size:14px;font-weight:700;letter-spacing:2px;color:#8c6420;text-shadow:0 1px 0 rgba(255,255,255,.92);padding-bottom:10px;border-bottom:1px solid rgba(196,154,68,.40);display:flex;justify-content:space-between;align-items:center;flex-shrink:0;}
  .ot6-dm-list{flex:1;min-height:0;overflow:hidden;display:flex;flex-direction:column;justify-content:flex-end;gap:10px;margin-top:14px;}
  .ot6-dm-row{flex-shrink:0;padding:8px 12px 0 12px;border-bottom:8px solid transparent;border-radius:8px;background:linear-gradient(180deg,rgba(255,255,255,.78),rgba(241,234,221,.76));border-left:2.5px solid #c89b3c;box-shadow:0 2px 6px rgba(92,70,36,.10),inset 0 1px 0 rgba(255,255,255,.94);font-size:14px;line-height:1.48;color:#3d2f1e;text-shadow:0 1px 0 rgba(255,255,255,.85);word-break:break-word;overflow:hidden;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;}
  .ot6-dm-row b{color:#9a6b1e;font-weight:700;margin-right:6px;}
  .ot6-center{left:50%;top:50%;transform:translate(-50%,-50%);width:41.5%;max-width:740px;max-height:82vh;padding:42px 50px 36px;text-align:center;overflow:hidden;}
  .ot6-crest{width:176px;height:30px;margin:0 auto 10px;display:block;filter:drop-shadow(0 1px 0 rgba(255,255,255,.95)) drop-shadow(0 2px 3px rgba(110,80,28,.28));}
  .ot6-kicker{font-family:""Georgia"",""Songti SC"",serif;font-size:12px;font-weight:700;letter-spacing:3.6px;color:#9a7128;text-shadow:0 1px 0 rgba(255,255,255,.94);}
  .ot6-title{font-family:""Songti SC"",""STSong"",""Georgia"",serif;font-size:clamp(28px,2.5vw,50px);font-weight:700;line-height:1.26;letter-spacing:1px;margin-top:16px;background:linear-gradient(180deg,#d6b04c 0%,#b8862b 44%,#7d5414 100%);-webkit-background-clip:text;background-clip:text;color:transparent;filter:drop-shadow(0 1px 0 rgba(255,255,255,.95)) drop-shadow(0 3px 5px rgba(78,54,18,.28));display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden;word-break:break-word;}
  .ot6-rule{width:158px;height:1.5px;margin:20px auto;background:linear-gradient(90deg,transparent,#c89b3c,#f0d48a,#c89b3c,transparent);position:relative;}
  .ot6-rule::after{content:"""";position:absolute;left:50%;top:50%;width:8px;height:8px;transform:translate(-50%,-50%) rotate(45deg);background:linear-gradient(135deg,#f6df98,#b8862b);box-shadow:0 1px 0 rgba(255,255,255,.9),0 1px 3px rgba(78,54,18,.32);}
  .ot6-msg{font-family:""Songti SC"",""Microsoft YaHei UI"",serif;font-size:clamp(16px,1.18vw,22px);line-height:1.72;max-height:calc(1.72em * 5);overflow:hidden;color:#4a3925;white-space:pre-wrap;text-shadow:0 1px 0 rgba(255,255,255,.92),0 -0.6px 0 rgba(62,44,22,.16);word-break:break-word;}
  .ot6-foot{margin-top:26px;padding-top:14px;border-top:1px solid rgba(196,154,68,.34);font-size:12.5px;letter-spacing:1.2px;color:#82663a;text-shadow:0 1px 0 rgba(255,255,255,.92);display:flex;justify-content:space-between;gap:14px;}
  .ot6-right{position:absolute;right:36px;top:64px;bottom:64px;width:23.5%;max-width:410px;z-index:3;display:flex;flex-direction:column;justify-content:center;gap:20px;overflow:hidden;}
  .ot6-player{position:relative;flex:0 0 auto;padding:22px 22px 20px;}
  .ot6-mtag{font-family:""Georgia"",""Songti SC"",serif;font-size:11.5px;font-weight:700;letter-spacing:2px;color:#8c6420;text-shadow:0 1px 0 rgba(255,255,255,.9);display:flex;justify-content:space-between;align-items:center;margin-bottom:14px;}
  .ot6-disc-wrap{position:relative;width:min(220px,100%);aspect-ratio:1/1;margin:0 auto 14px;border-radius:50%;overflow:hidden;box-shadow:0 14px 28px rgba(72,54,26,.22),inset 0 2px 4px rgba(255,255,255,.9),0 0 0 2px rgba(200,155,60,.45);background:#f3ede2;}
  .ot6-disc-img{position:absolute;left:50%;top:50%;width:110%;height:110%;transform:translate(-50%,-50%);object-fit:cover;animation:ot6Spin 34s linear infinite;}
  @keyframes ot6Spin{0%{transform:translate(-50%,-50%) rotate(0deg);}100%{transform:translate(-50%,-50%) rotate(360deg);}}
  .ot6-medallion{position:absolute;left:50%;top:50%;width:41%;aspect-ratio:1/1;transform:translate(-50%,-50%);border-radius:50%;overflow:hidden;z-index:2;background:radial-gradient(circle at 35% 30%,#fffdf8 0%,#e9d6a3 52%,#b58932 100%);border:2.5px solid #d4a84b;box-shadow:0 6px 16px rgba(68,48,18,.34),inset 0 1.5px 3px rgba(255,255,255,.88);display:flex;align-items:center;justify-content:center;}
  .ot6-medallion::before{content:""♪"";font-family:""Georgia"",serif;font-size:28px;color:#8c6118;text-shadow:0 1px 0 rgba(255,255,255,.85);}
  .ot6-medallion img{position:absolute;inset:0;width:100%;height:100%;object-fit:cover;z-index:2;}
  .ot6-song{font-family:""Songti SC"",""Microsoft YaHei UI"",serif;font-size:19px;font-weight:700;color:#3d2c18;text-shadow:0 1px 0 rgba(255,255,255,.94);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;text-align:center;}
  .ot6-art{font-size:12.5px;color:#7e643a;margin-top:3px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;text-align:center;}
  .ot6-lyr{font-size:13px;color:#9b6d1e;margin-top:8px;min-height:18px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;text-align:center;text-shadow:0 1px 0 rgba(255,255,255,.86);}
  .ot6-bar{height:5px;border-radius:99px;background:rgba(130,104,64,.16);box-shadow:inset 0 1px 2px rgba(82,62,32,.24),0 1px 0 rgba(255,255,255,.9);overflow:hidden;margin-top:11px;}
  .ot6-bar i{display:block;height:100%;width:0;border-radius:99px;background:linear-gradient(90deg,#a67622,#dfba5e,#f4df9a);}
  .ot6-times{display:flex;justify-content:space-between;font-family:Consolas,monospace;font-size:11.5px;color:#7d6640;margin-top:5px;}
  .ot6-queue{position:relative;flex:0 1 auto;min-height:0;max-height:280px;padding:18px 22px;display:flex;flex-direction:column;overflow:hidden;}
  .ot6-qhead{font-family:""Songti SC"",""Georgia"",serif;font-size:13px;font-weight:700;letter-spacing:1.8px;color:#8c6420;padding-bottom:8px;border-bottom:1px solid rgba(196,154,68,.36);display:flex;justify-content:space-between;flex-shrink:0;}
  .ot6-qlist{flex:0 1 auto;min-height:0;overflow:hidden;margin-top:6px;display:flex;flex-direction:column;}
  .ot6-qrow{flex-shrink:0;display:flex;justify-content:space-between;gap:8px;padding:7px 0;border-bottom:1px dashed rgba(196,154,68,.28);font-size:13.5px;color:#3f301e;}
  .ot6-qrow:last-child{border-bottom:none;}
  .ot6-qrow span:first-child{white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot6-qrow small{color:#8a7046;flex-shrink:0;max-width:40%;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  /* ---- 样式 7：赛博朋克 · 雨夜霓虹（银翼杀手 2049 暖琥珀金 + 电光青雾雨高空落地窗 + 全息终端 HUD） ---- */
  .ot7-default-bg{position:absolute;inset:0;background:url('/assets/outro/cyber-rain-bg.jpg?v=31') center/cover no-repeat;z-index:0;pointer-events:none;transition:opacity .6s ease;}
  #outroOverlay.has-custom-bg .ot7-default-bg{opacity:0;}
  .ot7-scrim{position:absolute;inset:0;z-index:1;pointer-events:none;background:radial-gradient(ellipse at 50% 44%,rgba(8,18,28,.28) 0%,rgba(6,12,20,.56) 68%,rgba(3,6,12,.76) 100%),linear-gradient(180deg,rgba(4,10,18,.42) 0%,rgba(245,158,11,.05) 48%,rgba(3,8,16,.54) 100%);}
  #outroOverlay.has-custom-bg[data-ostyle=""7""] .ot7-scrim{background:radial-gradient(ellipse at 50% 48%,rgba(5,12,22,.62) 0%,rgba(4,8,16,.80) 100%);}
  /* 雨夜高楼动态闪烁光效（按 cyber-rain-bg.jpg 建筑坐标定位；自定义背景时自动隐藏） */
  .ot7-sky-lights{position:absolute;inset:0;z-index:2;pointer-events:none;mix-blend-mode:screen;transition:opacity .6s ease;}
  #outroOverlay.has-custom-bg .ot7-sky-lights{opacity:0;}
  #outroOverlay.has-custom-bg .ot7-rain{opacity:0;}
  #outroOverlay.has-custom-bg .ot7-rain::before,#outroOverlay.has-custom-bg .ot7-rain::after{animation-play-state:paused;}
  #outroOverlay.has-custom-bg .ot7-scan{opacity:0;}
  #outroOverlay.has-custom-bg .ot8-bubbles{opacity:0;}
  .ot7-sky-lights i{position:absolute;display:block;border-radius:50%;pointer-events:none;}
  .ot7-sky-lights .l1{left:23.5%;top:59.5%;width:10%;height:2.8%;border-radius:40%;background:radial-gradient(ellipse at center,rgba(165,243,252,.95) 0%,rgba(34,211,238,.58) 38%,transparent 76%);filter:blur(4px);animation:ot7SkyFlicker 6.8s ease-in-out infinite;}
  .ot7-sky-lights .l2{left:41%;top:48%;width:22%;height:26%;background:radial-gradient(ellipse at center,rgba(253,230,138,.48) 0%,rgba(245,158,11,.24) 44%,transparent 74%);filter:blur(18px);animation:ot7SkyPulse 5.6s ease-in-out infinite;}
  .ot7-sky-lights .l3{left:70%;top:27%;width:16%;height:34%;background:radial-gradient(ellipse at center,rgba(103,232,249,.42) 0%,rgba(34,211,238,.20) 46%,transparent 75%);filter:blur(14px);animation:ot7SkyFlicker 7.2s ease-in-out infinite;animation-delay:-1.8s;}
  .ot7-sky-lights .l4{left:32%;top:29.5%;width:7px;height:7px;transform:translate(-50%,-50%);background:#fef3c7;box-shadow:0 0 6px 2px rgba(249,115,22,.90),0 0 16px 5px rgba(245,158,11,.48);animation:ot7Beacon 2.6s ease-in-out infinite;}
  .ot7-sky-lights .l5{left:54.6%;top:30.2%;width:6px;height:6px;transform:translate(-50%,-50%);background:#ecfeff;box-shadow:0 0 6px 2px rgba(34,211,238,.90),0 0 14px 4px rgba(6,182,212,.45);animation:ot7Beacon 3.1s ease-in-out infinite;animation-delay:-1.1s;}
  .ot7-sky-lights .l6{left:95.2%;top:25.5%;width:7px;height:7px;transform:translate(-50%,-50%);background:#fef3c7;box-shadow:0 0 6px 2px rgba(245,158,11,.92),0 0 16px 5px rgba(234,88,12,.48);animation:ot7Beacon 2.2s ease-in-out infinite;animation-delay:-0.5s;}
  .ot7-sky-lights .l7{left:56%;top:72%;width:20%;height:14%;background:radial-gradient(ellipse at center,rgba(251,191,36,.36) 0%,rgba(217,119,6,.16) 50%,transparent 76%);filter:blur(16px);animation:ot7SkyPulse 6.4s ease-in-out infinite;animation-delay:-2.4s;}
  .ot7-sky-lights .l8{left:78%;top:74%;width:16%;height:14%;background:radial-gradient(ellipse at center,rgba(34,211,238,.36) 0%,rgba(8,145,178,.16) 52%,transparent 76%);filter:blur(16px);animation:ot7SkyPulse 7.8s ease-in-out infinite;animation-delay:-3.7s;}
  @keyframes ot7SkyPulse{0%,100%{opacity:.42;}50%{opacity:.95;}}
  @keyframes ot7PillPulse{0%,100%{opacity:.80;}50%{opacity:1;}}
  @keyframes ot7SkyFlicker{0%,19%,21%,53%,55%,84%,100%{opacity:.88;}20%{opacity:.34;}54%{opacity:.48;}85%{opacity:.30;}}
  @keyframes ot7Beacon{0%,100%{opacity:.22;transform:translate(-50%,-50%) scale(.8);}50%{opacity:1;transform:translate(-50%,-50%) scale(1.22);}}
  @keyframes ot7NeonFlicker{0%,52%,55%,84%,87%,100%{opacity:1;}53.5%{opacity:.78;}85.5%{opacity:.72;}}
  .ot7-rain{position:absolute;inset:0;z-index:2;pointer-events:none;overflow:hidden;opacity:.62;transition:opacity .45s ease;}
  .ot7-rain::before,.ot7-rain::after{content:"""";position:absolute;inset:-440px -100px;pointer-events:none;will-change:transform;}
  .ot7-rain::before{background-image:repeating-linear-gradient(104deg,transparent 0 46px,rgba(125,211,252,.11) 46px 47.5px,transparent 47.5px 118px);background-size:280px 320px;animation:ot7RainA 1.55s linear infinite;}
  .ot7-rain::after{background-image:repeating-linear-gradient(104deg,transparent 0 74px,rgba(253,230,138,.08) 74px 75px,transparent 75px 170px);background-size:360px 420px;animation:ot7RainB 1.55s linear infinite;}
  @keyframes ot7RainA{0%{transform:translate3d(0,0,0);}100%{transform:translate3d(-68px,320px,0);}}
  @keyframes ot7RainB{0%{transform:translate3d(0,0,0);}100%{transform:translate3d(-88px,420px,0);}}
  .ot7-drops{position:absolute;inset:0;z-index:2;pointer-events:none;overflow:hidden;}
  .ot7-drops i{position:absolute;top:-40px;width:2.5px;height:28px;border-radius:99px;background:linear-gradient(180deg,transparent,rgba(103,232,249,.62),rgba(253,230,138,.50));filter:blur(.3px);animation:ot7Drop 7s linear infinite;}
  .ot7-drops i:nth-child(1){left:12%;animation-duration:6.8s;animation-delay:-1.2s;}
  .ot7-drops i:nth-child(2){left:24%;animation-duration:8.4s;animation-delay:-4.1s;height:34px;}
  .ot7-drops i:nth-child(3){left:39%;animation-duration:7.6s;animation-delay:-2.5s;opacity:.65;}
  .ot7-drops i:nth-child(4){left:54%;animation-duration:9.1s;animation-delay:-5.8s;}
  .ot7-drops i:nth-child(5){left:68%;animation-duration:6.4s;animation-delay:-3.2s;height:24px;}
  .ot7-drops i:nth-child(6){left:81%;animation-duration:8.2s;animation-delay:-0.8s;opacity:.7;}
  @keyframes ot7Drop{0%{transform:translateY(0);opacity:0;}12%{opacity:.78;}86%{opacity:.5;}100%{transform:translateY(112vh);opacity:0;}}
  .ot7-scan{position:absolute;inset:0;z-index:2;pointer-events:none;background:repeating-linear-gradient(0deg,rgba(255,255,255,0) 0 2px,rgba(34,211,238,.05) 2px 3px);opacity:.72;}
  .ot7-box{position:absolute;z-index:3;box-sizing:border-box;border-radius:8px;background:linear-gradient(155deg,rgba(7,16,26,.74) 0%,rgba(6,12,20,.68) 100%);backdrop-filter:blur(12px) saturate(145%);border:1px solid rgba(34,211,238,.36);box-shadow:0 22px 54px rgba(0,0,0,.62),0 0 26px rgba(34,211,238,.08),inset 0 1px 0 rgba(103,232,249,.28);color:#e0f2fe;}
  .ot7-box::before,.ot7-box::after{content:"""";position:absolute;width:14px;height:14px;pointer-events:none;z-index:4;}
  .ot7-box::before{left:-1px;top:-1px;border-left:2px solid #fbbf24;border-top:2px solid #fbbf24;border-top-left-radius:8px;}
  .ot7-box::after{right:-1px;bottom:-1px;border-right:2px solid #22d3ee;border-bottom:2px solid #22d3ee;border-bottom-right-radius:8px;}
  .ot7-dm-panel{left:36px;top:64px;bottom:64px;width:23.5%;max-width:410px;padding:22px 20px;display:flex;flex-direction:column;overflow:hidden;}
  .ot7-head{font-family:Consolas,""Microsoft YaHei UI"",monospace;font-size:12.5px;font-weight:700;letter-spacing:1.5px;color:#ecfeff;text-shadow:0 0 4px rgba(34,211,238,.95),0 0 12px rgba(6,182,212,.68),0 0 22px rgba(8,145,178,.40);padding-bottom:10px;border-bottom:1px solid rgba(34,211,238,.28);display:flex;justify-content:space-between;align-items:center;flex-shrink:0;}
  .ot7-led{width:7px;height:7px;border-radius:50%;background:#22d3ee;box-shadow:0 0 10px #22d3ee;display:inline-block;margin-right:7px;animation:ot7Blink 2s ease-in-out infinite;}
  @keyframes ot7Blink{0%,100%{opacity:1;}50%{opacity:.32;}}
  .ot7-dm-list{flex:1;min-height:0;overflow:hidden;display:flex;flex-direction:column;justify-content:flex-end;gap:9px;margin-top:12px;}
  .ot7-dm-row{flex-shrink:0;padding:8px 11px 0 11px;border-bottom:8px solid transparent;border-radius:5px;background:linear-gradient(90deg,rgba(34,211,238,.12),rgba(15,23,42,.42));border-left:2px solid #fbbf24;font-size:13.5px;line-height:1.46;color:#f0f9ff;text-shadow:0 1px 6px rgba(0,0,0,.78);word-break:break-word;overflow:hidden;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;}
  .ot7-dm-row b{color:#fcd34d;font-weight:700;margin-right:6px;}
  .ot7-center{left:50%;top:50%;transform:translate(-50%,-50%);width:41.5%;max-width:740px;max-height:80vh;padding:38px 46px 32px;text-align:center;overflow:hidden;}
  .ot7-tele{display:flex;justify-content:space-between;align-items:center;font-family:Consolas,monospace;font-size:11.5px;letter-spacing:1.8px;color:#ecfeff;text-shadow:0 0 4px rgba(34,211,238,.95),0 0 12px rgba(6,182,212,.68),0 0 22px rgba(8,145,178,.40);opacity:.94;padding-bottom:12px;border-bottom:1px dashed rgba(34,211,238,.36);}
  .ot7-pill{padding:3px 10px;border-radius:4px;background:rgba(245,158,11,.18);border:1px solid rgba(253,230,138,.78);color:#fffef5;font-size:11px;letter-spacing:1.4px;box-shadow:0 0 10px rgba(251,191,36,.52),inset 0 0 8px rgba(251,191,36,.26);text-shadow:0 0 6px #fde68a,0 0 14px rgba(245,158,11,.78);animation:ot7PillPulse 4.2s ease-in-out infinite;}
  .ot7-title{font-family:""Microsoft YaHei UI"",""PingFang SC"",sans-serif;font-size:clamp(30px,2.7vw,50px);font-weight:800;line-height:1.26;letter-spacing:1.6px;margin-top:24px;color:#fffef5;-webkit-text-stroke:.5px rgba(255,248,220,.72);text-shadow:0 0 2px #fff,0 0 7px #fde68a,0 0 16px #f59e0b,0 0 32px rgba(245,158,11,.84),0 0 60px rgba(217,119,6,.56);animation:ot7NeonFlicker 9.5s ease-in-out infinite;display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden;word-break:break-word;}
  .ot7-rule{width:210px;height:2px;margin:22px auto;background:linear-gradient(90deg,transparent,#22d3ee 22%,#ffffff 50%,#f59e0b 78%,transparent);box-shadow:0 0 8px rgba(34,211,238,.72),0 0 18px rgba(245,158,11,.56);}
  .ot7-msg{font-size:clamp(16px,1.15vw,21px);line-height:1.68;max-height:calc(1.68em * 5);overflow:hidden;color:rgba(240,249,255,.96);white-space:pre-wrap;text-shadow:0 0 8px rgba(56,189,248,.34),0 2px 10px rgba(0,0,0,.86);word-break:break-word;}
  .ot7-foot{margin-top:26px;padding-top:12px;border-top:1px dashed rgba(251,191,36,.32);font-family:Consolas,""Microsoft YaHei UI"",monospace;font-size:12px;letter-spacing:1px;color:#fde68a;display:flex;justify-content:space-between;gap:12px;}
  .ot7-right{position:absolute;right:36px;top:64px;bottom:64px;width:23.5%;max-width:410px;z-index:3;display:flex;flex-direction:column;justify-content:center;gap:20px;overflow:hidden;}
  .ot7-deck{position:relative;flex:0 0 auto;padding:18px 20px 18px;}
  .ot7-stage{position:relative;width:100%;aspect-ratio:16/9;max-height:205px;margin:12px 0;border-radius:6px;overflow:hidden;border:1px solid rgba(251,191,36,.38);background:#070c14;box-shadow:inset 0 0 24px rgba(0,0,0,.72);}
  .ot7-stage-bg{width:100%;height:100%;object-fit:cover;display:block;filter:brightness(.92) contrast(1.04);}
  .ot7-stage-ov{position:absolute;left:32%;right:32%;top:24%;bottom:24%;display:flex;align-items:center;justify-content:space-between;gap:8px;padding:6px 8px;border-radius:4px;background:rgba(4,10,18,.42);}
  .ot7-cov{width:62px;height:62px;border-radius:5px;overflow:hidden;flex-shrink:0;border:1px solid rgba(103,232,249,.65);background:linear-gradient(135deg,#0ea5e9,#1e293b 55%,#f59e0b);box-shadow:0 0 14px rgba(34,211,238,.28);}
  .ot7-cov img{width:100%;height:100%;object-fit:cover;display:block;}
  .ot7-spec{flex:1;min-width:0;height:46px;display:flex;align-items:flex-end;justify-content:flex-end;gap:3px;}
  .ot7-spec i{display:block;width:4.5px;height:100%;border-radius:2px 2px 1px 1px;transform-origin:bottom;background:linear-gradient(180deg,#fde68a 0%,#f59e0b 42%,#22d3ee 100%);box-shadow:0 0 6px rgba(34,211,238,.36);animation:ot7Bar 1.15s ease-in-out infinite;}
  .ot7-spec i:nth-child(1){animation-delay:0s;}
  .ot7-spec i:nth-child(2){animation-delay:-.35s;}
  .ot7-spec i:nth-child(3){animation-delay:-.62s;}
  .ot7-spec i:nth-child(4){animation-delay:-.18s;}
  .ot7-spec i:nth-child(5){animation-delay:-.48s;}
  .ot7-spec i:nth-child(6){animation-delay:-.74s;}
  .ot7-spec i:nth-child(7){animation-delay:-.28s;}
  @keyframes ot7Bar{0%,100%{transform:scaleY(.22);}42%{transform:scaleY(.92);}70%{transform:scaleY(.46);}}
  .ot7-song{font-size:18px;font-weight:700;color:#fffef2;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;text-shadow:0 0 4px rgba(253,230,138,.86),0 0 14px rgba(245,158,11,.66),0 2px 8px rgba(0,0,0,.84);}
  .ot7-art{font-size:12.5px;color:#67e8f9;margin-top:3px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot7-lyr{font-size:13px;color:#fde68a;margin-top:8px;min-height:18px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot7-bar{height:4px;border-radius:99px;background:rgba(34,211,238,.18);overflow:hidden;margin-top:10px;}
  .ot7-bar i{display:block;height:100%;width:0;border-radius:99px;background:linear-gradient(90deg,#22d3ee,#fde68a,#f59e0b);box-shadow:0 0 10px rgba(245,158,11,.46);}
  .ot7-times{display:flex;justify-content:space-between;font-family:Consolas,monospace;font-size:11.5px;color:rgba(165,243,252,.82);margin-top:5px;}
  .ot7-queue{position:relative;flex:0 1 auto;min-height:0;max-height:280px;padding:16px 20px;display:flex;flex-direction:column;overflow:hidden;}
  .ot7-qlist{flex:0 1 auto;min-height:0;overflow:hidden;margin-top:7px;display:flex;flex-direction:column;gap:2px;}
  .ot7-qrow{flex-shrink:0;display:flex;justify-content:space-between;gap:8px;padding:6px 0;border-bottom:1px dashed rgba(34,211,238,.20);font-size:13.5px;color:#e0f2fe;}
  .ot7-qrow:last-child{border-bottom:none;}
  .ot7-qrow span:first-child{white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot7-qrow small{color:#fcd34d;opacity:.82;flex-shrink:0;max-width:40%;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  /* ---- 样式 8：夏日清凉午后（富士胶片写实海边檐廊摄影 + 风铃 + 波光 + 气泡 + 薄荷绿复古收音机） ---- */
  .ot8-default-bg{position:absolute;inset:0;z-index:0;pointer-events:none;transition:opacity .6s ease;background:url('/assets/outro/summer-engawa-bg.jpg?v=31') center/cover no-repeat;}
  #outroOverlay.has-custom-bg .ot8-default-bg{opacity:0;}
  .ot8-scrim{position:absolute;inset:0;z-index:1;pointer-events:none;background:linear-gradient(180deg,rgba(255,252,244,.04) 0%,rgba(190,234,244,.06) 55%,rgba(28,68,84,.16) 100%);}
  #outroOverlay.has-custom-bg[data-ostyle=""8""] .ot8-scrim{background:radial-gradient(ellipse at 50% 48%,rgba(18,52,66,.34) 0%,rgba(10,32,42,.56) 100%);}
  .ot8-glints{position:absolute;inset:0;z-index:2;pointer-events:none;transition:opacity .6s ease;}
  #outroOverlay.has-custom-bg .ot8-glints{opacity:0;}
  .ot8-glints i{position:absolute;width:12px;height:12px;border-radius:50%;background:radial-gradient(circle,rgba(255,255,255,.95) 0%,rgba(224,247,255,.55) 36%,transparent 74%);animation:ot8Glint 3.4s ease-in-out infinite;}
  .ot8-glints i:nth-child(1){left:32%;top:57%;animation-delay:0s;}
  .ot8-glints i:nth-child(2){left:40%;top:62%;width:16px;height:16px;animation-delay:-1.1s;}
  .ot8-glints i:nth-child(3){left:49%;top:58%;width:10px;height:10px;animation-delay:-2.3s;}
  .ot8-glints i:nth-child(4){left:58%;top:66%;width:14px;height:14px;animation-delay:-0.7s;}
  .ot8-glints i:nth-child(5){left:66%;top:61%;width:11px;height:11px;animation-delay:-1.8s;}
  .ot8-glints i:nth-child(6){left:45%;top:71%;width:18px;height:18px;animation-delay:-2.9s;}
  .ot8-glints i:nth-child(7){left:63%;top:73%;width:9px;height:9px;animation-delay:-1.4s;}
  @keyframes ot8Glint{0%,100%{opacity:.14;transform:scale(.6);}50%{opacity:.92;transform:scale(1.22);}}
  .ot8-bubbles{position:absolute;inset:0;z-index:2;pointer-events:none;overflow:hidden;}
  .ot8-bubbles i{position:absolute;bottom:-24px;border-radius:50%;border:1px solid rgba(255,255,255,.78);background:radial-gradient(circle at 30% 28%,rgba(255,255,255,.75),rgba(196,245,238,.18) 62%,transparent 100%);animation:ot8Bubble 11s ease-in infinite;}
  .ot8-bubbles i:nth-child(1){left:8%;width:10px;height:10px;animation-duration:10.5s;animation-delay:-1s;}
  .ot8-bubbles i:nth-child(2){left:15%;width:7px;height:7px;animation-duration:13s;animation-delay:-5s;}
  .ot8-bubbles i:nth-child(3){left:26%;width:12px;height:12px;animation-duration:12s;animation-delay:-3s;}
  .ot8-bubbles i:nth-child(4){left:32%;width:6px;height:6px;animation-duration:9.5s;animation-delay:-7s;}
  .ot8-bubbles i:nth-child(5){left:71%;width:11px;height:11px;animation-duration:11.5s;animation-delay:-2s;}
  .ot8-bubbles i:nth-child(6){left:79%;width:8px;height:8px;animation-duration:13.5s;animation-delay:-6s;}
  .ot8-bubbles i:nth-child(7){left:88%;width:13px;height:13px;animation-duration:10.8s;animation-delay:-4s;}
  .ot8-bubbles i:nth-child(8){left:94%;width:7px;height:7px;animation-duration:12.4s;animation-delay:-8s;}
  @keyframes ot8Bubble{0%{transform:translateY(0) translateX(0);opacity:0;}15%{opacity:.78;}80%{opacity:.55;}100%{transform:translateY(-86vh) translateX(18px);opacity:0;}}
  .ot8-chime{position:absolute;left:30.6%;top:4.5%;width:92px;z-index:4;pointer-events:none;transform-origin:50% 0%;animation:ot8ChimeSway 5.4s ease-in-out infinite;}
  .ot8-chime-strip{transform-origin:48px 104px;animation:ot8StripSway 4.2s ease-in-out infinite;animation-delay:-0.9s;}
  @keyframes ot8ChimeSway{0%,100%{transform:rotate(-3.6deg);}50%{transform:rotate(3.6deg);}}
  @keyframes ot8StripSway{0%,100%{transform:rotate(-5.5deg);}50%{transform:rotate(5.5deg);}}
  .ot8-card{position:absolute;z-index:3;box-sizing:border-box;border-radius:18px;background:linear-gradient(155deg,rgba(255,253,247,.90) 0%,rgba(241,250,247,.86) 60%,rgba(232,246,248,.88) 100%);backdrop-filter:blur(12px);border:1.5px solid rgba(114,191,182,.56);box-shadow:0 20px 46px rgba(24,84,96,.18),0 2px 10px rgba(255,255,255,.45),inset 0 1.5px 0 rgba(255,255,255,.94);color:#1f4852;}
  .ot8-dm-panel{left:36px;top:64px;bottom:64px;width:23.5%;max-width:410px;padding:22px 20px;display:flex;flex-direction:column;overflow:hidden;}
  .ot8-head{font-family:""Microsoft YaHei UI"",""PingFang SC"",sans-serif;font-size:13.5px;font-weight:700;letter-spacing:1.2px;color:#1b6d75;padding-bottom:10px;border-bottom:1.5px dashed rgba(94,181,170,.48);display:flex;justify-content:space-between;align-items:center;flex-shrink:0;}
  .ot8-dm-list{flex:1;min-height:0;overflow:hidden;display:flex;flex-direction:column;justify-content:flex-end;gap:9px;margin-top:12px;}
  .ot8-dm-row{flex-shrink:0;padding:8px 12px 0 12px;border-bottom:8px solid transparent;border-radius:4px 12px 12px 4px;background:linear-gradient(90deg,rgba(227,248,242,.92),rgba(255,254,249,.92));border-left:3.5px solid #5bc0ab;box-shadow:0 3px 10px rgba(32,102,108,.10);font-size:13.5px;line-height:1.46;color:#214650;word-break:break-word;overflow:hidden;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;}
  .ot8-dm-row b{color:#0d8b96;font-weight:700;margin-right:6px;}
  .ot8-center{left:50%;top:50%;transform:translate(-50%,-50%);width:40.5%;max-width:720px;max-height:80vh;padding:38px 46px 32px;text-align:center;overflow:hidden;}
  .ot8-leaf-tl,.ot8-leaf-br{position:absolute;width:96px;height:66px;pointer-events:none;opacity:.62;}
  .ot8-leaf-tl{left:12px;top:10px;}
  .ot8-leaf-br{right:12px;bottom:10px;transform:rotate(180deg);}
  .ot8-kicker{display:inline-flex;align-items:center;gap:8px;padding:4px 14px;border-radius:999px;background:rgba(134,216,192,.26);border:1px solid rgba(74,174,158,.46);font-size:11.5px;font-weight:700;letter-spacing:2px;color:#14686f;}
  .ot8-title{font-family:""Songti SC"",""Microsoft YaHei UI"",serif;font-size:clamp(28px,2.6vw,48px);font-weight:700;line-height:1.28;letter-spacing:1.6px;margin-top:18px;color:#0f5866;text-shadow:0 1px 0 rgba(255,255,255,.95),0 4px 16px rgba(56,162,172,.18);display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden;word-break:break-word;}
  .ot8-wave{width:172px;height:14px;margin:16px auto;display:block;}
  .ot8-msg{font-size:clamp(16px,1.15vw,21px);line-height:1.72;max-height:calc(1.72em * 5);overflow:hidden;color:#27505a;white-space:pre-wrap;word-break:break-word;}
  .ot8-foot{margin-top:24px;padding-top:12px;border-top:1px dashed rgba(94,181,170,.42);font-size:12px;letter-spacing:1px;color:#2f6d75;display:flex;justify-content:space-between;gap:12px;}
  .ot8-right{position:absolute;right:36px;top:64px;bottom:64px;width:23.5%;max-width:410px;z-index:3;display:flex;flex-direction:column;justify-content:center;gap:18px;overflow:hidden;}
  .ot8-radio{position:relative;flex:0 0 auto;padding:18px 18px 18px;}
  .ot8-rstage{position:relative;width:100%;aspect-ratio:16/9;margin:10px 0 12px;border-radius:12px;overflow:hidden;box-shadow:0 10px 22px rgba(24,84,96,.20);background:linear-gradient(160deg,#cdeee9,#f7f1dc);}
  .ot8-radio-bg{position:absolute;inset:0;width:100%;height:100%;object-fit:cover;display:block;}
  .ot8-rcov{position:absolute;left:26.8%;top:44.8%;width:15.2%;aspect-ratio:1/1;border-radius:6px;overflow:hidden;background:linear-gradient(135deg,#66c9c0,#9ce3d0 55%,#f7e58c);border:1px solid rgba(255,255,255,.78);box-shadow:0 2px 8px rgba(0,0,0,.42);display:flex;align-items:center;justify-content:center;z-index:2;}
  .ot8-rcov::before{content:""♪"";font-size:20px;color:rgba(255,255,255,.92);}
  .ot8-rcov img{position:absolute;inset:0;width:100%;height:100%;object-fit:cover;z-index:2;}
  .ot8-req{position:absolute;left:43.4%;top:48.5%;width:6.8%;height:22%;display:flex;align-items:flex-end;justify-content:space-between;gap:2px;z-index:2;}
  .ot8-req i{flex:1;height:100%;border-radius:2px;transform-origin:bottom;background:linear-gradient(180deg,#fde047 0%,#5eead4 62%,#38bdf8 100%);animation:ot7Bar 1.25s ease-in-out infinite;}
  .ot8-req i:nth-child(2){animation-delay:-.35s;}.ot8-req i:nth-child(3){animation-delay:-.68s;}.ot8-req i:nth-child(4){animation-delay:-.2s;}
  .ot8-song{font-size:18px;font-weight:700;color:#124d58;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot8-art{font-size:12.5px;color:#2d6d76;margin-top:3px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot8-lyr{font-size:13px;color:#0e877e;margin-top:7px;min-height:18px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot8-bar{height:5px;border-radius:99px;background:rgba(72,168,162,.20);overflow:hidden;margin-top:10px;}
  .ot8-bar i{display:block;height:100%;width:0;border-radius:99px;background:linear-gradient(90deg,#4ecdc4,#52b7e8,#f5d76e);}
  .ot8-times{display:flex;justify-content:space-between;font-family:Consolas,monospace;font-size:11.5px;color:#3e7a82;margin-top:5px;}
  .ot8-queue{position:relative;flex:0 1 auto;min-height:0;max-height:270px;padding:16px 18px;display:flex;flex-direction:column;overflow:hidden;}
  .ot8-qlist{flex:0 1 auto;min-height:0;overflow:hidden;margin-top:6px;display:flex;flex-direction:column;}
  .ot8-qrow{flex-shrink:0;display:flex;justify-content:space-between;gap:8px;padding:6px 0;border-bottom:1px dashed rgba(94,181,170,.36);font-size:13.5px;color:#204c56;}
  .ot8-qrow:last-child{border-bottom:none;}
  .ot8-qrow span:first-child{white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot8-qrow small{color:#418288;flex-shrink:0;max-width:40%;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  /* ---- 样式 9：治愈猫咖 · 喵呜茶话会（日系绘本暖光背景 + 6 品种水彩立绘轮动 + 手写小黑板 + 软木猫爪便签 + 猫耳唱机） ---- */
  .ot9-default-bg{position:absolute;inset:0;z-index:0;pointer-events:none;transition:opacity .6s ease;background:url('/assets/outro/catcafe-bg.jpg?v=31') center/cover no-repeat;}
  #outroOverlay.has-custom-bg .ot9-default-bg{opacity:0;}
  .ot9-scrim{position:absolute;inset:0;z-index:1;pointer-events:none;background:radial-gradient(ellipse at 50% 44%,rgba(255,222,164,.08) 0%,rgba(62,36,18,.12) 68%,rgba(34,18,8,.30) 100%);}
  #outroOverlay.has-custom-bg[data-ostyle=""9""] .ot9-scrim{background:radial-gradient(ellipse at 50% 48%,rgba(38,24,14,.38) 0%,rgba(24,14,8,.62) 100%);}
  .ot9-cats{position:absolute;inset:0;z-index:4;pointer-events:none;}
  .ot9-spot{position:absolute;display:flex;flex-direction:column;align-items:center;pointer-events:none;z-index:5;transition:opacity .45s ease;}
  .ot9-spot.moving{visibility:hidden;}
  .ot9-spot.nudge .ot9-cat-wrap{animation:ot9Nudge .42s ease-out;}
  @keyframes ot9Nudge{0%{transform:translateY(0) scale(1);}35%{transform:translateY(-8px) scale(1.06,.94);}70%{transform:translateY(2px) scale(.97,1.03);}100%{transform:translateY(0) scale(1);}}
  .ot9-spot.s0{left:28px;bottom:calc(100% + 6px);}
  .ot9-spot.s1{left:38.4%;bottom:13.8%;transform:translateX(-50%);}
  .ot9-spot.s2{left:61.6%;bottom:13.8%;transform:translateX(-50%);}
  .ot9-spot.s3{left:50%;bottom:calc(100% + 1px);transform:translateX(-50%);}
  .ot9-cat-wrap{position:relative;width:clamp(108px,9.2vw,178px);height:clamp(99px,8.4vw,163px);display:flex;align-items:flex-end;justify-content:center;transform-origin:50% 100%;}
  .ot9-spot.s0 .ot9-cat-wrap{width:clamp(82px,6.6vw,126px);height:clamp(75px,6.0vw,116px);}
  .ot9-spot.s3 .ot9-cat-wrap{width:clamp(76px,6.2vw,118px);height:clamp(70px,5.7vw,108px);}
  .ot9-shadow{position:absolute;left:50%;bottom:3px;width:72%;height:15%;border-radius:50%;transform:translateX(-50%);background:radial-gradient(ellipse at center,rgba(54,26,10,.50) 0%,rgba(68,36,14,.24) 55%,transparent 76%);filter:blur(3px);pointer-events:none;z-index:0;}
  .ot9-spot.s0 .ot9-shadow,.ot9-spot.s3 .ot9-shadow{bottom:1px;width:64%;height:9%;background:radial-gradient(ellipse at center,rgba(38,18,6,.58) 0%,rgba(44,22,8,.22) 58%,transparent 78%);filter:blur(1.8px);}
  .ot9-cat-img{position:relative;z-index:1;width:100%;height:100%;object-fit:contain;display:block;pointer-events:none;transform-origin:50% 92%;user-select:none;filter:sepia(.09) saturate(1.06) brightness(.97) contrast(1.02);}
  .ot9-sprite{position:relative;z-index:1;width:100%;height:100%;display:none;background-repeat:no-repeat;background-size:400% 100%;background-position:0% 0%;pointer-events:none;transform-origin:50% 92%;will-change:transform;filter:sepia(.09) saturate(1.06) brightness(.97) contrast(1.02);}
  .ot9-spot.s0 .ot9-cat-img{filter:sepia(.10) saturate(1.04) brightness(.95) contrast(1.03) drop-shadow(0 -1px 3px rgba(255,244,205,.45));}
  .ot9-spot.s3 .ot9-cat-img{filter:sepia(.13) saturate(1.06) brightness(.94) contrast(1.03);}
  .ot9-stage{position:absolute;inset:0;z-index:2;pointer-events:none;overflow:hidden;}
  .ot9-actor{position:absolute;left:0;top:0;pointer-events:none;will-change:transform,opacity;}
  .ot9-actor .ot9-cat-wrap{width:100%;height:100%;animation:none !important;transform-origin:50% 100%;}
  .ot9-actor .ot9-cat-img{animation:none !important;will-change:transform;}
  .ot9-actor .ot9-shadow{position:absolute;left:50%;bottom:3px;width:72%;height:15%;z-index:0;transform-origin:50% 50%;will-change:transform,opacity;}
  .ot9-cat-fx{position:absolute;right:4px;top:4px;z-index:2;font-size:15px;font-weight:800;color:#8a4b1f;text-shadow:0 0 6px #fffaf0,0 1px 0 #fffaf0;pointer-events:none;animation:ot9Fx 2.6s ease-in-out infinite;}
  @keyframes ot9Fx{0%,100%{opacity:.2;transform:translateY(4px) scale(.9);}50%{opacity:1;transform:translateY(-8px) scale(1.1);}}
  .ot9-act-sleep .ot9-cat-img{animation:ot9Breathe 3.2s ease-in-out infinite;}
  .ot9-act-play .ot9-cat-img{animation:ot9Bounce 1.25s ease-in-out infinite;}
  .ot9-act-groom .ot9-cat-img{animation:ot9Groom 2.2s ease-in-out infinite;}
  .ot9-act-watch .ot9-cat-img{animation:ot9Tilt 3.4s ease-in-out infinite;}
  .ot9-act-music .ot9-cat-img{animation:ot9Nod 1.8s ease-in-out infinite;}
  @keyframes ot9Breathe{0%,100%{transform:scale(1,1);}50%{transform:scale(1.03,0.96);}}
  @keyframes ot9Bounce{0%,100%{transform:translateY(0);}45%{transform:translateY(-5px);}}
  @keyframes ot9Groom{0%,100%{transform:rotate(0deg);}50%{transform:rotate(-2.4deg);}}
  @keyframes ot9Tilt{0%,100%{transform:rotate(-3deg);}50%{transform:rotate(3deg);}}
  @keyframes ot9Nod{0%,100%{transform:rotate(0deg) translateY(0);}50%{transform:rotate(1.8deg) translateY(-2.5px);}}
  /* 左：软木塞猫爪便签弹幕墙 */
  .ot9-cork{position:absolute;left:34px;top:64px;bottom:64px;width:23.5%;max-width:410px;z-index:3;box-sizing:border-box;padding:20px 18px;border-radius:16px;background:radial-gradient(rgba(122,74,32,.22) 1.4px,transparent 1.8px) 0 0/16px 16px,radial-gradient(rgba(96,56,22,.16) 1.2px,transparent 1.6px) 8px 9px/21px 21px,linear-gradient(155deg,#d6a874 0%,#bf8d57 52%,#ad7a46 100%);border:10px solid #6e4526;box-shadow:0 22px 48px rgba(34,18,6,.42),inset 0 2px 14px rgba(56,30,10,.38);display:flex;flex-direction:column;overflow:hidden;}
  .ot9-chead{font-family:""Microsoft YaHei UI"",sans-serif;font-size:13.5px;font-weight:700;letter-spacing:1px;color:#fff7e8;text-shadow:0 1px 4px rgba(64,34,10,.55);padding-bottom:9px;border-bottom:1.5px dashed rgba(255,244,218,.45);display:flex;justify-content:space-between;align-items:center;flex-shrink:0;}
  .ot9-dm-list{flex:1;min-height:0;overflow:hidden;display:flex;flex-direction:column;justify-content:flex-end;gap:11px;margin-top:14px;}
  .ot9-dm-row{position:relative;flex-shrink:0;padding:11px 12px 0 14px;border-bottom:9px solid transparent;border-radius:4px 10px 8px 6px;background:#fffaf0;box-shadow:0 4px 10px rgba(52,28,10,.26);font-size:13.5px;line-height:1.45;color:#4a2f1a;word-break:break-word;overflow:hidden;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;}
  .ot9-dm-row:nth-child(odd){background:#fff5e3;transform:rotate(-0.6deg);}
  .ot9-dm-row:nth-child(even){background:#f4fbf6;transform:rotate(0.5deg);}
  .ot9-dm-row::before{content:"""";position:absolute;left:50%;top:3px;width:8px;height:8px;border-radius:50%;transform:translateX(-50%);background:#ef6c6c;box-shadow:0 1px 2px rgba(0,0,0,.35);}
  .ot9-dm-row:nth-child(even)::before{background:#5bb8a0;}
  .ot9-dm-row b{color:#a85124;font-weight:700;margin-right:6px;}
  /* 中：猫咖手写小黑板感谢牌 */
  .ot9-chalk{position:absolute;left:50%;top:50%;transform:translate(-50%,-52%);width:40.5%;max-width:720px;max-height:66vh;z-index:3;box-sizing:border-box;padding:34px 44px 36px;border-radius:14px;background:radial-gradient(ellipse at 35% 28%,rgba(255,255,255,.06) 0%,transparent 65%),linear-gradient(160deg,#2d4237 0%,#22342c 60%,#1d2c26 100%);border:12px solid #7c4f2c;box-shadow:0 26px 56px rgba(28,14,6,.48),inset 0 2px 18px rgba(0,0,0,.44),inset 0 0 0 2px rgba(255,244,218,.14);text-align:center;overflow:visible;color:#fff8e8;}
  .ot9-chalk::after{content:"""";position:absolute;left:18%;right:18%;bottom:8px;height:5px;border-radius:99px;background:linear-gradient(90deg,#f5efe0 0 12%,transparent 12% 72%,#f7c8c8 72% 82%,transparent 82% 100%);opacity:.86;pointer-events:none;}
  .ot9-kicker{display:inline-flex;align-items:center;gap:8px;padding:4px 14px;border-radius:999px;border:1px dashed rgba(253,230,170,.64);color:#fde6aa;font-size:12px;letter-spacing:1.8px;}
  .ot9-title{font-family:""Microsoft YaHei UI"",""Songti SC"",serif;font-size:clamp(28px,2.5vw,46px);font-weight:700;line-height:1.28;letter-spacing:1.4px;margin-top:18px;color:#fff9ec;text-shadow:0 0 2px rgba(255,250,235,.5),0 2px 12px rgba(0,0,0,.35);display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden;word-break:break-word;}
  .ot9-paw-rule{margin:16px auto;font-size:14px;letter-spacing:10px;color:rgba(253,220,164,.78);}
  .ot9-msg{font-size:clamp(15.5px,1.12vw,20px);line-height:1.68;max-height:calc(1.68em * 5);overflow:hidden;color:rgba(255,248,232,.92);white-space:pre-wrap;word-break:break-word;}
  .ot9-foot{margin-top:20px;padding-top:12px;border-top:1px dashed rgba(255,244,218,.26);font-size:12px;letter-spacing:1px;color:rgba(253,224,171,.82);display:flex;justify-content:space-between;gap:12px;}
  .ot9-foot span:first-child{min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;}
  .ot9-foot span:last-child{flex-shrink:0;white-space:nowrap;}
  /* 右：暖木猫耳复古唱机 + 打烊歌单木牌 */
  .ot9-right{position:absolute;right:34px;top:98px;bottom:52px;width:23.5%;max-width:410px;z-index:3;display:flex;flex-direction:column;justify-content:center;gap:18px;overflow:visible;}
  .ot9-player{position:relative;flex:0 0 auto;border-radius:18px;padding:18px 20px 18px;box-sizing:border-box;background:linear-gradient(155deg,#fff6e6 0%,#f5e4c8 100%);border:4px solid #7c4f2c;box-shadow:0 20px 44px rgba(38,20,8,.34),inset 0 1px 0 rgba(255,255,255,.85);color:#4a2f1a;}
  .ot9-ear-l,.ot9-ear-r{position:absolute;top:-18px;width:0;height:0;border-left:15px solid transparent;border-right:15px solid transparent;border-bottom:20px solid #7c4f2c;}
  .ot9-ear-l{left:24px;}.ot9-ear-r{right:24px;}
  .ot9-ear-l::after,.ot9-ear-r::after{content:"""";position:absolute;left:-8px;top:7px;width:0;height:0;border-left:8px solid transparent;border-right:8px solid transparent;border-bottom:11px solid #f4b6a8;}
  .ot9-ptag{font-size:11.5px;font-weight:700;letter-spacing:1.2px;color:#8c5426;display:flex;justify-content:space-between;align-items:center;margin-bottom:12px;}
  .ot9-tt{position:relative;width:100%;height:142px;border-radius:12px;background:linear-gradient(160deg,#623d22,#442815);box-shadow:inset 0 4px 14px rgba(0,0,0,.45);display:flex;align-items:center;justify-content:center;margin-bottom:12px;overflow:hidden;}
  .ot9-disc{position:relative;width:118px;height:118px;border-radius:50%;background:repeating-radial-gradient(circle,#1e1a18 0 3px,#2f2926 3px 6px);box-shadow:0 6px 16px rgba(0,0,0,.55);display:flex;align-items:center;justify-content:center;animation:otSpin 14s linear infinite;}
  .ot9-dcov{width:54px;height:54px;border-radius:50%;overflow:hidden;border:2.5px solid #f3c685;background:radial-gradient(circle,#fde68a,#b45309);position:relative;display:flex;align-items:center;justify-content:center;}
  .ot9-dcov::before{content:""🐾"";font-size:20px;}
  .ot9-dcov img{position:absolute;inset:0;width:100%;height:100%;object-fit:cover;z-index:2;}
  .ot9-arm{position:absolute;right:26px;top:16px;width:5px;height:80px;border-radius:99px;background:linear-gradient(180deg,#e7d4b5,#b4844e);transform:rotate(24deg);transform-origin:top center;box-shadow:0 2px 6px rgba(0,0,0,.4);}
  .ot9-arm::before{content:"""";position:absolute;left:-6px;top:-6px;width:17px;height:17px;border-radius:50%;background:#d6a468;border:2px solid #fff2dc;}
  .ot9-song{font-size:17.5px;font-weight:700;color:#4a2b14;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot9-art{font-size:12px;color:#82532c;margin-top:2px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot9-lyr{font-size:12.5px;color:#a45824;margin-top:6px;min-height:17px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot9-bar{height:5px;border-radius:99px;background:rgba(130,82,42,.20);overflow:hidden;margin-top:9px;}
  .ot9-bar i{display:block;height:100%;width:0;border-radius:99px;background:linear-gradient(90deg,#d97706,#f59e0b,#fbbf24);}
  .ot9-times{display:flex;justify-content:space-between;font-family:Consolas,monospace;font-size:11px;color:#7a502c;margin-top:4px;}
  .ot9-queue{flex:0 1 auto;min-height:0;max-height:245px;border-radius:14px;padding:14px 18px;box-sizing:border-box;background:linear-gradient(160deg,#7c502d 0%,#633d20 100%);border:3px solid #4e2e16;box-shadow:0 16px 36px rgba(34,18,6,.36);color:#fff6e5;display:flex;flex-direction:column;overflow:hidden;}
  .ot9-qlist{flex:0 1 auto;min-height:0;overflow:hidden;margin-top:6px;display:flex;flex-direction:column;}
  .ot9-qrow{flex-shrink:0;display:flex;justify-content:space-between;gap:8px;padding:6px 0;border-bottom:1px dashed rgba(255,236,196,.24);font-size:13px;color:#fff6e5;}
  .ot9-qrow:last-child{border-bottom:none;}
  .ot9-qrow span:first-child{white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
  .ot9-qrow small{color:#fcd38a;flex-shrink:0;max-width:40%;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}
   #o2QList{max-height:20vh;overflow:hidden;}
   /* 自定义亮背景下的可读性增强（仅 has-custom-bg 生效，不影响默认美术底通透感） */
   #outroOverlay.has-custom-bg[data-ostyle=""0""] #outroBgScrim{background:radial-gradient(circle at 50% 45%,rgba(8,12,24,.62),rgba(5,8,16,.78));}
   #outroOverlay.has-custom-bg[data-ostyle=""0""] .outro-center.apple-glass{background:rgba(12,18,32,.62);}
   #outroOverlay.has-custom-bg[data-ostyle=""1""] .ot1-vignette{background:radial-gradient(ellipse at 50% 48%,rgba(12,6,6,.66) 30%,rgba(8,3,3,.82) 100%);}
   #outroOverlay.has-custom-bg[data-ostyle=""1""] .ot1-dm-row{padding:0 9px;border-radius:8px;background:rgba(14,6,6,.80);}

   /* 视口高度紧凑（如 1280×720） */
   @media (max-height:800px){
     .outro-grid{padding:24px 32px;gap:20px;}
     .outro-dm-persp{height:88vh;max-height:88vh;}
     .outro-center{padding:24px 28px;max-height:88vh;}
     .outro-title{font-size:clamp(24px,2.1vw,34px);margin-top:14px;}
     .outro-msg{font-size:15px;line-height:1.5;max-height:calc(1.5em * 5);margin-top:12px;}
     .outro-note{margin-top:14px;padding-top:10px;}
     .outro-right{gap:12px;max-height:88vh;}
     .outro-player{padding:14px 16px;}
     .outro-queue{padding:12px 14px;min-height:0;max-height:44vh;}
     .ot1-top{height:64px;}
     .ot1-marquee{font-size:13px;}
     .ot1-screen-frame{top:64px;bottom:74px;}
     .ot1-curtain{top:64px;bottom:74px;}
     .ot1-bot{height:74px;padding:0 28px;}
     .ot1-center{top:70px;bottom:84px;padding:4px 20px;}
     .ot1-dm{top:76px;bottom:84px;}
     .ot1-title{font-size:clamp(24px,2.2vw,38px);}
     .ot1-msg{font-size:15px;line-height:1.5;max-height:calc(1.5em * 4);margin-top:12px;}
     .ot1-rule{margin:10px auto;}
     .ot1-note{margin-top:12px;}
     .ot2-wrap{padding:24px 32px;gap:20px;}
     .ot2-left,.ot2-right{max-height:calc(100vh - 48px);}
     .ot2-stage{margin-top:0;gap:24px;}
     .ot2-dm-head{flex-shrink:0;}
     .ot2-vwrap{width:200px;height:200px;}
     .ot2-cov{width:180px;height:180px;left:-10px;top:10px;}
     .ot2-disc{width:184px;height:184px;top:8px;right:-24px;}
     .ot2-dlabel{width:62px;height:62px;}
     .ot2-song{font-size:26px;}
     .ot2-lyr{font-size:14px;margin-top:10px;}
     .ot2-dm{padding:12px 14px;}
     .ot2-dm-head{margin-bottom:7px;}
     .ot2-dm-grid{gap:6px 14px;}
     .ot3-bl{bottom:32px;left:40px;max-height:calc(100vh - 72px);}
     .ot3-title{font-size:clamp(24px,2.6vw,42px);}
     .ot3-msg{font-size:16px;line-height:1.5;max-height:calc(1.5em * 4);margin-top:10px;}
     .ot3-status{margin-top:10px;}
     .ot3-pill{top:26px;right:32px;width:300px;}
     .ot3-dm{right:32px;top:158px;bottom:32px;width:24%;}
     .ot4-notes{top:32px;bottom:32px;left:32px;}
     .ot4-card{max-height:calc(100vh - 56px);padding:20px 26px 18px;}
     .ot4-title{font-size:clamp(22px,1.8vw,30px);}
     .ot4-msg{font-size:14px;line-height:1.55;max-height:calc(1.55em * 4);margin-top:10px;}
     .ot4-sticky{top:32px;right:32px;width:240px;padding:12px 14px;}
     .ot4-polaroid{bottom:30px;right:32px;width:220px;padding:10px 10px 12px;}
     .ot4-pcov{height:120px;}
     .ot5-scroll-wrap{left:max(14px,1.25vw);top:50%;width:min(340px,28vw,calc(50vw - 36px - min(20.75vw,330px)),calc((100vh - 56px)*0.6407));}
     .ot5-shead{font-size:13px;line-height:18px;padding-bottom:5px;padding-right:0;}
     .ot5-dm-list{gap:4px;margin-top:8px;}
     .ot5-dm-row{font-size:11.5px;line-height:15px;padding:0 8px;border-top:3px solid transparent;border-bottom:3px solid transparent;}
     .ot5-mtag{font-size:10px;letter-spacing:.3px;}
     .ot5-mtag>span{white-space:nowrap;}
     .ot5-plaque{top:20px;padding:16px 24px 14px;max-height:calc(100vh - 415px);}
     .ot5-title{font-size:clamp(22px,1.9vw,32px);margin-top:10px;}
     .ot5-msg{font-size:14px;line-height:1.5;max-height:calc(1.5em * 4);}
     .ot5-rule{margin:10px auto;}
     .ot5-pfoot{margin-top:10px;padding-top:8px;}
     .ot5-hearth{height:54vh;max-height:390px;}
     .ot5-right{top:24px;bottom:24px;right:20px;width:23.2%;gap:12px;}
     .ot5-mb-stage{max-height:200px;}
     .ot6-dm-panel,.ot6-right,.ot7-dm-panel,.ot7-right{top:28px;bottom:28px;gap:14px;}
     .ot6-dm-panel,.ot7-dm-panel{left:22px;padding:16px 16px;}
     .ot6-right,.ot7-right{right:22px;}
     .ot6-center{padding:26px 30px 22px;}
     .ot6-title{font-size:clamp(22px,2.2vw,34px);margin-top:10px;}
     .ot6-rule{margin:12px auto;}
     .ot6-msg{font-size:14.5px;line-height:1.54;max-height:calc(1.54em * 4);}
     .ot6-foot{margin-top:14px;padding-top:10px;font-size:11px;}
     .ot6-player{padding:14px 16px;}
     .ot6-disc-wrap{width:min(148px,100%);margin-bottom:10px;}
     .ot6-queue,.ot7-queue{padding:12px 16px;max-height:210px;}
     .ot7-center{padding:24px 30px 20px;}
     .ot7-title{font-size:clamp(22px,2.1vw,34px);margin-top:14px;}
     .ot7-rule{margin:12px auto;}
     .ot7-msg{font-size:14.5px;line-height:1.52;max-height:calc(1.52em * 4);}
     .ot7-foot{margin-top:14px;padding-top:9px;font-size:11px;}
     .ot7-deck{padding:12px 14px;}
     .ot7-stage{max-height:132px;margin:8px 0;}
     .ot7-cov{width:46px;height:46px;}
     .ot7-spec{height:36px;gap:2px;}
     .ot7-spec i{width:3.5px;}
     .ot8-dm-panel,.ot8-right,.ot9-cork{top:28px;bottom:28px;gap:12px;}
     .ot8-dm-panel,.ot9-cork{left:20px;padding:14px 14px;}
     .ot8-right{right:20px;}
     .ot8-center{padding:24px 28px 20px;}
     .ot8-title{font-size:clamp(22px,2.1vw,34px);margin-top:12px;}
     .ot8-msg{font-size:14.5px;line-height:1.52;max-height:calc(1.52em * 4);}
     .ot8-foot{margin-top:14px;padding-top:9px;font-size:11px;}
     .ot8-radio{padding:12px 14px;}
     .ot8-rstage{margin:6px 0 8px;}
     .ot8-queue,.ot9-queue{padding:11px 14px;max-height:190px;}
     .ot8-chime{left:30.6%;top:4.5%;width:68px;}
     .ot9-right{top:68px;bottom:24px;right:20px;gap:12px;}
     .ot9-chalk{padding:22px 26px 26px;max-height:62vh;}
     .ot9-title{font-size:clamp(20px,2.0vw,32px);margin-top:10px;}
     .ot9-paw-rule{margin:10px auto;}
     .ot9-msg{font-size:14px;line-height:1.5;max-height:calc(1.5em * 4);}
     .ot9-foot{margin-top:12px;padding-top:8px;font-size:11px;}
     .ot9-player{padding:12px 14px;}
     .ot9-tt{height:106px;margin-bottom:8px;}
     .ot9-disc{width:88px;height:88px;}
     .ot9-dcov{width:40px;height:40px;}
     .ot9-arm{height:60px;right:20px;top:12px;}
     .ot9-cat-wrap{width:118px;height:108px;}
     .ot9-spot.s0 .ot9-cat-wrap{width:86px;height:79px;}
     .ot9-spot.s3 .ot9-cat-wrap{width:80px;height:73px;}
     .ot9-spot.s0{left:22px;bottom:calc(100% + 6px);}
   }
   /* 超长文案自适应（data-compact=1/2 放在媒体查询之后以确保优先；标题用整行 line-clamp，正文用整行 line-height 倍数避免半行切字） */
   #outroOverlay[data-compact=""1""] .outro-pill{padding:5px 12px;font-size:12px;}
   #outroOverlay[data-compact=""1""] .outro-title{font-size:clamp(22px,1.8vw,34px);margin-top:14px;-webkit-line-clamp:2;line-height:1.25;}
   #outroOverlay[data-compact=""1""] .outro-msg{font-size:clamp(14px,1vw,17px);line-height:1.5;max-height:calc(1.5em * 5);margin-top:12px;}

   #outroOverlay[data-compact=""2""] .outro-pill{padding:4px 10px;font-size:11.5px;}
   #outroOverlay[data-compact=""2""] .outro-title{font-size:clamp(18px,1.25vw,23px);margin-top:10px;line-height:1.2;-webkit-line-clamp:3;}
   #outroOverlay[data-compact=""2""] .outro-msg{font-size:clamp(12px,0.8vw,14px);line-height:1.42;max-height:calc(1.42em * 6);margin-top:10px;}
   #outroOverlay[data-compact=""2""] .outro-note{margin-top:14px;padding-top:10px;}

   #outroOverlay[data-compact=""1""] .ot1-rule{margin:10px auto;}
   #outroOverlay[data-compact=""1""] .ot1-title{font-size:clamp(22px,1.9vw,36px);-webkit-line-clamp:3;line-height:1.22;}
   #outroOverlay[data-compact=""1""] .ot1-msg{font-size:clamp(14px,0.95vw,17px);line-height:1.5;max-height:calc(1.5em * 5);margin-top:12px;}
   #outroOverlay[data-compact=""1""] .ot1-note{margin-top:14px;}

   #outroOverlay[data-compact=""2""] .ot1-kicker{font-size:11.5px;letter-spacing:4px;}
   #outroOverlay[data-compact=""2""] .ot1-rule{margin:8px auto;}
   #outroOverlay[data-compact=""2""] .ot1-title{font-size:clamp(17px,1.35vw,24px);line-height:1.2;-webkit-line-clamp:3;}
   #outroOverlay[data-compact=""2""] .ot1-msg{font-size:clamp(12px,0.8vw,14px);line-height:1.42;max-height:calc(1.42em * 6);margin-top:10px;}
   #outroOverlay[data-compact=""2""] .ot1-note{margin-top:10px;font-size:11.5px;letter-spacing:1px;}

   #outroOverlay[data-compact=""1""] .ot2-letter{padding:20px 24px;}
   #outroOverlay[data-compact=""1""] .ot2-title{font-size:clamp(20px,1.6vw,28px);margin-top:8px;-webkit-line-clamp:2;line-height:1.25;}
   #outroOverlay[data-compact=""1""] .ot2-msg{font-size:14px;line-height:1.5;max-height:calc(1.5em * 4);margin-top:10px;}

   #outroOverlay[data-compact=""2""] .ot2-letter{padding:16px 20px;border-radius:18px;}
   #outroOverlay[data-compact=""2""] .ot2-badge{font-size:10.5px;letter-spacing:1.5px;}
   #outroOverlay[data-compact=""2""] .ot2-title{font-size:clamp(16px,1.2vw,21px);margin-top:6px;line-height:1.2;-webkit-line-clamp:3;}
   #outroOverlay[data-compact=""2""] .ot2-msg{font-size:clamp(12px,0.8vw,13.5px);line-height:1.42;max-height:calc(1.42em * 4);margin-top:8px;}
   #outroOverlay[data-compact=""2""] .ot2-sign{margin-top:8px;padding-top:7px;font-size:11px;}

   #outroOverlay[data-compact=""1""] .ot3-title{font-size:clamp(22px,2.1vw,38px);margin-top:8px;-webkit-line-clamp:2;line-height:1.2;}
   #outroOverlay[data-compact=""1""] .ot3-msg{font-size:clamp(14px,0.95vw,17px);line-height:1.5;max-height:calc(1.5em * 4);margin-top:10px;}

   #outroOverlay[data-compact=""2""] .ot3-title{font-size:clamp(17px,1.7vw,28px);line-height:1.18;-webkit-line-clamp:3;margin-top:6px;}
   #outroOverlay[data-compact=""2""] .ot3-msg{font-size:clamp(12px,0.8vw,13.5px);line-height:1.42;max-height:calc(1.42em * 4);margin-top:8px;}
   #outroOverlay[data-compact=""2""] .ot3-status{margin-top:8px;font-size:11.5px;}

   #outroOverlay[data-compact=""1""] .ot4-card{padding:20px 24px 18px;}
   #outroOverlay[data-compact=""1""] .ot4-title{font-size:clamp(20px,1.6vw,28px);margin-top:6px;-webkit-line-clamp:2;line-height:1.25;}
   #outroOverlay[data-compact=""1""] .ot4-msg{font-size:14px;line-height:1.5;max-height:calc(1.5em * 4);margin-top:10px;}

   #outroOverlay[data-compact=""2""] .ot4-card{padding:18px 22px 16px;}
   #outroOverlay[data-compact=""2""] .ot4-title{font-size:clamp(16px,1.2vw,22px);margin-top:4px;line-height:1.2;-webkit-line-clamp:2;}
   #outroOverlay[data-compact=""2""] .ot4-msg{font-size:clamp(12px,0.8vw,13.5px);line-height:1.42;max-height:calc(1.42em * 5);margin-top:8px;padding-left:10px;}
   #outroOverlay[data-compact=""2""] .ot4-foot{margin-top:10px;padding-top:8px;font-size:11px;}
   #outroOverlay[data-compact=""2""] .ot4-stamp{width:46px;height:56px;}

   #outroOverlay[data-compact=""1""] .ot5-plaque{padding:20px 26px 18px;}
   #outroOverlay[data-compact=""1""] .ot5-title{font-size:clamp(20px,1.7vw,30px);margin-top:10px;-webkit-line-clamp:2;line-height:1.22;}
   #outroOverlay[data-compact=""1""] .ot5-msg{font-size:14px;line-height:1.5;max-height:calc(1.5em * 4);}

   #outroOverlay[data-compact=""2""] .ot5-plaque{padding:16px 22px 14px;}
   #outroOverlay[data-compact=""2""] .ot5-kicker{font-size:10.5px;letter-spacing:2px;}
   #outroOverlay[data-compact=""2""] .ot5-title{font-size:clamp(16px,1.2vw,22px);margin-top:6px;line-height:1.2;-webkit-line-clamp:3;}
   #outroOverlay[data-compact=""2""] .ot5-rule{margin:8px auto;}
   #outroOverlay[data-compact=""2""] .ot5-msg{font-size:clamp(12px,0.8vw,13.5px);line-height:1.42;max-height:calc(1.42em * 5);}
   #outroOverlay[data-compact=""2""] .ot5-pfoot{margin-top:8px;padding-top:6px;font-size:10.5px;}
   #outroOverlay[data-compact=""1""] .ot6-center{padding:28px 34px 24px;}
   #outroOverlay[data-compact=""1""] .ot6-title{font-size:clamp(22px,1.9vw,34px);-webkit-line-clamp:2;line-height:1.22;margin-top:10px;}
   #outroOverlay[data-compact=""1""] .ot6-msg{font-size:14.5px;line-height:1.54;max-height:calc(1.54em * 5);}
   #outroOverlay[data-compact=""2""] .ot6-center{padding:20px 26px 18px;}
   #outroOverlay[data-compact=""2""] .ot6-crest{width:132px;height:22px;margin-bottom:6px;}
   #outroOverlay[data-compact=""2""] .ot6-kicker{font-size:10.5px;letter-spacing:2.4px;}
   #outroOverlay[data-compact=""2""] .ot6-title{font-size:clamp(18px,1.35vw,24px);line-height:1.2;-webkit-line-clamp:3;margin-top:8px;}
   #outroOverlay[data-compact=""2""] .ot6-rule{margin:10px auto;}
   #outroOverlay[data-compact=""2""] .ot6-msg{font-size:clamp(12.5px,0.85vw,14px);line-height:1.45;max-height:calc(1.45em * 5);}
   #outroOverlay[data-compact=""2""] .ot6-foot{margin-top:10px;padding-top:8px;font-size:10.5px;}
   #outroOverlay[data-compact=""1""] .ot7-center{padding:24px 32px 20px;}
   #outroOverlay[data-compact=""1""] .ot7-title{font-size:clamp(22px,1.9vw,34px);-webkit-line-clamp:2;line-height:1.22;margin-top:14px;}
   #outroOverlay[data-compact=""1""] .ot7-msg{font-size:14.5px;line-height:1.52;max-height:calc(1.52em * 5);}
   #outroOverlay[data-compact=""2""] .ot7-center{padding:18px 24px 16px;}
   #outroOverlay[data-compact=""2""] .ot7-title{font-size:clamp(18px,1.35vw,24px);line-height:1.2;-webkit-line-clamp:3;margin-top:10px;}
   #outroOverlay[data-compact=""2""] .ot7-rule{margin:10px auto;}
   #outroOverlay[data-compact=""2""] .ot7-msg{font-size:clamp(12.5px,0.85vw,14px);line-height:1.44;max-height:calc(1.44em * 5);}
   #outroOverlay[data-compact=""2""] .ot7-foot{margin-top:10px;padding-top:8px;font-size:10.5px;}
   #outroOverlay[data-compact=""1""] .ot8-center{padding:24px 30px 20px;}
   #outroOverlay[data-compact=""1""] .ot8-title{font-size:clamp(22px,1.9vw,34px);-webkit-line-clamp:2;line-height:1.22;margin-top:12px;}
   #outroOverlay[data-compact=""1""] .ot8-msg{font-size:14.5px;line-height:1.52;max-height:calc(1.52em * 5);}
   #outroOverlay[data-compact=""2""] .ot8-center{padding:18px 24px 16px;}
   #outroOverlay[data-compact=""2""] .ot8-title{font-size:clamp(18px,1.35vw,24px);line-height:1.2;-webkit-line-clamp:3;margin-top:8px;}
   #outroOverlay[data-compact=""2""] .ot8-msg{font-size:clamp(12.5px,0.85vw,14px);line-height:1.44;max-height:calc(1.44em * 5);}
   #outroOverlay[data-compact=""1""] .ot9-chalk{padding:22px 28px 26px;}
   #outroOverlay[data-compact=""1""] .ot9-title{font-size:clamp(20px,1.8vw,32px);-webkit-line-clamp:2;line-height:1.22;margin-top:10px;}
   #outroOverlay[data-compact=""1""] .ot9-msg{font-size:14px;line-height:1.5;max-height:calc(1.5em * 4);}
   #outroOverlay[data-compact=""2""] .ot9-chalk{padding:18px 22px 22px;}
   #outroOverlay[data-compact=""2""] .ot9-title{font-size:clamp(17px,1.3vw,22px);line-height:1.2;-webkit-line-clamp:3;margin-top:8px;}
   #outroOverlay[data-compact=""2""] .ot9-msg{font-size:clamp(12px,0.82vw,13.5px);line-height:1.42;max-height:calc(1.42em * 4);}
   /* 封面小图仅加载成功 (.ok) 才显示，避免无封面或 404/坏字节时破图图标叠在 ♪/🐾 兜底上 */
   .ot6-medallion img,.ot7-cov img,.ot8-rcov img,.ot9-dcov img{display:none;}
   .ot6-medallion img.ok,.ot7-cov img.ok,.ot8-rcov img.ok,.ot9-dcov img.ok{display:block;}
   /* 非推荐矮视口（<600px 高）优雅退化保护：不改 4 档推荐尺寸构图 */
   @media (max-height:600px){
     .ot9-chalk{padding:14px 20px 14px;max-height:78vh;top:47%;}
     .ot9-title{margin-top:8px;font-size:20px;line-height:1.24;}
     .ot9-paw-rule{margin:6px auto;}
     .ot9-msg{font-size:13px;line-height:1.42;max-height:calc(1.42em * 3);}
     .ot9-foot{margin-top:8px;padding-top:6px;font-size:10px;letter-spacing:.3px;gap:8px;}
     .ot9-right{top:104px;bottom:16px;right:14px;gap:10px;justify-content:flex-start;}
     .ot9-player{padding:10px 12px;}
     .ot9-tt{height:74px;margin-bottom:6px;}
     .ot9-disc{width:64px;height:64px;}.ot9-dcov{width:30px;height:30px;}
     .ot9-ptag{margin-bottom:6px;}
     .ot9-queue{padding:8px 12px;max-height:168px;}
     .ot9-spot.s1{left:38%;bottom:8%;}
     .ot9-spot.s2{left:62%;bottom:8%;}
     .ot9-spot.s1 .ot9-cat-wrap,.ot9-spot.s2 .ot9-cat-wrap{width:92px;height:84px;}
     .ot9-spot.s3 .ot9-cat-wrap{width:58px;height:54px;}
     .ot8-chime{width:44px;z-index:2;}
   }
   /* 大画布浏览器源同步桌面 HUD 拖动位置（显式开启；守望先锋样式 3 永不启用，默认全局关时仅 ?syncPos=1 单源开启） */
   body.hud-pos-sync #wrap.on{position:fixed;left:var(--hud-left,20px);top:var(--hud-top,20px);transition:left .18s ease-out,top .18s ease-out;}
   body.hud-pos-sync #vinyl.on{left:var(--hud-left,20px);top:var(--hud-top,20px);right:auto;bottom:auto;width:auto;height:auto;transition:left .18s ease-out,top .18s ease-out;}
   body.hud-pos-sync #extStyle.on{inset:auto;left:var(--hud-left,20px);top:var(--hud-top,20px);padding:0;transition:left .18s ease-out,top .18s ease-out,transform .18s ease;}
   body.hud-pos-sync #lyricsGlobal.synced-pos{left:var(--lyr-left,20px);top:var(--lyr-top,20px);bottom:auto;max-width:calc(100vw - 40px);transform:none;transition:left .18s ease-out,top .18s ease-out;}
   body.hud-pos-sync #overlayToast{transform:none;}
   body.hud-pos-noanim #wrap,body.hud-pos-noanim #vinyl,body.hud-pos-noanim #extStyle,body.hud-pos-noanim #lyricsGlobal{transition:none !important;}
   body.hud-pos-sync #lyricsGlobal.lyr-suppressed{display:none !important;}
</style>
</head>
<body>
<svg width=""0"" height=""0"" style=""position:absolute;pointer-events:none"" aria-hidden=""true"">
  <defs>
    <filter id=""liquidRefract"" x=""-10%"" y=""-10%"" width=""120%"" height=""120%"" color-interpolation-filters=""sRGB"">
      <feTurbulence type=""fractalNoise"" baseFrequency=""0.012 0.018"" numOctaves=""2"" seed=""7"" result=""noise""/>
      <feGaussianBlur in=""noise"" stdDeviation=""2"" result=""softNoise""/>
      <feDisplacementMap in=""SourceGraphic"" in2=""softNoise"" scale=""18"" xChannelSelector=""R"" yChannelSelector=""G""/>
    </filter>
    <filter id=""hudLiquidRefract"" x=""-12%"" y=""-12%"" width=""124%"" height=""124%"" color-interpolation-filters=""sRGB"">
      <feTurbulence type=""fractalNoise"" baseFrequency=""0.018 0.026"" numOctaves=""2"" seed=""11"" result=""noise""/>
      <feGaussianBlur in=""noise"" stdDeviation=""1.4"" result=""softNoise""/>
      <feDisplacementMap in=""SourceGraphic"" in2=""softNoise"" scale=""24"" xChannelSelector=""R"" yChannelSelector=""G""/>
    </filter>
  </defs>
</svg>
<div id=""outroOverlay"" data-ostyle=""0"" data-curtain=""open"">
  <div id=""outroBgWrap""><img id=""outroBgImg"" alt="""" /><video id=""outroBgVid"" muted loop autoplay playsinline preload=""auto""></video></div>
  <div id=""outroBgScrim""></div>
  <!-- 样式 0：苹果液态玻璃 -->
  <div class=""o-theme"" data-ot=""0"">
  <div class=""outro-grid"">
    <div class=""outro-dm-persp"">
      <div class=""apple-glass outro-dm-panel"">
        <div class=""outro-sec-head""><span>LIVE CHAT · 弹幕留念</span><span id=""oDmCount"">0</span></div>
        <div class=""outro-dm-list"" id=""oDmList""></div>
      </div>
    </div>
    <div class=""apple-glass outro-center"">
      <div class=""outro-pill""><span class=""outro-dot""></span><span>即将下播 · 感谢相遇</span></div>
      <div class=""outro-title"" id=""oTitle""></div>
      <div class=""outro-msg"" id=""oMsg""></div>
      <div class=""outro-note"">已停止接收新点歌 · 剩余待播歌曲播完收尾</div>
    </div>
    <div class=""outro-right"">
      <div class=""apple-glass outro-player"">
        <div class=""outro-pl-top"">
          <div class=""outro-cov""><img id=""oCov"" class=""js-ocov"" alt="""" /></div>
          <div class=""outro-pl-meta"">
            <div class=""outro-pl-tag"" id=""oTag"">正在播放</div>
            <div class=""outro-pl-title"" id=""oSong"">当前没有播放</div>
            <div class=""outro-pl-artist"" id=""oArtist""></div>
          </div>
        </div>
        <div class=""outro-pl-lyr"">
          <div class=""outro-pl-l1"" id=""oL1""></div>
          <div class=""outro-pl-l2"" id=""oL2""></div>
        </div>
        <div class=""outro-pl-bar""><i id=""oFill"" class=""js-ofill""></i></div>
        <div class=""outro-pl-times""><span id=""oPos"" class=""js-opos"">0:00</span><span id=""oDur"" class=""js-odur"">0:00</span></div>
      </div>
      <div class=""apple-glass outro-queue"">
        <div class=""outro-sec-head""><span>待播队列</span><span id=""oQCount"">0</span></div>
        <div class=""outro-q-list"" id=""oQList""></div>
      </div>
    </div>
  </div>
  </div>
  <!-- 样式 1：复古影院剧场 -->
  <div class=""o-theme"" data-ot=""1"">
    <div class=""ot1-default-bg""></div>
    <div class=""ot1-vignette""></div>
    <div class=""ot1-screen-frame""></div>
    <div class=""ot1-curtain ot1-curtain-l""></div>
    <div class=""ot1-curtain ot1-curtain-r""></div>
    <div class=""ot1-closed-glow""></div>
    <div class=""ot1-top"">
      <div class=""ot1-bulbs""></div>
      <div class=""ot1-marquee"">★ GRAND THEATER · 今晚散场 ★</div>
      <div class=""ot1-marquee-sub"">FINAL SCREENING · 感谢光临今夜放映厅</div>
      <div class=""ot1-bulbs ot1-bulbs-bot""></div>
    </div>
    <div class=""ot1-dm"" id=""o1Dm""></div>
    <div class=""ot1-center"">
      <div class=""ot1-kicker"">THE END · 谢幕散场</div>
      <div class=""ot1-rule""></div>
      <div class=""ot1-title js-otitle""></div>
      <div class=""ot1-msg js-omsg""></div>
      <div class=""ot1-note"">本场放映已结束 · 已停止接收新点歌</div>
    </div>
    <div class=""ot1-bot"">
      <div class=""ot1-pbox"">
        <div class=""ot1-cov""><img class=""js-ocov"" alt="""" /></div>
        <div class=""ot1-pmeta""><div class=""ot1-psong js-osong"">当前没有播放</div><div class=""ot1-part js-oart""></div></div>
      </div>
      <div class=""ot1-prog"">
        <div class=""ot1-lyr js-ol1""></div>
        <div class=""ot1-bar""><i class=""js-ofill""></i></div>
        <div class=""ot1-trow""><span class=""js-opos"">0:00</span><span class=""js-odur"">0:00</span></div>
      </div>
      <div class=""ot1-next""><span id=""o1NextLbl"">NEXT REEL · 收尾中</span><strong id=""o1Next"">播完当前曲目即散场</strong></div>
    </div>
  </div>
  <!-- 样式 2：深夜黑胶电台 -->
  <div class=""o-theme"" data-ot=""2"">
    <div class=""ot2-scrim""></div>
    <div class=""ot2-wrap"">
      <div class=""ot2-left"">
        <div class=""ot2-stage"">
          <div class=""ot2-vwrap"">
            <div class=""ot2-disc""><div class=""ot2-dlabel""><img class=""js-ocov"" alt="""" /></div></div>
            <div class=""ot2-cov""><img class=""js-ocov"" alt="""" /></div>
          </div>
          <div class=""ot2-sbox"">
            <div class=""ot2-onair""><i></i><span>MIDNIGHT RADIO · 即将下播</span></div>
            <div class=""ot2-song js-osong"">当前没有播放</div>
            <div class=""ot2-art js-oart""></div>
            <div class=""ot2-lyr js-ol1""></div>
            <div class=""ot2-bar""><i class=""js-ofill""></i></div>
            <div class=""ot2-times""><span class=""js-opos"">0:00</span><span class=""js-odur"">0:00</span></div>
          </div>
        </div>
        <div class=""ot2-dm"">
          <div class=""ot2-dm-head""><span>晚安留言 · DANMAKU</span><span>已停止接新单</span></div>
          <div class=""ot2-dm-grid"" id=""o2Dm""></div>
        </div>
      </div>
      <div class=""ot2-right"">
        <div class=""ot2-letter"">
          <div class=""ot2-badge"">DEAR LISTENERS · 晚安信笺</div>
          <div class=""ot2-title js-otitle""></div>
          <div class=""ot2-msg js-omsg""></div>
          <div class=""ot2-sign""><span>Tonight's last playlist</span><span class=""js-odate""></span></div>
        </div>
        <div class=""ot2-queue"">
          <div class=""ot2-qhead""><span>待播收尾曲目</span><span class=""js-oqcnt"">0</span></div>
          <div id=""o2QList""></div>
        </div>
      </div>
    </div>
  </div>
  <!-- 样式 3：全画幅留白 -->
  <div class=""o-theme"" data-ot=""3"">
    <div class=""ot3-scrim-bl""></div>
    <div class=""ot3-scrim-r""></div>
    <div class=""ot3-pill"">
      <div class=""ot3-ptop"">
        <div class=""ot3-cov""><img class=""js-ocov"" alt="""" /></div>
        <div class=""ot3-meta""><b class=""js-osong"">当前没有播放</b><span class=""js-ol1""></span></div>
        <div class=""ot3-qchip"" id=""o3Chip"">待播 0</div>
      </div>
      <div class=""ot3-bar""><i class=""js-ofill""></i></div>
      <div class=""ot3-peek""><span id=""o3Next"">队列已空</span><span class=""js-opos"">0:00</span></div>
    </div>
    <div class=""ot3-dm"" id=""o3Dm""></div>
    <div class=""ot3-bl"">
      <div class=""ot3-eye""><i></i><span class=""js-odate"">GOODNIGHT</span></div>
      <div class=""ot3-title js-otitle""></div>
      <div class=""ot3-msg js-omsg""></div>
      <div class=""ot3-status""><i></i><span>已停止接收新点歌 · 剩余歌曲播完收尾</span></div>
    </div>
  </div>
  <!-- 样式 4：日系明信片 / 拍立得 -->
  <div class=""o-theme"" data-ot=""4"">
    <div class=""ot4-scrim""></div>
    <div class=""ot4-notes"" id=""o4Dm""></div>
    <div class=""ot4-card"">
      <div class=""ot4-tape""></div>
      <div class=""ot4-srow"">
        <div>
          <div class=""ot4-date js-odate"">POSTCARD</div>
          <div class=""ot4-title js-otitle""></div>
        </div>
        <div class=""ot4-stamp""><i>🌙</i><span>晚安</span><span>GOOD</span></div>
      </div>
      <div class=""ot4-msg js-omsg""></div>
      <div class=""ot4-foot""><span>已停止接收新点歌</span><span>TO: 今晚每一位陪伴的你</span></div>
    </div>
    <div class=""ot4-sticky"">
      <h4><span>📌 待播清单</span><span class=""js-oqcnt"">0</span></h4>
      <div id=""o4QList""></div>
    </div>
    <div class=""ot4-polaroid"">
      <div class=""ot4-pcov""><img class=""js-ocov"" alt="""" /></div>
      <div class=""ot4-ptit""><span class=""js-osong"">当前没有播放</span><span class=""js-oart""></span></div>
      <div class=""ot4-pbar""><i class=""js-ofill""></i></div>
    </div>
  </div>
  <!-- 样式 5：中古奇幻 · 冬日壁炉 -->
  <div class=""o-theme"" data-ot=""5"">
    <div class=""ot5-default-bg""></div>
    <div class=""ot5-scrim""></div>
    <div class=""ot5-motes"" aria-hidden=""true""><i></i><i></i><i></i><i></i><i></i><i></i></div>
    <div class=""ot5-scroll-wrap"">
      <div class=""ot5-scroll-inner"">
        <div class=""ot5-shead"">✦ 羊皮卷 · 旅人留言</div>
        <div class=""ot5-dm-list"" id=""o5Dm""></div>
      </div>
    </div>
    <div class=""ot5-plaque"">
      <div class=""ot5-kicker"">✦ WINTER HEARTH · 冬日壁炉夜话 ✦</div>
      <div class=""ot5-title js-otitle""></div>
      <div class=""ot5-rule""></div>
      <div class=""ot5-msg js-omsg""></div>
      <div class=""ot5-pfoot""><span>炉火未熄 · 已停止接收新点歌</span><span class=""js-odate""></span></div>
    </div>
    <div class=""ot5-hearth"" aria-hidden=""true"">
      <img class=""ot5-hearth-img"" src=""/assets/outro/hearth-fireplace.png?v=31"" alt="""" />
      <div class=""ot5-fire-pulse""></div>
      <div class=""ot5-sparks""><i></i><i></i><i></i><i></i><i></i><i></i></div>
    </div>
    <div class=""ot5-right"">
      <div class=""ot5-musicbox"">
        <div class=""ot5-mtag""><span>✦ ARCANE MUSIC BOX · 附魔留音匣</span><small>发条共鸣中</small></div>
        <div class=""ot5-mb-stage"">
          <img class=""ot5-mb-bg"" src=""/assets/outro/hearth-musicbox.jpg?v=31"" alt="""" />
          <div class=""ot5-rune-wrap"" aria-hidden=""true""><div class=""ot5-rune-ring""></div></div>
          <div class=""ot5-medallion""><img class=""js-ocov"" alt="""" /></div>
        </div>
        <div class=""ot5-song js-osong"">当前没有播放</div>
        <div class=""ot5-art js-oart""></div>
        <div class=""ot5-lyr js-ol1""></div>
        <div class=""ot5-bar""><i class=""js-ofill""></i></div>
        <div class=""ot5-times""><span class=""js-opos"">0:00</span><span class=""js-odur"">0:00</span></div>
      </div>
      <div class=""ot5-queue"">
        <div class=""ot5-qhead""><span>✦ 吟游诗人点歌册</span><span class=""js-oqcnt"">0</span></div>
        <div class=""ot5-qlist"" id=""o5QList""></div>
      </div>
    </div>
  </div>
  <!-- 样式 6：白大理石 · 鎏金浮雕 -->
  <div class=""o-theme"" data-ot=""6"">
    <div class=""ot6-default-bg""></div>
    <div class=""ot6-scrim""></div>
    <div class=""ot6-dust"" aria-hidden=""true""><i></i><i></i><i></i><i></i><i></i><i></i></div>
    <div class=""ot6-panel ot6-dm-panel"">
      <div class=""ot6-shead""><span>✦ 弹幕留念 · INSCRIPTIONS</span><span class=""js-odmcnt""></span></div>
      <div class=""ot6-dm-list"" id=""o6Dm""></div>
    </div>
    <div class=""ot6-panel ot6-center"">
      <svg class=""ot6-crest"" viewBox=""0 0 180 30"" fill=""none"" aria-hidden=""true"">
        <defs>
          <linearGradient id=""ot6GoldGrad"" x1=""0"" y1=""0"" x2=""0"" y2=""1"">
            <stop offset=""0%"" stop-color=""#f5dc93""/>
            <stop offset=""50%"" stop-color=""#c89b3c""/>
            <stop offset=""100%"" stop-color=""#8c6118""/>
          </linearGradient>
        </defs>
        <path d=""M12 16 C38 16 56 14 74 15"" stroke=""url(#ot6GoldGrad)"" stroke-width=""1.6"" stroke-linecap=""round""/>
        <path d=""M168 16 C142 16 124 14 106 15"" stroke=""url(#ot6GoldGrad)"" stroke-width=""1.6"" stroke-linecap=""round""/>
        <path d=""M42 15 C46 8 54 7 60 11 C53 13 48 15 42 15Z"" fill=""url(#ot6GoldGrad)""/>
        <path d=""M58 15 C61 9 67 8 72 12 C67 14 62 15 58 15Z"" fill=""url(#ot6GoldGrad)""/>
        <path d=""M138 15 C134 8 126 7 120 11 C127 13 132 15 138 15Z"" fill=""url(#ot6GoldGrad)""/>
        <path d=""M122 15 C119 9 113 8 108 12 C113 14 118 15 122 15Z"" fill=""url(#ot6GoldGrad)""/>
        <path d=""M90 3 L94 12 L103 15 L94 18 L90 27 L86 18 L77 15 L86 12 Z"" fill=""url(#ot6GoldGrad)""/>
      </svg>
      <div class=""ot6-kicker"">LAUREL MARBLE · 鎏金浮雕</div>
      <div class=""ot6-title js-otitle""></div>
      <div class=""ot6-rule""></div>
      <div class=""ot6-msg js-omsg""></div>
      <div class=""ot6-foot""><span>已停止接收新点歌 · 播完当前曲目收尾</span><span class=""js-odate""></span></div>
    </div>
    <div class=""ot6-right"">
      <div class=""ot6-panel ot6-player"">
        <div class=""ot6-mtag""><span>✦ RELIEF DISC · 浮雕留声</span><span>FINALE</span></div>
        <div class=""ot6-disc-wrap"">
          <img class=""ot6-disc-img"" src=""/assets/outro/marble-relief-disc.jpg?v=31"" alt="""" />
          <div class=""ot6-medallion""><img class=""js-ocov"" alt="""" /></div>
        </div>
        <div class=""ot6-song js-osong"">当前没有播放</div>
        <div class=""ot6-art js-oart""></div>
        <div class=""ot6-lyr js-ol1""></div>
        <div class=""ot6-bar""><i class=""js-ofill""></i></div>
        <div class=""ot6-times""><span class=""js-opos"">0:00</span><span class=""js-odur"">0:00</span></div>
      </div>
      <div class=""ot6-panel ot6-queue"">
        <div class=""ot6-qhead""><span>✦ 待播清单 · QUEUE</span><span class=""js-oqcnt"">0</span></div>
        <div class=""ot6-qlist"" id=""o6QList""></div>
      </div>
    </div>
  </div>
  <!-- 样式 7：赛博朋克 · 雨夜霓虹 -->
  <div class=""o-theme"" data-ot=""7"">
    <div class=""ot7-default-bg""></div>
    <div class=""ot7-scrim""></div>
    <div class=""ot7-sky-lights"" aria-hidden=""true""><i class=""l1""></i><i class=""l2""></i><i class=""l3""></i><i class=""l4""></i><i class=""l5""></i><i class=""l6""></i><i class=""l7""></i><i class=""l8""></i></div>
    <div class=""ot7-rain"" aria-hidden=""true""></div>
    <div class=""ot7-drops"" aria-hidden=""true""><i></i><i></i><i></i><i></i><i></i><i></i></div>
    <div class=""ot7-scan"" aria-hidden=""true""></div>
    <div class=""ot7-box ot7-dm-panel"">
      <div class=""ot7-head""><span><i class=""ot7-led""></i>// CHAT_STREAM</span><span>弹幕留念</span></div>
      <div class=""ot7-dm-list"" id=""o7Dm""></div>
    </div>
    <div class=""ot7-box ot7-center"">
      <div class=""ot7-tele""><span>SYS.OUTRO // RAIN_SECTOR 2049</span><span class=""ot7-pill"">STANDBY</span></div>
      <div class=""ot7-title js-otitle""></div>
      <div class=""ot7-rule""></div>
      <div class=""ot7-msg js-omsg""></div>
      <div class=""ot7-foot""><span>NEW_REQUESTS: LOCKED · 已停止接收新点歌</span><span class=""js-odate""></span></div>
    </div>
    <div class=""ot7-right"">
      <div class=""ot7-box ot7-deck"">
        <div class=""ot7-head""><span>// AUDIO_DECK</span><span>REEL-2049</span></div>
        <div class=""ot7-stage"">
          <img class=""ot7-stage-bg"" src=""/assets/outro/cyber-deck-stage.jpg?v=31"" alt="""" />
          <div class=""ot7-stage-ov"">
            <div class=""ot7-cov""><img class=""js-ocov"" alt="""" /></div>
            <div class=""ot7-spec"" aria-hidden=""true""><i></i><i></i><i></i><i></i><i></i><i></i><i></i></div>
          </div>
        </div>
        <div class=""ot7-song js-osong"">当前没有播放</div>
        <div class=""ot7-art js-oart""></div>
        <div class=""ot7-lyr js-ol1""></div>
        <div class=""ot7-bar""><i class=""js-ofill""></i></div>
        <div class=""ot7-times""><span class=""js-opos"">0:00</span><span class=""js-odur"">0:00</span></div>
      </div>
      <div class=""ot7-box ot7-queue"">
        <div class=""ot7-head""><span>// QUEUE_BUFFER</span><span class=""js-oqcnt"">0</span></div>
        <div class=""ot7-qlist"" id=""o7QList""></div>
      </div>
    </div>
  </div>
  <!-- 样式 8：夏日清凉午后（富士胶片写实海边檐廊摄影 + 薄荷绿复古收音机） -->
  <div class=""o-theme"" data-ot=""8"">
    <div class=""ot8-default-bg"" aria-hidden=""true""></div>
    <div class=""ot8-scrim""></div>
    <div class=""ot8-glints"" aria-hidden=""true""><i></i><i></i><i></i><i></i><i></i><i></i><i></i></div>
    <div class=""ot8-bubbles"" aria-hidden=""true""><i></i><i></i><i></i><i></i><i></i><i></i><i></i><i></i></div>
    <!-- 两段式联动轻晃玻璃风铃 -->
    <div class=""ot8-chime"" aria-hidden=""true"">
      <svg viewBox=""0 0 96 220"" fill=""none"">
        <line x1=""48"" y1=""0"" x2=""48"" y2=""32"" stroke=""#8dbcb5"" stroke-width=""2.2""/>
        <path d=""M16 74 C16 40 30 28 48 28 C66 28 80 40 80 74 C80 86 68 92 48 92 C28 92 16 86 16 74 Z"" fill=""rgba(196,245,250,.56)"" stroke=""rgba(255,255,255,.92)"" stroke-width=""2.4""/>
        <path d=""M22 68 Q48 56 74 68 Q62 82 48 80 Q34 82 22 68 Z"" fill=""rgba(72,188,204,.38)""/>
        <path d=""M28 42 Q38 35 42 54"" stroke=""rgba(255,255,255,.88)"" stroke-width=""3"" stroke-linecap=""round""/>
        <g class=""ot8-chime-strip"">
          <line x1=""48"" y1=""84"" x2=""48"" y2=""126"" stroke=""#e8796b"" stroke-width=""2""/>
          <circle cx=""48"" cy=""96"" r=""5"" fill=""#facc15"" stroke=""#fff"" stroke-width=""1.2""/>
          <rect x=""36"" y=""124"" width=""24"" height=""78"" rx=""4"" fill=""#fffaf0"" stroke=""#72bfb6"" stroke-width=""1.6""/>
          <path d=""M40 142 Q48 136 56 142 M40 162 Q48 156 56 162"" stroke=""#5bc0ab"" stroke-width=""1.6"" stroke-linecap=""round"" opacity="".75""/>
          <circle cx=""48"" cy=""182"" r=""4"" fill=""#f87171"" opacity="".75""/>
        </g>
      </svg>
    </div>
    <div class=""ot8-card ot8-dm-panel"">
      <div class=""ot8-head""><span>🎐 风铃签条 · 弹幕留念</span><span class=""js-odmcnt"">0</span></div>
      <div class=""ot8-dm-list"" id=""o8Dm""></div>
    </div>
    <div class=""ot8-card ot8-center"">
      <svg class=""ot8-leaf-tl"" viewBox=""0 0 96 66"" fill=""none"" aria-hidden=""true"">
        <path d=""M8 58 Q30 34 64 16"" stroke=""#56b39d"" stroke-width=""2"" stroke-linecap=""round""/>
        <path d=""M22 44 C14 26 24 14 38 18 C36 32 30 40 22 44Z"" fill=""rgba(116,209,182,.58)""/>
        <path d=""M38 30 C42 12 58 8 68 18 C58 28 48 32 38 30Z"" fill=""rgba(148,224,196,.62)""/>
        <path d=""M34 42 C50 38 62 46 66 56 C52 54 42 48 34 42Z"" fill=""rgba(245,215,110,.55)""/>
      </svg>
      <svg class=""ot8-leaf-br"" viewBox=""0 0 96 66"" fill=""none"" aria-hidden=""true"">
        <path d=""M8 58 Q30 34 64 16"" stroke=""#56b39d"" stroke-width=""2"" stroke-linecap=""round""/>
        <path d=""M22 44 C14 26 24 14 38 18 C36 32 30 40 22 44Z"" fill=""rgba(116,209,182,.58)""/>
        <path d=""M38 30 C42 12 58 8 68 18 C58 28 48 32 38 30Z"" fill=""rgba(148,224,196,.62)""/>
        <path d=""M34 42 C50 38 62 46 66 56 C52 54 42 48 34 42Z"" fill=""rgba(245,215,110,.55)""/>
      </svg>
      <div class=""ot8-kicker""><span>SUMMER AFTERNOON · 夏日午后</span></div>
      <div class=""ot8-title js-otitle""></div>
      <svg class=""ot8-wave"" viewBox=""0 0 172 14"" fill=""none"" aria-hidden=""true"">
        <path d=""M6 7 Q26 1 46 7 T86 7 T126 7 T166 7"" stroke=""#4ecdc4"" stroke-width=""2.2"" stroke-linecap=""round""/>
        <circle cx=""86"" cy=""7"" r=""3.5"" fill=""#facc15""/>
      </svg>
      <div class=""ot8-msg js-omsg""></div>
      <div class=""ot8-foot""><span>已停止接收新点歌 · 播完当前曲目收尾</span><span class=""js-odate""></span></div>
    </div>
    <div class=""ot8-right"">
      <div class=""ot8-card ot8-radio"">
        <div class=""ot8-head""><span>MINT RADIO · 午后FM</span><span>CH 88.6</span></div>
        <div class=""ot8-rstage"">
          <img class=""ot8-radio-bg"" src=""/assets/outro/summer-mint-radio.jpg?v=31"" alt="""" />
          <div class=""ot8-rcov""><img class=""js-ocov"" alt="""" /></div>
          <div class=""ot8-req"" aria-hidden=""true""><i></i><i></i><i></i><i></i></div>
        </div>
        <div class=""ot8-song js-osong"">当前没有播放</div>
        <div class=""ot8-art js-oart""></div>
        <div class=""ot8-lyr js-ol1""></div>
        <div class=""ot8-bar""><i class=""js-ofill""></i></div>
        <div class=""ot8-times""><span class=""js-opos"">0:00</span><span class=""js-odur"">0:00</span></div>
      </div>
      <div class=""ot8-card ot8-queue"">
        <div class=""ot8-head""><span>待播清单 · QUEUE</span><span class=""js-oqcnt"">0</span></div>
        <div class=""ot8-qlist"" id=""o8QList""></div>
      </div>
    </div>
  </div>
  <!-- 样式 9：治愈猫咖 · 喵呜茶话会（日系绘本暖光背景 + 6 品种水彩立绘轮动） -->
  <div class=""o-theme"" data-ot=""9"">
    <div class=""ot9-default-bg"" aria-hidden=""true""></div>
    <div class=""ot9-scrim""></div>
    <div class=""ot9-cats"" aria-hidden=""true"">
      <div class=""ot9-spot s1"" id=""o9Spot1""></div>
      <div class=""ot9-spot s2"" id=""o9Spot2""></div>
    </div>
    <div class=""ot9-cork"">
      <div class=""ot9-chead""><span>🐾 猫爪便签 · 弹幕留念</span><span class=""js-odmcnt"">0</span></div>
      <div class=""ot9-dm-list"" id=""o9Dm""></div>
    </div>
    <div class=""ot9-chalk"">
      <div class=""ot9-spot s0"" id=""o9Spot0"" aria-hidden=""true""></div>
      <div class=""ot9-kicker""><span>☕ NEKO CAFE · 喵呜打烊小黑板</span></div>
      <div class=""ot9-title js-otitle""></div>
      <div class=""ot9-paw-rule"">✦ · ♥ · ✦</div>
      <div class=""ot9-msg js-omsg""></div>
      <div class=""ot9-foot""><span>已停止接收新点歌 · 剩余歌曲播完关灯</span><span class=""js-odate""></span></div>
    </div>
    <div class=""ot9-right"">
      <div class=""ot9-player"">
        <div class=""ot9-spot s3"" id=""o9Spot3"" aria-hidden=""true""></div>
        <span class=""ot9-ear-l"" aria-hidden=""true""></span>
        <span class=""ot9-ear-r"" aria-hidden=""true""></span>
        <div class=""ot9-ptag""><span>🐾 吧台猫耳唱机</span><span>PURR FM</span></div>
        <div class=""ot9-tt"">
          <div class=""ot9-disc""><div class=""ot9-dcov""><img class=""js-ocov"" alt="""" /></div></div>
          <div class=""ot9-arm"" aria-hidden=""true""></div>
        </div>
        <div class=""ot9-song js-osong"">当前没有播放</div>
        <div class=""ot9-art js-oart""></div>
        <div class=""ot9-lyr js-ol1""></div>
        <div class=""ot9-bar""><i class=""js-ofill""></i></div>
        <div class=""ot9-times""><span class=""js-opos"">0:00</span><span class=""js-odur"">0:00</span></div>
      </div>
      <div class=""ot9-queue"">
        <div class=""ot9-chead""><span>✦ 打烊歌单 · QUEUE</span><span class=""js-oqcnt"">0</span></div>
        <div class=""ot9-qlist"" id=""o9QList""></div>
      </div>
    </div>
    <div class=""ot9-stage"" id=""o9Stage"" aria-hidden=""true""></div>
  </div>
</div>
<div id=""wrap"">
  <div class=""card"" id=""card"">
    <div class=""accent""></div>
    <div class=""row1"">
      <span class=""dot""></span><span class=""tag"" id=""tag"">正在播放</span>
      <span class=""time"" id=""time""></span>
    </div>
    <div class=""title"" id=""title""></div>
    <div class=""artist"" id=""artist""></div>
    <div class=""req"" id=""req""></div>
    <div class=""divider"" id=""divider""></div>
    <div class=""nav""><span class=""k"">上一首</span><span class=""v"" id=""prev"">—</span></div>
    <div class=""nav next"" id=""nextRow""><span class=""k"">下一首</span><span class=""v"" id=""next"">—</span></div>
    <div class=""bar"" id=""bar"" style=""display:none""><i id=""fill""></i></div>
  </div>
  <div class=""prev"" id=""prevCard"">
    <div class=""tag2"">播放完毕</div>
    <div class=""t2"" id=""prevTitle""></div>
    <div class=""a2"" id=""prevArtist""></div>
  </div>
  <div id=""toast""></div>
</div>
<div id=""ow"">
  <div class=""ow-stage"" id=""owStage"">
    <div class=""ow-hud"">
      <div class=""ow-circle""><div class=""ow-halo"" id=""owHalo""></div><div class=""ow-deco"" id=""owDeco""></div><div class=""ow-pet"" id=""owPet""><div class=""ow-pet-inner"" id=""owPetInner""><img class=""ow-pet-tail"" id=""owPetTail"" alt="""" /><img class=""ow-pet-img"" id=""owPetImg"" alt="""" /></div></div><div class=""ow-fx"" id=""owFx""></div></div>
    </div>
    <div class=""ow-card ow-left"" id=""owLeft"">
      <div class=""ow-tag"" id=""owTag""></div>
      <div class=""ow-title"" id=""owTitle""></div>
      <div class=""ow-artist"" id=""owArtist""></div>
      <div class=""ow-meta"" id=""owMeta""></div>
      <div class=""ow-bar""><div class=""ow-fill"" id=""owFill""></div></div>
      <div class=""ow-time""><span id=""owPos"">0:00</span><span id=""owDur"">0:00</span></div>
    </div>
    <div class=""ow-card ow-right"" id=""owRight"">
      <div id=""owLyricWrap"">
        <div class=""ow-tag"" id=""owLyricTag"">当前歌词</div>
        <div class=""ow-lyric"" id=""owLyric1""></div>
        <div class=""ow-lyric next"" id=""owLyric2""></div>
        <div class=""ow-meta"" id=""owNext""></div>
      </div>
      <div class=""ow-fallback hidden"" id=""owFallback"">
        <div class=""ow-tag"" id=""owFallbackTag"">上一首</div>
        <div class=""ow-fb-title"" id=""owPrevTitle""></div>
        <div class=""ow-fb-artist"" id=""owPrevArtist""></div>
      </div>
    </div>
    <div class=""ow-toast"" id=""owToast""></div>
  </div>
</div>
<div id=""lyricsGlobal"" class=""hidden"">
  <div class=""gl-lyric"" id=""glLyric1""></div>
  <div class=""gl-lyric next"" id=""glLyric2""></div>
</div>
<div id=""owQueue"" class=""hidden"">
  <div class=""q-title"" id=""owQueueTitle"">点歌队列</div>
  <div id=""owQueueRows""></div>
</div>
<div id=""scBanner"" class=""sc-banner""></div>
<div id=""overlayToast""></div>
<div id=""vinyl"">
  <div class=""vcard"" id=""vCard"">
    <div class=""vdisc""><div class=""vlabel""></div><div class=""vhole""></div></div>
    <div class=""vtext"">
      <div class=""vtitle"" id=""vTitle""></div>
      <div class=""vartist"" id=""vArtist""></div>
      <div class=""vreq"" id=""vReq""></div>
      <div class=""veq""><i></i><i></i><i></i><i></i></div>
      <div class=""vbar""><div class=""vfill"" id=""vFill""></div></div>
      <div class=""vtimes""><span id=""vPos"">0:00</span><span id=""vDur"">0:00</span></div>
      <div class=""vnext"" id=""vNext""></div>
    </div>
  </div>
  <div class=""vpeek"" id=""vPeek"">
    <div class=""vdisc""><div class=""vlabel""></div><div class=""vhole""></div></div>
    <div class=""vsleeve""><img id=""vCover"" alt="""" /></div>
    <div class=""vpanel"" id=""vPanel"">
      <div class=""vtitle"" id=""vpTitle""></div>
      <div class=""vartist"" id=""vpArtist""></div>
      <div class=""vreq"" id=""vpReq""></div>
      <div class=""vbar""><div class=""vfill"" id=""vpFill""></div></div>
      <div class=""vtimes""><span id=""vpPos"">0:00</span><span id=""vpDur"">0:00</span></div>
      <div class=""vnext"" id=""vpNext""></div>
    </div>
  </div>
</div>
<div id=""extStyle"">
  <div class=""ext-card ext-lg"" id=""ext5"">
    <div class=""ext-lg-bg"" aria-hidden=""true""><img id=""e5Bg"" alt="""" /></div>
    <div class=""ext-lg-glow""></div>
    <div class=""ext-lg-lens"" aria-hidden=""true""></div>
    <div class=""ext-lg-top"">
      <div class=""ext-lg-cov""><img id=""e5Cov"" alt="""" /></div>
      <div class=""ext-lg-meta"">
        <div class=""ext-lg-tag"" id=""e5Tag""></div>
        <div class=""ext-lg-title"" id=""e5Title""></div>
        <div class=""ext-lg-artist"" id=""e5Artist""></div>
      </div>
    </div>
    <div class=""ext-lg-lyr"">
      <div class=""ext-lg-l1"" id=""e5L1""></div>
      <div class=""ext-lg-l2"" id=""e5L2""></div>
    </div>
    <div class=""ext-lg-bar""><i id=""e5Fill""></i></div>
    <div class=""ext-lg-times""><span id=""e5Pos"">0:00</span><span id=""e5Dur"">0:00</span></div>
  </div>
  <div class=""ext-card ext-di"" id=""ext6"">
    <div class=""ext-di-cov""><img id=""e6Cov"" alt="""" /></div>
    <div class=""ext-di-mid"">
      <div class=""ext-di-title"" id=""e6Title""></div>
      <div class=""ext-di-sub"" id=""e6Sub""></div>
    </div>
    <div class=""ext-di-eq"">
      <span class=""ext-anim ext-eq-bar"" style=""background:#38bdf8;animation-delay:0s""></span>
      <span class=""ext-anim ext-eq-bar"" style=""background:#818cf8;animation-delay:-.3s""></span>
      <span class=""ext-anim ext-eq-bar"" style=""background:#a78bfa;animation-delay:-.55s""></span>
      <span class=""ext-anim ext-eq-bar"" style=""background:#f472b6;animation-delay:-.18s""></span>
      <span class=""ext-anim ext-eq-bar"" style=""background:#fb7185;animation-delay:-.42s""></span>
    </div>
    <div class=""ext-di-prog""><i id=""e6Fill""></i></div>
  </div>
  <div class=""ext-card ext-cine"" id=""ext7"">
    <div class=""ext-cine-pill""><span class=""ext-cine-dot ext-anim""></span><span id=""e7Meta""></span></div>
    <div class=""ext-cine-l1"" id=""e7L1""></div>
    <div class=""ext-cine-l2"" id=""e7L2""></div>
    <div class=""ext-cine-foot""><span id=""e7Pos"">0:00</span><div class=""ext-cine-bar""><i id=""e7Fill""></i></div><span id=""e7Dur"">0:00</span></div>
  </div>
  <div class=""ext-card ext-ed"" id=""ext8"">
    <div class=""ext-ed-rail""><span class=""ext-ed-dot""></span><span class=""ext-ed-line""></span><span class=""ext-ed-no"" id=""e8No"">NO.01</span></div>
    <div class=""ext-ed-body"">
      <div class=""ext-ed-eye"" id=""e8Eye""></div>
      <div class=""ext-ed-l1"" id=""e8L1""></div>
      <div class=""ext-ed-l2"" id=""e8L2""></div>
      <div class=""ext-ed-bar""><i id=""e8Fill""></i></div>
      <div class=""ext-ed-foot""><span id=""e8Track""></span><span id=""e8Time""></span></div>
    </div>
  </div>
  <div class=""ext-card ext-karaoke"" id=""ext9"">
    <div class=""ext-k-top"">
      <div class=""ext-k-cov""><img id=""e9Cov"" alt="""" /></div>
      <div class=""ext-k-info"">
        <div class=""ext-k-title"" id=""e9Title""></div>
        <div class=""ext-k-meta"" id=""e9Meta""></div>
      </div>
    </div>
    <div class=""ext-k-l1"" id=""e9L1""></div>
    <div class=""ext-k-l2"" id=""e9L2""></div>
    <div class=""ext-k-bar""><i id=""e9Fill""></i></div>
  </div>
  <div class=""ext-card ext-led"" id=""ext10"">
    <div class=""ext-led-top""><span><span class=""ext-led-dot ext-anim""></span><span id=""e10St"">ON AIR · 16-BIT</span></span><span id=""e10Time""></span></div>
    <div class=""ext-led-mid"">
      <div class=""ext-led-eq"">
        <span class=""ext-anim"" style=""animation-delay:0s""></span>
        <span class=""ext-anim"" style=""animation-delay:-.3s""></span>
        <span class=""ext-anim"" style=""animation-delay:-.55s""></span>
        <span class=""ext-anim"" style=""animation-delay:-.18s""></span>
      </div>
      <div class=""ext-led-info"">
        <div class=""ext-led-title"" id=""e10Title""></div>
        <div class=""ext-led-sub"" id=""e10Sub""></div>
      </div>
    </div>
    <div class=""ext-led-lyr"" id=""e10Lyr""></div>
    <div class=""ext-led-dots"" id=""e10Dots""></div>
  </div>
  <div class=""ext-card ext-gb"" id=""ext11"">
    <div class=""ext-gb-hdr""><span><span class=""ext-gb-batt ext-anim""></span>BATTERY</span><span>DOT MATRIX</span></div>
    <div class=""ext-gb-lcd"">
      <div class=""ext-gb-top""><span id=""e11Stage"">♪ STAGE 01</span><span id=""e11Pos"">0:00</span></div>
      <div class=""ext-gb-title"" id=""e11Title""></div>
      <div class=""ext-gb-artist"" id=""e11Artist""></div>
      <div class=""ext-gb-lyr"" id=""e11Lyr""></div>
      <div class=""ext-gb-bar"" id=""e11Bar""></div>
      <div class=""ext-gb-foot""><span id=""e11Req"">REQ:--</span><span id=""e11Q"">Q:00</span></div>
    </div>
  </div>
  <div class=""ext-card ext-vfd"" id=""ext12"">
    <div class=""ext-vfd-scr"">
      <div class=""ext-vfd-top""><span><span class=""ext-vfd-badge"">HI-FI</span>STEREO</span><span id=""e12Time""></span></div>
      <div class=""ext-vfd-mid"">
        <div class=""ext-vfd-info"">
          <div class=""ext-vfd-title"" id=""e12Title""></div>
          <div class=""ext-vfd-artist"" id=""e12Artist""></div>
          <div class=""ext-vfd-lyr"" id=""e12Lyr""></div>
        </div>
        <div class=""ext-vfd-eq"">
          <span class=""ext-vfd-bar ext-anim ext-eq-bar"" style=""animation-delay:0s""></span>
          <span class=""ext-vfd-bar ext-anim ext-eq-bar"" style=""animation-delay:-.28s""></span>
          <span class=""ext-vfd-bar ext-anim ext-eq-bar"" style=""animation-delay:-.52s""></span>
          <span class=""ext-vfd-bar ext-anim ext-eq-bar"" style=""animation-delay:-.14s""></span>
          <span class=""ext-vfd-bar ext-anim ext-eq-bar"" style=""animation-delay:-.42s""></span>
          <span class=""ext-vfd-bar ext-anim ext-eq-bar"" style=""animation-delay:-.66s""></span>
        </div>
      </div>
      <div class=""ext-vfd-prog""><i id=""e12Fill""></i></div>
      <div class=""ext-vfd-foot""><span>CH: MUSIC</span><span id=""e12Meta""></span></div>
    </div>
  </div>
</div>
<script>
// 从旧版页面升级时，旧页面的 reload 会丢掉原 query；这里从 referrer 补回 ow/align/pet/sc 等参数
(function(){
  try{
    if(location.search.indexOf('pv=')>=0 && document.referrer){
      var ref=new URL(document.referrer);
      if(ref && ref.search){
        var q=new URLSearchParams(location.search), changed=false;
        var keys=['ow','align','pet','sc','preview','debug','vinylDir','syncPos'];
        for(var i=0;i<keys.length;i++){
          var k=keys[i];
          if(!q.has(k) && ref.searchParams.has(k)){ q.set(k, ref.searchParams.get(k)); changed=true; }
        }
        if(changed){ location.replace(location.pathname+'?'+q.toString()); return; }
      }
    }
  }catch(e){}
})();
(function(){
  var wrap=document.getElementById('wrap');
  var ow=document.getElementById('ow');
  var vinyl=document.getElementById('vinyl');
  var extStyle=document.getElementById('extStyle');
  function extSetCover(imgId, nonce, onState){
    var im=document.getElementById(imgId);
    if(!im) return;
    var nStr=String(nonce||0);
    if(!nonce){
      im.setAttribute('data-cnonce', '0');
      im.classList.remove('ok');
      im.removeAttribute('src');
      if(onState) onState(false);
      return;
    }
    var want='/cover?n='+encodeURIComponent(String(nonce));
    if(im.getAttribute('src')!==want || im.getAttribute('data-cnonce')!==nStr){
      im.setAttribute('data-cnonce', nStr);
      im.onload=function(){ if(im.getAttribute('data-cnonce')!==nStr) return; im.classList.add('ok'); if(onState) onState(true); };
      im.onerror=function(){ if(im.getAttribute('data-cnonce')!==nStr) return; im.classList.remove('ok'); if(onState) onState(false); };
      im.src=want;
    } else if(im.complete && im.naturalWidth>0 && !im.classList.contains('ok')){
      im.classList.add('ok');
      if(onState) onState(true);
    }
  }
  function extFindLyrics(st){
    var lines=(st&&st.lines)||[];
    var pos=Number(st&&st.position)||0;
    if(!lines.length) return {l1:'',l2:'',fill:0};
    if(!st.hasTimeline && !st.timelineEstimated) return {l1:lines[0].text||'',l2:lines.length>1?(lines[1].text||''):'',fill:0};
    if(pos<(lines[0].t||0)) return {l1:'',l2:lines[0].text||'',fill:0};
    var idx=0;
    for(var i=0;i<lines.length;i++){
      if(lines[i].t<=pos+0.15) idx=i;
      else if(lines[i].t>pos) break;
    }
    var next=idx+1;
    while(next<lines.length && lines[next].t===lines[idx].t) next++;
    var start=Number(lines[idx].t)||0;
    var end=next<lines.length?(Number(lines[next].t)||start+6):start+6;
    if(!(end>start)) end=start+6;
    var fill=Math.max(0,Math.min(100,((pos-start)/(end-start))*100));
    return {l1:lines[idx].text||'',l2:next<lines.length?(lines[next].text||''):'',fill:fill};
  }
  function extFillSegs(hostId, count, pct){
    var host=document.getElementById(hostId);
    if(!host) return;
    if(host.children.length!==count){
      host.textContent='';
      for(var i=0;i<count;i++) host.appendChild(document.createElement('i'));
    }
    var on=Math.round((Math.max(0,Math.min(100,pct))/100)*count);
    for(var j=0;j<host.children.length;j++) host.children[j].className=j<on?'on':'';
  }
  function applyExtended(st){
    if(!extStyle) return;
    if(!st || !st.show){ extStyle.className=''; return; }
    var s=st.style;
    extStyle.className='on'+(st.playing?'':' is-paused');
    for(var k=5;k<=12;k++){
      var cardEl=document.getElementById('ext'+k);
      if(cardEl) cardEl.classList.toggle('on', k===s);
    }
    var lyr=(st && st.lyricsEnabled!==false)?extFindLyrics(st):{l1:'',l2:'',fill:0};
    var title=st.title||'当前没有播放';
    var artist=st.artist||'';
    var req=st.requester||'';
    var pct=(st.hasTimeline&&st.duration>0)?Math.max(0,Math.min(100,st.position/st.duration*100)):0;
    var timeStr=st.hasTimeline?(fmt(st.position)+' / '+fmt(st.duration)):'';
    var cNonce=Number(st.coverNonce)||0;
    var setT=function(id,val){ var e=document.getElementById(id); if(e) e.textContent=val; };
    var setW=function(id,val){ var e=document.getElementById(id); if(e) e.style.width=val.toFixed(1)+'%'; };
    if(s===5){
      extSetCover('e5Cov', cNonce);
      extSetCover('e5Bg', cNonce, function(ok){
        var c5=document.getElementById('ext5');
        if(c5) c5.classList.toggle('has-cov-bg', !!ok);
      });
      setT('e5Tag', req?('点歌 · '+req):(st.playing?'正在播放':'已暂停'));
      setT('e5Title', title); setT('e5Artist', artist);
      setT('e5L1', lyr.l1||(st.playing?'♪ 正在播放…':'已暂停'));
      setT('e5L2', lyr.l2); setW('e5Fill', pct);
      setT('e5Pos', st.hasTimeline?fmt(st.position):'');
      setT('e5Dur', st.hasTimeline?fmt(st.duration):'');
    } else if(s===6){
      extSetCover('e6Cov', cNonce);
      setT('e6Title', title);
      setT('e6Sub', lyr.l1||(req?('点歌：'+req):artist));
      setW('e6Fill', pct);
    } else if(s===7){
      setT('e7Meta', title+(artist?' · '+artist:'')+(req?' · 点歌：'+req:''));
      setT('e7L1', lyr.l1||title); setT('e7L2', lyr.l2||artist);
      setT('e7Pos', st.hasTimeline?fmt(st.position):'');
      setT('e7Dur', st.hasTimeline?fmt(st.duration):'');
      setW('e7Fill', pct);
    } else if(s===8){
      var pc=Math.max(1, Number(st.playedCount)||1);
      setT('e8No', 'NO.'+(pc<10?'0':'')+pc);
      setT('e8Eye', (st.playing?'PLAYING':'PAUSED')+(req?' · 点歌 / '+req:''));
      setT('e8L1', lyr.l1||title); setT('e8L2', lyr.l2||artist);
      setT('e8Track', title+(artist?' — '+artist:''));
      setT('e8Time', timeStr); setW('e8Fill', pct);
    } else if(s===9){
      extSetCover('e9Cov', cNonce);
      setT('e9Title', title+(artist?' · '+artist:''));
      var mTail=timeStr||(st.playing?'正在播放':'已暂停'); setT('e9Meta', (req?('点歌：'+req+' · '):'')+mTail);
      var k1=document.getElementById('e9L1');
      if(k1){ k1.textContent=lyr.l1||title; k1.style.setProperty('--k-fill', lyr.fill.toFixed(1)+'%'); }
      setT('e9L2', lyr.l2); setW('e9Fill', pct);
    } else if(s===10){
      setT('e10St', st.playing?'ON AIR · 16-BIT':'PAUSED · 16-BIT');
      setT('e10Time', timeStr); setT('e10Title', title);
      setT('e10Sub', artist+(req?' · REQ:'+req:''));
      setT('e10Lyr', '> '+(lyr.l1||(st.playing?'NOW PLAYING':'PAUSED')));
      extFillSegs('e10Dots', 16, pct);
    } else if(s===11){
      var stg=Math.max(1, Number(st.playedCount)||1);
      setT('e11Stage', '♪ STAGE '+(stg<10?'0':'')+stg);
      setT('e11Pos', st.hasTimeline?fmt(st.position):'--:--');
      setT('e11Title', title); setT('e11Artist', artist);
      setT('e11Lyr', '» '+(lyr.l1||(st.playing?'PLAYING':'PAUSED')));
      extFillSegs('e11Bar', 14, pct);
      setT('e11Req', 'REQ:'+(req||'--'));
      var qc=Number(st.queueCount)||0;
      setT('e11Q', 'Q:'+(qc<10?'0':'')+qc);
    } else if(s===12){
      setT('e12Time', timeStr); setT('e12Title', title); setT('e12Artist', artist);
      setT('e12Lyr', '> '+(lyr.l1||(st.playing?'PLAYING':'PAUSED')));
      setW('e12Fill', pct);
      var q12=Number(st.queueCount)||0;
      setT('e12Meta', (req?('REQ:'+req+' · '):'')+'Q:'+(q12<10?'0':'')+q12);
    }
  }
  var vCard=document.getElementById('vCard');
  var vPanel=document.getElementById('vPanel');
  var vCover=document.getElementById('vCover');
  var vLastCoverNonce=0;
  var vCoverOk=false;
  if(vCover){
    vCover.onload=function(){ vCoverOk=true; if(vinyl && vinyl.classList.contains('on')) vinyl.classList.add('has-cover'); if(lastHudSyncState) applyHudSyncPosition(lastHudSyncState); };
    vCover.onerror=function(){ vCoverOk=false; if(vinyl) vinyl.classList.remove('has-cover'); if(lastHudSyncState) applyHudSyncPosition(lastHudSyncState); };
  }
  var vTitle=document.getElementById('vTitle');
  var vArtist=document.getElementById('vArtist');
  var vReq=document.getElementById('vReq');
  var vFill=document.getElementById('vFill');
  var vPos=document.getElementById('vPos');
  var vDur=document.getElementById('vDur');
  var vNext=document.getElementById('vNext');
  var vpTitle=document.getElementById('vpTitle');
  var vpArtist=document.getElementById('vpArtist');
  var vpReq=document.getElementById('vpReq');
  var vpFill=document.getElementById('vpFill');
  var vpPos=document.getElementById('vpPos');
  var vpDur=document.getElementById('vpDur');
  var vpNext=document.getElementById('vpNext');
  var scBanner=document.getElementById('scBanner');
  var scLastId=0;
  var scLastSig='';

  // 大画布位置同步：显式开启（托盘开关或 ?syncPos=1），样式 3/下播/未显示永不启用
  function clamp01(v){
    var n = Number(v);
    if(!isFinite(n)) return 0.5;
    if(n < 0) return 0;
    if(n > 1) return 1;
    return n;
  }
  function shouldSyncHudPos(st){
    if(!st || st.style === 3 || st.style < 0 || st.style > 12 || st.outroMode || !st.show) return false;
    var sp = '';
    try { sp = new URLSearchParams(location.search).get('syncPos') || ''; } catch(e) {}
    if(sp === '0') return false;
    var iw = window.innerWidth || 0, ih = window.innerHeight || 0;
    if(sp === '1') return iw >= 640 && ih >= 360;
    if(!st.hudPosSync) return false;
    return iw >= 1024 && ih >= 600 && iw > ih;
  }

  // 纯函数同步布局求解器：与 HudStyleInfo.ComputeHudSyncLayout 逐行同构（C#/JS 差分 fuzz 校验一致）
  function computeHudSyncLayout(inp){
    var pad=20, gap=12, qMargin=24;
    function clampU(v){ var n=Number(v); if(!isFinite(n)) return 0.5; return n<0?0:(n>1?1:n); }
    function posSize(v, fb){ var n=Number(v); if(!isFinite(n) || n<=0) return fb; return n; }
    function nonNeg(v){ var n=Number(v); if(!isFinite(n) || n<0) return 0; return n; }
    function iRound(v){ if(v>1000000) return 1000000; if(v<-1000000) return -1000000; return Math.floor(v+0.5); }
    function addCand(arr, count, val, minV, maxV){
      if(count>=arr.length) return count;
      if(val<minV) val=minV; if(val>maxV) val=maxV;
      val=Math.floor(val+0.5);
      if(val<minV) val=minV; if(val>maxV) val=maxV;
      for(var i=0;i<count;i++){ if(Math.abs(arr[i]-val)<0.01) return count; }
      arr[count]=val; return count+1;
    }
    function ovArea(al,at,aw,ah,bl,bt,bw,bh){
      var ox=Math.min(al+aw,bl+bw)-Math.max(al,bl), oy=Math.min(at+ah,bt+bh)-Math.max(at,bt);
      return (ox>0 && oy>0) ? ox*oy : 0;
    }
    function ovInf(al,at,aw,ah,bl,bt,bw,bh,inf){
      return ovArea(al,at,aw,ah,bl-inf,bt-inf,bw+2*inf,bh+2*inf);
    }

    var vw=posSize(inp.vw,1920), vh=posSize(inp.vh,1080);
    var rx=clampU(inp.rx), ry=clampU(inp.ry);
    var cardW=posSize(inp.cardW,380), cardH=posSize(inp.cardH,170);
    var cardOffsetX=nonNeg(inp.cardOffsetX), cardOffsetY=nonNeg(inp.cardOffsetY), stackExtraBottom=nonNeg(inp.stackExtraBottom);
    var stackTotalH=cardH+stackExtraBottom, stackObsW=cardW+2*cardOffsetX;
    var effLyrW=Math.max(1,Math.min(posSize(inp.lyrW,480),Math.max(40,vw-2*pad)));
    var lyrH=posSize(inp.lyrH,64);
    var scActive=!!inp.scActive, scW=posSize(inp.scW,400), scH=posSize(inp.scH,100), scForce=inp.scForce||'';
    var lyricsVisible=!!inp.lyricsVisible;
    var queueVisible=!!inp.queueVisible, qW=posSize(inp.queueW,368), qH=posSize(inp.queueH,160), queuePreferred=inp.queuePreferred||'tr';
    var toastVisible=!!inp.toastVisible, toastW=posSize(inp.toastW,360), toastH=posSize(inp.toastH,32);

    var maxContL=Math.max(pad,vw-pad-stackObsW);
    var maxContT=Math.max(pad,vh-pad-(cardOffsetY+stackTotalH));
    var desiredContL=pad+rx*Math.max(0,vw-stackObsW-2*pad);
    var desiredContT=(pad+ry*Math.max(0,vh-cardH-2*pad))-cardOffsetY;

    var onlyTop=scActive && scForce==='top', onlyBottom=!scActive || (scActive && scForce==='bottom');
    var scOptCount=(onlyTop || onlyBottom)?1:2;
    var prefQ=(queuePreferred==='tl'||queuePreferred==='tr'||queuePreferred==='bl'||queuePreferred==='br')?queuePreferred:'tr';
    var qOrder=[prefQ,'tr','bl','tl','br'];

    var haveBest=false, bestScore=Infinity;
    var bestContL=0, bestContT=0, bestLX=0, bestLY=0, bestShowLyr=false, bestScTop=false;
    var bestQCorner=prefQ, bestQL=qMargin, bestQT=qMargin;
    var xs=[0,0,0,0,0,0], ys=[0,0,0,0,0], lysX=[0,0,0];

    for(var si=0;si<scOptCount;si++){
      var isTop=onlyTop?true:(onlyBottom?false:(si===1));
      var scL=(vw-scW)/2, scT=isTop?20:(vh-16-scH);

      for(var qj=0;qj<qOrder.length;qj++){
        if(!queueVisible && qj>0) break;
        var qc=qOrder[qj], dup=false;
        for(var t=0;t<qj;t++){ if(qOrder[t]===qc){ dup=true; break; } }
        if(dup) continue;

        var qL=0, qT=0;
        if(queueVisible){
          qL=(qc==='tl'||qc==='bl')?qMargin:(vw-qMargin-qW);
          qT=(qc==='tl'||qc==='tr')?qMargin:(vh-qMargin-qH);
        }

        var nx=0, ny=0;
        nx=addCand(xs,nx,desiredContL,pad,maxContL);
        nx=addCand(xs,nx,pad,pad,maxContL);
        nx=addCand(xs,nx,maxContL,pad,maxContL);
        nx=addCand(xs,nx,(vw-stackObsW)/2,pad,maxContL);
        if(queueVisible){
          nx=addCand(xs,nx,qL-stackObsW-8,pad,maxContL);
          nx=addCand(xs,nx,qL+qW+8,pad,maxContL);
        }

        ny=addCand(ys,ny,desiredContT,pad,maxContT);
        ny=addCand(ys,ny,pad,pad,maxContT);
        ny=addCand(ys,ny,maxContT,pad,maxContT);
        if(queueVisible){
          ny=addCand(ys,ny,qT-8-cardOffsetY-stackTotalH,pad,maxContT);
          ny=addCand(ys,ny,qT+qH+8-cardOffsetY,pad,maxContT);
        }

        for(var xi=0;xi<nx;xi++) for(var yi=0;yi<ny;yi++){
          var contL=xs[xi], contT=ys[yi];
          var stackL=contL, stackT=contT+cardOffsetY, stackW=stackObsW, stackH=stackTotalH;
          var stackBottom=stackT+stackTotalH, cardLeft=contL+cardOffsetX;

          var stackOv=0;
          if(scActive) stackOv+=ovArea(stackL,stackT,stackW,stackH,scL,scT,scW,scH);
          if(queueVisible) stackOv+=ovArea(stackL,stackT,stackW,stackH,qL,qT,qW,qH);
          if(queueVisible && scActive) stackOv+=ovArea(qL,qT,qW,qH,scL,scT,scW,scH);

          var bestLyrOv=Infinity, bestLocalLX=stackL, bestLocalLY=stackBottom+gap;
          if(lyricsVisible){
            var lnx=0, lyrMinL=pad, lyrMaxL=Math.max(pad,vw-pad-effLyrW);
            lnx=addCand(lysX,lnx,cardLeft+cardW/2-effLyrW/2,lyrMinL,lyrMaxL);
            if(queueVisible){
              lnx=addCand(lysX,lnx,qL+qW+8,lyrMinL,lyrMaxL);
              lnx=addCand(lysX,lnx,qL-effLyrW-8,lyrMinL,lyrMaxL);
            }

            for(var li=0;li<2;li++){
              var rawLY=li===0?(stackBottom+gap):(stackT-gap-lyrH);
              for(var lx=0;lx<lnx;lx++){
                var candLY=rawLY, minLY=8, maxLY=Math.max(minLY,vh-8-lyrH);
                if(candLY<minLY) candLY=minLY; if(candLY>maxLY) candLY=maxLY;
                candLY=Math.floor(candLY+0.5);
                var lyLeft=lysX[lx];
                var lyOv=ovArea(lyLeft,candLY,effLyrW,lyrH,stackL,stackT,stackW,stackH);
                if(scActive) lyOv+=ovArea(lyLeft,candLY,effLyrW,lyrH,scL,scT,scW,scH);
                if(queueVisible) lyOv+=ovArea(lyLeft,candLY,effLyrW,lyrH,qL,qT,qW,qH);
                if(lyOv<bestLyrOv){ bestLyrOv=lyOv; bestLocalLX=lyLeft; bestLocalLY=candLY; }
              }
            }
          }

          var shift=Math.abs(contL-desiredContL)+Math.abs(contT-desiredContT)+(isTop?0.5:0);
          var hidePenalty=lyricsVisible?100000:0;
          var scoreHide=stackOv*1000000+hidePenalty+shift;
          var scoreShow=lyricsVisible?((stackOv+bestLyrOv)*1000000+shift):Infinity;
          var useShow=lyricsVisible && scoreShow<=scoreHide;
          var candScore=useShow?scoreShow:scoreHide;

          if(!haveBest || candScore<bestScore){
            haveBest=true; bestScore=candScore;
            bestContL=iRound(contL); bestContT=iRound(contT);
            bestShowLyr=useShow; bestLX=iRound(bestLocalLX); bestLY=iRound(bestLocalLY);
            bestScTop=isTop; bestQCorner=qc; bestQL=qL; bestQT=qT;
          }
        }
      }
    }

    var scLeftF=(vw-scW)/2, scTopYF=bestScTop?20:(vh-16-scH);
    var toastLeft=0, toastTop=0;
    if(toastVisible){
      var stackObsL=bestContL, stackObsW2=stackObsW, stackObsT=bestContT+cardOffsetY, stackObsBottom=stackObsT+stackTotalH;
      var refBottom=bestShowLyr?Math.max(stackObsBottom,bestLY+lyrH):stackObsBottom;
      var centerX=bestContL+cardOffsetX+cardW/2, cardCenterY=bestContT+cardOffsetY+cardH/2;
      var maxTLAll=Math.max(8,vw-8-toastW), maxTTAll=Math.max(8,vh-8-toastH);
      var tcL=[], tcT=[], tcN=0;
      function addTC(rawL, rawT){
        if(tcN>=55) return;
        var l=rawL, t=rawT;
        if(l<8) l=8; if(l>maxTLAll) l=maxTLAll;
        if(t<8) t=8; if(t>maxTTAll) t=maxTTAll;
        l=Math.floor(l+0.5); t=Math.floor(t+0.5);
        for(var k=0;k<tcN;k++){ if(Math.abs(tcL[k]-l)<0.01 && Math.abs(tcT[k]-t)<0.01) return; }
        tcL[tcN]=l; tcT[tcN]=t; tcN++;
      }
      addTC(centerX-toastW/2,refBottom+10);
      addTC(centerX-toastW/2,stackObsT-10-toastH);
      addTC((vw-toastW)/2,10);
      addTC((vw-toastW)/2,vh-10-toastH);
      addTC(stackObsL-12-toastW,cardCenterY-toastH/2);
      addTC(stackObsL+stackObsW2+12,cardCenterY-toastH/2);
      for(var gy=0;gy<7;gy++) for(var gx=0;gx<7;gx++) addTC(maxTLAll*gx/6,maxTTAll*gy/6);

      var bestRawOv=Infinity, bestClearOv=Infinity, bestIdx=0;
      for(var ci=0;ci<tcN;ci++){
        var tlD=tcL[ci], ttD=tcT[ci];
        var rawOv=ovArea(tlD,ttD,toastW,toastH,stackObsL,stackObsT,stackObsW2,stackTotalH);
        var clrOv=ovInf(tlD,ttD,toastW,toastH,stackObsL,stackObsT,stackObsW2,stackTotalH,6);
        if(bestShowLyr){
          rawOv+=ovArea(tlD,ttD,toastW,toastH,bestLX,bestLY,effLyrW,lyrH);
          clrOv+=ovInf(tlD,ttD,toastW,toastH,bestLX,bestLY,effLyrW,lyrH,6);
        }
        if(scActive){
          rawOv+=ovArea(tlD,ttD,toastW,toastH,scLeftF,scTopYF,scW,scH);
          clrOv+=ovInf(tlD,ttD,toastW,toastH,scLeftF,scTopYF,scW,scH,6);
        }
        if(queueVisible){
          rawOv+=ovArea(tlD,ttD,toastW,toastH,bestQL,bestQT,qW,qH);
          clrOv+=ovInf(tlD,ttD,toastW,toastH,bestQL,bestQT,qW,qH,6);
        }
        if(rawOv<bestRawOv-0.001 || (Math.abs(rawOv-bestRawOv)<0.001 && (clrOv<bestClearOv-0.001 || (Math.abs(clrOv-bestClearOv)<0.001 && ci<bestIdx)))){
          bestRawOv=rawOv; bestClearOv=clrOv; bestIdx=ci;
        }
      }
      toastLeft=iRound(tcL[bestIdx]); toastTop=iRound(tcT[bestIdx]);
    }

    return {
      ContainerLeft:bestContL,
      ContainerTop:bestContT,
      CardLeft:iRound(bestContL+cardOffsetX),
      CardTop:iRound(bestContT+cardOffsetY),
      LyricsVisible:bestShowLyr,
      LyricsLeft:bestLX,
      LyricsTop:bestLY,
      ScTop:bestScTop,
      QueueVisible:queueVisible,
      QueueCorner:bestQCorner,
      QueueLeft:iRound(bestQL),
      QueueTop:iRound(bestQT),
      ToastLeft:toastLeft,
      ToastTop:toastTop
    };
  }

  var lastHudSyncState = null, lastHudSyncActive = false, lastSyncScTop = false, syncNoanimToken = 0;
  var lastLyrW = 480, lastLyrH = 64;
  var syncQueueOverridden = false, syncToastOverridden = false;

  function setVarIfChanged(ds, key, val){
    if(val){
      if(ds.getPropertyValue(key)!==val) ds.setProperty(key, val);
    } else if(ds.getPropertyValue(key)){
      ds.removeProperty(key);
    }
  }

  function applyHudSyncPosition(st){
    var active = shouldSyncHudPos(st);
    var ds = document.documentElement.style;
    var body = document.body;

    if(!active){
      if(lastHudSyncActive || (body && body.classList.contains('hud-pos-sync'))){
        lastHudSyncActive = false;
        syncNoanimToken++;
        if(body){
          body.classList.remove('hud-pos-noanim');
          body.classList.remove('hud-pos-sync');
        }
        if(lyricsGlobal){ lyricsGlobal.classList.remove('synced-pos'); lyricsGlobal.classList.remove('lyr-suppressed'); lyricsGlobal.style.removeProperty('max-width'); }
        setVarIfChanged(ds, '--hud-left', '');
        setVarIfChanged(ds, '--hud-top', '');
        setVarIfChanged(ds, '--lyr-left', '');
        setVarIfChanged(ds, '--lyr-top', '');

        var prevState = st || lastHudSyncState;
        if(owQueue && syncQueueOverridden){
          syncQueueOverridden = false;
          if(!owQueue.classList.contains('hidden')){
            var prefQ = (prevState && prevState.queueListCorner) || 'tr';
            if(prefQ!=='tl' && prefQ!=='tr' && prefQ!=='bl' && prefQ!=='br') prefQ='tr';
            var qCls = 'q-' + prefQ;
            if(owQueue.className !== qCls) owQueue.className = qCls;
          }
        }
        if(overlayToastEl && syncToastOverridden){
          syncToastOverridden = false;
          overlayToastEl.style.removeProperty('left');
          overlayToastEl.style.removeProperty('top');
          overlayToastEl.style.removeProperty('bottom');
        }

        var refSt = prevState;
        var scOnNow = !!(scBanner && scBanner.classList.contains('on'));
        var posMode = scPlacement(refSt);
        if(body){
          var wantBodyScTop = scOnNow && posMode==='top';
          if(body.classList.contains('sc-top') !== wantBodyScTop) body.classList.toggle('sc-top', wantBodyScTop);
        }
        if(scBanner){
          var wantScCls = 'sc-banner ' + (posMode==='top' ? 'sc-pos-top' : 'sc-pos-bottom') + (scOnNow ? ' on' : '');
          if(scBanner.className !== wantScCls) scBanner.className = wantScCls;
        }
      }
      lastHudSyncState = st || lastHudSyncState;
      return;
    }

    var vw = window.innerWidth || 1920, vh = window.innerHeight || 1080;
    var cardW = 388, cardH = 172, cardOffX = 0, cardOffY = 0, stackExtraBottom = 0;

    if(st.style === 4){
      var vCardEl = (vinyl && vinyl.classList.contains('has-cover')) ? document.getElementById('vPeek') : vCard;
      cardW = (vCardEl && vCardEl.offsetWidth) || (vinyl && vinyl.classList.contains('has-cover') ? 424 : 400);
      cardH = (vCardEl && vCardEl.offsetHeight) || (vinyl && vinyl.classList.contains('has-cover') ? 212 : 200);
    } else if(st.style >= 5 && st.style <= 12){
      var extCardEl = document.getElementById('ext' + st.style);
      cardW = (extCardEl && extCardEl.offsetWidth) || 388;
      cardH = (extCardEl && extCardEl.offsetHeight) || 172;
    } else {
      var mainCard = document.getElementById('card') || wrap;
      cardW = (mainCard && mainCard.offsetWidth) || 376;
      cardH = (mainCard && mainCard.offsetHeight) || 170;
      if(wrap){
        var wcs = window.getComputedStyle ? getComputedStyle(wrap) : null;
        if(wcs){ cardOffX = parseFloat(wcs.paddingLeft) || 0; cardOffY = parseFloat(wcs.paddingTop) || 0; }
        if(mainCard){
          var cr = mainCard.getBoundingClientRect();
          var maxBottom = cr.bottom;
          var prevEl = document.getElementById('prevCard');
          if(prevEl && prevEl.classList.contains('on')){ var pr = prevEl.getBoundingClientRect(); if(pr.bottom > maxBottom) maxBottom = pr.bottom; }
          var innerToast = document.getElementById('toast');
          if(innerToast && innerToast.classList.contains('on')){ var itr = innerToast.getBoundingClientRect(); if(itr.bottom > maxBottom) maxBottom = itr.bottom; }
          stackExtraBottom = Math.max(0, maxBottom - cr.bottom);
        }
      }
    }

    var lyrSuppressedAlready = !!(lyricsGlobal && lyricsGlobal.classList.contains('lyr-suppressed'));
    var lyrInDom = !!(lyricsGlobal && !lyricsGlobal.classList.contains('hidden'));
    var lyrW = lastLyrW, lyrH = lastLyrH;
    if(lyricsGlobal){
      if(lyrInDom){
        if(!lyrSuppressedAlready){
          lyricsGlobal.style.maxWidth = Math.max(40, vw - 40) + 'px';
          lyrW = lyricsGlobal.offsetWidth || lastLyrW;
          lyrH = lyricsGlobal.offsetHeight || lastLyrH;
          lastLyrW = lyrW; lastLyrH = lyrH;
        }
      } else if(lyricsGlobal.style.maxWidth){
        lyricsGlobal.style.removeProperty('max-width');
      }
    }

    var scActiveNow = !!(scBanner && scBanner.classList.contains('on'));
    var scW = scActiveNow ? (scBanner.offsetWidth || 400) : 400;
    var scH = scActiveNow ? (scBanner.offsetHeight || 100) : 100;
    var scForce = '';
    try { scForce = new URLSearchParams(location.search).get('sc') || ''; } catch(e) {}
    if(scForce!=='top' && scForce!=='bottom') scForce='';

    var qVis = !!(owQueue && !owQueue.classList.contains('hidden'));
    var qW = qVis ? (owQueue.offsetWidth || 368) : 368;
    var qH = qVis ? (owQueue.offsetHeight || 160) : 160;

    var tVis = !!(overlayToastEl && overlayToastEl.classList.contains('on'));
    var tW = tVis ? (overlayToastEl.offsetWidth || 360) : 360;
    var tH = tVis ? (overlayToastEl.offsetHeight || 32) : 32;

    var res = computeHudSyncLayout({
      vw:vw, vh:vh, rx:st.hudPosX, ry:st.hudPosY,
      cardW:cardW, cardH:cardH, cardOffsetX:cardOffX, cardOffsetY:cardOffY, stackExtraBottom:stackExtraBottom,
      lyricsVisible:lyrInDom, lyrW:lyrW, lyrH:lyrH,
      scActive:scActiveNow, scW:scW, scH:scH, scForce:scForce,
      queueVisible:qVis, queueW:qW, queueH:qH, queuePreferred:(st.queueListCorner || 'tr'),
      toastVisible:tVis, toastW:tW, toastH:tH
    });

    // 先写变量、后切启用 class；首次激活带单帧 noanim，杜绝从 fallback 20px 滑翔
    setVarIfChanged(ds, '--hud-left', res.ContainerLeft + 'px');
    setVarIfChanged(ds, '--hud-top', res.ContainerTop + 'px');
    setVarIfChanged(ds, '--lyr-left', res.LyricsVisible ? (res.LyricsLeft + 'px') : '');
    setVarIfChanged(ds, '--lyr-top', res.LyricsVisible ? (res.LyricsTop + 'px') : '');

    if(body){
      if(!lastHudSyncActive){
        body.classList.add('hud-pos-noanim');
        body.classList.add('hud-pos-sync');
        var tok = ++syncNoanimToken;
        setTimeout(function(){ if(tok === syncNoanimToken && document.body) document.body.classList.remove('hud-pos-noanim'); }, 60);
      } else if(!body.classList.contains('hud-pos-sync')){
        body.classList.add('hud-pos-sync');
      }
    }
    lastHudSyncActive = true;

    if(lyricsGlobal){
      if(res.LyricsVisible){
        if(lyricsGlobal.classList.contains('lyr-suppressed')) lyricsGlobal.classList.remove('lyr-suppressed');
        if(!lyricsGlobal.classList.contains('synced-pos')) lyricsGlobal.classList.add('synced-pos');
      } else if(lyrInDom){
        if(lyricsGlobal.classList.contains('synced-pos')) lyricsGlobal.classList.remove('synced-pos');
        if(!lyricsGlobal.classList.contains('lyr-suppressed')) lyricsGlobal.classList.add('lyr-suppressed');
      } else {
        if(lyricsGlobal.classList.contains('synced-pos')) lyricsGlobal.classList.remove('synced-pos');
        if(lyricsGlobal.classList.contains('lyr-suppressed')) lyricsGlobal.classList.remove('lyr-suppressed');
      }
    }

    if(owQueue){
      syncQueueOverridden = true;
      if(qVis){
        var wantQCls = 'q-' + res.QueueCorner;
        if(owQueue.className !== wantQCls) owQueue.className = wantQCls;
      }
    }

    lastSyncScTop = res.ScTop;
    if(scBanner){
      var wantScBase = 'sc-banner ' + (res.ScTop ? 'sc-pos-top' : 'sc-pos-bottom');
      var wantScCls2 = scActiveNow ? (wantScBase + ' on') : wantScBase;
      if(scBanner.className !== wantScCls2) scBanner.className = wantScCls2;
    }
    if(body){
      var wantBScTop = scActiveNow && res.ScTop;
      if(body.classList.contains('sc-top') !== wantBScTop) body.classList.toggle('sc-top', wantBScTop);
    }

    if(overlayToastEl){
      var tlStr = res.ToastLeft + 'px', ttStr = res.ToastTop + 'px';
      if(overlayToastEl.style.left !== tlStr) overlayToastEl.style.left = tlStr;
      if(overlayToastEl.style.top !== ttStr) overlayToastEl.style.top = ttStr;
      if(overlayToastEl.style.bottom !== 'auto') overlayToastEl.style.bottom = 'auto';
      syncToastOverridden = true;
    }

    lastHudSyncState = st;
  }

  window.addEventListener('resize', function(){ if(lastHudSyncState) applyHudSyncPosition(lastHudSyncState); });
  document.addEventListener('visibilitychange', function(){
    if(!outroOverlay) return;
    if(document.hidden){ stopCatCafeLoop(); return; }
    if(outroOverlay.classList.contains('on') && outroOverlay.getAttribute('data-ostyle')==='9') startCatCafeLoop();
  });

  function scPlacement(st){
    var pos='';
    try { pos = new URLSearchParams(location.search).get('sc') || ''; } catch(e) {}
    if(pos==='top' || pos==='bottom') return pos;
    if(st && st.style===3) return 'top';
    if(shouldSyncHudPos(st)) return lastSyncScTop ? 'top' : 'bottom';
    return 'bottom';
  }
  // 付费留言：按 start/until 时间窗显示，重叠时后出现的优先；进度条每拍更新
  function updateSuperChat(st){
    if(!scBanner) return;
    var list=(st && st.scEnabled!==false) ? (st.scList||[]) : [];
    var now=Date.now(), cur=null;
    for(var i=0;i<list.length;i++){
      var s=list[i];
      if(s && s.start<=now && now<s.until) cur=s;
    }
    var posMode=scPlacement(st);
    var cls='sc-banner '+(posMode==='top'?'sc-pos-top':'sc-pos-bottom');
    if(document.body){
      if(cur){ document.body.classList.add('has-sc'); document.body.classList.toggle('sc-top', posMode==='top'); }
      else { document.body.classList.remove('has-sc'); document.body.classList.remove('sc-top'); }
    }
    if(!cur){ scBanner.className=cls; scBanner.textContent=''; scLastId=0; scLastSig=''; return; }

    // 同一 SC 在显示期间可能延迟解析出歌名、或置顶/插队层级变化：按动态签名重建，避免旧文案不刷新
    var scSig=cur.id+'|'+(cur.pinned?1:0)+'|'+(cur.priorityTier||0)+'|'+(cur.song||'')+'|'+(cur.color||'');
    if(scSig!==scLastSig){
      scLastSig=scSig;
      scLastId=cur.id;
      scBanner.textContent='';
      var head=document.createElement('div'); head.className='sc-head';
      var price=document.createElement('span'); price.className='sc-price'; price.textContent='¥'+(cur.price||0);
      var user=document.createElement('span'); user.className='sc-user'; user.textContent=cur.user||'';
      var kind=document.createElement('span'); kind.className='sc-kind'; kind.textContent='醒目留言';
      head.appendChild(price); head.appendChild(user); head.appendChild(kind);

      var text=document.createElement('div'); text.className='sc-text'; text.textContent=cur.text||'';
      var song=document.createElement('div'); song.className='sc-song';
      song.textContent=cur.song?((cur.pinned?'📌 已置顶：':(cur.priorityTier>0?'⚡ 已插队：':'已点歌：'))+cur.song):'';
      var bar=document.createElement('div'); bar.className='sc-bar';
      var fill=document.createElement('i'); bar.appendChild(fill);

      scBanner.appendChild(head); scBanner.appendChild(text); scBanner.appendChild(song); scBanner.appendChild(bar);
      var color=/^#[0-9a-f]{6}$/i.test(cur.color||'')?cur.color:'#FFD166';
      scBanner.style.setProperty('--sc-color',color);
    }

    var total=Math.max(1,cur.until-cur.start);
    var left=Math.max(0,cur.until-now);
    var fillEl=scBanner.querySelector('.sc-bar i');
    if(fillEl) fillEl.style.width=(left/total*100).toFixed(1)+'%';
    scBanner.className=cls+' on';
  }

  function resolveVinylDir(st){
    try{
      var q = (new URLSearchParams(location.search).get('vinylDir') || '').toLowerCase();
      if(q==='tl'||q==='tr'||q==='bl'||q==='br') return q;
    }catch(e){}
    var s = (st && st.vinylDir ? String(st.vinylDir) : '').toLowerCase();
    if(s==='tl'||s==='tr'||s==='bl'||s==='br') return s;
    return 'tr';
  }

  // 黑胶卡片：浏览器源样式 4，1:1 像素、440×240
  function applyVinyl(st){
    if(!st.show){ vinyl.className=''; return; }
    var nonce = Number(st.coverNonce) || 0;
    if(nonce <= 0){
      vLastCoverNonce = 0;
      vCoverOk = false;
      if(vCover && vCover.getAttribute('src')) vCover.removeAttribute('src');
    } else if(nonce !== vLastCoverNonce){
      vLastCoverNonce = nonce;
      vCoverOk = false;
      if(vCover) vCover.src = '/cover?n=' + nonce;
    }
    var dir = resolveVinylDir(st);
    vinyl.className = 'on dir-' + dir + (st.playing ? ' playing' : '') + (nonce > 0 && vCoverOk ? ' has-cover' : '');
    document.documentElement.style.setProperty('--accent', st.accent||'#FF3B30');
    var bg = 'rgba(15,17,22,'+(st.opacity!=null?st.opacity:0.96)+')';
    vCard.style.background = bg;
    if(vPanel) vPanel.style.background = bg;
    var title=st.title||'', artist=st.artist||'', req=st.requester?('点歌人：'+st.requester):'';
    var pos=Number(st.position)||0, dur=Number(st.duration)||0;
    var pct=(dur>0?Math.min(100,pos/dur*100):0).toFixed(1)+'%';
    var next=st.nextTitle?('下一首：'+st.nextTitle+(st.queueCount>1?('（队列 '+st.queueCount+'）'):'')):'';
    vTitle.textContent=title; vArtist.textContent=artist; vReq.textContent=req;
    vPos.textContent=fmt(pos); vDur.textContent=fmt(dur); vFill.style.width=pct; vNext.textContent=next;
    if(vpTitle){
      vpTitle.textContent=title; vpArtist.textContent=artist; vpReq.textContent=req;
      vpPos.textContent=fmt(pos); vpDur.textContent=fmt(dur); vpFill.style.width=pct; vpNext.textContent=next;
    }
    if(location.search.indexOf('debug=1')>=0){ setTimeout(function(){ var el=(vinyl.classList.contains('has-cover')?document.getElementById('vPeek'):vCard); var r=el.getBoundingClientRect(); document.title='iw='+innerWidth+' dir='+dir+' cover='+(vCoverOk?1:0)+' card='+Math.round(r.left)+'..'+Math.round(r.right); },0); }
  }
  var card=document.getElementById('card');
  var lastToast=0, toastTimer=null;
var lastGlLyricKey='', lastOwLyricKey='';
  var overlayToastEl=document.getElementById('overlayToast');
  function showOverlayToast(text){
    if(!overlayToastEl) return;
    overlayToastEl.textContent=text;
    overlayToastEl.classList.add('on');
    if(document.body) document.body.classList.add('has-ext-toast');
    if(overlayToastEl._toastTimer) clearTimeout(overlayToastEl._toastTimer);
    overlayToastEl._toastTimer=setTimeout(function(){ overlayToastEl.classList.remove('on'); if(document.body) document.body.classList.remove('has-ext-toast'); },4500);
  }
  function hideOverlayToast(){
    if(overlayToastEl){ overlayToastEl.classList.remove('on'); overlayToastEl.textContent=''; }
    if(document.body) document.body.classList.remove('has-ext-toast');
  }
  function showToast(text, el){
    el = el || document.getElementById('toast');
    el.textContent=text; el.classList.add('on');
    if(el._toastTimer) clearTimeout(el._toastTimer);
    el._toastTimer=setTimeout(function(){ el.classList.remove('on'); },4500);
  }
  function pad(n){return (n<10?'0':'')+n;}
  function fmt(s){s=Math.max(0,s||0);return pad(Math.floor(s/60))+':'+pad(Math.floor(s%60));}

  var owStage=document.getElementById('owStage');
  var owLeft=document.getElementById('owLeft');
  var owRight=document.getElementById('owRight');
  var owTag=document.getElementById('owTag');
  var owTitle=document.getElementById('owTitle');
  var owArtist=document.getElementById('owArtist');
  var owMeta=document.getElementById('owMeta');
  var owFill=document.getElementById('owFill');
  var owPos=document.getElementById('owPos');
  var owDur=document.getElementById('owDur');
  var owQueue=document.getElementById('owQueue');
  var owQueueSig='';
  var owQueueTitle=document.getElementById('owQueueTitle');
  var owQueueRows=document.getElementById('owQueueRows');
  var owLyric1=document.getElementById('owLyric1');
  var owLyric2=document.getElementById('owLyric2');
  var lyricsGlobal=document.getElementById('lyricsGlobal');
  var glLyric1=document.getElementById('glLyric1');
  var glLyric2=document.getElementById('glLyric2');
  var owNext=document.getElementById('owNext');
  var owLyricWrap=document.getElementById('owLyricWrap');
  var owLyricTag=document.getElementById('owLyricTag');
  var owFallback=document.getElementById('owFallback');
  var owFallbackTag=document.getElementById('owFallbackTag');
  var owPrevTitle=document.getElementById('owPrevTitle');
  var owPrevArtist=document.getElementById('owPrevArtist');
  var owPet=document.getElementById('owPet');
  var owPetImg=document.getElementById('owPetImg');
  var owPetTail=document.getElementById('owPetTail');
  var owDeco=document.getElementById('owDeco');
  var owHalo=document.getElementById('owHalo');
  var owFx=document.getElementById('owFx');
  var lastOwPetEvent=0, owBaseDone=false, owGlowTimer=null, owPetRetry=0;
  var owBpm=0, owBeatEpoch=0, owBeatTimer=null;

  // 礼物 / 上舰 / 点歌 / 切歌 / 投票切歌 / 击杀：宠物发光 + 粒子（不改宠物外层 transform，避免破坏对位）
  function owPetReact(kind){
    if(!owPet || owPet.classList.contains('hidden')) return;
    owPet.classList.add('pet-glow');
    if(owGlowTimer) clearTimeout(owGlowTimer);
    owGlowTimer=setTimeout(function(){ owPet.classList.remove('pet-glow'); }, 1400);
    owPet.classList.remove('pet-hop');
    void owPet.offsetWidth;
    owPet.classList.add('pet-hop');
    setTimeout(function(){ owPet.classList.remove('pet-hop'); }, 600);

    var sets={
      up:{symbols:['🎉','✨','💖','👑'],count:12},
      request:{symbols:['🎵','🎶','✨','💫'],count:10},
      skip:{symbols:['⏭️','🎵','✨','💫'],count:10},
      voteskip:{symbols:['📊','⏭️','✨','💫'],count:12},
      kill:{symbols:['⚔️','✨','💫','🔥'],count:10},
      follow:{symbols:['⭐','❤️','✨','💫'],count:10}
    };
    var set=sets[kind] || {symbols:['❤️','💛','✨','💫'],count:8};
    for(var i=0;i<set.count;i++){
      var node=document.createElement('span');
      node.textContent=set.symbols[Math.floor(Math.random()*set.symbols.length)];
      node.style.left=(Math.random()*60-30)+'px';
      node.style.top=(Math.random()*6)+'px';
      node.style.setProperty('--dx',(Math.random()*40-20)+'px');
      node.style.animationDelay=(Math.random()*0.3)+'s';
      node.addEventListener('animationend', function(){ if(this.parentNode) this.parentNode.removeChild(this); });
      owFx.appendChild(node);
    }
  }

  owPetImg.onerror=function(){ owPet.classList.add('hidden'); };

  function owBeatPulse(){
    if(!owPet) return;
    owPet.classList.remove('pet-beat');
    void owPet.offsetWidth;
    owPet.classList.add('pet-beat');
    var halo=document.getElementById('owHalo');
    if(halo){ halo.classList.remove('beat'); void halo.offsetWidth; halo.classList.add('beat'); }
    setTimeout(function(){ owPet.classList.remove('pet-beat'); if(halo) halo.classList.remove('beat'); }, 260);
  }
  function scheduleOwBeat(){
    if(owBeatTimer){ clearTimeout(owBeatTimer); owBeatTimer=null; }
    if(!(owBpm>=55 && owBpm<=190) || !owBeatEpoch) return;
    var period=60000/owBpm;
    var now=Date.now();
    var next=owBeatEpoch + Math.ceil((now-owBeatEpoch+1)/period)*period;
    var delay=Math.max(15,next-now);
    owBeatTimer=setTimeout(function(){ owBeatPulse(); scheduleOwBeat(); }, delay);
  }

  // OBS 旧内核（CEF 103）不支持 color-mix，这里用 JS 把强调色算成 rgba
  function hexA(hex, a){
    var m=/^#([0-9a-f]{6})$/i.exec(hex||'');
    if(!m) return 'rgba(143,184,255,'+a+')';
    var n=parseInt(m[1],16);
    return 'rgba('+((n>>16)&255)+','+((n>>8)&255)+','+(n&255)+','+a+')';
  }
  var owThemeNames={none:'无装饰',siamese:'暹罗猫',dachshund:'腊肠狗',devon:'德文猫',spring:'春节',xmas:'圣诞',halloween:'万圣',midautumn:'中秋',valentine:'情人'};
  var owFestAccent={spring:'#ff4d4d',xmas:'#4ddf88',halloween:'#ff9f43',midautumn:'#ffd666',valentine:'#ff6ba9'};
  // 宠物图透明留白不同：按内容底边只搭在圆环上沿计算 top（相对圆环直径）
  var owCatTop={siamese:-0.803,dachshund:-0.753,devon:-1.015};
  var owRingPx=104, owRingY=925, owCatMetrics={}, owPetOffset=0;
  // 三张图按同一视觉接触校准：身体底边压在外圆上，尾巴/腿自然垂进圈内
  var owCatSink={siamese:26,dachshund:30,devon:70};
  function updateCompactTop(){
    if(!owCompact) return;
    // 紧凑源里圆环位置保持固定（不随主题/猫图变化），这样切主题不用重新对位
    owStage.style.top = (-(owRingY - owRingPx/2 - owRingPx*0.9 - 12)).toFixed(1) + 'px';
  }
  // 按 PNG 实际不透明内容定位：猫可见底边压在圆环上沿（overlap 像素），不同主题不用手调偏移
  function layoutCat(theme){
    var ring=owRingPx, H=ring*1.31;
    var m=owCatMetrics[theme];
    if(!m){
      owPet.style.visibility='hidden';
      var top = (hasKey(owCatTop,theme) ? owCatTop[theme]*ring : -ring*0.9) + owPetOffset;
      owPet.style.top = top.toFixed(1)+'px';
      owPet.style.transform='translateX(-50%)';
      updateCompactTop();
      return;
    }
    var sink = hasKey(owCatSink, theme) ? owCatSink[theme] : 26;
    var elementTop = sink - m.bottom*H + owPetOffset;
    owPet.style.visibility='visible';
    owPet.style.top = elementTop.toFixed(1)+'px';
    var shift = H/2 - (m.left+m.right)/2*H;
    owPet.style.transform='translateX(-50%) translateX('+shift.toFixed(1)+'px)';
    updateCompactTop();
  }
  function ensureCatMetrics(theme){
    if(owCatMetrics[theme] || hasKey(owFestIcons, theme)) return;
    var url=owThemeUrl(theme);
    if(!url) return;
    var img=new Image();
    img.onload=function(){
      try{
        var cv=document.createElement('canvas');
        cv.width=img.naturalWidth; cv.height=img.naturalHeight;
        var cx=cv.getContext('2d');
        cx.drawImage(img,0,0);
        var d=cx.getImageData(0,0,cv.width,cv.height).data;
        var minX=cv.width,maxX=-1,minY=cv.height,maxY=-1;
        for(var y=0;y<cv.height;y++){
          for(var x=0;x<cv.width;x++){
            if(d[(y*cv.width+x)*4+3]>32){
              if(x<minX)minX=x; if(x>maxX)maxX=x;
              if(y<minY)minY=y; if(y>maxY)maxY=y;
            }
          }
        }
        if(maxY>=0){
          owCatMetrics[theme]={left:minX/cv.width,right:(maxX+1)/cv.width,top:minY/cv.height,bottom:(maxY+1)/cv.height};
          if(lastOwTheme===theme) layoutCat(theme);
        }
      }catch(e){}
    };
    img.src=url;
  }
  var owFestIcons={
    spring:[['🏮',-53,-29],['🧨',50,-26],['🧧',44,47],['💮',-50,40],['✨',7,-50]],
    xmas:[['❄️',-53,-29],['🎄',50,-26],['🎁',44,47],['🔔',-50,40],['☃️',7,-50]],
    halloween:[['🎃',-53,-29],['🦇',50,-26],['👻',44,47],['🍬',-50,40],['✦️',7,-50]],
    midautumn:[['🌕',-53,-29],['🐇',50,-26],['🥮',44,47],['🌙',-50,40],['✨',7,-50]],
    valentine:[['💗',-53,-29],['💘',50,-26],['🌹',44,47],['💝',-50,40],['✨',7,-50]]
  };
  var lastOwTheme='';
  var lastOwCardKey='';

  function hasKey(obj, key){ return Object.prototype.hasOwnProperty.call(obj, key); }

  function owThemeUrl(theme){
    if(theme==='none' || hasKey(owFestIcons,theme)) return '';
    return '/assets/themes/' + theme + '.png?v=160';
  }
  function owThemeAsset(theme, kind){
    if(theme==='none' || hasKey(owFestIcons,theme)) return '';
    return '/assets/themes/' + theme + '-' + kind + '.png?v=170';
  }

  var owCompact=/[?&]ow=compact(?:&|$)/.test(location.search);
  var owAlign=/[?&]align=1(?:&|$)/.test(location.search);
  function resizeOw(){
    if(owCompact){
      owStage.className='ow-stage compact' + (owAlign ? ' align' : '');
      return;
    }
    owStage.className='ow-stage';
    // 非等比铺满视口：OBS 浏览器源内部尺寸常是 800×600，拖满画布时会被拉伸；
    // 这里按 x/y 分别缩放，正好抵消 OBS 的拉伸，画布上仍是 1920×1080 的比例
    var sx=innerWidth/1920, sy=innerHeight/1080;
    if(!isFinite(sx)||sx<=0) sx=1;
    if(!isFinite(sy)||sy<=0) sy=1;
    owStage.style.transform='translate(-50%,-50%) scale('+sx+','+sy+')';
  }
  addEventListener('resize',resizeOw); resizeOw();

  // 下播背景视频状态必须在 apply 外持久保存：apply 每 400ms 轮询调用，若在内部声明会每拍重置导致视频每拍 load() 卡死
  var outroOverlay=document.getElementById('outroOverlay');
  var outroBgLastNonce=-1;
  var outroBgLastKind='';
  var outroCovLastNonce=-1;
  var outroLastCompact=-1;
  var outroSigOQ='', outroSigO2Q='', outroSigO4Q='', outroSigO5Q='', outroSigO6Q='', outroSigO7Q='', outroSigO8Q='', outroSigO9Q='', outroSigODm='';
  // 风格 9 治愈猫咖：按用户设计决定采用「4 帧动作图集 + 无上下文字标签 + 固定轮换跑位剧本」编排；
  // 固定三段串行接力（onDone 回调串联，零新增常驻定时器与延时回调）：任意时刻最多只有 1 只猫在移动（在飞 rAF <=1），
  // 路径折线与驻留 hub 均经离线全品种几何核验（4 档推荐视口下不碰旁观静态猫/不碰文字/卡片遮挡余量 >=0.38/不出视口顶底），
  // 节拍复用既有 400ms 轮询时间戳，停止/切走/隐藏即取消在飞 rAF 并幂等清理（含驻留演员）。
  var catCafeActive=[], catCafeActs=[], catCafeCursor=0, catBreedCursor=0;
  var catCafeBusy=false, catCafeRunning=false, catCafeRendered=false, catCafeEpoch=0, catNextStepAt=0;
  var catCafeRafs=[], catAnimsPreloaded=false;
  var CAT_BREEDS=[
    {id:'orange',name:'大橘',src:'/assets/outro/cat-orange.png?v=31',anim:'/assets/outro/cat-orange-anim.png?v=31',trait:'chubby',speed:1.32,waddle:7.5,stepFreq:4,stepAmp:7,crouchY:0.78,arcBoost:0.86,landSquash:0.79,tiltMax:11,walkWord:'圆滚滚溜达',upWord:'奋力蹦上高处',downWord:'咚地跳下软垫'},
    {id:'ragdoll',name:'布偶',src:'/assets/outro/cat-ragdoll.png?v=31',anim:'/assets/outro/cat-ragdoll-anim.png?v=31',trait:'graceful',speed:1.28,waddle:2.5,stepFreq:3,stepAmp:4,crouchY:0.91,arcBoost:1.12,landSquash:0.93,tiltMax:6,walkWord:'优雅慢步',upWord:'轻盈跃上',downWord:'飘然落座'},
    {id:'calico',name:'三花',src:'/assets/outro/cat-calico.png?v=31',anim:'/assets/outro/cat-calico-anim.png?v=31',trait:'playful',speed:0.82,waddle:6.0,stepFreq:5,stepAmp:15,crouchY:0.84,arcBoost:1.18,landSquash:0.86,tiltMax:15,walkWord:'蹦蹦跳跳',upWord:'轻快扑上',downWord:'俏皮跃下'},
    {id:'siamese',name:'暹罗',src:'/assets/outro/cat-siamese.png?v=31',anim:'/assets/outro/cat-siamese-anim.png?v=31',trait:'agile',speed:0.76,waddle:2.0,stepFreq:5,stepAmp:5,crouchY:0.86,arcBoost:1.28,landSquash:0.92,tiltMax:14,walkWord:'矫健疾步',upWord:'敏捷腾跃',downWord:'利落纵身下跳'},
    {id:'british',name:'英短',src:'/assets/outro/cat-british.png?v=31',anim:'/assets/outro/cat-british-anim.png?v=31',trait:'steady',speed:1.20,waddle:3.8,stepFreq:4,stepAmp:5.5,crouchY:0.83,arcBoost:0.92,landSquash:0.84,tiltMax:7,walkWord:'沉稳踱步',upWord:'蓄力稳跳',downWord:'稳稳跳下'},
    {id:'tuxedo',name:'奶牛',src:'/assets/outro/cat-tuxedo.png?v=31',anim:'/assets/outro/cat-tuxedo-anim.png?v=31',trait:'parkour',speed:0.74,waddle:9.5,stepFreq:6,stepAmp:17,crouchY:0.80,arcBoost:1.24,landSquash:0.82,tiltMax:18,walkWord:'鬼马跑酷',upWord:'弹射飞跃',downWord:'炫技俯冲'}
  ];
  var CAT_ACTS=[
    {id:'sleep',label:'晒太阳打盹',fx:'Zzz'},
    {id:'play',label:'扑毛线球',fx:'✦'},
    {id:'groom',label:'乖巧舔毛',fx:'~'},
    {id:'watch',label:'歪头看弹幕',fx:'?'},
    {id:'music',label:'晃尾听歌',fx:'♪'}
  ];
  function catLerp(a,b,t){ return a+(b-a)*t; }
  function catEaseInOut(t){ return t<0.5 ? 2*t*t : 1-Math.pow(-2*t+2,2)/2; }
  function preloadCatAnims(){
    if(catAnimsPreloaded) return;
    catAnimsPreloaded=true;
    for(var i=0;i<CAT_BREEDS.length;i++){
      var im=new Image();
      im.src=CAT_BREEDS[i].anim;
    }
  }
  function renderCatSpot(spotIdx, breed, act){
    var host=document.getElementById('o9Spot'+spotIdx);
    if(!host) return;
    host.textContent='';
    var wrap=document.createElement('div');
    wrap.className='ot9-cat-wrap ot9-act-'+act.id;
    var sh=document.createElement('span');
    sh.className='ot9-shadow';
    wrap.appendChild(sh);
    var img=document.createElement('img');
    img.className='ot9-cat-img';
    img.src=breed.src;
    img.alt='';
    img.draggable=false;
    wrap.appendChild(img);
    var fx=document.createElement('span');
    fx.className='ot9-cat-fx';
    fx.textContent=act.fx;
    wrap.appendChild(fx);
    host.appendChild(wrap);
  }
  function getSpotBox(spotIdx){
    var host=document.getElementById('o9Spot'+spotIdx);
    var stage=document.getElementById('o9Stage');
    if(!host || !stage) return null;
    var wrap=host.querySelector('.ot9-cat-wrap');
    if(!wrap) return null;
    var sr=stage.getBoundingClientRect();
    var wr=wrap.getBoundingClientRect();
    if(sr.width<10 || wr.width<10) return null;
    return {x:wr.left-sr.left, y:wr.top-sr.top, w:wr.width, h:wr.height, high:(spotIdx===0 || spotIdx===3)};
  }
  function setSpotHidden(idx, hidden){
    var el=document.getElementById('o9Spot'+idx);
    if(!el) return;
    if(hidden){ if(!el.classList.contains('moving')) el.classList.add('moving'); }
    else { if(el.classList.contains('moving')) el.classList.remove('moving'); }
  }
  function nudgeSpot(idx){
    var el=document.getElementById('o9Spot'+idx);
    if(!el) return;
    if(!el.classList.contains('nudge')) el.classList.add('nudge');
    else { el.classList.remove('nudge'); void el.offsetWidth; el.classList.add('nudge'); }
  }
  function kindOfMove(fb, tb){
    if(fb.high && !tb.high) return 'jump-down';
    if(!fb.high && tb.high) return 'jump-up';
    if(fb.high && tb.high) return 'jump-across';
    return 'walk';
  }
  function rectInStage(el, sr){
    if(!el) return null;
    var r=el.getBoundingClientRect();
    if(r.width<2 || r.height<2) return null;
    return {x:r.left-sr.left, y:r.top-sr.top, w:r.width, h:r.height};
  }
  function catThemeRoot(){
    if(!outroOverlay) return null;
    var ts=outroOverlay.querySelectorAll('.o-theme');
    for(var i=0;i<ts.length;i++){ if(ts[i].getAttribute('data-ot')==='9') return ts[i]; }
    return null;
  }
  // 4 块互不重叠的实色卡片外框（z-index:3 高于演员层 z-index:2）：固定剧本走廊中线公式输入（仅场景起点测量一次）
  function getCatSolidCardRects(){
    var stage=document.getElementById('o9Stage'), root=catThemeRoot();
    if(!stage || !root) return [];
    var sr=stage.getBoundingClientRect(), out=[];
    var sels=['.ot9-cork','.ot9-chalk','.ot9-player','.ot9-queue'];
    for(var i=0;i<sels.length;i++){
      var rc=rectInStage(root.querySelector(sels[i]), sr);
      if(rc && rc.w>2 && rc.h>2) out.push(rc);
    }
    return out;
  }
  // 固定走廊命名锚点（确定性公式，按场景起点实测的坑位/卡片矩形计算，返回「脚底/盒底 Y」坐标；无任何搜索）
  function choreoAnchor(name, W, H, spots, cards, catW, catH){
    var cork=cards[0], chalk=cards[1], player=cards[2], queue=cards[3];
    if(!cork || !chalk || !player || !queue) return {x:W*0.5, y:H*0.85};
    var rightL=Math.min(player.x, queue.x);
    var s0=spots[0], s1=spots[1], s2=spots[2], s3=spots[3];
    var leftLaneX=(cork.x+cork.w+chalk.x)*0.5, rightLaneX=(chalk.x+chalk.w+rightL)*0.5;
    var floorY=s1.y+s1.h, lowFloorY=Math.min(H-catH*0.5-16, floorY+28);
    var aboveChalkFootY=chalk.y-4, belowChalkFootY=chalk.y+chalk.h+catH+14;
    var hubMidX=(s1.x+s1.w+s2.x)*0.5;
    switch(name){
      case 'leftLaneHi': return {x:leftLaneX, y:Math.max(40, chalk.y-30)};
      case 'leftLaneMid': return {x:leftLaneX, y:(chalk.y+floorY)*0.5};
      case 'leftLaneLow': return {x:leftLaneX, y:Math.min(floorY, belowChalkFootY)};
      case 'rightLaneHi': return {x:rightLaneX, y:Math.max(40, chalk.y-30)};
      case 'rightLaneMid': return {x:rightLaneX, y:(chalk.y+floorY)*0.5};
      case 'rightLaneLow': return {x:rightLaneX, y:Math.min(floorY, belowChalkFootY)};
      case 'leftCorrTop': return {x:leftLaneX, y:aboveChalkFootY};
      case 'rightCorrTop': return {x:rightLaneX, y:aboveChalkFootY};
      case 'leftFloor': return {x:(cork.x+cork.w+s1.x)*0.5, y:floorY};
      case 'rightFloor': return {x:(s2.x+s2.w+rightL)*0.5, y:floorY};
      case 'hubMid': return {x:hubMidX, y:floorY};
      case 'hubMidLow': return {x:hubMidX, y:lowFloorY};
      case 'leftDeep': return {x:leftLaneX+20, y:lowFloorY};
      case 'rightDeep': return {x:rightLaneX-20, y:lowFloorY};
      case 'aboveLeft': return {x:(leftLaneX+hubMidX)*0.5, y:aboveChalkFootY};
      case 'aboveMid': return {x:W*0.5, y:aboveChalkFootY};
      case 'aboveRight': return {x:(rightLaneX+hubMidX)*0.5, y:aboveChalkFootY};
      case 'topLeftOpen': return {x:Math.max(80, leftLaneX), y:Math.max(55, s0.y-catH*0.4)};
      case 'topRightOpen': return {x:Math.min(W-80, rightLaneX), y:Math.max(55, s3.y-catH*0.4)};
    }
    return {x:W*0.5, y:floorY};
  }
  // 离线设计器在真实 Edge 4 档推荐视口 + 全 6 品种速度曲线下逐点核验通过的固定三段跑位剧本表（运行时只查表，零路径搜索）
  var CAT_SWAP_PLANS={
    '1,0':{fromSpot:1,toSpot:0,hubName:'topLeftOpen',viaB1:[],viaA:['leftLaneLow','leftCorrTop'],viaB3:['leftLaneLow']},
    '0,3':{fromSpot:0,toSpot:3,hubName:'leftLaneHi',viaB1:['topLeftOpen'],viaA:[],viaB3:[]},
    '2,3':{fromSpot:2,toSpot:3,hubName:'aboveRight',viaB1:['rightLaneHi'],viaA:['rightDeep','rightLaneHi'],viaB3:['rightLaneHi','rightDeep']}
  };
  var CAT_ENTER_PLAN={targetSpot:3,side:-1,hubName:'leftLaneMid',viaEnter1:[],viaExit:['topLeftOpen','leftLaneHi'],viaEnter3:['topLeftOpen']};

  function catPoseAt(m, t){
    if(t<=0.01 || t>=0.99) return -1;
    if(m.kind==='walk') return Math.floor(t*m.nHops*2)%2;
    if(m.kind==='jump-up') return t<0.14 ? -1 : (t<0.56 ? 2 : (t<0.86 ? 3 : -1));
    if(m.kind==='jump-down') return t<0.12 ? -1 : (t<0.28 ? 2 : (t<0.86 ? 3 : -1));
    return t<0.14 ? -1 : (t<0.54 ? 2 : (t<0.86 ? 3 : -1));
  }
  // footPts 为「脚底/盒底 Y」折线（首点=起点盒底、末点=目标盒底）；连续解析运动曲线保证 rot/sx/sy/hop/persp 全程无分段跳变
  function buildFixedCatMotion(breed, fbBox, tbBox, footPts, kind, parkAtEnd){
    var cum=[0], total=0, segFacing=[], i;
    for(i=1;i<footPts.length;i++){
      total+=Math.sqrt(Math.pow(footPts[i].x-footPts[i-1].x,2)+Math.pow(footPts[i].y-footPts[i-1].y,2));
      cum.push(total);
      var sdx=footPts[i].x-footPts[i-1].x;
      var prevF=i>=2 ? segFacing[i-2] : ((footPts[footPts.length-1].x-footPts[0].x)>=0?1:-1);
      segFacing.push(Math.abs(sdx)>=2 ? (sdx>=0?1:-1) : prevF);
    }
    if(total<2) total=2;
    var hopAmp=Math.min(18, 5+breed.stepAmp*0.7);
    var baseMs=Math.max(880, Math.min(1700, 650+total*0.85));
    return {
      b:breed, fb:fbBox, tb:tbBox, fbW:fbBox.w, fbH:fbBox.h, pts:footPts, cum:cum, totalLen:total, segFacing:segFacing,
      dur:Math.round(baseMs*breed.speed), delayMs:0, nHops:Math.max(2, Math.round(total/155)), hopAmp:hopAmp,
      endScale:(fbBox.w>1 ? tbBox.w/fbBox.w : 1), kind:kind, parkAtEnd:!!parkAtEnd
    };
  }
  function sampleCatMotion(m, elapsedMs){
    var t=elapsedMs<m.delayMs ? 0 : Math.min(1, (elapsedMs-m.delayMs)/m.dur);
    var u=catEaseInOut(t), s=u*m.totalLen;
    var k=0;
    while(k<m.cum.length-2 && m.cum[k+1]<s) k++;
    var segLen=m.cum[k+1]-m.cum[k];
    var lt=segLen>0.001 ? (s-m.cum[k])/segLen : 0;
    if(lt<0) lt=0; else if(lt>1) lt=1;
    var cx=catLerp(m.pts[k].x,m.pts[k+1].x,lt), footY=catLerp(m.pts[k].y,m.pts[k+1].y,lt), cy=footY-m.fbH*0.5;
    var facing=m.segFacing[k]||1;
    var env=Math.sin(t*Math.PI);
    var hop=Math.abs(Math.sin(t*Math.PI*m.nHops))*m.hopAmp*env;
    var crouch=t<0.12 ? Math.sin(t/0.12*Math.PI)*(1-m.b.crouchY)*0.85 : 0;
    var land=t>0.86 ? Math.sin((t-0.86)/0.14*Math.PI)*(1-m.b.landSquash)*0.95 : 0;
    var sy=1-crouch-land+env*0.05, sx=1+crouch*0.6+land*0.7-env*0.03;
    var rot=facing*(env*m.b.tiltMax*0.32 + Math.sin(t*Math.PI*2*m.nHops)*m.b.waddle*0.26*env);
    var persp=catLerp(1, m.endScale, u);
    return {t:t, cx:cx, footY:footY, cy:cy, hop:hop, persp:persp, facing:facing, sx:sx, sy:sy, rot:rot};
  }
  // 有限时长单段 rAF 位移：入 DOM 前先同步 applyFrameAt(0) 落位；parkAtEnd 驻留腿结束时停 rAF 保留干净立绘 DOM 供下一腿接力
  function moveCatActor(m, onDone){
    var stage=document.getElementById('o9Stage');
    if(!stage || !catCafeRunning){ if(onDone) onDone(); return; }
    var myEpoch=catCafeEpoch;
    var fb=m.fb, b=m.b;
    var actor=document.createElement('div');
    actor.className='ot9-actor';
    actor.style.width=fb.w+'px';
    actor.style.height=fb.h+'px';
    var sh=document.createElement('span');
    sh.className='ot9-shadow';
    actor.appendChild(sh);
    var wrap=document.createElement('div');
    wrap.className='ot9-cat-wrap';
    var img=document.createElement('img');
    img.className='ot9-cat-img';
    img.src=b.src;
    img.alt='';
    img.draggable=false;
    wrap.appendChild(img);
    var sprite=document.createElement('div');
    sprite.className='ot9-sprite';
    sprite.style.backgroundImage='url(\''+b.anim+'\')';
    wrap.appendChild(sprite);
    actor.appendChild(wrap);

    var lastPose=-99;
    function setActorPose(mode, tf){
      if(mode!==lastPose){
        lastPose=mode;
        if(mode<0){
          img.style.display='block';
          sprite.style.display='none';
        } else {
          img.style.display='none';
          sprite.style.display='block';
          sprite.style.backgroundPosition=(mode*33.3333).toFixed(4)+'% 0%';
        }
      }
      if(mode<0) img.style.transform=tf;
      else sprite.style.transform=tf;
    }
    function applyFrameAt(elapsedMs){
      var p=sampleCatMotion(m, elapsedMs);
      var hop=p.hop, persp=p.persp, pose=catPoseAt(m, p.t);
      var rOut=(pose===2 || pose===3) ? p.rot*0.45 : p.rot;
      actor.style.transform='translate3d('+(p.cx-fb.w*0.5).toFixed(1)+'px,'+(p.cy-fb.h*0.5).toFixed(1)+'px,0)';
      wrap.style.transform='translate3d(0,'+(-hop).toFixed(1)+'px,0) scale('+persp.toFixed(3)+')';
      setActorPose(pose, 'scaleX('+(p.facing*p.sx).toFixed(3)+') scaleY('+p.sy.toFixed(3)+') rotate('+rOut.toFixed(2)+'deg)');
      var shFade=Math.max(0.30, 1-hop/80), shScale=persp*Math.max(0.45, 1-hop/90);
      sh.style.opacity=shFade.toFixed(3);
      sh.style.transform='translateX(-50%) scale('+shScale.toFixed(3)+')';
      return p.t;
    }
    applyFrameAt(0);
    stage.appendChild(actor);

    var t0=null, rafId=0;
    function frame(ts){
      var ri=catCafeRafs.indexOf(rafId); if(ri>=0) catCafeRafs.splice(ri,1);
      if(!catCafeRunning || myEpoch!==catCafeEpoch){ if(actor.parentNode) actor.parentNode.removeChild(actor); return; }
      if(t0===null) t0=ts;
      var tVal=applyFrameAt(ts-t0);
      if(tVal<1){
        rafId=requestAnimationFrame(frame);
        catCafeRafs.push(rafId);
      } else {
        if(m.parkAtEnd){
          if(!actor.classList.contains('ot9-parked')) actor.classList.add('ot9-parked');
        } else if(actor.parentNode){
          actor.parentNode.removeChild(actor);
        }
        if(onDone) onDone();
      }
    }
    rafId=requestAnimationFrame(frame);
    catCafeRafs.push(rafId);
  }
  function clearParkedActors(){
    var stage=document.getElementById('o9Stage');
    if(!stage) return;
    var pk=stage.querySelectorAll('.ot9-parked');
    for(var i=pk.length-1;i>=0;i--){ if(pk[i].parentNode) pk[i].parentNode.removeChild(pk[i]); }
  }
  function footPolyOf(fbBox, tbBox, viaNames, spots, cards, W, H){
    var pts=[{x:fbBox.x+fbBox.w*0.5, y:fbBox.y+fbBox.h}], i;
    for(i=0;i<viaNames.length;i++){
      var a=choreoAnchor(viaNames[i], W, H, spots, cards, fbBox.w, fbBox.h);
      pts.push({x:a.x, y:a.y});
    }
    pts.push({x:tbBox.x+tbBox.w*0.5, y:tbBox.y+tbBox.h});
    return pts;
  }
  function hubBoxFor(hubName, w, h, spots, cards, W, H){
    var a=choreoAnchor(hubName, W, H, spots, cards, w, h);
    return {x:a.x-w*0.5, y:a.y-h, w:w, h:h, high:false};
  }
  // 串行腿执行器：上一腿 onDone 后才启动下一腿，严格保证同一时刻至多一只猫在跑（零双猫对撞、品种速度差零影响）
  function runCatLegChain(steps){
    var myEpoch=catCafeEpoch;
    var idx=0;
    function nextStep(){
      if(!catCafeRunning || myEpoch!==catCafeEpoch) return;
      if(idx>=steps.length){ catCafeBusy=false; return; }
      var st=steps[idx++];
      if(st.before) st.before();
      if(!catCafeRunning || myEpoch!==catCafeEpoch) return;
      moveCatActor(st.m, function(){
        if(!catCafeRunning || myEpoch!==catCafeEpoch) return;
        if(st.after) st.after();
        nextStep();
      });
    }
    nextStep();
  }
  function pickSpotAct(spot, seed){ return spot===3 ? 4 : ((seed+spot)%4); }
  function pickPoolBreed(){
    var pool=[];
    for(var b=0;b<CAT_BREEDS.length;b++){
      if(catCafeActive.indexOf(b)<0) pool.push(b);
    }
    if(!pool.length) return -1;
    var newB=pool[0];
    for(var k=1;k<=6;k++){
      var cand=(catBreedCursor+k)%CAT_BREEDS.length;
      if(pool.indexOf(cand)>=0){ newB=cand; break; }
    }
    catBreedCursor=(newB+1)%CAT_BREEDS.length;
    return newB;
  }

  function runSwapMove(fromSpot, toSpot){
    if(!catCafeRunning){ catCafeBusy=false; return; }
    var myEpoch=catCafeEpoch;
    var P=CAT_SWAP_PLANS[fromSpot+','+toSpot];
    var stage=document.getElementById('o9Stage');
    if(!P || !stage){ catCafeBusy=false; return; }
    var sr=stage.getBoundingClientRect(), W=sr.width||1920, H=sr.height||1080;
    var spots=[], i;
    for(i=0;i<4;i++){ spots.push(getSpotBox(i)); }
    var cards=getCatSolidCardRects();
    if(!spots[0] || !spots[1] || !spots[2] || !spots[3] || cards.length<4){ catCafeBusy=false; return; }
    var bA=catCafeActive[fromSpot], bB=catCafeActive[toSpot];
    var actA=pickSpotAct(toSpot, catCafeCursor+2), actB=pickSpotAct(fromSpot, catCafeCursor+1);
    var fbA=spots[fromSpot], fbB=spots[toSpot], tbA=spots[toSpot], tbB=spots[fromSpot];
    var hubB=hubBoxFor(P.hubName, fbB.w, fbB.h, spots, cards, W, H);
    var m1=buildFixedCatMotion(CAT_BREEDS[bB], fbB, hubB, footPolyOf(fbB, hubB, P.viaB1, spots, cards, W, H), kindOfMove(fbB, hubB), true);
    var m2=buildFixedCatMotion(CAT_BREEDS[bA], fbA, tbA, footPolyOf(fbA, tbA, P.viaA, spots, cards, W, H), kindOfMove(fbA, tbA), false);
    var m3=buildFixedCatMotion(CAT_BREEDS[bB], hubB, tbB, footPolyOf(hubB, tbB, P.viaB3, spots, cards, W, H), kindOfMove(hubB, tbB), false);
    runCatLegChain([
      { m:m1, before:function(){
          if(!catCafeRunning || myEpoch!==catCafeEpoch) return;
          setSpotHidden(toSpot, true);
        }, after:null },
      { m:m2, before:function(){
          if(!catCafeRunning || myEpoch!==catCafeEpoch) return;
          setSpotHidden(fromSpot, true);
        }, after:function(){
          if(!catCafeRunning || myEpoch!==catCafeEpoch) return;
          catCafeActive[toSpot]=bA; catCafeActs[toSpot]=actA;
          renderCatSpot(toSpot, CAT_BREEDS[bA], CAT_ACTS[actA]);
          setSpotHidden(toSpot, false);
        } },
      { m:m3, before:function(){
          if(!catCafeRunning || myEpoch!==catCafeEpoch) return;
          clearParkedActors();
          setSpotHidden(fromSpot, true);
        }, after:function(){
          if(!catCafeRunning || myEpoch!==catCafeEpoch) return;
          catCafeActive[fromSpot]=bB; catCafeActs[fromSpot]=actB;
          renderCatSpot(fromSpot, CAT_BREEDS[bB], CAT_ACTS[actB]);
          setSpotHidden(fromSpot, false);
        } }
    ]);
  }

  function runEnterDisplaceMove(targetSpot){
    if(!catCafeRunning){ catCafeBusy=false; return; }
    var myEpoch=catCafeEpoch;
    var P=CAT_ENTER_PLAN;
    var stage=document.getElementById('o9Stage');
    if(!P || !stage){ catCafeBusy=false; return; }
    var newB=pickPoolBreed();
    if(newB<0){ catCafeBusy=false; return; }
    var oldB=catCafeActive[targetSpot];
    var newAct=pickSpotAct(targetSpot, catCafeCursor+3);
    var sr=stage.getBoundingClientRect(), W=sr.width||1920, H=sr.height||1080;
    var spots=[], i;
    for(i=0;i<4;i++){ spots.push(getSpotBox(i)); }
    var cards=getCatSolidCardRects();
    if(!spots[0] || !spots[1] || !spots[2] || !spots[3] || cards.length<4){ catCafeBusy=false; return; }
    var tb=spots[targetSpot], side=P.side;
    var entryBox={x:(side<0 ? (-tb.w*0.15) : (W-tb.w*0.85)), y:tb.y, w:tb.w, h:tb.h, high:false};
    var hubNew=hubBoxFor(P.hubName, tb.w, tb.h, spots, cards, W, H);
    var exitBox={x:(side<0 ? (-tb.w*1.35) : (W+tb.w*0.35)), y:tb.y, w:tb.w, h:tb.h, high:false};
    var m1=buildFixedCatMotion(CAT_BREEDS[newB], entryBox, hubNew, footPolyOf(entryBox, hubNew, P.viaEnter1, spots, cards, W, H), 'walk', true);
    var m2=buildFixedCatMotion(CAT_BREEDS[oldB], tb, exitBox, footPolyOf(tb, exitBox, P.viaExit, spots, cards, W, H), kindOfMove(tb, exitBox), false);
    var m3=buildFixedCatMotion(CAT_BREEDS[newB], hubNew, tb, footPolyOf(hubNew, tb, P.viaEnter3, spots, cards, W, H), kindOfMove(hubNew, tb), false);
    runCatLegChain([
      { m:m1, before:null, after:null },
      { m:m2, before:function(){
          if(!catCafeRunning || myEpoch!==catCafeEpoch) return;
          setSpotHidden(targetSpot, true);
        }, after:null },
      { m:m3, before:function(){
          if(!catCafeRunning || myEpoch!==catCafeEpoch) return;
          clearParkedActors();
          setSpotHidden(targetSpot, true);
        }, after:function(){
          if(!catCafeRunning || myEpoch!==catCafeEpoch) return;
          catCafeActive[targetSpot]=newB; catCafeActs[targetSpot]=newAct;
          renderCatSpot(targetSpot, CAT_BREEDS[newB], CAT_ACTS[newAct]);
          setSpotHidden(targetSpot, false);
        } }
    ]);
  }

  // 非推荐矮视口（<680px 高，含 540/600 高度）：确定性原地轻弹轮换，不派跨房间移动演员，保证静态坑位零重叠/零裁切
  function runSmallViewportStep(scen){
    if(scen%2===0){
      var tmpA=catCafeActive[1], tmpAct=catCafeActs[1];
      catCafeActive[1]=catCafeActive[2]; catCafeActs[1]=catCafeActs[2];
      catCafeActive[2]=tmpA; catCafeActs[2]=tmpAct;
      renderCatSpot(1, CAT_BREEDS[catCafeActive[1]], CAT_ACTS[catCafeActs[1]]);
      renderCatSpot(2, CAT_BREEDS[catCafeActive[2]], CAT_ACTS[catCafeActs[2]]);
      nudgeSpot(1); nudgeSpot(2);
    } else {
      var newB=pickPoolBreed();
      if(newB>=0){
        catCafeActive[3]=newB; catCafeActs[3]=pickSpotAct(3, catCafeCursor+3);
        renderCatSpot(3, CAT_BREEDS[newB], CAT_ACTS[catCafeActs[3]]);
        nudgeSpot(3);
      }
    }
    catCafeBusy=false;
  }

  function initCatCafe(){
    preloadCatAnims();
    catCafeActive=[2,1,0,4];
    catCafeActs=[3,0,1,4];
    catCafeCursor=0;
    catBreedCursor=0;
    catCafeBusy=false;
    var stage=document.getElementById('o9Stage');
    if(stage && stage.childNodes.length) stage.textContent='';
    for(var i=0;i<4;i++){
      setSpotHidden(i, false);
      var el=document.getElementById('o9Spot'+i);
      if(el && el.classList.contains('nudge')) el.classList.remove('nudge');
      renderCatSpot(i, CAT_BREEDS[catCafeActive[i]], CAT_ACTS[catCafeActs[i]]);
    }
  }
  function stepCatCafe(){
    if(!catCafeRunning || catCafeBusy || document.hidden) return;
    if(!outroOverlay || outroOverlay.getAttribute('data-ostyle')!=='9' || !outroOverlay.classList.contains('on')) return;
    var stage=document.getElementById('o9Stage');
    var sr=stage ? stage.getBoundingClientRect() : {width:0,height:0};
    var scen=catCafeCursor%5;
    catCafeCursor++;
    catCafeBusy=true;
    if(sr.height<680){ runSmallViewportStep(scen); return; }
    if(scen===0) runSwapMove(1, 0);
    else if(scen===1) runEnterDisplaceMove(3);
    else if(scen===2) runSwapMove(0, 3);
    else if(scen===3) runEnterDisplaceMove(3);
    else runSwapMove(2, 3);
  }
  function startCatCafeLoop(){
    if(catCafeRunning || document.hidden) return;
    if(!outroOverlay || outroOverlay.getAttribute('data-ostyle')!=='9' || !outroOverlay.classList.contains('on')) return;
    catCafeRunning=true;
    catCafeEpoch++;
    initCatCafe();
    catCafeRendered=true;
    catNextStepAt=Date.now()+3600;
  }
  function stopCatCafeLoop(){
    if(!catCafeRunning && !catCafeRendered) return;
    catCafeRunning=false;
    catCafeEpoch++;
    catNextStepAt=0;
    catCafeBusy=false;
    catCafeRendered=false;
    for(var r=0;r<catCafeRafs.length;r++) cancelAnimationFrame(catCafeRafs[r]);
    catCafeRafs=[];
    var stage=document.getElementById('o9Stage');
    if(stage && stage.childNodes.length) stage.textContent='';
    for(var s=0;s<4;s++){
      var el=document.getElementById('o9Spot'+s);
      if(el){
        if(el.classList.contains('moving')) el.classList.remove('moving');
        if(el.classList.contains('nudge')) el.classList.remove('nudge');
      }
    }
  }
  var outroDmSigs={};
  var outroReportedErr={};
  var outroStaticCache=null;
  function outroStatics(){
    if(outroStaticCache || !outroOverlay) return outroStaticCache || {};
    outroStaticCache={
      all:function(sel){ return outroOverlay.querySelectorAll(sel); },
      otitles:outroOverlay.querySelectorAll('.js-otitle'),
      omsgs:outroOverlay.querySelectorAll('.js-omsg'),
      odate:outroOverlay.querySelectorAll('.js-odate'),
      osong:outroOverlay.querySelectorAll('.js-osong'),
      oart:outroOverlay.querySelectorAll('.js-oart'),
      ol1:outroOverlay.querySelectorAll('.js-ol1'),
      ofill:outroOverlay.querySelectorAll('.js-ofill'),
      opos:outroOverlay.querySelectorAll('.js-opos'),
      odur:outroOverlay.querySelectorAll('.js-odur'),
      oqcnt:outroOverlay.querySelectorAll('.js-oqcnt'),
      ocov:outroOverlay.querySelectorAll('.js-ocov'),
      odmcnt:outroOverlay.querySelectorAll('.js-odmcnt')
    };
    var simgs=outroOverlay.querySelectorAll('.ot6-disc-img, .ot7-stage-bg, .ot8-radio-bg');
    for(var si=0;si<simgs.length;si++){
      (function(im){
        im.onerror=function(){ im.style.visibility='hidden'; };
        im.onload=function(){ im.style.visibility='visible'; };
        if(im.complete && im.naturalWidth===0 && im.getAttribute('src')) im.style.visibility='hidden';
      })(simgs[si]);
    }
    return outroStaticCache;
  }
  function clearOutroBgVideo(bgVid){
    if(!bgVid) return;
    try{ bgVid.pause(); }catch(e){}
    bgVid.onloadeddata=null;
    bgVid.oncanplay=null;
    bgVid.onended=null;
    bgVid.onerror=null;
    bgVid.classList.remove('ok');
    if(bgVid.getAttribute('src')){
      bgVid.removeAttribute('src');
      try{ bgVid.load(); }catch(e){}
    }
  }
  function reportOutroVideoError(bgVid, nonce){
    try{
      if(outroBgLastKind!=='video' || outroBgLastNonce!==nonce) return;
      var code=(bgVid && bgVid.error && bgVid.error.code) || 4;
      if(code===1) return; // MEDIA_ERR_ABORTED：切源/主动清理触发，不算解码失败
      if(code<2 || code>4) code=4;
      var key=String(nonce)+':'+String(code);
      if(outroReportedErr[key]) return;
      outroReportedErr[key]=1;
      if(window.fetch) fetch('/outro-video-error?n='+encodeURIComponent(String(nonce))+'&c='+String(code)+'&t='+Date.now(),{cache:'no-store'}).catch(function(){});
    }catch(e){}
  }
  function syncOutroCustomBg(){
    if(!outroOverlay) return;
    var bi=document.getElementById('outroBgImg');
    var bv=document.getElementById('outroBgVid');
    var hasCustom=!!((bi && bi.classList.contains('ok')) || (bv && bv.classList.contains('ok')));
    outroOverlay.classList.toggle('has-custom-bg', hasCustom);
  }
  function applyOutro(st){
    if(!outroOverlay) return;
    if(!st || !st.outroMode){
      var wasOn=outroOverlay.className.indexOf('on')>=0 || outroBgLastNonce!==-1 || outroBgLastKind!=='';
      if(outroOverlay.className!=='') outroOverlay.className='';
      if(wasOn){
        stopCatCafeLoop();
        clearOutroBgVideo(document.getElementById('outroBgVid'));
        outroBgLastNonce=-1;
        outroBgLastKind='';
        var bgImgOff=document.getElementById('outroBgImg');
        if(bgImgOff){ bgImgOff.onload=null; bgImgOff.onerror=null; bgImgOff.classList.remove('ok'); if(bgImgOff.getAttribute('src')) bgImgOff.removeAttribute('src'); }
        outroLastCompact=-1;
      }
      return;
    }
    if(!outroOverlay.classList.contains('on')) outroOverlay.classList.add('on');
    var oStyle=Number(st.outroStyle)||0;
    if(oStyle<0 || oStyle>9) oStyle=0;
    if(outroOverlay.getAttribute('data-ostyle')!==String(oStyle)) outroOverlay.setAttribute('data-ostyle', String(oStyle));
    if(oStyle===9){
      startCatCafeLoop();
      if(catCafeRunning && !catCafeBusy && !document.hidden && catNextStepAt>0 && Date.now()>=catNextStepAt){
        catNextStepAt=Date.now()+10500;
        stepCatCafe();
      }
    } else stopCatCafeLoop();
    var oCurt=(st && st.outroCurtainClosed)?'closed':'open';
    if(outroOverlay.getAttribute('data-curtain')!==oCurt) outroOverlay.setAttribute('data-curtain', oCurt);
    var stc=outroStatics();
    var setNodeTxt=function(e,val){ if(e && e.textContent!==val) e.textContent=val; };
    var setArrTxt=function(arr,val){ for(var i=0;i<arr.length;i++) setNodeTxt(arr[i],val); };
    var setT=function(id,val){ setNodeTxt(document.getElementById(id),val); };
    var titleTxt=st.outroTitle || '感谢今天的陪伴，晚安好梦';
    var msgTxt=st.outroMessage || '';
    var msgLines=msgTxt ? msgTxt.split('\n').length : 0;
    var compact=(titleTxt.length>44 || msgTxt.length>180 || msgLines>8)?2:((titleTxt.length>24 || msgTxt.length>90 || msgLines>4)?1:0);
    if(compact!==outroLastCompact){
      outroLastCompact=compact;
      if(compact>0) outroOverlay.setAttribute('data-compact',String(compact));
      else outroOverlay.removeAttribute('data-compact');
    }
    var nowD=new Date();
    var dateTxt=nowD.getFullYear()+'.'+String(nowD.getMonth()+1).padStart(2,'0')+'.'+String(nowD.getDate()).padStart(2,'0')+' · GOODNIGHT';
    setT('oTitle', titleTxt); setArrTxt(stc.otitles, titleTxt);
    setT('oMsg', msgTxt); setArrTxt(stc.omsgs, msgTxt);
    setArrTxt(stc.odate, dateTxt);
    var bgNonce=Number(st.outroBgNonce)||0;
    var rkBg=st.outroBgKind;
    var bgKind=bgNonce>0 ? (rkBg===undefined || rkBg===null ? 'image' : rkBg) : '';
    var bgImg=document.getElementById('outroBgImg');
    var bgVid=document.getElementById('outroBgVid');
    if(bgNonce!==outroBgLastNonce || bgKind!==outroBgLastKind){
      outroBgLastNonce=bgNonce;
      outroBgLastKind=bgKind;
      var bgUrl='/outro-bg?n='+encodeURIComponent(String(bgNonce));
      if(bgNonce>0 && bgKind==='video'){
        if(bgImg){ bgImg.onload=null; bgImg.onerror=null; bgImg.classList.remove('ok'); bgImg.removeAttribute('src'); }
        if(bgVid){
          try{ bgVid.pause(); }catch(e){}
          bgVid.onloadeddata=null; bgVid.oncanplay=null; bgVid.onended=null; bgVid.onerror=null;
          bgVid.classList.remove('ok');
          if(bgVid.getAttribute('src')) bgVid.removeAttribute('src');
          bgVid.muted=true;
          bgVid.loop=true;
          bgVid.playsInline=true;
          var vidNonce=bgNonce;
          var showVid=function(){ if(outroBgLastKind==='video' && outroBgLastNonce===vidNonce){ bgVid.classList.add('ok'); syncOutroCustomBg(); } };
          bgVid.onloadeddata=showVid;
          bgVid.oncanplay=showVid;
          bgVid.onerror=function(){ bgVid.classList.remove('ok'); syncOutroCustomBg(); reportOutroVideoError(bgVid, vidNonce); };
          bgVid.src=bgUrl;
          try{ bgVid.load(); }catch(e){}
          try{ var p0=bgVid.play(); if(p0&&p0.catch) p0.catch(function(){}); }catch(e){}
        }
        syncOutroCustomBg();
      } else if(bgNonce>0 && bgKind==='image'){
        clearOutroBgVideo(bgVid);
        if(bgImg){
          bgImg.onload=function(){ bgImg.classList.add('ok'); syncOutroCustomBg(); };
          bgImg.onerror=function(){ bgImg.classList.remove('ok'); syncOutroCustomBg(); };
          bgImg.src=bgUrl;
        }
        syncOutroCustomBg();
      } else {
        clearOutroBgVideo(bgVid);
        if(bgImg){ bgImg.onload=null; bgImg.onerror=null; bgImg.classList.remove('ok'); if(bgImg.getAttribute('src')) bgImg.removeAttribute('src'); }
        syncOutroCustomBg();
      }
    }
    var cNonce=Number(st.coverNonce)||0;
    if(cNonce!==outroCovLastNonce){
      outroCovLastNonce=cNonce;
      var covs=stc.ocov;
      for(var ci=0;ci<covs.length;ci++){
        (function(cov){
          if(cNonce>0){
            cov.onload=function(){ cov.classList.add('ok'); };
            cov.onerror=function(){ cov.classList.remove('ok'); };
            cov.src='/cover?n='+encodeURIComponent(String(cNonce));
          } else {
            cov.onload=null; cov.onerror=null;
            cov.classList.remove('ok');
            cov.removeAttribute('src');
          }
        })(covs[ci]);
      }
    }
    var hasTrack=!!(st.title);
    var songTxt=hasTrack ? st.title : '当前没有播放';
    var artTxt=st.artist || '';
    var lyr=extFindLyrics(st);
    var l1Txt=lyr.l1 || (hasTrack ? (st.playing ? '♪ 正在播放…' : '已暂停') : '');
    var l2Txt=lyr.l2 || '';
    var pctTxt=((st.hasTimeline&&st.duration>0)?Math.max(0,Math.min(100,st.position/st.duration*100)):0).toFixed(1)+'%';
    var posTxt=st.hasTimeline?fmt(st.position):'';
    var durTxt=st.hasTimeline?fmt(st.duration):'';
    setT('oTag', hasTrack ? (st.requester ? ('点歌 · '+st.requester) : (st.playing ? '正在播放' : '已暂停')) : '等待播放');
    setT('oSong', songTxt); setArrTxt(stc.osong, songTxt);
    setT('oArtist', artTxt); setArrTxt(stc.oart, artTxt);
    setT('oL1', l1Txt); setArrTxt(stc.ol1, l1Txt);
    setT('oL2', l2Txt);
    var fills=stc.ofill;
    for(var fi=0;fi<fills.length;fi++){ if(fills[fi].style.width!==pctTxt) fills[fi].style.width=pctTxt; }
    setArrTxt(stc.opos, posTxt);
    setArrTxt(stc.odur, durTxt);
    var qList=st.queueList||[];
    setT('oQCount', String(qList.length)); setArrTxt(stc.oqcnt, String(qList.length));
    setT('o3Chip', '待播 '+qList.length);
    var nextItem=null;
    for(var nqi=0;nqi<qList.length;nqi++){ if(!qList[nqi].current){ nextItem=qList[nqi]; break; } }
    var pendingCnt=0;
    for(var pqi=0;pqi<qList.length;pqi++){ if(!qList[pqi].current) pendingCnt++; }
    setT('o1NextLbl', pendingCnt>0 ? ('NEXT REEL · 剩余 '+pendingCnt+' 首') : 'NEXT REEL · 收尾中');
    var nextTxt=nextItem ? (((nextItem.priorityTier||0)>0?'⚡ ':(nextItem.pinned?'📌 ':''))+(nextItem.title||'')) : '播完当前曲目即散场';
    setT('o1Next', nextTxt);
    setT('o3Next', nextItem ? ('下一首：'+nextTxt) : '队列已空');

    var qSigParts=[];
    var maxQ=Math.min(qList.length,8);
    for(var qs=0;qs<maxQ;qs++){ var q0=qList[qs]; qSigParts.push((q0.title||'')+'\u0001'+(q0.requester||'')+'\u0001'+(q0.current?1:0)+(q0.priorityTier||0)+(q0.pinned?1:0)); }
    var qHost=document.getElementById('oQList');
    var qAvailH=0;
    if(qHost && qHost.parentElement && oStyle===0){
      try{
        // 预算取 CSS max-height（只与视口高度相关，不随当前渲染行数收缩），避免「裁行->卡片变矮->下拍再裁行」的反馈递减
        var qc=qHost.parentElement, qcs=window.getComputedStyle(qc), qhEl=qc.querySelector('.outro-sec-head');
        var qcsHost=window.getComputedStyle(qHost);
        var maxH=parseFloat(qcs.maxHeight);
        if(isFinite(maxH) && maxH>0){
          var boxFix=(qcs.boxSizing==='border-box') ? ((parseFloat(qcs.borderTopWidth)||0)+(parseFloat(qcs.borderBottomWidth)||0)+(parseFloat(qcs.paddingTop)||0)+(parseFloat(qcs.paddingBottom)||0)) : 0;
          var headH=qhEl ? qhEl.offsetHeight : 0;
          var mTop=parseFloat(qcsHost.marginTop)||0;
          var innerAvail=maxH-boxFix-headH-mTop;
          if(innerAvail>0) qAvailH=innerAvail;
        }
      }catch(e){}
    }
    var qSig='h'+qAvailH+'|n'+qList.length+'|'+qSigParts.join('\u0002');
    if(qHost && qAvailH>0 && qSig!==outroSigOQ){
      outroSigOQ=qSig;
      qHost.textContent='';
      if(qList.length===0){
        var emp=document.createElement('div');
        emp.className='outro-q-row';
        emp.textContent='队列已空，播完当前曲目即收尾';
        qHost.appendChild(emp);
      } else {
        for(var qi=0;qi<maxQ;qi++){
          var it=qList[qi];
          var row=document.createElement('div');
          row.className='outro-q-row'+(it.current?' cur':'');
          var nm=document.createElement('span');
          nm.className='outro-q-name';
          var pfx=it.current?'♪ ':(((it.priorityTier||0)>0?'⚡ ':(it.pinned?'📌 ':''))+((qi+1)+'. '));
          nm.textContent=pfx+(it.title||'');
          var rq=document.createElement('span');
          rq.className='outro-q-req';
          rq.textContent=it.requester||'';
          row.appendChild(nm); row.appendChild(rq);
          qHost.appendChild(row);
        }
        // 与弹幕列表同源：按卡片可用高度整行预算，超预算尾部行整行省略并尽量保留「… 还有 N 首」汇总行，绝不半行裁切
        var more=document.createElement('div');
        more.className='outro-q-row';
        more.textContent='… 还有 0 首';
        qHost.appendChild(more);
        var qRows=qHost.children;
        var qHeights=[];
        for(var qhi=0;qhi<qRows.length;qhi++) qHeights.push(qRows[qhi].offsetHeight||0);
        var qGap=7;
        try{ var qRg=parseFloat(window.getComputedStyle(qHost).rowGap); if(isFinite(qRg)) qGap=qRg; }catch(e){}
        var moreH=qHeights[qHeights.length-1]||32;
        var budget=qAvailH-2;
        var bestK=-1;
        for(var candK=maxQ;candK>=0;candK--){
          var sumH=0;
          for(var sk=0;sk<candK;sk++) sumH+=qHeights[sk]+(sk>0?qGap:0);
          if(qList.length>candK) sumH+=(candK>0?qGap:0)+moreH;
          if(sumH<=budget){ bestK=candK; break; }
        }
        if(bestK<0){
          // 极端超矮卡片兜底：至少保留最后一条汇总或单行标题，交由 overflow:hidden 裁剪
          bestK=0;
          while(qHost.children.length>bestK) qHost.removeChild(qHost.lastChild);
          qHost.appendChild(more);
          more.textContent='队列共 '+qList.length+' 首';
        } else {
          while(qHost.children.length>bestK) qHost.removeChild(qHost.lastChild);
          if(qList.length>bestK){
            more.textContent='… 还有 '+(qList.length-bestK)+' 首';
            if(more.parentNode!==qHost) qHost.appendChild(more);
          } else {
            if(more.parentNode===qHost) qHost.removeChild(more);
          }
        }
      }
    }
    var q2Parts=[];
    var m2=Math.min(qList.length,5);
    for(var q2i=0;q2i<m2;q2i++){ var q1=qList[q2i]; q2Parts.push((q1.title||'')+'\u0001'+(q1.requester||'')+'\u0001'+(q1.current?1:0)+(q1.priorityTier||0)); }
    var q2Sig=q2Parts.join('\u0002');
    var o2Q=document.getElementById('o2QList');
    if(o2Q && q2Sig!==outroSigO2Q){
      outroSigO2Q=q2Sig;
      o2Q.textContent='';
      for(var i2=0;i2<m2;i2++){
        var it2=qList[i2];
        var r2=document.createElement('div'); r2.className='ot2-qrow';
        var n2=document.createElement('span'); n2.textContent=(it2.current?'♪ ':(((it2.priorityTier||0)>0?'⚡ ':'')))+(it2.title||'');
        var q2=document.createElement('small'); q2.textContent=it2.requester||'';
        r2.appendChild(n2); r2.appendChild(q2); o2Q.appendChild(r2);
      }
      if(m2===0){ var e2=document.createElement('div'); e2.className='ot2-qrow'; e2.textContent='播完当前曲目即收尾'; o2Q.appendChild(e2); }
    }
    var q4Parts=[];
    var m4=Math.min(qList.length,4);
    for(var q4i=0;q4i<m4;q4i++){ var q3=qList[q4i]; q4Parts.push((q3.title||'')+'\u0001'+(q3.requester||'')+'\u0001'+(q3.current?1:0)+(q3.priorityTier||0)); }
    var q4Sig=q4Parts.join('\u0002');
    var o4Q=document.getElementById('o4QList');
    if(o4Q && q4Sig!==outroSigO4Q){
      outroSigO4Q=q4Sig;
      o4Q.textContent='';
      for(var i4=0;i4<m4;i4++){
        var it4=qList[i4];
        var r4=document.createElement('div'); r4.className='ot4-sq';
        var n4=document.createElement('span'); n4.textContent=(it4.current?'♪ ':(((it4.priorityTier||0)>0?'⚡ ':'')))+(it4.title||'');
        var q4=document.createElement('span'); q4.textContent=it4.requester||'';
        r4.appendChild(n4); r4.appendChild(q4); o4Q.appendChild(r4);
      }
      if(m4===0){ var e4=document.createElement('div'); e4.className='ot4-sq'; e4.textContent='播完当前曲目即收尾'; o4Q.appendChild(e4); }
    }
    var q5Parts=[];
    var m5=Math.min(qList.length,4);
    for(var q5i=0;q5i<m5;q5i++){ var q5=qList[q5i]; q5Parts.push((q5.title||'')+'\u0001'+(q5.requester||'')+'\u0001'+(q5.current?1:0)+(q5.priorityTier||0)); }
    var q5Sig=q5Parts.join('\u0002');
    var o5Q=document.getElementById('o5QList');
    if(o5Q && q5Sig!==outroSigO5Q){
      outroSigO5Q=q5Sig;
      o5Q.textContent='';
      for(var i5=0;i5<m5;i5++){
        var it5=qList[i5];
        var r5=document.createElement('div'); r5.className='ot5-qrow';
        var n5=document.createElement('span'); n5.textContent=(it5.current?'♪ ':(((it5.priorityTier||0)>0?'⚡ ':'')))+(it5.title||'');
        var q5r=document.createElement('small'); q5r.textContent=it5.requester||'';
        r5.appendChild(n5); r5.appendChild(q5r); o5Q.appendChild(r5);
      }
      if(m5===0){ var e5=document.createElement('div'); e5.className='ot5-qrow'; e5.textContent='播完当前曲目即收尾'; o5Q.appendChild(e5); }
    }
    var fillSimpleQ=function(hostId, cls, prevSig){
      var m=Math.min(qList.length,4);
      var h=document.getElementById(hostId);
      if(!h) return prevSig;
      var oComp=outroOverlay ? (outroOverlay.getAttribute('data-compact')||'0') : '0';
      var oStyleAttr=outroOverlay ? (outroOverlay.getAttribute('data-ostyle')||'0') : '0';
      var qp=[];
      for(var qi=0;qi<m;qi++){ var qx=qList[qi]; qp.push((qx.title||'')+'\u0001'+(qx.requester||'')+'\u0001'+(qx.current?1:0)+(qx.priorityTier||0)); }
      // 签名只含外部不变量（视口高度 / compact / 当前风格 / 队列内容），不含裁剪后 clientHeight，避免反馈振荡；内容未变时稳态 0 DOM 写
      var sg='vh'+window.innerHeight+'|c'+oComp+'|s'+oStyleAttr+'|'+qp.join('\u0002');
      if(sg===prevSig) return sg;
      h.textContent='';
      for(var ii=0;ii<m;ii++){
        var itx=qList[ii];
        var rx=document.createElement('div'); rx.className=cls;
        var nx=document.createElement('span'); nx.textContent=(itx.current?'♪ ':(((itx.priorityTier||0)>0?'⚡ ':'')))+(itx.title||'');
        var qrx=document.createElement('small'); qrx.textContent=itx.requester||'';
        rx.appendChild(nx); rx.appendChild(qrx); h.appendChild(rx);
      }
      if(m===0){ var ex=document.createElement('div'); ex.className=cls; ex.textContent='播完当前曲目即收尾'; h.appendChild(ex); }
      // 渲染候选行后取 h 当前内容盒底边 limitBottom（循环前算定一次，不随删行后容器高度变化而缩小），按亚像素最后一行 bottom 比较；
      // 仅当最后一行确实越出内容盒底 >0.5px 才整行移除：恰好放下的行 0 误删（修 RA-R2-M1），超预算时才整行省略且无半行裁切、不写内联 maxHeight
      if(h.children.length>1){
        var hcs=window.getComputedStyle(h);
        var availH=h.clientHeight-(parseFloat(hcs.paddingTop)||0)-(parseFloat(hcs.paddingBottom)||0);
        if(availH>16){
          var hr=h.getBoundingClientRect();
          var limitBottom=hr.bottom-(parseFloat(hcs.borderBottomWidth)||0)-(parseFloat(hcs.paddingBottom)||0);
          while(h.children.length>1){
            var lastEl=h.lastElementChild||h.children[h.children.length-1];
            if(!lastEl) break;
            if(lastEl.getBoundingClientRect().bottom<=limitBottom+0.5) break;
            h.removeChild(h.lastChild);
          }
        }
      }
      return sg;
    };
    outroSigO6Q=fillSimpleQ('o6QList', 'ot6-qrow', outroSigO6Q);
    outroSigO7Q=fillSimpleQ('o7QList', 'ot7-qrow', outroSigO7Q);
    outroSigO8Q=fillSimpleQ('o8QList', 'ot8-qrow', outroSigO8Q);
    outroSigO9Q=fillSimpleQ('o9QList', 'ot9-qrow', outroSigO9Q);
    var dms=st.outroDanmaku||[];
    setT('oDmCount', String(dms.length));
    setArrTxt(stc.odmcnt, String(dms.length));
    // 列表展示最近若干条完整弹幕（按面板实际可用高度自适应截取最近可容纳条数，绝不溢出压标题/半行裁切）；徽标为缓存计数（上限 24）
    var dmStart=Math.max(0, dms.length-12);
    var dmHost=document.getElementById('oDmList');
    var dmAvailH=dmHost ? dmHost.clientHeight : 0;
    var dmSigParts=[];
    for(var dsi=dmStart;dsi<dms.length;dsi++){ var ds=dms[dsi]; dmSigParts.push((ds.user||'')+'\u0001'+(ds.text||'')+'\u0001'+(ds.time||'')); }
    var dmSig='h'+dmAvailH+'|'+dmSigParts.join('\u0002');
    if(dmHost && dmAvailH>0 && dmSig!==outroSigODm){
      outroSigODm=dmSig;
      dmHost.textContent='';
      if(dms.length===0){
        var dmEmp=document.createElement('div');
        dmEmp.className='outro-dm-item';
        dmEmp.textContent='等待弹幕飘过…';
        dmHost.appendChild(dmEmp);
      } else {
        for(var di=dmStart;di<dms.length;di++){
          var dm=dms[di];
          var box=document.createElement('div');
          box.className='outro-dm-item';
          if(dm.user){
            var u=document.createElement('span');
            u.className='outro-dm-user';
            u.textContent=dm.user+'：';
            box.appendChild(u);
          }
          var txt=document.createElement('span');
          txt.textContent=dm.text||'';
          box.appendChild(txt);
          if(dm.time){
            var tm=document.createElement('span');
            tm.className='outro-dm-time';
            tm.textContent=dm.time;
            box.appendChild(tm);
          }
          dmHost.appendChild(box);
        }
        // 实测子项布局高度（不受 rotateY 3D 变换影响），自最新向最旧累加，超预算的最旧弹幕整项移除，保证列表上方不溢出
        var dmNodes=dmHost.children;
        var gapPx=8;
        try{ var csRow=parseFloat(window.getComputedStyle(dmHost).rowGap); if(isFinite(csRow)) gapPx=csRow; }catch(e){}
        var heights=[];
        for(var hi=0;hi<dmNodes.length;hi++) heights.push(dmNodes[hi].offsetHeight||0);
        var accH=0, keepFrom=dmNodes.length-1;
        for(var hj=dmNodes.length-1;hj>=0;hj--){
          var addH=heights[hj]+(hj<dmNodes.length-1?gapPx:0);
          if(accH+addH>dmAvailH-4) break;
          accH+=addH;
          keepFrom=hj;
        }
        while(keepFrom>0 && dmHost.firstChild){ dmHost.removeChild(dmHost.firstChild); keepFrom--; }
      }
    }
    var fillSimpleDm=function(hostId, cls, maxN, userFirst){
      var h=document.getElementById(hostId); if(!h) return;
      var hcs=window.getComputedStyle(h);
      var availH=h.clientHeight-(parseFloat(hcs.paddingTop)||0)-(parseFloat(hcs.paddingBottom)||0);
      var justify=hcs.justifyContent||'';
      var start=Math.max(0, dms.length-maxN);
      var parts=[];
      for(var si=start;si<dms.length;si++){ var sd=dms[si]; parts.push((sd.user||'')+'\u0001'+(sd.text||'')); }
      var sig='h'+Math.floor(availH)+'|'+parts.join('\u0002');
      if(outroDmSigs[hostId]===sig) return;
      outroDmSigs[hostId]=sig;
      h.textContent='';
      for(var k=start;k<dms.length;k++){
        var d=dms[k];
        var el=document.createElement('div'); el.className=cls;
        if(userFirst){
          if(d.user){ var b=document.createElement('b'); b.textContent=d.user+' '; el.appendChild(b); }
          el.appendChild(document.createTextNode(d.text||''));
        } else {
          el.appendChild(document.createTextNode((d.text||'')+' '));
          if(d.user){ var b2=document.createElement('b'); b2.textContent=d.user; el.appendChild(b2); }
        }
        h.appendChild(el);
      }
      // 整行预算裁剪：按布局 offsetHeight 与行距累加，超预算从溢出端整行移除（flex-end 顶部溢出则移除最旧首行），绝不残留半行细条
      if(availH>16 && h.children.length>1){
        var gap=parseFloat(hcs.rowGap)||0;
        var heights=[], totalH=0;
        for(var ci=0;ci<h.children.length;ci++){ var ch=h.children[ci].offsetHeight; heights.push(ch); totalH+=ch+(ci>0?gap:0); }
        var fromEnd=(justify.indexOf('flex-end')>=0);
        while(h.children.length>1 && totalH>availH-1){
          if(fromEnd){ h.removeChild(h.firstChild); totalH-=(heights.shift()||0)+gap; }
          else { h.removeChild(h.lastChild); totalH-=(heights.pop()||0)+gap; }
        }
      }
    };
    fillSimpleDm('o1Dm', 'ot1-dm-row', 8, true);
    fillSimpleDm('o2Dm', 'ot2-dm-item', 6, true);
    fillSimpleDm('o3Dm', 'ot3-dm-row', 7, false);
    fillSimpleDm('o4Dm', 'ot4-note', 6, true);
    fillSimpleDm('o5Dm', 'ot5-dm-row', 8, true);
    fillSimpleDm('o6Dm', 'ot6-dm-row', 7, true);
    fillSimpleDm('o7Dm', 'ot7-dm-row', 7, true);
    fillSimpleDm('o8Dm', 'ot8-dm-row', 7, true);
    fillSimpleDm('o9Dm', 'ot9-dm-row', 7, true);
  }

  function apply(st){
    // 页面结构版本握手：页面常量一致时不 reload；只有服务端版本更新时才按版本号 reload 一次
    if(st && st.pageVersion){
      // OBS 某些配置会禁用 sessionStorage；读失败不能让整个页面渲染中断
      var mtPv = null;
      try { mtPv = sessionStorage.getItem('mt_pv'); } catch(e) { mtPv = null; }
      var urlPv = null;
      try { urlPv = new URLSearchParams(location.search).get('pv'); } catch(e) { urlPv = null; }
      if(st.pageVersion !== 31){
        if(mtPv !== String(st.pageVersion) && urlPv !== String(st.pageVersion)){
          try { sessionStorage.setItem('mt_pv', String(st.pageVersion)); } catch(e) {}
          // 保留 ow=compact / align / pet / preview / sc 等参数，只更新 pv/t
          var query = new URLSearchParams(location.search);
          query.set('pv', String(st.pageVersion));
          query.set('t', String(Date.now()));
          location.replace(location.pathname + '?' + query.toString());
        }
        return;
      }
      if(mtPv !== String(st.pageVersion)){ try { sessionStorage.setItem('mt_pv', String(st.pageVersion)); } catch(e) {} }
    }
    var lf=Number(st && st.lyricFontScale); if(!isFinite(lf) || lf<=0) lf=100;
    document.documentElement.style.setProperty('--lyric-scale',(lf/100).toFixed(3));
    var lw=Number(st && st.lyricWidth); if(!isFinite(lw) || lw<=0) lw=480;
    document.documentElement.style.setProperty('--lyric-width',lw+'px');
    var lr=Number(st && st.lyricRadius); if(!isFinite(lr)) lr=18;
    document.documentElement.style.setProperty('--lyric-radius',lr+'px');
    updateSuperChat(st);
    // 点歌提示在两种样式下都要显示（OW 用自己的 toast）
    if(st && st.toast && st.toastId && st.toastId !== lastToast){
      lastToast = st.toastId;
      if(st.style === 3) showToast(st.toast, document.getElementById('owToast'));
      else if(st.style === 4 || (st.style >= 5 && st.style <= 12)) showOverlayToast(st.toast);
      else showToast(st.toast);
    }

    if(document.body){ document.body.classList.toggle('style-vinyl', !!(st && st.style === 4)); document.body.classList.toggle('style-ext', !!(st && st.style >= 5 && st.style <= 12)); }
    if(st && st.outroMode){
      hideOverlayToast();
      applyHudSyncPosition(null);
      wrap.className=''; ow.className=''; vinyl.className=''; if(extStyle) extStyle.className='';
      if(lyricsGlobal) lyricsGlobal.className='hidden';
      if(owQueue){ owQueue.className='hidden'; owQueueSig=''; }
      if(document.body){ document.body.classList.remove('has-small-q','sq-tl','sq-tr','sq-bl','sq-br'); }
      applyOutro(st);
      return;
    }
    applyOutro(null);
    if(st && st.style >= 5 && st.style <= 12){
      wrap.className=''; ow.className=''; vinyl.className='';
      var owToastExt=document.getElementById('owToast');
      if(owToastExt){ owToastExt.classList.remove('on'); owToastExt.textContent=''; }
      applyExtended(st);
    }
    else if(st && st.style === 4){
      wrap.className=''; ow.className=''; if(extStyle) extStyle.className='';
      var owToastEl4=document.getElementById('owToast');
      if(owToastEl4){ owToastEl4.classList.remove('on'); owToastEl4.textContent=''; }
      applyVinyl(st);
    }
    else if(st && st.style === 3){
      hideOverlayToast();
      wrap.className=''; vinyl.className=''; if(extStyle) extStyle.className='';
      ow.className='on';
      applyOw();
    }
    else{
      hideOverlayToast();
      ow.className=''; vinyl.className=''; if(extStyle) extStyle.className='';
      var owToastEl=document.getElementById('owToast');
      owToastEl.classList.remove('on');
      owToastEl.textContent='';
      lastOwTheme=''; lastOwCardKey='';
      applyCard(st);
    }

    // 全局叠层：歌词（Style 1 极简除外）和点歌列表（仅浏览器源）
    updateGlobalLyrics(st);
    updateQueueList(st);
    applyHudSyncPosition(st);
  }

  // 普通卡片：样式 0/2（击杀播报 / 环状毛玻璃）
  function applyCard(st){
    if(!st || !st.show){ wrap.className=''; return; }
    wrap.className='on';
    document.documentElement.style.setProperty('--accent',st.accent||'#FF3B30');
    document.documentElement.style.setProperty('--title',st.titleColor||'#F5F8FC');
    document.documentElement.style.setProperty('--artist',st.artistColor||'#9FB0C6');
    card.style.background='rgba(14,17,23,'+(st.opacity!=null?st.opacity:0.96)+')';
    document.getElementById('tag').textContent=st.playing?'正在播放':'已暂停';
    document.getElementById('tag').style.color=st.playing?(st.accent||'#FF3B30'):'#7C8694';
    document.querySelector('.dot').style.background=st.playing?(st.accent||'#FF3B30'):'#7C8694';
    document.getElementById('title').textContent=st.title||'';
    document.getElementById('artist').textContent=st.artist||'';
    document.getElementById('req').textContent=st.requester?('点歌人：'+st.requester):'';
    document.getElementById('time').textContent=st.hasTimeline?fmt(st.position)+' / '+fmt(st.duration):'';
    var bar=document.getElementById('bar');
    if(st.hasTimeline&&st.duration>0){bar.style.display='block';document.getElementById('fill').style.width=Math.min(100,st.position/st.duration*100)+'%';}
    else{bar.style.display='none';}
    var pv=document.getElementById('prev');
    pv.textContent=st.prevTitle?(st.prevTitle+(st.prevArtist?' — '+st.prevArtist:'')):'—';
    var pc=document.getElementById('prevCard');
    if(st.prevTitle){pc.className='prev on';document.getElementById('prevTitle').textContent=st.prevTitle;document.getElementById('prevArtist').textContent=st.prevArtist||'';}
    else{pc.className='prev';}
    var nr=document.getElementById('nextRow');
    if(st.nextTitle){
      nr.className='nav next on';
      document.getElementById('next').textContent=st.nextTitle+
        (st.queueCount>1?'（队列 '+st.queueCount+'）':'')+
        (st.nextArtist?' — '+st.nextArtist:'');
    }else{nr.className='nav next';}
  }

  function applyLyricVisual(el, nextEl, base, anim, lines, idx, next, pos, before, changed){
    var nextCls = base + ' next';
    if(nextEl) nextEl.className = nextCls;
    if(!el) return;
    if(anim===3){
      if(before || lines.length===0){ el.className=base; el.style.removeProperty('--lyric-fill'); return; }
      var start=Number(lines[idx].t)||0;
      var end=(next<lines.length)?(Number(lines[next].t)||start+1):start+6;
      if(!(end>start)) end=start+6;
      var fill=Math.max(0,Math.min(100,((pos-start)/(end-start))*100));
      el.className=base+' karaoke';
      el.style.setProperty('--lyric-fill',fill.toFixed(1)+'%');
      return;
    }
    el.style.removeProperty('--lyric-fill');
    if(anim===1 || anim===2){
      if(changed){ el.className=base; void el.offsetWidth; }
      el.className=base+(anim===1?' anim-fade':' anim-scroll');
    } else {
      el.className=base;
    }
  }

  // 全局歌词浮层：样式 0/2/4 用；样式 3 用 ow-right 内歌词；样式 1 不显示
  function updateGlobalLyrics(st){
    if(!lyricsGlobal) return;
    var enabled = !!(st && st.lyricsEnabled && st.style !== 1 && st.style !== 3 && !(st.style >= 5 && st.style <= 12) && st.show && (st.lines||[]).length > 0);
    if(!enabled){
      lyricsGlobal.className='hidden'; lastGlLyricKey='';
      if(document.body) document.body.classList.remove('has-vinyl-lyrics');
      return;
    }
    if(document.body) document.body.classList.toggle('has-vinyl-lyrics', st.style === 4);
    lyricsGlobal.className = st.style === 4 ? 'below-vinyl' : 'below-card';
    var lines=st.lines||[];
    var pos=Number(st.position)||0;
    var idx=0;
    for(var i=0;i<lines.length;i++){
      if(lines[i].t <= pos + 0.15){ idx=i; }
      else if(lines[i].t > pos) break;
    }
    var before = lines.length > 0 && pos < (lines[0].t||0);
    var next=idx+1;
    while(next<lines.length && lines[next].t===lines[idx].t) next++;
    var curText = before ? '' : (lines[idx].text||'');
    var nextText = before ? (lines[0].text||'') : ((next<lines.length)?(lines[next].text||''):'');
    glLyric1.textContent = curText;
    glLyric2.textContent = nextText;
    var anim=Number(st.lyricAnimation)||0;
    var key = before ? 'b' : (idx+'|'+(lines[idx].text||''));
    var changed = key !== lastGlLyricKey;
    lastGlLyricKey = key;
    applyLyricVisual(glLyric1, glLyric2, 'gl-lyric', anim, lines, idx, next, pos, before, changed);
  }

  // 全局点歌列表：queueList 在服务端已包含「当前行 + 前 8 首待播」，
  // 每行歌名/点歌人/编号都来自同一行数据，不再混用 st.title/st.requester，避免切歌间隙错位。
  // 当用户显式开启列表但暂无观众点歌时，仍展示当前曲目/默认歌单下一首与空队列提示，避免样式 5..12 叠层完全看不见列表。
  function updateQueueList(st){
    if(!owQueue) return;
    var queueItems = (st && st.queueList) ? st.queueList : [];
    // 440×240 黑胶源 / 480×240 扩展样式小源：只放前 5 条，末行交给「… 还有 N 首」完整展示，避免被 max-height 截半
    var qSmallVinyl = !!(st && st.style === 4 && window.matchMedia && window.matchMedia('(max-height:260px)').matches);
    var qSmallExt = !!(st && st.style >= 5 && st.style <= 12 && window.matchMedia && window.matchMedia('(max-height:300px)').matches);
    var qSmall = qSmallVinyl || qSmallExt;
    // OpenCode hotfix 边界收紧：≤300px 高所有样式（含普通样式 0–3 与黑胶样式 4）统一按矮源截断；≤160px 极矮窗只取前 3 条，防 compact max-height 硬裁半行（修 RA-R129-M1 的 261–300px 缝隙）
    var qSmallTiny = !!(st && window.matchMedia && window.matchMedia('(max-height:300px)').matches);
    // 扩展样式 5–12 在 301–360px 高且 ≤1000px 宽窄源（含 ?ow=compact 典型 900×320 / 640×360）也按紧凑列表截断（修 RA-R129-M2 默认 100% 缩放压卡）
    var qSmallMid = !!(st && st.style >= 5 && st.style <= 12 && window.matchMedia && window.matchMedia('(min-height:301px) and (max-height:360px) and (max-width:1000px)').matches);
    var qSmallAll = qSmall || qSmallTiny || qSmallMid;
    var qSmallTake = (window.innerHeight && window.innerHeight <= 160) ? 3 : 5;
    var renderItems = qSmallAll ? queueItems.slice(0, qSmallTake) : queueItems;
    // ?ow=compact 仅在守望先锋模式（样式 3）下隐藏点歌列表，切到其他样式时恢复显示
    var qVisible = !!(st && st.queueListEnabled && !(owCompact && st.style === 3));
    var qCorner = (st && st.queueListCorner) || 'tr';
    var qScale = Number(st && st.queueListScale);
    if(!isFinite(qScale) || qScale <= 0) qScale = 1;

    var pendingRendered = 0;
    for(var c=0; c<renderItems.length; c++){ if(!renderItems[c].current) pendingRendered++; }
    var qTotal = Number(st && st.pendingQueueCount);
    if(!isFinite(qTotal) || qTotal < pendingRendered) qTotal = pendingRendered;

    var isEmptyQueue = queueItems.length === 0;
    var emptyShow = isEmptyQueue && !!(st && st.show && st.title);
    var emptyTitle = emptyShow ? (st.title || '') : '';
    var emptyPlat = emptyShow ? (st.currentPlatform || '') : '';
    var emptyNext = isEmptyQueue && st && st.nextTitle ? st.nextTitle : '';

    // 用 JSON 数组序列化做签名，避免歌名/昵称里含 |、~ 等分隔符造成签名碰撞不刷新；qSmall 跨阈值变化也触发重排
    var qSigParts = [qVisible, qCorner, qScale.toFixed(3), qTotal, qSmallAll, qSmallTake, emptyShow, emptyTitle, emptyPlat, emptyNext];
    for(var qi=0; qi<queueItems.length; qi++){
      qSigParts.push(queueItems[qi].current?1:0, queueItems[qi].title||'', queueItems[qi].requester||'',
                     queueItems[qi].platform||'', queueItems[qi].pinned?1:0, queueItems[qi].priorityTier||0);
    }
    var qSig = JSON.stringify(qSigParts);
    if(qSig === owQueueSig) return;
    owQueueSig = qSig;

    if(!qVisible){
      owQueue.className = 'hidden';
      if(document.body){
        document.body.classList.remove('has-small-q','sq-tl','sq-tr','sq-bl','sq-br');
      }
      return;
    }
    if(document.body){
      document.body.classList.remove('sq-tl','sq-tr','sq-bl','sq-br');
      document.body.classList.add('has-small-q','sq-'+qCorner);
    }
    owQueue.className = 'q-' + qCorner;
    owQueue.style.setProperty('--q-scale', qScale);
    owQueue.style.width = (340 * qScale) + 'px';
    owQueueRows.textContent = '';

    if(isEmptyQueue){
      owQueueTitle.textContent = '播放列表 · 暂无点歌';
      if(emptyShow){
        var curRow=document.createElement('div'); curRow.className='q-row q-current';
        var curIdx=document.createElement('span'); curIdx.className='q-idx'; curIdx.textContent='▶';
        var curName=document.createElement('span'); curName.className='q-name'; curName.textContent=emptyTitle;
        var curWho=document.createElement('span'); curWho.className='q-who'; curWho.textContent=emptyPlat || '默认播放';
        curRow.appendChild(curIdx); curRow.appendChild(curName); curRow.appendChild(curWho);
        owQueueRows.appendChild(curRow);
      }
      if(emptyNext){
        var nxtRow=document.createElement('div'); nxtRow.className='q-row';
        var nxtIdx=document.createElement('span'); nxtIdx.className='q-idx'; nxtIdx.textContent='▸';
        var nxtName=document.createElement('span'); nxtName.className='q-name'; nxtName.textContent=emptyNext;
        var nxtWho=document.createElement('span'); nxtWho.className='q-who'; nxtWho.textContent='默认歌单';
        nxtRow.appendChild(nxtIdx); nxtRow.appendChild(nxtName); nxtRow.appendChild(nxtWho);
        owQueueRows.appendChild(nxtRow);
      }
      var hintRow=document.createElement('div'); hintRow.className='q-row q-empty';
      var hintName=document.createElement('span'); hintName.className='q-name';
      hintName.textContent = emptyShow ? '发「点歌 歌名」即可加入队列' : '队列空闲 · 发「点歌 歌名」点播';
      hintRow.appendChild(hintName);
      owQueueRows.appendChild(hintRow);
      return;
    }

    owQueueTitle.textContent = '播放列表' + (qTotal > 0 ? ' · 待播 ' + qTotal + ' 首' : '');

    var pendingNo = 1;
    for(var ri=0; ri<renderItems.length; ri++){
      var it = renderItems[ri];
      var isCur = !!it.current;
      var row=document.createElement('div');
      row.className = 'q-row' + (isCur ? ' q-current' : '') + (it.pinned ? ' q-pinned' : '');
      var idxSpan=document.createElement('span'); idxSpan.className='q-idx';
      idxSpan.textContent = isCur ? '▶' : (pendingNo++ + '.');
      var name=document.createElement('span'); name.className='q-name';
      name.textContent = (it.pinned ? '📌 ' : (it.priorityTier > 0 ? '⚡ ' : '')) + (it.title || '');
      var qp=it.platform || '';
      var qr=it.requester || '';
      var who=document.createElement('span'); who.className='q-who';
      who.textContent = (qp ? qp + ' · ' : '') + qr;
      row.appendChild(idxSpan); row.appendChild(name); row.appendChild(who);
      owQueueRows.appendChild(row);
    }
    var pendingShown = pendingNo - 1;
    if(qTotal > pendingShown){
      var more=document.createElement('div'); more.className='q-row';
      var mname=document.createElement('span'); mname.className='q-name'; mname.textContent='… 还有 ' + (qTotal - pendingShown) + ' 首';
      more.appendChild(mname); owQueueRows.appendChild(more);
    }
  }

  // fetch 带 2.5s 超时：OBS 休眠/断流时半开连接会把 busy 卡死
  function fetchJson(url){
    var ctrl = window.AbortController ? new AbortController() : null;
    var timer = ctrl ? setTimeout(function(){ ctrl.abort(); }, 2500) : null;
    var opts = ctrl ? { signal: ctrl.signal } : {};
    return fetch(url, opts).then(function(r){
      return r.json();
    }).then(function(data){
      if(timer) clearTimeout(timer);
      return data;
    }, function(e){
      if(timer) clearTimeout(timer);
      throw e;
    });
  }

  var owBusy=false;
  var owBooted=false;
  function applyOw(){
    if(owBusy) return;
    owBusy=true;
    var req = '/lyrics/state?v=31' + (owBooted ? '' : '&boot=1') + '&t=' + Date.now();
    owBooted = true;
    fetchJson(req).then(function(st){
      owBusy=false;
      if(!st || st.style !== 3){ ow.className=''; return; }

      var theme = st.theme || 'siamese';
      if(!Object.prototype.hasOwnProperty.call(owThemeNames, theme)) theme = 'siamese';

      var accent = owFestAccent[theme] || st.accent || '#8fb8ff';
      if(!/^#[0-9a-f]{6}$/i.test(accent)) accent = '#8fb8ff';

      // 对位微调：圆环直径 / 中心 Y（托盘「样式 → 守望先锋对位微调」）
      var ring=Number(st.ringSize); if(!isFinite(ring)) ring=104; ring=Math.max(80,Math.min(140,ring));
      var ringY=Number(st.ringY); if(!isFinite(ringY)) ringY=925; ringY=Math.max(820,Math.min(1020,ringY));
      var urlPet=/[?&]pet=(-?\d+)/.exec(location.search);
      var petOffset=urlPet?Number(urlPet[1]):Number(st.petOffset); if(!isFinite(petOffset)) petOffset=20; petOffset=Math.max(-80,Math.min(80,petOffset)); owPetOffset=petOffset;
      owStage.style.setProperty('--ow-ring', ring+'px');
      owStage.style.setProperty('--ow-ring-bottom', (1080 - ringY - ring/2)+'px');
      owRingPx = ring; owRingY = ringY;
      layoutCat(theme);

      // 卡片背景透明度跟随「背景透明度」设置（与普通卡片一致）
      var op = Number(st.opacity);
      if(!isFinite(op)) op = 0.96;
      op = Math.max(0.05, Math.min(1, op));
      var cardKey = op + '|' + accent;
      if(cardKey !== lastOwCardKey){
        lastOwCardKey = cardKey;
        var bg = 'rgba(14,17,23,' + op + ')';
        var shadow = '0 0 0 1px rgba(255,255,255,.10),0 0 0 1px ' + hexA(accent, 0.16) +
                     ',0 10px 26px rgba(0,0,0,' + (0.38 * op).toFixed(2) + ')';
        owLeft.style.background = bg;
        owRight.style.background = bg;
        owLeft.style.boxShadow = shadow;
        owRight.style.boxShadow = shadow;
      }
      owStage.style.setProperty('--accent', accent);
      owHalo.style.boxShadow = '0 0 18px ' + hexA(accent, 0.30);
      var tagColor = hexA(accent, 0.85);
      var tagList = ow.querySelectorAll('.ow-tag');
      for(var t=0;t<tagList.length;t++) tagList[t].style.color = tagColor;
      owTitle.style.color = st.titleColor || '#eaf2ff';
      owArtist.style.color = st.artistColor || '#a9bcd3';

      var lyricsOn = !!st.lyricsEnabled;
      var hasLyrics=lyricsOn && !!st.show && (st.lines||[]).length>0;
      var hasPrev=!!(st.prevTitle||st.prevArtist);
      owLeft.classList.toggle('hidden', !st.title);
      // 没歌词时右侧不消失，降级成浅色「上一首」卡片
      owRight.classList.toggle('hidden', !st.title && !hasPrev);
      owRight.classList.toggle('fallback', !hasLyrics);
      owLyricWrap.classList.toggle('hidden', !hasLyrics);
      owFallback.classList.toggle('hidden', hasLyrics);
      if(!hasLyrics){
        owFallbackTag.textContent = hasPrev ? '上一首' : (lyricsOn ? '暂无歌词' : '歌词已关闭');
        owPrevTitle.textContent = hasPrev ? (st.prevTitle||'') : (lyricsOn ? '当前歌曲暂无歌词' : '');
        owPrevArtist.textContent = hasPrev ? (st.prevArtist||'') : '';
        owLyric1.textContent=''; owLyric2.textContent=''; owNext.textContent='';
        owLyric1.className='ow-lyric'; owLyric2.className='ow-lyric next';
        owLyric1.style.removeProperty('--lyric-fill');
        lastOwLyricKey='';
      }

      owTag.textContent = st.playing ? '正在播放' : '已暂停';
      if(st.currentPlatform) owTag.textContent += ' · ' + st.currentPlatform;
      if(owLyricTag) owLyricTag.textContent = '当前歌词' + (st.show && !st.hasTimeline ? ' · 外部播放器（无进度）' : '');
      if(st.requester) owTag.textContent += ' · 点歌人 ' + st.requester;
      owTitle.textContent = st.title || '';
      owArtist.textContent = st.artist || '';

      if(theme !== lastOwTheme){
        lastOwTheme = theme;
        owDeco.innerHTML = '';
        layoutCat(theme);
        ensureCatMetrics(theme);
        var icons = hasKey(owFestIcons, theme) ? owFestIcons[theme] : null;
        if(icons){
          owPet.classList.add('hidden');
          if(owPetImg) owPetImg.removeAttribute('src');
          if(owPetTail){ owPetTail.removeAttribute('src'); owPetTail.style.display='none'; }
          for(var k=0;k<icons.length;k++){
            var d=document.createElement('span');
            d.textContent=icons[k][0];
            d.style.transform='translate(-50%,-50%) translate('+icons[k][1]+'px,'+icons[k][2]+'px)';
            owDeco.appendChild(d);
          }
        } else {
          var baseUrl = owThemeAsset(theme, 'base');
          var tailUrl = owThemeAsset(theme, 'tail');
          var fallbackUrl = owThemeUrl(theme);
          if(!baseUrl || !fallbackUrl){
            owPet.classList.add('hidden');
            if(owPetImg) owPetImg.removeAttribute('src');
            if(owPetTail){ owPetTail.removeAttribute('src'); owPetTail.style.display='none'; }
          } else {
            owPet.setAttribute('data-pet-theme', theme);
            if(owPetImg && owPetImg.getAttribute('src') !== baseUrl){
              owPet.classList.add('hidden');
              owPetRetry=0;
              owPetImg.onload=function(){ if(lastOwTheme===theme){ owPet.classList.remove('hidden'); owPetRetry=0; } };
              owPetImg.onerror=function(){
                // 新分层素材缺失时退回单图（不显示尾巴层）
                if(owPetTail) owPetTail.style.display='none';
                if(owPetImg.getAttribute('src') !== fallbackUrl){
                  owPetImg.src=fallbackUrl;
                  return;
                }
                owPet.classList.add('hidden');
                if(owPetRetry<2){ owPetRetry++; setTimeout(function(){ if(lastOwTheme===theme) owPetImg.src=fallbackUrl+'&r='+owPetRetry; },2500); }
              };
              owPetImg.src = baseUrl;
            } else {
              owPet.classList.remove('hidden');
            }
            if(owPetTail){
              owPetTail.style.display='';
              owPetTail.onerror=function(){
                owPetTail.style.display='none';
                if(fallbackUrl && owPetImg && owPetImg.getAttribute('src') !== fallbackUrl) owPetImg.src=fallbackUrl;
              };
              if(owPetTail.getAttribute('src') !== tailUrl) owPetTail.src = tailUrl;
            }
          }
        }
      }
      owMeta.textContent = '守望先锋 · 主题：' + (owThemeNames[theme] || theme);

      var beatEpoch=Number(st.beatEpochMs)||0;
      // 有新鲜鼓点就跟随（兼容没有 SMTC 会话的外部播放器）；否则仅在应用报告播放时跟随
      var bpm=(st.playing || (beatEpoch && Date.now()-beatEpoch < 1200)) ? (Number(st.bpm)||0) : 0;
      if(bpm!==owBpm || Math.abs(beatEpoch-owBeatEpoch)>80){
        owBpm=bpm; owBeatEpoch=beatEpoch;
        if(owPet) owPet.style.setProperty('--ow-breathe-dur', (bpm>=55 && bpm<=190) ? (120000/bpm/1000).toFixed(2)+'s' : '');
        scheduleOwBeat();
      }

      var pe=Number(st.petEventId)||0;
      if(!owBaseDone){ owBaseDone=true; lastOwPetEvent=pe; }
      else if(pe && pe!==lastOwPetEvent){
        lastOwPetEvent=pe;
        var petAt=Date.parse(st.petEventAt||'');
        if(!isFinite(petAt) || Date.now()-petAt < 5000){
          var kind = st.petEvent || 'gift';
          if(['up','request','skip','voteskip','kill','follow'].indexOf(kind) < 0) kind='gift';
          owPetReact(kind);
          if(kind==='kill') showToast('⚔ 击杀！', document.getElementById('owToast'));
          else if(st.petEventText) showToast(st.petEventText, document.getElementById('owToast'));
        }
      }

      var hasTl=!!st.hasTimeline && Number(st.duration)>0;
      var owBarEl=owFill ? owFill.parentElement : null;
      var owTimeEl=owPos ? owPos.parentElement : null;
      if(owBarEl) owBarEl.style.display = hasTl ? 'block' : 'none';
      if(owTimeEl) owTimeEl.style.display = hasTl ? 'flex' : 'none';
      if(hasTl){
        var p = Math.min(1, Math.max(0, (Number(st.position)||0)/Number(st.duration)));
        owFill.style.width = (p*100).toFixed(1) + '%';
        owPos.textContent = fmt(st.position||0);
        owDur.textContent = fmt(st.duration||0);
      } else {
        owFill.style.width = '0%';
        owPos.textContent = '';
        owDur.textContent = '';
      }

      if(!hasLyrics) return;

      var lines=st.lines;
      var pos=st.position||0;
      var before=pos < (lines[0].t||0);
      var idx=0;
      for(var i=0;i<lines.length;i++){
        // 同一时间戳可能有多行（原文/翻译）：只取组内第一行
        if((lines[i].t||0) <= pos && (i===0 || lines[i].t !== lines[i-1].t)) idx=i;
      }
      var next=idx+1;
      while(next<lines.length && lines[next].t===lines[idx].t) next++;
      owLyric1.textContent = before ? '' : (lines[idx].text||'');
      owLyric2.textContent = before ? (lines[0].text||'') : ((next<lines.length)?(lines[next].text||''):'');
      var owAnim=Number(st.lyricAnimation)||0;
      var owKey = before ? 'b' : (idx+'|'+(lines[idx].text||''));
      var owChanged = owKey !== lastOwLyricKey;
      lastOwLyricKey = owKey;
      applyLyricVisual(owLyric1, owLyric2, 'ow-lyric', owAnim, lines, idx, next, pos, before, owChanged);
      owNext.textContent = st.nextTitle ? ('下一首：' + st.nextTitle + (st.nextArtist ? ' · ' + st.nextArtist : '')) : '';
    }).catch(function(){ owBusy=false; });
  }

  var tickBusy=false;
  function tick(){
    if(tickBusy) return;
    tickBusy=true;
    fetchJson('/state?t='+Date.now()).then(function(st){ tickBusy=false; apply(st); }).catch(function(){ tickBusy=false; });
  }
  var preview=location.search.indexOf('preview=1')>=0;
  if(preview){
    apply({show:true,playing:true,title:'预览模式：叠加层工作正常',artist:'Music Toppin',hasTimeline:true,position:15,duration:200,prevTitle:'',prevArtist:'',nextTitle:'示例：下一首',nextArtist:'',queueCount:1,toast:'',toastId:0});
  }else{
    tick(); setInterval(tick,400);
  }
})();
</script>
</body>
</html>";

    /// <summary>
    /// 视频小窗：OBS 里再加一个「浏览器源」指向 /video。
    /// 平时透明；点歌点到 B 站视频时，这里用小窗播放（静音，声音仍走应用自己的播放器）。
    /// 它只存在于浏览器源里，所以主播自己的桌面上不会出现，只有直播画面里能看到。
    /// </summary>
    /// <summary>测试用：主叠加层页面模板。</summary>
    internal static string PageHtml { get { return Page; } }
    internal static string VideoPageHtml { get { return GetVideoPageHtml(); } }

    private static string GetVideoPageHtml()
    {
        return VideoPage.Replace("__VPV__", OverlayState.PageVersion.ToString());
    }

    /// <summary>识别来自 /video 小窗页本身的 /state 轮询 Referer（兼容升级后尚未刷新 HTML 的旧版 /video 页面）。</summary>
    internal static bool IsVideoPageReferer(string referer)
    {
        if (string.IsNullOrWhiteSpace(referer)) return false;
        Uri uri;
        if (!Uri.TryCreate(referer, UriKind.Absolute, out uri)) return false;
        if (!uri.IsLoopback) return false;
        return string.Equals(uri.AbsolutePath, "/video", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsClientDisconnected(System.Net.Sockets.Socket socket)
    {
        if (socket == null) return false;
        try
        {
            return socket.Poll(0, System.Net.Sockets.SelectMode.SelectRead) && socket.Available == 0;
        }
        catch { return true; }
    }

    private const string CheckPage = @"<!DOCTYPE html>
<html lang=""zh-CN"">
<head>
<meta charset=""utf-8"">
<title>Music Toppin · 分辨率自检</title>
<style>
  html,body{margin:0;height:100%;background:#10131a;color:#e8eef7;font-family:'Microsoft YaHei UI',sans-serif;display:flex;align-items:center;justify-content:center;}
  .box{padding:26px 30px;border-radius:14px;background:#1a1f2a;max-width:900px;box-shadow:0 10px 40px rgba(0,0,0,.5);}
  h1{font-size:20px;margin:0 0 10px;font-weight:700;}
  .big{font-size:44px;font-weight:700;margin:6px 0 12px;color:#8fb8ff;}
  .tip{font-size:16px;line-height:1.65;color:#ffb454;}
  .tip.ok{color:#5ad07a;}
  small{display:block;margin-top:12px;font-size:12.5px;line-height:1.6;color:#9fb0c6;}
</style>
</head>
<body>
<div class=""box"">
  <h1>Music Toppin · 浏览器源分辨率自检</h1>
  <div class=""big"" id=""size"">…</div>
  <div class=""tip"" id=""tip"">检测中…</div>
  <small id=""extra""></small>
</div>
<script>
  var w=innerWidth,h=innerHeight,dpr=devicePixelRatio||1;
  var compact=location.search.indexOf('compact')>=0;
  document.getElementById('size').textContent=w+' × '+h+'  (DPR '+dpr+')';
  var tip=document.getElementById('tip');
  if(compact){
    if(w>=860&&w<=940&&h>=280){
      tip.className='tip ok';
      tip.textContent='✅ 紧凑源分辨率正常（推荐 900×320；调过圆环位置/尺寸时用 900×390），直接拖到大招圆环上对齐即可。';
    }else{
      tip.textContent='⚠️ 紧凑源建议「宽度 / 高度」= 900 / 320（调过圆环位置/尺寸时 900×390；当前 '+w+'×'+h+'），否则对齐会偏。';
    }
  }else if(w>=1800&&h>=950){
    tip.className='tip ok';
    tip.textContent='✅ 渲染分辨率正常，守望先锋模式可以直接使用。';
  }else{
    tip.textContent='⚠️ 当前浏览器源只有 '+w+'×'+h+' 像素。铺满 1920×1080 画布会被放大发糊：改成 1920 / 1080；守望先锋模式也可用紧凑源（?ow=compact，900×320）。';
  }
  document.getElementById('extra').textContent='视频小窗源建议 480×270；经典/环状桌面样式约 400×320；守望先锋紧凑源 900×320（调过圆环对位时 900×390）。直播姬：添加素材 → 浏览器，在属性里改宽度/高度。';
</script>
</body>
</html>";

    private const string VideoPage = @"<!DOCTYPE html>
<html lang=""zh-CN"">
<head>
<meta charset=""utf-8"">
<title>Music Toppin Video</title>
<style>
  html,body{margin:0;padding:0;width:100%;height:100%;background:transparent;overflow:hidden;}
  #stage{position:absolute;left:0;top:0;width:100%;height:100%;display:none;border-radius:12px;overflow:hidden;
    box-sizing:border-box;background:transparent;border:1px solid rgba(255,255,255,.14);box-shadow:0 12px 40px rgba(0,0,0,.55);}
  #stage.on{display:block;}
  #player{width:100%;height:100%;border:0;display:block;object-fit:contain;background:transparent;}
  #fallback{width:100%;height:100%;border:0;display:none;background:#000;}
</style>
</head>
<body>
<div id=""stage"">
  <video id=""player"" playsinline preload=""auto""></video>
  <iframe id=""fallback"" allow=""autoplay; fullscreen"" allowfullscreen></iframe>
</div>
<script>
(function(){
  var stage=document.getElementById('stage');
  var player=document.getElementById('player');
  var fallback=document.getElementById('fallback');
  var VIDEO_PAGE_VERSION=__VPV__;
  var current='';
  var currentBv='';
  var currentSound=true;
  var currentVideoQn=64;
  var vCtx=null,vSrc=null,vGain=null,vLim=null,vVolPct=100,vGainFail=false,vGainPending=false;
  function setupVideoChain(ctx){
    var src=ctx.createMediaElementSource(player);
    var gain=ctx.createGain(); gain.gain.value=1;
    var lim=ctx.createWaveShaper();
    var curve=new Float32Array(2049),T=0.75,C=0.95;
    for(var i=0;i<curve.length;i++){
      var x=(i/(curve.length-1))*2-1,ax=Math.abs(x),sg=x<0?-1:1;
      curve[i]=ax<=T?x:sg*(T+(C-T)*(1-Math.exp(-(ax-T)/(C-T))));
    }
    lim.curve=curve; lim.oversample='2x';
    src.connect(gain); gain.connect(lim); lim.connect(ctx.destination);
    vCtx=ctx; vSrc=src; vGain=gain; vLim=lim;
    player.volume=1;
  }
  function ensureVideoGain(){
    if(vCtx&&vGain) return true;
    if(vGainFail||vGainPending) return false;
    try{
      var AC=window.AudioContext||window.webkitAudioContext; if(!AC){vGainFail=true;return false;}
      var ctx=new AC();
      if(ctx.state==='running'){ setupVideoChain(ctx); return true; }
      // 只有 AudioContext 真正 running 后才绑定 createMediaElementSource（永久改道）；
      // 未 running / resume 被拒时保持 <video> 直连输出，避免把小窗整路变无声。
      vGainPending=true;
      var p;
      try{p=ctx.resume();}catch(e){p=null;}
      if(!p||!p.then){ vGainPending=false; vGainFail=true; try{ctx.close();}catch(e){} return false; }
      p.then(function(){
        vGainPending=false;
        if(vVolPct<=100){ try{ctx.close();}catch(e){} return; }
        if(ctx.state==='running'){ try{ setupVideoChain(ctx); vGain.gain.value=vVolPct/100; }catch(e){ vGainFail=true; } }
        else { vGainFail=true; try{ctx.close();}catch(e){} }
      },function(){ vGainPending=false; vGainFail=true; try{ctx.close();}catch(e){} });
      return false;
    }catch(e){
      vGainPending=false; vGainFail=true; return false;
    }
  }
  function applyVideoVolume(pct){
    var v=Math.max(0,Math.min(200,Number(pct)));
    if(!isFinite(v)) v=100;
    vVolPct=v;
    if(v>100){
      if(ensureVideoGain()){
        player.volume=1;
        vGain.gain.value=v/100;
        if(vCtx.state==='suspended'){try{vCtx.resume().catch(function(){});}catch(e){}}
      }else{
        player.volume=Math.min(1,v/100);
      }
    }else if(vCtx&&vGain){
      player.volume=1;
      vGain.gain.value=v/100;
      if(vCtx.state==='suspended'&&currentSound){try{vCtx.resume().catch(function(){});}catch(e){}}
    }else{
      player.volume=v/100;
    }
  }
  function checkPageVersion(st){
    if(!st||!st.pageVersion) return false;
    var mtPv=null; try{mtPv=sessionStorage.getItem('mt_video_pv');}catch(e){mtPv=null;}
    var urlPv=null; try{urlPv=new URLSearchParams(location.search).get('vpv');}catch(e){urlPv=null;}
    if(st.pageVersion!==VIDEO_PAGE_VERSION){
      if(mtPv!==String(st.pageVersion)&&urlPv!==String(st.pageVersion)){
        try{sessionStorage.setItem('mt_video_pv',String(st.pageVersion));}catch(e){}
        var q=new URLSearchParams(location.search);
        q.set('vpv',String(st.pageVersion));
        q.set('t',String(Date.now()));
        location.replace(location.pathname+'?'+q.toString());
      }
      return true;
    }
    if(mtPv!==String(st.pageVersion)){try{sessionStorage.setItem('mt_video_pv',String(st.pageVersion));}catch(e){}}
    return false;
  }
  function fitStage(){
    // 按视频真实宽高比缩放到浏览器源内，留白保持透明，避免 letterbox 黑边
    var vw=player.videoWidth||0, vh=player.videoHeight||0;
    if(!vw||!vh) return;
    var W=window.innerWidth||480, H=window.innerHeight||270;
    var scale=Math.min(W/vw,H/vh);
    var w=Math.max(1,Math.round(vw*scale));
    var h=Math.max(1,Math.round(vh*scale));
    stage.style.width=w+'px';
    stage.style.height=h+'px';
    stage.style.left=Math.round((W-w)/2)+'px';
    stage.style.top=Math.round((H-h)/2)+'px';
  }
  function resetStage(){
    stage.style.left='0px';
    stage.style.top='0px';
    stage.style.width='100%';
    stage.style.height='100%';
  }
  player.addEventListener('loadedmetadata',fitStage);
  window.addEventListener('resize',fitStage);
  function hideFallback(){
    fallback.style.display='none';
    fallback.removeAttribute('src');
    player.style.display='block';
  }
  function showFallback(){
    if(!currentBv) return;
    resetStage();
    fallback.src='https://player.bilibili.com/player.html?bvid='+encodeURIComponent(currentBv)+
      '&p=1&autoplay=1&muted='+(currentSound?'0':'1')+'&danmaku=0&high_quality='+(currentVideoQn>=64?'1':'0')+'&qn='+currentVideoQn+'&as_wide=1';
    fallback.style.display='block';
    player.style.display='none';
  }
  player.addEventListener('error', showFallback);
  var stallTimer=null;
  function clearStall(){ if(stallTimer){clearTimeout(stallTimer);stallTimer=null;} }
  function armStall(){ clearStall(); stallTimer=setTimeout(function(){ if(player.readyState<3) showFallback(); },15000); }
  player.addEventListener('waiting',armStall);
  player.addEventListener('stalled',armStall);
  player.addEventListener('playing',clearStall);
  player.addEventListener('canplay',clearStall);
  player.addEventListener('pause',clearStall);
  function apply(st){
    if(st&&st.videoQuality) currentVideoQn=Number(st.videoQuality)||64;
    if(checkPageVersion(st)) return;
    if(st&&typeof st.videoVolume==='number') applyVideoVolume(st.videoVolume);
    var bv=st.videoBvid||'';
    var sound=!!st.videoSound;
    var key=bv+(sound?'|1':'|0')+'|'+(st.videoNonce||0);
    if(key===current) return;
    current=key;
    currentBv=bv;
    currentSound=sound;
    if(!bv){stage.className='';resetStage();try{player.pause();}catch(e){}player.removeAttribute('src');player.load();hideFallback();return;}
    stage.className='on';
    resetStage();
    hideFallback();
    player.muted=!sound;
    applyVideoVolume(vVolPct);
    player.src='/video/stream?bvid='+encodeURIComponent(bv)+'&qn='+(currentVideoQn||64);
    var p=player.play();
    if(p&&p.catch)p.catch(function(){});
  }
  var tickBusy=false;
  function tick(){
    if(tickBusy) return;
    tickBusy=true;
    var ctrl=window.AbortController?new AbortController():null;
    var timer=ctrl?setTimeout(function(){try{ctrl.abort();}catch(e){}},5000):null;
    var done=function(){if(timer)clearTimeout(timer);tickBusy=false;};
    fetch('/state?from=video&t='+Date.now(),ctrl?{signal:ctrl.signal}:{})
      .then(function(r){return r.json();})
      .then(function(st){done();apply(st);},function(){done();});
  }
  if(location.search.indexOf('debug=1')>=0){
    setInterval(function(){
      document.title='rs='+player.readyState+' t='+player.currentTime.toFixed(1)+' vw='+player.videoWidth+' err='+(player.error?player.error.code:'-');
    },500);
  }
  var preview=location.search.indexOf('preview=1')>=0;
  if(preview){
    stage.className='on';
  }else{
    tick();setInterval(tick,600);
  }
})();
</script>
</body>
</html>";

    public void Dispose()
    {
        _running = false;
        try { _listener?.Stop(); } catch { }
        _listener = null;

        List<Thread> threads;
        List<TcpClient> clients;
        lock (_videoStreamThreadsLock)
        {
            threads = _videoStreamThreads.ToList();
            clients = _videoStreamClients.ToList();
        }

        // 主动关闭活跃流 socket，使 100ms 等待循环在下次醒来时立即感知退出；Join 用总预算而非逐个累加（B-M4）
        foreach (var c in clients)
        {
            try { c.Close(); } catch { }
        }

        var sw = Stopwatch.StartNew();
        foreach (var t in threads)
        {
            var remain = 1500 - (int)sw.ElapsedMilliseconds;
            if (remain <= 0) break;
            try { t.Join(remain); } catch { }
        }

        foreach (var c in clients)
        {
            try { c.Dispose(); } catch { }
        }
    }
}