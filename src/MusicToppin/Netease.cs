using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace MusicToppin;

/// <summary>
/// 网易云取流（游客身份）。2026-11 实测：
///   /api/search/get/web       搜索，带 UA + Referer + os=pc Cookie 即可，不需要 weapi 加密
///   /api/song/enhance/player/url?br=320000   拿 320k 直链（有的歌返回 code=404 表示无版权/要登录）
///   /song/media/outer/url     兜底，302 到 128k 直链；无版权时 302 到 music.163.com/404
/// 取不到就返回 null，由队列跳到下一首。
/// </summary>
internal static class Netease
{
    private const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    private const string Referer = "https://music.163.com/";
    private const string ClientAppVer = "3.1.22";
    private const string GuestCookie = "os=pc; appver=" + ClientAppVer;
    private const string EapiKey = "e82ckenh8dichen8";
    private const string EapiUrlPath = "/api/song/enhance/player/url/v1";
    private const string EapiEndpoint = "https://interface.music.163.com/eapi/song/enhance/player/url/v1";

    /// <summary>最近一次取流失败的细化原因（供提示文案展示，纯内存诊断态）。</summary>
    internal static volatile string LastFailureHint = "";

    // 仅供离线单元测试注入模拟响应，生产环境全为 null（单测在 finally 中全部还原）
    internal static Func<string, bool, string> EapiLevelHook = null;        // (level, bypassProxy) -> raw JSON / null(传输失败)
    internal static Func<long, string> LegacyPlayerJsonHook = null;          // songid -> raw JSON / null(传输失败)
    internal static Func<long, TimeSpan, string> OuterUrlHook = null;        // (songid, duration) -> audio URL / null
    internal static Func<bool> SystemProxyActiveHook = null;                 // 强制返回系统代理是否启用
    internal static Func<string, List<Candidate>> SearchHook = null;         // 关键词搜索候选（避免测试触网）
    internal static Func<long, Candidate> LookupHook = null;                 // ID 单曲详情（避免测试触网）

    /// <summary>登录后的 cookie（空 = 游客，只能放免费曲）。</summary>
    private static string _cookie = "";

    public static string Cookie
    {
        get { return _cookie; }
        set
        {
            _cookie = value ?? "";
            LoginValid = null;
        }
    }

    private static volatile int _loginValid; // 0 = 未校验/网络失败，1 = 有效，2 = 已失效

    /// <summary>最近一次账号校验结果：null = 未校验/网络失败，true = 有效，false = 已失效/游客。</summary>
    public static bool? LoginValid
    {
        get
        {
            var value = _loginValid;
            return value == 0 ? (bool?)null : value == 1;
        }
        set
        {
            _loginValid = !value.HasValue ? 0 : (value.Value ? 1 : 2);
        }
    }

    public static bool IsLoggedIn
    {
        get { return !string.IsNullOrWhiteSpace(_cookie); }
    }

    /// <summary>自动路由用：有 cookie 且没有明确失效才认为可用。</summary>
    public static bool IsUsable
    {
        get { return IsLoggedIn && LoginValid != false; }
    }

    private const int MaxCandidates = 5;

    private static string CookieHeader(string cookie = null)
    {
        return BuildCookieHeader(string.IsNullOrWhiteSpace(cookie) ? Cookie : cookie);
    }

