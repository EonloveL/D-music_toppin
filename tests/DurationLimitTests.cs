using System;

namespace MusicToppin.Tests
{
    internal static class DurationLimitTests
    {
        public static void Run()
        {
            Console.WriteLine("== 自定义单曲时长上限 ==");

            TestRun.Check(SongDurationLimit.ClampMinutes(-5) == 0, "clamp: 负数归零");
            TestRun.Check(SongDurationLimit.ClampMinutes(0) == 0, "clamp: 0 保持不限");
            TestRun.Check(SongDurationLimit.ClampMinutes(8) == 8, "clamp: 正常值保留");
            TestRun.Check(SongDurationLimit.ClampMinutes(999) == SongDurationLimit.MaxCustomMinutes, "clamp: 超过 120 截断到 120");

            int m;
            string err;
            TestRun.Check(SongDurationLimit.TryParseMinutes("", out m, out err) && m == 0, "parse: 空串=0");
            TestRun.Check(SongDurationLimit.TryParseMinutes(" 0 ", out m, out err) && m == 0, "parse: 0=不限制");
            TestRun.Check(SongDurationLimit.TryParseMinutes("1", out m, out err) && m == 1, "parse: 1 分钟合法");
            TestRun.Check(SongDurationLimit.TryParseMinutes("120", out m, out err) && m == 120, "parse: 120 分钟合法");
            TestRun.Check(!SongDurationLimit.TryParseMinutes("-1", out m, out err) && err.Length > 0, "parse: 负数拒绝");
            TestRun.Check(!SongDurationLimit.TryParseMinutes("121", out m, out err) && err.Length > 0, "parse: 121 拒绝");
            TestRun.Check(!SongDurationLimit.TryParseMinutes("7.5", out m, out err) && err.Length > 0, "parse: 小数拒绝");
            TestRun.Check(!SongDurationLimit.TryParseMinutes("abc", out m, out err) && err.Length > 0, "parse: 非数字拒绝");

            // ShouldEnforce matrix
            TestRun.Check(!SongDurationLimit.ShouldEnforce(0, false, false, false, true, true), "enforce: 上限 0 永不拦截");
            TestRun.Check(!SongDurationLimit.ShouldEnforce(8, true, false, false, true, true), "enforce: 默认歌单永不拦截");
            TestRun.Check(SongDurationLimit.ShouldEnforce(8, false, false, false, false, false), "enforce: 普通观众默认拦截");
            TestRun.Check(!SongDurationLimit.ShouldEnforce(8, false, true, false, false, false), "enforce: SC 默认豁免");
            TestRun.Check(SongDurationLimit.ShouldEnforce(8, false, true, false, true, false), "enforce: 开启 SC 开关后拦截");
            TestRun.Check(!SongDurationLimit.ShouldEnforce(8, false, false, true, false, false), "enforce: 本地测试默认豁免");
            TestRun.Check(SongDurationLimit.ShouldEnforce(8, false, false, true, false, true), "enforce: 开启本地测试开关后拦截");

            // IsExceeded exact boundaries
            TestRun.Check(!SongDurationLimit.IsExceeded(TimeSpan.Zero, 8), "exceed: 未知时长 0 不拦截");
            TestRun.Check(!SongDurationLimit.IsExceeded(TimeSpan.FromSeconds(-1), 8), "exceed: 负时长不拦截");
            TestRun.Check(!SongDurationLimit.IsExceeded(TimeSpan.FromMinutes(8), 8), "exceed: 恰好 8:00 放行");
            TestRun.Check(SongDurationLimit.IsExceeded(TimeSpan.FromSeconds(481), 8), "exceed: 8:01 拦截");
            TestRun.Check(!SongDurationLimit.IsExceeded(TimeSpan.FromMinutes(60), 0), "exceed: 上限 0 不拦截");

            TestRun.Check(SongDurationLimit.FormatDuration(TimeSpan.FromSeconds(245)) == "4:05", "format: mm:ss");
            TestRun.Check(SongDurationLimit.FormatDuration(TimeSpan.FromSeconds(3665)) == "1:01:05", "format: h:mm:ss");
            var msg = SongDurationLimit.FormatRejectMessage("超长串烧", TimeSpan.FromMinutes(12), 8);
            TestRun.Check(msg.Contains("超长串烧") && msg.Contains("12:00") && msg.Contains("8 分钟"), "format: 拒绝文案准确");
        }
    }
}
