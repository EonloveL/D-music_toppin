using System.Net;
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
    private const string GuestCookie = "os=pc; appver=8.9.70";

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

    private static string CookieHeader()
    {
        return CookieHeader(null);
    }

    private static string CookieHeader(string cookie)
    {
        var extra = string.IsNullOrWhiteSpace(cookie) ? Cookie : cookie;
        return string.IsNullOrWhiteSpace(extra) ? GuestCookie : GuestCookie + "; " + extra;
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
        if (request == null || string.IsNullOrWhiteSpace(request.Query)) return null;

        var candidates = new List<Candidate>();

        long id;
        if (request.IsId && long.TryParse(request.Query.Trim(), out id))
        {
            var single = LookupById(id);
            if (single != null) candidates.Add(single);
        }
        else
        {
            var rawQuery = request.Query.Trim();
            candidates.AddRange(SongMatchRanker.Rank(rawQuery, Search(rawQuery), c => c.Name, c => c.Artist));
        }

        if (candidates.Count == 0)
        {
            Logger.Write("netease: no candidate for " + request.Query);
            return null;
        }

        // 搜索第一名经常是翻唱/直播版，拿不到流就换下一个
        var tried = 0;
        foreach (var candidate in candidates)
        {
            if (tried++ >= MaxCandidates) break;

            var song = TryResolve(candidate);
            if (song != null) return song;

            Logger.Write("netease: unavailable " + candidate.Id + " " + candidate.Name);
        }

        return null;
    }

    // ---- 取流 ----

    public static ResolvedSong ResolveById(long id, string title, string artist, TimeSpan duration, int fee = -1, string coverUrl = "")
    {
        if (id <= 0) return null;

        var info = PlayerUrlInfo(id);
        if (info != null && info.Trial && !string.IsNullOrEmpty(info.Url))
        {
            // 未登录/VIP 限制时接口会返回试听地址，完整歌播不了；不要把 30 秒试听当成功
            Logger.Write("netease: preview/trial for " + id + ", skip");
            return null;
        }

        var url = info != null ? info.Url : null;
        if (string.IsNullOrEmpty(url))
        {
            // fee=1/4 且当前登录不可用时，outer 端点通常给的就是试听；直接跳过，别等响 45 秒
            var previewLikely = (fee == 1 || fee == 4) && !IsUsable;

            // 接口已标试听但没给 url（如默认歌单不知道 fee），时长又未知时无法用体积判断，宁可跳过
            var trialUnknownLength = info != null && info.Trial && duration <= TimeSpan.Zero;
            if (!previewLikely && !trialUnknownLength) url = OuterUrl(id, duration);
        }
        if (string.IsNullOrEmpty(url)) return null;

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

    private static ResolvedSong TryResolve(Candidate candidate)
    {
        return ResolveById(candidate.Id, candidate.Name, candidate.Artist, candidate.Duration, candidate.Fee, candidate.CoverUrl);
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
    }

    /// <summary>320k 直链；无版权时返回 null（code=404 / url 为空），试听单独标记。</summary>
    private static PlayUrlInfo PlayerUrlInfo(long id)
    {
        var json = Get("https://music.163.com/api/song/enhance/player/url?ids=%5B" + id + "%5D&br=320000");
        return ParsePlayUrlInfo(json);
    }

    /// <summary>128k 兜底：跟随 302，只有落到 music.126.net 且是 audio/* 才算成功。</summary>
    /// <summary>用 Content-Length 粗判试听：低于 64kbps 对应的最小体积就不可能是完整歌曲。</summary>
    internal static bool LooksLikePreview(long contentLength, TimeSpan duration)
    {
        if (contentLength <= 0 || duration <= TimeSpan.Zero) return false;
        return contentLength < (long)(duration.TotalSeconds * 8000);
    }

    private static string OuterUrl(long id, TimeSpan duration)
    {
        try
        {
            var request = (HttpWebRequest)WebRequest.Create("https://music.163.com/song/media/outer/url?id=" + id + ".mp3");
            request.UserAgent = UserAgent;
            request.Referer = Referer;
            request.Headers["Cookie"] = CookieHeader();
            request.AllowAutoRedirect = true;
            request.Timeout = 12000;
            request.ReadWriteTimeout = 12000;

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

        var data = root["data"];
        if (data == null || data.Kind != JsonKind.Array || data.Count == 0) return null;

        var first = data[0];
        if (first == null) return null;

        var code = first["code"] != null ? first["code"].AsInt : 0;
        var url = first["url"] != null ? (first["url"].AsString ?? "") : "";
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

    private static string Get(string url, string cookie = null)
    {
        try
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }

            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = UserAgent;
            request.Referer = Referer;
            request.Headers["Cookie"] = CookieHeader(cookie);
            request.Accept = "*/*";
            request.Timeout = 12000;
            request.ReadWriteTimeout = 12000;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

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
}
