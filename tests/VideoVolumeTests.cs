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

            // 叠加层 /video 小窗：跟随视频自出声且缺省跟随时保持 100%（不因升级变小），显式独立音量生效
            TestRun.Check(VideoVolumePolicy.ResolveOverlayPercent(-1, 60, true) == 100, "overlay: 跟随视频缺省 -1 保持小窗 100%");
            TestRun.Check(VideoVolumePolicy.ResolveOverlayPercent(-1, 60, false) == 60, "overlay: 应用播放器路径跟随点歌音量 60");
            TestRun.Check(VideoVolumePolicy.ResolveOverlayPercent(150, 60, true) == 150, "overlay: 独立 150% 在跟随视频路径也生效");
            TestRun.Check(VideoVolumePolicy.ResolveOverlayPercent(0, 60, true) == 0, "overlay: 独立静音在跟随视频路径生效");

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

            // 播放中调音量跨阈值换路判定
            TestRun.Check(PlayerAudioRouting.ShouldSwitchRouteForVolume(false, false, 1.5f), "volume route: 直连播放大到 >100% 需要换到纯增益");
            TestRun.Check(!PlayerAudioRouting.ShouldSwitchRouteForVolume(false, false, 0.6f), "volume route: 直连播放内 <=100% 不换路");
            TestRun.Check(PlayerAudioRouting.ShouldSwitchRouteForVolume(true, false, 0.5f), "volume route: 纯增益降回 <=100% 需要换回直连");
            TestRun.Check(!PlayerAudioRouting.ShouldSwitchRouteForVolume(true, false, 1.6f), "volume route: 纯增益内继续调高不换路");
            TestRun.Check(!PlayerAudioRouting.ShouldSwitchRouteForVolume(true, true, 0.5f) &&
                          !PlayerAudioRouting.ShouldSwitchRouteForVolume(false, true, 1.5f),
                "volume route: 响度均衡开启时调音量固定当前路由不换路");

            // 播放器页支持 0..2 与旁路压限
            var pageHtml = PlayerAudioPage.Html;
            TestRun.Check(pageHtml.Contains("Math.min(2,v)") && pageHtml.Contains("__boost") && pageHtml.Contains("__routeGraph(wantComp)"),
                "player page: 支持 0..2 音量增益与可选压限路由");
            TestRun.Check(pageHtml.Contains("oversample='2x'") && pageHtml.Contains("T=0.75") &&
                          pageHtml.Contains("trim.gain.value=1.6") && pageHtml.Contains("*2-1") &&
                          pageHtml.Contains("__boost.connect(__master)") && pageHtml.Contains("startPaused"),
                "player page: 软限幅 2x 抗混叠/高拐点/规范[-1,1]曲线域、非压缩低音量旁路 lim、起播支持起始位置与暂停态");

            // OverlayState JSON 与 VideoPageHtml
            var st = new OverlayState { VideoBvid = "BV1xx411c7mD", VideoSound = true, VideoVolume = 165 };
            var oj = Json.Parse(st.ToJson());
            TestRun.Check(oj != null && oj["videoVolume"].AsInt == 165, "overlay json: 输出 videoVolume=165");
            var clamped = Json.Parse(new OverlayState { VideoVolume = 999 }.ToJson());
            TestRun.Check(clamped != null && clamped["videoVolume"].AsInt == 200, "overlay json: videoVolume 封顶 200");
            var vhtml = OverlayServer.VideoPageHtml;
            TestRun.Check(vhtml.Contains("applyVideoVolume") && vhtml.Contains("st.videoVolume") &&
                          vhtml.Contains("createWaveShaper"), "video page: 支持实时 videoVolume 与 0-200% 软限幅增益");
            TestRun.Check(vhtml.Contains("vGainPending") && vhtml.Contains("setupVideoChain") &&
                          vhtml.Contains("T=0.75") && vhtml.Contains("oversample='2x'"),
                "video page: AudioContext 未 running 前不绑定 MediaElementSource，避免整路静音；限幅同步 2x/高拐点");
        }
    }
}
