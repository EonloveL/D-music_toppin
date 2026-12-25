using System;
using System.Collections.Generic;
using System.IO;

namespace MusicToppin.Tests
{
    internal static class RequestHistoryTests
    {
        public static void Run()
        {
            Console.WriteLine("== 点歌历史追溯与一键黑名单 ==");
            TestRecordAndCap();
            TestFilterSearch();
            TestBlacklistTogglePlatforms();
            TestLocalTrackNotMisclassifiedAsQq();
            TestBroadAndMultiRuleRemoval();
            TestSerializationAndFileRoundTrip();
        }

        private static void TestRecordAndCap()
        {
            var store = new RequestHistoryStore();
            TestRun.Check(store.Count == 0, "history starts empty");

            TestRun.Check(store.RecordSong(null, "alice", DateTime.UtcNow) == null, "null song ignored");
            TestRun.Check(store.Record("   ", "歌手", "网易云", "12345", "alice", DateTime.UtcNow) == null, "blank title ignored");
            TestRun.Check(store.Count == 0, "invalid records do not increase count");

            var t0 = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
            store.RecordSong(new ResolvedSong
            {
                Title = "晴天",
                Artist = "周杰伦",
                SourceLabel = "QQ音乐",
                TrackId = "0039MnYb0qxYhV"
            }, "观众甲", t0);

            store.RecordSong(new ResolvedSong
            {
                Title = "千本樱",
                Artist = "UP主",
                SourceLabel = "",
                TrackId = ""
            }, "手动点播", t0.AddMinutes(1), isVideo: true, fallbackBvid: "BV1xx411c7mD");

            TestRun.Check(store.Count == 2, "two valid songs recorded");
            var snap = store.Snapshot();
            TestRun.Check(snap[0].Title == "千本樱", "newest entry appears first");
            TestRun.Check(snap[0].Platform == "B站", "video fallback fills B站 platform");
            TestRun.Check(snap[0].TrackId == "BV1xx411c7mD", "video fallback fills BV track id");
            TestRun.Check(snap[0].PlatformSummary == "B站 · BV1xx411c7mD", "platform summary includes BV");
            TestRun.Check(snap[0].DisplayTitle == "千本樱 - UP主", "display title combines title and artist");
            TestRun.Check(snap[1].Title == "晴天", "older entry shifts down");

            // 上限 300 条裁剪，保留最新
            var capStore = new RequestHistoryStore();
            for (var i = 1; i <= RequestHistoryStore.MaxEntries + 25; i++)
            {
                capStore.Record("歌" + i, "歌手", "网易云", (100000 + i).ToString(), "观众", t0.AddSeconds(i));
            }
            TestRun.Check(capStore.Count == RequestHistoryStore.MaxEntries, "history capped at MaxEntries");
            var capSnap = capStore.Snapshot();
            TestRun.Check(capSnap[0].Title == "歌325", "cap keeps newest entry");
            TestRun.Check(capSnap[capSnap.Count - 1].Title == "歌26", "cap drops oldest entries");

            capStore.Clear();
            TestRun.Check(capStore.Count == 0, "clear empties history");
        }

        private static void TestFilterSearch()
        {
            var store = new RequestHistoryStore();
            var t0 = new DateTime(2026, 12, 25, 11, 0, 0, DateTimeKind.Utc);
            store.Record("起风了", "买辣椒也用券", "网易云", "1330348068", "小明", t0);
            store.Record("七里香", "周杰伦", "QQ音乐", "004Z8Ihr0JIu5s", "小红", t0.AddMinutes(1));
            store.Record("Bad Apple!!", "Nomico", "B站", "BV1AbCdEf1234", "大壮", t0.AddMinutes(2), isVideo: true);

            TestRun.Check(store.Snapshot("").Count == 3, "empty filter returns all");
            TestRun.Check(store.Snapshot("bv1abcdef1234").Count == 1, "case-insensitive BV filter matches");
            TestRun.Check(store.Snapshot("1330348068").Count == 1, "netease id filter matches");
            TestRun.Check(store.Snapshot("周杰伦 qq").Count == 1, "multi-token filter matches artist + platform");
            TestRun.Check(store.Snapshot("小明 起风").Count == 1, "multi-token filter matches requester + title");
            TestRun.Check(store.Snapshot("周杰伦 网易云").Count == 0, "multi-token filter requires all tokens");
        }

