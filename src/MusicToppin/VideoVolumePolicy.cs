namespace MusicToppin;

/// <summary>视频点播（B 站 BV）独立音量与软件增益策略（纯逻辑，无 WinForms/WebView2 依赖）。</summary>
internal static class VideoVolumePolicy
{
    public const int FollowPlayerVolume = -1;
    public const int MinPercent = 0;
    public const int MaxPercent = 200;

    /// <summary>归一化设置值：负数统一为 -1（跟随点歌音量），其余夹到 0–200。</summary>
    public static int ClampSetting(int value)
    {
        if (value < 0) return FollowPlayerVolume;
        return value > MaxPercent ? MaxPercent : value;
    }

    /// <summary>计算当前实际生效音量百分比（0–200）。跟随模式时取点歌音量（0–100）。</summary>
    public static int ResolveEffectivePercent(int videoVolumeSetting, int playerVolumePercent)
    {
        var setting = ClampSetting(videoVolumeSetting);
        if (setting == FollowPlayerVolume)
        {
            return Math.Max(0, Math.Min(100, playerVolumePercent));
        }
        return setting;
    }

    public static bool NeedsWebAudioGain(int effectivePercent)
    {
        return effectivePercent > 100;
    }

    public static bool IsBilibiliTrack(ResolvedSong song, string videoBvid)
    {
        if (!string.IsNullOrWhiteSpace(videoBvid)) return true;
        return song != null && string.Equals(song.SourceLabel, "B站", StringComparison.Ordinal);
    }

    public static string FormatMenuTitle(int videoVolumeSetting, int playerVolumePercent)
    {
        var setting = ClampSetting(videoVolumeSetting);
        if (setting == FollowPlayerVolume)
        {
            var follow = Math.Max(0, Math.Min(100, playerVolumePercent));
            return "视频点播音量：跟随点歌 (" + follow + "%)";
        }
        if (setting == 0) return "视频点播音量：静音";
        if (setting > 100) return "视频点播音量：" + setting + "%（增益）";
        return "视频点播音量：" + setting + "%";
    }
}
