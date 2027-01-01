using System.Text.RegularExpressions;

namespace MusicToppin;

internal enum SongSource
{
    Auto = 0,        // 未指定前缀，按登录情况自动选
    Netease = 1,     // wy
    QQ = 2,          // qq
    AppleMusic = 3,  // am
    Bilibili = 4,    // BV 号 / b23 短链
    Local = 5        // 点歌 local / 点歌 本地
}

/// <summary>一条点歌请求（弹幕解析产物）。</summary>
internal sealed class SongRequest
{
    public string Raw;
    public SongSource Source;
    public string Query;
    public string Requester;
    public long RequesterUid;

    /// <summary>断点恢复默认歌单时用的元信息（QQ mid 取流不会反查标题）。</summary>
    public string HintTitle = "";
    public string HintArtist = "";
    public DateTime ReceivedAtUtc = DateTime.UtcNow;

    /// <summary>query 是平台 id（id:123）而不是关键词。</summary>
    public bool IsId;

    /// <summary>B站视频点播（query 是 BV 号）。</summary>
    public bool IsVideo;

    public string SourceLabel
    {
        get
        {
            switch (Source)
            {
                case SongSource.Netease: return "网易云";
                case SongSource.QQ: return "QQ音乐";
                case SongSource.AppleMusic: return "Apple Music";
                case SongSource.Bilibili: return "B站";
                case SongSource.Local: return "本地";
                default: return "自动";
            }
        }
    }

    /// <summary>用于去重的键：同一来源同一首歌算重复。</summary>
    public string DedupeKey
    {
        get { return ((int)Source) + "|" + (IsVideo ? "v:" : "s:") + (IsId ? "id:" : "") + (IsId ? Query.Trim() : Query.Trim().ToLowerInvariant()); }
    }
}

/// <summary>自定义点歌口令与触发词别名配置（纯逻辑、无 UI 依赖、可离线单测）。</summary>
internal sealed class RequestCommandConfig
{
    public const int MaxAliases = 5;
    public const int MaxTriggerLength = 12;

