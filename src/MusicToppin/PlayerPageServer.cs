using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace MusicToppin;

/// <summary>
/// 本地回环播放页与受限同源音频代理（127.0.0.1，随机端口）。
/// 仅服务播放器页及已注册令牌的音频，严格校验本机 Host，不支持开放代理；支持手动逐跳重定向与本地文件直读。
/// </summary>
internal sealed class PlayerPageServer : IDisposable
{
    internal const int MaxRegisteredUrls = 6;
    internal const int MaxHeaderBytes = 8192;
    internal const int HeaderTotalTimeoutMs = 3000;
    internal const int FirstByteBudgetMs = 4500;
    internal const int MaxRedirects = 5;
    private const int MaxConcurrentConnections = 32;
    private const int MaxConcurrentAudioStreams = 8;
    private const string FullChromeUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    private sealed class ProxyTarget
    {
        public string Url = "";
        public string LocalFilePath = "";
    }

    private readonly TcpListener _listener;
    private readonly byte[] _body;
    private readonly int _port;
    private Thread _thread;
    private volatile bool _running = true;

    private readonly object _tokenGate = new object();
    private readonly Dictionary<string, ProxyTarget> _tokens = new Dictionary<string, ProxyTarget>(StringComparer.Ordinal);
    private readonly Queue<string> _tokenOrder = new Queue<string>();

    private readonly SemaphoreSlim _connGate = new SemaphoreSlim(MaxConcurrentConnections, MaxConcurrentConnections);
    private readonly SemaphoreSlim _streamGate = new SemaphoreSlim(MaxConcurrentAudioStreams, MaxConcurrentAudioStreams);
    private readonly object _activeSync = new object();
    private readonly HashSet<TcpClient> _activeClients = new HashSet<TcpClient>();
    private readonly HashSet<HttpWebRequest> _activeRequests = new HashSet<HttpWebRequest>();

    public string Origin { get; private set; }
    public string Url { get; private set; }

    public PlayerPageServer(string html)
    {
        _body = Encoding.UTF8.GetBytes(html ?? "");
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();

        _port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        Origin = "http://127.0.0.1:" + _port;
        Url = Origin + "/player.html";

        _thread = new Thread(AcceptLoop) { IsBackground = true, Name = "PlayerPageServer" };
        _thread.Start();
    }

    public string RegisterAudioUrl(string targetUrl)
    {
        Uri uri;
        if (string.IsNullOrWhiteSpace(targetUrl) ||
            !Uri.TryCreate(targetUrl.Trim(), UriKind.Absolute, out uri) ||
            uri.AbsoluteUri.Length > 8192 ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return "";
        }
        return AddToken(new ProxyTarget { Url = uri.AbsoluteUri });
    }

    public string RegisterLocalFile(string localPath)
    {
        if (string.IsNullOrWhiteSpace(localPath)) return "";
        try
        {
            var full = Path.GetFullPath(localPath);
            var ext = (Path.GetExtension(full) ?? "").ToLowerInvariant();
            if (ext != ".mp3" && ext != ".flac" && ext != ".wav" && ext != ".m4a") return "";
            if (!File.Exists(full)) return "";
            return AddToken(new ProxyTarget { LocalFilePath = full });
        }
        catch { return ""; }
    }

    private string AddToken(ProxyTarget target)
    {
        var token = GenerateToken();
        lock (_tokenGate)
        {
            _tokens[token] = target;
            _tokenOrder.Enqueue(token);
            while (_tokenOrder.Count > MaxRegisteredUrls)
            {
                var old = _tokenOrder.Dequeue();
                _tokens.Remove(old);
            }
        }
        return Origin + "/audio?k=" + token;
    }

    public void ClearAudioUrls()
    {
        lock (_tokenGate)
        {
            _tokens.Clear();
            _tokenOrder.Clear();
        }
    }

    private ProxyTarget LookupTarget(string token)
    {
        if (string.IsNullOrEmpty(token) || token.Length < 16 || token.Length > 64) return null;
        lock (_tokenGate)
        {
            ProxyTarget t;
            return _tokens.TryGetValue(token, out t) ? t : null;
        }
    }

