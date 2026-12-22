using System;
using System.Text;

namespace MusicToppin.Tests
{
    internal static class ViewerPresenceTests
    {
        private static bool Activity(string json, out long uid, out string name)
        {
            return DanmakuProtocol.TryParseViewerActivity(Json.Parse(json), out uid, out name);
        }

        private static byte[] Concat(params byte[][] parts)
        {
            var list = new List<byte>();
            foreach (var p in parts) if (p != null) list.AddRange(p);
            return list.ToArray();
        }

        private static byte[] Varint(ulong value)
        {
            var list = new List<byte>();
            while (value >= 0x80)
            {
                list.Add((byte)((value & 0x7F) | 0x80));
                value >>= 7;
            }
            list.Add((byte)value);
            return list.ToArray();
        }

        private static byte[] Tag(int field, int wire)
        {
            return Varint((ulong)((field << 3) | wire));
        }

        private static byte[] IntField(int field, ulong value)
        {
            return Concat(Tag(field, 0), Varint(value));
        }

        private static byte[] StrField(int field, string value)
        {
            var bytes = Encoding.UTF8.GetBytes(value ?? "");
            return Concat(Tag(field, 2), Varint((ulong)bytes.Length), bytes);
        }

        private static string GiftV2Base64()
        {
            // SendGiftBroadcast: uid=1=555, uname=2="礼物哥", gift_list=10 { gift_name=2="辣条", num=3=2 }, switch=11=true
            var item = Concat(StrField(2, "辣条"), IntField(3, 2));
            var root = Concat(IntField(1, 555), StrField(2, "礼物哥"), Concat(Tag(10, 2), Varint((ulong)item.Length), item), IntField(11, 1));
            return Convert.ToBase64String(root);
        }

