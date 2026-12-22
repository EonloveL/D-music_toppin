using System;

namespace MusicToppin.Tests
{
    /// <summary>投票切歌计数器（去重、换歌/手动重置清零）；以及四档切歌纯决策、「切歌 N」移除权限与 Schema 7 迁移规则。</summary>
    internal static class VoteSkipTests
    {
        public static void Run()
        {
            TestRun.Section("投票切歌");
            SkipPolicyDecisionTests();
            SkipToRemoveDecisionTests();

            var tracker = new VoteSkipTracker();
            int count;

            TestRun.Check(tracker.TryAdd("u:1", out count) && count == 1, "投票：第 1 票");
            TestRun.Check(!tracker.TryAdd("u:1", out count) && count == 1, "投票：同一播放周期内同一观众不重复计数");
            TestRun.Check(tracker.TryAdd("u:2", out count) && count == 2, "投票：不同观众累加");
            TestRun.Check(tracker.TryAdd("u:3", out count) && count == 3, "投票：第 3 票");
            TestRun.Check(tracker.Count == 3, "投票：同一播放周期内保持 3 票");

            TestRun.Check(!tracker.TryAdd("", out count), "投票：空用户被忽略");

            tracker.Reset();
            TestRun.Check(tracker.Count == 0, "投票：换歌/新播放周期重置清零");
            TestRun.Check(tracker.TryAdd("u:1", out count) && count == 1, "投票：新播放周期可重新投");
            TestRun.Check(tracker.TryAdd("n:观众", out count) && count == 2, "投票：无 uid 用昵称去重");

            // 模拟「仅房管」下 5 名非点歌人分别单独发「切歌」：第 5 个不同用户才凑满 5 票
            var vote = new VoteSkipTracker();
            int cnt;
            var reached = false;
            for (var uid = 1; uid <= 5; uid++)
            {
                if (!reached && vote.TryAdd("u:" + uid, out cnt) && cnt >= 5) reached = true;
            }
            vote.TryAdd("u:1", out cnt); // 重复观众再加不影响（且达到阈值后已清零重开）
            TestRun.Check(reached, "投票周期模拟：5 个不同用户单独发「切歌」在第 5 票达到阈值");
        }

