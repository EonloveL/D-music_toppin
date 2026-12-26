using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace MusicToppin;

internal enum RemoteRole
{
    None = 0,
    Admin = 1, // 房管链接：仅查看 / 代点歌 / 单曲队列调整
    Host = 2   // 主机链接：全部遥控权限
}

internal sealed class RemoteLanAddress
{
    public string Ip = "";
    public string InterfaceName = "";
    public bool HasGateway;

    public string DisplayText => string.IsNullOrWhiteSpace(InterfaceName)
        ? Ip
        : (Ip + " (" + InterfaceName + (HasGateway ? " · 推荐" : "") + ")");

    public override string ToString() => DisplayText;
}

internal static class RemoteTokens
{
    // 192 bit CSPRNG → 32 位 base64url 字符，远高于 PRD >=128 bit 要求
    public const int TokenByteLength = 24;

    public static string Generate()
    {
        var bytes = new byte[TokenByteLength];
        using (var rng = new RNGCryptoServiceProvider())
        {
            rng.GetBytes(bytes);
        }
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public static bool IsValidFormat(string token)
    {
        if (string.IsNullOrEmpty(token) || token.Length < 22 || token.Length > 128) return false;
        for (var i = 0; i < token.Length; i++)
        {
            var c = token[i];
            var ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                     (c >= '0' && c <= '9') || c == '-' || c == '_';
            if (!ok) return false;
        }
        return true;
    }

    /// <summary>恒定时间字符串比较，防止时序侧信道泄露 token。</summary>
    public static bool FixedTimeEquals(string a, string b)
    {
        if (a == null || b == null) return false;
        var ba = Encoding.UTF8.GetBytes(a);
        var bb = Encoding.UTF8.GetBytes(b);
        var len = Math.Max(ba.Length, bb.Length);
        var diff = ba.Length ^ bb.Length;
        for (var i = 0; i < len; i++)
        {
            var xa = i < ba.Length ? ba[i] : (byte)0;
            var xb = i < bb.Length ? bb[i] : (byte)0;
            diff |= xa ^ xb;
        }
        return diff == 0 && ba.Length > 0;
    }
}

internal static class RemoteNetworkHelper
{
    /// <summary>严格 RFC1918 私有 IPv4：仅 10.0.0.0/8、172.16.0.0/12、192.168.0.0/16。</summary>
    public static bool IsPrivateIpv4(IPAddress addr)
    {
        if (addr == null || addr.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = addr.GetAddressBytes();
        if (b[0] == 10) return true;
        if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
        if (b[0] == 192 && b[1] == 168) return true;
        return false;
    }

    public static bool IsPrivateIpv4(string ip)
    {
        IPAddress addr;
        return IPAddress.TryParse((ip ?? "").Trim(), out addr) && IsPrivateIpv4(addr);
    }

    public static List<RemoteLanAddress> ListLanIpv4Addresses()
    {
        var list = new List<RemoteLanAddress>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni == null || ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                IPInterfaceProperties props;
                try { props = ni.GetIPProperties(); }
                catch { continue; }

                var hasGateway = false;
                if (props.GatewayAddresses != null)
                {
                    foreach (var gw in props.GatewayAddresses)
                    {
                        if (gw != null && gw.Address != null &&
                            gw.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !IPAddress.Any.Equals(gw.Address))
                        {
                            hasGateway = true;
                            break;
                        }
                    }
                }

                if (props.UnicastAddresses == null) continue;
                foreach (var ua in props.UnicastAddresses)
                {
                    if (ua == null || ua.Address == null) continue;
                    if (!IsPrivateIpv4(ua.Address)) continue;
                    var ip = ua.Address.ToString();
                    if (!seen.Add(ip)) continue;
                    list.Add(new RemoteLanAddress
                    {
                        Ip = ip,
                        InterfaceName = ni.Name ?? "",
                        HasGateway = hasGateway
                    });
                }
            }
        }
        catch { }

        // 有默认网关优先，其次按 192.168 / 10 / 172 顺序稳定排列
        list.Sort((a, b) =>
        {
            var g = b.HasGateway.CompareTo(a.HasGateway);
            if (g != 0) return g;
            return string.Compare(a.Ip, b.Ip, StringComparison.Ordinal);
        });
        return list;
    }

