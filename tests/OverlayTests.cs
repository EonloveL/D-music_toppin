using System;
using System.Text;

namespace MusicToppin.Tests
{
    /// <summary>叠加层 HTTP Range / BV 号校验测试。</summary>
    internal static class OverlayTests
    {
        public static void Run()
        {
            TestRun.Section("叠加层 Range / BV");

            // OW 页面结构回归：主体 + 独立尾巴素材（不用旧内核不支持的 clipPath）
            var page = OverlayServer.PageHtml;
            TestRun.Check(page.Contains("id=\"" + "owPetImg" + "\""), "OW 宠物主体");
            TestRun.Check(page.Split(new[] { "id=\"" + "owPetImg" + "\"" }, StringSplitOptions.None).Length == 2, "OW 只有一个宠物主体");
            TestRun.Check(page.Contains("id=\"" + "owPetTail" + "\"") && page.Contains("owWag") && !page.Contains("clipPath"), "OW 尾巴独立图层/摇尾动画");
            TestRun.Check(page.Contains("st.pageVersion !== " + OverlayState.PageVersion), "OW 页面版本握手（页面常量与服务端一致）");
            TestRun.Check(page.Contains("st.pageVersion !== " + OverlayState.PageVersion) && page.Contains("mtPv !== String(st.pageVersion)"), "OW 页面按版本号只 reload 一次");
            TestRun.Check(page.Contains("try { mtPv = sessionStorage.getItem"), "OW 页面 sessionStorage 读取有兜底");
            TestRun.Check(page.Contains("?v=" + OverlayState.PageVersion) && page.Contains("'/lyrics/state?v=" + OverlayState.PageVersion + "'"), "OW 页面请求版本参数一致");
            // 回归：v1.10.2 全局歌词改造时误删了 ow.className='on'，导致守望先锋样式浏览器源永远不显示
            TestRun.Check(page.Contains("st.style === 3") && page.Contains("ow.className='on'"), "OW 样式会显式显示 ow 容器");
            TestRun.Check(page.Contains("id=\"scBanner\"") && page.Contains("function updateSuperChat"), "付费留言画布元素与渲染函数");
            TestRun.Check(page.Contains("sc-pos-top") && page.Contains("sc-pos-bottom"), "SC 支持顶部/底部两种布局");
            TestRun.Check(page.Contains("new URLSearchParams(location.search)") && page.Contains("query.set('pv'"), "页面升级保留 ow/align/pet 等查询参数");
            TestRun.Check(page.Contains("applyLyricVisual") && page.Contains("--lyric-scale") && page.Contains("karaoke"), "歌词逐字/滚动与样式变量");
            TestRun.Check(page.Contains("pendingQueueCount") && page.Contains("it.current") && page.Contains("align-items:center"),
                "点歌列表使用统一行数据与垂直居中");
            TestRun.Check(page.Contains("sessionStorage.setItem('mt_pv', String(st.pageVersion))") &&
                          !page.Contains("setItem('mt_pv','13')"),
                "OW 页面 sessionStorage 版本号统一取 st.pageVersion，不写死字面量");
            TestRun.Check(page.Contains("JSON.stringify(qSigParts)"),
                "点歌列表 qSig 使用 JSON 数组序列化，避免分隔符碰撞");

            // 真实序列化结果解析验证（不手拼 builder）：pageVersion / pendingQueueCount / queueList.current 与行配对
            var stateForJson = new OverlayState
            {
                QueueCount = 1, // 默认歌单兜底可能把 queueCount 设为 1
                PendingQueueCount = 3,
                QueueListEnabled = true,
                QueueList = new List<OverlayQueueItem>
                {
                    new OverlayQueueItem { Title = "正在播", Requester = "甲", Platform = "QQ音乐", Current = true },
                    new OverlayQueueItem { Title = "待播一", Requester = "乙", Platform = "网易云", Current = false }
                }
            };
            var parsedState = Json.Parse(stateForJson.ToJson());
            TestRun.Check(parsedState["pageVersion"].AsInt == OverlayState.PageVersion &&
                          parsedState["pendingQueueCount"].AsInt == 3 && parsedState["queueCount"].AsInt == 1,
                "OverlayState.ToJson：pageVersion 与独立 pendingQueueCount 正确输出");
            TestRun.Check(parsedState["queueList"].Count == 2 &&
                          parsedState["queueList"][0]["current"].AsBool && parsedState["queueList"][0]["requester"].AsString == "甲" &&
                          !parsedState["queueList"][1]["current"].AsBool && parsedState["queueList"][1]["requester"].AsString == "乙",
                "OverlayState.ToJson：当前行/待播行 current 标记与点歌人同行配对");

            var parsedLyricsState = Json.Parse(OverlayServer.BuildLyricsStateJson(stateForJson, new LyricsSnapshot()));
            TestRun.Check(parsedLyricsState["pageVersion"].AsInt == OverlayState.PageVersion &&
                          parsedLyricsState["pendingQueueCount"].AsInt == 3 &&
                          parsedLyricsState["queueList"][0]["current"].AsBool &&
                          parsedLyricsState["queueList"][0]["title"].AsString == "正在播" &&
                          parsedLyricsState["queueList"][0]["requester"].AsString == "甲" &&
                          !parsedLyricsState["queueList"][1]["current"].AsBool &&
                          parsedLyricsState["queueList"][1]["requester"].AsString == "乙",
                "BuildLyricsStateJson（/lyrics/state 实际序列化）：队列列表与 current/点歌人字段正确");

            var lyricStateJson = new OverlayState
            {
                LyricFontScale = 120, LyricWidth = 640, LyricRadius = 20, LyricAnimation = 3
            }.ToJson();
            TestRun.Check(lyricStateJson.Contains("\"lyricFontScale\":120") &&
                          lyricStateJson.Contains("\"lyricWidth\":640") &&
                          lyricStateJson.Contains("\"lyricRadius\":20") &&
                          lyricStateJson.Contains("\"lyricAnimation\":3"), "状态 JSON：歌词样式字段");

            long start;
            long end;

            TestRun.Check(OverlayServer.TryParseRange("bytes=0-99", 1000, out start, out end) && start == 0 && end == 99, "普通 Range");
            TestRun.Check(OverlayServer.TryParseRange("bytes=500-", 1000, out start, out end) && start == 500 && end == 999, "开放 Range");
            TestRun.Check(OverlayServer.TryParseRange("bytes=-100", 1000, out start, out end) && start == 900 && end == 999, "尾部 Range");
            TestRun.Check(!OverlayServer.TryParseRange("bytes=1000-1100", 1000, out start, out end), "越界 Range");
            TestRun.Check(!OverlayServer.TryParseRange("bytes=900-800", 1000, out start, out end), "倒置 Range");
            TestRun.Check(!OverlayServer.TryParseRange("items=0-1", 1000, out start, out end), "非 bytes");
            TestRun.Check(!OverlayServer.TryParseRange("", 1000, out start, out end), "空 Range");

            long rangeStart;
            TestRun.Check(OverlayServer.TryGetRangeStart("bytes=123-456", out rangeStart) && rangeStart == 123, "Range 起点解析");
            TestRun.Check(!OverlayServer.TryGetRangeStart("bytes=-99", out rangeStart), "尾部 Range 无起点");

            TestRun.Check(OverlayServer.IsValidBvid("BV1xx411c7mD"), "合法 BV");
            TestRun.Check(!OverlayServer.IsValidBvid("bv1xx411c7m"), "长度不足");
            TestRun.Check(!OverlayServer.IsValidBvid("AV1234567890"), "非 BV 前缀");
            TestRun.Check(!OverlayServer.IsValidBvid("BV1xx411c7m!"), "非法字符");
            TestRun.Check(!OverlayServer.IsValidBvid(""), "空 BV");

            // 回归：歌词 JSON 曾输出 ,, 导致浏览器解析失败、守望先锋模式歌词/主题全不显示
            var lyricsJson = new StringBuilder();
            lyricsJson.Append('{');
            OverlayState.AppendString(lyricsJson, "style", "3");
            lyricsJson.Append(',');
            OverlayState.AppendLyricLines(lyricsJson, new[]
            {
                new LyricLine { Time = TimeSpan.Zero, Text = "第一行" },
                new LyricLine { Time = TimeSpan.FromSeconds(1.5), Text = "a \"quote\" \\ 行" }
            });
            lyricsJson.Append('}');
            var parsed = Json.Parse(lyricsJson.ToString());
            TestRun.Check(parsed["lines"].Count == 2, "歌词 JSON 合法（无 ,,）");
            TestRun.Check(parsed["lines"][1]["text"].AsString == "a \"quote\" \\ 行", "歌词文本转义");

            var emptyJson = new StringBuilder();
            emptyJson.Append('{');
            OverlayState.AppendLyricLines(emptyJson, new LyricLine[0]);
            emptyJson.Append('}');
            TestRun.Check(Json.Parse(emptyJson.ToString())["lines"].Count == 0, "空歌词数组合法");

            // 回归：QueueJson 应直接往 builder  append，不每个 item 都 new StringBuilder
            var queueJson = new StringBuilder();
            queueJson.Append('{');
            OverlayState.AppendString(queueJson, "style", "3");
            QueueJson.AppendTo(queueJson, new List<OverlayQueueItem>
            {
                new OverlayQueueItem { Title = "歌\"名", Requester = "A\\B", Platform = "netease", Current = true },
                new OverlayQueueItem { Title = "第二首", Requester = "用户", Platform = "qq" }
            });
            queueJson.Append('}');
            var queueParsed = Json.Parse(queueJson.ToString());
            TestRun.Check(queueParsed["queueList"].Count == 2, "点歌列表 JSON 长度");
            TestRun.Check(queueParsed["queueList"][0]["title"].AsString == "歌\"名", "点歌列表 title 转义");
            TestRun.Check(queueParsed["queueList"][0]["requester"].AsString == "A\\B", "点歌列表 requester 转义");
            TestRun.Check(queueParsed["queueList"][1]["platform"].AsString == "qq", "点歌列表 platform");
            TestRun.Check(queueParsed["queueList"][0]["current"].AsBool && !queueParsed["queueList"][1]["current"].AsBool,
                "点歌列表当前行标记 Current");

            var emptyQueueJson = new StringBuilder();
            emptyQueueJson.Append('{');
            OverlayState.AppendString(emptyQueueJson, "style", "3");
            QueueJson.AppendTo(emptyQueueJson, new List<OverlayQueueItem>());
            emptyQueueJson.Append('}');
            TestRun.Check(Json.Parse(emptyQueueJson.ToString())["queueList"].Count == 0, "空点歌列表 JSON 合法");

            var scJson = new StringBuilder();
            scJson.Append('{');
            OverlayState.AppendString(scJson, "style", "3");
            SuperChatJson.AppendTo(scJson, new List<OverlaySuperChat>
            {
                new OverlaySuperChat
                {
                    Id = 7, User = "老板", Text = "点歌 \"x\"\n第二行", Price = 30,
                    StartMs = 1000, UntilMs = 61000, Color = "#FFD700", Song = "起风了", Pinned = true
                }
            });
            scJson.Append('}');
            var scParsed = Json.Parse(scJson.ToString());
            TestRun.Check(scParsed["scList"].Count == 1, "SC 列表 JSON 长度");
            TestRun.Check(scParsed["scList"][0]["text"].AsString == "点歌 \"x\"\n第二行", "SC 文本转义");
            TestRun.Check(scParsed["scList"][0]["price"].AsInt == 30 && scParsed["scList"][0]["pinned"].AsBool, "SC 金额/置顶");
            TestRun.Check(scParsed["scList"][0]["until"].AsLong == 61000, "SC 结束时间");

            var emptyScJson = new StringBuilder();
            emptyScJson.Append('{');
            OverlayState.AppendString(emptyScJson, "style", "3");
            SuperChatJson.AppendTo(emptyScJson, new List<OverlaySuperChat>());
            emptyScJson.Append('}');
            TestRun.Check(Json.Parse(emptyScJson.ToString())["scList"].Count == 0, "空 SC 列表 JSON 合法");

            // 按需视频缓存与小窗画质档位
            var server = new OverlayServer(() => new OverlayState());
            var t0 = new DateTime(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);
            TestRun.Check(!server.HasActiveVideoClient(t0), "video client: 初始无活跃 /video 源");
            server.MarkVideoClientSeen(t0);
            TestRun.Check(server.HasActiveVideoClient(t0.AddSeconds(10)), "video client: 10 秒内视为活跃");
            TestRun.Check(!server.HasActiveVideoClient(t0.AddSeconds(16)), "video client: 超过 15 秒视为不活跃");
            TestRun.Check(OverlayServer.VideoPageHtml.Contains("/state?from=video&"), "video page: 轮询带 from=video 心跳标记");

            TestRun.Check(Bilibili.ClampVideoQuality(16) == 16 &&
                          Bilibili.ClampVideoQuality(32) == 32 &&
                          Bilibili.ClampVideoQuality(64) == 64 &&
                          Bilibili.ClampVideoQuality(120) == 64 &&
                          Bilibili.ClampVideoQuality(0) == 64, "bilibili: 画质档位夹取到 16/32/64");
            var u360 = Bilibili.BuildVideoPlayUrl("BV1xx411c7mD", 123, 16);
            var u480 = Bilibili.BuildVideoPlayUrl("BV1xx411c7mD", 123, 32);
            var u720 = Bilibili.BuildVideoPlayUrl("BV1xx411c7mD", 123, 64);
            TestRun.Check(u360.Contains("qn=16") && !u360.Contains("high_quality=1"), "bilibili: 360P URL 不带 high_quality");
            TestRun.Check(u480.Contains("qn=32") && !u480.Contains("high_quality=1"), "bilibili: 480P URL 不带 high_quality");
            TestRun.Check(u720.Contains("qn=64") && u720.Contains("high_quality=1"), "bilibili: 720P URL 带 high_quality=1");

            // 回归：新增扩展样式（样式 5..12，如日系杂志侧标）叠层点歌列表：
            // 1) 开启点歌列表但暂无观众点歌（默认歌单/空队列）时仍显示列表与提示；
            // 2) ?ow=compact 仅隐藏样式 3（守望先锋），不影响其他样式；
            // 3) 480×240 等小源具有紧凑点歌列表样式与四角落避让，不压盖卡片。
            TestRun.Check(page.Contains("!(owCompact && st.style === 3)") &&
                          !page.Contains("st.queueListEnabled && !owCompact && queueItems.length > 0"),
                "overlay queue: 开启点歌列表时不因空队列隐藏，且 ?ow=compact 仅作用于样式 3");
            TestRun.Check(page.Contains("播放列表 · 暂无点歌") &&
                          page.Contains("发「点歌 歌名」即可加入队列") &&
                          page.Contains("var qSmallExt = !!(st && st.style >= 5 && st.style <= 12"),
                "overlay queue: 空队列展示当前/默认歌单下一首与点歌提示，且扩展样式小源启用紧凑截断");
            TestRun.Check(page.Contains("body.style-ext #owQueue{width:158px !important;") &&
                          page.Contains("body.style-ext.has-small-q.sq-tr #extStyle") &&
                          page.Contains("body.style-ext.has-small-q.sq-tl #extStyle") &&
                          page.Contains("body.style-ext.has-small-q.sq-br #extStyle") &&
                          page.Contains("body.style-ext.has-small-q.sq-bl #extStyle"),
                "overlay queue: 样式 5..12 小源具备紧凑 #owQueue 与四角避让 CSS");

            // OpenCode hotfix 边界收紧回归：矮源（≤300px 高）紧凑列表与截断对所有非黑胶样式生效（防普通样式 0–3 在 180% 缩放下超视口底部），极矮窗降前 3 条防半行硬裁
            TestRun.Check(page.Contains("body #owQueue{width:158px !important;") &&
                          page.Contains("max-height:min(122px,calc(100vh - 12px));overflow:hidden;box-sizing:border-box;") &&
                          page.Contains("body #owQueue.q-tl{left:6px;top:6px;right:auto;bottom:auto;}") &&
                          page.Contains("body #owQueue.q-br{right:6px;bottom:6px;left:auto;top:auto;"),
                "overlay queue hotfix: ≤300px 矮源紧凑 #owQueue 通用样式与高度封顶覆盖所有样式");
            TestRun.Check(page.Contains("var qSmallTiny = !!(st && window.matchMedia && window.matchMedia('(max-height:300px)').matches);") &&
                          !page.Contains("st.style !== 4 && window.matchMedia") &&
                          page.Contains("var qSmallAll = qSmall || qSmallTiny || qSmallMid;") &&
                          page.Contains("var qSmallTake = (window.innerHeight && window.innerHeight <= 160) ? 3 : 5;") &&
                          page.Contains("queueItems.slice(0, qSmallTake)"),
                "overlay queue hotfix: 非黑胶小源统一矮源截断且极矮窗降为前 3 条");
            TestRun.Check(page.Contains("qTotal, qSmallAll, qSmallTake, emptyShow") &&
                          page.Contains("if(owQueue){ owQueue.className='hidden'; owQueueSig=''; }") &&
                          OverlayState.PageVersion == 31 &&
                          !page.Contains("setInterval(updateQueueList"),
                "overlay queue hotfix: 矮源档位纳入刷新签名、下播清理重置签名且零新增常驻定时器、PageVersion=31");
            TestRun.Check(page.Contains("body.style-ext:not(.hud-pos-sync).has-small-q.sq-tl #extStyle") &&
                          page.Contains("left:170px;right:0px;top:0;bottom:0;transform:scale(.62);transition:none !important;") &&
                          page.Contains("@media (max-height:300px) and (max-width:430px){") &&
                          page.Contains("left:0px;right:140px;top:0;bottom:0;transform:scale(.48);transition:none !important;"),
                "overlay queue hotfix: 矮源水平区间硬隔离避让（含 ≤430px 超窄源）与位置同步保护规则存在");

            // RA-R129-M1 回归：黑胶样式 4 在 261–300px 高度带不再落入「CSS 限高 122px 但 JS 不截条」缝隙
            TestRun.Check(page.Contains("var qSmallTiny = !!(st && window.matchMedia && window.matchMedia('(max-height:300px)').matches);") &&
                          page.Contains("queueItems.slice(0, qSmallTake)"),
                "overlay queue RA-R129-M1: ≤300px 截条覆盖黑胶样式 4，消除 261–300px 半行裁切缝隙");

            // RA-R129-M2 回归：扩展样式在 301–360px 窄源（900×320 / 640×360 等）100% 缩放也启用紧凑列表与水平硬隔离
            TestRun.Check(page.Contains("var qSmallMid = !!(st && st.style >= 5 && st.style <= 12 && window.matchMedia && window.matchMedia('(min-height:301px) and (max-height:360px) and (max-width:1000px)').matches);") &&
                          page.Contains("@media (min-height:301px) and (max-height:360px) and (max-width:1000px){") &&
                          page.Contains("@media (min-height:301px) and (max-height:360px) and (max-width:430px){") &&
                          page.Contains("body.style-ext #owQueue{width:128px !important;}") &&
                          page.Contains("body.style-ext:not(.hud-pos-sync).has-sc.sc-top.has-small-q.sq-tl #extStyle") &&
                          page.Contains("{top:96px;}"),
                "overlay queue RA-R129-M2: 301–360px 窄源紧凑列表与水平硬隔离规则存在且超窄覆盖齐全");
        }
    }
}
