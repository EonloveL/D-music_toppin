using System.Net;
using System.Text;

namespace MusicToppin;

internal sealed class VideoCacheEntry
{
    public string Bvid = "";
    public string CacheKey = "";
    public int Quality = 64;
    public bool Foreground;
    public string Path = "";
    public long Total;
    public long Downloaded;
    public volatile bool Complete;
    public volatile bool Failed;
    public volatile bool Superseded;
    public string Error = "";
    public DateTime StartedUtc = DateTime.UtcNow;

    public readonly object Gate = new object();
}

/// <summary>
/// 视频点播的本地缓存：解析到 MP4 后立刻后台下载到 %TEMP%，叠加层页面从本地文件读，
/// 这样游戏抢带宽时只会影响“下载进度”，不会直接卡住播放（磁盘缓冲吸收抖动）。
/// </summary>
internal static class VideoCache
{
    private const long MaxCacheBytes = 2L * 1024 * 1024 * 1024;   // 最多占 2GB 临时空间
    private const long BytesPerSecond = 3L * 1024 * 1024;        // 下载限速 3MB/s，避免抢游戏/直播带宽

    private static readonly object Sync = new object();
    private static readonly Dictionary<string, VideoCacheEntry> Entries = new Dictionary<string, VideoCacheEntry>(StringComparer.Ordinal);

    // 前台（/video/stream 实际播放请求）优先、后台预下载靠后的单通道下载槽（仍保持同一时刻只下载 1 个文件，限速 3MB/s）
    private sealed class SlotWaiter
    {
        public VideoCacheEntry Entry;
        public long Order;
    }

    private static readonly object SlotSync = new object();
    private static readonly List<SlotWaiter> SlotQueue = new List<SlotWaiter>();
    private static bool _slotBusy;
    private static long _slotOrder;

    private sealed class SupersededDownloadException : Exception { }

    public static string DirectoryPath
    {
        get
        {
            var dir = Path.Combine(Path.GetTempPath(), "MusicToppin", "video");
            try { Directory.CreateDirectory(dir); } catch { }
            return dir;
        }
    }

    private static string CacheKeyFor(string bvid, int quality)
    {
        return bvid + "_" + Bilibili.ClampVideoQuality(quality);
    }

