using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;

namespace MusicToppin.Tests
{
    /// <summary>T-120 画质档位与视频缓存/按需心跳回归测试（全部离线，不请求外网 MP4、不写真实缓存文件）。</summary>
    internal static class VideoCacheTests
    {
        private const BindingFlags PrivStatic = BindingFlags.NonPublic | BindingFlags.Static;

        private static void Check(bool ok, string name, string failDetail = "")
        {
            TestRun.Check(ok, ok || failDetail.Length == 0 ? name : (name + " [" + failDetail + "]"));
        }

        private static Dictionary<string, string> ParseQuery(string url)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            var q = url.IndexOf('?');
            if (q < 0) return map;
            foreach (var part in url.Substring(q + 1).Split('&'))
            {
                if (part.Length == 0) continue;
                var eq = part.IndexOf('=');
                if (eq <= 0) map[part] = "";
                else map[part.Substring(0, eq)] = Uri.UnescapeDataString(part.Substring(eq + 1));
            }
            return map;
        }

        private static string GetBvidParam(string url)
        {
            var m = ParseQuery(url);
            string v;
            return m.TryGetValue("bvid", out v) ? v : "";
        }

        private static System.Collections.IDictionary EntriesDict()
        {
            return (System.Collections.IDictionary)typeof(VideoCache).GetField("Entries", PrivStatic).GetValue(null);
        }

        private static readonly object SyncObj = typeof(VideoCache).GetField("Sync", PrivStatic).GetValue(null);

        private static void ClearTestEntries()
        {
            lock (SyncObj)
            {
                var list = new List<object>();
                foreach (System.Collections.DictionaryEntry kv in EntriesDict()) list.Add(kv.Value);
                foreach (var item in list)
                {
                    var e = (VideoCacheEntry)item;
                    e.Failed = true;
                    e.Superseded = true;
                }
                EntriesDict().Clear();
            }
            // 等待短暂派生的后台任务退出临界区
            Thread.Sleep(60);
        }

        private static string ViewJson()
        {
            // 注意 JsonNumber/JsonString 手写解析不跳冒号后空格，必须紧凑无空格
            return "{\"code\":0,\"data\":{\"cid\":123456,\"duration\":60,\"title\":\"离线测试歌\",\"name\":\"离线UP主\"}}";
        }

        private static string EmptyDurlJson()
        {
            // durl 为空数组 → ResolveVideoStream 返回 null → Fail，不发起任何 MP4 网络或文件写入
            return "{\"code\":0,\"data\":{\"durl\":[]}}";
        }

