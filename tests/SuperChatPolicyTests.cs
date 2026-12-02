using System;

namespace MusicToppin.Tests
{
    /// <summary>付费留言的纯规则：点歌前缀、置顶、金额时长、颜色。</summary>
    internal static class SuperChatPolicyTests
    {
        public static void Run()
        {
            TestRun.Section("付费留言规则");

            SongRequest request;
            bool pin;

            TestRun.Check(SuperChatPolicy.TryParseRequest("点歌 起风了", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "起风了" && !pin, "SC 点歌");
            TestRun.Check(SuperChatPolicy.TryParseRequest("点歌 起风了 置顶", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "起风了" && pin, "SC 置顶");
            TestRun.Check(SuperChatPolicy.TryParseRequest("置顶！点歌 起风了", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "起风了" && pin, "置顶在前 + 标点");
            TestRun.Check(SuperChatPolicy.TryParseRequest("【置顶】点歌 起风了", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "起风了" && pin, "方括号置顶");
            TestRun.Check(SuperChatPolicy.TryParseRequest("（置顶）点歌 起风了", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "起风了" && pin, "全角括号置顶");
            TestRun.Check(SuperChatPolicy.TryParseRequest("(置顶) 点歌 起风了", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "起风了" && pin, "半角括号置顶");
            TestRun.Check(SuperChatPolicy.TryParseRequest("点歌 置顶 起风了", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "起风了" && pin, "置顶在点歌和歌名之间");
            TestRun.Check(SuperChatPolicy.TryParseRequest("点歌 (置顶) 起风了", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "起风了" && pin, "点歌后括号置顶");
            TestRun.Check(SuperChatPolicy.TryParseRequest("点歌 起风了，置顶。谢谢主播", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "起风了" && pin, "置顶在后 + 尾部客套话");
            TestRun.Check(SuperChatPolicy.TryParseRequest("点歌 起风了（置顶）", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "起风了" && pin, "括号置顶");

            TestRun.Check(SuperChatPolicy.TryParseRequest("点歌 起风了。", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "起风了" && !pin, "非置顶尾部标点");
            TestRun.Check(SuperChatPolicy.TryParseRequest("点歌 起风了 谢谢主播", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "起风了" && !pin, "非置顶尾部客套话");
            TestRun.Check(SuperChatPolicy.TryParseRequest("点歌 谢谢你的爱", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "谢谢你的爱" && !pin, "不误删《谢谢你的爱》");
            TestRun.Check(SuperChatPolicy.TryParseRequest("点歌 谢谢", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "谢谢" && !pin, "歌名就叫《谢谢》");
            TestRun.Check(SuperChatPolicy.TryParseRequest("点歌 感谢", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "感谢" && !pin, "歌名就叫《感谢》");
            TestRun.Check(SuperChatPolicy.TryParseRequest("点歌 谢谢老板", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "谢谢老板" && !pin, "歌名就叫《谢谢老板》");
            TestRun.Check(SuperChatPolicy.TryParseRequest("点歌 起风了…", "老板", 42, out request, out pin) &&
                          request != null && request.Query == "起风了" && !pin, "尾部省略号");

            TestRun.Check(!SuperChatPolicy.TryParseRequest("qq 起风了", "老板", 42, out request, out pin), "SC 不允许裸平台前缀");
            TestRun.Check(!SuperChatPolicy.TryParseRequest("谢谢主播", "老板", 42, out request, out pin), "普通 SC 不点歌");
            TestRun.Check(!SuperChatPolicy.TryParseRequest("点歌", "老板", 42, out request, out pin), "只有点歌两字");

            TestRun.Check(SuperChatPolicy.DurationSeconds(30) == 60, "30 元兜底 60 秒");
            TestRun.Check(SuperChatPolicy.DurationSeconds(50) == 120, "50 元兜底 120 秒");
            TestRun.Check(SuperChatPolicy.DurationSeconds(100) == 300, "100 元兜底 300 秒");
            TestRun.Check(SuperChatPolicy.DurationSeconds(500) == 1800, "500 元兜底 1800 秒");
            TestRun.Check(SuperChatPolicy.DurationSeconds(1000) == 3600, "1000 元兜底 3600 秒");
            TestRun.Check(SuperChatPolicy.DurationSeconds(2000) == 7200, "2000 元兜底 7200 秒");

            TestRun.Check(SuperChatPolicy.NormalizeColor("#ffd700") == "#ffd700", "SC 合法颜色");
            TestRun.Check(SuperChatPolicy.NormalizeColor("red") == "#FFD166", "SC 非法颜色回退");
            TestRun.Check(SuperChatPolicy.NormalizeColor("") == "#FFD166", "SC 空颜色回退");
        }
    }
}
