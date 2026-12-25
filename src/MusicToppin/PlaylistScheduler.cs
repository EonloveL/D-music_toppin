using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MusicToppin;

internal enum PlaylistPlayMode
{
    Sequential = 0,
    Shuffle = 1,
    TimeWeightedRandom = 2
}

/// <summary>默认歌单轮播模式默认值解析（纯逻辑，兼顾全新安装与老用户升级兼容）。</summary>
internal static class PlaylistDefaults
{
    /// <summary>
    /// 解析 PlaylistPlayMode：
    /// - 注册表已有值（0/1/2）原样保留（老用户显式选择永不覆盖）；
    /// - 键缺失时：已有其它配置的老用户升级保持顺序播放（兼容旧行为），
    ///   全新安装/空注册表默认时间权重随机。
    /// </summary>
    public static int ResolvePlaylistMode(bool existingUserRegistry, int? storedValue)
    {
        if (storedValue.HasValue) return Math.Max(0, Math.Min(2, storedValue.Value));
        return existingUserRegistry ? (int)PlaylistPlayMode.Sequential : (int)PlaylistPlayMode.TimeWeightedRandom;
    }
}

internal sealed class PlaylistEntry
{
    public PlaylistSource Source;
    public string Id = "";
    public string Name = "";
    public string Key => ((int)Source) + ":" + (Id ?? "").Trim();
    public string PlatformLabel => Source == PlaylistSource.QQMusic ? "QQ音乐" : "网易云";
    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Id : Name;
}

internal sealed class PlaylistScheduleRule
{
    public int StartMinutes;
    public string TargetKey = MultiPlaylistConfig.AllTargetKey;

    public string TimeText => (StartMinutes / 60).ToString("00") + ":" + (StartMinutes % 60).ToString("00");
}

/// <summary>多歌单合并 / 轮播模式 / 定时换歌单配置（纯逻辑、无 UI、无常驻 Timer）。</summary>
internal sealed class MultiPlaylistConfig
{
    public const int MaxPlaylists = 10;
    public const int MaxScheduleRules = 4;
    public const string AllTargetKey = "all";

    public List<PlaylistEntry> Playlists { get; private set; } = new List<PlaylistEntry>();
    /// <summary>构造默认顺序（旧单歌单迁移/旧配置兼容）；全新安装的默认值由 PlaylistDefaults.ResolvePlaylistMode 解析为时间权重随机。</summary>
    public PlaylistPlayMode PlayMode { get; set; } = PlaylistPlayMode.Sequential;
    public bool ScheduleEnabled { get; set; }
    public List<PlaylistScheduleRule> ScheduleRules { get; private set; } = new List<PlaylistScheduleRule>();