        private static void TrackerTests()
        {
            TestRun.Section("观众在线活跃度估算");
            var now = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
            var tracker = new ViewerPresenceTracker();
            var ttl = TimeSpan.FromMinutes(10);

            TestRun.Check(tracker.IsPresent(123, "A", now, ttl), "未观测到的点歌人保守按在线（不跳过）");
            tracker.Observe(123, "A", now);
            TestRun.Check(tracker.IsPresent(123, "A", now.AddMinutes(5), ttl), "10 分钟内互动仍在在线窗口内");
            TestRun.Check(tracker.IsPresent(123, "A", now.AddMinutes(10), ttl), "恰好等于 TTL 边界仍算在线");
            TestRun.Check(!tracker.IsPresent(123, "A", now.AddMinutes(10).AddSeconds(1), ttl), "超过 TTL 判为不在");

            tracker.Observe(123, "A", now.AddMinutes(12));
            TestRun.Check(tracker.IsPresent(123, "A", now.AddMinutes(13), ttl), "观众回来时刷新时间，重新保持在线");

            tracker.Observe(123, "A", now.AddMinutes(40)); // 未来时间戳（时钟回拨防御）
            TestRun.Check(tracker.IsPresent(123, "A", now.AddMinutes(20), ttl), "观测时间晚于当前时间（时钟回拨）保守按在线");

            tracker.Reset();
            TestRun.Check(tracker.IsPresent(123, "A", now.AddMinutes(30), ttl), "Reset 后回到未观测保守状态");

            // 昵称兜底只在 uid<=0 时生效（字典 OrdinalIgnoreCase，无需额外小写分配）
            var byName = new ViewerPresenceTracker();
            byName.Observe(0, "  Alice ", now);
            TestRun.Check(byName.IsPresent(0, "alice", now.AddMinutes(5), ttl) &&
                          byName.IsPresent(0, "ALICE", now.AddMinutes(5), ttl), "无 UID 时昵称兜底忽略大小写与首尾空白");
            TestRun.Check(!byName.IsPresent(0, "alice", now.AddMinutes(11), ttl), "无 UID 昵称兜底超 TTL 判为不在");
            TestRun.Check(byName.IsPresent(0, "  ", now.AddMinutes(30), ttl), "空白昵称视为未观测保守在线");

            // 严格 UID 优先：同名不同 UID 互不刷新、互不误判
            var strict = new ViewerPresenceTracker();
            strict.Observe(222, "小明", now.AddMinutes(-20)); // 222 离开 20 分钟（TTL 10）
            strict.Observe(333, "小明", now);                  // 另一个「小明」刚发言
            TestRun.Check(!strict.IsPresent(222, "小明", now, ttl), "同名另一个 UID 活跃不会把已离开的点歌人刷成在线");
            TestRun.Check(strict.IsPresent(333, "小明", now, ttl), "同名另一个 UID 自身在线");
            TestRun.Check(strict.IsPresent(444, "小明", now, ttl), "未观测的 uid 不被同名昵称旧记录误判为离开");
            strict.Observe(222, "改名后的小明", now.AddMinutes(-30));
            TestRun.Check(!strict.IsPresent(222, "全新昵称", now, ttl) && strict.IsPresent(222, "全新昵称", now.AddMinutes(-25), ttl),
                "有 UID 时只按 UID 判定：查询昵称传什么不影响结果，同 UID 改名不影响");
            TestRun.Check(strict.IsPresent(0, "改名后的小明", now, ttl), "有 UID 的观测不写入昵称表，避免污染昵称兜底");

            // 容量上限：超过 10,000 清空后回到「未观测保守在线」
            var cap = new ViewerPresenceTracker();
            for (var i = 1; i <= 10001; i++) cap.Observe(i, "user" + i, now);
            TestRun.Check(cap.IsPresent(1, "user1", now.AddHours(2), ttl), "超过 10,000 容量清空后旧条目回到未观测保守在线");
            var capName = new ViewerPresenceTracker();
            for (var i = 1; i <= 10001; i++) capName.Observe(0, "昵称" + i, now);
            TestRun.Check(capName.IsPresent(0, "昵称1", now.AddHours(2), ttl), "昵称表超过 10,000 容量清空后回到未观测保守在线");

            // 多线程并发冒烟：Observe / IsPresent / Reset 并发不抛异常
            var concurrent = new ViewerPresenceTracker();
            var tasks = new List<Task>();
            for (var t = 0; t < 6; t++)
            {
                var seed = t;
                tasks.Add(Task.Run(() =>
                {
                    for (var i = 0; i < 2000; i++)
                    {
                        concurrent.Observe(seed * 100000 + (i % 50), "n" + (i % 10), now.AddSeconds(i));
                        concurrent.IsPresent(seed * 100000 + (i % 50), "n" + (i % 10), now.AddSeconds(i), ttl);
                        if (i % 997 == 0) concurrent.Reset();
                    }
                }));
            }
            var concurrencyOk = true;
            try { Task.WaitAll(tasks.ToArray(), 15000); }
            catch { concurrencyOk = false; }
            TestRun.Check(concurrencyOk && tasks.TrueForAll(x => x.Status == TaskStatus.RanToCompletion), "观众活跃度表多线程并发读写无异常");
        }

