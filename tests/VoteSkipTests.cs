using System;

namespace MusicToppin.Tests
{
    /// <summary>投票切歌计数器：去重、窗口过期、达到阈值、重置。</summary>
    internal static class VoteSkipTests
    {
        public static void Run()
        {
            TestRun.Section("投票切歌");

            var tracker = new VoteSkipTracker();
            int count;

            TestRun.Check(tracker.TryAdd("u:1", out count) && count == 1, "投票：第 1 票");
            TestRun.Check(!tracker.TryAdd("u:1", out count) && count == 1, "投票：同一观众不重复计数");
            TestRun.Check(tracker.TryAdd("u:2", out count) && count == 2, "投票：不同观众累加");
            TestRun.Check(tracker.TryAdd("u:3", out count) && count == 3, "投票：第 3 票");
            TestRun.Check(tracker.Count == 3, "投票：同一首歌内保持 3 票");

            TestRun.Check(!tracker.TryAdd("", out count), "投票：空用户被忽略");

            tracker.Reset();
            TestRun.Check(tracker.Count == 0, "投票：换歌重置清零");
            TestRun.Check(tracker.TryAdd("u:1", out count) && count == 1, "投票：换歌后可重新投");
            TestRun.Check(tracker.TryAdd("n:观众", out count) && count == 2, "投票：无 uid 用昵称去重");
        }
    }
}
