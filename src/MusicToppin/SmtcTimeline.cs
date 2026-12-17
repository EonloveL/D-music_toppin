namespace MusicToppin;

/// <summary>SMTC 时间轴计算：Position 只对应 LastUpdatedTime 那一刻，播放中需要按经过时间外推。</summary>
internal static class SmtcTimeline
{
    public static TimeSpan EffectivePosition(TimeSpan position, TimeSpan duration, bool playing,
        DateTimeOffset lastUpdated, DateTimeOffset now)
    {
        var result = position;
        if (playing && lastUpdated != default(DateTimeOffset))
        {
            var elapsed = now - lastUpdated;
            if (elapsed > TimeSpan.Zero && elapsed < TimeSpan.FromHours(12))
            {
                result += elapsed;
            }
        }

        if (result < TimeSpan.Zero) result = TimeSpan.Zero;
        if (duration > TimeSpan.Zero && result > duration) result = duration;
        return result;
    }
}
