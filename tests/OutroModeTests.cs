using System;
using System.IO;
using System.Net;
using System.Threading;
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
                          OutroPolicy.ClampOutroStyle(5) == 5 &&
                          OutroPolicy.ClampOutroStyle(6) == 6 &&
                          OutroPolicy.ClampOutroStyle(7) == 7 &&
                          OutroPolicy.ClampOutroStyle(8) == 8 &&
                          OutroPolicy.ClampOutroStyle(9) == 9 &&
                          OutroPolicy.ClampOutroStyle(10) == 0 &&
                          OutroPolicy.ClampOutroStyle(99) == 0 &&
                          OutroPolicy.OutroStyleLabel(0) == "苹果液态玻璃" &&
                          OutroPolicy.OutroStyleLabel(1) == "复古影院剧场" &&
                          OutroPolicy.OutroStyleLabel(2) == "深夜黑胶电台" &&
                          OutroPolicy.OutroStyleLabel(3) == "全画幅留白" &&
                          OutroPolicy.OutroStyleLabel(4) == "日系明信片 / 拍立得" &&
                          OutroPolicy.OutroStyleLabel(5) == "中古奇幻 · 冬日壁炉" &&
                          OutroPolicy.OutroStyleLabel(6) == "白大理石 · 鎏金浮雕" &&
                          OutroPolicy.OutroStyleLabel(7) == "赛博朋克 · 雨夜霓虹" &&
                          OutroPolicy.OutroStyleLabel(8) == "夏日清凉午后" &&
                          OutroPolicy.OutroStyleLabel(9) == "治愈猫咖 · 喵呜茶话会",
                "outro: 10 套下播风格编号夹紧与名称映射正确");

            RemoteActionInput inp;
            string err;

            // 1b) RB-L1 / RB-L2: 非法路径不抛、Range 统一解析矩阵
            string pathErr;
            var threwInvalidPath = false;
            var invalidPathOk = false;
            try
            {
                var vOk = OutroPolicy.ValidateBgFile("bad.mp4|", out pathErr);
                invalidPathOk = !vOk && pathErr.Length > 0 &&
                                !OutroPolicy.IsAllowedBgVideoExtension("bad.mp4|") &&
                                !OutroPolicy.IsAllowedBgImageExtension("a<b.png") &&
                                OutroPolicy.ValidateBgFile("", out pathErr) &&
                                OutroPolicy.ContentTypeForExtension("x.mp4|").IndexOfAny(new[] { '\r', '\n' }) < 0;
            }
            catch (Exception) { threwInvalidPath = true; }
            TestRun.Check(!threwInvalidPath && invalidPathOk, "outro policy: 含 |/< 等非法路径字符不抛异常、返回 false 且给出错误信息");

            long rs, re, rstart;
            TestRun.Check(!OverlayServer.TryParseRange("bytes=0-1,3-4", 16, out rs, out re) &&
                          !OverlayServer.TryGetRangeStart("bytes=0-1,3-4", out rstart) &&
                          !OverlayServer.TryParseRange("bytes=999999-,0-1", 16, out rs, out re) &&
                          !OverlayServer.TryGetRangeStart("bytes=999999-,0-1", out rstart),
                "range: 多区间/多起点统一忽略回全量语义（TryParseRange 与 TryGetRangeStart 一致 false）");
            TestRun.Check(!OverlayServer.TryParseRange("bytes=-0", 16, out rs, out re) &&
                          !OverlayServer.TryGetRangeStart("bytes=-0", out rstart) &&
                          !OverlayServer.TryParseRange("bytes=5-2", 16, out rs, out re) &&
                          !OverlayServer.TryParseRange("bytes=500-400", 16, out rs, out re) &&
                          !OverlayServer.TryParseRange("bytes=+5-+10", 16, out rs, out re) &&
                          !OverlayServer.TryGetRangeStart("bytes=+5-10", out rstart) &&
                          !OverlayServer.TryParseRange("bytes=184467440737095516160-", 16, out rs, out re),
                "range: -0/start>end/加号/整数溢出解析安全拒绝");
            TestRun.Check(OverlayServer.TryParseRange("bytes=0-0", 16, out rs, out re) && rs == 0 && re == 0 &&
                          OverlayServer.TryParseRange("bytes=0-", 16, out rs, out re) && rs == 0 && re == 15 &&
                          OverlayServer.TryParseRange("bytes=-20", 16, out rs, out re) && rs == 0 && re == 15 &&
                          OverlayServer.TryParseRange("bytes=10-99", 16, out rs, out re) && rs == 10 && re == 15 &&
                          !OverlayServer.TryParseRange("bytes=16-", 16, out rs, out re) &&
                          OverlayServer.TryGetRangeStart("bytes=16-", out rstart) && rstart == 16,
                "range: 0-0/开放/后缀 N>size/end 夹紧/start==total 边界精确");

            // RC-L4: ParseActionBody 严格拒绝矩阵
            var badStyleBodies = new[]
            {
                "", "{}", "null", "{\"value\":null}", "{\"value\":\"1\"}", "{\"value\":true}",
                "{\"value\":1.5}", "{\"value\":-1}", "{\"value\":10}", "{\"value\":99}",
                "{\"value\":2147483648}", "{\"value\":1} trailing", "{\"value\":[[[[[[[[[1]]]]]]]]]}"
            };
            var allBadRejected = true;
            foreach (var bb in badStyleBodies)
            {
                if (RemoteValidation.ParseActionBody("/api/action/outro/style", bb, out inp, out err)) { allBadRejected = false; break; }
            }
            var allGoodAccepted = true;
            for (var sv = 0; sv <= 9; sv++)
            {
                if (!RemoteValidation.ParseActionBody("/api/action/outro/style", "{\"value\":" + sv + "}", out inp, out err) || inp.OutroStyle != sv)
                    allGoodAccepted = false;
            }
            TestRun.Check(allBadRejected && allGoodAccepted, "remote: outro/style ParseActionBody 13 类非法 body 全拒、0-9 全收");

            var clampSnap = Json.Parse(new RemoteStateSnapshot { OutroStyle = 99 }.ToJson(RemoteRole.Host));
            TestRun.Check(clampSnap["controls"]["outroStyle"].AsInt == 0 && clampSnap["controls"]["outroStyleName"].AsString == "苹果液态玻璃",
                "remote json: 快照 OutroStyle=99 夹紧为 0 且名称同步");

            // RC-M1/M2: 纯布局函数在 96/120/144/192 DPI 默认与最小卡片尺寸下完全幂等、无重叠、不越界、不压反馈/提示
            var layoutOk = true;
            foreach (var dpi in new[] { 96, 120, 144, 192 })
            {
                var s = dpi / 96.0;
                Func<double, int> rr = v => (int)Math.Round(v * s);
                // 外框 MinimumSize 632x560 扣除边框/Caption(~16x39 缩放) 及 header/bottom/body padding 后的最小卡片客户区估算
                var minCardW = rr(632 - 16 - 32);
                var minCardH = rr(560 - 39 - 62 - 54 - 16);
                var sizes = new[]
                {
                    new[] { rr(628), rr(430) },
                    new[] { minCardW, minCardH },
                    new[] { minCardW + 40, minCardH - 12 }
                };
                foreach (var sz in sizes)
                {
                    var cw = sz[0];
                    var ch = sz[1];
                    var cbW = rr(88);
                    var pbW = rr(92);
                    var l1 = OutroPolicy.ComputeCardLayout(cw, ch, dpi, cbW, pbW);
                    var l2 = OutroPolicy.ComputeCardLayout(cw, ch, dpi, cbW, pbW);
                    var rects = new[]
                    {
                        l1.Status, l1.StyleLbl, l1.StyleCombo, l1.CurtainBtn, l1.BgLbl, l1.BgHost, l1.PickBtn, l1.ClearBtn,
                        l1.Preview, l1.Tip, l1.TitleLbl, l1.TitleHost, l1.MsgLbl, l1.MsgHost, l1.Feedback
                    };
                    foreach (var rc in rects)
                    {
                        if (rc.X < 0 || rc.Y < 0 || rc.W <= 0 || rc.H <= 0 || rc.Right > cw || rc.Bottom > ch) layoutOk = false;
                    }
                    for (var a = 0; a < rects.Length; a++)
                    {
                        for (var b = a + 1; b < rects.Length; b++)
                        {
                            // BgHost 与按钮同一行但水平不相交；Preview/Tip 与右列垂直区间可能平行但水平相隔；全面两两检查
                            if (rects[a].Intersects(rects[b])) layoutOk = false;
                        }
                    }
                    if (l1.Tip.Bottom + rr(8) > l1.Feedback.Y) layoutOk = false;
                    if (l1.MsgHost.Bottom + rr(8) > l1.Feedback.Y) layoutOk = false;
                    if (l1.BgHost.Right + rr(4) > l1.PickBtn.X || l1.PickBtn.Right + rr(4) > l1.ClearBtn.X) layoutOk = false;
                    if (l2.MsgHost.Y != l1.MsgHost.Y || l2.MsgHost.H != l1.MsgHost.H || l2.PickBtn.X != l1.PickBtn.X) layoutOk = false;
                }
            }
            TestRun.Check(layoutOk, "outro 布局纯函数: 96/120/144/192 DPI 默认/最小尺寸无越界无重叠、提示与正文不压反馈、幂等");

            // 2) Remote validation & roles
            TestRun.Check(RemoteValidation.IsHostOnlyRoute("/api/action/playlist/mode") &&
                          RemoteValidation.IsHostOnlyRoute("/api/action/outro") &&
                          RemoteValidation.IsHostOnlyRoute("/api/action/outro/style") &&
                          RemoteValidation.IsHostOnlyRoute("/api/action/outro/curtain"),
                "remote: playlist/mode、outro、outro/style 与 outro/curtain 均为主机专属路由");
            TestRun.Check(RemoteValidation.ParseActionBody("/api/action/outro/style", "{\"value\":1}", out inp, out err) && inp.OutroStyle == 1 &&
                          RemoteValidation.ParseActionBody("/api/action/outro/style", "{\"value\":9}", out inp, out err) && inp.OutroStyle == 9 &&
                          !RemoteValidation.ParseActionBody("/api/action/outro/style", "{\"value\":-1}", out inp, out err) &&
                          !RemoteValidation.ParseActionBody("/api/action/outro/style", "{\"value\":10}", out inp, out err),
                "remote: outro/style 校验 0-9 合法且越界拒绝");
            TestRun.Check(RemoteValidation.ParseActionBody("/api/action/outro/curtain", "{\"closed\":true}", out inp, out err) && inp.OutroCurtainClosed &&
                          RemoteValidation.ParseActionBody("/api/action/outro/curtain", "{\"closed\":false}", out inp, out err) && !inp.OutroCurtainClosed &&
                          !RemoteValidation.ParseActionBody("/api/action/outro/curtain", "", out inp, out err) &&
                          !RemoteValidation.ParseActionBody("/api/action/outro/curtain", "{}", out inp, out err) &&
                          !RemoteValidation.ParseActionBody("/api/action/outro/curtain", "{\"closed\":\"true\"}", out inp, out err),
                "remote: outro/curtain 校验布尔 closed 且拒绝空/缺失/非布尔");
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
            var hostSnap = Json.Parse(new RemoteStateSnapshot { PlaylistMode = 2, OutroMode = true, OutroStyle = 1, OutroCurtainClosed = true }.ToJson(RemoteRole.Host));
            var adminSnap = Json.Parse(new RemoteStateSnapshot { PlaylistMode = 2, OutroMode = true, OutroStyle = 1, OutroCurtainClosed = true }.ToJson(RemoteRole.Admin));
            TestRun.Check(hostSnap["caps"]["playlistMode"].AsBool && hostSnap["caps"]["outro"].AsBool &&
                          hostSnap["controls"]["playlistMode"].AsInt == 2 &&
                          hostSnap["controls"]["playlistModeName"].AsString == "时间权重随机" &&
                          hostSnap["controls"]["outroMode"].AsBool &&
                          hostSnap["controls"]["outroStyle"].AsInt == 1 &&
                          hostSnap["controls"]["outroStyleName"].AsString == "复古影院剧场" &&
                          hostSnap["controls"]["outroCurtainClosed"].AsBool,
                "remote json: 主机快照含 playlistMode/outroMode/outroStyle/outroCurtainClosed 且能力开启");
            TestRun.Check(!adminSnap["caps"]["playlistMode"].AsBool && !adminSnap["caps"]["outro"].AsBool,
                "remote json: 受限角色能力禁用 playlistMode 与 outro");

            // 4) Remote HTML security + anti-misclick controls
            var rh = RemoteControlServer.PageHtml;
            TestRun.Check(rh.Contains("plModeBtns") && rh.Contains("时间权重随机") &&
                          rh.Contains("outroStyleBtns") && rh.Contains("/api/action/outro/style") &&
                          rh.Contains("复古影院剧场") && rh.Contains("中古奇幻 · 冬日壁炉") &&
                          rh.Contains("白大理石 · 鎏金浮雕") && rh.Contains("赛博朋克 · 雨夜霓虹") &&
                          rh.Contains("夏日清凉午后") && rh.Contains("治愈猫咖 · 喵呜茶话会") &&
                          rh.Contains("outroCurtainRow") && rh.Contains("btnOutroCurtain") && rh.Contains("/api/action/outro/curtain") &&
                          rh.Contains("outroGuard") && rh.Contains("outroUnlock") && rh.Contains("btnOutroHold") &&
                          rh.Contains("OUTRO_HOLD_MS = 1500") && rh.Contains("/api/action/outro"),
                "remote H5: 包含歌单轮播、10 套下播风格、影院幕布开关与防误触折叠+勾选+长按1.5s+二次确认");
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
                OutroStyle = 1,
                OutroCurtainClosed = true
            };
            st.OutroDanmaku.Add(new OverlayDanmakuItem { User = "小明", Text = "辛苦啦", Time = "22:30" });
            var oj = Json.Parse(st.ToJson());
            TestRun.Check(oj["outroMode"].AsBool && oj["outroTitle"].AsString == "晚安感谢" &&
                          oj["outroMessage"].AsString == "明天见" && oj["outroBgNonce"].AsInt == 3 &&
                          oj["outroBgKind"].AsString == "video" && oj["outroStyle"].AsInt == 1 &&
                          oj["outroCurtainClosed"].AsBool &&
                          oj["outroDanmaku"].Count == 1 && oj["outroDanmaku"][0]["user"].AsString == "小明",
                "overlay json: 输出完整下播感谢状态、outroBgKind、outroStyle、outroCurtainClosed 与弹幕墙数据");

            var oh = OverlayServer.PageHtml;
            TestRun.Check(oh.Contains("id=\"outroOverlay\"") && oh.Contains("id=\"liquidRefract\"") &&
                          oh.Contains("rotateY(16deg)") && oh.Contains("/outro-bg?n=") &&
                          oh.Contains("id=\"outroBgVid\"") && oh.Contains("muted loop autoplay playsinline") &&
                          oh.Contains("clearOutroBgVideo") &&
                          oh.Contains("data-ot=\"0\"") && oh.Contains("data-ot=\"1\"") &&
                          oh.Contains("data-ot=\"2\"") && oh.Contains("data-ot=\"3\"") &&
                          oh.Contains("data-ot=\"4\"") && oh.Contains("data-ot=\"5\"") &&
                          oh.Contains("data-ot=\"6\"") && oh.Contains("data-ot=\"7\"") &&
                          oh.Contains("data-ot=\"8\"") && oh.Contains("data-ot=\"9\"") &&
                          oh.Contains("data-curtain") && oh.Contains("outroCurtainClosed") &&
                          oh.Contains("/assets/outro/theater-curtain.jpg") &&
                          oh.Contains("/assets/outro/hearth-fireplace.png") &&
                          oh.Contains("/assets/outro/hearth-parchment.png") &&
                          oh.Contains("/assets/outro/hearth-musicbox.jpg") &&
                          oh.Contains("/assets/outro/marble-gold-bg.jpg") &&
                          oh.Contains("/assets/outro/marble-relief-disc.jpg") &&
                          oh.Contains("/assets/outro/cyber-rain-bg.jpg") &&
                          oh.Contains("/assets/outro/cyber-deck-stage.jpg") &&
                          oh.Contains("/assets/outro/summer-engawa-bg.jpg") &&
                          oh.Contains("/assets/outro/summer-mint-radio.jpg") &&
                          oh.Contains("/assets/outro/catcafe-bg.jpg") &&
                          oh.Contains("/assets/outro/cat-orange.png") &&
                          oh.Contains("/assets/outro/cat-ragdoll.png") &&
                          oh.Contains("/assets/outro/cat-calico.png") &&
                          oh.Contains("/assets/outro/cat-siamese.png") &&
                          oh.Contains("/assets/outro/cat-british.png") &&
                          oh.Contains("/assets/outro/cat-tuxedo.png") &&
                          oh.Contains("/assets/outro/cat-orange-anim.png") &&
                          oh.Contains("/assets/outro/cat-ragdoll-anim.png") &&
                          oh.Contains("/assets/outro/cat-calico-anim.png") &&
                          oh.Contains("/assets/outro/cat-siamese-anim.png") &&
                          oh.Contains("/assets/outro/cat-british-anim.png") &&
                          oh.Contains("/assets/outro/cat-tuxedo-anim.png") &&
                          oh.Contains("ot5-musicbox") && oh.Contains("ot5-medallion") && oh.Contains("ot5-rune-ring") &&
                          oh.Contains("if(oStyle<0 || oStyle>9) oStyle=0;") &&
                          oh.Contains("ot6-center") && oh.Contains("ot7-deck") &&
                          oh.Contains("ot7-sky-lights") && oh.Contains("ot7NeonFlicker") &&
                          oh.Contains("ot8-chime") && oh.Contains("ot8-glints") && oh.Contains("ot8-bubbles") && oh.Contains("ot8-radio") &&
                          oh.Contains("ot9-cats") && oh.Contains("ot9-chalk") && oh.Contains("ot9-cork") &&
                          oh.Contains("id=\"o9Stage\"") && oh.Contains(".ot9-stage") && oh.Contains(".ot9-shadow") &&
                          oh.Contains(".ot9-sprite") && oh.Contains("preloadCatAnims") && oh.Contains("setActorPose") &&
                          oh.Contains("moveCatActor") && oh.Contains("jump-up") && oh.Contains("jump-down") && oh.Contains("jump-across") &&
                          oh.Contains("trait:'chubby'") && oh.Contains("trait:'graceful'") && oh.Contains("trait:'playful'") &&
                          oh.Contains("trait:'agile'") && oh.Contains("trait:'steady'") && oh.Contains("trait:'parkour'") &&
                          oh.Contains("startCatCafeLoop") && oh.Contains("stopCatCafeLoop") &&
                          oh.Contains("has-custom-bg") &&
                          !oh.Contains("ot5-gramo") && !oh.Contains("GRAMOPHONE") &&
                          oh.Contains("GRAND THEATER") && oh.Contains("ot1-curtain") &&
                          oh.Contains("ot2-disc") && oh.Contains("ot3-pill") && oh.Contains("ot4-polaroid") &&
                          oh.Contains("st.pageVersion !== " + OverlayState.PageVersion),
                "overlay H5: 包含 10 套下播风格（含写实夏日清凉午后 + 6 品种手绘水彩轮动治愈猫咖）、循环视频背景与退出清理");
            TestRun.Check(OverlayServer.OutroAssetPath("theater-curtain.jpg") != null &&
                          OverlayServer.OutroAssetPath("hearth-fireplace.png") != null &&
                          OverlayServer.OutroAssetPath("marble-gold-bg.jpg") != null &&
                          OverlayServer.OutroAssetPath("marble-relief-disc.jpg") != null &&
                          OverlayServer.OutroAssetPath("cyber-rain-bg.jpg") != null &&
                          OverlayServer.OutroAssetPath("cyber-deck-stage.jpg") != null &&
                          OverlayServer.OutroAssetPath("summer-engawa-bg.jpg") != null &&
                          OverlayServer.OutroAssetPath("summer-mint-radio.jpg") != null &&
                          OverlayServer.OutroAssetPath("catcafe-bg.jpg") != null &&
                          OverlayServer.OutroAssetPath("cat-orange.png") != null &&
                          OverlayServer.OutroAssetPath("cat-ragdoll.png") != null &&
                          OverlayServer.OutroAssetPath("cat-calico.png") != null &&
                          OverlayServer.OutroAssetPath("cat-siamese.png") != null &&
                          OverlayServer.OutroAssetPath("cat-british.png") != null &&
                          OverlayServer.OutroAssetPath("cat-tuxedo.png") != null &&
                          OverlayServer.OutroAssetPath("cat-orange-anim.png") != null &&
                          OverlayServer.OutroAssetPath("cat-ragdoll-anim.png") != null &&
                          OverlayServer.OutroAssetPath("cat-calico-anim.png") != null &&
                          OverlayServer.OutroAssetPath("cat-siamese-anim.png") != null &&
                          OverlayServer.OutroAssetPath("cat-british-anim.png") != null &&
                          OverlayServer.OutroAssetPath("cat-tuxedo-anim.png") != null &&
                          OverlayServer.OutroAssetPath("../evil.png") == null &&
                          OverlayServer.OutroAssetPath("a/b.png") == null &&
                          OverlayServer.OutroAssetPath("bad.exe") == null &&
                          OverlayServer.OutroAssetPath("x:y.jpg") == null,
                "overlay /assets/outro/: 安全白名单校验（放行合法 jpg/png，拒绝穿越/子路径/非法扩展名）");
            var idxApply = oh.IndexOf("function apply(st)", StringComparison.Ordinal);
            var idxOutroFn = oh.IndexOf("function applyOutro(st)", StringComparison.Ordinal);
            var idxNonceDecl = oh.IndexOf("var outroBgLastNonce=-1;", StringComparison.Ordinal);
            TestRun.Check(idxApply > 0 && idxOutroFn > 0 && idxNonceDecl > 0 && idxOutroFn < idxApply && idxNonceDecl < idxApply &&
                          oh.Contains("applyOutro(null);") &&
                          !oh.Contains("var qGlobal=document.getElementById('queueList')") &&
                          !oh.Contains("bgVid.onended=function") &&
                          oh.Contains("qSig!==outroSigOQ") && oh.Contains("outroDmSigs[hostId]===sig") &&
                          oh.Contains("var dmStart=Math.max(0, dms.length-12);") &&
                          oh.Contains("/outro-video-error?n=") && oh.Contains("bgKind==='image'") && oh.Contains("qAvailH") && oh.Contains("'… 还有 '+(qList.length-bestK)+' 首'"),
                "overlay 结构: outro 状态与 applyOutro 位于 apply 外持久作用域、非下播调清理、无冗余 onended、列表签名去重、错误上报");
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
                TestRun.Check(ov.Start(FindFreeLoopbackPort()), "overlay: 回环服务在隔离随机端口启动成功（/outro-bg 实测）");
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

                    // RB-M1 / RB-L2 / RB-L3 / RB-L5: 原始字节精确比较（避免 ASCII 字符串比较掩盖二进制差异）+ 统一 Range 语义
                    var fullSample = sample; // 16 bytes
                    int stCode;
                    string hText;
                    byte[] bodyBytes;

                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=0-1,3-4\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var multiOk = stCode == 200 && HasExactBody(bodyBytes, fullSample);

                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=999999-,0-1\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var multiOutOfRangeOk = stCode == 200 && HasExactBody(bodyBytes, fullSample);

                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=0-1\r\nRange: bytes=3-4\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var dupRangeOk = stCode == 200 && HasExactBody(bodyBytes, fullSample);

                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=-0\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var negZero416 = stCode == 416 && hText.IndexOf("Content-Range: bytes */16", StringComparison.OrdinalIgnoreCase) >= 0 && bodyBytes.Length == 0;

                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=5-2\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var inv1Full = stCode == 200 && HasExactBody(bodyBytes, fullSample);
                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=500-400\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var inv2Full = stCode == 200 && HasExactBody(bodyBytes, fullSample);

                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=+5-+10\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var plusFull = stCode == 200 && HasExactBody(bodyBytes, fullSample);

                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=0-0\r\nConnection: keep-alive\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var zeroZero206 = stCode == 206 && HasExactBody(bodyBytes, new byte[] { (byte)'0' }) && hText.IndexOf("Content-Range: bytes 0-0/16", StringComparison.OrdinalIgnoreCase) >= 0;

                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=-5\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var suffix206 = stCode == 206 && HasExactBody(bodyBytes, Encoding.ASCII.GetBytes("BCDEF")) && hText.IndexOf("Content-Range: bytes 11-15/16", StringComparison.OrdinalIgnoreCase) >= 0;

                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=-99\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var suffixBig206 = stCode == 206 && HasExactBody(bodyBytes, fullSample) && hText.IndexOf("Content-Range: bytes 0-15/16", StringComparison.OrdinalIgnoreCase) >= 0;

                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=10-99\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var clampEnd206 = stCode == 206 && HasExactBody(bodyBytes, Encoding.ASCII.GetBytes("ABCDEF")) && hText.IndexOf("Content-Range: bytes 10-15/16", StringComparison.OrdinalIgnoreCase) >= 0;

                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=16-\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var eqTotal416 = stCode == 416 && bodyBytes.Length == 0;

                    RawHttpBytes(port, "HEAD /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=2-5\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var head206 = stCode == 206 && hText.IndexOf("Content-Length: 4", StringComparison.OrdinalIgnoreCase) >= 0 && bodyBytes.Length == 0;

                    RawHttpBytes(port, "HEAD /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=999-\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var head416 = stCode == 416 && bodyBytes.Length == 0;

                    TestRun.Check(multiOk && multiOutOfRangeOk && dupRangeOk, "overlay /outro-bg Range: 多区间/多起点越界/重复 Range 头统一回 200 全量精确 16 字节");
                    TestRun.Check(negZero416 && inv1Full && inv2Full && plusFull && eqTotal416, "overlay /outro-bg Range: -0 与 start==total 一致 416，start>end 一致 200，拒 + 号");
                    TestRun.Check(zeroZero206 && suffix206 && suffixBig206 && clampEnd206, "overlay /outro-bg Range: 0-0/-5/N>size/end>total 夹紧均 206 精确字节与 Content-Range");
                    TestRun.Check(head206 && head416, "overlay /outro-bg Range: HEAD 带 Range 返回对应 206/416 与 Content-Length 且零正文");

                    // RB-L3: contentType 去 CRLF 防响应拆分，空 contentType 回落扩展名 MIME
                    ov.OutroBgFileProvider = () => (vidFile, "video/mp4\r\nX-Injected: 1");
                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var crlfSafe = stCode == 200 && hText.IndexOf("\nX-Injected:", StringComparison.OrdinalIgnoreCase) < 0 && HasExactBody(bodyBytes, fullSample);
                    ov.OutroBgFileProvider = () => (vidFile, "");
                    RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                    var fallbackMime = stCode == 200 && hText.IndexOf("Content-Type: video/mp4", StringComparison.OrdinalIgnoreCase) >= 0;
                    ov.OutroBgFileProvider = () => (vidFile, "video/mp4");
                    TestRun.Check(crlfSafe && fallbackMime, "overlay /outro-bg: Content-Type 去 CRLF 防注入、空 MIME 按扩展名兜底");

                    // 文件不锁死：流式请求完成后立即移动与替换成功
                    var movedPath = vidFile + ".moved";
                    var movedOk = false;
                    try
                    {
                        File.Move(vidFile, movedPath);
                        File.Move(movedPath, vidFile);
                        movedOk = File.Exists(vidFile) && File.ReadAllBytes(vidFile).Length == 16;
                    }
                    catch { movedOk = false; }
                    TestRun.Check(movedOk, "overlay /outro-bg video: Range 读取后文件句柄立即释放不锁死（可重命名往返）");

                    // RB-L5: 并发 10 路回环 Range 读取全部精确返回对应字节，随后文件仍可立即重命名（无句柄残留）
                    var concOk = true;
                    var concTasks = new System.Threading.Tasks.Task<bool>[10];
                    for (var ti = 0; ti < concTasks.Length; ti++)
                    {
                        var idx = ti; // 0..9
                        concTasks[ti] = System.Threading.Tasks.Task.Run(() =>
                        {
                            int sc; string ht; byte[] bd;
                            RawHttpBytes(port, "GET /outro-bg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nRange: bytes=" + idx + "-" + (idx + 1) + "\r\nConnection: close\r\n\r\n", out sc, out ht, out bd);
                            var expect = new[] { sample[idx], sample[idx + 1] };
                            return sc == 206 && HasExactBody(bd, expect);
                        });
                    }
                    try { System.Threading.Tasks.Task.WaitAll(concTasks, 8000); } catch { concOk = false; }
                    for (var ti = 0; ti < concTasks.Length; ti++) if (!concTasks[ti].IsCompleted || !concTasks[ti].Result) concOk = false;
                    try { var m2 = vidFile + ".m2"; File.Move(vidFile, m2); File.Move(m2, vidFile); }
                    catch { concOk = false; }
                    TestRun.Check(concOk, "overlay /outro-bg video: 10 路并发 Range 精确 206 字节、完成后文件可立即重命名");

                    // RA-M2: /outro-video-error 参数白名单 + nonce/code 去重 + Host/方法限制
                    var errCbCount = 0;
                    var lastErrCode = 0;
                    ov.OutroBgVideoError = code => { Interlocked.Increment(ref errCbCount); lastErrCode = code; };
                    try
                    {
                        RawHttpBytes(port, "GET /outro-video-error?n=5&c=3 HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                        var firstOk = stCode == 200 && errCbCount == 1 && lastErrCode == 3;
                        RawHttpBytes(port, "GET /outro-video-error?n=5&c=3 HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                        var dedupOk = stCode == 200 && errCbCount == 1;
                        RawHttpBytes(port, "GET /outro-video-error?n=5&c=4 HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                        var diffCodeOk = stCode == 200 && errCbCount == 2 && lastErrCode == 4;
                        var badParamOk = true;
                        foreach (var q in new[] { "n=5&c=1", "n=5&c=9", "n=5&c=abc", "n=5", "c=2.5" })
                        {
                            RawHttpBytes(port, "GET /outro-video-error?" + q + " HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                            if (stCode != 400) badParamOk = false;
                        }
                        RawHttpBytes(port, "POST /outro-video-error?n=5&c=2 HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nContent-Length: 0\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                        var postBlocked = stCode == 405;
                        RawHttpBytes(port, "GET /outro-video-error?n=5&c=2 HTTP/1.1\r\nHost: evil.example\r\nConnection: close\r\n\r\n", out stCode, out hText, out bodyBytes);
                        var hostBlocked = stCode == 403;
                        TestRun.Check(firstOk && dedupOk && diffCodeOk && badParamOk && postBlocked && hostBlocked && errCbCount == 2,
                            "overlay /outro-video-error: 2-4 整数校验、nonce+code 去重、400/405/403 拒绝且零回调");
                    }
                    finally
                    {
                        ov.OutroBgVideoError = null;
                    }
                }
                finally
                {
                    ov.OutroBgFileProvider = null;
                    try { if (File.Exists(vidFile)) File.Delete(vidFile); } catch { }
                }
            }

            TestOutroCssAndHttpFixes();
        }

        private static string FirstCssRule(string page, string selectorWithBrace)
        {
            var idx = page.IndexOf(selectorWithBrace, StringComparison.Ordinal);
            if (idx < 0) return "";
            var end = page.IndexOf('}', idx);
            return end > idx ? page.Substring(idx, end - idx) : "";
        }

        private static void TestOutroCssAndHttpFixes()
        {
            var oh = OverlayServer.PageHtml;
            var r5 = FirstCssRule(oh, ".ot5-dm-row{");
            TestRun.Check(r5.Contains("padding:0 10px") && r5.Contains("border-top:7px solid transparent") && r5.Contains("border-bottom:7px solid transparent") &&
                          !r5.Contains("padding:7px 10px") && r5.Contains("border-left:2.5px solid"),
                "outro css: 风格5弹幕行垂直透明 border 替代 padding 且保留左侧酒红描边");
            var r3 = FirstCssRule(oh, ".ot3-dm-row{");
            TestRun.Check(r3.Contains("padding:0 11px") && r3.Contains("border-bottom:7px solid transparent"), "outro css: 风格3弹幕行垂直透明 border 防露字");
            var r4 = FirstCssRule(oh, ".ot4-note{");
            TestRun.Check(r4.Contains("border-bottom:11px solid transparent") && r4.Contains("box-shadow") && r4.Contains("255,255,255,.9"), "outro css: 明信片弹幕防露字且保留白色描边视觉");

            var rw = FirstCssRule(oh, ".ot5-scroll-wrap{");
            TestRun.Check(rw.Contains("aspect-ratio:551 / 860") && FirstCssRule(oh, ".ot5-scroll-inner{").Contains("top:21.8%"),
                "outro css: 羊皮卷按 551:860 原比例显示不拉伸火漆印，内容区位于火漆印下方安全区");
            TestRun.Check(oh.Contains(".ot1-closed-glow::before") && oh.Contains(".ot1-closed-glow::after") &&
                          oh.Contains("#outroOverlay[data-curtain=\"closed\"] .ot1-curtain-l{transform:translateX(12%);}"),
                "outro css: 闭合幕布无缝绒布层就位且帘体 transform 过渡几何保持不变");
            TestRun.Check(oh.Contains("#outroOverlay.has-custom-bg[data-ostyle=\"1\"] .ot1-vignette") &&
                          oh.Contains("#outroOverlay.has-custom-bg[data-ostyle=\"1\"] .ot1-dm-row") &&
                          oh.Contains("#outroOverlay.has-custom-bg[data-ostyle=\"0\"] #outroBgScrim"),
                "outro css: 自定义亮背景下风格 1/0 压暗与弹幕胶囊对比度规则齐全");
            TestRun.Check(oh.Contains(".ot5-mtag{font-size:10px;letter-spacing:.3px;}") && oh.Contains(".ot5-mtag>span{white-space:nowrap;}"),
                "outro css: 720p 留音匣标题紧凑字距防孤字换行");

            TestRun.Check(OverlayState.PageVersion == 30, "outro pageVersion: 已升至 30");
            var outroUrlCount = 0;
            var allOutroAssetVerOk = true;
            var outroPathToken = "/assets/outro/";
            for (var uIdx = oh.IndexOf(outroPathToken, StringComparison.Ordinal); uIdx >= 0;
                 uIdx = oh.IndexOf(outroPathToken, uIdx + outroPathToken.Length, StringComparison.Ordinal))
            {
                var qMark = oh.IndexOf("?v=", uIdx, StringComparison.Ordinal);
                var closeSq = oh.IndexOf('\'', uIdx); var closeDq = oh.IndexOf('"', uIdx);
                var closeQuote = closeSq < 0 ? closeDq : (closeDq < 0 ? closeSq : Math.Min(closeSq, closeDq));
                outroUrlCount++;
                if (qMark < 0 || (closeQuote >= 0 && qMark > closeQuote)) { allOutroAssetVerOk = false; continue; }
                var ns = qMark + 3; var ne = ns;
                while (ne < oh.Length && char.IsDigit(oh[ne])) ne++;
                if (oh.Substring(ns, ne - ns) != OverlayState.PageVersion.ToString()) allOutroAssetVerOk = false;
            }
            TestRun.Check(outroUrlCount == 26 && allOutroAssetVerOk &&
                          oh.Contains("'/lyrics/state?v=" + OverlayState.PageVersion + "'") &&
                          oh.Contains("st.pageVersion !== " + OverlayState.PageVersion) &&
                          !oh.Contains("?v=24") && !oh.Contains("?v=25") && !oh.Contains("?v=26") && !oh.Contains("?v=27") && !oh.Contains("?v=28") && !oh.Contains("?v=29"),
                "outro pageVersion: 全部 26 处美术 URL、OW 接口与握手缓存参数都等于当前 PageVersion 且无 v24–v29 旧残留 (count=" + outroUrlCount + ")");
            // RC-M3 / v1.12.8 返修自包含纯字符串断言（零磁盘读取，干净目录单文件可运行）
            Func<string, System.Collections.Generic.List<string>> parseOutroStyles = (src) =>
            {
                var tag = "var OUTRO_STYLES = [";
                var i0 = src.IndexOf(tag, StringComparison.Ordinal);
                var list = new System.Collections.Generic.List<string>();
                if (i0 < 0) return list;
                var i1 = src.IndexOf("];", i0, StringComparison.Ordinal);
                if (i1 < 0) return list;
                var body = src.Substring(i0 + tag.Length, i1 - i0 - tag.Length);
                foreach (System.Text.RegularExpressions.Match m in
                         System.Text.RegularExpressions.Regex.Matches(body, "'([^']*)'"))
                    list.Add(m.Groups[1].Value);
                return list;
            };
            var h5Styles = parseOutroStyles(RemoteControlServer.PageHtml);
            var h5OrderOk = h5Styles.Count == OutroPolicy.OutroStyleCount && h5Styles.Count == 10;
            for (var si = 0; h5OrderOk && si < OutroPolicy.OutroStyleCount; si++)
                if (h5Styles[si] != OutroPolicy.OutroStyleLabel(si)) h5OrderOk = false;
            TestRun.Check(h5OrderOk, "remote H5: OUTRO_STYLES 数组长度与顺序与 OutroStyleLabel(0..9) 逐项全等");

            var cssPairs = new System.Collections.Generic.HashSet<string>();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                         oh, @"#outroOverlay\[data-ostyle=""(\d+)""\]\s+\.o-theme\[data-ot=""(\d+)""\]"))
                cssPairs.Add(m.Groups[1].Value + "->" + m.Groups[2].Value);
            var expectedCssPairs = new System.Collections.Generic.HashSet<string>();
            for (var ci = 0; ci < OutroPolicy.OutroStyleCount; ci++) expectedCssPairs.Add(ci + "->" + ci);
            TestRun.Check(cssPairs.SetEquals(expectedCssPairs), "outro css: data-ostyle 0-9 与 data-ot 0-9 显隐选择器一一对应且 10 组齐全");

            var refOutroFiles = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                         oh, @"/assets/outro/([A-Za-z0-9._-]+)\?v=\d+"))
                refOutroFiles.Add(m.Groups[1].Value);
            var expectedOutroFiles = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "theater-bg.jpg", "theater-curtain.jpg", "hearth-cabin-bg.jpg", "hearth-fireplace.png",
                "hearth-parchment.png", "hearth-musicbox.jpg", "marble-gold-bg.jpg", "marble-relief-disc.jpg",
                "cyber-rain-bg.jpg", "cyber-deck-stage.jpg", "summer-engawa-bg.jpg", "summer-mint-radio.jpg",
                "catcafe-bg.jpg", "cat-orange.png", "cat-ragdoll.png", "cat-calico.png",
                "cat-siamese.png", "cat-british.png", "cat-tuxedo.png",
                "cat-orange-anim.png", "cat-ragdoll-anim.png", "cat-calico-anim.png",
                "cat-siamese-anim.png", "cat-british-anim.png", "cat-tuxedo-anim.png"
            };
            TestRun.Check(refOutroFiles.SetEquals(expectedOutroFiles), "outro H5: 引用的 /assets/outro 文件名集合精确等于 25 个预期美术文件");

            var siCount = 0;
            for (var siPos = oh.IndexOf("setInterval(", StringComparison.Ordinal); siPos >= 0;
                 siPos = oh.IndexOf("setInterval(", siPos + 11, StringComparison.Ordinal)) siCount++;
            TestRun.Check(siCount == 1 && !oh.Contains("setInterval(stepCatCafe") &&
                          !oh.Contains("catCafeTimer") && !oh.Contains("catCafeStartTout") && !oh.Contains("catCafeTouts"),
                "outro lifecycle: 主页面 setInterval 仅保留基线 400ms 轮询 1 处，猫咖零新增 setInterval/定时器链");

            var catBlockStart = oh.IndexOf("// 风格 9 治愈猫咖", StringComparison.Ordinal);
            var catBlockEnd = catBlockStart >= 0 ? oh.IndexOf("var outroDmSigs={};", catBlockStart, StringComparison.Ordinal) : -1;
            var catBlock = (catBlockStart >= 0 && catBlockEnd > catBlockStart) ? oh.Substring(catBlockStart, catBlockEnd - catBlockStart) : "";
            TestRun.Check(catBlock.Length > 1000 && catBlock.IndexOf("setTimeout", StringComparison.Ordinal) < 0 &&
                          catBlock.IndexOf("setInterval", StringComparison.Ordinal) < 0,
                "outro lifecycle: 猫咖编排块内零 setInterval 零 setTimeout 字面调用");

            var hiddenRefCount = 0;
            for (var hp = catBlock.IndexOf("document.hidden", StringComparison.Ordinal); hp >= 0;
                 hp = catBlock.IndexOf("document.hidden", hp + 14, StringComparison.Ordinal)) hiddenRefCount++;
            TestRun.Check(oh.Contains("catCafeRunning") && oh.Contains("catCafeRendered") && oh.Contains("catCafeEpoch") &&
                          oh.Contains("catNextStepAt") && oh.Contains("visibilitychange") &&
                          oh.Contains("if(catCafeRunning || document.hidden) return;") &&
                          oh.Contains("if(!catCafeRunning && !catCafeRendered) return;") &&
                          catBlock.IndexOf("if(document.hidden) return;", StringComparison.Ordinal) < 0 &&
                          hiddenRefCount == 2 &&
                          catBlock.IndexOf("catCafeBusy || document.hidden", StringComparison.Ordinal) >= 0 &&
                          oh.Contains("catNextStepAt=Date.now()+10500;"),
                "outro lifecycle: running/rendered/epoch 状态机、hidden 仅在两个外层守卫出现、可见性切换清理与轮询时间戳节拍齐备");

            var afPos = oh.IndexOf("applyFrameAt(0);", StringComparison.Ordinal);
            var apPos = afPos >= 0 ? oh.IndexOf("stage.appendChild(actor);", afPos, StringComparison.Ordinal) : -1;
            TestRun.Check(afPos > 0 && apPos > afPos && oh.Contains("var tVal=applyFrameAt(ts-t0);") &&
                          oh.Contains("var ri=catCafeRafs.indexOf(rafId); if(ri>=0) catCafeRafs.splice(ri,1);") &&
                          oh.Contains("cancelAnimationFrame(catCafeRafs[r])") &&
                          oh.IndexOf("myEpoch!==catCafeEpoch", StringComparison.Ordinal) >= 0,
                "outro lifecycle: 在飞 rAF 句柄入口 splice 有界追踪、stop 取消与 epoch 失效保护");

            var faPos = oh.IndexOf("function finishA(){", StringComparison.Ordinal);
            var faRender = faPos >= 0 ? oh.IndexOf("renderCatSpot(toSpot, CAT_BREEDS[bA], CAT_ACTS[actA]);", faPos, StringComparison.Ordinal) : -1;
            var faShow = faRender >= 0 ? oh.IndexOf("setSpotHidden(toSpot, false);", faRender, StringComparison.Ordinal) : -1;
            var faDone = faShow >= 0 ? oh.IndexOf("doneA=true; releaseLock();", faShow, StringComparison.Ordinal) : -1;
            var fnPos = oh.IndexOf("function finishNew(){", StringComparison.Ordinal);
            var fnRender = fnPos >= 0 ? oh.IndexOf("renderCatSpot(targetSpot, CAT_BREEDS[newB], CAT_ACTS[newAct]);", fnPos, StringComparison.Ordinal) : -1;
            var fnShow = fnRender >= 0 ? oh.IndexOf("setSpotHidden(targetSpot, false);", fnRender, StringComparison.Ordinal) : -1;
            var fnDone = fnShow >= 0 ? oh.IndexOf("doneNew=true; releaseLock();", fnShow, StringComparison.Ordinal) : -1;
            TestRun.Check(oh.Contains("if(doneA && doneB && catCafeRunning && myEpoch===catCafeEpoch) catCafeBusy=false;") &&
                          oh.Contains("if(doneNew && doneOld && catCafeRunning && myEpoch===catCafeEpoch) catCafeBusy=false;") &&
                          faPos >= 0 && faRender > faPos && faShow > faRender && faDone > faShow && (faDone - faPos) < 500 &&
                          fnPos >= 0 && fnRender > fnPos && fnShow > fnRender && fnDone > fnShow && (fnDone - fnPos) < 500 &&
                          !oh.Contains("if(done<2) return"),
                "outro lifecycle: 单猫落地各自立即还原坑位，done 计数只释放 busy 锁不延迟显示（RA-H2）");

            TestRun.Check(oh.Contains(".ot9-stage{position:absolute;inset:0;z-index:2;") &&
                          oh.Contains("planCatRoute") && oh.Contains("validateCatPair") &&
                          oh.Contains("getCatStaticSpotRects(fromSpot, toSpot)") &&
                          oh.Contains("var side=(targetSpot===0 || targetSpot===1) ? -1 : 1;") &&
                          oh.Contains("runEnterDisplaceMove(3);") && oh.Contains("runEnterDisplaceMove(2);") &&
                          !oh.Contains("getExitBox") && !oh.Contains("runEnterDisplaceMove(2, -1)"),
                "outro motion: 演员层 z-index 低于卡片、可见性图绕障与逐时刻防穿模校验、同侧进退与坑位侧自动判定（RA-H3/RA-H4）");

            TestRun.Check(oh.Contains("catBreedCursor") && oh.Contains("catBreedCursor=(newB+1)%CAT_BREEDS.length;") &&
                          oh.Contains("pool.indexOf(cand)>=0"),
                "outro breed rotation: 替补品种独立循环游标在池内公平轮换（RB-L3）");

            TestRun.Check(oh.Contains(".ot6-medallion img,.ot7-cov img,.ot8-rcov img,.ot9-dcov img{display:none;}") &&
                          oh.Contains(".ot6-medallion img.ok,.ot7-cov img.ok,.ot8-rcov img.ok,.ot9-dcov img.ok{display:block;}"),
                "outro cover: 风格 6-9 封面 img 接入 .ok 显隐门槛（无封面/404/坏字节不显示破图，RA-M1）");

            TestRun.Check(oh.Contains(".ot6-dm-row{flex-shrink:0;padding:8px 12px 0 12px;border-bottom:8px solid transparent;") &&
                          oh.Contains(".ot7-dm-row{flex-shrink:0;padding:8px 11px 0 11px;border-bottom:8px solid transparent;") &&
                          oh.Contains(".ot8-dm-row{flex-shrink:0;padding:8px 12px 0 12px;border-bottom:8px solid transparent;") &&
                          oh.Contains(".ot9-dm-row{position:relative;flex-shrink:0;padding:11px 12px 0 14px;border-bottom:9px solid transparent;"),
                "outro css: 风格 6-9 弹幕行底部改透明下边框消除 line-clamp 第 3 行露字（RA-H1）");

            TestRun.Check(oh.Contains("var sig='h'+Math.floor(availH)+'|'") &&
                          oh.Contains("var sg='vh'+window.innerHeight+'|c'+oComp+'|s'+oStyleAttr+'|'") &&
                          oh.Contains("h.removeChild(h.firstChild)") && oh.Contains("h.removeChild(h.lastChild)") && !oh.Contains("h.style.maxHeight=mhTxt"),
                "outro list budget: 弹幕与队列可用高度入签名并按整行预算裁剪（RA-M3）");

            TestRun.Check(oh.Contains("@keyframes ot7RainA") && oh.Contains("@keyframes ot7RainB") &&
                          oh.Contains("animation:ot7RainA 1.55s linear infinite") && oh.Contains("animation:ot7RainB 1.55s linear infinite") && oh.Contains("inset:-440px -100px") &&
                          !oh.Contains("ot7Rain 1.55s linear infinite") &&
                          oh.Contains("#outroOverlay.has-custom-bg .ot7-rain{opacity:0;}") &&
                          oh.Contains("#outroOverlay.has-custom-bg .ot7-rain::before,#outroOverlay.has-custom-bg .ot7-rain::after{animation-play-state:paused;}"),
                "outro perf: 雨幕 transform 双伪元素动画且自定义背景下雨层隐藏暂停（RC-L2）");

            TestRun.Check(oh.Contains("odmcnt:outroOverlay.querySelectorAll('.js-odmcnt')") &&
                          oh.Contains("setArrTxt(stc.odmcnt, String(dms.length))") &&
                          oh.Contains("if(outroOverlay.className!=='') outroOverlay.className='';") &&
                          oh.Contains("im.onerror=function(){ im.style.visibility='hidden'; };"),
                "outro dom: 弹幕徽标走 outroStatics 缓存差分写、非下播 className 幂等与静态美术失败隐藏（RB-L5/RC-M2/RA-L4）");

            TestRun.Check(!oh.Contains("ot9-cat-tag") && !oh.Contains("tagBottomPx") && !oh.Contains("catTagLocalTable"),
                "outro cat label: 猫咪上下品种/动作文字标签按设计全部移除（仅保留纯立绘与动作图集，无动作说明不一致）");

            TestRun.Check(!OutroPolicy.ShouldClearCurtainFeedback(true, "影院幕布已拉开") &&
                          OutroPolicy.ShouldClearCurtainFeedback(false, "影院幕布已合上（平滑过渡动画）") &&
                          OutroPolicy.ShouldClearCurtainFeedback(false, "影院幕布已设为拉开，开启「复古影院」下播画面后生效") &&
                          !OutroPolicy.ShouldClearCurtainFeedback(false, "✓ 已保存下播感谢设置") &&
                          !OutroPolicy.ShouldClearCurtainFeedback(false, "") &&
                          !OutroPolicy.ShouldClearCurtainFeedback(false, null),
                "outro settings: 切离风格 1 仅清理幕布专属反馈文案且不误清保存反馈（RB-L4）");

            TestRun.Check(OverlayServer.OutroAssetPath(" theater-bg.jpg") == null && OverlayServer.OutroAssetPath("theater-bg.jpg ") == null &&
                          OverlayServer.OutroAssetPath("\ttheater-bg.jpg") == null && OverlayServer.OutroAssetPath("theater-bg.jpg\t") == null &&
                          OverlayServer.OutroAssetPath("theater-bg.jpg") != null,
                "outro path: 首尾空白/TAB 文件名拒绝不 Trim 规范化");

            var cacheField = typeof(OverlayServer).GetField("AssetCache", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var cacheDict = cacheField != null ? cacheField.GetValue(null) as System.Collections.IDictionary : null;
            var probeKey = "zz-probe-cachekey-9f3a1c71.png";
            var caseInsensitive = false;
            if (cacheDict != null)
            {
                try
                {
                    cacheDict.Remove(probeKey);
                    cacheDict.Add(probeKey, new byte[1]);
                    caseInsensitive = cacheDict.Contains(probeKey.ToUpperInvariant()) && !cacheDict.Contains("zz-other-key-77.png");
                }
                catch { }
                finally { try { cacheDict.Remove(probeKey); } catch { } }
            }
            TestRun.Check(caseInsensitive,
                "outro AssetCache: 缓存键大小写不敏感（公开 IDictionary 探针验证后已清理探针键）");

            using (var ov2 = new OverlayServer(() => new OverlayState()))
            {
                TestRun.Check(ov2.Start(FindFreeLoopbackPort()), "outro http: 随机回环端口启动成功");
                var port = ov2.Port;
                int st;
                string hText;
                byte[] body;

                RawHttpBytes(port, "GET /assets/outro/theater-bg.jpg HTTP/1.1\r\nHost: \r\nConnection: close\r\n\r\n", out st, out hText, out body);
                TestRun.Check(st == 403, "outro http: 空 Host 请求 /assets/outro 返回 403");
                RawHttpBytes(port, "GET /assets/outro/theater-bg.jpg HTTP/1.1\r\nConnection: close\r\n\r\n", out st, out hText, out body);
                TestRun.Check(st == 403, "outro http: 省略 Host 请求 /assets/outro 返回 403");
                RawHttpBytes(port, "GET /assets/outro/\ttheater-bg.jpg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n", out st, out hText, out body);
                TestRun.Check(st == 404, "outro http: 文件名含首尾 TAB 返回 404");
                RawHttpBytes(port, "GET /assets/outro/definitely-missing-xyz.jpg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nConnection: close\r\n\r\n", out st, out hText, out body);
                TestRun.Check(st == 404 && hText.IndexOf("X-Content-Type-Options: nosniff", StringComparison.OrdinalIgnoreCase) >= 0 && hText.IndexOf("no-store", StringComparison.OrdinalIgnoreCase) >= 0,
                    "outro http: 不存在资源干净 404 + nosniff + no-store");

                var sw = System.Diagnostics.Stopwatch.StartNew();
                RawHttpBytes(port, "POST /assets/outro/theater-bg.jpg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nContent-Length: 11\r\nConnection: close\r\n\r\nhello-world", out st, out hText, out body);
                var postMs = sw.ElapsedMilliseconds;
                TestRun.Check(st == 405 && postMs < 2000, "outro http: POST 携带 11B body 单次写入立即回 405（不卡读超时）");

                sw.Restart();
                RawHttpBytes(port, "PUT /assets/outro/theater-bg.jpg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nContent-Length: 11\r\nConnection: close\r\n\r\nhello-world", out st, out hText, out body);
                var putMs = sw.ElapsedMilliseconds;
                TestRun.Check(st == 405 && putMs < 2000, "outro http: PUT 携带 11B body 单次写入立即回 405");

                sw.Restart();
                RawHttpBytes(port, "GET /assets/outro/theater-bg.jpg HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\nContent-Length: 5\r\nConnection: close\r\n\r\n12345", out st, out hText, out body);
                var getMs = sw.ElapsedMilliseconds;
                TestRun.Check((st == 200 || st == 404) && getMs < 2000, "outro http: GET 携带 5B body 及时返回干净 HTTP 状态");

                RawHttpBytes(port, "GET /state HTTP/1.1\r\nConnection: close\r\n\r\n", out st, out hText, out body);
                TestRun.Check(st == 200, "outro http: 非 /assets/outro 路由无 Host HTTP/1.0 兼容保持 200");
            }
        }


        private static int FindFreeLoopbackPort()
        {
            var l = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            l.Start();
            try { return ((System.Net.IPEndPoint)l.LocalEndpoint).Port; }
            finally { l.Stop(); }
        }

        private static bool HasExactBody(byte[] actual, byte[] expected)
        {
            if (actual == null || expected == null || actual.Length != expected.Length) return false;
            for (var i = 0; i < actual.Length; i++) if (actual[i] != expected[i]) return false;
            return true;
        }

        private static int IndexOfDoubleCrlf(byte[] buf, int len)
        {
            for (var i = 0; i + 3 < len; i++)
            {
                if (buf[i] == 13 && buf[i + 1] == 10 && buf[i + 2] == 13 && buf[i + 3] == 10) return i;
            }
            return -1;
        }

        private static int ParseContentLength(string header)
        {
            foreach (var rawLine in header.Split(new[] { "\r\n" }, StringSplitOptions.None))
            {
                if (rawLine.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                {
                    int v;
                    if (int.TryParse(rawLine.Substring(15).Trim(), out v)) return v;
                }
            }
            return -1;
        }

        private static void RawHttpBytes(int port, string request, out int status, out string headerText, out byte[] body)
        {
            using (var c = new TcpClient("127.0.0.1", port))
            {
                c.ReceiveTimeout = 5000;
                c.SendTimeout = 5000;
                using (var s = c.GetStream())
                {
                    s.ReadTimeout = 5000;
                    s.WriteTimeout = 5000;
                    var rb = Encoding.ASCII.GetBytes(request);
                    s.Write(rb, 0, rb.Length);
                    var buf = new MemoryStream();
                    var tmp = new byte[8192];
                    var headerEnd = -1;
                    while (headerEnd < 0)
                    {
                        var n = s.Read(tmp, 0, tmp.Length);
                        if (n <= 0) break;
                        buf.Write(tmp, 0, n);
                        headerEnd = IndexOfDoubleCrlf(buf.GetBuffer(), (int)buf.Length);
                    }
                    var all = buf.ToArray();
                    if (headerEnd < 0)
                    {
                        status = 0;
                        headerText = Encoding.ASCII.GetString(all);
                        body = new byte[0];
                        return;
                    }
                    headerText = Encoding.ASCII.GetString(all, 0, headerEnd);
                    var firstLineEnd = headerText.IndexOf("\r\n");
                    var firstLine = firstLineEnd >= 0 ? headerText.Substring(0, firstLineEnd) : headerText;
                    var parts = firstLine.Split(' ');
                    int sc;
                    status = parts.Length >= 2 && int.TryParse(parts[1], out sc) ? sc : 0;
                    var isHead = request.StartsWith("HEAD ", StringComparison.OrdinalIgnoreCase);
                    var contentLength = isHead ? 0 : ParseContentLength(headerText);
                    var bodyStart = headerEnd + 4;
                    var have = Math.Max(0, all.Length - bodyStart);
                    using (var ms = new MemoryStream())
                    {
                        if (have > 0) ms.Write(all, bodyStart, have);
                        var expected = contentLength >= 0 ? contentLength : int.MaxValue;
                        while (ms.Length < expected)
                        {
                            var want = (int)Math.Min(tmp.Length, expected - ms.Length);
                            var n = 0;
                            try { n = s.Read(tmp, 0, want); }
                            catch (Exception) { break; }
                            if (n <= 0) break;
                            ms.Write(tmp, 0, n);
                            if (contentLength < 0 && ms.Length >= have) break;
                        }
                        body = ms.ToArray();
                    }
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
