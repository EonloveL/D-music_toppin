namespace MusicToppin;

/// <summary>任务栏歌词条要显示的快照（纯数据，方便单测）。</summary>
internal sealed class TaskbarLyricsState
{
    public bool Visible;
    public string Title = "";
    public string Artist = "";
    public string Lyric = "";
    public string NextLyric = "";
    public bool HasLyric;
    public bool LyricsLoading;
    public bool Playing;
    public bool HasProgress;
    public double Progress;
}

/// <summary>
/// 任务栏歌词条的状态计算：把 NowPlaying（本应用 / SMTC / 窗口标题兜底）和
/// LyricsService 的快照合成「显示什么」；不含 Win32 和 WinForms，方便离线测试。
/// </summary>
internal static class TaskbarLyricsModel
{
    public static TaskbarLyricsState Build(NowPlaying np, LyricsSnapshot lyrics, bool enabled)
    {
        var state = new TaskbarLyricsState();
        if (!enabled || !np.HasSession || string.IsNullOrWhiteSpace(np.Title)) return state;

        state.Visible = true;
        state.Title = np.Title ?? "";
        state.Artist = np.Artist ?? "";
        state.Playing = np.Playing;
        state.HasProgress = np.HasTimeline && np.Duration > TimeSpan.Zero;
        if (state.HasProgress)
        {
            var total = np.Duration.TotalSeconds;
            var pos = np.Position.TotalSeconds;
            state.Progress = total > 0 ? Math.Max(0, Math.Min(1, pos / total)) : 0;
        }

        state.LyricsLoading = lyrics != null && lyrics.Loading;
        var lines = lyrics != null ? lyrics.Lines : null;
        if (lines == null || lines.Count == 0) return state;

        state.HasLyric = true;

        // 既没有真实时间轴、也没有估算时钟（窗口标题兜底）：只显示首行，不假装歌词在滚动
        if (!np.HasTimeline && !np.TimelineEstimated)
        {
            state.Lyric = lines[0].Text ?? "";
            return state;
        }

        var posSec = np.Position.TotalSeconds;
        var before = posSec < lines[0].Time.TotalSeconds;
        var idx = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Time.TotalSeconds <= posSec + 0.15) idx = i;
            else if (lines[i].Time.TotalSeconds > posSec) break;
        }

        if (before)
        {
            state.Lyric = "";
            state.NextLyric = lines[0].Text ?? "";
            return state;
        }

        state.Lyric = lines[idx].Text ?? "";
        var next = idx + 1;
        while (next < lines.Count && lines[next].Time == lines[idx].Time) next++;
        state.NextLyric = next < lines.Count ? (lines[next].Text ?? "") : "";
        return state;
    }

    /// <summary>歌词行实际显示文本：当前行，开场前显示首行；没有歌词时给出加载/暂无提示。</summary>
    public static string LyricDisplayText(TaskbarLyricsState state)
    {
        if (state == null) return "";
        if (!string.IsNullOrEmpty(state.Lyric)) return state.Lyric;
        if (!string.IsNullOrEmpty(state.NextLyric)) return state.NextLyric;
        if (state.LyricsLoading) return "歌词加载中…";
        return "暂无歌词";
    }
}
