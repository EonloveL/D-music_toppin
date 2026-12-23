using System;
using System.IO;

namespace MusicToppin.Tests
{
    internal static class VinylCoverTests
    {
        public static void Run()
        {
            TestRun.Section("T-115 黑胶封面与斜探构图");

            // 1) 方向设置夹取与编码
            TestRun.Check(VinylCover.ClampSetting(-1) == VinylPeekDirection.Auto, "dir: negative clamps to Auto");
            TestRun.Check(VinylCover.ClampSetting(9) == VinylPeekDirection.Auto, "dir: overflow clamps to Auto");
            TestRun.Check(VinylCover.DirectionCode(VinylPeekDirection.TopLeft) == "tl", "dir: code tl");
            TestRun.Check(VinylCover.DirectionCode(VinylPeekDirection.BottomRight) == "br", "dir: code br");

            VinylPeekDirection parsed;
            TestRun.Check(VinylCover.TryParseDirectionCode("BL", out parsed) && parsed == VinylPeekDirection.BottomLeft, "dir: parse BL");
            TestRun.Check(!VinylCover.TryParseDirectionCode("center", out parsed), "dir: invalid code rejected");

            // 2) 桌面四象限自动判定（含中线与负坐标）
            var work = new { L = 0, T = 0, W = 1920, H = 1080 };
            TestRun.Check(VinylCover.ResolveDesktopDirection(VinylPeekDirection.Auto, 100, 100, 424, 212, work.L, work.T, work.W, work.H) == VinylPeekDirection.TopLeft,
                "auto: top-left quadrant");
            TestRun.Check(VinylCover.ResolveDesktopDirection(VinylPeekDirection.Auto, 1400, 100, 424, 212, work.L, work.T, work.H + 840, work.H) == VinylPeekDirection.TopRight,
                "auto: top-right quadrant");
            TestRun.Check(VinylCover.ResolveDesktopDirection(VinylPeekDirection.Auto, 100, 800, 424, 212, work.L, work.T, work.W, work.H) == VinylPeekDirection.BottomLeft,
                "auto: bottom-left quadrant");
            TestRun.Check(VinylCover.ResolveDesktopDirection(VinylPeekDirection.Auto, 1400, 800, 424, 212, work.L, work.T, work.W, work.H) == VinylPeekDirection.BottomRight,
                "auto: bottom-right quadrant");

            // 正中线固定归右下
            TestRun.Check(VinylCover.ResolveDesktopDirection(VinylPeekDirection.Auto, 960 - 212, 540 - 106, 424, 212, 0, 0, 1920, 1080) == VinylPeekDirection.BottomRight,
                "auto: exact centerline tie-breaker -> BottomRight");

            // 负坐标副屏
            TestRun.Check(VinylCover.ResolveDesktopDirection(VinylPeekDirection.Auto, -1800, -100, 424, 212, -1920, -200, 1920, 1080) == VinylPeekDirection.TopLeft,
                "auto: negative coord secondary monitor top-left");

            // 手动覆盖
            TestRun.Check(VinylCover.ResolveDesktopDirection(VinylPeekDirection.BottomLeft, 1500, 50, 424, 212, 0, 0, 1920, 1080) == VinylPeekDirection.BottomLeft,
                "manual: overrides quadrant");

            // 3) 浏览器方向：URL > 手动 > Auto(TopRight)
            TestRun.Check(VinylCover.ResolveBrowserDirection("", VinylPeekDirection.Auto) == VinylPeekDirection.TopRight,
                "browser: Auto defaults to TopRight");
            TestRun.Check(VinylCover.ResolveBrowserDirection("", VinylPeekDirection.BottomLeft) == VinylPeekDirection.BottomLeft,
                "browser: manual setting respected");
            TestRun.Check(VinylCover.ResolveBrowserDirection("tl", VinylPeekDirection.BottomRight) == VinylPeekDirection.TopLeft,
                "browser: URL query overrides manual setting");

            // 4) 四方向几何包络不裁切、信息面板不压圆盘/封面
            var dirs = new[]
            {
                VinylPeekDirection.TopLeft, VinylPeekDirection.TopRight,
                VinylPeekDirection.BottomLeft, VinylPeekDirection.BottomRight
            };
            foreach (var d in dirs)
            {
                var g = VinylCover.ComputePeekGeometry(1f, d, 0f);
                TestRun.Check(g.Disc.ContainedIn(g.Width, g.Height), "geo " + d + ": disc inside envelope");
                TestRun.Check(g.Sleeve.ContainedIn(g.Width, g.Height), "geo " + d + ": sleeve inside envelope");
                TestRun.Check(g.InfoPanel.ContainedIn(g.Width, g.Height), "geo " + d + ": panel inside envelope");
                TestRun.Check(!g.InfoPanel.Intersects(g.Disc), "geo " + d + ": panel does not overlap disc");
                TestRun.Check(!g.InfoPanel.Intersects(g.Sleeve), "geo " + d + ": panel does not overlap sleeve");
                TestRun.Check(g.Disc.Intersects(g.Sleeve), "geo " + d + ": disc peeks from behind sleeve");
            }

            // 5) 居中裁方
            int cx, cy, side;
            VinylCover.CenterCropSquare(800, 400, out cx, out cy, out side);
            TestRun.Check(cx == 200 && cy == 0 && side == 400, "crop: landscape center square");
            VinylCover.CenterCropSquare(300, 500, out cx, out cy, out side);
            TestRun.Check(cx == 0 && cy == 100 && side == 300, "crop: portrait center square");

            // 6) URL 规范化
            TestRun.Check(VinylCover.NormalizeNeteaseCoverUrl("http://p1.music.126.net/abc/123.jpg") == "https://p1.music.126.net/abc/123.jpg?param=300y300",
                "url: netease upgrades https and adds param");
            TestRun.Check(VinylCover.NormalizeNeteaseCoverUrl("javascript:alert(1)") == "",
                "url: netease rejects non-http scheme");
            TestRun.Check(VinylCover.BuildQQCoverUrl("003RMaRI1iFoYd") == "https://y.gtimg.cn/music/photo_new/T002R300x300M000003RMaRI1iFoYd.jpg",
                "url: QQ album mid valid");
            TestRun.Check(VinylCover.BuildQQCoverUrl("../evil") == "",
                "url: QQ album mid rejects unsafe chars");

            // 7) LRU 缓存淘汰 + 失败负缓存
            var cache = new VinylCoverCache(maxEntries: 3, negativeTtl: TimeSpan.FromMinutes(5));
            cache.Put("k1", new byte[] { 1 });
            cache.Put("k2", new byte[] { 2 });
            cache.Put("k3", new byte[] { 3 });
            byte[] got;
            cache.TryGet("k1", out got); // touch k1 so k2 is oldest
            cache.Put("k4", new byte[] { 4 });
            TestRun.Check(cache.Count == 3 && !cache.TryGet("k2", out got) && cache.TryGet("k1", out got),
                "cache: LRU evicts oldest untouched entry");

            var t0 = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
            cache.MarkFailed("bad", t0);
            TestRun.Check(cache.IsNegativelyCached("bad", t0.AddMinutes(2)), "cache: negative cache active within TTL");
            TestRun.Check(!cache.IsNegativelyCached("bad", t0.AddMinutes(6)), "cache: negative cache expires after TTL");

            // 8) OverlayState JSON 含 pageVersion=14 / coverNonce / vinylDir
            var st = new OverlayState { Style = 4, CoverNonce = 7, VinylDir = "tl" };
            var json = st.ToJson();
            var parsedJson = Json.Parse(json);
            TestRun.Check(parsedJson != null &&
                          parsedJson["pageVersion"].AsInt == 14 &&
                          parsedJson["coverNonce"].AsInt == 7 &&
                          parsedJson["vinylDir"].AsString == "tl",
                "overlay json: pageVersion=14, coverNonce, vinylDir valid");
        }
    }
}
