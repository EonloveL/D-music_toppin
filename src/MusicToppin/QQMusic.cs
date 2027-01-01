using System.Text;

namespace MusicToppin;

internal sealed class QQMusicClientSession
{
    public string Uin = "";
    public string Cookie = "";
    public bool HasKey;
}

/// <summary>
/// QQ 音乐取流。2026-11 实测：
///   搜索：c.y.qq.com/soso/fcgi-bin/client_search_cp（匿名可用）
///   取流：u.y.qq.com/cgi-bin/musicu.fcg → vkey.GetVkeyServer
///         匿名（uin=0）拿不到 purl，必须先在「曲源 → QQ 音乐登录」里登录
///         （登录后 cookie 里的 uin + qm_keyst / qqmusic_key 一起带上）
/// </summary>
internal static class QQMusic
{
    private const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    private const string Referer = "https://y.qq.com/";

    /// <summary>登录后的 cookie 串（空 = 游客，只能搜索不能播放）。</summary>
    public static string Cookie = "";

    /// <summary>登录后的 QQ 号（vkey 接口要用，不带 o0 前缀）。</summary>
    public static string Uin = "";

    private const int MaxCandidates = 5;

    // 仅供离线单元测试注入模拟单曲详情查询，生产环境为 null
    internal static Func<string, Candidate> LookupByIdOverride = null;

    internal sealed class Candidate
    {
        public string Mid = "";
        public string Name = "";
        public string Artist = "";
        public TimeSpan Duration = TimeSpan.Zero;
        public string AlbumMid = "";
    }

    public static bool IsLoggedIn
    {
        get { return !string.IsNullOrWhiteSpace(Cookie) && !string.IsNullOrWhiteSpace(Uin) && Uin != "0"; }
    }

    /// <summary>只登录了 QQ 音乐客户端（用于状态提示）。</summary>
    public static bool ClientLoggedIn;

    /// <summary>客户端 cookie 已成功导入（uin + 取流 key 齐全，真的能取流）。</summary>
    public static bool ClientPlayable;

    /// <summary>自动路由认为「QQ 可用」：应用内登录，或客户端会话已成功导入。</summary>
    public static bool Available
    {
        get { return IsLoggedIn || ClientPlayable; }
    }

