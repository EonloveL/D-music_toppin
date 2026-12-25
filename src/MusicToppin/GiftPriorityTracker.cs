using System;
using System.Collections.Generic;

namespace MusicToppin;

/// <summary>
/// 本场直播送礼 / 上舰优先点歌资格追踪器（仅内存、线程安全、单次消耗）。
/// 按 UID 与昵称分桶存储，避免不同 UID 同名观众相互抢占；无 UID 的礼物（如本地测试）回退按昵称匹配。
/// 内部维护场次 epoch：下播/断线/关开关 Reset 时自增，旧场次队列项迟到的资格返还会被拒绝，避免污染新一场。
/// </summary>
internal sealed class GiftPriorityTracker
{
    private readonly object _lock = new object();
    private readonly HashSet<string> _uidKeys = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> _nameKeys = new HashSet<string>(StringComparer.Ordinal);
    private long _epoch;

    /// <summary>当前场次代次；消费资格时随队列项记录，用于限定可返还的场次范围。</summary>
    public long CurrentEpoch
    {
        get { lock (_lock) return _epoch; }
    }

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

    /// <summary>返还一次已消费的送礼插队资格（仅同一场次 epoch 有效，幂等由调用方保证）。返回是否实际返还。</summary>
    public bool Refund(long uid, string userName, long epochAtConsume)
    {
        lock (_lock)
        {
            if (epochAtConsume != _epoch) return false;
            if (uid > 0)
            {
                _uidKeys.Add("u:" + uid);
                return true;
            }
            if (!string.IsNullOrWhiteSpace(userName))
            {
                _nameKeys.Add("n:" + userName.Trim().ToLowerInvariant());
                return true;
            }
            return false;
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
            _epoch++;
        }
    }
}
