namespace MusicToppin;

/// <summary>
/// 按来源分派取流器。加一个新平台 = 这里加一个 case，失败只影响单个源。
/// 目前接入：网易云、QQ 音乐、B 站 BV。
/// 没写前缀的「点歌 歌名」按登录情况自动选平台：只登录了一个就用它，
/// 都登录了就网易云优先、QQ 兜底。
/// </summary>
internal static class SongResolvers
{
    public static LocalLibrary LocalLibrary;
    public static Func<LocalTrack, string> LocalUrlProvider;
    /// <summary>0=在线优先失败本地兜底（默认），1=本地优先找不到再走在线，2=仅用本地曲库。</summary>
    public static int LocalMode;
    public static bool LocalFallbackExplicitPlatform;

    // 仅供离线单元测试注入模拟在线解析器/搜索器，生产环境为 null
    internal static Func<SongRequest, ResolvedSong> OnlineNeteaseResolver = null;
    internal static Func<SongRequest, ResolvedSong> OnlineQQResolver = null;
    internal static Func<string, List<Netease.Candidate>> OnlineNeteaseSearcher = null;
    internal static Func<string, List<QQMusic.Candidate>> OnlineQQSearcher = null;
    internal static Func<long, Netease.Candidate> NeteaseLookupCandidate = null;
    internal static Func<string, QQMusic.Candidate> QQLookupCandidate = null;

    public static ResolvedSong Resolve(SongRequest request)
    {
        string ignoredHint;
        bool ignoredAttempted;
        return ResolveInternal(request, CancellationToken.None, out ignoredHint, out ignoredAttempted);
    }

    /// <summary>解析并返回本次实际调网易产生的失败原因与是否尝试过网易（按值返回，杜绝跨任务共享静态 hint 串扰）。</summary>
    internal static ResolvedSong ResolveWithDiag(SongRequest request, CancellationToken cancellationToken, out string neteaseFailureHint, out bool neteaseAttempted)
    {
        return ResolveInternal(request, cancellationToken, out neteaseFailureHint, out neteaseAttempted);
    }

    private static ResolvedSong ResolveInternal(SongRequest request, CancellationToken ct, out string neteaseFailureHint, out bool neteaseAttempted)
    {
        neteaseFailureHint = null;
        neteaseAttempted = false;
        if (request == null || ct.IsCancellationRequested) return null;

        // BV / B站视频点播永远不受本地曲库模式拦截
        if (request.Source == SongSource.Bilibili || request.IsVideo)
            return ResolveBilibili(request.Query);

        // 显式「点歌 local / 点歌 本地」：只查本地曲库
        if (request.Source == SongSource.Local)
            return ResolveLocal(request);

        var mode = Math.Max(0, Math.Min(2, LocalMode));
        var hasLocal = LocalLibrary != null && LocalLibrary.Count > 0 && !request.IsId;

        if (request.Source == SongSource.Auto)
        {
            if (mode == 2) return ResolveLocal(request);

            // 精确 ID 路由：QQ songmid 走 QQ，数字 ID 走网易云（绝不把网易数字 ID 交给 QQ songmid 分支）
            if (request.IsId)
                return SongRequestParser.IsQqSongMidToken((request.Query ?? "").Trim())
                    ? InvokeQQ(request)
                    : InvokeNeteaseTracked(request, ct, ref neteaseFailureHint, ref neteaseAttempted);
            if (mode == 1 && hasLocal)
            {
                var localFirst = ResolveLocal(request);
                if (localFirst != null) return localFirst;
            }

            var online = ResolveAuto(request, ct, ref neteaseFailureHint, ref neteaseAttempted);
            if (online != null) return online;

            if (mode == 0 && hasLocal) return ResolveLocal(request);
            return null;
        }

        if (request.Source == SongSource.Netease || request.Source == SongSource.QQ)
        {
            if (mode == 2) return ResolveLocal(request);

            var online = request.Source == SongSource.QQ
                ? InvokeQQ(request)
                : InvokeNeteaseTracked(request, ct, ref neteaseFailureHint, ref neteaseAttempted);
            if (online != null) return online;

            if (LocalFallbackExplicitPlatform && hasLocal) return ResolveLocal(request);
            return null;
        }

        Logger.Write("resolver: unsupported source " + request.SourceLabel + " (" + request.Source + ")");
        return null;
    }

