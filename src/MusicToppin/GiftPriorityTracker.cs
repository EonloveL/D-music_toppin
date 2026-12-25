using System;
using System.Collections.Generic;

namespace MusicToppin;

/// <summary>
/// 本场直播送礼 / 上舰优先点歌资格追踪器（仅内存、线程安全、单次消耗）。
/// 按 UID 与昵称分桶存储，避免不同 UID 同名观众相互抢占；无 UID 的礼物（如本地测试）回退按昵称匹配。
/// </summary>
internal sealed class GiftPriorityTracker
{
    private readonly object _lock = new object();
    private readonly HashSet<string> _uidKeys = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> _nameKeys = new HashSet<string>(StringComparer.Ordinal);

    public int Count
    {
        get { lock (_lock) return _uidKeys.Count + _nameKeys.Count; }
    }

    public void RecordGift(long uid, string userName)
    {
        lock (_lock)
        {
            if (uid > 0)
            {
                _uidKeys.Add("u:" + uid);
            }
            else if (!string.IsNullOrWhiteSpace(userName))
            {
                _nameKeys.Add("n:" + userName.Trim().ToLowerInvariant());
            }
        }
    }

    public bool HasPriority(long uid, string userName)
    {
        lock (_lock)
        {
            if (uid > 0 && _uidKeys.Contains("u:" + uid)) return true;
            if (!string.IsNullOrWhiteSpace(userName) && _nameKeys.Contains("n:" + userName.Trim().ToLowerInvariant())) return true;
            return false;
        }
    }

    public bool TryConsume(long uid, string userName)
    {
        lock (_lock)
        {
            if (uid > 0 && _uidKeys.Remove("u:" + uid)) return true;
            if (!string.IsNullOrWhiteSpace(userName) && _nameKeys.Remove("n:" + userName.Trim().ToLowerInvariant())) return true;
            return false;
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _uidKeys.Clear();
            _nameKeys.Clear();
        }
    }
}
