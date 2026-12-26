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

    /// <summary>仅对合法样式 0–12 中除守望先锋模式（样式 3，须锚定游戏大招圆环）外的样式支持向大画布浏览器源同步拖动位置。</summary>
    public static bool SupportsOverlayPositionSync(int style)
    {
        return style >= 0 && style <= MaxStyle && style != 3;
    }

    /// <summary>按工作区可移动范围（edge-to-edge）将桌面 HUD 矩形归一化到 [0, 1]（全程 double 运算防极端 int 溢出）。</summary>
    public static void ComputeNormalizedPosition(
        int hudLeft, int hudTop, int hudWidth, int hudHeight,
        int areaLeft, int areaTop, int areaWidth, int areaHeight,
        out double normX, out double normY)
    {
        var availW = areaWidth - (double)Math.Max(0, hudWidth);
        var availH = areaHeight - (double)Math.Max(0, hudHeight);
        normX = availW <= 0 ? 0.5 : ((double)hudLeft - areaLeft) / availW;
        normY = availH <= 0 ? 0.5 : ((double)hudTop - areaTop) / availH;
        if (double.IsNaN(normX) || double.IsInfinity(normX)) normX = 0.5;
        if (double.IsNaN(normY) || double.IsInfinity(normY)) normY = 0.5;
        if (normX < 0.0) normX = 0.0; else if (normX > 1.0) normX = 1.0;
        if (normY < 0.0) normY = 0.0; else if (normY > 1.0) normY = 1.0;
    }

    private static double ClampSyncUnit(double v)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return 0.5;
        if (v < 0.0) return 0.0;
        if (v > 1.0) return 1.0;
        return v;
    }

    private static double CleanSyncSize(double v, double fallback)
    {
        if (double.IsNaN(v) || double.IsInfinity(v) || v <= 0) return fallback;
        return v;
    }

    private static double CleanSyncNonNeg(double v)
    {
        if (double.IsNaN(v) || double.IsInfinity(v) || v < 0) return 0;
        return v;
    }

    private static int IRoundSync(double v)
    {
        if (v > 1000000) return 1000000;
        if (v < -1000000) return -1000000;
        return (int)Math.Floor(v + 0.5);
    }

    private static double SyncOverlapArea(double al, double at, double aw, double ah, double bl, double bt, double bw, double bh)
    {
        var ox = Math.Min(al + aw, bl + bw) - Math.Max(al, bl);
        var oy = Math.Min(at + ah, bt + bh) - Math.Max(at, bt);
        return (ox > 0 && oy > 0) ? ox * oy : 0.0;
    }

    private static double SyncOverlapInflated(double al, double at, double aw, double ah,
        double bl, double bt, double bw, double bh, double inflate)
    {
        return SyncOverlapArea(al, at, aw, ah, bl - inflate, bt - inflate, bw + 2 * inflate, bh + 2 * inflate);
    }

    /// <summary>
    /// 位置同步启用策略（与 OverlayServer PageHtml 中 JS shouldSyncHudPos 逐条对应）：
    /// 样式 3/越界样式/下播/未显示永不启用；URL ?syncPos=0 强制关（最高优先级）；
    /// URL ?syncPos=1 单源强制开（不受全局开关限制，但需横向视口 ≥640×360 以避开小源 @media 缩放位移）；
    /// 未显式传 URL 参数时按全局开关 st.hudPosSync，且只对真正横向大画布（≥1024×600 且宽大于高，排除 800×600 默认源与竖屏）自动启用。
    /// </summary>
    public static bool ShouldSyncHudPosition(
        bool serverEnabled, string syncPosParam, int style,
        bool outroMode, bool show, int viewportWidth, int viewportHeight)
    {
        if (!SupportsOverlayPositionSync(style) || outroMode || !show) return false;
        if (syncPosParam == "0") return false;
        if (syncPosParam == "1") return viewportWidth >= 640 && viewportHeight >= 360;
        if (!serverEnabled) return false;
        return viewportWidth >= 1024 && viewportHeight >= 600 && viewportWidth > viewportHeight;
    }

    public sealed class HudSyncLayoutResult
    {
        public int ContainerLeft;
        public int ContainerTop;
        public int CardLeft;
        public int CardTop;
        public bool LyricsVisible;
        public int LyricsLeft;
        public int LyricsTop;
        public bool ScTop;
        public bool QueueVisible;
        public string QueueCorner;
        public int QueueLeft;
        public int QueueTop;
        public int ToastLeft;
        public int ToastTop;
    }

    private static int AddCandValue(double[] arr, int count, double val, double minV, double maxV)
    {
        if (count >= arr.Length) return count;
        if (val < minV) val = minV;
        if (val > maxV) val = maxV;
        val = Math.Floor(val + 0.5);
        if (val < minV) val = minV;
        if (val > maxV) val = maxV;
        for (int i = 0; i < count; i++)
        {
            if (Math.Abs(arr[i] - val) < 0.01) return count;
        }
        arr[count] = val;
        return count + 1;
    }

    public static HudSyncLayoutResult ComputeHudSyncLayout(
        double vw, double vh, double rx, double ry,
        double cardW, double cardH, double cardOffsetX, double cardOffsetY, double stackExtraBottom,
        bool lyricsVisible, double lyrW, double lyrH,
        bool scActive, double scW, double scH, string scForce,
        bool queueVisible, double queueW, double queueH, string queuePreferred,
        bool toastVisible, double toastW, double toastH)
    {
        const double pad = 20.0, gap = 12.0, qMargin = 24.0;
        rx = ClampSyncUnit(rx);
        ry = ClampSyncUnit(ry);
        vw = CleanSyncSize(vw, 1920);
        vh = CleanSyncSize(vh, 1080);
        cardW = CleanSyncSize(cardW, 380);
        cardH = CleanSyncSize(cardH, 170);
        cardOffsetX = CleanSyncNonNeg(cardOffsetX);
        cardOffsetY = CleanSyncNonNeg(cardOffsetY);
        stackExtraBottom = CleanSyncNonNeg(stackExtraBottom);
        var stackTotalH = cardH + stackExtraBottom;
        var stackObsW = cardW + 2 * cardOffsetX;
        var effLyrW = Math.Max(1.0, Math.Min(CleanSyncSize(lyrW, 480), Math.Max(40.0, vw - 2.0 * pad)));
        lyrH = CleanSyncSize(lyrH, 64);
        scW = CleanSyncSize(scW, 400);
        scH = CleanSyncSize(scH, 100);
        var qW = CleanSyncSize(queueW, 368);
        var qH = CleanSyncSize(queueH, 160);
        var toastTW = CleanSyncSize(toastW, 360);
        var toastTH = CleanSyncSize(toastH, 32);

        var maxContL = Math.Max(pad, vw - pad - stackObsW);
        var maxContT = Math.Max(pad, vh - pad - (cardOffsetY + stackTotalH));
        var desiredContL = pad + rx * Math.Max(0.0, vw - stackObsW - 2.0 * pad);
        var desiredContT = (pad + ry * Math.Max(0.0, vh - cardH - 2.0 * pad)) - cardOffsetY;

        bool onlyTop = scActive && scForce == "top";
        bool onlyBottom = !scActive || (scActive && scForce == "bottom");
        int scOptCount = (onlyTop || onlyBottom) ? 1 : 2;

        string prefQ = (queuePreferred == "tl" || queuePreferred == "tr" || queuePreferred == "bl" || queuePreferred == "br")
            ? queuePreferred : "tr";
        string[] qOrder = { prefQ, "tr", "bl", "tl", "br" };

        bool haveBest = false;
        double bestScore = double.MaxValue;
        int bestContL = 0, bestContT = 0, bestLX = 0, bestLY = 0;
        bool bestShowLyr = false, bestScTop = false;
        string bestQCorner = prefQ;
        double bestQL = qMargin, bestQT = qMargin;

        var xs = new double[6];
        var ys = new double[5];
        var lysX = new double[3];

        for (int si = 0; si < scOptCount; si++)
        {
            bool isTop = onlyTop ? true : (onlyBottom ? false : (si == 1));
            double scL = (vw - scW) / 2.0;
            double scT = isTop ? 20.0 : (vh - 16.0 - scH);

            for (int qj = 0; qj < qOrder.Length; qj++)
            {
                if (!queueVisible && qj > 0) break;
                string qc = qOrder[qj];
                bool dup = false;
                for (int t = 0; t < qj; t++) if (qOrder[t] == qc) { dup = true; break; }
                if (dup) continue;

                double qL = 0, qT = 0;
                if (queueVisible)
                {
                    qL = (qc == "tl" || qc == "bl") ? qMargin : (vw - qMargin - qW);
                    qT = (qc == "tl" || qc == "tr") ? qMargin : (vh - qMargin - qH);
                }

                int nx = 0, ny = 0;
                nx = AddCandValue(xs, nx, desiredContL, pad, maxContL);
                nx = AddCandValue(xs, nx, pad, pad, maxContL);
                nx = AddCandValue(xs, nx, maxContL, pad, maxContL);
                nx = AddCandValue(xs, nx, (vw - stackObsW) / 2.0, pad, maxContL);
                if (queueVisible)
                {
                    nx = AddCandValue(xs, nx, qL - stackObsW - 8, pad, maxContL);
                    nx = AddCandValue(xs, nx, qL + qW + 8, pad, maxContL);
                }

                ny = AddCandValue(ys, ny, desiredContT, pad, maxContT);
                ny = AddCandValue(ys, ny, pad, pad, maxContT);
                ny = AddCandValue(ys, ny, maxContT, pad, maxContT);
                if (queueVisible)
                {
                    ny = AddCandValue(ys, ny, qT - 8 - cardOffsetY - stackTotalH, pad, maxContT);
                    ny = AddCandValue(ys, ny, qT + qH + 8 - cardOffsetY, pad, maxContT);
                }

                for (int xi = 0; xi < nx; xi++)
                for (int yi = 0; yi < ny; yi++)
                {
                    double contL = xs[xi], contT = ys[yi];
                    double stackL = contL, stackT = contT + cardOffsetY, stackW = stackObsW, stackH = stackTotalH;
                    double stackBottom = stackT + stackTotalH;
                    double cardLeft = contL + cardOffsetX;

                    double stackOv = 0;
                    if (scActive) stackOv += SyncOverlapArea(stackL, stackT, stackW, stackH, scL, scT, scW, scH);
                    if (queueVisible) stackOv += SyncOverlapArea(stackL, stackT, stackW, stackH, qL, qT, qW, qH);
                    if (queueVisible && scActive) stackOv += SyncOverlapArea(qL, qT, qW, qH, scL, scT, scW, scH);

                    double bestLyrOv = double.MaxValue, bestLocalLX = stackL, bestLocalLY = stackBottom + gap;
                    if (lyricsVisible)
                    {
                        int lnx = 0;
                        double lyrMinL = pad, lyrMaxL = Math.Max(pad, vw - pad - effLyrW);
                        lnx = AddCandValue(lysX, lnx, cardLeft + cardW / 2.0 - effLyrW / 2.0, lyrMinL, lyrMaxL);
                        if (queueVisible)
                        {
                            lnx = AddCandValue(lysX, lnx, qL + qW + 8, lyrMinL, lyrMaxL);
                            lnx = AddCandValue(lysX, lnx, qL - effLyrW - 8, lyrMinL, lyrMaxL);
                        }

                        for (int li = 0; li < 2; li++)
                        {
                            double rawLY = li == 0 ? (stackBottom + gap) : (stackT - gap - lyrH);
                            for (int lx = 0; lx < lnx; lx++)
                            {
                                double candLY = rawLY;
                                double minLY = 8.0, maxLY = Math.Max(minLY, vh - 8.0 - lyrH);
                                if (candLY < minLY) candLY = minLY;
                                if (candLY > maxLY) candLY = maxLY;
                                candLY = Math.Floor(candLY + 0.5);
                                double lyLeft = lysX[lx];

                                double lyOv = SyncOverlapArea(lyLeft, candLY, effLyrW, lyrH, stackL, stackT, stackW, stackH);
                                if (scActive) lyOv += SyncOverlapArea(lyLeft, candLY, effLyrW, lyrH, scL, scT, scW, scH);
                                if (queueVisible) lyOv += SyncOverlapArea(lyLeft, candLY, effLyrW, lyrH, qL, qT, qW, qH);
                                if (lyOv < bestLyrOv)
                                {
                                    bestLyrOv = lyOv;
                                    bestLocalLX = lyLeft;
                                    bestLocalLY = candLY;
                                }
                            }
                        }
                    }

                    double shift = Math.Abs(contL - desiredContL) + Math.Abs(contT - desiredContT) + (isTop ? 0.5 : 0.0);
                    double hidePenalty = lyricsVisible ? 100000.0 : 0.0;
                    double scoreHide = stackOv * 1000000.0 + hidePenalty + shift;
                    double scoreShow = lyricsVisible ? ((stackOv + bestLyrOv) * 1000000.0 + shift) : double.MaxValue;

                    bool useShow = lyricsVisible && scoreShow <= scoreHide;
                    double candScore = useShow ? scoreShow : scoreHide;

                    if (!haveBest || candScore < bestScore)
                    {
                        haveBest = true;
                        bestScore = candScore;
                        bestContL = IRoundSync(contL);
                        bestContT = IRoundSync(contT);
                        bestShowLyr = useShow;
                        bestLX = IRoundSync(bestLocalLX);
                        bestLY = IRoundSync(bestLocalLY);
                        bestScTop = isTop;
                        bestQCorner = qc;
                        bestQL = qL;
                        bestQT = qT;
                    }
                }
            }
        }

        var res = new HudSyncLayoutResult
        {
            ContainerLeft = bestContL,
            ContainerTop = bestContT,
            CardLeft = IRoundSync(bestContL + cardOffsetX),
            CardTop = IRoundSync(bestContT + cardOffsetY),
            LyricsVisible = bestShowLyr,
            LyricsLeft = bestLX,
            LyricsTop = bestLY,
            ScTop = bestScTop,
            QueueVisible = queueVisible,
            QueueCorner = bestQCorner,
            QueueLeft = IRoundSync(bestQL),
            QueueTop = IRoundSync(bestQT)
        };

        double scLeftF = (vw - scW) / 2.0;
        double scTopYF = bestScTop ? 20.0 : (vh - 16.0 - scH);
        if (toastVisible)
        {
            double stackObsL = bestContL;
            double stackObsW2 = stackObsW;
            double stackObsT = bestContT + cardOffsetY;
            double stackObsBottom = stackObsT + stackTotalH;
            double refBottom = bestShowLyr ? Math.Max(stackObsBottom, bestLY + lyrH) : stackObsBottom;
            double centerX = bestContL + cardOffsetX + cardW / 2.0;
            double cardCenterY = bestContT + cardOffsetY + cardH / 2.0;

            double maxTLAll = Math.Max(8.0, vw - 8.0 - toastW);
            double maxTTAll = Math.Max(8.0, vh - 8.0 - toastH);
            var tcL = new double[55];
            var tcT = new double[55];
            int tcN = 0;

            Action<double, double> addToastCand = (rawL, rawT) =>
            {
                if (tcN >= tcL.Length) return;
                double l = rawL, t = rawT;
                if (l < 8.0) l = 8.0;
                if (l > maxTLAll) l = maxTLAll;
                if (t < 8.0) t = 8.0;
                if (t > maxTTAll) t = maxTTAll;
                l = Math.Floor(l + 0.5);
                t = Math.Floor(t + 0.5);
                for (int k = 0; k < tcN; k++)
                {
                    if (Math.Abs(tcL[k] - l) < 0.01 && Math.Abs(tcT[k] - t) < 0.01) return;
                }
                tcL[tcN] = l;
                tcT[tcN] = t;
                tcN++;
            };

            addToastCand(centerX - toastW / 2.0, refBottom + 10.0);
            addToastCand(centerX - toastW / 2.0, stackObsT - 10.0 - toastH);
            addToastCand((vw - toastW) / 2.0, 10.0);
            addToastCand((vw - toastW) / 2.0, vh - 10.0 - toastH);
            addToastCand(stackObsL - 12.0 - toastW, cardCenterY - toastH / 2.0);
            addToastCand(stackObsL + stackObsW2 + 12.0, cardCenterY - toastH / 2.0);
            for (int gy = 0; gy < 7; gy++)
                for (int gx = 0; gx < 7; gx++)
                    addToastCand(maxTLAll * gx / 6.0, maxTTAll * gy / 6.0);

            double scLeftF2 = (vw - scW) / 2.0;
            double scTopYF2 = bestScTop ? 20.0 : (vh - 16.0 - scH);
            double bestRawOv = double.MaxValue, bestClearOv = double.MaxValue;
            int bestIdx = 0;

            for (int ci = 0; ci < tcN; ci++)
            {
                double tlD = tcL[ci], ttD = tcT[ci];
                double rawOv = SyncOverlapArea(tlD, ttD, toastW, toastH, stackObsL, stackObsT, stackObsW2, stackTotalH);
                double clrOv = SyncOverlapInflated(tlD, ttD, toastW, toastH, stackObsL, stackObsT, stackObsW2, stackTotalH, 6.0);
                if (bestShowLyr)
                {
                    rawOv += SyncOverlapArea(tlD, ttD, toastW, toastH, bestLX, bestLY, effLyrW, lyrH);
                    clrOv += SyncOverlapInflated(tlD, ttD, toastW, toastH, bestLX, bestLY, effLyrW, lyrH, 6.0);
                }
                if (scActive)
                {
                    rawOv += SyncOverlapArea(tlD, ttD, toastW, toastH, scLeftF2, scTopYF2, scW, scH);
                    clrOv += SyncOverlapInflated(tlD, ttD, toastW, toastH, scLeftF2, scTopYF2, scW, scH, 6.0);
                }
                if (queueVisible)
                {
                    rawOv += SyncOverlapArea(tlD, ttD, toastW, toastH, bestQL, bestQT, qW, qH);
                    clrOv += SyncOverlapInflated(tlD, ttD, toastW, toastH, bestQL, bestQT, qW, qH, 6.0);
                }

                if (rawOv < bestRawOv - 0.001 ||
                    (Math.Abs(rawOv - bestRawOv) < 0.001 && (clrOv < bestClearOv - 0.001 ||
                        (Math.Abs(clrOv - bestClearOv) < 0.001 && ci < bestIdx))))
                {
                    bestRawOv = rawOv;
                    bestClearOv = clrOv;
                    bestIdx = ci;
                }
            }
            res.ToastLeft = IRoundSync(tcL[bestIdx]);
            res.ToastTop = IRoundSync(tcT[bestIdx]);
        }

        return res;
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
