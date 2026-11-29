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
}

/// <summary>
/// 把点歌队列落盘到 %LOCALAPPDATA%\MusicToppin\pending-queue.txt，
/// 热更新/重启后恢复，避免更新时把观众点的歌弄丢。
/// 纯文本 + Base64 字段，避免歌名/昵称里的分隔符和换行破坏格式。
/// </summary>
internal static class QueuePersistence
{
    private const string Header = "# MusicToppin pending queue v1";
    private const int MaxItems = 20;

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

    public static string Encode(IEnumerable<SongRequest> requests, DateTime savedAtUtc)
    {
        var sb = new StringBuilder();
        sb.Append(Header).Append('\n');
        sb.Append("saved=").Append(savedAtUtc.Ticks).Append('\n');

        var count = 0;
        if (requests != null)
        {
            foreach (var request in requests)
            {
                if (request == null || string.IsNullOrWhiteSpace(request.Query)) continue;
                if (count++ >= MaxItems) break;

                sb.Append("item=")
                  .Append(B64(request.Raw)).Append('|')
                  .Append((int)request.Source).Append('|')
                  .Append(B64(request.Query)).Append('|')
                  .Append(B64(request.Requester)).Append('|')
                  .Append(request.RequesterUid).Append('|')
                  .Append(request.IsId ? '1' : '0').Append('|')
                  .Append(request.IsVideo ? '1' : '0')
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

            if (!line.StartsWith("item=", StringComparison.Ordinal)) continue;

            var parts = line.Substring(5).Split('|');
            if (parts.Length != 7) continue;

            string raw, query, requester;
            int source;
            long uid;
            if (!TryB64(parts[0], out raw) ||
                !int.TryParse(parts[1], out source) ||
                !TryB64(parts[2], out query) ||
                !TryB64(parts[3], out requester) ||
                !long.TryParse(parts[4], out uid))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(query)) continue;
            if (source < (int)SongSource.Auto || source > (int)SongSource.Bilibili) continue;

            snapshot.Requests.Add(new SongRequest
            {
                Raw = raw,
                Source = (SongSource)source,
                Query = query,
                Requester = requester,
                RequesterUid = uid,
                IsId = parts[5] == "1",
                IsVideo = parts[6] == "1",
                ReceivedAtUtc = snapshot.SavedAtUtc == default(DateTime) ? DateTime.UtcNow : snapshot.SavedAtUtc
            });

            if (snapshot.Requests.Count >= MaxItems) break;
        }

        return hasHeader ? snapshot : null;
    }

    public static bool Save(IEnumerable<SongRequest> requests)
    {
        try
        {
            var path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, Encode(requests, DateTime.UtcNow), new UTF8Encoding(false));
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
