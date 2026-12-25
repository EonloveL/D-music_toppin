using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MusicToppin;

/// <summary>一条入队的点歌请求历史记录（含成功起播与入队后未播成/被跳过；不含未命中弹幕与默认歌单）。</summary>
internal sealed class RequestHistoryEntry
{
    public string Title = "";
    public string Artist = "";
    public string Platform = "";
    public string TrackId = "";
    public string Requester = "";
    public DateTime RequestedAtUtc = DateTime.UtcNow;
    public bool IsVideo;

    public string DisplayTitle =>
        string.IsNullOrEmpty(Artist) ? Title : (Title + " - " + Artist);

    public string PlatformSummary
    {
        get
        {
            if (SongBlacklist.PlatformFromLabel(Platform) == BlacklistPlatform.Local)
                return "本地";
            if (!string.IsNullOrWhiteSpace(TrackId))
                return string.IsNullOrWhiteSpace(Platform) ? TrackId : (Platform + " · " + TrackId);
            return string.IsNullOrWhiteSpace(Platform) ? "未知" : Platform;
        }
    }
}

/// <summary>点歌历史持久化仓库（线程安全、最新在前、最多保留 300 条、零外部依赖）。</summary>
internal sealed class RequestHistoryStore
{
    public const int MaxEntries = 300;
    private static readonly DateTime UnixEpochUtc = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly object FileIoLock = new object();

    private readonly object _lock = new object();
    private readonly List<RequestHistoryEntry> _entries = new List<RequestHistoryEntry>();

    public int Count
    {
        get { lock (_lock) return _entries.Count; }
    }

    public RequestHistoryEntry Record(
        string title,
        string artist,
        string platform,
        string trackId,
        string requester,
        DateTime utcNow,
        bool isVideo = false)
    {
        var cleanTitle = (title ?? "").Trim();
        if (cleanTitle.Length == 0) return null;

        DateTime normalizedUtc;
        if (utcNow.Kind == DateTimeKind.Local) normalizedUtc = utcNow.ToUniversalTime();
        else if (utcNow.Kind == DateTimeKind.Unspecified) normalizedUtc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        else normalizedUtc = utcNow;

        var entry = new RequestHistoryEntry
        {
            Title = cleanTitle,
            Artist = (artist ?? "").Trim(),
            Platform = (platform ?? "").Trim(),
            TrackId = (trackId ?? "").Trim(),
            Requester = (requester ?? "").Trim(),
            RequestedAtUtc = normalizedUtc,
            IsVideo = isVideo
        };

        lock (_lock)
        {
            _entries.Insert(0, entry);
            if (_entries.Count > MaxEntries)
            {
                _entries.RemoveRange(MaxEntries, _entries.Count - MaxEntries);
            }
        }
        return entry;
    }

    public RequestHistoryEntry RecordSong(
        ResolvedSong song,
        string requester,
        DateTime utcNow,
        bool isVideo = false,
        string fallbackBvid = "")
    {
        if (song == null) return null;
        var bvid = (fallbackBvid ?? "").Trim();
        var trackId = !string.IsNullOrWhiteSpace(song.TrackId) ? song.TrackId.Trim() : bvid;
        var platform = !string.IsNullOrWhiteSpace(song.SourceLabel)
            ? song.SourceLabel.Trim()
            : ((isVideo || bvid.Length > 0) ? "B站" : "");
        return Record(song.Title, song.Artist, platform, trackId, requester, utcNow, isVideo);
    }

    public List<RequestHistoryEntry> Snapshot(string filter = "")
    {
        string[] tokens = null;
        if (!string.IsNullOrWhiteSpace(filter))
        {
            tokens = filter.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        }

        lock (_lock)
        {
            if (tokens == null || tokens.Length == 0)
            {
                return new List<RequestHistoryEntry>(_entries);
            }

            var result = new List<RequestHistoryEntry>();
            for (var i = 0; i < _entries.Count; i++)
            {
                var e = _entries[i];
                var allMatched = true;
                for (var t = 0; t < tokens.Length; t++)
                {
                    var tok = tokens[t];
                    if (!ContainsIgnoreCase(e.Title, tok) &&
                        !ContainsIgnoreCase(e.Artist, tok) &&
                        !ContainsIgnoreCase(e.Platform, tok) &&
                        !ContainsIgnoreCase(e.TrackId, tok) &&
                        !ContainsIgnoreCase(e.Requester, tok))
                    {
                        allMatched = false;
                        break;
                    }
                }
                if (allMatched) result.Add(e);
            }
            return result;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _entries.Clear();
        }
    }

