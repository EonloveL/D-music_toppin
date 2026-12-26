using System.IO;
using System.Text;

namespace MusicToppin;

/// <summary>直播间年度 / 阶段点歌数据统计与 AI 年度报告提示词窗口（锚定 B 站 UID、含 BV 解析标题与直播场次时间，零常驻 Timer）。</summary>
internal sealed class RequestStatsForm : Form
{
    private readonly RequestStatsLogStore _statsLog;
    private readonly RequestHistoryStore _historyFallback;
    private readonly Action _openHistory;

    private readonly UiComboBox _rangeCombo;
    private readonly TextBox _nameBox;
    private readonly Label _kpiTotalVal;
    private readonly Label _kpiUniqueVal;
    private readonly Label _kpiUsersVal;
    private readonly Label _kpiPeakVal;

    private readonly UiButton _tabRankBtn;
    private readonly UiButton _tabPromptBtn;
    private readonly UiButton _tabSummaryBtn;

    private readonly Panel _rankPanel;
    private readonly TextBox _songsBox;
    private readonly TextBox _artistsBox;
    private readonly TextBox _usersBox;
    private readonly TextBox _metaBox;
    private readonly TextBox _promptBox;
    private readonly TextBox _summaryBox;
    private readonly Label _statusLabel;

    private RequestStatsReport _currentReport = new RequestStatsReport();
    private List<RequestStatsRecord> _currentFilteredRecords = new List<RequestStatsRecord>();
    private readonly List<Font> _ownedFonts = new List<Font>();

    /// <summary>兼容旧构造签名（仅用 300 条历史仓库时调用）。</summary>
    public RequestStatsForm(RequestHistoryStore history, Action openHistory)
        : this(null, history, openHistory)
    {
    }

    public RequestStatsForm(RequestStatsLogStore statsLog, RequestHistoryStore historyFallback, Action openHistory)
    {
        _statsLog = statsLog;
        _historyFallback = historyFallback;
        _openHistory = openHistory;

        Text = "年度点歌数据统计与 AI 报告 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(880, 660);
        MinimumSize = new Size(720, 560);
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader(
            "年度点歌数据统计与 AI 报告",
            "锚定 B 站 UID 汇总曲目、BV 解析标题、歌手、平台与直播时段；一键复制提示词给任意 AI 生成年度报告",
            64);

        // 顶部筛选栏
        var filterCard = new UiCard
        {
            Dock = DockStyle.Top,
            Height = 72,
            HeaderText = "统计口径",
            ShowAccentBar = true
        };

        var rangeLbl = new Label
        {
            Text = "时间范围",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(14, 34),
            AutoSize = true
        };

        _rangeCombo = new UiComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(76, 30),
            Width = 116
        };
        _rangeCombo.Items.AddRange(new object[] { "今日", "近 7 天", "近 30 天", "本年度", "全部记录" });
        _rangeCombo.SelectedIndex = (int)StatsTimeRange.ThisYear;
        UiTheme.StyleComboBox(_rangeCombo);
        _rangeCombo.SelectedIndexChanged += (_, _) => Reload();

        var nameLbl = new Label
        {
            Text = "主播/房间名（可选）",
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(210, 34),
            AutoSize = true
        };

        _nameBox = new TextBox();
        var nameHost = UiTheme.WrapInput(_nameBox, new Point(342, 29), 300, 29);
        _nameBox.TextChanged += (_, _) => UpdateTextOutputs();

        var refreshBtn = UiTheme.MakeButton("刷新", UiButtonKind.Secondary, new Size(72, 29), new Point(656, 29));
        refreshBtn.Click += (_, _) => Reload();

        void LayoutFilter()
        {
            var cw = filterCard.ClientSize.Width;
            if (cw <= 0) return;
            refreshBtn.Left = cw - 14 - refreshBtn.Width;
            nameHost.Width = Math.Max(100, refreshBtn.Left - nameHost.Left - 10);
        }
        filterCard.Resize += (_, _) => LayoutFilter();
        filterCard.HandleCreated += (_, _) => LayoutFilter();
        filterCard.Controls.AddRange(new Control[] { rangeLbl, _rangeCombo, nameLbl, nameHost, refreshBtn });
        LayoutFilter();

        var filterWrap = new Panel
        {
            Dock = DockStyle.Top,
            Height = 86,
            Padding = new Padding(16, 10, 16, 4),
            BackColor = UiTheme.Bg
        };
        filterWrap.Controls.Add(filterCard);

