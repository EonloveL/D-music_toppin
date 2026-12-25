using System;

namespace MusicToppin.Tests
{
    internal static class VideoVolumeTests
    {
        public static void Run()
        {
            Console.WriteLine("== 视频点播（BV）独立音量与 0–200% 增益 ==");

            TestRun.Check(VideoVolumePolicy.ClampSetting(-99) == VideoVolumePolicy.FollowPlayerVolume, "clamp: 负数统一为跟随 (-1)");
            TestRun.Check(VideoVolumePolicy.ClampSetting(-1) == -1, "clamp: -1 保持跟随");
            TestRun.Check(VideoVolumePolicy.ClampSetting(0) == 0, "clamp: 0 静音合法");
            TestRun.Check(VideoVolumePolicy.ClampSetting(150) == 150, "clamp: 150% 增益合法");
            TestRun.Check(VideoVolumePolicy.ClampSetting(250) == 200, "clamp: 超过 200% 截断到 200%");

            TestRun.Check(VideoVolumePolicy.ResolveEffectivePercent(-1, 55) == 55, "resolve: 跟随模式取点歌音量");
            TestRun.Check(VideoVolumePolicy.ResolveEffectivePercent(-1, 180) == 100, "resolve: 跟随模式点歌音量封顶 100%");
            TestRun.Check(VideoVolumePolicy.ResolveEffectivePercent(0, 80) == 0, "resolve: 独立静音不受点歌音量影响");
            TestRun.Check(VideoVolumePolicy.ResolveEffectivePercent(160, 40) == 160, "resolve: 独立 160% 增益生效");

            TestRun.Check(!VideoVolumePolicy.NeedsWebAudioGain(100) && VideoVolumePolicy.NeedsWebAudioGain(101), "gain: 仅 >100% 启用软件增益");

            TestRun.Check(VideoVolumePolicy.IsBilibiliTrack(null, "BV1xx411c7mD"), "isBili: 有 videoBvid 即为 B 站");
            TestRun.Check(VideoVolumePolicy.IsBilibiliTrack(new ResolvedSong { SourceLabel = "B站" }, ""), "isBili: SourceLabel=B站 即为 B 站");
            TestRun.Check(!VideoVolumePolicy.IsBilibiliTrack(new ResolvedSong { SourceLabel = "网易云" }, ""), "isBili: 网易云不是 B 站");
            TestRun.Check(!VideoVolumePolicy.IsBilibiliTrack(null, ""), "isBili: 空对象不是 B 站");

            TestRun.Check(VideoVolumePolicy.FormatMenuTitle(-1, 60).Contains("跟随点歌 (60%)"), "title: 跟随文案");
            TestRun.Check(VideoVolumePolicy.FormatMenuTitle(0, 60).Contains("静音"), "title: 静音文案");
            TestRun.Check(VideoVolumePolicy.FormatMenuTitle(150, 60).Contains("150%（增益）"), "title: 增益文案");

            // PlayerAudioRouting 增益路由判定
            TestRun.Check(!PlayerAudioRouting.NeedsWebAudioPath(false, 1.0f), "route: 关闭均衡且 <=100% 不走 Web Audio");
            TestRun.Check(PlayerAudioRouting.NeedsWebAudioPath(true, 0.5f), "route: 开启均衡走 Web Audio");
            TestRun.Check(PlayerAudioRouting.NeedsWebAudioPath(false, 1.5f), "route: 关闭均衡但 >100% 增益走 Web Audio");
            TestRun.Check(PlayerAudioRouting.ShouldReloadForRewind(false, false, true, false), "rewind: 直连切纯增益需要换路");
            TestRun.Check(PlayerAudioRouting.ShouldReloadForRewind(true, true, true, false), "rewind: 均衡+增益切纯增益需要换路");
            TestRun.Check(!PlayerAudioRouting.ShouldReloadForRewind(true, false, true, false), "rewind: 路由与压限状态一致直接 seek");

            // 播放器页支持 0..2 与旁路压限
            var pageHtml = PlayerAudioPage.Html;
            TestRun.Check(pageHtml.Contains("Math.min(2,v)") && pageHtml.Contains("__boost") && pageHtml.Contains("__routeGraph(wantComp)"),
                "player page: 支持 0..2 音量增益与可选压限路由");

            // OverlayState JSON 与 VideoPageHtml
            var st = new OverlayState { VideoBvid = "BV1xx411c7mD", VideoSound = true, VideoVolume = 165 };
            var oj = Json.Parse(st.ToJson());
            TestRun.Check(oj != null && oj["videoVolume"].AsInt == 165, "overlay json: 输出 videoVolume=165");
            var clamped = Json.Parse(new OverlayState { VideoVolume = 999 }.ToJson());
            TestRun.Check(clamped != null && clamped["videoVolume"].AsInt == 200, "overlay json: videoVolume 封顶 200");
            var vhtml = OverlayServer.VideoPageHtml;
            TestRun.Check(vhtml.Contains("applyVideoVolume") && vhtml.Contains("st.videoVolume") &&
                          vhtml.Contains("createWaveShaper"), "video page: 支持实时 videoVolume 与 0-200% 软限幅增益");
        }
    }
}
