using System;

namespace MusicToppin.Tests
{
    /// <summary>QQ 音乐（S3）的搜索 / vkey / uin 解析。纯离线。</summary>
    internal static class QQMusicTests
    {
        public static void Run()
        {
            TestRun.Section("QQ 音乐解析");

            var searchJson =
                "{\"code\":0,\"data\":{\"song\":{\"curnum\":2,\"list\":[" +
                "{\"songmid\":\"0004jPDk2eB2dt\",\"songname\":\"起风了 (旧版)\",\"interval\":312," +
                "\"singer\":[{\"name\":\"买辣椒也用券\"}],\"albumname\":\"起风了\"}," +
                "{\"songmid\":\"002w57E00BGzXn\",\"songname\":\"起风了\",\"interval\":311," +
                "\"singer\":[{\"name\":\"周深\"},{\"name\":\"买辣椒也用券\"}]}" +
                "]}}}";

            var songs = QQMusic.ParseSearch(searchJson);
            TestRun.Check(songs.Count == 2, "搜索：两条候选");
            TestRun.Check(songs[0].Mid == "0004jPDk2eB2dt" && songs[0].Name == "起风了 (旧版)", "搜索：mid / 歌名");
            TestRun.Check(songs[0].Artist == "买辣椒也用券", "搜索：歌手");
            TestRun.Check(songs[1].Artist == "周深 / 买辣椒也用券", "搜索：多歌手拼接");
            TestRun.Check(Math.Abs(songs[0].Duration.TotalSeconds - 312) < 0.01, "搜索：时长（秒）");

            TestRun.Check(QQMusic.ParseSearch("{\"code\":0,\"data\":{}}").Count == 0, "搜索：空数据");
            TestRun.Check(QQMusic.ParseSearch(null).Count == 0, "搜索：null");
            TestRun.Check(QQMusic.ParseSearch("坏数据").Count == 0, "搜索：坏 JSON");

            var lyricJsonp = "MusicJsonCallback({\"retcode\":0,\"lyric\":\"[ti&#58;起风了]&#10;[00&#58;00.00]起风了&#32;-&#32;买辣椒也用券&#10;[00&#58;06.42]词：米果\"})";
            var lyric = QQMusic.ParseLyricResponse(lyricJsonp);
            TestRun.Check(lyric != null && lyric.Contains("[ti:起风了]") && lyric.Contains("\n[00:06.42]词：米果"), "歌词：JSONP + HTML 转义");
            TestRun.Check(QQMusic.ParseLyricResponse("") == null, "歌词：空响应");
            TestRun.Check(QQMusic.ParseLyricResponse("no json here") == null, "歌词：非 JSON");

            var vkeyJson =
                "{\"code\":0,\"req_0\":{\"code\":0,\"data\":{" +
                "\"sip\":[\"https://isure.stream.qqmusic.qq.com/\"]," +
                "\"midurlinfo\":[{\"songmid\":\"0004jPDk2eB2dt\",\"filename\":\"C400xxx.m4a\"," +
                "\"purl\":\"M500xxx.mp3?vkey=ABC&guid=1\",\"result\":0}]}}}";

            TestRun.Check(
                QQMusic.ParseVkey(vkeyJson) == "https://isure.stream.qqmusic.qq.com/M500xxx.mp3?vkey=ABC&guid=1",
                "取流：sip + purl");

            var noSipJson =
                "{\"code\":0,\"req_0\":{\"code\":0,\"data\":{\"midurlinfo\":[{\"purl\":\"M500x.mp3\"}]}}}";
            TestRun.Check(QQMusic.ParseVkey(noSipJson) == "https://ws.stream.qqmusic.qq.com/M500x.mp3", "取流：默认 CDN 前缀");

            var noPurJson =
                "{\"code\":0,\"req_0\":{\"code\":0,\"data\":{\"sip\":[\"https://isure.stream.qqmusic.qq.com/\"]," +
                "\"midurlinfo\":[{\"purl\":\"\",\"result\":0}]}}}";
            TestRun.Check(QQMusic.ParseVkey(noPurJson) == null, "取流：空 purl → null");

            TestRun.Check(QQMusic.ParseVkey("{\"req_0\":{\"code\":1000}}") == null, "取流：未登录 code=1000 → null");

            TestRun.Check(QQMusic.NormalizeUin("o0123456789") == "0123456789", "uin：去掉 o 前缀");
            TestRun.Check(QQMusic.NormalizeUin("123456") == "123456", "uin：纯数字");
            TestRun.Check(QQMusic.NormalizeUin("o0abc") == "", "uin：非数字返回空");
            TestRun.Check(QQMusic.NormalizeUin("") == "", "uin：空串");

            var playlistJson =
                "{\"cdlist\":[{\"dissname\":\"默认歌单\",\"songlist\":[" +
                "{\"songmid\":\"0004jPDk2eB2dt\",\"songname\":\"起风了\",\"interval\":312,\"singer\":[{\"name\":\"买辣椒也用券\"}]}," +
                "{\"songmid\":\"002w57E00BGzXn\",\"songname\":\"群青\",\"interval\":264,\"singer\":[{\"name\":\"YOASOBI\"}]}" +
                "]}]}";
            var playlist = QQMusic.ParsePlaylist(playlistJson, "12345");
            TestRun.Check(playlist != null && playlist.Name == "默认歌单", "歌单：名称");
            TestRun.Check(playlist != null && playlist.Tracks.Count == 2, "歌单：曲目数");
            TestRun.Check(playlist != null && playlist.Tracks[0].Id == "0004jPDk2eB2dt" && playlist.Tracks[0].Title == "起风了", "歌单：曲目/ID");
            TestRun.Check(playlist != null && playlist.Tracks[1].Artist == "YOASOBI", "歌单：歌手");
            TestRun.Check(QQMusic.ParsePlaylist("{\"cdlist\":[{\"songlist\":[]}]}", "1") == null, "歌单：空");
            TestRun.Check(QQMusic.ParsePlaylist(null, "1") == null, "歌单：null");

            var detailMusicu =
                "{\"code\":0,\"req_0\":{\"code\":0,\"data\":{\"track_info\":{" +
                "\"mid\":\"0039MnYb0qxYhV\",\"name\":\"晴天\",\"interval\":269," +
                "\"singer\":[{\"name\":\"周杰伦\"}],\"album\":{\"mid\":\"000MkMni19ClKG\"}}}}}";
            var d1 = QQMusic.ParseSongDetail(detailMusicu);
            TestRun.Check(d1 != null && d1.Mid == "0039MnYb0qxYhV" && d1.Name == "晴天" &&
                          d1.Artist == "周杰伦" && Math.Abs(d1.Duration.TotalSeconds - 269) < 0.01 &&
                          d1.AlbumMid == "000MkMni19ClKG",
                "单曲详情：musicu.fcg track_info 解析正确");

            var detailSingle =
                "{\"code\":0,\"data\":[{\"songmid\":\"002w57E00BGzXn\",\"songname\":\"群青\",\"interval\":248," +
                "\"singer\":[{\"name\":\"YOASOBI\"}],\"albummid\":\"004abcXYZ\"}]}";
            var d2 = QQMusic.ParseSongDetail(detailSingle);
            TestRun.Check(d2 != null && d2.Mid == "002w57E00BGzXn" && d2.Name == "群青" &&
                          d2.Artist == "YOASOBI" && Math.Abs(d2.Duration.TotalSeconds - 248) < 0.01 &&
                          d2.AlbumMid == "004abcXYZ",
                "单曲详情：fcg_play_single_song data[0] 解析正确");

            TestRun.Check(QQMusic.ParseSongDetail("{}") == null &&
                          QQMusic.ParseSongDetail("{\"data\":[{\"songname\":\"无mid\"}]}") == null &&
                          QQMusic.ParseSongDetail("坏JSON") == null,
                "单曲详情：空/缺 mid/坏 JSON 返回 null");


            // RB-M-2 / RC-L1：反查详情失败时无 HintTitle 的普通 IsId 点歌绝不盲取 Vkey（空歌名绕过黑名单/时长上限），且有测试覆盖 LookupByIdOverride
            var prevOverride = QQMusic.LookupByIdOverride;
            try
            {
                QQMusic.LookupByIdOverride = token => null;
                TestRun.Check(QQMusic.Resolve(new SongRequest { Source = SongSource.QQ, IsId = true, Query = "0039MnYb0qxYhV" }) == null &&
                              QQMusic.Resolve(new SongRequest { Source = SongSource.QQ, IsId = true, Query = "102065756" }) == null &&
                              QQMusic.Resolve(new SongRequest { Source = SongSource.QQ, IsId = true, Query = "0039MnYb0qxYhV", HintTitle = "" }) == null,
                    "QQ IsId 反查失败: songmid 无 HintTitle 不盲取流直接返回 null（防绕过黑名单与时长上限）");

                QQMusic.LookupByIdOverride = token =>
                    new QQMusic.Candidate { Mid = token, Name = "", Duration = TimeSpan.Zero };
                TestRun.Check(QQMusic.LookupCandidate("0039MnYb0qxYhV") != null &&
                              QQMusic.LookupCandidate("0039MnYb0qxYhV").Mid == "0039MnYb0qxYhV",
                    "QQ LookupCandidate: LookupByIdOverride 测试钩子正确接管并传入 Trim 后 token");

                QQMusic.LookupByIdOverride = null;
                TestRun.Check(QQMusic.LookupCandidate("a!b") == null &&
                              QQMusic.LookupCandidate("中文mid!") == null &&
                              QQMusic.LookupCandidate("x-y") == null &&
                              QQMusic.LookupCandidate("mid\"inject") == null,
                    "QQ LookupCandidate: 非 ASCII 字母数字字符在发请求前被白名单纯本地拦截");
            }
            finally
            {
                QQMusic.LookupByIdOverride = prevOverride;
            }
            TestRun.Check(QQMusic.ParseSongDetail("{}") == null &&
                          QQMusic.ParseSongDetail("{\"data\":[{\"songname\":\"无mid\"}]}") == null &&
                          QQMusic.ParseSongDetail("坏JSON") == null,
                "单曲详情：空/缺 mid/坏 JSON 返回 null");
        }
    }
}