        private static void PolicyTests()
        {
            TestRun.Section("离开跳过策略（AwaySkipPolicy）");
            var now = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
            var tracker = new ViewerPresenceTracker();
            tracker.Observe(1001, "离线哥", now.AddMinutes(-30));

            TestRun.Check(AwaySkipPolicy.ShouldSkip(true, true, 1, 1001, "离线哥", tracker, now, 60) == false,
                "离开跳过：60 分钟窗口内不跳（30 分钟前观测仍在窗口内）");

            TestRun.Check(AwaySkipPolicy.ShouldSkip(true, true, 1, 1001, "离线哥", tracker, now, 20),
                "离开跳过：开关开启 + 已连接 + 开播中 + 超 TTL 才跳过");
            TestRun.Check(!AwaySkipPolicy.ShouldSkip(false, true, 1, 1001, "离线哥", tracker, now, 20),
                "离开跳过：功能开关关闭时不跳");
            TestRun.Check(!AwaySkipPolicy.ShouldSkip(true, false, 1, 1001, "离线哥", tracker, now, 20),
                "离开跳过：弹幕未连接时不跳");
            TestRun.Check(!AwaySkipPolicy.ShouldSkip(true, true, 0, 1001, "离线哥", tracker, now, 20) &&
                          !AwaySkipPolicy.ShouldSkip(true, true, -1, 1001, "离线哥", tracker, now, 20),
                "离开跳过：未开播（LiveStatus != 1）时不跳");
            TestRun.Check(!AwaySkipPolicy.ShouldSkip(true, true, 1, 9999, "从没说过话", tracker, now, 20),
                "离开跳过：未观测到的点歌人保守不跳");

            // 用户指定默认 TTL = 30 分钟：独立 tracker 测 30 分钟窗口、超时跳过、回来互动刷新不跳
            var tracker30 = new ViewerPresenceTracker();
            tracker30.Observe(1002, "观众30", now.AddMinutes(-31));
            TestRun.Check(AwaySkipPolicy.ShouldSkip(true, true, 1, 1002, "观众30", tracker30, now, 30),
                "离开跳过：默认 TTL=30 时，31 分钟无互动的观众判为离开跳过");
            tracker30.Observe(1002, "观众30", now.AddMinutes(-29).AddSeconds(-59));
            TestRun.Check(!AwaySkipPolicy.ShouldSkip(true, true, 1, 1002, "观众30", tracker30, now, 30),
                "离开跳过：TTL=30 时 29 分 59 秒未互动仍在窗口内不跳");
            tracker30.Observe(1002, "观众30", now.AddSeconds(-10));
            TestRun.Check(!AwaySkipPolicy.ShouldSkip(true, true, 1, 1002, "观众30", tracker30, now, 30),
                "离开跳过：TTL=30 时点歌人中途回来发弹幕刷新时间后不跳");

            // 临时离开但起播前回来互动 -> 刷新观测后不跳过
            tracker.Observe(1001, "离线哥", now.AddSeconds(-10));
            TestRun.Check(!AwaySkipPolicy.ShouldSkip(true, true, 1, 1001, "离线哥", tracker, now, 20),
                "离开跳过：起播前点歌人重新互动（回来）则不跳过");

            // TTL 夹取 3..120
            tracker.Reset();
            tracker.Observe(2002, "B", now.AddMinutes(-2));
            TestRun.Check(!AwaySkipPolicy.ShouldSkip(true, true, 1, 2002, "B", tracker, now, 1),
                "离开跳过：TTL 下限夹取到 3 分钟（2 分钟前在 TTL=1 时不被跳）");
            TestRun.Check(AwaySkipPolicy.ShouldSkip(true, true, 1, 2002, "B", tracker, now.AddMinutes(2), 1),
                "离开跳过：TTL 下限 3 分钟，2 分钟前观测在 now+2 分钟（age=4 分钟）会被跳");
            tracker.Observe(2002, "B", now.AddMinutes(-100));
            TestRun.Check(!AwaySkipPolicy.ShouldSkip(true, true, 1, 2002, "B", tracker, now, 999) &&
                          AwaySkipPolicy.ShouldSkip(true, true, 1, 2002, "B", tracker, now, 90),
                "离开跳过：TTL 上限夹取到 120 分钟（传 999 时按 120 算、100 分钟前仍在线；传 90 时按 90 算判离开）");
        }

