namespace MusicToppin;

/// <summary>
/// 按来源分派取流器。加一个新平台 = 这里加一个 case，失败只影响单个源。
/// 目前接入：网易云、QQ 音乐、B 站 BV。
/// 没写前缀的「点歌 歌名」按登录情况自动选平台：只登录了一个就用它，
/// 都登录了就网易云优先、QQ 兜底。
/// </summary>
internal static class SongResolvers
{
    public static ResolvedSong Resolve(SongRequest request)
    {
        if (request == null) return null;

        switch (request.Source)
        {
            case SongSource.Auto:
                return ResolveAuto(request);

            case SongSource.Netease:
                return Netease.Resolve(request);

            case SongSource.QQ:
                return QQMusic.Resolve(request);

            case SongSource.Bilibili:
                return ResolveBilibili(request.Query);

            default:
                Logger.Write("resolver: unsupported source " + request.SourceLabel + " (" + request.Source + ")");
                return null;
        }
    }

    /// <summary>
    /// 只搜元信息（歌名/歌手/平台），不取播放直链；用于点歌队列列表/成功提示。
    /// 取流仍在真正播放时进行，避免直链过期和额外一次取流。
    /// </summary>
    public static ResolvedSong Preview(SongRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Query)) return null;
        if (request.Source == SongSource.Bilibili) return null;

        // 点歌 id:123 是网易云歌曲 ID，不能当关键词搜索（否则会搜出无关歌曲）
        if (request.IsId)
        {
            long id;
            if (!long.TryParse(request.Query, out id) || id <= 0) return null;
            var candidate = Netease.LookupCandidate(id);
            if (candidate == null || string.IsNullOrWhiteSpace(candidate.Name)) return null;
            return new ResolvedSong
            {
                Title = candidate.Name,
                Artist = candidate.Artist,
                SourceLabel = "网易云",
                TrackId = candidate.Id > 0 ? candidate.Id.ToString() : id.ToString()
            };
        }

        var order = request.Source == SongSource.Auto
            ? AutoOrder(Netease.IsUsable, QQMusic.Available)
            : new List<SongSource> { request.Source };

        foreach (var source in order)
        {
            if (source == SongSource.Netease)
            {
                var candidates = Netease.SearchTracks(request.Query);
                if (candidates.Count > 0 && !string.IsNullOrWhiteSpace(candidates[0].Name))
                {
                    return new ResolvedSong
                    {
                        Title = candidates[0].Name,
                        Artist = candidates[0].Artist,
                        SourceLabel = "网易云",
                        TrackId = candidates[0].Id > 0 ? candidates[0].Id.ToString() : ""
                    };
                }
            }
            else if (source == SongSource.QQ)
            {
                var candidates = QQMusic.SearchTracks(request.Query);
                if (candidates.Count > 0 && !string.IsNullOrWhiteSpace(candidates[0].Name))
                {
                    return new ResolvedSong
                    {
                        Title = candidates[0].Name,
                        Artist = candidates[0].Artist,
                        SourceLabel = "QQ音乐",
                        TrackId = candidates[0].Mid ?? ""
                    };
                }
            }
        }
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

    private static ResolvedSong ResolveAuto(SongRequest request)
    {
        var order = AutoOrder(Netease.IsUsable, QQMusic.Available);

        foreach (var source in order)
        {
            var song = source == SongSource.QQ ? QQMusic.Resolve(request) : Netease.Resolve(request);
            if (song == null) continue;

            // 让 HUD / 日志显示真正生效的平台
            request.Source = source;
            Logger.Write("resolver: auto -> " + source);
            return song;
        }

        return null;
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