        private static void TestBlacklistTogglePlatforms()
        {
            var bl = new SongBlacklist();

            var bv = new RequestHistoryEntry
            {
                Title = "测试视频",
                Artist = "某UP",
                Platform = "B站",
                TrackId = "BV1aB2cD3eF4",
                Requester = "观众",
                IsVideo = true
            };
            var ne = new RequestHistoryEntry
            {
                Title = "夜曲",
                Artist = "周杰伦",
                Platform = "网易云",
                TrackId = "186016",
                Requester = "观众"
            };
            var qq = new RequestHistoryEntry
            {
                Title = "简单爱",
                Artist = "周杰伦",
                Platform = "QQ音乐",
                TrackId = "001OyHbk2MSIi4",
                Requester = "观众"
            };
            var noId = new RequestHistoryEntry
            {
                Title = "未知来源歌曲",
                Artist = "佚名",
                Platform = "网易云",
                TrackId = "",
                Requester = "观众"
            };

            // B站 BV：ExactId + 大小写保留
            var addBv = RequestHistoryBlacklist.AddEntry(bl, bv);
            TestRun.Check(addBv.Added, "bv added to blacklist");
            TestRun.Check(addBv.Rule.Type == BlacklistRuleType.ExactId, "bv uses ExactId rule");
            TestRun.Check(addBv.Rule.Platform == BlacklistPlatform.Bilibili, "bv uses Bilibili platform");
            TestRun.Check(addBv.Rule.Value == "BV1aB2cD3eF4", "bv keeps exact case");

            BlacklistRule hit;
            TestRun.Check(RequestHistoryBlacklist.IsBlacklisted(bl, bv, out hit), "bv detected as blacklisted");
            TestRun.Check(RequestHistoryBlacklist.DescribeStatus(hit) == "已拉黑（ID）", "bv status label");

            // 网易云精确 ID
            var addNe = RequestHistoryBlacklist.AddEntry(bl, ne);
            TestRun.Check(addNe.Added, "netease added");
            TestRun.Check(addNe.Rule.Type == BlacklistRuleType.ExactId, "netease uses ExactId");
            TestRun.Check(addNe.Rule.Platform == BlacklistPlatform.Netease, "netease platform");

            // QQ 精确 songmid
            var addQq = RequestHistoryBlacklist.AddEntry(bl, qq);
            TestRun.Check(addQq.Added, "qq added");
            TestRun.Check(addQq.Rule.Type == BlacklistRuleType.ExactId, "qq uses ExactId");
            TestRun.Check(addQq.Rule.Platform == BlacklistPlatform.QQ, "qq platform");

            // 无 ID 回退歌名关键字
            var addNoId = RequestHistoryBlacklist.AddEntry(bl, noId);
            TestRun.Check(addNoId.Added, "no-id song added");
            TestRun.Check(addNoId.Rule.Type == BlacklistRuleType.TitleKeyword, "no-id falls back to TitleKeyword");
            TestRun.Check(addNoId.Rule.Platform == BlacklistPlatform.Any, "no-id uses Any platform");

            // 逐个移出验证
            List<BlacklistRule> removed;
            TestRun.Check(RequestHistoryBlacklist.RemoveEntry(bl, bv, out removed) == 1, "bv removed count");
            TestRun.Check(!RequestHistoryBlacklist.IsBlacklisted(bl, bv, out hit), "bv no longer blacklisted");
            TestRun.Check(RequestHistoryBlacklist.DescribeStatus(hit) == "正常", "status reverts to 正常");

            TestRun.Check(RequestHistoryBlacklist.RemoveEntry(bl, ne, out removed) == 1, "netease removed");
            TestRun.Check(RequestHistoryBlacklist.RemoveEntry(bl, qq, out removed) == 1, "qq removed");
            TestRun.Check(RequestHistoryBlacklist.RemoveEntry(bl, noId, out removed) == 1, "no-id removed");
            TestRun.Check(bl.Count == 0, "all added rules cleanly removed");
        }

        private static void TestLocalTrackNotMisclassifiedAsQq()
        {
            var local = new RequestHistoryEntry
            {
                Title = "本地翻唱",
                Artist = "主播",
                Platform = "本地",
                TrackId = "a1b2c3d4e5f6", // 12位字母数字，绝不能被误判为 QQ songmid
                Requester = "观众"
            };
            TestRun.Check(local.PlatformSummary == "本地", "local summary hides internal track id");

            BlacklistRuleType type;
            BlacklistPlatform plat;
            string value;
            TestRun.Check(RequestHistoryBlacklist.TryBuildRule(local, out type, out plat, out value), "local builds rule");
            TestRun.Check(type == BlacklistRuleType.TitleKeyword, "local must fall back to TitleKeyword");
            TestRun.Check(plat == BlacklistPlatform.Any, "local must not map to QQ platform");
            TestRun.Check(value == "本地翻唱", "local uses title keyword");
        }

