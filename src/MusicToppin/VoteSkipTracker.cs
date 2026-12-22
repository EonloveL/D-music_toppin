using System.Collections.Generic;

namespace MusicToppin;

/// <summary>
/// 投票切歌计数器：按当前歌曲收集不同观众的「切歌」票，换歌/切策略时清零。
/// 纯逻辑，方便离线测试。
/// </summary>
internal sealed class VoteSkipTracker
{
    private readonly HashSet<string> _voters = new HashSet<string>(System.StringComparer.Ordinal);

    public int Count
    {
        get { return _voters.Count; }
    }

    public void Reset()
    {
        _voters.Clear();
    }

    /// <summary>投一票；同一观众在当前歌曲内只能投一次。返回 true 表示这是一张新票。</summary>
    public bool TryAdd(string userKey, out int count)
    {
        if (string.IsNullOrWhiteSpace(userKey))
        {
            count = _voters.Count;
            return false;
        }

        var added = _voters.Add(userKey);
        count = _voters.Count;
        return added;
    }
}
