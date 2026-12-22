using System;

namespace MusicToppin.Tests
{
    internal static class QueueListSnapshotTests
    {
        private static SongRequest Req(string query, string user, long uid)
        {
            SongRequest r;
            SongRequestParser.TryParse("点歌 " + query, user, uid, out r);
            return r;
        }

        public static void Run()
        {
            TestRun.Section("点歌列表行一致性");

            var q = new RequestQueue { UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero, MaxSize = 20 };
            q.Enqueue(Req("A歌", "甲", 101));
            q.Enqueue(Req("B歌", "乙", 102));
            q.Enqueue(Req("C歌", "丙", 103));
            q.Enqueue(Req("D歌", "丁", 104));

            var aItem = q.Items[0];
            q.TakeNext(); // A歌成为正在播放，Current=A
            var rows = QueueListSnapshot.Build(q, 8);
            TestRun.Check(rows.Count == 4 && rows[0].Current && rows[0].Title == "A歌" && rows[0].Requester == "甲",
                "点歌列表：当前行来自正在播放的 QueueItem");
            TestRun.Check(!rows[1].Current && rows[1].Title == "B歌" && rows[1].Requester == "乙" &&
                          !rows[2].Current && rows[2].Title == "C歌" && rows[2].Requester == "丙",
                "点歌列表：待播行的歌名与点歌人同行配对，点歌人不上移");

            // Current 非空时 API 不静默覆盖旧项
            TestRun.Check(q.TakeNext() == null && ReferenceEquals(q.Current, aItem) && q.Count == 3,
                "队列保护：Current 未清空时 TakeNext 返回 null 不丢当前项/队首");
            TestRun.Check(!q.RestoreCurrent(q.Items[0]) && ReferenceEquals(q.Current, aItem) && q.Count == 3,
                "队列保护：Current 未清空时 RestoreCurrent 拒绝覆盖");

            // 「切歌 3」与列表待播编号一致：当前 A 在播，待播 1=B、2=C、3=D；切歌 3 移除待播第 3 首（D），不打断当前 A
            const int position = 3;
            var targetBefore = q.Items[position - 1];
            TestRun.Check(targetBefore.DisplayName == "D歌" && targetBefore.Requester == "丁", "切歌 N：待播序号与列表编号一致");
            var removedBySkipN = q.RemoveAt(position); // 与生产「切歌 N」一致：RemoveAt(N)
            rows = QueueListSnapshot.Build(q, 8);
            TestRun.Check(removedBySkipN == targetBefore && rows.Count == 3 &&
                          rows[0].Current && rows[0].Title == "A歌" && rows[0].Requester == "甲",
                "切歌 N 后：移除的是待播第 N 首，当前正在播放的歌与点歌人不变");
            TestRun.Check(!rows[1].Current && rows[1].Title == "B歌" && rows[1].Requester == "乙" &&
                          !rows[2].Current && rows[2].Title == "C歌" && rows[2].Requester == "丙",
                "切歌 N 后：待播剩余行（B、C）顺序和点歌人不串位");

            var limited = QueueListSnapshot.Build(q, 1);
            TestRun.Check(limited.Count == 2 && limited[0].Current && !limited[1].Current, "点歌列表：maxPending 只限制待播数量");

            // 历史回退恢复 Current：ClearCurrent 后可恢复同一 QueueItem，当前行仍指向该点歌人
            q.ClearCurrent();
            TestRun.Check(q.RestoreCurrent(aItem) && ReferenceEquals(q.Current, aItem), "历史回退：清空 Current 后 RestoreCurrent 成功");
            rows = QueueListSnapshot.Build(q, 8);
            TestRun.Check(rows.Count == 3 && rows[0].Current && rows[0].Requester == "甲" &&
                          !rows[1].Current && rows[1].Requester == "乙" &&
                          !rows[2].Current && rows[2].Requester == "丙",
                "历史回退：当前行显示回退歌曲的点歌人，待播仍按 B、C 顺序从 1 编号");

            q.ClearCurrent();
            rows = QueueListSnapshot.Build(q, 8);
            TestRun.Check(rows.Count > 0 && !rows[0].Current, "点歌列表：没有当前队列项时不伪造当前行");

            PreviewAndHistorySyncTests();
            AwaySkipQueueSimulationTest();
        }

