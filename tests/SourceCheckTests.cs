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
                new SqliteRow { Text = new[] { "unrelated", "x", ".example.com", "0" } }
            };

            var key = System.Convert.FromBase64String(
                "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=");
            TestRun.Check(NeteaseClient.AesGcmDecrypt(key, System.Convert.FromBase64String(
                "djEwAAECAwQFBgcICQoLBE2ZUIyg703MDcLOKWcPru88XKsF+WT25/l/iA==")) == "COOKIE-VALUE",
                "Chromium cookie：v10 AES-GCM 解密");
            TestRun.Check(NeteaseClient.AesGcmDecrypt(key, System.Convert.FromBase64String(
                "djExAAECAwQFBgcICQoLBE2ZUIyg703MDcLOKWcPru88XKsF+WT25/l/iA==")) == "COOKIE-VALUE",
                "Chromium cookie：v11 AES-GCM 解密");

            var mapped = SourceCheck.MapQQCookieRow(new SqliteRow
            {
                Text = new[] { "qm_keyst", "", "binary-placeholder", ".qq.com", "0" },
                Blob = System.Convert.FromBase64String(
                    "djEwAAECAwQFBgcICQoLBE2ZUIyg703MDcLOKWcPru88XKsF+WT25/l/iA==")
            }, true, key);
            TestRun.Check(mapped != null && mapped.Text[0] == "qm_keyst" &&
                          mapped.Text[1] == "COOKIE-VALUE" &&
                          mapped.Text[2] == ".qq.com" && mapped.Text[3] == "0",
                          "Chromium cookie：五列映射 + v10 解密");

            var oldSchema = SourceCheck.MapQQCookieRow(new SqliteRow
            {
                Text = new[] { "uin", "o123456" }
            }, false, null);
            TestRun.Check(oldSchema != null && oldSchema.Text[0] == "uin" &&
                          oldSchema.Text[1] == "o123456" &&
                          oldSchema.Text[2] == "" && oldSchema.Text[3] == "",
                          "Chromium cookie：旧库无 host/expires 列");

            var session = QQMusic.BuildClientSession(rows);
            TestRun.Check(session != null && session.Uin == "123456", "QQ 客户端：uin 去 o 前缀");
            TestRun.Check(session != null && session.HasKey, "QQ 客户端：识别 qm_keyst");
            TestRun.Check(session != null && session.Cookie.Contains("qm_keyst=KEY") &&
                          session.Cookie.Contains("pt2gguin=o123456") &&
                          !session.Cookie.Contains("unrelated"), "QQ 客户端：非 QQ 域 cookie 不带");

            var noKey = QQMusic.BuildClientSession(new List<SqliteRow>
            {
                new SqliteRow { Text = new[] { "pt2gguin", "o123456" } }
            });
            TestRun.Check(noKey != null && noKey.Uin == "123456" && !noKey.HasKey, "QQ 客户端：只有 uin 不算可播放");

            var wx = QQMusic.BuildClientSession(new List<SqliteRow>
            {
                new SqliteRow { Text = new[] { "wxuin", "o777888", ".qq.com", "0" } },
                new SqliteRow { Text = new[] { "qm_keyst", "WXKEY", ".qq.com", "0" } }
            });
            TestRun.Check(wx != null && wx.Uin == "777888" && wx.HasKey, "QQ 客户端：微信登录 wxuin");

            var crossHost = QQMusic.BuildClientSession(new List<SqliteRow>
            {
                new SqliteRow { Text = new[] { "uin", "111111", ".example.com", "0" } },
                new SqliteRow { Text = new[] { "qm_keyst", "BAD", ".example.com", "0" } },
                new SqliteRow { Text = new[] { "uin", "222222", ".qq.com", "0" } },
                new SqliteRow { Text = new[] { "qm_keyst", "GOOD", ".qq.com", "0" } }
            });
            TestRun.Check(crossHost != null && crossHost.Uin == "222222" &&
                          crossHost.Cookie.Contains("qm_keyst=GOOD") && !crossHost.Cookie.Contains("BAD"),
                          "QQ 客户端：过滤非 QQ 域");

            var spoofed = QQMusic.BuildClientSession(new List<SqliteRow>
            {
                new SqliteRow { Text = new[] { "uin", "555555", "evilqq.com", "0" } },
                new SqliteRow { Text = new[] { "qm_keyst", "SPOOF", "qq.com.evil.com", "0" } }
            });
            TestRun.Check(spoofed != null && spoofed.Uin == "" && !spoofed.HasKey,
                          "QQ 客户端：拒绝伪装域名");

            var expired = QQMusic.BuildClientSession(new List<SqliteRow>
            {
                new SqliteRow { Text = new[] { "uin", "333333", ".qq.com", "1" } },
                new SqliteRow { Text = new[] { "qm_keyst", "OLD", ".qq.com", "1" } }
            }, nowUnixSeconds: 1700000000);
            TestRun.Check(expired != null && expired.Uin == "" && !expired.HasKey, "QQ 客户端：过期 cookie 丢弃");

            var preferred = QQMusic.BuildClientSession(new List<SqliteRow>
            {
                new SqliteRow { Text = new[] { "uin", "111111", ".qq.com", "0" } },
                new SqliteRow { Text = new[] { "p_uin", "o222222", ".qq.com", "0" } },
                new SqliteRow { Text = new[] { "qm_keyst", "KEY", ".qq.com", "0" } }
            }, preferredUin: "222222");
            TestRun.Check(preferred != null && preferred.Uin == "222222", "QQ 客户端：优先当前账号");

            var allIncluded = QQMusic.BuildClientSession(new List<SqliteRow>
            {
                new SqliteRow { Text = new[] { "uin", "444444", ".qq.com", "0" } },
                new SqliteRow { Text = new[] { "ptcz", "TICKET", ".qq.com", "0" } },
                new SqliteRow { Text = new[] { "RK", "RKVAL", ".qq.com", "0" } },
                new SqliteRow { Text = new[] { "pgv_pvid", "TRACK", ".qq.com", "0" } }
            });
            TestRun.Check(allIncluded != null && allIncluded.HasKey &&
                          allIncluded.Cookie.Contains("ptcz=TICKET") &&
                          allIncluded.Cookie.Contains("RK=RKVAL") &&
                          allIncluded.Cookie.Contains("pgv_pvid=TRACK"),
                          "QQ 客户端：QQ 域 cookie 全带上（ptcz/RK 也算可播放 token）");

            var noRefresh = QQMusic.BuildClientSession(new List<SqliteRow>
            {
                new SqliteRow { Text = new[] { "uin", "444444", ".qq.com", "0" } },
                new SqliteRow { Text = new[] { "qm_keyst", "KEY", ".qq.com", "0" } },
                new SqliteRow { Text = new[] { "psrf_qqrefresh_token", "SECRET", ".qq.com", "0" } },
                new SqliteRow { Text = new[] { "psrf_qqaccess_token", "SECRET2", ".qq.com", "0" } }
            });
            TestRun.Check(noRefresh != null && !noRefresh.Cookie.Contains("SECRET"),
                          "QQ 客户端：不带 refresh/access token");

            var empty = QQMusic.BuildClientSession(new List<SqliteRow>());
            TestRun.Check(empty != null && empty.Uin == "" && !empty.HasKey && empty.Cookie == "", "QQ 客户端：空 cookie 库");

            var oldCookie = QQMusic.Cookie;
            var oldUin = QQMusic.Uin;
            var oldClient = QQMusic.ClientLoggedIn;
            var oldPlayable = QQMusic.ClientPlayable;
            try
            {
                QQMusic.Cookie = "";
                QQMusic.Uin = "";
                QQMusic.ClientLoggedIn = true;
                QQMusic.ClientPlayable = false;
                TestRun.Check(!QQMusic.Available, "路由：客户端已登录但没有取流 key 不优先");
                QQMusic.ClientPlayable = true;
                TestRun.Check(QQMusic.Available, "路由：客户端会话导入成功才优先");
            }
            finally
            {
                QQMusic.Cookie = oldCookie;
                QQMusic.Uin = oldUin;
                QQMusic.ClientLoggedIn = oldClient;
                QQMusic.ClientPlayable = oldPlayable;
            }
        }
    }
}

