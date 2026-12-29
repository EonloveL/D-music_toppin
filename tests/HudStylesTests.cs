using System;
using System.Collections.Generic;
using System.Drawing;

namespace MusicToppin.Tests
{
    internal static class HudStylesTests
    {
        public static void Run()
        {
            Console.WriteLine("== 8 款新播放器样式元数据与叠加层校验 ==");

            TestRun.Check(HudStyleInfo.StyleCount == 13 && HudStyleInfo.MaxStyle == 12, "style: 总共 13 种样式 (0–12)");
            TestRun.Check(HudStyleInfo.Clamp(-1) == 0 && HudStyleInfo.Clamp(99) == 12 && HudStyleInfo.Clamp(7) == 7, "style: Clamp 边界正确");

            var allNamesOk = true;
            for (var i = 0; i <= HudStyleInfo.MaxStyle; i++)
            {
                if (string.IsNullOrWhiteSpace(HudStyleInfo.GetName(i))) allNamesOk = false;
            }
            TestRun.Check(allNamesOk, "style: 0–12 全部有中文名称");
            TestRun.Check(HudStyleInfo.GetName(-5) == HudStyleInfo.GetName(0) && HudStyleInfo.GetName(99) == HudStyleInfo.GetName(12),
                "style: GetName 越界按 Clamp 处理");
            var copyNames = HudStyleInfo.AllNames();
            copyNames[0] = "修改测试";
            TestRun.Check(HudStyleInfo.GetName(0) == "击杀播报", "style: AllNames 返回副本不污染内部数组");

            TestRun.Check(HudStyleInfo.IsBrowserOnly(3) && !HudStyleInfo.IsBrowserOnly(5) && !HudStyleInfo.IsBrowserOnly(12), "style: 仅样式 3 为浏览器专属");
            TestRun.Check(HudStyleInfo.NeedsCover(4) && HudStyleInfo.NeedsCover(5) && HudStyleInfo.NeedsCover(6) && HudStyleInfo.NeedsCover(9), "style: 4/5/6/9 绘制封面");
            TestRun.Check(!HudStyleInfo.NeedsCover(7) && !HudStyleInfo.NeedsCover(10) && !HudStyleInfo.NeedsCover(11), "style: 7/8/10/11/12 不绘制封面");
            TestRun.Check(HudStyleInfo.HasBuiltInLyrics(5) && HudStyleInfo.HasBuiltInLyrics(12) && !HudStyleInfo.HasBuiltInLyrics(4), "style: 5–12 内置歌词");

            var flagsOk = true;
            for (var s = 0; s <= 12; s++)
            {
                bool compact, ring, vinyl;
                HudStyleInfo.GetFlags(s, out compact, out ring, out vinyl);
                if (compact != (s == 1) || ring != (s == 2) || vinyl != (s == 4)) flagsOk = false;
            }
            TestRun.Check(flagsOk, "style: 0–12 GetFlags 与标志组合唯一一致（防启动回退）");
            TestRun.Check(HudStyleInfo.HasMotionBars(6) && HudStyleInfo.HasMotionBars(10) && HudStyleInfo.HasMotionBars(12) &&
                          !HudStyleInfo.HasMotionBars(5) && !HudStyleInfo.HasMotionBars(7) && !HudStyleInfo.HasMotionBars(11),
                "style: 音浪柱样式集合精确为 6/10/12");

            TestRun.Check(HudStyleInfo.ShouldLoadLocalLyrics(5, false, false, false) &&
                          HudStyleInfo.ShouldLoadLocalLyrics(12, false, false, false) &&
                          HudStyleInfo.ShouldLoadLocalLyrics(3, false, false, false),
                "lyrics local: 样式 3/5–12 桌面-only 也拉本地歌词");
            TestRun.Check(HudStyleInfo.ShouldLoadLocalLyrics(0, true, true, false) &&
                          !HudStyleInfo.ShouldLoadLocalLyrics(0, false, true, false) &&
                          !HudStyleInfo.ShouldLoadLocalLyrics(1, true, true, false) &&
                          HudStyleInfo.ShouldLoadLocalLyrics(1, false, false, true),
                "lyrics local: 经典样式矩阵与本地/任务栏开关一致");

            // FillLyrics 边界
            var snap = new LyricsSnapshot();
            snap.Lines.Add(new LyricLine { Time = TimeSpan.FromSeconds(10), Text = "第一句" });
            snap.Lines.Add(new LyricLine { Time = TimeSpan.FromSeconds(10), Text = "同秒副行" });
            snap.Lines.Add(new LyricLine { Time = TimeSpan.FromSeconds(20), Text = "第二句" });
            string cur, nxt;
            float prog;
            HudStyleInfo.FillLyrics(snap, TimeSpan.FromSeconds(15), true, false, out cur, out nxt, out prog);
            TestRun.Check(cur == "同秒副行" && nxt == "第二句" && prog > 0.45f && prog < 0.55f, "lyrics: FillLyrics 句间进度与同秒处理");

            HudStyleInfo.FillLyrics(snap, TimeSpan.FromSeconds(2), true, false, out cur, out nxt, out prog);
            TestRun.Check(cur == "" && nxt == "第一句" && prog == 0f, "lyrics: 开场前仅预显第一句");
            HudStyleInfo.FillLyrics(snap, TimeSpan.FromSeconds(120), true, false, out cur, out nxt, out prog);
            TestRun.Check(cur == "第二句" && prog == 1f, "lyrics: 末行 6 秒后进度封顶为 1");
            HudStyleInfo.FillLyrics(snap, TimeSpan.FromSeconds(0), false, false, out cur, out nxt, out prog);
            TestRun.Check(cur == "第一句" && nxt == "同秒副行", "lyrics: 无时间轴未估算时显示首行与次行（两端规则一致）");
            HudStyleInfo.FillLyrics(null, TimeSpan.FromSeconds(1), true, false, out cur, out nxt, out prog);
            TestRun.Check(cur == "" && nxt == "" && prog == 0f, "lyrics: null 快照安全返回空");

            // Remote 0–12 全量校验与名称一致
            var remoteRangeOk = true;
            for (var s = 0; s <= 12; s++)
            {
                RemoteActionInput inp;
                string err;
                if (!RemoteValidation.ParseActionBody("/api/action/style", "{\"value\":" + s + "}", out inp, out err) || inp.Style != s)
                    remoteRangeOk = false;
                var snapObj = new RemoteStateSnapshot { Style = s, StyleName = "" };
                var pj = Json.Parse(snapObj.ToJson(RemoteRole.Host));
                if (pj["controls"]["style"].AsInt != s || pj["controls"]["styleName"].AsString != HudStyleInfo.GetName(s))
                    remoteRangeOk = false;
            }
            TestRun.Check(remoteRangeOk, "remote: 样式 0–12 参数与快照名称全部一致");
            foreach (var badJson in new[] { "{\"value\":-1}", "{\"value\":13}", "{\"value\":5.5}", "{\"value\":\"5\"}" })
            {
                RemoteActionInput inp;
                string err;
                TestRun.Check(!RemoteValidation.ParseActionBody("/api/action/style", badJson, out inp, out err),
                    "remote: 非法样式参数拒绝 " + badJson);
            }
            var adminCaps = Json.Parse(new RemoteStateSnapshot().ToJson(RemoteRole.Admin));
            TestRun.Check(!adminCaps["caps"]["style"].AsBool && RemoteValidation.IsHostOnlyRoute("/api/action/style"),
                "remote: 房管/受限角色不可切换样式");

            var remoteHtml = RemoteControlServer.PageHtml;
            var arrStart = remoteHtml.IndexOf("var STYLE_NAMES = [", StringComparison.Ordinal);
            var arrEnd = arrStart >= 0 ? remoteHtml.IndexOf("];", arrStart, StringComparison.Ordinal) : -1;
            var arrText = (arrStart >= 0 && arrEnd > arrStart) ? remoteHtml.Substring(arrStart, arrEnd - arrStart) : "";
            var lastPos = -1;
            var namesOrderOk = arrText.Length > 0;
            foreach (var name in HudStyleInfo.AllNames())
            {
                var pos = arrText.IndexOf("'" + name + "'", StringComparison.Ordinal);
                if (pos <= lastPos) namesOrderOk = false;
                lastPos = pos;
            }
            TestRun.Check(namesOrderOk, "remote: H5 STYLE_NAMES 与 HudStyleInfo 顺序逐项一致");

            // OverlayState JSON 字段契约（applyExtended 消费的键真实存在）
            var st = new OverlayState
            {
                Style = 8, PlayedCount = 23, TimelineEstimated = true, LyricsEnabled = false,
                CoverNonce = 12, QueueCount = 4, Position = 12.5, Duration = 100, HasTimeline = true,
                Lines = new List<LyricLine> { new LyricLine { Time = TimeSpan.FromSeconds(10), Text = "歌词一" } }
            };
            var oj = Json.Parse(st.ToJson());
            var l0 = OverlayServer.BuildLyricsStateJson(st, new LyricsSnapshot());
            var lj = Json.Parse(l0);
            TestRun.Check(oj != null && oj["playedCount"].AsInt == 23 && oj["timelineEstimated"].AsBool &&
                          !oj["lyricsEnabled"].AsBool && oj["pageVersion"].AsInt == OverlayState.PageVersion &&
                          oj["lines"].Count == 1 &&
                          lj["playedCount"].AsInt == 23 && lj["timelineEstimated"].AsBool,
                "overlay json: playedCount/timelineEstimated/lyricsEnabled/lines 字段真实存在且值一致");

            TestRun.Check(OverlayState.PageVersion == 31, "overlay: PageVersion 已升至 31");
            var html = OverlayServer.PageHtml;
            TestRun.Check(html.Contains("st.pageVersion !== " + OverlayState.PageVersion), "overlay: 页面版本握手常量与 PageVersion 一致");
            TestRun.Check(html.Contains("'/lyrics/state?v=" + OverlayState.PageVersion + "'") && !html.Contains("/lyrics/state?v=30") && !html.Contains("/lyrics/state?v=29") && !html.Contains("/lyrics/state?v=28") && !html.Contains("/lyrics/state?v=27") && !html.Contains("/lyrics/state?v=25"),
                "overlay: /lyrics/state 接口版本精确等于 PageVersion 且无旧版残留");
            TestRun.Check(OverlayServer.VideoPageHtml.Contains("VIDEO_PAGE_VERSION=" + OverlayState.PageVersion) &&
                          !OverlayServer.VideoPageHtml.Contains("__VPV__"), "video page: VIDEO_PAGE_VERSION 与 PageVersion 一致且无占位残留");
            TestRun.Check(html.Contains("id=\"" + "extStyle\"") && html.Contains("applyExtended(st)") && html.Contains("id=\"" + "overlayToast\"") &&
                          html.Contains("hideOverlayToast()"), "overlay: 包含扩展样式渲染器与独立可见 Toast 容器");
            TestRun.Check(html.Contains("st.lyricsEnabled!==false"), "overlay: 扩展样式内置歌词受浏览器源歌词开关约束");
            TestRun.Check(html.Contains("ext-lg") && html.Contains("ext-di") && html.Contains("ext-cine") &&
                          html.Contains("ext-ed") && html.Contains("ext-karaoke") && html.Contains("ext-led") &&
                          html.Contains("ext-gb") && html.Contains("ext-vfd"), "overlay: 8 款新样式 CSS 齐全");
            TestRun.Check(html.Contains("id=\"hudLiquidRefract\"") && html.Contains("id=\"e5Bg\"") &&
                          html.Contains("ext-lg-lens") && html.Contains("url(#hudLiquidRefract)") &&
                          html.Contains("extSetCover('e5Bg', cNonce") && html.Contains("#ext5.has-cov-bg .ext-lg-lens"),
                "overlay: 样式 5 液态玻璃封面卡包含 SVG 折射滤镜、封面折射背景层与亮封面压暗层");
            TestRun.Check(html.IndexOf("-webkit-backdrop-filter", StringComparison.Ordinal) >= 0 &&
                          html.IndexOf("-webkit-backdrop-filter", StringComparison.Ordinal) < html.IndexOf("backdrop-filter:url(#hudLiquidRefract)", StringComparison.Ordinal),
                "overlay: -webkit-backdrop-filter 声明在标准 backdrop-filter 之前不覆盖折射 url()");

            // extSetCover 按单图目标 src 幂等，无跨样式共享 nonce 旧缺陷
            TestRun.Check(html.Contains("var prevState = st || lastHudSyncState;") && html.Contains("else if(lyrInDom){") && html.Contains("lyrW = lastLyrW"),
                "overlay polish: 下播传 null 恢复队列用 prevState 首选角，歌词三态 class 无冗余抖动");
            TestRun.Check(!html.Contains("extLastCoverNonce") && html.Contains("im.getAttribute('src')!==want") &&
                          html.Contains("data-cnonce") && html.Contains("im.getAttribute('data-cnonce')!==nStr"),
                "overlay: extSetCover 按 img 自身 src/nonce 判断且带迟到回调守卫，无共享 extLastCoverNonce");

            // 位置同步开关策略：全局默认关（服务端 HudPosSync 由设置决定），URL ?syncPos=0/1 优先级明确
            var supportMatrixOk = true;
            for (var s = 0; s <= HudStyleInfo.MaxStyle; s++)
            {
                if (HudStyleInfo.SupportsOverlayPositionSync(s) != (s != 3)) supportMatrixOk = false;
            }
            TestRun.Check(supportMatrixOk &&
                          !HudStyleInfo.SupportsOverlayPositionSync(-1) && !HudStyleInfo.SupportsOverlayPositionSync(13) &&
                          !HudStyleInfo.SupportsOverlayPositionSync(99) && !HudStyleInfo.SupportsOverlayPositionSync(int.MinValue),
                "pos sync: 合法 0–12（除样式 3）支持同步，越界样式与样式 3 一律不支持");

            TestRun.Check(!HudStyleInfo.ShouldSyncHudPosition(false, "", 5, false, true, 1920, 1080) &&
                          !HudStyleInfo.ShouldSyncHudPosition(false, "", 0, false, true, 1280, 720) &&
                          HudStyleInfo.ShouldSyncHudPosition(true, "", 5, false, true, 1920, 1080) &&
                          HudStyleInfo.ShouldSyncHudPosition(true, "", 4, false, true, 1280, 720) &&
                          HudStyleInfo.ShouldSyncHudPosition(true, "", 5, false, true, 1024, 600),
                "pos sync policy: 全局关默认不启用（老用户零位移），全局开仅大横屏自动启用");
            TestRun.Check(!HudStyleInfo.ShouldSyncHudPosition(true, "", 5, false, true, 800, 600) &&
                          !HudStyleInfo.ShouldSyncHudPosition(true, "", 5, false, true, 640, 360) &&
                          !HudStyleInfo.ShouldSyncHudPosition(true, "", 5, false, true, 360, 640) &&
                          !HudStyleInfo.ShouldSyncHudPosition(true, "", 5, false, true, 1280, 599) &&
                          !HudStyleInfo.ShouldSyncHudPosition(true, "", 5, false, true, 1023, 1080),
                "pos sync policy: 800×600/640×360/竖屏 360×640 等不自动启用，防误伤默认源框");
            TestRun.Check(!HudStyleInfo.ShouldSyncHudPosition(true, "0", 5, false, true, 1920, 1080) &&
                          HudStyleInfo.ShouldSyncHudPosition(false, "1", 5, false, true, 1920, 1080) &&
                          HudStyleInfo.ShouldSyncHudPosition(false, "1", 0, false, true, 800, 600) &&
                          !HudStyleInfo.ShouldSyncHudPosition(true, "1", 5, false, true, 480, 240) &&
                          !HudStyleInfo.ShouldSyncHudPosition(true, "1", 5, false, true, 640, 359) &&
                          !HudStyleInfo.ShouldSyncHudPosition(true, "1", 3, false, true, 1920, 1080) &&
                          !HudStyleInfo.ShouldSyncHudPosition(false, "1", 3, false, true, 1920, 1080) &&
                          !HudStyleInfo.ShouldSyncHudPosition(true, "", 5, true, true, 1920, 1080) &&
                          !HudStyleInfo.ShouldSyncHudPosition(true, "", 5, false, false, 1920, 1080),
                "pos sync policy: ?syncPos=0 恒优先关闭、?syncPos=1 可单源强开（样式3/下播/未显示/小源仍拒绝）");

            double nx, ny;
            HudStyleInfo.ComputeNormalizedPosition(0, 0, 388, 160, 0, 0, 1920, 1080, out nx, out ny);
            TestRun.Check(nx == 0.0 && ny == 0.0, "pos sync: 左上角归一化为 (0, 0)");
            HudStyleInfo.ComputeNormalizedPosition(1920 - 388, 1080 - 160, 388, 160, 0, 0, 1920, 1080, out nx, out ny);
            TestRun.Check(Math.Abs(nx - 1.0) < 0.0001 && Math.Abs(ny - 1.0) < 0.0001, "pos sync: 右下角归一化为 (1, 1)");
            HudStyleInfo.ComputeNormalizedPosition((1920 - 388) / 2, (1080 - 160) / 2, 388, 160, 0, 0, 1920, 1080, out nx, out ny);
            TestRun.Check(Math.Abs(nx - 0.5) < 0.001 && Math.Abs(ny - 0.5) < 0.001, "pos sync: 居中归一化为 (0.5, 0.5)");
            HudStyleInfo.ComputeNormalizedPosition(-1920, 1080 - 160, 388, 160, -1920, 0, 1920, 1080, out nx, out ny);
            TestRun.Check(nx == 0.0 && Math.Abs(ny - 1.0) < 0.0001, "pos sync: 副屏负坐标左下角归一化正确");
            HudStyleInfo.ComputeNormalizedPosition(-500, 9999, 388, 160, 0, 0, 1920, 1080, out nx, out ny);
            TestRun.Check(nx == 0.0 && ny == 1.0, "pos sync: 越界坐标夹紧至 [0, 1]");
            HudStyleInfo.ComputeNormalizedPosition(100, 100, 500, 400, 0, 0, 400, 300, out nx, out ny);
            TestRun.Check(nx == 0.5 && ny == 0.5, "pos sync: 工作区小于窗口时退化为 (0.5, 0.5)");
            HudStyleInfo.ComputeNormalizedPosition(int.MinValue, 0, 100, 100, int.MaxValue - 1000, 0, 1920, 1080, out nx, out ny);
            HudStyleInfo.ComputeNormalizedPosition(int.MaxValue, int.MaxValue, 100, 100, int.MinValue, int.MinValue, 1920, 1080, out var nx2, out var ny2);
            TestRun.Check(nx == 0.0 && nx2 == 1.0 && ny2 == 1.0, "pos sync: 极端 int.Min/Max 减法不溢出，正确夹紧到 0 或 1");

            var syncOnJson = Json.Parse(new OverlayState { Style = 5, HudPosSync = true, HudPosX = 0.825, HudPosY = 0.125 }.ToJson());
            TestRun.Check(syncOnJson["hudPosSync"].AsBool &&
                          Math.Abs(syncOnJson["hudPosX"].AsDouble - 0.825) < 0.0001 &&
                          Math.Abs(syncOnJson["hudPosY"].AsDouble - 0.125) < 0.0001,
                "pos sync json: 样式 5 正确输出 hudPosSync/X/Y");
            var owForceOff = Json.Parse(new OverlayState { Style = 3, HudPosSync = true, HudPosX = 0.2, HudPosY = 0.8 }.ToJson());
            TestRun.Check(!owForceOff["hudPosSync"].AsBool, "pos sync json: 样式 3 守望先锋强制输出 hudPosSync=false");
            var outOfRangeSyncOff = Json.Parse(new OverlayState { Style = 13, HudPosSync = true }.ToJson())["hudPosSync"].AsBool == false &&
                                    Json.Parse(new OverlayState { Style = -1, HudPosSync = true }.ToJson())["hudPosSync"].AsBool == false;
            TestRun.Check(outOfRangeSyncOff, "pos sync json: 越界 Style 不输出 hudPosSync=true");
            var nanPosJson = Json.Parse(new OverlayState { Style = 0, HudPosSync = true, HudPosX = double.NaN, HudPosY = double.PositiveInfinity }.ToJson());
            TestRun.Check(nanPosJson["hudPosX"].AsDouble == 0.5 && nanPosJson["hudPosY"].AsDouble == 0.5,
                "pos sync json: NaN/Infinity 归一化为 0.5 且不产生非法 JSON");
            var clampedPos = Json.Parse(new OverlayState { Style = 0, HudPosSync = true, HudPosX = 1.8, HudPosY = -0.3 }.ToJson());
            TestRun.Check(clampedPos["hudPosX"].AsDouble == 1.0 && clampedPos["hudPosY"].AsDouble == 0.0,
                "pos sync json: 越界 HudPosX/Y 夹紧为 1 与 0");
            TestRun.Check(html.Contains("hud-pos-sync") && html.Contains("shouldSyncHudPos") &&
                          html.Contains("applyHudSyncPosition") && html.Contains("synced-pos") &&
                          html.Contains("computeHudSyncLayout") && html.Contains("hud-pos-noanim") &&
                          html.Contains("sp === '1'") &&
                          html.Contains("body.hud-pos-sync #extStyle.on{inset:auto;left:var(--hud-left,20px);top:var(--hud-top,20px);"),
                "overlay: 包含 HUD 位置同步 CSS/JS/求解器契约（inset:auto 不覆盖 left/top，首次激活禁过渡）");

            // 纯函数同步布局求解器：大画布两两零重叠 + 视口内 + 不压卡隐藏歌词；极小拥挤视口宁可不显示歌词也不压卡
            var viewports = new[] { new { W = 1920, H = 1080 }, new { W = 1280, H = 720 }, new { W = 1024, H = 600 } };
            var cardSizes = new[] { new { W = 376, H = 175, OffX = 6, OffY = 6, ExtraB = 0.0 }, new { W = 376, H = 175, OffX = 6, OffY = 6, ExtraB = 85.0 }, new { W = 424, H = 212, OffX = 0, OffY = 0, ExtraB = 0.0 }, new { W = 422, H = 175, OffX = 0, OffY = 0, ExtraB = 0.0 } };
            var posSamples = new[] { new { X = 0.0, Y = 0.0 }, new { X = 0.5, Y = 0.5 }, new { X = 1.0, Y = 1.0 }, new { X = 1.0, Y = 0.0 }, new { X = 0.0, Y = 1.0 }, new { X = 0.2, Y = 0.64 }, new { X = 0.8, Y = 0.66 }, new { X = 0.5, Y = 0.98 } };
            var corners = new[] { "tl", "tr", "bl", "br" };
            var overlapViolations = 0;
            var boundsViolations = 0;
            var lyricSuppressions = 0;
            var solverCombos = 0;
            string firstFailDetail = "";
            foreach (var vp in viewports)
            foreach (var cs in cardSizes)
            foreach (var ps in posSamples)
            foreach (var qOn in new[] { false, true })
            foreach (var qc in corners)
            foreach (var scHVal in new[] { 0, 106, 150 })
            foreach (var tOn in new[] { false, true })
            {
                var scOn = scHVal > 0;
                var scForce = "";
                solverCombos++;
                var r = HudStyleInfo.ComputeHudSyncLayout(vp.W, vp.H, ps.X, ps.Y, cs.W, cs.H, cs.OffX, cs.OffY, cs.ExtraB,
                    true, 480, 80, scOn, 520, scHVal, scForce,
                    qOn, 368, 170, qc, tOn, 420, 31);

                var rects = new System.Collections.Generic.List<double[]>();
                rects.Add(new[] { (double)r.ContainerLeft, (double)r.ContainerTop, cs.W + 2 * cs.OffX, cs.H + cs.ExtraB + cs.OffY });
                if (r.LyricsVisible) rects.Add(new[] { (double)r.LyricsLeft, (double)r.LyricsTop, Math.Min(480.0, vp.W - 40.0), 80.0 });
                if (scOn) rects.Add(new[] { (vp.W - 520.0) / 2.0, r.ScTop ? 20.0 : vp.H - 16.0 - scHVal, 520.0, (double)scHVal });
                if (qOn) rects.Add(new[] { (double)r.QueueLeft, (double)r.QueueTop, 368.0, 170.0 });
                if (tOn) rects.Add(new[] { (double)r.ToastLeft, (double)r.ToastTop, 420.0, 31.0 });

                if (!r.LyricsVisible) lyricSuppressions++;
                for (var a = 0; a < rects.Count; a++)
                {
                    var ra = rects[a];
                    if (ra[0] < -0.01 || ra[1] < -0.01 || ra[0] + ra[2] > vp.W + 0.01 || ra[1] + ra[3] > vp.H + 0.01)
                    {
                        boundsViolations++;
                        if (firstFailDetail == "") firstFailDetail = "bounds vp=" + vp.W + "x" + vp.H + " r=" + a + " box=" + ra[0] + "," + ra[1] + "," + ra[2] + "," + ra[3];
                    }
                    for (var b = a + 1; b < rects.Count; b++)
                    {
                        var rb = rects[b];
                        var ox = Math.Min(ra[0] + ra[2], rb[0] + rb[2]) - Math.Max(ra[0], rb[0]);
                        var oy = Math.Min(ra[1] + ra[3], rb[1] + rb[3]) - Math.Max(ra[1], rb[1]);
                        if (ox > 0.5 && oy > 0.5)
                        {
                            overlapViolations++;
                            if (firstFailDetail == "") firstFailDetail = "overlap vp=" + vp.W + "x" + vp.H + " a=" + a + " b=" + b + " pos=" + ps.X + "," + ps.Y + " q=" + qOn + "/" + qc + " scH=" + scHVal + " t=" + tOn + " area=" + (ox * oy);
                        }
                    }
                }
            }
            TestRun.Check(overlapViolations == 0 && boundsViolations == 0 && lyricSuppressions == 0,
                "pos sync solver: 1024/1280/1920 大画布矩阵 " + solverCombos + " 组卡片/歌词/SC/队列/toast 两两 0 重叠、0 越界且不隐藏歌词（" + firstFailDetail + "）");

            // 极端拥挤小视口宁可隐藏歌词也不让歌词压到卡片
            var cramped = HudStyleInfo.ComputeHudSyncLayout(640, 360, 0.5, 0.5, 376, 230, 6, 6, 90, true, 480, 100,
                true, 500, 110, "", false, 368, 160, "tr", false, 360, 32);
            TestRun.Check(!cramped.LyricsVisible && cramped.CardTop >= 0 && cramped.CardTop + 230 <= 360,
                "pos sync solver: 极小拥挤视口无合法空间时抑制歌词而不把歌词硬塞进卡片");
            // 一般拥挤尺寸（含 640×360 各档位置）只要未抑制歌词，歌词与卡片/SC 也绝不重叠
            var tightOvOk = true;
            for (int ty = 0; ty <= 10; ty++)
            for (int tx = 0; tx <= 10; tx++)
            {
                var tr = HudStyleInfo.ComputeHudSyncLayout(800, 400, tx / 10.0, ty / 10.0, 376, 185, 6, 6, 0, true, 480, 80,
                    true, 500, 110, "", false, 368, 160, "tr", false, 360, 32);
                if (tr.LyricsVisible)
                {
                    double ox1 = Math.Min(tr.CardLeft + 376, tr.LyricsLeft + 480) - Math.Max(tr.CardLeft, tr.LyricsLeft);
                    double oy1 = Math.Min(tr.CardTop + 185, tr.LyricsTop + 80) - Math.Max(tr.CardTop, tr.LyricsTop);
                    if (ox1 > 0.5 && oy1 > 0.5) tightOvOk = false;
                }
            }
            TestRun.Check(tightOvOk, "pos sync solver: 800×400 拥挤源 121 位置采样中歌词一旦显示就绝不与卡片重叠");
            // 超宽歌词宽度在大画布也夹在视口内
            var wideLyr = HudStyleInfo.ComputeHudSyncLayout(1024, 600, 0.5, 0.5, 376, 180, 6, 6, 0, true, 1200, 80,
                false, 400, 100, "", false, 368, 160, "tr", false, 360, 32);
            TestRun.Check(wideLyr.LyricsLeft >= 0 && wideLyr.LyricsLeft + 984 <= 1024, "pos sync solver: 超宽 lyricWidth 在视口内夹紧");

            // 桌面浮窗 GDI+ 渲染器：样式 5 折射缓存、亮封面压暗对比度、等比不拉伸、回退与异常防御
            var sz5 = HudStylesRenderer.MeasureExtended(5, 1f, false);
            var np5 = new NowPlaying
            {
                Title = "液态玻璃测试曲目",
                Artist = "测试歌手",
                Requester = "房管",
                LyricLine = "折射一束晚霞光",
                NextLyricLine = "落在微光玻璃上",
                HasTimeline = true,
                Playing = true,
                Position = TimeSpan.FromSeconds(42),
                Duration = TimeSpan.FromSeconds(180)
            };
            using (var bmpNull = new Bitmap(sz5.Width, sz5.Height))
            using (var bmpNull2 = new Bitmap(sz5.Width, sz5.Height))
            using (var bmpCov = new Bitmap(sz5.Width, sz5.Height))
            using (var bmpA2 = new Bitmap(sz5.Width, sz5.Height))
            using (var bmpA3 = new Bitmap(sz5.Width, sz5.Height))
            using (var cov = new Bitmap(256, 256))
            using (var covB = new Bitmap(256, 256))
            using (var covWhite = new Bitmap(256, 256))
            using (var covRedCircle = new Bitmap(256, 256))
            {
                using (var cg = Graphics.FromImage(cov))
                {
                    cg.Clear(Color.FromArgb(255, 255, 128, 32));
                    using (var cb = new SolidBrush(Color.FromArgb(255, 255, 210, 80)))
                        cg.FillEllipse(cb, 48, 48, 160, 160);
                }
                using (var cg = Graphics.FromImage(covB)) cg.Clear(Color.FromArgb(255, 40, 120, 240));
                using (var cg = Graphics.FromImage(covWhite)) cg.Clear(Color.FromArgb(255, 255, 255, 255));
                using (var cg = Graphics.FromImage(covRedCircle))
                {
                    cg.Clear(Color.White);
                    using (var rb = new SolidBrush(Color.FromArgb(255, 235, 0, 0)))
                        cg.FillEllipse(rb, 88, 88, 80, 80);
                }

                RenderLg(bmpNull, np5, null, false);
                RenderLg(bmpCov, np5, cov, false);

                var diff = 0;
                for (var y = 20; y < sz5.Height - 20; y += 8)
                    for (var x = 100; x < sz5.Width - 20; x += 8)
                    {
                        var c0 = bmpNull.GetPixel(x, y);
                        var c1 = bmpCov.GetPixel(x, y);
                        if (Math.Abs(c0.R - c1.R) + Math.Abs(c0.G - c1.G) + Math.Abs(c0.B - c1.B) > 24) diff++;
                    }
                TestRun.Check(diff > 400, "hud renderer: 样式 5 封面折射背景与无封面回退大面积显著不同 (diff=" + diff + ")");

                // A→B→A 缓存切换与封面→null 切回逐像素一致（缓存键与释放正确）
                using (var tmpB = new Bitmap(sz5.Width, sz5.Height)) RenderLg(tmpB, np5, covB, false);
                RenderLg(bmpA2, np5, cov, false);
                RenderLg(bmpNull2, np5, null, false);
                TestRun.Check(MaxPixelDiff(bmpCov, bmpA2) <= 1 && MaxPixelDiff(bmpNull, bmpNull2) <= 1,
                    "hud renderer: A→B→A 与封面→无封面切回像素一致无旧缓存残留 (dA=" + MaxPixelDiff(bmpCov, bmpA2) + ", dN=" + MaxPixelDiff(bmpNull, bmpNull2) + ")");

                // ReleaseResources 连调两次后再画：可正常重建缓存且像素一致（同线程调用契约）
                HudStylesRenderer.ReleaseResources();
                HudStylesRenderer.ReleaseResources();
                RenderLg(bmpA3, np5, cov, false);
                TestRun.Check(MaxPixelDiff(bmpCov, bmpA3) <= 1, "hud renderer: ReleaseResources 幂等且重建后像素一致");

                // 绿幕模式不混入封面背景（缩略图以外区域与 null 完全一致）
                using (var gbCover = new Bitmap(sz5.Width, sz5.Height))
                using (var gbNull = new Bitmap(sz5.Width, sz5.Height))
                {
                    RenderLg(gbCover, np5, covWhite, true);
                    RenderLg(gbNull, np5, null, true);
                    var greenDiff = 0;
                    for (var y = 0; y < sz5.Height; y++)
                        for (var x = 95; x < sz5.Width; x++)
                            if (gbCover.GetPixel(x, y).ToArgb() != gbNull.GetPixel(x, y).ToArgb()) greenDiff++;
                    TestRun.Check(greenDiff == 0 && gbCover.GetPixel(2, 2).ToArgb() == Color.FromArgb(255, 0, 255, 0).ToArgb(),
                        "hud renderer: 绿幕模式封面背景零污染且外角保持纯绿 (diff=" + greenDiff + ")");
                }

                // 已 Dispose 封面防御：不抛异常、Clip 不残留、回退与 null 一致
                var dead = new Bitmap(64, 64);
                dead.Dispose();
                using (var bmpDead = new Bitmap(sz5.Width, sz5.Height))
                using (var gDead = Graphics.FromImage(bmpDead))
                {
                    var origClip = gDead.Clip.GetBounds(gDead);
                    HudStylesRenderer.DrawExtended(gDead, 5, 1f, np5, dead, sz5.Width, sz5.Height, false);
                    var afterClip = gDead.Clip.GetBounds(gDead);
                    TestRun.Check(MaxPixelDiff(bmpDead, bmpNull) <= 1 &&
                                  Math.Abs(afterClip.Width - origClip.Width) < 1 && Math.Abs(afterClip.Height - origClip.Height) < 1,
                        "hud renderer: 已释放封面走 null 回退不抛异常且 Clip 完整恢复");
                }

                // 亮白封面压暗对比度：卡片内无文字背景条（x 位于边框与缩略图/歌词之间）最大亮度对应白字对比度 >= 4.5
                using (var bmpWhiteCov = new Bitmap(sz5.Width, sz5.Height))
                {
                    RenderLg(bmpWhiteCov, np5, covWhite, false);
                    var maxL = 0.0;
                    var xStart = (int)Math.Ceiling(6f + 4f);
                    var xEnd = (int)Math.Floor(6f + 14f);
                    for (var x = xStart; x <= xEnd; x++)
                        for (var y = 18; y <= sz5.Height - 20; y++)
                        {
                            var l = RelLum(bmpWhiteCov.GetPixel(x, y));
                            if (l > maxL) maxL = l;
                        }
                    // 文字区横向背景间隙（artist 底 rY+79 与 lyric1 顶 rY+90 之间，位于缩略图底 rY+78 之下）横穿文字列采样
                    for (var x = 26; x <= sz5.Width - 26; x++)
                        for (var y = 87; y <= 89; y++)
                        {
                            var l = RelLum(bmpWhiteCov.GetPixel(x, y));
                            if (l > maxL) maxL = l;
                        }
                    var whiteContrast = (1.0 + 0.05) / (maxL + 0.05);
                    TestRun.Check(whiteContrast >= 4.5, "hud renderer: 纯白封面文字区与文字间隙背景对比度达标 (bgWhiteContrast=" + whiteContrast.ToString("0.00") + ")");
                }

                // 等比裁切不拉伸：白底红圆封面渲染后红色斑外接框宽高比接近 1（修复前实测 2.128）
                using (var bmpCircle = new Bitmap(sz5.Width, sz5.Height))
                {
                    RenderLg(bmpCircle, np5, covRedCircle, false);
                    int minX = 9999, minY = 9999, maxX = -1, maxY = -1;
                    for (var y = 12; y < sz5.Height - 12; y++)
                        for (var x = 90; x < sz5.Width - 30; x++)
                        {
                            var c = bmpCircle.GetPixel(x, y);
                            if (c.R - Math.Max(c.G, c.B) > 25)
                            {
                                if (x < minX) minX = x;
                                if (x > maxX) maxX = x;
                                if (y < minY) minY = y;
                                if (y > maxY) maxY = y;
                            }
                        }
                    var rw = maxX - minX + 1;
                    var rh = maxY - minY + 1;
                    var ratio = rh > 0 ? rw / (double)rh : 0.0;
                    TestRun.Check(rw > 40 && rh > 40 && ratio >= 0.85 && ratio <= 1.15,
                        "hud renderer: 模糊封面背景等比不拉伸，红圆渲染宽高比≈1 (w=" + rw + ", h=" + rh + ", ratio=" + ratio.ToString("0.00") + ")");
                }
            }
            HudStylesRenderer.ReleaseResources();
        }

        private static void RenderLg(Bitmap target, NowPlaying np, Bitmap cover, bool green)
        {
            using (var g = Graphics.FromImage(target))
            {
                g.Clear(Color.Transparent);
                HudStylesRenderer.DrawExtended(g, 5, 1f, np, cover, target.Width, target.Height, green);
            }
        }

        private static int MaxPixelDiff(Bitmap a, Bitmap b)
        {
            var maxD = 0;
            for (var y = 0; y < a.Height; y++)
                for (var x = 0; x < a.Width; x++)
                {
                    var ca = a.GetPixel(x, y);
                    var cb = b.GetPixel(x, y);
                    var d = Math.Max(Math.Abs(ca.R - cb.R), Math.Max(Math.Abs(ca.G - cb.G), Math.Max(Math.Abs(ca.B - cb.B), Math.Abs(ca.A - cb.A))));
                    if (d > maxD) maxD = d;
                }
            return maxD;
        }

        private static double RelLum(Color c)
        {
            Func<int, double> lin = ch =>
            {
                var v = ch / 255.0;
                return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            };
            return 0.2126 * lin(c.R) + 0.7152 * lin(c.G) + 0.0722 * lin(c.B);
        }
    }
}