    public static string DefaultFilePath
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MusicToppin", "request-history.tsv");
        }
    }

    public string Serialize()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Music Toppin 点歌历史（UTF-8）");
        lock (_lock)
        {
            for (var i = 0; i < _entries.Count; i++)
            {
                var e = _entries[i];
                var unixSec = (long)(e.RequestedAtUtc - UnixEpochUtc).TotalSeconds;
                sb.Append(unixSec.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.IsVideo ? '1' : '0').Append('\t')
                  .Append(SanitizeField(e.Platform)).Append('\t')
                  .Append(SanitizeField(e.TrackId)).Append('\t')
                  .Append(SanitizeField(e.Requester)).Append('\t')
                  .Append(SanitizeField(e.Title)).Append('\t')
                  .AppendLine(SanitizeField(e.Artist));
            }
        }
        return sb.ToString();
    }

    public int Deserialize(string raw)
    {
        var parsed = new List<RequestHistoryEntry>();
        if (!string.IsNullOrEmpty(raw))
        {
            var lines = raw.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (var i = 0; i < lines.Length && parsed.Count < MaxEntries; i++)
            {
                var line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (line.TrimStart().StartsWith("#", StringComparison.Ordinal)) continue;

                var cols = line.Split('\t');
                if (cols.Length != 7) continue;

                long unixSec;
                if (!long.TryParse(cols[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out unixSec))
                    continue;

                var title = cols[5].Trim();
                if (title.Length == 0) continue;

                DateTime utc;
                try
                {
                    utc = UnixEpochUtc.AddSeconds(unixSec);
                }
                catch
                {
                    continue;
                }

                parsed.Add(new RequestHistoryEntry
                {
                    RequestedAtUtc = utc,
                    IsVideo = cols[1].Trim() == "1",
                    Platform = cols[2].Trim(),
                    TrackId = cols[3].Trim(),
                    Requester = cols[4].Trim(),
                    Title = title,
                    Artist = cols[6].Trim()
                });
            }
        }

        lock (_lock)
        {
            _entries.Clear();
            _entries.AddRange(parsed);
            return _entries.Count;
        }
    }

    public void LoadFromFile(string path = null)
    {
        var file = string.IsNullOrWhiteSpace(path) ? DefaultFilePath : path;
        if (!File.Exists(file)) return;
        try
        {
            var text = SongBlacklist.ReadTextAutoEncoding(file);
            var loaded = new RequestHistoryStore();
            var count = loaded.Deserialize(text);
            if (count == 0 && HasDataLines(text))
            {
                Logger.Write("request history load: file contains no valid entries, keeping existing in-memory history");
                return;
            }
            var snap = loaded.Snapshot();
            lock (_lock)
            {
                _entries.Clear();
                _entries.AddRange(snap);
            }
        }
        catch (Exception ex)
        {
            Logger.Write("request history load: " + ex.Message);
        }
    }

    public bool SaveToFile(string path = null)
    {
        var file = string.IsNullOrWhiteSpace(path) ? DefaultFilePath : path;
        lock (FileIoLock)
        {
            string tmp = null;
            try
            {
                var dir = Path.GetDirectoryName(file);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                tmp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(tmp, Serialize(), new UTF8Encoding(false));
                // 同目录临时文件原子替换，避免覆盖到一半断电/崩溃把整本历史截断；File.Replace 不可用时退回覆盖复制
                if (File.Exists(file))
                {
                    try { File.Replace(tmp, file, null); }
                    catch { File.Copy(tmp, file, true); }
                }
                else
                {
                    File.Move(tmp, file);
                }
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                return true;
            }
            catch (Exception ex)
            {
                Logger.Write("request history save: " + ex.Message);
                try { if (tmp != null && File.Exists(tmp)) File.Delete(tmp); } catch { }
                return false;
            }
        }
    }

    private static bool HasDataLines(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.Length > 0 && !trimmed.StartsWith("#", StringComparison.Ordinal)) return true;
        }
        return false;
    }

    private static string SanitizeField(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        return value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
    }

    private static bool ContainsIgnoreCase(string source, string token)
    {
        return !string.IsNullOrEmpty(source) &&
               source.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}