    public static bool ParsePlaylistInput(string raw, PlaylistSource preferredSource, out PlaylistSource source, out string id, out string error)
    {
        source = PlaylistSource.None;
        id = "";
        error = "";
        var text = (raw ?? "").Trim();
        if (text.Length == 0)
        {
            error = "请输入网易云或 QQ 音乐歌单链接/数字 ID。";
            return false;
        }

        if (text.IndexOf("://", StringComparison.Ordinal) >= 0 ||
            text.IndexOf("163.com", StringComparison.OrdinalIgnoreCase) >= 0 ||
            text.IndexOf("qq.com", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            // 严格用 Uri 解析并校验 Host 归属（拒绝 evil.com/163.com 或 music.163.com.evil.com 这类伪装）
            var urlText = text.IndexOf("://", StringComparison.Ordinal) >= 0 ? text : ("https://" + text);
            Uri uri;
            if (!Uri.TryCreate(urlText, UriKind.Absolute, out uri) || string.IsNullOrWhiteSpace(uri.Host))
            {
                error = "歌单链接格式无效。";
                return false;
            }
            var host = uri.Host.ToLowerInvariant();
            var isNeteaseHost = host == "163.com" || host.EndsWith(".163.com", StringComparison.Ordinal);
            var isQQHost = host == "qq.com" || host.EndsWith(".qq.com", StringComparison.Ordinal);
            if (isNeteaseHost)
            {
                source = PlaylistSource.Netease;
                id = ExtractDigits(text, new[] { @"[?&#]id=(\d+)(?!\d)", @"playlist/(\d+)(?!\d)" });
            }
            else if (isQQHost)
            {
                source = PlaylistSource.QQMusic;
                id = ExtractDigits(text, new[] { @"disstid=(\d+)(?!\d)", @"playlist/(\d+)(?!\d)", @"[?&#]id=(\d+)(?!\d)" });
            }
            else
            {
                error = "未识别为网易云或 QQ 音乐歌单链接（仅支持 music.163.com / y.qq.com 等官方域名）。";
                return false;
            }
        }
        else if (Regex.IsMatch(text, @"^\d{3,}$"))
        {
            if (preferredSource == PlaylistSource.Netease || preferredSource == PlaylistSource.QQMusic)
            {
                source = preferredSource;
                id = text;
            }
            else
            {
                error = "纯数字 ID 请先选择平台（网易云 / QQ 音乐），或粘贴完整歌单链接。";
                return false;
            }
        }
        else
        {
            error = "未识别为有效的网易云或 QQ 音乐歌单链接/ID。";
            return false;
        }

        long parsed;
        if (string.IsNullOrEmpty(id) || !long.TryParse(id, out parsed) || parsed <= 0)
        {
            error = "歌单 ID 必须是正整数。";
            return false;
        }
        return true;
    }

    private static string ExtractDigits(string text, string[] patterns)
    {
        foreach (var p in patterns)
        {
            var m = Regex.Match(text, p, RegexOptions.IgnoreCase);
            if (m.Success) return m.Groups[1].Value;
        }
        return "";
    }

    public bool TryAddPlaylist(PlaylistSource source, string id, string name, out string error)
    {
        error = "";
        if (source != PlaylistSource.Netease && source != PlaylistSource.QQMusic)
        {
            error = "仅支持网易云或 QQ 音乐歌单。";
            return false;
        }
        var cleanId = (id ?? "").Trim();
        long num;
        if (!long.TryParse(cleanId, out num) || num <= 0)
        {
            error = "歌单 ID 无效。";
            return false;
        }
        // 归一化前导零（012345 与 12345 视为同一歌单，避免重复添加绕过，F-L1）
        var normId = num.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (Playlists.Exists(p => p.Source == source && string.Equals(p.Id, normId, StringComparison.Ordinal)))
        {
            error = "该歌单已在列表中，无需重复添加。";
            return false;
        }
        if (Playlists.Count >= MaxPlaylists)
        {
            error = "最多支持添加 " + MaxPlaylists + " 个歌单。";
            return false;
        }
        Playlists.Add(new PlaylistEntry { Source = source, Id = normId, Name = (name ?? "").Trim() });
        return true;
    }

    public bool RemoveAt(int index)
    {
        if (index < 0 || index >= Playlists.Count) return false;
        Playlists.RemoveAt(index);
        return true;
    }

    public bool Move(int fromIndex, int toIndex)
    {
        if (fromIndex < 0 || fromIndex >= Playlists.Count || toIndex < 0 || toIndex >= Playlists.Count) return false;
        if (fromIndex == toIndex) return true;
        var item = Playlists[fromIndex];
        Playlists.RemoveAt(fromIndex);
        Playlists.Insert(toIndex, item);
        return true;
    }

    public void ClearPlaylists()
    {
        Playlists.Clear();
    }

    public bool ContainsKey(string key)
    {
        return !string.IsNullOrEmpty(key) && Playlists.Exists(p => string.Equals(p.Key, key, StringComparison.Ordinal));
    }

    public PlaylistEntry FindByKey(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        return Playlists.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.Ordinal));
    }

    public static bool TryParseTime(string text, out int minutes)
    {
        minutes = -1;
        var s = (text ?? "").Trim();
        var m = Regex.Match(s, @"^(\d{1,2}):(\d{2})$");
        if (!m.Success) return false;
        int h, min;
        if (!int.TryParse(m.Groups[1].Value, out h) || !int.TryParse(m.Groups[2].Value, out min)) return false;
        if (h < 0 || h > 23 || min < 0 || min > 59) return false;
        minutes = h * 60 + min;
        return true;
    }

    public bool TrySetScheduleRules(IEnumerable<PlaylistScheduleRule> rules, out string error)
    {
        error = "";
        var list = new List<PlaylistScheduleRule>();
        var seenTimes = new HashSet<int>();
        if (rules != null)
        {
            foreach (var r in rules)
            {
                if (r == null) continue;
                if (r.StartMinutes < 0 || r.StartMinutes >= 1440)
                {
                    error = "定时时间必须在 00:00–23:59 之间。";
                    return false;
                }
                if (!seenTimes.Add(r.StartMinutes))
                {
                    error = "定时规则的开始时间不能重复（" + r.TimeText + "）。";
                    return false;
                }
                if (list.Count >= MaxScheduleRules)
                {
                    error = "最多支持配置 " + MaxScheduleRules + " 条定时换歌单规则。";
                    return false;
                }
                list.Add(new PlaylistScheduleRule
                {
                    StartMinutes = r.StartMinutes,
                    TargetKey = string.IsNullOrWhiteSpace(r.TargetKey) ? AllTargetKey : r.TargetKey.Trim()
                });
            }
        }
        list.Sort((a, b) => a.StartMinutes.CompareTo(b.StartMinutes));
        ScheduleRules = list;
        return true;
    }

    /// <summary>
    /// 惰性判定当前本地时刻生效的目标歌单范围（精确跨午夜延续规则）。
    /// 关闭、无规则、或目标歌单已被删除时统一回落「整个歌单列表」。
    /// </summary>
    public string ResolveActiveTargetKey(DateTime localNow, out bool targetMissing)
    {
        targetMissing = false;
        if (!ScheduleEnabled || ScheduleRules == null || ScheduleRules.Count == 0)
            return AllTargetKey;

        var ordered = ScheduleRules.OrderBy(r => r.StartMinutes).ToList();
        var nowMin = localNow.Hour * 60 + localNow.Minute;

        PlaylistScheduleRule chosen = null;
        for (var i = 0; i < ordered.Count; i++)
        {
            if (ordered[i].StartMinutes <= nowMin) chosen = ordered[i];
            else break;
        }
        // 早于当天最早一条规则 → 延续前一天最晚一条（跨午夜）
        if (chosen == null) chosen = ordered[ordered.Count - 1];

        if (string.IsNullOrWhiteSpace(chosen.TargetKey) ||
            string.Equals(chosen.TargetKey, AllTargetKey, StringComparison.Ordinal))
        {
            return AllTargetKey;
        }

        if (!ContainsKey(chosen.TargetKey))
        {
            targetMissing = true;
            return AllTargetKey;
        }
        return chosen.TargetKey;
    }

    public string ResolveActiveTargetKey(DateTime localNow)
    {
        bool ignored;
        return ResolveActiveTargetKey(localNow, out ignored);
    }

    public MultiPlaylistConfig Clone()
    {
        var copy = new MultiPlaylistConfig
        {
            PlayMode = PlayMode,
            ScheduleEnabled = ScheduleEnabled
        };
        foreach (var p in Playlists)
            copy.Playlists.Add(new PlaylistEntry { Source = p.Source, Id = p.Id, Name = p.Name });
        foreach (var r in ScheduleRules)
            copy.ScheduleRules.Add(new PlaylistScheduleRule { StartMinutes = r.StartMinutes, TargetKey = r.TargetKey });
        return copy;
    }

    public string SerializePlaylists()
    {
        var sb = new StringBuilder();
        for (var i = 0; i < Playlists.Count; i++)
        {
            var p = Playlists[i];
            if (i > 0) sb.Append('\n');
            sb.Append((int)p.Source).Append('|')
              .Append(p.Id).Append('|')
              .Append(B64(p.Name));
        }
        return sb.ToString();
    }

    public void DeserializePlaylists(string raw)
    {
        Playlists.Clear();
        if (string.IsNullOrWhiteSpace(raw)) return;
        foreach (var line in raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (Playlists.Count >= MaxPlaylists) break;
            var parts = line.Split('|');
            if (parts.Length < 2) continue;
            int src;
            long num;
            if (!int.TryParse(parts[0], out src) || (src != (int)PlaylistSource.Netease && src != (int)PlaylistSource.QQMusic))
                continue;
            var id = parts[1].Trim();
            if (!long.TryParse(id, out num) || num <= 0) continue;
            var name = parts.Length >= 3 ? UnB64(parts[2]) : "";
            string ignored;
            TryAddPlaylist((PlaylistSource)src, id, name, out ignored);
        }
    }

    public string SerializeSchedules()
    {
        var sb = new StringBuilder();
        for (var i = 0; i < ScheduleRules.Count; i++)
        {
            var r = ScheduleRules[i];
            if (i > 0) sb.Append('\n');
            sb.Append(r.StartMinutes).Append('|').Append(r.TargetKey ?? AllTargetKey);
        }
        return sb.ToString();
    }

    public void DeserializeSchedules(string raw)
    {
        var list = new List<PlaylistScheduleRule>();
        var seen = new HashSet<int>();
        if (!string.IsNullOrWhiteSpace(raw))
        {
            foreach (var line in raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (list.Count >= MaxScheduleRules) break;
                var parts = line.Split('|');
                if (parts.Length < 2) continue;
                int min;
                if (!int.TryParse(parts[0], out min) || min < 0 || min >= 1440) continue;
                if (!seen.Add(min)) continue;
                var target = parts[1].Trim();
                list.Add(new PlaylistScheduleRule
                {
                    StartMinutes = min,
                    TargetKey = string.IsNullOrEmpty(target) ? AllTargetKey : target
                });
            }
        }
        list.Sort((a, b) => a.StartMinutes.CompareTo(b.StartMinutes));
        ScheduleRules = list;
    }

    /// <summary>老用户单歌单配置自动迁移为列表第 1 项（顺序模式、定时关闭）。</summary>
    public static MultiPlaylistConfig MigrateFromLegacy(int legacySource, string neteaseId, string neteaseName, string qqId, string qqName)
    {
        var cfg = new MultiPlaylistConfig();
        string ignored;
        // 严格按旧当前来源迁移，不再从另一平台残留 ID 乱捡歌单（F-M2）
        if (legacySource == (int)PlaylistSource.Netease && !string.IsNullOrWhiteSpace(neteaseId))
            cfg.TryAddPlaylist(PlaylistSource.Netease, neteaseId, neteaseName, out ignored);
        else if (legacySource == (int)PlaylistSource.QQMusic && !string.IsNullOrWhiteSpace(qqId))
            cfg.TryAddPlaylist(PlaylistSource.QQMusic, qqId, qqName, out ignored);
        return cfg;
    }

    private static string B64(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? ""));
    private static string UnB64(string s)
    {
        try { return Encoding.UTF8.GetString(Convert.FromBase64String(s ?? "")); }
        catch { return ""; }
    }
}

