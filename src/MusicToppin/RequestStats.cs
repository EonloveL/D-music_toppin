using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MusicToppin;

internal enum StatsTimeRange
{
    Today = 0,
    Last7Days = 1,
    Last30Days = 2,
    All = 3
}

internal sealed class StatRankItem
{
    public string Name = "";
    public string Subtitle = "";
    public int Count;
    public double Percent;
}

internal sealed class RequestStatsReport
{
    public StatsTimeRange Range;
    public string RangeLabel = "";
    public int TotalRequests;
    public int UniqueSongs;
    public int UniqueArtists;
    public int UniqueRequesters;
    public int VideoCount;
    public int ManualCount;
    public int PeakHour = -1;
    public int PeakHourCount;
    public DateTime? FirstLocalTime;
    public DateTime? LastLocalTime;
    public List<StatRankItem> TopSongs = new List<StatRankItem>();
    public List<StatRankItem> TopArtists = new List<StatRankItem>();
    public List<StatRankItem> TopRequesters = new List<StatRankItem>();
    public List<StatRankItem> PlatformBreakdown = new List<StatRankItem>();
    public int[] HourlyCounts = new int[24];
    public bool HistoryCapped;
}

/// <summary>直播间点歌数据统计与 AI 年度报告提示词生成（纯逻辑、无 WinForms 依赖）。</summary>
internal static class RequestStatsBuilder
{
    public const string ManualRequesterLabel = "手动点播";

    public static string RangeLabel(StatsTimeRange range)
    {
        switch (range)
        {
            case StatsTimeRange.Today: return "今日";
            case StatsTimeRange.Last7Days: return "近 7 天";
            case StatsTimeRange.Last30Days: return "近 30 天";
            default: return "全部记录";
        }
    }

    public static RequestStatsReport Build(
        IList<RequestHistoryEntry> entries,
        StatsTimeRange range,
        DateTime? nowLocal = null)
    {
        var report = new RequestStatsReport
        {
            Range = range,
            RangeLabel = RangeLabel(range)
        };
        if (entries == null || entries.Count == 0) return report;

        report.HistoryCapped = entries.Count >= RequestHistoryStore.MaxEntries;

        var anchorLocal = (nowLocal ?? DateTime.Now).Date;
        DateTime? cutoffLocal = null;
        if (range == StatsTimeRange.Today) cutoffLocal = anchorLocal;
        else if (range == StatsTimeRange.Last7Days) cutoffLocal = anchorLocal.AddDays(-6);
        else if (range == StatsTimeRange.Last30Days) cutoffLocal = anchorLocal.AddDays(-29);

        var songCounts = new Dictionary<string, SongAgg>(StringComparer.Ordinal);
        var artistCounts = new Dictionary<string, LabelAgg>(StringComparer.Ordinal);
        var requesterCounts = new Dictionary<string, LabelAgg>(StringComparer.Ordinal);
        var platformCounts = new Dictionary<string, LabelAgg>(StringComparer.Ordinal);

        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (e == null || string.IsNullOrWhiteSpace(e.Title)) continue;

            var localTime = e.RequestedAtUtc.Kind == DateTimeKind.Local
                ? e.RequestedAtUtc
                : DateTime.SpecifyKind(e.RequestedAtUtc, DateTimeKind.Utc).ToLocalTime();

            if (cutoffLocal.HasValue && localTime.Date < cutoffLocal.Value) continue;

            report.TotalRequests++;
            if (!report.FirstLocalTime.HasValue || localTime < report.FirstLocalTime.Value)
                report.FirstLocalTime = localTime;
            if (!report.LastLocalTime.HasValue || localTime > report.LastLocalTime.Value)
                report.LastLocalTime = localTime;

            if (e.IsVideo) report.VideoCount++;

            var h = localTime.Hour;
            if (h >= 0 && h < 24)
            {
                report.HourlyCounts[h]++;
                if (report.HourlyCounts[h] > report.PeakHourCount)
                {
                    report.PeakHourCount = report.HourlyCounts[h];
                    report.PeakHour = h;
                }
            }

            var cleanTitle = e.Title.Trim();
            var cleanArtist = (e.Artist ?? "").Trim();
            var songKey = NormalizeKey(cleanTitle) + "\u0001" + NormalizeKey(cleanArtist);
            SongAgg sAgg;
            if (!songCounts.TryGetValue(songKey, out sAgg))
            {
                sAgg = new SongAgg { Title = cleanTitle, Artist = cleanArtist };
                songCounts[songKey] = sAgg;
            }
            sAgg.Count++;

            if (cleanArtist.Length > 0)
            {
                var aKey = NormalizeKey(cleanArtist);
                LabelAgg aAgg;
                if (!artistCounts.TryGetValue(aKey, out aAgg))
                {
                    aAgg = new LabelAgg { Label = cleanArtist };
                    artistCounts[aKey] = aAgg;
                }
                aAgg.Count++;
            }

            var req = (e.Requester ?? "").Trim();
            if (string.Equals(req, ManualRequesterLabel, StringComparison.Ordinal))
            {
                report.ManualCount++;
            }
            else if (req.Length > 0)
            {
                var rKey = NormalizeKey(req);
                LabelAgg rAgg;
                if (!requesterCounts.TryGetValue(rKey, out rAgg))
                {
                    rAgg = new LabelAgg { Label = req };
                    requesterCounts[rKey] = rAgg;
                }
                rAgg.Count++;
            }

            var plat = string.IsNullOrWhiteSpace(e.Platform) ? "未知平台" : e.Platform.Trim();
            var pKey = NormalizeKey(plat);
            LabelAgg pAgg;
            if (!platformCounts.TryGetValue(pKey, out pAgg))
            {
                pAgg = new LabelAgg { Label = plat };
                platformCounts[pKey] = pAgg;
            }
            pAgg.Count++;
        }

