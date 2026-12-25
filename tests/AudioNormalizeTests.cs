using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace MusicToppin.Tests
{
    internal static class AudioNormalizeTests
    {
        private static readonly byte[] Sample = Encoding.ASCII.GetBytes("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ");

        private sealed class RecordedRequest
        {
            public string Method = "";
            public string Path = "";
            public readonly Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        private sealed class RawHttpResponse
        {
            public int Status;
            public string HeaderText = "";
            public string RawAscii = "";
            public List<byte> Body = new List<byte>();
            public int DeclaredContentLength = -1;
            public bool FramingComplete;
            public int ElapsedMs;
            public string Header(string name)
            {
                foreach (var line in HeaderText.Split(new[] { "\r\n" }, StringSplitOptions.None))
                {
                    var idx = line.IndexOf(':');
                    if (idx > 0 && string.Equals(line.Substring(0, idx).Trim(), name, StringComparison.OrdinalIgnoreCase))
                        return line.Substring(idx + 1).Trim();
                }
                return "";
            }
        }

        private sealed class MockHttpServer : IDisposable
        {
            private readonly TcpListener _listener;
            private volatile bool _running = true;
            private readonly Thread _acceptThread;
            public readonly List<RecordedRequest> Requests = new List<RecordedRequest>();
            public readonly List<string> UpstreamClosedSignals = new List<string>();
            public readonly int Port;

            public Func<NetworkStream, RecordedRequest, bool> StreamHandler; // custom long-lived stream writer

            public MockHttpServer()
            {
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
                Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "MockAudioUpstream" };
                _acceptThread.Start();
            }

            private void AcceptLoop()
            {
                while (_running)
                {
                    TcpClient c = null;
                    try { c = _listener.AcceptTcpClient(); }
                    catch { if (!_running) return; Thread.Sleep(20); continue; }
                    var captured = c;
                    ThreadPool.QueueUserWorkItem(_ => HandleClient(captured));
                }
            }

            private void HandleClient(TcpClient client)
            {
                using (client)
                {
                    try
                    {
                        using (var s = client.GetStream())
                        {
                            s.ReadTimeout = 4000;
                            s.WriteTimeout = 3000;
                            var headerBuf = new MemoryStream();
                            var one = new byte[1024];
                            var deadline = Environment.TickCount + 3500;
                            var found = false;
                            while (Environment.TickCount < deadline && headerBuf.Length < 16384)
                            {
                                var n = s.Read(one, 0, one.Length);
                                if (n <= 0) return;
                                headerBuf.Write(one, 0, n);
                                var bytes = headerBuf.ToArray();
                                for (var i = 0; i <= bytes.Length - 4; i++)
                                {
                                    if (bytes[i] == '\r' && bytes[i + 1] == '\n' && bytes[i + 2] == '\r' && bytes[i + 3] == '\n')
                                    { found = true; break; }
                                }
                                if (found) break;
                            }
                            if (!found) return;

                            var text = Encoding.ASCII.GetString(headerBuf.ToArray());
                            var headerEnd = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                            text = headerEnd >= 0 ? text.Substring(0, headerEnd + 4) : text;
                            var lines = text.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                            if (lines.Length == 0) return;
                            var rl = lines[0].Split(' ');
                            var req = new RecordedRequest { Method = rl.Length > 0 ? rl[0] : "", Path = rl.Length > 1 ? rl[1] : "" };
                            for (var i = 1; i < lines.Length; i++)
                            {
                                var idx = lines[i].IndexOf(':');
                                if (idx <= 0) continue;
                                req.Headers[lines[i].Substring(0, idx).Trim()] = lines[i].Substring(idx + 1).Trim();
                            }

                            int idxInList;
                            lock (Requests)
                            {
                                Requests.Add(req);
                                idxInList = Requests.Count - 1;
                            }

                            if (StreamHandler != null && StreamHandler(s, req))
                            {
                                // 自定义长流结束后探测上游 socket 是否已被代理关闭（优雅 FIN 读 0 或 Abort/RST 抛非超时异常都算关闭；仅超时才算仍开）
                                try
                                {
                                    s.ReadTimeout = 2000;
                                    var b = new byte[16];
                                    var rn = s.Read(b, 0, b.Length);
                                    if (rn == 0)
                                    {
                                        lock (UpstreamClosedSignals) UpstreamClosedSignals.Add(req.Path + "#" + idxInList);
                                    }
                                }
                                catch (Exception probeEx)
                                {
                                    if (!IsTimeoutSock(probeEx))
                                    {
                                        lock (UpstreamClosedSignals) UpstreamClosedSignals.Add(req.Path + "#" + idxInList);
                                    }
                                }
                                return;
                            }

                            ServeDefault(s, req);
                        }
                    }
                    catch { }
                }
            }

            private void ServeDefault(NetworkStream s, RecordedRequest req)
            {
                if (req.Path.StartsWith("/redir-loop", StringComparison.Ordinal))
                {
                    WriteText(s, 302, "Found", "Location: http://127.0.0.1:" + Port + "/redir-loop\r\nContent-Length: 0\r\n", "");
                    return;
                }
                if (req.Path.StartsWith("/redir-bad", StringComparison.Ordinal))
                {
                    WriteText(s, 302, "Found", "Location: file:///C:/secret.txt\r\nContent-Length: 0\r\n", "");
                    return;
                }
                if (req.Path.StartsWith("/redir-private", StringComparison.Ordinal))
                {
                    WriteText(s, 302, "Found", "Location: http://169.254.169.254/latest/meta-data\r\nContent-Length: 0\r\n", "");
                    return;
                }
                if (req.Path.StartsWith("/redir-rel", StringComparison.Ordinal))
                {
                    WriteText(s, 302, "Found", "Location: /track.mp3\r\nContent-Length: 0\r\n", "");
                    return;
                }
                if (req.Path.StartsWith("/bili-redirect", StringComparison.Ordinal))
                {
                    WriteText(s, 302, "Found", "Location: http://127.0.0.1:" + Port + "/bilibili/cdn/track.m4s\r\nContent-Length: 0\r\n", "");
                    return;
                }
                if (req.Path.StartsWith("/bilibili/", StringComparison.Ordinal))
                {
                    string referer, origin, ua, range;
                    req.Headers.TryGetValue("Referer", out referer);
                    req.Headers.TryGetValue("Origin", out origin);
                    req.Headers.TryGetValue("User-Agent", out ua);
                    req.Headers.TryGetValue("Range", out range);
                    var ok = !string.IsNullOrEmpty(referer) && referer.StartsWith("https://www.bilibili.com", StringComparison.Ordinal) &&
                             origin == "https://www.bilibili.com" &&
                             !string.IsNullOrEmpty(ua) && ua.Contains("Chrome/") &&
                             !string.IsNullOrEmpty(range);
                    if (!ok)
                    {
                        WriteText(s, 403, "Forbidden", "", "PCDN referer rejected");
                        return;
                    }
                    ServeRangeBody(s, req, Sample, "audio/mp4");
                    return;
                }
                if (req.Path.StartsWith("/forbid", StringComparison.Ordinal))
                {
                    WriteText(s, 403, "Forbidden", "", new string('E', 50));
                    return;
                }
                if (req.Path.StartsWith("/chunked", StringComparison.Ordinal))
                {
                    var head = "HTTP/1.1 200 OK\r\nContent-Type: audio/mpeg\r\nTransfer-Encoding: chunked\r\nConnection: close\r\n\r\n";
                    WriteAscii(s, head);
                    WriteAscii(s, "A\r\n" + new string('X', 10) + "\r\n5\r\n12345\r\n0\r\n\r\n");
                    return;
                }
                ServeRangeBody(s, req, Sample, "audio/mpeg");
            }

            private static void ServeRangeBody(NetworkStream s, RecordedRequest req, byte[] data, string contentType)
            {
                string rangeHeader;
                req.Headers.TryGetValue("Range", out rangeHeader);
                var methodHead = req.Method == "HEAD";
                long start = 0, end = data.Length - 1;
                var partial = false;
                if (!string.IsNullOrWhiteSpace(rangeHeader) && rangeHeader.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
                {
                    var spec = rangeHeader.Substring(6).Trim();
                    var dash = spec.IndexOf('-');
                    if (dash >= 0)
                    {
                        var left = spec.Substring(0, dash).Trim();
                        var right = spec.Substring(dash + 1).Trim();
                        if (left.Length == 0 && long.TryParse(right, out var suffix) && suffix > 0)
                        {
                            start = Math.Max(0, data.Length - suffix);
                            end = data.Length - 1;
                            partial = true;
                        }
                        else if (long.TryParse(left, out var a) && a >= 0)
                        {
                            start = a;
                            end = right.Length > 0 && long.TryParse(right, out var b) ? b : data.Length - 1;
                            partial = true;
                        }
                    }
                }

                if (start >= data.Length || end < start)
                {
                    var body = "range not satisfiable";
                    var h416 = "HTTP/1.1 416 Range Not Satisfiable\r\nContent-Type: text/plain\r\nContent-Range: bytes */" + data.Length +
                               "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n";
                    WriteAscii(s, h416);
                    if (!methodHead) WriteAscii(s, body);
                    return;
                }

                if (end > data.Length - 1) end = data.Length - 1;
                var count = (int)(end - start + 1);
                var sb = new StringBuilder();
                sb.Append(partial ? "HTTP/1.1 206 Partial Content\r\n" : "HTTP/1.1 200 OK\r\n");
                sb.Append("Content-Type: ").Append(contentType).Append("\r\nAccept-Ranges: bytes\r\n");
                if (partial) sb.Append("Content-Range: bytes ").Append(start).Append('-').Append(end).Append('/').Append(data.Length).Append("\r\n");
                sb.Append("Content-Length: ").Append(count).Append("\r\nConnection: close\r\n\r\n");
                WriteAscii(s, sb.ToString());
                if (!methodHead) s.Write(data, (int)start, count);
            }

            private static void WriteText(NetworkStream s, int code, string reason, string extraHeaders, string body)
            {
                var h = "HTTP/1.1 " + code + " " + reason + "\r\nContent-Type: text/plain\r\n" + (extraHeaders ?? "") +
                        (extraHeaders != null && extraHeaders.Contains("Content-Length:") ? "" : "Content-Length: " + Encoding.UTF8.GetByteCount(body ?? "") + "\r\n") +
                        "Connection: close\r\n\r\n";
                WriteAscii(s, h);
                if (!string.IsNullOrEmpty(body)) s.Write(Encoding.UTF8.GetBytes(body), 0, Encoding.UTF8.GetByteCount(body));
            }

            private static void WriteAscii(NetworkStream s, string text)
            {
                var b = Encoding.ASCII.GetBytes(text);
                s.Write(b, 0, b.Length);
            }

            private static bool IsTimeoutSock(Exception ex)
            {
                while (ex != null)
                {
                    var se = ex as SocketException;
                    if (se != null && se.SocketErrorCode == SocketError.TimedOut) return true;
                    ex = ex.InnerException;
                }
                return false;
            }

            public void Dispose()
            {
                _running = false;
                try { _listener.Stop(); } catch { }
                try { _acceptThread.Join(800); } catch { }
            }
        }

        public static void Run()
        {
            TestRun.Section("响度均衡与同源音频代理（含 JS 播放图）");

            using (var upstream = new MockHttpServer())
            {
                using (var proxy = new PlayerPageServer("<!doctype html><html><body>ok</body></html>"))
                {
                    RunProxyTests(proxy, upstream);
                }
            }

            RunLocalFileProxyTests();
            RunProxyLifecycleTests();
            RunPlayerAudioStructureAndRoutingTests();
        }

        private static void RunProxyTests(PlayerPageServer proxy, MockHttpServer upstream)
        {
            var pUri = new Uri(proxy.Origin);
            var hostLine = "Host: 127.0.0.1:" + pUri.Port + "\r\n";
            var upBase = "http://127.0.0.1:" + upstream.Port;

            var htmlResp = SendRaw(pUri.Port, "GET /player.html HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n");
            TestRun.Check(htmlResp.Status == 200 && htmlResp.FramingComplete, "proxy: /player.html 返回 200 且分帧完整");
            TestRun.Check(htmlResp.Header("X-Content-Type-Options") == "nosniff" && htmlResp.Header("Access-Control-Allow-Origin") == "",
                "proxy: nosniff 且无 CORS 放行头");

            TestRun.Check(SendRaw(pUri.Port, "GET /player.html HTTP/1.1\r\nHost: evil.example\r\nConnection: close\r\n\r\n").Status == 403,
                "proxy: 非本机 Host -> 403");
            TestRun.Check(SendRaw(pUri.Port, "GET /player.html HTTP/1.1\r\nHost: localhost:" + pUri.Port + "\r\nConnection: close\r\n\r\n").Status == 403,
                "proxy: Host localhost 非严格 127.0.0.1 -> 403");
            TestRun.Check(SendRaw(pUri.Port, "GET /player.html HTTP/1.1\r\nConnection: close\r\n\r\n").Status == 403,
                "proxy: 缺 Host -> 403");
            TestRun.Check(SendRaw(pUri.Port, "POST /player.html HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n").Status == 405,
                "proxy: POST -> 405");
            TestRun.Check(SendRaw(pUri.Port, "OPTIONS /audio HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n").Status == 405,
                "proxy: OPTIONS -> 405");
            TestRun.Check(SendRaw(pUri.Port, "GET /../secret HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n").Status == 404,
                "proxy: 未知路径不暴露文件系统 -> 404");

            TestRun.Check(SendRaw(pUri.Port, "GET /audio HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n").Status == 403,
                "proxy: 无令牌 /audio -> 403");
            TestRun.Check(proxy.RegisterAudioUrl("file:///C:/secret.txt") == "" &&
                          proxy.RegisterAudioUrl("ftp://127.0.0.1/a.mp3") == "" &&
                          proxy.RegisterAudioUrl("data:audio/mp3;base64,AAAA") == "" &&
                          proxy.RegisterAudioUrl("/relative.mp3") == "" &&
                          proxy.RegisterAudioUrl("") == "",
                "proxy: 拒绝 file/ftp/data/相对路径注册");

            var regUrl = proxy.RegisterAudioUrl(upBase + "/track.mp3");
            TestRun.Check(regUrl.StartsWith(proxy.Origin + "/audio?k=", StringComparison.Ordinal), "proxy: 注册 HTTP 链接生成同源 /audio URL");
            var regUri = new Uri(regUrl);

            // Range 矩阵
            var r1 = SendRaw(pUri.Port, "GET " + regUri.PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Range: bytes=10-15\r\nConnection: close\r\n\r\n");
            TestRun.Check(r1.Status == 206 && r1.FramingComplete && BodyAscii(r1) == "ABCDEF" && r1.Header("Content-Range") == "bytes 10-15/36",
                "proxy: 定长 Range 10-15 -> 206 ABCDEF 且长度一致");

            var r2 = SendRaw(pUri.Port, "GET " + regUri.PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Range: bytes=30-\r\nConnection: close\r\n\r\n");
            TestRun.Check(r2.Status == 206 && BodyAscii(r2) == "UVWXYZ", "proxy: 开放 Range 30- -> 206 UVWXYZ");

            var r3 = SendRaw(pUri.Port, "GET " + regUri.PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Range: bytes=-10\r\nConnection: close\r\n\r\n");
            TestRun.Check(r3.Status == 206 && BodyAscii(r3) == "QRSTUVWXYZ" && r3.Header("Content-Range") == "bytes 26-35/36",
                "proxy: 后缀 Range -10 正确转发给上游并返回末 10 字节");

            var r4 = SendRaw(pUri.Port, "GET " + regUri.PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Range: bytes=0-\r\nConnection: close\r\n\r\n");
            TestRun.Check(r4.Status == 206 && r4.Body.Count == 36 && r4.Header("Accept-Ranges") == "bytes",
                "proxy: Range 0- 转发保留 Accept-Ranges");

            var r5 = SendRaw(pUri.Port, "GET " + regUri.PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Range: bytes=999-\r\nConnection: close\r\n\r\n");
            TestRun.Check(r5.Status == 416 && r5.FramingComplete && r5.Header("Content-Range") == "bytes */36" && r5.Body.Count > 0,
                "proxy: 越界 Range 416 透传 Content-Range 且正文分帧完整");

            TestRun.Check(SendRaw(pUri.Port, "GET " + regUri.PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Range: bytes=abc\r\nConnection: close\r\n\r\n").Status == 400 &&
                          SendRaw(pUri.Port, "GET " + regUri.PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Range: bytes=0-1,4-5\r\nConnection: close\r\n\r\n").Status == 400 &&
                          SendRaw(pUri.Port, "GET " + regUri.PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Range: bytes=-0\r\nConnection: close\r\n\r\n").Status == 400,
                "proxy: 畸形/多段/0 后缀 Range 明确拒绝 400 不静默降级全量 200");

            // HEAD
            var headResp = SendRaw(pUri.Port, "HEAD " + regUri.PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Range: bytes=10-15\r\nConnection: close\r\n\r\n");
            TestRun.Check(headResp.Status == 206 && headResp.DeclaredContentLength == 6 && headResp.Body.Count == 0,
                "proxy: HEAD /audio 返回对应头且无正文");

            // Origin 头与畸形查询
            TestRun.Check(SendRaw(pUri.Port, "GET " + regUri.PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Origin: http://evil.example\r\nConnection: close\r\n\r\n").Status == 403,
                "proxy: 非本站 Origin 请求 /audio -> 403");
            TestRun.Check(SendRaw(pUri.Port, "GET " + regUri.PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Origin: " + proxy.Origin + "\r\nConnection: close\r\n\r\n").Status == 200,
                "proxy: 本站 Origin 请求 /audio 放行");
            TestRun.Check(SendRaw(pUri.Port, "GET /audio?k=% HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n").Status == 400,
                "proxy: 畸形 % 转义查询 -> 标准 400 而非静默断开");


            // 非 2xx 正文与无 Content-Length（chunked）上游
            var errUrl = proxy.RegisterAudioUrl(upBase + "/forbid");
            var errResp = SendRaw(pUri.Port, "GET " + new Uri(errUrl).PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n");
            TestRun.Check(errResp.Status == 403 && errResp.Body.Count == 50 && errResp.FramingComplete &&
                          errResp.Header("Content-Length") == "" && errResp.Header("Access-Control-Allow-Origin") == "",
                "proxy: 上游 403 带 50 字节正文 -> close 分帧完整输出 50 字节，无截断帧");

            var chUrl = proxy.RegisterAudioUrl(upBase + "/chunked");
            var chResp = SendRaw(pUri.Port, "GET " + new Uri(chUrl).PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n");
            TestRun.Check(chResp.Status == 200 && chResp.FramingComplete && chResp.Body.Count == 15 && BodyAscii(chResp) == "XXXXXXXXXX12345",
                "proxy: 上游 chunked 流以 close 分帧完整转发全部 15 字节");

            // 手动逐跳重定向头保留与限制
            var redirUrl = proxy.RegisterAudioUrl(upBase + "/bili-redirect");
            var redirResp = SendRaw(pUri.Port, "GET " + new Uri(redirUrl).PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Range: bytes=10-20\r\nConnection: close\r\n\r\n");
            TestRun.Check(redirResp.Status == 206 && redirResp.Body.Count == 11 && BodyAscii(redirResp) == "ABCDEFGHIJK",
                "proxy: B 站 302 跨端口手动跟随保留 Referer/Origin/UA/Range（PCDN 规则 206 非 403）");

            var relUrl = proxy.RegisterAudioUrl(upBase + "/redir-rel");
            TestRun.Check(SendRaw(pUri.Port, "GET " + new Uri(relUrl).PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n").Status == 200,
                "proxy: 相对 Location 正常解析");

            foreach (var p in new[] { "/redir-loop", "/redir-bad", "/redir-private" })
            {
                var u = proxy.RegisterAudioUrl(upBase + p);
                var resp = SendRaw(pUri.Port, "GET " + new Uri(u).PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n");
                TestRun.Check(resp.Status == 502 && resp.Header("Location") == "" && resp.FramingComplete,
                    "proxy: 跳转超限/非法 file 跳转/内网链路本地跳转 -> 502 且不向浏览器透传 Location");
            }

            TestRun.Check(!PlayerPageServer.IsSafeRedirectTarget(new Uri("https://example.com/a"), new Uri("http://10.0.0.1/a")) &&
                          !PlayerPageServer.IsSafeRedirectTarget(new Uri("https://example.com/a"), new Uri("http://192.168.1.1/a")) &&
                          !PlayerPageServer.IsSafeRedirectTarget(new Uri("https://example.com/a"), new Uri("http://172.16.0.1/a")) &&
                          !PlayerPageServer.IsSafeRedirectTarget(new Uri("https://example.com/a"), new Uri("http://169.254.169.254/a")) &&
                          !PlayerPageServer.IsSafeRedirectTarget(new Uri("https://example.com/a"), new Uri("http://127.0.0.1/a")) &&
                          !PlayerPageServer.IsSafeRedirectTarget(new Uri("https://example.com/a"), new Uri("http://user:pw@cdn.example/a")) &&
                          !PlayerPageServer.IsSafeRedirectTarget(new Uri("https://example.com/a"), new Uri("http://localhost:8080/a")) &&
                          !PlayerPageServer.IsSafeRedirectTarget(new Uri("https://example.com/a"), new Uri("http://foo.localhost/a")) &&
                          !PlayerPageServer.IsSafeRedirectTarget(new Uri("https://example.com/a"), new Uri("http://printer.local/a")) &&
                          !PlayerPageServer.IsSafeRedirectTarget(new Uri("https://example.com/a"), new Uri("http://[::ffff:127.0.0.1]/a")) &&
                          !PlayerPageServer.IsSafeRedirectTarget(new Uri("https://example.com/a"), new Uri("http://[::ffff:10.1.2.3]/a")) &&
                          PlayerPageServer.IsSafeRedirectTarget(new Uri("http://127.0.0.1:5000/a"), new Uri("http://127.0.0.1:5001/b")) &&
                          PlayerPageServer.IsSafeRedirectTarget(new Uri("https://upos-sz.bilivideo.com/a"), new Uri("https://cdn.example.com/b")),
                "proxy: IsSafeRedirectTarget 拦截内网/环回跨源/userinfo，允许同源环回测试与公网 https 跳转");

            // 上游请求不携带页面 token / 页面端口 Referer
            bool noTokenLeak = true;
            lock (upstream.Requests)
            {
                foreach (var ur in upstream.Requests)
                {
                    string referer;
                    if (ur.Headers.TryGetValue("Referer", out referer) && referer.Contains(regUri.PathAndQuery)) noTokenLeak = false;
                    foreach (var kv in ur.Headers)
                    {
                        if (kv.Key.Equals("Cookie", StringComparison.OrdinalIgnoreCase)) noTokenLeak = false;
                    }
                }
            }
            TestRun.Check(noTokenLeak, "proxy: 上游请求不泄露 token 与账号 Cookie");

            // 令牌 LRU（最多 6）与 22 位 base64url
            var tokens = new List<string>();
            for (var i = 0; i < 20; i++)
            {
                var u = proxy.RegisterAudioUrl(upBase + "/track.mp3?i=" + i);
                tokens.Add(u.Substring(u.Length - 22));
            }
            var allDistinct22 = true;
            foreach (var t in tokens)
            {
                if (t.Length != 22 || t.IndexOf('+') >= 0 || t.IndexOf('/') >= 0) allDistinct22 = false;
            }
            TestRun.Check(allDistinct22 && new HashSet<string>(tokens).Count == 20, "proxy: 20 次注册令牌唯一且均为 22 位 base64url（128 位熵）");
            var firstOld = SendRaw(pUri.Port, "GET /audio?k=" + tokens[0] + " HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n");
            var lastOne = SendRaw(pUri.Port, "GET /audio?k=" + tokens[19] + " HTTP/1.1\r\n" + hostLine + "Range: bytes=0-0\r\nConnection: close\r\n\r\n");
            var fifthLast = SendRaw(pUri.Port, "GET /audio?k=" + tokens[14] + " HTTP/1.1\r\n" + hostLine + "Range: bytes=0-0\r\nConnection: close\r\n\r\n");
            var sixthLast = SendRaw(pUri.Port, "GET /audio?k=" + tokens[13] + " HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n");
            TestRun.Check(firstOld.Status == 403 && sixthLast.Status == 403 && fifthLast.Status == 206 && lastOne.Status == 206,
                "proxy: 令牌 LRU 精确保留最新 6 条，第 7 条起淘汰为 403");

            var clearUrl = proxy.RegisterAudioUrl(upBase + "/track.mp3");
            var clearPathQuery = new Uri(clearUrl).PathAndQuery;
            var beforeClear = SendRaw(pUri.Port, "GET " + clearPathQuery + " HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n");
            proxy.ClearAudioUrls();
            var afterClear = SendRaw(pUri.Port, "GET " + clearPathQuery + " HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n");
            TestRun.Check(beforeClear.Status == 200 && afterClear.Status == 403,
                "proxy: ClearAudioUrls 使原本可用的令牌立即失效 403");

            // 纯 Range 规范化函数
            string norm;
            TestRun.Check(PlayerPageServer.TryNormalizeSingleRange("bytes=-500", out norm) && norm == "bytes=-500" &&
                          PlayerPageServer.TryNormalizeSingleRange("bytes=12-", out norm) && norm == "bytes=12-" &&
                          !PlayerPageServer.TryNormalizeSingleRange("items=1-2", out norm) &&
                          !PlayerPageServer.TryNormalizeSingleRange("bytes=5-2", out norm),
                "proxy: TryNormalizeSingleRange 支持后缀/开放区间并拒绝非 bytes 与倒置区间");
        }

        private static void RunLocalFileProxyTests()
        {
            var dir = Path.Combine(Path.GetTempPath(), "mt-audio-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var wavPath = Path.Combine(dir, "local.wav");
                File.WriteAllBytes(wavPath, Encoding.ASCII.GetBytes("0123456789abcdefghijklmnopqrstuvwxyz"));
                var txtPath = Path.Combine(dir, "secret.txt");
                File.WriteAllText(txtPath, "secret");

                using (var proxy = new PlayerPageServer("ok"))
                {
                    var pPort = ((Uri)new Uri(proxy.Origin)).Port;
                    var hostLine = "Host: 127.0.0.1:" + pPort + "\r\n";
                    TestRun.Check(proxy.RegisterLocalFile(txtPath) == "" && proxy.RegisterLocalFile(Path.Combine(dir, "missing.wav")) == "",
                        "local proxy: 拒绝非音频扩展名与不存在的文件");
                    var u = proxy.RegisterLocalFile(wavPath);
                    TestRun.Check(u.StartsWith(proxy.Origin + "/audio?k=", StringComparison.Ordinal), "local proxy: 本地音频直读注册成功");

                    var full = SendRaw(pPort, "GET " + new Uri(u).PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n");
                    TestRun.Check(full.Status == 200 && full.Body.Count == 36 && full.Header("Content-Type").Contains("audio"),
                        "local proxy: 本地 WAV 直读 200 完整且无需二次 HTTP 上游");

                    var part = SendRaw(pPort, "GET " + new Uri(u).PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Range: bytes=-5\r\nConnection: close\r\n\r\n");
                    TestRun.Check(part.Status == 206 && BodyAscii(part) == "vwxyz" && part.Header("Content-Range") == "bytes 31-35/36",
                        "local proxy: 本地直读后缀 Range -5 -> 206 末 5 字节");

                    var head = SendRaw(pPort, "HEAD " + new Uri(u).PathAndQuery + " HTTP/1.1\r\n" + hostLine + "Connection: close\r\n\r\n");
                    TestRun.Check(head.Status == 200 && head.DeclaredContentLength == 36 && head.Body.Count == 0,
                        "local proxy: 本地直读 HEAD 无正文且 Content-Length 正确");
                }
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        private static void RunProxyLifecycleTests()
        {
            // 1) 慢首字节总预算 < 8s 看门狗
            using (var slowServer = new MockHttpServer())
            {
                slowServer.StreamHandler = (s, req) =>
                {
                    if (req.Path.StartsWith("/slow-first-byte", StringComparison.Ordinal))
                    {
                        Thread.Sleep(6000); // 模拟 6s 才回首字节的上游，代理必须在 ~4.5s 内返回 504
                        try { WriteSlowBytes(s, 32); } catch { }
                        return true; // 已自定义处理并结束，不再走默认响应或断开探测
                    }
                    return false;
                };
                using (var proxy = new PlayerPageServer("ok"))
                {
                    var u = proxy.RegisterAudioUrl("http://127.0.0.1:" + slowServer.Port + "/slow-first-byte");
                    var resp = SendRaw(((Uri)new Uri(proxy.Origin)).Port,
                        "GET " + new Uri(u).PathAndQuery + " HTTP/1.1\r\nHost: 127.0.0.1:" + new Uri(proxy.Origin).Port + "\r\nConnection: close\r\n\r\n", 9000);
                    TestRun.Check(resp.Status == 504 && resp.ElapsedMs < 6000,
                        "proxy 慢首字节: 4.5s 总预算内返回 504（实测 " + resp.ElapsedMs + "ms < 8s 看门狗）");
                }
            }

            // 2) 客户端中途断开 -> 代理在 Dispose 前主动 Abort 上游并释放流槽；随后活动流中 Dispose 强制回收
            using (var endless = new MockHttpServer())
            {
                endless.StreamHandler = (s, req) =>
                {
                    WriteSlowAscii(s, "HTTP/1.1 200 OK\r\nContent-Type: audio/mpeg\r\nConnection: close\r\n\r\n");
                    var buf = new byte[2048];
                    for (var i = 0; i < 200; i++)
                    {
                        try { s.Write(buf, 0, buf.Length); s.Flush(); }
                        catch { return true; }
                        Thread.Sleep(80);
                    }
                    return true;
                };
                var proxy = new PlayerPageServer("ok");
                TcpClient activeClient = null;
                try
                {
                    var u = proxy.RegisterAudioUrl("http://127.0.0.1:" + endless.Port + "/endless");
                    var uri = new Uri(u);
                    var port = uri.Port;

                    // 2A 客户端主动断开：在调用 Dispose 之前，代理必须主动关闭上游连接（UpstreamClosedSignals 在 3.5s 内新增）
                    using (var client = new TcpClient("127.0.0.1", port))
                    {
                        client.ReceiveTimeout = 3000;
                        var s = client.GetStream();
                        var reqBytes = Encoding.ASCII.GetBytes("GET " + uri.PathAndQuery + " HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n");
                        s.Write(reqBytes, 0, reqBytes.Length);
                        var tmp = new byte[1024];
                        s.Read(tmp, 0, tmp.Length); // 读到响应头即主动关闭客户端
                    }
                    var sawUpstreamClosed = false;
                    var swAbort = Stopwatch.StartNew();
                    while (swAbort.ElapsedMilliseconds < 3500)
                    {
                        lock (endless.UpstreamClosedSignals)
                        {
                            if (endless.UpstreamClosedSignals.Count > 0) { sawUpstreamClosed = true; break; }
                        }
                        Thread.Sleep(50);
                    }
                    TestRun.Check(sawUpstreamClosed,
                        "proxy 客户端断开检测: 不调用 Dispose 情况下代理在 3.5s 内主动中止上游流（实测 " + swAbort.ElapsedMilliseconds + "ms）");

                    // 2B 仍在活跃供流的连接（客户端保持打开并持续读取）：Dispose 必须主动中止并快速回收
                    activeClient = new TcpClient("127.0.0.1", port);
                    activeClient.ReceiveTimeout = 2000;
                    var activeStream = activeClient.GetStream();
                    var req2 = Encoding.ASCII.GetBytes("GET " + uri.PathAndQuery + " HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n");
                    activeStream.Write(req2, 0, req2.Length);
                    long receivedBytes = 0;
                    var readerDone = false;
                    var readerThread = new Thread(() =>
                    {
                        var rb = new byte[4096];
                        try
                        {
                            while (true)
                            {
                                var rn = activeStream.Read(rb, 0, rb.Length);
                                if (rn <= 0) break;
                                Interlocked.Add(ref receivedBytes, rn);
                            }
                        }
                        catch { }
                        finally { readerDone = true; }
                    }) { IsBackground = true };
                    readerThread.Start();

                    var streamStarted = false;
                    for (var i = 0; i < 40; i++)
                    {
                        Thread.Sleep(50);
                        if (Interlocked.Read(ref receivedBytes) > 4096) { streamStarted = true; break; }
                    }
                    TestRun.Check(streamStarted, "proxy 活动流 Dispose 前置: 客户端持续读取且上游持续供流中（未停滞）");

                    var sw = Stopwatch.StartNew();
                    proxy.Dispose();
                    sw.Stop();
                    var joinOk = readerThread.Join(1500);
                    TestRun.Check(sw.ElapsedMilliseconds < 1500 && joinOk && readerDone,
                        "proxy 活动流 Dispose: 在真实转发中途调用 Dispose 在 1.5s 内中止上游并关闭客户端 socket（Dispose=" + sw.ElapsedMilliseconds + "ms）");

                    var refused = false;
                    try { using (var c2 = new TcpClient("127.0.0.1", port)) { } }
                    catch { refused = true; }
                    TestRun.Check(refused, "proxy Dispose: 端口关闭，新连接被拒绝");
                }
                finally
                {
                    if (activeClient != null) try { activeClient.Close(); } catch { }
                    try { proxy.Dispose(); } catch { }
                }
            }

            // 3) Slowloris 头总时限 + 慢连接占用时正常请求仍响应
            using (var proxy = new PlayerPageServer("<!doctype html><html><body>ok</body></html>"))
            {
                var port = new Uri(proxy.Origin).Port;
                var slowClients = new List<TcpClient>();
                try
                {
                    // 先开 10 个慢头发送者占住部分槽位
                    for (var i = 0; i < 10; i++)
                    {
                        var sc = new TcpClient("127.0.0.1", port);
                        sc.NoDelay = true;
                        slowClients.Add(sc);
                        var oneByte = new byte[] { (byte)'G' };
                        sc.GetStream().Write(oneByte, 0, 1);
                    }

                    var sw = Stopwatch.StartNew();
                    var okResp = SendRaw(port, "GET /player.html HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n", 2000);
                    sw.Stop();
                    TestRun.Check(okResp.Status == 200 && sw.ElapsedMilliseconds < 1500,
                        "proxy 并发隔离: 10 个慢头连接挂起时 /player.html 仍 <1.5s 返回 200");

                    // 逐字节慢头发送：第 1 字节 ~0.4s，之后每 0.4s 1 字节，最后一字节在 ~2.8s 发出后停止写、纯读响应。
                    // 单次 Read 超时 3s 不会触发（相邻字节间隔仅 0.4s），只有「头总预算 3s」会触发并在 ~3s 回 408。
                    var slow = new TcpClient("127.0.0.1", port);
                    slow.GetStream().WriteTimeout = 2000;
                    var sStream = slow.GetStream();
                    var slowStart = Environment.TickCount;
                    var prefix = "GET /pla";
                    try
                    {
                        foreach (var ch in prefix)
                        {
                            Thread.Sleep(350);
                            sStream.WriteByte((byte)ch);
                            sStream.Flush();
                        }
                    }
                    catch { }
                    var line = ReadFirstStatusLine(sStream, 2500);
                    var slowStatus = ParseStatusCode(line);
                    var totalSlowMs = unchecked(Environment.TickCount - slowStart);
                    slow.Close();
                    TestRun.Check(slowStatus == 408 && totalSlowMs >= 2500 && totalSlowMs < 5200,
                        "proxy Slowloris: 单次读间隔未超时的逐字节慢头仍按总预算 ~3s 回 408（状态 " + slowStatus + "，耗时 " + totalSlowMs + "ms）");
                }
                finally
                {
                    foreach (var c in slowClients) try { c.Close(); } catch { }
                }
            }
        }

        private static void WriteSlowAscii(NetworkStream s, string text)
        {
            var b = Encoding.ASCII.GetBytes(text);
            s.Write(b, 0, b.Length);
            s.Flush();
        }

        private static void WriteSlowBytes(NetworkStream s, int n)
        {
            var b = new byte[n];
            s.Write(b, 0, b.Length);
        }

        private static string ReadFirstStatusLine(NetworkStream s, int timeoutMs)
        {
            s.ReadTimeout = timeoutMs;
            var ms = new MemoryStream();
            try
            {
                while (ms.Length < 512)
                {
                    var b = s.ReadByte();
                    if (b < 0) break;
                    ms.WriteByte((byte)b);
                    if (b == '\n') break;
                }
            }
            catch { }
            return Encoding.ASCII.GetString(ms.ToArray());
        }

        private static int ParseStatusCode(string line)
        {
            if (string.IsNullOrEmpty(line)) return 0;
            var parts = line.Split(' ');
            int code;
            return parts.Length >= 2 && int.TryParse(parts[1], out code) ? code : 0;
        }

        private static void RunPlayerAudioStructureAndRoutingTests()
        {
            // 全部基于编译进测试程序的同一个常量 PlayerAudioPage.Html 与纯函数 PlayerAudioRouting，零外部进程/零源码目录依赖
            var html = PlayerAudioPage.Html;
            TestRun.Check(!string.IsNullOrEmpty(html) && html.StartsWith("<!doctype html>", StringComparison.Ordinal) &&
                          html.Contains("<audio id='a' preload='auto'>") && html.Contains("<audio id='normA' preload='auto'>") &&
                          CountOccurrences(html, "<audio ") == 2,
                "player page 常量: 含原生 #a 与压限专用 #normA 两个且仅两个 audio 元素");

            var s0 = html.IndexOf("<script>", StringComparison.Ordinal);
            var s1 = html.IndexOf("</script>", StringComparison.Ordinal);
            TestRun.Check(s0 >= 0 && s1 > s0, "player page 常量: script 标签完整可提取");
            var js = html.Substring(s0 + "<script>".Length, s1 - (s0 + "<script>".Length));

            TestRun.Check(CountOccurrences(js, "createMediaElementSource(") == 1 &&
                          js.Contains("ctx.createMediaElementSource(n)") &&
                          !js.Contains("createMediaElementSource(a)") &&
                          !js.Contains("__el('a').createMediaElementSource"),
                "player JS 结构: createMediaElementSource 仅 1 处且只作用于 norm 元素变量 n");
            TestRun.Check(js.Contains("if(useNorm&&__isSameOrigin(u)&&__ensureGraph())") && js.Contains("return isNorm;"),
                "player JS 结构: playAudio 仅同源且 useNorm 进压限图，并返回实际发声路由布尔值");

            var l0 = js.IndexOf("function setLoudnessNormalize", StringComparison.Ordinal);
            var l1 = js.IndexOf("function ensureLoudnessGraph", l0, StringComparison.Ordinal);
            var setNormBody = l0 >= 0 && l1 > l0 ? js.Substring(l0, l1 - l0) : "";
            TestRun.Check(setNormBody.Length > 0 && !setNormBody.Contains(".connect(") && !setNormBody.Contains("playAudio("),
                "player JS 结构: setLoudnessNormalize 不改当前图连接（开关下首/重播起生效）");

            TestRun.Check(CountOccurrences(js, "return tok;") >= 5 &&
                          js.Contains("__sinkToken") && !js.Contains("a0.setSinkId") &&
                          js.Contains("var ids=['a','normA'];") && js.Contains("__ctx.suspend()"),
                "player JS 结构: setSink 全分支返回 token 且只设真实出口；stopAudio 停两路并挂起 ctx");

            TestRun.Check(PlayerAudioRouting.CanResumeRefreshRewind(10, 10) &&
                          !PlayerAudioRouting.CanResumeRefreshRewind(10, 11) &&
                          !PlayerAudioRouting.CanResumeRefreshRewind(10, 9) &&
                          !PlayerAudioRouting.CanResumeRefreshRewind(0, 0),
                "刷新重播 token 原子守卫决策: 期望 token 相等才允许延迟换路起播，期间 Stop/新 Play 改变 token 则丢弃");
            TestRun.Check(PlayerAudioRouting.CanControlPlayback(true, false, true) &&
                          !PlayerAudioRouting.CanControlPlayback(true, true, true) &&
                          !PlayerAudioRouting.CanControlPlayback(true, false, false) &&
                          !PlayerAudioRouting.CanControlPlayback(false, false, true),
                "过渡期控制守卫 CanControlPlayback: 起播准备中即使保留 current 也拒绝暂停/继续/重播/seek");

            TestRun.Check(!PlayerAudioRouting.ShouldReloadForRewind(false, false) &&
                          !PlayerAudioRouting.ShouldReloadForRewind(true, true) &&
                          PlayerAudioRouting.ShouldReloadForRewind(false, true) &&
                          PlayerAudioRouting.ShouldReloadForRewind(true, false),
                "Rewind 决策: 响度模式一致不重拉 URL（走 seek 回 0），模式不同才全量换路");

            TestRun.Check(PlayerAudioRouting.ShouldFallbackDirectOnNormSinkFailure(true, false) &&
                          !PlayerAudioRouting.ShouldFallbackDirectOnNormSinkFailure(true, true) &&
                          !PlayerAudioRouting.ShouldFallbackDirectOnNormSinkFailure(false, false),
                "设备 sink 回退决策: 仅均衡 ctx 出口失败时回退原生元素（保留原选设备配置）");

            TestRun.Check(PlayerAudioRouting.ParsePlayAudioIsNorm("true") &&
                          PlayerAudioRouting.ParsePlayAudioIsNorm(" true ") &&
                          !PlayerAudioRouting.ParsePlayAudioIsNorm("false") &&
                          !PlayerAudioRouting.ParsePlayAudioIsNorm("null") &&
                          !PlayerAudioRouting.ParsePlayAudioIsNorm(null),
                "playAudio 返回值解析: 与 JS 返回的真实路由布尔一致");

            string serr;
            TestRun.Check(PlayerAudioRouting.TryParseSinkPoll("DONE:", out serr) && serr == "" &&
                          PlayerAudioRouting.TryParseSinkPoll("DONE:NotFoundError: bad", out serr) && serr == "NotFoundError: bad" &&
                          !PlayerAudioRouting.TryParseSinkPoll("WAIT", out serr) &&
                          !PlayerAudioRouting.TryParseSinkPoll("", out serr) &&
                          !PlayerAudioRouting.TryParseSinkPoll(null, out serr),
                "sink 原子轮询解析: 只认 DONE: 且保留完整错误文本，WAIT 一律未完成");

            TestRun.Check(OverlayServer.PageHtml.Contains("body.style-ext.sc-top #overlayToast{top:auto;bottom:10px;}") &&
                          OverlayServer.PageHtml.Contains("body.style-ext.has-sc:not(.sc-top).has-ext-toast #extStyle") &&
                          OverlayServer.PageHtml.Contains("body.style-ext.has-sc.sc-top.has-ext-toast #extStyle"),
                "overlay CSS 契约: ?sc=top 时 toast 放底部、小源 SC 与 toast 同时在场时卡片居中缩放避让");
        }

        private static int CountOccurrences(string haystack, string needle)
        {
            var count = 0;
            var pos = 0;
            while ((pos = haystack.IndexOf(needle, pos, StringComparison.Ordinal)) >= 0)
            {
                count++;
                pos += needle.Length;
            }
            return count;
        }

        private static string BodyAscii(RawHttpResponse r)
        {
            return Encoding.ASCII.GetString(r.Body.ToArray());
        }

        private static RawHttpResponse SendRaw(int port, string requestText, int readTimeoutMs = 4000)
        {
            var result = new RawHttpResponse();
            var sw = Stopwatch.StartNew();
            try
            {
                using (var client = new TcpClient("127.0.0.1", port))
                {
                    client.ReceiveTimeout = readTimeoutMs;
                    client.SendTimeout = 3000;
                    using (var s = client.GetStream())
                    {
                        var reqBytes = Encoding.ASCII.GetBytes(requestText);
                        s.Write(reqBytes, 0, reqBytes.Length);

                        var ms = new MemoryStream();
                        var buf = new byte[4096];
                        var headerEnd = -1;
                        while (headerEnd < 0)
                        {
                            var n = s.Read(buf, 0, buf.Length);
                            if (n <= 0) break;
                            ms.Write(buf, 0, n);
                            var arr = ms.ToArray();
                            for (var i = 0; i <= arr.Length - 4; i++)
                            {
                                if (arr[i] == '\r' && arr[i + 1] == '\n' && arr[i + 2] == '\r' && arr[i + 3] == '\n')
                                { headerEnd = i + 4; break; }
                            }
                            if (ms.Length > 65536) break;
                        }

                        var bytes = ms.ToArray();
                        if (headerEnd < 0)
                        {
                            result.RawAscii = Encoding.UTF8.GetString(bytes);
                            result.HeaderText = result.RawAscii;
                            result.FramingComplete = false;
                            return result;
                        }

                        var headText = Encoding.ASCII.GetString(bytes, 0, headerEnd);
                        result.HeaderText = headText;
                        result.RawAscii = headText;
                        result.Status = ParseStatusCode(headText.Split(new[] { "\r\n" }, StringSplitOptions.None)[0]);

                        var isHead = requestText.StartsWith("HEAD ", StringComparison.Ordinal);
                        var clLine = "";
                        foreach (var ln in headText.Split(new[] { "\r\n" }, StringSplitOptions.None))
                        {
                            if (ln.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) clLine = ln.Substring(15).Trim();
                        }
                        long declared;
                        result.DeclaredContentLength = long.TryParse(clLine, out declared) ? (int)declared : -1;

                        var body = new List<byte>();
                        for (var i = headerEnd; i < bytes.Length; i++) body.Add(bytes[i]);

                        if (isHead || result.Status == 204 || result.Status == 304)
                        {
                            result.FramingComplete = body.Count == 0;
                        }
                        else if (result.DeclaredContentLength >= 0)
                        {
                            while (body.Count < result.DeclaredContentLength)
                            {
                                var n = s.Read(buf, 0, (int)Math.Min(buf.Length, result.DeclaredContentLength - body.Count));
                                if (n <= 0) break;
                                for (var i = 0; i < n; i++) body.Add(buf[i]);
                            }
                            result.FramingComplete = body.Count == result.DeclaredContentLength;
                        }
                        else
                        {
                            // close 分帧：读到 EOF，并确认是正常 EOF（Content-Length 不存在时不会多收）
                            try
                            {
                                int n;
                                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                                    for (var i = 0; i < n; i++) body.Add(buf[i]);
                                result.FramingComplete = true;
                            }
                            catch { result.FramingComplete = false; }
                        }
                        result.Body = body;
                    }
                }
            }
            catch (Exception ex)
            {
                result.RawAscii = result.HeaderText + "\n[EX:" + ex.GetType().Name + "]";
                result.FramingComplete = false;
            }
            finally { sw.Stop(); result.ElapsedMs = (int)sw.ElapsedMilliseconds; }
            return result;
        }

    }
}
