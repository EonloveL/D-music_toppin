using System;
using System.Collections.Generic;
using System.IO;

namespace MusicToppin.Tests
{
    internal static class RequestStatsTests
    {
        public static void Run()
        {
            Console.WriteLine("== 年度点歌数据统计（UID 锚定 / BV 标题 / 直播时间）与 AI 报告提示词 ==");
            TestEmptyReport();
            TestTimeRangesAndAggregation();
            TestAnnualUidAnchoredAndLiveSessions();
            TestStatsLogSerializationAndCsv();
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
                new RequestHistoryEntry { Title = "晴天", Artist = "周杰伦", Platform = "QQ音乐", Requester = "小明", RequestedAtUtc = ToUtc(new DateTime(2026, 12, 26, 21, 10, 0, DateTimeKind.Local)) },
                new RequestHistoryEntry { Title = "晴天", Artist = "周杰伦", Platform = "网易云", Requester = "小红", RequestedAtUtc = ToUtc(new DateTime(2026, 12, 26, 21, 40, 0, DateTimeKind.Local)) },
                new RequestHistoryEntry { Title = "Bad Apple!!", Artist = "Nomico", Platform = "B站", Requester = "手动点播", IsVideo = true, RequestedAtUtc = ToUtc(new DateTime(2026, 12, 26, 20, 5, 0, DateTimeKind.Local)) },
                new RequestHistoryEntry { Title = "夜曲", Artist = "周杰伦", Platform = "QQ音乐", Requester = "小明", RequestedAtUtc = ToUtc(new DateTime(2026, 12, 23, 21, 15, 0, DateTimeKind.Local)) },
                new RequestHistoryEntry { Title = "起风了", Artist = "买辣椒也用券", Platform = "网易云", Requester = "阿泽", RequestedAtUtc = ToUtc(new DateTime(2026, 12, 11, 19, 0, 0, DateTimeKind.Local)) },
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
            TestRun.Check(all.PlatformBreakdown.Count == 4, "stats: 4 个平台分布完整");
        }

        private static void TestAnnualUidAnchoredAndLiveSessions()
        {
            var nowLocal = new DateTime(2026, 12, 26, 23, 0, 0, DateTimeKind.Local);
            var s1Start = new DateTime(2026, 5, 10, 20, 0, 0, DateTimeKind.Local).ToUniversalTime();
            var s2Start = new DateTime(2026, 12, 20, 21, 0, 0, DateTimeKind.Local).ToUniversalTime();

            var records = new List<RequestStatsRecord>
            {
                // 同一 UID=10086 在五月叫「旧昵称A」，十二月改名为「新昵称A」 -> 必须合并并显示新昵称A + UID: 10086
                new RequestStatsRecord
                {
                    RequestedAtUtc = s1Start.AddMinutes(15),
                    LiveSessionId = "12345:1001",
                    LiveStartUtc = s1Start,
                    LiveElapsedSeconds = 900,
                    Platform = "QQ音乐",
                    TrackId = "0039MnYb0qxYhV",
                    Title = "晴天",
                    Artist = "周杰伦",
                    Requester = "旧昵称A",
                    RequesterUid = 10086
                },
                new RequestStatsRecord
                {
                    RequestedAtUtc = s2Start.AddMinutes(10),
                    LiveSessionId = "12345:2002",
                    LiveStartUtc = s2Start,
                    LiveElapsedSeconds = 600,
                    IsVideo = true,
                    Platform = "B站",
                    TrackId = "BV1xx411c7mD",
                    Title = "【高燃翻唱】Bad Apple!! 解析后真实标题",
                    Artist = "UP小星",
                    Requester = "新昵称A",
                    RequesterUid = 10086
                },
                new RequestStatsRecord
                {
                    RequestedAtUtc = s2Start.AddMinutes(30),
                    LiveSessionId = "12345:2002",
                    LiveStartUtc = s2Start,
                    LiveElapsedSeconds = 1800,
                    IsVideo = true,
                    Platform = "B站",
                    TrackId = "BV1xx411c7mD",
                    Title = "【高燃翻唱】Bad Apple!! 解析后真实标题",
                    Artist = "UP小星",
                    Requester = "观众B",
                    RequesterUid = 20001
                },
                // 上一年记录不计入本年度
                new RequestStatsRecord
                {
                    RequestedAtUtc = new DateTime(2025, 12, 31, 22, 0, 0, DateTimeKind.Local).ToUniversalTime(),
                    LiveSessionId = "12345:999",
                    Platform = "网易云",
                    Title = "去年的歌",
                    Artist = "旧歌手",
                    Requester = "观众C",
                    RequesterUid = 30001
                }
            };

            var r = RequestStatsBuilder.BuildAnnual(records, StatsTimeRange.ThisYear, nowLocal);
            TestRun.Check(r.TotalRequests == 3 && r.UidAnchoredCount == 3 && r.UniqueRequesters == 2,
                "annual: 本年度过滤去年数据，并按 B 站 UID 合并改名观众");
            TestRun.Check(r.TopRequesters[0].Name == "新昵称A" &&
                          r.TopRequesters[0].Subtitle == "UID: 10086" &&
                          r.TopRequesters[0].Count == 2,
                "annual: UID 锚定观众展示最新昵称与 UID");
            TestRun.Check(r.LiveSessionCount == 2 && r.BusiestSessionCount == 2,
                "annual: 直播场次与最热闹场次计算正确");
            TestRun.Check(r.VideoCount == 2 && r.TopVideos.Count == 1 &&
                          r.TopVideos[0].Name.Contains("解析后真实标题") &&
                          r.TopVideos[0].Subtitle.Contains("BV1xx411c7mD"),
                "annual: BV 视频解析后真实标题与 BV 号进入 TopVideos");
            TestRun.Check(r.PeakMonth == 12 && r.PeakMonthCount == 2,
                "annual: 月度分布峰值命中 12 月");

            var prompt = RequestStatsBuilder.BuildAiPrompt(r, "星光音乐台");
            TestRun.Check(prompt.Contains("2026 年度") &&
                          prompt.Contains("星光音乐台") &&
                          prompt.Contains("【B站 BV 视频彩蛋】") &&
                          prompt.Contains("【直播时间与听歌节奏】") &&
                          prompt.Contains("解析后真实标题") &&
                          prompt.Contains("新昵称A") &&
                          prompt.Contains("UID: 10086") &&
                          prompt.Contains("有记录的直播场次：2 场"),
                "annual prompt: AI 提示词包含年度/BV解析标题/UID锚定观众/直播场次信息");
        }