internal sealed class SelectedTrack
{
    public string TargetKey = MultiPlaylistConfig.AllTargetKey;
    public string TrackKey = "";
    public PlaylistTrack Track;
    public int PoolIndex;
}

/// <summary>
/// 多歌单选曲器：顺序跨歌单轮播、洗牌不短重复窗口、下一首预告锁定与失败熔断（零 Timer）。
/// </summary>
internal sealed class PlaylistTrackSelector
{
    public const int MaxAttemptsPerPick = 10;
    public const int CircuitBreakThreshold = 3;
    public const double DefaultTimeDecayTauSeconds = 1800.0;
    public const double MinDeltaSeconds = 1.0;
    public const int MaxLastPlayedEntries = 1000;

    private readonly Dictionary<string, List<PlaylistTrack>> _tracksByPlaylist = new Dictionary<string, List<PlaylistTrack>>(StringComparer.Ordinal);
    private readonly HashSet<string> _loadedPlaylistKeys = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _seqCursorByTarget = new Dictionary<string, int>(StringComparer.Ordinal);
    private readonly List<string> _recentShuffleKeys = new List<string>();
    private readonly Dictionary<string, DateTime> _lastPlayedAtByTrack = new Dictionary<string, DateTime>(StringComparer.Ordinal);
    private readonly Random _rng;
    private SelectedTrack _lockedNext;

