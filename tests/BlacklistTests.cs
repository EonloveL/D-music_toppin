using System;
using System.IO;
using System.Text;

namespace MusicToppin.Tests
{
    internal static class BlacklistTests
    {
        public static void Run()
        {
            TestRun.Section("禁歌黑名单");

            var bl = new SongBlacklist();
            var empty = bl.AddRule(BlacklistRuleType.TitleKeyword, BlacklistPlatform.Any, "   ");
            TestRun.Check(!empty.Added && !string.IsNullOrEmpty(empty.Error), "空规则拒绝");

            var special = bl.AddRule(BlacklistRuleType.TitleKeyword, BlacklistPlatform.Any, "abc(def)*[1]");
            TestRun.Check(special.Added, "包含正则特殊字符的规则可正常添加");
            var hitSpecial = bl.MatchRequest(new SongRequest { Source = SongSource.Auto, Query = "prefix ABC(DEF)*[1] suffix" });
            TestRun.Check(hitSpecial != null, "特殊字符按普通文本子串匹配不抛异常");

            var dup = bl.AddRule(BlacklistRuleType.TitleKeyword, BlacklistPlatform.Any, "  ABC(def)*[1] ");
            TestRun.Check(dup.Duplicate && !dup.Added, "标准化后重复规则被去重");

            // 平台限定歌名规则
            bl.AddRule(BlacklistRuleType.TitleKeyword, BlacklistPlatform.Netease, "限定网易");
            TestRun.Check(bl.MatchRequest(new SongRequest { Source = SongSource.Netease, Query = "限定网易歌" }) != null, "网易云命中限定规则");
            TestRun.Check(bl.MatchRequest(new SongRequest { Source = SongSource.QQ, Query = "限定网易歌" }) == null, "QQ不被网易限定规则误杀");

            // 歌手关键字（第二道防线）
            bl.AddRule(BlacklistRuleType.ArtistKeyword, BlacklistPlatform.Any, "某歌手");
            TestRun.Check(bl.MatchRequest(new SongRequest { Source = SongSource.Auto, Query = "某首歌" }) == null, "入队时无歌手名放行到第二道防线");
            TestRun.Check(bl.MatchResolved("某首歌", "某歌手 / 合唱", "网易云", "999") != null, "解析出歌手后命中歌手黑名单");

            // 精确 ID
            var idRes = bl.AddRule(BlacklistRuleType.ExactId, BlacklistPlatform.Netease, "https://music.163.com/song?id=1330348068");
            TestRun.Check(idRes.Added && idRes.Rule.Value == "1330348068", "从网易云链接提取精确数字 ID");
            TestRun.Check(bl.MatchResolved("同名歌", "歌手", "网易云", "1330348068") != null, "精确 ID 命中");
            TestRun.Check(bl.MatchResolved("同名歌", "歌手", "网易云", "123456789") == null, "同名不同 ID 不被误杀");

            // BV 精确 ID
            var bvRes = bl.AddRule(BlacklistRuleType.ExactId, BlacklistPlatform.Any, "https://www.bilibili.com/video/BV1GJ411x7h7");
            TestRun.Check(bvRes.Added && bvRes.Rule.Platform == BlacklistPlatform.Bilibili, "自动识别 B 站 BV 号");
            TestRun.Check(bl.MatchRequest(new SongRequest { Source = SongSource.Bilibili, Query = "bv1gj411x7h7", IsVideo = true }) != null, "BV 大小写无关精确命中");

            // 导入导出往返（UTF-8 + GBK）
            var exported = bl.ExportText();
            var bl2 = new SongBlacklist();
            var imp1 = bl2.ImportText(exported);
            TestRun.Check(imp1.Added == bl.Count && imp1.Duplicates == 0 && imp1.Invalid == 0, "导出再导入完整往返");
            var imp2 = bl2.ImportText(exported);
            TestRun.Check(imp2.Added == 0 && imp2.Duplicates == bl.Count, "二次合并导入全部去重");

            var tmpGbk = Path.Combine(Path.GetTempPath(), "mt-bl-gbk-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                File.WriteAllText(tmpGbk, "title|any|晴天\nartist|any|测试歌手\nbad|line|x\n", Encoding.GetEncoding(936));
                var gbkText = SongBlacklist.ReadTextAutoEncoding(tmpGbk);
                var blGbk = new SongBlacklist();
                var resGbk = blGbk.ImportText(gbkText);
                TestRun.Check(resGbk.Added == 2 && resGbk.Invalid == 1, "GBK 中文黑名单导入无乱码且容错坏行");
                TestRun.Check(blGbk.MatchResolved("晴天", "周杰伦", "网易云", "1") != null, "GBK 导入规则可正常命中");
            }
            finally
            {
                try { File.Delete(tmpGbk); } catch { }
            }

            // 严格防重（跨前缀 + 移除后可重点）
            TestRun.Section("严格同曲防重");
            var q = new RequestQueue { UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.FromMinutes(5) };
            q.StrictDedupe = false;
            var r1 = q.Enqueue(new SongRequest { Source = SongSource.Auto, Query = "起风了", Requester = "A", RequesterUid = 1 });
            TestRun.Check(r1.Accepted, "首首入队");
            r1.Item.ApplyPreview("起风了", "买辣椒也用券", "网易云");
            var r2 = q.Enqueue(new SongRequest { Source = SongSource.QQ, Query = "起风了", Requester = "B", RequesterUid = 2 });
            TestRun.Check(r2.Accepted, "严格防重关闭时不同平台前缀保持原行为可入队");

            var q2 = new RequestQueue { UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.FromMinutes(5), StrictDedupe = true };
            var s1 = q2.Enqueue(new SongRequest { Source = SongSource.Auto, Query = "起风了", Requester = "A", RequesterUid = 1 });
            TestRun.Check(s1.Accepted, "严格防重开启：首首入队");
            s1.Item.ApplyPreview("起风了", "买辣椒也用券", "网易云");
            var s2 = q2.Enqueue(new SongRequest { Source = SongSource.QQ, Query = "起风了", Requester = "B", RequesterUid = 2 });
            TestRun.Check(!s2.Accepted, "严格防重开启：跨前缀同曲被拒绝");
            var s3 = q2.Enqueue(new SongRequest { Source = SongSource.Netease, Query = "夜曲", Requester = "C", RequesterUid = 3 });
            TestRun.Check(s3.Accepted, "严格防重开启：不同歌名正常入队");
            q2.RemoveAt(1);
            var s4 = q2.Enqueue(new SongRequest { Source = SongSource.QQ, Query = "起风了", Requester = "B", RequesterUid = 2 });
            TestRun.Check(s4.Accepted, "严格防重开启：原曲移出队列后允许重新点");
        }
    }
}
