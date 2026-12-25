using System;
using System.Text;

namespace MusicToppin.Tests
{
    internal static class GiftPriorityTests
    {
        public static void Run()
        {
            Console.WriteLine("== 分层插队 / 本场送礼优先 / 默认随机模式 ==");
            TestGiftPriorityTracker();
            TestTieredFifoQueue();
            TestParseGiftUid();
        }

        private static void TestGiftPriorityTracker()
        {
            var tracker = new GiftPriorityTracker();
            TestRun.Check(tracker.Count == 0, "gift tracker starts empty");
            TestRun.Check(!tracker.TryConsume(1001, "Alice"), "unknown user cannot consume");

            // UID 1 次性消耗 + 再送礼恢复
            tracker.RecordGift(1001, "Alice");
            TestRun.Check(tracker.HasPriority(1001, "Alice"), "uid gift grants priority");
            TestRun.Check(!tracker.HasPriority(2002, "Alice"), "different uid with same name cannot steal uid pass");
            TestRun.Check(!tracker.TryConsume(2002, "Alice"), "different uid cannot consume uid pass");
            TestRun.Check(tracker.TryConsume(1001, "AliceRenamed"), "uid pass survives rename and consumes once");
            TestRun.Check(!tracker.TryConsume(1001, "Alice"), "second consume fails after 1-shot pass used");

            tracker.RecordGift(1001, "Alice");
            TestRun.Check(tracker.HasPriority(1001, "Alice"), "re-gifting re-enables priority");

            // 无 UID 礼物（例如本地 --fake-gift）回退按昵称匹配（忽略大小写与首尾空格）
            tracker.RecordGift(0, "  Bob  ");
            TestRun.Check(tracker.HasPriority(0, "bob"), "name-only gift matches case-insensitively");
            TestRun.Check(tracker.TryConsume(9999, "BOB"), "name-only pass consumed once");
            TestRun.Check(!tracker.HasPriority(0, "bob"), "name-only pass cleared after consume");

            // Reset 清空全部
            tracker.RecordGift(3003, "Carol");
            tracker.Reset();
            TestRun.Check(tracker.Count == 0 && !tracker.HasPriority(3003, "Carol"), "reset clears all priority entries");
        }

        private static void TestTieredFifoQueue()
        {
            var q = new RequestQueue();
            var a = q.Enqueue(new SongRequest { Source = SongSource.Netease, Query = "A", Requester = "u1", RequesterUid = 1 }, ignoreLimits: true).Item;
            var b = q.Enqueue(new SongRequest { Source = SongSource.Netease, Query = "B", Requester = "u2", RequesterUid = 2 }, ignoreLimits: true).Item;
            var g1 = q.Enqueue(new SongRequest { Source = SongSource.Netease, Query = "G1", Requester = "u3", RequesterUid = 3 }, ignoreLimits: true).Item;
            var g1Pos = q.InsertByPriority(g1.Id, QueueItem.PriorityGift, pinned: true);
            var g2 = q.Enqueue(new SongRequest { Source = SongSource.Netease, Query = "G2", Requester = "u4", RequesterUid = 4 }, ignoreLimits: true).Item;
            var g2Pos = q.InsertByPriority(g2.Id, QueueItem.PriorityGift, pinned: true);
            var s1 = q.Enqueue(new SongRequest { Source = SongSource.Netease, Query = "S1", Requester = "u5", RequesterUid = 5 }, ignoreLimits: true).Item;
            var s1Pos = q.InsertByPriority(s1.Id, QueueItem.PrioritySuperChat, pinned: true);
            var s2 = q.Enqueue(new SongRequest { Source = SongSource.Netease, Query = "S2", Requester = "u6", RequesterUid = 6 }, ignoreLimits: true).Item;
            var s2Pos = q.InsertByPriority(s2.Id, QueueItem.PrioritySuperChat, pinned: true);
            var c = q.Enqueue(new SongRequest { Source = SongSource.Netease, Query = "C", Requester = "u7", RequesterUid = 7 }, ignoreLimits: true).Item;

            TestRun.Check(g1Pos == 1, "first gift jumps to #1 ahead of normal A/B");
            TestRun.Check(g2Pos == 2, "second gift stays behind first gift (#2)");
            TestRun.Check(s1Pos == 1, "first SC jumps to #1 ahead of gifts");
            TestRun.Check(s2Pos == 2, "second SC stays behind first SC (#2)");

            var order = "";
            for (var i = 0; i < q.Items.Count; i++)
            {
                if (i > 0) order += ",";
                order += q.Items[i].Request.Query;
            }
            TestRun.Check(order == "S1,S2,G1,G2,A,B,C", "tiered FIFO order is S1,S2,G1,G2,A,B,C (got " + order + ")");
            TestRun.Check(s1.Pinned && s2.Pinned && g1.Pinned && g2.Pinned, "SC and gift items marked pinned");
            TestRun.Check(!a.Pinned && !b.Pinned && !c.Pinned, "normal items remain unpinned");
            TestRun.Check(q.InsertByPriority("missing-id", QueueItem.PrioritySuperChat) == -1, "unknown id returns -1");

            // 主播手动 Promote 仍然直接置顶到第 1 位
            TestRun.Check(q.Promote(c.Id), "manual promote succeeds");
            TestRun.Check(q.Items[0].Id == c.Id, "manual promote moves item directly to index 0");
        }

