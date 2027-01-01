using System;

namespace MusicToppin.Tests
{
    /// <summary>Spotify 精准 Track ID/URI/链接解析与搜索重排防错歌离线测试。</summary>
    internal static class SpotifyClientTests
    {
        public static void Run()
        {
            TestRun.Section("Spotify 精准 ID 与搜索重排");

            string id;
            TestRun.Check(SpotifyClient.TryExtractTrackId("https://open.spotify.com/track/4cOdK2wGLETKBW3PvgPWqT?si=abc123", out id) &&
                          id == "4cOdK2wGLETKBW3PvgPWqT",
                "spotify id: 标准 open.spotify.com/track 链接提取并保留大小写");

            TestRun.Check(SpotifyClient.TryExtractTrackId("open.spotify.com/intl-zh/track/4cOdK2wGLETKBW3PvgPWqT", out id) &&
                          id == "4cOdK2wGLETKBW3PvgPWqT",
                "spotify id: intl-zh 区域链接提取");

            TestRun.Check(SpotifyClient.TryExtractTrackId("spotify:track:4cOdK2wGLETKBW3PvgPWqT", out id) &&
                          id == "4cOdK2wGLETKBW3PvgPWqT",
                "spotify id: spotify:track: URI 提取");

            TestRun.Check(SpotifyClient.TryExtractTrackId("id:4cOdK2wGLETKBW3PvgPWqT", out id) &&
                          id == "4cOdK2wGLETKBW3PvgPWqT" &&
                          SpotifyClient.TryExtractTrackId("id：4cOdK2wGLETKBW3PvgPWqT", out id) &&
                          id == "4cOdK2wGLETKBW3PvgPWqT",
                "spotify id: id: / id： 显式前缀提取");

            TestRun.Check(SpotifyClient.TryExtractTrackId("4cOdK2wGLETKBW3PvgPWqT", out id) &&
                          id == "4cOdK2wGLETKBW3PvgPWqT",
                "spotify id: 裸 22 位 Base62 曲目 ID 提取");

            TestRun.Check(!SpotifyClient.TryExtractTrackId("Abcdefghijklmnopqrstuv", out id) &&
                          !SpotifyClient.TryExtractTrackId("id:12345", out id) &&
                          !SpotifyClient.TryExtractTrackId("See You Again", out id),
                "spotify id: 拒绝纯字母 22 位词、过短 ID 与普通歌名");

            TestRun.Check(SpotifyClient.LooksLikeMalformedExplicitId("id:abc") &&
                          SpotifyClient.LooksLikeMalformedExplicitId("id：12345") &&
                          !SpotifyClient.LooksLikeMalformedExplicitId("id:4cOdK2wGLETKBW3PvgPWqT") &&
                          !SpotifyClient.LooksLikeMalformedExplicitId("Idol YOASOBI"),
                "spotify id: 畸形显式 id: 识别准确且不误伤 Idol 等正常歌名");

            var trackJson =
                "{\"name\":\"Blinding Lights\",\"uri\":\"spotify:track:0VjIjW4GlUZAMYd2vXMi3b\"," +
                "\"artists\":[{\"name\":\"The Weeknd\"}]}";
            var parsedTrack = SpotifyClient.ParseTrackResponse(trackJson);
            TestRun.Check(parsedTrack.Error.Length == 0 &&
                          parsedTrack.Name == "Blinding Lights" &&
                          parsedTrack.Artists == "The Weeknd" &&
                          parsedTrack.Uri == "spotify:track:0VjIjW4GlUZAMYd2vXMi3b",
                "spotify parse: 标准单曲 JSON 解析正确");

            var fallbackUriJson =
                "{\"name\":\"Shape of You\",\"id\":\"7qiZfU4dY1lWllzX7mPBI3\"," +
                "\"artists\":[{\"name\":\"Ed Sheeran\"}]}";
            var fallbackTrack = SpotifyClient.ParseTrackResponse(fallbackUriJson);
            TestRun.Check(fallbackTrack.Error.Length == 0 &&
                          fallbackTrack.Uri == "spotify:track:7qiZfU4dY1lWllzX7mPBI3",
                "spotify parse: 缺 uri 时从 22 位 id 回落生成 spotify:track URI");

            TestRun.Check(SpotifyClient.ParseTrackResponse("{\"name\":\"无URI\"}").Error.Length > 0 &&
                          SpotifyClient.ParseTrackResponse("坏JSON").Error.Length > 0,
                "spotify parse: 缺 URI / 坏 JSON 返回明确错误");

            var searchSingle =
                "{\"tracks\":{\"items\":[" +
                "{\"name\":\"Shape of You (Instrumental)\",\"uri\":\"spotify:track:1111111111111111111111\",\"artists\":[{\"name\":\"Karaoke\"}]}," +
                "{\"name\":\"Shape of You (Cover)\",\"uri\":\"spotify:track:2222222222222222222222\",\"artists\":[{\"name\":\"Someone\"}]}," +
                "{\"name\":\"Shape of You (DJ Remix)\",\"uri\":\"spotify:track:3333333333333333333333\",\"artists\":[{\"name\":\"DJ X\"}]}," +
                "{\"name\":\"Shape of You\",\"uri\":\"spotify:track:7qiZfU4dY1lWllzX7mPBI3\",\"artists\":[{\"name\":\"Ed Sheeran\"}]}" +
                "]}}";
            var bestSingle = SpotifyClient.PickBestSearchTrack("Shape of You", searchSingle);
            TestRun.Check(bestSingle.Error.Length == 0 && bestSingle.Uri == "spotify:track:7qiZfU4dY1lWllzX7mPBI3",
                "spotify rank: 单歌名压低伴奏/翻唱/Remix 并选中原版");

            var searchDual =
                "{\"tracks\":{\"items\":[" +
                "{\"name\":\"I Don't Care (Cover)\",\"uri\":\"spotify:track:4444444444444444444444\",\"artists\":[{\"name\":\"Random Guy\"}]}," +
                "{\"name\":\"I Don't Care\",\"uri\":\"spotify:track:6vV6E1pZ0Y3x1gZ7f7h7h7\",\"artists\":[{\"name\":\"Ed Sheeran\"},{\"name\":\"Justin Bieber\"}]}" +
                "]}}";
            var bestDual = SpotifyClient.PickBestSearchTrack("I don't care Ed Sheeran", searchDual);
            TestRun.Check(bestDual.Error.Length == 0 && bestDual.Uri == "spotify:track:6vV6E1pZ0Y3x1gZ7f7h7h7",
                "spotify rank: 英文多词歌名+歌手跳过排在第一的翻唱并命中原唱");

            var searchWrongArtist =
                "{\"tracks\":{\"items\":[" +
                "{\"name\":\"晴天\",\"uri\":\"spotify:track:5555555555555555555555\",\"artists\":[{\"name\":\"小红\"}]}," +
                "{\"name\":\"晴天 (Cover)\",\"uri\":\"spotify:track:6666666666666666666666\",\"artists\":[{\"name\":\"小明\"}]}" +
                "]}}";
            var rejected = SpotifyClient.PickBestSearchTrack("晴天 - 周杰伦", searchWrongArtist);
            TestRun.Check(rejected.Error.Length > 0 && rejected.Uri.Length == 0,
                "spotify rank: 显式指定歌手但结果全为其他歌手时返回错误不播错歌");

            TestRun.Check(SpotifyClient.PickBestSearchTrack("晴天", "{\"tracks\":{\"items\":[]}}").Error.Length > 0 &&
                          SpotifyClient.PickBestSearchTrack("晴天", "坏JSON").Error.Length > 0,
                "spotify rank: 空结果 / 坏 JSON 返回明确错误");

            // RA-H1 端到端：PickBestSearchTrack 对纯多词歌名 Bad Guy 返回 Billie Eilish 而非 Bad/Guy
            var badGuyJson =
                "{\"tracks\":{\"items\":[" +
                "{\"name\":\"Bad Guy\",\"uri\":\"spotify:track:0VjIjW4GlUZAMYd2vXMi3b\",\"artists\":[{\"name\":\"Billie Eilish\"}]}," +
                "{\"name\":\"Bad\",\"uri\":\"spotify:track:4cOdK2wGLETKBW3PvgPWqT\",\"artists\":[{\"name\":\"Guy\"}]}" +
                "]}}";
            var bestBadGuy = SpotifyClient.PickBestSearchTrack("Bad Guy", badGuyJson);
            TestRun.Check(bestBadGuy.Error.Length == 0 && bestBadGuy.Name == "Bad Guy" && bestBadGuy.Artists == "Billie Eilish" &&
                          bestBadGuy.Uri == "spotify:track:0VjIjW4GlUZAMYd2vXMi3b",
                "spotify rank: Bad Guy 端到端选回 Billie Eilish 原唱而非 Bad/Guy");

            // RB-L-2 / RA-L6：中英文句读、括号收尾及无 scheme 文案中段裸链接均可提取
            TestRun.Check(SpotifyClient.TryExtractTrackId("spotify:track:4cOdK2wGLETKBW3PvgPWqT。", out id) &&
                          id == "4cOdK2wGLETKBW3PvgPWqT" &&
                          SpotifyClient.TryExtractTrackId("（https://open.spotify.com/track/4cOdK2wGLETKBW3PvgPWqT）", out id) &&
                          id == "4cOdK2wGLETKBW3PvgPWqT" &&
                          SpotifyClient.TryExtractTrackId("分享 open.spotify.com/track/4cOdK2wGLETKBW3PvgPWqT 求播", out id) &&
                          id == "4cOdK2wGLETKBW3PvgPWqT",
                "spotify id: 支持中文句读/括号收尾与无 scheme 裸链接在文案中段提取");

            TestRun.Check(!SpotifyClient.TryExtractTrackId("https://fooopen.spotify.com/track/4cOdK2wGLETKBW3PvgPWqT", out id) &&
                          !SpotifyClient.TryExtractTrackId("https://open.spotify.com/track/4cOdK2wGLETKBW3PvgPWqTx", out id),
                "spotify id: 拒绝拼接伪域名与 23 位超长 ID");

            // RC-M1 / RB-M-1 / RB-L-3：TryParseSpotifyQuery 入口层（含点歌 spotify:track: 回拼、sp:track:、全角冒号、自定义触发词）
            string q;
            TestRun.Check(SpotifyClient.TryParseSpotifyQuery("点歌 spotify:track:4cOdK2wGLETKBW3PvgPWqT", out q) &&
                          q == "spotify:track:4cOdK2wGLETKBW3PvgPWqT" &&
                          SpotifyClient.TryExtractTrackId(q, out id) && id == "4cOdK2wGLETKBW3PvgPWqT",
                "spotify 入口: 点歌 spotify:track:<id> 不再被前缀吃掉 spotify:");

            TestRun.Check(SpotifyClient.TryParseSpotifyQuery("点歌 spotify：track：4cOdK2wGLETKBW3PvgPWqT", out q) &&
                          q == "spotify:track:4cOdK2wGLETKBW3PvgPWqT" &&
                          SpotifyClient.TryParseSpotifyQuery("点歌 sp:track:4cOdK2wGLETKBW3PvgPWqT", out q) &&
                          q == "spotify:track:4cOdK2wGLETKBW3PvgPWqT" &&
                          SpotifyClient.TryParseSpotifyQuery("点歌 sp：track:4cOdK2wGLETKBW3PvgPWqT", out q) &&
                          q == "spotify:track:4cOdK2wGLETKBW3PvgPWqT",
                "spotify 入口: 全角冒号与 sp:track: 前缀均正确还原 Spotify URI");

            TestRun.Check(SpotifyClient.TryParseSpotifyQuery("點歌 spotify:track:4cOdK2wGLETKBW3PvgPWqT", out q) &&
                          q == "spotify:track:4cOdK2wGLETKBW3PvgPWqT" &&
                          SpotifyClient.TryParseSpotifyQuery("點歌 https://open.spotify.com/track/4cOdK2wGLETKBW3PvgPWqT", out q) &&
                          q == "https://open.spotify.com/track/4cOdK2wGLETKBW3PvgPWqT",
                "spotify 入口: 繁体點歌后贴 URI / URL 正确识别");

            TestRun.Check(SpotifyClient.TryParseSpotifyQuery("点歌 sp 起风了", out q) && q == "起风了" &&
                          !SpotifyClient.TryExtractTrackId(q, out id) &&
                          SpotifyClient.TryParseSpotifyQuery("点歌 sp 4cOdK2wGLETKBW3PvgPWqT", out q) &&
                          q == "4cOdK2wGLETKBW3PvgPWqT" &&
                          SpotifyClient.TryParseSpotifyQuery("sp id:4cOdK2wGLETKBW3PvgPWqT", out q) &&
                          q == "id:4cOdK2wGLETKBW3PvgPWqT" &&
                          !SpotifyClient.TryParseSpotifyQuery("点歌 spotify:", out q) &&
                          !SpotifyClient.TryParseSpotifyQuery("点歌 晴天", out q),
                "spotify 入口: sp 关键词/裸 ID/id: 保持原有语义且不误触普通点歌");

            var prevCmds = SongRequestParser.ActiveCommands;
            try
            {
                RequestCommandConfig customCfg;
                string cfgErr;
                TestRun.Check(RequestCommandConfig.Validate("听歌", new System.Collections.Generic.List<string> { "来一首" }, out customCfg, out cfgErr),
                    "spotify 入口: 自定义触发词配置校验通过");
                SongRequestParser.ActiveCommands = customCfg;
                TestRun.Check(SpotifyClient.TryParseSpotifyQuery("听歌 https://open.spotify.com/track/4cOdK2wGLETKBW3PvgPWqT", out q) &&
                              SpotifyClient.TryExtractTrackId(q, out id) && id == "4cOdK2wGLETKBW3PvgPWqT" &&
                              SpotifyClient.TryParseSpotifyQuery("来一首 spotify:track:4cOdK2wGLETKBW3PvgPWqT", out q) &&
                              q == "spotify:track:4cOdK2wGLETKBW3PvgPWqT",
                    "spotify 入口: 自定义主触发词与别名后贴 URL/URI 正确识别");
            }
            finally
            {
                SongRequestParser.ActiveCommands = prevCmds;
            }

            // 重叠别名极端前缀（RB-L-3）：continue 不提前 break 漏配更长匹配路径
            TestRun.Check(SpotifyClient.DescribeTrackStatusError(404, "").Contains("Track ID") &&
                          SpotifyClient.DescribeTrackStatusError(429, "").Contains("稍后再试") &&
                          SpotifyClient.DescribeTrackStatusError(0, "").Contains("网络") &&
                          SpotifyClient.DescribeTrackStatusError(500, "{}").Contains("500"),
                "spotify 错误文案: 404/429/网络异常返回友好中文提示");
            TestRun.Check(SpotifyClient.PickBestSearchTrack("晴天", "{\"tracks\":{\"items\":[]}}").Error.Length > 0 &&
                          SpotifyClient.PickBestSearchTrack("晴天", "坏JSON").Error.Length > 0,
                "spotify rank: 空结果 / 坏 JSON 返回明确错误");
        }
    }
}
