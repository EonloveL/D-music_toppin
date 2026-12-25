using System;
using System.Collections.Generic;
using System.Linq;

namespace MusicToppin.Tests
{
    /// <summary>T-114 多歌单合并、随机洗牌不短重复与定时换歌单测试（PRD 5.6）。</summary>
    internal static class PlaylistSchedulerTests
    {
        private static List<PlaylistTrack> MakeTracks(PlaylistSource src, string prefix, int count)
        {
            var list = new List<PlaylistTrack>();
            for (var i = 1; i <= count; i++)
            {
                list.Add(new PlaylistTrack
                {
                    Source = src,
                    Id = prefix + i,
                    Title = prefix + "_Title_" + i,
                    Artist = "Artist"
                });
            }
            return list;
        }

        public static void Run()
        {
            TestRun.Section("T-114 多歌单合并 / 随机 / 定时换歌单");

            string err;
            PlaylistSource src;
            string id;

            // 1) 旧单歌单迁移与默认全新空配置
            var emptyCfg = MultiPlaylistConfig.MigrateFromLegacy(0, "", "", "", "");
            TestRun.Check(emptyCfg.Playlists.Count == 0 && emptyCfg.PlayMode == PlaylistPlayMode.Sequential && !emptyCfg.ScheduleEnabled,
                "MultiPlaylistConfig 构造/迁移默认：列表空、顺序播放、定时关闭");

            // 1.1) PlaylistPlayMode 默认迁移矩阵：新装时间权重随机，老用户缺键保留顺序，已有值原样保留
            TestRun.Check(PlaylistDefaults.ResolvePlaylistMode(false, null) == (int)PlaylistPlayMode.TimeWeightedRandom,
                "全新安装默认时间权重随机");
            TestRun.Check(PlaylistDefaults.ResolvePlaylistMode(true, null) == (int)PlaylistPlayMode.Sequential,
                "老用户升级缺键保留顺序播放（向后兼容）");
            TestRun.Check(PlaylistDefaults.ResolvePlaylistMode(true, 0) == 0 &&
                          PlaylistDefaults.ResolvePlaylistMode(true, 1) == 1 &&
                          PlaylistDefaults.ResolvePlaylistMode(false, 2) == 2,
                "注册表已有 0/1/2 显式模式原样保留");
            TestRun.Check(PlaylistDefaults.ResolvePlaylistMode(false, 99) == 2 &&
                          PlaylistDefaults.ResolvePlaylistMode(true, -5) == 0,
                "非法 PlaylistPlayMode 钳制到 0..2");

            var migrated = MultiPlaylistConfig.MigrateFromLegacy(1, "123456", "老歌单", "", "");
            TestRun.Check(migrated.Playlists.Count == 1 && migrated.Playlists[0].Source == PlaylistSource.Netease &&
                          migrated.Playlists[0].Id == "123456" && migrated.PlayMode == PlaylistPlayMode.Sequential && !migrated.ScheduleEnabled,
                "旧单歌单配置自动迁移为列表第 1 项");

            // 2) 列表解析、去重、跨平台同 ID 共存、上限 10、移动/删除
            TestRun.Check(MultiPlaylistConfig.ParsePlaylistInput("https://music.163.com/playlist?id=987654", PlaylistSource.QQMusic, out src, out id, out err) &&
                          src == PlaylistSource.Netease && id == "987654", "自动识别网易云歌单链接");
            TestRun.Check(MultiPlaylistConfig.ParsePlaylistInput("https://y.qq.com/n/ryqq/playlist/555666", PlaylistSource.Netease, out src, out id, out err) &&
                          src == PlaylistSource.QQMusic && id == "555666", "自动识别 QQ 音乐歌单链接");
            TestRun.Check(!MultiPlaylistConfig.ParsePlaylistInput("invalid-link", PlaylistSource.Netease, out src, out id, out err),
                "拒绝非法歌单链接");

            var listCfg = new MultiPlaylistConfig();
            TestRun.Check(listCfg.TryAddPlaylist(PlaylistSource.Netease, "1001", "A", out err), "添加网易云 1001");
            TestRun.Check(!listCfg.TryAddPlaylist(PlaylistSource.Netease, "1001", "Adup", out err), "同平台同 ID 去重拒绝");
            TestRun.Check(listCfg.TryAddPlaylist(PlaylistSource.QQMusic, "1001", "B", out err), "不同平台同数字 ID 允许共存");
            for (var i = 3; i <= 10; i++)
                TestRun.Check(listCfg.TryAddPlaylist(PlaylistSource.Netease, (1000 + i).ToString(), "P" + i, out err), "添加到第 " + i + " 个");
            TestRun.Check(!listCfg.TryAddPlaylist(PlaylistSource.Netease, "9999", "Overflow", out err), "第 11 个歌单被拒绝");
            TestRun.Check(listCfg.Move(1, 0) && listCfg.Playlists[0].Source == PlaylistSource.QQMusic, "上移歌单顺序正确");

            // 3) 顺序跨歌单轮播（A1,A2,A3,B1,B2,A1）
            var seqCfg = new MultiPlaylistConfig();
            seqCfg.TryAddPlaylist(PlaylistSource.Netease, "101", "A", out err);
            seqCfg.TryAddPlaylist(PlaylistSource.QQMusic, "202", "B", out err);
            var selector = new PlaylistTrackSelector(new Random(42));
            selector.SetPlaylistTracks(seqCfg.Playlists[0].Key, MakeTracks(PlaylistSource.Netease, "A", 3));
            selector.SetPlaylistTracks(seqCfg.Playlists[1].Key, MakeTracks(PlaylistSource.QQMusic, "B", 2));
            var now = new DateTime(2026, 12, 24, 10, 0, 0);
            var seqIds = new List<string>();
            for (var i = 0; i < 6; i++) seqIds.Add(selector.ConsumeNext(seqCfg, now).Track.Id);
            TestRun.Check(string.Join(",", seqIds) == "A1,A2,A3,B1,B2,A1",
                "顺序跨歌单轮播：A1,A2,A3,B1,B2,A1");

            // 4) 随机不短重复窗口基准（40→20, 20→10, 8→4, 2→1, 1→0）
            TestRun.Check(PlaylistTrackSelector.ComputeNonRepeatWindow(40) == 20 &&
                          PlaylistTrackSelector.ComputeNonRepeatWindow(20) == 10 &&
                          PlaylistTrackSelector.ComputeNonRepeatWindow(8) == 4 &&
                          PlaylistTrackSelector.ComputeNonRepeatWindow(2) == 1 &&
                          PlaylistTrackSelector.ComputeNonRepeatWindow(1) == 0,
                "随机不重复窗口公式精确匹配 PRD 基准");

            var shuf40 = new MultiPlaylistConfig { PlayMode = PlaylistPlayMode.Shuffle };
            shuf40.TryAddPlaylist(PlaylistSource.Netease, "400", "P40", out err);
            var shufSel = new PlaylistTrackSelector(new Random(7));
            shufSel.SetPlaylistTracks(shuf40.Playlists[0].Key, MakeTracks(PlaylistSource.Netease, "T", 40));
            var played40 = new List<string>();
            var violated = false;
            for (var i = 0; i < 60; i++)
            {
                var p = shufSel.ConsumeNext(shuf40, now).Track.Id;
                var startCheck = Math.Max(0, played40.Count - 20);
                for (var j = startCheck; j < played40.Count; j++)
                    if (played40[j] == p) violated = true;
                played40.Add(p);
            }
            TestRun.Check(!violated, "池 40 首连续抽 60 首在 20 首窗口内零重复");

            // 池 2 首严格交替不连重 + 锁定预告一致
            var shuf2 = new MultiPlaylistConfig { PlayMode = PlaylistPlayMode.Shuffle };
            shuf2.TryAddPlaylist(PlaylistSource.Netease, "200", "P2", out err);
            var sel2 = new PlaylistTrackSelector(new Random(3));
            sel2.SetPlaylistTracks(shuf2.Playlists[0].Key, MakeTracks(PlaylistSource.Netease, "S", 2));
            var prev2 = "";
            var altOk = true;
            var lockOk = true;
            for (var i = 0; i < 10; i++)
            {
                var peek = sel2.PeekNext(shuf2, now);
                var cons = sel2.ConsumeNext(shuf2, now);
                if (peek.TrackKey != cons.TrackKey) lockOk = false;
                if (cons.Track.Id == prev2) altOk = false;
                prev2 = cons.Track.Id;
            }
            TestRun.Check(altOk && lockOk, "池 2 首严格交替不连重且 PeekNext 与 ConsumeNext 锁定一致");

            // 池 1 首循环不死循环
            var shuf1 = new MultiPlaylistConfig { PlayMode = PlaylistPlayMode.Shuffle };
            shuf1.TryAddPlaylist(PlaylistSource.Netease, "100", "P1", out err);
            var sel1 = new PlaylistTrackSelector(new Random(1));
            sel1.SetPlaylistTracks(shuf1.Playlists[0].Key, MakeTracks(PlaylistSource.Netease, "O", 1));
            TestRun.Check(sel1.ConsumeNext(shuf1, now).Track.Id == "O1" &&
                          sel1.ConsumeNext(shuf1, now).Track.Id == "O1", "池 1 首稳定循环");

            // 5) 定时换歌单跨午夜矩阵
            var schCfg = new MultiPlaylistConfig { ScheduleEnabled = true };
            schCfg.TryAddPlaylist(PlaylistSource.Netease, "111", "A", out err);
            schCfg.TryAddPlaylist(PlaylistSource.QQMusic, "222", "B", out err);
            var keyA = schCfg.Playlists[0].Key;
            var keyB = schCfg.Playlists[1].Key;
            var okRules = schCfg.TrySetScheduleRules(new[]
            {
                new PlaylistScheduleRule { StartMinutes = 9 * 60, TargetKey = keyA },
                new PlaylistScheduleRule { StartMinutes = 18 * 60, TargetKey = keyB },
                new PlaylistScheduleRule { StartMinutes = 22 * 60, TargetKey = MultiPlaylistConfig.AllTargetKey }
            }, out err);
            TestRun.Check(okRules, "设置 3 条定时规则成功");
            TestRun.Check(schCfg.ResolveActiveTargetKey(new DateTime(2026, 12, 24, 8, 59, 0)) == MultiPlaylistConfig.AllTargetKey, "08:59 -> 跨午夜延续 22:00 整个列表");
            TestRun.Check(schCfg.ResolveActiveTargetKey(new DateTime(2026, 12, 24, 9, 0, 0)) == keyA, "09:00 -> 歌单 A");
            TestRun.Check(schCfg.ResolveActiveTargetKey(new DateTime(2026, 12, 24, 17, 59, 0)) == keyA, "17:59 -> 歌单 A");
            TestRun.Check(schCfg.ResolveActiveTargetKey(new DateTime(2026, 12, 24, 18, 0, 0)) == keyB, "18:00 -> 歌单 B");
            TestRun.Check(schCfg.ResolveActiveTargetKey(new DateTime(2026, 12, 24, 21, 59, 0)) == keyB, "21:59 -> 歌单 B");
            TestRun.Check(schCfg.ResolveActiveTargetKey(new DateTime(2026, 12, 24, 22, 0, 0)) == MultiPlaylistConfig.AllTargetKey, "22:00 -> 整个列表");
            TestRun.Check(schCfg.ResolveActiveTargetKey(new DateTime(2026, 12, 24, 0, 30, 0)) == MultiPlaylistConfig.AllTargetKey, "00:30 -> 跨午夜延续整个列表");

            // 无 00 点段跨午夜延续最后一条 22:00 B
            schCfg.TrySetScheduleRules(new[]
            {
                new PlaylistScheduleRule { StartMinutes = 9 * 60, TargetKey = keyA },
                new PlaylistScheduleRule { StartMinutes = 22 * 60, TargetKey = keyB }
            }, out err);
            TestRun.Check(schCfg.ResolveActiveTargetKey(new DateTime(2026, 12, 24, 2, 0, 0)) == keyB, "02:00 -> 延续最后一条 22:00 歌单 B");

            // 删除被引用的歌单 → 回落整个列表
            schCfg.RemoveAt(1);
            bool missing;
            var fallback = schCfg.ResolveActiveTargetKey(new DateTime(2026, 12, 24, 2, 0, 0), out missing);
            TestRun.Check(missing && fallback == MultiPlaylistConfig.AllTargetKey, "目标歌单被删除时安全回落整个列表");

            // 关闭开关 / 非法时间 / 重复时间
            schCfg.ScheduleEnabled = false;
            TestRun.Check(schCfg.ResolveActiveTargetKey(new DateTime(2026, 12, 24, 10, 0, 0)) == MultiPlaylistConfig.AllTargetKey, "定时关闭时任意时刻返回整个列表");
            int badMin;
            TestRun.Check(!MultiPlaylistConfig.TryParseTime("25:00", out badMin) && !MultiPlaylistConfig.TryParseTime("12:70", out badMin),
                "拒绝非法时间 25:00 与 12:70");
            TestRun.Check(!schCfg.TrySetScheduleRules(new[]
            {
                new PlaylistScheduleRule { StartMinutes = 540, TargetKey = keyA },
                new PlaylistScheduleRule { StartMinutes = 540, TargetKey = MultiPlaylistConfig.AllTargetKey }
            }, out err), "拒绝重复开始时间");

            // 6) 熔断保护与序列化往返
            var cb = new PlaylistTrackSelector();
            cb.RecordFailure();
            cb.RecordFailure();
            TestRun.Check(!cb.CircuitBroken, "连续失败 2 次未熔断");
            cb.RecordFailure();
            TestRun.Check(cb.CircuitBroken, "连续失败达到 3 次触发熔断");
            cb.ResetCircuit();
            TestRun.Check(!cb.CircuitBroken && PlaylistTrackSelector.MaxAttemptsPerPick <= 10, "重置后恢复且单次尝试上限 <= 10");

            // 6b) 返修回归：F-B1 暂停 5 分钟自动到期/标记熔断、F-H1 目标加载态、F-L6 排除已失败候选不重抽
            var pauseUntil = new DateTime(2026, 12, 24, 8, 5, 0, DateTimeKind.Utc);
            TestRun.Check(PlaylistTrackSelector.IsPauseActive(pauseUntil, pauseUntil.AddMinutes(-1)) &&
                          !PlaylistTrackSelector.IsPauseActive(pauseUntil, pauseUntil) &&
                          !PlaylistTrackSelector.IsPauseActive(DateTime.MinValue, pauseUntil),
                "F-B1 暂停窗口：未到期 true，5 分钟整自动解除 false，未暂停 false");
            cb.MarkCircuitPaused();
            TestRun.Check(cb.CircuitBroken, "F-B1 MarkCircuitPaused 立即标记熔断");
            cb.ResetCircuit();
            TestRun.Check(!cb.CircuitBroken, "F-B1 ResetCircuit 清除熔断");

            var exclCfg = new MultiPlaylistConfig { PlayMode = PlaylistPlayMode.Sequential };
            exclCfg.TryAddPlaylist(PlaylistSource.Netease, "501", "EX", out err);
            var exclSel = new PlaylistTrackSelector(new Random(5));
            exclSel.SetPlaylistTracks(exclCfg.Playlists[0].Key, MakeTracks(PlaylistSource.Netease, "X", 4));
            var triedSet = new HashSet<string>(StringComparer.Ordinal);
            var pickedIds = new List<string>();
            for (var i = 0; i < 4; i++)
            {
                var pk = exclSel.ConsumeNext(exclCfg, now, triedSet);
                if (pk == null) break;
                pickedIds.Add(pk.Track.Id);
                triedSet.Add(pk.TrackKey);
            }
            var fifth = exclSel.ConsumeNext(exclCfg, now, triedSet);
            TestRun.Check(string.Join(",", pickedIds) == "X1,X2,X3,X4" && fifth == null,
                "F-L6 顺序模式排除已失败候选依次尝试不同曲，全部试完返回 null 不死循环");

            var shufEx = new MultiPlaylistConfig { PlayMode = PlaylistPlayMode.Shuffle };
            shufEx.TryAddPlaylist(PlaylistSource.Netease, "502", "SX", out err);
            var shufExSel = new PlaylistTrackSelector(new Random(9));
            shufExSel.SetPlaylistTracks(shufEx.Playlists[0].Key, MakeTracks(PlaylistSource.Netease, "Y", 8));
            var triedShuf = new HashSet<string>(StringComparer.Ordinal);
            var shufIds = new List<string>();
            for (var i = 0; i < 8; i++)
            {
                var pk = shufExSel.ConsumeNext(shufEx, now, triedShuf);
                if (pk == null) break;
                shufIds.Add(pk.Track.Id);
                triedShuf.Add(pk.TrackKey);
            }
            TestRun.Check(shufIds.Count == 8 && new HashSet<string>(shufIds).Count == 8 && shufExSel.ConsumeNext(shufEx, now, triedShuf) == null,
                "F-L6 随机模式单轮内每个不同候选最多抽一次（池 8 全试不重复，试完返回 null）");

            string err2;
            exclCfg.TryAddPlaylist(PlaylistSource.Netease, "503", "UNLOADED", out err2);
            TestRun.Check(!exclSel.IsTargetScopeLoaded(exclCfg, MultiPlaylistConfig.AllTargetKey) &&
                          exclSel.IsTargetScopeLoaded(exclCfg, exclCfg.Playlists[0].Key) &&
                          !exclSel.IsTargetScopeLoaded(exclCfg, exclCfg.Playlists[1].Key),
                "F-H1 目标加载态：已 SetPlaylistTracks 的 Key 已加载，未加载歌单与含未加载的整表返回 false");

            // 7) 返修回归：F-L1 前导零归一化、F-L3 伪装域名拒绝、F-M2 严格按旧来源迁移
            var normCfg = new MultiPlaylistConfig();
            TestRun.Check(normCfg.TryAddPlaylist(PlaylistSource.Netease, "012345", "N", out err) &&
                          normCfg.Playlists[0].Id == "12345" &&
                          !normCfg.TryAddPlaylist(PlaylistSource.Netease, "12345", "N2", out err),
                "F-L1 前导零归一化：012345 存为 12345 且与 12345 去重拒绝");
            TestRun.Check(!MultiPlaylistConfig.ParsePlaylistInput("https://evil.com/163.com/playlist?id=123456", PlaylistSource.Netease, out src, out id, out err) &&
                          !MultiPlaylistConfig.ParsePlaylistInput("https://music.163.com.evil.com/playlist?id=123456", PlaylistSource.Netease, out src, out id, out err) &&
                          MultiPlaylistConfig.ParsePlaylistInput("music.163.com/playlist?id=123456", PlaylistSource.QQMusic, out src, out id, out err) && src == PlaylistSource.Netease && id == "123456" &&
                          MultiPlaylistConfig.ParsePlaylistInput("https://i.y.qq.com/n2/m/share/details/taoge.html?disstid=888666", PlaylistSource.Netease, out src, out id, out err) && src == PlaylistSource.QQMusic && id == "888666",
                "F-L3 Uri Host 严格校验：拒绝 evil 域名/后缀伪装，接受无协议官方链接与 i.y.qq.com disstid");
            var strictMig = MultiPlaylistConfig.MigrateFromLegacy(0, "111222", "残留网易", "333444", "残留QQ");
            TestRun.Check(strictMig.Playlists.Count == 0 &&
                          MultiPlaylistConfig.MigrateFromLegacy((int)PlaylistSource.QQMusic, "111222", "残留网易", "333444", "QQ歌单").Playlists.Count == 1 &&
                          MultiPlaylistConfig.MigrateFromLegacy((int)PlaylistSource.QQMusic, "111222", "残留网易", "333444", "QQ歌单").Playlists[0].Source == PlaylistSource.QQMusic,
                "F-M2 旧单歌单迁移严格按 legacySource，不跨平台乱捡残留 ID");

            var rt = new MultiPlaylistConfig();
            rt.DeserializePlaylists(seqCfg.SerializePlaylists());
            rt.DeserializeSchedules(schCfg.SerializeSchedules());
            TestRun.Check(rt.Playlists.Count == 2 && rt.Playlists[0].Name == "A" && rt.Playlists[1].Source == PlaylistSource.QQMusic &&
                          rt.ScheduleRules.Count == 2, "多歌单与定时规则持久化往返");

            // 8) 时间指数权重随机：ln(1/P_i) - ln(1/P_j) = tau * (1/|dt_i| - 1/|dt_j|)
            var tau = PlaylistTrackSelector.DefaultTimeDecayTauSeconds;
            var deltas = new TimeSpan?[]
            {
                null,                          // 未播过
                TimeSpan.FromHours(3),         // 10800s
                TimeSpan.FromHours(1),         // 3600s
                TimeSpan.FromMinutes(30),      // 1800s
                TimeSpan.FromMinutes(15),      // 900s
                TimeSpan.FromMinutes(5),       // 300s
                TimeSpan.FromMinutes(1),       // 60s
                TimeSpan.FromSeconds(1)        // 1s
            };
            var probs = PlaylistTrackSelector.ComputeTimeDecayProbabilities(deltas, tau);
            var sumP = probs.Sum();
            TestRun.Check(Math.Abs(sumP - 1.0) < 1e-12, "时间权重概率分布归一化之和为 1");

            var monoOk = true;
            for (var i = 0; i < probs.Length - 1; i++)
                if (!(probs[i] > probs[i + 1])) monoOk = false;
            TestRun.Check(monoOk, "时间权重单调性：未播 > 3h > 1h > 30m > 15m > 5m > 1m > 1s");

            // 精确自然指数关系验证：ln(1/P_i) - ln(1/P_j) = tau * (1/|dt_i| - 1/|dt_j|)
            var dt30m = 1800.0;
            var dt15m = 900.0;
            var dt5m = 300.0;
            var lhs1 = Math.Log(1.0 / probs[4]) - Math.Log(1.0 / probs[3]); // 15m vs 30m
            var rhs1 = tau * (1.0 / dt15m - 1.0 / dt30m);
            var lhs2 = Math.Log(1.0 / probs[5]) - Math.Log(1.0 / probs[4]); // 5m vs 15m
            var rhs2 = tau * (1.0 / dt5m - 1.0 / dt15m);
            TestRun.Check(Math.Abs(lhs1 - rhs1) < 1e-9 && Math.Abs(lhs2 - rhs2) < 1e-9,
                "时间权重精确满足 1/P 与 1/|Δt| 的自然指数关系");

            // 对称性：负时间差 |Δt| 与正时间差概率完全一致
            var symProbs = PlaylistTrackSelector.ComputeTimeDecayProbabilities(new TimeSpan?[]
            {
                TimeSpan.FromMinutes(-15),
                TimeSpan.FromMinutes(15)
            }, tau);
            TestRun.Check(Math.Abs(symProbs[0] - symProbs[1]) < 1e-12 && Math.Abs(symProbs[0] - 0.5) < 1e-12,
                "时间权重绝对值对称：-15min 与 +15min 概率相等");

            // 数值稳定性：全部歌曲刚播（Δt = 0）时返回均匀有限概率，无 NaN/Infinity
            var zeroProbs = PlaylistTrackSelector.ComputeTimeDecayProbabilities(new TimeSpan?[]
            {
                TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero
            }, tau);
            TestRun.Check(zeroProbs.All(p => !double.IsNaN(p) && !double.IsInfinity(p) && Math.Abs(p - 1.0 / 3.0) < 1e-12),
                "时间权重数值稳定性：全部 Δt=0 时均匀分布且无下溢/NaN");

            // 端到端采样 + PeekNext/ConsumeNext 锁定 + excludeTrackKeys + 持久化往返
            var twCfg = new MultiPlaylistConfig { PlayMode = PlaylistPlayMode.TimeWeightedRandom };
            twCfg.TryAddPlaylist(PlaylistSource.Netease, "900", "TW", out err);
            var twTracks = MakeTracks(PlaylistSource.Netease, "W", 4);
            var twSel = new PlaylistTrackSelector(new Random(12345));
            twSel.SetPlaylistTracks(twCfg.Playlists[0].Key, twTracks);
            var baseTime = new DateTime(2026, 12, 25, 18, 0, 0);
            // W1 未播过, W2 30m 前, W3 15m 前, W4 5m 前
            var counts = new Dictionary<string, int> { { "W1", 0 }, { "W2", 0 }, { "W3", 0 }, { "W4", 0 } };
            for (var i = 0; i < 6000; i++)
            {
                twSel.RecordLastPlayed(PlaylistTrackSelector.TrackKeyFor(twTracks[1]), baseTime - TimeSpan.FromMinutes(30));
                twSel.RecordLastPlayed(PlaylistTrackSelector.TrackKeyFor(twTracks[2]), baseTime - TimeSpan.FromMinutes(15));
                twSel.RecordLastPlayed(PlaylistTrackSelector.TrackKeyFor(twTracks[3]), baseTime - TimeSpan.FromMinutes(5));
                var peek = twSel.PeekNext(twCfg, baseTime);
                var cons = twSel.ConsumeNext(twCfg, baseTime);
                if (i == 0) TestRun.Check(peek.TrackKey == cons.TrackKey, "时间权重模式 PeekNext 与 ConsumeNext 锁定一致");
                counts[cons.Track.Id]++;
                // 复位 W1 为未播过以便独立检验稳态分布
                twSel.DeserializeLastPlayed("");
            }
            TestRun.Check(counts["W1"] > counts["W2"] && counts["W2"] > counts["W3"] && counts["W3"] > counts["W4"],
                "时间权重蒙特卡洛 6000 次采样严格单调：未播(" + counts["W1"] + ") > 30m(" + counts["W2"] + ") > 15m(" + counts["W3"] + ") > 5m(" + counts["W4"] + ")");

            // excludeTrackKeys 正常排除已失败候选
            var twEx = new HashSet<string>
            {
                PlaylistTrackSelector.TrackKeyFor(twTracks[0]),
                PlaylistTrackSelector.TrackKeyFor(twTracks[1]),
                PlaylistTrackSelector.TrackKeyFor(twTracks[2])
            };
            var onlyLeft = twSel.ConsumeNext(twCfg, baseTime, twEx);
            TestRun.Check(onlyLeft != null && onlyLeft.Track.Id == "W4", "时间权重模式支持 excludeTrackKeys 排除已失败候选");

            // LastPlayed 序列化往返
            twSel.RecordLastPlayed("1:W2", baseTime - TimeSpan.FromMinutes(20));
            var savedLast = twSel.SerializeLastPlayed();
            var twSel2 = new PlaylistTrackSelector(new Random(1));
            twSel2.DeserializeLastPlayed(savedLast);
            DateTime restored;
            TestRun.Check(twSel2.TryGetLastPlayed("1:W2", out restored) &&
                          Math.Abs((restored - (baseTime - TimeSpan.FromMinutes(20))).TotalSeconds) < 1.0,
                "时间权重上次播放时间戳序列化往返一致");

            // 记录时机：ConsumeNext 仅选中不记 LastPlayed（失败候选不污染）；刷新缓存不清衰减记忆
            var twSel3 = new PlaylistTrackSelector(new Random(5));
            twSel3.SetPlaylistTracks(twCfg.Playlists[0].Key, twTracks);
            var picked3 = twSel3.ConsumeNext(twCfg, baseTime);
            DateTime lastPlayed3;
            TestRun.Check(picked3 != null && !twSel3.TryGetLastPlayed(picked3.TrackKey, out lastPlayed3),
                "ConsumeNext 仅选中不写 LastPlayed（未播成/解析失败候选不污染衰减）");
            var failedEx = new HashSet<string> { picked3.TrackKey };
            var picked4 = twSel3.ConsumeNext(twCfg, baseTime, failedEx);
            TestRun.Check(picked4 != null && !twSel3.TryGetLastPlayed(picked3.TrackKey, out lastPlayed3),
                "被排除的失败候选仍未写入 LastPlayed");
            twSel3.RecordLastPlayed(picked4.TrackKey, baseTime);
            twSel3.ClearAllTracks();
            TestRun.Check(twSel3.TryGetLastPlayed(picked4.TrackKey, out lastPlayed3),
                "ClearAllTracks 刷新歌单缓存不清空 LastPlayed 衰减记忆");
            twSel3.ClearLastPlayedHistory();
            TestRun.Check(!twSel3.TryGetLastPlayed(picked4.TrackKey, out lastPlayed3),
                "ClearLastPlayedHistory 可显式清空衰减记忆");
        }
    }
}
