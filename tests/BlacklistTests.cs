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

            // BV 精确 ID（大小写敏感，保留原始大小写防不同 ID 碰撞误伤）
            var bvRes = bl.AddRule(BlacklistRuleType.ExactId, BlacklistPlatform.Any, "https://www.bilibili.com/video/BV1GJ411x7h7");
            TestRun.Check(bvRes.Added && bvRes.Rule.Platform == BlacklistPlatform.Bilibili && bvRes.Rule.Value == "BV1GJ411x7h7", "自动识别 B 站 BV 号并保留原始大小写");
            TestRun.Check(bl.MatchRequest(new SongRequest { Source = SongSource.Bilibili, Query = "BV1GJ411x7h7", IsVideo = true }) != null, "BV 同原始大小写精确命中");
            TestRun.Check(bl.MatchResolved("x", "y", "B站", "BV1GJ411X7H7") == null, "BV 大小写不同的另一个 ID 不被误伤");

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

            // Review 回归：精确 ID 严格校验、QQ songmid 链接、原始大小写保留
            var strictBl = new SongBlacklist();
            TestRun.Check(!strictBl.AddRule(BlacklistRuleType.ExactId, BlacklistPlatform.Netease, "abc!!").Added &&
                          !strictBl.AddRule(BlacklistRuleType.ExactId, BlacklistPlatform.Bilibili, "not-a-bv").Added,
                "精确 ID 非法字符串被拒绝不加死规则");
            var qqLink = strictBl.AddRule(BlacklistRuleType.ExactId, BlacklistPlatform.Any, "https://i.y.qq.com/v8/playsong.html?songmid=004Z8Ihr0JI0Dq");
            TestRun.Check(qqLink.Added && qqLink.Rule.Platform == BlacklistPlatform.QQ && qqLink.Rule.Value == "004Z8Ihr0JI0Dq",
                "QQ 分享链接 songmid= 自动识别平台并提取原值");
            var qqMidAdd = strictBl.AddRule(BlacklistRuleType.ExactId, BlacklistPlatform.Any, "0039MnYb0qxYhV");
            TestRun.Check(qqMidAdd.Added && qqMidAdd.Rule.Platform == BlacklistPlatform.QQ && qqMidAdd.Rule.Value == "0039MnYb0qxYhV",
                "全部平台下裸 QQ songmid 识别且保留大小写");
            TestRun.Check(strictBl.MatchResolved("a", "b", "QQ音乐", "0039mnyb0qxYhV") == null &&
                          strictBl.MatchResolved("a", "b", "QQ音乐", "0039MnYb0qxYhV") != null,
                "QQ songmid 大小写不同不误伤、原值精确命中");
            TestRun.Check(strictBl.MatchRequest(new SongRequest { Source = SongSource.Auto, Query = "https://music.163.com/song/1330348068" }) == null,
                "未加数字规则时 URL 不误判");

            var wyIdBl = new SongBlacklist();
            wyIdBl.AddRule(BlacklistRuleType.ExactId, BlacklistPlatform.Any, "1330348068");
            TestRun.Check(wyIdBl.MatchRequest(new SongRequest { Source = SongSource.Auto, Query = "https://music.163.com/song/1330348068" }) != null &&
                          wyIdBl.MatchRequest(new SongRequest { Source = SongSource.Auto, Query = "id: 1330348068" }) != null &&
                          wyIdBl.MatchRequest(new SongRequest { Source = SongSource.Auto, Query = "1330348068" }) == null,
                "网易 song/ 链接与 id: 空格首关命中，纯数字关键词不误判 ID");

            // 平台限定规则不误伤本地或 Auto 未知平台
            var platBl = new SongBlacklist();
            platBl.AddRule(BlacklistRuleType.TitleKeyword, BlacklistPlatform.Netease, "限定词");
            TestRun.Check(platBl.MatchResolved("限定词歌曲", "歌手", "本地", "loc1") == null &&
                          platBl.MatchRequest(new SongRequest { Source = SongSource.Auto, Query = "限定词歌曲" }) == null &&
                          platBl.MatchResolved("限定词歌曲", "歌手", "网易云", "1") != null,
                "平台限定歌名规则不误伤本地歌与未知 Auto 平台");

            // 导入中文标签与满上限判重
            var labelBl = new SongBlacklist();
            var labelImp = labelBl.ImportText("歌名关键字|全部平台|测试标签歌\n歌手关键字|全部|某歌手\n精确歌曲 ID|网易云|123456\n");
            TestRun.Check(labelImp.Added == 3 && labelImp.Invalid == 0, "导入识别中文显示标签与全部平台");

            // 严格防重：id 双向匹配与歌手+歌名组合
            var qStrict = new RequestQueue { UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.FromMinutes(5), StrictDedupe = true };
            var qItem1 = qStrict.Enqueue(new SongRequest { Source = SongSource.Auto, Query = "起风了", Requester = "A" });
            qItem1.Item.ApplyPreview("起风了", "买辣椒也用券", "网易云", "3001");
            TestRun.Check(!qStrict.Enqueue(new SongRequest { Source = SongSource.Netease, Query = "3001", IsId = true, Requester = "B" }).Accepted,
                "严格防重：已知 TrackId 后按 id 点同一首被拒");
            TestRun.Check(!qStrict.Enqueue(new SongRequest { Source = SongSource.Auto, Query = "买辣椒也用券 起风了", Requester = "C" }).Accepted,
                "严格防重：歌手+歌名组合与已预览歌名匹配被拒");

            var qStrict2 = new RequestQueue { UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.FromMinutes(5), StrictDedupe = true };
            var qItem2 = qStrict2.Enqueue(new SongRequest { Source = SongSource.Netease, Query = "3001", IsId = true, Requester = "A" });
            qItem2.Item.ApplyPreview("起风了", "买辣椒也用券", "网易云", "3001");
            TestRun.Check(!qStrict2.Enqueue(new SongRequest { Source = SongSource.Auto, Query = "起风了", Requester = "B" }).Accepted,
                "严格防重：先 id 入队再按关键词点同一首被拒");

            // 原子保存并发与坏文件保护内存
            var ioPath = Path.Combine(Path.GetTempPath(), "mt-bl-io-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                var ioBl = new SongBlacklist();
                ioBl.AddRule(BlacklistRuleType.TitleKeyword, BlacklistPlatform.Any, "持久化测试歌");
                TestRun.Check(ioBl.SaveToFile(ioPath), "SaveToFile 首次写入成功");
                var ioBl2 = new SongBlacklist();
                ioBl2.LoadFromFile(ioPath);
                TestRun.Check(ioBl2.Count == 1, "LoadFromFile 还原持久化规则");
                var okCount = 0;
                System.Threading.Tasks.Parallel.For(0, 16, _ => { if (ioBl.SaveToFile(ioPath)) System.Threading.Interlocked.Increment(ref okCount); });
                TestRun.Check(okCount == 16, "并发 SaveToFile 全部原子成功");
                File.WriteAllText(ioPath, "bad|line|x\nnot-a-type|x\n", Encoding.UTF8);
                ioBl2.LoadFromFile(ioPath);
                TestRun.Check(ioBl2.Count == 1, "全坏行损坏文件不会清空内存已有规则");
            }
            finally
            {
                try { File.Delete(ioPath); } catch { }
            }
        }
    }
}