        private static bool WaitUntil(Func<bool> cond, int timeoutMs)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (cond()) return true;
                Thread.Sleep(20);
            }
            return cond();
        }

        public static void Run()
        {
            Console.WriteLine("== T-120 画质与视频缓存回归 ==");

            TestQualityAndUrlPure();
            TestCacheKeyAndBvidGuard();
            TestHeartbeatMonotonicAndTtl();
            TestVideoUpgradeRefererAndFallback();
            TestToctouInFlightViewAndQueue();
            TestPriorityAndFailReferenceSafety();
        }

        private static void TestQualityAndUrlPure()
        {
            TestRun.Check(Bilibili.ClampVideoQuality(16) == 16 &&
                          Bilibili.ClampVideoQuality(32) == 32 &&
                          Bilibili.ClampVideoQuality(64) == 64, "画质夹取：16/32/64 原样保留");

            var badInputs = new[] { 0, -1, 15, 17, 24, 33, 80, 120, 999, int.MinValue, int.MaxValue };
            bool allClamp = true;
            foreach (var v in badInputs) if (Bilibili.ClampVideoQuality(v) != 64) allClamp = false;
            TestRun.Check(allClamp, "画质夹取：11 个非法值（含负数/int 极值/相邻档）全部回落 64");

            var q16 = ParseQuery(Bilibili.BuildVideoPlayUrl("BV1xx411c7mD", 123456, 16));
            var q32 = ParseQuery(Bilibili.BuildVideoPlayUrl("BV1xx411c7mD", 123456, 32));
            var q64 = ParseQuery(Bilibili.BuildVideoPlayUrl("BV1xx411c7mD", 123456, 64));
            var qBad = ParseQuery(Bilibili.BuildVideoPlayUrl("BV1xx411c7mD", 123456, 999));

            Check(q16.Count == 7 && q16["bvid"] == "BV1xx411c7mD" && q16["cid"] == "123456" &&
                  q16["fnval"] == "1" && q16["fnver"] == "0" && q16["fourk"] == "0" &&
                  q16["platform"] == "html5" && q16["qn"] == "16" && !q16.ContainsKey("high_quality"),
                  "360P URL 精确参数表全对且不含 high_quality", string.Join(",", q16.Keys));
            Check(q32["qn"] == "32" && !q32.ContainsKey("high_quality"), "480P URL qn=32 且不含 high_quality");
            Check(q64["qn"] == "64" && q64["high_quality"] == "1" && q64.Count == 8, "720P URL qn=64 且 high_quality=1");
            Check(qBad["qn"] == "64" && qBad["high_quality"] == "1", "非法 qn=999 构造 URL 自动夹为 qn=64");

            var injUrl = Bilibili.BuildVideoPlayUrl("BV1xx411c7mD&x=evil", 1, 16);
            var injMap = ParseQuery(injUrl);
            Check(!injMap.ContainsKey("x") && injMap["bvid"] == "BV1xx411c7mD&x=evil",
                  "BuildVideoPlayUrl 对 bvid 做 URL 编码防参数注入");

            var prevQ = Bilibili.VideoQuality;
            var prevHook = Bilibili.TestGetOverride;
            try
            {
                // 显式 qn 重载不受全局变量中途变化影响
                Bilibili.VideoQuality = 64;
                var playUrls = new List<string>();
                Bilibili.TestGetOverride = u =>
                {
                    if (u.Contains("/playurl?")) { lock (playUrls) playUrls.Add(u); return EmptyDurlJson().Replace("\"durl\":[]", "\"durl\":[{\"url\":\"https://upos-sz-mirror.bilivideo.com/t.mp4\"}]"); }
                    return ViewJson();
                };
                var s16 = Bilibili.ResolveVideoStream("BV1xx411c7mD", 16);
                Check(s16 != null && ParseQuery(playUrls[0])["qn"] == "16" && s16.Title == "离线测试歌" && s16.Artist == "离线UP主",
                      "ResolveVideoStream(bvid,16) 离线解析使用 qn=16 并正确取标题/UP主", playUrls.Count > 0 ? playUrls[0] : "none");

                // 单参版本在 view 在途期间全局画质被改，本次方法也应保持入口快照 64
                playUrls.Clear();
                Bilibili.VideoQuality = 64;
                Bilibili.TestGetOverride = u =>
                {
                    if (u.Contains("/view?")) { var v = ViewJson(); Bilibili.VideoQuality = 16; return v; }
                    lock (playUrls) playUrls.Add(u);
                    return EmptyDurlJson();
                };
                Bilibili.ResolveVideoStream("BV1xx411c7mD");
                Check(playUrls.Count == 1 && ParseQuery(playUrls[0])["qn"] == "64",
                      "ResolveVideoStream 单参版在 view 在途切画质时仍保持入口快照 qn=64");
            }
            finally
            {
                Bilibili.TestGetOverride = prevHook;
                Bilibili.VideoQuality = prevQ;
            }
        }

        private static void TestCacheKeyAndBvidGuard()
        {
            var miKey = typeof(VideoCache).GetMethod("CacheKeyFor", PrivStatic);
            var miFile = typeof(VideoCache).GetMethod("FileNameFor", PrivStatic);

            var k16 = (string)miKey.Invoke(null, new object[] { "BV1xx411c7mD", 16 });
            var k32 = (string)miKey.Invoke(null, new object[] { "BV1xx411c7mD", 32 });
            var k64 = (string)miKey.Invoke(null, new object[] { "BV1xx411c7mD", 64 });
            Check(k16 != k32 && k32 != k64 && k16 != k64 && k16.EndsWith("_16") && k64.EndsWith("_64"),
                  "同 BV 在 16/32/64 下 CacheKey 各自独立且后缀正确");

            var f64A = (string)miFile.Invoke(null, new object[] { k64 });
            var f64B = (string)miFile.Invoke(null, new object[] { (string)miKey.Invoke(null, new object[] { "bv1xx411c7md", 64 }) });
            Check(!string.Equals(f64A, f64B, StringComparison.OrdinalIgnoreCase) &&
                  f64A.EndsWith(".mp4.part") && f64A.Length < 80,
                  "大小写不同 BV 的 hex 文件名在忽略大小写下也不碰撞且远离 MAX_PATH");

            var prevHook = Bilibili.TestGetOverride;
            int hookCalls = 0;
            Bilibili.TestGetOverride = _ => { Interlocked.Increment(ref hookCalls); return ViewJson(); };
            try
            {
                var r1 = VideoCache.Get("bad");
                var r2 = VideoCache.Get("BV1xx411c7mD&x=evil");
                var r3 = VideoCache.Get(new string('a', 100));
                var r4 = VideoCache.Get("BV1xx411c7mD&x=evil", true);
                Check(r1 == null && r2 == null && r3 == null && r4 == null && Volatile.Read(ref hookCalls) == 0,
                      "VideoCache.Get 拒绝非法 BV 字符串且不发起任何解析请求", "hookCalls=" + hookCalls);
            }
            finally
            {
                Bilibili.TestGetOverride = prevHook;
                ClearTestEntries();
            }

            // N-L1：流 URL 带显式会话 qn 时，即使切档改了全局画质，旧 <video> 的 Range/seek 请求仍读原画质缓存键
            var prevGlobalQ = Bilibili.VideoQuality;
            Bilibili.TestGetOverride = u => u.Contains("/playurl?") ? EmptyDurlJson() : ViewJson();
            try
            {
                Bilibili.VideoQuality = 64; // 用户已切回或切到别的画质
                var eSession = VideoCache.Get("BV1xx411c7mD", true, 16); // 旧小窗流 URL 带 qn=16
                bool okSession = eSession != null && eSession.Quality == 16 && eSession.CacheKey.EndsWith("_16") && eSession.Foreground;
                bool settled = eSession != null && WaitUntil(() => eSession.Failed, 3000);
                Check(okSession && settled, "显式会话 qn=16 的流请求在全局已改时不串画质（seek 锁定原文件）",
                      eSession == null ? "null" : ("Q=" + eSession.Quality + " key=" + eSession.CacheKey + " failed=" + eSession.Failed));
            }
            finally
            {
                Bilibili.TestGetOverride = prevHook;
                Bilibili.VideoQuality = prevGlobalQ;
                ClearTestEntries();
            }
        }

        private static void TestHeartbeatMonotonicAndTtl()
        {
            var server = new OverlayServer(() => new OverlayState());
            try
            {
                var t0 = new DateTime(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);
                server.MarkVideoClientSeen(t0);
                Check(server.HasActiveVideoClient(t0.AddSeconds(15)), "心跳 TTL：恰好 15.000s 按 <= 边界算活跃");
                Check(!server.HasActiveVideoClient(t0.AddSeconds(15).AddMilliseconds(1)), "心跳 TTL：15.001s 即过期");

                server.MarkVideoClientSeen(t0.AddSeconds(10));
                server.MarkVideoClientSeen(t0.AddSeconds(2)); // 乱序旧心跳
                Check(server.HasActiveVideoClient(t0.AddSeconds(25)) &&
                      !server.HasActiveVideoClient(t0.AddSeconds(25).AddMilliseconds(1)),
                      "MarkVideoClientSeen 单调递增：乱序旧时间戳不会把 last-seen 往回刷");

                using (var sLocal = new OverlayServer(() => new OverlayState()))
                {
                    // 用一个远大于 t0 且处于不同时区的本地时间戳验证确实转换了时区，而非靠负差夹零蒙混
                    var localMark = new DateTime(2026, 12, 24, 16, 0, 0, DateTimeKind.Local); // 北京 UTC+8 的 16:00 = UTC 08:00
                    var expectedUtc = localMark.ToUniversalTime();
                    sLocal.MarkVideoClientSeen(localMark);
                    Check(sLocal.HasActiveVideoClient(expectedUtc.AddSeconds(5)) &&
                          sLocal.HasActiveVideoClient(expectedUtc) &&
                          !sLocal.HasActiveVideoClient(expectedUtc.AddHours(1)) &&
                          expectedUtc != localMark,
                          "MarkVideoClientSeen 对 Local Kind 做 UTC 归一（不假活跃 8 小时）");
                }

                using (var sTtl = new OverlayServer(() => new OverlayState()))
                {
                    sTtl.MarkVideoClientSeen(t0);
                    Check(!sTtl.HasActiveVideoClient(t0.AddSeconds(1.5), ttlSeconds: 0) &&
                          sTtl.HasActiveVideoClient(t0.AddSeconds(0.5), ttlSeconds: -5) &&
                          sTtl.HasActiveVideoClient(t0.AddSeconds(1.0), ttlSeconds: 0) &&
                          !sTtl.HasActiveVideoClient(t0.AddSeconds(1.001), ttlSeconds: 0),
                          "HasActiveVideoClient ttlSeconds<=0 夹到 1s");
                }

                var html = OverlayServer.VideoPageHtml;
                Check(html.Contains("/state?from=video&") && html.Contains("tickBusy") && html.Contains("AbortController"),
                      "VideoPage 心跳带 from=video 且具备防重入 tickBusy 与超时 AbortController");
            }
            finally
            {
                server.Dispose();
            }
        }

        private static int RawHttpGetStatus(string urlPath, int port, string referer)
        {
            using (var tcp = new TcpClient())
            {
                tcp.Connect("127.0.0.1", port);
                tcp.ReceiveTimeout = 3000;
                var req = "GET " + urlPath + " HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\n" +
                          (string.IsNullOrEmpty(referer) ? "" : "Referer: " + referer + "\r\n") +
                          "Connection: close\r\n\r\n";
                var bytes = System.Text.Encoding.ASCII.GetBytes(req);
                var s = tcp.GetStream();
                s.Write(bytes, 0, bytes.Length);
                var buf = new byte[2048];
                int read = s.Read(buf, 0, buf.Length);
                if (read <= 0) return 0;
                var head = System.Text.Encoding.ASCII.GetString(buf, 0, read);
                var parts = head.Split(' ');
                int code;
                return parts.Length > 1 && int.TryParse(parts[1], out code) ? code : 0;
            }
        }

        private static void TestVideoUpgradeRefererAndFallback()
        {
            // 纯函数 Referer 判定矩阵
            Check(OverlayServer.IsVideoPageReferer("http://127.0.0.1:59999/video") &&
                  OverlayServer.IsVideoPageReferer("http://localhost:59999/video?pv=14"),
                  "Referer 小窗判定：本机 /video（带不带 query）识别为 true");
            Check(!OverlayServer.IsVideoPageReferer("http://127.0.0.1:59999/") &&
                  !OverlayServer.IsVideoPageReferer("http://127.0.0.1:59999/index.html") &&
                  !OverlayServer.IsVideoPageReferer("http://127.0.0.1:59999/videox") &&
                  !OverlayServer.IsVideoPageReferer("http://evil.example.com/video") &&
                  !OverlayServer.IsVideoPageReferer("") && !OverlayServer.IsVideoPageReferer(null),
                  "Referer 小窗判定：主页 / /index.html /videox / 外部域名 / 空值全部 false");

            // 真实回环 TCP HTTP：模拟 v1.12.0 旧版 /video 页面轮询 /state（不带 from=video，只带 Referer 为 /video）
            using (var server = new OverlayServer(() => new OverlayState()))
            {
                int port;
                var probe = new TcpListener(System.Net.IPAddress.Loopback, 0);
                probe.Start(); port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
                bool started = server.Start(port);
                bool okPort = started && server.Port == port && (port < 4681 || port > 4750);

                var codeOld = RawHttpGetStatus("/state?t=123", port, "http://127.0.0.1:" + port + "/video");
                bool activeOld = server.HasActiveVideoClient(DateTime.UtcNow);

                using (var server2 = new OverlayServer(() => new OverlayState()))
                {
                    var p2 = new TcpListener(System.Net.IPAddress.Loopback, 0);
                    p2.Start(); int port2 = ((System.Net.IPEndPoint)p2.LocalEndpoint).Port; p2.Stop();
                    server2.Start(port2);
                    RawHttpGetStatus("/state?t=123", port2, "http://127.0.0.1:" + port2 + "/");
                    bool activeMain = server2.HasActiveVideoClient(DateTime.UtcNow);
                    Check(okPort && codeOld == 200 && activeOld && !activeMain,
                          "回环实测：旧版 /video 页面 Referer=/video 无 from 参数也恢复预取心跳，主页 Referer=/ 不误判",
                          "started=" + started + " codeOld=" + codeOld + " activeOld=" + activeOld + " activeMain=" + activeMain);
                }
            }

            // JSON 与 VideoPage 自刷新/回退画质参数
            var st = new OverlayState { VideoQuality = 16, VideoBvid = "BV1xx411c7mD", VideoSound = false };
            var parsed = Json.Parse(st.ToJson());
            Check(parsed["videoQuality"] != null && parsed["videoQuality"].AsInt == 16,
                  "OverlayState.ToJson 输出 videoQuality=16");
            var html = OverlayServer.VideoPageHtml;
            Check(!html.Contains("__VPV__") &&
                  html.Contains("VIDEO_PAGE_VERSION=" + OverlayState.PageVersion) &&
                  html.Contains("checkPageVersion") && html.Contains("mt_video_pv") &&
                  html.Contains("high_quality='+(currentVideoQn>=64?'1':'0')+'&qn='"),
                  "VideoPageHtml 注入页面版本常量、防重自刷新与回退画质参数");
        }

        private static void TestToctouInFlightViewAndQueue()
        {
            var prevQ = Bilibili.VideoQuality;
            var prevHook = Bilibili.TestGetOverride;
            try
            {
                // 场景 1（R-A D2 对应）：view 请求在途时把全局 64 改为 16，本次 _64 任务仍按 qn=64 请求 playurl
                ClearTestEntries();
                Bilibili.VideoQuality = 64;
                var viewEntered = new ManualResetEventSlim(false);
                var allowFinish = new ManualResetEventSlim(false);
                var playUrls = new List<string>();
                Bilibili.TestGetOverride = u =>
                {
                    if (u.Contains("/view?"))
                    {
                        viewEntered.Set();
                        allowFinish.Wait(3000);
                        return ViewJson();
                    }
                    if (u.Contains("/playurl?")) { lock (playUrls) playUrls.Add(u); return EmptyDurlJson(); }
                    return null;
                };

                var e1 = VideoCache.Get("BV1xx411c7mD", false);
                Check(e1 != null && e1.Quality == 64 && e1.CacheKey.EndsWith("_64"), "TOCTOU-1 入队 entry 记录快照 Quality=64");
                bool enteredOk = viewEntered.Wait(2000);
                Bilibili.VideoQuality = 16;
                allowFinish.Set();
                bool done1 = e1 != null && WaitUntil(() => e1.Failed, 3000);
                Check(enteredOk && done1 && playUrls.Count == 1 && ParseQuery(playUrls[0])["qn"] == "64",
                      "TOCTOU-1 在途 view 后切到 16，_64 任务仍只请求 qn=64（未串档）",
                      "playUrls=" + string.Join(" | ", playUrls));

                // 场景 2（R-A D1 对应）：同 BV 旧档占着下载槽排队时切新档，旧档按旧 qn 且新档拿到槽后按新 qn，不串彼此
                ClearTestEntries();
                Bilibili.VideoQuality = 64;
                var bvA = "BV1xx411c7mA";
                var bvB = "BV1xx411c7mB";
                var bViewEntered = new ManualResetEventSlim(false);
                var releaseB = new ManualResetEventSlim(false);
                var byQn = new Dictionary<string, List<string>>();
                Bilibili.TestGetOverride = u =>
                {
                    if (u.Contains("/view?"))
                    {
                        if (GetBvidParam(u) == bvB)
                        {
                            bViewEntered.Set();
                            releaseB.Wait(3000);
                        }
                        return ViewJson();
                    }
                    if (u.Contains("/playurl?"))
                    {
                        var qn = ParseQuery(u)["qn"];
                        lock (byQn)
                        {
                            if (!byQn.ContainsKey(qn)) byQn[qn] = new List<string>();
                            byQn[qn].Add(GetBvidParam(u));
                        }
                        return EmptyDurlJson();
                    }
                    return null;
                };

                // 先占住槽的旧任务（BV B，qn=64）
                var eOld = VideoCache.Get(bvB, false);
                bool slotHeld = bViewEntered.Wait(2000);
                Bilibili.VideoQuality = 16; // 切到 360P 并预取另一个 BV A（与旧 BV B 不同画质，PreFetch 同时废弃旧后台预取）
                VideoCache.Prefetch(bvA);
                releaseB.Set();

                bool oldDone = eOld != null && WaitUntil(() => eOld.Failed, 3000);
                bool allSettled = WaitUntil(() =>
                {
                    lock (SyncObj)
                    {
                        return EntriesDict().Count == 0;
                    }
                }, 4000);

                List<string> q64List, q16List;
                lock (byQn)
                {
                    q64List = byQn.ContainsKey("64") ? new List<string>(byQn["64"]) : new List<string>();
                    q16List = byQn.ContainsKey("16") ? new List<string>(byQn["16"]) : new List<string>();
                }

                Check(slotHeld && oldDone && allSettled && q16List.Contains(bvA) && !q16List.Contains(bvB),
                      "TOCTOU-2 旧 64 任务未抢到 16 串档，切新档后旧任务废弃且新任务按 qn=16 取流",
                      "q64=" + string.Join(",", q64List) + " q16=" + string.Join(",", q16List) + " oldDone=" + oldDone + " settled=" + allSettled);
            }
            finally
            {
                Bilibili.TestGetOverride = prevHook;
                Bilibili.VideoQuality = prevQ;
                ClearTestEntries();
            }
        }

        private static void TestPriorityAndFailReferenceSafety()
        {
            var prevQ = Bilibili.VideoQuality;
            var prevHook = Bilibili.TestGetOverride;
            try
            {
                ClearTestEntries();
                Bilibili.VideoQuality = 64;
                var bBlock = "BV1xx411c7mB";
                var bBg = "BV1xx411c7mC";
                var bFg = "BV1xx411c7mD";
                var blockEntered = new ManualResetEventSlim(false);
                var releaseBlock = new ManualResetEventSlim(false);
                var viewOrder = new List<string>();

                Bilibili.TestGetOverride = u =>
                {
                    if (u.Contains("/view?"))
                    {
                        var b = GetBvidParam(u);
                        lock (viewOrder) viewOrder.Add(b);
                        if (b == bBlock)
                        {
                            blockEntered.Set();
                            releaseBlock.Wait(3000);
                        }
                        return ViewJson();
                    }
                    if (u.Contains("/playurl?")) return EmptyDurlJson();
                    return null;
                };

                var eBlock = VideoCache.Get(bBlock, false);
                bool gotFirst = blockEntered.Wait(2000);
                var eBg = VideoCache.Get(bBg, false);
                Thread.Sleep(60); // 确保 eBg 已先排在 SlotQueue 里
                var eFg = VideoCache.Get(bFg, true); // 前台流请求（不同 BV，不废弃 eBg）应优先插队到 eBg 前
                Thread.Sleep(60);
                releaseBlock.Set();

                bool allDone = WaitUntil(() => eBlock.Failed && eBg.Failed && eFg.Failed, 4000);
                List<string> orderSnap;
                lock (viewOrder) orderSnap = new List<string>(viewOrder);
                Check(gotFirst && allDone && orderSnap.Count == 3 &&
                      orderSnap[0] == bBlock && orderSnap[1] == bFg && orderSnap[2] == bBg,
                      "下载槽优先级：前台 /video/stream 请求插队先于更早入队的后台预下载",
                      string.Join(" -> ", orderSnap));

                // A-M1：Fail 对已被替换掉的老 entry 不应误删字典里的新健康 entry
                ClearTestEntries();
                var dict = EntriesDict();
                var eNewHealthy = new VideoCacheEntry { Bvid = "BV1xx411c7mD", CacheKey = "BV1xx411c7mD_64", Quality = 64, Path = "" };
                var eOldGhost = new VideoCacheEntry { Bvid = "BV1xx411c7mD", CacheKey = "BV1xx411c7mD_64", Quality = 64, Path = "" };
                lock (SyncObj) { dict["BV1xx411c7mD_64"] = eNewHealthy; }

                var miFail = typeof(VideoCache).GetMethod("Fail", PrivStatic);
                miFail.Invoke(null, new object[] { eOldGhost, "模拟旧任务失败", false });
                bool newKept = false;
                lock (SyncObj) { newKept = ReferenceEquals(dict.Contains("BV1xx411c7mD_64") ? dict["BV1xx411c7mD_64"] : null, eNewHealthy); }
                Check(newKept && eOldGhost.Failed, "Fail 带引用相等保护：旧任务失败不会误删字典中重建的健康新任务");

                // RemoveIfSame 同样不误删
                VideoCache.RemoveIfSame("BV1xx411c7mD", eOldGhost);
                bool stillKept = false;
                lock (SyncObj) { stillKept = ReferenceEquals(dict.Contains("BV1xx411c7mD_64") ? dict["BV1xx411c7mD_64"] : null, eNewHealthy); }
                Check(stillKept, "RemoveIfSame 引用不匹配时不删他人条目");

                // OnQualityChanged：只废弃画质不同的非前台后台预下载，不碰前台流与同档项
                lock (SyncObj) { dict.Clear(); }
                var bgOld = new VideoCacheEntry { Bvid = "BV1xx411c7mA", CacheKey = "bgOld", Quality = 64, Foreground = false };
                var fgOld = new VideoCacheEntry { Bvid = "BV1xx411c7mB", CacheKey = "fgOld", Quality = 64, Foreground = true };
                var bgNew = new VideoCacheEntry { Bvid = "BV1xx411c7mC", CacheKey = "bgNew", Quality = 16, Foreground = false };
                lock (SyncObj) { dict["bgOld"] = bgOld; dict["fgOld"] = fgOld; dict["bgNew"] = bgNew; }
                Bilibili.VideoQuality = 16;
                VideoCache.OnQualityChanged();
                Check(bgOld.Superseded && !fgOld.Superseded && !bgNew.Superseded,
                      "切画质 OnQualityChanged 只废弃旧画质的后台预下载，不影响前台流与同档任务");
            }
            finally
            {
                Bilibili.TestGetOverride = prevHook;
                Bilibili.VideoQuality = prevQ;
                ClearTestEntries();
            }
        }
    }
}
