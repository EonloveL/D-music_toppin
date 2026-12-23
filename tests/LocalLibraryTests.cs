using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace MusicToppin.Tests
{
    internal static class LocalLibraryTests
    {
        public static void Run()
        {
            TestRun.Section("T-112 本地音乐曲库、匹配、模式矩阵与流安全");

            // 1) 文件名解析
            string t, a;
            LocalAudioTags.ParseFileName("周杰伦 - 晴天", out t, out a);
            TestRun.Check(t == "晴天" && a == "周杰伦", "filename: 歌手 - 歌名");

            LocalAudioTags.ParseFileName("林俊杰 － 江南", out t, out a);
            TestRun.Check(t == "江南" && a == "林俊杰", "filename: 全角破折号分隔");

            LocalAudioTags.ParseFileName("OnlyTitle", out t, out a);
            TestRun.Check(t == "OnlyTitle" && a == "", "filename: 无分隔符时整段作歌名");

            // 2) 白名单扩展名
            TestRun.Check(LocalLibrary.IsSupportedExtension("a.mp3"), "ext: mp3 supported");
            TestRun.Check(LocalLibrary.IsSupportedExtension("a.FLAC"), "ext: flac case-insensitive");
            TestRun.Check(LocalLibrary.IsSupportedExtension("a.wav"), "ext: wav supported");
            TestRun.Check(LocalLibrary.IsSupportedExtension("a.m4a"), "ext: m4a supported");
            TestRun.Check(!LocalLibrary.IsSupportedExtension("a.wma"), "ext: wma rejected");
            TestRun.Check(!LocalLibrary.IsSupportedExtension("a.ape"), "ext: ape rejected");

            // 3) 指令解析防误触
            SongRequest req;
            TestRun.Check(SongRequestParser.TryParse("点歌 local 晴天", "u", 1, out req) && req.Source == SongSource.Local && req.Query == "晴天",
                "parse: 点歌 local 晴天");
            TestRun.Check(SongRequestParser.TryParse("点歌 本地 晴天", "u", 1, out req) && req.Source == SongSource.Local && req.Query == "晴天",
                "parse: 点歌 本地 晴天");
            TestRun.Check(SongRequestParser.TryParse("点歌 LOCAL:晴天", "u", 1, out req) && req.Source == SongSource.Local && req.Query == "晴天",
                "parse: 点歌 LOCAL:晴天 冒号紧贴");
            TestRun.Check(SongRequestParser.TryParse("点歌 local：晴天", "u", 1, out req) && req.Source == SongSource.Local && req.Query == "晴天",
                "parse: 点歌 local：晴天 中文冒号紧贴");
            TestRun.Check(SongRequestParser.TryParse("点歌 本地：晴天", "u", 1, out req) && req.Source == SongSource.Local && req.Query == "晴天",
                "parse: 点歌 本地：晴天 中文冒号紧贴");
            TestRun.Check(SongRequestParser.TryParse("点歌 LOCAL 晴天", "u", 1, out req) && req.Source == SongSource.Local && req.Query == "晴天",
                "parse: 点歌 LOCAL 晴天");
            TestRun.Check(!SongRequestParser.TryParse("local 是什么意思", "u", 1, out req),
                "parse: 裸 local 英文闲聊不触发");
            TestRun.Check(!SongRequestParser.TryParse("点歌 local：", "u", 1, out req),
                "parse: 点歌 local： 空内容不当作关键词 local 去搜");
            TestRun.Check(!SongRequestParser.TryParse("本地 天气不错", "u", 1, out req),
                "parse: 裸 本地 不触发");

            // 4) 队列平台显示与热更新持久化往返
            var localItem = new QueueItem { Request = new SongRequest { Source = SongSource.Local, Query = "晴天", Requester = "A" } };
            TestRun.Check(localItem.Platform == "本地", "queue: Platform 显示 本地");
            var encoded = QueuePersistence.Encode(new[] { localItem.Request }, DateTime.UtcNow);
            var decoded = QueuePersistence.Decode(encoded);
            TestRun.Check(decoded != null && decoded.Requests.Count == 1 && decoded.Requests[0].Source == SongSource.Local && decoded.Requests[0].Query == "晴天",
                "persistence: SongSource.Local round-trip");

            // 5) 匹配打分与防错配
            var lib = new LocalLibrary();
            lib.ReplaceAll(new List<LocalTrack>
            {
                new LocalTrack { Id = "aaa111", Path = @"C:\m\晴天娃娃.mp3", Title = "晴天娃娃", Artist = "歌手X", Folder = @"C:\m" },
                new LocalTrack { Id = "bbb222", Path = @"C:\m\晴天 (Live).mp3", Title = "晴天 (Live)", Artist = "周杰伦", Folder = @"C:\m" },
                new LocalTrack { Id = "ccc333", Path = @"C:\m\晴天.mp3", Title = "晴天", Artist = "周杰伦", Folder = @"C:\m" },
                new LocalTrack { Id = "ddd444", Path = @"C:\m\晴天-女声.mp3", Title = "晴天", Artist = "女声翻唱", Folder = @"C:\m" }
            });
            var m1 = lib.FindBestMatch("晴天");
            TestRun.Check(m1 != null && m1.Title == "晴天", "match: 优先原曲 晴天 而非 Live/晴天娃娃");
            var m2 = lib.FindBestMatch("晴天 女声翻唱");
            TestRun.Check(m2 != null && m2.Id == "ddd444", "match: 歌手信息消歧同名歌");
            var m3 = lib.FindBestMatch("周杰伦 晴天");
            TestRun.Check(m3 != null && m3.Id == "ccc333", "match: 歌手在前 歌名在后");

            var onlyDoll = new LocalLibrary();
            onlyDoll.ReplaceAll(new List<LocalTrack>
            {
                new LocalTrack { Id = "x1", Path = @"C:\m\晴天娃娃.mp3", Title = "晴天娃娃", Artist = "歌手X", Folder = @"C:\m" }
            });
            TestRun.Check(onlyDoll.FindBestMatch("晴天") == null, "match: 只有晴天娃娃时绝不误配晴天");
            onlyDoll.ReplaceAll(new List<LocalTrack>
            {
                new LocalTrack { Id = "x2", Path = @"C:\m\晴天 (Live).mp3", Title = "晴天 (Live)", Artist = "周杰伦", Folder = @"C:\m" }
            });
            var liveFallback = onlyDoll.FindBestMatch("晴天");
            TestRun.Check(liveFallback != null && liveFallback.Id == "x2", "match: 无原曲时可退选 晴天 (Live)");
            var liveExplicit = onlyDoll.FindBestMatch("晴天 Live");
            TestRun.Check(liveExplicit != null && liveExplicit.Id == "x2", "match: 无括号查询 晴天 Live 命中括号版本");

            // 伴奏过滤回归：观众没明确点伴奏时绝不把无人声伴奏兜底播出去
            onlyDoll.ReplaceAll(new List<LocalTrack>
            {
                new LocalTrack { Id = "inst1", Path = @"C:\m\晴天 (伴奏).mp3", Title = "晴天 (伴奏)", Artist = "伴奏库", Folder = @"C:\m" },
                new LocalTrack { Id = "inst2", Path = @"C:\m\晴天 (Instrumental).mp3", Title = "晴天 (Instrumental)", Artist = "伴奏库", Folder = @"C:\m" }
            });
            TestRun.Check(onlyDoll.FindBestMatch("晴天") == null, "match: 只有伴奏时绝不把伴奏当晴天原曲播放");
            var explicitInst = onlyDoll.FindBestMatch("晴天 伴奏");
            TestRun.Check(explicitInst != null && explicitInst.Id == "inst1", "match: 观众明确点伴奏时可匹配 (伴奏)");

            // 本地 .lrc 行首缩进与歌词 key 不含磁盘路径回归
            var lrcTmpDir = Path.Combine(Path.GetTempPath(), "mt-lrc-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(lrcTmpDir);
                var wavPath = Path.Combine(lrcTmpDir, "歌手 - 晴天.wav");
                File.WriteAllBytes(wavPath, new byte[] { 0x52, 0x49, 0x46, 0x46 });
                var lrcPath = Path.ChangeExtension(wavPath, ".lrc");
                File.WriteAllText(lrcPath, "  [00:00.50]第一句缩进\r\n\t[00:01.50]第二句Tab缩进\r\n", Encoding.GetEncoding(936));
                var localLines = LyricsParser.LoadLocalLrc(wavPath);
                TestRun.Check(localLines.Count == 2 && localLines[0].Text == "第一句缩进" && localLines[1].Text == "第二句Tab缩进",
                    "local lrc: 行首空格/Tab 缩进与 GBK 编码正确解析");
                LyricsService.SetLocalLyrics(wavPath, "晴天", "歌手");
                var snap = LyricsService.Snapshot();
                TestRun.Check(snap.Lines.Count == 2 && snap.Key.StartsWith("local:", StringComparison.Ordinal) && snap.Key.IndexOf(":\\", StringComparison.Ordinal) < 0 && snap.Key.Length < 40,
                    "local lrc: /lyrics/state key 为哈希指纹不泄露绝对路径");
            }
            finally
            {
                LyricsService.Clear();
                try { Directory.Delete(lrcTmpDir, true); } catch { }
            }

            // 6) 三种模式 + 显式平台兜底开关 + BV 不受拦截
            var prevLib = SongResolvers.LocalLibrary;
            var prevUrl = SongResolvers.LocalUrlProvider;
            var prevMode = SongResolvers.LocalMode;
            var prevExp = SongResolvers.LocalFallbackExplicitPlatform;
            var prevNe = SongResolvers.OnlineNeteaseResolver;
            var prevQq = SongResolvers.OnlineQQResolver;
            try
            {
                SongResolvers.LocalLibrary = lib;
                SongResolvers.LocalUrlProvider = tr => "http://127.0.0.1:4760/local/" + tr.Id;
                var onlineHit = new ResolvedSong { Title = "晴天", Artist = "周杰伦", AudioUrl = "https://example.com/1.mp3", SourceLabel = "网易云" };
                SongResolvers.OnlineNeteaseResolver = _ => onlineHit;
                SongResolvers.OnlineQQResolver = _ => null;

                // 模式 0：在线成功不抢本地
                SongResolvers.LocalMode = 0;
                SongResolvers.LocalFallbackExplicitPlatform = false;
                var r0 = SongResolvers.Resolve(new SongRequest { Source = SongSource.Auto, Query = "晴天" });
                TestRun.Check(r0 != null && r0.SourceLabel == "网易云", "mode0: 在线成功优先在线");

                // 模式 0：在线全失败时本地兜底
                SongResolvers.OnlineNeteaseResolver = _ => null;
                var r0fb = SongResolvers.Resolve(new SongRequest { Source = SongSource.Auto, Query = "晴天" });
                TestRun.Check(r0fb != null && r0fb.SourceLabel == "本地" && r0fb.TrackId == m1.Id, "mode0: 在线失败兜底本地");

                // 模式 0：显式 wy 失败且开关关 → 不兜底；开 → 兜底
                var rExpOff = SongResolvers.Resolve(new SongRequest { Source = SongSource.Netease, Query = "晴天" });
                TestRun.Check(rExpOff == null, "mode0: 指定平台默认不兜底本地");
                SongResolvers.LocalFallbackExplicitPlatform = true;
                var rExpOn = SongResolvers.Resolve(new SongRequest { Source = SongSource.Netease, Query = "晴天" });
                TestRun.Check(rExpOn != null && rExpOn.SourceLabel == "本地", "mode0: 开启开关后指定平台失败兜底本地");

                // 模式 1：本地优先
                SongResolvers.LocalMode = 1;
                SongResolvers.OnlineNeteaseResolver = _ => onlineHit;
                var r1 = SongResolvers.Resolve(new SongRequest { Source = SongSource.Auto, Query = "晴天" });
                TestRun.Check(r1 != null && r1.SourceLabel == "本地", "mode1: Auto 优先本地");
                var r1Miss = SongResolvers.Resolve(new SongRequest { Source = SongSource.Auto, Query = "不存在的歌" });
                TestRun.Check(r1Miss != null && r1Miss.SourceLabel == "网易云", "mode1: 本地没有回退在线");

                // 模式 2：仅用本地
                SongResolvers.LocalMode = 2;
                var r2Miss = SongResolvers.Resolve(new SongRequest { Source = SongSource.Netease, Query = "不存在的歌" });
                TestRun.Check(r2Miss == null, "mode2: 仅用本地时忽略平台偏好且不联网");
                var r2Hit = SongResolvers.Resolve(new SongRequest { Source = SongSource.QQ, Query = "晴天" });
                TestRun.Check(r2Hit != null && r2Hit.SourceLabel == "本地", "mode2: 仅用本地命中返回本地");

                // 显式 local 指令只查本地，不联网
                SongResolvers.LocalMode = 0;
                var rLocalMiss = SongResolvers.Resolve(new SongRequest { Source = SongSource.Local, Query = "不存在的歌" });
                TestRun.Check(rLocalMiss == null, "explicit local: 找不到时不走在线");
            }
            finally
            {
                SongResolvers.LocalLibrary = prevLib;
                SongResolvers.LocalUrlProvider = prevUrl;
                SongResolvers.LocalMode = prevMode;
                SongResolvers.LocalFallbackExplicitPlatform = prevExp;
                SongResolvers.OnlineNeteaseResolver = prevNe;
                SongResolvers.OnlineQQResolver = prevQq;
            }

            // 7) 临时目录扫描、ID3v2、GBK/UTF-8 .lrc 与逐字标签清洗、取消安全、索引持久化、移除目录
            var tmpDir = Path.Combine(Path.GetTempPath(), "mt-local-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpDir);
            try
            {
                var mp3Path = Path.Combine(tmpDir, "歌手A - 测试歌.mp3");
                WriteFakeId3v2Mp3(mp3Path, "内嵌歌名", "内嵌歌手");
                var wmaPath = Path.Combine(tmpDir, "忽略我.wma");
                File.WriteAllBytes(wmaPath, new byte[] { 1, 2, 3, 4 });

                var subDir = Path.Combine(tmpDir, "sub");
                Directory.CreateDirectory(subDir);
                var wavPath = Path.Combine(subDir, "Jay - 简单爱.wav");
                File.WriteAllBytes(wavPath, new byte[] { 0x52, 0x49, 0x46, 0x46 });

                var scanLib = new LocalLibrary();
                var count = scanLib.ScanNow(new[] { tmpDir }, true, CancellationToken.None);
                TestRun.Check(count == 2, "scan: 包含子目录且忽略 .wma");
                var hitTag = scanLib.FindBestMatch("内嵌歌名");
                TestRun.Check(hitTag != null && hitTag.Artist == "内嵌歌手", "scan: 优先读取 ID3v2 内嵌 UTF-8 标签");

                var indexFile = Path.Combine(tmpDir, "idx.tsv");
                scanLib.SaveIndex(indexFile);
                var loadedLib = new LocalLibrary();
                TestRun.Check(loadedLib.LoadIndex(indexFile) == 2, "index: Save/Load round-trip");

                // 移除目录立即移出索引
                var pruned = loadedLib.RemoveFolder(tmpDir);
                TestRun.Check(pruned == 2 && loadedLib.Count == 0, "library: RemoveFolder 立即移出索引且不删文件");
                TestRun.Check(File.Exists(mp3Path), "library: RemoveFolder 绝不删除磁盘文件");

                // 取消扫描保留上一份索引
                var cts = new CancellationTokenSource();
                cts.Cancel();
                var threw = false;
                try { scanLib.ScanNow(new[] { tmpDir }, true, cts.Token); }
                catch (OperationCanceledException) { threw = true; }
                TestRun.Check(threw && scanLib.Count == 2, "scan: 取消后抛出且保留上一份完整索引");

                // GBK .lrc + 增强型逐字标签清洗
                var lrcPath = Path.ChangeExtension(mp3Path, ".lrc");
                var gbk = Encoding.GetEncoding(936);
                File.WriteAllBytes(lrcPath, gbk.GetBytes("[00:01.00]<00:01.00>你好<00:01.50>世界\r\n[00:05.00]第二行歌词"));
                var lrcLines = LyricsParser.LoadLocalLrc(mp3Path);
                TestRun.Check(lrcLines.Count == 2 && lrcLines[0].Text == "你好世界" && lrcLines[1].Text == "第二行歌词",
                    "lrc: GBK 解码与逐字标签清洗");

                // SetLocalLyrics 切到无 .lrc 立即清空
                LyricsService.SetLocalLyrics(mp3Path, "内嵌歌名", "内嵌歌手");
                TestRun.Check(LyricsService.Snapshot().Lines.Count == 2, "lyrics: 本地有 .lrc 立即加载");
                LyricsService.SetLocalLyrics(wavPath, "简单爱", "Jay");
                TestRun.Check(LyricsService.Snapshot().Lines.Count == 0, "lyrics: 切到无 .lrc 立即清空");
                LyricsService.Clear();

                // 8) LocalAudioServer 安全校验与 Range 解析 + 真实 HTTP 流字节校验
                TestRun.Check(LocalAudioServer.IsAllowedHost("127.0.0.1:4760"), "server: 127.0.0.1 allowed");
                TestRun.Check(LocalAudioServer.IsAllowedHost("localhost:4760"), "server: localhost allowed");
                TestRun.Check(!LocalAudioServer.IsAllowedHost("evil.com"), "server: external host rejected");
                TestRun.Check(!LocalAudioServer.IsValidTrackIdToken("../secret"), "server: traversal rejected");
                TestRun.Check(!LocalAudioServer.IsValidTrackIdToken("a/b"), "server: slash rejected");
                TestRun.Check(LocalAudioServer.IsValidTrackIdToken("0123abcdef"), "server: hex id allowed");

                var rNone = LocalAudioServer.ParseRange(null, 100);
                TestRun.Check(!rNone.Valid, "range: empty header -> 200");
                var rOk = LocalAudioServer.ParseRange("bytes=10-19", 100);
                TestRun.Check(rOk.Valid && rOk.Satisfiable && rOk.Start == 10 && rOk.End == 19, "range: valid 10-19");
                var rBad = LocalAudioServer.ParseRange("bytes=200-300", 100);
                TestRun.Check(rBad.Valid && !rBad.Satisfiable, "range: out of bounds -> 416");

                using (var srv = new LocalAudioServer(scanLib))
                {
                    var url = srv.UrlForTrack(hitTag.Id);
                    TestRun.Check(url.StartsWith("http://127.0.0.1:"), "server: loopback URL generated");

                    if (url.Length > 0)
                    {
                        // 正常 206 Range 请求
                        var httpReq = (HttpWebRequest)WebRequest.Create(url);
                        httpReq.AddRange(0, 9);
                        using (var httpRes = (HttpWebResponse)httpReq.GetResponse())
                        {
                            var buf = new byte[10];
                            var got = httpRes.GetResponseStream().Read(buf, 0, 10);
                            TestRun.Check(httpRes.StatusCode == HttpStatusCode.PartialContent && got == 10 && buf[0] == 'I' && buf[1] == 'D' && buf[2] == '3',
                                "server: HTTP 206 Range 返回正确字节");
                        }

                        // 路径越界拒绝
                        var badUrl = "http://127.0.0.1:" + srv.Port + "/local/..%2Fsecret";
                        var badStatus = 0;
                        try
                        {
                            var badReq = (HttpWebRequest)WebRequest.Create(badUrl);
                            using (badReq.GetResponse()) { }
                        }
                        catch (WebException wex)
                        {
                            var r = wex.Response as HttpWebResponse;
                            if (r != null) badStatus = (int)r.StatusCode;
                        }
                        TestRun.Check(badStatus == 403 || badStatus == 404, "server: path traversal rejected over HTTP (" + badStatus + ")");
                    }
                }
            }
            finally
            {
                try { Directory.Delete(tmpDir, true); } catch { }
            }
        }

        private static void WriteFakeId3v2Mp3(string path, string title, string artist)
        {
            var titleBytes = Encoding.UTF8.GetBytes(title);
            var artistBytes = Encoding.UTF8.GetBytes(artist);
            using (var ms = new MemoryStream())
            {
                // ID3v2.3 header placeholder
                ms.Write(new byte[] { (byte)'I', (byte)'D', (byte)'3', 3, 0, 0, 0, 0, 0, 0 }, 0, 10);
                WriteFrame(ms, "TIT2", titleBytes);
                WriteFrame(ms, "TPE1", artistBytes);
                var tagSize = (int)ms.Length - 10;
                var data = ms.ToArray();
                data[6] = (byte)((tagSize >> 21) & 0x7F);
                data[7] = (byte)((tagSize >> 14) & 0x7F);
                data[8] = (byte)((tagSize >> 7) & 0x7F);
                data[9] = (byte)(tagSize & 0x7F);
                File.WriteAllBytes(path, data);
            }
        }

        private static void WriteFrame(MemoryStream ms, string id, byte[] utf8)
        {
            var idBytes = Encoding.ASCII.GetBytes(id);
            var len = utf8.Length + 1;
            ms.Write(idBytes, 0, 4);
            ms.WriteByte((byte)((len >> 24) & 0xFF));
            ms.WriteByte((byte)((len >> 16) & 0xFF));
            ms.WriteByte((byte)((len >> 8) & 0xFF));
            ms.WriteByte((byte)(len & 0xFF));
            ms.WriteByte(0); ms.WriteByte(0); // flags
            ms.WriteByte(3); // UTF-8
            ms.Write(utf8, 0, utf8.Length);
        }
    }
}
