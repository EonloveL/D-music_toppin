using System;
using System.Collections.Generic;

namespace MusicToppin.Tests
{
    /// <summary>搜索候选「歌名 + 歌手」重排与防错歌守卫离线测试。</summary>
    internal static class SongMatchRankerTests
    {
        private sealed class FakeSong
        {
            public string Id;
            public string Name;
            public string Artist;

            public FakeSong(string id, string name, string artist)
            {
                Id = id;
                Name = name;
                Artist = artist;
            }
        }

        private static List<FakeSong> Rank(string query, params FakeSong[] items)
        {
            return SongMatchRanker.Rank(query, items, s => s.Name, s => s.Artist);
        }

        public static void Run()
        {
            TestRun.Section("搜索重排与歌手防错匹配");

            // 1) 单歌名查询：压低伴奏 / 翻唱 / DJ / Live，优先原唱
            var singleRanked = Rank("起风了",
                new FakeSong("1", "起风了 (伴奏)", "群星"),
                new FakeSong("2", "起风了 (DJ热播版)", "DJ阿明"),
                new FakeSong("3", "起风了 (翻唱)", "小红"),
                new FakeSong("4", "起风了 (Live)", "周深"),
                new FakeSong("5", "起风了", "买辣椒也用券"));
            TestRun.Check(singleRanked.Count == 5 && singleRanked[0].Id == "5" && singleRanked[1].Id == "4" && singleRanked[4].Id == "1",
                "rank: 单歌名优先原唱并按 Live > 翻唱 > DJ > 伴奏 降权");

            // 2) 各种歌名+歌手写法
            var qSpace = Rank("晴天 周杰伦",
                new FakeSong("a", "晴天 (翻唱)", "小红"),
                new FakeSong("b", "晴天", "周杰伦"),
                new FakeSong("c", "晴天", "林俊杰"));
            TestRun.Check(qSpace.Count == 1 && qSpace[0].Id == "b",
                "rank: 歌名+歌手空格写法严格锁定命中歌手，过滤无关翻唱与其他歌手");

            var qReversed = Rank("周杰伦 晴天",
                new FakeSong("a", "晴天", "小红"),
                new FakeSong("b", "晴天", "周杰伦"));
            TestRun.Check(qReversed.Count == 1 && qReversed[0].Id == "b",
                "rank: 歌手+歌名倒序写法同样锁定命中歌手");

            var qDash = Rank("晴天 - 周杰伦",
                new FakeSong("a", "晴天 (女生版)", "阿甜"),
                new FakeSong("b", "晴天", "周杰伦"));
            TestRun.Check(qDash.Count == 1 && qDash[0].Id == "b",
                "rank: 歌名 - 歌手 显式分隔符锁定原唱");

            var qCompactDash = Rank("晴天-周杰伦",
                new FakeSong("a", "晴天", "阿甜"),
                new FakeSong("b", "晴天", "周杰伦"));
            TestRun.Check(qCompactDash.Count == 1 && qCompactDash[0].Id == "b",
                "rank: 紧凑无空格 晴天-周杰伦 锁定原唱");

            var qSlash = Rank("晴天 / 周杰伦",
                new FakeSong("a", "晴天", "阿甜"),
                new FakeSong("b", "晴天", "周杰伦"));
            TestRun.Check(qSlash.Count == 1 && qSlash[0].Id == "b",
                "rank: 斜杠分隔 晴天 / 周杰伦 锁定原唱");

            var qBy = Rank("晴天 by 周杰伦",
                new FakeSong("a", "晴天", "阿甜"),
                new FakeSong("b", "晴天", "周杰伦"));
            TestRun.Check(qBy.Count == 1 && qBy[0].Id == "b",
                "rank: by 分隔 晴天 by 周杰伦 锁定原唱");

            // 3) 括号内歌手别名识别
            var aliasRanked = Rank("起风了 买辣椒也用券",
                new FakeSong("a", "起风了 (Cover)", "路人甲"),
                new FakeSong("b", "起风了", "冯沁苑(买辣椒也用券)"));
            TestRun.Check(aliasRanked.Count == 1 && aliasRanked[0].Id == "b",
                "rank: 识别歌手括号内别名 冯沁苑(买辣椒也用券)");

            // 4) 英文多词歌名 + 歌手（含撇号缩写）与无歌手多词英文歌名
            var enDual = Rank("I don't care Ed Sheeran",
                new FakeSong("a", "I Don't Care (Cover)", "Random Guy"),
                new FakeSong("b", "I Don't Care", "Ed Sheeran / Justin Bieber"));
            TestRun.Check(enDual.Count == 1 && enDual[0].Id == "b",
                "rank: 多词英文歌名(含撇号)+歌手匹配正确");

            var enTitleOnly = Rank("See You Again",
                new FakeSong("a", "See You Again (Piano Cover)", "Someone"),
                new FakeSong("b", "See You Again", "Wiz Khalifa / Charlie Puth"));
            TestRun.Check(enTitleOnly.Count == 2 && enTitleOnly[0].Id == "b",
                "rank: 多词英文歌名无歌手时保留正常结果并优先原版");

            // 5) 严格防错歌：原唱排在 #0 但即使只命中歌手，也不能把 #1 无关翻唱留在候选里顺延播
            var strictGuard = Rank("晴天 周杰伦",
                new FakeSong("orig", "晴天", "周杰伦"),
                new FakeSong("cov", "晴天 (翻唱)", "小红"));
            TestRun.Check(strictGuard.Count == 1 && strictGuard[0].Id == "orig",
                "rank: 存在命中歌手的候选时绝不保留无关翻唱供失败顺延");

            // 6) 显式分隔符但完全无歌手命中 -> 返回空列表，触发 Auto 回退另一平台
            var missingExplicit = Rank("晴天 - 周杰伦",
                new FakeSong("a", "晴天", "小红"),
                new FakeSong("b", "晴天 (翻唱)", "小明"));
            TestRun.Check(missingExplicit.Count == 0,
                "rank: 显式「歌名 - 歌手」无任何歌手命中时返回空，避免播错歌");

            // 7) 空格分隔但目标歌手完全不在候选里 -> 过滤无关翻唱
            var missingSpace = Rank("晴天 周杰伦",
                new FakeSong("a", "晴天", "小红"),
                new FakeSong("b", "晴天 (DJ版)", "阿强"));
            TestRun.Check(missingSpace.Count == 0,
                "rank: 空格写法目标歌手完全缺失时过滤无关候选，避免播错歌");

            // 8) 用户主动要求 Live / 翻唱：不降权并优先返回对应版本
            var wantLive = Rank("起风了 Live",
                new FakeSong("studio", "起风了", "买辣椒也用券"),
                new FakeSong("live", "起风了 (Live)", "周深"));
            TestRun.Check(wantLive.Count >= 1 && wantLive[0].Id == "live",
                "rank: 用户主动搜 Live 时优先 Live 版");

            var wantCover = Rank("晴天 翻唱",
                new FakeSong("studio", "晴天", "周杰伦"),
                new FakeSong("cov", "晴天 (翻唱)", "小红"));
            TestRun.Check(wantCover.Count >= 1 && wantCover[0].Id == "cov",
                "rank: 用户主动搜翻唱时优先翻唱版");

            // 9) ASCII 词边界：Alive / Discover 不应被误伤成 live / cover
            var boundaryRanked = Rank("Alive",
                new FakeSong("a", "Alive (Instrumental)", "Krewella"),
                new FakeSong("b", "Alive", "Krewella"));
            TestRun.Check(boundaryRanked.Count == 2 && boundaryRanked[0].Id == "b",
                "rank: 歌名 Alive 不被误判为 live 版");

            var discoverRanked = Rank("Discover",
                new FakeSong("a", "Discover (DJ Remix)", "ArtistX"),
                new FakeSong("b", "Discover", "ArtistX"));
            TestRun.Check(discoverRanked.Count == 2 && discoverRanked[0].Id == "b",
                "rank: 歌名 Discover 不被误判为 cover 版");

            // 10) 英文连字符歌名不应被 CJK 紧凑横杠误拆
            var parsedLoFi = SongMatchRanker.ParseQuery("lo-fi");
            TestRun.Check(!parsedLoFi.HasExplicitSplit,
                "rank: 纯英文紧凑连字符词 lo-fi 不误拆为 歌名-歌手");

            // 11) RA-H1 回归：纯多词歌名不被局部切分猜歌手误删或顶掉原唱（整串精确歌名豁免且优先）
            var badGuy = Rank("Bad Guy",
                new FakeSong("bg-orig", "Bad Guy", "Billie Eilish"),
                new FakeSong("bg-badguy", "Bad", "Guy"),
                new FakeSong("bg-badgs", "Bad", "Guy Sebastian"));
            TestRun.Check(badGuy.Count >= 1 && badGuy[0].Id == "bg-orig",
                "rank 防误拆: Bad Guy 原唱不被 Bad/Guy 切分猜歌手删除且排第一");

            var purpleRain = Rank("Purple Rain",
                new FakeSong("pr-orig", "Purple Rain", "Prince"),
                new FakeSong("pr-part", "Purple", "Rain"));
            TestRun.Check(purpleRain.Count >= 1 && purpleRain[0].Id == "pr-orig",
                "rank 防误拆: Purple Rain 整串精确歌名优先于 Purple/Rain");

            var loFiRanked = Rank("lo-fi",
                new FakeSong("lf-orig", "lo-fi", "ArtistA"),
                new FakeSong("lf-part", "lo", "fi"));
            TestRun.Check(loFiRanked.Count >= 1 && loFiRanked[0].Id == "lf-orig",
                "rank 防误拆: lo-fi 整串精确歌名优先于 lo/fi");

            var standByMe = Rank("Stand by Me",
                new FakeSong("sb-orig", "Stand by Me", "Ben E. King"),
                new FakeSong("sb-part", "Stand", "Me"));
            TestRun.Check(standByMe.Count >= 1 && standByMe[0].Id == "sb-orig",
                "rank 防误拆: 含 by 的歌名 Stand by Me 不被按 by 分隔符误删");

            var cjkDashTitle = Rank("平凡-之路",
                new FakeSong("cjk-orig", "平凡-之路", "张三"),
                new FakeSong("cjk-part", "平凡", "之路"));
            TestRun.Check(cjkDashTitle.Count >= 1 && cjkDashTitle[0].Id == "cjk-orig",
                "rank 防误拆: 中文连字符歌名 平凡-之路 不被切分删掉原曲");

            // 12) RA-M1 简繁折叠：米津玄师 与 米津玄師 正常锁定原唱（显式与空格写法均不删成空）
            var s2tSpace = Rank("Lemon 米津玄师",
                new FakeSong("lemon-cover", "Lemon (Cover)", "路人"),
                new FakeSong("lemon-orig", "Lemon", "米津玄師"));
            TestRun.Check(s2tSpace.Count == 1 && s2tSpace[0].Id == "lemon-orig",
                "rank 简繁归一: Lemon 米津玄师 命中 米津玄師 原唱且不混入翻唱");

            var s2tExplicit = Rank("Lemon - 米津玄师",
                new FakeSong("lemon-cover", "Lemon (Cover)", "路人"),
                new FakeSong("lemon-orig", "Lemon", "米津玄師"));
            TestRun.Check(s2tExplicit.Count == 1 && s2tExplicit[0].Id == "lemon-orig",
                "rank 简繁归一: Lemon - 米津玄师 显式写法命中 米津玄師 原唱");

            // 13) RA-M2 版本词不当歌手名：搜「歌手 翻唱」不因「翻唱达人」串烧误判歌手命中而删掉真歌手候选
            var singerCover = Rank("周杰伦 翻唱",
                new FakeSong("medley", "周杰伦经典翻唱合集", "翻唱达人"),
                new FakeSong("jay", "晴天", "周杰伦"));
            TestRun.Check(singerCover.Exists(s => s.Id == "jay"),
                "rank 版本词不作歌手: 周杰伦 翻唱 不被翻唱达人串烧触发过滤删掉真周杰伦候选");

            // 歌手+版本意图：能命中歌手本人带 Live/翻唱 标记的作品时优先锁定
            var singerLiveLock = Rank("周杰伦 Live",
                new FakeSong("medley2", "周杰伦 Live 金曲串烧", "翻唱达人"),
                new FakeSong("jay-live", "晴天 (Live)", "周杰伦"));
            TestRun.Check(singerLiveLock.Count == 1 && singerLiveLock[0].Id == "jay-live",
                "rank 版本词不作歌手: 周杰伦 Live 优先锁定周杰伦本人 Live 作品并过滤串烧");

            // 14) RA-M3 版本标记只扫歌名不扫歌手名：DJ Okawari / DJ Snake 原唱不被 -90 降权
            var djOrig1 = Rank("Flower Dance",
                new FakeSong("fd-dj", "Flower Dance", "DJ Okawari"),
                new FakeSong("fd-other", "Flower Dance", "PianoLover"));
            TestRun.Check(djOrig1.Count == 2 && djOrig1[0].Id == "fd-dj",
                "rank 版本降权边界: DJ Okawari 艺名含 DJ 不被当作 DJ 版降权，原版排第一");

            var djOrig2 = Rank("Let Me Love You",
                new FakeSong("lm-dj", "Let Me Love You", "DJ Snake / Justin Bieber"),
                new FakeSong("lm-other", "Let Me Love You", "NonDjSinger"));
            TestRun.Check(djOrig2.Count == 2 && djOrig2[0].Id == "lm-dj",
                "rank 版本降权边界: DJ Snake / Justin Bieber 原版不被 DJ 艺名降权");

            // 艺人名带 DJ 但用户用空格查询歌手时，版本词守卫不误伤「DJ Okawari」作为歌手名
            var djArtistQuery = Rank("Flower Dance DJ Okawari",
                new FakeSong("fd-piano", "Flower Dance (Piano Cover)", "PianoLover"),
                new FakeSong("fd-dj", "Flower Dance", "DJ Okawari"));
            TestRun.Check(djArtistQuery.Count == 1 && djArtistQuery[0].Id == "fd-dj",
                "rank 版本词守卫不误伤: Flower Dance DJ Okawari 正确锁定 DJ Okawari 艺人");

            // 15) RA-M4 短拉丁艺人名不做子串误配：IU 不中 Liu、AK 不中 Make、AT 不中 feat；支持合唱 feat. 拆分
            var iuVsLiu = Rank("夜信 IU",
                new FakeSong("iu-orig", "夜信", "IU"),
                new FakeSong("liu-cover", "夜信", "Liu"));
            TestRun.Check(iuVsLiu.Count == 1 && iuVsLiu[0].Id == "iu-orig",
                "rank 短艺人名防子串: 夜信 IU 不把 Liu 当 IU 混入顺延池");

            var iuKoreanAliasOnly = Rank("夜信 IU",
                new FakeSong("iu-kr", "夜信", "아이유"),
                new FakeSong("liu-cover", "夜信", "Liu"));
            TestRun.Check(!iuKoreanAliasOnly.Exists(s => s.Id == "liu-cover"),
                "rank 短艺人名防子串: 夜信 IU 绝不因 Liu 子串误中而播出 Liu");

            var akVsMake = Rank("夜曲 AK",
                new FakeSong("make", "夜曲", "Make"),
                new FakeSong("ak", "夜曲", "AK"));
            TestRun.Check(akVsMake.Count == 1 && akVsMake[0].Id == "ak",
                "rank 短艺人名防子串: AK 不误中 Make");

            var featSplit = Rank("I Don't Care Justin Bieber",
                new FakeSong("cover", "I Don't Care (Cover)", "Someone"),
                new FakeSong("orig", "I Don't Care", "Ed Sheeran feat. Justin Bieber"));
            TestRun.Check(featSplit.Count == 1 && featSplit[0].Id == "orig",
                "rank 合唱拆分: feat. 分隔的合作歌手能被独立识别命中");

            // 16) RA-L5 幂等性与无空格版本词：Rank(Rank(x)) 顺序与首次完全一致；不依赖位置分数
            var idemPool = new[]
            {
                new FakeSong("i1", "abcdefgaa", "X1"),
                new FakeSong("i2", "abcdefga", "X2"),
                new FakeSong("i3", "abcdefg", "X3"),
                new FakeSong("i4", "abcdefgaaa", "X4"),
                new FakeSong("i5", "abcdefg (Live)", "X5"),
                new FakeSong("i6", "abcdefg (翻唱)", "X6"),
                new FakeSong("i7", "abcdefgabc", "X7"),
                new FakeSong("i8", "abcdefgabcd", "X8"),
                new FakeSong("i9", "abcdefgabcde", "X9"),
                new FakeSong("i10", "abcdefgabcdef", "X10"),
                new FakeSong("i11", "abcdefgabcdefg", "X11"),
                new FakeSong("i12", "abcdefgabcdefga", "X12"),
                new FakeSong("i13", "abcdefgabcdefgab", "X13"),
                new FakeSong("i14", "abcdefgabcdefgabc", "X14"),
                new FakeSong("i15", "abcdefgabcdefgabcd", "X15")
            };
            var pass1 = Rank("abcdefg", idemPool);
            var pass2 = Rank("abcdefg", pass1.ToArray());
            var idemOk = pass1.Count == pass2.Count;
            for (var idx = 0; idemOk && idx < pass1.Count; idx++) idemOk = pass1[idx].Id == pass2[idx].Id;
            TestRun.Check(idemOk, "rank 幂等性: Rank(Rank(x)) 与首次排序结果顺序完全一致");
            TestRun.Check(!parsedLoFi.HasExplicitSplit,
                "rank: 纯英文紧凑连字符词 lo-fi 不误拆为 歌名-歌手");
        }
    }
}
