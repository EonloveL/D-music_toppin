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
        }
    }
}
