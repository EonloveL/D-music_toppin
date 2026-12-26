using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace MusicToppin;

internal enum RequestStatsLoadResult
{
    FileNotFound = 0,
    Loaded = 1,
    LoadFailedKeptMemory = 2
}

/// <summary>一条用于年度统计的完整点歌记录（记录解析后的真实标题/歌手/平台/BV号、锚定 B 站 UID、点歌时间与直播场次信息）。</summary>
internal sealed class RequestStatsRecord
{
    public DateTime RequestedAtUtc = DateTime.UtcNow;
    public string LiveSessionId = "";
    public DateTime? LiveStartUtc;
    public int LiveElapsedSeconds = -1;
    public bool IsVideo;
    public string Platform = "";
    public string TrackId = "";
    public string Title = "";
    public string Artist = "";
    public string Requester = "";
    public long RequesterUid;
}

/// <summary>长期年度点歌统计日志仓库（最多保留 50,000 条，独立于 300 条追溯历史，线程安全、原子落盘、零外部依赖）。</summary>
internal sealed class RequestStatsLogStore
{
    public const int MaxEntries = 50000;
    private static readonly DateTime UnixEpochUtc = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly object FileIoLock = new object();
    private static readonly char[] TabCrLfChars = { '\t', '\r', '\n' };

    private readonly object _lock = new object();
    private readonly List<RequestStatsRecord> _records = new List<RequestStatsRecord>();

    public int Count
    {
        get { lock (_lock) return _records.Count; }
    }

