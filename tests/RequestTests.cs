using System;

namespace MusicToppin.Tests
{
    /// <summary>点歌解析 + 队列核心（S1）的回归测试。</summary>
    internal static class RequestTests
    {
        private static SongRequest Parse(string text, string user = "观众A", long uid = 1001)
        {
            SongRequest request;
            SongRequestParser.TryParse(text, user, uid, out request);
            return request;
        }

        public static void Run()
        {
            TestRun.Section("解析");

            var request = Parse("点歌 起风了");
            TestRun.Check(request != null && request.Source == SongSource.Auto && request.Query == "起风了" && !request.IsVideo, "默认前缀");

            request = Parse("点歌 wy 起风了");
            TestRun.Check(request != null && request.Source == SongSource.Netease && request.Query == "起风了", "wy 前缀");

            request = Parse("点歌 qq 夜に駆ける");
            TestRun.Check(request != null && request.Source == SongSource.QQ && request.Query == "夜に駆ける", "qq 前缀");

            request = Parse("点歌 am Lemon");
            TestRun.Check(request != null && request.Source == SongSource.AppleMusic && request.Query == "Lemon", "am 前缀");

            request = Parse("點歌 起风了");
            TestRun.Check(request != null && request.Query == "起风了", "繁体點歌");

            TestRun.Check(Parse("点歌姬 你好") == null, "点歌姬不误判");
            TestRun.Check(Parse("点歌姬 你好") == null, "点歌姬不误判");
            TestRun.Check(Parse("点歌   ") == null, "空内容");

            request = Parse("点歌 BV1xx411c7mD");
            TestRun.Check(request != null && request.Source == SongSource.Bilibili && request.IsVideo && request.Query == "BV1xx411c7mD", "BV 号");

            request = Parse("点歌 bilibili BV1xx411c7mD");
            TestRun.Check(request != null && request.IsVideo && request.Query == "BV1xx411c7mD", "前缀 + BV");

            request = Parse("点歌 id:123456");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.Netease && request.Query == "123456", "id 点歌");

            request = Parse("点歌 qq id:999");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "999", "qq 数字 songid 点歌");