    private static string GenerateToken()
    {
        var bytes = new byte[16];
        using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private void AcceptLoop()
    {
        while (_running)
        {
            TcpClient client = null;
            try
            {
                var l = _listener;
                if (l == null || !_running) break;
                client = l.AcceptTcpClient();
            }
            catch
            {
                if (!_running) return;
                try { Thread.Sleep(50); } catch { }
                continue;
            }

            if (!_running || !_connGate.Wait(0))
            {
                try { client.Close(); } catch { }
                if (!_running) return;
                continue;
            }

            var accepted = false;
            lock (_activeSync)
            {
                if (_running)
                {
                    _activeClients.Add(client);
                    accepted = true;
                }
            }
            if (!accepted)
            {
                try { client.Close(); } catch { }
                try { _connGate.Release(); } catch { }
                return;
            }

            try
            {
                var toHandle = client;
                ThreadPool.QueueUserWorkItem(_ => Serve(toHandle));
            }
            catch
            {
                lock (_activeSync) _activeClients.Remove(client);
                try { _connGate.Release(); } catch { }
                try { client.Close(); } catch { }
            }
        }
    }

    private void Serve(TcpClient client)
    {
        var streamReleased = false;
        try
        {
            using (client)
            using (var stream = client.GetStream())
            {
                stream.ReadTimeout = HeaderTotalTimeoutMs;
                stream.WriteTimeout = 30000;

                string reqText;
                int headerError;
                if (!ReadHttpHeaders(stream, MaxHeaderBytes, out reqText, out headerError))
                {
                    if (_running && headerError > 0)
                        WriteSimple(stream, headerError, ErrorText(headerError), false);
                    return;
                }

                var lines = reqText.Split(new[] { "\r\n" }, StringSplitOptions.None);
                if (lines.Length == 0 || string.IsNullOrWhiteSpace(lines[0]))
                {
                    WriteSimple(stream, 400, "Bad Request", false);
                    return;
                }

                var parts = lines[0].Split(new[] { ' ' }, StringSplitOptions.None);
                if (parts.Length != 3 || parts[0].Length == 0)
                {
                    WriteSimple(stream, 400, "Bad Request", false);
                    return;
                }

                var method = parts[0].ToUpperInvariant();
                var rawTarget = parts[1];
                if (method != "GET" && method != "HEAD")
                {
                    WriteSimple(stream, 405, "Method Not Allowed", false);
                    return;
                }

                string host = null, range = null, origin = null;
                var hostCount = 0;
                for (var i = 1; i < lines.Length; i++)
                {
                    var line = lines[i];
                    if (line.Length == 0) break;
                    var colon = line.IndexOf(':');
                    if (colon <= 0) continue;
                    var name = line.Substring(0, colon).Trim();
                    var val = line.Substring(colon + 1).Trim();
                    if (string.Equals(name, "Host", StringComparison.OrdinalIgnoreCase)) { host = val; hostCount++; }
                    else if (string.Equals(name, "Range", StringComparison.OrdinalIgnoreCase)) range = val;
                    else if (string.Equals(name, "Origin", StringComparison.OrdinalIgnoreCase)) origin = val;
                }

                var expectedHost = "127.0.0.1:" + _port;
                if (hostCount != 1 || !string.Equals(host, expectedHost, StringComparison.OrdinalIgnoreCase))
                {
                    WriteSimple(stream, 403, "Forbidden", method == "HEAD");
                    return;
                }

                var qIdx = rawTarget.IndexOf('?');
                var path = qIdx >= 0 ? rawTarget.Substring(0, qIdx) : rawTarget;
                var query = qIdx >= 0 ? rawTarget.Substring(qIdx + 1) : "";

                if (path == "/player.html" || path == "/")
                {
                    WriteBytes(stream, 200, "text/html; charset=utf-8", null, null, _body, method == "HEAD");
                    return;
                }

                if (path == "/audio")
                {
                    string token;
                    try { token = ExtractQueryParam(query, "k"); }
                    catch { WriteSimple(stream, 400, "Bad Request", method == "HEAD"); return; }

                    var target = LookupTarget(token);
                    if (target == null)
                    {
                        WriteSimple(stream, 403, "Forbidden", method == "HEAD");
                        return;
                    }

                    if (!string.IsNullOrEmpty(origin) && !string.Equals(origin.Trim(), Origin, StringComparison.OrdinalIgnoreCase))
                    {
                        WriteSimple(stream, 403, "Forbidden", method == "HEAD");
                        return;
                    }

                    string normalizedRange;
                    if (!TryNormalizeSingleRange(range, out normalizedRange))
                    {
                        WriteSimple(stream, 400, "Bad Request", method == "HEAD");
                        return;
                    }

                    if (!_streamGate.Wait(0))
                    {
                        WriteSimple(stream, 503, "Service Unavailable", method == "HEAD");
                        return;
                    }
                    streamReleased = true;

                    if (!string.IsNullOrEmpty(target.LocalFilePath))
                        ProxyLocalFile(stream, target.LocalFilePath, range, normalizedRange, method == "HEAD");
                    else
                        ProxyHttpAudio(client, stream, target.Url, normalizedRange, method == "HEAD");
                    return;
                }

                WriteSimple(stream, 404, "Not Found", method == "HEAD");
            }
        }
        catch { }
        finally
        {
            lock (_activeSync) _activeClients.Remove(client);
            if (streamReleased) { try { _streamGate.Release(); } catch { } }
            try { _connGate.Release(); } catch { }
        }
    }

    private static bool IsClientDisconnected(TcpClient client)
    {
        try
        {
            if (client == null || client.Client == null) return true;
            if (client.Client.Poll(0, SelectMode.SelectRead) && client.Client.Available == 0) return true;
            return false;
        }
        catch { return true; }
    }

    private void ProxyLocalFile(NetworkStream stream, string path, string rawRange, string normalizedRange, bool headOnly)
    {
        FileStream fs = null;
        try
        {
            fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var total = fs.Length;
            var contentType = LocalAudioServer.ContentTypeFor(path);
            if (total <= 0)
            {
                WriteBytes(stream, 200, contentType, null, "bytes", Array.Empty<byte>(), headOnly);
                return;
            }

            var range = LocalAudioServer.ParseRange(string.IsNullOrEmpty(rawRange) ? null : rawRange, total);
            if (!string.IsNullOrEmpty(rawRange) && (!range.Valid || !range.Satisfiable))
            {
                var rh = "Content-Range: bytes */" + total.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\r\n";
                WriteBytes(stream, 416, contentType, rh, null, Array.Empty<byte>(), headOnly);
                return;
            }

            long start = range.Valid ? range.Start : 0;
            long end = range.Valid ? range.End : (total - 1);
            if (end < start) end = start;
            var count = end - start + 1;
            if (count > total) count = total;

            fs.Seek(start, SeekOrigin.Begin);
            var headers = new StringBuilder();
            if (range.Valid) headers.Append("Content-Range: bytes ").Append(start).Append('-').Append(end).Append('/').Append(total).Append("\r\n");
            headers.Append("Accept-Ranges: bytes\r\n");
            WriteResponseHeader(stream, range.Valid ? 206 : 200, contentType, headers.ToString(), count);

            if (headOnly) return;
            var remaining = count;
            var buf = new byte[32768];
            while (_running && remaining > 0)
            {
                var toRead = (int)Math.Min(buf.Length, remaining);
                var n = fs.Read(buf, 0, toRead);
                if (n <= 0) break;
                stream.Write(buf, 0, n);
                remaining -= n;
            }
        }
        catch { }
        finally { if (fs != null) try { fs.Dispose(); } catch { } }
    }

    private void ProxyHttpAudio(TcpClient client, NetworkStream stream, string targetUrl, string normalizedRange, bool headOnly)
    {
        var initialUri = new Uri(targetUrl);
        var current = initialUri;
        var sw = Stopwatch.StartNew();
        var biliChain = IsBilibiliLikeUrl(targetUrl);
        var neteaseChain = IsNeteaseLikeUrl(targetUrl);

        for (var hop = 0; hop <= MaxRedirects; hop++)
        {
            if (!_running) return;
            var remainingBudget = FirstByteBudgetMs - (int)sw.ElapsedMilliseconds;
            if (remainingBudget < 300)
            {
                WriteSimple(stream, 504, "Gateway Timeout", headOnly);
                return;
            }

            HttpWebRequest req = null;
            HttpWebResponse resp = null;
            var responseStarted = false;
            try
            {
                req = (HttpWebRequest)WebRequest.Create(current);
                req.Method = headOnly ? "HEAD" : "GET";
                req.Timeout = Math.Max(500, remainingBudget);
                req.ReadWriteTimeout = 2000; // 空闲读短超时用于循环检查客户端断开/服务停止；首字节受总预算限制
                req.AllowAutoRedirect = false;
                req.KeepAlive = false;
                req.UserAgent = FullChromeUserAgent;

                if (biliChain || IsBilibiliLikeUrl(current.AbsoluteUri))
                {
                    biliChain = true;
                    req.Referer = "https://www.bilibili.com";
                    req.Headers["Origin"] = "https://www.bilibili.com";
                }
                else if (neteaseChain || IsNeteaseLikeUrl(current.AbsoluteUri))
                {
                    neteaseChain = true;
                    req.Referer = "https://music.163.com/";
                }

                if (!string.IsNullOrEmpty(normalizedRange))
                    ApplyRangeHeader(req, normalizedRange);

                TrackRequest(req, true);
                try
                {
                    resp = (HttpWebResponse)req.GetResponse();
                }
                catch (WebException wex)
                {
                    resp = wex.Response as HttpWebResponse;
                    if (resp == null)
                    {
                        TrackRequest(req, false);
                        try { req.Abort(); } catch { }
                        var isTimeout = wex.Status == WebExceptionStatus.Timeout || IsTimeoutException(wex);
                        WriteSimple(stream, isTimeout ? 504 : 502, isTimeout ? "Gateway Timeout" : "Bad Gateway", headOnly);
                        return;
                    }
                }

                var status = (int)resp.StatusCode;
                if (status == 301 || status == 302 || status == 303 || status == 307 || status == 308)
                {
                    var location = resp.Headers["Location"];
                    TrackRequest(req, false);
                    try { resp.Close(); } catch { }
                    try { req.Abort(); } catch { }

                    if (hop >= MaxRedirects || string.IsNullOrWhiteSpace(location))
                    {
                        WriteSimple(stream, 502, "Bad Gateway", headOnly);
                        return;
                    }

                    Uri next;
                    if (!Uri.TryCreate(current, location, out next) || !IsSafeRedirectTarget(initialUri, next))
                    {
                        WriteSimple(stream, 502, "Bad Gateway", headOnly);
                        return;
                    }
                    current = next;
                    continue;
                }

                // 最终响应：接管响应生命周期
                responseStarted = true;
                try
                {
                    ForwardUpstreamResponse(client, stream, req, resp, status, headOnly);
                }
                finally
                {
                    TrackRequest(req, false);
                    try { resp.Close(); } catch { }
                    try { req.Abort(); } catch { }
                }
                return;
            }
            catch
            {
                if (req != null) TrackRequest(req, false);
                try { resp?.Close(); } catch { }
                try { req?.Abort(); } catch { }
                if (!responseStarted) WriteSimple(stream, 502, "Bad Gateway", headOnly);
                return;
            }
        }

        WriteSimple(stream, 502, "Bad Gateway", headOnly);
    }

    private void ForwardUpstreamResponse(TcpClient client, NetworkStream stream, HttpWebRequest req, HttpWebResponse resp, int status, bool headOnly)
    {
        var contentType = CleanHeaderValue(resp.ContentType, "audio/mpeg");
        if (status < 200 || status >= 300)
        {
            // 非 2xx 使用 close 分帧（不写 Content-Length），杜绝“声明非零长度却写 0 字节”的截断帧；416 仍透传 Content-Range
            var errCr = CleanHeaderValue(resp.Headers["Content-Range"], "");
            var errExtra = string.IsNullOrEmpty(errCr) ? null : ("Content-Range: " + errCr + "\r\n");
            WriteResponseHeader(stream, status >= 400 && status <= 599 ? status : 502, contentType, errExtra, -1);
            if (headOnly || status == 204 || status == 304) return;
            try
            {
                using (var upstream = resp.GetResponseStream())
                {
                    var buf = new byte[8192];
                    var total = 0;
                    while (upstream != null && total < 262144)
                    {
                        int n;
                        try { n = upstream.Read(buf, 0, Math.Min(buf.Length, 262144 - total)); }
                        catch { break; }
                        if (n <= 0) break;
                        stream.Write(buf, 0, n);
                        total += n;
                    }
                }
            }
            catch { }
            return;
        }

        var contentRange = CleanHeaderValue(resp.Headers["Content-Range"], "");
        var acceptRanges = CleanHeaderValue(resp.Headers["Accept-Ranges"], "");
        var extra = new StringBuilder();
        if (!string.IsNullOrEmpty(acceptRanges)) extra.Append("Accept-Ranges: ").Append(acceptRanges).Append("\r\n");
        if (!string.IsNullOrEmpty(contentRange)) extra.Append("Content-Range: ").Append(contentRange).Append("\r\n");
        var contentLength = (status == 204 || status == 304) ? 0L : resp.ContentLength;
        WriteResponseHeader(stream, status, contentType, extra.ToString(), contentLength);

        if (headOnly || status == 204 || status == 304) return;
        using (var upstream = resp.GetResponseStream())
        {
            if (upstream == null) return;
            var buf = new byte[32768];
            while (_running)
            {
                if (IsClientDisconnected(client))
                {
                    try { req.Abort(); } catch { }
                    break;
                }
                int n;
                try { n = upstream.Read(buf, 0, buf.Length); }
                catch (Exception ex)
                {
                    if (IsTimeoutException(ex) && _running && !IsClientDisconnected(client)) continue;
                    try { req.Abort(); } catch { }
                    break;
                }
                if (n <= 0) break;
                stream.Write(buf, 0, n);
            }
        }
    }

    private void TrackRequest(HttpWebRequest req, bool add)
    {
        if (req == null) return;
        lock (_activeSync)
        {
            if (add) _activeRequests.Add(req);
            else _activeRequests.Remove(req);
        }
    }

    internal static bool IsSafeRedirectTarget(Uri initialUri, Uri nextUri)
    {
        if (initialUri == null || nextUri == null || !nextUri.IsAbsoluteUri) return false;
        if (nextUri.Scheme != Uri.UriSchemeHttp && nextUri.Scheme != Uri.UriSchemeHttps) return false;
        if (!string.IsNullOrEmpty(nextUri.UserInfo) || string.IsNullOrWhiteSpace(nextUri.Host)) return false;
        var hostNorm = nextUri.Host.TrimEnd('.').Trim('[', ']').ToLowerInvariant();
        if (hostNorm == "localhost" || hostNorm.EndsWith(".localhost", StringComparison.Ordinal) ||
            hostNorm.EndsWith(".local", StringComparison.Ordinal))
            return false;

        IPAddress nextIp;
        if (IPAddress.TryParse(nextUri.Host, out nextIp))
        {
            var nextBytes = nextIp.GetAddressBytes();
            // IPv4-mapped IPv6（如 ::ffff:127.0.0.1）归一成 IPv4 再查环回/私网，防绕过
            if (nextIp.AddressFamily == AddressFamily.InterNetworkV6 && nextBytes.Length == 16)
            {
                var mapped = true;
                for (var i = 0; i < 10; i++) { if (nextBytes[i] != 0) { mapped = false; break; } }
                if (mapped && nextBytes[10] == 0xFF && nextBytes[11] == 0xFF)
                {
                    nextIp = new IPAddress(new[] { nextBytes[12], nextBytes[13], nextBytes[14], nextBytes[15] });
                    nextBytes = nextIp.GetAddressBytes();
                }
            }
            var loop = IPAddress.IsLoopback(nextIp);
            if (loop)
            {
                IPAddress initIp;
                return IPAddress.TryParse(initialUri.Host, out initIp) && IPAddress.IsLoopback(initIp);
            }
            if (nextIp.AddressFamily == AddressFamily.InterNetwork)
            {
                if (nextBytes[0] == 10 || nextBytes[0] == 0 || (nextBytes[0] == 169 && nextBytes[1] == 254)) return false;
                if (nextBytes[0] == 192 && nextBytes[1] == 168) return false;
                if (nextBytes[0] == 172 && nextBytes[1] >= 16 && nextBytes[1] <= 31) return false;
            }
            else if (nextIp.AddressFamily == AddressFamily.InterNetworkV6)
            {
                if (nextBytes.Length == 16 && (nextBytes[0] & 0xFE) == 0xFC) return false; // fc00::/7
                if (nextBytes.Length == 16 && nextBytes[0] == 0xFE && (nextBytes[1] & 0xC0) == 0x80) return false; // fe80::/10
            }
        }
        return true;
    }

    internal static bool TryNormalizeSingleRange(string rangeHeader, out string normalized)
    {
        normalized = "";
        if (string.IsNullOrEmpty(rangeHeader)) return true; // 无 Range 合法
        var s = rangeHeader.Trim();
        if (s.Length == 0 || !s.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) return false;
        var spec = s.Substring(6).Trim();
        if (spec.Contains(",") || spec.IndexOfAny(new[] { ' ', '\t' }) >= 0) return false;
        var dash = spec.IndexOf('-');
        if (dash < 0 || dash != spec.LastIndexOf('-')) return false;
        var left = spec.Substring(0, dash);
        var right = spec.Substring(dash + 1);
        long start, end, suffix;
        if (left.Length == 0)
        {
            if (!long.TryParse(right, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out suffix) || suffix <= 0)
                return false;
            normalized = "bytes=-" + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return true;
        }
        if (!long.TryParse(left, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out start) || start < 0)
            return false;
        if (right.Length == 0)
        {
            normalized = "bytes=" + start.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-";
            return true;
        }
        if (!long.TryParse(right, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out end) || end < start)
            return false;
        normalized = "bytes=" + start.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" + end.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return true;
    }

    private static bool IsBilibiliLikeUrl(string url)
    {
        var u = (url ?? "").ToLowerInvariant();
        return u.Contains("bilivideo") || u.Contains("bilibili") || u.Contains("upos-") || u.Contains("mountaintoys") ||
               u.Contains("hdslb") || u.Contains("akamaized") || u.Contains("szbdyd");
    }

    private static bool IsNeteaseLikeUrl(string url)
    {
        var u = (url ?? "").ToLowerInvariant();
        return u.Contains("music.126.net") || u.Contains("music.163.com");
    }

    private static bool ReadHttpHeaders(NetworkStream stream, int maxBytes, out string text, out int errorStatus)
    {
        text = null;
        errorStatus = 0;
        var buf = new byte[maxBytes];
        var total = 0;
        var started = Environment.TickCount;
        while (total < maxBytes)
        {
            var remaining = HeaderTotalTimeoutMs - unchecked(Environment.TickCount - started);
            if (remaining <= 0) { errorStatus = 408; return false; }
            try { stream.ReadTimeout = Math.Max(1, remaining); } catch { }
            int n;
            try { n = stream.Read(buf, total, maxBytes - total); }
            catch (IOException) { errorStatus = 408; return false; }
            if (n <= 0) return false;
            total += n;
            for (var i = 0; i <= total - 4; i++)
            {
                if (buf[i] == '\r' && buf[i + 1] == '\n' && buf[i + 2] == '\r' && buf[i + 3] == '\n')
                {
                    if (i + 4 > maxBytes) { errorStatus = 431; return false; }
                    text = Encoding.ASCII.GetString(buf, 0, i + 4);
                    return true;
                }
            }
        }
        errorStatus = 431;
        return false;
    }

    private static void ApplyRangeHeader(HttpWebRequest req, string normalizedRange)
    {
        if (req == null || string.IsNullOrEmpty(normalizedRange)) return;
        var spec = normalizedRange.Substring(6).Trim();
        if (spec.Length == 0) return;
        if (spec[0] == '-')
        {
            long suffix;
            if (long.TryParse(spec.Substring(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out suffix) && suffix > 0)
                req.AddRange(-suffix);
            return;
        }
        var dash = spec.IndexOf('-');
        if (dash <= 0) return;
        long start, end;
        if (!long.TryParse(spec.Substring(0, dash), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out start))
            return;
        var right = spec.Substring(dash + 1);
        if (right.Length == 0) { req.AddRange(start); return; }
        if (long.TryParse(right, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out end))
            req.AddRange(start, end);
    }

    private static void ValidatePercentEscapes(string value)
    {
        if (string.IsNullOrEmpty(value)) return;
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] != '%') continue;
            if (i + 2 >= value.Length || !Uri.IsHexDigit(value[i + 1]) || !Uri.IsHexDigit(value[i + 2]))
                throw new FormatException("Invalid percent escape in query parameter");
            i += 2;
        }
    }

    private static string ExtractQueryParam(string query, string key)
    {
        if (string.IsNullOrEmpty(query)) return "";
        var pairs = query.Split('&');
        for (var i = 0; i < pairs.Length; i++)
        {
            var eq = pairs[i].IndexOf('=');
            if (eq <= 0) continue;
            var k = pairs[i].Substring(0, eq);
            if (string.Equals(k, key, StringComparison.Ordinal))
            {
                var rawVal = pairs[i].Substring(eq + 1);
                ValidatePercentEscapes(rawVal);
                return Uri.UnescapeDataString(rawVal);
            }
        }
        return "";
    }

    private static bool IsTimeoutException(Exception ex)
    {
        while (ex != null)
        {
            var se = ex as SocketException;
            if (se != null && se.SocketErrorCode == SocketError.TimedOut) return true;
            ex = ex.InnerException;
        }
        return false;
    }

    private static string CleanHeaderValue(string value, string fallback)
    {
        var v = (value ?? "").Replace("\r", "").Replace("\n", "").Trim();
        if (v.Length == 0) return fallback ?? "";
        foreach (var ch in v)
        {
            if (ch < 32 || ch > 126) return fallback ?? "";
        }
        return v;
    }

    private static string ErrorText(int code)
    {
        switch (code)
        {
            case 400: return "Bad Request";
            case 403: return "Forbidden";
            case 404: return "Not Found";
            case 405: return "Method Not Allowed";
            case 408: return "Request Timeout";
            case 416: return "Range Not Satisfiable";
            case 431: return "Request Header Fields Too Large";
            case 502: return "Bad Gateway";
            case 503: return "Service Unavailable";
            case 504: return "Gateway Timeout";
            default: return "Error";
        }
    }

    private static string StatusLine(int code)
    {
        switch (code)
        {
            case 200: return "HTTP/1.1 200 OK";
            case 206: return "HTTP/1.1 206 Partial Content";
            case 400: return "HTTP/1.1 400 Bad Request";
            case 403: return "HTTP/1.1 403 Forbidden";
            case 404: return "HTTP/1.1 404 Not Found";
            case 405: return "HTTP/1.1 405 Method Not Allowed";
            case 408: return "HTTP/1.1 408 Request Timeout";
            case 416: return "HTTP/1.1 416 Range Not Satisfiable";
            case 431: return "HTTP/1.1 431 Request Header Fields Too Large";
            case 502: return "HTTP/1.1 502 Bad Gateway";
            case 503: return "HTTP/1.1 503 Service Unavailable";
            case 504: return "HTTP/1.1 504 Gateway Timeout";
            default: return "HTTP/1.1 " + code.ToString(System.Globalization.CultureInfo.InvariantCulture) + " Status";
        }
    }

    private static void WriteSimple(NetworkStream stream, int code, string text, bool headOnly)
    {
        var body = Encoding.UTF8.GetBytes(text ?? "");
        WriteBytes(stream, code, "text/plain; charset=utf-8", null, null, body, headOnly);
    }

    private static void WriteBytes(NetworkStream stream, int code, string contentType, string extraHeaders, string acceptRanges, byte[] body, bool headOnly)
    {
        var bytes = body ?? Array.Empty<byte>();
        var extra = (extraHeaders ?? "") + (acceptRanges != null ? "Accept-Ranges: " + CleanHeaderValue(acceptRanges, "bytes") + "\r\n" : "");
        WriteResponseHeader(stream, code, contentType, extra, bytes.Length);
        if (!headOnly && bytes.Length > 0) stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }

    private static void WriteResponseHeader(NetworkStream stream, int code, string contentType, string extraHeaders, long contentLength)
    {
        var sb = new StringBuilder(256);
        sb.Append(StatusLine(code)).Append("\r\n");
        sb.Append("Content-Type: ").Append(CleanHeaderValue(contentType, "application/octet-stream")).Append("\r\n");
        sb.Append("Cache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\n");
        if (contentLength >= 0)
            sb.Append("Content-Length: ").Append(contentLength.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append("\r\n");
        if (!string.IsNullOrEmpty(extraHeaders)) sb.Append(extraHeaders);
        sb.Append("Connection: close\r\n\r\n");
        var bytes = Encoding.ASCII.GetBytes(sb.ToString());
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }

    public void Dispose()
    {
        if (!_running) return;
        _running = false;
        ClearAudioUrls();
        try { _listener.Stop(); } catch { }

        List<HttpWebRequest> reqs;
        List<TcpClient> clients;
        lock (_activeSync)
        {
            reqs = new List<HttpWebRequest>(_activeRequests);
            clients = new List<TcpClient>(_activeClients);
        }
        foreach (var r in reqs) { try { r.Abort(); } catch { } }
        foreach (var c in clients) { try { c.Close(); } catch { } }

        var t = _thread;
        if (t != null && t.IsAlive && !ReferenceEquals(t, Thread.CurrentThread))
        {
            try { t.Join(1000); } catch { }
        }

        var deadline = Environment.TickCount + 1000;
        while (Environment.TickCount < deadline)
        {
            lock (_activeSync)
            {
                if (_activeClients.Count == 0) break;
            }
            Thread.Sleep(20);
        }
    }
}