        private static void TestBroadAndMultiRuleRemoval()
        {
            var bl = new SongBlacklist();
            var entry = new RequestHistoryEntry
            {
                Title = "告白气球（Live版）",
                Artist = "周杰伦",
                Platform = "网易云",
                TrackId = "418603077",
                Requester = "观众"
            };

            var exactRes = bl.AddRule(BlacklistRuleType.ExactId, BlacklistPlatform.Netease, "418603077");
            var titleExactRes = bl.AddRule(BlacklistRuleType.TitleKeyword, BlacklistPlatform.Any, "告白气球（Live版）");
            var titleBroadRes = bl.AddRule(BlacklistRuleType.TitleKeyword, BlacklistPlatform.Any, "告白气球");
            var artistRes = bl.AddRule(BlacklistRuleType.ArtistKeyword, BlacklistPlatform.Any, "周杰伦");

            TestRun.Check(!RequestHistoryBlacklist.IsBroadRule(exactRes.Rule, entry), "exact id rule is not broad");
            TestRun.Check(!RequestHistoryBlacklist.IsBroadRule(titleExactRes.Rule, entry), "exact full title rule is not broad");
            TestRun.Check(RequestHistoryBlacklist.IsBroadRule(titleBroadRes.Rule, entry), "partial title keyword is broad");
            TestRun.Check(RequestHistoryBlacklist.IsBroadRule(artistRes.Rule, entry), "artist keyword is broad");

            var matches = RequestHistoryBlacklist.FindMatchingRules(bl, entry);
            TestRun.Check(matches.Count == 4, "all 4 matching rules detected");

            List<BlacklistRule> removed;
            var count = RequestHistoryBlacklist.RemoveEntry(bl, entry, out removed);
            TestRun.Check(count == 4, "all matching rules removed");
            BlacklistRule hit;
            TestRun.Check(!RequestHistoryBlacklist.IsBlacklisted(bl, entry, out hit), "entry cleanly unblacklisted after multi-rule remove");
        }

        private static void TestSerializationAndFileRoundTrip()
        {
            var store = new RequestHistoryStore();
            var t1 = new DateTime(2026, 12, 25, 12, 30, 45, DateTimeKind.Utc);
            var t2 = new DateTime(2026, 12, 25, 12, 31, 10, DateTimeKind.Utc);
            store.Record("歌名\t含制表\r\n换行|竖线", "歌手A", "网易云", "999888777", "观众\t1", t1, false);
            store.Record("BV测试", "UP\n主", "B站", "BV1xx411c7mD", "手动点播", t2, true);

            var raw = store.Serialize();
            var rawWithNoise = raw + "\n# 注释行\n坏行只有两列\t1\nnot-a-timestamp\t0\t网易云\t1\t人\t歌\t手\n1700000000\t0\t网易云\t1\t人\t\t手\n";

            var restored = new RequestHistoryStore();
            var loadedCount = restored.Deserialize(rawWithNoise);
            TestRun.Check(loadedCount == 2, "deserialize skips comments and malformed lines");

            var snap = restored.Snapshot();
            TestRun.Check(snap[0].Title == "BV测试", "newest entry preserved");
            TestRun.Check(snap[0].IsVideo, "video flag preserved");
            TestRun.Check(snap[0].Artist == "UP 主", "newlines sanitized to spaces");
            TestRun.Check(snap[0].RequestedAtUtc == t2, "timestamp round-trips to exact second");
            TestRun.Check(snap[1].Title == "歌名 含制表  换行|竖线", "tabs and pipes sanitized safely");
            TestRun.Check(snap[1].Requester == "观众 1", "requester tab sanitized");

            var tmp = Path.Combine(Path.GetTempPath(), "music-toppin-rh-test-" + Guid.NewGuid().ToString("N") + ".tsv");
            try
            {
                TestRun.Check(store.SaveToFile(tmp), "save to file succeeds");
                var fileStore = new RequestHistoryStore();
                fileStore.LoadFromFile(tmp);
                TestRun.Check(fileStore.Count == 2, "load from file restores entries");

                // 损坏文件不清空现有内存
                File.WriteAllText(tmp, "corrupt-line-1\ncorrupt-line-2\n");
                fileStore.LoadFromFile(tmp);
                TestRun.Check(fileStore.Count == 2, "corrupt file keeps existing in-memory history");

                // 覆盖已有文件（走原子替换路径）且不留 *.tmp 残留
                TestRun.Check(store.SaveToFile(tmp), "second save over existing file succeeds");
                var fileStore2 = new RequestHistoryStore();
                fileStore2.LoadFromFile(tmp);
                TestRun.Check(fileStore2.Count == 2, "existing file replaced cleanly");
                var dir = Path.GetDirectoryName(tmp) ?? "";
                var baseName = Path.GetFileName(tmp);
                var strayTmp = false;
                foreach (var fn in Directory.GetFiles(dir, baseName + ".*.tmp")) { strayTmp = true; }
                TestRun.Check(!strayTmp, "no temporary history file left behind");

                // 入队占位记录（查询串）可在预览/解析后原地回填真实歌名/歌手/ID
                var live = store.Record("BV1xx411c7mD", "", "B站", "", "观众乙", t1.AddMinutes(3), true);
                live.Title = "千本樱";
                live.Artist = "UP主";
                live.TrackId = "BV1xx411c7mD";
                TestRun.Check(store.Snapshot("千本樱").Count == 1 && store.Snapshot("千本樱 UP主").Count == 1 &&
                              store.Snapshot("千本樱").Contains(live),
                    "enqueued placeholder metadata updates in place and remains searchable");
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }
    }
}
