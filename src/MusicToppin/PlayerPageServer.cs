using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace MusicToppin;

/// <summary>
/// 本地回环播放页与受限同源音频代理（127.0.0.1，随机端口）。
/// 仅在开启「响度均衡」时用于把跨源音频转为同源供 Web Audio API 处理（避免 CORS 静音）。
/// 仅放行通过 <see cref="RegisterAudioUrl"/> 注册的随机令牌，不是开放代理。
/// </summary>
internal sealed class PlayerPageServer : IDisposable
{
    private const int MaxRegisteredUrls = 6;
    private readonly TcpListener _listener;
    private readonly byte[] _body;
    private readonly Thread _thread;
    private readonly int _port;
    private volatile bool _running = true;

    private readonly object _tokenGate = new object();
    private readonly Dictionary<string, string> _tokens = new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly Queue<string> _tokenOrder = new Queue<string>();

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

    /// <summary>注册一个音频 URL 并返回同源代理地址；非法协议返回空串。</summary>
    public string RegisterAudioUrl(string targetUrl)
    {
        Uri uri;
        if (string.IsNullOrWhiteSpace(targetUrl) ||
            !Uri.TryCreate(targetUrl.Trim(), UriKind.Absolute, out uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return "";
        }

        var token = GenerateToken();
        lock (_tokenGate)
        {
            _tokens[token] = uri.AbsoluteUri;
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

    private string LookupAudioUrl(string token)
    {
        if (string.IsNullOrEmpty(token) || token.Length < 16 || token.Length > 64) return null;
        lock (_tokenGate)
        {
            string url;
            return _tokens.TryGetValue(token, out url) ? url : null;
        }
    }

    private static string GenerateToken()
    {
        var bytes = new byte[16];
        using (var rng = new RNGCryptoServiceProvider())
        {
            rng.GetBytes(bytes);
        }
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private void AcceptLoop()
    {
        while (_running)
        {
            try
            {
                var client = _listener.AcceptTcpClient();
                ThreadPool.QueueUserWorkItem(_ => Serve(client));
            }
            catch
            {
                if (!_running) return;
            }
        }
    }

    private void Serve(TcpClient client)
    {
        try
        {
            using (client)
            using (var stream = client.GetStream())
            {
                stream.ReadTimeout = 3000;
                stream.WriteTimeout = 10000;

                var reqText = ReadHttpHeaders(stream, 8192);
                if (string.IsNullOrEmpty(reqText)) return;

                var lines = reqText.Split(new[] { "\r\n" }, StringSplitOptions.None);
                if (lines.Length == 0) return;

                var parts = lines[0].Split(' ');
                if (parts.Length < 2) { WriteSimple(stream, 400, "Bad Request"); return; }

                var method = parts[0].ToUpperInvariant();
                var rawTarget = parts[1];
                if (method != "GET" && method != "HEAD")
                {
                    WriteSimple(stream, 405, "Method Not Allowed");
                    return;
                }

                string host = null;
                string range = null;
                for (var i = 1; i < lines.Length; i++)
                {
                    var line = lines[i];
                    if (line.Length == 0) break;
                    var colon = line.IndexOf(':');
                    if (colon <= 0) continue;
                    var name = line.Substring(0, colon).Trim();
                    var val = line.Substring(colon + 1).Trim();
                    if (string.Equals(name, "Host", StringComparison.OrdinalIgnoreCase)) host = val;
                    else if (string.Equals(name, "Range", StringComparison.OrdinalIgnoreCase)) range = val;
                }

                var expectedHost = "127.0.0.1:" + _port;
                if (!string.Equals(host, expectedHost, StringComparison.OrdinalIgnoreCase))
                {
                    WriteSimple(stream, 403, "Forbidden");
                    return;
                }

                var qIdx = rawTarget.IndexOf('?');
                var path = qIdx >= 0 ? rawTarget.Substring(0, qIdx) : rawTarget;
                var query = qIdx >= 0 ? rawTarget.Substring(qIdx + 1) : "";

                if (path == "/player.html" || path == "/")
                {
                    var head = "HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\n" +
                               "Cache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\n" +
                               "Content-Length: " + _body.Length + "\r\nConnection: close\r\n\r\n";
                    var headBytes = Encoding.ASCII.GetBytes(head);
                    stream.Write(headBytes, 0, headBytes.Length);
                    if (method == "GET") stream.Write(_body, 0, _body.Length);
                    return;
                }

                if (path == "/audio")
                {
                    var token = ExtractQueryParam(query, "k");
                    var targetUrl = LookupAudioUrl(token);
                    if (string.IsNullOrEmpty(targetUrl))
                    {
                        WriteSimple(stream, 403, "Forbidden");
                        return;
                    }
                    ProxyAudio(stream, targetUrl, range, method == "HEAD");
                    return;
                }

                WriteSimple(stream, 404, "Not Found");
            }
        }
        catch { }
    }

    private void ProxyAudio(NetworkStream clientStream, string targetUrl, string rangeHeader, bool headOnly)
    {
        HttpWebResponse resp = null;
        try
        {
            var req = (HttpWebRequest)WebRequest.Create(targetUrl);
            req.Method = headOnly ? "HEAD" : "GET";
            req.Timeout = 10000;
            req.ReadWriteTimeout = 15000;
            req.AllowAutoRedirect = true;
            req.MaximumAutomaticRedirections = 5;
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36";

            if (targetUrl.IndexOf("bilivideo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                targetUrl.IndexOf("bilibili.com", StringComparison.OrdinalIgnoreCase) >= 0 ||
                targetUrl.IndexOf("mountaintoys", StringComparison.OrdinalIgnoreCase) >= 0 ||
                targetUrl.IndexOf("hdslb", StringComparison.OrdinalIgnoreCase) >= 0 ||
                targetUrl.IndexOf("akamaized", StringComparison.OrdinalIgnoreCase) >= 0 ||
                targetUrl.IndexOf("szbdyd.com", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                req.Referer = "https://www.bilibili.com";
                req.Headers["Origin"] = "https://www.bilibili.com";
            }
            else if (targetUrl.IndexOf("music.126.net", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                req.Referer = "https://music.163.com/";
            }

            if (!string.IsNullOrEmpty(rangeHeader))
            {
                ApplyRangeHeader(req, rangeHeader);
            }

            try
            {
                resp = (HttpWebResponse)req.GetResponse();
            }
            catch (WebException wex)
            {
                resp = wex.Response as HttpWebResponse;
                if (resp == null)
                {
                    WriteSimple(clientStream, 502, "Bad Gateway");
                    return;
                }
            }

            var statusCode = (int)resp.StatusCode;
            var reason = resp.StatusDescription;
            if (string.IsNullOrWhiteSpace(reason)) reason = statusCode == 206 ? "Partial Content" : "OK";
            var contentType = string.IsNullOrWhiteSpace(resp.ContentType) ? "audio/mpeg" : resp.ContentType;
            var contentRange = resp.Headers["Content-Range"];
            var acceptRanges = resp.Headers["Accept-Ranges"];
            var contentLength = resp.ContentLength;

            var sb = new StringBuilder(256);
            sb.Append("HTTP/1.1 ").Append(statusCode).Append(' ').Append(reason).Append("\r\n");
            sb.Append("Content-Type: ").Append(contentType).Append("\r\n");
            sb.Append("Cache-Control: no-store\r\n");
            sb.Append("X-Content-Type-Options: nosniff\r\n");
            if (!string.IsNullOrEmpty(acceptRanges)) sb.Append("Accept-Ranges: ").Append(acceptRanges).Append("\r\n");
            if (!string.IsNullOrEmpty(contentRange)) sb.Append("Content-Range: ").Append(contentRange).Append("\r\n");
            if (contentLength >= 0) sb.Append("Content-Length: ").Append(contentLength).Append("\r\n");
            sb.Append("Connection: close\r\n\r\n");

            var headBytes = Encoding.ASCII.GetBytes(sb.ToString());
            clientStream.Write(headBytes, 0, headBytes.Length);

            if (!headOnly && statusCode >= 200 && statusCode < 300)
            {
                using (var upstream = resp.GetResponseStream())
                {
                    if (upstream != null)
                    {
                        var buf = new byte[32768];
                        int n;
                        while (_running && (n = upstream.Read(buf, 0, buf.Length)) > 0)
                        {
                            clientStream.Write(buf, 0, n);
                        }
                    }
                }
            }
        }
        catch
        {
            // 上游或客户端提前断开时静默收尾
        }
        finally
        {
            if (resp != null) try { resp.Close(); } catch { }
        }
    }

    private static void ApplyRangeHeader(HttpWebRequest req, string rangeHeader)
    {
        // 支持标准 bytes=start-end / bytes=start- / bytes=-suffix
        if (!rangeHeader.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) return;
        var spec = rangeHeader.Substring(6).Trim();
        var dash = spec.IndexOf('-');
        if (dash < 0) return;
        var left = spec.Substring(0, dash).Trim();
        var right = spec.Substring(dash + 1).Trim();
        long start, end;
        if (left.Length > 0 && right.Length > 0 && long.TryParse(left, out start) && long.TryParse(right, out end) && start >= 0 && end >= start)
        {
            req.AddRange(start, end);
        }
        else if (left.Length > 0 && long.TryParse(left, out start) && start >= 0)
        {
            req.AddRange(start);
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
                return Uri.UnescapeDataString(pairs[i].Substring(eq + 1));
            }
        }
        return "";
    }

    private static string ReadHttpHeaders(NetworkStream stream, int maxBytes)
    {
        var buf = new byte[1024];
        var ms = new System.IO.MemoryStream();
        while (ms.Length < maxBytes)
        {
            var n = stream.Read(buf, 0, Math.Min(buf.Length, maxBytes - (int)ms.Length));
            if (n <= 0) break;
            ms.Write(buf, 0, n);
            var data = ms.GetBuffer();
            var len = (int)ms.Length;
            for (var i = 0; i <= len - 4; i++)
            {
                if (data[i] == '\r' && data[i + 1] == '\n' && data[i + 2] == '\r' && data[i + 3] == '\n')
                {
                    return Encoding.ASCII.GetString(data, 0, i + 4);
                }
            }
        }
        return "";
    }

    private static void WriteSimple(NetworkStream stream, int code, string text)
    {
        try
        {
            var body = Encoding.UTF8.GetBytes(text ?? "");
            var head = "HTTP/1.1 " + code + " " + text + "\r\nContent-Type: text/plain; charset=utf-8\r\n" +
                       "Cache-Control: no-store\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n";
            var headBytes = Encoding.ASCII.GetBytes(head);
            stream.Write(headBytes, 0, headBytes.Length);
            stream.Write(body, 0, body.Length);
        }
        catch { }
    }

    public void Dispose()
    {
        _running = false;
        ClearAudioUrls();
        try { _listener.Stop(); } catch { }
    }
}
