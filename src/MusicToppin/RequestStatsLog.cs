using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MusicToppin;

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

/// <summary>长期年度点歌统计日志仓库（最多保留 50,000 条，独立于 300 条追溯历史，线程安全、零外部依赖）。</summary>
internal sealed class RequestStatsLogStore
{
    public const int MaxEntries = 50000;
    private static readonly DateTime UnixEpochUtc = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly object FileIoLock = new object();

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
        var cleanTitle = (title ?? "").Trim();
        if (cleanTitle.Length == 0) return null;

        var reqUtc = NormalizeUtc(utcNow);
        DateTime? normLiveStart = liveStartUtc.HasValue ? NormalizeUtc(liveStartUtc.Value) : (DateTime?)null;
        var elapsed = liveElapsedSeconds;
        if (elapsed < 0 && normLiveStart.HasValue)
        {
            var diff = (int)Math.Floor((reqUtc - normLiveStart.Value).TotalSeconds);
            if (diff >= 0) elapsed = diff;
        }

        var rec = new RequestStatsRecord
        {
            RequestedAtUtc = reqUtc,
            LiveSessionId = (liveSessionId ?? "").Trim(),
            LiveStartUtc = normLiveStart,
            LiveElapsedSeconds = elapsed,
            IsVideo = isVideo,
            Platform = (platform ?? "").Trim(),
            TrackId = (trackId ?? "").Trim(),
            Title = cleanTitle,
            Artist = (artist ?? "").Trim(),
            Requester = (requester ?? "").Trim(),
            RequesterUid = requesterUid > 0 ? requesterUid : 0
        };

        lock (_lock)
        {
            _records.Add(rec);
            if (_records.Count > MaxEntries)
            {
                _records.RemoveRange(0, _records.Count - MaxEntries);
            }
        }
        return rec;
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

    /// <summary>首次升级启用年度统计日志时，若日志为空则从已有 300 条点歌历史平滑导入。</summary>
    public int SeedFromHistoryIfEmpty(IList<RequestHistoryEntry> historyEntries)
    {
        if (historyEntries == null || historyEntries.Count == 0) return 0;
        lock (_lock)
        {
            if (_records.Count > 0) return 0;
        }
        var added = 0;
        // historyEntries 最新在前，倒序插入保持时间正序
        for (var i = historyEntries.Count - 1; i >= 0; i--)
        {
            var e = historyEntries[i];
            if (e == null || string.IsNullOrWhiteSpace(e.Title)) continue;
            if (Record(e.Title, e.Artist, e.Platform, e.TrackId, e.Requester, 0, e.RequestedAtUtc, e.IsVideo) != null)
                added++;
        }
        return added;
    }

    public List<RequestStatsRecord> Snapshot()
    {
        lock (_lock)
        {
            return new List<RequestStatsRecord>(_records);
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
                  .Append(Sanitize(r.LiveSessionId)).Append('\t')
                  .Append(liveStartUnix.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(r.LiveElapsedSeconds.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(r.IsVideo ? '1' : '0').Append('\t')
                  .Append(Sanitize(r.Platform)).Append('\t')
                  .Append(Sanitize(r.TrackId)).Append('\t')
                  .Append(Sanitize(r.Requester)).Append('\t')
                  .Append(r.RequesterUid.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(Sanitize(r.Title)).Append('\t')
                  .AppendLine(Sanitize(r.Artist));
            }
        }
        return sb.ToString();
    }

    public int Deserialize(string raw)
    {
        var parsed = new List<RequestStatsRecord>();
        if (!string.IsNullOrEmpty(raw))
        {
            var lines = raw.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (line.TrimStart().StartsWith("#", StringComparison.Ordinal)) continue;

                var cols = line.Split('\t');
                if (cols.Length != 11) continue;

                long reqUnix;
                if (!long.TryParse(cols[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out reqUnix))
                    continue;

                var title = cols[9].Trim();
                if (title.Length == 0) continue;

                long liveStartUnix = 0;
                long.TryParse(cols[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out liveStartUnix);

                int elapsed = -1;
                int.TryParse(cols[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out elapsed);

                long uid = 0;
                long.TryParse(cols[8].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out uid);

                DateTime reqUtc;
                DateTime? liveStartUtc = null;
                try
                {
                    reqUtc = UnixEpochUtc.AddSeconds(reqUnix);
                    if (liveStartUnix > 0) liveStartUtc = UnixEpochUtc.AddSeconds(liveStartUnix);
                }
                catch
                {
                    continue;
                }

                parsed.Add(new RequestStatsRecord
                {
                    RequestedAtUtc = reqUtc,
                    LiveSessionId = cols[1].Trim(),
                    LiveStartUtc = liveStartUtc,
                    LiveElapsedSeconds = elapsed,
                    IsVideo = cols[4].Trim() == "1",
                    Platform = cols[5].Trim(),
                    TrackId = cols[6].Trim(),
                    Requester = cols[7].Trim(),
                    RequesterUid = uid > 0 ? uid : 0,
                    Title = title,
                    Artist = cols[10].Trim()
                });
            }
        }

        if (parsed.Count > MaxEntries)
        {
            parsed.RemoveRange(0, parsed.Count - MaxEntries);
        }

        lock (_lock)
        {
            _records.Clear();
            _records.AddRange(parsed);
            return _records.Count;
        }
    }

    public void LoadFromFile(string path = null)
    {
        var file = string.IsNullOrWhiteSpace(path) ? DefaultFilePath : path;
        if (!File.Exists(file)) return;
        try
        {
            var text = SongBlacklist.ReadTextAutoEncoding(file);
            var loaded = new RequestStatsLogStore();
            var count = loaded.Deserialize(text);
            if (count == 0 && HasDataLines(text))
            {
                Logger.Write("request stats log load: no valid records, keeping in-memory data");
                return;
            }
            var snap = loaded.Snapshot();
            lock (_lock)
            {
                _records.Clear();
                _records.AddRange(snap);
            }
        }
        catch (Exception ex)
        {
            Logger.Write("request stats log load: " + ex.Message);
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
                if (File.Exists(file)) File.Copy(tmp, file, true);
                else File.Move(tmp, file);
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                return true;
            }
            catch (Exception ex)
            {
                Logger.Write("request stats log save: " + ex.Message);
                try { if (tmp != null && File.Exists(tmp)) File.Delete(tmp); } catch { }
                return false;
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

    private static string CsvCell(string val)
    {
        var s = val ?? "";
        if (s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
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

    private static string Sanitize(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        return value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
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
}
