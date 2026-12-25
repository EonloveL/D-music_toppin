using System;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace MusicToppin.Tests
{
    internal static class OutroModeTests
    {
        public static void Run()
        {
            Console.WriteLine("== 下播感谢模式 / 手机遥控歌单模式与防误触 ==");

            // 1) OutroPolicy
            TestRun.Check(OutroPolicy.SanitizeTitle("") == OutroPolicy.DefaultTitle, "outro: 空标题回落默认值");
            TestRun.Check(OutroPolicy.SanitizeTitle("晚安\r\n各位").IndexOf('\n') < 0, "outro: 标题剔除换行");
            TestRun.Check(OutroPolicy.SanitizeTitle(new string('A', 200)).Length == OutroPolicy.MaxTitleLength, "outro: 标题截断到 80");
            var emojiTitle = OutroPolicy.SanitizeTitle(new string('A', OutroPolicy.MaxTitleLength - 1) + "😀B");
            TestRun.Check(emojiTitle.Length == OutroPolicy.MaxTitleLength - 1 && emojiTitle == new string('A', OutroPolicy.MaxTitleLength - 1),
                "outro: 标题截断落在代理对中间时回退一位不拆 emoji");
            TestRun.Check(OutroPolicy.SanitizeMessage("第一行\r\n第二行") == "第一行\n第二行", "outro: 正文保留规范化换行");
            TestRun.Check(OutroPolicy.SanitizeMessage(new string('B', 500)).Length == OutroPolicy.MaxMessageLength, "outro: 正文截断到 320");
            var emojiMsg = OutroPolicy.SanitizeMessage(new string('B', OutroPolicy.MaxMessageLength - 1) + "😀C");
            TestRun.Check(emojiMsg.Length == OutroPolicy.MaxMessageLength - 1 && !char.IsHighSurrogate(emojiMsg[emojiMsg.Length - 1]),
                "outro: 正文截断同样不拆代理对");
            TestRun.Check(OutroPolicy.IsAllowedBgImageExtension("bg.png") &&
                          OutroPolicy.IsAllowedBgImageExtension("bg.JPG") &&
                          OutroPolicy.IsAllowedBgImageExtension("bg.webp") &&
                          OutroPolicy.IsAllowedBgImageExtension("bg.bmp") &&
                          !OutroPolicy.IsAllowedBgImageExtension("bg.svg") &&
                          !OutroPolicy.IsAllowedBgImageExtension("bg.html") &&
                          !OutroPolicy.IsAllowedBgImageExtension("bg.exe"),
                "outro: 背景图扩展名白名单正确（拒绝 svg/html/exe）");
            TestRun.Check(OutroPolicy.IsAllowedBgVideoExtension("loop.mp4") &&
                          OutroPolicy.IsAllowedBgVideoExtension("loop.WEBM") &&
                          OutroPolicy.IsAllowedBgVideoExtension("loop.mov") &&
                          OutroPolicy.IsAllowedBgVideoExtension("loop.m4v") &&
                          OutroPolicy.IsAllowedBgMediaExtension("loop.mp4") &&
                          OutroPolicy.IsAllowedBgMediaExtension("bg.png") &&
                          OutroPolicy.IsVideoBg("loop.mp4") &&
                          !OutroPolicy.IsVideoBg("bg.png") &&
                          !OutroPolicy.IsAllowedBgVideoExtension("loop.avi") &&
                          !OutroPolicy.IsAllowedBgVideoExtension("loop.mkv") &&
                          !OutroPolicy.IsAllowedBgVideoExtension("loop.svg") &&
                          !OutroPolicy.IsAllowedBgVideoExtension("loop.exe"),
                "outro: 背景视频扩展名白名单正确（支持 mp4/webm/mov/m4v，拒绝 avi/mkv/svg/exe）");
            TestRun.Check(OutroPolicy.ContentTypeForExtension("a.jpg") == "image/jpeg" &&
                          OutroPolicy.ContentTypeForExtension("a.webp") == "image/webp" &&
                          OutroPolicy.ContentTypeForExtension("a.mp4") == "video/mp4" &&
                          OutroPolicy.ContentTypeForExtension("a.webm") == "video/webm" &&
                          OutroPolicy.ContentTypeForExtension("a.mov") == "video/quicktime",
                "outro: 背景图片与视频 MIME 映射正确");
            var tmpValidVid = Path.Combine(Path.GetTempPath(), "mt-outro-valid-" + Guid.NewGuid().ToString("N") + ".mp4");
            var tmpEmptyVid = Path.Combine(Path.GetTempPath(), "mt-outro-empty-" + Guid.NewGuid().ToString("N") + ".mp4");
            try
            {
                File.WriteAllBytes(tmpValidVid, new byte[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 });
                File.WriteAllBytes(tmpEmptyVid, new byte[0]);
                string vErr;
                TestRun.Check(OutroPolicy.ValidateBgFile(tmpValidVid, out vErr), "outro: 有效临时 MP4 通过校验");
                TestRun.Check(!OutroPolicy.ValidateBgFile(tmpEmptyVid, out vErr), "outro: 空 MP4 文件被拒绝");
            }
            finally
            {
                try { if (File.Exists(tmpValidVid)) File.Delete(tmpValidVid); } catch { }
                try { if (File.Exists(tmpEmptyVid)) File.Delete(tmpEmptyVid); } catch { }
            }
            TestRun.Check(OutroPolicy.PlaylistModeLabel(0) == "顺序播放" &&
                          OutroPolicy.PlaylistModeLabel(1) == "随机洗牌" &&
                          OutroPolicy.PlaylistModeLabel(2) == "时间权重随机",
                "outro: 歌单模式名称映射正确");
            TestRun.Check(OutroPolicy.ClampOutroStyle(-1) == 0 &&
                          OutroPolicy.ClampOutroStyle(0) == 0 &&
                          OutroPolicy.ClampOutroStyle(1) == 1 &&
                          OutroPolicy.ClampOutroStyle(4) == 4 &&
                          OutroPolicy.ClampOutroStyle(99) == 0 &&
                          OutroPolicy.OutroStyleLabel(0) == "苹果液态玻璃" &&
                          OutroPolicy.OutroStyleLabel(1) == "复古影院剧场" &&
                          OutroPolicy.OutroStyleLabel(2) == "深夜黑胶电台" &&
                          OutroPolicy.OutroStyleLabel(3) == "全画幅留白" &&
                          OutroPolicy.OutroStyleLabel(4) == "日系明信片 / 拍立得",
                "outro: 5 套下播风格编号夹紧与名称映射正确");

            // 2) Remote validation & roles
            RemoteActionInput inp;
            string err;
            TestRun.Check(RemoteValidation.IsHostOnlyRoute("/api/action/playlist/mode") &&
                          RemoteValidation.IsHostOnlyRoute("/api/action/outro") &&
                          RemoteValidation.IsHostOnlyRoute("/api/action/outro/style"),
                "remote: playlist/mode、outro 与 outro/style 均为主机专属路由");
            TestRun.Check(RemoteValidation.ParseActionBody("/api/action/outro/style", "{\"value\":1}", out inp, out err) && inp.OutroStyle == 1 &&
                          RemoteValidation.ParseActionBody("/api/action/outro/style", "{\"value\":4}", out inp, out err) && inp.OutroStyle == 4 &&
                          !RemoteValidation.ParseActionBody("/api/action/outro/style", "{\"value\":-1}", out inp, out err) &&
                          !RemoteValidation.ParseActionBody("/api/action/outro/style", "{\"value\":5}", out inp, out err),
                "remote: outro/style 校验 0-4 合法且越界拒绝");
            TestRun.Check(RemoteValidation.ParseActionBody("/api/action/playlist/mode", "{\"value\":2}", out inp, out err) && inp.PlaylistMode == 2,
                "remote: playlist/mode 2 合法");
            TestRun.Check(!RemoteValidation.ParseActionBody("/api/action/playlist/mode", "{\"value\":3}", out inp, out err) &&
                          !RemoteValidation.ParseActionBody("/api/action/playlist/mode", "{\"value\":-1}", out inp, out err),
                "remote: playlist/mode 越界拒绝");
            TestRun.Check(!RemoteValidation.ParseActionBody("/api/action/outro", "{\"enabled\":true}", out inp, out err),
                "remote: outro 缺 confirm 被拒绝");
            TestRun.Check(!RemoteValidation.ParseActionBody("/api/action/outro", "{\"enabled\":true,\"confirm\":false}", out inp, out err),
                "remote: outro confirm=false 被拒绝");
            TestRun.Check(RemoteValidation.ParseActionBody("/api/action/outro", "{\"enabled\":true,\"confirm\":true}", out inp, out err) &&
                          inp.OutroEnabled && inp.Confirmed,
                "remote: outro enabled+confirm=true 合法");

            // 3) Remote snapshot JSON
            var hostSnap = Json.Parse(new RemoteStateSnapshot { PlaylistMode = 2, OutroMode = true, OutroStyle = 1 }.ToJson(RemoteRole.Host));
            var adminSnap = Json.Parse(new RemoteStateSnapshot { PlaylistMode = 2, OutroMode = true, OutroStyle = 1 }.ToJson(RemoteRole.Admin));
            TestRun.Check(hostSnap["caps"]["playlistMode"].AsBool && hostSnap["caps"]["outro"].AsBool &&
                          hostSnap["controls"]["playlistMode"].AsInt == 2 &&
                          hostSnap["controls"]["playlistModeName"].AsString == "时间权重随机" &&
                          hostSnap["controls"]["outroMode"].AsBool &&
                          hostSnap["controls"]["outroStyle"].AsInt == 1 &&
                          hostSnap["controls"]["outroStyleName"].AsString == "复古影院剧场",
                "remote json: 主机快照含 playlistMode/outroMode/outroStyle 且能力开启");
            TestRun.Check(!adminSnap["caps"]["playlistMode"].AsBool && !adminSnap["caps"]["outro"].AsBool,
                "remote json: 受限角色能力禁用 playlistMode 与 outro");

            // 4) Remote HTML security + anti-misclick controls
            var rh = RemoteControlServer.PageHtml;
            TestRun.Check(rh.Contains("plModeBtns") && rh.Contains("时间权重随机") &&
                          rh.Contains("outroStyleBtns") && rh.Contains("/api/action/outro/style") &&
                          rh.Contains("复古影院剧场") &&
                          rh.Contains("outroGuard") && rh.Contains("outroUnlock") && rh.Contains("btnOutroHold") &&
                          rh.Contains("OUTRO_HOLD_MS = 1500") && rh.Contains("/api/action/outro"),
                "remote H5: 包含歌单轮播、5 套下播风格切换与防误触折叠+勾选+长按1.5s+二次确认");
            TestRun.Check(rh.IndexOf("innerHTML", StringComparison.OrdinalIgnoreCase) < 0 &&
                          rh.IndexOf("localStorage", StringComparison.OrdinalIgnoreCase) < 0,
                "remote H5: 保持零 innerHTML / 零 localStorage 安全红线");

            // 5) Overlay JSON & Liquid Glass HTML
            var st = new OverlayState
            {
                OutroMode = true,
                OutroTitle = "晚安感谢",
                OutroMessage = "明天见",
                OutroBgNonce = 3,
                OutroBgKind = "video",
                OutroStyle = 1
            };
            st.OutroDanmaku.Add(new OverlayDanmakuItem { User = "小明", Text = "辛苦啦", Time = "22:30" });
            var oj = Json.Parse(st.ToJson());
            TestRun.Check(oj["outroMode"].AsBool && oj["outroTitle"].AsString == "晚安感谢" &&
                          oj["outroMessage"].AsString == "明天见" && oj["outroBgNonce"].AsInt == 3 &&
                          oj["outroBgKind"].AsString == "video" && oj["outroStyle"].AsInt == 1 &&
                          oj["outroDanmaku"].Count == 1 && oj["outroDanmaku"][0]["user"].AsString == "小明",
                "overlay json: 输出完整下播感谢状态、outroBgKind、outroStyle 与弹幕墙数据");

            var oh = OverlayServer.PageHtml;
            TestRun.Check(oh.Contains("id=\"outroOverlay\"") && oh.Contains("id=\"liquidRefract\"") &&
                          oh.Contains("rotateY(16deg)") && oh.Contains("/outro-bg?n=") &&
                          oh.Contains("id=\"outroBgVid\"") && oh.Contains("muted loop autoplay playsinline") &&
                          oh.Contains("clearOutroBgVideo") &&
                          oh.Contains("data-ot=\"0\"") && oh.Contains("data-ot=\"1\"") &&
                          oh.Contains("data-ot=\"2\"") && oh.Contains("data-ot=\"3\"") &&
                          oh.Contains("data-ot=\"4\"") &&
                          oh.Contains("GRAND THEATER") && oh.Contains("ot1-curtain") &&
                          oh.Contains("ot2-disc") && oh.Contains("ot3-pill") && oh.Contains("ot4-polaroid") &&
                          oh.Contains("st.pageVersion !== " + OverlayState.PageVersion),
                "overlay H5: 包含 5 套下播风格（含复古影院剧场幕布/黑胶/留白/明信片）、循环视频背景与退出清理");
            TestRun.Check(oh.Contains("⚡ 已插队：") && oh.Contains("priorityTier > 0 ? '⚡ ' : ''") &&
                          oh.Contains("z-index:100"),
                "overlay H5: 自动插队显示 ⚡ 已插队与显式置顶 📌 区分，下播层 z-index 盖过 toast");
            // 优先级 JSON 字段（SC/队列）
            var scState = new OverlayState { SuperChats = new System.Collections.Generic.List<OverlaySuperChat> { new OverlaySuperChat { Id = 1, Song = "晴天", Pinned = false, PriorityTier = 2 } }, QueueList = new System.Collections.Generic.List<OverlayQueueItem> { new OverlayQueueItem { Title = "晴天", Pinned = false, PriorityTier = 1 } } };
            var scj = Json.Parse(scState.ToJson());
            TestRun.Check(scj["scList"][0]["priorityTier"].AsInt == 2 && !scj["scList"][0]["pinned"].AsBool &&
                          scj["queueList"][0]["priorityTier"].AsInt == 1 && !scj["queueList"][0]["pinned"].AsBool,
                "overlay json: SC/队列插队项输出 priorityTier 且不误标 pinned");

            // 6) Real loopback /outro-bg HTTP test
            var pngStub = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
            bool provideBg = true;
            using (var ov = new OverlayServer(() => st))
            {
                ov.OutroBgProvider = () => provideBg ? (pngStub, "image/png") : (null, "");
                TestRun.Check(ov.Start(0), "overlay: 回环服务启动成功（/outro-bg 实测）");
                var port = ov.Port;

                var okResp = RawGet(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n");
                TestRun.Check(okResp.StartsWith("HTTP/1.1 200 OK") && okResp.IndexOf("image/png", StringComparison.OrdinalIgnoreCase) >= 0,
                    "overlay /outro-bg: 有图时返回 200 image/png");

                provideBg = false;
                var missResp = RawGet(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n");
                TestRun.Check(missResp.StartsWith("HTTP/1.1 404"), "overlay /outro-bg: 无图时返回 404");

                provideBg = true;
                var badHost = RawGet(port, "GET /outro-bg HTTP/1.1\r\nHost: evil.example\r\nConnection: close\r\n\r\n");
                TestRun.Check(badHost.StartsWith("HTTP/1.1 403"), "overlay /outro-bg: 非本机 Host 返回 403");

                // 7) Real loopback /outro-bg local video Range streaming tests
                var vidFile = Path.Combine(Path.GetTempPath(), "mt-outro-stream-" + Guid.NewGuid().ToString("N") + ".mp4");
                try
                {
                    var sample = Encoding.ASCII.GetBytes("0123456789ABCDEF");
                    File.WriteAllBytes(vidFile, sample);
                    ov.OutroBgFileProvider = () => (vidFile, "video/mp4");

                    var vFull = RawGet(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n");
                    TestRun.Check(vFull.StartsWith("HTTP/1.1 200 OK") &&
                                  vFull.IndexOf("video/mp4", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                  vFull.IndexOf("Accept-Ranges: bytes", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                  vFull.EndsWith("0123456789ABCDEF"),
                        "overlay /outro-bg video: 全量 GET 返回 200 video/mp4 与 Accept-Ranges");

                    var vPart = RawGet(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=2-5\r\nConnection: close\r\n\r\n");
                    TestRun.Check(vPart.StartsWith("HTTP/1.1 206 Partial Content") &&
                                  vPart.IndexOf("Content-Range: bytes 2-5/16", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                  vPart.EndsWith("2345"),
                        "overlay /outro-bg video: Range 2-5 返回 206 及精确 4 字节");

                    var v416 = RawGet(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=99999-\r\nConnection: close\r\n\r\n");
                    TestRun.Check(v416.StartsWith("HTTP/1.1 416"),
                        "overlay /outro-bg video: 越界 Range 返回 416");

                    var vHead = RawGet(port, "HEAD /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n");
                    TestRun.Check(vHead.StartsWith("HTTP/1.1 200 OK") &&
                                  vHead.IndexOf("Content-Length: 16", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                  vHead.EndsWith("\r\n\r\n"),
                        "overlay /outro-bg video: HEAD 返回 200 + Content-Length 且无正文");
                }
                finally
                {
                    ov.OutroBgFileProvider = null;
                    try { if (File.Exists(vidFile)) File.Delete(vidFile); } catch { }
                }
            }
        }

        private static string RawGet(int port, string req)
        {
            using (var c = new TcpClient("127.0.0.1", port))
            using (var s = c.GetStream())
            {
                s.ReadTimeout = 3000;
                var rb = Encoding.ASCII.GetBytes(req);
                s.Write(rb, 0, rb.Length);
                var ms = new MemoryStream();
                var buf = new byte[2048];
                int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                return Encoding.ASCII.GetString(ms.ToArray());
            }
        }
    }
}