    public static string PickPreferredIp(List<RemoteLanAddress> candidates, string savedIp)
    {
        if (candidates == null || candidates.Count == 0) return "";
        if (!string.IsNullOrWhiteSpace(savedIp))
        {
            var found = candidates.Find(x => string.Equals(x.Ip, savedIp.Trim(), StringComparison.Ordinal));
            if (found != null) return found.Ip;
        }
        return candidates[0].Ip;
    }
}

/// <summary>无常驻 Timer 的滑动时间窗限流器（随请求惰性清理）。</summary>
internal sealed class RemoteRateLimiter
{
    public const int ReadLimit = 10;
    public static readonly TimeSpan ReadWindow = TimeSpan.FromSeconds(1);

    public const int WriteLimit = 10;
    public static readonly TimeSpan WriteWindow = TimeSpan.FromSeconds(5);

    public const int AuthFailLimit = 5;
    public static readonly TimeSpan AuthFailWindow = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan AuthLockoutDuration = TimeSpan.FromSeconds(60);

    private readonly object _sync = new object();
    private readonly Dictionary<string, List<DateTime>> _readHits = new Dictionary<string, List<DateTime>>(StringComparer.Ordinal);
    private readonly Dictionary<string, List<DateTime>> _writeHits = new Dictionary<string, List<DateTime>>(StringComparer.Ordinal);
    private readonly Dictionary<string, List<DateTime>> _authFails = new Dictionary<string, List<DateTime>>(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTime> _lockedUntilUtc = new Dictionary<string, DateTime>(StringComparer.Ordinal);
    private int _ops;

    public bool IsLockedOut(string ip, DateTime utcNow, out int retryAfterSeconds)
    {
        retryAfterSeconds = 0;
        var key = ip ?? "";
        lock (_sync)
        {
            DateTime until;
            if (_lockedUntilUtc.TryGetValue(key, out until))
            {
                if (utcNow < until)
                {
                    retryAfterSeconds = Math.Max(1, (int)Math.Ceiling((until - utcNow).TotalSeconds));
                    return true;
                }
                _lockedUntilUtc.Remove(key);
            }
            return false;
        }
    }

    public bool RecordAuthFailure(string ip, DateTime utcNow)
    {
        var key = ip ?? "";
        lock (_sync)
        {
            LazyPrune(utcNow);
            var list = GetOrCreate(_authFails, key);
            PruneOlderThan(list, utcNow - AuthFailWindow);
            list.Add(utcNow);
            if (list.Count >= AuthFailLimit)
            {
                _lockedUntilUtc[key] = utcNow + AuthLockoutDuration;
                list.Clear();
                return true;
            }
            return false;
        }
    }

    public bool TryAllowRead(string ip, DateTime utcNow)
    {
        var key = ip ?? "";
        lock (_sync)
        {
            LazyPrune(utcNow);
            var list = GetOrCreate(_readHits, key);
            PruneOlderThan(list, utcNow - ReadWindow);
            if (list.Count >= ReadLimit) return false;
            list.Add(utcNow);
            return true;
        }
    }

    public bool TryAllowWrite(string tokenKey, string ip, DateTime utcNow)
    {
        var key = (tokenKey ?? "") + "|" + (ip ?? "");
        lock (_sync)
        {
            LazyPrune(utcNow);
            var list = GetOrCreate(_writeHits, key);
            PruneOlderThan(list, utcNow - WriteWindow);
            if (list.Count >= WriteLimit) return false;
            list.Add(utcNow);
            return true;
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _readHits.Clear();
            _writeHits.Clear();
            _authFails.Clear();
            _lockedUntilUtc.Clear();
            _ops = 0;
        }
    }

    private static List<DateTime> GetOrCreate(Dictionary<string, List<DateTime>> map, string key)
    {
        List<DateTime> list;
        if (!map.TryGetValue(key, out list))
        {
            list = new List<DateTime>();
            map[key] = list;
        }
        return list;
    }

    private static void PruneOlderThan(List<DateTime> list, DateTime cutoff)
    {
        var removeCount = 0;
        while (removeCount < list.Count && list[removeCount] < cutoff) removeCount++;
        if (removeCount > 0) list.RemoveRange(0, removeCount);
    }

    private void LazyPrune(DateTime utcNow)
    {
        if (++_ops % 64 != 0) return;
        PruneMap(_readHits, utcNow - ReadWindow);
        PruneMap(_writeHits, utcNow - WriteWindow);
        PruneMap(_authFails, utcNow - AuthFailWindow);
        var expired = new List<string>();
        foreach (var kv in _lockedUntilUtc)
            if (utcNow >= kv.Value) expired.Add(kv.Key);
        foreach (var k in expired) _lockedUntilUtc.Remove(k);
    }

    private static void PruneMap(Dictionary<string, List<DateTime>> map, DateTime cutoff)
    {
        var empty = new List<string>();
        foreach (var kv in map)
        {
            PruneOlderThan(kv.Value, cutoff);
            if (kv.Value.Count == 0) empty.Add(kv.Key);
        }
        foreach (var k in empty) map.Remove(k);
    }
}

internal sealed class RemoteQueueEntry
{
    public string Id = "";
    public int Index; // 1-based 待播序号
    public string Name = "";
    public string Requester = "";
    public string Platform = "";
    public bool Pinned;
    public int PriorityTier;
    public bool Resolving;
}

/// <summary>手机端只读状态白名单快照（严禁包含 token / cookie / 路径 / 音视频直链 / 堆栈）。</summary>
internal sealed class RemoteStateSnapshot
{
    public bool LiveConnected;
    public long LiveRoomId;
    public int LiveStatus; // 0=未开播/未知, 1=直播中, 2=轮播
    public int DanmakuCount;
    public string LastResult = "";