        private static void ProtocolTests()
        {
            TestRun.Section("观众活跃协议解析（明文 + V2 protobuf）");
            long uid;
            string name;

            TestRun.Check(Activity("{\"cmd\":\"DANMU_MSG\",\"info\":[{},[],[456,\"弹幕哥\",0,\"title\"]]}", out uid, out name) &&
                          uid == 456 && name == "弹幕哥", "活跃度解析：DANMU_MSG info[2][0]/[1]");
            TestRun.Check(Activity("{\"cmd\":\"DANMU_MSG:4:0:1:2:3:4\",\"info\":[{},[],[457,\"后缀哥\",1]]}", out uid, out name) &&
                          uid == 457 && name == "后缀哥", "活跃度解析：DANMU_MSG 带协议后缀 cmd");
            TestRun.Check(!Activity("{\"cmd\":\"DANMU_MSG\",\"info\":[1,2]}", out uid, out name) &&
                          !Activity("{\"cmd\":\"DANMU_MSG\",\"info\":[1,2,\"not-array\"]}", out uid, out name) &&
                          !Activity("{\"cmd\":\"DANMU_MSG\",\"info\":[1,2,[null]]}", out uid, out name) &&
                          !Activity("{\"cmd\":\"DANMU_MSG\",\"info\":[1,2,[null,null]]}", out uid, out name),
                "活跃度解析：DANMU_MSG 畸形 info 安全返回 false 不抛异常");

            for (var mt = 1; mt <= 6; mt++)
            {
                TestRun.Check(Activity("{\"cmd\":\"INTERACT_WORD\",\"data\":{\"uid\":460,\"uname\":\"互动\",\"msg_type\":" + mt + "}}", out uid, out name) &&
                              uid == 460, "活跃度解析：明文 INTERACT_WORD msg_type=" + mt);
            }
            TestRun.Check(!Activity("{\"cmd\":\"INTERACT_WORD\",\"data\":{\"uid\":460,\"uname\":\"x\",\"msg_type\":99}}", out uid, out name) &&
                          !Activity("{\"cmd\":\"INTERACT_WORD\",\"data\":{\"uid\":460,\"uname\":\"x\",\"msg_type\":0}}", out uid, out name) &&
                          !Activity("{\"cmd\":\"INTERACT_WORD\",\"data\":{\"uid\":460,\"uname\":\"x\"}}", out uid, out name),
                "活跃度解析：未知/0/缺失 msg_type 忽略");
            TestRun.Check(Activity("{\"cmd\":\"INTERACT_WORD\",\"data\":{\"uid\":461,\"username\":\"旧字段\",\"msg_type\":2}}", out uid, out name) &&
                          name == "旧字段", "活跃度解析：uname 缺失回退 username");

            // INTERACT_WORD_V2：来自公开协议文档实测 base64（uid=439367700, uname=StarSea246, msg_type=1 进场）
            const string v2B64 = "CJTwwNEBEgpTdGFyU2VhMjQ2IgIDASgBMNWgITispaTDBkDUubHe/jJKLAiv8CkQEhoG55Sf5oCBIKS6ngYopLqeBjCkup4GOKS6ngZAAWDVoCFo9JQRYgB4gZ/v1tmc1qcYmgEAsgHPAQiU8MDRARJYCgpTdGFyU2VhMjQ2EkpodHRwczovL2kwLmhkc2xiLmNvbS9iZnMvZmFjZS8xMDliNzg3YzVmMTEzYzRhM2M3NDE1YmI5YmY2YjgyYmMzM2JjNGUyLmpwZxpnCgbnlJ/mgIEQEhikup4GIKS6ngYopLqeBjCkup4GOP/hAUgBUK/wKWD0lBF6CSNEQzZCNkI5OYIBCSNEQzZCNkI5OYoBCSNEQzZCNkI5OZIBCSNGRkZGRkZGRpoBCSM4MTAwMUY5OSICCAkyALoBAA==";
            TestRun.Check(Activity("{\"cmd\":\"INTERACT_WORD_V2\",\"data\":{\"dmscore\":3,\"pb\":\"" + v2B64 + "\"}}", out uid, out name) &&
                          uid == 439367700 && name == "StarSea246", "活跃度解析：INTERACT_WORD_V2 真实 pb 解出 uid/uname/msg_type=1");
            TestRun.Check(Activity("{\"cmd\":\"INTERACT_WORD_V2\",\"data\":{\"dmscore\":3,\"data\":{\"pb\":\"" + v2B64 + "\"}}}", out uid, out name) &&
                          uid == 439367700, "活跃度解析：兼容 data.data.pb 嵌套位置");
            var followPb = Convert.ToBase64String(Concat(IntField(1, 8888), StrField(2, "关注君"), IntField(5, 2)));
            TestRun.Check(Activity("{\"cmd\":\"INTERACT_WORD_V2\",\"data\":{\"pb\":\"" + followPb + "\"}}", out uid, out name) &&
                          uid == 8888 && name == "关注君", "活跃度解析：INTERACT_WORD_V2 合成关注 msg_type=2");
            var unknownMtPb = Convert.ToBase64String(Concat(IntField(1, 8888), StrField(2, "关注君"), IntField(5, 99)));
            TestRun.Check(!Activity("{\"cmd\":\"INTERACT_WORD_V2\",\"data\":{\"pb\":\"" + unknownMtPb + "\"}}", out uid, out name),
                "活跃度解析：INTERACT_WORD_V2 未知 msg_type 忽略");
            TestRun.Check(!Activity("{\"cmd\":\"INTERACT_WORD_V2\",\"data\":{\"pb\":\"!!!bad-base64\"}}", out uid, out name) &&
                          !Activity("{\"cmd\":\"INTERACT_WORD_V2\",\"data\":{}}", out uid, out name) &&
                          !Activity("{\"cmd\":\"INTERACT_WORD_V2\",\"data\":\"str\"}", out uid, out name),
                "活跃度解析：INTERACT_WORD_V2 坏 base64/缺 pb/非对象 data 安全返回 false");

            TestRun.Check(Activity("{\"cmd\":\"SEND_GIFT\",\"data\":{\"uid\":789,\"uname\":\"送礼哥\",\"giftName\":\"辣条\"}}", out uid, out name) && uid == 789,
                "活跃度解析：SEND_GIFT 明文礼物");
            var giftB64 = GiftV2Base64();
            TestRun.Check(Activity("{\"cmd\":\"SEND_GIFT_V2\",\"data\":{\"pb\":\"" + giftB64 + "\"}}", out uid, out name) &&
                          uid == 555 && name == "礼物哥", "活跃度解析：SEND_GIFT_V2 protobuf 解出送礼人 uid/uname");
            var parsedGift = DanmakuProtocol.ParseGift(Json.Parse("{\"cmd\":\"SEND_GIFT_V2\",\"data\":{\"pb\":\"" + giftB64 + "\"}}"));
            TestRun.Check(parsedGift != null && parsedGift.Kind == "gift" && parsedGift.UserName == "礼物哥" &&
                          parsedGift.GiftName == "辣条" && parsedGift.Count == 2,
                "礼物事件兼容：SEND_GIFT_V2 不再产生空昵称/空礼物，正确解析 gift_list 与 num");
            TestRun.Check(DanmakuProtocol.ParseGift(Json.Parse("{\"cmd\":\"SEND_GIFT\",\"data\":{\"uname\":\"A\",\"giftName\":\"B\",\"num\":3}}")) != null &&
                          DanmakuProtocol.ParseGift(Json.Parse("{\"cmd\":\"SEND_GIFT:1:0:2\",\"data\":{\"uname\":\"A\",\"giftName\":\"B\",\"num\":3}}")) != null &&
                          DanmakuProtocol.ParseGift(Json.Parse("{\"cmd\":\"SEND_GIFT_OTHER\",\"data\":{}}")) == null,
                "礼物事件匹配 SEND_GIFT 及协议冒号后缀，不误吞 SEND_GIFT_OTHER / 不误吞 SEND_GIFT_V2 当明文");

            // SEND_GIFT_V2 与网页端一致只处理 switch=true；无 gift_list / 无礼物名不产出兜底空礼物事件（活跃记录仍宽松）
            var giftItemOnly = Concat(StrField(2, "辣条"), IntField(3, 1));
            Func<byte[], string> wrapGiftV2 = pb => "{\"cmd\":\"SEND_GIFT_V2\",\"data\":{\"pb\":\"" + Convert.ToBase64String(pb) + "\"}}";
            var noSwitch = Concat(IntField(1, 556), StrField(2, "甲"), Concat(Tag(10, 2), Varint((ulong)giftItemOnly.Length), giftItemOnly));
            var switchOff = Concat(noSwitch, IntField(11, 0));
            var noGiftList = Concat(IntField(1, 556), StrField(2, "甲"), IntField(11, 1));
            TestRun.Check(DanmakuProtocol.ParseGift(Json.Parse(wrapGiftV2(switchOff))) == null &&
                          DanmakuProtocol.ParseGift(Json.Parse(wrapGiftV2(noSwitch))) == null,
                "SEND_GIFT_V2 礼物过滤：switch=false（或 proto3 默认省略 false）不产生礼物事件");
            TestRun.Check(DanmakuProtocol.ParseGift(Json.Parse(wrapGiftV2(noGiftList))) == null,
                "SEND_GIFT_V2 礼物过滤：switch=true 但缺 gift_list 不产出空名字礼物事件");
            TestRun.Check(Activity(wrapGiftV2(switchOff), out uid, out name) && uid == 556 &&
                          Activity(wrapGiftV2(noGiftList), out uid, out name) && uid == 556,
                "SEND_GIFT_V2 活跃记录：switch=false / 缺 gift_list 时仍能证明送礼人在场（不算误跳）");

            TestRun.Check(Activity("{\"cmd\":\"ENTRY_EFFECT\",\"data\":{\"uid\":777}}", out uid, out name) && uid == 777,
                "活跃度解析：ENTRY_EFFECT 只有 uid 无 uname 也可记录");
            TestRun.Check(Activity("{\"cmd\":\"GUARD_BUY\",\"data\":{\"uid\":888,\"username\":\"舰长哥\",\"guard_level\":3}}", out uid, out name) &&
                          uid == 888 && name == "舰长哥", "活跃度解析：GUARD_BUY 读取 username 字段");
            TestRun.Check(Activity("{\"cmd\":\"SUPER_CHAT_MESSAGE\",\"data\":{\"uid\":999,\"user_info\":{\"uid\":999,\"uname\":\"老板\"}}}", out uid, out name) &&
                          uid == 999 && name == "老板", "活跃度解析：SUPER_CHAT_MESSAGE data.uid + user_info.uname");

            foreach (var badUi in new[] { "null", "[]", "\"text\"", "123" })
            {
                TestRun.Check(Activity("{\"cmd\":\"SUPER_CHAT_MESSAGE\",\"data\":{\"uid\":1001,\"uname\":\"兜底\",\"user_info\":" + badUi + "}}", out uid, out name) &&
                              uid == 1001 && name == "兜底", "活跃度解析：user_info 为 " + badUi + " 非对象时安全回退不抛异常");
            }
            TestRun.Check(Activity("{\"cmd\":\"SUPER_CHAT_MESSAGE\",\"data\":{\"uid\":0,\"user_info\":{\"uid\":1002,\"uname\":\"U2\"}}}", out uid, out name) &&
                          uid == 1002 && name == "U2", "活跃度解析：data.uid=0 时回退 user_info.uid");

            TestRun.Check(!Activity("{\"cmd\":\"SUPER_CHAT_MESSAGE_DELETE\",\"data\":{\"ids\":[789]}}", out uid, out name) &&
                          !Activity("{\"cmd\":\"LIKE_INFO_V3_CLICK\",\"data\":{\"uid\":1,\"uname\":\"x\"}}", out uid, out name) &&
                          DanmakuProtocol.TryParseViewerActivity(null, out uid, out name) == false,
                "活跃度解析：SC 撤回 / 未接入 cmd / null root 不计活跃");

            // ProtobufWire 畸形输入防御
            byte[] bytes;
            long puid; string puname; int pmt;
            TestRun.Check(!ProtobufWire.TryDecodeBase64("!!!not-base64", out bytes) &&
                          !ProtobufWire.TryDecodeBase64(new string('A', 131073), out bytes),
                "ProtobufWire：非法/超长 base64 拒绝");
            TestRun.Check(!ProtobufWire.TryParseInteractWord(new byte[] { 0x08, 0xFF }, out puid, out puname, out pmt) &&
                          !ProtobufWire.TryParseInteractWord(new byte[] { 0x0B }, out puid, out puname, out pmt) &&
                          !ProtobufWire.TryParseInteractWord(new byte[] { 0x00, 0x01 }, out puid, out puname, out pmt) &&
                          !ProtobufWire.TryParseInteractWord(Concat(new byte[] { 0x12, 0x05, 0x41 }), out puid, out puname, out pmt) &&
                          !ProtobufWire.TryParseInteractWord(new byte[] { 0x08, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x02 }, out puid, out puname, out pmt),
                "ProtobufWire：截断 varint / 非法 wire type / field 0 / 长度越界 / varint 溢出全部安全返回 false");

            // 防 32 位截断回绕：field 5 msg_type 值 0x100000001 不能截断成 1 通过校验；超大字段号不能截断回绕成 field 1
            var wrapMt = Concat(IntField(1, 123), StrField(2, "回绕"), new byte[] { 0x28 }, Varint(0x100000001UL));
            var wrapFieldNo = Concat(Varint((0x100000001UL << 3) | 0), Varint(123), StrField(2, "字段号"), IntField(5, 1));
            TestRun.Check(!ProtobufWire.TryParseInteractWord(wrapMt, out puid, out puname, out pmt) &&
                          !ProtobufWire.TryParseInteractWord(wrapFieldNo, out puid, out puname, out pmt),
                "ProtobufWire：拒绝 msg_type varint 与字段号的 32 位截断回绕");

            for (var mt = 1; mt <= 6; mt++)
            {
                var mtPb = Concat(IntField(1, 7777), StrField(2, "V2互动"), IntField(5, (ulong)mt));
                TestRun.Check(Activity("{\"cmd\":\"INTERACT_WORD_V2\",\"data\":{\"pb\":\"" + Convert.ToBase64String(mtPb) + "\"}}", out uid, out name) &&
                              uid == 7777 && name == "V2互动", "INTERACT_WORD_V2 合成 msg_type=" + mt + " 均可识别活跃");
            }

            // ParseDanmaku 对畸形 user 字段不再抛 NRE
            var badDm = DanmakuProtocol.ParseDanmaku(Json.Parse("{\"cmd\":\"DANMU_MSG\",\"info\":[{},\"弹幕内容\",123]}"));
            TestRun.Check(badDm != null && badDm.Uid == 0 && badDm.UserName == "观众0" && !badDm.IsAdmin && badDm.Text == "弹幕内容",
                "ParseDanmaku：info[2] 非数组不抛 NRE，弹幕正文仍正常解析");
            var badDm2 = DanmakuProtocol.ParseDanmaku(Json.Parse("{\"cmd\":\"DANMU_MSG\",\"info\":[{},\"弹幕内容\",[\"notnum\"]]}"));
            TestRun.Check(badDm2 != null && badDm2.Uid == 0 && badDm2.UserName == "观众0", "ParseDanmaku：user[0] 非数字、缺 user[1] 安全处理");
        }

        public static void Run()
        {
            TrackerTests();
            PolicyTests();
            ProtocolTests();
        }
    }
}