        // KPI 卡片行
        var kpiRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 72,
            ColumnCount = 4,
            RowCount = 1,
            Padding = new Padding(16, 4, 16, 6),
            BackColor = UiTheme.Bg
        };
        for (var i = 0; i < 4; i++) kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        kpiRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var kpiFont = new Font("Microsoft YaHei UI", 13.5f, FontStyle.Bold);
        _ownedFonts.Add(kpiFont);
        kpiRow.Controls.Add(MakeKpiCard("总点歌 / 直播场次", kpiFont, out _kpiTotalVal), 0, 0);
        kpiRow.Controls.Add(MakeKpiCard("去重曲目 / 歌手", kpiFont, out _kpiUniqueVal), 1, 0);
        kpiRow.Controls.Add(MakeKpiCard("活跃观众（UID 锚定）", kpiFont, out _kpiUsersVal), 2, 0);
        kpiRow.Controls.Add(MakeKpiCard("最热时段 / BV 视频", kpiFont, out _kpiPeakVal), 3, 0);

        // 视图切换按钮条
        var tabBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 42,
            Padding = new Padding(16, 4, 16, 4),
            BackColor = UiTheme.Bg
        };
        var tabFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            WrapContents = false,
            BackColor = UiTheme.Bg
        };
        _tabRankBtn = MakeTabBtn("年度榜单", 96, () => SwitchTab(0));
        _tabPromptBtn = MakeTabBtn("AI 年度报告提示词", 142, () => SwitchTab(1));
        _tabSummaryBtn = MakeTabBtn("纯文本摘要", 104, () => SwitchTab(2));
        tabFlow.Controls.AddRange(new Control[] { _tabRankBtn, _tabPromptBtn, _tabSummaryBtn });
        tabBar.Controls.Add(tabFlow);

        // 内容区
        var contentWrap = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 2, 16, 6),
            BackColor = UiTheme.Bg
        };

        var monoFont = new Font("Consolas", 9.1f);
        _ownedFonts.Add(monoFont);

        _rankPanel = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Bg };
        var rankGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = UiTheme.Bg
        };
        rankGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        rankGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        rankGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        rankGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

        rankGrid.Controls.Add(MakeTextCard("热门歌曲 / BV 解析标题 Top 10", monoFont, out _songsBox), 0, 0);
        rankGrid.Controls.Add(MakeTextCard("热门歌手 / UP主 Top 10", monoFont, out _artistsBox), 1, 0);
        rankGrid.Controls.Add(MakeTextCard("头号点歌观众 Top 10（锚定 B 站 UID）", monoFont, out _usersBox), 0, 1);
        rankGrid.Controls.Add(MakeTextCard("平台分布、BV 与直播场次概况", monoFont, out _metaBox), 1, 1);
        _rankPanel.Controls.Add(rankGrid);

        _promptBox = MakeFullTextBox(monoFont);
        _promptBox.Visible = false;

        _summaryBox = MakeFullTextBox(monoFont);
        _summaryBox.Visible = false;

        contentWrap.Controls.Add(_rankPanel);
        contentWrap.Controls.Add(_promptBox);
        contentWrap.Controls.Add(_summaryBox);

        // 底部状态与按钮栏
        _statusLabel = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 22,
            ForeColor = UiTheme.TextSecondary,
            BackColor = UiTheme.Bg,
            Padding = new Padding(18, 0, 16, 0),
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var bottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 54,
            BackColor = UiTheme.Surface,
            Padding = new Padding(14, 10, 14, 10)
        };
        bottom.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Border, 1f);
            e.Graphics.DrawLine(pen, 0, 0, bottom.Width, 0);
        };

        var leftBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            Width = 680,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = UiTheme.Surface
        };
        var copyPromptBtn = MakeBarBtn("一键复制 AI 提示词", UiButtonKind.Primary, 146, CopyAiPrompt);
        var copySummaryBtn = MakeBarBtn("复制摘要", UiButtonKind.Secondary, 88, CopySummary);
        var exportMdBtn = MakeBarBtn("导出报告 (.md)…", UiButtonKind.Secondary, 118, ExportMarkdown);
        var exportCsvBtn = MakeBarBtn("导出明细 (.csv)…", UiButtonKind.Secondary, 120, ExportCsv);
        var historyBtn = MakeBarBtn("点歌历史…", UiButtonKind.Secondary, 90, () => _openHistory?.Invoke());
        leftBar.Controls.AddRange(new Control[] { copyPromptBtn, copySummaryBtn, exportMdBtn, exportCsvBtn, historyBtn });

        var closeBtn = MakeBarBtn("关闭", UiButtonKind.Secondary, 74, Close);
        closeBtn.Margin = Padding.Empty;
        closeBtn.Dock = DockStyle.Right;
        CancelButton = closeBtn;

        void LayoutBottomBar()
        {
            var avail = bottom.ClientSize.Width - bottom.Padding.Horizontal;
            var maxLeftW = Math.Max(160, avail - closeBtn.Width - 10);
            if (leftBar.Width != maxLeftW) leftBar.Width = maxLeftW;
        }
        bottom.Resize += (_, _) => LayoutBottomBar();
        bottom.HandleCreated += (_, _) => LayoutBottomBar();
        bottom.Controls.Add(leftBar);
        bottom.Controls.Add(closeBtn);
        LayoutBottomBar();

        Controls.Add(contentWrap);
        Controls.Add(_statusLabel);
        Controls.Add(tabBar);
        Controls.Add(kpiRow);
        Controls.Add(filterWrap);
        Controls.Add(bottom);
        Controls.Add(header);

        SwitchTab(0);
        Reload();
        Shown += (_, _) =>
        {
            _songsBox.SelectionLength = 0;
            _artistsBox.SelectionLength = 0;
            _usersBox.SelectionLength = 0;
            _metaBox.SelectionLength = 0;
            _promptBox.SelectionLength = 0;
            _summaryBox.SelectionLength = 0;
            _rangeCombo.Focus();
        };
    }

    private static UiButton MakeTabBtn(string text, int width, Action onClick)
    {
        var btn = UiTheme.MakeButton(text, UiButtonKind.Secondary, new Size(width, 30));
        btn.Margin = new Padding(0, 0, 8, 0);
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static UiButton MakeBarBtn(string text, UiButtonKind kind, int width, Action onClick)
    {
        var btn = UiTheme.MakeButton(text, kind, new Size(width, 32));
        btn.Margin = new Padding(0, 0, 8, 0);
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static Panel MakeKpiCard(string title, Font valFont, out Label valLabel)
    {
        var card = new UiCard
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 8, 0),
            ShowAccentBar = false
        };
        var cap = new Label
        {
            Text = title,
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(12, 8),
            AutoSize = true
        };
        valLabel = new Label
        {
            Text = "0",
            Font = valFont,
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            Location = new Point(12, 28),
            Size = new Size(150, 26),
            AutoEllipsis = true
        };
        var vRef = valLabel;
        card.Resize += (_, _) => { vRef.Width = Math.Max(60, card.ClientSize.Width - 20); };
        card.Controls.Add(cap);
        card.Controls.Add(valLabel);
        return card;
    }

    private static UiCard MakeTextCard(string title, Font font, out TextBox box)
    {
        var card = new UiCard
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 8, 8),
            HeaderText = title,
            ShowAccentBar = true
        };
        box = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            TabStop = false,
            WordWrap = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = UiTheme.Surface,
            ForeColor = UiTheme.TextPrimary,
            Font = font,
            Location = new Point(12, 30),
            Size = new Size(200, 100)
        };
        var bRef = box;
        void LayoutBox()
        {
            var cw = card.ClientSize.Width;
            var ch = card.ClientSize.Height;
            if (cw <= 0 || ch <= 0) return;
            bRef.Width = Math.Max(80, cw - 20);
            bRef.Height = Math.Max(40, ch - 38);
        }
        card.Resize += (_, _) => LayoutBox();
        card.HandleCreated += (_, _) => LayoutBox();
        card.Controls.Add(box);
        return card;
    }

    private static TextBox MakeFullTextBox(Font font)
    {
        return new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            WordWrap = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = UiTheme.SurfaceAlt,
            ForeColor = UiTheme.TextPrimary,
            Font = font
        };
    }

    private void SwitchTab(int index)
    {
        _rankPanel.Visible = index == 0;
        _promptBox.Visible = index == 1;
        _summaryBox.Visible = index == 2;

        _tabRankBtn.Kind = index == 0 ? UiButtonKind.Primary : UiButtonKind.Secondary;
        _tabPromptBtn.Kind = index == 1 ? UiButtonKind.Primary : UiButtonKind.Secondary;
        _tabSummaryBtn.Kind = index == 2 ? UiButtonKind.Primary : UiButtonKind.Secondary;
        _tabRankBtn.Invalidate();
        _tabPromptBtn.Invalidate();
        _tabSummaryBtn.Invalidate();
    }

    private StatsTimeRange SelectedRange()
    {
        var idx = _rangeCombo.SelectedIndex;
        if (idx < 0 || idx > 4) return StatsTimeRange.ThisYear;
        return (StatsTimeRange)idx;
    }

    public void Reload()
    {
        if (IsDisposed) return;
        var range = SelectedRange();
        var now = DateTime.Now;

        if (_statsLog != null)
        {
            var all = _statsLog.Snapshot();
            _currentFilteredRecords = RequestStatsBuilder.FilterRecords(all, range, now);
            _currentReport = RequestStatsBuilder.BuildAnnual(all, range, now);
        }
        else
        {
            var entries = _historyFallback != null ? _historyFallback.Snapshot() : new List<RequestHistoryEntry>();
            _currentFilteredRecords = new List<RequestStatsRecord>();
            _currentReport = RequestStatsBuilder.Build(entries, range, now);
        }

        _kpiTotalVal.Text = _currentReport.TotalRequests + " 次 / " + _currentReport.LiveSessionCount + " 场";
        _kpiUniqueVal.Text = _currentReport.UniqueSongs + " / " + _currentReport.UniqueArtists;
        _kpiUsersVal.Text = _currentReport.UniqueRequesters + " 人";
        _kpiPeakVal.Text = (_currentReport.PeakHour >= 0 ? (_currentReport.PeakHour.ToString("00") + ":00") : "—") +
                            " / " + _currentReport.VideoCount + " BV";

        _songsBox.Text = FormatRankLines(_currentReport.TopSongs, includeSubtitle: true);
        _artistsBox.Text = FormatRankLines(_currentReport.TopArtists, includeSubtitle: false);
        _usersBox.Text = FormatRankLines(_currentReport.TopRequesters, includeSubtitle: true);
        _metaBox.Text = FormatMetaLines(_currentReport);

        UpdateTextOutputs();

        var scope = "当前口径：" + _currentReport.RangeLabel + "，共 " + _currentReport.TotalRequests +
                    " 条（UID 锚定 " + _currentReport.UidAnchoredCount + " 条）";
        if (_currentReport.HistoryCapped)
            scope += " · 已达日志容量上限";
        SetStatus(scope, UiTheme.TextSecondary);
    }

    private void UpdateTextOutputs()
    {
        if (IsDisposed) return;
        _promptBox.Text = RequestStatsBuilder.BuildAiPrompt(_currentReport, _nameBox.Text).Replace("\n", Environment.NewLine);
        _summaryBox.Text = RequestStatsBuilder.BuildSummaryText(_currentReport).Replace("\n", Environment.NewLine);
    }

    private static string FormatRankLines(List<StatRankItem> items, bool includeSubtitle)
    {
        if (items == null || items.Count == 0) return "暂无数据";
        var sb = new StringBuilder();
        var max = items[0].Count > 0 ? items[0].Count : 1;
        for (var i = 0; i < items.Count; i++)
        {
            var it = items[i];
            var barLen = Math.Max(1, (int)Math.Round(it.Count * 8.0 / max));
            var bar = new string('█', barLen);
            var label = includeSubtitle && !string.IsNullOrWhiteSpace(it.Subtitle)
                ? (it.Name + "（" + it.Subtitle + "）")
                : it.Name;
            sb.Append((i + 1).ToString("0")).Append(". ").AppendLine(label);
            sb.Append("   ").Append(bar).Append(" ")
              .Append(it.Count).Append("次 (").Append(it.Percent.ToString("0.0")).AppendLine("%)");
        }
        return sb.ToString().TrimEnd();
    }

    private static string FormatMetaLines(RequestStatsReport report)
    {
        if (report == null || report.TotalRequests == 0) return "暂无数据";
        var sb = new StringBuilder();
        sb.AppendLine("【平台分布】");
        for (var i = 0; i < report.PlatformBreakdown.Count; i++)
        {
            var p = report.PlatformBreakdown[i];
            sb.AppendLine("• " + p.Name + "：" + p.Count + " 次（" + p.Percent.ToString("0.0") + "%）");
        }
        sb.AppendLine();
        sb.AppendLine("【直播与 BV 概况】");
        sb.AppendLine("• BV 视频点播：" + report.VideoCount + " 次");
        sb.AppendLine("• 主播手动点播：" + report.ManualCount + " 次");
        if (report.LiveSessionCount > 0)
        {
            sb.AppendLine("• 直播场次：" + report.LiveSessionCount + " 场（场均 " + report.AvgRequestsPerSession.ToString("0.0") + " 次）");
            sb.AppendLine("• 最热场次：" + report.BusiestSessionLabel);
        }
        if (report.PeakMonth >= 1)
            sb.AppendLine("• 最热月份：" + report.PeakMonth + " 月（" + report.PeakMonthCount + " 次）");
        if (report.PeakHour >= 0)
            sb.AppendLine("• 最热时段：" + report.PeakHour.ToString("00") + ":00–" + report.PeakHour.ToString("00") + ":59（" + report.PeakHourCount + " 次）");
        return sb.ToString().TrimEnd();
    }

    private void CopyAiPrompt()
    {
        try
        {
            var text = RequestStatsBuilder.BuildAiPrompt(_currentReport, _nameBox.Text);
            Clipboard.SetText(text);
            SetStatus("✓ 已复制 AI 年度报告提示词，直接粘贴给任意 AI 即可生成报告！", UiTheme.Success);
            UiToast.ShowMessage("已复制 AI 年度报告提示词", 2200, false);
        }
        catch (Exception ex)
        {
            SetStatus("复制失败：" + ex.Message, UiTheme.Danger);
        }
    }

    private void CopySummary()
    {
        try
        {
            var text = RequestStatsBuilder.BuildSummaryText(_currentReport);
            Clipboard.SetText(text);
            SetStatus("✓ 已复制点歌统计摘要到剪贴板", UiTheme.Success);
        }
        catch (Exception ex)
        {
            SetStatus("复制失败：" + ex.Message, UiTheme.Danger);
        }
    }

    private void ExportMarkdown()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "导出年度点歌统计与 AI 报告提示词",
            Filter = "Markdown 文件 (*.md)|*.md|文本文件 (*.txt)|*.txt",
            FileName = "music-toppin-annual-stats-" + DateTime.Now.ToString("yyyyMMdd") + ".md"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Music Toppin 直播间点歌统计（" + _currentReport.RangeLabel + "）");
            sb.AppendLine();
            sb.AppendLine("## 统计摘要");
            sb.AppendLine();
            sb.AppendLine("```text");
            sb.AppendLine(RequestStatsBuilder.BuildSummaryText(_currentReport).TrimEnd());
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("## 可直接复制给 AI 的年度报告提示词");
            sb.AppendLine();
            sb.AppendLine(RequestStatsBuilder.BuildAiPrompt(_currentReport, _nameBox.Text).TrimEnd());
            File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(false));
            SetStatus("✓ 已导出报告到：" + dialog.FileName, UiTheme.Success);
        }
        catch (Exception ex)
        {
            UiDialog.Show(this, "导出失败：" + ex.Message, "点歌数据统计", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ExportCsv()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "导出点歌明细 CSV（含 BV 解析标题、UID 与直播时间）",
            Filter = "CSV 文件 (*.csv)|*.csv",
            FileName = "music-toppin-requests-" + DateTime.Now.ToString("yyyyMMdd") + ".csv"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var csv = RequestStatsLogStore.ExportCsv(_currentFilteredRecords);
            File.WriteAllText(dialog.FileName, csv, new UTF8Encoding(true)); // UTF-8 BOM 方便 Excel 直接打开
            SetStatus("✓ 已导出 " + _currentFilteredRecords.Count + " 条明细到：" + dialog.FileName, UiTheme.Success);
        }
        catch (Exception ex)
        {
            UiDialog.Show(this, "导出 CSV 失败：" + ex.Message, "点歌数据统计", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void SetStatus(string text, Color color)
    {
        _statusLabel.Text = text ?? "";
        _statusLabel.ForeColor = color;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var f in _ownedFonts) { try { f.Dispose(); } catch { } }
            _ownedFonts.Clear();
        }
        base.Dispose(disposing);
    }
}
