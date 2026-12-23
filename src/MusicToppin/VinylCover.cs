using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;

namespace MusicToppin;

/// <summary>黑胶斜探方向：0=自动，1=左上，2=右上，3=左下，4=右下。</summary>
internal enum VinylPeekDirection
{
    Auto = 0,
    TopLeft = 1,
    TopRight = 2,
    BottomLeft = 3,
    BottomRight = 4
}

internal struct VinylRect
{
    public float X;
    public float Y;
    public float W;
    public float H;

    public float Left => X;
    public float Top => Y;
    public float Right => X + W;
    public float Bottom => Y + H;

    public VinylRect(float x, float y, float w, float h)
    {
        X = x; Y = y; W = w; H = h;
    }

    public bool Intersects(VinylRect other)
    {
        return X < other.Right && Right > other.X && Y < other.Bottom && Bottom > other.Y;
    }

    public bool ContainedIn(float width, float height)
    {
        return X >= 0f && Y >= 0f && Right <= width && Bottom <= height;
    }
}

/// <summary>纯几何布局：用于在 desktop GDI+ 绘制与单元测试之间共享严格的不重叠/不裁切包络。</summary>
internal sealed class VinylPeekGeometry
{
    public const float BaseWidth = 424f;
    public const float BaseHeight = 212f;

    public float Width;
    public float Height;
    public VinylPeekDirection Direction;
    public bool DiscOnLeft;
    public bool DiscOnTop;
    public VinylRect Disc;
    public VinylRect Sleeve;
    public VinylRect InfoPanel;
    public VinylRect Title;
    public VinylRect Artist;
    public VinylRect Requester;
    public VinylRect Bar;
    public VinylRect TimePos;
    public VinylRect TimeDur;
    public VinylRect Next;
}

/// <summary>
/// 黑胶卡片专辑封面纯逻辑工具（无 WinForms 依赖，可离线单测）。
/// </summary>
internal static class VinylCover
{
    public const int MaxCacheEntries = 16;
    public const int MaxDownloadBytes = 5 * 1024 * 1024;
    public const int DownloadTimeoutMs = 6000;
    public static readonly TimeSpan NegativeCacheTtl = TimeSpan.FromMinutes(5);

    private static readonly Regex SafeAlbumMid = new Regex(@"^[0-9A-Za-z]{4,32}$", RegexOptions.Compiled);

    public static VinylPeekDirection ClampSetting(int raw)
    {
        if (raw < 0 || raw > 4) return VinylPeekDirection.Auto;
        return (VinylPeekDirection)raw;
    }

    public static string DirectionCode(VinylPeekDirection dir)
    {
        switch (dir)
        {
            case VinylPeekDirection.TopLeft: return "tl";
            case VinylPeekDirection.TopRight: return "tr";
            case VinylPeekDirection.BottomLeft: return "bl";
            case VinylPeekDirection.BottomRight: return "br";
            default: return "tr";
        }
    }

    public static bool TryParseDirectionCode(string code, out VinylPeekDirection dir)
    {
        dir = VinylPeekDirection.Auto;
        if (string.IsNullOrWhiteSpace(code)) return false;
        switch (code.Trim().ToLowerInvariant())
        {
            case "tl": dir = VinylPeekDirection.TopLeft; return true;
            case "tr": dir = VinylPeekDirection.TopRight; return true;
            case "bl": dir = VinylPeekDirection.BottomLeft; return true;
            case "br": dir = VinylPeekDirection.BottomRight; return true;
            default: return false;
        }
    }

    /// <summary>
    /// 桌面浮窗方向判定：手动指定直接返回；自动按浮窗中心相对当前显示器工作区中心的象限决定。
    /// 中线归属固定（>= 算右 / 算下），支持多显示器负坐标。
    /// </summary>
    public static VinylPeekDirection ResolveDesktopDirection(
        VinylPeekDirection setting,
        int hudLeft, int hudTop, int hudWidth, int hudHeight,
        int workLeft, int workTop, int workWidth, int workHeight)
    {
        if (setting != VinylPeekDirection.Auto) return setting;

        var cx = hudLeft + hudWidth / 2.0;
        var cy = hudTop + hudHeight / 2.0;
        var mx = workLeft + workWidth / 2.0;
        var my = workTop + workHeight / 2.0;

        var right = cx >= mx;
        var bottom = cy >= my;
        if (!right && !bottom) return VinylPeekDirection.TopLeft;
        if (right && !bottom) return VinylPeekDirection.TopRight;
        if (!right && bottom) return VinylPeekDirection.BottomLeft;
        return VinylPeekDirection.BottomRight;
    }