        private static void TestParseGiftUid()
        {
            // SEND_GIFT 明文
            var sendGiftJson = Json.Parse("{\"cmd\":\"SEND_GIFT\",\"data\":{\"uid\":123456,\"uname\":\"Alice\",\"giftName\":\"小心心\",\"num\":2}}");
            var g1 = DanmakuProtocol.ParseGift(sendGiftJson);
            TestRun.Check(g1 != null && g1.Kind == "gift" && g1.Uid == 123456 && g1.UserName == "Alice" && g1.Count == 2,
                "SEND_GIFT parses uid");

            // GUARD_BUY 上舰
            var guardJson = Json.Parse("{\"cmd\":\"GUARD_BUY\",\"data\":{\"uid\":654321,\"username\":\"Captain\",\"guard_level\":3}}");
            var g2 = DanmakuProtocol.ParseGift(guardJson);
            TestRun.Check(g2 != null && g2.Kind == "up" && g2.Uid == 654321 && g2.UserName == "Captain" && g2.GuardLevel == 3,
                "GUARD_BUY parses uid");

            // SEND_GIFT_V2 protobuf（field 1=uid, field 2=userName, field 10={field 2=giftName, field 3=num}, field 11=switch=1）
            var pb = BuildGiftV2Pb(778899, "Bob", "小花花", 3, switchOn: true);
            var v2Json = Json.Parse("{\"cmd\":\"SEND_GIFT_V2\",\"data\":{\"pb\":\"" + Convert.ToBase64String(pb) + "\"}}");
            var g3 = DanmakuProtocol.ParseGift(v2Json);
            TestRun.Check(g3 != null && g3.Kind == "gift" && g3.Uid == 778899 && g3.UserName == "Bob" && g3.GiftName == "小花花" && g3.Count == 3,
                "SEND_GIFT_V2 parses uid");
        }

        private static byte[] BuildGiftV2Pb(long uid, string userName, string giftName, int num, bool switchOn)
        {
            using (var ms = new System.IO.MemoryStream())
            {
                // field 1: varint uid
                WriteVarint(ms, (1 << 3) | 0);
                WriteVarint(ms, (ulong)uid);
                // field 2: string userName
                WriteString(ms, 2, userName);
                // field 10: submessage gift item (field 2=name, field 3=num)
                using (var item = new System.IO.MemoryStream())
                {
                    WriteString(item, 2, giftName);
                    WriteVarint(item, (3 << 3) | 0);
                    WriteVarint(item, (ulong)num);
                    var itemBytes = item.ToArray();
                    WriteVarint(ms, (10 << 3) | 2);
                    WriteVarint(ms, (ulong)itemBytes.Length);
                    ms.Write(itemBytes, 0, itemBytes.Length);
                }
                // field 11: switch
                WriteVarint(ms, (11 << 3) | 0);
                WriteVarint(ms, switchOn ? 1UL : 0UL);
                return ms.ToArray();
            }
        }

        private static void WriteString(System.IO.MemoryStream ms, int field, string value)
        {
            var bytes = Encoding.UTF8.GetBytes(value ?? "");
            WriteVarint(ms, (ulong)((field << 3) | 2));
            WriteVarint(ms, (ulong)bytes.Length);
            ms.Write(bytes, 0, bytes.Length);
        }

        private static void WriteVarint(System.IO.MemoryStream ms, ulong value)
        {
            while (value >= 0x80)
            {
                ms.WriteByte((byte)((value & 0x7F) | 0x80));
                value >>= 7;
            }
            ms.WriteByte((byte)value);
        }
    }
}
