using System;
using System.Collections.Generic;

namespace MusicToppin.Tests
{
    /// <summary>热更新队列持久化：编码/解码往返、特殊字符、坏行忽略、版本校验。</summary>
    internal static class QueuePersistenceTests
    {
        public static void Run()
        {
            TestRun.Section("热更新队列持久化");

            var savedAt = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
            var requests = new List<SongRequest>
            {
                new SongRequest
                {
                    Raw = "点歌 起风了",
                    Source = SongSource.Netease,
                    Query = "起风了",
                    Requester = "观众A",
                    RequesterUid = 10001
                },
                new SongRequest
                {
                    Raw = "点歌 qq | 晴天\n换行",
                    Source = SongSource.QQ,
                    Query = "晴天|Live",
                    Requester = "观众|B\n第二行",
                    RequesterUid = 10002,
                    IsVideo = false
                },
                new SongRequest
                {
                    Raw = "点歌 BV1xx411c7mD",
                    Source = SongSource.Bilibili,
                    Query = "BV1xx411c7mD",
                    Requester = "观众C",
                    RequesterUid = 0,
                    IsVideo = true
                }
            };

            var text = QueuePersistence.Encode(requests, savedAt);
            var snapshot = QueuePersistence.Decode(text);
            TestRun.Check(snapshot != null && snapshot.Requests.Count == 3, "队列：3 首往返");
            TestRun.Check(snapshot.SavedAtUtc == savedAt, "队列：保存时间往返");
            TestRun.Check(snapshot.Requests[0].Query == "起风了" && snapshot.Requests[0].Source == SongSource.Netease, "队列：来源/歌名");
            TestRun.Check(snapshot.Requests[1].Query == "晴天|Live" && snapshot.Requests[1].Requester == "观众|B\n第二行", "队列：歌名/昵称含分隔符与换行");
            TestRun.Check(snapshot.Requests[2].IsVideo && snapshot.Requests[2].Source == SongSource.Bilibili, "队列：视频点播标记");

            TestRun.Check(QueuePersistence.Decode("bad data") == null, "队列：无版本头拒绝");
            TestRun.Check(QueuePersistence.Decode("") == null, "队列：空文件拒绝");
            TestRun.Check(QueuePersistence.Decode(QueuePersistence.Encode(new List<SongRequest>(), savedAt)).Requests.Count == 0, "队列：空队列往返");

            var bad = "# MusicToppin pending queue v1\nsaved=" + savedAt.Ticks + "\nitem=bad\n";
            var badSnapshot = QueuePersistence.Decode(bad);
            TestRun.Check(badSnapshot != null && badSnapshot.Requests.Count == 0, "队列：坏行忽略");

            var idRequest = new SongRequest { Raw = "点歌 id:1330348068", Source = SongSource.Netease, Query = "1330348068", Requester = "观众D", IsId = true };
            var idSnapshot = QueuePersistence.Decode(QueuePersistence.Encode(new List<SongRequest> { idRequest }, savedAt));
            TestRun.Check(idSnapshot.Requests.Count == 1 && idSnapshot.Requests[0].IsId, "队列：id 点歌标记往返");

            var badSource = "# MusicToppin pending queue v1\nsaved=" + savedAt.Ticks +
                            "\nitem=" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("点歌")) + "|99|" +
                            Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("歌")) + "|" +
                            Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("人")) + "|1|0|0\n";
            var badSourceSnapshot = QueuePersistence.Decode(badSource);
            TestRun.Check(badSourceSnapshot != null && badSourceSnapshot.Requests.Count == 0, "队列：非法来源忽略");

            var many = new List<SongRequest>();
            for (var i = 0; i < 25; i++) many.Add(new SongRequest { Raw = "点歌 " + i, Source = SongSource.Netease, Query = "歌" + i, Requester = "人" + i });
            TestRun.Check(QueuePersistence.Decode(QueuePersistence.Encode(many, savedAt)).Requests.Count == 23, "队列：超过 23 首截断（含付费溢出）");

            var current = new SongRequest { Raw = "点歌 qq", Source = SongSource.QQ, Query = "0039MnYb0qxYhV", IsId = true, Requester = "观众E" };
            var withCurrent = QueuePersistence.Decode(QueuePersistence.Encode(requests, savedAt, current, 42.5));
            TestRun.Check(withCurrent.CurrentRequest != null && withCurrent.CurrentRequest.Query == "0039MnYb0qxYhV", "队列：当前歌曲往返");
            TestRun.Check(Math.Abs(withCurrent.CurrentPositionSeconds - 42.5) < 0.01, "队列：当前播放秒数往返");
            TestRun.Check(withCurrent.Requests.Count == 3, "队列：当前歌曲不影响待播队列");

            // v1.12.3 新增来源标记向后兼容：旧 7 段 item / 10 段 current 可读且默认 0/false
            TestRun.Check(snapshot.ItemSuperChatIds.Count == 3 && snapshot.ItemSuperChatIds[0] == 0 &&
                          snapshot.ItemLocalTestFlags.Count == 3 && !snapshot.ItemLocalTestFlags[0] &&
                          snapshot.CurrentSuperChatId == 0 && !snapshot.CurrentIsLocalTest,
                "队列兼容：旧格式 item/current 缺省 scId=0、localTest=false 且平行列表对齐");

            var scIds = new List<long> { 900001, 0, 900003 };
            var localFlags = new List<bool> { false, true, false };
            var rich = QueuePersistence.Encode(requests, savedAt, current, 33.25,
                scIds, localFlags, 900099, true);
            var richSnap = QueuePersistence.Decode(rich);
            TestRun.Check(richSnap != null && richSnap.ItemSuperChatIds.Count == 3 && richSnap.ItemLocalTestFlags.Count == 3 &&
                          richSnap.ItemSuperChatIds[0] == 900001 && richSnap.ItemSuperChatIds[2] == 900003 &&
                          richSnap.ItemLocalTestFlags[1] && !richSnap.ItemLocalTestFlags[0] &&
                          richSnap.CurrentSuperChatId == 900099 && richSnap.CurrentIsLocalTest &&
                          Math.Abs(richSnap.CurrentPositionSeconds - 33.25) < 0.01,
                "队列往返：新 9 段 item（含 scId/localTest）与 12 段 current 完整还原且保留原字段");
            TestRun.Check(richSnap.ItemPriorityTiers.Count == 3 && richSnap.ItemPriorityTiers[0] == QueueItem.PrioritySuperChat &&
                          richSnap.ItemPriorityTiers[1] == 0 && richSnap.ItemPriorityTiers[2] == QueueItem.PrioritySuperChat &&
                          richSnap.ItemPinnedFlags[0] && !richSnap.ItemPinnedFlags[1] && richSnap.ItemPinnedFlags[2],
                "队列兼容：未传 tier 列表时旧 SC 推导为插队+置顶，普通项为 0/非置顶");

            // 新 11 段 item：送礼/SC 插队层级与显式置顶区分往返
            var tierList = new List<int> { QueueItem.PriorityGift, QueueItem.PrioritySuperChat, 0 };
            var pinList = new List<bool> { false, true, false };
            var tiersEncoded = QueuePersistence.Encode(requests, savedAt, current, 33.25,
                scIds, localFlags, 900099, true, tierList, pinList);
            var tiersSnap = QueuePersistence.Decode(tiersEncoded);
            TestRun.Check(tiersSnap != null && tiersSnap.ItemPriorityTiers.Count == 3 && tiersSnap.ItemPinnedFlags.Count == 3 &&
                          tiersSnap.ItemPriorityTiers[0] == QueueItem.PriorityGift && !tiersSnap.ItemPinnedFlags[0] &&
                          tiersSnap.ItemPriorityTiers[1] == QueueItem.PrioritySuperChat && tiersSnap.ItemPinnedFlags[1] &&
                          tiersSnap.ItemPriorityTiers[2] == 0 && !tiersSnap.ItemPinnedFlags[2],
                "队列往返：热更新快照完整保留送礼插队层级（不置顶）与 SC 置顶标记");

            // 混合旧行与新行、非法 scId 降级 0
            var b64q = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("旧行"));
            var mixed = "# MusicToppin pending queue v1\nsaved=" + savedAt.Ticks +
                        "\nitem=" + b64q + "|0|" + b64q + "|" + b64q + "|7|0|0" +
                        "\nitem=" + b64q + "|0|" + b64q + "|" + b64q + "|8|0|0|abc|1" +
                        "\nitem=" + b64q + "|0|" + b64q + "|" + b64q + "|9|0|0|123|1\n";
            var mixedSnap = QueuePersistence.Decode(mixed);
            TestRun.Check(mixedSnap != null && mixedSnap.Requests.Count == 3 &&
                          mixedSnap.ItemSuperChatIds.Count == 3 && mixedSnap.ItemLocalTestFlags.Count == 3 &&
                          mixedSnap.ItemSuperChatIds[0] == 0 && !mixedSnap.ItemLocalTestFlags[0] &&
                          mixedSnap.ItemSuperChatIds[1] == 0 && mixedSnap.ItemLocalTestFlags[1] &&
                          mixedSnap.ItemSuperChatIds[2] == 123 && mixedSnap.ItemLocalTestFlags[2],
                "队列兼容：同一文件混合旧 7 段/新 9 段及非法 scId 均正确解析不误删整行");
        }
    }
}
