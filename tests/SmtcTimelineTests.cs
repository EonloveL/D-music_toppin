using System;

namespace MusicToppin.Tests
{
    /// <summary>SMTC 时间轴外推：Position 是 LastUpdatedTime 那一刻的位置。</summary>
    internal static class SmtcTimelineTests
    {
        public static void Run()
        {
            TestRun.Section("SMTC 时间轴");
            var now = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

            TestRun.Check(SmtcTimeline.EffectivePosition(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(200),
                              playing: true, now.AddSeconds(-10), now) == TimeSpan.FromSeconds(40),
                "SMTC：播放中按经过时间外推");
            TestRun.Check(SmtcTimeline.EffectivePosition(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(200),
                              playing: false, now.AddSeconds(-10), now) == TimeSpan.FromSeconds(30),
                "SMTC：暂停时不外推");
            TestRun.Check(SmtcTimeline.EffectivePosition(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(200),
                              playing: true, default(DateTimeOffset), now) == TimeSpan.FromSeconds(30),
                "SMTC：没有 LastUpdatedTime 不外推");
            TestRun.Check(SmtcTimeline.EffectivePosition(TimeSpan.FromSeconds(195), TimeSpan.FromSeconds(200),
                              playing: true, now.AddSeconds(-10), now) == TimeSpan.FromSeconds(200),
                "SMTC：外推不超过总时长");
            TestRun.Check(SmtcTimeline.EffectivePosition(TimeSpan.FromSeconds(-5), TimeSpan.FromSeconds(200),
                              playing: true, now, now) == TimeSpan.Zero,
                "SMTC：负位置归零");
            TestRun.Check(SmtcTimeline.EffectivePosition(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(200),
                              playing: true, now.AddHours(-13), now) == TimeSpan.FromSeconds(30),
                "SMTC：过旧 LastUpdatedTime 不外推");
        }
    }
}
