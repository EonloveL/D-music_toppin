namespace MusicToppin;

internal enum QueueRejectReason
{
    None = 0,
    Empty,
    Duplicate,
    UserCooldown,
    SongCooldown,
    RequesterLimit,
    Full,
    InsufficientLevel
}

internal sealed class QueueResult
{
    public bool Accepted;
    public QueueRejectReason Reason;
    public string Message;
    public QueueItem Item;
    public int Position;
}

/// <summary>队列里的一首歌。</summary>
internal sealed class QueueItem
{
    public string Id = Guid.NewGuid().ToString("N").Substring(0, 8);
    public SongRequest Request;
    public DateTime AddedAtUtc = DateTime.UtcNow;

    // 解析后填充
    public string Title = "";
    public string Artist = "";
    public string SourceLabel = "";
    public string ResolvedUrl = "";
    public string TrackId = "";
    public TimeSpan Duration = TimeSpan.Zero;
    public bool Resolved;

    public const int PriorityNormal = 0;
    public const int PriorityGift = 1;
    public const int PrioritySuperChat = 2;

    /// <summary>队列插队层级：2=SC 付费点歌，1=本场送礼优先点歌，0=普通点歌（同级按先来后到顺序播）。</summary>
    public int PriorityTier;

    /// <summary>显式置顶标记（仅付费留言原文含「置顶」或主播手动置顶；不随自动插队设置，也不会自动清除）。</summary>
    public bool Pinned;

    /// <summary>本项入队时是否消耗了送礼插队资格（未实际播成被拒/移除时用于幂等退还）。</summary>
    public bool UsedGiftPriority;
    public long GiftPriorityUid;
    public string GiftPriorityUserName = "";
    public long GiftPriorityEpoch;

    /// <summary>关联的点歌历史条目（入队时创建，预览/正式解析后回填元数据；恢复热更新队列等场景可为 null）。</summary>
    internal RequestHistoryEntry HistoryEntry;

    /// <summary>来源付费留言的 B 站 id（0 = 普通点歌）；撤回 SC 时用来撤歌。</summary>
    public long SourceSuperChatId;
    /// <summary>是否为本地测试点歌（由入队调用方显式标记，不靠昵称/UID 猜测）。</summary>
    public bool IsLocalTestRequest;
    /// <summary>是否豁免黑名单检查（热更新升级恢复队列专用）。</summary>
    public bool SkipBlacklistCheck;
    /// <summary>是否豁免时长上限检查（热更新恢复升级瞬间正在播的歌曲专用，保证断点续播不被新设上限打断）。</summary>
    public bool SkipDurationCheck;
    /// <summary>本次入队是否写入了冷却时间戳（内部用于拒绝时精确回滚）。</summary>
    internal bool CountsCooldown;

    /// <summary>队列列表显示的平台：已解析用实际平台，未解析按请求前缀推断。</summary>
    public string Platform
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SourceLabel)) return SourceLabel;
            if (Request == null) return "";
            switch (Request.Source)
            {
                case SongSource.Netease: return "网易云";
                case SongSource.QQ: return "QQ音乐";
                case SongSource.Bilibili: return "B站";
                case SongSource.Local: return "本地";
                default: return "自动";
            }
        }
    }

    public string DisplayName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Title)) return Title + (string.IsNullOrWhiteSpace(Artist) ? "" : " - " + Artist);
            return Request != null ? Request.Query : "（未知）";
        }
    }

    public string Requester
    {
        get { return Request != null ? Request.Requester : ""; }
    }

    /// <summary>正式解析/历史重解析后回写实际播放元数据；预览结果不得走此方法。</summary>
    public void ApplyResolved(ResolvedSong song)
    {
        if (song == null) return;
        Title = song.Title ?? "";
        Artist = song.Artist ?? "";
        SourceLabel = song.SourceLabel ?? "";
        ResolvedUrl = song.AudioUrl ?? "";
        if (!string.IsNullOrEmpty(song.TrackId)) TrackId = song.TrackId;
        Duration = song.Duration;
        Resolved = true;
    }

    /// <summary>仅当尚未正式解析（Resolved=false）时应用预览元数据；返回是否写入。需与正式解析同在 UI 线程执行。</summary>
    public bool ApplyPreview(string title, string artist, string sourceLabel, string trackId = "")
    {
        if (Resolved || string.IsNullOrWhiteSpace(title)) return false;
        Title = title;
        Artist = artist ?? "";
        SourceLabel = sourceLabel ?? "";
        if (!string.IsNullOrEmpty(trackId)) TrackId = trackId;
        return true;
    }
}

