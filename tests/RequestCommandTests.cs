using System;

namespace MusicToppin.Tests
{
    /// <summary>T-113 自定义点歌口令与触发词别名测试矩阵（PRD 4.5）。</summary>
    internal static class RequestCommandTests
    {
        private static bool TryParse(RequestCommandConfig cfg, string text, out SongRequest req)
        {
            return SongRequestParser.TryParse(text, "观众", 101, cfg, out req);
        }

        public static void Run()
        {
            TestRun.Section("T-113 自定义点歌口令与别名");

            RequestCommandConfig cfg;
            string err;
            SongRequest req;

            // 1) 默认空配置
            cfg = RequestCommandConfig.Default;
            TestRun.Check(TryParse(cfg, "点歌 起风了", out req) && req.Source == SongSource.Auto && req.Query == "起风了", "默认：点歌 起风了");
            TestRun.Check(TryParse(cfg, "點歌 起风了", out req) && req.Query == "起风了", "默认：點歌 起风了");
            TestRun.Check(TryParse(cfg, "点歌：起风了", out req) && req.Query == "起风了", "默认：点歌：起风了");
            TestRun.Check(TryParse(cfg, "点歌qq 起风了", out req) && req.Source == SongSource.QQ && req.Query == "起风了", "默认：点歌qq 起风了");
            TestRun.Check(TryParse(cfg, "qq 起风了", out req) && req.Source == SongSource.QQ && req.Query == "起风了", "默认：qq 起风了");
            TestRun.Check(!TryParse(cfg, "点歌姬 你好", out req), "默认：点歌姬不误判");
            TestRun.Check(!TryParse(cfg, "点歌", out req), "默认：空点歌不触发");
            TestRun.Check(!TryParse(cfg, "local 晴天", out req), "默认：裸 local 不触发");

            // 2) 额外别名（含单字别名「点」）
            TestRun.Check(RequestCommandConfig.Validate("", new[] { "点", "DJ", "我要听" }, out cfg, out err), "配置别名：点/DJ/我要听");
            TestRun.Check(TryParse(cfg, "点歌 晴天", out req) && req.Source == SongSource.Auto && req.Query == "晴天", "保留默认 点歌");
            TestRun.Check(TryParse(cfg, "点 晴天", out req) && req.Source == SongSource.Auto && req.Query == "晴天", "单字别名 + 空格");
            TestRun.Check(TryParse(cfg, "点：晴天", out req) && req.Source == SongSource.Auto && req.Query == "晴天", "单字别名 + 中文冒号");
            TestRun.Check(TryParse(cfg, "DJ 晴天", out req) && req.Source == SongSource.Auto && req.Query == "晴天", "别名 DJ 晴天");
            TestRun.Check(TryParse(cfg, "我要听 夜曲", out req) && req.Source == SongSource.Auto && req.Query == "夜曲", "别名 我要听 夜曲");

            // 3) 下游子解析复用
            TestRun.Check(TryParse(cfg, "DJ qq 晴天", out req) && req.Source == SongSource.QQ && req.Query == "晴天", "DJ qq 晴天");
            TestRun.Check(TryParse(cfg, "DJ local 晴天", out req) && req.Source == SongSource.Local && req.Query == "晴天", "DJ local 晴天");
            TestRun.Check(TryParse(cfg, "DJ id:1330348068", out req) && req.IsId && req.Query == "1330348068", "DJ id:1330348068");
            TestRun.Check(TryParse(cfg, "DJ BV1xx411c7mD", out req) && req.IsVideo && req.Source == SongSource.Bilibili, "DJ BV1xx411c7mD");
            TestRun.Check(TryParse(cfg, "DJqq 晴天", out req) && req.Source == SongSource.QQ && req.Query == "晴天", "DJqq 紧贴合法平台头");
            TestRun.Check(TryParse(cfg, "DJBV1xx411c7mD", out req) && req.IsVideo && req.Source == SongSource.Bilibili, "DJBV 紧贴 BV 号");

            // 4) 闲聊防误触红线
            var negatives = new[] { "点关注", "点的炸鸡", "点了个赞", "点歌姬 你好", "DJ小姐姐", "DJ", "DJ ", "点", "我要听歌 晴天" };
            foreach (var bad in negatives)
            {
                TestRun.Check(!TryParse(cfg, bad, out req), "防误触：" + bad);
            }

            // 5) 自定义主触发词替换内置「点歌」
            TestRun.Check(RequestCommandConfig.Validate("听歌", new string[0], out cfg, out err), "主触发词替换：听歌");
            TestRun.Check(TryParse(cfg, "听歌 晴天", out req) && req.Source == SongSource.Auto && req.Query == "晴天", "自定义主触发词生效");
            TestRun.Check(TryParse(cfg, "听歌，夜曲", out req) && req.Query == "夜曲", "自定义主触发词 + 中文逗号");
            TestRun.Check(!TryParse(cfg, "点歌 晴天", out req), "替换后原「点歌」不再生效");
            TestRun.Check(!TryParse(cfg, "點歌 晴天", out req), "替换后原「點歌」不再生效");

            // 手动把「点歌」加回别名
            TestRun.Check(RequestCommandConfig.Validate("听歌", new[] { "点歌" }, out cfg, out err), "主触发词听歌 + 手动加回别名点歌");
            TestRun.Check(TryParse(cfg, "点歌 晴天", out req) && req.Query == "晴天", "加回后「点歌」重新生效");

            // 6) 校验拒绝非法配置
            TestRun.Check(!RequestCommandConfig.Validate("点:歌", new string[0], out cfg, out err), "拒绝含冒号的主触发词");
            TestRun.Check(!RequestCommandConfig.Validate("点 歌", new string[0], out cfg, out err), "拒绝含空格的主触发词");
            TestRun.Check(!RequestCommandConfig.Validate("", new[] { "qq" }, out cfg, out err), "拒绝保留前缀 qq");
            TestRun.Check(!RequestCommandConfig.Validate("", new[] { "LOCAL" }, out cfg, out err), "拒绝保留前缀 LOCAL");
            TestRun.Check(!RequestCommandConfig.Validate("", new[] { "切歌" }, out cfg, out err), "拒绝冲突词 切歌");
            TestRun.Check(!RequestCommandConfig.Validate("", new[] { "撤回" }, out cfg, out err), "拒绝冲突词 撤回");
            TestRun.Check(!RequestCommandConfig.Validate("一二三四五六七八九十甲乙丙", new string[0], out cfg, out err), "拒绝超 12 字主触发词");
            TestRun.Check(!RequestCommandConfig.Validate("", new[] { "a1", "a2", "a3", "a4", "a5", "a6" }, out cfg, out err), "拒绝超过 5 个别名");

            // 7) 切歌/撤回指令不受口令配置影响
            var prevCmd = SongRequestParser.ActiveCommands;
            try
            {
                RequestCommandConfig.Validate("听歌", new[] { "DJ" }, out cfg, out err);
                SongRequestParser.ActiveCommands = cfg;
                TestRun.Check(!SongRequestParser.TryParse("切歌", "u", 1, out req), "切歌不被点歌口令截胡");
                TestRun.Check(!SongRequestParser.TryParse("切歌 3", "u", 1, out req), "切歌 3 不被点歌口令截胡");
                TestRun.Check(!SongRequestParser.TryParse("撤回 2", "u", 1, out req), "撤回 2 不被点歌口令截胡");
            }
            finally
            {
                SongRequestParser.ActiveCommands = prevCmd;
            }

            // 8) 持久化往返与损坏容错
            RequestCommandConfig.Validate("听歌", new[] { "DJ", "点" }, out cfg, out err);
            var restored = RequestCommandConfig.FromPersisted(cfg.PrimaryTrigger, cfg.SerializeAliases());
            TestRun.Check(restored.PrimaryTrigger == "听歌" && restored.Aliases.Count == 2 && restored.Aliases[0] == "DJ",
                "持久化序列化与反序列化往返");

            var recovered = RequestCommandConfig.FromPersisted("bad:trigger", "qq|ok词|bad词:x|切歌|a2|a3|a4|a5|a6");
            TestRun.Check(recovered.PrimaryTrigger == "" && recovered.Aliases.Count == 5 && recovered.Aliases[0] == "ok词",
                "损坏持久化回退默认主触发词并过滤非法/超上限别名");
        }
    }
}
