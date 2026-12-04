using System.Collections.Generic;

namespace MusicToppin.Tests
{
    /// <summary>QQ 音乐客户端登录态导入（纯 cookie 行解析）。</summary>
    internal static class SourceCheckTests
    {
        public static void Run()
        {
            TestRun.Section("QQ 客户端登录态");

            var rows = new List<SqliteRow>
            {
                new SqliteRow { Text = new[] { "pt2gguin", "o123456" } },
                new SqliteRow { Text = new[] { "qm_keyst", "KEY" } },
                new SqliteRow { Text = new[] { "psrf_musickey_createtime", "1700000000" } },
                new SqliteRow { Text = new[] { "unrelated", "x" } }
            };

            var session = QQMusic.BuildClientSession(rows);
            TestRun.Check(session != null && session.Uin == "123456", "QQ 客户端：uin 去 o 前缀");
            TestRun.Check(session != null && session.HasKey, "QQ 客户端：识别 qm_keyst");
            TestRun.Check(session != null && session.Cookie.Contains("qm_keyst=KEY") &&
                          session.Cookie.Contains("pt2gguin=o123456") &&
                          !session.Cookie.Contains("unrelated"), "QQ 客户端：只带播放需要的 cookie");

            var noKey = QQMusic.BuildClientSession(new List<SqliteRow>
            {
                new SqliteRow { Text = new[] { "pt2gguin", "o123456" } }
            });
            TestRun.Check(noKey != null && noKey.Uin == "123456" && !noKey.HasKey, "QQ 客户端：只有 uin 不算可播放");

            var empty = QQMusic.BuildClientSession(new List<SqliteRow>());
            TestRun.Check(empty != null && empty.Uin == "" && !empty.HasKey && empty.Cookie == "", "QQ 客户端：空 cookie 库");
        }
    }
}