        private static void PreviewAndHistorySyncTests()
        {
            TestRun.Section("点歌列表元数据竞态与回退同步");
            var q = new RequestQueue { UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero, MaxSize = 20 };
            var item = q.Enqueue(Req("搜索词", "点歌人甲", 301)).Item;

            // 1) 预览先返回：未正式解析时可更新显示
            TestRun.Check(item.ApplyPreview("预览歌", "预览歌手", "网易云") && !item.Resolved,
                "预览元数据：未正式解析时可先填预览歌名（不标 Resolved）");

            // 2) 正式解析完成：写入实际播放歌曲
            item.ApplyResolved(new ResolvedSong
            {
                Title = "正式歌", Artist = "正式歌手", SourceLabel = "QQ音乐",
                AudioUrl = "https://example.invalid/a.m4a", Duration = TimeSpan.FromSeconds(200)
            });
            TestRun.Check(item.Resolved && item.Title == "正式歌" && item.SourceLabel == "QQ音乐", "正式解析：ApplyResolved 写入正式元数据");

            // 3) 迟到的预览随后回来：绝不能覆盖正式解析结果（Reviewer 3 阻断回归）
            TestRun.Check(!item.ApplyPreview("迟到的另一首预览", "错误点歌人无关", "网易云") &&
                          item.Title == "正式歌" && item.Artist == "正式歌手" && item.SourceLabel == "QQ音乐",
                "竞态回归：迟到的 Preview 晚于正式 Resolve 返回时不得覆盖 QueueItem");

            q.TakeNext();
            var currentRow = QueueListSnapshot.Build(q, 8)[0];
            TestRun.Check(currentRow.Current && currentRow.Title == "正式歌 - 正式歌手" && currentRow.Requester == "点歌人甲" &&
                          currentRow.Platform == "QQ音乐",
                "当前行：标题/平台/点歌人均取自同一 QueueItem 的正式解析结果");

            // 4) 历史回退跨平台重解析：QueueItem 同步新 SourceLabel / Title / URL
            item.ApplyResolved(new ResolvedSong
            {
                Title = "正式歌(回退源)", Artist = "正式歌手", SourceLabel = "网易云",
                AudioUrl = "https://example.invalid/b.m4a", Duration = TimeSpan.FromSeconds(198)
            });
            currentRow = QueueListSnapshot.Build(q, 8)[0];
            TestRun.Check(currentRow.Title == "正式歌(回退源) - 正式歌手" && currentRow.Platform == "网易云" &&
                          item.ResolvedUrl == "https://example.invalid/b.m4a",
                "历史回退：跨平台重解析后当前行平台/歌名与 QueueItem 同步更新");
        }

        private static void AwaySkipQueueSimulationTest()
        {
            TestRun.Section("连续离开跳过队列模拟");
            var now = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
            var tracker = new ViewerPresenceTracker();
            // 观众 1 在 2 小时前活跃（已离开），观众 2 刚刚活跃（在直播间）
            tracker.Observe(701, "离开者", now.AddHours(-2));
            tracker.Observe(702, "在线者", now.AddSeconds(-30));

            var q = new RequestQueue { UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero, MaxSize = 20, MaxPerRequester = 3 };
            for (var i = 1; i <= 3; i++) q.Enqueue(Req("离开歌" + i, "离开者", 701));
            q.Enqueue(Req("在线歌A", "在线者", 702));
            for (var i = 4; i <= 6; i++) q.Enqueue(Req("离开歌" + i, "离开者", 701), ignoreRequesterLimit: true);
            q.Enqueue(Req("在线歌B", "在线者", 702));

            var skipped = 0;
            var played = new List<string>();
            var safety = 0;
            // 模拟主播连续起播：每首解析完成后调用 AwaySkipPolicy，离开则 ClearCurrent + ContinuePlayback
            while ((q.Current != null || q.Count > 0) && safety++ < 50)
            {
                if (q.Current == null) q.TakeNext();
                var cur = q.Current;
                if (cur == null) break;

                var leave = AwaySkipPolicy.ShouldSkip(true, true, 1,
                    cur.Request.RequesterUid, cur.Request.Requester, tracker, now, 60);
                if (leave)
                {
                    skipped++;
                    q.ClearCurrent();
                    continue;
                }

                played.Add(cur.DisplayName);
                q.ClearCurrent();
            }

            TestRun.Check(skipped == 6 && played.Count == 2 && played[0] == "在线歌A" && played[1] == "在线歌B" && q.Count == 0 &&
                          safety < 50,
                "连续离开跳过：6 首离开观众的歌全部跳过出队不重入、不误清队列，2 首在线观众的歌依次播放");
        }
    }
}
