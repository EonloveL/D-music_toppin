using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace MusicToppin.Tests
{
    internal static class DurationLimitTests
    {
        public static void Run()
        {
            TestRun.Section("自定义单曲时长上限");

            TestRun.Check(SongDurationLimit.ClampMinutes(-5) == 0, "clamp: 负数归零");
            TestRun.Check(SongDurationLimit.ClampMinutes(0) == 0, "clamp: 0 保持不限");
            TestRun.Check(SongDurationLimit.ClampMinutes(8) == 8, "clamp: 正常值保留");
            TestRun.Check(SongDurationLimit.ClampMinutes(999) == SongDurationLimit.MaxCustomMinutes, "clamp: 超过 120 截断到 120");

            int m;
            string err;
            TestRun.Check(SongDurationLimit.TryParseMinutes("", out m, out err) && m == 0, "parse: 空串=0");
            TestRun.Check(SongDurationLimit.TryParseMinutes(" 0 ", out m, out err) && m == 0, "parse: 0=不限制");
            TestRun.Check(SongDurationLimit.TryParseMinutes("1", out m, out err) && m == 1, "parse: 1 分钟合法");
            TestRun.Check(SongDurationLimit.TryParseMinutes("120", out m, out err) && m == 120, "parse: 120 分钟合法");
            TestRun.Check(!SongDurationLimit.TryParseMinutes("-1", out m, out err) && err.Length > 0, "parse: 负数拒绝");
            TestRun.Check(!SongDurationLimit.TryParseMinutes("121", out m, out err) && err.Length > 0, "parse: 121 拒绝");
            TestRun.Check(!SongDurationLimit.TryParseMinutes("7.5", out m, out err) && err.Length > 0, "parse: 小数拒绝");
            TestRun.Check(!SongDurationLimit.TryParseMinutes("abc", out m, out err) && err.Length > 0, "parse: 非数字拒绝");

            // ShouldEnforce matrix
            TestRun.Check(!SongDurationLimit.ShouldEnforce(0, false, false, false, true, true), "enforce: 上限 0 永不拦截");
            TestRun.Check(!SongDurationLimit.ShouldEnforce(8, true, false, false, true, true), "enforce: 默认歌单永不拦截");
            TestRun.Check(SongDurationLimit.ShouldEnforce(8, false, false, false, false, false), "enforce: 普通观众默认拦截");
            TestRun.Check(!SongDurationLimit.ShouldEnforce(8, false, true, false, false, false), "enforce: SC 默认豁免");
            TestRun.Check(SongDurationLimit.ShouldEnforce(8, false, true, false, true, false), "enforce: 开启 SC 开关后拦截");
            TestRun.Check(!SongDurationLimit.ShouldEnforce(8, false, false, true, false, false), "enforce: 本地测试默认豁免");
            TestRun.Check(SongDurationLimit.ShouldEnforce(8, false, false, true, false, true), "enforce: 开启本地测试开关后拦截");

            // IsExceeded exact boundaries
            TestRun.Check(!SongDurationLimit.IsExceeded(TimeSpan.Zero, 8), "exceed: 未知时长 0 不拦截");
            TestRun.Check(!SongDurationLimit.IsExceeded(TimeSpan.FromSeconds(-1), 8), "exceed: 负时长不拦截");
            TestRun.Check(!SongDurationLimit.IsExceeded(TimeSpan.FromMinutes(8), 8), "exceed: 恰好 8:00 放行");
            TestRun.Check(SongDurationLimit.IsExceeded(TimeSpan.FromSeconds(481), 8), "exceed: 8:01 拦截");
            TestRun.Check(SongDurationLimit.IsExceeded(TimeSpan.FromSeconds(480.5), 8), "exceed: 480.5 秒也判超 8 分钟");
            TestRun.Check(!SongDurationLimit.IsExceeded(TimeSpan.FromMinutes(60), 0), "exceed: 上限 0 不拦截");

            // SkipDurationCheck 热更新续播豁免优先级
            TestRun.Check(!SongDurationLimit.ShouldBlockQueueItem(8, true, false, false, false, true, true, TimeSpan.FromMinutes(30)),
                "exceed: SkipDurationCheck=true 时即使 30 分钟且各开关开启也豁免");
            TestRun.Check(SongDurationLimit.ShouldBlockQueueItem(8, false, false, false, false, true, true, TimeSpan.FromMinutes(30)),
                "exceed: SkipDurationCheck=false 正常按上限拦截");

            // Formatting
            TestRun.Check(SongDurationLimit.FormatDuration(TimeSpan.FromSeconds(245)) == "4:05", "format: mm:ss");
            TestRun.Check(SongDurationLimit.FormatDuration(TimeSpan.FromSeconds(3665)) == "1:01:05", "format: h:mm:ss");
            TestRun.Check(SongDurationLimit.FormatDuration(TimeSpan.FromSeconds(480.5)) == "8:01", "format: 向上取整不出现 8:00 超过 8 分钟");
            TestRun.Check(SongDurationLimit.FormatDuration(TimeSpan.FromSeconds(480)) == "8:00", "format: 整分精确显示");
            var msg = SongDurationLimit.FormatRejectMessage("超长串烧", TimeSpan.FromMinutes(12), 8);
            TestRun.Check(msg.Contains("超长串烧") && msg.Contains("12:00") && msg.Contains("8 分钟"), "format: 拒绝文案含歌名/时长/上限");
            TestRun.Check(msg.StartsWith("超过单曲时长上限 8 分钟", StringComparison.Ordinal) && msg.Contains("整首不播") && msg.Contains("自动下一首"),
                "format: 拒绝原因前置且明确整首不播口径");
            var longTitleMsg = SongDurationLimit.FormatRejectMessage(new string('长', 120) + "\n换行", TimeSpan.FromMinutes(20), 10);
            TestRun.Check(!longTitleMsg.Contains("\n") && longTitleMsg.Length < 100 && longTitleMsg.Contains("…"),
                "format: 超长/带换行标题截断清理不撑爆弹窗与横幅");
            TestRun.Check(SongDurationLimit.FormatRejectMessage("", TimeSpan.FromMinutes(9), 5).Contains("该曲目"),
                "format: 空标题兜底文案");

            RunQueueRollbackTests();
            RunPureHistoryAndPreviewRuleTests();
            RunLocalAudioDurationTests();
            RunPreviewDurationTests();
        }

        private static SongRequest Req(string q, long uid = 1001, string user = "观众甲")
        {
            return new SongRequest { Raw = "点歌 " + q, Source = SongSource.Auto, Query = q, Requester = user, RequesterUid = uid };
        }

        private static void RunPureHistoryAndPreviewRuleTests()
        {
            // N-M1 + F-01 两阶段「只读预选 + 确认后提交」：预检/重解析/早退绝不改栈，提交才弹出精确 popCount
            var stack = new List<string> { "更早保留", "底部可播歌", "超限历史1", "超限历史2" };
            var peeked = SongDurationLimit.PeekFirstAllowedFromTop(stack, s => s.StartsWith("超限"), out var popCount);
            TestRun.Check(peeked == "底部可播歌" && popCount == 3 && stack.Count == 4 && stack[0] == "更早保留" && stack[3] == "超限历史2",
                "history peek: 找到底部可播项并给出 popCount=3，但预选本身完全不修改列表");
            // 模拟后台重解析窗口代次作废 / fresh 时长超限早退：不调用 CommitRemoveTop，栈保持原样
            TestRun.Check(stack.Count == 4 && stack[1] == "底部可播歌",
                "history abort: 预检后早退不提交时两栈内容零变化（不丢历史、不误压当前）");
            SongDurationLimit.CommitRemoveTop(stack, popCount);
            TestRun.Check(stack.Count == 1 && stack[0] == "更早保留",
                "history commit: 全部通过后一次性移除栈顶 popCount 项并保留下方顺序");

            var stack2 = new List<string> { "更早保留A", "保留B", "超限顶" };
            var p2 = SongDurationLimit.PeekFirstAllowedFromTop(stack2, s => s == "超限顶", out var pc2);
            TestRun.Check(p2 == "保留B" && pc2 == 2 && stack2.Count == 3, "history peek partial: 预选零副作用且 popCount=2");
            SongDurationLimit.CommitRemoveTop(stack2, pc2);
            TestRun.Check(stack2.Count == 1 && stack2[0] == "更早保留A", "history commit partial: 只弹超限顶和目标，不误删更早项");

            var stack3 = new List<string> { "超限A", "超限B" };
            var p3 = SongDurationLimit.PeekFirstAllowedFromTop(stack3, s => true, out var pc3);
            TestRun.Check(p3 == null && pc3 == 2 && stack3.Count == 2, "history peek all-blocked: 全部超限时返回 null、popCount=2 且预选不改栈");
            SongDurationLimit.CommitRemoveTop(stack3, pc3);
            TestRun.Check(stack3.Count == 0, "history commit all-blocked: 确认清空不可用栈项后外层可正常兜底（下一首不失灵）");

            // 模拟 _ownHistory / _forwardOwn 引用栈在「代次作废早退」与「正常提交」下的对象级不变量
            var itemA = new SongRequest { Query = "A" };
            var itemB = new SongRequest { Query = "B" };
            var curC = new SongRequest { Query = "C" };
            var histRef = new List<SongRequest> { itemA, itemB };
            var fwdRef = new List<SongRequest>();
            var peekB = SongDurationLimit.PeekFirstAllowedFromTop(histRef, r => false, out var pcB);
            // 早退分支（代次失效 / 无 URL / fresh 超限）直接返回，不执行提交：
            TestRun.Check(ReferenceEquals(peekB, itemB) && ReferenceEquals(histRef[1], itemB) && histRef.Count == 2 && fwdRef.Count == 0,
                "two-phase refs abort: 历史项未丢失、当前 C 未进前进栈");
            // 正常提交：先弹 popCount 再压当前到前进栈，避免两栈重叠
            SongDurationLimit.CommitRemoveTop(histRef, pcB);
            fwdRef.Add(curC);
            TestRun.Check(histRef.Count == 1 && ReferenceEquals(histRef[0], itemA) && fwdRef.Count == 1 &&
                          ReferenceEquals(fwdRef[0], curC) && !ReferenceEquals(histRef[0], fwdRef[0]),
                "two-phase refs commit: 历史 B 出栈、当前 C 进前进栈且两栈零共享重叠");

            // R3-L1 CommitRemoveTarget 引用校验：栈未变按 popCount 弹；栈被外部改短/清空时只弹 target 本身或一个不弹，绝不误删其他项
            var itemX = new SongRequest { Query = "X" };
            var itemY = new SongRequest { Query = "Y" };
            var itemZ = new SongRequest { Query = "Z" };
            var normalList = new List<SongRequest> { itemX, itemY, itemZ };
            SongDurationLimit.CommitRemoveTarget(normalList, itemZ, 1);
            TestRun.Check(normalList.Count == 2 && ReferenceEquals(normalList[0], itemX) && ReferenceEquals(normalList[1], itemY),
                "CommitRemoveTarget: 预选后栈未变时按 popCount 精确弹出尾部");

            // 模拟外部清栈后又塞入了别的项：按引用定位只移除 target，不动新项
            var mutatedList = new List<SongRequest> { itemY, itemZ, itemX };
            SongDurationLimit.CommitRemoveTarget(mutatedList, itemZ, 1); // 栈顶（末位）是 itemX != target(itemZ)，进入引用不匹配回退分支
            TestRun.Check(mutatedList.Count == 2 && ReferenceEquals(mutatedList[0], itemY) && ReferenceEquals(mutatedList[1], itemX),
                "CommitRemoveTarget: 预选后栈顶引用不匹配时只移除 target 本身，不误弹其它项");

            var missingList = new List<SongRequest> { itemX, itemY };
            SongDurationLimit.CommitRemoveTarget(missingList, itemZ, 3);
            TestRun.Check(missingList.Count == 2 && ReferenceEquals(missingList[0], itemX) && ReferenceEquals(missingList[1], itemY),
                "CommitRemoveTarget: target 已不在栈中时零移除（绝不按过期 popCount 乱删保留项）");

            // N-L3 预览提前剔除的精确匹配条件（在线优先 Auto 本地兜底不得提前删，显式 local/纯本地/本地优先 Auto 可删）
            TestRun.Check(!SongDurationLimit.ShouldPreviewRemoveForDuration(false, false, false, true, 0, true) &&
                          !SongDurationLimit.ShouldPreviewRemoveForDuration(false, false, false, false, 1, true),
                "preview exact rule: Auto 在线优先本地兜底与非 Auto 本地回退均不提前出队");
            TestRun.Check(SongDurationLimit.ShouldPreviewRemoveForDuration(false, false, true, false, 0, true) &&
                          SongDurationLimit.ShouldPreviewRemoveForDuration(false, false, false, true, 1, true) &&
                          SongDurationLimit.ShouldPreviewRemoveForDuration(false, false, false, false, 2, true) &&
                          !SongDurationLimit.ShouldPreviewRemoveForDuration(false, false, true, false, 0, false) &&
                          SongDurationLimit.ShouldPreviewRemoveForDuration(true, false, false, false, 0, false) &&
                          SongDurationLimit.ShouldPreviewRemoveForDuration(false, true, false, false, 0, false),
                "preview exact rule: 显式 local / 本地优先 Auto / 纯本地模式本地结果与 ID、BV 可精确提前剔除");
        }

        private static void RunQueueRollbackTests()
        {
            // 1) 拒绝后释放用户冷却、歌曲冷却与每人名额（含正在 Current 的情况）
            var q = new RequestQueue { MaxPerRequester = 1, UserCooldown = TimeSpan.FromMinutes(5), SongCooldown = TimeSpan.FromMinutes(10), MaxSize = 20 };
            var r1 = q.Enqueue(Req("A歌"));
            TestRun.Check(r1.Accepted, "rollback: 第一次入队成功");
            TestRun.Check(!q.Enqueue(Req("B歌")).Accepted, "rollback: 冷却中第二次同用户点歌被拒");
            var next = q.TakeNext();
            TestRun.Check(ReferenceEquals(next, r1.Item) && q.Current != null, "rollback: TakeNext 后成为 Current");

            q.ReleaseRejectedItem(next);
            TestRun.Check(q.Current == null && q.Count == 0, "rollback: ReleaseRejectedItem 清掉 Current");
            var r2 = q.Enqueue(Req("A歌")); // 原歌冷却也应释放
            TestRun.Check(r2.Accepted, "rollback: 释放后同一首歌立即可重新点（歌曲冷却已回滚）");
            q.ReleaseRejectedItem(r2.Item);
            var r3 = q.Enqueue(Req("C歌")); // 用户冷却 + 每人名额释放（ignoreRequesterLimit=false）
            TestRun.Check(r3.Accepted, "rollback: 释放后同用户冷却与每人名额立即可用");

            // 2) 待播列表中的项被拒同样移出并释放名额；ignoreLimits=true 入队不误删他人/正常冷却
            var q2 = new RequestQueue { MaxPerRequester = 2, UserCooldown = TimeSpan.FromMinutes(5), MaxSize = 5 };
            var a1 = q2.Enqueue(Req("歌1"));
            var a2 = q2.Enqueue(Req("歌2")); // 注意：UserCooldown 非 ignoreLimits 会拒 a2，改用 ignoreLimits=true 入队（不写冷却）
            var a2NoLimit = q2.Enqueue(Req("歌2"), ignoreLimits: true, ignoreRequesterLimit: true);
            TestRun.Check(!a2.Accepted && a2NoLimit.Accepted, "rollback: 普通冷却拦截符合基线，ignoreLimits 入队成功");
            q2.ReleaseRejectedItem(a2NoLimit.Item);
            TestRun.Check(q2.Count == 1, "rollback: ReleaseRejectedItem 正确移除待播项（不影响其他项）");

            // 3) 新记录保护：同一用户后续新入队写入更新冷却时间戳，拒绝旧项绝不误清新时间戳
            var q3 = new RequestQueue { MaxPerRequester = 5, UserCooldown = TimeSpan.Zero, SongCooldown = TimeSpan.Zero, MaxSize = 10 };
            var oldItem = q3.Enqueue(Req("旧歌"));
            TestRun.Check(oldItem.Accepted && oldItem.Item.CountsCooldown, "rollback: UserCooldown=0 仍记录冷却时间戳");
            Thread.Sleep(40); // 跨越系统时钟滴答分辨率，保证 AddedAtUtc 不同
            var newerItem = q3.Enqueue(Req("新歌"));
            TestRun.Check(newerItem.Accepted, "rollback: 同用户新点歌入队并刷新冷却时间戳");
            q3.ReleaseRejectedItem(oldItem.Item);
            q3.UserCooldown = TimeSpan.FromMinutes(5);
            var third = q3.Enqueue(Req("第三首"));
            TestRun.Check(!third.Accepted && third.Reason == QueueRejectReason.UserCooldown,
                "rollback: 拒绝旧项不误清较新入队写入的用户冷却时间戳");

            // 4) ignoreLimits 入队的项被拒不动已有正常冷却
            var q4 = new RequestQueue { MaxPerRequester = 5, UserCooldown = TimeSpan.FromMinutes(5), MaxSize = 10 };
            var normal = q4.Enqueue(Req("普通歌"));
            var scLike = q4.Enqueue(Req("SC歌"), ignoreLimits: true, ignoreRequesterLimit: true);
            q4.ReleaseRejectedItem(scLike.Item);
            var blocked = q4.Enqueue(Req("另一首"));
            TestRun.Check(normal.Accepted && !blocked.Accepted && blocked.Reason == QueueRejectReason.UserCooldown,
                "rollback: 释放 ignoreLimits 入队项不影响已有正常用户冷却");
        }

        private static void WriteU32Le(Stream s, uint v)
        {
            s.WriteByte((byte)(v & 0xFF));
            s.WriteByte((byte)((v >> 8) & 0xFF));
            s.WriteByte((byte)((v >> 16) & 0xFF));
            s.WriteByte((byte)((v >> 24) & 0xFF));
        }

        private static void WriteU32Be(Stream s, uint v)
        {
            s.WriteByte((byte)((v >> 24) & 0xFF));
            s.WriteByte((byte)((v >> 16) & 0xFF));
            s.WriteByte((byte)((v >> 8) & 0xFF));
            s.WriteByte((byte)(v & 0xFF));
        }

        private static void WriteAscii(Stream s, string text)
        {
            var b = Encoding.ASCII.GetBytes(text);
            s.Write(b, 0, b.Length);
        }

        private static byte[] BuildWav(uint byteRate, uint dataSize)
        {
            using (var ms = new MemoryStream())
            {
                WriteAscii(ms, "RIFF"); WriteU32Le(ms, (uint)(36 + (long)dataSize)); WriteAscii(ms, "WAVE");
                WriteAscii(ms, "fmt "); WriteU32Le(ms, 16);
                ms.WriteByte(1); ms.WriteByte(0); // PCM
                ms.WriteByte(1); ms.WriteByte(0); // mono
                WriteU32Le(ms, 8000); // sample rate
                WriteU32Le(ms, byteRate);
                ms.WriteByte(1); ms.WriteByte(0); // block align
                ms.WriteByte(8); ms.WriteByte(0); // bits per sample
                WriteAscii(ms, "data"); WriteU32Le(ms, dataSize);
                return ms.ToArray();
            }
        }

        private static byte[] BuildFlac(int sampleRate, long totalSamples)
        {
            using (var ms = new MemoryStream())
            {
                WriteAscii(ms, "fLaC");
                ms.WriteByte(0x80); ms.WriteByte(0); ms.WriteByte(0); ms.WriteByte(34);
                for (var i = 0; i < 10; i++) ms.WriteByte(0);
                ulong x = ((ulong)sampleRate << 44) | (ulong)totalSamples;
                for (var shift = 56; shift >= 0; shift -= 8) ms.WriteByte((byte)((x >> shift) & 0xFF));
                for (var i = 0; i < 16; i++) ms.WriteByte(0);
                return ms.ToArray();
            }
        }

        private static byte[] BuildM4a(int timescale, uint duration)
        {
            using (var top = new MemoryStream())
            {
                using (var ftyp = new MemoryStream())
                {
                    WriteAscii(ftyp, "M4A "); WriteU32Be(ftyp, 0); WriteAscii(ftyp, "isommp42");
                    var fb = ftyp.ToArray();
                    WriteU32Be(top, (uint)(8 + fb.Length)); WriteAscii(top, "ftyp"); top.Write(fb, 0, fb.Length);
                }

                using (var mvhd = new MemoryStream())
                {
                    WriteU32Be(mvhd, 0); // version 0 flags 0
                    WriteU32Be(mvhd, 1); WriteU32Be(mvhd, 2); // creation/modification
                    WriteU32Be(mvhd, (uint)timescale);
                    WriteU32Be(mvhd, duration);
                    WriteU32Be(mvhd, 0x00010000); WriteU16Le(mvhd, 0x0100); WriteU16Le(mvhd, 0);
                    for (var i = 0; i < 24; i++) mvhd.WriteByte(0);
                    var mb = mvhd.ToArray();
                    using (var mvhdBox = new MemoryStream())
                    {
                        WriteU32Be(mvhdBox, (uint)(8 + mb.Length)); WriteAscii(mvhdBox, "mvhd"); mvhdBox.Write(mb, 0, mb.Length);
                        var boxBytes = mvhdBox.ToArray();
                        WriteU32Be(top, (uint)(8 + boxBytes.Length)); WriteAscii(top, "moov"); top.Write(boxBytes, 0, boxBytes.Length);
                    }
                }
                return top.ToArray();
            }
        }

        private static void WriteU16Le(Stream s, int v)
        {
            s.WriteByte((byte)(v & 0xFF)); s.WriteByte((byte)((v >> 8) & 0xFF));
        }

        private static void RunLocalAudioDurationTests()
        {
            var dir = Path.Combine(Path.GetTempPath(), "mt-dur-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                // WAV 头（只写 44 字节头，声明 600s 数据，验证只读文件头不依赖整文件读取）
                var wav = Path.Combine(dir, "ten.wav");
                File.WriteAllBytes(wav, BuildWav(16000, 16000 * 600));
                var wd = LocalAudioDuration.GetDuration(wav);
                TestRun.Check(Math.Abs(wd.TotalSeconds - 600) < 0.01, "local dur WAV: 600s 头时长解析准确（实际 " + wd.TotalSeconds + "s）");
                // 缓存命中
                TestRun.Check(LocalAudioDuration.GetDuration(wav) == wd, "local dur WAV: 二次读取命中缓存");

                // 修改文件头与修改时间后缓存失效
                File.WriteAllBytes(wav, BuildWav(16000, 16000 * 780));
                File.SetLastWriteTimeUtc(wav, DateTime.UtcNow.AddSeconds(10));
                var wd2 = LocalAudioDuration.GetDuration(wav);
                TestRun.Check(Math.Abs(wd2.TotalSeconds - 780) < 0.01, "local dur WAV: 文件变更后缓存自动失效读取新时长");

                // FLAC STREAMINFO
                var flac = Path.Combine(dir, "nine.flac");
                File.WriteAllBytes(flac, BuildFlac(48000, 48000L * 540));
                var fd = LocalAudioDuration.GetDuration(flac);
                TestRun.Check(Math.Abs(fd.TotalSeconds - 540) < 0.01, "local dur FLAC: STREAMINFO 总采样数换算 540s 准确");

                // M4A mvhd
                var m4a = Path.Combine(dir, "eleven.m4a");
                File.WriteAllBytes(m4a, BuildM4a(1000, 660000));
                var md = LocalAudioDuration.GetDuration(m4a);
                TestRun.Check(Math.Abs(md.TotalSeconds - 660) < 0.01, "local dur M4A: mvhd timescale/duration 换算 660s 准确");

                // MP3 CBR（含 ID3v2 标签跳过）
                var mp3 = Path.Combine(dir, "cbr.mp3");
                using (var ms = new MemoryStream())
                {
                    ms.WriteByte((byte)'I'); ms.WriteByte((byte)'D'); ms.WriteByte((byte)'3');
                    ms.WriteByte(3); ms.WriteByte(0); ms.WriteByte(0);
                    ms.WriteByte(0); ms.WriteByte(0); ms.WriteByte(0); ms.WriteByte(10); // syncsafe size 10
                    for (var i = 0; i < 10; i++) ms.WriteByte(0x55); // ID3 负载
                    // MPEG1 Layer III 128kbps 44.1k stereo: FF FB 90 00 -> frameLen 417
                    for (var f = 0; f < 120; f++)
                    {
                        var frame = new byte[417];
                        frame[0] = 0xFF; frame[1] = 0xFB; frame[2] = 0x90; frame[3] = 0x00;
                        ms.Write(frame, 0, frame.Length);
                    }
                    File.WriteAllBytes(mp3, ms.ToArray());
                    var audioBytes = 120L * 417L;
                    var expected = audioBytes * 8.0 / 128000.0;
                    var mp3d = LocalAudioDuration.GetDuration(mp3);
                    TestRun.Check(Math.Abs(mp3d.TotalSeconds - expected) < 0.02,
                        "local dur MP3: 跳过 ID3v2 后按 CBR 帧头码率换算时长准确（" + mp3d.TotalSeconds.ToString("0.###") + "s vs " + expected.ToString("0.###") + "s）");
                }

                // MP3 Xing VBR 帧数换算
                var vbr = Path.Combine(dir, "xing.mp3");
                using (var ms = new MemoryStream())
                {
                    var buf = new byte[2000];
                    buf[0] = 0xFF; buf[1] = 0xFB; buf[2] = 0x90; buf[3] = 0x00; // stereo -> Xing 偏移 36
                    buf[36] = (byte)'X'; buf[37] = (byte)'i'; buf[38] = (byte)'n'; buf[39] = (byte)'g';
                    buf[40] = 0; buf[41] = 0; buf[42] = 0; buf[43] = 1; // flags: frames present
                    var frames = 10000;
                    buf[44] = (byte)((frames >> 24) & 0xFF); buf[45] = (byte)((frames >> 16) & 0xFF);
                    buf[46] = (byte)((frames >> 8) & 0xFF); buf[47] = (byte)(frames & 0xFF);
                    ms.Write(buf, 0, buf.Length);
                    File.WriteAllBytes(vbr, ms.ToArray());
                    var expectedVbr = 10000.0 * 1152 / 44100.0;
                    var vd = LocalAudioDuration.GetDuration(vbr);
                    TestRun.Check(Math.Abs(vd.TotalSeconds - expectedVbr) < 0.01,
                        "local dur MP3 VBR: Xing 帧数精确换算时长（" + vd.TotalSeconds.ToString("0.##") + "s）");
                }

                // 损坏/未知文件返回 0 不抛异常
                var badFlac = Path.Combine(dir, "bad.flac");
                File.WriteAllBytes(badFlac, new byte[] { 1, 2, 3 });
                TestRun.Check(LocalAudioDuration.GetDuration(badFlac) == TimeSpan.Zero &&
                              LocalAudioDuration.GetDuration(Path.Combine(dir, "missing.mp3")) == TimeSpan.Zero &&
                              LocalAudioDuration.GetDuration("") == TimeSpan.Zero,
                    "local dur: 损坏/不存在/空路径安全返回 Zero 不抛异常");

                // RF64 ds64 精确 dataSize 优先于尾部 LIST 块（不把元数据尾块计入音频时长）
                var rf64Path = Path.Combine(dir, "test.rf64");
                using (var fs = new FileStream(rf64Path, FileMode.Create, FileAccess.Write))
                {
                    WriteAscii(fs, "RF64"); WriteU32Le(fs, 0xFFFFFFFFU); WriteAscii(fs, "WAVE");
                    WriteAscii(fs, "ds64"); WriteU32Le(fs, 28);
                    WriteU32Le(fs, 0); WriteU32Le(fs, 0); // riffSize64 低/高 32 位
                    WriteU32Le(fs, 16000 * 120); WriteU32Le(fs, 0); // dataSize64 = 120s * 16000B/s（低 32 位+高 32 位）
                    WriteU32Le(fs, 0); WriteU32Le(fs, 0); // sampleCount
                    WriteU32Le(fs, 0); // tableLength
                    WriteAscii(fs, "fmt "); WriteU32Le(fs, 16);
                    fs.WriteByte(1); fs.WriteByte(0); fs.WriteByte(1); fs.WriteByte(0);
                    WriteU32Le(fs, 8000); WriteU32Le(fs, 16000);
                    fs.WriteByte(1); fs.WriteByte(0); fs.WriteByte(8); fs.WriteByte(0);
                    WriteAscii(fs, "data"); WriteU32Le(fs, 0xFFFFFFFFU);
                    for (var i = 0; i < 16000; i++) fs.WriteByte(0);
                    WriteAscii(fs, "LIST"); WriteU32Le(fs, 2000);
                    for (var i = 0; i < 2000; i++) fs.WriteByte(0x41);
                }
                var rf64d = LocalAudioDuration.GetDuration(rf64Path);
                TestRun.Check(Math.Abs(rf64d.TotalSeconds - 120) < 0.01,
                    "local dur RF64: 优先 ds64 声明的 dataSize（120s）不计入尾部 LIST 元数据（实际 " + rf64d.TotalSeconds.ToString("0.###") + "s）");

                // 本地解析器 ResolveLocal / PreviewLocal 填 Duration
                var lib = new LocalLibrary();
                lib.ReplaceAll(new List<LocalTrack>
                {
                    new LocalTrack { Id = "t-long", Path = wav, Title = "本地十分钟曲", Artist = "歌手X", Folder = dir }
                });
                var oldLib = SongResolvers.LocalLibrary;
                var oldUrl = SongResolvers.LocalUrlProvider;
                try
                {
                    SongResolvers.LocalLibrary = lib;
                    SongResolvers.LocalUrlProvider = t => "http://127.0.0.1:4760/local/" + t.Id;
                    var preview = SongResolvers.Preview(new SongRequest { Source = SongSource.Local, Query = "本地十分钟曲" });
                    var resolved = SongResolvers.Resolve(new SongRequest { Source = SongSource.Local, Query = "本地十分钟曲" });
                    TestRun.Check(preview != null && Math.Abs(preview.Duration.TotalSeconds - 780) < 0.01,
                        "resolver local Preview: 带本地文件头时长（可用于预览拦截）");
                    TestRun.Check(resolved != null && Math.Abs(resolved.Duration.TotalSeconds - 780) < 0.01 && resolved.LocalPath == wav,
                        "resolver local Resolve: 起播前终检拿到本地文件头时长");
                }
                finally
                {
                    SongResolvers.LocalLibrary = oldLib;
                    SongResolvers.LocalUrlProvider = oldUrl;
                }
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        private static void RunPreviewDurationTests()
        {
            var oldLookup = SongResolvers.NeteaseLookupCandidate;
            var oldNeSearch = SongResolvers.OnlineNeteaseSearcher;
            var oldQqSearch = SongResolvers.OnlineQQSearcher;
            var oldBiliGet = Bilibili.TestGetOverride;
            var oldLocal = SongResolvers.LocalLibrary;
            var oldMode = SongResolvers.LocalMode;
            try
            {
                SongResolvers.LocalLibrary = null;
                SongResolvers.LocalMode = 0;

                // 1) 网易云精确 ID Preview 带 Duration 且走可注入 LookupCandidate 钩子（零网络）
                SongResolvers.NeteaseLookupCandidate = id => new Netease.Candidate
                {
                    Id = id, Name = "ID超长曲", Artist = "艺人A", Duration = TimeSpan.FromMinutes(14)
                };
                var idPreview = SongResolvers.Preview(new SongRequest
                {
                    Source = SongSource.Netease, Query = "123456", IsId = true, Requester = "U"
                });
                TestRun.Check(idPreview != null && Math.Abs(idPreview.Duration.TotalMinutes - 14) < 0.001 && idPreview.TrackId == "123456",
                    "preview: 网易云 IsId 走 LookupCandidate 钩子并回填 Duration=14min");

                // 2) 网易云/QQ 关键词 Preview 回填候选 Duration
                SongResolvers.OnlineNeteaseSearcher = q => new List<Netease.Candidate>
                {
                    new Netease.Candidate { Id = 11, Name = "网易关键词曲", Artist = "A", Duration = TimeSpan.FromMinutes(9) }
                };
                SongResolvers.OnlineQQSearcher = q => new List<QQMusic.Candidate>
                {
                    new QQMusic.Candidate { Mid = "abcMid", Name = "QQ关键词曲", Artist = "B", Duration = TimeSpan.FromMinutes(11) }
                };
                var neP = SongResolvers.Preview(new SongRequest { Source = SongSource.Netease, Query = "关键词", Requester = "U" });
                var qqP = SongResolvers.Preview(new SongRequest { Source = SongSource.QQ, Query = "关键词", Requester = "U" });
                TestRun.Check(neP != null && Math.Abs(neP.Duration.TotalMinutes - 9) < 0.001 &&
                              qqP != null && Math.Abs(qqP.Duration.TotalMinutes - 11) < 0.001,
                    "preview: 网易云与 QQ 关键词搜索候选 Duration 均回填");

                // 3) BV Preview 只打 /view，不打 playurl（离线 TestGetOverride 验证）
                var urls = new List<string>();
                Bilibili.TestGetOverride = url =>
                {
                    lock (urls) urls.Add(url);
                    if (url.IndexOf("/x/web-interface/view", StringComparison.Ordinal) >= 0)
                        return "{\"code\":0,\"data\":{\"title\":\"BV测试长视频\",\"owner\":{\"name\":\"测试UP\"},\"duration\":1234,\"cid\":9988}}";
                    throw new InvalidOperationException("Preview 不得请求 playurl: " + url);
                };
                var bvPreview = SongResolvers.Preview(new SongRequest
                {
                    Source = SongSource.Bilibili, Query = "https://www.bilibili.com/video/BV1xx411c7mD", IsVideo = true, Requester = "U"
                });
                TestRun.Check(bvPreview != null && Math.Abs(bvPreview.Duration.TotalSeconds - 1234) < 0.001 &&
                              bvPreview.Title == "BV测试长视频" && bvPreview.Artist == "测试UP" && bvPreview.TrackId == "BV1xx411c7mD",
                    "preview: BV 轻量预览返回标题/UP主/精确时长 1234s");
                TestRun.Check(urls.Count == 1 && urls[0].Contains("bvid=BV1xx411c7mD"),
                    "preview: BV 预览只发 1 次 /view 请求，绝不请求 playurl");

                Bilibili.TestGetOverride = url => "{\"code\":-400,\"message\":\"bad\"}";
                TestRun.Check(SongResolvers.Preview(new SongRequest { Source = SongSource.Bilibili, Query = "BV1xx411c7mD", IsVideo = true }) == null &&
                              SongResolvers.Preview(new SongRequest { Source = SongSource.Bilibili, Query = "不是BV号", IsVideo = true }) == null,
                    "preview: BV 无效码或非 BV 查询安全返回 null");
            }
            finally
            {
                SongResolvers.NeteaseLookupCandidate = oldLookup;
                SongResolvers.OnlineNeteaseSearcher = oldNeSearch;
                SongResolvers.OnlineQQSearcher = oldQqSearch;
                Bilibili.TestGetOverride = oldBiliGet;
                SongResolvers.LocalLibrary = oldLocal;
                SongResolvers.LocalMode = oldMode;
            }
        }
    }
}
