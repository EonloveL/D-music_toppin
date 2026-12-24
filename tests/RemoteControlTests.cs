using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace MusicToppin.Tests
{
    /// <summary>T-116 局域网手机遥控服务端、鉴权安全、限流、并发、离线二维码与叠加层回归测试。</summary>
    internal static class RemoteControlTests
    {
        private static string SendRaw(int port, string rawRequest, out int statusCode, out Dictionary<string, string> respHeaders)
        {
            statusCode = 0;
            respHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            using (var client = new TcpClient())
            {
                client.Connect("127.0.0.1", port);
                client.ReceiveTimeout = 5000;
                client.SendTimeout = 5000;
                using (var stream = client.GetStream())
                {
                    var reqBytes = Encoding.UTF8.GetBytes(rawRequest);
                    try
                    {
                        stream.Write(reqBytes, 0, reqBytes.Length);
                        stream.Flush();
                    }
                    catch (IOException)
                    {
                        // 服务端对超大请求体/头可能提前返回 413/431 并关连接
                    }

                    using (var ms = new MemoryStream())
                    {
                        var buf = new byte[4096];
                        int n;
                        try
                        {
                            while ((n = stream.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                        }
                        catch (IOException) { }
                        var full = Encoding.UTF8.GetString(ms.ToArray());
                        var idx = full.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                        var head = idx >= 0 ? full.Substring(0, idx) : full;
                        var body = idx >= 0 ? full.Substring(idx + 4) : "";
                        var lines = head.Split(new[] { "\r\n" }, StringSplitOptions.None);
                        if (lines.Length > 0)
                        {
                            var parts = lines[0].Split(' ');
                            if (parts.Length >= 2) int.TryParse(parts[1], out statusCode);
                        }
                        for (var i = 1; i < lines.Length; i++)
                        {
                            var c = lines[i].IndexOf(':');
                            if (c > 0) respHeaders[lines[i].Substring(0, c).Trim()] = lines[i].Substring(c + 1).Trim();
                        }
                        return body;
                    }
                }
            }
        }

        private static string BuildGet(int port, string path, string host = null, string token = null)
        {
            var sb = new StringBuilder();
            sb.Append("GET ").Append(path).Append(" HTTP/1.1\r\n");
            if (host != null) sb.Append("Host: ").Append(host).Append("\r\n");
            if (token != null) sb.Append(RemoteControlServer.TokenHeaderName).Append(": ").Append(token).Append("\r\n");
            sb.Append("Connection: close\r\n\r\n");
            return sb.ToString();
        }

        private static string BuildPost(int port, string path, string jsonBody, string host = null, string origin = null, string token = null, string contentType = "application/json")
        {
            var bodyBytes = Encoding.UTF8.GetBytes(jsonBody ?? "");
            var sb = new StringBuilder();
            sb.Append("POST ").Append(path).Append(" HTTP/1.1\r\n");
            if (host != null) sb.Append("Host: ").Append(host).Append("\r\n");
            if (origin != null) sb.Append("Origin: ").Append(origin).Append("\r\n");
            if (token != null) sb.Append(RemoteControlServer.TokenHeaderName).Append(": ").Append(token).Append("\r\n");
            if (contentType != null) sb.Append("Content-Type: ").Append(contentType).Append("\r\n");
            sb.Append("Content-Length: ").Append(bodyBytes.Length).Append("\r\n");
            sb.Append("Connection: close\r\n\r\n");
            return sb.ToString() + (jsonBody ?? "");
        }

        public static void Run()
        {
            TestRun.Section("T-116 手机局域网遥控 · 安全与核心逻辑");

            // 1) Token 安全
            var t1 = RemoteTokens.Generate();
            var t2 = RemoteTokens.Generate();
            TestRun.Check(t1.Length >= 32 && t2.Length >= 32 && t1 != t2, "token: CSPRNG 192-bit 长度>=32且两条不同");
            TestRun.Check(RemoteTokens.IsValidFormat(t1) && RemoteTokens.IsValidFormat(t2), "token: URL 安全 base64url 字符");
            TestRun.Check(RemoteTokens.FixedTimeEquals(t1, t1) && !RemoteTokens.FixedTimeEquals(t1, t2), "token: 恒定时间比较");

            // 2) RFC1918 私有 IPv4 校验
            TestRun.Check(RemoteNetworkHelper.IsPrivateIpv4("192.168.1.10"), "ip: 192.168/16 允许");
            TestRun.Check(RemoteNetworkHelper.IsPrivateIpv4("10.0.0.8"), "ip: 10/8 允许");
            TestRun.Check(RemoteNetworkHelper.IsPrivateIpv4("172.16.0.1") && RemoteNetworkHelper.IsPrivateIpv4("172.31.255.254"), "ip: 172.16-31/12 允许");
            TestRun.Check(!RemoteNetworkHelper.IsPrivateIpv4("172.15.0.1") && !RemoteNetworkHelper.IsPrivateIpv4("172.32.0.1"), "ip: 172.15/32 拒绝");
            TestRun.Check(!RemoteNetworkHelper.IsPrivateIpv4("127.0.0.1") && !RemoteNetworkHelper.IsPrivateIpv4("0.0.0.0") &&
                          !RemoteNetworkHelper.IsPrivateIpv4("8.8.8.8") && !RemoteNetworkHelper.IsPrivateIpv4("169.254.1.1"), "ip: 回环/全接口/公网/link-local 拒绝");

            // 3) 暂停能力判定
            TestRun.Check(RemoteStateSnapshot.CanPausePlayback(true, false, true), "pause: 应用内音频可暂停");
            TestRun.Check(!RemoteStateSnapshot.CanPausePlayback(true, true, true), "pause: B站视频不可暂停");
            TestRun.Check(!RemoteStateSnapshot.CanPausePlayback(false, false, true), "pause: 外部播放器不可暂停");
            TestRun.Check(!RemoteStateSnapshot.CanPausePlayback(true, false, false), "pause: 无播放会话不可暂停");

            // 4) 输入校验
            string cleaned, err;
            RemoteActionInput inp;
            TestRun.Check(RemoteValidation.ValidateSongQuery("晴天", out cleaned, out err) && cleaned == "晴天", "val: 合法歌名");
            TestRun.Check(!RemoteValidation.ValidateSongQuery("   ", out cleaned, out err), "val: 空歌名拒绝");
            TestRun.Check(!RemoteValidation.ValidateSongQuery(new string('a', 101), out cleaned, out err), "val: 超100字拒绝");
            TestRun.Check(!RemoteValidation.ValidateSongQuery("晴天\n切歌", out cleaned, out err), "val: 含换行/控制字符拒绝");
            TestRun.Check(!RemoteValidation.ParseActionBody("/api/action/volume", "{\"value\":101}", out inp, out err), "val: 音量越界拒绝");
            TestRun.Check(!RemoteValidation.ParseActionBody("/api/action/volume", "{\"value\":50.5}", out inp, out err), "val: 音量非整数拒绝");
            TestRun.Check(RemoteValidation.ParseActionBody("/api/action/volume", "{\"value\":0}", out inp, out err) && inp.Volume == 0, "val: 音量 0 合法");
            TestRun.Check(!RemoteValidation.ParseActionBody("/api/action/style", "{\"value\":5}", out inp, out err), "val: 样式越界拒绝");
            TestRun.Check(!RemoteValidation.ParseActionBody("/api/action/request", new string('[', 20) + new string(']', 20), out inp, out err), "val: 深层嵌套 JSON 拒绝防爆栈");

            // 5) 限流器单元测试
            var rl = new RemoteRateLimiter();
            var t0 = new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
            var readOk = 0;
            for (var i = 0; i < 12; i++) if (rl.TryAllowRead("192.168.1.5", t0.AddMilliseconds(i * 10))) readOk++;
            TestRun.Check(readOk == 10 && rl.TryAllowRead("192.168.1.5", t0.AddSeconds(2)), "rate: 读 10/1s 超限后次秒恢复");
            var writeOk = 0;
            for (var i = 0; i < 12; i++) if (rl.TryAllowWrite("host", "192.168.1.5", t0.AddMilliseconds(i * 10))) writeOk++;
            TestRun.Check(writeOk == 10 && rl.TryAllowWrite("host", "192.168.1.5", t0.AddSeconds(6)), "rate: 写 10/5s 超限后窗口过恢复");
            var locked = false;
            for (var i = 0; i < 5; i++) locked = rl.RecordAuthFailure("192.168.1.9", t0.AddSeconds(i));
            int retrySec;
            TestRun.Check(locked && rl.IsLockedOut("192.168.1.9", t0.AddSeconds(10), out retrySec) && retrySec > 0, "rate: 5 次鉴权失败锁定 60s");
            TestRun.Check(!rl.IsLockedOut("192.168.1.9", t0.AddSeconds(70), out retrySec), "rate: 60s 后解除锁定");

            // 6) 状态 JSON 白名单与无外链 H5
            var snap = new RemoteStateSnapshot
            {
                HasTrack = true, Title = "<script>alert(1)</script>", Artist = "A", Platform = "QQ音乐",
                OwnPlayback = true, Playing = true, CanPause = true, CanReplay = true,
                Queue = new List<RemoteQueueEntry> { new RemoteQueueEntry { Id = "id1", Index = 1, Name = "歌1", Requester = "<img src=x onerror=alert(1)>" } },
                RecentDanmaku = new List<string> { "<b>hi</b>" }
            };
            var adminJson = snap.ToJson(RemoteRole.Admin);
            var adminParsed = Json.Parse(adminJson);
            TestRun.Check(adminParsed["role"].AsString == "admin" && !adminParsed["caps"]["playback"].AsBool &&
                          !adminParsed["now"]["canPause"].AsBool && !adminParsed["caps"]["queueClear"].AsBool,
                "snapshot: 房管角色主机专属能力全 false");
            TestRun.Check(!adminJson.Contains("cookie") && !adminJson.Contains("AudioUrl") && !adminJson.Contains("C:\\"),
                "snapshot: 白名单不含敏感字段");

            var html = RemoteControlServer.PageHtml;
            TestRun.Check(!html.Contains("http://") && !html.Contains("https://") && !html.Contains("innerHTML") && !html.Contains("localStorage"),
                "H5: 零外链、零 innerHTML、零 localStorage");
            TestRun.Check(html.Contains("sessionStorage") && html.Contains("X-MT-Token") && html.Contains("textContent"),
                "H5: fragment→sessionStorage + X-MT-Token + textContent");

            // 7) 离线二维码生成校验
            var qrHost = QrCode.Encode("http://192.168.1.23:4830/#t=" + t1);
            var qrAdmin = QrCode.Encode("http://192.168.1.23:4830/#t=" + t2);
            var qSize = qrHost.GetLength(0);
            TestRun.Check(qSize >= 21 && qrHost.GetLength(1) == qSize && qrHost[0, 0] && qrHost[6, 6] && !qrHost[1, 1],
                "QR: 定位图案与方形矩阵合法 (" + qSize + "x" + qSize + ")");
            var qrDiff = false;
            for (var y = 0; y < qSize && !qrDiff; y++)
                for (var x = 0; x < qSize && !qrDiff; x++)
                    if (qrHost[y, x] != qrAdmin[y, x]) qrDiff = true;
            TestRun.Check(qrDiff, "QR: 主机与房管链接二维码内容不同");

            // 8) 真实 TCP/HTTP 回环全链路测试
            TestRun.Section("T-116 真实 HTTP 安全与并发测试");
            var queueItems = new List<RemoteQueueEntry>
            {
                new RemoteQueueEntry { Id = "q1", Index = 1, Name = "晴天", Requester = "观众A" },
                new RemoteQueueEntry { Id = "q2", Index = 2, Name = "七里香", Requester = "观众B" }
            };
            var actionCount = 0;
            using (var srv = new RemoteControlServer(
                () => new RemoteStateSnapshot { HasTrack = true, Title = "当前", CanPause = true, CanReplay = true, Queue = new List<RemoteQueueEntry>(queueItems) },
                (role, input) =>
                {
                    actionCount++;
                    if (input.Route == "/api/action/queue/remove")
                    {
                        var found = queueItems.FindIndex(x => x.Id == input.ItemId);
                        if (found < 0) return RemoteActionResult.Fail(409, "队列已变化，已刷新");
                        queueItems.RemoveAt(found);
                        return RemoteActionResult.Success("已移除");
                    }
                    if (input.Route == "/api/action/queue/clear")
                    {
                        queueItems.Clear();
                        return RemoteActionResult.Success("已清空");
                    }
                    if (input.Route == "/api/action/request")
                    {
                        queueItems.Add(new RemoteQueueEntry { Id = "qNew", Index = queueItems.Count + 1, Name = input.Query, Requester = role == RemoteRole.Host ? "手机遥控" : "房管遥控" });
                        return RemoteActionResult.Success("已加入队列");
                    }
                    return RemoteActionResult.Success("OK");
                }))
            {
                string startErr;
                TestRun.Check(!srv.Start("8.8.8.8", out startErr) && !srv.Start("127.0.0.1", out startErr),
                    "server: 生产 Start 拒绝公网与回环地址");

                TestRun.Check(srv.StartForLoopbackTest(0, 0, out startErr), "server: 回环测试端口启动成功");
                var port = srv.Port;
                var host = "127.0.0.1:" + port;
                var origin = "http://" + host;
                var hostTok = srv.GetHostToken();
                var adminTok = srv.GetAdminToken();

                int code;
                Dictionary<string, string> rh;

                // GET / 安全响应头
                var pageBody = SendRaw(port, BuildGet(port, "/", host: host), out code, out rh);
                TestRun.Check(code == 200 && pageBody.Contains("Music Toppin") &&
                              rh.ContainsKey("Content-Security-Policy") &&
                              rh.ContainsKey("Referrer-Policy") &&
                              !rh.ContainsKey("Access-Control-Allow-Origin") &&
                              !rh.ContainsKey("Set-Cookie"),
                    "http: GET / 返回 200 与完整安全头且无 CORS/Cookie");

                // Host 校验
                SendRaw(port, BuildGet(port, "/api/state", host: "evil.com", token: hostTok), out code, out rh);
                TestRun.Check(code == 403, "http: 伪造 Host -> 403");
                SendRaw(port, BuildGet(port, "/api/state", host: "localhost:" + port, token: hostTok), out code, out rh);
                TestRun.Check(code == 403, "http: localhost Host -> 403");
                SendRaw(port, "GET /api/state HTTP/1.0\r\n" + RemoteControlServer.TokenHeaderName + ": " + hostTok + "\r\n\r\n", out code, out rh);
                TestRun.Check(code == 403, "http: 无 Host (HTTP/1.0) -> 403");

                // Query/Cookie 带 token 不被接受
                SendRaw(port, BuildGet(port, "/api/state?t=" + hostTok, host: host), out code, out rh);
                TestRun.Check(code == 401, "http: 查询串 token 不被接受 -> 401");
                SendRaw(port, "GET /api/state HTTP/1.1\r\nHost: " + host + "\r\nCookie: t=" + hostTok + "\r\nConnection: close\r\n\r\n", out code, out rh);
                TestRun.Check(code == 401, "http: Cookie token 不被接受 -> 401");

                // 方法与 OPTIONS
                SendRaw(port, "OPTIONS /api/action/playback/next HTTP/1.1\r\nHost: " + host + "\r\nConnection: close\r\n\r\n", out code, out rh);
                TestRun.Check(code == 405 && !rh.ContainsKey("Access-Control-Allow-Origin"), "http: OPTIONS -> 405 且无 CORS 头");
                SendRaw(port, BuildGet(port, "/api/action/playback/next", host: host, token: hostTok), out code, out rh);
                TestRun.Check(code == 405, "http: 写操作 GET -> 405");

                // 未知路由 & 房管越权
                SendRaw(port, BuildGet(port, "/nope", host: host, token: hostTok), out code, out rh);
                TestRun.Check(code == 404, "http: 未知路径 -> 404");

                var prevActions = actionCount;
                SendRaw(port, BuildPost(port, "/api/action/playback/next", "{}", host, origin, adminTok), out code, out rh);
                TestRun.Check(code == 403 && actionCount == prevActions, "http: 房管调下一首 -> 403 且零副作用");
                SendRaw(port, BuildPost(port, "/api/action/queue/clear", "{}", host, origin, adminTok), out code, out rh);
                TestRun.Check(code == 403 && actionCount == prevActions, "http: 房管清空队列 -> 403 且零副作用");

                // Origin / Content-Type / 413 / 431
                SendRaw(port, BuildPost(port, "/api/action/request", "{\"query\":\"晴天\"}", host, "http://evil.com", hostTok), out code, out rh);
                TestRun.Check(code == 403, "http: 跨源 Origin -> 403");
                SendRaw(port, BuildPost(port, "/api/action/request", "{\"query\":\"晴天\"}", host, null, hostTok), out code, out rh);
                TestRun.Check(code == 403, "http: 缺失 Origin -> 403");
                SendRaw(port, BuildPost(port, "/api/action/request", "{\"query\":\"晴天\"}", host, origin, hostTok, "text/plain"), out code, out rh);
                TestRun.Check(code == 415, "http: 错误 Content-Type -> 415");
                var bigBody = "{\"query\":\"" + new string('x', 17000) + "\"}";
                SendRaw(port, BuildPost(port, "/api/action/request", bigBody, host, origin, hostTok), out code, out rh);
                TestRun.Check(code == 413, "http: >16KB body -> 413");
                var bigHead = "GET / HTTP/1.1\r\nHost: " + host + "\r\nX-Pad: " + new string('a', 9000) + "\r\n\r\n";
                SendRaw(port, bigHead, out code, out rh);
                TestRun.Check(code == 431, "http: >8KB header -> 431");

                // 重置限流后验证正常链路与竞态
                srv.RateLimiter.Clear();
                var stJson = SendRaw(port, BuildGet(port, "/api/state", host: host, token: hostTok), out code, out rh);
                TestRun.Check(code == 200 && stJson.Contains("\"role\":\"host\""), "http: GET /api/state 主机 200");

                SendRaw(port, BuildPost(port, "/api/action/request", "{\"query\":\"夜曲\"}", host, origin, adminTok), out code, out rh);
                TestRun.Check(code == 200 && queueItems.Exists(x => x.Name == "夜曲" && x.Requester == "房管遥控"), "http: 房管代点歌成功且标记房管遥控");

                SendRaw(port, BuildPost(port, "/api/action/queue/remove", "{\"id\":\"q1\"}", host, origin, hostTok), out code, out rh);
                TestRun.Check(code == 200, "http: 移除 q1 成功");
                SendRaw(port, BuildPost(port, "/api/action/queue/remove", "{\"id\":\"q1\"}", host, origin, hostTok), out code, out rh);
                TestRun.Check(code == 409 && queueItems.Exists(x => x.Id == "q2"), "http: 重复移除旧 id 返回 409 且未误删 q2");

                // 旋转 token 后旧 token 立即失效
                srv.RotateTokens();
                srv.RateLimiter.Clear();
                SendRaw(port, BuildGet(port, "/api/state", host: host, token: hostTok), out code, out rh);
                TestRun.Check(code == 401, "http: RotateTokens 后旧 token 立即 401");

                // 连续 5 次无效 token 触发 429 锁定
                srv.RateLimiter.Clear();
                for (var i = 0; i < 5; i++)
                    SendRaw(port, BuildGet(port, "/api/state", host: host, token: "badtoken_badtoken_badtoken_1234"), out code, out rh);
                SendRaw(port, BuildGet(port, "/api/state", host: host, token: srv.GetHostToken()), out code, out rh);
                TestRun.Check(code == 429 && rh.ContainsKey("Retry-After"), "http: 5次无效 token 后正确 token 也锁定 429");

                // Stop 耗时 <= 1.5s
                var sw = Stopwatch.StartNew();
                srv.Stop();
                sw.Stop();
                TestRun.Check(!srv.IsRunning && sw.ElapsedMilliseconds <= 1500, "server: Stop 在 1.5s 内完成 (" + sw.ElapsedMilliseconds + "ms)");

                // 连续启停 15 次不报错
                var cyclesOk = true;
                for (var i = 0; i < 15; i++)
                {
                    if (!srv.StartForLoopbackTest(0, 0, out startErr)) { cyclesOk = false; break; }
                    srv.Stop();
                }
                TestRun.Check(cyclesOk, "server: 连续启停 15 次稳定无异常");
            }

            // 9) OverlayServer 本机回环与 Host 校验回归
            using (var ov = new OverlayServer(() => new OverlayState()))
            {
                TestRun.Check(ov.Start(0), "overlay regression: Loopback 启动成功");
                int ovCode;
                Dictionary<string, string> ovRh;
                SendRaw(ov.Port, BuildGet(ov.Port, "/state", host: "evil.com"), out ovCode, out ovRh);
                TestRun.Check(ovCode == 403, "overlay regression: 非本机 Host 仍返回 403");
                TestRun.Check(RemoteControlServer.DefaultPortStart > 4820, "port isolation: 遥控端口避开叠加层(4681-4750)与本地音频(4760-4820)");
            }
        }
    }
}
