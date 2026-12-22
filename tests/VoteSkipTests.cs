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

            // 模拟「仅房管」下按默认阈值 5 票累计：前 4 票不到阈值，第 5 个不同用户才到阈值（注意 VoteSkipThreshold 默认 5 在 Settings.cs）
            const int defaultVoteThreshold = 5;
            var vote = new VoteSkipTracker();
            int cnt;
            var beforeReached = true;
            for (var uid = 1; uid <= defaultVoteThreshold - 1; uid++)
            {
                vote.TryAdd("u:" + uid, out cnt);
                if (cnt != uid || cnt >= defaultVoteThreshold) beforeReached = false;
            }
            vote.TryAdd("u:1", out cnt); // 重复观众不重复加票
            var dupStillFour = cnt == defaultVoteThreshold - 1;
            var fifthAdded = vote.TryAdd("u:" + defaultVoteThreshold, out cnt);
            TestRun.Check(beforeReached && dupStillFour && fifthAdded && cnt == defaultVoteThreshold,
                "投票周期模拟：默认 5 票阈值前 4 票不通过、重复票不加、第 5 人达阈值");
            vote.Reset(); // 生产满票切歌前由 TryVoteSkip 显式 Reset，这里直接验证 Reset 语义
            TestRun.Check(vote.Count == 0 && vote.TryAdd("u:1", out cnt) && cnt == 1,
                "投票周期模拟：Reset 清零后同一观众可重新投第 1 票");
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
                          !DanmakuPermissions.IsPlainSkipCommand("点歌 切歌") &&
                          !DanmakuPermissions.IsPlainSkipCommand(""),
                "关键字：标点/切歌吧/换歌/下一首/跳过/点歌切歌/带编号都不算单独「切歌」");
            TestRun.Check(DanmakuPermissions.TryParseSkipToPosition("切歌 3", out pos) && pos == 3 &&
                          DanmakuPermissions.TryParseSkipToPosition("切歌3", out pos) && pos == 3 &&
                          DanmakuPermissions.TryParseSkipToPosition("切歌3首", out pos) && pos == 3 &&
                          DanmakuPermissions.TryParseSkipToPosition("切歌第 3 首", out pos) && pos == 3,
                "关键字：「切歌 3」「切歌3」「切歌3首」「切歌第 3 首」解析出编号 3");
            TestRun.Check(!DanmakuPermissions.TryParseSkipToPosition("切歌", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("换歌 3", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("下一首 3", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("跳过 2", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("切歌 0", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("切歌 0 首", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("切歌第3", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("切歌 9999", out pos) &&
                          !DanmakuPermissions.TryParseSkipToPosition("切歌 3 遍", out pos),
                "关键字：非「切歌」开头带号、0 号、缺首字的「切歌第3」、4 位号与多余后缀均不识别为切歌 N");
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

            // 补充矩阵边界：无播放 NeedPlayback、关闭在任意起播/播放参数下 Disabled、非法策略失败关闭、提示文案非空
            TestRun.Check(DanmakuPermissions.EvaluateSkip(all, false, false, false, 0, 222, false) == SkipActionKind.NeedPlayback &&
                          DanmakuPermissions.EvaluateSkip(req, false, false, true, 111, 111, false) == SkipActionKind.NeedPlayback &&
                          DanmakuPermissions.EvaluateSkip(admin, true, false, true, 111, 333, false) == SkipActionKind.NeedPlayback &&
                          DanmakuPermissions.EvaluateSkip(admin, false, false, true, 111, 111, false) == SkipActionKind.NeedPlayback,
                "矩阵补全：有直切权限但当前无应用内播放统一返回 NeedPlayback");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(off, true, false, false, 0, 0, false) == SkipActionKind.Disabled &&
                          DanmakuPermissions.EvaluateSkip(off, false, false, false, 111, 111, false) == SkipActionKind.Disabled &&
                          DanmakuPermissions.EvaluateSkip(req, false, false, false, 0, 222, false) == SkipActionKind.Deny,
                "矩阵补全：关闭在任意参数下 Disabled；仅点歌人非点歌人无播放时仍 Deny 而非 NeedPlayback/Vote");
            TestRun.Check(DanmakuPermissions.EvaluateSkip(-1, true, false, true, 111, 111, true) == SkipActionKind.Deny &&
                          DanmakuPermissions.EvaluateSkip(4, false, false, true, 111, 222, true) == SkipActionKind.Deny &&
                          !DanmakuPermissions.IsVoteSkipActive(-1) && !DanmakuPermissions.IsVoteSkipActive(4) &&
                          DanmakuPermissions.SkipDeniedMessage(req).Length > 0 &&
                          DanmakuPermissions.SkipDeniedMessage(off).Length > 0 &&
                          DanmakuPermissions.SkipDeniedMessage(admin).Length > 0 &&
                          DanmakuPermissions.SkipDeniedMessage(all).Length > 0,
                "矩阵补全：非法 policy 失败关闭（Deny/投票关），所有模式拒绝文案非空");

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

            // 直接调用生产 ExecuteSkipToRemove 在真实 RequestQueue 上做端到端串联（取 owner→权限→RemoveAt 全在同一方法内；解析由上方关键字测试覆盖）
            Func<RequestQueue> makeQueue = () =>
            {
                var queue = new RequestQueue { UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero, MaxSize = 20 };
                for (var i = 1; i <= 5; i++)
                {
                    SongRequest r;
                    SongRequestParser.TryParse("点歌 歌" + i, i % 2 == 1 ? "甲" : "乙", i % 2 == 1 ? 11 : 22, out r);
                    queue.Enqueue(r);
                }
                queue.TakeNext(); // 歌1/甲 成为 Current；待播变为 [歌2(乙,22), 歌3(甲,11), 歌4(乙,22), 歌5(甲,11)]
                return queue;
            };
            SkipToRemoveKind k;
            QueueItem rm;

            // 非本人（uid=22）想删第 2 首（属于 uid=11）→ 拒绝且队列/Current 不变
            var q1 = makeQueue();
            rm = DanmakuPermissions.ExecuteSkipToRemove(q1, 2, req, false, false, 22, out k);
            TestRun.Check(rm == null && k == SkipToRemoveKind.DenyPermission && q1.Count == 4 && q1.Current != null &&
                          q1.Current.DisplayName == "歌1" && q1.Items[1].DisplayName == "歌3",
                "ExecuteSkipToRemove：非本人删别人歌返回 null 且队列与 Current 完全不变");

            // 本人（uid=11）删第 2 首（歌3 是自己的）→ 删对项，Current 不变，后续前移
            var q2 = makeQueue();
            rm = DanmakuPermissions.ExecuteSkipToRemove(q2, 2, req, false, false, 11, out k);
            TestRun.Check(rm != null && k == SkipToRemoveKind.Remove && rm.DisplayName == "歌3" &&
                          q2.Current != null && q2.Current.DisplayName == "歌1" && q2.Count == 3 &&
                          q2.Items[0].DisplayName == "歌2" && q2.Items[1].DisplayName == "歌4" && q2.Items[2].DisplayName == "歌5",
                "ExecuteSkipToRemove：本人删自己第 N 首成功，当前播放项不变、后续顺序前移");

            // 「关闭」下房管 / 越界 → 不移除
            var q3 = makeQueue();
            rm = DanmakuPermissions.ExecuteSkipToRemove(q3, 2, off, true, false, 999, out k);
            var disabledNoRemove = rm == null && k == SkipToRemoveKind.Disabled && q3.Count == 4;
            rm = DanmakuPermissions.ExecuteSkipToRemove(q3, 99, req, true, false, 999, out k);
            TestRun.Check(disabledNoRemove && rm == null && k == SkipToRemoveKind.DenyRange && q3.Count == 4,
                "ExecuteSkipToRemove：关闭模式与越界序号均不移除任何项");

            // 房管删别人第 1 首待播（歌2/乙）→ 可删，Current 仍是歌1
            var q4 = makeQueue();
            rm = DanmakuPermissions.ExecuteSkipToRemove(q4, 1, admin, true, false, 999, out k);
            TestRun.Check(rm != null && rm.DisplayName == "歌2" && q4.Current != null && q4.Current.DisplayName == "歌1" &&
                          q4.Count == 3 && q4.Items[0].DisplayName == "歌3",
                "ExecuteSkipToRemove：房管可移任意待播第 N 首且不打断当前播放");
        }
    }
}