    private static ResolvedSong InvokeNeteaseTracked(SongRequest request, CancellationToken ct, ref string neHint, ref bool neAttempted)
    {
        neAttempted = true;
        if (OnlineNeteaseResolver != null)
        {
            neHint = "";
            return OnlineNeteaseResolver(request);
        }
        string h;
        var song = Netease.Resolve(request, out h, ct);
        neHint = h ?? "";
        return song;
    }

    private static ResolvedSong InvokeQQ(SongRequest request)
    {
        return OnlineQQResolver != null ? OnlineQQResolver(request) : QQMusic.Resolve(request);
    }

    private static ResolvedSong ResolveLocal(SongRequest request)
    {
        if (request == null || request.IsId || request.IsVideo || LocalLibrary == null) return null;
        var track = LocalLibrary.FindBestMatch(request.Query);
        if (track == null) return null;

        var url = LocalUrlProvider != null ? LocalUrlProvider(track) : "";
        if (string.IsNullOrWhiteSpace(url)) return null;

        Logger.Write("resolver: local -> " + track.Title);
        return new ResolvedSong
        {
            Title = track.Title,
            Artist = track.Artist,
            AudioUrl = url,
            SourceLabel = "本地",
            PageUrl = "local://" + track.Id,
            TrackId = track.Id,
            LocalPath = track.Path,
            Duration = LocalAudioDuration.GetDuration(track.Path)
        };
    }

    private static ResolvedSong PreviewLocal(SongRequest request)
    {
        if (request == null || request.IsId || request.IsVideo || LocalLibrary == null) return null;
        var track = LocalLibrary.FindBestMatch(request.Query);
        if (track == null) return null;
        return new ResolvedSong
        {
            Title = track.Title,
            Artist = track.Artist,
            SourceLabel = "本地",
            TrackId = track.Id,
            LocalPath = track.Path,
            Duration = LocalAudioDuration.GetDuration(track.Path)
        };
    }