    /// <summary>浏览器源方向判定：URL 参数优先，其次手动设置，Auto 默认右上。</summary>
    public static VinylPeekDirection ResolveBrowserDirection(string queryParam, VinylPeekDirection setting)
    {
        VinylPeekDirection parsed;
        if (TryParseDirectionCode(queryParam, out parsed)) return parsed;
        if (setting != VinylPeekDirection.Auto) return setting;
        return VinylPeekDirection.TopRight;
    }

    /// <summary>固定外接包络（424×212 @ s=1）内的斜探构图几何。</summary>
    public static VinylPeekGeometry ComputePeekGeometry(float s, VinylPeekDirection dir, float pad = 0f)
    {
        if (dir == VinylPeekDirection.Auto) dir = VinylPeekDirection.TopRight;
        var discLeft = dir == VinylPeekDirection.TopLeft || dir == VinylPeekDirection.BottomLeft;
        var discTop = dir == VinylPeekDirection.TopLeft || dir == VinylPeekDirection.TopRight;

        var baseW = VinylPeekGeometry.BaseWidth * s;
        var baseH = VinylPeekGeometry.BaseHeight * s;
        var discSize = 124f * s;
        var sleeveSize = 124f * s;

        var sleeveX = (discLeft ? 48f : 252f) * s + pad;
        var sleeveY = (discTop ? 56f : 32f) * s + pad;
        var discX = (discLeft ? 10f : 290f) * s + pad;
        var discY = (discTop ? 18f : 70f) * s + pad;

        var panelX = (discLeft ? 186f : 10f) * s + pad;
        var panelY = 30f * s + pad;
        var panelW = 228f * s;
        var panelH = 152f * s;

        var tx = panelX + 14f * s;
        var tw = panelW - 28f * s;

        return new VinylPeekGeometry
        {
            Width = baseW + pad * 2f,
            Height = baseH + pad * 2f,
            Direction = dir,
            DiscOnLeft = discLeft,
            DiscOnTop = discTop,
            Disc = new VinylRect(discX, discY, discSize, discSize),
            Sleeve = new VinylRect(sleeveX, sleeveY, sleeveSize, sleeveSize),
            InfoPanel = new VinylRect(panelX, panelY, panelW, panelH),
            Title = new VinylRect(tx, panelY + 14f * s, tw, 46f * s),
            Artist = new VinylRect(tx, panelY + 64f * s, tw, 18f * s),
            Requester = new VinylRect(tx, panelY + 84f * s, tw, 16f * s),
            Bar = new VinylRect(tx, panelY + 106f * s, tw, 5f * s),
            TimePos = new VinylRect(tx, panelY + 115f * s, tw / 2f, 14f * s),
            TimeDur = new VinylRect(tx + tw / 2f, panelY + 115f * s, tw / 2f, 14f * s),
            Next = new VinylRect(tx, panelY + 132f * s, tw, 15f * s)
        };
    }

    public static void CenterCropSquare(int width, int height, out int x, out int y, out int side)
    {
        if (width <= 0 || height <= 0)
        {
            x = 0; y = 0; side = 0;
            return;
        }
        side = Math.Min(width, height);
        x = (width - side) / 2;
        y = (height - side) / 2;
    }

