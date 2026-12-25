using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MusicToppin;

/// <summary>热更新前保存的待播点歌。</summary>
internal sealed class QueueSnapshot
{
    public DateTime SavedAtUtc;
    public List<SongRequest> Requests = new List<SongRequest>();

    /// <summary>升级瞬间正在播放的歌曲；null = 当时没有应用内播放。</summary>
    public SongRequest CurrentRequest;

    /// <summary>与 Requests 平行的来源标记（付费留言 ID / 本地测试标记），旧格式缺省为 0/false。</summary>
    public List<long> ItemSuperChatIds = new List<long>();
    public List<bool> ItemLocalTestFlags = new List<bool>();
    /// <summary>与 Requests 平行的插队层级（2=SC, 1=送礼, 0=普通）与显式置顶标记；旧格式按付费留言 ID 推导。</summary>
    public List<int> ItemPriorityTiers = new List<int>();
    public List<bool> ItemPinnedFlags = new List<bool>();
    public long CurrentSuperChatId;
    public bool CurrentIsLocalTest;

    /// <summary>升级瞬间当前歌曲已播放秒数。</summary>
    public double CurrentPositionSeconds;
}

/// <summary>
/// 把点歌队列落盘到 %LOCALAPPDATA%\MusicToppin\pending-queue.txt，
/// 热更新/重启后恢复，避免更新时把观众点的歌弄丢。
/// 纯文本 + Base64 字段，避免歌名/昵称里的分隔符和换行破坏格式。
/// </summary>
internal static class QueuePersistence
{
    private const string Header = "# MusicToppin pending queue v1";
    // 普通上限 20 + 付费留言允许的 3 首溢出
    private const int MaxItems = 23;

