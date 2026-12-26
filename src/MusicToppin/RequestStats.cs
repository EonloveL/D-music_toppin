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
    ThisYear = 3,
    All = 4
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
    public int Year;
    public int TotalRequests;
    public int UniqueSongs;
    public int UniqueArtists;
    public int UniqueRequesters;
    public int UidAnchoredCount;
    public int VideoCount;
    public int ManualCount;
    public int LiveSessionCount;
    public double AvgRequestsPerSession;
    public string BusiestSessionLabel = "";
    public int BusiestSessionCount;
    public int PeakHour = -1;
    public int PeakHourCount;
    public int PeakMonth = -1;
    public int PeakMonthCount;
    public DateTime? FirstLocalTime;
    public DateTime? LastLocalTime;
    public List<StatRankItem> TopSongs = new List<StatRankItem>();
    public List<StatRankItem> TopArtists = new List<StatRankItem>();
    public List<StatRankItem> TopVideos = new List<StatRankItem>();
    public List<StatRankItem> TopRequesters = new List<StatRankItem>();
    public List<StatRankItem> PlatformBreakdown = new List<StatRankItem>();
    public int[] HourlyCounts = new int[24];
    public int[] MonthlyCounts = new int[12];
    public bool HistoryCapped;
    public bool UsedRollingHistoryFallback;
}

