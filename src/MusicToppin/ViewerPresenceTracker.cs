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
            if (name.Length > 0) _byName[name.ToLowerInvariant()] = utcNow;
        }
    }

    /// <summary>未观测过视为「保守在线」；已观测按最近一次观测距 now 是否超过 maxAge 判断。</summary>
    public bool IsPresent(long uid, string userName, DateTime utcNow, TimeSpan maxAge)
    {
        lock (_gate)
        {
            var hasRecord = false;
            var last = DateTime.MinValue;
            DateTime t;

            if (uid > 0 && _byUid.TryGetValue(uid, out t))
            {
                hasRecord = true;
                last = t;
            }

            var name = (userName ?? "").Trim();
            if (name.Length > 0 && _byName.TryGetValue(name.ToLowerInvariant(), out t))
            {
                hasRecord = true;
                if (t > last) last = t;
            }

            if (!hasRecord) return true;
            if (last > utcNow) return true; // 时钟回拨/未来时间保守按在线

            var age = utcNow - last;
            return age <= maxAge;
        }
    }
}