    public bool HasTrack;
    public string Title = "";
    public string Artist = "";
    public string Requester = "";
    public string Platform = "";
    public bool OwnPlayback;
    public bool Playing;
    public bool UserPaused;
    public bool CanPause;
    public bool CanReplay;
    public bool HasTimeline;
    public double Position;
    public double Duration;

    public int Volume;
    public int Style;
    public string StyleName = "";
    public int PlaylistMode;
    public bool OutroMode;
    public int OutroStyle;
    public bool OutroCurtainClosed;
    public bool HudVisible;
    public bool CanToggleHud;

    public List<RemoteQueueEntry> Queue = new List<RemoteQueueEntry>();
    public List<string> RecentDanmaku = new List<string>();

    public static string StyleLabel(int style)
    {
        return HudStyleInfo.GetName(style);
    }

    public static bool CanPausePlayback(bool hasOwnAudio, bool isBilibiliVideo, bool hasActiveSession)
    {
        if (!hasActiveSession) return false;
        if (isBilibiliVideo) return false;
        return hasOwnAudio;
    }

    public string ToJson(RemoteRole role)
    {
        var isHost = role == RemoteRole.Host;
        var sb = new StringBuilder(1024);
        sb.Append('{');
        sb.Append("\"ok\":true");
        AppendStr(sb, "role", isHost ? "host" : "admin");
        AppendStr(sb, "roleLabel", isHost ? "主机" : "房管");
        sb.Append(",\"caps\":{");
        sb.Append("\"request\":true");
        sb.Append(",\"queueManage\":true");
        sb.Append(",\"queueClear\":").Append(isHost ? "true" : "false");
        sb.Append(",\"playback\":").Append(isHost ? "true" : "false");
        sb.Append(",\"volume\":").Append(isHost ? "true" : "false");
        sb.Append(",\"style\":").Append(isHost ? "true" : "false");
        sb.Append(",\"hud\":").Append(isHost ? "true" : "false");
        sb.Append(",\"playlistMode\":").Append(isHost ? "true" : "false");
        sb.Append(",\"outro\":").Append(isHost ? "true" : "false");
        sb.Append('}');

        sb.Append(",\"live\":{");
        sb.Append("\"connected\":").Append(LiveConnected ? "true" : "false");
        sb.Append(",\"roomId\":").Append(LiveRoomId);
        sb.Append(",\"status\":").Append(LiveStatus);
        sb.Append(",\"danmakuCount\":").Append(DanmakuCount);
        AppendStr(sb, "lastResult", LastResult ?? "", true);
        sb.Append('}');

        sb.Append(",\"now\":{");
        sb.Append("\"hasTrack\":").Append(HasTrack ? "true" : "false");
        AppendStr(sb, "title", Title ?? "", true);
        AppendStr(sb, "artist", Artist ?? "", true);
        AppendStr(sb, "requester", Requester ?? "", true);
        AppendStr(sb, "platform", Platform ?? "", true);
        sb.Append(",\"own\":").Append(OwnPlayback ? "true" : "false");
        sb.Append(",\"playing\":").Append(Playing ? "true" : "false");
        sb.Append(",\"paused\":").Append(UserPaused ? "true" : "false");
        sb.Append(",\"canPause\":").Append((isHost && CanPause) ? "true" : "false");
        sb.Append(",\"canReplay\":").Append((isHost && CanReplay) ? "true" : "false");
        sb.Append(",\"hasTimeline\":").Append(HasTimeline ? "true" : "false");
        sb.Append(",\"position\":").Append(Position.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        sb.Append(",\"duration\":").Append(Duration.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        sb.Append('}');

        sb.Append(",\"queue\":[");
        if (Queue != null)
        {
            for (var i = 0; i < Queue.Count; i++)
            {
                var q = Queue[i];
                if (q == null) continue;
                if (i > 0) sb.Append(',');
                sb.Append('{');
                AppendStr(sb, "id", q.Id ?? "", false);
                sb.Append(",\"index\":").Append(q.Index);
                AppendStr(sb, "name", q.Name ?? "", true);
                AppendStr(sb, "requester", q.Requester ?? "", true);
                AppendStr(sb, "platform", q.Platform ?? "", true);
                sb.Append(",\"pinned\":").Append(q.Pinned ? "true" : "false");
                sb.Append(",\"priorityTier\":").Append(Math.Max(0, Math.Min(2, q.PriorityTier)));
                sb.Append(",\"resolving\":").Append(q.Resolving ? "true" : "false");
                sb.Append('}');
            }
        }
        sb.Append(']');

        sb.Append(",\"danmaku\":[");
        if (RecentDanmaku != null)
        {
            for (var i = 0; i < RecentDanmaku.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Json.Escape(RecentDanmaku[i] ?? ""));
            }
        }
        sb.Append(']');

        sb.Append(",\"controls\":{");
        sb.Append("\"volume\":").Append(Math.Max(0, Math.Min(100, Volume)));
        sb.Append(",\"style\":").Append(HudStyleInfo.Clamp(Style));
        AppendStr(sb, "styleName", string.IsNullOrEmpty(StyleName) ? StyleLabel(Style) : StyleName, true);
        var plMode = Math.Max(0, Math.Min(2, PlaylistMode));
        sb.Append(",\"playlistMode\":").Append(plMode);
        AppendStr(sb, "playlistModeName", OutroPolicy.PlaylistModeLabel(plMode), true);
        sb.Append(",\"outroMode\":").Append(OutroMode ? "true" : "false");
        var os = OutroPolicy.ClampOutroStyle(OutroStyle);
        sb.Append(",\"outroStyle\":").Append(os);
        AppendStr(sb, "outroStyleName", OutroPolicy.OutroStyleLabel(os), true);
        sb.Append(",\"outroCurtainClosed\":").Append(OutroCurtainClosed ? "true" : "false");
        sb.Append(",\"hudVisible\":").Append(HudVisible ? "true" : "false");
        sb.Append(",\"canToggleHud\":").Append((isHost && CanToggleHud) ? "true" : "false");
        sb.Append('}');

        sb.Append('}');
        return sb.ToString();
    }

    internal static void AppendStr(StringBuilder sb, string key, string value, bool leadingComma = true)
    {
        if (leadingComma) sb.Append(',');
        sb.Append('"').Append(key).Append("\":").Append(Json.Escape(value ?? ""));
    }
}

internal sealed class RemoteActionResult
{
    public int StatusCode = 200;
    public bool Ok;
    public string Message = "";

