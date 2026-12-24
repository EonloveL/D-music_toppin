using System;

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
            TestRun.Check(HudStyleInfo.IsBrowserOnly(3) && !HudStyleInfo.IsBrowserOnly(5) && !HudStyleInfo.IsBrowserOnly(12), "style: 仅样式 3 为浏览器专属");
            TestRun.Check(HudStyleInfo.NeedsCover(4) && HudStyleInfo.NeedsCover(5) && HudStyleInfo.NeedsCover(6) && HudStyleInfo.NeedsCover(9), "style: 4/5/6/9 需要封面");
            TestRun.Check(!HudStyleInfo.NeedsCover(7) && !HudStyleInfo.NeedsCover(10) && !HudStyleInfo.NeedsCover(11), "style: 纯文字/点阵样式不拉封面");
            TestRun.Check(HudStyleInfo.HasBuiltInLyrics(5) && HudStyleInfo.HasBuiltInLyrics(12) && !HudStyleInfo.HasBuiltInLyrics(4), "style: 5–12 内置歌词");

            // FillLyrics
            var snap = new LyricsSnapshot();
            snap.Lines.Add(new LyricLine { Time = TimeSpan.FromSeconds(10), Text = "第一句" });
            snap.Lines.Add(new LyricLine { Time = TimeSpan.FromSeconds(20), Text = "第二句" });
            string cur, nxt;
            float prog;
            HudStyleInfo.FillLyrics(snap, TimeSpan.FromSeconds(15), true, false, out cur, out nxt, out prog);
            TestRun.Check(cur == "第一句" && nxt == "第二句" && prog > 0.45f && prog < 0.55f, "lyrics: FillLyrics 句间进度准确");

            HudStyleInfo.FillLyrics(snap, TimeSpan.FromSeconds(2), true, false, out cur, out nxt, out prog);
            TestRun.Check(cur == "" && nxt == "第一句" && prog == 0f, "lyrics: 开场前仅预显第一句");

            // Remote control style validation 0..12
            RemoteActionInput inp;
            string err;
            TestRun.Check(RemoteValidation.ParseActionBody("/api/action/style", "{\"value\":12}", out inp, out err) && inp.Style == 12, "remote: 样式 12 合法");
            TestRun.Check(!RemoteValidation.ParseActionBody("/api/action/style", "{\"value\":13}", out inp, out err), "remote: 样式 13 越界拒绝");
            TestRun.Check(RemoteStateSnapshot.StyleLabel(5) == "液态玻璃封面卡" && RemoteStateSnapshot.StyleLabel(12) == "Hi-Fi 荧光管功放屏", "remote: 新样式名称映射一致");

            // Overlay HTML parity & no external URLs
            TestRun.Check(OverlayState.PageVersion == 15, "overlay: PageVersion 已升至 15");
            var html = OverlayServer.PageHtml;
            TestRun.Check(html.Contains("st.pageVersion !== 15"), "overlay: 页面版本握手常量为 15");
            TestRun.Check(html.Contains("id=\"extStyle\"") && html.Contains("applyExtended(st)"), "overlay: 包含扩展样式渲染器");
            TestRun.Check(html.Contains("ext-lg") && html.Contains("ext-di") && html.Contains("ext-cine") &&
                          html.Contains("ext-ed") && html.Contains("ext-karaoke") && html.Contains("ext-led") &&
                          html.Contains("ext-gb") && html.Contains("ext-vfd"), "overlay: 8 款新样式 CSS 齐全");
        }
    }
}
