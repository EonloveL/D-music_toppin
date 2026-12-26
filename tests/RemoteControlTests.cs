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
            TestRun.Check(!RemoteValidation.ParseActionBody("/api/action/style", "{\"value\":13}", out inp, out err), "val: 样式越界拒绝");
            TestRun.Check(!RemoteValidation.ParseActionBody("/api/action/request", new string('[', 20) + new string(']', 20), out inp, out err), "val: 深层嵌套 JSON 拒绝防爆栈");
            TestRun.Check(RemoteValidation.IsForbiddenRequestQuery("切歌") &&
                          RemoteValidation.IsForbiddenRequestQuery("切歌 2") &&
                          RemoteValidation.IsForbiddenRequestQuery("撤回 1") &&
                          RemoteValidation.IsForbiddenRequestQuery("sp 晴天") &&
                          !RemoteValidation.IsForbiddenRequestQuery("点歌 晴天") &&
                          !RemoteValidation.IsForbiddenRequestQuery("晴天"),
                "val: 手机代点拒绝切歌/撤回/Spotify 指令，普通歌名正常");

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
            TestRun.Check(qrHost[qSize - 8, 8] && qrAdmin[qSize - 8, 8], "QR: 暗模块 (size-8,8) 保持为暗");

            var fmtTable = new[] { 0x5412, 0x5125, 0x5E7C, 0x5B4B, 0x45F9, 0x40CE, 0x4F97, 0x4AA0 };
            Func<bool[,], int> readFmt1 = m =>
            {
                var bits = 0;
                for (var bit = 0; bit <= 5; bit++) if (m[bit, 8]) bits |= 1 << bit;
                if (m[7, 8]) bits |= 1 << 6;
                if (m[8, 8]) bits |= 1 << 7;
                if (m[8, 7]) bits |= 1 << 8;
                for (var bit = 9; bit < 15; bit++) if (m[8, 14 - bit]) bits |= 1 << bit;
                return bits;
            };
            Func<bool[,], int> readFmt2 = m =>
            {
                var bits = 0;
                for (var bit = 0; bit < 8; bit++) if (m[8, m.GetLength(0) - 1 - bit]) bits |= 1 << bit;
                for (var bit = 8; bit < 15; bit++) if (m[m.GetLength(0) - 15 + bit, 8]) bits |= 1 << bit;
                return bits;
            };
            var f1 = readFmt1(qrHost);
            var f2 = readFmt2(qrHost);
            TestRun.Check(f1 == f2 && Array.IndexOf(fmtTable, f1) >= 0,
                "QR: 两份格式信息位置正确且为合法 Version 4-M 格式码 (" + f1.ToString("X4") + ")");
            var fAdmin = readFmt1(qrAdmin);
            TestRun.Check(fAdmin == readFmt2(qrAdmin) && Array.IndexOf(fmtTable, fAdmin) >= 0,
                "QR: 受限链接格式信息同样合法");

            var helloRows = new[]
            {
                "111111100110001111111",
                "100000100110001000001",
                "101110100100101011101",
                "101110100011001011101",
                "101110100110101011101",
                "100000101001101000001",
                "111111101010101111111",
                "000000000001100000000",
                "100101101100010100000",
                "001011000010001000011",
                "000110111100110001101",
                "111011001001000001011",
                "011010110010101010000",
                "000000001101000110101",
                "111111100010010101110",
                "100000101011110110000",
                "101110100001001110001",
                "101110101101000101111",
                "101110100110100010101",
                "100000100110011000000",
                "111111101111100101010"
            };
            var hello = QrCode.Encode("hello");
            var helloMatch = hello.GetLength(0) == helloRows.Length;
            if (helloMatch)
            {
                for (var y = 0; y < helloRows.Length && helloMatch; y++)
                    for (var x = 0; x < helloRows.Length; x++)
                        if (hello[y, x] != (helloRows[y][x] == '1')) { helloMatch = false; break; }
            }
            TestRun.Check(helloMatch, "QR: 参考矩阵 hello 与标准解码器可读结果逐模块一致");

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
                var adminForbidden = new[] { "/api/action/playback/next", "/api/action/playback/prev", "/api/action/playback/replay", "/api/action/playback/pause", "/api/action/playback/resume", "/api/action/volume", "/api/action/style", "/api/action/hud", "/api/action/playlist/mode", "/api/action/outro", "/api/action/outro/style", "/api/action/outro/curtain" };
                var adminAll403 = true;
                foreach (var route in adminForbidden)
                {
                    SendRaw(port, BuildPost(port, route, "{}", host, origin, adminTok), out code, out rh);
                    if (code != 403) { adminAll403 = false; break; }
                }
                TestRun.Check(adminAll403 && actionCount == prevActions, "http: 房管全部主机专属动作 -> 403 且零副作用");

                // Origin / Content-Type / 413 / 431
                SendRaw(port, BuildPost(port, "/api/action/request", "{\"query\":\"晴天\"}", host, "http://evil.com", hostTok), out code, out rh);
                TestRun.Check(code == 403, "http: 跨源 Origin -> 403");
                SendRaw(port, BuildPost(port, "/api/action/request", "{\"query\":\"晴天\"}", host, null, hostTok), out code, out rh);
                TestRun.Check(code == 403, "http: 缺失 Origin -> 403");
                SendRaw(port, BuildPost(port, "/api/action/request", "{\"query\":\"晴天\"}", host, origin, hostTok, "text/plain"), out code, out rh);
                TestRun.Check(code == 415, "http: 错误 Content-Type -> 415");
                SendRaw(port, BuildPost(port, "/api/action/request", "{\"query\":\"晴天\"}", host, origin, hostTok, "application/json; charset=gbk"), out code, out rh);
                TestRun.Check(code == 415, "http: charset=gbk -> 415");
                SendRaw(port, BuildPost(port, "/api/action/request", "{\"query\":\"晴天\"}", host, origin, hostTok, "application/json; foo=bar"), out code, out rh);
                TestRun.Check(code == 415, "http: 非法 Content-Type 参数 -> 415");
                var beforeGoodType = actionCount;
                SendRaw(port, BuildPost(port, "/api/action/volume", "{\"value\":50}", host, origin, hostTok, "application/json; charset=utf-8"), out code, out rh);
                TestRun.Check(code == 200 && actionCount == beforeGoodType + 1, "http: application/json; charset=utf-8 允许");
                var beforeBadJson = actionCount;
                SendRaw(port, BuildPost(port, "/api/action/volume", "{\"value\":50}junk", host, origin, hostTok), out code, out rh);
                TestRun.Check(code == 400 && actionCount == beforeBadJson, "http: JSON 尾部垃圾 -> 400 且零副作用");
                SendRaw(port, BuildPost(port, "/api/action/request", "{\"query\":\"晴天\"}", host, "null", hostTok), out code, out rh);
                TestRun.Check(code == 403, "http: Origin null -> 403");
                SendRaw(port, BuildPost(port, "/api/action/request", "{\"query\":\"晴天\"}", host, "https://" + host, hostTok), out code, out rh);
                TestRun.Check(code == 403, "http: Origin https -> 403");
                SendRaw(port, BuildPost(port, "/api/action/request", "{\"query\":\"晴天\"}", host, "http://127.0.0.1:" + (port + 1), hostTok), out code, out rh);
                TestRun.Check(code == 403, "http: Origin 端口不一致 -> 403");
                SendRaw(port, BuildGet(port, "/api/state", host: "127.0.0.1:" + (port + 1), token: hostTok), out code, out rh);
                TestRun.Check(code == 403, "http: Host 端口不一致 -> 403");
                SendRaw(port, BuildGet(port, "/api/state", host: host, token: hostTok) + "", out code, out rh);
                // 重复关键请求头
                var dupHostReq = "GET /api/state HTTP/1.1\r\nHost: " + host + "\r\nHost: " + host + "\r\n" + RemoteControlServer.TokenHeaderName + ": " + hostTok + "\r\nConnection: close\r\n\r\n";
                SendRaw(port, dupHostReq, out code, out rh);
                TestRun.Check(code == 400, "http: 重复 Host 头 -> 400");
                var dupClReq = "POST /api/action/request HTTP/1.1\r\nHost: " + host + "\r\nOrigin: " + origin + "\r\n" + RemoteControlServer.TokenHeaderName + ": " + hostTok + "\r\nContent-Type: application/json\r\nContent-Length: 2\r\nContent-Length: 2\r\nConnection: close\r\n\r\n{}";
                SendRaw(port, dupClReq, out code, out rh);
                TestRun.Check(code == 400, "http: 重复 Content-Length 头 -> 400");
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

                // HTTP 级限流：读 10/1s、写 10/5s（被限流写请求零副作用）
                srv.RateLimiter.Clear();
                var read429 = 0;
                Dictionary<string, string> readLastHeaders = null;
                for (var i = 0; i < 11; i++)
                {
                    SendRaw(port, BuildGet(port, "/api/state", host: host, token: hostTok), out code, out rh);
                    if (code == 429) { read429++; readLastHeaders = rh; }
                }
                TestRun.Check(read429 == 1 && readLastHeaders != null && readLastHeaders.ContainsKey("Retry-After"),
                    "http: 读限流第 11 次 -> 429 + Retry-After");
                srv.RateLimiter.Clear();
                var beforeWriteLimit = actionCount;
                var writeCodes = new List<int>();
                for (var i = 0; i < 11; i++)
                {
                    SendRaw(port, BuildPost(port, "/api/action/volume", "{\"value\":30}", host, origin, hostTok), out code, out rh);
                    writeCodes.Add(code);
                }
                TestRun.Check(writeCodes[10] == 429 && actionCount == beforeWriteLimit + 10,
                    "http: 写限流 10/5s 第 11 次 429 且不执行副作用");
                srv.RateLimiter.Clear();

                // 换链接竞态：旧 token 已鉴权但延迟发送请求体，期间 RotateTokens 后动作必须 401 且零副作用
                srv.RateLimiter.Clear();
                var beforeDelayed = actionCount;
                var delayedStatus = 0;
                using (var delayed = new TcpClient())
                {
                    delayed.Connect("127.0.0.1", port);
                    delayed.ReceiveTimeout = 5000;
                    delayed.SendTimeout = 5000;
                    using (var ds = delayed.GetStream())
                    {
                        var head = Encoding.ASCII.GetBytes("POST /api/action/queue/clear HTTP/1.1\r\nHost: " + host + "\r\nOrigin: " + origin +
                            "\r\n" + RemoteControlServer.TokenHeaderName + ": " + hostTok +
                            "\r\nContent-Type: application/json\r\nContent-Length: 2\r\nConnection: close\r\n\r\n");
                        ds.Write(head, 0, head.Length);
                        ds.Flush();
                        Thread.Sleep(300);
                        srv.RotateTokens();
                        var body = Encoding.ASCII.GetBytes("{}");
                        ds.Write(body, 0, body.Length);
                        ds.Flush();
                        using (var ms = new MemoryStream())
                        {
                            var buf = new byte[1024];
                            int n;
                            try { while ((n = ds.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n); } catch (IOException) { }
                            var txt = Encoding.UTF8.GetString(ms.ToArray());
                            var first = txt.Split(new[] { "\r\n" }, StringSplitOptions.None)[0].Split(' ');
                            if (first.Length >= 2) int.TryParse(first[1], out delayedStatus);
                        }
                    }
                }
                TestRun.Check(delayedStatus == 401 && actionCount == beforeDelayed,
                    "http: 鉴权后换 token 的延迟请求体动作 -> 401 且零副作用");

                // 旋转 token 后旧 token 立即失效
                srv.RateLimiter.Clear();
                SendRaw(port, BuildGet(port, "/api/state", host: host, token: hostTok), out code, out rh);
                TestRun.Check(code == 401, "http: RotateTokens 后旧 token 立即 401");

                // 连续 5 次无效 token 触发 429 锁定
                srv.RateLimiter.Clear();
                for (var i = 0; i < 5; i++)
                    SendRaw(port, BuildGet(port, "/api/state", host: host, token: "badtoken_badtoken_badtoken_1234"), out code, out rh);
                SendRaw(port, BuildGet(port, "/api/state", host: host, token: srv.GetHostToken()), out code, out rh);
                TestRun.Check(code == 429 && rh.ContainsKey("Retry-After"), "http: 5次无效 token 后正确 token 也锁定 429");

                // 慢连接：请求头/请求体阶段均有总时限（防 slowloris 长期占满 16 槽）
                srv.RateLimiter.Clear();
                var slowHeaderClosed = false;
                using (var slow = new TcpClient())
                {
                    slow.Connect("127.0.0.1", port);
                    using (var ns = slow.GetStream())
                    {
                        var partial = Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: " + host + "\r\nX-Slow: ");
                        ns.Write(partial, 0, partial.Length);
                        ns.Flush();
                        Thread.Sleep(3300);
                        slow.ReceiveTimeout = 1500;
                        var sbuf = new byte[64];
                        try { var rn = ns.Read(sbuf, 0, sbuf.Length); slowHeaderClosed = rn == 0; }
                        catch (IOException) { slowHeaderClosed = true; }
                        catch (SocketException) { slowHeaderClosed = true; }
                    }
                }
                TestRun.Check(slowHeaderClosed, "http: 慢头连接在总时限后被断开（防 slowloris）");
                srv.RateLimiter.Clear();
                var slowBodyTimedOut = false;
                using (var slowBody = new TcpClient())
                {
                    slowBody.Connect("127.0.0.1", port);
                    using (var ns = slowBody.GetStream())
                    {
                        var head = Encoding.ASCII.GetBytes("POST /api/action/volume HTTP/1.1\r\nHost: " + host + "\r\nOrigin: " + origin +
                            "\r\n" + RemoteControlServer.TokenHeaderName + ": " + srv.GetHostToken() +
                            "\r\nContent-Type: application/json\r\nContent-Length: 50\r\nConnection: close\r\n\r\n{");
                        ns.Write(head, 0, head.Length);
                        ns.Flush();
                        Thread.Sleep(3300);
                        slowBody.ReceiveTimeout = 1500;
                        var sbuf = new byte[512];
                        try
                        {
                            var rn = ns.Read(sbuf, 0, sbuf.Length);
                            var txt = Encoding.ASCII.GetString(sbuf, 0, Math.Max(0, rn));
                            slowBodyTimedOut = rn == 0 || txt.Contains("400 Bad Request");
                        }
                        catch (IOException) { slowBodyTimedOut = true; }
                        catch (SocketException) { slowBodyTimedOut = true; }
                    }
                }
                TestRun.Check(slowBodyTimedOut, "http: 慢体连接在总时限后被断开/400（防 slowloris）");
                srv.RateLimiter.Clear();
                SendRaw(port, BuildGet(port, "/api/state", host: host, token: srv.GetHostToken()), out code, out rh);
                TestRun.Check(code == 200, "http: 慢连接释放后服务恢复正常");

                // 重绑监听：成功后保留 token；失败（公网地址）不破坏旧监听
                var tokenBeforeRebind = srv.GetHostToken();
                var adminBeforeRebind = srv.GetAdminToken();
                var oldPort = srv.Port;
                var rebindOk = srv.StartForLoopbackTest(0, 0, out startErr) &&
                               srv.IsRunning && srv.Port != oldPort &&
                               srv.GetHostToken() == tokenBeforeRebind && srv.GetAdminToken() == adminBeforeRebind;
                TestRun.Check(rebindOk, "server: 成功重绑新端口保留主机/受限 token");
                TestRun.Check(!srv.Start("8.8.8.8", out startErr) && srv.IsRunning &&
                              srv.GetHostToken() == tokenBeforeRebind, "server: 重绑失败不破坏当前监听与 token");
                srv.RateLimiter.Clear();
                var newHost = "127.0.0.1:" + srv.Port;
                SendRaw(srv.Port, BuildGet(srv.Port, "/api/state", host: newHost, token: tokenBeforeRebind), out code, out rh);
                TestRun.Check(code == 200, "server: 重绑后新地址与旧 token 继续可用");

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

            // 8b) 状态超时（迟到的后台结果不得导致异常，后续请求仍正常）
            var slowCalls = new int[] { 0 };
            using (var slowSrv = new RemoteControlServer(
                () =>
                {
                    if (Interlocked.Increment(ref slowCalls[0]) == 1) Thread.Sleep(1200);
                    return new RemoteStateSnapshot { HasTrack = true, Title = "ok" };
                },
                (role, input) => RemoteActionResult.Success("OK")))
            {
                string slowErr;
                TestRun.Check(slowSrv.StartForLoopbackTest(0, 0, out slowErr), "timeout: 测试服务启动");
                var slowHost = "127.0.0.1:" + slowSrv.Port;
                int slowCode;
                Dictionary<string, string> slowRh;
                SendRaw(slowSrv.Port, BuildGet(slowSrv.Port, "/api/state", host: slowHost, token: slowSrv.GetHostToken()), out slowCode, out slowRh);
                TestRun.Check(slowCode == 503, "timeout: 状态超时返回 503");
                Thread.Sleep(1400);
                slowSrv.RateLimiter.Clear();
                SendRaw(slowSrv.Port, BuildGet(slowSrv.Port, "/api/state", host: slowHost, token: slowSrv.GetHostToken()), out slowCode, out slowRh);
                TestRun.Check(slowCode == 200, "timeout: 迟到结果被安全丢弃且服务继续可用");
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