    public static string NormalizeNeteaseCoverUrl(string url)
    {
        var u = (url ?? "").Trim();
        if (u.Length == 0) return "";
        if (u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            u.IndexOf("music.126.net", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            u = "https://" + u.Substring(7);
        }
        if (!u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
            !u.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }
        if (u.IndexOf('?') < 0 && u.IndexOf("music.126.net", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            u += "?param=300y300";
        }
        return u;
    }

    public static string BuildQQCoverUrl(string albumMid)
    {
        var mid = (albumMid ?? "").Trim();
        if (mid.Length == 0 || !SafeAlbumMid.IsMatch(mid)) return "";
        return "https://y.gtimg.cn/music/photo_new/T002R300x300M000" + mid + ".jpg";
    }

    public static byte[] DownloadImageBytes(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
            !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            return null;

        try
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = DownloadTimeoutMs;
            req.ReadWriteTimeout = DownloadTimeoutMs;
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) MusicToppin/1.12";
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            using (var res = (HttpWebResponse)req.GetResponse())
            {
                if (res.ContentLength > MaxDownloadBytes) return null;
                var ct = res.ContentType ?? "";
                if (ct.Length > 0 && ct.IndexOf("image", StringComparison.OrdinalIgnoreCase) < 0)
                    return null;

                using (var stream = res.GetResponseStream())
                using (var ms = new MemoryStream())
                {
                    if (stream == null) return null;
                    var buf = new byte[16 * 1024];
                    var total = 0;
                    int n;
                    while ((n = stream.Read(buf, 0, buf.Length)) > 0)
                    {
                        total += n;
                        if (total > MaxDownloadBytes) return null;
                        ms.Write(buf, 0, n);
                    }
                    return ms.Length > 0 ? ms.ToArray() : null;
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Write("cover download: " + ex.Message);
            return null;
        }
    }
}

/// <summary>有界 LRU 封面字节缓存 + 失败负缓存（线程安全、零外部依赖）。</summary>
internal sealed class VinylCoverCache
{
    private readonly int _maxEntries;
    private readonly TimeSpan _negativeTtl;
    private readonly object _lock = new object();
    private readonly LinkedList<string> _lru = new LinkedList<string>();
    private readonly Dictionary<string, (LinkedListNode<string> Node, byte[] Bytes)> _entries =
        new Dictionary<string, (LinkedListNode<string>, byte[])>(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTime> _failedUntilUtc =
        new Dictionary<string, DateTime>(StringComparer.Ordinal);

    public VinylCoverCache(int maxEntries = VinylCover.MaxCacheEntries, TimeSpan? negativeTtl = null)
    {
        _maxEntries = Math.Max(1, maxEntries);
        _negativeTtl = negativeTtl ?? VinylCover.NegativeCacheTtl;
    }

    public int Count
    {
        get { lock (_lock) return _entries.Count; }
    }

    public bool TryGet(string key, out byte[] bytes)
    {
        bytes = null;
        if (string.IsNullOrEmpty(key)) return false;
        lock (_lock)
        {
            (LinkedListNode<string> Node, byte[] Bytes) item;
            if (!_entries.TryGetValue(key, out item)) return false;
            _lru.Remove(item.Node);
            _lru.AddFirst(item.Node);
            bytes = item.Bytes;
            return true;
        }
    }

    public bool IsNegativelyCached(string key, DateTime nowUtc)
    {
        if (string.IsNullOrEmpty(key)) return false;
        lock (_lock)
        {
            DateTime until;
            if (!_failedUntilUtc.TryGetValue(key, out until)) return false;
            if (nowUtc < until) return true;
            _failedUntilUtc.Remove(key);
            return false;
        }
    }

    public void Put(string key, byte[] bytes)
    {
        if (string.IsNullOrEmpty(key) || bytes == null || bytes.Length == 0) return;
        lock (_lock)
        {
            _failedUntilUtc.Remove(key);
            (LinkedListNode<string> Node, byte[] Bytes) existing;
            if (_entries.TryGetValue(key, out existing))
            {
                _lru.Remove(existing.Node);
                _lru.AddFirst(existing.Node);
                _entries[key] = (existing.Node, bytes);
                return;
            }

            var node = _lru.AddFirst(key);
            _entries[key] = (node, bytes);
            while (_entries.Count > _maxEntries && _lru.Last != null)
            {
                var evict = _lru.Last.Value;
                _lru.RemoveLast();
                _entries.Remove(evict);
            }
        }
    }

    public void MarkFailed(string key, DateTime nowUtc)
    {
        if (string.IsNullOrEmpty(key)) return;
        lock (_lock)
        {
            if (_failedUntilUtc.Count >= 64) _failedUntilUtc.Clear();
            _failedUntilUtc[key] = nowUtc + _negativeTtl;
        }
    }
}

/// <summary>
/// 封面内容版本序号：严格单调递增、绝不归零复用。
/// 外层在无封面时把对外 CoverNonce 置 0（前端据此回退经典黑胶），每次有新封面时调 NextActiveNonce() 取全新序号，
/// 避免「清空归零→加载完又 +1 回到 1」导致浏览器 400ms 轮询认为版本未变而一直显示旧封面。
/// </summary>
internal sealed class CoverNonceSequence
{
    private int _last;
    public int NextActiveNonce() { return ++_last; }
}
