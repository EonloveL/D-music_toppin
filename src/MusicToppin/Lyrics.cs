using System.Text;
using System.Text.RegularExpressions;

namespace MusicToppin;

internal sealed class LyricLine
{
    public TimeSpan Time;
    public string Text = "";
}

/// <summary>LRC 歌词解析：支持一行多个时间戳，纯函数可测。</summary>
internal static class LyricsParser
{
    private static readonly Regex KaraokeTag = new Regex(@"<\d{1,3}:\d{2}(?:[.:]\d{1,3})?>|<\d+,\d+(?:,\d+)?>", RegexOptions.Compiled);

    /// <summary>读取音频同目录同名 .lrc（兼容 UTF-8 / UTF-16 / GBK），并清洗增强型逐字标签。</summary>
    public static List<LyricLine> LoadLocalLrc(string audioPath)
    {
        if (string.IsNullOrWhiteSpace(audioPath)) return new List<LyricLine>();
        try
        {
            var lrcPath = Path.ChangeExtension(audioPath, ".lrc");
            if (string.IsNullOrEmpty(lrcPath) || !File.Exists(lrcPath)) return new List<LyricLine>();

            var fi = new FileInfo(lrcPath);
            if (fi.Length <= 0 || fi.Length > 2 * 1024 * 1024) return new List<LyricLine>();

            byte[] bytes;
            using (var fs = new FileStream(lrcPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                bytes = new byte[fs.Length];
                var read = 0;
                while (read < bytes.Length)
                {
                    var n = fs.Read(bytes, read, bytes.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
                if (read != bytes.Length) Array.Resize(ref bytes, read);
            }

            var text = DecodeTextAuto(bytes);
            // 本地歌词文件常见行首缩进（空格/Tab），预处理去掉行首空白再交给严格 Parse，
            // 保持全局 LyricsParser.Parse 的「行前空格不解析」契约与老测试不变。
            if (!string.IsNullOrEmpty(text))
            {
                var parts = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                for (var i = 0; i < parts.Length; i++) parts[i] = parts[i].TrimStart();
                text = string.Join("\n", parts);
            }
            return Parse(text);
        }
        catch (Exception ex)
        {
            Logger.Write("local lrc load: " + ex.Message);
            return new List<LyricLine>();
        }
    }

    public static string DecodeTextAuto(byte[] bytes)
    {
        if (bytes == null || bytes.Length == 0) return "";
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

        try
        {
            var strictUtf8 = new UTF8Encoding(false, true);
            return strictUtf8.GetString(bytes);
        }
        catch
        {
            try { return Encoding.GetEncoding(936).GetString(bytes); }
            catch { return Encoding.Default.GetString(bytes); }
        }
    }

    public static List<LyricLine> Parse(string lrc)
    {
        var lines = new List<LyricLine>();
        if (string.IsNullOrWhiteSpace(lrc)) return lines;

        lrc = lrc.TrimStart('﻿');

        foreach (var raw in lrc.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var text = raw;
            var times = new List<TimeSpan>();

            while (text.StartsWith("[", StringComparison.Ordinal))
            {
                var end = text.IndexOf(']');
                if (end < 0) break;

                var tag = text.Substring(1, end - 1);
                text = text.Substring(end + 1);

                TimeSpan t;
                if (TryParseTime(tag, out t)) times.Add(t);
            }

            var content = KaraokeTag.Replace(text, "").Trim();
            if (content.Length == 0 || times.Count == 0) continue;

            foreach (var t in times)
            {
                lines.Add(new LyricLine { Time = t, Text = content });
            }
        }

        lines.Sort((a, b) => a.Time.CompareTo(b.Time));
        return lines;
    }

    private static bool TryParseTime(string tag, out TimeSpan value)
    {
        value = TimeSpan.Zero;
        var parts = tag.Split(':');
        if (parts.Length < 2) return false;
        if (!int.TryParse(parts[0], out var minutes)) return false;

        double seconds;
        if (!double.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out seconds))
        {
            return false;
        }

        value = TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(seconds);
        return true;
    }
}

internal sealed class LyricsSnapshot
{
    public string Key = "";
    public string Title = "";
    public string Artist = "";
    public int Version;
    public bool Loading;
    public List<LyricLine> Lines = new List<LyricLine>();
}

/// <summary>当前歌曲的歌词缓存：按 source + id/mid 取一次，切歌重取。</summary>
internal static class LyricsService
{
    private static readonly object Sync = new object();
    private static readonly Dictionary<string, List<LyricLine>> Cache = new Dictionary<string, List<LyricLine>>(StringComparer.Ordinal);

    private static string _key = "";
    private static string _title = "";
    private static string _artist = "";
    private static List<LyricLine> _lines = new List<LyricLine>();
    private static int _version;
    private static readonly HashSet<string> _loading = new HashSet<string>(StringComparer.Ordinal);
    private static readonly HashSet<string> _failedKeys = new HashSet<string>(StringComparer.Ordinal);
    private static int _generation;

    public static void SetSong(string title, string artist, string sourceLabel, string pageUrl)
    {
        SetSongKey(GetKey(sourceLabel, pageUrl), title, artist);
    }

    /// <summary>外部播放器（Spotify / Apple Music / 网易云客户端等）没有应用内直链时按「歌名 + 歌手」搜歌词。</summary>
    public static void SetExternalSong(string title, string artist)
    {
        var key = "ext:" + NormalizeSongText(title) + "|" + NormalizeSongText(artist);
        if (key == "ext:|") return;
        SetSongKey(key, title, artist);
    }

    /// <summary>
    /// 本地音乐歌词：只读同名 .lrc，不联网查歌词；无 .lrc 时立即清空上一首歌词，
    /// 并递增代际号作废所有在途在线歌词请求。
    /// </summary>
    public static void SetLocalLyrics(string audioPath, string title, string artist)
    {
        var key = string.IsNullOrWhiteSpace(audioPath) ? "" : LocalLyricKey(audioPath);
        // key 仅做内容哈希指纹，避免 /lyrics/state 的 key 字段把本地音频绝对路径（含用户名）暴露出去
        lock (Sync)
        {
            if (key.Length > 0 && key == _key && _loading.Count == 0)
            {
                _title = title ?? "";
                _artist = artist ?? "";
                return;
            }
        }

        var lines = string.IsNullOrWhiteSpace(audioPath) ? new List<LyricLine>() : LyricsParser.LoadLocalLrc(audioPath);
        lock (Sync)
        {
            _generation++;
            _loading.Clear();
            _key = key;
            _title = title ?? "";
            _artist = artist ?? "";
            _lines = lines ?? new List<LyricLine>();
            _version++;
        }
    }

    private static string LocalLyricKey(string audioPath)
    {
        using (var sha = System.Security.Cryptography.SHA256.Create())
        {
            var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(audioPath.Trim().ToLowerInvariant()));
            var sb = new StringBuilder("local:");
            for (var i = 0; i < 12; i++) sb.Append(hash[i].ToString("x2"));
            return sb.ToString();
        }
    }

    private static void SetSongKey(string key, string title, string artist)
    {
        int generation;
        lock (Sync)
        {
            generation = _generation;
            // 没有可解析的来源：保持空状态，不要每个播放 tick 都自增版本号
            if (key.Length == 0)
            {
                if (_key.Length == 0)
                {
                    _title = title ?? "";
                    _artist = artist ?? "";
                    return;
                }

                _key = "";
                _title = title ?? "";
                _artist = artist ?? "";
                _lines = new List<LyricLine>();
                _version++;
                return;
            }

            if (key == _key && (_lines.Count > 0 || _failedKeys.Contains(key) || _loading.Contains(key) || Cache.ContainsKey(key)))
            {
                _title = title ?? "";
                _artist = artist ?? "";
                return;
            }

            _key = key;
            _title = title ?? "";
            _artist = artist ?? "";
            _lines = new List<LyricLine>();
            _version++;

            List<LyricLine> cached;
            if (Cache.TryGetValue(key, out cached))
            {
                _lines = cached;
                _failedKeys.Remove(key);
                return;
            }

            // 这首歌已经失败过：不要再每秒重试
            if (_failedKeys.Contains(key)) return;
            if (!_loading.Add(key)) return;
        }

        ThreadPool.QueueUserWorkItem(_ => Load(key, generation));
    }

    public static void Clear()
    {
        lock (Sync)
        {
            if (_key.Length == 0 && _lines.Count == 0 && _loading.Count == 0 &&
                _failedKeys.Count == 0 && _title.Length == 0 && _artist.Length == 0) return;

            // 让已发出的旧请求全部失效，避免 Clear 后很快切回同一首歌时被旧请求误标失败
            _generation++;
            _loading.Clear();
            _failedKeys.Clear();
            _key = "";
            _title = "";
            _artist = "";
            _lines = new List<LyricLine>();
            _version++;
        }
    }

    public static LyricsSnapshot Snapshot()
    {
        lock (Sync)
        {
            return new LyricsSnapshot
            {
                Key = _key,
                Title = _title,
                Artist = _artist,
                Version = _version,
                Loading = _key.Length > 0 && _loading.Contains(_key),
                Lines = new List<LyricLine>(_lines)
            };
        }
    }

    private static void Load(string key, int generation)
    {
        List<LyricLine> lines = null;
        try
        {
            if (key.StartsWith("ext:", StringComparison.Ordinal))
                lines = LoadExternal(key);
            else if (key.StartsWith("netease:", StringComparison.Ordinal))
                lines = LyricsParser.Parse(Netease.GetLyric(long.Parse(key.Substring(8))));
            else if (key.StartsWith("qq:", StringComparison.Ordinal))
                lines = LyricsParser.Parse(QQMusic.GetLyric(key.Substring(3)));
        }
        catch (Exception ex)
        {
            Logger.Write("lyrics load: " + ex.Message);
        }

        lock (Sync)
        {
            // Clear 后旧请求的结果全部丢弃，不能写入当前 key 或失败表
            if (generation != _generation) return;

            // 切歌导致旧请求被放弃：不要写成「无歌词」缓存，回到这首歌时还能重新请求
            if (lines == null && _key != key)
            {
                _loading.Remove(key);
                return;
            }

            if (lines != null)
            {
                // 成功但无歌词也缓存，避免无歌词歌曲每秒重试
                if (Cache.Count >= 200) Cache.Clear();
                Cache[key] = lines;
                _failedKeys.Remove(key);
            }
            else
            {
                // 这次请求失败：记住它，不再反复打接口
                if (_failedKeys.Count >= 200) _failedKeys.Clear();
                _failedKeys.Add(key);
            }

            if (_key == key)
            {
                _lines = lines ?? new List<LyricLine>();
                _version++;
            }

            _loading.Remove(key);
        }
    }

    private static List<LyricLine> LoadExternal(string key)
    {
        var body = key.Substring(4);
        var split = body.IndexOf('|');
        if (split <= 0) return new List<LyricLine>();
        var title = body.Substring(0, split);
        var artist = body.Substring(split + 1);
        var query = (title + " " + artist).Trim();

        try
        {
            var candidates = Netease.SearchTracks(query);
            var best = PickNetease(candidates, title, artist);
            if (best != null)
            {
                var lines = LyricsParser.Parse(Netease.GetLyric(best.Id));
                if (lines.Count > 0) return lines;
            }
        }
        catch (Exception ex) { Logger.Write("external lyrics netease: " + ex.Message); }

        // 已经切歌就不要再打 QQ 接口；返回 null 表示「放弃」，不写入无歌词缓存
        if (!IsCurrentKey(key)) return null;

        try
        {
            var candidates = QQMusic.SearchTracks(query);
            var best = PickQQ(candidates, title, artist);
            if (best != null)
            {
                var lines = LyricsParser.Parse(QQMusic.GetLyric(best.Mid));
                if (lines.Count > 0) return lines;
            }
        }
        catch (Exception ex) { Logger.Write("external lyrics qq: " + ex.Message); }

        return new List<LyricLine>();
    }

    private static bool IsCurrentKey(string key)
    {
        lock (Sync) return string.Equals(_key, key, StringComparison.Ordinal);
    }

    private static Netease.Candidate PickNetease(List<Netease.Candidate> candidates, string title, string artist)
    {
        if (candidates == null || candidates.Count == 0) return null;
        var best = candidates[0];
        var bestScore = -1;
        foreach (var candidate in candidates)
        {
            var score = MatchScore(candidate.Name, candidate.Artist, title, artist);
            if (score > bestScore) { bestScore = score; best = candidate; }
        }
        return bestScore >= 3 ? best : null;
    }

    private static QQMusic.Candidate PickQQ(List<QQMusic.Candidate> candidates, string title, string artist)
    {
        if (candidates == null || candidates.Count == 0) return null;
        var best = candidates[0];
        var bestScore = -1;
        foreach (var candidate in candidates)
        {
            var score = MatchScore(candidate.Name, candidate.Artist, title, artist);
            if (score > bestScore) { bestScore = score; best = candidate; }
        }
        return bestScore >= 3 ? best : null;
    }

    private static int MatchScore(string candidateName, string candidateArtist, string title, string artist)
    {
        var cName = NormalizeSongText(candidateName);
        var cArtist = NormalizeSongText(candidateArtist);
        var score = 0;
        if (cName.Length > 0 && cName == title) score += 6;
        else if (cName.Length > 0 && title.Length > 1 && (cName.Contains(title) || title.Contains(cName))) score += 3;
        if (cArtist.Length > 0 && artist.Length > 0 && (cArtist.Contains(artist) || artist.Contains(cArtist))) score += 2;
        if (cName.Length == 0) score -= 1;
        return score;
    }

    /// <summary>去掉括号内容/常见后缀并转小写，用于跨平台歌词匹配。</summary>
    private static string NormalizeSongText(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var text = value.ToLowerInvariant();
        text = Regex.Replace(text, @"\s*[\-–—]\s*(single|remaster(ed)?|live|radio edit|version|deluxe)\b.*$", "");
        text = Regex.Replace(text, @"\s*[\(\[（【].*?[\)\]）】]", "");
        text = Regex.Replace(text, @"[^\p{L}\p{N}]+", "");
        return text.Trim();
    }

    private static string GetKey(string sourceLabel, string pageUrl)
    {
        if (string.IsNullOrWhiteSpace(pageUrl)) return "";

        if (!string.IsNullOrWhiteSpace(sourceLabel) &&
            sourceLabel.IndexOf("网易云", StringComparison.Ordinal) >= 0)
        {
            var m = Regex.Match(pageUrl, @"[?&]id=(\d+)");
            if (m.Success) return "netease:" + m.Groups[1].Value;
        }

        if (!string.IsNullOrWhiteSpace(sourceLabel) &&
            sourceLabel.IndexOf("QQ", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            var idx = pageUrl.IndexOf("songDetail/", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                var tail = pageUrl.Substring(idx + "songDetail/".Length);
                var end = tail.IndexOfAny(new[] { '?', '#', '/' });
                var mid = end >= 0 ? tail.Substring(0, end) : tail;
                if (mid.Length > 0) return "qq:" + mid;
            }
        }

        return "";
    }
}
