using System;
using System.Collections.Generic;

namespace MusicToppin;

/// <summary>
/// 投票切歌计数器：按当前歌曲收集不同观众的「切歌」票，超过阈值就切歌。
/// 纯逻辑，方便离线测试。
/// </summary>
internal sealed class VoteSkipTracker
{
    private readonly Dictionary<string, DateTime> _votes = new Dictionary<string, DateTime>(StringComparer.Ordinal);

    public int Count
    {
        get { return _votes.Count; }
    }

    public void Reset()
    {
        _votes.Clear();
    }

    /// <summary>投一票；同一观众在当前歌曲内只能投一次。返回 true 表示这是一张新票。</summary>
    public bool TryAdd(string userKey, out int count)
    {
        if (string.IsNullOrWhiteSpace(userKey))
        {
            count = _votes.Count;
            return false;
        }

        if (_votes.ContainsKey(userKey))
        {
            count = _votes.Count;
            return false;
        }

        _votes[userKey] = DateTime.UtcNow;
        count = _votes.Count;
        return true;
    }
}
