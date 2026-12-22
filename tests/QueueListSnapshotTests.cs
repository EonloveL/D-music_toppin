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

            q.TakeNext(); // A歌成为正在播放，Current=A
            var rows = QueueListSnapshot.Build(q, 8);
            TestRun.Check(rows.Count == 4 && rows[0].Current && rows[0].Title == "A歌" && rows[0].Requester == "甲",
                "点歌列表：当前行来自正在播放的 QueueItem");
            TestRun.Check(!rows[1].Current && rows[1].Title == "B歌" && rows[1].Requester == "乙" &&
                          !rows[2].Current && rows[2].Title == "C歌" && rows[2].Requester == "丙",
                "点歌列表：待播行的歌名与点歌人同行配对，点歌人不上移");

            // 「切歌 3」与列表编号一致：当前 A 在播，待播 1=B、2=C、3=D，切歌 3 应切到 D歌/丁
            const int position = 3;
            var targetBefore = q.Items[position - 1];
            TestRun.Check(targetBefore.DisplayName == "D歌" && targetBefore.Requester == "丁", "切歌 N：待播序号与列表编号一致");
            q.Move(position - 1, 0);
            q.TakeNext();
            rows = QueueListSnapshot.Build(q, 8);
            TestRun.Check(rows.Count == 3 && rows[0].Current && rows[0].Title == "D歌" && rows[0].Requester == "丁",
                "切歌 N 后：正在播放的歌与点歌人一致");
            TestRun.Check(!rows[1].Current && rows[1].Title == "B歌" && rows[1].Requester == "乙" &&
                          !rows[2].Current && rows[2].Title == "C歌" && rows[2].Requester == "丙",
                "切歌 N 后：待播行顺序和点歌人不串位");

            var limited = QueueListSnapshot.Build(q, 1);
            TestRun.Check(limited.Count == 2 && limited[0].Current && !limited[1].Current, "点歌列表：maxPending 只限制待播数量");

            q.ClearCurrent();
            rows = QueueListSnapshot.Build(q, 8);
            TestRun.Check(rows.Count > 0 && !rows[0].Current, "点歌列表：没有当前队列项时不伪造当前行");
        }
    }
}