/// <summary>
/// 点歌队列核心：去重、用户冷却、歌曲冷却、长度上限。
/// 纯逻辑、无网络无 UI，可独立测试（V2 的 S1 切片）。
/// </summary>
internal sealed class RequestQueue
{
    private readonly List<QueueItem> _items = new List<QueueItem>();
    private readonly Dictionary<string, DateTime> _songSeenUtc = new Dictionary<string, DateTime>(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTime> _userLastUtc = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

    public int MaxSize { get; set; } = 20;
    /// <summary>
    /// 同一观众在待播 + 正在播放里最多占几首；0 = 不限（由 AppSettings 默认设为 3）。
    /// 豁免由 ignoreRequesterLimit 调用方控制（付费 SC、升级恢复、本地测试）；主播手动「上一首」产生的前进暂存栈不占用本队列统计。
    /// </summary>
    public int MaxPerRequester { get; set; }
    public TimeSpan UserCooldown { get; set; } = TimeSpan.FromSeconds(30);
    public TimeSpan SongCooldown { get; set; } = TimeSpan.FromMinutes(5);
    /// <summary>严格防重（跨关键词/跨平台查重）：默认关闭，保持原有 5 分钟同键冷却语义。</summary>
    public bool StrictDedupe { get; set; }
    public DateTime? CurrentSinceUtc { get; private set; }

    public event Action Changed;

    public QueueItem Current { get; private set; }

    public int Count
    {
        get { return _items.Count; }
    }

    public IReadOnlyList<QueueItem> Items
    {
        get { return _items; }
    }

    private static string RequesterIdentity(SongRequest request)
    {
        if (request == null) return "";
        if (request.RequesterUid > 0) return "u:" + request.RequesterUid;
        var name = (request.Requester ?? "").Trim();
        return name.Length == 0 ? "" : "n:" + name.ToLowerInvariant();
    }

    private int CountByRequester(string requesterKey)
    {
        var count = 0;
        if (Current != null && string.Equals(RequesterIdentity(Current.Request), requesterKey, StringComparison.Ordinal)) count++;
        foreach (var item in _items)
        {
            if (item != null && !ReferenceEquals(item, Current) &&
                string.Equals(RequesterIdentity(item.Request), requesterKey, StringComparison.Ordinal))
            {
                count++;
            }
        }
        return count;
    }

    private static string UserKey(SongRequest request)
    {
        if (request == null) return "";
        if (request.RequesterUid > 0) return "u:" + request.RequesterUid;
        return string.IsNullOrEmpty(request.Requester) ? "" : "n:" + request.Requester;
    }

    public QueueResult Enqueue(SongRequest request, bool ignoreLimits = false, bool allowOverflow = false, bool ignoreRequesterLimit = false)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Query))
        {
            return Reject(QueueRejectReason.Empty, "点歌内容为空");
        }

        var now = DateTime.UtcNow;
        var userKey = UserKey(request);

        // 同一用户在冷却时间内只能点一次（按 uid，同名观众不互相影响、改昵称也绕不过）
        if (!ignoreLimits && UserCooldown > TimeSpan.Zero && userKey.Length > 0)
        {
            DateTime last;
            if (_userLastUtc.TryGetValue(userKey, out last) && now - last < UserCooldown)
            {
                var wait = (int)Math.Ceiling((UserCooldown - (now - last)).TotalSeconds);
                return Reject(QueueRejectReason.UserCooldown, request.Requester + " 还需等待 " + wait + " 秒");
            }
        }

        // 同一首歌在冷却时间内不能重复点（含队列里已有的）
        var key = request.DedupeKey;
        if (!ignoreLimits && SongCooldown > TimeSpan.Zero)
        {
            DateTime seen;
            if (_songSeenUtc.TryGetValue(key, out seen) && now - seen < SongCooldown)
            {
                return Reject(QueueRejectReason.SongCooldown, "这首歌刚点过，换一首吧");
            }

            foreach (var existing in _items)
            {
                if (existing.Request != null && string.Equals(existing.Request.DedupeKey, key, StringComparison.Ordinal))
                {
                    return Reject(QueueRejectReason.Duplicate, "队列里已经有这首歌了");
                }
            }

            // 正在播的这首也要算：解析后 Source 会从 Auto 改成实际平台，
            // 只用 _items 会漏掉「Auto 点歌 → 已解析为网易云」的重复点歌。
            if (Current != null && Current.Request != null &&
                string.Equals(Current.Request.DedupeKey, key, StringComparison.Ordinal))
            {
                return Reject(QueueRejectReason.Duplicate, "这首歌正在播放");
            }
        }

        // 严格防重（跨关键词/跨平台查重）：只要在播或待播里已有同一首歌就拒绝
        if (!ignoreLimits && StrictDedupe)
        {
            if (Current != null && IsStrictSameSong(request, Current))
            {
                return Reject(QueueRejectReason.Duplicate, "这首歌正在播放（严格防重）");
            }
            foreach (var existing in _items)
            {
                if (IsStrictSameSong(request, existing))
                {
                    return Reject(QueueRejectReason.Duplicate, "队列里已经有同一首歌了（严格防重）");
                }
            }
        }

        // 每人上限：待播队列 + 当前正在播放都算（按 UID 优先，昵称兜底）
        var requesterKey = RequesterIdentity(request);
        if (!ignoreRequesterLimit && MaxPerRequester > 0 && requesterKey.Length > 0)
        {
            var mine = CountByRequester(requesterKey);
            if (mine >= MaxPerRequester)
            {
                return Reject(QueueRejectReason.RequesterLimit,
                    request.Requester + " 在队列中已有 " + mine + " 首（每人上限 " + MaxPerRequester + " 首，含正在播放）");
            }
        }

        // 付费留言允许少量溢出（最多 +3），避免「队列已满」把付费置顶直接拒掉
        var limit = MaxSize + (allowOverflow ? 3 : 0);
        if (_items.Count >= limit)
        {
            return Reject(QueueRejectReason.Full, "队列已满（" + limit + " 首）");
        }

        var item = new QueueItem { Request = request, AddedAtUtc = now, CountsCooldown = !ignoreLimits };
        _items.Add(item);

        if (!ignoreLimits)
        {
            _songSeenUtc[key] = now;
            if (userKey.Length > 0) _userLastUtc[userKey] = now;
        }

        RaiseChanged();

        return new QueueResult
        {
            Accepted = true,
            Reason = QueueRejectReason.None,
            Message = "已加入队列（第 " + _items.Count + " 位）",
            Item = item,
            Position = _items.Count
        };
    }

    /// <summary>取下一首（不出队）：给解析器预取用。</summary>
    public QueueItem PeekNext()
    {
        return _items.Count > 0 ? _items[0] : null;
    }

    /// <summary>取下一首并出队，成为当前播放项；要求先 ClearCurrent()（Current 非空时不覆盖、返回 null）。</summary>
    public QueueItem TakeNext()
    {
        if (_items.Count == 0 || Current != null) return null;

        var item = _items[0];
        _items.RemoveAt(0);
        Current = item;
        CurrentSinceUtc = DateTime.UtcNow;
        RaiseChanged();
        return item;
    }

    /// <summary>播放结束/切歌后清空当前项。</summary>
    public void ClearCurrent()
    {
        Current = null;
        CurrentSinceUtc = null;
        RaiseChanged();
    }

    /// <summary>回退到队列里已经播放过的一首：恢复 Current 用于去重，不重新入队；Current 非空时不覆盖。</summary>
    public bool RestoreCurrent(QueueItem item)
    {
        if (item == null || Current != null) return false;
        Current = item;
        CurrentSinceUtc = DateTime.UtcNow;
        RaiseChanged();
        return true;
    }

    /// <summary>
    /// 时长上限等原因拒绝一个已入队（可能正在 Current 或仍在待播列表）的项：
    /// 移出队列并仅在冷却时间戳仍属于本次入队时回滚冷却，避免误清后续新点歌的冷却；不占黑名单/历史/每人配额。
    /// </summary>
    public bool ReleaseRejectedItem(QueueItem item)
    {
        if (item == null) return false;
        var changed = false;

        for (var i = _items.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(_items[i], item))
            {
                _items.RemoveAt(i);
                changed = true;
            }
        }

        if (ReferenceEquals(Current, item))
        {
            Current = null;
            CurrentSinceUtc = null;
            changed = true;
        }

        if (item.CountsCooldown && item.Request != null)
        {
            var key = item.Request.DedupeKey;
            DateTime seen;
            if (!string.IsNullOrEmpty(key) && _songSeenUtc.TryGetValue(key, out seen) && seen == item.AddedAtUtc)
            {
                _songSeenUtc.Remove(key);
                changed = true;
            }

            var userKey = UserKey(item.Request);
            DateTime ulast;
            if (userKey.Length > 0 && _userLastUtc.TryGetValue(userKey, out ulast) && ulast == item.AddedAtUtc)
            {
                _userLastUtc.Remove(userKey);
                changed = true;
            }
        }

        item.CountsCooldown = false;
        if (changed) RaiseChanged();
        return changed;
    }

    /// <summary>按队列序号（1 起，和托盘列表一致）移除还没轮到的歌；成功返回被移除的项。</summary>
    public QueueItem RemoveAt(int oneBasedPosition)
    {
        if (oneBasedPosition < 1 || oneBasedPosition > _items.Count) return null;

        var item = _items[oneBasedPosition - 1];
        _items.RemoveAt(oneBasedPosition - 1);
        RaiseChanged();
        return item;
    }

    private static string NormalizeSongToken(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        return System.Text.RegularExpressions.Regex.Replace(s.Trim(), @"\s+", "").ToLowerInvariant();
    }

    private static bool IsStrictSameSong(SongRequest req, QueueItem existing)
    {
        if (req == null || existing == null) return false;
        var normReq = NormalizeSongToken(req.Query);
        if (normReq.Length == 0) return false;

        // BV 视频只与视频互比（BV 号大小写敏感，直接原文比较）
        if (req.IsVideo)
        {
            return existing.Request != null && existing.Request.IsVideo &&
                   string.Equals((req.Query ?? "").Trim(), (existing.Request.Query ?? "").Trim(), StringComparison.Ordinal);
        }

        // 精确 ID 请求：与已有 TrackId 或已有 IsId 请求双向匹配（区分网易云与 QQ 同数值 ID，防跨平台误去重）
        if (req.IsId)
        {
            var samePlatform = existing.Request == null ||
                               existing.Request.Source == req.Source ||
                               req.Source == SongSource.Auto ||
                               existing.Request.Source == SongSource.Auto;
            // songmid 等字母数字 ID 为 Base62 大小写敏感（纯数字 ID 无大小写问题），统一按原文精确比较
            if (samePlatform && !string.IsNullOrEmpty(existing.TrackId) &&
                string.Equals(req.Query.Trim(), existing.TrackId.Trim(), StringComparison.Ordinal))
                return true;
            if (samePlatform && existing.Request != null && existing.Request.IsId &&
                string.Equals(req.Query.Trim(), (existing.Request.Query ?? "").Trim(), StringComparison.Ordinal))
                return true;
        }

        // 跨前缀规范化关键词相同（Auto 与 wy/qq 前缀同一关键词）
        if (existing.Request != null && !existing.Request.IsId && !existing.Request.IsVideo)
        {
            var normExistQ = NormalizeSongToken(existing.Request.Query);
            if (normExistQ.Length > 0 && string.Equals(normReq, normExistQ, StringComparison.Ordinal))
                return true;
        }

        // 与已解析/预览出的真实歌名（或歌名+歌手组合）严格相等匹配，不误伤《晴天娃娃》
        if (!req.IsId && !string.IsNullOrWhiteSpace(existing.Title))
        {
            var compactTitle = NormalizeSongToken(existing.Title);
            if (string.Equals(normReq, compactTitle, StringComparison.Ordinal))
                return true;
            if (!string.IsNullOrWhiteSpace(existing.Artist))
            {
                var compactArtist = NormalizeSongToken(existing.Artist);
                if (compactArtist.Length > 0 &&
                    (string.Equals(normReq, compactTitle + compactArtist, StringComparison.Ordinal) ||
                     string.Equals(normReq, compactArtist + compactTitle, StringComparison.Ordinal)))
                    return true;
            }
        }
        return false;
    }

    /// <summary>把队列里的一首歌从一个序号挪到另一个序号（0 起）。</summary>
    public bool Move(int fromIndex, int toIndex)
    {
        if (fromIndex == toIndex) return true;
        if (fromIndex < 0 || fromIndex >= _items.Count) return false;
        if (toIndex < 0 || toIndex >= _items.Count) return false;

        var item = _items[fromIndex];
        _items.RemoveAt(fromIndex);
        _items.Insert(toIndex, item);
        RaiseChanged();
        return true;
    }

    /// <summary>移除某个观众还没轮到的第一首（按 uid，避免同名观众误删）。</summary>
    public QueueItem RemoveByRequesterUid(long uid)
    {
        if (uid <= 0) return null;

        for (var i = 0; i < _items.Count; i++)
        {
            if (_items[i].Request != null && _items[i].Request.RequesterUid == uid)
            {
                var item = _items[i];
                _items.RemoveAt(i);
                RaiseChanged();
                return item;
            }
        }
        return null;
    }

    /// <summary>按歌名/关键词找唯一匹配的待播项（不删除）；matches 告诉你命中了几首。</summary>
    public QueueItem FindByKeyword(string keyword, out int matches)
    {
        matches = 0;
        QueueItem found = null;

        if (string.IsNullOrWhiteSpace(keyword)) return null;

        for (var i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            var name = item.DisplayName ?? "";
            var query = item.Request != null ? item.Request.Query : "";

            if (name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                query.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                matches++;
                if (found == null) found = item;
            }
        }

        return matches == 1 ? found : null;
    }

    /// <summary>按歌名/关键词找唯一匹配的待播项并移除；matches 告诉你命中了几首。</summary>
    public QueueItem RemoveByKeyword(string keyword, out int matches)
    {
        var found = FindByKeyword(keyword, out matches);
        if (found == null) return null;

        _items.Remove(found);
        RaiseChanged();
        return found;
    }

    /// <summary>把自己的点歌撤掉（还没轮到的话）。</summary>
    public bool RemoveByRequester(string requester)
    {
        for (var i = _items.Count - 1; i >= 0; i--)
        {
            if (string.Equals(_items[i].Requester, requester, StringComparison.Ordinal))
            {
                _items.RemoveAt(i);
                RaiseChanged();
                return true;
            }
        }
        return false;
    }

    public bool Remove(string id)
    {
        for (var i = 0; i < _items.Count; i++)
        {
            if (string.Equals(_items[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                _items.RemoveAt(i);
                RaiseChanged();
                return true;
            }
        }
        return false;
    }

    public void Clear()
    {
        _items.Clear();
        RaiseChanged();
    }

    /// <summary>
    /// 分层先来后到插队（SC &gt; 本场送礼 &gt; 普通点歌，同级按到达顺序排在后方）。
    /// pinned 仅在本调用显式传入时改写「置顶」标记（自动插队不应把它当置顶）；返回插队后的 1 起位置，未找到返回 -1。
    /// </summary>
    public int InsertByPriority(string id, int priorityTier, bool? pinned = null)
    {
        QueueItem item = null;
        var currentIndex = -1;
        for (var i = 0; i < _items.Count; i++)
        {
            if (string.Equals(_items[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                item = _items[i];
                currentIndex = i;
                break;
            }
        }
        if (item == null) return -1;

        item.PriorityTier = Math.Max(0, priorityTier);
        if (pinned.HasValue) item.Pinned = pinned.Value;
        _items.RemoveAt(currentIndex);

        var insertIdx = _items.Count;
        for (var i = 0; i < _items.Count; i++)
        {
            if (_items[i].PriorityTier < item.PriorityTier)
            {
                insertIdx = i;
                break;
            }
        }
        _items.Insert(insertIdx, item);
        RaiseChanged();
        return insertIdx + 1;
    }

    /// <summary>顶歌：把某一首挪到最前面。pinned 只在本调用显式传入时修改 📌 标记。</summary>
    public bool Promote(string id, bool? pinned = null)
    {
        for (var i = 0; i < _items.Count; i++)
        {
            if (!string.Equals(_items[i].Id, id, StringComparison.OrdinalIgnoreCase)) continue;

            var item = _items[i];
            if (pinned.HasValue) item.Pinned = pinned.Value;
            if (i > 0)
            {
                _items.RemoveAt(i);
                _items.Insert(0, item);
            }
            RaiseChanged();
            return true;
        }
        return false;
    }

    /// <summary>清理过期的冷却记录，避免字典无限增长（定时调用）。</summary>
    public void TrimCooldowns()
    {
        var now = DateTime.UtcNow;

        var staleSongs = new List<string>();
        foreach (var pair in _songSeenUtc)
        {
            if (now - pair.Value > SongCooldown) staleSongs.Add(pair.Key);
        }
        foreach (var key in staleSongs) _songSeenUtc.Remove(key);

        var staleUsers = new List<string>();
        foreach (var pair in _userLastUtc)
        {
            if (now - pair.Value > UserCooldown) staleUsers.Add(pair.Key);
        }
        foreach (var user in staleUsers) _userLastUtc.Remove(user);
    }

    private QueueResult Reject(QueueRejectReason reason, string message)
    {
        return new QueueResult { Accepted = false, Reason = reason, Message = message };
    }

    private void RaiseChanged()
    {
        var handler = Changed;
        if (handler == null) return;
        try { handler(); }
        catch (Exception ex) { Logger.Write("queue changed: " + ex.Message); }
    }
}
