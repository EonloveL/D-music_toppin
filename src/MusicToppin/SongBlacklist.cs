using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MusicToppin;

internal enum BlacklistRuleType
{
    TitleKeyword = 0,
    ArtistKeyword = 1,
    ExactId = 2
}

internal enum BlacklistPlatform
{
    Any = 0,
    Netease = 1,
    QQ = 2,
    Bilibili = 3
}

internal sealed class BlacklistRule
{
    public BlacklistRuleType Type;
    public BlacklistPlatform Platform;
    public string Value = "";
    public string NormalizedValue = "";

    public string TypeLabel
    {
        get
        {
            switch (Type)
            {
                case BlacklistRuleType.ArtistKeyword: return "歌手关键字";
                case BlacklistRuleType.ExactId: return "精确歌曲 ID";
                default: return "歌名关键字";
            }
        }
    }

    public string PlatformLabel
    {
        get
        {
            switch (Platform)
            {
                case BlacklistPlatform.Netease: return "网易云";
                case BlacklistPlatform.QQ: return "QQ音乐";
                case BlacklistPlatform.Bilibili: return "B站";
                default: return "全部平台";
            }
        }
    }

    public string Key => ((int)Type) + "|" + ((int)Platform) + "|" + NormalizedValue;
}

internal struct BlacklistImportResult
{
    public int Added;
    public int Duplicates;
    public int Invalid;
}

internal struct BlacklistAddResult
{
    public bool Added;
    public bool Duplicate;
    public string Error;
    public BlacklistRule Rule;
}

/// <summary>
/// 禁歌黑名单纯逻辑：支持歌名关键字、歌手关键字、精确平台歌曲 ID / BV 号。
/// 全部按普通文本匹配（绝不使用用户文本做正则），零外部依赖，可独立单元测试。
/// </summary>
internal sealed class SongBlacklist
{
    public const int MaxRuleLength = 120;
    public const int MaxRuleCount = 2000;

