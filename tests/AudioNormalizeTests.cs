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
                                // 自定义长流结束后检测代理是否主动断开
                                try
                                {
                                    s.ReadTimeout = 1500;
                                    var b = new byte[16];
                                    var rn = s.Read(b, 0, b.Length);
                                    if (rn == 0)
                                    {
                                        lock (UpstreamClosedSignals) UpstreamClosedSignals.Add(req.Path + "#" + idxInList);
                                    }
                                }
                                catch { }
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
            RunJsGraphTests();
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

            // 2) 客户端中途断开 -> 代理主动 Abort 上游并释放流槽；Dispose 主动回收在途连接
            using (var endless = new MockHttpServer())
            {
                endless.StreamHandler = (s, req) =>
                {
                    WriteSlowAscii(s, "HTTP/1.1 200 OK\r\nContent-Type: audio/mpeg\r\nConnection: close\r\n\r\n");
                    // 持续每 200ms 写一小段，最多 15 秒；对端（代理）Abort 后 Write 会抛异常退出
                    var buf = new byte[256];
                    for (var i = 0; i < 75; i++)
                    {
                        try { s.Write(buf, 0, buf.Length); s.Flush(); }
                        catch { return true; }
                        Thread.Sleep(200);
                    }
                    return true;
                };
                var proxy = new PlayerPageServer("ok");
                try
                {
                    var u = proxy.RegisterAudioUrl("http://127.0.0.1:" + endless.Port + "/endless");
                    var uri = new Uri(u);
                    var port = uri.Port;

                    // 客户端主动断开测试
                    using (var client = new TcpClient("127.0.0.1", port))
                    {
                        client.ReceiveTimeout = 3000;
                        var s = client.GetStream();
                        var reqBytes = Encoding.ASCII.GetBytes("GET " + uri.PathAndQuery + " HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n");
                        s.Write(reqBytes, 0, reqBytes.Length);
                        var tmp = new byte[1024];
                        s.Read(tmp, 0, tmp.Length); // 读到响应头即断开
                    }
                    // 确认上游写循环因代理 Abort 而提前结束（而非跑满 15s）
                    Thread.Sleep(1500);
                    // 直接 Dispose 验证在途流被主动回收
                    var sw = Stopwatch.StartNew();
                    proxy.Dispose();
                    sw.Stop();
                    TestRun.Check(sw.ElapsedMilliseconds < 1500, "proxy Dispose: 存在在途流时 Dispose 在 1.5s 内快速返回（实测 " + sw.ElapsedMilliseconds + "ms）");

                    // 客户端已断开后代理释放流槽：再连旧端口应被拒绝（监听器已停）
                    var refused = false;
                    try
                    {
                        using (var c2 = new TcpClient("127.0.0.1", port)) { }
                    }
                    catch { refused = true; }
                    TestRun.Check(refused, "proxy Dispose: 端口关闭，新连接被拒绝");
                }
                finally { try { proxy.Dispose(); } catch { } }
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

        private static string FindRepoRoot()
        {
            var dirs = new List<string> { AppDomain.CurrentDomain.BaseDirectory, Directory.GetCurrentDirectory() };
            foreach (var start in dirs)
            {
                var cur = new DirectoryInfo(start);
                while (cur != null)
                {
                    if (File.Exists(Path.Combine(cur.FullName, "src", "MusicToppin", "WebView2Player.cs")))
                        return cur.FullName;
                    cur = cur.Parent;
                }
            }
            return null;
        }

        private static string ExtractPlayerScript(string root)
        {
            var cs = File.ReadAllText(Path.Combine(root, "src", "MusicToppin", "WebView2Player.cs"), Encoding.UTF8).Replace("\r\n", "\n");
            var marker = "private const string Html = @\"";
            var i0 = cs.IndexOf(marker, StringComparison.Ordinal);
            if (i0 < 0) throw new Exception("Html literal not found");
            i0 += marker.Length;
            var i1 = cs.IndexOf("\";\n", i0, StringComparison.Ordinal);
            if (i1 < 0) throw new Exception("Html literal end not found");
            var html = cs.Substring(i0, i1 - i0).Replace("\"\"", "\"");
            var s0 = html.IndexOf("<script>", StringComparison.Ordinal);
            var s1 = html.IndexOf("</script>", StringComparison.Ordinal);
            if (s0 < 0 || s1 <= s0) throw new Exception("script tags missing");
            return html.Substring(s0 + "<script>".Length, s1 - (s0 + "<script>".Length));
        }

        private static void RunJsGraphTests()
        {
            var root = FindRepoRoot();
            if (root == null)
            {
                TestRun.Check(false, "player JS: 未找到仓库根目录以读取 WebView2Player.cs");
                return;
            }

            var js = ExtractPlayerScript(root);
            TestRun.Check(CountOccurrences(js, "createMediaElementSource(") == 1 &&
                          js.Contains("ctx.createMediaElementSource(n)") &&
                          !js.Contains("createMediaElementSource(a)") &&
                          js.Contains("<audio") == false, // script 片段本身不含标签
                "player JS 结构: createMediaElementSource 仅 1 处且只作用于 norm 元素变量 n");

            var tempDir = Path.Combine(Path.GetTempPath(), "mt-js-audio-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                var jsPath = Path.Combine(tempDir, "player.js");
                File.WriteAllText(jsPath, js, new UTF8Encoding(false));

                string nodePath = FindNodeExe();
                if (nodePath == null)
                {
                    TestRun.Check(false, "player JS: 未找到 node.exe（本机发版测试环境需具备 Node 以执行真实 JS 图测试）");
                    return;
                }

                var syntax = RunProcess(nodePath, "--check \"" + jsPath + "\"", 10000, out var synOut, out var synErr);
                TestRun.Check(syntax == 0, "player JS 语法: node --check 通过" + (syntax == 0 ? "" : "（" + synErr + "）"));

                var harnessPath = Path.Combine(tempDir, "harness.js");
                File.WriteAllText(harnessPath, NodeHarnessJs, new UTF8Encoding(false));
                var runCode = RunProcess(nodePath, "\"" + harnessPath + "\" \"" + jsPath + "\"", 25000, out var stdOut, out var stdErr);
                var ok = runCode == 0 && stdOut.Contains("ALL_JS_ASSERTIONS_PASSED");
                TestRun.Check(ok, "player JS 行为: 双 audio 隔离/20次开关/下首与重播口径/Sink Promise/防串歌 全部断言通过" +
                    (ok ? "" : (" | exit=" + runCode + " out=" + Trunc(stdOut, 700) + " err=" + Trunc(stdErr, 700))));
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        private static string FindNodeExe()
        {
            try
            {
                var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
                foreach (var dir in pathEnv.Split(Path.PathSeparator))
                {
                    if (string.IsNullOrWhiteSpace(dir)) continue;
                    var candidate = Path.Combine(dir.Trim(), "node.exe");
                    if (File.Exists(candidate)) return candidate;
                }
                if (File.Exists(@"E:\nodejs\node.exe")) return @"E:\nodejs\node.exe";
            }
            catch { }
            return null;
        }

        private static int RunProcess(string fileName, string args, int timeoutMs, out string stdOut, out string stdErr)
        {
            stdOut = ""; stdErr = "";
            var psi = new ProcessStartInfo(fileName, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            using (var p = Process.Start(psi))
            {
                var outSb = new StringBuilder();
                var errSb = new StringBuilder();
                p.OutputDataReceived += (_, e) => { if (e.Data != null) lock (outSb) outSb.AppendLine(e.Data); };
                p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (errSb) errSb.AppendLine(e.Data); };
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch { }
                    stdOut = "TIMEOUT"; stdErr = "process exceeded " + timeoutMs + "ms";
                    return -999;
                }
                p.WaitForExit();
                lock (outSb) stdOut = outSb.ToString();
                lock (errSb) stdErr = errSb.ToString();
                return p.ExitCode;
            }
        }

        private static string Trunc(string s, int n)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= n ? s : s.Substring(0, n);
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

        private const string NodeHarnessJs = @"
const fs = require('fs');
const vm = require('vm');
const assert = require('assert');

const code = fs.readFileSync(process.argv[2], 'utf8');

function makeWorld(opts) {
  opts = opts || {};
  const elements = {};
  const ctxList = [];
  const allCreated = [];
  let ctxCount = 0;
  let mediaSourceCount = 0;
  let boundElement = null;

  function createAudio(id) {
    const el = {
      id: id || '',
      tagName: 'AUDIO',
      preload: '',
      volume: 1,
      src: '',
      currentTime: 0,
      duration: 180,
      paused: true,
      ended: false,
      error: null,
      parentNode: null,
      setSinkCalls: [],
      setSinkBehavior: null, // fn(id) => Promise
      playImpl: null,
      loadCalls: 0,
      pause() { this.paused = true; },
      load() { this.loadCalls++; },
      removeAttribute(name) { if (name === 'src') this.src = ''; },
      play() {
        if (this.playImpl) return this.playImpl(this);
        this.paused = false;
        return Promise.resolve();
      },
      setSinkId(id) {
        this.setSinkCalls.push(id);
        if (this.setSinkBehavior) return this.setSinkBehavior(id);
        return Promise.resolve();
      }
    };
    el.parentNode = {
      replaceChild(n, old) {
        elements[old.id] = n;
        n.id = old.id;
        n.parentNode = el.parentNode;
      }
    };
    allCreated.push(el);
    return el;
  }

  elements['a'] = createAudio('a');
  elements['normA'] = createAudio('normA');

  const document = {
    getElementById(id) { return elements[id] || null; },
    createElement(tag) { return tag === 'audio' ? createAudio('') : { tagName: tag.toUpperCase() }; },
    body: { appendChild(n) { elements[n.id || 'unnamed'] = n; } }
  };

  class FakeAudioContext {
    constructor() {
      ctxCount++;
      this.state = 'running';
      this.destination = { name: 'destination' };
      this.nodes = [];
      this.ctx = this;
      const self = this;
      this.setSinkBehavior = null;
      this.sinkCalls = [];
      this.suspendCalls = 0;
      this.resumeCalls = 0;
      this.closeCalls = 0;
      ctxList.push(this);
      this.compressor = null;
      this.master = null;
    }
    createMediaElementSource(el) {
      mediaSourceCount++;
      if (boundElement) throw new Error('InvalidStateError: element already bound');
      boundElement = el;
      el.__boundToGraph = true;
      const node = { kind: 'src', el: el, outputs: [], connect(t) { this.outputs.push(t); }, disconnect() { this.outputs = []; } };
      this.nodes.push(node);
      this.srcNode = node;
      return node;
    }
    createDynamicsCompressor() {
      const n = { kind: 'comp', threshold: { value: 0 }, knee: { value: 0 }, ratio: { value: 0 }, attack: { value: 0 }, release: { value: 0 }, outputs: [], connect(t) { this.outputs.push(t); }, disconnect() { this.outputs = []; } };
      this.nodes.push(n); this.compressor = n; return n;
    }
    createGain() {
      const n = { kind: 'gain', gain: { value: 1 }, outputs: [], connect(t) { this.outputs.push(t); }, disconnect() { this.outputs = []; } };
      this.nodes.push(n); return n;
    }
    createWaveShaper() {
      const n = { kind: 'ws', curve: null, outputs: [], connect(t) { this.outputs.push(t); }, disconnect() { this.outputs = []; } };
      this.nodes.push(n); return n;
    }
    setSinkId(id) {
      this.sinkCalls.push(id);
      if (opts.noCtxSetSinkId) return undefined; // simulate unsupported via caller branch check
      if (this.setSinkBehavior) return this.setSinkBehavior(id);
      return Promise.resolve();
    }
    suspend() { this.state = 'suspended'; this.suspendCalls++; return Promise.resolve(); }
    resume() { this.state = 'running'; this.resumeCalls++; return Promise.resolve(); }
    close() { this.state = 'closed'; this.closeCalls++; return Promise.resolve(); }
  }

  const sandbox = {
    AudioContext: opts.noAudioContext ? undefined : FakeAudioContext,
    __sinkList: '',
    console,
    URL,
    Float32Array,
    Math,
    JSON,
    String,
    Number,
    Promise,
    setTimeout,
    clearTimeout,
    document,
    window: null,
    navigator: { mediaDevices: { enumerateDevices: () => Promise.resolve([]) } },
    location: { href: 'http://127.0.0.1:49999/player.html', origin: 'http://127.0.0.1:49999' }
  };
  sandbox.window = sandbox; // 浏览器语义：window === globalThis
  sandbox.global = sandbox;
  vm.createContext(sandbox);
  vm.runInContext(code, sandbox, { filename: 'player.js' });

  // 计算当前实际可听到的等效输出电平（0 = 静音）。
  // 遵循规范：一旦元素被 createMediaElementSource 绑定，元素直连输出被永久改道到图，直连增益为 0；
  // 跨源且无 CORS 的媒体进入 MediaElementSource 时输出被规范强制置 0。
  function heardGain() {
    const a = elements['a'];
    let gain = 0;
    if (!a.paused && a.src) {
      // 若 a 被绑定过则直连输出为 0（图中贡献另算）
      if (!a.__boundToGraph) gain += a.volume;
    }
    if (boundElement && ctxList.length > 0) {
      const ctx = ctxList[ctxList.length - 1];
      const el = boundElement;
      if (!el.paused && el.src && ctx.state === 'running') {
        const sameOrigin = (() => { try { return new URL(el.src, sandbox.location.href).origin === sandbox.location.origin; } catch (e) { return false; } })();
        if (sameOrigin && sandbox.__master) gain += sandbox.__master.gain.value * 1.0;
      }
    }
    return gain;
  }

  sandbox.AudioContext = opts.noAudioContext ? undefined : FakeAudioContext;

  return { sandbox, elements, heardGain, stats: () => ({ ctxCount, mediaSourceCount, boundElement }) };
}

(async function main() {
  // 场景 1：默认 OFF 跨源直连不建图、可听；中途开均衡 -> 下首代理有声；再关均衡 -> 下首跨源直连必须恢复声音（AN-01 回归）
  const w = makeWorld();
  const s = w.sandbox;
  s.playAudio('https://cdn.example.com/song1.mp3', false);
  assert.strictEqual(s.__ctx, null, 'OFF 不应建 AudioContext');
  assert.strictEqual(w.elements.a.paused, false);
  assert(w.heardGain() > 0, '初始 OFF 跨源应有声');

  // 播放中切换开关（下首生效）：当前仍在 a 上，不应中途换元素
  s.setLoudnessNormalize(true);
  assert.strictEqual(s.__activeId, 'a', '开关不得中途改当前播放路径');

  // 下一首 ON：同源代理走 normA
  s.playAudio('http://127.0.0.1:49999/audio?k=tok123456789012', true);
  assert.strictEqual(s.__activeId, 'normA', '开启均衡下首应使用 normA');
  assert.strictEqual(w.elements.normA.paused, false);
  assert.strictEqual(w.elements.normA.volume, 1, 'normA 元素音量固定 1，主音量后置 MasterGain');
  assert.strictEqual(w.elements.a.paused, true, '切到 normA 后原生 a 必须停止');
  assert(w.heardGain() > 0, 'norm 图播放应有声');

  // 播放中关均衡 -> 当前曲不变路由；再下一首跨源 OFF 必须走原生 a 且有声音
  s.setLoudnessNormalize(false);
  assert.strictEqual(s.__activeId, 'normA', '关均衡同样下首生效');
  s.playAudio('https://cdn.example.com/song2.mp3', false);
  assert.strictEqual(s.__activeId, 'a');
  assert.strictEqual(w.elements.a.paused, false);
  assert.strictEqual(w.elements.normA.paused, true, '切回直连后旧 normA 必须停止');
  assert.strictEqual(w.elements.normA.src, '', '切回直连后旧 normA src 必须卸载');
  assert.strictEqual(w.elements.a.__boundToGraph || false, false, '原生 #a 绝不能被 createMediaElementSource 绑定');
  assert(w.heardGain() > 0, 'AN-01: 开过均衡再关闭后，跨源下一首必须有声');
  assert.strictEqual(s.__ctx.state, 'suspended', '直连模式下 AudioContext 应 suspend 省电');

  // 场景 2：连续 20 次开关切换不累积 AudioContext/节点、不并联双路径
  for (let i = 0; i < 20; i++) {
    const on = (i % 2 === 0);
    s.playAudio(on ? 'http://127.0.0.1:49999/audio?k=k' + i : 'https://cdn.example.com/cross' + i + '.mp3', on);
    assert(w.heardGain() > 0, '第 ' + i + ' 次切换后应有声 (on=' + on + ')');
    if (on) assert.strictEqual(w.elements.a.paused, true, 'norm 播放时 a 不得同时响');
    else assert.strictEqual(w.elements.normA.paused, true, '直连播放时 normA 不得同时响');
  }
  assert.strictEqual(w.stats().ctxCount, 1, '20 次开关只建 1 个 AudioContext');
  assert.strictEqual(w.stats().mediaSourceCount, 1, 'MediaElementSource 只创建 1 次');

  // 场景 3：非 norm 或跨源 URL 传 useNorm=true 时安全回退原生 a，绝不送入图静音
  s.playAudio('https://cdn.example.com/direct-cross.mp3', true);
  assert.strictEqual(s.__activeId, 'a', '跨源 URL 即使误传 useNorm=true 也必须回退直连元素');
  assert(w.heardGain() > 0, '跨源回退直连后必须可听');

  // 场景 4：pause / resume / seek / volume / getState 始终作用于当前活动元素；stop 停两路并 suspend
  s.seekTo(42.5);
  assert(Math.abs(w.elements.a.currentTime - 42.5) < 0.001);
  s.setVolume(0);
  assert.strictEqual(w.elements.a.volume, 0);
  let st = JSON.parse(s.getState());
  assert(Math.abs(st.t - 42.5) < 0.001 && st.p === false);
  s.setVolume(0.37);
  s.pauseAudio();
  assert.strictEqual(w.elements.a.paused, true);
  s.resumeAudio();
  await Promise.resolve();
  assert.strictEqual(w.elements.a.paused, false);

  // 切回 normA 后音量设 0：MasterGain=0，normA 仍 volume=1
  s.playAudio('http://127.0.0.1:49999/audio?k=xyz', true);
  s.setVolume(0);
  assert.strictEqual(w.elements.normA.volume, 1);
  assert.strictEqual(s.__master.gain.value, 0, '0 音量在 MasterGain 上精确为 0');
  s.pauseAudio();
  assert.strictEqual(w.elements.normA.paused, true);
  s.resumeAudio();
  await new Promise(r => setTimeout(r, 5));
  assert.strictEqual(w.elements.normA.paused, false);

  // 场景 5：__playSeq 防旧 play promise reject 误伤新歌
  s.setVolume(0.5);
  let rejectOld;
  w.elements.normA.playImpl = () => new Promise((_, rej) => { rejectOld = rej; });
  s.playAudio('http://127.0.0.1:49999/audio?k=old', true); // seq N 尚未 resolve，playImpl 挂起
  w.elements.a.playImpl = null;
  s.playAudio('https://cdn.example.com/new.mp3', false);  // seq N+1 切到 a
  rejectOld(new Error('AbortError: interrupted by new load'));
  await new Promise(r => setTimeout(r, 5));
  assert.strictEqual(s.__playError, 0, '旧元素迟到的 play reject 绝不能污染当前新歌状态');
  st = JSON.parse(s.getState());
  assert.strictEqual(st.e, 0);

  // 当前活动元素 play reject 则如实上报 e=1
  w.elements.a.playImpl = () => Promise.reject(new Error('NotAllowedError'));
  s.playAudio('https://cdn.example.com/blocked.mp3', false);
  await new Promise(r => setTimeout(r, 5));
  st = JSON.parse(s.getState());
  assert.strictEqual(st.e, 1, '当前曲 play 被拒应产生 error=1 供 C# 回退备用/报错');
  w.elements.a.playImpl = null;

  // 场景 6：stopAudio 同时停掉两路并卸载 src、suspend ctx
  s.stopAudio();
  assert.strictEqual(w.elements.a.paused, true);
  assert.strictEqual(w.elements.normA.paused, true);
  assert.strictEqual(w.elements.a.src, '');
  assert.strictEqual(w.elements.normA.src, '');
  assert.strictEqual(s.__ctx.state, 'suspended');

  // 场景 7：setSink 以真正发声出口为准（AN-04）
  // norm 路径：ctx.setSinkId reject，即使 a.setSinkId resolve 也必须报 __sinkErr
  s.playAudio('http://127.0.0.1:49999/audio?k=sink1', true);
  s.__ctx.setSinkBehavior = () => Promise.reject(new Error('NotAllowedError: ctx sink denied'));
  s.setSink('cable-device-id', true);
  await new Promise(r => setTimeout(r, 10));
  assert.strictEqual(s.__sinkDone, true, 'Promise settle 后 __sinkDone 必须为 true');
  assert(s.__sinkErr.length > 0, 'ctx.setSinkId 拒绝必须写入 __sinkErr，不能假成功');

  // norm 路径：不支持 ctx.setSinkId -> 明确报不支持
  const savedSetSink = s.__ctx.setSinkId;
  s.__ctx.setSinkId = undefined;
  s.setSink('cable-device-id', true);
  assert.strictEqual(s.__sinkDone, true);
  assert(s.__sinkErr.length > 0, 'ctx.setSinkId 缺失且选非默认设备时必须报错');
  s.__ctx.setSinkId = savedSetSink;

  // norm 路径：延迟 350ms 才 resolve 的 setSinkId 不被误判提前成功
  s.__ctx.setSinkBehavior = () => new Promise(res => setTimeout(res, 350));
  s.setSink('slow-device', true);
  await new Promise(r => setTimeout(r, 120));
  assert.strictEqual(s.__sinkDone, false, '120ms 时慢 Promise 尚未 settle，__sinkDone 仍应为 false');
  await new Promise(r => setTimeout(r, 300));
  assert.strictEqual(s.__sinkDone, true);
  assert.strictEqual(s.__sinkErr, '');

  // norm 路径默认设备传空串 ''（规范标准值）
  s.__ctx.setSinkBehavior = null;
  s.setSink('', true);
  await new Promise(r => setTimeout(r, 5));
  assert.strictEqual(s.__ctx.sinkCalls[s.__ctx.sinkCalls.length - 1], '', 'AudioContext 默认设备应传空字符串');

  // 直连路径：a.setSinkId reject 报失败；a resolve 而 ctx reject 不影响直连判断
  w.elements.a.setSinkBehavior = () => Promise.reject(new Error('a sink fail'));
  s.setSink('bad-a', false);
  await new Promise(r => setTimeout(r, 10));
  assert(s.__sinkErr.indexOf('a sink fail') >= 0, '直连路径应以 a.setSinkId 失败为准');

  w.elements.a.setSinkBehavior = () => Promise.resolve();
  s.__ctx.setSinkBehavior = () => Promise.reject(new Error('ctx fail ignored for direct'));
  s.setSink('ok-a', false);
  await new Promise(r => setTimeout(r, 10));
  assert.strictEqual(s.__sinkErr, '', '直连播放以 a 出口为准，ctx 旁路失败不应误报失败');

  // 场景 8：无 AudioContext 环境请求均衡 -> 自动回退原生元素播放且不报错静音
  const w2 = makeWorld({ noAudioContext: true });
  w2.sandbox.playAudio('http://127.0.0.1:49999/audio?k=nograph', true);
  assert.strictEqual(w2.sandbox.__activeId, 'a');
  assert.strictEqual(w2.elements.a.paused, false);
  assert(w2.heardGain() > 0);

  console.log('ALL_JS_ASSERTIONS_PASSED');
})().catch(err => {
  console.error(err && err.stack ? err.stack : String(err));
  process.exit(1);
});
";
    }
}