    public static ResolvedSong Resolve(SongRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Query)) return null;

        // 精确 ID 点歌（支持 songmid 与数字 songid）或断点恢复默认歌单
        if (request.IsId)
        {
            var rawId = request.Query.Trim();
            var detail = LookupCandidate(rawId);
            if (detail != null && !string.IsNullOrWhiteSpace(detail.Mid))
            {
                return ResolveByMid(
                    detail.Mid,
                    !string.IsNullOrWhiteSpace(detail.Name) ? detail.Name : request.HintTitle,
                    !string.IsNullOrWhiteSpace(detail.Artist) ? detail.Artist : request.HintArtist,
                    detail.Duration,
                    detail.AlbumMid);
            }
            // 数字 songid 无法直接交给 Vkey，必须反查到 songmid 才能取流；
            // 普通弹幕 IsId 点歌（无 HintTitle 元信息）反查失败也不盲取流，防止空歌名/歌手绕过黑名单与时长上限（RB-M-2）
            if (SongRequestParser.IsPositiveNumericId(rawId) || string.IsNullOrWhiteSpace(request.HintTitle)) return null;
            return ResolveByMid(rawId, request.HintTitle, request.HintArtist, TimeSpan.Zero);
        }

        var rawQuery = request.Query.Trim();
        var candidates = SongMatchRanker.Rank(rawQuery, Search(rawQuery), c => c.Name, c => c.Artist);
        if (candidates.Count == 0)
        {
            Logger.Write("qq: no matched candidate for " + request.Query);
            return null;
        }

        if (!IsLoggedIn) Logger.Write("qq: not logged in, vkey will likely be empty");

        var tried = 0;
        foreach (var candidate in candidates)
        {
            if (tried++ >= MaxCandidates) break;

            var song = ResolveByMid(candidate.Mid, candidate.Name, candidate.Artist, candidate.Duration, candidate.AlbumMid);
            if (song != null) return song;

            Logger.Write("qq: no vkey for " + candidate.Mid + " " + candidate.Name);
        }

        return null;
    }

    public static ResolvedSong ResolveByMid(string mid, string title, string artist, TimeSpan duration, string albumMid = "")
    {
        if (string.IsNullOrWhiteSpace(mid)) return null;

        var url = Vkey(mid);
        if (string.IsNullOrEmpty(url)) return null;

        return new ResolvedSong
        {
            Title = title ?? "",
            Artist = artist ?? "",
            AudioUrl = url,
            Duration = duration,
            SourceLabel = "QQ音乐",
            PageUrl = "https://y.qq.com/n/ryqq/songDetail/" + mid,
            TrackId = mid ?? "",
            CoverUrl = VinylCover.BuildQQCoverUrl(albumMid)
        };
    }

    /// <summary>按 songmid 取歌词（LRC 文本）。</summary>
    public static string GetLyric(string mid)
    {
        if (string.IsNullOrWhiteSpace(mid)) return null;

        var url = "https://c.y.qq.com/lyric/fcgi-bin/fcg_query_lyric.fcg?songmid=" + Uri.EscapeDataString(mid) +
                  "&format=json&nobase64=1";
        return ParseLyricResponse(Get(url));
    }

    /// <summary>
    /// 解析歌词接口响应。2026-11 实测返回的是 JSONP（MusicJsonCallback({...})）且歌词被 HTML 转义
    /// （&#58; / &#10;），直接 Json.Parse 整个响应会失败，这是 QQ 一直没歌词的原因。
    /// </summary>
    internal static string ParseLyricResponse(string content)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;

        var start = content.IndexOf('{');
        var end = content.LastIndexOf('}');
        if (start < 0 || end <= start) return null;

        try
        {
            var root = Json.Parse(content.Substring(start, end - start + 1));
            if (root == null || root["lyric"] == null) return null;

            var lyric = root["lyric"].AsString;
            if (string.IsNullOrWhiteSpace(lyric)) return null;

            lyric = System.Net.WebUtility.HtmlDecode(lyric);
            // 接口若忽略 nobase64=1 会返回 base64，尝试解一次
            if (lyric.IndexOf('[') < 0)
            {
                try
                {
                    var bytes = Convert.FromBase64String(lyric);
                    var decoded = Encoding.UTF8.GetString(bytes);
                    if (decoded.IndexOf('[') >= 0) lyric = decoded;
                }
                catch { }
            }
            return lyric;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>读取 QQ 音乐歌单（默认歌单用）；只取元信息，播放时再逐首取 vkey。</summary>
    public static PlaylistData LoadPlaylist(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;

        var url = "https://c.y.qq.com/qzone/fcg-bin/fcg_ucc_getcdinfo_byids_cp.fcg" +
                  "?type=1&json=1&utf8=1&onlysong=0&disstid=" + Uri.EscapeDataString(id) +
                  "&format=json&g_tk=5381&inCharset=utf8&outCharset=utf-8&notice=0&platform=yqq&needNewCode=0";
        var json = Get(url);
        return ParsePlaylist(json, id);
    }

    public static PlaylistData ParsePlaylist(string json, string id)
    {
        var root = SafeParse(json);
        if (root == null) return null;

        var list = root["cdlist"];
        if (list == null || list.Kind != JsonKind.Array || list.Count == 0)
        {
            var data = root["data"];
            list = data != null ? data["cdlist"] : null;
        }
        if (list == null || list.Kind != JsonKind.Array || list.Count == 0) return null;

        var first = list[0];
        if (first == null) return null;

        var playlist = new PlaylistData
        {
            Source = PlaylistSource.QQMusic,
            Id = id,
            Name = first["dissname"] != null ? (first["dissname"].AsString ?? "") : ""
        };

        var songs = first["songlist"];
        if (songs == null || songs.Kind != JsonKind.Array) return null;

        foreach (var item in songs.Items)
        {
            if (item == null) continue;

            var mid = item["songmid"] != null ? item["songmid"].AsString : null;
            if (string.IsNullOrWhiteSpace(mid)) continue;

            var name = item["songname"] != null ? (item["songname"].AsString ?? "") : "";
            var interval = item["interval"] != null ? item["interval"].AsLong : 0;

            var names = new List<string>();
            var artists = item["singer"];
            if (artists != null && artists.Kind == JsonKind.Array)
            {
                foreach (var singer in artists.Items)
                {
                    var value = singer != null && singer["name"] != null ? singer["name"].AsString : null;
                    if (!string.IsNullOrWhiteSpace(value)) names.Add(value);
                    if (names.Count >= 2) break;
                }
            }

            var albumMid = "";
            if (item["albummid"] != null && !string.IsNullOrWhiteSpace(item["albummid"].AsString))
                albumMid = item["albummid"].AsString;
            else if (item["album"] != null && item["album"]["mid"] != null)
                albumMid = item["album"]["mid"].AsString ?? "";

            playlist.Tracks.Add(new PlaylistTrack
            {
                Source = PlaylistSource.QQMusic,
                Id = mid,
                Title = name,
                Artist = string.Join(" / ", names),
                Duration = interval > 0 ? TimeSpan.FromSeconds(interval) : TimeSpan.Zero,
                AlbumMid = albumMid
            });
        }

        return playlist.Tracks.Count > 0 ? playlist : null;
    }

    // ---- 搜索 ----

    /// <summary>公开搜索（外部播放器歌词匹配用）。失败返回空列表。</summary>
    internal static List<Candidate> SearchTracks(string keyword)
    {
        try { return Search(keyword); }
        catch (Exception ex) { Logger.Write("qq search: " + ex.Message); return new List<Candidate>(); }
    }

    /// <summary>按 songmid 或数字 songid 反查 QQ 单曲详情（歌名/歌手/时长/封面/songmid）。</summary>
    internal static Candidate LookupCandidate(string idOrMid)
    {
        if (string.IsNullOrWhiteSpace(idOrMid)) return null;
        var token = idOrMid.Trim();
        if (LookupByIdOverride != null) return LookupByIdOverride(token);

        try
        {
            var uin = string.IsNullOrWhiteSpace(Uin) ? "0" : Uin;
            if (SongRequestParser.IsPositiveNumericId(token))
            {
                var body =
                    "{\"req_0\":{\"module\":\"music.pf_song_detail_svr\",\"method\":\"get_song_detail_yqq\"," +
                    "\"param\":{\"song_id\":" + token + ",\"song_type\":0}}," +
                    "\"comm\":{\"uin\":\"" + uin + "\",\"format\":\"json\",\"ct\":24,\"cv\":0}}";
                var parsed = ParseSongDetail(Post("https://u.y.qq.com/cgi-bin/musicu.fcg", body));
                if (parsed != null) return parsed;
                return ParseSongDetail(Get("https://c.y.qq.com/v8/fcg-bin/fcg_play_single_song.fcg?songid=" +
                                           Uri.EscapeDataString(token) + "&format=json"));
            }

            // 仅允许纯 ASCII 字母数字拼接进 JSON 请求体
            if (!IsAsciiAlphaNumeric(token)) return null;
            var midBody =
                "{\"req_0\":{\"module\":\"music.pf_song_detail_svr\",\"method\":\"get_song_detail_yqq\"," +
                "\"param\":{\"song_mid\":\"" + token + "\",\"song_type\":0}}," +
                "\"comm\":{\"uin\":\"" + uin + "\",\"format\":\"json\",\"ct\":24,\"cv\":0}}";
            var midParsed = ParseSongDetail(Post("https://u.y.qq.com/cgi-bin/musicu.fcg", midBody));
            if (midParsed != null) return midParsed;
            return ParseSongDetail(Get("https://c.y.qq.com/v8/fcg-bin/fcg_play_single_song.fcg?songmid=" +
                                       Uri.EscapeDataString(token) + "&format=json"));
        }
        catch (Exception ex)
        {
            Logger.Write("qq lookup: " + ex.Message);
            return null;
        }
    }

    private static bool IsAsciiAlphaNumeric(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))) return false;
        }
        return true;
    }

    /// <summary>解析 QQ 单曲详情 JSON（兼容 musicu.fcg track_info 与 fcg_play_single_song data[0]）。</summary>
    public static Candidate ParseSongDetail(string json)
    {
        var root = SafeParse(json);
        if (root == null) return null;

        JsonValue item = null;
        var req0 = root["req_0"];
        var reqData = req0 != null ? req0["data"] : null;
        if (reqData != null && reqData["track_info"] != null)
        {
            item = reqData["track_info"];
        }
        else
        {
            var data = root["data"];
            if (data != null && data.Kind == JsonKind.Array && data.Count > 0)
                item = data[0];
        }
        if (item == null) return null;

        var mid = item["mid"] != null ? (item["mid"].AsString ?? "") : "";
        if (string.IsNullOrWhiteSpace(mid) && item["songmid"] != null)
            mid = item["songmid"].AsString ?? "";
        if (string.IsNullOrWhiteSpace(mid)) return null;

        var name = item["name"] != null ? (item["name"].AsString ?? "") : "";
        if (name.Length == 0 && item["songname"] != null) name = item["songname"].AsString ?? "";
        if (name.Length == 0 && item["title"] != null) name = item["title"].AsString ?? "";

        var interval = item["interval"] != null ? item["interval"].AsLong : 0;

        var names = new List<string>();
        var artists = item["singer"];
        if (artists != null && artists.Kind == JsonKind.Array)
        {
            foreach (var singer in artists.Items)
            {
                var value = singer != null && singer["name"] != null ? singer["name"].AsString : null;
                if (!string.IsNullOrWhiteSpace(value)) names.Add(value);
                if (names.Count >= 2) break;
            }
        }

        var albumMid = "";
        if (item["album"] != null && item["album"]["mid"] != null)
            albumMid = item["album"]["mid"].AsString ?? "";
        else if (item["albummid"] != null && !string.IsNullOrWhiteSpace(item["albummid"].AsString))
            albumMid = item["albummid"].AsString;

        return new Candidate
        {
            Mid = mid.Trim(),
            Name = name,
            Artist = string.Join(" / ", names),
            Duration = interval > 0 ? TimeSpan.FromSeconds(interval) : TimeSpan.Zero,
            AlbumMid = albumMid
        };
    }

    private static List<Candidate> Search(string keyword)
    {
        var url = "https://c.y.qq.com/soso/fcgi-bin/client_search_cp?format=json&inCharset=utf8&outCharset=utf-8" +
                  "&cr=1&g_tk=5381&t=0&aggr=1&lossless=0&flag_qc=0&p=1&n=15&w=" +
                  Uri.EscapeDataString(keyword);

        return ParseSearch(Get(url));
    }

    /// <summary>vkey 拿播放地址；成功返回完整 URL（sip 前缀 + purl）。</summary>
    private static string Vkey(string mid)
    {
        if (string.IsNullOrWhiteSpace(mid)) return null;

        var uin = string.IsNullOrWhiteSpace(Uin) ? "0" : Uin;
        var guid = Guid.NewGuid().ToString("N").Substring(0, 10);

        var body =
            "{\"req_0\":{\"module\":\"vkey.GetVkeyServer\",\"method\":\"CgiGetVkey\",\"param\":{" +
            "\"guid\":\"" + guid + "\",\"songmid\":[\"" + mid + "\"],\"songtype\":[0]," +
            "\"uin\":\"" + uin + "\",\"loginflag\":1,\"platform\":\"20\"}}," +
            "\"comm\":{\"uin\":\"" + uin + "\",\"format\":\"json\",\"ct\":24,\"cv\":0}}";

        return ParseVkey(Post("https://u.y.qq.com/cgi-bin/musicu.fcg", body));
    }

    // ---- 解析（纯函数，便于离线测试）----

    public static List<Candidate> ParseSearch(string json)
    {
        var list = new List<Candidate>();

        var root = SafeParse(json);
        if (root == null) return list;

        var data = root["data"];
        var song = data != null ? data["song"] : null;
        var songs = song != null ? song["list"] : null;
        if (songs == null || songs.Kind != JsonKind.Array) return list;

        foreach (var item in songs.Items)
        {
            if (item == null) continue;

            var mid = item["songmid"] != null ? item["songmid"].AsString : null;
            if (string.IsNullOrWhiteSpace(mid)) continue;

            var name = item["songname"] != null ? (item["songname"].AsString ?? "") : "";
            var interval = item["interval"] != null ? item["interval"].AsLong : 0;

            var artists = item["singer"];
            var names = new List<string>();
            if (artists != null && artists.Kind == JsonKind.Array)
            {
                foreach (var singer in artists.Items)
                {
                    var value = singer != null && singer["name"] != null ? singer["name"].AsString : null;
                    if (!string.IsNullOrWhiteSpace(value)) names.Add(value);
                    if (names.Count >= 2) break;
                }
            }

            var albumMid = "";
            if (item["albummid"] != null && !string.IsNullOrWhiteSpace(item["albummid"].AsString))
                albumMid = item["albummid"].AsString;
            else if (item["album"] != null && item["album"]["mid"] != null)
                albumMid = item["album"]["mid"].AsString ?? "";

            list.Add(new Candidate
            {
                Mid = mid,
                Name = name,
                Artist = string.Join(" / ", names),
                Duration = interval > 0 ? TimeSpan.FromSeconds(interval) : TimeSpan.Zero,
                AlbumMid = albumMid
            });
        }

        return list;
    }

    public static string ParseVkey(string json)
    {
        var root = SafeParse(json);
        if (root == null) return null;

        var req = root["req_0"];
        var data = req != null ? req["data"] : null;
        if (data == null) return null;

        var baseUrl = "";
        var sip = data["sip"];
        if (sip != null && sip.Kind == JsonKind.Array && sip.Count > 0 && sip[0] != null)
        {
            baseUrl = sip[0].AsString ?? "";
        }

        var infos = data["midurlinfo"];
        if (infos == null || infos.Kind != JsonKind.Array || infos.Count == 0) return null;

        var purl = infos[0] != null && infos[0]["purl"] != null ? infos[0]["purl"].AsString : null;
        if (string.IsNullOrWhiteSpace(purl)) return null;

        if (string.IsNullOrEmpty(baseUrl)) baseUrl = "https://ws.stream.qqmusic.qq.com/";
        return baseUrl + purl;
    }

    /// <summary>从客户端 cookie 行里提取 uin / key / 播放要用的 cookie（纯函数，便于离线测试）。</summary>
    internal static QQMusicClientSession BuildClientSession(IEnumerable<SqliteRow> rows, long nowUnixSeconds = 0, string preferredUin = "")
    {
        if (rows == null) return null;

        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (row == null || row.Text == null || row.Text.Length < 2) continue;
            var name = row.Text[0] ?? "";
            var value = row.Text[1] ?? "";
            if (name.Length == 0 || value.Length == 0) continue;

            var host = row.Text.Length > 2 ? (row.Text[2] ?? "") : "";
            if (host.Length > 0 && !IsQqHost(host)) continue;

            var expires = row.Text.Length > 3 ? (row.Text[3] ?? "") : "";
            if (!string.IsNullOrEmpty(expires) && long.TryParse(expires, out var expireRaw) && expireRaw > 0)
            {
                // Chromium 存的是 1601 起的微秒；老格式可能是 Unix 秒
                var expireUnix = expireRaw > 100000000000L
                    ? expireRaw / 1000000 - 11644473600L
                    : expireRaw;
                if (nowUnixSeconds > 0 && expireUnix > 0 && expireUnix < nowUnixSeconds) continue;
            }

            values[name] = value;
        }

        var uin = "";
        foreach (var name in new[] { "uin", "p_uin", "pt2gguin", "wxuin", "luin" })
        {
            string raw;
            if (!values.TryGetValue(name, out raw)) continue;
            var normalized = NormalizeUin(raw);
            if (normalized.Length == 0 || normalized == "0") continue;
            if (uin.Length == 0) uin = normalized;
            if (!string.IsNullOrEmpty(preferredUin) &&
                string.Equals(normalized, preferredUin, StringComparison.Ordinal))
            {
                uin = normalized;
                break;
            }
        }

        // QQ 登录态有很多种 cookie（pt2gguin、ptcz、RK、p_skey、qm_keyst 等），
        // 不同版本/登录方式放的 key 不一样；只要域是 QQ 且没过期就带上，
        // 让 vkey 接口自己决定用哪个 ticket。刷新/访问令牌不带，避免扩大泄露面。
        var denyList = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "psrf_qqrefresh_token",
            "psrf_qqaccess_token"
        };

        var hasKey = values.ContainsKey("qm_keyst") ||
                     values.ContainsKey("qqmusic_key") ||
                     values.ContainsKey("qqmusic_key_2") ||
                     values.ContainsKey("p_skey") ||
                     values.ContainsKey("skey") ||
                     values.ContainsKey("ptcz") ||
                     values.ContainsKey("RK");

        var pairs = new List<string>();
        foreach (var kv in values.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
        {
            var name = kv.Key;
            var value = kv.Value;
            if (denyList.Contains(name)) continue;

            // 多账号 cookie 库可能同时有 A/B 的 uin：只带选中账号的那一条
            if (IsUinCookie(name) && uin.Length > 0 &&
                !string.Equals(NormalizeUin(value), uin, StringComparison.Ordinal))
            {
                continue;
            }
            pairs.Add(name + "=" + value);
        }

        return new QQMusicClientSession
        {
            Uin = uin,
            HasKey = hasKey,
            Cookie = string.Join("; ", pairs)
        };
    }

    /// <summary>严格判断 cookie 域：qq.com / .qq.com / *.qq.com，不能是 evilqq.com。</summary>
    internal static bool IsQqHost(string host)
    {
        host = host.Trim().TrimStart('.');
        return string.Equals(host, "qq.com", StringComparison.OrdinalIgnoreCase) ||
               host.EndsWith(".qq.com", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUinCookie(string name)
    {
        return name == "uin" || name == "p_uin" || name == "pt2gguin" ||
               name == "wxuin" || name == "luin";
    }

    /// <summary>从 QQ 登录 cookie 里拿 uin（cookie 里常写成 o0123456789）。</summary>
    public static string NormalizeUin(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";

        var value = raw.Trim();
        if (value.StartsWith("o", StringComparison.OrdinalIgnoreCase)) value = value.Substring(1);

        foreach (var c in value)
        {
            if (c < '0' || c > '9') return "";
        }
        return value;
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
            Logger.Write("qq json: " + ex.Message);
            return null;
        }
    }

    private static string Get(string url)
    {
        try
        {
            try { System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12; } catch { }

            var request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
            request.UserAgent = UserAgent;
            request.Referer = Referer;
            request.Accept = "*/*";
            request.Timeout = 12000;
            request.ReadWriteTimeout = 12000;
            request.AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate;
            if (!string.IsNullOrWhiteSpace(Cookie)) request.Headers["Cookie"] = Cookie;

            using (var response = (System.Net.HttpWebResponse)request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }
        catch (Exception ex)
        {
            Logger.Write("qq api: " + ex.Message);
            return null;
        }
    }

    private static string Post(string url, string body)
    {
        try
        {
            try { System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12; } catch { }

            var request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
            request.Method = "POST";
            request.UserAgent = UserAgent;
            request.Referer = Referer;
            request.ContentType = "application/json";
            request.Accept = "*/*";
            request.Timeout = 12000;
            request.ReadWriteTimeout = 12000;
            if (!string.IsNullOrWhiteSpace(Cookie)) request.Headers["Cookie"] = Cookie;

            var payload = Encoding.UTF8.GetBytes(body);
            request.ContentLength = payload.Length;

            using (var stream = request.GetRequestStream())
            {
                stream.Write(payload, 0, payload.Length);
            }

            using (var response = (System.Net.HttpWebResponse)request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }
        catch (Exception ex)
        {
            Logger.Write("qq vkey: " + ex.Message);
            return null;
        }
    }
}