/// <summary>点歌历史与黑名单之间的纯逻辑桥接（精确 BV/ID 优先，本地曲目绝不误判为 QQ songmid）。</summary>
internal static class RequestHistoryBlacklist
{
    public static bool TryBuildRule(
        RequestHistoryEntry entry,
        out BlacklistRuleType type,
        out BlacklistPlatform platform,
        out string value)
    {
        type = BlacklistRuleType.TitleKeyword;
        platform = BlacklistPlatform.Any;
        value = "";
        if (entry == null) return false;

        var plat = SongBlacklist.PlatformFromLabel(entry.Platform);
        if ((entry.IsVideo || plat == BlacklistPlatform.Bilibili) && !string.IsNullOrWhiteSpace(entry.TrackId))
        {
            BlacklistPlatform resolvedPlat;
            string extracted;
            if (SongBlacklist.TryExtractExactId(entry.TrackId, BlacklistPlatform.Bilibili, out resolvedPlat, out extracted) &&
                resolvedPlat == BlacklistPlatform.Bilibili)
            {
                type = BlacklistRuleType.ExactId;
                platform = BlacklistPlatform.Bilibili;
                value = extracted;
                return true;
            }
        }
        else if ((plat == BlacklistPlatform.Netease || plat == BlacklistPlatform.QQ) && !string.IsNullOrWhiteSpace(entry.TrackId))
        {
            BlacklistPlatform resolvedPlat;
            string extracted;
            if (SongBlacklist.TryExtractExactId(entry.TrackId, plat, out resolvedPlat, out extracted) &&
                resolvedPlat == plat)
            {
                type = BlacklistRuleType.ExactId;
                platform = resolvedPlat;
                value = extracted;
                return true;
            }
        }

        if (!string.IsNullOrWhiteSpace(entry.Title))
        {
            type = BlacklistRuleType.TitleKeyword;
            platform = BlacklistPlatform.Any;
            value = entry.Title.Trim();
            return true;
        }
        return false;
    }

    public static List<BlacklistRule> FindMatchingRules(SongBlacklist blacklist, RequestHistoryEntry entry)
    {
        var matches = new List<BlacklistRule>();
        if (blacklist == null || entry == null) return matches;

        var platform = SongBlacklist.PlatformFromLabel(entry.Platform);
        var normTitle = SongBlacklist.NormalizeText(entry.Title);
        var normArtist = SongBlacklist.NormalizeText(entry.Artist);
        var normId = (entry.TrackId ?? "").Trim();

        var rules = blacklist.Snapshot();
        for (var i = 0; i < rules.Count; i++)
        {
            var r = rules[i];
            if (r.Type == BlacklistRuleType.ExactId)
            {
                if (normId.Length > 0 && r.Platform == platform && string.Equals(r.NormalizedValue, normId, StringComparison.Ordinal))
                    matches.Add(r);
                continue;
            }

            if (r.Type == BlacklistRuleType.ArtistKeyword)
            {
                if (normArtist.Length > 0 && normArtist.Contains(r.NormalizedValue))
                    matches.Add(r);
                continue;
            }

            if (r.Platform != BlacklistPlatform.Any && r.Platform != platform)
                continue;

            if (normTitle.Length > 0 && normTitle.Contains(r.NormalizedValue))
                matches.Add(r);
        }
        return matches;
    }

    public static bool IsBlacklisted(SongBlacklist blacklist, RequestHistoryEntry entry, out BlacklistRule primaryMatch)
    {
        primaryMatch = null;
        if (blacklist == null || entry == null) return false;
        primaryMatch = blacklist.MatchResolved(entry.Title, entry.Artist, entry.Platform, entry.TrackId);
        return primaryMatch != null;
    }

    public static bool IsBroadRule(BlacklistRule rule, RequestHistoryEntry entry)
    {
        if (rule == null) return false;
        if (rule.Type == BlacklistRuleType.ArtistKeyword) return true;
        if (rule.Type == BlacklistRuleType.TitleKeyword)
        {
            var normTitle = entry != null ? SongBlacklist.NormalizeText(entry.Title) : "";
            return !string.Equals(rule.NormalizedValue, normTitle, StringComparison.Ordinal);
        }
        return false;
    }

    public static BlacklistAddResult AddEntry(SongBlacklist blacklist, RequestHistoryEntry entry)
    {
        if (blacklist == null) return new BlacklistAddResult { Error = "黑名单未初始化" };
        BlacklistRuleType type;
        BlacklistPlatform platform;
        string value;
        if (!TryBuildRule(entry, out type, out platform, out value))
            return new BlacklistAddResult { Error = "无法为该历史记录生成黑名单规则" };
        return blacklist.AddRule(type, platform, value);
    }

    public static int RemoveEntry(SongBlacklist blacklist, RequestHistoryEntry entry, out List<BlacklistRule> removedRules)
    {
        removedRules = new List<BlacklistRule>();
        if (blacklist == null || entry == null) return 0;
        var matched = FindMatchingRules(blacklist, entry);
        if (matched.Count == 0) return 0;
        var keys = new List<string>(matched.Count);
        for (var i = 0; i < matched.Count; i++) keys.Add(matched[i].Key);
        var removed = blacklist.RemoveMany(keys);
        if (removed > 0) removedRules.AddRange(matched);
        return removed;
    }

    public static string DescribeStatus(BlacklistRule hit)
    {
        if (hit == null) return "正常";
        switch (hit.Type)
        {
            case BlacklistRuleType.ExactId: return "已拉黑（ID）";
            case BlacklistRuleType.ArtistKeyword: return "已拉黑（歌手）";
            default: return "已拉黑（歌名）";
        }
    }
}
