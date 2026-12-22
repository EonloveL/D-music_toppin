using System;

namespace MusicToppin.Tests
{
    internal static class ViewerPresenceTests
    {
        public static void Run()
        {
            TestRun.Section("观众在线活跃度估算");

            var now = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
            var tracker = new ViewerPresenceTracker();
            var ttl = TimeSpan.FromMinutes(10);

            TestRun.Check(tracker.IsPresent(123, "A", now, ttl), "未观测到的点歌人保守按在线（不跳过）");
            tracker.Observe(123, "A", now);
            TestRun.Check(tracker.IsPresent(123, "A", now.AddMinutes(5), ttl), "10 分钟内互动仍在在线窗口内");
            TestRun.Check(!tracker.IsPresent(123, "A", now.AddMinutes(11), ttl), "超过 10 分钟无互动判为不在");
            TestRun.Check(tracker.IsPresent(123, "a", now.AddMinutes(5), ttl), "昵称匹配忽略大小写");

            tracker.Observe(123, "A", now.AddMinutes(12));
            TestRun.Check(tracker.IsPresent(123, "A", now.AddMinutes(13), ttl), "观众回来时刷新时间，重新保持在线");

            tracker.Reset();
            TestRun.Check(tracker.IsPresent(123, "A", now.AddMinutes(30), ttl), "Reset 后回到未观测保守状态");

            long uid;
            string name;
            TestRun.Check(DanmakuProtocol.TryParseViewerActivity(Json.Parse(
                "{\"cmd\":\"INTERACT_WORD\",\"data\":{\"uid\":456,\"uname\":\"进场哥\",\"msg_type\":1}}"), out uid, out name) &&
                          uid == 456 && name == "进场哥",
                "活跃度解析：进场 INTERACT_WORD(msg_type=1)");
            TestRun.Check(!DanmakuProtocol.TryParseViewerActivity(Json.Parse(
                "{\"cmd\":\"INTERACT_WORD\",\"data\":{\"uid\":456,\"uname\":\"x\",\"msg_type\":99}}"), out uid, out name),
                "活跃度解析：未知 INTERACT_WORD 类型忽略");
            TestRun.Check(DanmakuProtocol.TryParseViewerActivity(Json.Parse(
                "{\"cmd\":\"SEND_GIFT\",\"data\":{\"uid\":789,\"uname\":\"送礼哥\",\"giftName\":\"辣条\"}}"), out uid, out name) && uid == 789,
                "活跃度解析：礼物事件");
            TestRun.Check(!DanmakuProtocol.TryParseViewerActivity(Json.Parse(
                "{\"cmd\":\"SUPER_CHAT_MESSAGE_DELETE\",\"data\":{\"uids\":[789]}}"), out uid, out name),
                "活跃度解析：SC 撤回不算观众活跃");
        }
    }
}
