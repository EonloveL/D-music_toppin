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
        }
    }
}