    private static string FileNameFor(string cacheKey)
    {
        var bytes = Encoding.UTF8.GetBytes(cacheKey);
        var hex = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes) hex.Append(b.ToString("x2"));
        return hex + ".mp4.part";
    }

    public static VideoCacheEntry Get(string bvid)
    {
        return Get(bvid, false);
    }

    public static VideoCacheEntry Get(string bvid, bool foreground)
    {
        return Get(bvid, foreground, Bilibili.VideoQuality);
    }

    public static VideoCacheEntry Get(string bvid, bool foreground, int quality)
    {
        if (!OverlayServer.IsValidBvid(bvid)) return null;
        // 入队瞬间固定画质（显式指定会话画质或当前全局快照），缓存键、文件名和后续下载取流都用同一个 qn
        var qn = Bilibili.ClampVideoQuality(quality);
        var key = CacheKeyFor(bvid, qn);
        bool needQueue = false;
        VideoCacheEntry result;

        lock (Sync)
        {
            VideoCacheEntry entry;
            if (Entries.TryGetValue(key, out entry))
            {
                // 失败/已废弃，或文件已被清掉：按新任务重建，避免永久黑屏/空等
                if (entry.Failed || entry.Superseded || (entry.Complete && !File.Exists(entry.Path)))
                {
                    Entries.Remove(key);
                }
                else
                {
                    if (foreground)
                    {
                        entry.Foreground = true;
                        lock (SlotSync) { Monitor.PulseAll(SlotSync); }
                    }
                    return entry;
                }
            }

            // 同 BV 请求了新画质时，已过时未完成的旧画质任务不再继续占下载通道
            SupersedeOtherQualityUnlocked(bvid, qn, onlyBackground: !foreground);

            entry = new VideoCacheEntry
            {
                Bvid = bvid,
                CacheKey = key,
                Quality = qn,
                Foreground = foreground,
                Path = Path.Combine(DirectoryPath, FileNameFor(key))
            };
            Entries[key] = entry;
            result = entry;
            needQueue = true;
        }

        if (needQueue)
        {
            try { ThreadPool.QueueUserWorkItem(_ => Download(result)); }
            catch { Fail(entry: result, error: "任务队列异常", deleteFile: false); }
        }
        return result;
    }

    public static void Remove(string bvid)
    {
        if (string.IsNullOrWhiteSpace(bvid)) return;
        lock (Sync)
        {
            var stale = Entries.Where(p => string.Equals(p.Value.Bvid, bvid, StringComparison.Ordinal)).Select(p => p.Key).ToList();
            foreach (var k in stale)
            {
                var e = Entries[k];
                if (!e.Complete && !e.Failed)
                {
                    // 在途下载只标记废弃，由持有槽的下载任务自身在退出槽前清理半成品文件
                    SignalSupersede(e);
                }
                else
                {
                    Entries.Remove(k);
                }
            }
        }
    }

    /// <summary>只在字典里仍是同一个任务时才移除，避免删掉刚重建的新任务。</summary>
    public static void RemoveIfSame(string bvid, VideoCacheEntry entry)
    {
        RemoveEntryIfSame(entry);
    }

    internal static void CancelEntry(VideoCacheEntry entry)
    {
        if (entry == null) return;
        SignalSupersede(entry);
        RemoveEntryIfSame(entry);
    }

    internal static void OnQualityChanged()
    {
        var currentQn = Bilibili.ClampVideoQuality(Bilibili.VideoQuality);
        lock (Sync)
        {
            foreach (var pair in Entries.ToList())
            {
                var e = pair.Value;
                if (!e.Complete && !e.Failed && !e.Foreground && e.Quality != currentQn)
                {
                    SignalSupersede(e);
                }
            }
        }
    }

    private static void SupersedeOtherQualityUnlocked(string bvid, int qn, bool onlyBackground)
    {
        foreach (var pair in Entries.ToList())
        {
            var e = pair.Value;
            if (!string.Equals(e.Bvid, bvid, StringComparison.Ordinal)) continue;
            if (e.Quality == qn || e.Complete || e.Failed || e.Superseded) continue;
            if (onlyBackground && e.Foreground) continue;
            SignalSupersede(e);
        }
    }

    private static void SignalSupersede(VideoCacheEntry e)
    {
        e.Superseded = true;
        lock (e.Gate) { Monitor.PulseAll(e.Gate); }
        lock (SlotSync) { Monitor.PulseAll(SlotSync); }
    }

    private static void RemoveEntryIfSame(VideoCacheEntry entry)
    {
        if (entry == null) return;
        lock (Sync)
        {
            if (!string.IsNullOrEmpty(entry.CacheKey))
            {
                VideoCacheEntry cur;
                if (Entries.TryGetValue(entry.CacheKey, out cur) && ReferenceEquals(cur, entry))
                {
                    Entries.Remove(entry.CacheKey);
                }
                return;
            }

            foreach (var pair in Entries.ToList())
            {
                if (ReferenceEquals(pair.Value, entry)) Entries.Remove(pair.Key);
            }
        }
    }

    private static void RemoveByPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;

        lock (Sync)
        {
            List<string> stale = null;
            foreach (var pair in Entries)
            {
                if (string.Equals(pair.Value.Path, path, StringComparison.OrdinalIgnoreCase))
                {
                    if (stale == null) stale = new List<string>();
                    stale.Add(pair.Key);
                }
            }

            if (stale != null)
            {
                foreach (var key in stale) Entries.Remove(key);
            }
        }
    }

    public static void Prefetch(string bvid)
    {
        if (!OverlayServer.IsValidBvid(bvid)) return;
        var qn = Bilibili.ClampVideoQuality(Bilibili.VideoQuality);

        // 预下载只保留当前这首与当前画质的未完成任务：快速切歌/切画质时旧的后台预下载立即让路，不抢带宽
        lock (Sync)
        {
            foreach (var pair in Entries.ToList())
            {
                var e = pair.Value;
                if (e.Foreground || e.Complete || e.Failed || e.Superseded) continue;
                if (!string.Equals(e.Bvid, bvid, StringComparison.Ordinal) || e.Quality != qn)
                {
                    SignalSupersede(e);
                }
            }
        }

        Get(bvid, false);
    }

    private static bool AcquireDownloadSlot(VideoCacheEntry entry)
    {
        var waiter = new SlotWaiter { Entry = entry };
        lock (SlotSync)
        {
            waiter.Order = ++_slotOrder;
            SlotQueue.Add(waiter);
            try
            {
                while (true)
                {
                    if (entry.Superseded || entry.Failed)
                    {
                        SlotQueue.Remove(waiter);
                        return false;
                    }

                    SlotQueue.RemoveAll(w => !ReferenceEquals(w, waiter) && (w.Entry.Superseded || w.Entry.Failed));

                    if (!_slotBusy)
                    {
                        SlotWaiter best = null;
                        foreach (var w in SlotQueue)
                        {
                            if (w.Entry.Superseded || w.Entry.Failed) continue;
                            if (best == null ||
                                (w.Entry.Foreground && !best.Entry.Foreground) ||
                                (w.Entry.Foreground == best.Entry.Foreground && w.Order < best.Order))
                            {
                                best = w;
                            }
                        }

                        if (ReferenceEquals(best, waiter))
                        {
                            SlotQueue.Remove(waiter);
                            _slotBusy = true;
                            return true;
                        }
                    }

                    Monitor.Wait(SlotSync, 100);
                }
            }
            catch
            {
                SlotQueue.Remove(waiter);
                throw;
            }
        }
    }

    private static void ReleaseDownloadSlot()
    {
        lock (SlotSync)
        {
            _slotBusy = false;
            Monitor.PulseAll(SlotSync);
        }
    }

    /// <summary>后台预下载在有前台播放流排队时主动让出下载槽，防止新视频/切画质被后台大文件阻塞。</summary>
    private static bool ShouldYieldSlot(VideoCacheEntry entry)
    {
        if (entry.Foreground) return false;
        lock (SlotSync)
        {
            foreach (var w in SlotQueue)
            {
                if (w.Entry.Foreground && !w.Entry.Superseded && !w.Entry.Failed) return true;
            }
            return false;
        }
    }

    private static void ThrowIfSupersededOrYield(VideoCacheEntry entry)
    {
        if (entry.Superseded || entry.Failed || ShouldYieldSlot(entry))
            throw new SupersededDownloadException();
    }

    private static void Download(VideoCacheEntry entry)
    {
        bool gotSlot = false;
        try
        {
            gotSlot = AcquireDownloadSlot(entry);
            if (!gotSlot || entry.Superseded || entry.Failed)
            {
                // 从未拿到槽也没打开过本任务的文件：绝不删磁盘文件（同路径可能属于别的任务）
                CancelTask(entry, "已被更新的任务取代", false);
                return;
            }

            DownloadCore(entry);
        }
        catch (SupersededDownloadException)
        {
            // 此时持有下载槽且文件流已释放：清理半成品文件不会影响新任务
            CancelTask(entry, "已被更新的播放/画质请求取代", gotSlot);
        }
        catch (Exception ex)
        {
            if (gotSlot) Fail(entry, ex.Message, true);
            else CancelTask(entry, ex.Message, false);
        }
        finally
        {
            if (gotSlot) ReleaseDownloadSlot();
            try { TrimToLimit(); } catch { }
        }
    }

    private static void DownloadCore(VideoCacheEntry entry)
    {
        ThrowIfSupersededOrYield(entry);

        // 使用缓存项固定下来的画质，不读全局可变 VideoQuality
        var stream = Bilibili.ResolveVideoStream(entry.Bvid, entry.Quality);
        if (stream == null || string.IsNullOrEmpty(stream.Url))
        {
            Fail(entry, "解析失败", true);
            return;
        }

        ThrowIfSupersededOrYield(entry);

        // 只接受 B 站 CDN 的 https 直链，避免被污染成 file:// 等 scheme
        Uri uri;
        if (!Uri.TryCreate(stream.Url, UriKind.Absolute, out uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !(uri.Host.EndsWith(".bilivideo.com", StringComparison.OrdinalIgnoreCase) ||
              uri.Host.EndsWith(".bilibili.com", StringComparison.OrdinalIgnoreCase)))
        {
            Fail(entry, "视频地址不合法", true);
            return;
        }

        var request = (HttpWebRequest)WebRequest.Create(stream.Url);
        request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
        request.Referer = "https://www.bilibili.com/";
        request.Timeout = 20000;
        request.ReadWriteTimeout = 60000;
        request.AllowAutoRedirect = true;

        using (var response = (HttpWebResponse)request.GetResponse())
        using (var remote = response.GetResponseStream())
        using (var file = new FileStream(entry.Path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
        {
            lock (entry.Gate)
            {
                entry.Total = response.ContentLength;
                Monitor.PulseAll(entry.Gate);
            }

            var buffer = new byte[128 * 1024];
            var clock = Stopwatch.StartNew();
            long written = 0;
            while (true)
            {
                ThrowIfSupersededOrYield(entry);
                int read = remote.Read(buffer, 0, buffer.Length);
                if (read <= 0) break;
                ThrowIfSupersededOrYield(entry);

                file.Write(buffer, 0, read);
                written += read;

                lock (entry.Gate)
                {
                    entry.Downloaded += read;
                    Monitor.PulseAll(entry.Gate);
                }

                // 限速：按平均速率 sleep（单次上限 50ms，保证取消响应在几十毫秒内生效），避免下载突发占满带宽
                var expectedMs = written * 1000 / BytesPerSecond;
                var actualMs = clock.ElapsedMilliseconds;
                if (expectedMs > actualMs + 50)
                {
                    Thread.Sleep((int)Math.Min(50, expectedMs - actualMs));
                }
            }

            // 完整性校验：有 Content-Length 时必须读满；无长度时用实际字节数
            if (entry.Total <= 0)
            {
                lock (entry.Gate) entry.Total = written;
            }
            else if (written != entry.Total)
            {
                throw new IOException("下载不完整 " + written + "/" + entry.Total);
            }

            file.Flush();
        }

        entry.Complete = true;
        Logger.Write("video cache: " + entry.Bvid + " qn=" + entry.Quality + " 完成 " + (entry.Downloaded / 1024 / 1024) + " MB");
    }

    /// <summary>超过 2GB 就删最旧的缓存（跳过正在下载的）。</summary>
    public static void TrimToLimit()
    {
        try
        {
            HashSet<string> busy;
            lock (Sync)
            {
                busy = new HashSet<string>(
                    Entries.Values
                        .Where(e => !e.Complete && !e.Failed && !e.Superseded)
                        .Select(e => e.Path),
                    StringComparer.OrdinalIgnoreCase);
            }

            var files = new DirectoryInfo(DirectoryPath).GetFiles("*.part");
            var ordered = files.OrderBy(f => f.LastWriteTimeUtc).ToList();
            long total = ordered.Sum(f => f.Length);

            foreach (var file in ordered)
            {
                if (total <= MaxCacheBytes) break;
                if (busy.Contains(file.FullName)) continue;

                try
                {
                    total -= file.Length;
                    file.Delete();
                    RemoveByPath(file.FullName);
                }
                catch { }
            }
        }
        catch { }
    }

    private static void CancelTask(VideoCacheEntry entry, string reason, bool deleteFile)
    {
        entry.Failed = true;
        entry.Superseded = true;
        entry.Error = reason ?? "";
        RemoveEntryIfSame(entry);
        if (deleteFile) TryDelete(entry.Path);
        lock (entry.Gate) { Monitor.PulseAll(entry.Gate); }
    }

    private static void Fail(VideoCacheEntry entry, string error, bool deleteFile)
    {
        entry.Failed = true;
        entry.Error = error ?? "";

        // 失败条目不要留在字典里（且只在引用仍是本任务时删，绝不误删并发重建的健康新任务）
        RemoveEntryIfSame(entry);
        if (deleteFile) TryDelete(entry.Path);

        lock (entry.Gate) { Monitor.PulseAll(entry.Gate); }
        Logger.Write("video cache: " + entry.Bvid + " 失败：" + error);
    }

    private static void TryDelete(string path)
    {
        try { if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) File.Delete(path); } catch { }
    }

    /// <summary>启动时清掉两天前的缓存，避免临时目录膨胀。</summary>
    public static void CleanupOld()
    {
        try
        {
            var dir = DirectoryPath;
            foreach (var file in Directory.GetFiles(dir, "*.part"))
            {
                var info = new FileInfo(file);
                if (info.Exists && (DateTime.UtcNow - info.LastWriteTimeUtc).TotalDays > 2)
                {
                    try
                    {
                        info.Delete();
                        RemoveByPath(info.FullName);
                    }
                    catch { }
                }
            }
        }
        catch { }
    }
}