    public int FailStreak { get; private set; }
    public bool CircuitBroken => FailStreak >= CircuitBreakThreshold;

    public PlaylistTrackSelector(Random rng = null)
    {
        _rng = rng ?? new Random();
    }

    public static int ComputeNonRepeatWindow(int poolSize)
    {
        if (poolSize <= 1) return 0;
        var target = Math.Min(20, poolSize / 2);
        return Math.Min(target, poolSize - 1);
    }

    public static string TrackKeyFor(PlaylistTrack track)
    {
        if (track == null) return "";
        return (int)track.Source + ":" + (track.Id ?? "").Trim();
    }

    public void SetPlaylistTracks(string playlistKey, List<PlaylistTrack> tracks)
    {
        if (string.IsNullOrEmpty(playlistKey)) return;
        _tracksByPlaylist[playlistKey] = tracks != null ? new List<PlaylistTrack>(tracks) : new List<PlaylistTrack>();
        _loadedPlaylistKeys.Add(playlistKey);
        InvalidatePreview();
    }

    public bool IsPlaylistLoaded(string playlistKey)
    {
        return !string.IsNullOrEmpty(playlistKey) && _loadedPlaylistKeys.Contains(playlistKey);
    }

    /// <summary>当前生效目标范围内的所有歌单是否都已完成过一次拉取（区分「未加载」与「已加载但空」）。</summary>
    public bool IsTargetScopeLoaded(MultiPlaylistConfig cfg, string targetKey)
    {
        if (cfg == null || cfg.Playlists.Count == 0) return false;
        IEnumerable<PlaylistEntry> entries = string.Equals(targetKey, MultiPlaylistConfig.AllTargetKey, StringComparison.Ordinal)
            ? cfg.Playlists
            : cfg.Playlists.Where(p => string.Equals(p.Key, targetKey, StringComparison.Ordinal));
        var any = false;
        foreach (var e in entries)
        {
            if (!_loadedPlaylistKeys.Contains(e.Key)) return false;
            any = true;
        }
        return any;
    }

