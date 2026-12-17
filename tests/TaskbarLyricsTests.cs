using System;

namespace MusicToppin.Tests
{
    /// <summary>任务栏歌词条状态计算（纯逻辑，不依赖 Win32/WinForms）。</summary>
    internal static class TaskbarLyricsTests
    {
        public static void Run()
        {
            TestRun.Section("任务栏歌词");

            var emptyNow = NowPlaying.Empty;
            var emptyLyrics = new LyricsSnapshot();
            TestRun.Check(!TaskbarLyricsModel.Build(emptyNow, emptyLyrics, enabled: true).Visible,
                "任务栏歌词：无会话隐藏");
            TestRun.Check(!TaskbarLyricsModel.Build(
                    MakeNowPlaying("起风了", "买辣椒也用券", 10, 60, true, true),
                    emptyLyrics, enabled: false).Visible,
                "任务栏歌词：未开启时隐藏");

            var lines = new LyricsSnapshot
            {
                Lines =
                {
                    new LyricLine { Time = TimeSpan.FromSeconds(5), Text = "第一句" },
                    new LyricLine { Time = TimeSpan.FromSeconds(10), Text = "第二句" },
                    new LyricLine { Time = TimeSpan.FromSeconds(20), Text = "第三句" }
                }
            };

            var np = MakeNowPlaying("起风了", "买辣椒也用券", 12, 60, playing: true, hasTimeline: true);
            var state = TaskbarLyricsModel.Build(np, lines, true);
            TestRun.Check(state.Visible && state.Title == "起风了" && state.Artist == "买辣椒也用券",
                "任务栏歌词：歌曲信息");
            TestRun.Check(state.Lyric == "第二句", "任务栏歌词：当前行");
            TestRun.Check(state.NextLyric == "第三句", "任务栏歌词：下一句");
            TestRun.Check(state.HasProgress && Math.Abs(state.Progress - 0.2) < 0.001, "任务栏歌词：进度比例");

            var before = TaskbarLyricsModel.Build(
                MakeNowPlaying("起风了", "买辣椒也用券", 1, 60, playing: true, hasTimeline: true),
                lines, true);
            TestRun.Check(before.Lyric == "" && before.NextLyric == "第一句",
                "任务栏歌词：开场前当前行为空、下一句显示首行");
            TestRun.Check(TaskbarLyricsModel.LyricDisplayText(before) == "第一句",
                "任务栏歌词：开场前显示首行");

            var paused = TaskbarLyricsModel.Build(
                MakeNowPlaying("起风了", "买辣椒也用券", 12, 60, playing: false, hasTimeline: true),
                lines, true);
            TestRun.Check(paused.Lyric == "第二句" && !paused.Playing, "任务栏歌词：暂停时保留当前行");

            var noTimeline = TaskbarLyricsModel.Build(
                MakeNowPlaying("起风了", "买辣椒也用券", 0, 0, playing: true, hasTimeline: false),
                lines, true);
            TestRun.Check(!noTimeline.HasProgress && noTimeline.Lyric == "第一句",
                "任务栏歌词：无进度通道显示首行");

            var loading = TaskbarLyricsModel.Build(
                MakeNowPlaying("起风了", "买辣椒也用券", 1, 60, playing: true, hasTimeline: true),
                new LyricsSnapshot { Loading = true }, true);
            TestRun.Check(TaskbarLyricsModel.LyricDisplayText(loading) == "歌词加载中…",
                "任务栏歌词：加载中文案");

            var noLyric = TaskbarLyricsModel.Build(
                MakeNowPlaying("起风了", "买辣椒也用券", 1, 60, playing: true, hasTimeline: true),
                emptyLyrics, true);
            TestRun.Check(TaskbarLyricsModel.LyricDisplayText(noLyric) == "暂无歌词",
                "任务栏歌词：无歌词文案");

            var estimatedNp = MakeNowPlaying("起风了", "买辣椒也用券", 12, 0, playing: true, hasTimeline: false);
            estimatedNp.TimelineEstimated = true;
            var estimated = TaskbarLyricsModel.Build(estimatedNp, lines, true);
            TestRun.Check(!estimated.HasProgress && estimated.Lyric == "第二句" &&
                          estimated.NextLyric == "第三句",
                "任务栏歌词：SMTC 无时间轴时按估算进度同步歌词");
            TestRun.Check(TaskbarLyricsModel.Build(
                    MakeNowPlaying("起风了", "买辣椒也用券", 12, 0, playing: true, hasTimeline: false),
                    lines, true).Lyric == "第一句",
                "任务栏歌词：既无时间轴也无估算时钟时显示首行");
        }

        private static NowPlaying MakeNowPlaying(string title, string artist, double posSeconds,
            double durationSeconds, bool playing, bool hasTimeline)
        {
            return new NowPlaying(
                true, title, artist,
                TimeSpan.FromSeconds(posSeconds),
                TimeSpan.FromSeconds(durationSeconds),
                playing, hasTimeline,
                new string[NowPlaying.HistorySlots], new string[NowPlaying.HistorySlots], 0, 0);
        }
    }
}