            request = Parse("点歌 qq id:0039MnYb0qxYhV");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "0039MnYb0qxYhV", "点歌 qq id:songmid");

            request = Parse("qq id:0039MnYb0qxYhV");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "0039MnYb0qxYhV", "qq id:songmid 直接开头");

            request = Parse("点歌 qq id:102065756");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "102065756", "点歌 qq id:长数字songid");

            request = Parse("qq id:102065756");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "102065756", "qq id:长数字songid 直接开头");

            request = Parse("点歌 mid:0039MnYb0qxYhV");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "0039MnYb0qxYhV", "点歌 mid:songmid");

            request = Parse("qq mid:0039MnYb0qxYhV");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "0039MnYb0qxYhV", "qq mid:songmid");

            request = Parse("点歌 songmid:0039MnYb0qxYhV");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "0039MnYb0qxYhV", "点歌 songmid:songmid");

            request = Parse("点歌 id:0039MnYb0qxYhV");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "0039MnYb0qxYhV", "点歌 id:songmid 自动识别为 QQ");

            // 省略 id: 的平台简写
            request = Parse("wy 186016");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.Netease && request.Query == "186016", "wy 纯长数字简写为网易云 ID");

            request = Parse("qq 0039MnYb0qxYhV");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "0039MnYb0qxYhV", "qq 标准 songmid 简写");

            request = Parse("qq 102065756");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "102065756", "qq 纯长数字简写为 QQ songid");

            // 防止短数字歌名或纯英文词误判为 ID
            request = Parse("wy 520");
            TestRun.Check(request != null && !request.IsId && request.Source == SongSource.Netease, "wy 520 保留为关键词搜索");
            request = Parse("qq 1984");
            TestRun.Check(request != null && !request.IsId && request.Source == SongSource.QQ, "qq 1984 保留为关键词搜索");
            request = Parse("点歌 186016");
            TestRun.Check(request != null && !request.IsId && request.Source == SongSource.Auto, "无平台前缀的纯数字不误判为 ID");
            request = Parse("qq HelloWorld");
            TestRun.Check(request != null && !request.IsId && request.Source == SongSource.QQ, "qq 纯英文歌名不误判为 songmid");

            // 非法 ID 明确拒绝
            TestRun.Check(Parse("点歌 qq id:abc") == null, "非法 qq id:abc 拒绝");
            TestRun.Check(Parse("点歌 wy id:abc") == null, "非法 wy id:abc 拒绝");
            TestRun.Check(Parse("点歌 id:0") == null, "非法 id:0 拒绝");
            TestRun.Check(Parse("点歌 wy mid:0039MnYb0qxYhV") == null, "网易前缀不接受 mid:");

            // 网易云 / QQ 音乐完整歌曲链接（含超长分享参数）
            request = Parse("点歌 https://music.163.com/#/song?id=186016");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.Netease && request.Query == "186016", "网易云桌面端歌曲链接");

            var longShareUrl = "点歌 https://y.music.163.com/m/song?id=1330348068&userid=1234567890&dlt=0846&app_version=9.0.10&utm_source=copy&extra=abcdefghijklmnopqrstuvwxyz0123456789";
            request = Parse(longShareUrl);
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.Netease && request.Query == "1330348068", "网易云超长移动端分享链接");

            request = Parse("点歌 https://y.qq.com/n/ryqq/songDetail/0039MnYb0qxYhV");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "0039MnYb0qxYhV", "QQ 音乐 songDetail mid 链接");

            request = Parse("点歌 https://y.qq.com/n/ryqq/songDetail/102065756");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "102065756", "QQ 音乐 songDetail 数字 songid 链接");

            request = Parse("点歌 https://i.y.qq.com/v8/playsong.html?songmid=0039MnYb0qxYhV&ADTAG=myqq");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "0039MnYb0qxYhV", "QQ 音乐移动端 songmid 参数链接");

            request = Parse("点歌 https://y.qq.com/n/yqq/song/102065756_num.html");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.QQ && request.Query == "102065756", "QQ 音乐旧版 _num.html 链接");

            request = Parse("点歌 https://b23.tv/abcd");
            TestRun.Check(request != null && request.IsVideo && request.Source == SongSource.Bilibili, "b23 短链");

            request = Parse("qq I don't care Ed Sheeran");
            TestRun.Check(request != null && request.Source == SongSource.QQ && request.Query == "I don't care Ed Sheeran", "平台前缀直接开头（qq 歌名）");

            request = Parse("wy 起风了");
            TestRun.Check(request != null && request.Source == SongSource.Netease && request.Query == "起风了", "平台前缀直接开头（wy 歌名）");

            request = Parse("bv BV1xx411c7mD");
            TestRun.Check(request != null && request.IsVideo && request.Source == SongSource.Bilibili, "平台前缀直接开头（bv）");

            request = Parse("点歌：起风了");
            TestRun.Check(request != null && request.Query == "起风了", "点歌后带冒号");

            request = Parse("点歌qq 起风了");
            TestRun.Check(request != null && request.Source == SongSource.QQ && request.Query == "起风了", "点歌紧跟平台前缀");

            TestRun.Check(Parse("qq") == null, "只有平台前缀不解析");

            request = Parse("点歌BV1xx411c7mD");
            TestRun.Check(request != null && request.IsVideo && request.Source == SongSource.Bilibili, "点歌紧跟 BV 号（少空格）");

            request = Parse("点歌 b23.tv/abcd");
            TestRun.Check(request != null && request.IsVideo && request.Query == "b23.tv/abcd", "b23 短链（无 scheme）");

            request = Parse("点歌 https://www.bilibili.com/video/BV1xx411c7mD?p=1");
            TestRun.Check(request != null && request.IsVideo && request.Query == "BV1xx411c7mD", "完整 B 站视频链接");

            TestRun.Check(Parse("am I right?") == null, "am 闲聊不误判");
            request = Parse("点歌 am Lemon");
            TestRun.Check(request != null && request.Source == SongSource.AppleMusic, "点歌 am 前缀保留");

            TestRun.Section("队列");

            var queue = new RequestQueue { MaxSize = 3, UserCooldown = TimeSpan.FromSeconds(30), SongCooldown = TimeSpan.FromMinutes(5) };

            var first = queue.Enqueue(Parse("点歌 起风了", "观众A", 2001));
            TestRun.Check(first.Accepted && first.Position == 1, "第一首入队");

            var duplicate = queue.Enqueue(Parse("点歌 起风了", "观众B", 2002));
            TestRun.Check(!duplicate.Accepted && duplicate.Reason == QueueRejectReason.SongCooldown, "同曲冷却拦截");

            var userCooldown = queue.Enqueue(Parse("点歌 群青", "观众A", 2001));
            TestRun.Check(!userCooldown.Accepted && userCooldown.Reason == QueueRejectReason.UserCooldown, "用户冷却拦截");

            var second = queue.Enqueue(Parse("点歌 群青", "观众B", 2002));
            TestRun.Check(second.Accepted && second.Position == 2, "第二首入队");

            var third = queue.Enqueue(Parse("点歌 Lemon", "观众C", 2003));
            TestRun.Check(third.Accepted && third.Position == 3, "第三首入队");

            var full = queue.Enqueue(Parse("点歌 群青2", "观众D", 2004));
            TestRun.Check(!full.Accepted && full.Reason == QueueRejectReason.Full, "队列上限");

            var current = queue.TakeNext();
            TestRun.Check(current != null && current.Request.Query == "起风了", "FIFO 出队");
            TestRun.Check(queue.Current == current && queue.Count == 2, "当前项与剩余数");

            TestRun.Check(queue.Promote(queue.Items[1].Id), "顶歌");
            TestRun.Check(queue.Items[0].Request.Query == "Lemon", "顶歌后排第一");

            var overflow = new RequestQueue { MaxSize = 2, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero };
            overflow.Enqueue(Parse("点歌 甲", "A", 7001));
            overflow.Enqueue(Parse("点歌 乙", "B", 7002));
            var overflowRejected = overflow.Enqueue(Parse("点歌 丙", "C", 7003));
            TestRun.Check(!overflowRejected.Accepted && overflowRejected.Reason == QueueRejectReason.Full, "队列满：普通点歌拒绝");
            var paidOverflow = overflow.Enqueue(Parse("点歌 丁", "D", 7004), ignoreLimits: true, allowOverflow: true);
            TestRun.Check(paidOverflow.Accepted, "队列满：付费点歌允许少量溢出");
            TestRun.Check(overflow.Promote(paidOverflow.Item.Id, pinned: true), "付费置顶");
            TestRun.Check(overflow.Items[0] == paidOverflow.Item && paidOverflow.Item.Pinned, "置顶到第一且带 📌 标记");

            var moveQueue = new RequestQueue { MaxSize = 3 };
            moveQueue.Enqueue(Parse("点歌 起风了", "观众A", 3001));
            moveQueue.Enqueue(Parse("点歌 群青", "观众B", 3002));
            moveQueue.Enqueue(Parse("点歌 Lemon", "观众C", 3003));
            TestRun.Check(moveQueue.Move(1, 0), "队列第二首上移一位");

            // 跨平台相同数字 ID 不应误判为重复点歌
            var crossPlatQ = new RequestQueue { MaxSize = 5, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.FromMinutes(5) };
            var wyIdRes = crossPlatQ.Enqueue(Parse("wy id:102065756", "观众A", 4001));
            var qqIdRes = crossPlatQ.Enqueue(Parse("qq id:102065756", "观众B", 4002));
            TestRun.Check(wyIdRes.Accepted && qqIdRes.Accepted, "跨平台同数值 ID（wy id:102065756 与 qq id:102065756）互不去重碰撞");
            TestRun.Check(moveQueue.Items[0].Request.Query == "群青", "上移后排第一");
            TestRun.Check(moveQueue.Items[1].Request.Query == "起风了", "上移后排第二");
            TestRun.Check(moveQueue.Move(0, 0), "原地移动视为成功");
            TestRun.Check(!moveQueue.Move(-1, 0) && !moveQueue.Move(0, 3), "越界不移动");

            TestRun.Check(queue.RemoveByRequester("观众B"), "撤回自己的点歌");

            queue.ClearCurrent();
            TestRun.Check(queue.Current == null, "清空当前项");

            // 每人上限（包含正在播放）
            var limitQ = new RequestQueue { MaxSize = 30, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero, MaxPerRequester = 3 };
            TestRun.Check(limitQ.Enqueue(Parse("点歌 歌1", "老板", 501)).Accepted &&
                          limitQ.Enqueue(Parse("点歌 歌2", "老板", 501)).Accepted &&
                          limitQ.Enqueue(Parse("点歌 歌3", "老板", 501)).Accepted, "每人上限：前 3 首可入队");
            var limit4 = limitQ.Enqueue(Parse("点歌 歌4", "老板", 501));
            TestRun.Check(!limit4.Accepted && limit4.Reason == QueueRejectReason.RequesterLimit, "每人上限：第 4 首被拒绝并给出上限原因");
            limitQ.TakeNext();
            TestRun.Check(limitQ.Current != null && limitQ.Items.Count == 2, "每人上限测试：一首进入正在播放");
            TestRun.Check(!limitQ.Enqueue(Parse("点歌 歌5", "老板", 501)).Accepted, "每人上限：正在播放也计入每人数量");
            TestRun.Check(limitQ.Enqueue(Parse("点歌 别人", "路人", 502)).Accepted, "每人上限：其他观众不受该用户配额影响");
            limitQ.ClearCurrent();
            TestRun.Check(limitQ.Enqueue(Parse("点歌 歌5", "老板", 501)).Accepted, "每人上限：当前播放结束后释放一个配额");
            TestRun.Check(limitQ.Enqueue(Parse("点歌 恢复", "老板", 501), ignoreLimits: true, ignoreRequesterLimit: true).Accepted,
                "每人上限：版本升级恢复队列可豁免上限");
            limitQ.MaxPerRequester = 0;
            TestRun.Check(limitQ.Enqueue(Parse("点歌 不限", "老板", 501)).Accepted, "每人上限：设为 0 时不限制");

            // 豁免分离：ignoreLimits=true 只跳过冷却/去重，不豁免每人上限（除非显式 ignoreRequesterLimit）
            var sepQ = new RequestQueue { MaxSize = 30, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero, MaxPerRequester = 2 };
            TestRun.Check(sepQ.Enqueue(Parse("点歌 一", "观众", 601)).Accepted &&
                          sepQ.Enqueue(Parse("点歌 二", "观众", 601)).Accepted, "豁免分离：上限内两首入队");
            var onlyIgnoreCooldown = sepQ.Enqueue(Parse("点歌 三", "观众", 601), ignoreLimits: true, allowOverflow: true);
            TestRun.Check(!onlyIgnoreCooldown.Accepted && onlyIgnoreCooldown.Reason == QueueRejectReason.RequesterLimit,
                "豁免分离：ignoreLimits=true 但未传 ignoreRequesterLimit 仍受每人上限约束");
            TestRun.Check(sepQ.Enqueue(Parse("点歌 三", "观众", 601), ignoreLimits: true, allowOverflow: true, ignoreRequesterLimit: true).Accepted,
                "豁免分离：显式 ignoreRequesterLimit=true（如付费 SC/恢复队列）豁免每人上限");

            // 身份匹配：无 uid 昵称 trim + 忽略大小写合并；同 uid 改名合并；不同 uid 同名分开
            var idQ = new RequestQueue { MaxSize = 30, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero, MaxPerRequester = 2 };
            TestRun.Check(idQ.Enqueue(Parse("点歌 甲1", "  Alice ", 0)).Accepted &&
                          idQ.Enqueue(Parse("点歌 甲2", "alice", 0)).Accepted &&
                          !idQ.Enqueue(Parse("点歌 甲3", "ALICE", 0)).Accepted,
                "每人上限身份：uid=0 时昵称 trim+忽略大小写合并计数");
            TestRun.Check(idQ.Enqueue(Parse("点歌 甲4", "Alice", 777)).Accepted &&
                          idQ.Enqueue(Parse("点歌 甲5", "Alice改昵称", 777)).Accepted &&
                          !idQ.Enqueue(Parse("点歌 甲6", "Alice再改名", 777)).Accepted,
                "每人上限身份：有 uid 时按 uid 合并，改名不影响、不受同名 uid=0 记录影响");

            // RemoveAt 释放配额（1 起序号：RemoveAt(2) 移除 _items[1] 的甲2 后，n:alice 只剩甲1 一首，可再点一首）
            TestRun.Check(idQ.RemoveAt(2) != null &&
                          idQ.Enqueue(Parse("点歌 甲7", "ALICE", 0)).Accepted,
                "每人上限：移除待播项后释放配额");

            // RemoveByRequesterUid 释放配额
            var relQ = new RequestQueue { MaxSize = 30, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero, MaxPerRequester = 2 };
            relQ.Enqueue(Parse("点歌 A1", "某人", 888));
            relQ.Enqueue(Parse("点歌 A2", "某人", 888));
            relQ.Enqueue(Parse("点歌 B1", "别人", 889));
            TestRun.Check(relQ.RemoveByRequesterUid(888) != null &&
                          relQ.Enqueue(Parse("点歌 A3", "某人", 888)).Accepted,
                "每人上限：按 uid 撤回待播后释放配额");

            // RestoreCurrent 计入配额
            var restoreQ = new RequestQueue { MaxSize = 30, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero, MaxPerRequester = 1 };
            var one = restoreQ.Enqueue(Parse("点歌 唯一", "独秀", 999)).Item;
            restoreQ.TakeNext();
            restoreQ.ClearCurrent();
            TestRun.Check(restoreQ.RestoreCurrent(one) && restoreQ.Count == 0 &&
                          !restoreQ.Enqueue(Parse("点歌 第二首", "独秀", 999)).Accepted,
                "每人上限：RestoreCurrent 恢复的 Current 同样计入配额");

            // 升级恢复队列模拟：同一观众 5 首全部恢复（豁免上限不被截断），恢复后新点歌仍受上限约束
            var restoreAll = new RequestQueue { MaxSize = 20, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero, MaxPerRequester = 3 };
            for (var i = 1; i <= 5; i++)
            {
                TestRun.Check(restoreAll.Enqueue(Parse("点歌 旧" + i, "老观众", 606), ignoreLimits: true, ignoreRequesterLimit: true).Accepted,
                    "升级恢复：第 " + i + " 首旧队列项豁免上限恢复");
            }
            restoreAll.TakeNext();
            TestRun.Check(restoreAll.Count == 4 && !restoreAll.Enqueue(Parse("点歌 新", "老观众", 606)).Accepted,
                "升级恢复：5 首全部保留不截断，恢复后该观众新增点歌仍受每人 3 首限制");

            var loose = new RequestQueue { MaxSize = 5, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero };
            TestRun.Check(loose.Enqueue(Parse("点歌 起风了", "观众A", 4001)).Accepted, "冷却为 0 时可重复点");
            TestRun.Check(loose.Enqueue(Parse("点歌 起风了", "观众A", 4001)).Accepted, "冷却为 0 时同用户可连点");

            // 本地「测试点歌」跳过冷却/去重，但仍然入队
            var testQueue = new RequestQueue { MaxSize = 5, UserCooldown = TimeSpan.FromSeconds(30), SongCooldown = TimeSpan.FromMinutes(5) };
            TestRun.Check(testQueue.Enqueue(Parse("点歌 起风了", "本地测试", 9001)).Accepted, "测试点歌：首次入队");
            TestRun.Check(!testQueue.Enqueue(Parse("点歌 起风了", "本地测试", 9001)).Accepted, "测试点歌：正常冷却仍生效");
            TestRun.Check(testQueue.Enqueue(Parse("点歌 起风了", "本地测试", 9001), ignoreLimits: true).Accepted,
                "测试点歌：ignoreLimits 可跳过冷却/去重");

            // 冷却按 uid：同名不同 uid 不互相影响，同 uid 改昵称也绕不过
            var uidQueue = new RequestQueue { MaxSize = 5, UserCooldown = TimeSpan.FromSeconds(30), SongCooldown = TimeSpan.Zero };
            TestRun.Check(uidQueue.Enqueue(Parse("点歌 起风了", "同名", 5001)).Accepted, "uid 冷却：第一首");
            TestRun.Check(!uidQueue.Enqueue(Parse("点歌 群青", "同名", 5001)).Accepted, "同 uid 改昵称仍被冷却");
            TestRun.Check(uidQueue.Enqueue(Parse("点歌 Lemon", "同名", 5002)).Accepted, "同名不同 uid 不互相冷却");

            // 弹幕撤回：按序号 / 撤回自己的 / 按歌名
            var removeQueue = new RequestQueue { MaxSize = 5, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero };
            var r1 = Parse("点歌 起风了", "甲");
            var r2 = Parse("点歌 群青", "乙");
            var r3 = Parse("点歌 Lemon", "丙");
            r1.RequesterUid = 2001;
            r2.RequesterUid = 2002;
            r3.RequesterUid = 2003;
            removeQueue.Enqueue(r1);
            removeQueue.Enqueue(r2);
            removeQueue.Enqueue(r3);

            var removed = removeQueue.RemoveAt(2);
            TestRun.Check(removed != null && removed.Request.Query == "群青" && removeQueue.Count == 2, "按序号撤回待播歌曲");

            removed = removeQueue.RemoveByRequesterUid(2003);
            TestRun.Check(removed != null && removed.Request.Query == "Lemon" && removeQueue.Count == 1, "撤回自己的待播歌曲");

            TestRun.Check(removeQueue.RemoveAt(99) == null, "序号越界不删");

            var keywordQueue = new RequestQueue { MaxSize = 5, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero };
            keywordQueue.Enqueue(Parse("点歌 起风了", "甲"));
            keywordQueue.Enqueue(Parse("点歌 群青", "乙"));
            int matches;
            removed = keywordQueue.RemoveByKeyword("起风", out matches);
            TestRun.Check(removed != null && matches == 1 && keywordQueue.Count == 1, "按歌名撤回待播歌曲");

            removed = keywordQueue.RemoveByKeyword("群青", out matches);
            TestRun.Check(removed != null && keywordQueue.Count == 0, "按歌名撤回最后一首");

            // OpenCode 返修回归：URL 边界、多链接顺序、嵌套链接、非法歌曲 URL、前缀一致性、ID 规范化与 songmid 大小写
            var qqFirst = Parse("点歌 https://y.qq.com/n/ryqq/songDetail/0039MnYb0qxYhV https://music.163.com/song?id=186016");
            TestRun.Check(qqFirst != null && qqFirst.IsId && qqFirst.Source == SongSource.QQ && qqFirst.Query == "0039MnYb0qxYhV",
                "URL 提取: 多链接按文本最先出现的 QQ 链接提取而非固定优先网易");

            string extSourceId;
            SongSource extSrc;
            TestRun.Check(!SongRequestParser.TryExtractPlatformSongUrl("https://example.com/?next=https://music.163.com/song?id=186016", out extSrc, out extSourceId),
                "URL 提取: 非音乐域查询参数里嵌套的网易链接不被二次锚定提取");

            var evilDomainReq = Parse("点歌 https://music.163.com.evil.com/song?id=186016");
            TestRun.Check(Parse("点歌 https://music.163.com/song?id=111&id=222") == null &&
                          Parse("点歌 https://music.163.com/song?id=123abc") == null &&
                          Parse("点歌 https://music.163.com/song?id=0") == null &&
                          Parse("点歌 https://music.163.com/song?id=000") == null &&
                          (evilDomainReq == null || !evilDomainReq.IsId),
                "URL 提取: 冲突 id/非数字 id/id=0 拒绝不回落搜 URL，伪装域名不当网易 ID");

            request = Parse("点歌 https://music.163.com/song/186016");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.Netease && request.Query == "186016",
                "URL 提取: /song/<数字id> 路径形式正确识别");

            request = Parse("点歌 https://music.163.com/song?id=123%31%36");
            TestRun.Check(request != null && request.IsId && request.Query == "12316",
                "URL 提取: 百分号编码的数字 id 解码后全量校验");

            TestRun.Check(Parse("点歌 local https://music.163.com/song?id=186016") == null &&
                          Parse("点歌 local id:12345") == null &&
                          Parse("点歌 am id:12345") == null &&
                          Parse("点歌 wy https://y.qq.com/n/ryqq/songDetail/0039MnYb0qxYhV") == null &&
                          Parse("点歌 qq https://music.163.com/song?id=186016") == null,
                "前缀一致性: local/am/bv 不被 URL 或 id: 绕过，显式平台与链接平台冲突拒绝（对齐 mid:）");

            request = Parse("点歌 wy https://music.163.com/song?id=186016");
            TestRun.Check(request != null && request.IsId && request.Source == SongSource.Netease && request.Query == "186016",
                "前缀一致性: wy 前缀 + 网易链接一致时正常按 ID 点歌");

            request = Parse("点歌 id:1234567890123456789");
            TestRun.Check(request != null && request.IsId && request.Query == "1234567890123456789",
                "数字 ID 范围: 19 位合法 long 正数不再被 18 位长度上限误拒");

            request = Parse("点歌 https://music.163.com/song?id=000000000000000000000000000001");
            TestRun.Check(request != null && request.IsId && request.Query == "1",
                "数字 ID 归一: 超长前导零正数 URL 正确规范化为数值");

            TestRun.Check(Parse("点歌 id:9223372036854775808") == null &&
                          Parse("点歌 id:99999999999999999999999999") == null &&
                          Parse("点歌 wy 00001") != null && !Parse("点歌 wy 00001").IsId,
                "数字 ID 边界: 超 long.MaxValue 溢出拒绝且 00001 不冒充 >=5 位裸 songid");

            // RA-L1：QQ songmid 大小写敏感，去重键与队列冷却/严格防重按原文比较
            var midA = Parse("点歌 qq id:0039MnYb0qxYhV", "甲", 9101);
            var midB = Parse("点歌 qq id:0039mnyb0qxyhv", "乙", 9102);
            TestRun.Check(midA != null && midB != null && midA.DedupeKey != midB.DedupeKey,
                "去重键: 仅大小写不同的 QQ songmid DedupeKey 不相同");

            var caseQ = new RequestQueue { MaxSize = 10, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.FromMinutes(5), StrictDedupe = true };
            TestRun.Check(caseQ.Enqueue(midA).Accepted && caseQ.Enqueue(midB).Accepted,
                "队列去重: 大小写不同的 QQ songmid 在冷却与严格防重下均不误判重复");

            var sameMidQ = new RequestQueue { MaxSize = 10, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.FromMinutes(5), StrictDedupe = true };
            TestRun.Check(sameMidQ.Enqueue(Parse("点歌 qq id:0039MnYb0qxYhV", "甲", 9201)).Accepted &&
                          !sameMidQ.Enqueue(Parse("点歌 qq id:0039MnYb0qxYhV", "乙", 9202)).Accepted,
                "队列去重: 完全相同的 QQ songmid 仍正常防重复拦截");

            // 长畸形输入线性性能防御（>1 万字符非闭合/重复参数应在毫秒级完成，不卡 1 秒）
            var sbJunk = new System.Text.StringBuilder("点歌 "); for (var j = 0; j < 1500; j++) sbJunk.Append("https://music.163.com/song?a=").Append(j).Append("&"); var longJunk = sbJunk.ToString();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (var k = 0; k < 10; k++) Parse(longJunk);
            sw.Stop();
            TestRun.Check(sw.ElapsedMilliseconds < 2000, "URL 解析性能: 超长重复参数文本线性时间处理不二次回溯");
            TestRun.Check(removed != null && keywordQueue.Count == 0, "按歌名撤回最后一首");
        }
    }
}
