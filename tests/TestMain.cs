using System;

namespace MusicToppin.Tests
{
    /// <summary>入口：跑完所有测试，用退出码表示结果（0 = 全过）。</summary>
    internal static class TestMain
    {
        private static int Main()
        {
            RequestTests.Run();
            DanmakuTests.Run();
            SuperChatPolicyTests.Run();
            NeteaseTests.Run();
            QQMusicTests.Run();
            SpotifyClientTests.Run();
            SongMatchRankerTests.Run();
            ResolverTests.Run();
            SourceCheckTests.Run();
            IniFileTests.Run();
            LyricsTests.Run();
            TaskbarLyricsTests.Run();
            SmtcTimelineTests.Run();
            OverlayTests.Run();
            VoteSkipTests.Run();
            ViewerPresenceTests.Run();
            GiftPriorityTests.Run();
            QueueListSnapshotTests.Run();
            QueuePersistenceTests.Run();
            KillTests.Run();
            TrayClickStateTests.Run();
            UiScrollMathTests.Run();
            BlacklistTests.Run();
            RequestHistoryTests.Run();
            RequestStatsTests.Run();
            DurationLimitTests.Run();
            AudioNormalizeTests.Run();
            LocalLibraryTests.Run();
            VinylCoverTests.Run();
            RequestCommandTests.Run();
            PlaylistSchedulerTests.Run();
            VideoCacheTests.Run();
            VideoVolumeTests.Run();
            HudStylesTests.Run();
            OutroModeTests.Run();
            RemoteControlTests.Run();
            return TestRun.Summarize();
        }
    }
}