/// <summary>直播间年度/阶段点歌数据统计与 AI 年度报告提示词生成（纯逻辑、锚定 B 站 UID、含 BV 解析标题与直播时间）。</summary>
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
            case StatsTimeRange.ThisYear: return "本年度";
            default: return "全部记录";
        }
    }

    public static RequestStatsReport Build(
        IList<RequestHistoryEntry> entries,
        StatsTimeRange range,
        DateTime? nowLocal = null)
    {
        var converted = new List<RequestStatsRecord>();
        if (entries != null)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e == null) continue;
                converted.Add(new RequestStatsRecord
                {
                    RequestedAtUtc = e.RequestedAtUtc,
                    IsVideo = e.IsVideo,
                    Platform = e.Platform,
                    TrackId = e.TrackId,
                    Title = e.Title,
                    Artist = e.Artist,
                    Requester = e.Requester,
                    RequesterUid = 0
                });
            }
        }
        var report = BuildAnnual(converted, range, nowLocal);
        report.HistoryCapped = entries != null && entries.Count >= RequestHistoryStore.MaxEntries;
        report.UsedRollingHistoryFallback = true;
        return report;
    }

    public static List<RequestStatsRecord> FilterRecords(
        IList<RequestStatsRecord> records,
        StatsTimeRange range,
        DateTime? nowLocal = null)
    {
        var filtered = new List<RequestStatsRecord>();
        if (records == null || records.Count == 0) return filtered;

        var anchorLocal = (nowLocal ?? DateTime.Now).Date;
        for (var i = 0; i < records.Count; i++)
        {
            var r = records[i];
            if (r == null || string.IsNullOrWhiteSpace(r.Title)) continue;

            var localTime = ToLocal(r.RequestedAtUtc);
            if (!InRange(localTime, anchorLocal, range)) continue;
            filtered.Add(r);
        }
        return filtered;
    }

    public static RequestStatsReport BuildAnnual(
        IList<RequestStatsRecord> records,
        StatsTimeRange range,
        DateTime? nowLocal = null)
    {
        var anchorLocal = (nowLocal ?? DateTime.Now).Date;
        var report = new RequestStatsReport
        {
            Range = range,
            RangeLabel = range == StatsTimeRange.ThisYear ? (anchorLocal.Year + " 年度") : RangeLabel(range),
            Year = anchorLocal.Year
        };
        if (records == null || records.Count == 0) return report;

        report.HistoryCapped = records.Count >= RequestStatsLogStore.MaxEntries;

        var songCounts = new Dictionary<string, SongAgg>(StringComparer.Ordinal);
        var videoCounts = new Dictionary<string, VideoAgg>(StringComparer.Ordinal);
        var artistCounts = new Dictionary<string, LabelAgg>(StringComparer.Ordinal);
        var requesterCounts = new Dictionary<string, RequesterAgg>(StringComparer.Ordinal);
        var platformCounts = new Dictionary<string, LabelAgg>(StringComparer.Ordinal);
        var sessionCounts = new Dictionary<string, SessionAgg>(StringComparer.Ordinal);

        for (var i = 0; i < records.Count; i++)
        {
            var r = records[i];
            if (r == null || string.IsNullOrWhiteSpace(r.Title)) continue;

            var localTime = ToLocal(r.RequestedAtUtc);
            if (!InRange(localTime, anchorLocal, range)) continue;

            report.TotalRequests++;
            if (!report.FirstLocalTime.HasValue || localTime < report.FirstLocalTime.Value)
                report.FirstLocalTime = localTime;
            if (!report.LastLocalTime.HasValue || localTime > report.LastLocalTime.Value)
                report.LastLocalTime = localTime;

            if (r.RequesterUid > 0) report.UidAnchoredCount++;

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

            var m = localTime.Month - 1;
            if (m >= 0 && m < 12)
            {
                report.MonthlyCounts[m]++;
                if (report.MonthlyCounts[m] > report.PeakMonthCount)
                {
                    report.PeakMonthCount = report.MonthlyCounts[m];
                    report.PeakMonth = m + 1;
                }
            }

            var cleanTitle = r.Title.Trim();
            var cleanArtist = (r.Artist ?? "").Trim();
            var songKey = NormalizeKey(cleanTitle) + "\u0001" + NormalizeKey(cleanArtist);
            SongAgg sAgg;
            if (!songCounts.TryGetValue(songKey, out sAgg))
            {
                sAgg = new SongAgg { Title = cleanTitle, Artist = cleanArtist };
                songCounts[songKey] = sAgg;
            }
            sAgg.Count++;

            if (r.IsVideo)
            {
                report.VideoCount++;
                var vidKey = !string.IsNullOrWhiteSpace(r.TrackId)
                    ? r.TrackId.Trim()
                    : songKey;
                VideoAgg vAgg;
                if (!videoCounts.TryGetValue(vidKey, out vAgg))
                {
                    vAgg = new VideoAgg
                    {
                        Title = cleanTitle,
                        Artist = cleanArtist,
                        Bvid = (r.TrackId ?? "").Trim()
                    };
                    videoCounts[vidKey] = vAgg;
                }
                else if (vAgg.Title.Length == 0 && cleanTitle.Length > 0)
                {
                    vAgg.Title = cleanTitle;
                }
                vAgg.Count++;
            }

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

            var req = (r.Requester ?? "").Trim();
            if (r.RequesterUid <= 0 && string.Equals(req, ManualRequesterLabel, StringComparison.Ordinal))
            {
                report.ManualCount++;
            }
            else if (r.RequesterUid > 0 || req.Length > 0)
            {
                // 优先锚定 B 站 UID：改昵称也自动合并为同一观众，并采用最新昵称展示
                var rKey = r.RequesterUid > 0 ? ("u:" + r.RequesterUid) : ("n:" + NormalizeKey(req));
                RequesterAgg rAgg;
                if (!requesterCounts.TryGetValue(rKey, out rAgg))
                {
                    rAgg = new RequesterAgg
                    {
                        Uid = r.RequesterUid > 0 ? r.RequesterUid : 0,
                        LatestName = req.Length > 0 ? req : ("UID:" + r.RequesterUid),
                        LatestTime = localTime
                    };
                    requesterCounts[rKey] = rAgg;
                }
                else if (req.Length > 0 && localTime >= rAgg.LatestTime)
                {
                    rAgg.LatestName = req;
                    rAgg.LatestTime = localTime;
                }
                rAgg.Count++;
            }

            var plat = string.IsNullOrWhiteSpace(r.Platform) ? "未知平台" : r.Platform.Trim();
            var pKey = NormalizeKey(plat);
            LabelAgg pAgg;
            if (!platformCounts.TryGetValue(pKey, out pAgg))
            {
                pAgg = new LabelAgg { Label = plat };
                platformCounts[pKey] = pAgg;
            }
            pAgg.Count++;

            if (!string.IsNullOrWhiteSpace(r.LiveSessionId))
            {
                var sid = r.LiveSessionId.Trim();
                SessionAgg ses;
                if (!sessionCounts.TryGetValue(sid, out ses))
                {
                    ses = new SessionAgg
                    {
                        SessionId = sid,
                        StartLocal = r.LiveStartUtc.HasValue ? ToLocal(r.LiveStartUtc.Value) : localTime,
                        LastLocal = localTime
                    };
                    sessionCounts[sid] = ses;
                }
                else if (localTime > ses.LastLocal)
                {
                    ses.LastLocal = localTime;
                }
                ses.Count++;
            }
        }

        report.UniqueSongs = songCounts.Count;
        report.UniqueArtists = artistCounts.Count;
        report.UniqueRequesters = requesterCounts.Count;
        report.LiveSessionCount = sessionCounts.Count;
        if (sessionCounts.Count > 0)
        {
            report.AvgRequestsPerSession = report.TotalRequests * 1.0 / sessionCounts.Count;
            var busiest = sessionCounts.Values
                .OrderByDescending(x => x.Count)
                .ThenByDescending(x => x.StartLocal)
                .First();
            report.BusiestSessionCount = busiest.Count;
            report.BusiestSessionLabel = busiest.StartLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) +
                                          "（" + busiest.Count + " 次）";
        }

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

        report.TopVideos = videoCounts.Values
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Title, StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .Select(x => new StatRankItem
            {
                Name = x.Title,
                Subtitle = BuildVideoSubtitle(x.Artist, x.Bvid),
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
            .ThenBy(x => x.LatestName, StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .Select(x => new StatRankItem
            {
                Name = x.LatestName,
                Subtitle = x.Uid > 0 ? ("UID: " + x.Uid.ToString(CultureInfo.InvariantCulture)) : "",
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

        sb.AppendLine("总点歌数：" + report.TotalRequests + " 次（BV 视频点播 " + report.VideoCount + " 次，手动点播 " + report.ManualCount + " 次）");
        sb.AppendLine("去重曲目：" + report.UniqueSongs + " 首 | 涉及歌手/UP：" + report.UniqueArtists + " 位 | 活跃点歌观众：" + report.UniqueRequesters + " 人（UID 锚定 " + report.UidAnchoredCount + " 条）");
        if (report.LiveSessionCount > 0)
        {
            sb.AppendLine("统计直播场次：" + report.LiveSessionCount + " 场（场均 " + report.AvgRequestsPerSession.ToString("0.0", CultureInfo.InvariantCulture) + " 次） | 最热闹场次：" + report.BusiestSessionLabel);
        }
        if (report.PeakMonth >= 1)
        {
            sb.AppendLine("最热月份：" + report.PeakMonth + " 月（" + report.PeakMonthCount + " 次）");
        }
        if (report.PeakHour >= 0)
        {
            sb.AppendLine("最热时段：" + report.PeakHour.ToString("00") + ":00 - " + report.PeakHour.ToString("00") + ":59（" + report.PeakHourCount + " 次）");
        }
        if (report.HistoryCapped)
        {
            sb.AppendLine("提示：已达到当前日志容量上限。");
        }

        AppendRankSection(sb, "热门歌曲 / 视频标题 Top 10", report.TopSongs, includeSubtitle: true);
        if (report.TopVideos.Count > 0)
            AppendRankSection(sb, "热门 B 站视频（BV 解析标题）Top 10", report.TopVideos, includeSubtitle: true);
        AppendRankSection(sb, "热门歌手 / UP主 Top 10", report.TopArtists, includeSubtitle: false);
        AppendRankSection(sb, "头号点歌 B 站观众 Top 10（按 UID 锚定去重）", report.TopRequesters, includeSubtitle: true);
        AppendRankSection(sb, "平台分布", report.PlatformBreakdown, includeSubtitle: false);
        return sb.ToString();
    }

    public static string BuildAiPrompt(RequestStatsReport report, string roomOrStreamerName = "")
    {
        var sb = new StringBuilder();
        var cleanName = (roomOrStreamerName ?? "").Trim();

        sb.AppendLine("请你扮演一位温暖、幽默、很有审美感的「直播间音乐年度报告策划编辑」。");
        sb.AppendLine("请基于下面提供的真实点歌统计数据，为" + (cleanName.Length > 0 ? ("主播「" + cleanName + "」的直播间") : "我的直播间") +
                      "生成一份像网易云 / Spotify 年度听歌报告一样有仪式感、有故事感、适合分享到粉丝群或动态的「" +
                      (report != null ? report.RangeLabel : "年度") + "点歌报告」。");
        sb.AppendLine();
        sb.AppendLine("写作要求：");
        sb.AppendLine("1. 严格基于以下真实数据，不要编造未出现的歌名、BV 标题、歌手、观众昵称、UID 或数字。");
        sb.AppendLine("2. 观众榜已按 B 站 UID 锚定去重（改过昵称也会合并在同一人名下）；致谢时称呼昵称即可，不必刷屏暴露完整 UID。");
        sb.AppendLine("3. 语言自然治愈、带一点恰到好处的趣味与陪伴感，避免生硬的报表腔。");
        sb.AppendLine("4. 请按以下章节输出：");
        sb.AppendLine("   - 【年度封面】：一句有记忆点的主题 Slogan + 3 个直播间音乐人格标签");
        sb.AppendLine("   - 【核心数据卡片】：用生动比喻解读总点歌次数、曲目丰富度、直播场次与观众参与度");
        sb.AppendLine("   - 【金曲与歌手榜】：解读最常被点的歌与最常被呼唤的歌手/UP主，描绘直播间听歌氛围");
        sb.AppendLine("   - 【B站 BV 视频彩蛋】：点评 BV 视频点播占比与解析后最受欢迎的视频标题");
        sb.AppendLine("   - 【头号点歌王致敬】：为前几名 B 站观众写简短有趣的荣誉称号与颁奖词");
        sb.AppendLine("   - 【直播时间与听歌节奏】：结合最热闹场次、月度曲线和昼夜高峰时段描绘陪伴时刻");
        sb.AppendLine("   - 【平台偏好分析】：轻松点评网易云 / QQ 音乐 / B 站 / 本地曲库的分布");
        sb.AppendLine("   - 【可直接发布的动态/群公告】：150 字以内精简文案（适合年度总结或下播致谢）");
        sb.AppendLine();
        sb.AppendLine("========== 真实统计数据 ==========");
        if (report == null || report.TotalRequests == 0)
        {
            sb.AppendLine("统计范围：" + (report != null ? report.RangeLabel : "本年度"));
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
        sb.AppendLine("涉及歌手 / UP主数：" + report.UniqueArtists);
        sb.AppendLine("活跃点歌观众数（已排除手动点播，按 UID 锚定合并）：" + report.UniqueRequesters);
        sb.AppendLine("具备 B 站 UID 锚定的记录条数：" + report.UidAnchoredCount);
        sb.AppendLine("B 站视频（BV）点播次数：" + report.VideoCount);
        sb.AppendLine("主播手动点播次数：" + report.ManualCount);
        if (report.LiveSessionCount > 0)
        {
            sb.AppendLine("有记录的直播场次：" + report.LiveSessionCount + " 场（场均点歌 " +
                          report.AvgRequestsPerSession.ToString("0.0", CultureInfo.InvariantCulture) + " 次）");
            sb.AppendLine("最热闹的一场直播：" + report.BusiestSessionLabel);
        }
        if (report.PeakMonth >= 1)
        {
            sb.AppendLine("最热月份：" + report.PeakMonth + " 月（" + report.PeakMonthCount + " 次）");
        }
        if (report.PeakHour >= 0)
        {
            sb.AppendLine("最热时段：" + report.PeakHour.ToString("00") + ":00-" + report.PeakHour.ToString("00") + ":59（共 " + report.PeakHourCount + " 次）");
        }
        if (report.HistoryCapped)
        {
            sb.AppendLine("数据备注：本地统计日志已达 " + RequestStatsLogStore.MaxEntries + " 条上限，请在报告结尾顺手注明统计口径。");
        }

        var activeMonths = new List<string>();
        for (var m = 0; m < 12; m++)
        {
            if (report.MonthlyCounts[m] > 0)
                activeMonths.Add((m + 1) + "月:" + report.MonthlyCounts[m] + "次");
        }
        if (activeMonths.Count > 0)
            sb.AppendLine("月度分布：" + string.Join("、", activeMonths));

        var activeHours = new List<string>();
        for (var h = 0; h < 24; h++)
        {
            if (report.HourlyCounts[h] > 0)
                activeHours.Add(h.ToString("00") + "点:" + report.HourlyCounts[h] + "次");
        }
        if (activeHours.Count > 0)
            sb.AppendLine("时段分布：" + string.Join("、", activeHours));

        AppendRankSection(sb, "平台分布", report.PlatformBreakdown, includeSubtitle: false);
        AppendRankSection(sb, "热门歌曲 / 视频标题 Top 10", report.TopSongs, includeSubtitle: true);
        if (report.TopVideos.Count > 0)
            AppendRankSection(sb, "热门 B 站视频（BV 解析标题）Top 10", report.TopVideos, includeSubtitle: true);
        AppendRankSection(sb, "热门歌手 / UP主 Top 10", report.TopArtists, includeSubtitle: false);
        AppendRankSection(sb, "活跃点歌 B 站观众 Top 10（按 UID 锚定）", report.TopRequesters, includeSubtitle: true);

        sb.AppendLine("==================================");
        sb.AppendLine("（提示：如需更细的逐条分析，也可把软件导出的 CSV 明细文件一并上传给 AI。）");
        return sb.ToString();
    }

    private static bool InRange(DateTime localTime, DateTime anchorLocalDate, StatsTimeRange range)
    {
        switch (range)
        {
            case StatsTimeRange.Today:
                return localTime.Date >= anchorLocalDate;
            case StatsTimeRange.Last7Days:
                return localTime.Date >= anchorLocalDate.AddDays(-6);
            case StatsTimeRange.Last30Days:
                return localTime.Date >= anchorLocalDate.AddDays(-29);
            case StatsTimeRange.ThisYear:
                return localTime.Year == anchorLocalDate.Year;
            default:
                return true;
        }
    }

    private static DateTime ToLocal(DateTime dt)
    {
        return dt.Kind == DateTimeKind.Local
            ? dt
            : DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToLocalTime();
    }

    private static string BuildVideoSubtitle(string artist, string bvid)
    {
        if (!string.IsNullOrWhiteSpace(artist) && !string.IsNullOrWhiteSpace(bvid))
            return artist + " · " + bvid;
        if (!string.IsNullOrWhiteSpace(bvid)) return bvid;
        return artist ?? "";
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
                ? (it.Name + "（" + it.Subtitle + "）")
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

    private sealed class VideoAgg
    {
        public string Title = "";
        public string Artist = "";
        public string Bvid = "";
        public int Count;
    }

    private sealed class LabelAgg
    {
        public string Label = "";
        public int Count;
    }

    private sealed class RequesterAgg
    {
        public long Uid;
        public string LatestName = "";
        public DateTime LatestTime;
        public int Count;
    }

    private sealed class SessionAgg
    {
        public string SessionId = "";
        public DateTime StartLocal;
        public DateTime LastLocal;
        public int Count;
    }
}