    public bool HasTracks(string playlistKey)
    {
        List<PlaylistTrack> list;
        return !string.IsNullOrEmpty(playlistKey) && _tracksByPlaylist.TryGetValue(playlistKey, out list) && list.Count > 0;
    }

    public int TotalLoadedTracks(MultiPlaylistConfig cfg)
    {
        if (cfg == null) return 0;
        var sum = 0;
        foreach (var p in cfg.Playlists)
        {
            List<PlaylistTrack> list;
            if (_tracksByPlaylist.TryGetValue(p.Key, out list)) sum += list.Count;
        }
        return sum;
    }

    /// <summary>
    /// 计算单首曲目的对数权重：ell = -tau / max(|delta_t|, 1s)（未播过为 0，对应最大权重 exp(0)=1）。
    /// 经 log-sum-exp 归一化后严格满足 ln(1/P_i) = C + tau * (1 / |delta_t_i|)，即 1/probability 与 1/|delta_t| 成自然指数关系。
    /// </summary>
    public static double ComputeTimeDecayLogWeight(TimeSpan? signedDelta, double tauSeconds = DefaultTimeDecayTauSeconds)
    {
        if (!signedDelta.HasValue) return 0.0;
        var tau = tauSeconds > 0 ? tauSeconds : DefaultTimeDecayTauSeconds;
        var dt = Math.Max(Math.Abs(signedDelta.Value.TotalSeconds), MinDeltaSeconds);
        return -tau / dt;
    }

    /// <summary>log-sum-exp 归一化时间指数权重概率分布（和为 1，防止极小时间差时 IEEE-754 下溢或 NaN）。</summary>
    public static double[] ComputeTimeDecayProbabilities(IList<TimeSpan?> signedDeltas, double tauSeconds = DefaultTimeDecayTauSeconds)
    {
        if (signedDeltas == null || signedDeltas.Count == 0) return new double[0];
        var n = signedDeltas.Count;
        var logs = new double[n];
        var maxLog = double.NegativeInfinity;
        for (var i = 0; i < n; i++)
        {
            var l = ComputeTimeDecayLogWeight(signedDeltas[i], tauSeconds);
            logs[i] = l;
            if (l > maxLog) maxLog = l;
        }

        var weights = new double[n];
        var sum = 0.0;
        for (var i = 0; i < n; i++)
        {
            var w = Math.Exp(logs[i] - maxLog);
            if (double.IsNaN(w) || double.IsInfinity(w) || w < 0.0) w = 0.0;
            weights[i] = w;
            sum += w;
        }

        if (sum <= 0.0 || double.IsNaN(sum) || double.IsInfinity(sum))
        {
            var uni = 1.0 / n;
            for (var i = 0; i < n; i++) weights[i] = uni;
            return weights;
        }

        for (var i = 0; i < n; i++) weights[i] /= sum;
        return weights;
    }