        private static void TestStatsLogSerializationAndCsv()
        {
            var store = new RequestStatsLogStore();
            var reqUtc = new DateTime(2026, 12, 26, 14, 25, 30, DateTimeKind.Utc);
            var startUtc = new DateTime(2026, 12, 26, 13, 0, 0, DateTimeKind.Utc);
            store.Record("歌曲,含\"引号\"\t制表", "歌手\nA", "B站", "BV1xx411c7mD", "小明", 10086, reqUtc, true, "12345:1000", startUtc);
            TestRun.Check(store.Count == 1, "log: 记录写入成功");

            var tmp = Path.Combine(Path.GetTempPath(), "mt-stats-log-" + Guid.NewGuid().ToString("N") + ".tsv");
            try
            {
                TestRun.Check(store.SaveToFile(tmp), "log: 保存文件成功");
                var loaded = new RequestStatsLogStore();
                loaded.LoadFromFile(tmp);
                TestRun.Check(loaded.Count == 1, "log: 重读文件恢复 1 条");
                var rec = loaded.Snapshot()[0];
                TestRun.Check(rec.RequesterUid == 10086 &&
                              rec.LiveSessionId == "12345:1000" &&
                              rec.LiveElapsedSeconds == 5130 &&
                              rec.IsVideo &&
                              rec.TrackId == "BV1xx411c7mD",
                    "log: UID / 直播场次 / 已开播秒数 / BV 标志完整往返");

                var csv = RequestStatsLogStore.ExportCsv(loaded.Snapshot());
                TestRun.Check(csv.Contains("点歌B站UID") &&
                              csv.Contains("BV1xx411c7mD") &&
                              csv.Contains("10086") &&
                              csv.Contains("01:25:30") &&
                              csv.Contains("\"歌曲,含\"\"引号\"\" 制表\""),
                    "log csv: RFC-4180 转义、UID、BV 与已开播时长格式正确");
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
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
            TestRun.Check(r.HistoryCapped, "stats: 满历史上限标记 HistoryCapped");
        }
    }
}