    private static readonly Regex NeteaseIdParam = new Regex(@"(?:[?&]id=|song/|[#/]song\?id=|^id[:：])(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex QQMidPattern = new Regex(@"songDetail/([0-9a-zA-Z]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex BvPattern = new Regex(@"(BV[0-9a-zA-Z]{10})", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex MultiSpace = new Regex(@"\s+", RegexOptions.Compiled);

    private readonly object _lock = new object();
    private readonly List<BlacklistRule> _rules = new List<BlacklistRule>();
    private readonly HashSet<string> _keys = new HashSet<string>(StringComparer.Ordinal);

    public int Count
    {
        get { lock (_lock) return _rules.Count; }
    }

    public List<BlacklistRule> Snapshot()
    {
        lock (_lock) return new List<BlacklistRule>(_rules);
    }

    public static string NormalizeText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        return MultiSpace.Replace(text.Trim(), " ").ToLowerInvariant();
    }

    public static BlacklistPlatform PlatformFromLabel(string label)
    {
        var s = (label ?? "").Trim().ToLowerInvariant();
        if (s.Contains("网易") || s == "wy" || s == "netease") return BlacklistPlatform.Netease;
        if (s.Contains("qq") || s.Contains("腾讯")) return BlacklistPlatform.QQ;
        if (s.Contains("b站") || s.Contains("bili") || s == "bv") return BlacklistPlatform.Bilibili;
        return BlacklistPlatform.Any;
    }

    public static BlacklistPlatform PlatformFromSource(SongSource source)
    {
        switch (source)
        {
            case SongSource.Netease: return BlacklistPlatform.Netease;
            case SongSource.QQ: return BlacklistPlatform.QQ;
            case SongSource.Bilibili: return BlacklistPlatform.Bilibili;
            default: return BlacklistPlatform.Any;
        }
    }

    /// <summary>尝试从 URL / id: / BV 号中提取精确歌曲 ID。</summary>
    public static bool TryExtractExactId(string raw, BlacklistPlatform hint, out BlacklistPlatform platform, out string id)
    {
        platform = hint;
        id = "";
        var text = (raw ?? "").Trim();
        if (text.Length == 0) return false;

        var bv = BvPattern.Match(text);
        if (bv.Success)
        {
            platform = BlacklistPlatform.Bilibili;
            id = bv.Groups[1].Value.ToUpperInvariant();
            return true;
        }

        var qq = QQMidPattern.Match(text);
        if (qq.Success)
        {
            platform = BlacklistPlatform.QQ;
            id = qq.Groups[1].Value;
            return true;
        }

        var wy = NeteaseIdParam.Match(text);
        if (wy.Success)
        {
            platform = BlacklistPlatform.Netease;
            id = wy.Groups[1].Value;
            return true;
        }

        if (hint == BlacklistPlatform.Netease)
        {
            long num;
            if (long.TryParse(text, out num) && num > 0)
            {
                id = num.ToString();
                return true;
            }
        }
        if (hint == BlacklistPlatform.QQ && IsSimpleAlphaNum(text))
        {
            id = text;
            return true;
        }

        // 无平台提示的纯数字默认归网易云
        if (hint == BlacklistPlatform.Any)
        {
            long num;
            if (long.TryParse(text, out num) && num > 0)
            {
                platform = BlacklistPlatform.Netease;
                id = num.ToString();
                return true;
            }
        }

        if (hint != BlacklistPlatform.Any && text.Length > 0 && !text.Contains(" "))
        {
            id = text;
            return true;
        }
        return false;
    }

    private static bool IsSimpleAlphaNum(string s)
    {
        if (string.IsNullOrEmpty(s) || s.Length > 40) return false;
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (!char.IsLetterOrDigit(c) && c != '_' && c != '-') return false;
        }
        return true;
    }

    public BlacklistAddResult AddRule(BlacklistRuleType type, BlacklistPlatform platform, string rawValue)
    {
        var value = (rawValue ?? "").Trim();
        if (value.Length == 0)
        {
            return new BlacklistAddResult { Error = "规则内容不能为空" };
        }
        if (value.Length > MaxRuleLength)
        {
            return new BlacklistAddResult { Error = "规则长度不能超过 " + MaxRuleLength + " 个字符" };
        }

        string normalized;
        if (type == BlacklistRuleType.ExactId)
        {
            BlacklistPlatform resolvedPlatform;
            string extracted;
            if (!TryExtractExactId(value, platform, out resolvedPlatform, out extracted))
            {
                return new BlacklistAddResult { Error = "无法识别精确歌曲 ID（支持网易云数字 ID、QQ songmid、BV 号或歌曲链接）" };
            }
            platform = resolvedPlatform;
            value = extracted;
            normalized = platform == BlacklistPlatform.Bilibili
                ? extracted.ToUpperInvariant()
                : extracted.ToLowerInvariant();
        }
        else
        {
            value = MultiSpace.Replace(value, " ");
            normalized = value.ToLowerInvariant();
            if (type == BlacklistRuleType.ArtistKeyword) platform = BlacklistPlatform.Any;
        }

        var rule = new BlacklistRule
        {
            Type = type,
            Platform = platform,
            Value = value,
            NormalizedValue = normalized
        };

        lock (_lock)
        {
            if (_rules.Count >= MaxRuleCount)
            {
                return new BlacklistAddResult { Error = "黑名单规则已达上限（" + MaxRuleCount + " 条）" };
            }
            if (!_keys.Add(rule.Key))
            {
                return new BlacklistAddResult { Duplicate = true, Rule = rule };
            }
            _rules.Add(rule);
            return new BlacklistAddResult { Added = true, Rule = rule };
        }
    }

    public bool RemoveByKey(string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        lock (_lock)
        {
            if (!_keys.Remove(key)) return false;
            _rules.RemoveAll(r => string.Equals(r.Key, key, StringComparison.Ordinal));
            return true;
        }
    }

    public int RemoveMany(IEnumerable<string> keys)
    {
        if (keys == null) return 0;
        var set = new HashSet<string>(keys, StringComparer.Ordinal);
        if (set.Count == 0) return 0;
        lock (_lock)
        {
            var removed = _rules.RemoveAll(r => set.Contains(r.Key));
            foreach (var k in set) _keys.Remove(k);
            return removed;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _rules.Clear();
            _keys.Clear();
        }
    }

    /// <summary>第一道防线：入队前按请求原文/ID 预检。</summary>
    public BlacklistRule MatchRequest(SongRequest request)
    {
        if (request == null) return null;
        var platform = PlatformFromSource(request.Source);
        var query = (request.Query ?? "").Trim();
        var normQuery = NormalizeText(query);

        // 检查请求里是否含精确 ID 或 BV
        BlacklistPlatform extractedPlatform = platform;
        string extractedId = "";
        var hasId = false;
        if (request.IsVideo)
        {
            extractedPlatform = BlacklistPlatform.Bilibili;
            extractedId = query.ToUpperInvariant();
            hasId = extractedId.Length > 0;
        }
        else if (request.IsId)
        {
            extractedPlatform = platform == BlacklistPlatform.Any ? BlacklistPlatform.Netease : platform;
            extractedId = query;
            hasId = extractedId.Length > 0;
        }
        else
        {
            hasId = TryExtractExactId(query, platform, out extractedPlatform, out extractedId) &&
                    (extractedPlatform == BlacklistPlatform.Bilibili || query.IndexOf("id=", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     query.IndexOf("songDetail/", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        var normId = extractedPlatform == BlacklistPlatform.Bilibili
            ? extractedId.ToUpperInvariant()
            : extractedId.ToLowerInvariant();

        lock (_lock)
        {
            for (var i = 0; i < _rules.Count; i++)
            {
                var r = _rules[i];
                if (r.Type == BlacklistRuleType.ExactId)
                {
                    if (hasId && r.Platform == extractedPlatform && string.Equals(r.NormalizedValue, normId, StringComparison.Ordinal))
                        return r;
                    continue;
                }

                if (r.Platform != BlacklistPlatform.Any && platform != BlacklistPlatform.Any && r.Platform != platform)
                    continue;

                if (normQuery.Length > 0 && normQuery.Contains(r.NormalizedValue))
                    return r;
            }
        }
        return null;
    }

    /// <summary>第二道防线：预览或正式解析出真实歌名、歌手、平台 ID 后校验。</summary>
    public BlacklistRule MatchResolved(string title, string artist, string sourceLabel, string platformId)
    {
        var platform = PlatformFromLabel(sourceLabel);
        var normTitle = NormalizeText(title);
        var normArtist = NormalizeText(artist);
        var normId = platform == BlacklistPlatform.Bilibili
            ? (platformId ?? "").Trim().ToUpperInvariant()
            : (platformId ?? "").Trim().ToLowerInvariant();

        lock (_lock)
        {
            for (var i = 0; i < _rules.Count; i++)
            {
                var r = _rules[i];
                if (r.Type == BlacklistRuleType.ExactId)
                {
                    if (normId.Length > 0 && r.Platform == platform && string.Equals(r.NormalizedValue, normId, StringComparison.Ordinal))
                        return r;
                    continue;
                }

                if (r.Type == BlacklistRuleType.ArtistKeyword)
                {
                    if (normArtist.Length > 0 && normArtist.Contains(r.NormalizedValue))
                        return r;
                    continue;
                }

                if (r.Platform != BlacklistPlatform.Any && platform != BlacklistPlatform.Any && r.Platform != platform)
                    continue;

                if (normTitle.Length > 0 && normTitle.Contains(r.NormalizedValue))
                    return r;
            }
        }
        return null;
    }

    public static string FormatRejectMessage(BlacklistRule rule)
    {
        if (rule == null) return "主播已拉黑该歌曲";
        if (rule.Type == BlacklistRuleType.ArtistKeyword) return "主播已拉黑该歌手";
        return "主播已拉黑该歌曲";
    }

    /// <summary>导出 UTF-8 人类可读文本（带 # 注释）。</summary>
    public string ExportText()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Music Toppin 禁歌黑名单（UTF-8）");
        sb.AppendLine("# 格式：类型|平台|内容");
        sb.AppendLine("# 类型：title / artist / id；平台：any / netease / qq / bilibili");
        lock (_lock)
        {
            foreach (var r in _rules)
            {
                var typeCode = r.Type == BlacklistRuleType.ArtistKeyword ? "artist"
                    : (r.Type == BlacklistRuleType.ExactId ? "id" : "title");
                var platCode = r.Platform == BlacklistPlatform.Netease ? "netease"
                    : (r.Platform == BlacklistPlatform.QQ ? "qq"
                    : (r.Platform == BlacklistPlatform.Bilibili ? "bilibili" : "any"));
                sb.Append(typeCode).Append('|').Append(platCode).Append('|').AppendLine(r.Value);
            }
        }
        return sb.ToString();
    }

    /// <summary>合并导入（自动去重，支持 # 注释行）。</summary>
    public BlacklistImportResult ImportText(string content)
    {
        var result = new BlacklistImportResult();
        if (string.IsNullOrEmpty(content)) return result;

        var lines = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;

            BlacklistRuleType type = BlacklistRuleType.TitleKeyword;
            BlacklistPlatform platform = BlacklistPlatform.Any;
            string value = line;

            var parts = line.Split(new[] { '|' }, 3);
            if (parts.Length == 3)
            {
                var t = parts[0].Trim().ToLowerInvariant();
                if (t == "artist" || t == "歌手") type = BlacklistRuleType.ArtistKeyword;
                else if (t == "id" || t == "精确id" || t == "歌曲id") type = BlacklistRuleType.ExactId;
                else if (t == "title" || t == "歌名") type = BlacklistRuleType.TitleKeyword;
                else { result.Invalid++; continue; }

                var p = parts[1].Trim().ToLowerInvariant();
                if (p == "netease" || p == "wy" || p == "网易云") platform = BlacklistPlatform.Netease;
                else if (p == "qq" || p == "qq音乐") platform = BlacklistPlatform.QQ;
                else if (p == "bilibili" || p == "bv" || p == "b站") platform = BlacklistPlatform.Bilibili;
                else if (p == "any" || p == "all" || p == "全部" || p.Length == 0) platform = BlacklistPlatform.Any;
                else { result.Invalid++; continue; }

                value = parts[2].Trim();
            }
            else if (parts.Length == 2)
            {
                var t = parts[0].Trim().ToLowerInvariant();
                if (t == "artist" || t == "歌手") type = BlacklistRuleType.ArtistKeyword;
                else if (t == "id") type = BlacklistRuleType.ExactId;
                else if (t == "title" || t == "歌名") type = BlacklistRuleType.TitleKeyword;
                else { result.Invalid++; continue; }
                value = parts[1].Trim();
            }

            var add = AddRule(type, platform, value);
            if (add.Added) result.Added++;
            else if (add.Duplicate) result.Duplicates++;
            else result.Invalid++;
        }
        return result;
    }

    public static string ReadTextAutoEncoding(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

        try
        {
            var utf8Strict = new UTF8Encoding(false, true);
            return utf8Strict.GetString(bytes);
        }
        catch
        {
            // 中文 Windows 常见的 GBK/ANSI 文本兜底
            return Encoding.GetEncoding(936).GetString(bytes);
        }
    }

    public static string DefaultFilePath
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MusicToppin", "blacklist.txt");
        }
    }

    public void LoadFromFile(string path = null)
    {
        var file = string.IsNullOrWhiteSpace(path) ? DefaultFilePath : path;
        if (!File.Exists(file)) return;
        try
        {
            var text = ReadTextAutoEncoding(file);
            Clear();
            ImportText(text);
        }
        catch (Exception ex)
        {
            Logger.Write("blacklist load: " + ex.Message);
        }
    }

    public bool SaveToFile(string path = null)
    {
        var file = string.IsNullOrWhiteSpace(path) ? DefaultFilePath : path;
        try
        {
            var dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = file + ".tmp";
            File.WriteAllText(tmp, ExportText(), new UTF8Encoding(false));
            if (File.Exists(file)) File.Delete(file);
            File.Move(tmp, file);
            return true;
        }
        catch (Exception ex)
        {
            Logger.Write("blacklist save: " + ex.Message);
            return false;
        }
    }
}