    public void RecordLastPlayed(string trackKey, DateTime playedAt)
    {
        if (string.IsNullOrEmpty(trackKey)) return;
        _lastPlayedAtByTrack[trackKey] = playedAt;
        if (_lastPlayedAtByTrack.Count > MaxLastPlayedEntries)
        {
            var toDrop = _lastPlayedAtByTrack
                .OrderBy(kv => kv.Value)
                .Take(_lastPlayedAtByTrack.Count - MaxLastPlayedEntries)
                .Select(kv => kv.Key)
                .ToList();
            foreach (var k in toDrop) _lastPlayedAtByTrack.Remove(k);
        }
    }

    public bool TryGetLastPlayed(string trackKey, out DateTime playedAt)
    {
        playedAt = DateTime.MinValue;
        return !string.IsNullOrEmpty(trackKey) && _lastPlayedAtByTrack.TryGetValue(trackKey, out playedAt);
    }

    public string SerializeLastPlayed()
    {
        var sb = new StringBuilder();
        foreach (var kv in _lastPlayedAtByTrack.OrderByDescending(x => x.Value).Take(MaxLastPlayedEntries))
        {
            var utc = kv.Value.Kind == DateTimeKind.Utc ? kv.Value : kv.Value.ToUniversalTime();
            sb.Append(kv.Key).Append('\t').Append(utc.Ticks).Append('\n');
        }
        return sb.ToString();
    }

