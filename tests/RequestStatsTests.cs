using System;
using System.Collections.Generic;

namespace MusicToppin.Tests
{
    internal static class RequestStatsTests
    {
        public static void Run()
        {
            Console.WriteLine("== 点歌数据统计与 AI 年度报告提示词 ==");
            TestEmptyReport();
            TestTimeRangesAndAggregation();
            TestCappedNotice();
        }

        private static void TestEmptyReport()
        {
            var r = RequestStatsBuilder.Build(new List<RequestHistoryEntry>(), StatsTimeRange.All, new DateTime(2026, 12, 26, 12, 0, 0));
            TestRun.Check(r.TotalRequests == 0 && r.UniqueSongs == 0 && r.PeakHour == -1 && !r.HistoryCapped,
                "stats: 空历史报告数值安全");
            var prompt = RequestStatsBuilder.BuildAiPrompt(r, "测试直播间");
            TestRun.Check(prompt.Contains("测试直播间") && prompt.Contains("暂无点歌记录"),
                "stats: 空历史 AI 提示词安全且含房间名");
            var summary = RequestStatsBuilder.BuildSummaryText(r);
            TestRun.Check(summary.Contains("暂无点歌记录"), "stats: 空历史摘要提示明确");
        }

        private static void TestTimeRangesAndAggregation()
        {
            var nowLocal = new DateTime(2026, 12, 26, 22, 0, 0, DateTimeKind.Local);
            DateTime ToUtc(DateTime local) => local.ToUniversalTime();

            var list = new List<RequestHistoryEntry>
            {
                // 今天 21:10 / 21:40 / 20:05
                new RequestHistoryEntry { Title = "晴天", Artist = "周杰伦", Platform = "QQ音乐", Requester = "小明", RequestedAtUtc = ToUtc(new DateTime(2026, 12, 26, 21, 10, 0, DateTimeKind.Local)) },
                new RequestHistoryEntry { Title = "晴天", Artist = "周杰伦", Platform = "网易云", Requester = "小红", RequestedAtUtc = ToUtc(new DateTime(2026, 12, 26, 21, 40, 0, DateTimeKind.Local)) },
                new RequestHistoryEntry { Title = "Bad Apple!!", Artist = "Nomico", Platform = "B站", Requester = "手动点播", IsVideo = true, RequestedAtUtc = ToUtc(new DateTime(2026, 12, 26, 20, 5, 0, DateTimeKind.Local)) },
                // 3 天前（近 7 天内）
                new RequestHistoryEntry { Title = "夜曲", Artist = "周杰伦", Platform = "QQ音乐", Requester = "小明", RequestedAtUtc = ToUtc(new DateTime(2026, 12, 23, 21, 15, 0, DateTimeKind.Local)) },
                // 15 天前（近 30 天内）
                new RequestHistoryEntry { Title = "起风了", Artist = "买辣椒也用券", Platform = "网易云", Requester = "阿泽", RequestedAtUtc = ToUtc(new DateTime(2026, 12, 11, 19, 0, 0, DateTimeKind.Local)) },
                // 60 天前（仅全部）
                new RequestHistoryEntry { Title = "老歌", Artist = "某歌手", Platform = "本地", Requester = "阿泽", RequestedAtUtc = ToUtc(new DateTime(2026, 10, 27, 18, 0, 0, DateTimeKind.Local)) }
            };

            var today = RequestStatsBuilder.Build(list, StatsTimeRange.Today, nowLocal);
            TestRun.Check(today.TotalRequests == 3 && today.VideoCount == 1 && today.ManualCount == 1 && today.UniqueRequesters == 2,
                "stats: 今日口径精确统计（排除手动点播算观众人数）");

            var d7 = RequestStatsBuilder.Build(list, StatsTimeRange.Last7Days, nowLocal);
            TestRun.Check(d7.TotalRequests == 4 && d7.UniqueSongs == 3, "stats: 近 7 天口径精确");

            var d30 = RequestStatsBuilder.Build(list, StatsTimeRange.Last30Days, nowLocal);
            TestRun.Check(d30.TotalRequests == 5, "stats: 近 30 天口径精确");

            var all = RequestStatsBuilder.Build(list, StatsTimeRange.All, nowLocal);
            TestRun.Check(all.TotalRequests == 6 && all.UniqueSongs == 5 && all.UniqueArtists == 4 && all.UniqueRequesters == 3,
                "stats: 全部记录去重统计精确");
            TestRun.Check(all.PeakHour == 21 && all.PeakHourCount == 3,
                "stats: 最热时段命中 21 点共 3 次");
            TestRun.Check(all.TopSongs[0].Name == "晴天" && all.TopSongs[0].Count == 2,
                "stats: 热门歌曲 Top 1 正确");
            TestRun.Check(all.TopArtists[0].Name == "周杰伦" && all.TopArtists[0].Count == 3,
                "stats: 热门歌手 Top 1 正确");
            TestRun.Check((all.TopRequesters[0].Name == "小明" || all.TopRequesters[0].Name == "阿泽") && all.TopRequesters[0].Count == 2,
                "stats: 头号观众不含手动点播且次数正确");
            TestRun.Check(all.PlatformBreakdown.Count == 4, "stats: 4 个平台分布完整");

            var prompt = RequestStatsBuilder.BuildAiPrompt(all, "星光音乐台");
            TestRun.Check(prompt.Contains("星光音乐台") &&
                          prompt.Contains("【年度/阶段封面】") &&
                          prompt.Contains("【头号点歌王致敬】") &&
                          prompt.Contains("【可直接发布的动态/群公告】") &&
                          prompt.Contains("晴天 - 周杰伦") &&
                          prompt.Contains("21:00-21:59") &&
                          prompt.Contains("总点歌次数：6"),
                "stats: AI 年度报告提示词含完整结构与真实数据");

            var summary = RequestStatsBuilder.BuildSummaryText(all);
            TestRun.Check(summary.Contains("总点歌数：6 次") && summary.Contains("晴天 - 周杰伦"),
                "stats: 摘要文本完整");
        }

        private static void TestCappedNotice()
        {
            var list = new List<RequestHistoryEntry>();
            var t0 = DateTime.UtcNow;
            for (var i = 0; i < RequestHistoryStore.MaxEntries; i++)
            {
                list.Add(new RequestHistoryEntry { Title = "歌" + i, Artist = "A", Platform = "网易云", Requester = "U", RequestedAtUtc = t0 });
            }
            var r = RequestStatsBuilder.Build(list, StatsTimeRange.All);
            TestRun.Check(r.HistoryCapped, "stats: 满 300 条标记 HistoryCapped");
            TestRun.Check(RequestStatsBuilder.BuildAiPrompt(r).Contains("300 条"), "stats: AI 提示词注明 300 条上限口径");
        }
    }
}