    /// <summary>
    /// 只搜元信息（歌名/歌手/平台），不取播放直链；用于点歌队列列表/成功提示。
    /// 取流仍在真正播放时进行，避免直链过期和额外一次取流。
    /// </summary>
    public static ResolvedSong Preview(SongRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Query)) return null;
        if (request.Source == SongSource.Bilibili || request.IsVideo)
        {
            string bvid;
            if (!Bilibili.TryExtractBvid(request.Query, out bvid)) return null;
            return Bilibili.PreviewView(bvid);
        }

        if (request.Source == SongSource.Local)
            return PreviewLocal(request);

        var mode = Math.Max(0, Math.Min(2, LocalMode));
        var hasLocal = LocalLibrary != null && LocalLibrary.Count > 0 && !request.IsId;
        if (mode == 2)
            return request.IsId ? null : PreviewLocal(request);

        if (mode == 1 && request.Source == SongSource.Auto && hasLocal)
        {
            var localPreview = PreviewLocal(request);
            if (localPreview != null) return localPreview;
        }

        // 精确 ID 请求：按平台反查单曲详情，不能当关键词搜索（否则会搜出无关歌曲）
        if (request.IsId)
        {
            var rawId = request.Query.Trim();
            if (request.Source == SongSource.QQ ||
                (request.Source == SongSource.Auto && SongRequestParser.IsQqSongMidToken(rawId)))
            {
                var qqCandidate = QQLookupCandidate != null ? QQLookupCandidate(rawId) : QQMusic.LookupCandidate(rawId);
                if (qqCandidate == null || string.IsNullOrWhiteSpace(qqCandidate.Name)) return null;
                return new ResolvedSong
                {
                    Title = qqCandidate.Name,
                    Artist = qqCandidate.Artist,
                    SourceLabel = "QQ音乐",
                    TrackId = !string.IsNullOrWhiteSpace(qqCandidate.Mid) ? qqCandidate.Mid : rawId,
                    Duration = qqCandidate.Duration
                };
            }

            long id;
            if (!long.TryParse(rawId, out id) || id <= 0) return null;
            var candidate = NeteaseLookupCandidate != null ? NeteaseLookupCandidate(id) : Netease.LookupCandidate(id);
            if (candidate == null || string.IsNullOrWhiteSpace(candidate.Name)) return null;
            return new ResolvedSong
            {
                Title = candidate.Name,
                Artist = candidate.Artist,
                SourceLabel = "网易云",
                TrackId = candidate.Id > 0 ? candidate.Id.ToString() : id.ToString(),
                Duration = candidate.Duration
            };
        }

        var order = request.Source == SongSource.Auto
            ? AutoOrder(Netease.IsUsable, QQMusic.Available)
            : new List<SongSource> { request.Source };

        foreach (var source in order)
        {
            if (source == SongSource.Netease)
            {
                var rawCandidates = OnlineNeteaseSearcher != null
                    ? (OnlineNeteaseSearcher(request.Query) ?? new List<Netease.Candidate>())
                    : Netease.SearchTracks(request.Query);
                var candidates = SongMatchRanker.Rank(request.Query, rawCandidates, c => c.Name, c => c.Artist);
                if (candidates.Count > 0 && !string.IsNullOrWhiteSpace(candidates[0].Name))
                {
                    return new ResolvedSong
                    {
                        Title = candidates[0].Name,
                        Artist = candidates[0].Artist,
                        SourceLabel = "网易云",
                        TrackId = candidates[0].Id > 0 ? candidates[0].Id.ToString() : "",
                        Duration = candidates[0].Duration
                    };
                }
            }
            else if (source == SongSource.QQ)
            {
                var rawCandidates = OnlineQQSearcher != null
                    ? (OnlineQQSearcher(request.Query) ?? new List<QQMusic.Candidate>())
                    : QQMusic.SearchTracks(request.Query);
                var candidates = SongMatchRanker.Rank(request.Query, rawCandidates, c => c.Name, c => c.Artist);
                if (candidates.Count > 0 && !string.IsNullOrWhiteSpace(candidates[0].Name))
                {
                    return new ResolvedSong
                    {
                        Title = candidates[0].Name,
                        Artist = candidates[0].Artist,
                        SourceLabel = "QQ音乐",
                        TrackId = candidates[0].Mid ?? "",
                        Duration = candidates[0].Duration
                    };
                }
            }
        }

        if (hasLocal && (request.Source == SongSource.Auto || LocalFallbackExplicitPlatform))
            return PreviewLocal(request);

        return null;
    }

    /// <summary>自动模式的尝试顺序（纯函数，方便离线测试）。</summary>
    public static List<SongSource> AutoOrder(bool neteaseLoggedIn, bool qqLoggedIn)
    {
        var order = new List<SongSource>();

        // 只登录了一个平台：先它；另一个只当兜底
        if (qqLoggedIn && !neteaseLoggedIn)
        {
            order.Add(SongSource.QQ);
            order.Add(SongSource.Netease);
            return order;
        }

        // 都登录 / 都没登录：网易云优先（游客也能放免费曲），QQ 兜底
        order.Add(SongSource.Netease);
        order.Add(SongSource.QQ);
        return order;
    }

    private static ResolvedSong ResolveAuto(SongRequest request, CancellationToken ct, ref string neHint, ref bool neAttempted)
    {
        var order = AutoOrder(Netease.IsUsable, QQMusic.Available);

        foreach (var source in order)
        {
            if (ct.IsCancellationRequested) return null;
            var song = source == SongSource.QQ
                ? InvokeQQ(request)
                : InvokeNeteaseTracked(request, ct, ref neHint, ref neAttempted);
            if (song == null) continue;

            // 不原地改写 request.Source，保持原始 Auto 意图与 DedupeKey 不漂移
            Logger.Write("resolver: auto -> " + source);
            return song;
        }

        return null;
    }

    /// <summary>生成失败原因提示文案（纯函数，可离线单测）。</summary>
    internal static string DescribeResolveFailure(
        SongRequest request,
        bool neteaseUsable,
        bool neteaseLoggedIn,
        bool? neteaseLoginValid,
        bool qqLoggedIn,
        bool qqClientLoggedIn,
        bool qqAvailable,
        int localMode,
        string neteaseFailureHint = null,
        bool neteaseAttempted = true)
    {
        if (request == null) return "没有点歌请求";

        if (request.Source == SongSource.Local)
            return "本地曲库未找到匹配歌曲（或文件已移动/删除）";

        if (request.Source == SongSource.Bilibili || request.IsVideo)
            return "B 站视频取不到流（可能视频不存在、需要登录、受地区限制或网络异常）";

        if (localMode == 2)
            return "当前为「仅用本地曲库」模式，本地未找到匹配歌曲";

        // 仅本次确实调用过网易且请求与网易相关时才采用网易 hint（QQ/B站/Auto+IsId QQ songmid 绝不串入网易原因）
        var isNeRelevant = request.Source == SongSource.Netease ||
                           (request.Source == SongSource.Auto &&
                            !(request.IsId && SongRequestParser.IsQqSongMidToken((request.Query ?? "").Trim())));
        if (isNeRelevant && neteaseAttempted && !string.IsNullOrWhiteSpace(neteaseFailureHint))
            return neteaseFailureHint;

        if (request.Source == SongSource.Auto)
        {
            if (qqAvailable && !neteaseUsable)
            {
                var neteaseHint = neteaseLoginValid == false
                    ? "网易云登录已失效"
                    : (neteaseLoggedIn ? "网易云也未取到" : "网易云游客兜底也未取到免费版权");
                return "QQ 音乐未取到这首（可能无版权或登录态已过期，可重新同步客户端会话/扫码刷新），" + neteaseHint;
            }

            if (neteaseLoginValid == false)
            {
                return qqAvailable
                    ? "网易云登录已失效，QQ 音乐也没取到这首（可能没版权）"
                    : "网易云登录已失效，QQ 音乐未登录；请重新登录任一平台";
            }
        }

        if (request.Source == SongSource.QQ)
        {
            if (!qqLoggedIn && !qqAvailable)
            {
                return qqClientLoggedIn
                    ? "QQ 客户端会话读取失败或已过期，去「曲源（登录）→ QQ 音乐：登录」扫码一次"
                    : "QQ 音乐没在应用内登录，去「曲源（登录）→ QQ 音乐：登录」扫码一次";
            }
            return "QQ 音乐未取到这首（可能无版权、需要 VIP 或直链失效）";
        }

        if (request.Source == SongSource.Netease)
        {
            if (!neteaseUsable)
            {
                return neteaseLoggedIn
                    ? "网易云登录已失效，这首不是免费试听；请重新登录网易云或登录 QQ 音乐"
                    : "网易云是游客身份，这首没有免费版权";
            }
        }

        return "没版权 / 需要登录 / 取不到直链";
    }

    private static ResolvedSong ResolveBilibili(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;

        var text = query.Trim();
        if (text.StartsWith("b23.tv/", StringComparison.OrdinalIgnoreCase))
        {
            text = "https://" + text;
        }

        if (text.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            text = Bilibili.ResolveShortLink(text);
            if (string.IsNullOrWhiteSpace(text)) return null;
        }

        return Bilibili.Resolve(text);
    }
}