    public static string FilePath
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MusicToppin");
            return Path.Combine(dir, "pending-queue.txt");
        }
    }

    public static string Encode(IEnumerable<SongRequest> requests, DateTime savedAtUtc, SongRequest current = null, double currentPositionSeconds = 0,
        IList<long> itemSuperChatIds = null, IList<bool> itemLocalTestFlags = null, long currentSuperChatId = 0, bool currentIsLocalTest = false,
        IList<int> itemPriorityTiers = null, IList<bool> itemPinnedFlags = null)
    {
        var sb = new StringBuilder();
        sb.Append(Header).Append('\n');
        sb.Append("saved=").Append(savedAtUtc.Ticks).Append('\n');

        if (current != null && !string.IsNullOrWhiteSpace(current.Query))
        {
            sb.Append("current=")
              .Append(B64(current.Raw)).Append('|')
              .Append((int)current.Source).Append('|')
              .Append(B64(current.Query)).Append('|')
              .Append(B64(current.Requester)).Append('|')
              .Append(current.RequesterUid).Append('|')
              .Append(current.IsId ? '1' : '0').Append('|')
              .Append(current.IsVideo ? '1' : '0').Append('|')
              .Append(currentPositionSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
              .Append(B64(current.HintTitle)).Append('|')
              .Append(B64(current.HintArtist)).Append('|')
              .Append(currentSuperChatId.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('|')
              .Append(currentIsLocalTest ? '1' : '0')
              .Append('\n');
        }

        var count = 0;
        if (requests != null)
        {
            var srcIndex = 0;
            foreach (var request in requests)
            {
                var idx = srcIndex++;
                if (request == null || string.IsNullOrWhiteSpace(request.Query)) continue;
                if (count >= MaxItems) break;
                count++;

                long scId = itemSuperChatIds != null && idx < itemSuperChatIds.Count ? itemSuperChatIds[idx] : 0;
                var localTest = itemLocalTestFlags != null && idx < itemLocalTestFlags.Count && itemLocalTestFlags[idx];
                var tier = itemPriorityTiers != null && idx < itemPriorityTiers.Count
                    ? Math.Max(0, Math.Min(2, itemPriorityTiers[idx]))
                    : (scId != 0 ? QueueItem.PrioritySuperChat : 0);
                var pinned = itemPinnedFlags != null && idx < itemPinnedFlags.Count
                    ? itemPinnedFlags[idx]
                    : (scId != 0);

                sb.Append("item=")
                  .Append(B64(request.Raw)).Append('|')
                  .Append((int)request.Source).Append('|')
                  .Append(B64(request.Query)).Append('|')
                  .Append(B64(request.Requester)).Append('|')
                  .Append(request.RequesterUid).Append('|')
                  .Append(request.IsId ? '1' : '0').Append('|')
                  .Append(request.IsVideo ? '1' : '0').Append('|')
                  .Append(scId.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                  .Append(localTest ? '1' : '0').Append('|')
                  .Append(tier).Append('|')
                  .Append(pinned ? '1' : '0')
                  .Append('\n');
            }
        }
        return sb.ToString();
    }

    public static QueueSnapshot Decode(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var snapshot = new QueueSnapshot();
        var hasHeader = false;

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.Length == 0) continue;

            if (string.Equals(line, Header, StringComparison.Ordinal))
            {
                hasHeader = true;
                continue;
            }

            if (line.StartsWith("saved=", StringComparison.Ordinal))
            {
                long ticks;
                if (long.TryParse(line.Substring(6), out ticks) && ticks > 0)
                {
                    try { snapshot.SavedAtUtc = new DateTime(ticks, DateTimeKind.Utc); }
                    catch { }
                }
                continue;
            }

            if (line.StartsWith("current=", StringComparison.Ordinal))
            {
                var cp = line.Substring(8).Split('|');
                if (cp.Length < 8) continue;
                var current = DecodeRequest(cp, 0);
                if (current == null) continue;
                if (cp.Length >= 10)
                {
                    TryB64(cp[8], out current.HintTitle);
                    TryB64(cp[9], out current.HintArtist);
                }
                double pos;
                if (!double.TryParse(cp[7], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out pos) || double.IsNaN(pos) || double.IsInfinity(pos) || pos < 0) pos = 0;
                if (cp.Length >= 11 && long.TryParse(cp[10], out var curSc) && curSc >= 0)
                    snapshot.CurrentSuperChatId = curSc;
                if (cp.Length >= 12)
                    snapshot.CurrentIsLocalTest = cp[11] == "1";
                snapshot.CurrentRequest = current;
                snapshot.CurrentPositionSeconds = pos;
                continue;
            }

            if (!line.StartsWith("item=", StringComparison.Ordinal)) continue;

            var parts = line.Substring(5).Split('|');
            if (parts.Length < 7) continue;

            var request = DecodeRequest(parts, 0);
            if (request == null) continue;
            snapshot.Requests.Add(request);
            long itemSc = 0;
            if (parts.Length >= 8 && long.TryParse(parts[7], out var parsedSc) && parsedSc >= 0) itemSc = parsedSc;
            snapshot.ItemSuperChatIds.Add(itemSc);
            snapshot.ItemLocalTestFlags.Add(parts.Length >= 9 && parts[8] == "1");
            int tier = itemSc != 0 ? QueueItem.PrioritySuperChat : 0;
            if (parts.Length >= 10 && int.TryParse(parts[9], out var parsedTier))
                tier = Math.Max(0, Math.Min(2, parsedTier));
            snapshot.ItemPriorityTiers.Add(tier);
            snapshot.ItemPinnedFlags.Add(parts.Length >= 11 ? parts[10] == "1" : itemSc != 0);

            if (snapshot.Requests.Count >= MaxItems) break;
        }

        return hasHeader ? snapshot : null;
    }

    private static SongRequest DecodeRequest(string[] parts, int offset)
    {
        if (parts == null || parts.Length < offset + 7) return null;
        string raw, query, requester;
        int source;
        long uid;
        if (!TryB64(parts[offset + 0], out raw) ||
            !int.TryParse(parts[offset + 1], out source) ||
            !TryB64(parts[offset + 2], out query) ||
            !TryB64(parts[offset + 3], out requester) ||
            !long.TryParse(parts[offset + 4], out uid))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(query)) return null;
        if (source < (int)SongSource.Auto || source > (int)SongSource.Local) return null;

        return new SongRequest
        {
            Raw = raw,
            Source = (SongSource)source,
            Query = query,
            Requester = requester,
            RequesterUid = uid,
            IsId = parts[offset + 5] == "1",
            IsVideo = parts[offset + 6] == "1",
            ReceivedAtUtc = DateTime.UtcNow
        };
    }

    public static bool Save(IEnumerable<SongRequest> requests, SongRequest current = null, double currentPositionSeconds = 0,
        IList<long> itemSuperChatIds = null, IList<bool> itemLocalTestFlags = null, long currentSuperChatId = 0, bool currentIsLocalTest = false,
        IList<int> itemPriorityTiers = null, IList<bool> itemPinnedFlags = null)
    {
        try
        {
            var path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, Encode(requests, DateTime.UtcNow, current, currentPositionSeconds,
                itemSuperChatIds, itemLocalTestFlags, currentSuperChatId, currentIsLocalTest,
                itemPriorityTiers, itemPinnedFlags), new UTF8Encoding(false));
            return true;
        }
        catch (Exception ex)
        {
            Logger.Write("queue save: " + ex.Message);
            return false;
        }
    }

    public static QueueSnapshot Load()
    {
        try
        {
            var path = FilePath;
            if (!File.Exists(path)) return null;

            var snapshot = Decode(File.ReadAllText(path, Encoding.UTF8));
            if (snapshot == null || snapshot.SavedAtUtc == default(DateTime))
            {
                Clear();
                return null;
            }

            // 太旧的队列不恢复，避免几天后突然放观众很久以前点的歌
            if (snapshot.SavedAtUtc != default(DateTime) &&
                DateTime.UtcNow - snapshot.SavedAtUtc > TimeSpan.FromHours(12))
            {
                Clear();
                return null;
            }

            return snapshot;
        }
        catch (Exception ex)
        {
            Logger.Write("queue load: " + ex.Message);
            return null;
        }
    }

    public static void Clear()
    {
        try
        {
            var path = FilePath;
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex)
        {
            Logger.Write("queue clear: " + ex.Message);
        }
    }

    private static string B64(string value)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? ""));
    }

    private static bool TryB64(string value, out string text)
    {
        text = "";
        try
        {
            text = Encoding.UTF8.GetString(Convert.FromBase64String(value ?? ""));
            return true;
        }
        catch
        {
            return false;
        }
    }
}