    /// <summary>
    /// 规范化 Cookie 头：固定注入 os=pc; appver=3.1.22 并去重；
    /// 已携带有效 MUSIC_U 时剔除匿名游客 MUSIC_A，避免登录态被游客令牌遮蔽降级为 30 秒试听。
    /// </summary>
    internal static string BuildCookieHeader(string cookie)
    {
        if (string.IsNullOrWhiteSpace(cookie)) return GuestCookie;

        var ordered = new List<string>();
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var parts = cookie.Split(';');
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i].Trim();
            if (part.Length == 0) continue;
            var eq = part.IndexOf('=');
            if (eq <= 0) continue;
            var key = CanonicalCookieKey(part.Substring(0, eq).Trim());
            var val = StripCookieQuotes(part.Substring(eq + 1).Trim());
            if (key.Length == 0 || val.Length == 0) continue;
            if (!values.ContainsKey(key)) ordered.Add(key);
            values[key] = val;
        }

        string musicU;
        var hasMusicU = values.TryGetValue("MUSIC_U", out musicU) && !string.IsNullOrWhiteSpace(musicU);

        var sb = new StringBuilder();
        sb.Append(GuestCookie);
        for (var i = 0; i < ordered.Count; i++)
        {
            var key = ordered[i];
            if (string.Equals(key, "os", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(key, "appver", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(key, "osver", StringComparison.OrdinalIgnoreCase))
                continue;
            if (hasMusicU && string.Equals(key, "MUSIC_A", StringComparison.OrdinalIgnoreCase))
                continue;
            sb.Append("; ").Append(key).Append('=').Append(values[key]);
        }
        return sb.ToString();
    }

    private static string CanonicalCookieKey(string key)
    {
        if (string.Equals(key, "MUSIC_U", StringComparison.OrdinalIgnoreCase)) return "MUSIC_U";
        if (string.Equals(key, "MUSIC_A", StringComparison.OrdinalIgnoreCase)) return "MUSIC_A";
        if (string.Equals(key, "__csrf", StringComparison.OrdinalIgnoreCase)) return "__csrf";
        if (string.Equals(key, "NMTID", StringComparison.OrdinalIgnoreCase)) return "NMTID";
        return key;
    }

    private static string StripCookieQuotes(string val)
    {
        if (val != null && val.Length >= 2 && val[0] == '"' && val[val.Length - 1] == '"')
            return val.Substring(1, val.Length - 2).Trim();
        return val;
    }

    internal static string ExtractCookieValue(string cookie, string key)
    {
        if (string.IsNullOrWhiteSpace(cookie) || string.IsNullOrWhiteSpace(key)) return "";
        var parts = cookie.Split(';');
        var found = "";
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i].Trim();
            var eq = part.IndexOf('=');
            if (eq <= 0) continue;
            var k = CanonicalCookieKey(part.Substring(0, eq).Trim());
            if (!string.Equals(k, CanonicalCookieKey(key), StringComparison.OrdinalIgnoreCase)) continue;
            var v = StripCookieQuotes(part.Substring(eq + 1).Trim());
            if (v.Length > 0) found = v;
        }
        return found;
    }

    internal sealed class AccountProbe
    {
        public bool? Valid;
        public string Nickname = "";
    }

    /// <summary>用指定 cookie 查账号；同时区分「确定未登录」和「网络失败」。</summary>
    internal static AccountProbe ProbeAccount(string cookie)
    {
        var json = Get("https://music.163.com/api/nuser/account/get", cookie);
        return json == null ? null : ParseAccount(json);
    }

    internal static AccountProbe ParseAccount(string json)
    {
        var root = SafeParse(json);
        if (root == null) return null;

        var profile = root["profile"];
        var nickname = profile != null && profile["nickname"] != null ? (profile["nickname"].AsString ?? "") : "";
        bool? valid = !string.IsNullOrWhiteSpace(nickname)
            ? true
            : (root["code"] != null && root["code"].AsInt == 200 ? (bool?)false : null);

        return new AccountProbe { Valid = valid, Nickname = nickname };
    }

    /// <summary>用指定 cookie 查账号（播放器检查会用另一份会话试探，不污染全局状态）。</summary>
    public static string CheckAccount(string cookie)
    {
        var probe = ProbeAccount(cookie);
        return probe != null && !string.IsNullOrWhiteSpace(probe.Nickname) ? probe.Nickname : null;
    }

    /// <summary>搜索/详情里的一条候选。</summary>
    internal sealed class Candidate
    {
        public long Id;
        public string Name = "";
        public string Artist = "";
        public TimeSpan Duration = TimeSpan.Zero;
        public int Fee;
        public string CoverUrl = "";
    }

    public static ResolvedSong Resolve(SongRequest request)
    {
        string ignored;
        return Resolve(request, out ignored, CancellationToken.None);
    }

    internal static ResolvedSong Resolve(SongRequest request, out string failureHint, CancellationToken cancellationToken = default)
    {
        failureHint = "";
        LastFailureHint = "";
        if (request == null || string.IsNullOrWhiteSpace(request.Query)) return null;

        var candidates = new List<Candidate>();

        long id;
        if (request.IsId && long.TryParse(request.Query.Trim(), out id) && id > 0)
        {
            var single = LookupHook != null ? LookupHook(id) : LookupById(id);
            if (single != null) candidates.Add(single);
        }
        else
        {
            var rawQuery = request.Query.Trim();
            var rawList = SearchHook != null ? SearchHook(rawQuery) : Search(rawQuery);
            if (rawList != null)
                candidates.AddRange(SongMatchRanker.Rank(rawQuery, rawList, c => c.Name, c => c.Artist));
        }

        if (candidates.Count == 0)
        {
            Logger.Write("netease: no candidate for " + request.Query);
            return null;
        }

        // 搜索第一名经常是翻唱/直播版，拿不到流就换下一个；候选间聚合保留首个非空具体原因，不被后续 "" / 404 抹掉
        var tried = 0;
        var bestHint = "";
        foreach (var candidate in candidates)
        {
            if (cancellationToken.IsCancellationRequested) return null;
            if (tried++ >= MaxCandidates) break;

            string candHint;
            bool candAllTransportFailed;
            var song = ResolveByIdCore(candidate.Id, candidate.Name, candidate.Artist, candidate.Duration, candidate.Fee, candidate.CoverUrl,
                                       out candHint, out candAllTransportFailed, cancellationToken);
            if (song != null)
            {
                LastFailureHint = "";
                return song;
            }

            bestHint = MergeFailureHint(bestHint, candHint);
            // -460 风控或本候选所有端点全部传输失败（网络整体不通）时立即止损，不对后续候选继续连打
            if (bestHint.IndexOf("-460", StringComparison.Ordinal) >= 0 || candAllTransportFailed)
                break;

            Logger.Write("netease: unavailable " + candidate.Id + " " + candidate.Name);
        }

        failureHint = bestHint;
        LastFailureHint = bestHint;
        return null;
    }

    internal static string MergeFailureHint(string current, string candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate)) return current ?? "";
        if (string.IsNullOrWhiteSpace(current)) return candidate;
        var curRisk = current.IndexOf("-460", StringComparison.Ordinal) >= 0;
        var candRisk = candidate.IndexOf("-460", StringComparison.Ordinal) >= 0;
        if (candRisk && !curRisk) return candidate;
        // 非风控候选保留首个非空原因（候选已按相关度排序，最贴合用户目标）
        return current;
    }

    // ---- 取流 ----

    public static ResolvedSong ResolveById(long id, string title, string artist, TimeSpan duration, int fee = -1, string coverUrl = "")
    {
        string ignoredHint;
        bool ignoredTf;
        return ResolveByIdCore(id, title, artist, duration, fee, coverUrl, out ignoredHint, out ignoredTf, CancellationToken.None);
    }

    public static ResolvedSong ResolveById(long id, string title, string artist, TimeSpan duration, int fee, string coverUrl, out string failureHint)
    {
        bool ignoredTf;
        return ResolveByIdCore(id, title, artist, duration, fee, coverUrl, out failureHint, out ignoredTf, CancellationToken.None);
    }

    internal static ResolvedSong ResolveByIdCore(
        long id, string title, string artist, TimeSpan duration, int fee, string coverUrl,
        out string failureHint, out bool allTransportFailed, CancellationToken cancellationToken = default)
    {
        failureHint = "";
        allTransportFailed = false;
        LastFailureHint = "";
        if (id <= 0 || cancellationToken.IsCancellationRequested) return null;

        var fetch = FetchBestPlayerUrl(id, cancellationToken);
        allTransportFailed = !fetch.GotAnyResponse;
        var info = fetch.Best;
        var url = info != null && info.IsPlayable ? info.Url : null;

        if (string.IsNullOrEmpty(url) && !cancellationToken.IsCancellationRequested)
        {
            // 恢复基线 outer 兜底口径：只看 detailFee 与 legacy v0 自身响应，绝不被 EAPI 某档 Trial 标记误禁 outer；
            // 明确 -460 风控或全端点传输失败时不追加 OuterUrl 空等/撞风控（outer 内部仍有 LooksLikePreview 体积防线）
            var rootRisk460 = info != null && info.RootCode == -460;
            if (ShouldTryOuterUrl(fee, fetch.Legacy, duration, IsUsable, rootRisk460, fetch.GotAnyResponse))
                url = OuterUrl(id, duration);
        }

        if (string.IsNullOrEmpty(url))
        {
            if (cancellationToken.IsCancellationRequested) return null;
            var effectiveFee = info != null && info.Fee > 0 ? info.Fee : fee;
            var reason = FormatPlayFailureReason(info, fee, IsUsable, IsLoggedIn, LoginValid);
            failureHint = reason ?? "";
            LastFailureHint = failureHint;
            Logger.Write(
                "netease: resolve failed id=" + id +
                " fee=" + effectiveFee +
                " rootCode=" + (info != null ? info.RootCode : 0) +
                " code=" + (info != null ? info.Code : 0) +
                " trial=" + (info != null && info.Trial) +
                " payed=" + (info != null ? info.Payed : 0) +
                " br=" + (info != null ? info.Bitrate : 0) +
                " size=" + (info != null ? info.Size : 0) +
                " loggedIn=" + IsLoggedIn +
                " usable=" + IsUsable);
            return null;
        }

        LastFailureHint = "";
        return new ResolvedSong
        {
            Title = title ?? "",
            Artist = artist ?? "",
            AudioUrl = url,
            Duration = duration > TimeSpan.Zero ? duration : TimeSpan.Zero,
            SourceLabel = "网易云",
            PageUrl = "https://music.163.com/song?id=" + id,
            TrackId = id.ToString(),
            CoverUrl = VinylCover.NormalizeNeteaseCoverUrl(coverUrl)
        };
    }

    internal static bool ShouldTryOuterUrl(int detailFee, PlayUrlInfo v0Info, TimeSpan duration, bool neteaseUsable, bool rootRisk460, bool gotAnyResponse)
    {
        if (rootRisk460 || !gotAnyResponse) return false;
        // 与基线一致：只有 legacy v0 自身给了明确试听直链或免费/VIP 试听特征（detailFee 口径）才跳过 outer
        if (v0Info != null && v0Info.Trial && !string.IsNullOrEmpty(v0Info.Url)) return false;
        var previewLikely = (detailFee == 1 || detailFee == 4) && !neteaseUsable;
        var v0TrialUnknownLength = v0Info != null && v0Info.Trial && duration <= TimeSpan.Zero;
        return !previewLikely && !v0TrialUnknownLength;
    }

    /// <summary>按歌曲 id 取歌词（LRC 文本）。</summary>
    public static string GetLyric(long id)
    {
        if (id <= 0) return null;
        var url = "https://music.163.com/api/song/lyric?id=" + id + "&lv=1&kv=1&tv=-1";
        var json = Get(url);
        if (string.IsNullOrEmpty(json)) return null;

        var root = Json.Parse(json);
        var lrc = root != null ? root["lrc"] : null;
        return lrc != null && lrc["lyric"] != null ? lrc["lyric"].AsString : null;
    }

    /// <summary>读取网易云歌单（默认歌单用）；只取元信息，播放时再逐首取流。</summary>
    public static PlaylistData LoadPlaylist(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;

        var json = Get("https://music.163.com/api/v6/playlist/detail?id=" + Uri.EscapeDataString(id) + "&n=1000");
        return ParsePlaylist(json, id);
    }

    public static PlaylistData ParsePlaylist(string json, string id)
    {
        var root = SafeParse(json);
        var playlist = root != null ? root["playlist"] : null;
        if (playlist == null) return null;

        var data = new PlaylistData
        {
            Source = PlaylistSource.Netease,
            Id = id,
            Name = playlist["name"] != null ? (playlist["name"].AsString ?? "") : ""
        };

        var tracks = playlist["tracks"];
        if (tracks != null && tracks.Kind == JsonKind.Array)
        {
            foreach (var song in tracks.Items)
            {
                var candidate = FromSong(song);
                if (candidate == null) continue;

                data.Tracks.Add(new PlaylistTrack
                {
                    Source = PlaylistSource.Netease,
                    Id = candidate.Id.ToString(),
                    Title = candidate.Name,
                    Artist = candidate.Artist,
                    Duration = candidate.Duration,
                    CoverUrl = candidate.CoverUrl ?? ""
                });
            }
        }

        return data.Tracks.Count > 0 ? data : null;
    }

    /// <summary>公开搜索（外部播放器歌词匹配用）。失败返回空列表。</summary>
    internal static List<Candidate> SearchTracks(string keyword)
    {
        try { return Search(keyword); }
        catch (Exception ex) { Logger.Write("netease search: " + ex.Message); return new List<Candidate>(); }
    }

    private static List<Candidate> Search(string keyword)
    {
        var json = Get("https://music.163.com/api/search/get/web?type=1&limit=15&offset=0&s=" +
                       Uri.EscapeDataString(keyword));
        return ParseSearch(json);
    }

    /// <summary>按 id 只查详情（不取流），供外部歌词/队列预览使用。</summary>
    internal static Candidate LookupCandidate(long id)
    {
        try { return LookupById(id); }
        catch (Exception ex) { Logger.Write("netease lookup: " + ex.Message); return null; }
    }

    private static Candidate LookupById(long id)
    {
        var json = Get("https://music.163.com/api/song/detail?ids=%5B" + id + "%5D");
        return ParseDetail(json);
    }

    internal sealed class PlayUrlInfo
    {
        public string Url = "";
        public bool Trial;
        public int RootCode;
        public int Code;
        public int Fee;
        public int Payed;
        public int Bitrate;
        public long Size;
        public string Level = "";

        public bool IsPlayable
        {
            get { return !string.IsNullOrEmpty(Url) && !Trial; }
        }
    }

    internal static string FormatPlayFailureReason(
        PlayUrlInfo info,
        int detailFee,
        bool neteaseUsable,
        bool neteaseLoggedIn,
        bool? neteaseLoginValid)
    {
        if (info == null)
            return "网易云取流接口请求失败或超时（请检查网络/系统代理）";

        if (info.RootCode == -460)
            return "网易云接口触发风控（-460），请稍后重试或重新同步登录态";
        if (info.RootCode == 301)
            return "网易云需要登录后才能获取该曲目播放地址";

        // 响应自身的 fee 优先；仅当响应 Code==200 且未给 fee 字段时才回退 detailFee（避免 Code=404 被 detailFee=4 误套成数字专辑）
        var effectiveFee = info.Fee > 0 ? info.Fee : (info.Code == 200 && detailFee > 0 ? detailFee : 0);

        if (info.Trial)
        {
            if (neteaseUsable)
                return "网易云仅返回 30 秒试听（当前登录账号可能无黑胶 VIP、VIP 已到期、登录态需刷新，或网络 IP 受地区限制）";
            if (neteaseLoginValid == false)
                return "网易云登录已失效（仅返回 30 秒试听），请重新登录";
            return "网易云黑胶 VIP 曲目，当前为游客身份（仅返回 30 秒试听）";
        }

        // 非试听的明确 fee=1 即使在 legacy 404 返回也要如实提示 VIP
        if (info.Fee == 1 && info.Payed == 0)
            return FormatVipReason(neteaseUsable, neteaseLoggedIn, neteaseLoginValid);

        if (info.Code == 404 || info.Code == -110)
            return "网易云无该曲目版权、受地区限制或已下架";

        if (effectiveFee == 4 && info.Payed == 0)
            return "网易云数字专辑付费单曲（需单独购买数字专辑）";

        if (effectiveFee == 1 && info.Payed == 0)
            return FormatVipReason(neteaseUsable, neteaseLoggedIn, neteaseLoginValid);

        return "";
    }

    private static string FormatVipReason(bool neteaseUsable, bool neteaseLoggedIn, bool? neteaseLoginValid)
    {
        if (neteaseUsable)
            return "网易云 VIP 会员曲目（当前登录账号可能未开通黑胶 VIP 或会员已到期）";
        if (neteaseLoginValid == false || neteaseLoggedIn)
            return "网易云 VIP 会员曲目（当前登录态不可用或需重新登录会员账号）";
        return "网易云 VIP 会员曲目，当前为游客身份（需登录有黑胶 VIP 的账号）";
    }

    internal static string BuildEapiPlayerPayload(long id, string level, string cookie)
    {
        var hdr = new StringBuilder();
        hdr.Append("{\"os\":\"pc\",\"appver\":\"").Append(ClientAppVer).Append("\",\"channel\":\"netease\"");
        var musicU = ExtractCookieValue(cookie, "MUSIC_U");
        if (musicU.Length > 0)
        {
            hdr.Append(",\"MUSIC_U\":\"");
            AppendJsonEscaped(hdr, musicU);
            hdr.Append('"');
        }
        var csrf = ExtractCookieValue(cookie, "__csrf");
        if (csrf.Length > 0)
        {
            hdr.Append(",\"__csrf\":\"");
            AppendJsonEscaped(hdr, csrf);
            hdr.Append('"');
        }
        hdr.Append('}');

        var data = new StringBuilder();
        data.Append("{\"ids\":\"[").Append(id).Append("]\",\"level\":\"");
        AppendJsonEscaped(data, string.IsNullOrWhiteSpace(level) ? "exhigh" : level);
        data.Append("\",\"encodeType\":\"mp3\",\"e_r\":false,\"header\":\"");
        AppendJsonEscaped(data, hdr.ToString());
        data.Append("\"}");
        return data.ToString();
    }

    internal static string EncryptEapiParams(string urlPath, string dataJson)
    {
        var message = "nobody" + urlPath + "use" + dataJson + "md5forencrypt";
        string digest;
        using (var md5 = MD5.Create())
        {
            var hash = md5.ComputeHash(Encoding.UTF8.GetBytes(message));
            digest = ToHex(hash, upper: false);
        }

        var plain = Encoding.UTF8.GetBytes(urlPath + "-36cd479b6b5-" + dataJson + "-36cd479b6b5-" + digest);
        using (var aes = Aes.Create())
        {
            aes.Mode = CipherMode.ECB;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = Encoding.ASCII.GetBytes(EapiKey);
            using (var enc = aes.CreateEncryptor())
            {
                var cipher = enc.TransformFinalBlock(plain, 0, plain.Length);
                return ToHex(cipher, upper: true);
            }
        }
    }

    private static string ToHex(byte[] bytes, bool upper)
    {
        var chars = upper ? "0123456789ABCDEF" : "0123456789abcdef";
        var buf = new char[bytes.Length * 2];
        for (var i = 0; i < bytes.Length; i++)
        {
            var b = bytes[i];
            buf[i * 2] = chars[b >> 4];
            buf[i * 2 + 1] = chars[b & 0x0F];
        }
        return new string(buf);
    }

    private static void AppendJsonEscaped(StringBuilder sb, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\r': sb.Append("\\r"); break;
                case '\n': sb.Append("\\n"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                    else sb.Append(c);
                    break;
            }
        }
    }

    internal sealed class PlayerFetchResult
    {
        public PlayUrlInfo Best;
        public PlayUrlInfo Legacy;
        public bool GotAnyResponse;
    }

    /// <summary>
    /// 逐级取流：官方 PC EAPI v1 (exhigh -> standard) -> 旧版明文 v0 (320k)。
    /// -460 风控立即止损；EAPI 传输失败不重复打同路由 standard；仅当 EAPI 传输失败且系统代理启用时才直连重试（业务失败不绕过代理）。
    /// </summary>
    internal static PlayerFetchResult FetchBestPlayerUrl(long id, CancellationToken cancellationToken = default)
    {
        var result = new PlayerFetchResult();
        var levels = new[] { "exhigh", "standard" };
        var eapiTransportFailed = false;

        for (var i = 0; i < levels.Length; i++)
        {
            if (cancellationToken.IsCancellationRequested) return result;
            bool tf;
            var info = PlayerUrlV1Info(id, levels[i], false, out tf);
            if (!tf) result.GotAnyResponse = true;
            if (info != null && info.IsPlayable)
            {
                result.Best = info;
                return result;
            }
            result.Best = PickMoreInformative(result.Best, info);
            if (info != null && info.RootCode == -460) return result;
            if (tf)
            {
                eapiTransportFailed = true;
                break;
            }
        }

        if (cancellationToken.IsCancellationRequested) return result;
        bool legacyTf;
        var legacy = PlayerUrlV0Info(id, false, out legacyTf);
        result.Legacy = legacy;
        if (!legacyTf) result.GotAnyResponse = true;
        if (legacy != null && legacy.IsPlayable)
        {
            result.Best = legacy;
            return result;
        }
        result.Best = PickMoreInformative(result.Best, legacy);
        if (result.Best != null && result.Best.RootCode == -460) return result;

        // 仅 EAPI 传输失败（疑似代理链路故障）且系统代理开启时，才直连绕过代理重试；业务 JSON 失败绝不绕过代理
        if (eapiTransportFailed && HasActiveSystemProxy(new Uri(EapiEndpoint)))
        {
            foreach (var lv in levels)
            {
                if (cancellationToken.IsCancellationRequested) return result;
                bool tf2;
                var info = PlayerUrlV1Info(id, lv, true, out tf2);
                if (!tf2) result.GotAnyResponse = true;
                if (info != null && info.IsPlayable)
                {
                    result.Best = info;
                    Logger.Write("netease: resolved via direct bypass-proxy for " + id + " level=" + lv);
                    return result;
                }
                result.Best = PickMoreInformative(result.Best, info);
                if (info != null && info.RootCode == -460) return result;
                if (tf2) break;
            }
        }

        return result;
    }

    private static PlayUrlInfo PickMoreInformative(PlayUrlInfo current, PlayUrlInfo candidate)
    {
        if (candidate == null) return current;
        if (current == null) return candidate;
        if (current.RootCode == -460) return current;
        if (candidate.RootCode == -460) return candidate;
        // 先保留明确权限线索（fee>0），避免旧版无 fee 的 404 洗掉 EAPI 的 VIP/数字专辑诊断
        if (candidate.Fee > current.Fee) return candidate;
        if (current.Fee > candidate.Fee) return current;
        if (current.Trial && !candidate.Trial && current.Code == 200) return current;
        if (candidate.Trial && !current.Trial && candidate.Code == 200) return candidate;
        if (current.Code != 0 && current.Code != 200) return current;
        if (candidate.Code != 0 && candidate.Code != 200) return candidate;
        return current;
    }

    private static bool HasActiveSystemProxy(Uri uri)
    {
        try
        {
            if (SystemProxyActiveHook != null) return SystemProxyActiveHook();
            var proxy = WebRequest.DefaultWebProxy;
            if (proxy == null) return false;
            var resolved = proxy.GetProxy(uri);
            if (resolved == null || ReferenceEquals(resolved, uri) || resolved.Equals(uri)) return false;
            return !string.Equals(resolved.Authority, uri.Authority, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static PlayUrlInfo PlayerUrlV1Info(long id, string level, bool bypassProxy, out bool transportFailed)
    {
        var payload = BuildEapiPlayerPayload(id, level, Cookie);
        var json = EapiLevelHook != null
            ? EapiLevelHook(level, bypassProxy)
            : PostEapi(EapiEndpoint, EapiUrlPath, payload, Cookie, bypassProxy);
        transportFailed = string.IsNullOrWhiteSpace(json);
        return ParsePlayUrlInfo(json);
    }

    /// <summary>旧版明文 320k 直链（作为 EAPI v1 兜底）；无版权时返回空 url，试听单独标记。</summary>
    private static PlayUrlInfo PlayerUrlV0Info(long id, bool bypassProxy, out bool transportFailed)
    {
        var json = LegacyPlayerJsonHook != null
            ? LegacyPlayerJsonHook(id)
            : Get("https://music.163.com/api/song/enhance/player/url?ids=%5B" + id + "%5D&br=320000", null, bypassProxy, 8000);
        transportFailed = string.IsNullOrWhiteSpace(json);
        return ParsePlayUrlInfo(json);
    }

    /// <summary>用 Content-Length 粗判试听：低于 64kbps 对应的最小体积就不可能是完整歌曲。</summary>
    internal static bool LooksLikePreview(long contentLength, TimeSpan duration)
    {
        if (contentLength <= 0 || duration <= TimeSpan.Zero) return false;
        return contentLength < (long)(duration.TotalSeconds * 8000);
    }

    private static string OuterUrl(long id, TimeSpan duration, bool bypassProxy = false)
    {
        if (OuterUrlHook != null) return OuterUrlHook(id, duration);
        try
        {
            var request = (HttpWebRequest)WebRequest.Create("https://music.163.com/song/media/outer/url?id=" + id + ".mp3");
            request.UserAgent = UserAgent;
            request.Referer = Referer;
            request.Headers["Cookie"] = CookieHeader();
            request.AllowAutoRedirect = true;
            request.Timeout = 8000;
            request.ReadWriteTimeout = 8000;
            if (bypassProxy) request.Proxy = null;

            using (var response = (HttpWebResponse)request.GetResponse())
            {
                var type = response.ContentType ?? "";
                var final = response.ResponseUri != null ? response.ResponseUri.ToString() : "";

                if (type.StartsWith("audio", StringComparison.OrdinalIgnoreCase) &&
                    final.IndexOf("music.126.net", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (LooksLikePreview(response.ContentLength, duration))
                    {
                        Logger.Write("netease outer: looks like preview (" + response.ContentLength + "B), skip");
                        return null;
                    }
                    return final;
                }

                Logger.Write("netease outer: not audio (" + type + ") " + final);
            }
        }
        catch (Exception ex)
        {
            Logger.Write("netease outer: " + ex.Message);
        }
        return null;
    }

    // ---- 解析（纯函数，方便离线测试）----

    public static List<Candidate> ParseSearch(string json)
    {
        var list = new List<Candidate>();

        var root = SafeParse(json);
        if (root == null) return list;

        var result = root["result"];
        var songs = result != null ? result["songs"] : null;
        if (songs == null || songs.Kind != JsonKind.Array) return list;

        foreach (var song in songs.Items)
        {
            var candidate = FromSong(song);
            if (candidate != null) list.Add(candidate);
        }
        return list;
    }

    public static Candidate ParseDetail(string json)
    {
        var root = SafeParse(json);
        if (root == null) return null;

        var songs = root["songs"];
        if (songs == null || songs.Kind != JsonKind.Array || songs.Count == 0) return null;

        return FromSong(songs[0]);
    }

    internal static PlayUrlInfo ParsePlayUrlInfo(string json)
    {
        var root = SafeParse(json);
        if (root == null) return null;

        var rootCode = root["code"] != null ? root["code"].AsInt : 0;
        var data = root["data"];
        if (data == null || data.Kind != JsonKind.Array || data.Count == 0)
        {
            return (rootCode != 0 && rootCode != 200) ? new PlayUrlInfo { RootCode = rootCode } : null;
        }

        var first = data[0];
        if (first == null) return null;

        var code = first["code"] != null ? first["code"].AsInt : 0;
        var url = first["url"] != null ? (first["url"].AsString ?? "") : "";
        var fee = first["fee"] != null ? first["fee"].AsInt : 0;
        var payed = first["payed"] != null ? first["payed"].AsInt : 0;
        var br = first["br"] != null ? first["br"].AsInt : 0;
        var size = first["size"] != null ? first["size"].AsLong : 0;
        var level = first["level"] != null ? (first["level"].AsString ?? "") : "";
        var trialNode = first["freeTrialInfo"];
        var trial = trialNode != null && !trialNode.IsNull;
        if (trial && trialNode.Kind == JsonKind.Object)
        {
            // 空对象（没有 end）或 end<=0 不是有效试听段
            var end = trialNode["end"];
            if (end == null || end.AsInt <= 0) trial = false;
        }
        return new PlayUrlInfo
        {
            RootCode = rootCode,
            Code = code,
            Fee = fee,
            Payed = payed,
            Bitrate = br,
            Size = size,
            Level = level,
            Url = code == 200 && !string.IsNullOrEmpty(url) ? url : "",
            Trial = trial
        };
    }

    public static string ParsePlayerUrl(string json)
    {
        var info = ParsePlayUrlInfo(json);
        return info != null && !info.Trial && !string.IsNullOrEmpty(info.Url) ? info.Url : null;
    }

    private static Candidate FromSong(JsonValue song)
    {
        if (song == null) return null;

        var id = song["id"] != null ? song["id"].AsLong : 0;
        if (id <= 0) return null;

        var name = song["name"] != null ? (song["name"].AsString ?? "") : "";
        var durationValue = song["duration"] ?? song["dt"];
        var duration = durationValue != null ? durationValue.AsLong : 0;
        var fee = song["fee"] != null ? song["fee"].AsInt : 0;

        var artists = song["artists"] ?? song["ar"];
        var artist = "";
        if (artists != null && artists.Kind == JsonKind.Array)
        {
            var names = new List<string>();
            foreach (var item in artists.Items)
            {
                var value = item != null && item["name"] != null ? item["name"].AsString : null;
                if (!string.IsNullOrWhiteSpace(value)) names.Add(value);
                if (names.Count >= 2) break;
            }
            artist = string.Join(" / ", names);
        }

        var albumNode = song["al"] ?? song["album"];
        var coverUrl = "";
        if (albumNode != null && albumNode["picUrl"] != null)
            coverUrl = VinylCover.NormalizeNeteaseCoverUrl(albumNode["picUrl"].AsString ?? "");

        return new Candidate
        {
            Id = id,
            Name = name,
            Artist = artist,
            Duration = duration > 0 ? TimeSpan.FromMilliseconds(duration) : TimeSpan.Zero,
            Fee = fee,
            CoverUrl = coverUrl
        };
    }

    private static JsonValue SafeParse(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            return Json.Parse(json);
        }
        catch (Exception ex)
        {
            Logger.Write("netease json: " + ex.Message);
            return null;
        }
    }

    private static string Get(string url, string cookie = null, bool bypassProxy = false, int timeoutMs = 12000)
    {
        try
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }

            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = UserAgent;
            request.Referer = Referer;
            request.Headers["Cookie"] = CookieHeader(cookie);
            request.Accept = "*/*";
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            if (bypassProxy) request.Proxy = null;

            using (var response = (HttpWebResponse)request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }
        catch (Exception ex)
        {
            Logger.Write("netease api: " + ex.Message);
            return null;
        }
    }

    internal static string PostEapi(string endpoint, string urlPath, string dataJson, string cookie = null, bool bypassProxy = false)
    {
        try
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }

            var encrypted = EncryptEapiParams(urlPath, dataJson);
            var body = Encoding.ASCII.GetBytes("params=" + encrypted);

            var request = (HttpWebRequest)WebRequest.Create(endpoint);
            request.Method = "POST";
            request.UserAgent = UserAgent;
            request.Referer = Referer;
            request.ContentType = "application/x-www-form-urlencoded";
            request.Headers["Cookie"] = CookieHeader(cookie);
            request.Accept = "*/*";
            request.Timeout = 8000;
            request.ReadWriteTimeout = 8000;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            if (bypassProxy) request.Proxy = null;
            try { request.ServicePoint.Expect100Continue = false; } catch { }
            request.ContentLength = body.Length;

            using (var reqStream = request.GetRequestStream())
            {
                reqStream.Write(body, 0, body.Length);
            }

            using (var response = (HttpWebResponse)request.GetResponse())
            using (var stream = response.GetResponseStream())
            {
                if (stream == null) return null;
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    return reader.ReadToEnd();
            }
        }
        catch (WebException wex)
        {
            // 非 2xx HTTP（如网关回 HTTP 460）仍可能携带 JSON 错误体：读回并释放响应流，避免丢失 code=-460 诊断
            string errBody = null;
            if (wex.Response != null)
            {
                try
                {
                    using (wex.Response)
                    using (var s = wex.Response.GetResponseStream())
                    {
                        if (s != null)
                        using (var sr = new StreamReader(s, Encoding.UTF8))
                        {
                            var buf = new char[4096];
                            var sb = new StringBuilder();
                            int n;
                            while ((n = sr.Read(buf, 0, buf.Length)) > 0 && sb.Length < 65536)
                            {
                                var take = Math.Min(n, 65536 - sb.Length);
                                sb.Append(buf, 0, take);
                            }
                            errBody = sb.ToString();
                        }
                    }
                }
                catch { }
            }
            Logger.Write("netease eapi: " + wex.Message);
            if (errBody != null && errBody.TrimStart().StartsWith("{")) return errBody;
            return null;
        }
        catch (Exception ex)
        {
            Logger.Write("netease eapi: " + ex.Message);
            return null;
        }
    }
}
