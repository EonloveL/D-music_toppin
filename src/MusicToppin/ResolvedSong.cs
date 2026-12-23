namespace MusicToppin;

/// <summary>解析出来的可播放条目。各平台 resolver 的统一产物。</summary>
internal sealed class ResolvedSong
{
    public string Title = "";
    public string Artist = "";
    public string AudioUrl = "";
    public string BackupUrl = "";
    public TimeSpan Duration = TimeSpan.Zero;
    public string SourceLabel = "B站";
    public string PageUrl = "";
    /// <summary>平台精确 ID（网易云数字 ID / QQ songmid / B站 BV 号 / 本地曲目 ID）。</summary>
    public string TrackId = "";
    /// <summary>本地音频文件绝对路径（仅本地曲库播放时填充，用于读取同名 .lrc）。</summary>
    public string LocalPath = "";
    /// <summary>专辑封面图 URL（仅黑胶卡片样式使用；空 = 回退经典黑胶）。</summary>
    public string CoverUrl = "";
}
