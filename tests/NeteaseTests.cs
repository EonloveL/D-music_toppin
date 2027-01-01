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
        }
    }
}
