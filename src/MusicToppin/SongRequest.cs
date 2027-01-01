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
        get { return ((int)Source) + "|" + (IsVideo ? "v:" : "s:") + (IsId ? "id:" : "") + Query.Trim().ToLowerInvariant(); }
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
    private static readonly Regex NeteaseUrlPattern = new Regex(
        @"(?:^|https?://)(?:y\.)?music\.163\.com/(?:#/)?(?:m/)?song(?:(?:\?[^#\s]*&|\?)id=|/)(\d+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex QqUrlPattern = new Regex(
        @"(?:^|https?://)(?:[a-z0-9-]+\.)?y\.qq\.com/(?:n/(?:ryqq/songDetail|yqq/song)/([0-9a-zA-Z]+)(?:_num)?(?:\.html)?|[^\s]*[?&](?:songmid|songid)=([0-9a-zA-Z]+))",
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
            TryExtractPlatformSongUrl(rest, out urlSource, out urlId))
        {
            request = Build(raw, urlSource, urlId, requester, uid, isId: true, isVideo: false);
            return true;
        }

        // mid:xxx / songmid:xxx 显式 QQ songmid（兼容带/不带 qq 前缀）
        var midMatch = QqMidExplicitPattern.Match(query);
        if (midMatch.Success)
        {
            if (source == SongSource.Netease || source == SongSource.Local || source == SongSource.AppleMusic) return false;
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

        var ne = NeteaseUrlPattern.Match(text);
        if (ne.Success && IsPositiveNumericId(ne.Groups[1].Value))
        {
            source = SongSource.Netease;
            id = TrimLeadingZeros(ne.Groups[1].Value);
            return true;
        }

        var qq = QqUrlPattern.Match(text);
        if (qq.Success)
        {
            var token = qq.Groups[1].Success ? qq.Groups[1].Value : qq.Groups[2].Value;
            if (IsQqSongMidToken(token))
            {
                source = SongSource.QQ;
                id = token;
                return true;
            }
            if (IsPositiveNumericId(token))
            {
                source = SongSource.QQ;
                id = TrimLeadingZeros(token);
                return true;
            }
        }

        return false;
    }

    internal static bool IsPositiveNumericId(string s)
    {
        if (string.IsNullOrEmpty(s) || s.Length > 18) return false;
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] < '0' || s[i] > '9') return false;
        }
        long n;
        return long.TryParse(s, out n) && n > 0;
    }

    private static bool IsBareNumericSongId(string s)
    {
        return !string.IsNullOrEmpty(s) && s.Length >= 5 && IsPositiveNumericId(s);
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
