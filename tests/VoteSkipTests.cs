using System;

namespace MusicToppin.Tests
{
    /// <summary>投票切歌计数器：去重、换歌/手动重置清零、达到阈值；以及切歌纯决策与 Schema 6 迁移规则。</summary>
    internal static class VoteSkipTests
    {
        public static void Run()
        {
            TestRun.Section("投票切歌");
            SkipPolicyDecisionTests();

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

        private static void SkipPolicyDecisionTests()
        {
            TestRun.Section("切歌决策（EvaluateSkip）与 Schema 6 迁移");
            const int all = DanmakuPermissions.SkipAll;
            const int req = DanmakuPermissions.SkipRequester;
            const int admin = DanmakuPermissions.SkipAdmin;
            const int off = DanmakuPermissions.SkipOff;

            // 默认「仅点歌人」且投票关闭：只有已起播点歌人/房管可切
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, false, false, false, true, 111, 111, 0, true) == SkipActionKind.Direct,
                "决策：点歌人切自己已起播的歌 -> 直接切");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, false, false, false, true, 111, 222, 0, true) == SkipActionKind.Deny,
                "决策：非点歌人默认不能切别人的歌（投票默认关闭不偷跑投票）");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, false, true, false, true, 111, 333, 0, true) == SkipActionKind.Direct,
                "决策：房管非点歌人仍可切全部");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, false, false, false, true, 111, 222, 2, true) == SkipActionKind.Deny,
                "决策：非点歌人发「切歌 2」被拒");

            // 解析中/未起播 / 默认歌单：即使 UID 数值相同也不算当前点歌人
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, false, false, false, false, 111, 111, 0, true) == SkipActionKind.Deny,
                "决策：队列下一首尚未起播（Started=false）时观众发切歌不算点歌人");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, false, false, false, true, 0, 0, 0, true) == SkipActionKind.Deny &&
                          DanmakuPermissions.EvaluateSkip(req, false, false, false, true, 111, 0, 0, true) == SkipActionKind.Deny,
                "决策：ownerUid=0 / 发送者 uid=0 不匹配点歌人身份");

            // 「切歌 N」绝不进入投票
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, true, false, false, true, 111, 222, 0, true) == SkipActionKind.Vote,
                "决策：显式开启投票后非点歌人发「切歌」进入投票");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, true, false, false, true, 111, 222, 3, true) == SkipActionKind.Deny,
                "决策：显式开启投票后非点歌人发「切歌 3」仍直接拒绝、不累计投票");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, true, false, false, true, 111, 222, 0, false) == SkipActionKind.NeedPlayback,
                "决策：无应用内播放时不进入投票/切歌，返回 NeedPlayback 提示");

            // 「仅房管」「关闭」下投票永不生效
            TestRun.Check(DanmakuPermissions.EvaluateSkip(admin, true, false, false, true, 111, 111, 0, true) == SkipActionKind.Deny,
                "决策：仅房管策略下点歌人（即使开了投票）也不能切、不投票");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(admin, true, true, false, true, 111, 333, 0, true) == SkipActionKind.Direct,
                "决策：仅房管策略下房管可切");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(off, true, true, false, true, 111, 111, 0, true) == SkipActionKind.Disabled &&
                          DanmakuPermissions.EvaluateSkip(off, true, false, false, true, 111, 222, 0, true) == SkipActionKind.Disabled,
                "决策：关闭策略下（含房管、投票开启）一律 Disabled");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(off, true, false, true, true, 111, 222, 0, true) == SkipActionKind.Direct &&
                          DanmakuPermissions.EvaluateSkip(off, true, false, true, true, 111, 222, 0, false) == SkipActionKind.NeedPlayback,
                "决策：本地测试消息不受关闭策略限制");

            TestRun.Check(DanmakuPermissions.EvaluateSkip(all, false, false, false, false, 0, 222, 0, true) == SkipActionKind.Direct,
                "决策：所有人策略下普通观众可切");

            // Schema 6 迁移：只收紧 SkipAll(0)，保留显式 SkipAdmin(2)/SkipOff(3)，关闭旧自动投票；>=6 不再重复迁移
            int p = all;
            var vote = true;
            DanmakuPermissions.MigrateSkipPolicyForSchema6(5, ref p, ref vote);
            TestRun.Check(p == req && !vote, "迁移 Schema 6：原「所有人」收紧为「仅点歌人」，旧自动投票关闭");

            p = admin; vote = true;
            DanmakuPermissions.MigrateSkipPolicyForSchema6(5, ref p, ref vote);
            TestRun.Check(p == admin && !vote, "迁移 Schema 6：原显式「仅房管」保留不放宽，旧自动投票关闭");

            p = off; vote = true;
            DanmakuPermissions.MigrateSkipPolicyForSchema6(4, ref p, ref vote);
            TestRun.Check(p == off && !vote, "迁移 Schema 6：原显式「关闭」保留，旧自动投票关闭");

            p = all; vote = true;
            DanmakuPermissions.MigrateSkipPolicyForSchema6(6, ref p, ref vote);
            TestRun.Check(p == all && vote, "迁移 Schema 6：已是 Schema 6 的用户后续手动选择不被覆盖");
        }
    }
}
