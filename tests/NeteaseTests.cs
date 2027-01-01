using System;

namespace MusicToppin.Tests
{
    /// <summary>网易云取流（S3）的解析部分：搜索 / 详情 / player url。纯离线。</summary>
    internal static class NeteaseTests
    {
        public static void Run()
        {
            TestRun.Section("网易云解析");

            var searchJson =
                "{\"result\":{\"songs\":[" +
                "{\"id\":1330348068,\"name\":\"起风了\",\"duration\":325868,\"fee\":8," +
                "\"artists\":[{\"name\":\"冯沁苑(买辣椒也用券)\",\"id\":12085562}]," +
                "\"album\":{\"name\":\"起风了\",\"id\":74715426},\"status\":0}," +
                "{\"id\":185809,\"name\":\"彩虹\",\"duration\":263784,\"fee\":0," +
                "\"artists\":[{\"name\":\"周杰伦\",\"id\":6452},{\"name\":\"袁咏琳\"}],\"status\":0}" +
                "]},\"code\":200}";

            var songs = Netease.ParseSearch(searchJson);
            TestRun.Check(songs.Count == 2, "搜索：两条候选");
            TestRun.Check(songs[0].Id == 1330348068 && songs[0].Name == "起风了", "搜索：id/歌名");
            TestRun.Check(songs[0].Artist == "冯沁苑(买辣椒也用券)", "搜索：歌手");
            TestRun.Check(Math.Abs(songs[0].Duration.TotalSeconds - 325.868) < 0.01, "搜索：时长（毫秒→TimeSpan）");
            TestRun.Check(songs[1].Artist == "周杰伦 / 袁咏琳", "搜索：多歌手拼接");

            TestRun.Check(Netease.ParseSearch("{\"result\":{\"songs\":[]}}").Count == 0, "搜索：空结果");
            TestRun.Check(Netease.ParseSearch("{\"code\":-460}").Count == 0, "搜索：错误码");
            TestRun.Check(Netease.ParseSearch(null).Count == 0, "搜索：null");
            TestRun.Check(Netease.ParseSearch("not json").Count == 0, "搜索：坏 JSON");

            var detailJson =
                "{\"songs\":[{\"name\":\"起风了\",\"id\":1330348068,\"duration\":325868,\"fee\":8," +
                "\"artists\":[{\"name\":\"冯沁苑(买辣椒也用券)\"}]}],\"code\":200}";
            var detail = Netease.ParseDetail(detailJson);
            TestRun.Check(detail != null && detail.Id == 1330348068 && detail.Name == "起风了", "详情：单曲");
            TestRun.Check(Netease.ParseDetail("{\"songs\":[]}") == null, "详情：空");

            var urlJson =
                "{\"data\":[{\"id\":1330348068,\"url\":\"http://m801.music.126.net/a.mp3\",\"br\":320000,\"code\":200," +
                "\"type\":\"mp3\",\"size\":13037236}],\"code\":200}";
            TestRun.Check(Netease.ParsePlayerUrl(urlJson) == "http://m801.music.126.net/a.mp3", "取流：320k url");

            var normalTrialNull =
                "{\"data\":[{\"id\":1330348068,\"url\":\"http://m801.music.126.net/a.mp3\",\"br\":320000,\"code\":200," +
                "\"freeTrialInfo\":null}],\"code\":200}";
            TestRun.Check(Netease.ParsePlayerUrl(normalTrialNull) == "http://m801.music.126.net/a.mp3",
                "取流：显式 freeTrialInfo=null 不是试听");

            TestRun.Check(Netease.LooksLikePreview(720000, TimeSpan.FromMinutes(3)), "试听：3 分钟歌只有 720KB 判试听");
            TestRun.Check(!Netease.LooksLikePreview(5200000, TimeSpan.FromMinutes(3)), "试听：完整 3 分钟歌不误判");
            TestRun.Check(!Netease.LooksLikePreview(0, TimeSpan.FromMinutes(3)), "试听：没有 Content-Length 不误判");

            var trialJson =
                "{\"data\":[{\"id\":1330348068,\"url\":\"http://m801.music.126.net/trial.mp3\",\"br\":320000,\"code\":200," +
                "\"freeTrialInfo\":{\"start\":0,\"end\":30}}],\"code\":200}";
            TestRun.Check(Netease.ParsePlayerUrl(trialJson) == null, "取流：试听不当作完整歌曲");
            var trialInfo = Netease.ParsePlayUrlInfo(trialJson);
            TestRun.Check(trialInfo != null && trialInfo.Trial && trialInfo.Url.Length > 0, "取流：试听标记");

            var emptyTrialJson =
                "{\"data\":[{\"id\":1330348068,\"url\":\"http://m801.music.126.net/a.mp3\",\"br\":320000,\"code\":200," +
                "\"freeTrialInfo\":{}}],\"code\":200}";
            var emptyTrial = Netease.ParsePlayUrlInfo(emptyTrialJson);
            TestRun.Check(emptyTrial != null && !emptyTrial.Trial, "取流：空 freeTrialInfo 对象不算试听");

            var zeroTrialJson =
                "{\"data\":[{\"id\":1330348068,\"url\":\"http://m801.music.126.net/a.mp3\",\"br\":320000,\"code\":200," +
                "\"freeTrialInfo\":{\"start\":0,\"end\":0}}],\"code\":200}";
            var zeroTrial = Netease.ParsePlayUrlInfo(zeroTrialJson);
            TestRun.Check(zeroTrial != null && !zeroTrial.Trial, "取流：end=0 不算试听");


            var vipJson =
                "{\"data\":[{\"id\":185809,\"url\":null,\"br\":0,\"code\":404,\"size\":0}],\"code\":200}";
            TestRun.Check(Netease.ParsePlayerUrl(vipJson) == null, "取流：无版权 code=404 → null");

            TestRun.Check(Netease.ParsePlayerUrl("{\"data\":[]}") == null, "取流：空 data");
            TestRun.Check(Netease.ParsePlayerUrl(null) == null, "取流：null");

            var okAccount = Netease.ParseAccount("{\"code\":200,\"profile\":{\"nickname\":\"观众A\"}}");
            TestRun.Check(okAccount != null && okAccount.Valid == true && okAccount.Nickname == "观众A", "账号：有效");
            var guestAccount = Netease.ParseAccount("{\"code\":200,\"profile\":null}");
            TestRun.Check(guestAccount != null && guestAccount.Valid == false, "账号：确定未登录");
            var unknownAccount = Netease.ParseAccount("{\"code\":-101}");
            TestRun.Check(unknownAccount != null && unknownAccount.Valid == null, "账号：未知/风控不误判");
            TestRun.Check(Netease.ParseAccount("not json") == null, "账号：坏 JSON");

            var oldCookie = Netease.Cookie;
            var oldValid = Netease.LoginValid;
            try
            {
                Netease.Cookie = "MUSIC_U=test";
                Netease.LoginValid = false;
                TestRun.Check(!Netease.IsUsable, "路由：cookie 已失效不参与自动优先");
                Netease.LoginValid = true;
                TestRun.Check(Netease.IsUsable, "路由：cookie 有效可参与自动优先");
                Netease.Cookie = "";
                TestRun.Check(!Netease.IsUsable, "路由：无 cookie 不可用");
            }
            finally
            {
                Netease.Cookie = oldCookie;
                Netease.LoginValid = oldValid;
            }

            var playlistJson =
                "{\"playlist\":{\"name\":\"默认歌单\",\"tracks\":[" +
                "{\"id\":1330348068,\"name\":\"起风了\",\"duration\":325868,\"artists\":[{\"name\":\"买辣椒也用券\"}]}," +
                "{\"id\":185809,\"name\":\"彩虹\",\"duration\":263784,\"artists\":[{\"name\":\"周杰伦\"}]}" +
                "]}}";
            var playlist = Netease.ParsePlaylist(playlistJson, "12345");
            TestRun.Check(playlist != null && playlist.Name == "默认歌单", "歌单：名称");
            TestRun.Check(playlist != null && playlist.Tracks.Count == 2, "歌单：曲目数");
            TestRun.Check(playlist != null && playlist.Tracks[0].Title == "起风了" && playlist.Tracks[0].Id == "1330348068", "歌单：曲目/ID");
            TestRun.Check(playlist != null && playlist.Tracks[1].Artist == "周杰伦", "歌单：歌手");
            TestRun.Check(Netease.ParsePlaylist("{\"playlist\":{\"tracks\":[]}}", "1") == null, "歌单：空");
            TestRun.Check(Netease.ParsePlaylist(null, "1") == null, "歌单：null");

            // EAPI v1 / Cookie 清理 / 细化失败诊断
            TestRun.Check(Netease.BuildCookieHeader("") == "os=pc; appver=3.1.22",
                "cookie: 空会话默认 os=pc; appver=3.1.22");
            var cleanedCookie = Netease.BuildCookieHeader("os=web; appver=1.0; MUSIC_A=guest123; MUSIC_U=vipToken; __csrf=abc");
            TestRun.Check(cleanedCookie.Contains("os=pc; appver=3.1.22") &&
                          !cleanedCookie.Contains("os=web") &&
                          !cleanedCookie.Contains("appver=1.0") &&
                          !cleanedCookie.Contains("MUSIC_A=") &&
                          cleanedCookie.Contains("MUSIC_U=vipToken") &&
                          cleanedCookie.Contains("__csrf=abc"),
                "cookie: 有 MUSIC_U 时自动剔除游客 MUSIC_A 并去重 os/appver");
            TestRun.Check(Netease.BuildCookieHeader("MUSIC_A=guest123").Contains("MUSIC_A=guest123"),
                "cookie: 游客无 MUSIC_U 时保留 MUSIC_A");
            TestRun.Check(Netease.ExtractCookieValue("a=1; MUSIC_U=tok99; __csrf=cs1", "MUSIC_U") == "tok99" &&
                          Netease.ExtractCookieValue("a=1; __csrf=cs1", "__csrf") == "cs1",
                "cookie: ExtractCookieValue 准确提取 MUSIC_U 与 __csrf");

            var eapiPayload = Netease.BuildEapiPlayerPayload(544247276, "exhigh", "MUSIC_U=tok\"1; __csrf=cs1");
            TestRun.Check(eapiPayload.Contains("\"ids\":\"[544247276]\"") &&
                          eapiPayload.Contains("\"level\":\"exhigh\"") &&
                          eapiPayload.Contains("\"encodeType\":\"mp3\"") &&
                          eapiPayload.Contains("\"e_r\":false") &&
                          eapiPayload.Contains("MUSIC_U"),
                "eapi: v1 player/url 请求体结构与转义正确");
            var enc1 = Netease.EncryptEapiParams("/api/song/enhance/player/url/v1", eapiPayload);
            var enc2 = Netease.EncryptEapiParams("/api/song/enhance/player/url/v1", eapiPayload);
            TestRun.Check(!string.IsNullOrEmpty(enc1) && enc1 == enc2 && enc1.Length % 32 == 0,
                "eapi: AES-128-ECB 参数加密确定且为 16B 块对齐大写十六进制");

            var v1Info = Netease.ParsePlayUrlInfo(
                "{\"code\":200,\"data\":[{\"id\":544247276,\"code\":200,\"fee\":1,\"payed\":0,\"br\":128012,\"size\":481115," +
                "\"level\":\"standard\",\"url\":\"http://m.music.126.net/t.mp3\",\"freeTrialInfo\":{\"start\":0,\"end\":30}}]}");
            TestRun.Check(v1Info != null && v1Info.RootCode == 200 && v1Info.Code == 200 &&
                          v1Info.Fee == 1 && v1Info.Payed == 0 && v1Info.Bitrate == 128012 &&
                          v1Info.Size == 481115 && v1Info.Level == "standard" && v1Info.Trial && !v1Info.IsPlayable,
                "eapi: v1 试听响应解析完整诊断字段且判定不可播");

            var riskInfo = Netease.ParsePlayUrlInfo("{\"code\":-460}");
            TestRun.Check(riskInfo != null && riskInfo.RootCode == -460 && !riskInfo.IsPlayable,
                "eapi: 根级 -460 风控保留错误码供诊断");

            TestRun.Check(Netease.FormatPlayFailureReason(riskInfo, 1, true, true, true).Contains("-460"),
                "diag: -460 风控提示明确");
            TestRun.Check(Netease.FormatPlayFailureReason(new Netease.PlayUrlInfo { Fee = 4, Payed = 0 }, 4, true, true, true).Contains("数字专辑"),
                "diag: fee=4 提示数字专辑需单独购买");
            TestRun.Check(Netease.FormatPlayFailureReason(v1Info, 1, true, true, true).Contains("30 秒试听") &&
                          Netease.FormatPlayFailureReason(v1Info, 1, true, true, true).Contains("VIP"),
                "diag: 已登录仍返回试听时给出 VIP/登录态/地区排查提示");
            TestRun.Check(Netease.FormatPlayFailureReason(new Netease.PlayUrlInfo { Code = -110 }, 0, true, true, true).Contains("版权"),
                "diag: code=-110/404 提示无版权或下架");

            // OpenCode EAPI 返修回归（RC-E-L-2 变异测试补强 + RA-E-L-1 控制字符 + RA-E-M-2 分类准确性）
            var parsedOuter = Json.Parse(eapiPayload);
            var parsedInner = parsedOuter != null && parsedOuter["header"] != null ? Json.Parse(parsedOuter["header"].AsString) : null;
            TestRun.Check(parsedOuter != null && parsedInner != null &&
                          parsedInner["MUSIC_U"].AsString == "tok\"1" && parsedInner["__csrf"].AsString == "cs1",
                "eapi: payload 与嵌套 header 经 JSON 解析后 MUSIC_U/__csrf 精确回读（抓引号转义变异）");

            var ctrlToken = new string(new[] { 'a', '\b', 'c', '\f', 'd', '\u0001', 'e', '\u001f', '\t', '"', '\\', '\u4e2d' });
            var ctrlPayload = Netease.BuildEapiPlayerPayload(12345, "exhigh", "MUSIC_U=" + ctrlToken + "; __csrf=cs");
            var ctrlRawOk = true;
            foreach (var ch in ctrlPayload) { if (ch < 0x20) ctrlRawOk = false; }
            var ctrlHdr = Json.Parse(Json.Parse(ctrlPayload)["header"].AsString);
            TestRun.Check(ctrlRawOk && ctrlHdr["MUSIC_U"].AsString == ctrlToken,
                "eapi: 控制字符全部严格转义无裸 <0x20 字符且嵌套 header 精确回读");

            var katCipher = Netease.EncryptEapiParams("/api/song/enhance/player/url/v1", "{}");
            TestRun.Check(katCipher ==
                "FA90B329E9614F79E79598F37DC2EDB487F00D1BC4C9B24CD57E6C318B9073565BBA0E0E56212455590495470F8971410805BF9A2A2FE2DB41475786A7CADA545C47408D4BED05FF60846929F2B762005F4DDB55D3EF72F2BC8B79B9C8321C96" &&
                enc1 == enc1.ToUpperInvariant(),
                "eapi: 固定 KAT 密文逐字节匹配且输出为大写 hex");

            var encBytes = new byte[enc1.Length / 2];
            for (var bi = 0; bi < encBytes.Length; bi++)
                encBytes[bi] = byte.Parse(enc1.Substring(bi * 2, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
            byte[] decBytes;
            using (var aes = System.Security.Cryptography.Aes.Create())
            {
                aes.Mode = System.Security.Cryptography.CipherMode.ECB;
                aes.Padding = System.Security.Cryptography.PaddingMode.PKCS7;
                aes.Key = System.Text.Encoding.ASCII.GetBytes("e82ckenh8dichen8");
                using (var dec = aes.CreateDecryptor())
                    decBytes = dec.TransformFinalBlock(encBytes, 0, encBytes.Length);
            }
            string md5Hex;
            using (var md5 = System.Security.Cryptography.MD5.Create())
            {
                var mh = md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes("nobody/api/song/enhance/player/url/v1use" + eapiPayload + "md5forencrypt"));
                var sbHex = new System.Text.StringBuilder(mh.Length * 2);
                foreach (var b in mh) sbHex.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
                md5Hex = sbHex.ToString();
            }
            var expectedPlain = "/api/song/enhance/player/url/v1-36cd479b6b5-" + eapiPayload + "-36cd479b6b5-" + md5Hex;
            TestRun.Check(System.Text.Encoding.UTF8.GetString(decBytes) == expectedPlain,
                "eapi: AES 独立解密明文严格等于 urlPath-36cd-data-36cd-md5lower（抓密钥/摘要变异）");

            TestRun.Check(Netease.BuildCookieHeader("MUSIC_A=guest; MUSIC_u=mixedcase") ==
                          "os=pc; appver=3.1.22; MUSIC_U=mixedcase" &&
                          Netease.BuildCookieHeader("os=ios; appver=9.9; osver=17.0; MUSIC_U=\"q1\"") ==
                          "os=pc; appver=3.1.22; MUSIC_U=q1" &&
                          Netease.ExtractCookieValue("MUSIC_u=\"tokA\"", "MUSIC_U") == "tokA",
                "cookie: 规范 MUSIC_U 大写键名、剔除冲突 osver 并去除包裹引号");

            var infoNullReason = Netease.FormatPlayFailureReason(null, 4, false, false, null);
            var vipEmptyUrl = Netease.ParsePlayUrlInfo("{\"code\":200,\"data\":[{\"id\":1,\"code\":200,\"url\":null,\"fee\":1}]}");
            var legacyVip404 = Netease.ParsePlayUrlInfo("{\"code\":200,\"data\":[{\"id\":1,\"url\":null,\"code\":404,\"fee\":1}]}");
            TestRun.Check(infoNullReason.Length > 0 && !infoNullReason.Contains("需单独购买") &&
                          Netease.FormatPlayFailureReason(vipEmptyUrl, 1, true, true, true).Contains("VIP") &&
                          Netease.FormatPlayFailureReason(legacyVip404, 1, true, true, true).Contains("VIP") &&
                          !Netease.FormatPlayFailureReason(legacyVip404, 1, true, true, true).Contains("无该曲目版权"),
                "diag: 网络超时不再误报数字专辑购买、fee=1（含 404+fee=1）如实提示 VIP 而非误判下架");

            // OpenCode EAPI 链路返修测试：全部通过内存钩子或 127.0.0.1 回环，0 真实平台请求
            var prevCookie2 = Netease.Cookie;
            var prevValid2 = Netease.LoginValid;
            var prevHint2 = Netease.LastFailureHint;
            var prevEapiHook = Netease.EapiLevelHook;
            var prevLegacyHook = Netease.LegacyPlayerJsonHook;
            var prevOuterHook = Netease.OuterUrlHook;
            var prevProxyHook = Netease.SystemProxyActiveHook;
            var prevSearchHook = Netease.SearchHook;
            var prevLookupHook = Netease.LookupHook;
            try
            {
                Netease.Cookie = "MUSIC_U=unit-test-token";
                Netease.LoginValid = true;

                const string TrialJson = "{\"code\":200,\"data\":[{\"id\":1,\"code\":200,\"fee\":1,\"br\":128012,\"url\":\"http://m.music.126.net/t30.mp3\",\"freeTrialInfo\":{\"start\":0,\"end\":30}}]}";
                const string Code404Json = "{\"code\":200,\"data\":[{\"id\":1,\"code\":404,\"url\":null}]}";
                const string PlayableJson = "{\"code\":200,\"data\":[{\"id\":1,\"code\":200,\"fee\":0,\"br\":320000,\"url\":\"http://m.music.126.net/full320.mp3\",\"size\":9000000}]}";

                // 1) 快乐路径：EAPI exhigh 首档可播只发 1 次请求
                var eapiCalls = new List<string>();
                var legacyCalls = 0;
                var outerCalls = 0;
                var bypassCalls = 0;
                Netease.EapiLevelHook = (lv, bp) => { lock (eapiCalls) { if (bp) bypassCalls++; eapiCalls.Add(lv); } return PlayableJson; };
                Netease.LegacyPlayerJsonHook = id => { legacyCalls++; return Code404Json; };
                Netease.OuterUrlHook = (id, d) => { outerCalls++; return "http://m.music.126.net/outer.mp3"; };
                var rHappy = Netease.ResolveById(101, "t", "a", TimeSpan.FromSeconds(200), 0);
                TestRun.Check(rHappy != null && eapiCalls.Count == 1 && eapiCalls[0] == "exhigh" &&
                              legacyCalls == 0 && outerCalls == 0 && bypassCalls == 0,
                    "eapi 链路: 首档 exhigh 可播即返回，只发 1 次请求");

                // 2) -460 风控立即止损：不再打 standard/legacy/直连/Outer；Resolve 候选循环首候选 -460 即停（总请求 1 次）
                eapiCalls.Clear(); legacyCalls = 0; outerCalls = 0; bypassCalls = 0;
                Netease.EapiLevelHook = (lv, bp) => { lock (eapiCalls) { if (bp) bypassCalls++; eapiCalls.Add(lv); } return "{\"code\":-460}"; };
                Netease.SystemProxyActiveHook = () => true;
                string failHint460;
                bool tf460;
                var r460 = Netease.ResolveByIdCore(102, "t", "a", TimeSpan.FromSeconds(200), 0, "", out failHint460, out tf460);
                TestRun.Check(r460 == null && eapiCalls.Count == 1 && legacyCalls == 0 && outerCalls == 0 && bypassCalls == 0 &&
                              failHint460.Contains("-460"),
                    "eapi 链路: -460 风控立即止损不打 standard/v0/直连/Outer");

                eapiCalls.Clear(); legacyCalls = 0;
                Netease.SearchHook = q => new List<Netease.Candidate>
                {
                    new Netease.Candidate { Id = 11, Name = "A", Artist = "B" },
                    new Netease.Candidate { Id = 12, Name = "A2", Artist = "B" },
                    new Netease.Candidate { Id = 13, Name = "A3", Artist = "B" }
                };
                string resolveHint460;
                var rResolve460 = Netease.Resolve(new SongRequest { Source = SongSource.Netease, Query = "A" }, out resolveHint460);
                TestRun.Check(rResolve460 == null && eapiCalls.Count == 1 && legacyCalls == 0 && resolveHint460.Contains("-460"),
                    "eapi 链路: Resolve 候选循环遇首候选 -460 不再对后续 5 候选重试（总请求 1 次）");

                // 3) 代理启用但服务端返回正常业务 JSON（404 / VIP 试听）时绝不触发 bypassProxy 直连
                eapiCalls.Clear(); legacyCalls = 0; bypassCalls = 0; outerCalls = 0;
                Netease.EapiLevelHook = (lv, bp) => { lock (eapiCalls) { eapiCalls.Add(lv); if (bp) bypassCalls++; } return Code404Json; };
                Netease.LegacyPlayerJsonHook = id => { legacyCalls++; return Code404Json; };
                Netease.SystemProxyActiveHook = () => true;
                string failBiz;
                bool tfBiz;
                Netease.ResolveByIdCore(103, "t", "a", TimeSpan.FromSeconds(200), 0, "", out failBiz, out tfBiz);
                TestRun.Check(bypassCalls == 0 && eapiCalls.Count == 2 && legacyCalls == 1 && !tfBiz,
                    "eapi 链路: 代理启用但业务 JSON 失败不触发 Proxy=null 直连绕过");

                // 4) EAPI 传输失败跳过同路由 standard；无代理下全传输失败不打 OuterUrl 且候选循环止损
                eapiCalls.Clear(); legacyCalls = 0; bypassCalls = 0; outerCalls = 0;
                Netease.SystemProxyActiveHook = () => false;
                Netease.EapiLevelHook = (lv, bp) => { lock (eapiCalls) { eapiCalls.Add(lv); } return null; };
                Netease.LegacyPlayerJsonHook = id => { legacyCalls++; return null; };
                string failNet;
                var rNet = Netease.Resolve(new SongRequest { Source = SongSource.Netease, Query = "A" }, out failNet);
                TestRun.Check(rNet == null && eapiCalls.Count == 1 && legacyCalls == 1 && outerCalls == 0 && bypassCalls == 0 &&
                              failNet.Contains("请求失败或超时"),
                    "eapi 链路: EAPI 传输失败跳 standard 且全传输失败不打 OuterUrl、候选循环立即止损");

                // 5) EAPI 传输失败 + 代理启用时直连 bypassProxy 重试成功
                eapiCalls.Clear(); legacyCalls = 0; bypassCalls = 0;
                Netease.SystemProxyActiveHook = () => true;
                Netease.EapiLevelHook = (lv, bp) =>
                {
                    lock (eapiCalls) { eapiCalls.Add((bp ? "b:" : "p:") + lv); if (bp) bypassCalls++; }
                    return bp ? PlayableJson : null;
                };
                var rBypass = Netease.ResolveById(104, "t", "a", TimeSpan.FromSeconds(200), 0);
                TestRun.Check(rBypass != null && rBypass.AudioUrl.Contains("full320.mp3") && bypassCalls == 1 && legacyCalls == 1,
                    "eapi 链路: EAPI 传输失败且代理启用时直连重试成功取流");

                // 6) RB-E-H-1 S1–S6 回归矩阵：OuterUrl 回退只看 detailFee 与 v0 自身响应，不被 EAPI Trial 误禁
                Netease.SystemProxyActiveHook = () => false;
                Netease.EapiLevelHook = (lv, bp) => lv == "exhigh" ? TrialJson : Code404Json;
                Netease.LegacyPlayerJsonHook = id => Code404Json;
                outerCalls = 0;
                Netease.OuterUrlHook = (id, d) => { outerCalls++; return "http://m.music.126.net/full128k.mp3"; };
                // S1: fee=0 游客, exhigh Trial, v0 404 -> outer 可播
                var s1 = Netease.ResolveById(201, "t", "a", TimeSpan.FromSeconds(240), 0);
                var s1Calls = outerCalls;
                // S2: exhigh/standard Trial, v0 code=200 url=null -> outer 可播
                Netease.EapiLevelHook = (lv, bp) => TrialJson;
                Netease.LegacyPlayerJsonHook = id => "{\"code\":200,\"data\":[{\"id\":1,\"code\":200,\"url\":null}]}";
                outerCalls = 0;
                var s2 = Netease.ResolveById(202, "t", "a", TimeSpan.FromSeconds(240), 0);
                var s2Calls = outerCalls;
                // S3/S4: 默认歌单 fee=-1 且 exhigh Trial -> outer 可播
                Netease.EapiLevelHook = (lv, bp) => TrialJson;
                Netease.LegacyPlayerJsonHook = id => Code404Json;
                outerCalls = 0;
                var s34 = Netease.ResolveById(203, "t", "a", TimeSpan.FromSeconds(240), -1);
                var s34Calls = outerCalls;
                // S5: v0 自身也是 Trial 带 URL -> 不调 outer（与基线一致）
                Netease.LegacyPlayerJsonHook = id => TrialJson;
                outerCalls = 0;
                var s5 = Netease.ResolveById(204, "t", "a", TimeSpan.FromSeconds(240), -1);
                var s5Calls = outerCalls;
                // S6: 默认歌单 fee=-1 且非 Trial 空 url（fee=1）-> outer 可播
                const string Fee1NoUrl = "{\"code\":200,\"data\":[{\"id\":1,\"code\":200,\"url\":null,\"fee\":1}]}";
                Netease.EapiLevelHook = (lv, bp) => Fee1NoUrl;
                Netease.LegacyPlayerJsonHook = id => Fee1NoUrl;
                outerCalls = 0;
                var s6 = Netease.ResolveById(205, "t", "a", TimeSpan.FromSeconds(240), -1);
                var s6Calls = outerCalls;

                TestRun.Check(s1 != null && s1Calls == 1 &&
                              s2 != null && s2Calls == 1 &&
                              s34 != null && s34Calls == 1 &&
                              s5 == null && s5Calls == 0 &&
                              s6 != null && s6Calls == 1,
                    "eapi 链路: RB-E-H-1 OuterUrl 回退 S1/S2/S3/S4/S6 全部恢复基线可播，S5 与基线一致不 outer");

                // 7) 候选 hint 保留首选具体原因 + MergeFailureHint 不被后续 "" / 404 抹掉
                var mergeOk = Netease.MergeFailureHint("A具体原因", "").Equals("A具体原因") &&
                              Netease.MergeFailureHint("", "B原因").Equals("B原因") &&
                              Netease.MergeFailureHint("普通原因", "含-460原因").Contains("-460") &&
                              Netease.MergeFailureHint("含-460原因", "数字专辑原因").Contains("-460");
                Netease.EapiLevelHook = (lv, bp) => lv == "exhigh"
                    ? "{\"code\":200,\"data\":[{\"id\":1,\"code\":200,\"url\":null,\"fee\":4,\"payed\":0}]}"
                    : Code404Json;
                Netease.LegacyPlayerJsonHook = id => Code404Json;
                Netease.OuterUrlHook = (id, d) => null;
                Netease.Cookie = "MUSIC_U=vip"; Netease.LoginValid = true;
                string multiHint;
                Netease.Resolve(new SongRequest { Source = SongSource.Netease, Query = "A" }, out multiHint);
                TestRun.Check(mergeOk && multiHint.Contains("数字专辑"),
                    "eapi 链路: 候选 1 数字专辑原因不被后续候选 404 顶替");

                // 8) ResolveWithDiag：QQ / B站 路径 neteaseAttempted=false 且不触网易；Auto+IsId 数字只调网易、QQ songmid 只调 QQ
                var prevQqRes2 = SongResolvers.OnlineQQResolver;
                var prevQqCookie2 = QQMusic.Cookie;
                var prevQqUin2 = QQMusic.Uin;
                var prevQqClient2 = QQMusic.ClientPlayable;
                try
                {
                    var neCalled = 0;
                    Netease.LookupHook = id => { neCalled++; return new Netease.Candidate { Id = id, Name = "n", Artist = "a" }; };
                    QQMusic.Cookie = "qm_keyst=abc"; QQMusic.Uin = "12345"; QQMusic.ClientPlayable = false;
                    SongResolvers.OnlineQQResolver = req => null;
                    string dHint1, dHint2, dHint3;
                    bool attQq, attMid, attNum;
                    var rQqOnly = SongResolvers.ResolveWithDiag(new SongRequest { Source = SongSource.QQ, Query = "x" }, CancellationToken.None, out dHint1, out attQq);
                    var rAutoQqMid = SongResolvers.ResolveWithDiag(new SongRequest { Source = SongSource.Auto, IsId = true, Query = "0039MnYb0qxYhV" }, CancellationToken.None, out dHint2, out attMid);
                    var rAutoNumId = SongResolvers.ResolveWithDiag(new SongRequest { Source = SongSource.Auto, IsId = true, Query = "1330348068" }, CancellationToken.None, out dHint3, out attNum);
                    TestRun.Check(rQqOnly == null && rAutoQqMid == null && rAutoNumId == null &&
                                  !attQq && !attMid && attNum && neCalled >= 1 &&
                                  string.IsNullOrEmpty(dHint1) && string.IsNullOrEmpty(dHint2) &&
                                  !string.IsNullOrEmpty(dHint3),
                        "ResolveWithDiag: QQ / Auto+IsId QQ songmid 路径 neteaseAttempted=false 不调用网易（纯桩零网络）");
                }
                finally
                {
                    SongResolvers.OnlineQQResolver = prevQqRes2;
                    QQMusic.Cookie = prevQqCookie2;
                    QQMusic.Uin = prevQqUin2;
                    QQMusic.ClientPlayable = prevQqClient2;
                }

                // 9) 并发隔离（按值 out 返回）：两线程用门控交错完成，各自 hint 互不污染（修复 RB-E-M-2 C1/C2）
                var gateBDone = new ManualResetEventSlim(false);
                var gateAEntered = new ManualResetEventSlim(false);
                string hintThreadA = "", hintThreadB = "";
                Netease.SearchHook = null;
                Netease.Cookie = "MUSIC_U=concurrency"; Netease.LoginValid = true;
                Netease.LookupHook = id => new Netease.Candidate { Id = id, Name = "s" + id, Artist = "a" };
                Netease.EapiLevelHook = (lv, bp) =>
                {
                    // id 由 payload 携带不便读，用线程名区分两路请求
                    if (Thread.CurrentThread.Name == "ProbeThreadB")
                    {
                        gateBDone.Set();
                        return "{\"code\":200,\"data\":[{\"id\":2,\"code\":200,\"url\":null,\"fee\":4,\"payed\":0}]}";
                    }
                    gateAEntered.Set();
                    gateBDone.Wait(3000);
                    return "{\"code\":-460}";
                };
                var tA = new Thread(() =>
                {
                    string h;
                    Netease.ResolveById(301, "a", "a", TimeSpan.FromSeconds(100), 4, "", out h);
                    hintThreadA = h;
                }) { Name = "ProbeThreadA", IsBackground = true };
                var tB = new Thread(() =>
                {
                    string h;
                    gateAEntered.Wait(3000);
                    Netease.ResolveById(302, "b", "b", TimeSpan.FromSeconds(100), 4, "", out h);
                    hintThreadB = h;
                }) { Name = "ProbeThreadB", IsBackground = true };
                tA.Start();
                tB.Start();
                var joined = tA.Join(5000) & tB.Join(5000);
                TestRun.Check(joined && hintThreadA.Contains("-460") && hintThreadB.Contains("数字专辑") && hintThreadA != hintThreadB,
                    "eapi 并发隔离: 两线程交错完成各自失败原因独立返回不串话");

                // 10) 真实 PostEapi 打 127.0.0.1 回环：关闭 Expect100Continue、HTTP 460 非 2xx 响应体仍被读回并解析出 -460
                var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
                listener.Start();
                var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
                var serverOk = new ManualResetEventSlim(false);
                string capturedReqHeaders = "";
                var serverThread = new Thread(() =>
                {
                    try
                    {
                        // 第 1 个请求回 HTTP 200 正常 JSON；第 2 个请求回 HTTP 状态 460 携带 {"code":-460} body
                        for (var idx = 0; idx < 2; idx++)
                        {
                            using (var client = listener.AcceptTcpClient())
                            using (var ns = client.GetStream())
                            {
                                var headerBuf = new MemoryStream();
                                var one = new byte[1];
                                while (headerBuf.Length < 16384)
                                {
                                    var rn = ns.Read(one, 0, 1);
                                    if (rn <= 0) break;
                                    headerBuf.WriteByte(one[0]);
                                    if (headerBuf.Length >= 4)
                                    {
                                        var b = headerBuf.GetBuffer();
                                        var l = (int)headerBuf.Length;
                                        if (b[l - 4] == '\r' && b[l - 3] == '\n' && b[l - 2] == '\r' && b[l - 1] == '\n') break;
                                    }
                                }
                                var headText = System.Text.Encoding.ASCII.GetString(headerBuf.ToArray());
                                if (idx == 0) capturedReqHeaders = headText;
                                var contentLen = 0;
                                foreach (var hl in headText.Split(new[] { "\r\n" }, StringSplitOptions.None))
                                {
                                    if (hl.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                                        int.TryParse(hl.Substring(15).Trim(), out contentLen);
                                }
                                var bodyBuf = new byte[contentLen];
                                var readSoFar = 0;
                                while (readSoFar < contentLen)
                                {
                                    var rn = ns.Read(bodyBuf, readSoFar, contentLen - readSoFar);
                                    if (rn <= 0) break;
                                    readSoFar += rn;
                                }
                                var respBody = idx == 0 ? "{\"code\":200,\"data\":[{\"id\":1,\"code\":200,\"url\":\"http://127.0.0.1/x.mp3\"}]}" : "{\"code\":-460}";
                                var bodyBytes = System.Text.Encoding.UTF8.GetBytes(respBody);
                                var statusLine = idx == 0 ? "HTTP/1.1 200 OK" : "HTTP/1.1 460 Unknown";
                                var headBytes = System.Text.Encoding.ASCII.GetBytes(statusLine + "\r\nContent-Type: application/json\r\nContent-Length: " + bodyBytes.Length + "\r\nConnection: close\r\n\r\n");
                                ns.Write(headBytes, 0, headBytes.Length);
                                ns.Write(bodyBytes, 0, bodyBytes.Length);
                                ns.Flush();
                            }
                        }
                        serverOk.Set();
                    }
                    catch { }
                }) { IsBackground = true };
                serverThread.Start();
                var ep = "http://127.0.0.1:" + port + "/eapi/song/enhance/player/url/v1";
                var postSw = System.Diagnostics.Stopwatch.StartNew();
                var postR1 = Netease.PostEapi(ep, NeteaseUrlPathForTest(), "{\"ids\":\"[1]\"}", "MUSIC_U=u1", true);
                var postInfo1 = Netease.ParsePlayUrlInfo(postR1);
                var postR2 = Netease.PostEapi(ep, NeteaseUrlPathForTest(), "{\"ids\":\"[1]\"}", "MUSIC_U=u1", true);
                var postInfo2 = Netease.ParsePlayUrlInfo(postR2);
                postSw.Stop();
                listener.Stop();
                serverOk.Wait(2000);
                TestRun.Check(postInfo1 != null && postInfo1.IsPlayable &&
                              postInfo2 != null && postInfo2.RootCode == -460 &&
                              capturedReqHeaders.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) < 0 &&
                              postSw.ElapsedMilliseconds < 3000,
                    "eapi 回环实测: PostEapi 关闭 Expect100Continue 且 HTTP 460 响应体读回解析出 code=-460");
            }
            finally
            {
                Netease.EapiLevelHook = prevEapiHook;
                Netease.LegacyPlayerJsonHook = prevLegacyHook;
                Netease.OuterUrlHook = prevOuterHook;
                Netease.SystemProxyActiveHook = prevProxyHook;
                Netease.SearchHook = prevSearchHook;
                Netease.LookupHook = prevLookupHook;
                Netease.Cookie = prevCookie2;
                Netease.LoginValid = prevValid2;
                Netease.LastFailureHint = prevHint2;
            }
        }

        private static string NeteaseUrlPathForTest()
        {
            return "/api/song/enhance/player/url/v1";
        }
    }
}
