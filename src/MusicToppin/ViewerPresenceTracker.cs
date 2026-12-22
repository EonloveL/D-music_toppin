namespace MusicToppin;

/// <summary>
/// 直播间观众活跃度记录（B 站不推送普通观众离场事件，只能按进场/弹幕/互动时间估算）。
/// 保守策略：从未观测到的点歌人返回「在线」（不跳过）；已观测但超过 TTL 才判为不在。
/// 纯内存、带锁，可离线测试。
/// </summary>
internal sealed class ViewerPresenceTracker
{
    private readonly object _gate = new object();
    private readonly Dictionary<long, DateTime> _byUid = new Dictionary<long, DateTime>();
    private readonly Dictionary<string, DateTime> _byName = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

    public void Reset()
    {
        lock (_gate)
        {
            _byUid.Clear();
            _byName.Clear();
        }
    }

    /// <summary>UID 优先：有 UID 只写 UID 表（不受同名观众影响）；无 UID 才写昵称兜底表（比较器忽略大小写）。</summary>
    public void Observe(long uid, string userName, DateTime utcNow)
    {
        var name = (userName ?? "").Trim();
        if (uid <= 0 && name.Length == 0) return;

        lock (_gate)
        {
            // 超大直播间防御性限内存：超限时清空（清成「未观测→保守不跳」，不会误杀）
            if (_byUid.Count >= 10000 || _byName.Count >= 10000)
            {
                _byUid.Clear();
                _byName.Clear();
            }

            if (uid > 0) _byUid[uid] = utcNow;
            else _byName[name] = utcNow;
        }
    }

    /// <summary>未观测过视为「保守在线」；有 UID 只按 UID 判定，无 UID 才按昵称兜底；未来时间戳保守按在线。</summary>
    public bool IsPresent(long uid, string userName, DateTime utcNow, TimeSpan maxAge)
    {
        lock (_gate)
        {
            bool hasRecord;
            var last = DateTime.MinValue;

            if (uid > 0)
            {
                hasRecord = _byUid.TryGetValue(uid, out last);
            }
            else
            {
                var name = (userName ?? "").Trim();
                hasRecord = name.Length > 0 && _byName.TryGetValue(name, out last);
                if (!hasRecord) return true;
            }

            if (!hasRecord) return true;
            if (last > utcNow) return true; // 时钟回拨/未来时间保守按在线

            var age = utcNow - last;
            return age <= maxAge;
        }
    }
}

/// <summary>点歌人离开跳过的纯策略：只有开关开启、弹幕已连接且正在开播、且已观测超过 TTL 才跳过。</summary>
internal static class AwaySkipPolicy
{
    public static bool ShouldSkip(bool settingEnabled, bool isConnected, int liveStatus, long uid, string userName,
        ViewerPresenceTracker tracker, DateTime utcNow, int ttlMinutes)
    {
        if (!settingEnabled || tracker == null) return false;
        if (!isConnected || liveStatus != 1) return false;

        var minutes = Math.Max(3, Math.Min(120, ttlMinutes));
        return !tracker.IsPresent(uid, userName, utcNow, TimeSpan.FromMinutes(minutes));
    }
}