        private static void SkipPolicyDecisionTests()
        {
            TestRun.Section("切歌关键字解析与决策（EvaluateSkip 四档矩阵）与 Schema 7 迁移");
            int pos;
            TestRun.Check(DanmakuPermissions.IsPlainSkipCommand("切歌") && DanmakuPermissions.IsPlainSkipCommand(" 切歌 "),
                "关键字：严格只认「切歌」二字（允许首尾空白）");
            TestRun.Check(!DanmakuPermissions.IsPlainSkipCommand("切歌！") &&
                          !DanmakuPermissions.IsPlainSkipCommand("切歌。") &&
                          !DanmakuPermissions.IsPlainSkipCommand("切歌吧") &&
                          !DanmakuPermissions.IsPlainSkipCommand("换歌") &&
                          !DanmakuPermissions.IsPlainSkipCommand("下一首") &&
                          !DanmakuPermissions.IsPlainSkipCommand("跳过") &&
                          !DanmakuPermissions.IsPlainSkipCommand("切歌 3") &&
                          !DanmakuPermissions.IsPlainSkipCommand(""),
                "关键字：标点/切歌吧/换歌/下一首/跳过/带编号都不算单独「切歌」");
            TestRun.Check(DanmakuPermissions.TryParseSkipToPosition("切歌 3", out pos) && pos == 3 &&
                          DanmakuPermissions.TryParseSkipToPosition("切歌3", out pos) && pos == 3 &&
                          DanmakuPermissions.TryParseSkipToPosition("切歌第 3 首", out pos) && pos == 3,
                "关键字：「切歌 3」「切歌3」「切歌第 3 首」解析出编号 3");
            TestRun.Check(!DanmakuPermissions.TryParseSkipToPosition("切歌", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("换歌 3", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("下一首 3", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("跳过 2", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("切歌 0", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("切歌 0 首", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("切歌 3 遍", out pos),
                "关键字：非「切歌」开头带号、0 号、多余后缀均不被识别为切歌 N");
            const int all = DanmakuPermissions.SkipAll;
            const int req = DanmakuPermissions.SkipRequester;
            const int admin = DanmakuPermissions.SkipAdmin;
            const int off = DanmakuPermissions.SkipOff;

            // 仅点歌人（默认）：房管可切全部；非房管点歌人直切自己的歌；非点歌人不切也不计票（投票关）
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, false, false, true, 111, 111, true) == SkipActionKind.Direct,
                "仅点歌人：点歌人切自己已起播的歌 -> 直切");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, false, false, true, 111, 222, true) == SkipActionKind.Deny,
                "仅点歌人：非点歌人发「切歌」被拒绝且不计票（Deny 非 Vote）");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, true, false, true, 111, 333, true) == SkipActionKind.Direct,
                "仅点歌人：房管直切别人的歌");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, false, false, false, 0, 222, true) == SkipActionKind.Deny,
                "仅点歌人：默认歌单（非任何人点）非点歌人发「切歌」也拒绝不计票");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, false, false, false, 111, 111, true) == SkipActionKind.Deny,
                "仅点歌人：队列下一首未起播（Started=false）不算点歌人，不能直切");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(req, false, false, true, 111, 0, true) == SkipActionKind.Deny &&
                          DanmakuPermissions.EvaluateSkip(req, false, false, true, 0, 0, true) == SkipActionKind.Deny,
                "仅点歌人：uid=0 不匹配点歌人");

            // 仅房管（投票开）：房管可切全部、点歌人也能直切自己的歌；其他非点歌人（含默认歌单）发「切歌」计票、满票切
            TestRun.Check(DanmakuPermissions.EvaluateSkip(admin, true, false, true, 111, 333, true) == SkipActionKind.Direct,
                "仅房管：房管直切");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(admin, false, false, true, 111, 111, true) == SkipActionKind.Direct,
                "仅房管：点歌人自己也能直切自己点的歌（不走进投票）");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(admin, false, false, true, 111, 222, true) == SkipActionKind.Vote,
                "仅房管：其他非点歌人非房管发「切歌」进入计票（Vote）");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(admin, false, false, false, 0, 222, true) == SkipActionKind.Vote,
                "仅房管：默认歌单对非房管同样走计票逻辑（Vote）");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(admin, false, false, true, 111, 222, false) == SkipActionKind.NeedPlayback,
                "仅房管：没有应用内播放时投票分支返回 NeedPlayback");

            // 所有人（无切歌鉴权）：非房管非点歌人也能直切，无需投票
            TestRun.Check(DanmakuPermissions.EvaluateSkip(all, false, false, true, 111, 222, true) == SkipActionKind.Direct &&
                          DanmakuPermissions.EvaluateSkip(all, false, false, false, 0, 222, true) == SkipActionKind.Direct,
                "所有人：无切歌鉴权，别人点的歌与默认歌单非房管均直切");

            // 关闭：没人允许切歌（房管也不行）、投票也不开启
            TestRun.Check(DanmakuPermissions.EvaluateSkip(off, true, false, true, 111, 333, true) == SkipActionKind.Disabled &&
                          DanmakuPermissions.EvaluateSkip(off, false, false, true, 111, 111, true) == SkipActionKind.Disabled &&
                          DanmakuPermissions.EvaluateSkip(off, false, false, true, 111, 222, true) == SkipActionKind.Disabled,
                "关闭：房管、点歌人、非点歌人发「切歌」一律 Disabled，不触发投票");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(off, false, true, true, 111, 222, true) == SkipActionKind.Direct &&
                          DanmakuPermissions.EvaluateSkip(off, false, true, true, 111, 222, false) == SkipActionKind.NeedPlayback,
                "关闭：本地测试消息豁免策略限制");

            // Schema 7 迁移：Schema<6 的「所有人(0)」收紧到默认「仅点歌人(1)」；Schema 6 用户保留当前四档选择；>=7 不再改
            int p = all;
            DanmakuPermissions.MigrateSkipPolicyForSchema7(5, ref p);
            TestRun.Check(p == req, "迁移 Schema 7：v1.11.4 的「所有人」升级收紧为默认「仅点歌人」");

            p = admin;
            DanmakuPermissions.MigrateSkipPolicyForSchema7(5, ref p);
            TestRun.Check(p == admin, "迁移 Schema 7：原「仅房管」保留");

            p = off;
            DanmakuPermissions.MigrateSkipPolicyForSchema7(4, ref p);
            TestRun.Check(p == off, "迁移 Schema 7：原「关闭」保留");

            p = all;
            DanmakuPermissions.MigrateSkipPolicyForSchema7(6, ref p);
            TestRun.Check(p == all, "迁移 Schema 7：跑过 v1.11.5（Schema 6）的用户保留其「所有人」选择");

            p = admin;
            DanmakuPermissions.MigrateSkipPolicyForSchema7(7, ref p);
            TestRun.Check(p == admin, "迁移 Schema 7：已是 Schema 7 不重复处理");
        }

        private static void SkipToRemoveDecisionTests()
        {
            TestRun.Section("切歌 N 移除待播权限（EvaluateSkipToRemove）与队列集成");
            const int all = DanmakuPermissions.SkipAll;
            const int req = DanmakuPermissions.SkipRequester;
            const int admin = DanmakuPermissions.SkipAdmin;
            const int off = DanmakuPermissions.SkipOff;

            // 房管可在任意非关闭模式下移除任意编号
            TestRun.Check(DanmakuPermissions.EvaluateSkipToRemove(admin, true, false, 111, 999, 2, 5) == SkipToRemoveKind.Remove &&
                          DanmakuPermissions.EvaluateSkipToRemove(req, true, false, 111, 999, 5, 5) == SkipToRemoveKind.Remove &&
                          DanmakuPermissions.EvaluateSkipToRemove(all, true, false, 0, 999, 1, 5) == SkipToRemoveKind.Remove,
                "切歌 N：房管可移除任意编号 N（含别人的歌）");

            // 点歌用户只能移除自己点的第 N 首（即使在「所有人」切歌模式下，编号移除也限自己点的）
            TestRun.Check(DanmakuPermissions.EvaluateSkipToRemove(req, false, false, 222, 222, 1, 5) == SkipToRemoveKind.Remove &&
                          DanmakuPermissions.EvaluateSkipToRemove(admin, false, false, 222, 222, 3, 5) == SkipToRemoveKind.Remove &&
                          DanmakuPermissions.EvaluateSkipToRemove(all, false, false, 222, 222, 1, 5) == SkipToRemoveKind.Remove,
                "切歌 N：点歌用户可移除自己点的第 N 首（各非关闭模式）");
            TestRun.Check(DanmakuPermissions.EvaluateSkipToRemove(req, false, false, 111, 222, 1, 5) == SkipToRemoveKind.DenyPermission &&
                          DanmakuPermissions.EvaluateSkipToRemove(admin, false, false, 111, 222, 1, 5) == SkipToRemoveKind.DenyPermission &&
                          DanmakuPermissions.EvaluateSkipToRemove(all, false, false, 111, 222, 1, 5) == SkipToRemoveKind.DenyPermission,
                "切歌 N：点歌用户不能指定移除别人点的歌（DenyPermission 非计票）");
            TestRun.Check(DanmakuPermissions.EvaluateSkipToRemove(req, false, false, 0, 0, 1, 5) == SkipToRemoveKind.DenyPermission,
                "切歌 N：uid=0 / targetOwnerUid=0 不允许冒名移除");

            // 越界/空队列与关闭策略
            TestRun.Check(DanmakuPermissions.EvaluateSkipToRemove(req, true, false, 0, 999, 1, 0) == SkipToRemoveKind.DenyRange &&
                          DanmakuPermissions.EvaluateSkipToRemove(req, true, false, 0, 999, 6, 5) == SkipToRemoveKind.DenyRange &&
                          DanmakuPermissions.EvaluateSkipToRemove(req, true, false, 0, 999, 0, 5) == SkipToRemoveKind.DenyRange,
                "切歌 N：空队列 / 序号超范围 / 序号<=0 返回 DenyRange");
            TestRun.Check(DanmakuPermissions.EvaluateSkipToRemove(off, true, false, 222, 999, 1, 5) == SkipToRemoveKind.Disabled &&
                          DanmakuPermissions.EvaluateSkipToRemove(off, false, false, 222, 222, 1, 5) == SkipToRemoveKind.Disabled,
                "切歌 N：「关闭」模式下房管与非房管都 Disabled");
            TestRun.Check(DanmakuPermissions.EvaluateSkipToRemove(off, false, true, 222, 999, 2, 5) == SkipToRemoveKind.Remove,
                "切歌 N：本地测试豁免关闭限制");

            // 真实队列集成：移除待播第 N 首后，当前正在播放的 Current 完全不变、其余待播顺序正确
            var q = new RequestQueue { UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero, MaxSize = 20 };
            for (var i = 1; i <= 5; i++)
            {
                SongRequest r;
                SongRequestParser.TryParse("点歌 歌" + i, i % 2 == 1 ? "甲" : "乙", i % 2 == 1 ? 11 : 22, out r);
                q.Enqueue(r);
            }
            var current = q.TakeNext(); // 歌1/甲 进入当前播放，待播变为 [歌2(乙), 歌3(甲), 歌4(乙), 歌5(甲)]
            var removed = q.RemoveAt(2); // 移除待播第 2 首 = 歌3(甲)
            TestRun.Check(ReferenceEquals(q.Current, current) && removed != null && removed.DisplayName == "歌3" &&
                          q.Count == 3 && q.Items[0].DisplayName == "歌2" && q.Items[1].DisplayName == "歌4" && q.Items[2].DisplayName == "歌5",
                "切歌 N 集成：RemoveAt(N) 移除待播第 N 首，当前播放项不受影响、后续顺序前移");
        }
    }
}