    private static readonly HashSet<string> ReservedPrefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "wy", "wyy", "网易", "网易云",
        "qq", "qqmusic", "qq音乐",
        "am", "apple", "applemusic", "apple music",
        "local", "本地",
        "id",
        "bv", "bili", "bilibili", "b站",
        "切歌", "撤回",
        // 弹幕撤回同义词与 Spotify 前置处理器截胡词（HandleDanmaku 在 TryParse 前处理）
        "取消", "删歌", "删除", "撤销", "remove", "del",
        "sp", "spotify"
    };

    public static readonly RequestCommandConfig Default = new RequestCommandConfig("", new List<string>());

    public string PrimaryTrigger { get; private set; }
    public IReadOnlyList<string> Aliases { get; private set; }

    private readonly string[] _sortedTriggers;

    private RequestCommandConfig(string primaryTrigger, List<string> aliases)
    {
        PrimaryTrigger = primaryTrigger ?? "";
        var copy = aliases != null ? new List<string>(aliases) : new List<string>();
        Aliases = copy.AsReadOnly();

        var set = new List<string>();
        if (PrimaryTrigger.Length > 0)
        {
            set.Add(PrimaryTrigger);
        }
        else
        {
            set.Add("点歌");
            set.Add("點歌");
        }
        foreach (var a in copy)
        {
            if (!set.Exists(x => string.Equals(x, a, StringComparison.OrdinalIgnoreCase)))
                set.Add(a);
        }
        // 最长口令优先匹配（如「我要听」优先于「点」）
        set.Sort((a, b) =>
        {
            var len = b.Length.CompareTo(a.Length);
            return len != 0 ? len : string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        });
        _sortedTriggers = set.ToArray();
    }

    public IReadOnlyList<string> GetActiveTriggers()
    {
        return _sortedTriggers;
    }

    /// <summary>当前生效主触发词的显示名（未自定义时默认「点歌」）。</summary>
    public string EffectivePrimaryLabel()
    {
        return PrimaryTrigger.Length > 0 ? PrimaryTrigger : "点歌";
    }

    /// <summary>判断文本（trim 后）是否以任一当前口令开头（长度排序无关，仅做前缀门槛）。</summary>
    public bool HasCommandPrefix(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        var t = text.Trim();
        foreach (var trig in _sortedTriggers)
        {
            if (t.StartsWith(trig, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>判断字符串本身是否恰好等于一个当前口令（用于 SC 尾部客套话保护）。</summary>
    public bool IsExactTrigger(string token)
    {
        if (string.IsNullOrEmpty(token)) return false;
        foreach (var trig in _sortedTriggers)
        {
            if (string.Equals(token, trig, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    public string SerializeAliases()
    {
        return string.Join("|", Aliases);
    }

    /// <summary>持久化字段（以 | 分隔并兼容历史逗号/顿号）切分，仅供反序列化使用。</summary>
    public static string[] SplitAliasInput(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return new string[0];
        return raw.Split(new[] { '\r', '\n', '|', ',', '，', '、', ';', '；' }, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>UI 用户输入切分：只按换行/逗号/顿号/分号切，不把 | 当分隔符（让 | 留给 Validate 明确报错）。</summary>
    public static string[] SplitUserAliasInput(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return new string[0];
        return raw.Split(new[] { '\r', '\n', ',', '，', '、', ';', '；' }, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>严格校验：失败时返回 false 与原因，不改变旧配置。</summary>
    public static bool Validate(string primaryRaw, IEnumerable<string> aliasRaw, out RequestCommandConfig config, out string error)
    {
        config = null;
        error = "";

        var primary = (primaryRaw ?? "").Trim();
        if (primary.Length > 0)
        {
            string pErr;
            if (!ValidateSingleTrigger(primary, "主触发词", out pErr))
            {
                error = pErr;
                return false;
            }
        }

        var aliases = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (aliasRaw != null)
        {
            foreach (var raw in aliasRaw)
            {
                var item = (raw ?? "").Trim();
                if (item.Length == 0) continue;

                string aErr;
                if (!ValidateSingleTrigger(item, "别名", out aErr))
                {
                    error = aErr;
                    return false;
                }

                // 严格校验：重复别名或与当前生效主触发词重复时明确报错，不静默丢弃后假报全量成功
                if (primary.Length > 0)
                {
                    if (string.Equals(item, primary, StringComparison.OrdinalIgnoreCase))
                    {
                        error = "别名「" + item + "」与主触发词重复，请去掉重复的别名。";
                        return false;
                    }
                }
                else
                {
                    if (string.Equals(item, "点歌", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(item, "點歌", StringComparison.OrdinalIgnoreCase))
                    {
                        error = "别名「" + item + "」与当前默认主触发词重复（默认已包含「点歌/點歌」）。";
                        return false;
                    }
                }

                if (!seen.Add(item))
                {
                    error = "别名「" + item + "」重复，请删除重复的别名。";
                    return false;
                }

                if (aliases.Count >= MaxAliases)
                {
                    error = "额外点歌别名最多支持 " + MaxAliases + " 个，请精简后再保存。";
                    return false;
                }
                aliases.Add(item);
            }
        }

        config = new RequestCommandConfig(primary, aliases);
        return true;
    }

    /// <summary>容错反序列化：损坏或非法项安全回退，绝不导致启动崩溃或把默认「点歌」弄丢。</summary>
    public static RequestCommandConfig FromPersisted(string primaryRaw, string aliasesRaw)
    {
        var primary = (primaryRaw ?? "").Trim();
        string ignored;
        if (primary.Length == 0 || !ValidateSingleTrigger(primary, "主触发词", out ignored))
            primary = "";

        var aliases = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in SplitAliasInput(aliasesRaw))
        {
            var item = (raw ?? "").Trim();
            if (item.Length == 0 || !ValidateSingleTrigger(item, "别名", out ignored)) continue;
            if (primary.Length > 0)
            {
                if (string.Equals(item, primary, StringComparison.OrdinalIgnoreCase)) continue;
            }
            else if (item == "点歌" || item == "點歌")
            {
                continue;
            }
            if (!seen.Add(item)) continue;
            aliases.Add(item);
            if (aliases.Count >= MaxAliases) break;
        }

        return new RequestCommandConfig(primary, aliases);
    }

    private static bool ValidateSingleTrigger(string token, string kind, out string error)
    {
        error = "";
        if (token.Length < 1 || token.Length > MaxTriggerLength)
        {
            error = kind + "「" + token + "」长度须为 1–" + MaxTriggerLength + " 个字符。";
            return false;
        }
        foreach (var ch in token)
        {
            // 禁止一切输入/持久化分隔符出现在单词内部，保证 Validate→Serialize→FromPersisted 100% 无损往返
            if (char.IsWhiteSpace(ch) || ch == ':' || ch == '：' || ch == '|' ||
                ch == ',' || ch == '，' || ch == '、' || ch == ';' || ch == '；' || ch == '\r' || ch == '\n')
            {
                error = kind + "「" + token + "」不能包含空格、冒号、竖线、逗号、顿号、分号或换行。";
                return false;
            }
        }
        if (ReservedPrefixes.Contains(token))
        {
            error = kind + "「" + token + "」与平台前缀、切歌/撤回（含取消/删除等）或 sp/spotify 指令冲突。";
            return false;
        }
        return true;
    }
}

/// <summary>
/// 点歌指令解析。两种写法都认：
///   点歌 起风了 / 點歌 qq 夜に駆ける / 点歌 id:123 / 点歌 BV1xx411c7mD / 点歌 b23.tv/xxxx
///   qq I don't care Ed Sheeran    ← 平台前缀直接开头（不带「点歌」）
/// 支持自定义主触发词与 1–5 个触发别名（默认空配置下行为与 v1.12.0 完全一致）。
/// </summary>
internal static class SongRequestParser
{
    private static readonly Regex BvPattern = new Regex(@"^bv[0-9a-z]{10}$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ShortLinkPattern = new Regex(@"^(?:https?://)?b23\.tv/\S+$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex IdPattern = new Regex(@"^id[:：]\s*([0-9a-zA-Z]+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex QqMidExplicitPattern = new Regex(@"^(?:songmid|mid)[:：]\s*([0-9a-zA-Z]+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    // 按出现顺序从左到右非重叠匹配 URL token：避免非音乐域参数里嵌套的链接被二次锚定；单 token 限长 512 字符保证线性匹配
    private static readonly Regex UrlTokenPattern = new Regex(
        @"https?://[^\s<>""'（）【】]{1,512}|(?<![a-zA-Z0-9.-])(?:[a-z0-9-]+\.)*(?:music\.163\.com|y\.qq\.com)/[^\s<>""'（）【】]{0,512}",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly char[] Separators = { ' ', '\t', '\u3000' };

    public static RequestCommandConfig ActiveCommands { get; set; } = RequestCommandConfig.Default;

    public static bool TryParse(string text, string requester, long requesterUid, out SongRequest request)
    {
        return TryParse(text, requester, requesterUid, ActiveCommands ?? RequestCommandConfig.Default, out request);
    }

    public static bool TryParse(string text, string requester, long requesterUid, RequestCommandConfig config, out SongRequest request)
    {
        request = null;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var trimmed = text.Trim();
        var active = config ?? RequestCommandConfig.Default;

        // 1) 主触发词 / 额外别名（按长度降序匹配，最长优先）
        var triggers = active.GetActiveTriggers();
        for (var i = 0; i < triggers.Count; i++)
        {
            var trigger = triggers[i];
            if (!trimmed.StartsWith(trigger, StringComparison.OrdinalIgnoreCase)) continue;
            if (trimmed.Length <= trigger.Length) return false;

            var rest = trimmed.Substring(trigger.Length);
            if (rest.Length > 0 && !char.IsWhiteSpace(rest[0]))
            {
                if (IsSeparator(rest[0]))
                {
                    // 「点歌：起风了」「点歌,起风了」
                    rest = rest.Substring(1);
                }
                else if (!LooksLikePlatformHead(rest) && !BvPattern.IsMatch(rest))
                {
                    // 「点歌姬 你好」「点的炸鸡」「我要听歌 晴天」一律不触发；「点歌qq」「点歌BV…」放行
                    return false;
                }
            }

            rest = rest.Trim();
            if (rest.Length == 0) return false;

            return TryBuild(trimmed, rest, SongSource.Auto, requester, requesterUid, out request);
        }

        // 2) 「qq 歌名」这类平台前缀（不带「点歌」）
        return TryParsePlatformCommand(trimmed, requester, requesterUid, out request);
    }

    private static bool TryParsePlatformCommand(string trimmed, string requester, long uid, out SongRequest request)
    {
        request = null;

        var space = trimmed.IndexOfAny(Separators);
        if (space <= 0) return false;

        var head = trimmed.Substring(0, space);
        var tail = trimmed.Substring(space + 1).Trim();
        if (tail.Length == 0) return false;

        SongSource source;
        if (!TryMapPrefix(head.ToLowerInvariant(), out source)) return false;

        // 「am 歌名」「local 歌名」会和英文闲聊撞车：只允许「点歌 am …」/「点歌 local …」/「点歌 本地 …」这种写法
        if (source == SongSource.AppleMusic || source == SongSource.Local) return false;

        return TryBuild(trimmed, tail, source, requester, uid, out request);
    }

    /// <summary>rest 已经去掉「点歌」前缀，可能还带平台前缀。</summary>
    private static bool TryBuild(string raw, string rest, SongSource source, string requester, long uid, out SongRequest request)
    {
        request = null;

        // 本地曲库前缀兼容紧贴冒号写法（点歌 local：晴天 / 点歌 LOCAL:晴天 / 点歌 本地：歌名）；不改 wy/qq 旧冒号行为
        var lr = (rest ?? "").ToLowerInvariant();
        if (lr.StartsWith("local:") || lr.StartsWith("local：")) rest = ("local " + rest.Substring(6).Trim()).Trim();
        else if (rest != null && (rest.StartsWith("本地：") || rest.StartsWith("本地:"))) rest = ("本地 " + rest.Substring(3).Trim()).Trim();
        if (string.Equals(rest, "local", StringComparison.OrdinalIgnoreCase) || rest == "本地") return false;

        var space = rest.IndexOfAny(Separators);
        var head = space > 0 ? rest.Substring(0, space) : rest;
        var tail = space > 0 ? rest.Substring(space + 1).Trim() : "";
        var headLower = head.ToLowerInvariant();

        var query = rest;
        var isId = false;

        SongSource mapped;
        if (tail.Length > 0 && TryMapPrefix(headLower, out mapped))
        {
            source = mapped;
            query = tail;
        }

        // BV 号 / b23 短链：无论前缀是什么都当视频点播
        var videoCandidate = tail.Length > 0 ? tail : query;
        if (BvPattern.IsMatch(videoCandidate) || ShortLinkPattern.IsMatch(videoCandidate))
        {
            request = Build(raw, SongSource.Bilibili, videoCandidate, requester, uid, isId: false, isVideo: true);
            return true;
        }

        if (BvPattern.IsMatch(head) || ShortLinkPattern.IsMatch(head))
        {
            request = Build(raw, SongSource.Bilibili, head, requester, uid, isId: false, isVideo: true);
            return true;
        }

        // 完整 bilibili 链接 / 带不带 scheme 的 b23 / 任何含 BV 号的文本
        string bvid;
        if (Bilibili.TryExtractBvid(rest, out bvid) || Bilibili.TryExtractBvid(query, out bvid))
        {
            request = Build(raw, SongSource.Bilibili, bvid, requester, uid, isId: false, isVideo: true);
            return true;
        }

        if (ShortLinkPattern.IsMatch(rest))
        {
            request = Build(raw, SongSource.Bilibili, rest, requester, uid, isId: false, isVideo: true);
            return true;
        }

        // 网易云 / QQ 音乐歌曲链接直接提取平台与精确 ID（必须在长度截断前解析，兼容带长分享参数的链接）
        string urlId;
        SongSource urlSource;
        if (TryExtractPlatformSongUrl(query, out urlSource, out urlId) ||
            (query != rest && TryExtractPlatformSongUrl(rest, out urlSource, out urlId)))
        {
            // 与 mid: 分支规则一致：local / am / bv 等非目标平台显式前缀不被链接覆盖；显式指定 wy/qq 与链接平台冲突时也拒绝
            if (source == SongSource.Local || source == SongSource.AppleMusic || source == SongSource.Bilibili)
                return false;
            if (source != SongSource.Auto && source != urlSource)
                return false;
            request = Build(raw, urlSource, urlId, requester, uid, isId: true, isVideo: false);
            return true;
        }
        // 已识别为网易/QQ 歌曲链接但 ID 非法（id=0、id=123abc、冲突重复 id 等）：明确拒绝，不把整条 URL 当歌名关键词搜索
        if (LooksLikePlatformSongUrl(query) || (query != rest && LooksLikePlatformSongUrl(rest)))
            return false;

        // mid:xxx / songmid:xxx 显式 QQ songmid（兼容带/不带 qq 前缀）
        var midMatch = QqMidExplicitPattern.Match(query);
        if (midMatch.Success)
        {
            if (source == SongSource.Netease || source == SongSource.Local || source == SongSource.AppleMusic || source == SongSource.Bilibili) return false;
            var midToken = midMatch.Groups[1].Value;
            if (!IsQqSongMidToken(midToken) && !IsPositiveNumericId(midToken)) return false;
            var normalizedMid = IsPositiveNumericId(midToken) ? TrimLeadingZeros(midToken) : midToken;
            request = Build(raw, SongSource.QQ, normalizedMid, requester, uid, isId: true, isVideo: false);
            return true;
        }

        // id:123456（网易云数字 ID，或在 qq 前缀下识别 QQ songmid / 数字 songid）
        var idMatch = IdPattern.Match(query);
        if (idMatch.Success)
        {
            if (source == SongSource.Local || source == SongSource.AppleMusic || source == SongSource.Bilibili) return false;
            var token = idMatch.Groups[1].Value;
            if (source == SongSource.QQ)
            {
                if (!IsQqSongMidToken(token) && !IsPositiveNumericId(token)) return false;
                query = IsPositiveNumericId(token) ? TrimLeadingZeros(token) : token;
                isId = true;
            }
            else if (source == SongSource.Auto && IsQqSongMidToken(token))
            {
                source = SongSource.QQ;
                query = token;
                isId = true;
            }
            else
            {
                if (!IsPositiveNumericId(token)) return false;
                source = source == SongSource.Auto ? SongSource.Netease : source;
                query = TrimLeadingZeros(token);
                isId = true;
            }
        }
        else if (source == SongSource.Netease && IsBareNumericSongId(query))
        {
            // 显式指定网易云前缀 + >=5 位纯数字（如「wy 186016」），避免误伤 1984 / 520 等短数字歌名
            query = TrimLeadingZeros(query);
            isId = true;
        }
        else if (source == SongSource.QQ && (IsBareQqSongMidToken(query) || IsBareNumericSongId(query)))
        {
            // 显式指定 QQ 前缀 + 标准 songmid 或 >=5 位数字 songid（如「qq 0039MnYb0qxYhV」「qq 102065756」）
            query = IsPositiveNumericId(query) ? TrimLeadingZeros(query) : query;
            isId = true;
        }

        if (query.Length == 0) return false;
        if (query.Length > 120) query = query.Substring(0, 120);

        request = Build(raw, source, query, requester, uid, isId, isVideo: false);
        return true;
    }

    internal static bool TryExtractPlatformSongUrl(string text, out SongSource source, out string id)
    {
        source = SongSource.Auto;
        id = "";
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (text.Length > 4096) text = text.Substring(0, 4096);

        foreach (Match m in UrlTokenPattern.Matches(text))
        {
            SongSource foundSource;
            string foundId;
            bool isSongUrl;
            if (TryParseSongUrlToken(m.Value, out foundSource, out foundId, out isSongUrl))
            {
                source = foundSource;
                id = foundId;
                return true;
            }
        }

        return false;
    }

    private static bool LooksLikePlatformSongUrl(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (text.Length > 4096) text = text.Substring(0, 4096);

        foreach (Match m in UrlTokenPattern.Matches(text))
        {
            SongSource ignoredSource;
            string ignoredId;
            bool isSongUrl;
            TryParseSongUrlToken(m.Value, out ignoredSource, out ignoredId, out isSongUrl);
            if (isSongUrl) return true;
        }
        return false;
    }

    private static bool TryParseSongUrlToken(string rawToken, out SongSource source, out string id, out bool isSongUrl)
    {
        source = SongSource.Auto;
        id = "";
        isSongUrl = false;
        if (string.IsNullOrWhiteSpace(rawToken)) return false;

        var token = rawToken.Trim().TrimEnd(',', '，', '。', ';', '；', ')', '）', ']', '】', '>', '"', '\'');
        if (token.Length == 0) return false;
        var urlText = token;
        if (!token.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !token.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            urlText = "https://" + token;

        Uri uri;
        if (!Uri.TryCreate(urlText, UriKind.Absolute, out uri)) return false;
        if (!string.Equals(uri.Scheme, "http", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)) return false;

        if (IsHostOrSubdomain(uri.Host, "music.163.com"))
        {
            var ids = new List<string>();
            var segs = uri.AbsolutePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < segs.Length; i++)
            {
                if (!string.Equals(segs[i], "song", StringComparison.OrdinalIgnoreCase)) continue;
                isSongUrl = true;
                if (i + 1 < segs.Length) ids.Add(segs[i + 1]);
                break;
            }

            var frag = uri.Fragment ?? "";
            if (frag.StartsWith("#")) frag = frag.Substring(1);
            var fragQuery = "";
            var qIdx = frag.IndexOf('?');
            var fragPath = qIdx >= 0 ? frag.Substring(0, qIdx) : frag;
            if (qIdx >= 0) fragQuery = frag.Substring(qIdx);
            if (!string.IsNullOrWhiteSpace(fragPath))
            {
                var fsegs = fragPath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                for (var i = 0; i < fsegs.Length; i++)
                {
                    if (!string.Equals(fsegs[i], "song", StringComparison.OrdinalIgnoreCase)) continue;
                    isSongUrl = true;
                    if (i + 1 < fsegs.Length) ids.Add(fsegs[i + 1]);
                    break;
                }
            }

            ids.AddRange(GetQueryParamValues(uri.Query, "id"));
            if (!string.IsNullOrEmpty(fragQuery)) ids.AddRange(GetQueryParamValues(fragQuery, "id"));

            if (!isSongUrl || ids.Count == 0) return false;
            string normFirst;
            if (!TryNormalizePositiveId(ids[0], out normFirst)) return false;
            for (var i = 1; i < ids.Count; i++)
            {
                string other;
                if (!TryNormalizePositiveId(ids[i], out other) || !string.Equals(other, normFirst, StringComparison.Ordinal))
                    return false;
            }

            source = SongSource.Netease;
            id = normFirst;
            return true;
        }

        if (IsHostOrSubdomain(uri.Host, "y.qq.com"))
        {
            var rawSegs = uri.AbsolutePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            string pathToken = null;
            for (var i = 0; i < rawSegs.Length; i++)
            {
                var lower = rawSegs[i].ToLowerInvariant();
                if (lower.StartsWith("playsong", StringComparison.Ordinal)) isSongUrl = true;
                var isSongDetail = lower == "songdetail";
                var isSongSeg = lower == "song" && i >= 1 &&
                                (rawSegs[i - 1].Equals("ryqq", StringComparison.OrdinalIgnoreCase) ||
                                 rawSegs[i - 1].Equals("yqq", StringComparison.OrdinalIgnoreCase) ||
                                 rawSegs[i - 1].Equals("n", StringComparison.OrdinalIgnoreCase));
                if (!isSongDetail && !isSongSeg) continue;
                isSongUrl = true;
                if (pathToken == null && i + 1 < rawSegs.Length)
                    pathToken = CleanQqPathToken(rawSegs[i + 1]);
            }

            var mids = GetQueryParamValues(uri.Query, "songmid");
            var sids = GetQueryParamValues(uri.Query, "songid");
            var frag = uri.Fragment ?? "";
            if (frag.StartsWith("#")) frag = frag.Substring(1);
            var qIdx = frag.IndexOf('?');
            if (qIdx >= 0)
            {
                var fq = frag.Substring(qIdx);
                mids.AddRange(GetQueryParamValues(fq, "songmid"));
                sids.AddRange(GetQueryParamValues(fq, "songid"));
            }
            if (mids.Count > 0 || sids.Count > 0) isSongUrl = true;
            if (!isSongUrl) return false;

            string qqId;
            // 优先 songmid 查询参数（QQ 分享链接常同时带 songmid 与 songid），其次路径段 token，最后 songid 参数
            if (mids.Count > 0)
            {
                if (!TryNormalizeQqToken(mids[0], out qqId)) return false;
                for (var i = 1; i < mids.Count; i++)
                {
                    string other;
                    if (!TryNormalizeQqToken(mids[i], out other) || !string.Equals(other, qqId, StringComparison.Ordinal)) return false;
                }
            }
            else if (pathToken != null)
            {
                if (!TryNormalizeQqToken(pathToken, out qqId)) return false;
            }
            else
            {
                if (sids.Count == 0 || !TryNormalizeQqToken(sids[0], out qqId)) return false;
                for (var i = 1; i < sids.Count; i++)
                {
                    string other;
                    if (!TryNormalizeQqToken(sids[i], out other) || !string.Equals(other, qqId, StringComparison.Ordinal)) return false;
                }
            }

            source = SongSource.QQ;
            id = qqId;
            return true;
        }

        return false;
    }

    private static bool IsHostOrSubdomain(string host, string domain)
    {
        if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(domain)) return false;
        return host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
               host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
    }

    private static List<string> GetQueryParamValues(string query, string name)
    {
        var list = new List<string>();
        if (string.IsNullOrEmpty(query)) return list;
        var q = query.TrimStart('?', '#');
        foreach (var pair in q.Split('&'))
        {
            if (pair.Length == 0) continue;
            var eq = pair.IndexOf('=');
            var rawKey = eq >= 0 ? pair.Substring(0, eq) : pair;
            var rawVal = eq >= 0 ? pair.Substring(eq + 1) : "";
            string key;
            if (!TryUrlDecode(rawKey, out key) || !string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) continue;
            string val;
            list.Add(TryUrlDecode(rawVal, out val) ? val : "");
        }
        return list;
    }

    private static bool TryUrlDecode(string raw, out string value)
    {
        try
        {
            value = Uri.UnescapeDataString((raw ?? "").Replace("+", " "));
            return true;
        }
        catch
        {
            value = "";
            return false;
        }
    }

    private static string CleanQqPathToken(string seg)
    {
        var s = (seg ?? "").Trim();
        if (s.EndsWith(".html", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 5);
        if (s.EndsWith("_num", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4);
        if (s.EndsWith(".html", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 5);
        return s;
    }

    private static bool TryNormalizeQqToken(string token, out string normalized)
    {
        normalized = "";
        if (string.IsNullOrWhiteSpace(token)) return false;
        var t = token.Trim();
        if (IsQqSongMidToken(t))
        {
            normalized = t;
            return true;
        }
        return TryNormalizePositiveId(t, out normalized);
    }

    private static bool TryNormalizePositiveId(string s, out string normalized)
    {
        normalized = "";
        if (!IsPositiveNumericId(s)) return false;
        long n;
        if (!long.TryParse(s, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out n) || n <= 0)
            return false;
        normalized = n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return true;
    }

    internal static bool IsPositiveNumericId(string s)
    {
        if (string.IsNullOrEmpty(s) || s.Length > 64) return false;
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] < '0' || s[i] > '9') return false;
        }
        long n;
        return long.TryParse(s, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out n) && n > 0;
    }

    private static bool IsBareNumericSongId(string s)
    {
        return !string.IsNullOrEmpty(s) && IsPositiveNumericId(s) && TrimLeadingZeros(s).Length >= 5;
    }

    internal static bool IsQqSongMidToken(string s)
    {
        if (string.IsNullOrEmpty(s) || s.Length < 10 || s.Length > 20) return false;
        var hasLetter = false;
        var hasDigit = false;
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            var isLetter = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
            var isDigit = c >= '0' && c <= '9';
            if (!isLetter && !isDigit) return false;
            if (isLetter) hasLetter = true;
            if (isDigit) hasDigit = true;
        }
        return hasLetter && hasDigit;
    }

    private static bool IsBareQqSongMidToken(string s)
    {
        if (!IsQqSongMidToken(s)) return false;
        var letters = 0;
        var digits = 0;
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c >= '0' && c <= '9') digits++;
            else letters++;
        }
        return letters >= 2 && digits >= 2;
    }

    private static string TrimLeadingZeros(string digits)
    {
        var trimmed = (digits ?? "").TrimStart('0');
        return trimmed.Length > 0 ? trimmed : "0";
    }

    /// <summary>「点歌」后面直接跟平台前缀（少了空格）也认：点歌qq 起风了。</summary>
    private static bool LooksLikePlatformHead(string rest)
    {
        var space = rest.IndexOfAny(Separators);
        var head = (space > 0 ? rest.Substring(0, space) : rest).ToLowerInvariant();

        SongSource ignored;
        return TryMapPrefix(head, out ignored);
    }

    private static bool TryMapPrefix(string head, out SongSource source)
    {
        switch (head)
        {
            case "wy":
            case "wyy":
            case "网易":
            case "网易云":
                source = SongSource.Netease;
                return true;

            case "qq":
            case "qqmusic":
            case "qq音乐":
                source = SongSource.QQ;
                return true;

            case "am":
            case "apple":
            case "applemusic":
                source = SongSource.AppleMusic;
                return true;

            case "bv":
            case "bili":
            case "bilibili":
            case "b站":
                source = SongSource.Bilibili;
                return true;

            case "local":
            case "本地":
                source = SongSource.Local;
                return true;

            default:
                source = SongSource.Auto;
                return false;
        }
    }

    private static bool IsSeparator(char c)
    {
        return c == ':' || c == '：' || c == ',' || c == '，' || c == '-' || c == '、';
    }

    private static SongRequest Build(string raw, SongSource source, string query, string requester, long uid, bool isId, bool isVideo)
    {
        return new SongRequest
        {
            Raw = raw,
            Source = source,
            Query = query.Trim(),
            Requester = string.IsNullOrWhiteSpace(requester)
                ? "未知"
                : requester.Trim().Replace('\r', ' ').Replace('\n', ' '),
            RequesterUid = uid,
            IsId = isId,
            IsVideo = isVideo
        };
    }
}