        report.UniqueSongs = songCounts.Count;
        report.UniqueArtists = artistCounts.Count;
        report.UniqueRequesters = requesterCounts.Count;

        var total = Math.Max(1, report.TotalRequests);

        report.TopSongs = songCounts.Values
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Title, StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .Select(x => new StatRankItem
            {
                Name = x.Title,
                Subtitle = x.Artist,
                Count = x.Count,
                Percent = x.Count * 100.0 / total
            }).ToList();

        report.TopArtists = artistCounts.Values
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Label, StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .Select(x => new StatRankItem
            {
                Name = x.Label,
                Count = x.Count,
                Percent = x.Count * 100.0 / total
            }).ToList();

        report.TopRequesters = requesterCounts.Values
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Label, StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .Select(x => new StatRankItem
            {
                Name = x.Label,
                Count = x.Count,
                Percent = x.Count * 100.0 / total
            }).ToList();

        report.PlatformBreakdown = platformCounts.Values
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Label, StringComparer.OrdinalIgnoreCase)
            .Select(x => new StatRankItem
            {
                Name = x.Label,
                Count = x.Count,
                Percent = x.Count * 100.0 / total
            }).ToList();

        return report;
    }

    public static string BuildSummaryText(RequestStatsReport report)
    {
        if (report == null) return "暂无点歌统计数据。";
        var sb = new StringBuilder();
        sb.AppendLine("【Music Toppin 直播间点歌统计 · " + report.RangeLabel + "】");
        if (report.TotalRequests == 0)
        {
            sb.AppendLine("当前时间范围内暂无点歌记录。");
            return sb.ToString();
        }

        if (report.FirstLocalTime.HasValue && report.LastLocalTime.HasValue)
        {
            sb.AppendLine("统计跨度：" +
                          report.FirstLocalTime.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) +
                          " ~ " +
                          report.LastLocalTime.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        }

        sb.AppendLine("总点歌数：" + report.TotalRequests + " 次（含视频点播 " + report.VideoCount + " 次，手动点播 " + report.ManualCount + " 次）");
        sb.AppendLine("去重曲目：" + report.UniqueSongs + " 首 | 涉及歌手：" + report.UniqueArtists + " 位 | 活跃点歌观众：" + report.UniqueRequesters + " 人");
        if (report.PeakHour >= 0)
        {
            sb.AppendLine("最热时段：" + report.PeakHour.ToString("00") + ":00 - " + report.PeakHour.ToString("00") + ":59（" + report.PeakHourCount + " 次）");
        }
        if (report.HistoryCapped)
        {
            sb.AppendLine("提示：历史仓库最多保留最近 " + RequestHistoryStore.MaxEntries + " 条记录。");
        }

        AppendRankSection(sb, "热门歌曲 Top 10", report.TopSongs, includeSubtitle: true);
        AppendRankSection(sb, "热门歌手 Top 10", report.TopArtists, includeSubtitle: false);
        AppendRankSection(sb, "头号点歌观众 Top 10", report.TopRequesters, includeSubtitle: false);
        AppendRankSection(sb, "平台分布", report.PlatformBreakdown, includeSubtitle: false);
        return sb.ToString();
    }

    public static string BuildAiPrompt(RequestStatsReport report, string roomOrStreamerName = "")
    {
        var sb = new StringBuilder();
        var cleanName = (roomOrStreamerName ?? "").Trim();

        sb.AppendLine("请你扮演一位温暖、幽默、很有审美感的「直播间音乐年度报告策划编辑」。");
        sb.AppendLine("请基于下面提供的真实点歌统计数据，为" + (cleanName.Length > 0 ? ("主播「" + cleanName + "」的直播间") : "我的直播间") +
                      "生成一份像网易云 / Spotify 年度听歌报告一样有仪式感、好读、适合分享到粉丝群或动态的「" +
                      (report != null ? report.RangeLabel : "阶段") + "点歌报告」。");
        sb.AppendLine();
        sb.AppendLine("要求：");
        sb.AppendLine("1. 严格基于以下数据，不要编造未出现的歌名、歌手、观众昵称或具体数字。");
        sb.AppendLine("2. 语言自然治愈、带一点恰到好处的趣味和陪伴感，避免生硬的报表腔。");
        sb.AppendLine("3. 请按以下结构输出：");
        sb.AppendLine("   - 【年度/阶段封面】：一句有记忆点的主题 Slogan + 3 个直播间音乐人格标签");
        sb.AppendLine("   - 【核心数据卡片】：用生动比喻解读点歌总数、曲目丰富度与观众参与度");
        sb.AppendLine("   - 【金曲与歌手榜】：解读最受欢迎的歌曲与最常被呼唤的歌手，猜测直播间听歌氛围");
        sb.AppendLine("   - 【头号点歌王致敬】：给榜单前几名观众写简短有趣的荣誉称号与颁奖词（若无人上榜则改为致谢手动点播与陪伴）");
        sb.AppendLine("   - 【昼夜听歌节奏】：根据时段分布描绘直播间最热闹的音乐时刻");
        sb.AppendLine("   - 【平台与彩蛋】：点评平台偏好与 B 站视频（BV）点播占比");
        sb.AppendLine("   - 【可直接发布的动态/群公告】：150 字以内精简文案（适合下播致谢或 B 站动态）");
        sb.AppendLine();
        sb.AppendLine("========== 真实统计数据 ==========");
        if (report == null || report.TotalRequests == 0)
        {
            sb.AppendLine("统计范围：" + (report != null ? report.RangeLabel : "全部记录"));
            sb.AppendLine("当前暂无点歌记录（请友好提示先积累一些直播点歌数据再生成正式报告）。");
            return sb.ToString();
        }

        sb.AppendLine("统计范围：" + report.RangeLabel);
        if (report.FirstLocalTime.HasValue && report.LastLocalTime.HasValue)
        {
            sb.AppendLine("时间跨度：" +
                          report.FirstLocalTime.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) +
                          " 至 " +
                          report.LastLocalTime.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        }
        sb.AppendLine("总点歌次数：" + report.TotalRequests);
        sb.AppendLine("去重曲目数：" + report.UniqueSongs);
        sb.AppendLine("涉及歌手数：" + report.UniqueArtists);
        sb.AppendLine("活跃点歌观众数（不含手动点播）：" + report.UniqueRequesters);
        sb.AppendLine("B 站视频（BV）点播次数：" + report.VideoCount);
        sb.AppendLine("主播手动点播次数：" + report.ManualCount);
        if (report.PeakHour >= 0)
        {
            sb.AppendLine("最热时段：" + report.PeakHour.ToString("00") + ":00-" + report.PeakHour.ToString("00") + ":59（共 " + report.PeakHourCount + " 次）");
        }
        if (report.HistoryCapped)
        {
            sb.AppendLine("数据备注：本地历史上限为最近 " + RequestHistoryStore.MaxEntries + " 条入队记录，请在报告结尾顺手注明统计口径。");
        }

        // 活跃时段概览（只列非零小时）
        var activeHours = new List<string>();
        for (var h = 0; h < 24; h++)
        {
            if (report.HourlyCounts[h] > 0)
                activeHours.Add(h.ToString("00") + "点:" + report.HourlyCounts[h] + "次");
        }
        if (activeHours.Count > 0)
        {
            sb.AppendLine("时段分布：" + string.Join("、", activeHours));
        }

        AppendRankSection(sb, "平台分布", report.PlatformBreakdown, includeSubtitle: false);
        AppendRankSection(sb, "热门歌曲 Top 10", report.TopSongs, includeSubtitle: true);
        AppendRankSection(sb, "热门歌手 Top 10", report.TopArtists, includeSubtitle: false);
        AppendRankSection(sb, "活跃点歌观众 Top 10", report.TopRequesters, includeSubtitle: false);

        sb.AppendLine("==================================");
        return sb.ToString();
    }

    private static void AppendRankSection(StringBuilder sb, string heading, List<StatRankItem> items, bool includeSubtitle)
    {
        sb.AppendLine();
        sb.AppendLine(heading + "：");
        if (items == null || items.Count == 0)
        {
            sb.AppendLine("- （暂无）");
            return;
        }
        for (var i = 0; i < items.Count; i++)
        {
            var it = items[i];
            var label = includeSubtitle && !string.IsNullOrWhiteSpace(it.Subtitle)
                ? (it.Name + " - " + it.Subtitle)
                : it.Name;
            sb.AppendLine((i + 1) + ". " + label + " — " + it.Count + " 次（" + it.Percent.ToString("0.0", CultureInfo.InvariantCulture) + "%）");
        }
    }

    private static string NormalizeKey(string text)
    {
        return (text ?? "").Trim().ToLowerInvariant();
    }

    private sealed class SongAgg
    {
        public string Title = "";
        public string Artist = "";
        public int Count;
    }

    private sealed class LabelAgg
    {
        public string Label = "";
        public int Count;
    }
}
