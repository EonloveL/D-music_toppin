using System;
using System.Collections.Generic;

namespace MusicToppin.Tests
{
    /// <summary>「点歌 歌名」自动选平台与 T-121 仅登录 QQ 优先路由矩阵。</summary>
    internal static class ResolverTests
    {
        public static void Run()
        {
            TestRun.Section("自动选平台");

            var none = SongResolvers.AutoOrder(neteaseLoggedIn: false, qqLoggedIn: false);
            TestRun.Check(none.Count == 2 && none[0] == SongSource.Netease && none[1] == SongSource.QQ, "都没登录：网易云优先（游客也能放免费曲）");

            var onlyNetease = SongResolvers.AutoOrder(neteaseLoggedIn: true, qqLoggedIn: false);
            TestRun.Check(onlyNetease[0] == SongSource.Netease, "只登录网易云：走网易云");

            var onlyQQ = SongResolvers.AutoOrder(neteaseLoggedIn: false, qqLoggedIn: true);
            TestRun.Check(onlyQQ[0] == SongSource.QQ, "只登录 QQ：点歌走 QQ");

            var both = SongResolvers.AutoOrder(neteaseLoggedIn: true, qqLoggedIn: true);
            TestRun.Check(both[0] == SongSource.Netease && both[1] == SongSource.QQ, "都登录：网易云优先、QQ 兜底");

            TestRun.Check(onlyQQ[0] != onlyQQ[1], "兜底平台不重复");

            TestRun.Section("T-121 仅登录 QQ 路由矩阵");

            // Auto 的 SourceLabel 不应硬编码谎报「网易云」
            var autoReq = new SongRequest { Source = SongSource.Auto, Query = "晴天" };
            TestRun.Check(autoReq.SourceLabel == "自动", "Auto 未解析前 SourceLabel 为 自动");

            // 备份并还原全部静态状态
            var prevNeCookie = Netease.Cookie;
            var prevNeValid = Netease.LoginValid;
            var prevQqCookie = QQMusic.Cookie;
            var prevQqUin = QQMusic.Uin;
            var prevQqClientLogged = QQMusic.ClientLoggedIn;
            var prevQqClientPlay = QQMusic.ClientPlayable;
            var prevNeRes = SongResolvers.OnlineNeteaseResolver;
            var prevQqRes = SongResolvers.OnlineQQResolver;
            var prevNeSearch = SongResolvers.OnlineNeteaseSearcher;
            var prevQqSearch = SongResolvers.OnlineQQSearcher;
            var prevNeLookup = SongResolvers.NeteaseLookupCandidate;
            var prevQqLookup = SongResolvers.QQLookupCandidate;
            var prevLib = SongResolvers.LocalLibrary;
            var prevUrl = SongResolvers.LocalUrlProvider;
            var prevLocalMode = SongResolvers.LocalMode;
            var prevExpFb = SongResolvers.LocalFallbackExplicitPlatform;

            try
            {
                SongResolvers.LocalMode = 0;
                SongResolvers.LocalFallbackExplicitPlatform = false;
                var localLib = new LocalLibrary();
                localLib.ReplaceAll(new List<LocalTrack>
                {
                    new LocalTrack { Id = "loc1", Path = @"C:\m\晴天.mp3", Title = "晴天", Artist = "周杰伦", Folder = @"C:\m" }
                });
                SongResolvers.LocalLibrary = localLib;
                SongResolvers.LocalUrlProvider = tr => "http://127.0.0.1:4760/local/" + tr.Id;

                var calls = new List<string>();
                var qqSong = new ResolvedSong { Title = "晴天", Artist = "周杰伦", SourceLabel = "QQ音乐", TrackId = "0039MnYb0qxYhV", AudioUrl = "https://qq/1" };
                var neSong = new ResolvedSong { Title = "晴天", Artist = "周杰伦", SourceLabel = "网易云", TrackId = "186016", AudioUrl = "https://ne/1" };
                SongResolvers.OnlineQQResolver = _ => { calls.Add("QQ"); return qqSong; };
                SongResolvers.OnlineNeteaseResolver = _ => { calls.Add("NE"); return neSong; };

                // 1) 仅 QQ 应用内登录：QQ 第一优先且仅调 1 次 QQ，不污染 request.Source/DedupeKey
                Netease.Cookie = "";
                Netease.LoginValid = null;
                QQMusic.Cookie = "qm_keyst=abc";
                QQMusic.Uin = "123456";
                QQMusic.ClientLoggedIn = false;
                QQMusic.ClientPlayable = false;

                var req1 = new SongRequest { Source = SongSource.Auto, Query = "晴天" };
                var keyBefore = req1.DedupeKey;
                calls.Clear();
                var res1 = SongResolvers.Resolve(req1);
                TestRun.Check(res1 != null && res1.SourceLabel == "QQ音乐" && calls.Count == 1 && calls[0] == "QQ",
                    "仅 QQ 应用内登录：Auto 优先走 QQ 且只调一次");
                TestRun.Check(req1.Source == SongSource.Auto && req1.DedupeKey == keyBefore,
                    "Resolve 不原地改写 Auto 请求的 Source 与 DedupeKey");

                // 2) 仅 QQ ClientPlayable 客户端会话可用
                QQMusic.Cookie = "";
                QQMusic.Uin = "";
                QQMusic.ClientLoggedIn = true;
                QQMusic.ClientPlayable = true;
                calls.Clear();
                var res2 = SongResolvers.Resolve(new SongRequest { Source = SongSource.Auto, Query = "晴天" });
                TestRun.Check(res2 != null && res2.SourceLabel == "QQ音乐" && calls.Count == 1 && calls[0] == "QQ",
                    "仅 QQ 客户端可播会话：Auto 优先走 QQ");

                // 3) QQ 仅有客户端进程但无取流 key（ClientPlayable=false, IsLoggedIn=false）：不排第一
                QQMusic.ClientPlayable = false;
                calls.Clear();
                var res3 = SongResolvers.Resolve(new SongRequest { Source = SongSource.Auto, Query = "晴天" });
                TestRun.Check(res3 != null && res3.SourceLabel == "网易云" && calls.Count == 1 && calls[0] == "NE",
                    "QQ 无取流 key 时不优先排 QQ");

                // 4) 动态重路由：之前只登录 QQ 走 QQ，后来补登录网易云后同一请求按新状态走网易优先
                QQMusic.ClientPlayable = true;
                Netease.Cookie = "";
                calls.Clear();
                var reusedReq = new SongRequest { Source = SongSource.Auto, Query = "晴天" };
                var firstPick = SongResolvers.Resolve(reusedReq);
                Netease.Cookie = "MUSIC_U=valid";
                Netease.LoginValid = true;
                calls.Clear();
                var secondPick = SongResolvers.Resolve(reusedReq);
                TestRun.Check(firstPick.SourceLabel == "QQ音乐" && secondPick.SourceLabel == "网易云" && reusedReq.Source == SongSource.Auto,
                    "同一 Auto 对象在补登录网易后按最新登录态动态路由");

                // 5) QQ 失败 → 网易兜底 → 本地兜底；LocalMode=2 不调在线
                Netease.Cookie = "";
                Netease.LoginValid = null;
                SongResolvers.OnlineQQResolver = _ => { calls.Add("QQ"); return null; };
                SongResolvers.OnlineNeteaseResolver = _ => { calls.Add("NE"); return neSong; };
                calls.Clear();
                var fbNe = SongResolvers.Resolve(new SongRequest { Source = SongSource.Auto, Query = "晴天" });
                TestRun.Check(fbNe != null && fbNe.SourceLabel == "网易云" && calls.Count == 2 && calls[0] == "QQ" && calls[1] == "NE",
                    "仅 QQ 可用且 QQ 失败时按 QQ → 网易 顺序兜底");

                SongResolvers.OnlineNeteaseResolver = _ => { calls.Add("NE"); return null; };
                calls.Clear();
                var fbLocal = SongResolvers.Resolve(new SongRequest { Source = SongSource.Auto, Query = "晴天" });
                TestRun.Check(fbLocal != null && fbLocal.SourceLabel == "本地" && calls.Count == 2,
                    "QQ 与网易均失败时 LocalMode=0 兜底本地");

                SongResolvers.LocalMode = 2;
                calls.Clear();
                var localOnly = SongResolvers.Resolve(new SongRequest { Source = SongSource.Auto, Query = "晴天" });
                TestRun.Check(localOnly != null && localOnly.SourceLabel == "本地" && calls.Count == 0,
                    "LocalMode=2 时不调任何在线解析");
                SongResolvers.LocalMode = 0;

                // 6) Auto + IsId=true 绝不进 QQ songmid 分支
                var qqCalledForId = 0;
                var neCalledForId = 0;
                SongResolvers.OnlineQQResolver = _ => { qqCalledForId++; return qqSong; };
                SongResolvers.OnlineNeteaseResolver = _ => { neCalledForId++; return neSong; };
                var idReq = new SongRequest { Source = SongSource.Auto, IsId = true, Query = "1330348068" };
                var idRes = SongResolvers.Resolve(idReq);
                TestRun.Check(idRes != null && qqCalledForId == 0 && neCalledForId == 1,
                    "Auto + IsId 网易数字 ID 绝不调用 QQ 解析器");

                // 6b) Auto + IsId QQ songmid 走 QQ，不走网易
                qqCalledForId = 0; neCalledForId = 0;
                var qqMidReq = new SongRequest { Source = SongSource.Auto, IsId = true, Query = "0039MnYb0qxYhV" };
                var qqMidRes = SongResolvers.Resolve(qqMidReq);
                TestRun.Check(qqMidRes != null && qqCalledForId == 1 && neCalledForId == 0,
                    "Auto + IsId QQ songmid 走 QQ 解析器");

                // 6c) Preview 支持 QQ songmid / 数字 songid 反查详情
                SongResolvers.QQLookupCandidate = token => token == "0039MnYb0qxYhV" || token == "102065756"
                    ? new QQMusic.Candidate { Mid = "0039MnYb0qxYhV", Name = "晴天", Artist = "周杰伦", Duration = TimeSpan.FromSeconds(269) }
                    : null;
                var pvQqMid = SongResolvers.Preview(new SongRequest { Source = SongSource.QQ, IsId = true, Query = "0039MnYb0qxYhV" });
                var pvQqNum = SongResolvers.Preview(new SongRequest { Source = SongSource.QQ, IsId = true, Query = "102065756" });
                TestRun.Check(pvQqMid != null && pvQqMid.SourceLabel == "QQ音乐" && pvQqMid.Title == "晴天" && pvQqMid.TrackId == "0039MnYb0qxYhV" &&
                              pvQqNum != null && pvQqNum.SourceLabel == "QQ音乐" && pvQqNum.Title == "晴天" && pvQqNum.TrackId == "0039MnYb0qxYhV",
                    "Preview 支持 QQ songmid 与数字 songid 反查详情并返回真实 songmid");

                // 6d) Preview 跨平台重排回退：网易只返回错误歌手翻唱，QQ 返回原唱 -> Auto 选中 QQ 原唱
                Netease.Cookie = "MUSIC_U=valid";
                Netease.LoginValid = true;
                SongResolvers.OnlineNeteaseSearcher = _ => new List<Netease.Candidate>
                {
                    new Netease.Candidate { Id = 11, Name = "晴天 (翻唱)", Artist = "小红" }
                };
                SongResolvers.OnlineQQSearcher = _ => new List<QQMusic.Candidate>
                {
                    new QQMusic.Candidate { Mid = "0039MnYb0qxYhV", Name = "晴天", Artist = "周杰伦" }
                };
                var pvFallback = SongResolvers.Preview(new SongRequest { Source = SongSource.Auto, Query = "晴天 - 周杰伦" });
                TestRun.Check(pvFallback != null && pvFallback.SourceLabel == "QQ音乐" && pvFallback.Artist == "周杰伦",
                    "Preview 网易仅返回错误歌手时经重排过滤自动回退 QQ 原唱");
                Netease.Cookie = "";
                Netease.LoginValid = null;

                // 7) 显式 Source=QQ 失败默认不跨网易
                SongResolvers.OnlineQQResolver = _ => null;
                SongResolvers.OnlineNeteaseResolver = _ => neSong;
                var expQq = SongResolvers.Resolve(new SongRequest { Source = SongSource.QQ, Query = "晴天" });
                TestRun.Check(expQq == null, "显式 QQ 失败且 LocalFallbackExplicitPlatform=false 时不跨网易");

                // 8) Preview 在仅 QQ 可用下优先返回 QQ 候选
                SongResolvers.OnlineQQSearcher = _ => new List<QQMusic.Candidate> { new QQMusic.Candidate { Mid = "qq1", Name = "晴天", Artist = "周杰伦" } };
                SongResolvers.OnlineNeteaseSearcher = _ => new List<Netease.Candidate> { new Netease.Candidate { Id = 1, Name = "晴天", Artist = "周杰伦" } };
                var pv = SongResolvers.Preview(new SongRequest { Source = SongSource.Auto, Query = "晴天" });
                TestRun.Check(pv != null && pv.SourceLabel == "QQ音乐" && pv.TrackId == "qq1",
                    "仅 QQ 可用时 Preview 与正式解析一致优先返回 QQ 候选");

                // 9) 黑名单终检：仅限 QQ 规则命中 QQ 优先结果，仅限网易规则不误伤
                var bl = new SongBlacklist();
                bl.AddRule(BlacklistRuleType.ExactId, BlacklistPlatform.QQ, "0039MnYb0qxYhV");
                bl.AddRule(BlacklistRuleType.ExactId, BlacklistPlatform.Netease, "0039MnYb0qxYhV");
                var hitQq = bl.MatchResolved(qqSong.Title, qqSong.Artist, qqSong.SourceLabel, qqSong.TrackId);
                TestRun.Check(hitQq != null && hitQq.Platform == BlacklistPlatform.QQ,
                    "黑名单仅限 QQ 规则命中 QQ 优先结果");
                var blNeOnly = new SongBlacklist();
                blNeOnly.AddRule(BlacklistRuleType.TitleKeyword, BlacklistPlatform.Netease, "晴天");
                TestRun.Check(blNeOnly.MatchResolved(qqSong.Title, qqSong.Artist, qqSong.SourceLabel, qqSong.TrackId) == null,
                    "黑名单仅限网易规则不误伤 QQ 结果");

                // 10) DescribeResolveFailure 文案如实反映 QQ 优先失败
                var msg = SongResolvers.DescribeResolveFailure(
                    new SongRequest { Source = SongSource.Auto, Query = "晴天" },
                    neteaseUsable: false, neteaseLoggedIn: false, neteaseLoginValid: null,
                    qqLoggedIn: false, qqClientLoggedIn: true, qqAvailable: true, localMode: 0);
                TestRun.Check(msg.Contains("QQ") && !msg.Equals("网易云是游客身份，这首没有免费版权", StringComparison.Ordinal),
                    "失败文案在仅 QQ 可用全失败时明确提及 QQ 而非仅报网易游客");

                var detailHint = "网易云仅返回 30 秒试听（当前登录账号可能无黑胶 VIP、VIP 已到期、登录态需刷新，或网络 IP 受地区限制）";
                var idFailMsg = SongResolvers.DescribeResolveFailure(
                    new SongRequest { Source = SongSource.Netease, IsId = true, Query = "544247276" },
                    neteaseUsable: true, neteaseLoggedIn: true, neteaseLoginValid: true,
                    qqLoggedIn: false, qqClientLoggedIn: false, qqAvailable: false, localMode: 0,
                    neteaseFailureHint: detailHint);
                TestRun.Check(idFailMsg == detailHint,
                    "失败文案在网易云已登录且有细化诊断原因时直接透出真实原因");

                var riskHintText = "网易云接口触发风控（-460），请稍后重试或重新同步登录态";
                var qqFailWithNeHint = SongResolvers.DescribeResolveFailure(
                    new SongRequest { Source = SongSource.QQ, Query = "晴天" },
                    neteaseUsable: true, neteaseLoggedIn: true, neteaseLoginValid: true,
                    qqLoggedIn: true, qqClientLoggedIn: false, qqAvailable: true, localMode: 0,
                    neteaseFailureHint: detailHint);
                var biliFailWithNeHint = SongResolvers.DescribeResolveFailure(
                    new SongRequest { Source = SongSource.Bilibili, Query = "BV1xx411c7mD", IsVideo = true },
                    neteaseUsable: false, neteaseLoggedIn: false, neteaseLoginValid: null,
                    qqLoggedIn: false, qqClientLoggedIn: false, qqAvailable: false, localMode: 0,
                    neteaseFailureHint: detailHint);
                var biliLocalMode2 = SongResolvers.DescribeResolveFailure(
                    new SongRequest { Source = SongSource.Bilibili, Query = "BV1xx411c7mD", IsVideo = true },
                    neteaseUsable: false, neteaseLoggedIn: false, neteaseLoginValid: null,
                    qqLoggedIn: false, qqClientLoggedIn: false, qqAvailable: false, localMode: 2,
                    neteaseFailureHint: detailHint);
                var autoQqMidWithNeHint = SongResolvers.DescribeResolveFailure(
                    new SongRequest { Source = SongSource.Auto, IsId = true, Query = "0039MnYb0qxYhV" },
                    neteaseUsable: true, neteaseLoggedIn: true, neteaseLoginValid: true,
                    qqLoggedIn: true, qqClientLoggedIn: false, qqAvailable: true, localMode: 0,
                    neteaseFailureHint: detailHint);
                TestRun.Check(qqFailWithNeHint.IndexOf("网易云", StringComparison.Ordinal) < 0 &&
                              biliFailWithNeHint.IndexOf("网易云", StringComparison.Ordinal) < 0 &&
                              biliLocalMode2.IndexOf("网易云", StringComparison.Ordinal) < 0 &&
                              autoQqMidWithNeHint.IndexOf("网易云", StringComparison.Ordinal) < 0,
                    "失败文案来源隔离: QQ / B站(含 localMode=2) / Auto+IsId QQ songmid 不串网易云 hint");

                var autoRiskExpiredLogin = SongResolvers.DescribeResolveFailure(
                    new SongRequest { Source = SongSource.Auto, Query = "晴天" },
                    neteaseUsable: false, neteaseLoggedIn: true, neteaseLoginValid: false,
                    qqLoggedIn: false, qqClientLoggedIn: false, qqAvailable: false, localMode: 0,
                    neteaseFailureHint: riskHintText);
                var autoRiskGuestQq = SongResolvers.DescribeResolveFailure(
                    new SongRequest { Source = SongSource.Auto, Query = "晴天" },
                    neteaseUsable: false, neteaseLoggedIn: false, neteaseLoginValid: null,
                    qqLoggedIn: true, qqClientLoggedIn: false, qqAvailable: true, localMode: 0,
                    neteaseFailureHint: riskHintText);
                var neGuestTrialHint = Netease.FormatPlayFailureReason(
                    Netease.ParsePlayUrlInfo("{\"code\":200,\"data\":[{\"code\":200,\"url\":\"http://x/t.mp3\",\"fee\":1,\"freeTrialInfo\":{\"start\":0,\"end\":30}}]}"),
                    1, false, false, null);
                var wyGuestTrialMsg = SongResolvers.DescribeResolveFailure(
                    new SongRequest { Source = SongSource.Netease, Query = "晴天" },
                    neteaseUsable: false, neteaseLoggedIn: false, neteaseLoginValid: null,
                    qqLoggedIn: false, qqClientLoggedIn: false, qqAvailable: false, localMode: 0,
                    neteaseFailureHint: neGuestTrialHint);
                TestRun.Check(autoRiskExpiredLogin == riskHintText &&
                              autoRiskGuestQq == riskHintText &&
                              wyGuestTrialMsg == neGuestTrialHint && neGuestTrialHint.Length > 0,
                    "失败文案一致性: Auto 在登录失效/QQ可用时也透出 -460 具体原因，wy 游客透出具体 VIP 试听原因且无双括号");
            }
            finally
            {
                Netease.Cookie = prevNeCookie;
                Netease.LoginValid = prevNeValid;
                QQMusic.Cookie = prevQqCookie;
                QQMusic.Uin = prevQqUin;
                QQMusic.ClientLoggedIn = prevQqClientLogged;
                QQMusic.ClientPlayable = prevQqClientPlay;
                SongResolvers.OnlineNeteaseResolver = prevNeRes;
                SongResolvers.OnlineQQResolver = prevQqRes;
                SongResolvers.OnlineNeteaseSearcher = prevNeSearch;
                SongResolvers.OnlineQQSearcher = prevQqSearch;
                SongResolvers.NeteaseLookupCandidate = prevNeLookup;
                SongResolvers.QQLookupCandidate = prevQqLookup;
                SongResolvers.LocalLibrary = prevLib;
                SongResolvers.LocalUrlProvider = prevUrl;
                SongResolvers.LocalMode = prevLocalMode;
                SongResolvers.LocalFallbackExplicitPlatform = prevExpFb;
            }
        }
    }
}