    public void DeserializeLastPlayed(string raw)
    {
        _lastPlayedAtByTrack.Clear();
        if (string.IsNullOrWhiteSpace(raw)) return;
        foreach (var line in raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (_lastPlayedAtByTrack.Count >= MaxLastPlayedEntries) break;
            var tab = line.IndexOf('\t');
            if (tab <= 0 || tab >= line.Length - 1) continue;
            var key = line.Substring(0, tab).Trim();
            long ticks;
            if (key.Length == 0 || !long.TryParse(line.Substring(tab + 1).Trim(), out ticks)) continue;
            if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks) continue;
            _lastPlayedAtByTrack[key] = DateTime.SpecifyKind(new DateTime(ticks), DateTimeKind.Utc).ToLocalTime();
        }
    }

    public void ClearAllTracks()
    {
        // 歌单刷新/重新保存时只清曲目缓存与游标，保留跨歌单的 LastPlayed 衰减记忆（按平台:ID 键，最多 1000 条），
        // 否则仅编辑歌单配置就会把刚播过的歌全部重置成「未播过」。
        _tracksByPlaylist.Clear();
        _loadedPlaylistKeys.Clear();
        _seqCursorByTarget.Clear();
        _recentShuffleKeys.Clear();
        _lockedNext = null;
        ResetCircuit();
    }

    /// <summary>显式清空 LastPlayed 衰减记忆（仅用于调试/测试；正常刷新歌单不清空）。</summary>
    public void ClearLastPlayedHistory()
    {
        _lastPlayedAtByTrack.Clear();
    }

    public void InvalidatePreview()
    {
        _lockedNext = null;
    }

    public void RecordSuccess()
    {
        FailStreak = 0;
    }

    public void RecordFailure()
    {
        FailStreak++;
    }

    public void ResetCircuit()
    {
        FailStreak = 0;
    }

    /// <summary>整轮挑不出任何可播曲时直接标记熔断（随后进入 5 分钟暂停，到期自动解除）。</summary>
    public void MarkCircuitPaused()
    {
        FailStreak = Math.Max(FailStreak, CircuitBreakThreshold);
    }

    /// <summary>熔断暂停窗口是否仍生效（纯时间比较，便于离线单测 5 分钟到期自动恢复）。</summary>
    public static bool IsPauseActive(DateTime pauseUntilUtc, DateTime utcNow)
    {
        return pauseUntilUtc > DateTime.MinValue && utcNow < pauseUntilUtc;
    }

    public List<PlaylistTrack> BuildPool(MultiPlaylistConfig cfg, string targetKey)
    {
        var pool = new List<PlaylistTrack>();
        if (cfg == null || cfg.Playlists.Count == 0) return pool;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        IEnumerable<PlaylistEntry> entries = string.Equals(targetKey, MultiPlaylistConfig.AllTargetKey, StringComparison.Ordinal)
            ? cfg.Playlists
            : cfg.Playlists.Where(p => string.Equals(p.Key, targetKey, StringComparison.Ordinal));

        foreach (var entry in entries)
        {
            List<PlaylistTrack> list;
            if (!_tracksByPlaylist.TryGetValue(entry.Key, out list) || list == null) continue;
            foreach (var t in list)
            {
                if (t == null || string.IsNullOrWhiteSpace(t.Id)) continue;
                var tk = TrackKeyFor(t);
                if (seen.Add(tk)) pool.Add(t);
            }
        }
        return pool;
    }

    /// <summary>锁定「下一首」预告，保证界面预告与实际起播完全一致。</summary>
    public SelectedTrack PeekNext(MultiPlaylistConfig cfg, DateTime localNow)
    {
        if (cfg == null || cfg.Playlists.Count == 0) return null;
        var targetKey = cfg.ResolveActiveTargetKey(localNow);
        var pool = BuildPool(cfg, targetKey);
        if (pool.Count == 0)
        {
            _lockedNext = null;
            return null;
        }

        if (_lockedNext != null &&
            string.Equals(_lockedNext.TargetKey, targetKey, StringComparison.Ordinal) &&
            pool.Exists(t => string.Equals(TrackKeyFor(t), _lockedNext.TrackKey, StringComparison.Ordinal)))
        {
            return _lockedNext;
        }

        _lockedNext = PickCandidate(cfg.PlayMode, targetKey, pool, localNow);
        return _lockedNext;
    }

    public SelectedTrack ConsumeNext(MultiPlaylistConfig cfg, DateTime localNow)
    {
        return ConsumeNext(cfg, localNow, null);
    }

    /// <summary>
    /// 消费下一首：无 exclude 时沿用「先 Peek 锁定再消费」保证预告=实播；
    /// 传入 excludeTrackKeys（本轮已失败候选）时在剩余不同候选中挑选，全部试完返回 null。
    /// </summary>
    public SelectedTrack ConsumeNext(MultiPlaylistConfig cfg, DateTime localNow, HashSet<string> excludeTrackKeys)
    {
        if (excludeTrackKeys == null || excludeTrackKeys.Count == 0)
        {
            var next = PeekNext(cfg, localNow);
            _lockedNext = null;
            if (next == null) return null;

            if (cfg.PlayMode == PlaylistPlayMode.Sequential)
            {
                var pool = BuildPool(cfg, next.TargetKey);
                if (pool.Count > 0)
                    _seqCursorByTarget[next.TargetKey] = (next.PoolIndex + 1) % pool.Count;
            }
            else if (cfg.PlayMode == PlaylistPlayMode.Shuffle)
            {
                RememberShuffleKey(next.TrackKey, BuildPool(cfg, next.TargetKey).Count);
            }
            // 注意：LastPlayed 不在这里记录——选中候选不代表实际起播成功（可能取流失败/被抢占），
            // 由 TrayApp 在 PlayAsync 成功且 generation 未变后调用 RecordLastPlayed 落盘。
            return next;
        }

        if (cfg == null || cfg.Playlists.Count == 0) return null;
        var targetKey = cfg.ResolveActiveTargetKey(localNow);
        var fullPool = BuildPool(cfg, targetKey);
        if (fullPool.Count == 0) return null;

        var picked = PickCandidate(cfg.PlayMode, targetKey, fullPool, localNow, excludeTrackKeys);
        _lockedNext = null;
        if (picked == null) return null;

        if (cfg.PlayMode == PlaylistPlayMode.Sequential)
            _seqCursorByTarget[picked.TargetKey] = (picked.PoolIndex + 1) % fullPool.Count;
        else if (cfg.PlayMode == PlaylistPlayMode.Shuffle)
            RememberShuffleKey(picked.TrackKey, fullPool.Count);
        // 同上：只在 TrayApp 实际起播成功后记录 LastPlayed，失败候选不污染最近播放表
        return picked;
    }

    private SelectedTrack PickCandidate(PlaylistPlayMode mode, string targetKey, List<PlaylistTrack> pool, DateTime localNow, HashSet<string> excludeTrackKeys = null)
    {
        if (mode == PlaylistPlayMode.Sequential)
        {
            int cursor;
            _seqCursorByTarget.TryGetValue(targetKey, out cursor);
            var start = ((cursor % pool.Count) + pool.Count) % pool.Count;
            for (var k = 0; k < pool.Count; k++)
            {
                var idx = (start + k) % pool.Count;
                var t = pool[idx];
                if (excludeTrackKeys != null && excludeTrackKeys.Contains(TrackKeyFor(t))) continue;
                return new SelectedTrack { TargetKey = targetKey, TrackKey = TrackKeyFor(t), Track = t, PoolIndex = idx };
            }
            return null;
        }

        if (mode == PlaylistPlayMode.TimeWeightedRandom)
        {
            var candidates = new List<int>();
            var deltas = new List<TimeSpan?>();
            for (var i = 0; i < pool.Count; i++)
            {
                var tk = TrackKeyFor(pool[i]);
                if (excludeTrackKeys != null && excludeTrackKeys.Contains(tk)) continue;
                candidates.Add(i);
                DateTime lastAt;
                if (_lastPlayedAtByTrack.TryGetValue(tk, out lastAt))
                    deltas.Add(localNow - lastAt);
                else
                    deltas.Add(null);
            }
            if (candidates.Count == 0) return null;

            var probs = ComputeTimeDecayProbabilities(deltas);
            var roll = _rng.NextDouble();
            var acc = 0.0;
            var chosen = candidates[candidates.Count - 1];
            for (var i = 0; i < probs.Length; i++)
            {
                acc += probs[i];
                if (roll < acc)
                {
                    chosen = candidates[i];
                    break;
                }
            }
            var tr = pool[chosen];
            return new SelectedTrack { TargetKey = targetKey, TrackKey = TrackKeyFor(tr), Track = tr, PoolIndex = chosen };
        }

        var window = ComputeNonRepeatWindow(pool.Count);
        var excluded = new HashSet<string>(StringComparer.Ordinal);
        for (var i = Math.Max(0, _recentShuffleKeys.Count - window); i < _recentShuffleKeys.Count; i++)
            excluded.Add(_recentShuffleKeys[i]);

        var eligible = new List<int>();
        for (var i = 0; i < pool.Count; i++)
        {
            var tk = TrackKeyFor(pool[i]);
            if (excluded.Contains(tk)) continue;
            if (excludeTrackKeys != null && excludeTrackKeys.Contains(tk)) continue;
            eligible.Add(i);
        }
        if (eligible.Count == 0)
        {
            // 窗口全部被排除时，只受本轮已失败候选限制，不重复抽失败项（F-L6）
            for (var i = 0; i < pool.Count; i++)
            {
                var tk = TrackKeyFor(pool[i]);
                if (excludeTrackKeys != null && excludeTrackKeys.Contains(tk)) continue;
                eligible.Add(i);
            }
        }
        if (eligible.Count == 0) return null;

        var pickedIdx = eligible[_rng.Next(eligible.Count)];
        var pickedTrack = pool[pickedIdx];
        return new SelectedTrack { TargetKey = targetKey, TrackKey = TrackKeyFor(pickedTrack), Track = pickedTrack, PoolIndex = pickedIdx };
    }

    private void RememberShuffleKey(string trackKey, int poolSize)
    {
        if (string.IsNullOrEmpty(trackKey)) return;
        _recentShuffleKeys.Add(trackKey);
        var maxKeep = Math.Max(20, Math.Min(60, poolSize));
        while (_recentShuffleKeys.Count > maxKeep) _recentShuffleKeys.RemoveAt(0);
    }
}