    public static string DefaultFilePath
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MusicToppin", "request-stats-log.tsv");
        }
    }

    public RequestStatsRecord Record(
        string title,
        string artist,
        string platform,
        string trackId,
        string requester,
        long requesterUid,
        DateTime utcNow,
        bool isVideo,
        string liveSessionId = "",
        DateTime? liveStartUtc = null,
        int liveElapsedSeconds = -1)
    {
        var rec = BuildRecord(title, artist, platform, trackId, requester, requesterUid, utcNow, isVideo, liveSessionId, liveStartUtc, liveElapsedSeconds);
        if (rec == null) return null;

        lock (_lock)
        {
            _records.Add(rec);
            TrimToMaxEntries(_records);
        }
        return CloneRecord(rec);
    }

    public RequestStatsRecord RecordSong(
        ResolvedSong song,
        string requester,
        long requesterUid,
        DateTime utcNow,
        bool isVideo,
        string fallbackBvid = "",
        string liveSessionId = "",
        DateTime? liveStartUtc = null,
        int liveElapsedSeconds = -1)
    {
        if (song == null) return null;
        var bvid = (fallbackBvid ?? "").Trim();
        var trackId = !string.IsNullOrWhiteSpace(song.TrackId) ? song.TrackId.Trim() : bvid;
        var platform = !string.IsNullOrWhiteSpace(song.SourceLabel)
            ? song.SourceLabel.Trim()
            : ((isVideo || bvid.Length > 0) ? "B站" : "");
        return Record(
            song.Title,
            song.Artist,
            platform,
            trackId,
            requester,
            requesterUid,
            utcNow,
            isVideo,
            liveSessionId,
            liveStartUtc,
            liveElapsedSeconds);
    }

    /// <summary>首次升级启用年度统计日志时，从已有 300 条点歌历史导入有真实歌手/标题的记录（过滤未解析 BV 占位与原始查询词）。</summary>
    public int SeedFromHistoryIfEmpty(IList<RequestHistoryEntry> historyEntries)
    {
        if (historyEntries == null || historyEntries.Count == 0) return 0;
        var added = 0;
        lock (_lock)
        {
            if (_records.Count > 0) return 0;
            // historyEntries 最新在前，倒序插入保持时间正序；判空、过滤、插入与裁剪在同一把锁内原子完成
            for (var i = historyEntries.Count - 1; i >= 0; i--)
            {
                var e = historyEntries[i];
                if (e == null || string.IsNullOrWhiteSpace(e.Title)) continue;
                if (string.Equals((e.Requester ?? "").Trim(), "本地测试", StringComparison.Ordinal)) continue;

                var title = e.Title.Trim();
                var trackId = (e.TrackId ?? "").Trim();
                if (string.IsNullOrWhiteSpace(e.Artist) &&
                    (trackId.Length == 0 || IsBvPlaceholderTitle(title) || string.Equals(title, trackId, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var rec = BuildRecord(e.Title, e.Artist, e.Platform, e.TrackId, e.Requester, 0, e.RequestedAtUtc, e.IsVideo, "", null, -1);
                if (rec != null)
                {
                    _records.Add(rec);
                    added++;
                }
            }
            TrimToMaxEntries(_records);
        }
        return added;
    }

    public List<RequestStatsRecord> Snapshot()
    {
        lock (_lock)
        {
            var copy = new List<RequestStatsRecord>(_records.Count);
            for (var i = 0; i < _records.Count; i++) copy.Add(CloneRecord(_records[i]));
            return copy;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _records.Clear();
        }
    }

    public string Serialize()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Music Toppin 年度点歌统计明细（UTF-8）");
        sb.AppendLine("# 列：reqUnix\tliveSessionId\tliveStartUnix\tliveElapsedSec\tisVideo\tplatform\ttrackId\trequester\trequesterUid\ttitle\tartist");
        lock (_lock)
        {
            for (var i = 0; i < _records.Count; i++)
            {
                var r = _records[i];
                var reqUnix = ToUnixSeconds(r.RequestedAtUtc);
                var liveStartUnix = r.LiveStartUtc.HasValue ? ToUnixSeconds(r.LiveStartUtc.Value) : 0L;
                sb.Append(reqUnix.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(EscapeTsvField(r.LiveSessionId)).Append('\t')
                  .Append(liveStartUnix.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(r.LiveElapsedSeconds.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(r.IsVideo ? '1' : '0').Append('\t')
                  .Append(EscapeTsvField(r.Platform)).Append('\t')
                  .Append(EscapeTsvField(r.TrackId)).Append('\t')
                  .Append(EscapeTsvField(r.Requester)).Append('\t')
                  .Append(r.RequesterUid.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(EscapeTsvField(r.Title)).Append('\t')
                  .AppendLine(EscapeTsvField(r.Artist));
            }
        }
        return sb.ToString();
    }

    public int Deserialize(string raw)
    {
        int rawDataLines, malformedLines;
        var parsed = ParseRecords(raw, out rawDataLines, out malformedLines);
        TrimToMaxEntries(parsed);
        lock (_lock)
        {
            _records.Clear();
            _records.AddRange(parsed);
            return _records.Count;
        }
    }

    public RequestStatsLoadResult LoadFromFile(string path = null)
    {
        var file = string.IsNullOrWhiteSpace(path) ? DefaultFilePath : path;
        lock (FileIoLock)
        {
            try
            {
                if (!File.Exists(file)) return RequestStatsLoadResult.FileNotFound;

                byte[] bytes;
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    using (var ms = new MemoryStream())
                    {
                        fs.CopyTo(ms);
                        bytes = ms.ToArray();
                    }
                }

                var text = DecodeBytes(bytes);
                int rawDataLines, malformedLines;
                var parsed = ParseRecords(text, out rawDataLines, out malformedLines);

                // 0 字节 / 仅表头 / 全无效行 / 大面积结构撕裂损坏：保留内存原数据，绝不以残缺文件覆盖
                if (rawDataLines == 0 || parsed.Count == 0 || malformedLines >= 10)
                {
                    Logger.Write("request stats log load: incomplete/corrupt file rejected (dataLines=" + rawDataLines + ", valid=" + parsed.Count + ", malformed=" + malformedLines + "), keeping in-memory data");
                    return RequestStatsLoadResult.LoadFailedKeptMemory;
                }

                TrimToMaxEntries(parsed);
                lock (_lock)
                {
                    _records.Clear();
                    _records.AddRange(parsed);
                }
                return RequestStatsLoadResult.Loaded;
            }
            catch (Exception ex)
            {
                Logger.Write("request stats log load failed (keeping in-memory data): " + ex.Message);
                return RequestStatsLoadResult.LoadFailedKeptMemory;
            }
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
                // 规范化全路径：非法 NUL / 超长路径在此处即抛异常并返回 false
                var fullFile = Path.GetFullPath(file);
                if (Directory.Exists(fullFile)) return false;
                var dir = Path.GetDirectoryName(fullFile);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                var newBytes = new UTF8Encoding(false).GetBytes(Serialize());

                if (File.Exists(fullFile))
                {
                    // 目标被外部 FileShare.None 独占锁定时快速失败返回 false（与读者 FileShare.Read 不冲突）
                    using (var probe = new FileStream(fullFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                    }

                    // 内容未变化时直接跳过物理覆写，避免重复写放大与外部只读读者冲突（读校验用共享模式）
                    byte[] existing = null;
                    try { existing = ReadAllBytesShared(fullFile); } catch { }
                    if (existing != null && ByteArraysEqual(existing, newBytes))
                    {
                        return true;
                    }
                }

                tmp = fullFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllBytes(tmp, newBytes);
                if (!AtomicReplaceFile(tmp, fullFile))
                {
                    return false;
                }
                tmp = null;
                return true;
            }
            catch (Exception ex)
            {
                Logger.Write("request stats log save failed: " + ex.Message);
                return false;
            }
            finally
            {
                try { if (tmp != null && File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }
    }

    public static string ExportCsv(IList<RequestStatsRecord> records)
    {
        var sb = new StringBuilder();
        sb.AppendLine("点歌时间,直播场次,开播时间,已开播时长,类型,平台,曲目ID/BV号,标题/歌曲名(解析后),歌手/UP主,点歌用户,点歌B站UID");
        if (records != null)
        {
            for (var i = 0; i < records.Count; i++)
            {
                var r = records[i];
                if (r == null) continue;
                var localReq = ToLocal(r.RequestedAtUtc).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                var localLive = r.LiveStartUtc.HasValue
                    ? ToLocal(r.LiveStartUtc.Value).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                    : "";
                var elapsed = r.LiveElapsedSeconds >= 0 ? FormatDuration(r.LiveElapsedSeconds) : "";
                sb.Append(CsvCell(localReq)).Append(',')
                  .Append(CsvCell(r.LiveSessionId)).Append(',')
                  .Append(CsvCell(localLive)).Append(',')
                  .Append(CsvCell(elapsed)).Append(',')
                  .Append(CsvCell(r.IsVideo ? "视频(BV)" : "音乐")).Append(',')
                  .Append(CsvCell(r.Platform)).Append(',')
                  .Append(CsvCell(r.TrackId)).Append(',')
                  .Append(CsvCell(r.Title)).Append(',')
                  .Append(CsvCell(r.Artist)).Append(',')
                  .Append(CsvCell(r.Requester)).Append(',')
                  .AppendLine(r.RequesterUid > 0 ? r.RequesterUid.ToString(CultureInfo.InvariantCulture) : "");
            }
        }
        return sb.ToString();
    }

    public static string FormatDuration(int seconds)
    {
        if (seconds < 0) return "";
        var ts = TimeSpan.FromSeconds(seconds);
        return ((int)ts.TotalHours).ToString("00") + ":" + ts.Minutes.ToString("00") + ":" + ts.Seconds.ToString("00");
    }

    internal static bool IsBvPlaceholderTitle(string title)
    {
        var t = (title ?? "").Trim();
        if (t.Length != 12) return false;
        if (t[0] != 'B' && t[0] != 'b') return false;
        if (t[1] != 'V') return false;
        for (var i = 2; i < t.Length; i++)
        {
            var c = t[i];
            var isAlphaNum = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
            if (!isAlphaNum) return false;
        }
        return true;
    }

    private static RequestStatsRecord BuildRecord(
        string title,
        string artist,
        string platform,
        string trackId,
        string requester,
        long requesterUid,
        DateTime utcNow,
        bool isVideo,
        string liveSessionId,
        DateTime? liveStartUtc,
        int liveElapsedSeconds)
    {
        var cleanTitle = NormalizeField(title);
        if (cleanTitle.Length == 0) return null;

        var reqUtc = NormalizeUtc(utcNow);
        DateTime? normLiveStart = liveStartUtc.HasValue ? NormalizeUtc(liveStartUtc.Value) : (DateTime?)null;
        var elapsed = liveElapsedSeconds;
        if (elapsed < 0 && normLiveStart.HasValue)
        {
            var diffSec = (reqUtc - normLiveStart.Value).TotalSeconds;
            elapsed = (diffSec >= 0 && diffSec <= int.MaxValue) ? (int)Math.Floor(diffSec) : -1;
        }

        return new RequestStatsRecord
        {
            RequestedAtUtc = reqUtc,
            LiveSessionId = NormalizeField(liveSessionId),
            LiveStartUtc = normLiveStart,
            LiveElapsedSeconds = elapsed < 0 ? -1 : elapsed,
            IsVideo = isVideo,
            Platform = NormalizeField(platform),
            TrackId = NormalizeField(trackId),
            Title = cleanTitle,
            Artist = NormalizeField(artist),
            Requester = NormalizeField(requester),
            RequesterUid = requesterUid > 0 ? requesterUid : 0
        };
    }

    private static RequestStatsRecord CloneRecord(RequestStatsRecord r)
    {
        if (r == null) return null;
        return new RequestStatsRecord
        {
            RequestedAtUtc = r.RequestedAtUtc,
            LiveSessionId = r.LiveSessionId,
            LiveStartUtc = r.LiveStartUtc,
            LiveElapsedSeconds = r.LiveElapsedSeconds,
            IsVideo = r.IsVideo,
            Platform = r.Platform,
            TrackId = r.TrackId,
            Title = r.Title,
            Artist = r.Artist,
            Requester = r.Requester,
            RequesterUid = r.RequesterUid
        };
    }

    private static List<RequestStatsRecord> ParseRecords(string raw, out int rawDataLines, out int malformedLines)
    {
        var parsed = new List<RequestStatsRecord>();
        rawDataLines = 0;
        malformedLines = 0;
        if (string.IsNullOrEmpty(raw)) return parsed;

        // 字符串首字符若为 BOM 先剥离（不可依赖 StartsWith("\uFEFF") 的文化比较）
        if (raw.Length > 0 && raw[0] == '\uFEFF') raw = raw.Substring(1);

        var lines = raw.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line)) continue;
            var trimmedStart = line.TrimStart();
            if (trimmedStart.StartsWith("#", StringComparison.Ordinal)) continue;

            rawDataLines++;
            var cols = line.Split('\t');
            if (cols.Length != 11) { malformedLines++; continue; }

            long reqUnix;
            if (!long.TryParse(cols[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out reqUnix))
            {
                malformedLines++;
                continue;
            }

            var title = NormalizeField(UnescapeTsvField(cols[9]));
            if (title.Length == 0) { malformedLines++; continue; }

            DateTime reqUtc;
            try
            {
                reqUtc = UnixEpochUtc.AddSeconds(reqUnix);
            }
            catch
            {
                malformedLines++;
                continue;
            }

            long liveStartUnix;
            DateTime? liveStartUtc = null;
            if (long.TryParse(cols[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out liveStartUnix) && liveStartUnix > 0)
            {
                try { liveStartUtc = UnixEpochUtc.AddSeconds(liveStartUnix); } catch { liveStartUtc = null; }
            }

            int elapsed;
            if (!int.TryParse(cols[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out elapsed) || elapsed < 0)
                elapsed = -1;

            long uid;
            if (!long.TryParse(cols[8].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out uid)) uid = 0;

            parsed.Add(new RequestStatsRecord
            {
                RequestedAtUtc = reqUtc,
                LiveSessionId = NormalizeField(UnescapeTsvField(cols[1])),
                LiveStartUtc = liveStartUtc,
                LiveElapsedSeconds = elapsed,
                IsVideo = cols[4].Trim() == "1",
                Platform = NormalizeField(UnescapeTsvField(cols[5])),
                TrackId = NormalizeField(UnescapeTsvField(cols[6])),
                Requester = NormalizeField(UnescapeTsvField(cols[7])),
                RequesterUid = uid > 0 ? uid : 0,
                Title = title,
                Artist = NormalizeField(UnescapeTsvField(cols[10]))
            });
        }
        return parsed;
    }

    private static void TrimToMaxEntries(List<RequestStatsRecord> list)
    {
        if (list.Count > MaxEntries) list.RemoveRange(0, list.Count - MaxEntries);
    }

    private static string NormalizeField(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var s = value.IndexOfAny(TabCrLfChars) >= 0
            ? value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')
            : value;
        return s.Trim();
    }

    /// <summary>对反斜杠与未配对 UTF-16 代理做可逆 ASCII 转义，保证写盘为合法 UTF-8 且读盘无损还原。</summary>
    private static string EscapeTsvField(string value)
    {
        var s = NormalizeField(value);
        if (s.Length == 0) return s;

        var needsEscape = false;
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '\\') { needsEscape = true; break; }
            if (c >= '\uD800' && c <= '\uDBFF')
            {
                if (i + 1 < s.Length && s[i + 1] >= '\uDC00' && s[i + 1] <= '\uDFFF') { i++; continue; }
                needsEscape = true;
                break;
            }
            if (c >= '\uDC00' && c <= '\uDFFF') { needsEscape = true; break; }
        }
        if (!needsEscape) return s;

        var sb = new StringBuilder(s.Length + 16);
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '\\') { sb.Append('\\').Append('\\'); continue; }
            if (c >= '\uD800' && c <= '\uDBFF' && i + 1 < s.Length && s[i + 1] >= '\uDC00' && s[i + 1] <= '\uDFFF')
            {
                sb.Append(c).Append(s[++i]);
                continue;
            }
            if (c >= '\uD800' && c <= '\uDFFF')
            {
                sb.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                continue;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }

    private static string UnescapeTsvField(string value)
    {
        if (string.IsNullOrEmpty(value) || value.IndexOf('\\') < 0) return value ?? "";

        var sb = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (c != '\\' || i + 1 >= value.Length)
            {
                sb.Append(c);
                continue;
            }
            var next = value[i + 1];
            if (next == '\\')
            {
                sb.Append('\\');
                i++;
            }
            else if (next == 'u' && i + 5 < value.Length &&
                     IsHex(value[i + 2]) && IsHex(value[i + 3]) && IsHex(value[i + 4]) && IsHex(value[i + 5]))
            {
                var code = (int.Parse(value.Substring(i + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                sb.Append((char)code);
                i += 5;
            }
            else
            {
                sb.Append('\\');
            }
        }
        return sb.ToString();
    }

    private static bool IsHex(char c)
    {
        return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
    }

    private static string DecodeBytes(byte[] bytes)
    {
        if (bytes.Length == 0) return "";
        // 只按 BOM 识别 UTF-16 / 带 BOM UTF-8；无 BOM 一律按 UTF-8（绝不回退 GBK 造成整本乱码）
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return new UTF8Encoding(false, false).GetString(bytes, 3, bytes.Length - 3);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        return new UTF8Encoding(false, false).GetString(bytes, 0, bytes.Length);
    }

    private static byte[] ReadAllBytesShared(string file)
    {
        using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            using (var ms = new MemoryStream())
            {
                fs.CopyTo(ms);
                return ms.ToArray();
            }
        }
    }

    private static bool ByteArraysEqual(byte[] a, byte[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        for (var i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    private static bool AtomicReplaceFile(string tmpFullPath, string targetFullPath)
    {
        // 首选 Win10+ NTFS POSIX 原子重命名（单次命名空间替换，无需先删除目标，不与只读读者冲突）
        var renameStart = Environment.TickCount;
        var posixSupported = true;
        while (true)
        {
            int err;
            if (TryPosixRename(tmpFullPath, targetFullPath, out err))
            {
                return true;
            }
            if (err == 87 || err == 50 || err == 1 || err == 120 || err == 17)
            {
                posixSupported = false;
                break;
            }
            if (err != 5 && err != 32 && err != 183 && err != 1175)
            {
                posixSupported = false;
                break;
            }
            if (Environment.TickCount - renameStart > 800) break;
            Thread.SpinWait(120);
        }

        // 非 NTFS 或不支持 POSIX rename 的环境：回退到 File.Replace / MoveFileEx 原子替换（绝不使用非原子 File.Copy 覆盖）
        var fallbackStart = Environment.TickCount;
        while (true)
        {
            try
            {
                if (File.Exists(targetFullPath)) File.Replace(tmpFullPath, targetFullPath, null);
                else File.Move(tmpFullPath, targetFullPath);
                return true;
            }
            catch (Exception ex)
            {
                var ioEx = ex as IOException;
                if (ioEx != null && posixSupported)
                {
                    // POSIX rename 已支持但刚才因瞬时锁失败，回退路径再试 MoveFileEx
                }
                try
                {
                    if (MoveFileEx(tmpFullPath, targetFullPath, 0x1)) return true;
                }
                catch { }
            }

            if (Environment.TickCount - fallbackStart > 800) return false;
            Thread.SpinWait(120);
        }
    }

    private static bool TryPosixRename(string srcFullPath, string dstFullPath, out int win32Error)
    {
        IntPtr hSrc = CreateFile(srcFullPath, 0x00010000 /* DELETE */, 0x1 | 0x2 | 0x4, IntPtr.Zero, 3 /* OPEN_EXISTING */, 0, IntPtr.Zero);
        if (hSrc.ToInt64() == -1 || hSrc == IntPtr.Zero)
        {
            win32Error = Marshal.GetLastWin32Error();
            return false;
        }
        try
        {
            var ntPath = dstFullPath.StartsWith(@"\\??\", StringComparison.Ordinal) ? dstFullPath : (@"\\??\" + dstFullPath);
            var name = ntPath.ToCharArray();
            var offsetLen = IntPtr.Size == 8 ? 16 : 8;
            var offsetName = IntPtr.Size == 8 ? 20 : 12;
            var total = offsetName + (name.Length + 1) * 2;
            var buf = Marshal.AllocHGlobal(total);
            try
            {
                for (var i = 0; i < total; i++) Marshal.WriteByte(buf, i, 0);
                Marshal.WriteInt32(buf, 0, 0x1 | 0x2); // FILE_RENAME_FLAG_REPLACE_IF_EXISTS | POSIX_SEMANTICS
                Marshal.WriteIntPtr(buf, IntPtr.Size == 8 ? 8 : 4, IntPtr.Zero);
                Marshal.WriteInt32(buf, offsetLen, name.Length * 2);
                Marshal.Copy(name, 0, new IntPtr(buf.ToInt64() + offsetName), name.Length);
                var ok = SetFileInformationByHandle(hSrc, 22 /* FileRenameInfoEx */, buf, (uint)total);
                win32Error = ok ? 0 : Marshal.GetLastWin32Error();
                return ok;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
        finally
        {
            CloseHandle(hSrc);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetFileInformationByHandle(IntPtr hFile, int FileInformationClass, IntPtr lpFileInformation, uint dwBufferSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool MoveFileEx(string lpExistingFileName, string lpNewFileName, int dwFlags);

    private static string CsvCell(string val)
    {
        var s = val ?? "";
        if (NeedsFormulaPrefix(s)) s = "'" + s;
        if (s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }

    private static bool NeedsFormulaPrefix(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        if (s[0] == '\t' || s[0] == '\r') return true;
        var idx = 0;
        while (idx < s.Length && (s[idx] == ' ' || s[idx] == '\t')) idx++;
        if (idx >= s.Length) return false;
        var c = s[idx];
        if (c == '=' || c == '+' || c == '@') return true;
        // 负号仅在构成算术/函数表达式（如 -2+3、-(...)）时中和；纯负数 ID（-123）与列表短横（- 歌名）保留原文
        if (c == '-' && idx + 1 < s.Length)
        {
            var rest = s.Substring(idx + 1);
            var first = rest[0];
            var looksExpr = first == '(' || (first >= '0' && first <= '9');
            if (looksExpr)
            {
                for (var i = 1; i < rest.Length; i++)
                {
                    var rc = rest[i];
                    if (rc == '+' || rc == '-' || rc == '*' || rc == '=' || rc == '(') return true;
                }
            }
        }
        return false;
    }

    private static DateTime NormalizeUtc(DateTime dt)
    {
        if (dt.Kind == DateTimeKind.Local) return dt.ToUniversalTime();
        if (dt.Kind == DateTimeKind.Unspecified) return DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        return dt;
    }

    private static DateTime ToLocal(DateTime dt)
    {
        return dt.Kind == DateTimeKind.Local
            ? dt
            : DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToLocalTime();
    }

    private static long ToUnixSeconds(DateTime utc)
    {
        return (long)(NormalizeUtc(utc) - UnixEpochUtc).TotalSeconds;
    }
}
