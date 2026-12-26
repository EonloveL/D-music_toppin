namespace MusicToppin;

/// <summary>全部播放器样式元数据（纯逻辑，无 WinForms/WebView2 依赖）。</summary>
internal static class HudStyleInfo
{
    public const int StyleCount = 13;
    public const int MaxStyle = 12;

    private static readonly string[] Names =
    {
        "击杀播报",
        "极简",
        "环状毛玻璃",
        "守望先锋模式",
        "黑胶卡片",
        "液态玻璃封面卡",
        "灵动岛音浪胶囊",
        "极简电影字幕",
        "日系杂志侧标",
        "逐字流光歌词",
        "无框 LED 点阵灯牌",
        "经典 GameBoy LCD",
        "Hi-Fi 荧光管功放屏"
    };

    public static int Clamp(int style)
    {
        if (style < 0) return 0;
        return style > MaxStyle ? MaxStyle : style;
    }

    public static string GetName(int style)
    {
        var idx = Clamp(style);
        return Names[idx];
    }

    public static string[] AllNames()
    {
        var copy = new string[Names.Length];
        Array.Copy(Names, copy, Names.Length);
        return copy;
    }

    public static bool IsBrowserOnly(int style)
    {
        return style == 3;
    }

    public static bool NeedsCover(int style)
    {
        return style == 4 || style == 5 || style == 6 || style == 9;
    }

    public static bool HasBuiltInLyrics(int style)
    {
        return style >= 5 && style <= MaxStyle;
    }

    /// <summary>样式到 HudForm 兼容标志的唯一映射，保证启动初始化与热切换一致。</summary>
    public static void GetFlags(int style, out bool compact, out bool ring, out bool vinyl)
    {
        var s = Clamp(style);
        compact = s == 1;
        ring = s == 2;
        vinyl = s == 4;
    }

    public static bool HasMotionBars(int style)
    {
        return style == 6 || style == 10 || style == 12;
    }

    public static bool ShouldLoadLocalLyrics(int style, bool overlayEnabled, bool lyricsEnabled, bool taskbarLyricsEnabled)
    {
        if (style == 3 || HasBuiltInLyrics(style) || taskbarLyricsEnabled) return true;
        return lyricsEnabled && overlayEnabled && style != 1;
    }

    public static bool IsExtended(int style)
    {
        return style >= 5 && style <= MaxStyle;
    }

    /// <summary>除守望先锋模式（样式 3，须锚定游戏大招圆环）外，其余 HUD 样式支持向大画布浏览器源同步拖动位置。</summary>
    public static bool SupportsOverlayPositionSync(int style)
    {
        return Clamp(style) != 3;
    }

    /// <summary>按工作区可移动范围（edge-to-edge）将桌面 HUD 矩形归一化到 [0, 1]。</summary>
    public static void ComputeNormalizedPosition(
        int hudLeft, int hudTop, int hudWidth, int hudHeight,
        int areaLeft, int areaTop, int areaWidth, int areaHeight,
        out double normX, out double normY)
    {
        var availW = areaWidth - Math.Max(0, hudWidth);
        var availH = areaHeight - Math.Max(0, hudHeight);
        normX = availW <= 0 ? 0.5 : (hudLeft - areaLeft) / (double)availW;
        normY = availH <= 0 ? 0.5 : (hudTop - areaTop) / (double)availH;
        if (double.IsNaN(normX) || double.IsInfinity(normX)) normX = 0.5;
        if (double.IsNaN(normY) || double.IsInfinity(normY)) normY = 0.5;
        if (normX < 0.0) normX = 0.0; else if (normX > 1.0) normX = 1.0;
        if (normY < 0.0) normY = 0.0; else if (normY > 1.0) normY = 1.0;
    }

    /// <summary>根据歌词快照与当前播放进度提取桌面端所需的单句歌词、下一句与句内进度（0..1）。</summary>
    public static void FillLyrics(LyricsSnapshot snap, TimeSpan position, bool hasTimeline, bool estimated,
        out string currentLine, out string nextLine, out float progress)
    {
        currentLine = "";
        nextLine = "";
        progress = 0f;

        var lines = snap != null ? snap.Lines : null;
        if (lines == null || lines.Count == 0) return;

        if (!hasTimeline && !estimated)
        {
            currentLine = lines[0].Text ?? "";
            if (lines.Count > 1) nextLine = lines[1].Text ?? "";
            return;
        }

        var posSec = position.TotalSeconds;
        var before = posSec < lines[0].Time.TotalSeconds;
        if (before)
        {
            currentLine = "";
            nextLine = lines[0].Text ?? "";
            progress = 0f;
            return;
        }

        var idx = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Time.TotalSeconds <= posSec + 0.15) idx = i;
            else if (lines[i].Time.TotalSeconds > posSec) break;
        }

        currentLine = lines[idx].Text ?? "";
        var next = idx + 1;
        while (next < lines.Count && lines[next].Time == lines[idx].Time) next++;
        nextLine = next < lines.Count ? (lines[next].Text ?? "") : "";

        var start = lines[idx].Time.TotalSeconds;
        var end = next < lines.Count ? lines[next].Time.TotalSeconds : start + 6.0;
        if (end <= start) end = start + 6.0;
        var raw = (posSec - start) / (end - start);
        if (raw < 0) raw = 0;
        if (raw > 1) raw = 1;
        progress = (float)raw;
    }
}
