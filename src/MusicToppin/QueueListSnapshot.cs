namespace MusicToppin;

/// <summary>点歌列表单行：歌名/点歌人/平台全部取自同一个 QueueItem，避免跨来源拼接错位。</summary>
internal sealed class QueueDisplayRow
{
    public bool Current;
    public string Title = "";
    public string Requester = "";
    public string Platform = "";
    public bool Pinned;
    public int PriorityTier;
}

internal static class QueueListSnapshot
{
    /// <summary>
    /// 生成「当前行（如有） + 前 maxPending 首待播」快照：
    /// 当前行与待播行都由各自 QueueItem 自身字段组成，待播编号（不含当前行）由前端按非 current 行顺序 1..N 生成。
    /// </summary>
    public static List<QueueDisplayRow> Build(RequestQueue queue, int maxPending)
    {
        var rows = new List<QueueDisplayRow>();
        if (queue == null) return rows;

        if (queue.Current != null) rows.Add(ToRow(queue.Current, true));

        var limit = Math.Max(0, Math.Min(maxPending, queue.Items.Count));
        for (var i = 0; i < limit; i++) rows.Add(ToRow(queue.Items[i], false));
        return rows;
    }

    private static QueueDisplayRow ToRow(QueueItem item, bool current)
    {
        return new QueueDisplayRow
        {
            Current = current,
            Title = item.DisplayName ?? "",
            Requester = item.Requester ?? "",
            Platform = item.Platform ?? "",
            Pinned = item.Pinned,
            PriorityTier = item.PriorityTier
        };
    }
}