    public static RemoteActionResult Success(string message) => new RemoteActionResult { StatusCode = 200, Ok = true, Message = message ?? "已完成" };
    public static RemoteActionResult Fail(int statusCode, string message) => new RemoteActionResult { StatusCode = statusCode, Ok = false, Message = message ?? "操作失败" };

    public string ToJson()
    {
        var sb = new StringBuilder();
        sb.Append("{\"ok\":").Append(Ok ? "true" : "false");
        RemoteStateSnapshot.AppendStr(sb, Ok ? "message" : "error", Message ?? "", true);
        sb.Append('}');
        return sb.ToString();
    }
}

internal sealed class RemoteActionInput
{
    public string Route = "";
    public string Query = "";
    public string ItemId = "";
    public int Direction; // -1 上移, +1 下移
    public int Volume;
    public int Style;
    public int PlaylistMode;
    public bool OutroEnabled;
    public int OutroStyle;
    public bool OutroCurtainClosed;
    public bool Confirmed;
    public bool Visible;
    // 服务端填充（非客户端 JSON 字段）：用于阻止超时/关闭/换 token 后的排队动作继续生效
    internal int ServerGeneration;
    internal DateTime DeadlineUtc;
}

internal static class RemoteValidation
{
    private static readonly Regex ForbiddenRequestCommand = new Regex(
        @"^(?:切歌(?:\s*(?:第\s*\d{1,3}\s*首|\d{1,3}\s*首?))?|(?:撤回|取消|删歌|删除|撤销|remove|del)(?:\s+.+)?|(?:sp|spotify)\s+.+)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>手机端「代点歌」只允许点歌，不消费切歌/撤回/Spotify 等指令。</summary>
    public static bool IsForbiddenRequestQuery(string raw)
    {
        var t = (raw ?? "").Trim();
        if (t.Length == 0) return false;
        return ForbiddenRequestCommand.IsMatch(t);
    }

    public static bool IsHostOnlyRoute(string route)
    {
        switch (route)
        {
            case "/api/action/queue/clear":
            case "/api/action/playback/prev":
            case "/api/action/playback/next":
            case "/api/action/playback/replay":
            case "/api/action/playback/pause":
            case "/api/action/playback/resume":
            case "/api/action/volume":
            case "/api/action/style":
            case "/api/action/hud":
            case "/api/action/playlist/mode":
            case "/api/action/outro":
            case "/api/action/outro/style":
            case "/api/action/outro/curtain":
                return true;
            default:
                return false;
        }
    }

    public static bool IsActionRoute(string route)
    {
        switch (route)
        {
            case "/api/action/request":
            case "/api/action/queue/move":
            case "/api/action/queue/promote":
            case "/api/action/queue/remove":
                return true;
            default:
                return IsHostOnlyRoute(route);
        }
    }

    public static bool ValidateSongQuery(string raw, out string cleaned, out string error)
    {
        cleaned = "";
        error = "";
        var s = (raw ?? "").Trim();
        if (s.Length == 0)
        {
            error = "请输入要代点的歌名或指令";
            return false;
        }
        if (s.Length > 100)
        {
            error = "点歌内容不能超过 100 个字符";
            return false;
        }
        for (var i = 0; i < s.Length; i++)
        {
            if (char.IsControl(s[i]))
            {
                error = "点歌内容不能包含换行或控制字符";
                return false;
            }
        }
        cleaned = s;
        return true;
    }

    public static bool ParseActionBody(string route, string jsonBody, out RemoteActionInput input, out string error)
    {
        input = new RemoteActionInput { Route = route };
        error = "";

        JsonValue root = null;
        if (!string.IsNullOrWhiteSpace(jsonBody))
        {
            if (ExceedsNestingDepth(jsonBody, 8))
            {
                error = "请求 JSON 嵌套层级过深";
                return false;
            }
            try
            {
                root = Json.Parse(jsonBody);
            }
            catch
            {
                error = "请求 JSON 格式无效";
                return false;
            }
            if (root == null || root.Kind != JsonKind.Object)
            {
                error = "请求体必须是 JSON 对象";
                return false;
            }
        }
        else if (route == "/api/action/request" || route == "/api/action/queue/move" ||
                 route == "/api/action/queue/promote" || route == "/api/action/queue/remove" ||
                 route == "/api/action/volume" || route == "/api/action/style" || route == "/api/action/hud" ||
                 route == "/api/action/playlist/mode" || route == "/api/action/outro" || route == "/api/action/outro/style" ||
                 route == "/api/action/outro/curtain")
        {
            error = "请求体不能为空";
            return false;
        }

        switch (route)
        {
            case "/api/action/request":
                var qNode = root["query"];
                if (qNode == null || qNode.Kind != JsonKind.String) { error = "缺少字符串字段 query"; return false; }
                string cleaned;
                if (!ValidateSongQuery(qNode.AsString, out cleaned, out error)) return false;
                input.Query = cleaned;
                return true;

            case "/api/action/queue/move":
                var idNode = root["id"];
                var dirNode = root["dir"];
                if (idNode == null || idNode.Kind != JsonKind.String || string.IsNullOrWhiteSpace(idNode.AsString))
                { error = "缺少队列项 id"; return false; }
                if (dirNode == null || dirNode.Kind != JsonKind.Number)
                { error = "缺少方向 dir（up/down 或 -1/1）"; return false; }
                int dVal;
                if (!TryReadStrictInt(dirNode, out dVal) || (dVal != -1 && dVal != 1))
                { error = "移动方向仅支持 -1（上移）或 1（下移）"; return false; }
                input.ItemId = idNode.AsString.Trim();
                input.Direction = dVal;
                return true;

            case "/api/action/queue/promote":
            case "/api/action/queue/remove":
                var itemNode = root["id"];
                if (itemNode == null || itemNode.Kind != JsonKind.String || string.IsNullOrWhiteSpace(itemNode.AsString))
                { error = "缺少队列项 id"; return false; }
                input.ItemId = itemNode.AsString.Trim();
                return true;

            case "/api/action/volume":
                var vNode = root["value"];
                int vol;
                if (vNode == null || !TryReadStrictInt(vNode, out vol) || vol < 0 || vol > 100)
                { error = "音量必须是 0–100 的整数"; return false; }
                input.Volume = vol;
                return true;

            case "/api/action/style":
                var sNode = root["value"];
                int style;
                if (sNode == null || !TryReadStrictInt(sNode, out style) || style < 0 || style > HudStyleInfo.MaxStyle)
                { error = "样式编号必须是 0–" + HudStyleInfo.MaxStyle + " 的整数"; return false; }
                input.Style = style;
                return true;

            case "/api/action/hud":
                var visNode = root["visible"];
                if (visNode == null || visNode.Kind != JsonKind.Bool)
                { error = "visible 必须是布尔值"; return false; }
                input.Visible = visNode.AsBool;
                return true;

            case "/api/action/playlist/mode":
                var pmNode = root["value"];
                int pm;
                if (pmNode == null || !TryReadStrictInt(pmNode, out pm) || pm < 0 || pm > 2)
                { error = "轮播模式必须是 0–2 的整数"; return false; }
                input.PlaylistMode = pm;
                return true;

            case "/api/action/outro":
                var enNode = root["enabled"];
                var cfNode = root["confirm"];
                if (enNode == null || enNode.Kind != JsonKind.Bool)
                { error = "enabled 必须是布尔值"; return false; }
                if (cfNode == null || cfNode.Kind != JsonKind.Bool || !cfNode.AsBool)
                { error = "切换下播感谢模式需要二次确认"; return false; }
                input.OutroEnabled = enNode.AsBool;
                input.Confirmed = true;
                return true;

            case "/api/action/outro/style":
                var osNode = root["value"];
                int osVal;
                if (osNode == null || !TryReadStrictInt(osNode, out osVal) || osVal < 0 || osVal >= OutroPolicy.OutroStyleCount)
                { error = "下播风格必须是 0–" + (OutroPolicy.OutroStyleCount - 1) + " 的整数"; return false; }
                input.OutroStyle = osVal;
                return true;

            case "/api/action/outro/curtain":
                var cNode = root["closed"];
                if (cNode == null || cNode.Kind != JsonKind.Bool)
                { error = "closed 必须是布尔值"; return false; }
                input.OutroCurtainClosed = cNode.AsBool;
                return true;

            default:
                return true;
        }
    }

    private static bool ExceedsNestingDepth(string json, int maxDepth)
    {
        var depth = 0;
        var inStr = false;
        var escape = false;
        for (var i = 0; i < json.Length; i++)
        {
            var c = json[i];
            if (inStr)
            {
                if (escape) escape = false;
                else if (c == '\\') escape = true;
                else if (c == '"') inStr = false;
                continue;
            }
            if (c == '"') inStr = true;
            else if (c == '{' || c == '[')
            {
                depth++;
                if (depth > maxDepth) return true;
            }
            else if (c == '}' || c == ']')
            {
                if (depth > 0) depth--;
            }
        }
        return false;
    }

    private static bool TryReadStrictInt(JsonValue node, out int value)
    {
        value = 0;
        if (node == null || node.Kind != JsonKind.Number) return false;
        var num = node.AsDouble;
        if (double.IsNaN(num) || double.IsInfinity(num)) return false;
        if (Math.Abs(num - Math.Truncate(num)) > 0.0) return false;
        if (num < int.MinValue || num > int.MaxValue) return false;
        value = (int)num;
        return true;
    }
}
