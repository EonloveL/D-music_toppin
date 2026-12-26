using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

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
    public int SessionRequests;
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

/// <summary>直播间年度/阶段点歌数据统计与 AI 年度报告提示词生成（纯逻辑、按 UID 合并与诚实口径披露、含 BV 解析标题与直播时间）。</summary>
internal static class RequestStatsBuilder
{
    public const string ManualRequesterLabel = "手动点播";

    private static readonly Regex RunEqualsRegex = new Regex("={3,}", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex InlineListNumberRegex = new Regex(@"(^|\s)\d{1,3}\.\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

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
        var sessionRequestCount = 0;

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

            if (r.RequesterUid > 0 && !string.Equals((r.Requester ?? "").Trim(), "本地测试", StringComparison.Ordinal))
                report.UidAnchoredCount++;

            var h = localTime.Hour;
            if (h >= 0 && h < 24) report.HourlyCounts[h]++;

            var m = localTime.Month - 1;
            if (m >= 0 && m < 12) report.MonthlyCounts[m]++;

            var cleanTitle = (r.Title ?? "").Trim();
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
                var trackIdTrim = (r.TrackId ?? "").Trim();
                var vidKey = !string.IsNullOrWhiteSpace(trackIdTrim) ? trackIdTrim : songKey;
                VideoAgg vAgg;
                if (!videoCounts.TryGetValue(vidKey, out vAgg))
                {
                    vAgg = new VideoAgg
                    {
                        Title = cleanTitle,
                        Artist = cleanArtist,
                        Bvid = trackIdTrim
                    };
                    videoCounts[vidKey] = vAgg;
                }
                else
                {
                    if (cleanTitle.Length > 0 && IsPlaceholderVideoTitle(vAgg.Title, trackIdTrim) && !IsPlaceholderVideoTitle(cleanTitle, trackIdTrim))
                        vAgg.Title = cleanTitle;
                    if (vAgg.Artist.Length == 0 && cleanArtist.Length > 0)
                        vAgg.Artist = cleanArtist;
                    if (vAgg.Bvid.Length == 0 && trackIdTrim.Length > 0)
                        vAgg.Bvid = trackIdTrim;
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
            var isLocalTest = string.Equals(req, "本地测试", StringComparison.Ordinal);
            var isRemoteProxyLabel = r.RequesterUid <= 0 &&
                (string.Equals(req, "手机遥控", StringComparison.Ordinal) || string.Equals(req, "房管遥控", StringComparison.Ordinal));

            if (r.RequesterUid <= 0 && string.Equals(req, ManualRequesterLabel, StringComparison.Ordinal))
            {
                report.ManualCount++;
            }
            else if (!isLocalTest && !isRemoteProxyLabel && (r.RequesterUid > 0 || req.Length > 0))
            {
                // 人数归并：UID>0 按 UID 合并（改名合一、取最新非空昵称）；无 UID 非代理记录按昵称归并
                var rKey = r.RequesterUid > 0 ? ("u:" + r.RequesterUid.ToString(CultureInfo.InvariantCulture)) : ("n:" + NormalizeKey(req));
                RequesterAgg rAgg;
                if (!requesterCounts.TryGetValue(rKey, out rAgg))
                {
                    rAgg = new RequesterAgg
                    {
                        Uid = r.RequesterUid > 0 ? r.RequesterUid : 0,
                        LatestName = req.Length > 0 ? req : "",
                        NameTime = req.Length > 0 ? localTime : DateTime.MinValue
                    };
                    requesterCounts[rKey] = rAgg;
                }
                else if (req.Length > 0 && localTime >= rAgg.NameTime)
                {
                    rAgg.LatestName = req;
                    rAgg.NameTime = localTime;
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
                sessionRequestCount++;
                SessionAgg ses;
                if (!sessionCounts.TryGetValue(sid, out ses))
                {
                    ses = new SessionAgg
                    {
                        SessionId = sid,
                        StartLocal = localTime,
                        HasLiveStart = false,
                        LastLocal = localTime
                    };
                    sessionCounts[sid] = ses;
                }
                if (r.LiveStartUtc.HasValue)
                {
                    var lsLocal = ToLocal(r.LiveStartUtc.Value);
                    if (!ses.HasLiveStart || lsLocal < ses.StartLocal) ses.StartLocal = lsLocal;
                    ses.HasLiveStart = true;
                }
                if (localTime > ses.LastLocal)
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
        report.SessionRequests = sessionRequestCount;

        // 确定性峰值：计数降序、桶索引升序（同票数取较早小时/月份，不随输入顺序变化）
        for (var hr = 0; hr < 24; hr++)
        {
            if (report.HourlyCounts[hr] > report.PeakHourCount)
            {
                report.PeakHourCount = report.HourlyCounts[hr];
                report.PeakHour = hr;
            }
        }
        if (report.PeakHourCount == 0) report.PeakHour = -1;

        for (var mo = 0; mo < 12; mo++)
        {
            if (report.MonthlyCounts[mo] > report.PeakMonthCount)
            {
                report.PeakMonthCount = report.MonthlyCounts[mo];
                report.PeakMonth = mo + 1;
            }
        }
        if (report.PeakMonthCount == 0) report.PeakMonth = -1;

        if (sessionCounts.Count > 0)
        {
            report.AvgRequestsPerSession = sessionRequestCount * 1.0 / sessionCounts.Count;
            var busiest = sessionCounts.Values
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.StartLocal)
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

        // 观众榜只展示按 B 站 UID 锚定合并的观众（UID 用于区分同名），避免把未锚定昵称/遥控标签混作锚定榜单
        report.TopRequesters = requesterCounts.Values
            .Where(x => x.Uid > 0)
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.LatestName, StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .Select(x => new StatRankItem
            {
                Name = string.IsNullOrWhiteSpace(x.LatestName) ? ("UID: " + x.Uid.ToString(CultureInfo.InvariantCulture)) : x.LatestName,
                Subtitle = "UID: " + x.Uid.ToString(CultureInfo.InvariantCulture),
                Count = x.Count,
                Percent = x.Count * 100.0 / total
            }).ToList();

        report.PlatformBreakdown = platformCounts.Values
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Label, StringComparer.OrdinalIgnoreCase)
            .Take(15)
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

        sb.AppendLine("总点歌数：" + report.TotalRequests + " 次（其中 BV 视频 " + report.VideoCount + " 次、主播手动点播发起 " + report.ManualCount + " 次；两项口径可重叠，非互斥相加）");
        sb.AppendLine("去重曲目：" + report.UniqueSongs + " 首（同名同歌手跨平台合并） | 涉及歌手/UP：" + report.UniqueArtists + " 位 | 活跃点歌观众：" + report.UniqueRequesters + " 人");
        sb.AppendLine("观众口径：UID 记录 " + report.UidAnchoredCount + " / " + report.TotalRequests + " 条；UID>0 按 UID 合并改名，无 UID 记录按昵称估算归并（同名或改名有误差）；观众榜仅列已锚定 UID 的观众，本地重播/本地测试与遥控标签不计入观众榜。各榜百分比均占当前范围总点歌次数。");
        if (report.LiveSessionCount > 0)
        {
            sb.AppendLine("统计直播场次：" + report.LiveSessionCount + " 场（场均 " + report.AvgRequestsPerSession.ToString("0.0", CultureInfo.InvariantCulture) +
                          " 次，仅按有场次标识的 " + report.SessionRequests + " 条记录计算，其余 " + (report.TotalRequests - report.SessionRequests) + " 条无场次记录不计入分子） | 最热闹场次：" + report.BusiestSessionLabel);
        }
        if (report.PeakMonth >= 1)
        {
            sb.AppendLine("最热月份：" + report.PeakMonth + " 月（" + report.PeakMonthCount + " 次）");
        }
        if (report.PeakHour >= 0)
        {
            sb.AppendLine("最热时段：" + report.PeakHour.ToString("00") + ":00 - " + report.PeakHour.ToString("00") + ":59（" + report.PeakHourCount + " 次）");
        }
        AppendCapNotes(sb, report, true);

        AppendRankSection(sb, "热门歌曲 / 视频标题 Top 10", report.TopSongs, includeSubtitle: true);
        if (report.TopVideos.Count > 0)
            AppendRankSection(sb, "热门 B 站视频（BV 解析标题）Top 10", report.TopVideos, includeSubtitle: true);
        AppendRankSection(sb, "热门歌手 / UP主 Top 10", report.TopArtists, includeSubtitle: false);
        AppendRankSection(sb, "头号点歌观众 Top 10（已锚定 UID 的观众，本地展示附 UID 便于核对）", report.TopRequesters, includeSubtitle: true);
        AppendRankSection(sb, "平台分布", report.PlatformBreakdown, includeSubtitle: false);
        return sb.ToString();
    }

    public static string BuildAiPrompt(RequestStatsReport report, string roomOrStreamerName = "")
    {
        var sb = new StringBuilder();
        var cleanName = CleanPromptField(roomOrStreamerName, 64);
        var rangeLabel = report != null ? CleanPromptField(report.RangeLabel, 20) : "年度";

        sb.AppendLine("请你扮演一位温暖、幽默、很有审美感的「直播间音乐年度报告策划编辑」。");
        sb.AppendLine("请基于下面提供的真实点歌统计数据，为" + (cleanName.Length > 0 ? ("主播「" + cleanName + "」的直播间") : "我的直播间") +
                      "生成一份像网易云 / Spotify 年度听歌报告一样有仪式感、有故事感、适合分享到粉丝群或动态的「" +
                      (rangeLabel.Length > 0 ? rangeLabel : "年度") + "点歌报告」。");
        sb.AppendLine();
        sb.AppendLine("写作要求：");
        sb.AppendLine("1. 严格基于以下真实数据，不要编造未出现的歌名、BV 标题、歌手、观众昵称、UID 或数字。");
        if (report != null && report.TotalRequests > 0 && report.UidAnchoredCount == report.TotalRequests)
        {
            sb.AppendLine("2. 本报告记录均带 B 站 UID，观众榜按 UID 合并了改名观众（榜单仅附昵称不附完整 UID）；致谢时称呼昵称即可，不要编造完整 UID。");
        }
        else
        {
            sb.AppendLine("2. 观众榜仅收录带 B 站 UID 的观众并按 UID 合并改名（同名区分更准确，榜单不附完整 UID，致谢称呼昵称即可）；无 UID 的种子/历史记录只按昵称估算人数，存在同名合并或改名拆分误差，请勿把观众榜表述为覆盖全部观众的精确 UID 去重榜。");
        }
        sb.AppendLine("3. 语言自然治愈、带一点恰到好处的趣味与陪伴感，避免生硬的报表腔。");
        sb.AppendLine("4. 请按以下章节输出：");
        sb.AppendLine("   - 【" + (rangeLabel.Length > 0 ? rangeLabel : "年度") + "封面】：一句有记忆点的主题 Slogan + 3 个直播间音乐人格标签");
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
        sb.AppendLine("总点歌次数（成功起播口径）：" + report.TotalRequests);
        sb.AppendLine("其中 BV 视频点播次数：" + report.VideoCount + "（与手动点播次数可重叠）");
        sb.AppendLine("主播手动点播发起次数：" + report.ManualCount);
        sb.AppendLine("去重曲目数：" + report.UniqueSongs + "（同名同歌手跨平台合并）");
        sb.AppendLine("涉及歌手 / UP主数：" + report.UniqueArtists);
        sb.AppendLine("活跃点歌观众人数（UID 合并 + 无 UID 昵称估算归并）：" + report.UniqueRequesters);
        sb.AppendLine("具备 B 站 UID 锚定的记录条数：" + report.UidAnchoredCount + "（共 " + report.TotalRequests + " 条，观众榜仅展示已锚定 UID 的观众）");
        if (report.LiveSessionCount > 0)
        {
            sb.AppendLine("有记录的直播场次：" + report.LiveSessionCount + " 场（场均点歌 " +
                          report.AvgRequestsPerSession.ToString("0.0", CultureInfo.InvariantCulture) +
                          " 次，仅按有场次标识的 " + report.SessionRequests + " 条记录计算，另有 " + (report.TotalRequests - report.SessionRequests) + " 条无场次记录未计入）");
            sb.AppendLine("最热闹的一场直播：" + CleanPromptField(report.BusiestSessionLabel, 60));
        }
        if (report.PeakMonth >= 1)
        {
            sb.AppendLine("最热月份：" + report.PeakMonth + " 月（" + report.PeakMonthCount + " 次）");
        }
        if (report.PeakHour >= 0)
        {
            sb.AppendLine("最热时段：" + report.PeakHour.ToString("00") + ":00-" + report.PeakHour.ToString("00") + ":59（共 " + report.PeakHourCount + " 次）");
        }
        sb.AppendLine("统计口径补充：统计的是成功起播次数（队列再次起播计入，手动重播当前与历史回退不重复计），已排除本地测试按钮；首启若从点歌历史导入种子，种子来自历史记录无 UID/场次信息（已过滤未解析占位）。");
        AppendCapNotes(sb, report, false);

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
        AppendRankSection(sb, "活跃点歌 B 站观众 Top 10（仅已锚定 UID 观众，昵称榜）", report.TopRequesters, includeSubtitle: false);

        sb.AppendLine("==================================");
        sb.AppendLine("（提示：如需更细的逐条分析，也可把软件导出的 CSV 明细文件一并上传给 AI。）");
        return sb.ToString();
    }

    private static void AppendCapNotes(StringBuilder sb, RequestStatsReport report, bool forSummary)
    {
        if (report.UsedRollingHistoryFallback)
        {
            var line = "数据备注：数据来自最近 300 条滚动点歌历史（上限 300 条），仅覆盖近期窗口而非完整年度" +
                       (report.HistoryCapped ? "；该滚动窗口已达 300 条上限" : "") + "。";
            sb.AppendLine(forSummary ? ("提示：" + line.Substring("数据备注：".Length)) : line);
        }
        else if (report.HistoryCapped)
        {
            sb.AppendLine(forSummary
                ? "提示：长期统计日志已达 50,000 条容量上限，更早记录已滚动丢弃。"
                : "数据备注：长期统计日志已达 50,000 条容量上限，更早记录已滚动丢弃，请在报告结尾顺手注明统计口径。");
        }
    }

    private static bool InRange(DateTime localTime, DateTime anchorLocalDate, StatsTimeRange range)
    {
        switch (range)
        {
            case StatsTimeRange.Today:
                return localTime.Date == anchorLocalDate;
            case StatsTimeRange.Last7Days:
                return localTime.Date >= anchorLocalDate.AddDays(-6) && localTime.Date <= anchorLocalDate;
            case StatsTimeRange.Last30Days:
                return localTime.Date >= anchorLocalDate.AddDays(-29) && localTime.Date <= anchorLocalDate;
            case StatsTimeRange.ThisYear:
                return localTime.Year == anchorLocalDate.Year && localTime.Date <= anchorLocalDate;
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

    private static bool IsPlaceholderVideoTitle(string title, string trackId)
    {
        var t = (title ?? "").Trim();
        if (t.Length == 0) return true;
        if (RequestStatsLogStore.IsBvPlaceholderTitle(t)) return true;
        var id = (trackId ?? "").Trim();
        if (id.Length > 0 && string.Equals(t, id, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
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
            if (it == null) continue;
            var name = CleanPromptField(it.Name, 120);
            var sub = CleanPromptField(it.Subtitle, 160);
            var label = includeSubtitle && sub.Length > 0
                ? (name + "（" + sub + "）")
                : name;
            sb.AppendLine((i + 1).ToString(CultureInfo.InvariantCulture) + ". " + label + " — " + it.Count.ToString(CultureInfo.InvariantCulture) +
                          " 次（" + it.Percent.ToString("0.0", CultureInfo.InvariantCulture) + "%）");
        }
    }

    /// <summary>提示词不可信字段清洗：单行化、去结构分隔符/伪造列表编号、清理代理边界并按长度截断（不拆 emoji 代理对）。</summary>
    internal static string CleanPromptField(string s, int maxLen)
    {
        if (string.IsNullOrEmpty(s) || maxLen <= 0) return "";
        if (maxLen > 200) maxLen = 200;

        var sb = new StringBuilder(Math.Min(s.Length, maxLen * 2 + 16));
        var lastSpace = true;
        var count = 0;
        var hitLimit = false;
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            // 清理孤立代理，避免非法 UTF-16 进入提示词
            if (c >= '\uD800' && c <= '\uDBFF')
            {
                if (i + 1 < s.Length && s[i + 1] >= '\uDC00' && s[i + 1] <= '\uDFFF')
                {
                    if (!lastSpace) { sb.Append(' '); count++; }
                    sb.Append(c).Append(s[i + 1]);
                    count += 2;
                    i++;
                    lastSpace = false;
                    if (count > maxLen) { hitLimit = true; break; }
                    continue;
                }
                c = ' ';
            }
            else if (c >= '\uDC00' && c <= '\uDFFF')
            {
                c = ' ';
            }

            bool isSpace = c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '\u2028' || c == '\u2029' || c == '\u0085' ||
                           c == '\u000b' || c == '\u000c' || char.IsControl(c);
            if (isSpace)
            {
                if (!lastSpace)
                {
                    sb.Append(' ');
                    count++;
                    lastSpace = true;
                    if (count > maxLen) { hitLimit = true; break; }
                }
            }
            else
            {
                sb.Append(c);
                count++;
                lastSpace = false;
                if (count > maxLen) { hitLimit = true; break; }
            }
        }

        // 在合法字符边界截断到 maxLen - 1 以便留出省略号位置
        var targetLen = hitLimit ? Math.Max(1, maxLen - 1) : maxLen;
        if (sb.Length > targetLen)
        {
            sb.Length = targetLen;
            if (sb.Length > 0 && char.IsHighSurrogate(sb[sb.Length - 1])) sb.Length--;
        }
        var flat = sb.ToString().Trim();

        // 结构分隔符与伪造章节/角色标记中和（只在不可信字段内执行，不影响模板标题）
        flat = RunEqualsRegex.Replace(flat, "—");
        flat = InlineListNumberRegex.Replace(flat, "$1");
        flat = flat.Replace('`', '\'').Replace('【', '[').Replace('】', ']').Replace("<|", "< ");

        if (hitLimit && flat.Length > 0) return flat.TrimEnd() + "…";
        return flat;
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
        public DateTime NameTime;
        public int Count;
    }

    private sealed class SessionAgg
    {
        public string SessionId = "";
        public DateTime StartLocal;
        public bool HasLiveStart;
        public DateTime LastLocal;
        public int Count;
    }
}
