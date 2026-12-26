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

            TestRun.Check(OverlayState.PageVersion == 27, "overlay: PageVersion 已升至 27");
            var html = OverlayServer.PageHtml;
            TestRun.Check(html.Contains("st.pageVersion !== " + OverlayState.PageVersion), "overlay: 页面版本握手常量与 PageVersion 一致");
            TestRun.Check(html.Contains("?v=" + OverlayState.PageVersion), "overlay: 歌词接口版本与 PageVersion 一致");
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
                          html.Contains("extSetCover('e5Bg', cNonce"),
                "overlay: 样式 5 液态玻璃封面卡包含 SVG 折射滤镜与封面折射背景层");

            // 浏览器源与桌面 HUD 位置同步（除样式 3 守望先锋外全部支持）
            var syncMatrixOk = true;
            for (var s = 0; s <= HudStyleInfo.MaxStyle; s++)
            {
                if (HudStyleInfo.SupportsOverlayPositionSync(s) != (s != 3)) syncMatrixOk = false;
            }
            TestRun.Check(syncMatrixOk, "pos sync: 0/1/2/4/5–12 支持同步，仅样式 3 守望先锋排除");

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

            var syncOnJson = Json.Parse(new OverlayState { Style = 5, HudPosSync = true, HudPosX = 0.825, HudPosY = 0.125 }.ToJson());
            TestRun.Check(syncOnJson["hudPosSync"].AsBool &&
                          Math.Abs(syncOnJson["hudPosX"].AsDouble - 0.825) < 0.0001 &&
                          Math.Abs(syncOnJson["hudPosY"].AsDouble - 0.125) < 0.0001,
                "pos sync json: 样式 5 正确输出 hudPosSync/X/Y");
            var owForceOff = Json.Parse(new OverlayState { Style = 3, HudPosSync = true, HudPosX = 0.2, HudPosY = 0.8 }.ToJson());
            TestRun.Check(!owForceOff["hudPosSync"].AsBool, "pos sync json: 样式 3 守望先锋强制输出 hudPosSync=false");
            var clampedPos = Json.Parse(new OverlayState { Style = 0, HudPosSync = true, HudPosX = 1.8, HudPosY = -0.3 }.ToJson());
            TestRun.Check(clampedPos["hudPosX"].AsDouble == 1.0 && clampedPos["hudPosY"].AsDouble == 0.0,
                "pos sync json: 越界 HudPosX/Y 夹紧为 1 与 0");
            TestRun.Check(html.Contains("hud-pos-sync") && html.Contains("shouldSyncHudPos") &&
                          html.Contains("applyHudSyncPosition") && html.Contains("synced-pos") &&
                          html.Contains("'syncPos'") &&
                          html.Contains("body.hud-pos-sync #extStyle.on{inset:auto;left:var(--hud-left,20px);top:var(--hud-top,20px);"),
                "overlay: 包含 HUD 位置同步 CSS/JS 契约（且 inset:auto 不覆盖 left/top）");

            // 桌面浮窗 GDI+ 渲染器：样式 5 有封面折射与无封面回退须不抛异常且输出像素显著不同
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
            using (var bmpCov = new Bitmap(sz5.Width, sz5.Height))
            using (var cov = new Bitmap(64, 64))
            {
                using (var cg = Graphics.FromImage(cov))
                {
                    cg.Clear(Color.FromArgb(255, 255, 128, 32));
                    using (var cb = new SolidBrush(Color.FromArgb(255, 255, 210, 80)))
                        cg.FillEllipse(cb, 12, 12, 40, 40);
                }
                using (var g0 = Graphics.FromImage(bmpNull))
                    HudStylesRenderer.DrawExtended(g0, 5, 1f, np5, null, sz5.Width, sz5.Height, false);
                using (var g1 = Graphics.FromImage(bmpCov))
                    HudStylesRenderer.DrawExtended(g1, 5, 1f, np5, cov, sz5.Width, sz5.Height, false);

                var diff = 0;
                for (var y = 20; y < sz5.Height - 20; y += 8)
                {
                    for (var x = 100; x < sz5.Width - 20; x += 8)
                    {
                        var c0 = bmpNull.GetPixel(x, y);
                        var c1 = bmpCov.GetPixel(x, y);
                        if (Math.Abs(c0.R - c1.R) + Math.Abs(c0.G - c1.G) + Math.Abs(c0.B - c1.B) > 24)
                            diff++;
                    }
                }
                TestRun.Check(diff > 10, "hud renderer: 样式 5 液态玻璃封面折射与无封面回退像素显著不同 (diff=" + diff + ")");
            }
            HudStylesRenderer.ReleaseResources();
        }
    }
}
