using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace MusicToppin;

/// <summary>下方「已播完」灰卡的一层布局。</summary>
internal sealed class PrevCardLayout
{
    public RectangleF Card;
    public RectangleF Status;
    public RectangleF Title;
    public RectangleF Artist;
    public float Alpha;
    public float Scale;
}

/// <summary>浮窗布局结果：所有矩形在窗口内以设备像素计。</summary>
internal sealed class HudLayout
{
    public int Width;
    public int Height;
    public bool LeftAligned;   // 经典样式贴左侧：灰卡左对齐、强调条在右、动画向左滑入

    public RectangleF Card;
    public RectangleF Header;
    public RectangleF Title;
    public RectangleF Artist;
    public RectangleF Requester;
    public float DividerY;
    public RectangleF NavPrev;
    public RectangleF NavNext;
    public RectangleF Progress;

    public List<PrevCardLayout> PrevCards = new List<PrevCardLayout>();
}

/// <summary>环状样式：圆心在屏幕外侧，当前卡在弧顶，上一首/下一首分列两侧。</summary>
internal sealed class RingLayout
{
    public int Width;
    public int Height;
    public int Side;       // 0 上 / 1 下 / 2 左 / 3 右

    public float CurrentWidth;
    public float CurrentHeight;
    public float SideWidth;
    public float SideHeight;

    public float CenterX;
    public float CenterY;
    public float Radius;
    public float CurrentAngle;
    public float PrevAngle;
    public float NextAngle;
    public float RollSign;
    public float Theta;

    public bool HasPrev;
    public bool HasNext;
    public bool HasTimeline;
    public bool HasOutPrev;
    public RectangleF PrevRect;
    public RectangleF NextRect;
    public string PrevTitle = "";
    public string PrevArtist = "";
    public string OutPrevTitle = "";
    public string OutPrevArtist = "";
    public string NextTitle = "";
    public string NextArtist = "";
    public int QueueCount;
}

/// <summary>黑胶卡片布局：桌面浮窗与浏览器源共用同一套视觉（400×200 @ s=1）。</summary>
internal sealed class VinylLayout
{
    public int Width;
    public int Height;
    public RectangleF Card;
    public RectangleF Disc;
    public RectangleF Title;
    public RectangleF Artist;
    public RectangleF Requester;
    public RectangleF Bar;
    public RectangleF TimePos;
    public RectangleF TimeDur;
    public RectangleF Next;
}

/// <summary>纯 GDI+ 绘制，无 GPU、无额外线程，只在内容变化时重绘。</summary>
internal static class HudRenderer
{
    public const float DesignWidth = 404f;

    /// <summary>静止状态最多显示 2 张：播放完毕 + 更早播放（各一张）。</summary>
    public const int VisiblePrevCards = 2;

    private const float PadX = 15f;
    private const float PadY = 12f;
    private const float AccentW = 3f;
    private const float Radius = 10f;
    private const float GreenPad = 12f;

    /// <summary>.NET Framework 没有 MathF，这里做一层小型浮点工具。</summary>
    private static class MF
    {
        public static float Round(float v) { return (float)Math.Round(v); }
        public static float Max(float a, float b) { return a > b ? a : b; }
        public static float Min(float a, float b) { return a < b ? a : b; }
        public static float Ceil(float v) { return (float)Math.Ceiling(v); }
        public static float Ceiling(float v) { return (float)Math.Ceiling(v); }
        public static float Clamp(float v, float min, float max) { return v < min ? min : (v > max ? max : v); }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
    }

    /// <summary>当前配色（由托盘「颜色」菜单驱动）。卡片底色固定，只允许改文字/强调色/背景透明度。</summary>
    public static HudTheme Theme = HudTheme.Default;

    private static Color C_CardOpaque { get { return HudTheme.WithAlpha(Theme.Card, 255); } }
    private static Color C_Accent { get { return Theme.Accent; } }
    private static Color C_Title { get { return Theme.Title; } }
    private static Color C_Artist { get { return Theme.Artist; } }
    private static Color C_Requester { get { return HudTheme.Blend(Theme.Artist, Theme.Card, 0.72f); } }
    private static Color C_Muted { get { return HudTheme.Blend(Theme.Artist, Theme.Card, 0.62f); } }
    private static Color C_NavInk { get { return HudTheme.Blend(Theme.Title, Theme.Card, 0.86f); } }
    private static Color C_DimTitle { get { return HudTheme.Blend(Theme.Title, Theme.Card, 0.55f); } }
    private static Color C_DimArtist { get { return HudTheme.Blend(Theme.Artist, Theme.Card, 0.55f); } }
    private static Color C_Streak { get { return HudTheme.Blend(Theme.Title, Theme.Card, 0.8f); } }
    private static Color C_Border { get { return Color.FromArgb(36, Theme.Title); } }
    private static Color C_BorderOpaque { get { return Color.FromArgb(52, Theme.Title); } }

    private static readonly Dictionary<(string, float, FontStyle), Font> Fonts = new();

    private static Font F(string family, float px, FontStyle style)
    {
        var key = (family, px, style);
        Font font;
        if (!Fonts.TryGetValue(key, out font))
        {
            font = new Font(family, px, style, GraphicsUnit.Pixel);
            Fonts[key] = font;
        }
        return font;
    }

    private static Font TitleFont(float s, bool compact) { return F("Microsoft YaHei UI", (compact ? 16f : 19f) * s, FontStyle.Bold); }
    private static Font ArtistFont(float s, bool compact) { return F("Microsoft YaHei UI", (compact ? 12.5f : 14f) * s, FontStyle.Regular); }
    private static Font VinylTitleFont(float s) { return F("Microsoft YaHei UI", 20f * s, FontStyle.Bold); }
    private static Font VinylArtistFont(float s) { return F("Microsoft YaHei UI", 13f * s, FontStyle.Regular); }
    private static Font VinylSmallFont(float s) { return F("Microsoft YaHei UI", 11f * s, FontStyle.Regular); }
    private static Font RequesterFont(float s, bool compact) { return F("Microsoft YaHei UI", (compact ? 10.5f : 11.5f) * s, FontStyle.Regular); }
    private static Font TagFont(float s) { return F("Microsoft YaHei UI", 11f * s, FontStyle.Bold); }
    private static Font NavFont(float s) { return F("Microsoft YaHei UI", 12.5f * s, FontStyle.Regular); }
    private static Font NavKeyFont(float s) { return F("Microsoft YaHei UI", 10f * s, FontStyle.Regular); }
    private static Font MonoFont(float s) { return F("Consolas", 11f * s, FontStyle.Regular); }
    private static Font StreakFont(float s) { return F("Microsoft YaHei UI", 10.5f * s, FontStyle.Regular); }
    private static Font PrevTitleFont(float s, float scale) { return F("Microsoft YaHei UI", 16f * s * scale, FontStyle.Bold); }
    private static Font PrevArtistFont(float s, float scale) { return F("Microsoft YaHei UI", 12.5f * s * scale, FontStyle.Regular); }
    private static Font RingTitleFont(float s) { return F("Microsoft YaHei UI", 17f * s, FontStyle.Bold); }
    private static Font RingArtistFont(float s) { return F("Microsoft YaHei UI", 12f * s, FontStyle.Regular); }
    private static Font RingSideTitleFont(float s) { return F("Microsoft YaHei UI", 13f * s, FontStyle.Bold); }
    private static Font RingSideArtistFont(float s) { return F("Microsoft YaHei UI", 10.5f * s, FontStyle.Regular); }
    private static Font RingTagFont(float s) { return F("Microsoft YaHei UI", 10f * s, FontStyle.Bold); }
    private static Font RingTimeFont(float s) { return F("Consolas", 9.5f * s, FontStyle.Regular); }

    private static StringFormat WrapFormat()
    {
        return new StringFormat { Trimming = StringTrimming.None };
    }

    private static StringFormat EllipsisFormat()
    {
        return new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
    }

    private static StringFormat EllipsisFormat(StringAlignment alignment)
    {
        return new StringFormat
        {
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap,
            Alignment = alignment
        };
    }

    private static float MeasureWrapped(Graphics g, string text, Font font, float width)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        using (var sf = WrapFormat())
        {
            return g.MeasureString(text, font, new SizeF(width, 10000f), sf).Height;
        }
    }

    /// <summary>每一层的缩放（越往下越小）。</summary>
    private static float PrevScale(int index)
    {
        return 1f - 0.045f * index;
    }

    /// <summary>每一层的静止透明度。</summary>
    private static float PrevAlpha(int index)
    {
        switch (index)
        {
            case 0: return 232f;
            case 1: return 196f;
            default: return 136f;
        }
    }

    public static HudLayout Measure(Graphics g, float s, NowPlaying np, bool compact, bool green, bool leftAligned)
    {
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        var layout = new HudLayout { LeftAligned = leftAligned };
        var width = MF.Round(DesignWidth * s);
        var innerW = width - (PadX * 2 + AccentW) * s;

        var titleH = MF.Max(TitleFont(s, compact).Height, MeasureWrapped(g, np.Title, TitleFont(s, compact), innerW));
        // 超长标题兜底：最多 10 行，避免窗口高到屏幕外（正常歌曲远达不到）
        var titleLineCap = TitleFont(s, compact).Height * 10f;
        if (titleH > titleLineCap) titleH = titleLineCap;
        var artistH = string.IsNullOrWhiteSpace(np.Artist)
            ? 0f
            : MF.Max(ArtistFont(s, compact).Height, MeasureWrapped(g, np.Artist, ArtistFont(s, compact), innerW));
        var hasRequester = !string.IsNullOrWhiteSpace(np.Requester);
        var requesterH = hasRequester ? RequesterFont(s, compact).Height : 0f;

        var headerH = 14f * s;
        var navRowH = 17f * s;

        var hasTimeline = np.HasTimeline && np.Duration > TimeSpan.Zero;

        // 点歌播放时多一行「下一首」；队列空了就把这行收起来
        var hasNext = np.QueueCount > 0 && !string.IsNullOrWhiteSpace(np.NextTitle);
        var navBlockH = navRowH + (hasNext ? 3f * s + navRowH : 0f);

        var cardH = PadY * s * 2 + headerH + 8f * s + titleH + 5f * s + artistH
                    + (string.IsNullOrWhiteSpace(np.Artist) ? 0 : 4f * s)
                    + (hasRequester ? 3f * s + requesterH : 0f)
                    + 11f * s + navBlockH
                    + (hasTimeline ? 5f * s : 0f);

        layout.Width = (int)width;
        layout.Card = new RectangleF(0, 0, width, cardH);

        var y = PadY * s;
        layout.Header = new RectangleF(PadX * s + AccentW * s, y, innerW, headerH);
        y += headerH + 8f * s;
        layout.Title = new RectangleF(PadX * s + AccentW * s, y, innerW, titleH);
        y += titleH + 5f * s;
        layout.Artist = new RectangleF(PadX * s + AccentW * s, y, innerW, artistH);
        if (artistH > 0) y += artistH + 4f * s;

        if (hasRequester)
        {
            layout.Requester = new RectangleF(PadX * s + AccentW * s, y, innerW, requesterH);
            y += requesterH + 3f * s;
        }
        else
        {
            layout.Requester = RectangleF.Empty;
        }

        y += 11f * s;
        layout.DividerY = y;
        y += 2f * s;

        layout.NavPrev = new RectangleF(PadX * s + AccentW * s, y, innerW, navRowH);
        y += navRowH + 3f * s;
        if (hasNext)
        {
            layout.NavNext = new RectangleF(PadX * s + AccentW * s, y, innerW, navRowH);
            y += navRowH + 3f * s;
        }
        layout.Progress = new RectangleF(0, cardH - 2f * s, width, hasTimeline ? 2f * s : 0f);

        var totalH = cardH;
        var gap = 9f * s;

        // 布局最多 3 个槽位：静止时只画前 2 个，第 3 个仅用于「被挤下去」的动画残影
        var slots = compact ? 0 : Math.Min(np.PrevCount, NowPlaying.HistorySlots);
        for (var i = 0; i < slots; i++)
        {
            var title = np.PrevTitles != null && i < np.PrevTitles.Length ? np.PrevTitles[i] : "";
            if (string.IsNullOrWhiteSpace(title)) break;
            var artist = np.PrevArtists != null && i < np.PrevArtists.Length ? np.PrevArtists[i] : "";
            var scale = PrevScale(i);

            var cardW = MF.Round(width * scale);
            var innerWi = cardW - (PadX * 2 + AccentW) * s * scale;
            var tH = MF.Max(PrevTitleFont(s, scale).Height, MeasureWrapped(g, title, PrevTitleFont(s, scale), innerWi));
            var aH = string.IsNullOrWhiteSpace(artist)
                ? 0f
                : MF.Max(PrevArtistFont(s, scale).Height, MeasureWrapped(g, artist, PrevArtistFont(s, scale), innerWi));

            var h = PadY * s * scale * 2 + 13f * s * scale + 6f * s * scale + tH
                    + (aH > 0 ? aH + 3f * s * scale : 0f);

            var card = new PrevCardLayout
            {
                // 贴左侧时灰卡向左对齐，贴右侧时保持原来的右对齐
                Card = new RectangleF(leftAligned ? 0f : width - cardW, totalH + gap, cardW, h),
                Alpha = PrevAlpha(i),
                Scale = scale
            };

            var py = card.Card.Y + PadY * s * scale;
            card.Status = new RectangleF(card.Card.X + (PadX * s + AccentW * s) * scale, py, innerWi, 13f * s * scale);
            py += 13f * s * scale + 6f * s * scale;
            card.Title = new RectangleF(card.Card.X + (PadX * s + AccentW * s) * scale, py, innerWi, tH);
            py += tH;
            if (aH > 0)
            {
                py += 3f * s * scale;
                card.Artist = new RectangleF(card.Card.X + (PadX * s + AccentW * s) * scale, py, innerWi, aH);
            }

            layout.PrevCards.Add(card);

            // 第 3 个槽位只是动画残影，不占静止高度
            if (i < VisiblePrevCards) totalH = card.Card.Bottom + gap;
        }

        if (green)
        {
            var pad = GreenPad * s;
            layout.Card = Shift(layout.Card, pad);
            layout.Header = Shift(layout.Header, pad);
            layout.Title = Shift(layout.Title, pad);
            layout.Artist = Shift(layout.Artist, pad);
            layout.NavPrev = Shift(layout.NavPrev, pad);
            layout.NavNext = Shift(layout.NavNext, pad);
            layout.Progress = Shift(layout.Progress, pad);
            foreach (var card in layout.PrevCards)
            {
                card.Card = Shift(card.Card, pad);
                card.Status = Shift(card.Status, pad);
                card.Title = Shift(card.Title, pad);
                card.Artist = Shift(card.Artist, pad);
            }
            layout.DividerY += pad;
            layout.Width = (int)MF.Ceiling(width + pad * 2);
            layout.Height = (int)MF.Ceiling(totalH + pad * 2);
            return layout;
        }

        layout.Height = (int)MF.Ceiling(totalH);
        return layout;
    }

    // ---- 环状毛玻璃样式 ----

    public static RingLayout MeasureRing(Graphics g, float s, NowPlaying np, int side)
    {
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        side = Math.Max(0, Math.Min(3, side));

        var layout = new RingLayout
        {
            Side = side,
            Theta = 34f,
            Radius = (side <= 1 ? 420f : 230f) * s
        };

        var horizontal = side <= 1;
        layout.CurrentWidth = (horizontal ? 300f : 260f) * s;
        layout.SideWidth = (horizontal ? 210f : 180f) * s;

        var currentInner = layout.CurrentWidth - 24f * s;
        var titleFont = RingTitleFont(s);
        var artistFont = RingArtistFont(s);
        var titleH = Math.Min(MeasureWrapped(g, np.Title, titleFont, currentInner), titleFont.Height * 2f);
        if (titleH < titleFont.Height) titleH = titleFont.Height;
        var artistH = string.IsNullOrWhiteSpace(np.Artist)
            ? 0f
            : Math.Min(MeasureWrapped(g, np.Artist, artistFont, currentInner), artistFont.Height * 2f);
        if (artistH > 0f && artistH < artistFont.Height) artistH = artistFont.Height;

        var hasTimeline = np.HasTimeline && np.Duration > TimeSpan.Zero;
        layout.CurrentHeight = 12f * s + 14f * s + 6f * s + titleH
                               + (artistH > 0f ? 4f * s + artistH : 0f)
                               + (hasTimeline ? 4f * s : 0f) + 8f * s;

        layout.HasPrev = np.PrevCount > 0 && np.PrevTitles != null && np.PrevTitles.Length > 0 &&
                         !string.IsNullOrWhiteSpace(np.PrevTitles[0]);
        layout.HasNext = np.QueueCount > 0 && !string.IsNullOrWhiteSpace(np.NextTitle);
        layout.PrevTitle = layout.HasPrev ? (np.PrevTitles[0] ?? "") : "";
        layout.PrevArtist = layout.HasPrev && np.PrevArtists != null && np.PrevArtists.Length > 0
            ? (np.PrevArtists[0] ?? "") : "";

        // 再往前一首：切歌时作为「滚出」的旧上一首，让滚动看起来是连续的
        layout.HasOutPrev = np.PrevCount > 1 && np.PrevTitles != null && np.PrevTitles.Length > 1 &&
                            !string.IsNullOrWhiteSpace(np.PrevTitles[1]);
        layout.OutPrevTitle = layout.HasOutPrev ? (np.PrevTitles[1] ?? "") : "";
        layout.OutPrevArtist = layout.HasOutPrev && np.PrevArtists != null && np.PrevArtists.Length > 1
            ? (np.PrevArtists[1] ?? "") : "";

        layout.NextTitle = np.NextTitle ?? "";
        layout.NextArtist = np.NextArtist ?? "";
        layout.QueueCount = np.QueueCount;
        layout.HasTimeline = hasTimeline;

        var sideInner = layout.SideWidth - 20f * s;
        var prevH = RingSideHeight(g, s, layout.PrevTitle, layout.PrevArtist, sideInner);
        var nextH = RingSideHeight(g, s, layout.NextTitle, layout.NextArtist, sideInner);
        var outH = layout.HasOutPrev
            ? RingSideHeight(g, s, layout.OutPrevTitle, layout.OutPrevArtist, sideInner)
            : 0f;
        layout.SideHeight = Math.Max(70f * s, Math.Max(prevH, Math.Max(nextH, outH)));

        layout.Width = (int)Math.Ceiling((horizontal ? 688f : 310f) * s);
        layout.Height = horizontal
            ? (int)Math.Ceiling(Math.Max(210f * s, layout.CurrentHeight + 90f * s))
            : (int)Math.Ceiling(560f * s);

        if (horizontal)
        {
            layout.CenterX = layout.Width / 2f;
            var currentCenterY = side == 0
                ? layout.Height - layout.CurrentHeight / 2f - 10f * s
                : layout.CurrentHeight / 2f + 10f * s;

            // 上/下：下一首在左，上一首在右；沿圆周向右滚到当前
            layout.CurrentAngle = side == 0 ? 90f : 270f;
            layout.NextAngle = layout.CurrentAngle + (side == 0 ? layout.Theta : -layout.Theta);
            layout.PrevAngle = layout.CurrentAngle - (side == 0 ? layout.Theta : -layout.Theta);
            layout.RollSign = side == 0 ? -1f : 1f;
            layout.CenterY = side == 0 ? currentCenterY - layout.Radius : currentCenterY + layout.Radius;
        }
        else
        {
            layout.CenterY = layout.Height / 2f;
            var currentCenterX = side == 2
                ? layout.Width - layout.CurrentWidth / 2f - 10f * s
                : layout.CurrentWidth / 2f + 10f * s;

            // 左/右：下一首在上，上一首在下；沿圆周向下滚到当前
            layout.CurrentAngle = side == 2 ? 0f : 180f;
            layout.NextAngle = layout.CurrentAngle + (side == 2 ? -layout.Theta : layout.Theta);
            layout.PrevAngle = layout.CurrentAngle + (side == 2 ? layout.Theta : -layout.Theta);
            layout.RollSign = side == 2 ? 1f : -1f;
            layout.CenterX = side == 2 ? currentCenterX - layout.Radius : currentCenterX + layout.Radius;
        }

        // 侧边卡片静止时的命中区（动画期间只用于点击，不跟随瞬时角度）
        var prevRadians = layout.PrevAngle * (float)Math.PI / 180f;
        var nextRadians = layout.NextAngle * (float)Math.PI / 180f;
        var prevCenterX = layout.CenterX + layout.Radius * (float)Math.Cos(prevRadians);
        var prevCenterY = layout.CenterY + layout.Radius * (float)Math.Sin(prevRadians);
        var nextCenterX = layout.CenterX + layout.Radius * (float)Math.Cos(nextRadians);
        var nextCenterY = layout.CenterY + layout.Radius * (float)Math.Sin(nextRadians);

        layout.PrevRect = new RectangleF(
            prevCenterX - layout.SideWidth / 2f, prevCenterY - layout.SideHeight / 2f,
            layout.SideWidth, layout.SideHeight);
        layout.NextRect = new RectangleF(
            nextCenterX - layout.SideWidth / 2f, nextCenterY - layout.SideHeight / 2f,
            layout.SideWidth, layout.SideHeight);

        return layout;
    }

    private static float RingSideHeight(Graphics g, float s, string title, string artist, float innerWidth)
    {
        if (string.IsNullOrWhiteSpace(title)) return 0f;

        var titleFont = RingSideTitleFont(s);
        var titleH = Math.Min(MeasureWrapped(g, title, titleFont, innerWidth), titleFont.Height * 2f);
        if (titleH < titleFont.Height) titleH = titleFont.Height;

        var artistH = 0f;
        if (!string.IsNullOrWhiteSpace(artist))
        {
            var artistFont = RingSideArtistFont(s);
            artistH = Math.Min(MeasureWrapped(g, artist, artistFont, innerWidth), artistFont.Height * 2f);
            if (artistH < artistFont.Height) artistH = artistFont.Height;
        }

        return 10f * s + 14f * s + 5f * s + titleH + (artistH > 0f ? 3f * s + artistH : 0f) + 8f * s;
    }

    /// <summary>黑胶卡片：固定 424×212 外接包络（绿幕模式加外边距），保证有无封面与四方向切换不跳动。</summary>
    public static VinylLayout MeasureVinyl(float s, bool green = false)
    {
        var pad = green ? GreenPad * s : 0f;
        var l = new VinylLayout();
        l.Width = (int)MF.Ceiling(VinylPeekGeometry.BaseWidth * s + pad * 2f);
        l.Height = (int)MF.Ceiling(VinylPeekGeometry.BaseHeight * s + pad * 2f);

        // 经典无封面黑胶卡（400×200）居中放在固定包络内
        var ox = (VinylPeekGeometry.BaseWidth - 400f) / 2f * s + pad;
        var oy = (VinylPeekGeometry.BaseHeight - 200f) / 2f * s + pad;
        var cw = 400f * s;
        var ch = 200f * s;
        l.Card = new RectangleF(ox, oy, cw, ch);
        l.Disc = new RectangleF(ox + 14f * s, oy + (ch - 140f * s) / 2f, 140f * s, 140f * s);
        var x = ox + 178f * s;
        var w = cw - 178f * s - 16f * s;
        l.Title = new RectangleF(x, oy + 24f * s, w, 52f * s);
        l.Artist = new RectangleF(x, oy + 80f * s, w, 20f * s);
        l.Requester = new RectangleF(x, oy + 102f * s, w, 16f * s);
        l.Bar = new RectangleF(x, oy + 126f * s, w, 5f * s);
        l.TimePos = new RectangleF(x, oy + 138f * s, w / 2f, 14f * s);
        l.TimeDur = new RectangleF(x + w / 2f, oy + 138f * s, w / 2f, 14f * s);
        l.Next = new RectangleF(x, oy + 158f * s, w, 16f * s);
        return l;
    }

    /// <summary>黑胶卡片绘制（无封面经典回退）：圆盘按播放进度旋转，颜色跟随主题与背景透明度设置。</summary>
    private static void FillGreenOpaque(Graphics g, int width, int height)
    {
        // AntiAlias 下填整数矩形会让顶行/左列边缘采样只有 50% 覆盖（alpha=128/64），切 None 并外扩 1px 确保纯绿 A=255
        var prev = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None;
        using (var bg = new SolidBrush(Color.FromArgb(255, 0, 255, 0)))
            g.FillRectangle(bg, -1, -1, width + 2, height + 2);
        g.SmoothingMode = prev;
    }

    public static void DrawVinyl(Graphics g, float s, NowPlaying np, VinylLayout l, bool green)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        if (green)
        {
            FillGreenOpaque(g, l.Width, l.Height);
        }

        var opacity = MF.Clamp(Theme.CardOpacity, 0.05f, 1f);
        using (var path = RoundRect(l.Card, 24f * s))
        {
            using (var fill = new SolidBrush(green ? C_CardOpaque : HudTheme.WithAlpha(Theme.Card, (int)(255f * opacity))))
                g.FillPath(fill, path);
            if (!green)
            {
                using (var sheenClip = g.Clip)
                {
                    g.SetClip(path);
                    using (var sheen = new Pen(Color.FromArgb(Math.Max(8, (int)(22 * opacity)), 255, 255, 255), MF.Max(1f, s)))
                        g.DrawLine(sheen, l.Card.X + 8f * s, l.Card.Y + 0.5f * s, l.Card.Right - 8f * s, l.Card.Y + 0.5f * s);
                    g.Clip = sheenClip;
                }
            }
            using (var pen = new Pen(Color.FromArgb(56, Theme.Title), MF.Max(1f, s)))
                g.DrawPath(pen, path);
        }

        // 黑胶盘 + 纹路 + 旋转标记（每 60 秒转一圈）
        var disc = l.Disc;
        var cx = disc.X + disc.Width / 2f;
        var cy = disc.Y + disc.Height / 2f;
        var r = disc.Width / 2f;
        using (var b = new SolidBrush(Color.FromArgb(255, 16, 18, 24)))
            g.FillEllipse(b, disc);
        using (var rim = new Pen(Color.FromArgb(62, 255, 255, 255), MF.Max(1f, s)))
            g.DrawEllipse(rim, disc);

        using (var pen = new Pen(Color.FromArgb(38, 255, 255, 255), MF.Max(1f, 1f * s)))
        {
            for (var i = 1; i <= 6; i++)
            {
                var rr = r - i * 8f * s;
                if (rr <= 0) break;
                g.DrawEllipse(pen, cx - rr, cy - rr, rr * 2f, rr * 2f);
            }
        }

        var state = g.Save();
        try
        {
            g.TranslateTransform(cx, cy);
            g.RotateTransform((float)((np.Position.TotalSeconds * 6.0) % 360.0));
            using (var pen = new Pen(Theme.Accent, MF.Max(2f, 2f * s)))
                g.DrawLine(pen, 0, -r * 0.18f, 0, -r * 0.9f);
        }
        finally
        {
            g.Restore(state);
        }

        var labelR = r * 0.38f;
        using (var b = new SolidBrush(Theme.Accent))
            g.FillEllipse(b, cx - labelR, cy - labelR, labelR * 2f, labelR * 2f);
        using (var b = new SolidBrush(Color.FromArgb(255, 10, 12, 16)))
            g.FillEllipse(b, cx - labelR * 0.12f, cy - labelR * 0.12f, labelR * 0.24f, labelR * 0.24f);

        using (var b = new SolidBrush(C_Title))
        using (var fmt = new StringFormat { Trimming = StringTrimming.EllipsisWord, FormatFlags = StringFormatFlags.LineLimit })
            g.DrawString(np.Title ?? "", VinylTitleFont(s), b, l.Title, fmt);

        if (!string.IsNullOrWhiteSpace(np.Artist))
        {
            using (var b = new SolidBrush(C_Artist))
            using (var fmt = EllipsisFormat())
                g.DrawString(np.Artist, VinylArtistFont(s), b, l.Artist, fmt);
        }

        if (!string.IsNullOrWhiteSpace(np.Requester))
        {
            using (var b = new SolidBrush(C_Requester))
            using (var fmt = EllipsisFormat())
                g.DrawString("点歌人：" + np.Requester, VinylSmallFont(s), b, l.Requester, fmt);
        }

        using (var trackPath = RoundRect(l.Bar, l.Bar.Height / 2f))
        using (var b = new SolidBrush(Color.FromArgb(36, 255, 255, 255)))
            g.FillPath(b, trackPath);

        if (np.HasTimeline && np.Duration > TimeSpan.Zero)
        {
            var progress = MF.Clamp((float)(np.Position.TotalSeconds / np.Duration.TotalSeconds), 0f, 1f);
            if (progress > 0f)
            {
                var fillW = Math.Max(l.Bar.Height, l.Bar.Width * progress);
                var fillRect = new RectangleF(l.Bar.X, l.Bar.Y, Math.Min(l.Bar.Width, fillW), l.Bar.Height);
                using (var fillPath = RoundRect(fillRect, l.Bar.Height / 2f))
                using (var b = new SolidBrush(Theme.Accent))
                    g.FillPath(b, fillPath);
            }

            using (var b = new SolidBrush(C_Muted))
            using (var fmt = EllipsisFormat())
                g.DrawString(Fmt(np.Position), VinylSmallFont(s), b, l.TimePos, fmt);
            using (var b = new SolidBrush(C_Muted))
            using (var fmt = EllipsisFormat(StringAlignment.Far))
                g.DrawString(Fmt(np.Duration), VinylSmallFont(s), b, l.TimeDur, fmt);
        }

        if (!string.IsNullOrWhiteSpace(np.NextTitle))
        {
            var suffix = np.QueueCount > 1 ? "（队列 " + np.QueueCount + "）" : "";
            using (var b = new SolidBrush(C_Muted))
            using (var fmt = EllipsisFormat())
                g.DrawString("下一首：" + np.NextTitle + suffix, VinylSmallFont(s), b, l.Next, fmt);
        }
    }

    private static RectangleF ToRectF(VinylRect r) { return new RectangleF(r.X, r.Y, r.W, r.H); }

    /// <summary>
    /// 黑胶斜探构图（仅 Style 4 有封面时）：
    /// 后层 = 旋转黑胶圆盘向指定斜角探出约半张；前层 = 正立圆角方形专辑封套；
    /// 旁侧 = 独立文字信息面板（不压圆盘不压封面）。绿幕模式下底色纯 #00FF00 且不画任何外阴影/接触阴影。
    /// </summary>
    public static void DrawVinylPeek(Graphics g, float s, NowPlaying np, Bitmap cover, VinylPeekDirection dir, VinylLayout l, bool green)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        var pad = green ? GreenPad * s : 0f;
        var geo = VinylCover.ComputePeekGeometry(s, dir, pad);

        if (green)
        {
            FillGreenOpaque(g, l.Width, l.Height);
        }

        // 1) 后层：黑胶唱片圆盘（随 np.Position 旋转，暂停即停转）
        var disc = ToRectF(geo.Disc);
        var cx = disc.X + disc.Width / 2f;
        var cy = disc.Y + disc.Height / 2f;
        var r = disc.Width / 2f;

        using (var b = new SolidBrush(Color.FromArgb(255, 16, 18, 24)))
            g.FillEllipse(b, disc);
        using (var rim = new Pen(Color.FromArgb(72, 255, 255, 255), MF.Max(1f, s)))
            g.DrawEllipse(rim, disc);

        using (var groovePen = new Pen(Color.FromArgb(42, 255, 255, 255), MF.Max(1f, 0.9f * s)))
        {
            for (var i = 1; i <= 6; i++)
            {
                var rr = r - i * 6.5f * s;
                if (rr <= r * 0.36f) break;
                g.DrawEllipse(groovePen, cx - rr, cy - rr, rr * 2f, rr * 2f);
            }
        }

        var rotState = g.Save();
        try
        {
            g.TranslateTransform(cx, cy);
            g.RotateTransform((float)((np.Position.TotalSeconds * 24.0) % 360.0));
            // 旋转高光扇弧（非绿幕下增强唱片转动质感；绿幕下用不透明浅灰高光避免半透明绿边）
            var sheenRect = new RectangleF(-r * 0.84f, -r * 0.84f, r * 1.68f, r * 1.68f);
            using (var sheenPen = new Pen(green ? Color.FromArgb(255, 52, 58, 70) : Color.FromArgb(56, 255, 255, 255), MF.Max(2f, 5f * s)))
            {
                g.DrawArc(sheenPen, sheenRect, -38f, 32f);
                g.DrawArc(sheenPen, sheenRect, 142f, 32f);
            }
            using (var markerPen = new Pen(Theme.Accent, MF.Max(2f, 2f * s)))
                g.DrawLine(markerPen, 0, -r * 0.42f, 0, -r * 0.9f);
        }
        finally
        {
            g.Restore(rotState);
        }

        var labelR = r * 0.36f;
        using (var b = new SolidBrush(Theme.Accent))
            g.FillEllipse(b, cx - labelR, cy - labelR, labelR * 2f, labelR * 2f);
        using (var b = new SolidBrush(Color.FromArgb(255, 10, 12, 16)))
            g.FillEllipse(b, cx - labelR * 0.14f, cy - labelR * 0.14f, labelR * 0.28f, labelR * 0.28f);

        // 2) 前层：正立圆角方形专辑封套（不旋转）
        var sleeve = ToRectF(geo.Sleeve);
        var sleeveRadius = 14f * s;
        using (var sleevePath = RoundRect(sleeve, sleeveRadius))
        {
            using (var oldClip = g.Clip)
            {
                g.SetClip(sleevePath, CombineMode.Intersect);
                if (cover != null)
                {
                    g.DrawImage(cover, sleeve);
                }
                else
                {
                    using (var fb = new SolidBrush(C_CardOpaque)) g.FillPath(fb, sleevePath);
                }
                // 封套内侧接触阴影：画完封面后裁剪在封套路径内、沿靠圆盘的内边缘轻压暗，与浏览器 inset 阴影一致（不外溢脏黑影）
                if (!green)
                {
                    for (var k = 0; k < 4; k++)
                    {
                        var alpha = 34 - k * 7;
                        // 画靠封套内侧的窄边矩形（严格裁剪在 sleevePath 内）
                        var edgeRectX = geo.DiscOnLeft
                            ? new RectangleF(sleeve.X + k * 1.5f * s, sleeve.Y, 1.6f * s, sleeve.Height)
                            : new RectangleF(sleeve.Right - (k + 1) * 1.5f * s, sleeve.Y, 1.6f * s, sleeve.Height);
                        var edgeRectY = geo.DiscOnTop
                            ? new RectangleF(sleeve.X, sleeve.Y + k * 1.5f * s, sleeve.Width, 1.6f * s)
                            : new RectangleF(sleeve.X, sleeve.Bottom - (k + 1) * 1.5f * s, sleeve.Width, 1.6f * s);
                        using (var eb = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0)))
                        {
                            g.FillRectangle(eb, edgeRectX);
                            g.FillRectangle(eb, edgeRectY);
                        }
                    }
                }
                g.Clip = oldClip;
            }
            using (var border = new Pen(green ? Color.FromArgb(255, 220, 226, 236) : Color.FromArgb(120, 255, 255, 255), MF.Max(1f, 1.2f * s)))
                g.DrawPath(border, sleevePath);
        }

        // 4) 独立信息面板（远离圆盘探出侧，不压圆盘不压封面）
        var panel = ToRectF(geo.InfoPanel);
        var opacity = MF.Clamp(Theme.CardOpacity, 0.05f, 1f);
        using (var panelPath = RoundRect(panel, 16f * s))
        {
            using (var fill = new SolidBrush(green ? C_CardOpaque : HudTheme.WithAlpha(Theme.Card, (int)(255f * opacity))))
                g.FillPath(fill, panelPath);
            using (var pen = new Pen(green ? HudTheme.WithAlpha(Theme.Title, 90) : Color.FromArgb(56, Theme.Title), MF.Max(1f, s)))
                g.DrawPath(pen, panelPath);
        }

        var titleRect = ToRectF(geo.Title);
        var artistRect = ToRectF(geo.Artist);
        var reqRect = ToRectF(geo.Requester);
        var barRect = ToRectF(geo.Bar);
        var timePosRect = ToRectF(geo.TimePos);
        var timeDurRect = ToRectF(geo.TimeDur);
        var nextRect = ToRectF(geo.Next);

        using (var b = new SolidBrush(C_Title))
        using (var fmt = new StringFormat { Trimming = StringTrimming.EllipsisWord, FormatFlags = StringFormatFlags.LineLimit })
            g.DrawString(np.Title ?? "", F("Microsoft YaHei UI", 16.5f * s, FontStyle.Bold), b, titleRect, fmt);

        if (!string.IsNullOrWhiteSpace(np.Artist))
        {
            using (var b = new SolidBrush(C_Artist))
            using (var fmt = EllipsisFormat())
                g.DrawString(np.Artist, F("Microsoft YaHei UI", 12f * s, FontStyle.Regular), b, artistRect, fmt);
        }

        if (!string.IsNullOrWhiteSpace(np.Requester))
        {
            using (var b = new SolidBrush(C_Requester))
            using (var fmt = EllipsisFormat())
                g.DrawString("点歌人：" + np.Requester, VinylSmallFont(s), b, reqRect, fmt);
        }

        using (var trackPath = RoundRect(barRect, barRect.Height / 2f))
        using (var b = new SolidBrush(green ? Color.FromArgb(255, 48, 54, 66) : Color.FromArgb(38, 255, 255, 255)))
            g.FillPath(b, trackPath);

        if (np.HasTimeline && np.Duration > TimeSpan.Zero)
        {
            var progress = MF.Clamp((float)(np.Position.TotalSeconds / np.Duration.TotalSeconds), 0f, 1f);
            if (progress > 0f)
            {
                var fillW = Math.Max(barRect.Height, barRect.Width * progress);
                var fillRect = new RectangleF(barRect.X, barRect.Y, Math.Min(barRect.Width, fillW), barRect.Height);
                using (var fillPath = RoundRect(fillRect, barRect.Height / 2f))
                using (var b = new SolidBrush(Theme.Accent))
                    g.FillPath(b, fillPath);
            }
            using (var b = new SolidBrush(C_Muted))
            using (var fmt = EllipsisFormat())
                g.DrawString(Fmt(np.Position), VinylSmallFont(s), b, timePosRect, fmt);
            using (var b = new SolidBrush(C_Muted))
            using (var fmt = EllipsisFormat(StringAlignment.Far))
                g.DrawString(Fmt(np.Duration), VinylSmallFont(s), b, timeDurRect, fmt);
        }

        if (!string.IsNullOrWhiteSpace(np.NextTitle))
        {
            var suffix = np.QueueCount > 1 ? "（队列 " + np.QueueCount + "）" : "";
            using (var b = new SolidBrush(C_Muted))
            using (var fmt = EllipsisFormat())
                g.DrawString("下一首：" + np.NextTitle + suffix, VinylSmallFont(s), b, nextRect, fmt);
        }
    }

    public static void DrawRing(Graphics g, float s, NowPlaying np, RingLayout layout, bool green, bool editing, float anim, bool reverse)
    {
        if (layout == null) return;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        if (green)
        {
            using (var bg = new SolidBrush(Color.FromArgb(255, 0, 255, 0)))
                g.FillRectangle(bg, 0, 0, layout.Width, layout.Height);
        }

        var raw = MF.Clamp(anim, 0f, 1f);
        // 二次缓出：起步比线性柔和，又不会像三次缓出那样第一帧走太多
        var t = 1f - (1f - raw) * (1f - raw);
        var fade = 0.55f + 0.45f * t;
        var direction = reverse ? -1f : 1f;
        var offset = direction * layout.RollSign * (1f - t) * layout.Theta;

        // 正向切歌时旧的「上一首」在原槽位淡出；回退时新的上一首从外侧滚入，
        // 不再额外画淡出卡，避免方向冲突。绿幕模式无法自然淡出，也跳过。
        if (layout.HasOutPrev && !green && !reverse && raw < 1f)
        {
            var outAlpha = (int)(205f * (1f - raw));
            if (outAlpha > 14)
            {
                DrawRingCard(g, s, layout, layout.OutPrevTitle, layout.OutPrevArtist,
                    "更早播放", layout.PrevAngle, false, false, false,
                    TimeSpan.Zero, TimeSpan.Zero, false, outAlpha, green,
                    layout.Side == 3 || layout.Side <= 1);
            }
        }

        if (layout.HasPrev)
        {
            var prevAlpha = reverse ? (int)(205f * t) : (int)(205f * fade);
            DrawRingCard(g, s, layout, layout.PrevTitle, layout.PrevArtist,
                "上一首", layout.PrevAngle - offset, false, false, false,
                TimeSpan.Zero, TimeSpan.Zero, false,
                prevAlpha, green, layout.Side == 3 || layout.Side <= 1);
        }

        if (layout.HasNext)
        {
            var tag = layout.QueueCount > 1 ? "下一首 · " + layout.QueueCount : "下一首";
            DrawRingCard(g, s, layout, layout.NextTitle, layout.NextArtist,
                tag, layout.NextAngle - offset, false, false, false,
                TimeSpan.Zero, TimeSpan.Zero, false,
                (int)(205f * fade), green, layout.Side == 3);
        }

        var ringTag = editing ? "编辑中" : (np.Playing ? "正在播放" : "已暂停");
        if (!string.IsNullOrWhiteSpace(np.Requester)) ringTag += " · 点歌人 " + np.Requester;

        DrawRingCard(g, s, layout, np.Title, np.Artist,
            ringTag,
            layout.CurrentAngle - offset, true, np.Playing, editing,
            np.Position, np.Duration, layout.HasTimeline,
            (int)(255f * fade), green, false);
    }

    private static RectangleF RingCardRect(RingLayout layout, float angle, bool current)
    {
        var width = current ? layout.CurrentWidth : layout.SideWidth;
        var height = current ? layout.CurrentHeight : layout.SideHeight;
        var radians = angle * (float)Math.PI / 180f;
        var centerX = layout.CenterX + layout.Radius * (float)Math.Cos(radians);
        var centerY = layout.CenterY + layout.Radius * (float)Math.Sin(radians);
        return new RectangleF(centerX - width / 2f, centerY - height / 2f, width, height);
    }

    private static void DrawRingCard(Graphics g, float s, RingLayout layout, string title, string artist,
        string tag, float angle, bool current, bool playing, bool editing,
        TimeSpan position, TimeSpan duration, bool hasTimeline,
        int alpha, bool green, bool rightAlign)
    {
        var rect = RingCardRect(layout, angle, current);

        var radius = (current ? 18f : 15f) * s;
        var glass = green ? 1f : MF.Clamp(0.25f + Theme.CardOpacity * 0.55f, 0.28f, 0.82f);

        using (var path = RoundRect(rect, radius))
        {
            if (!green)
            {
                using (var shadowPath = RoundRect(rect.X, rect.Y + 4f * s, rect.Width, rect.Height, radius))
                using (var shadow = new SolidBrush(Color.FromArgb(Math.Min(255, (int)(alpha * 0.25f)), 0, 0, 0)))
                    g.FillPath(shadow, shadowPath);
            }

            var top = green
                ? Color.FromArgb(255, 30, 34, 42)
                : Color.FromArgb(Math.Min(255, (int)(alpha * glass)), 54, 60, 72);
            var bottom = green
                ? Color.FromArgb(255, 16, 19, 25)
                : Color.FromArgb(Math.Min(255, (int)(alpha * glass * 0.72f)), 14, 17, 23);

            using (var fill = new LinearGradientBrush(rect, top, bottom, 90f))
                g.FillPath(fill, path);

            // 顶部高光 + 文字色染出的彩色光晕，模拟毛玻璃后的彩色灯效
            using (var highlight = new LinearGradientBrush(rect,
                       Color.FromArgb(Math.Min(255, (int)(alpha * 0.10f)), 255, 255, 255),
                       Color.FromArgb(0, 255, 255, 255), 90f))
                g.FillPath(highlight, path);

            using (var tint = new LinearGradientBrush(rect,
                       Color.FromArgb(Math.Min(255, (int)(alpha * 0.10f)), C_Title),
                       Color.FromArgb(0, C_Title), LinearGradientMode.ForwardDiagonal))
                g.FillPath(tint, path);

            g.FillPath(GrainBrush(), path);

            var borderColor = current && editing
                ? C_Accent
                : Color.FromArgb(Math.Min(255, (int)(alpha * 0.34f)), 255, 255, 255);
            using (var pen = new Pen(borderColor, (current && editing ? 1.6f : 1f) * s))
                g.DrawPath(pen, path);

            var pad = (current ? 12f : 10f) * s;
            var innerX = rect.X + pad;
            var innerW = rect.Width - pad * 2f;
            var headerY = rect.Y + pad;
            var headerH = 14f * s;

            var dotR = (current ? 3.5f : 3f) * s;
            if (current)
            {
                var dotColor = playing ? C_Accent : Color.FromArgb(255, 124, 134, 148);
                var dotY = headerY + headerH / 2f - dotR;
                if (playing && !green)
                {
                    var haloR = dotR + 2.5f * s;
                    using (var halo = new SolidBrush(Color.FromArgb(54, dotColor)))
                        g.FillEllipse(halo, innerX - 2.5f * s, headerY + headerH / 2f - haloR, haloR * 2f, haloR * 2f);
                }
                using (var dot = new SolidBrush(dotColor))
                    g.FillEllipse(dot, innerX, dotY, dotR * 2f, dotR * 2f);
            }

            var tagX = current ? innerX + dotR * 2f + 7f * s : innerX;
            var tagColor = current
                ? (editing ? C_Accent : (playing ? C_Accent : Color.FromArgb(255, 124, 134, 148)))
                : Color.FromArgb(Math.Min(255, (int)(alpha * 0.85f)), C_Muted.R, C_Muted.G, C_Muted.B);
            using (var tagBrush = new SolidBrush(tagColor))
            using (var tagFormat = EllipsisFormat(rightAlign ? StringAlignment.Far : StringAlignment.Near))
                g.DrawString(tag, RingTagFont(s), tagBrush,
                    new RectangleF(tagX, headerY - 1f * s, innerW - (tagX - innerX), headerH), tagFormat);

            if (current && hasTimeline && duration > TimeSpan.Zero)
            {
                using (var timeBrush = new SolidBrush(Color.FromArgb(Math.Min(255, (int)(alpha * 0.62f)), C_Muted.R, C_Muted.G, C_Muted.B)))
                using (var timeFormat = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                    g.DrawString(Fmt(position) + " / " + Fmt(duration), RingTimeFont(s), timeBrush,
                        new RectangleF(innerX, headerY - 1f * s, innerW, headerH), timeFormat);
            }

            var titleFont = current ? RingTitleFont(s) : RingSideTitleFont(s);
            var titleY = headerY + headerH + (current ? 6f : 5f) * s;
            var titleH = Math.Min(MeasureWrapped(g, title, titleFont, innerW), titleFont.Height * 2f);
            if (titleH < titleFont.Height) titleH = titleFont.Height;
            var titleRect = new RectangleF(innerX, titleY, innerW, titleH);

            DrawGlowText(g, title, titleFont, titleRect, C_Title, alpha,
                current ? 0f : 0.9f * s, rightAlign ? StringAlignment.Far : StringAlignment.Near);

            if (!string.IsNullOrWhiteSpace(artist))
            {
                var artistFont = current ? RingArtistFont(s) : RingSideArtistFont(s);
                var artistY = titleY + titleH + (current ? 4f : 3f) * s;
                var artistH = Math.Min(MeasureWrapped(g, artist, artistFont, innerW), artistFont.Height * 2f);
                if (artistH < artistFont.Height) artistH = artistFont.Height;
                DrawGlowText(g, artist, artistFont, new RectangleF(innerX, artistY, innerW, artistH),
                    C_Artist, Math.Min(255, (int)(alpha * 0.86f)), current ? 0f : 0.6f * s,
                    rightAlign ? StringAlignment.Far : StringAlignment.Near);
            }

            if (current && hasTimeline && duration > TimeSpan.Zero)
            {
                var barY = rect.Bottom - 8f * s;
                var bar = new RectangleF(innerX, barY, innerW, 2f * s);
                using (var track = new SolidBrush(Color.FromArgb(Math.Min(255, (int)(alpha * 0.16f)), 255, 255, 255)))
                    g.FillRectangle(track, bar);
                var progress = MF.Clamp((float)(position.TotalSeconds / duration.TotalSeconds), 0f, 1f);
                if (progress > 0f)
                {
                    using (var fill = new SolidBrush(playing ? C_Accent : Color.FromArgb(255, 108, 118, 132)))
                        g.FillRectangle(fill, bar.X, bar.Y, bar.Width * progress, bar.Height);
                }
            }
        }
    }

    private static void DrawGlowText(Graphics g, string text, Font font, RectangleF rect, Color color, int alpha,
        float glowRadius, StringAlignment alignment)
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        using (var format = new StringFormat { Trimming = StringTrimming.None, Alignment = alignment })
        using (var main = new SolidBrush(Color.FromArgb(Math.Min(255, Math.Max(0, alpha)), color)))
        {
            // 当前播放不发光；上一首/下一首保留一层很轻的同色柔光
            if (glowRadius > 0f && alpha >= 40)
            {
                var glowAlpha = Math.Min(255, Math.Max(0, (int)(alpha * 0.16f)));
                using (var glow = new SolidBrush(Color.FromArgb(glowAlpha, color)))
                {
                    var r = glowRadius;
                    g.DrawString(text, font, glow, new RectangleF(rect.X - r, rect.Y, rect.Width, rect.Height), format);
                    g.DrawString(text, font, glow, new RectangleF(rect.X + r, rect.Y, rect.Width, rect.Height), format);
                    g.DrawString(text, font, glow, new RectangleF(rect.X, rect.Y - r, rect.Width, rect.Height), format);
                    g.DrawString(text, font, glow, new RectangleF(rect.X, rect.Y + r, rect.Width, rect.Height), format);
                }
            }

            g.DrawString(text, font, main, rect, format);
        }
    }

    private static TextureBrush _grainBrush;

    private static TextureBrush GrainBrush()
    {
        if (_grainBrush != null) return _grainBrush;

        var bitmap = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            var random = new Random(20261126);
            for (var y = 0; y < 64; y++)
            {
                for (var x = 0; x < 64; x++)
                {
                    if (random.NextDouble() < 0.16)
                    {
                        bitmap.SetPixel(x, y, Color.FromArgb(10 + random.Next(8), 255, 255, 255));
                    }
                }
            }
        }

        _grainBrush = new TextureBrush(bitmap) { WrapMode = WrapMode.Tile };
        return _grainBrush;
    }

    public static void Draw(Graphics g, float s, NowPlaying np, HudLayout l, bool green, bool compact, bool editing, float anim)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        if (green)
        {
            using (var bg = new SolidBrush(Color.FromArgb(255, 0, 255, 0)))
                g.FillRectangle(bg, 0, 0, l.Width, l.Height);
        }

        var opacity = MF.Clamp(Theme.CardOpacity, 0.05f, 1f);
        var border = green ? C_BorderOpaque : Color.FromArgb(Math.Max(8, (int)(C_Border.A * opacity)), C_Border.R, C_Border.G, C_Border.B);
        if (editing) border = C_Accent;

        // 灰卡：从下往上画，整体做「往下顺移 + 逐渐变小」的堆叠动画
        for (var i = l.PrevCards.Count - 1; i >= 0; i--)
        {
            var isGhost = i >= VisiblePrevCards;
            if (isGhost && anim >= 1f) continue;
            DrawPrevCard(g, s, np, l, i, isGhost, border, green, anim);
        }

        var cardBg = green
            ? C_CardOpaque
            : HudTheme.WithAlpha(Theme.Card, (int)(255f * MF.Clamp(Theme.CardOpacity, 0.05f, 1f)));
        DrawCard(g, s, l.Card, cardBg, border, true, l.LeftAligned, green);

        var header = l.Header;
        var accent = np.Playing ? C_Accent : Color.FromArgb(255, 124, 134, 148);
        var dotR = 3.5f * s;
        if (np.Playing && !green)
        {
            var haloR = dotR + 2.8f * s;
            using (var halo = new SolidBrush(Color.FromArgb(54, accent)))
                g.FillEllipse(halo, header.X - 2.8f * s, header.Y + header.Height / 2f - haloR, haloR * 2f, haloR * 2f);
        }
        using (var dot = new SolidBrush(accent))
            g.FillEllipse(dot, header.X, header.Y + header.Height / 2f - dotR, dotR * 2, dotR * 2);

        var tagX = header.X + dotR * 2 + 8f * s;
        using (var tag = new SolidBrush(accent))
        using (var sf = EllipsisFormat())
        {
            var state = editing ? "编辑中" : (np.Playing ? "正在播放" : "已暂停");
            g.DrawString(state, TagFont(s), tag, new RectangleF(tagX, header.Y - 1f * s, 160f * s, header.Height), sf);
        }

        if (np.HasTimeline && np.Duration > TimeSpan.Zero)
        {
            var timeText = Fmt(np.Position) + " / " + Fmt(np.Duration);
            using (var tm = new SolidBrush(C_Muted))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                g.DrawString(timeText, MonoFont(s), tm, header, sf);
        }

        using (var b = new SolidBrush(C_Title))
        using (var sf = WrapFormat())
            g.DrawString(np.Title, TitleFont(s, compact), b, l.Title, sf);

        if (!string.IsNullOrWhiteSpace(np.Artist))
        {
            using (var b = new SolidBrush(C_Artist))
            using (var sf = WrapFormat())
                g.DrawString(np.Artist, ArtistFont(s, compact), b, l.Artist, sf);
        }

        if (!string.IsNullOrWhiteSpace(np.Requester) && l.Requester.Height > 0)
        {
            using (var b = new SolidBrush(C_Requester))
            using (var sf = EllipsisFormat())
                g.DrawString("点歌人：" + np.Requester, RequesterFont(s, compact), b, l.Requester, sf);
        }

        var lineY = l.DividerY + 0.5f;
        var dividerAlpha = green ? 46 : Math.Max(6, (int)(20 * opacity));
        using (var pen = new Pen(Color.FromArgb(dividerAlpha, 255, 255, 255), MF.Max(1f, s)))
            g.DrawLine(pen, l.Card.X + PadX * s, lineY, l.Card.Right - PadX * s, lineY);

        var hasPrev = np.PrevCount > 0 && np.PrevTitles != null && np.PrevTitles.Length > 0 && !string.IsNullOrEmpty(np.PrevTitles[0]);
        var prevTitle = hasPrev ? np.PrevTitles[0] : "暂无历史";
        var prevArtist = hasPrev && np.PrevArtists != null && np.PrevArtists.Length > 0 ? np.PrevArtists[0] : null;
        DrawNavRow(g, s, l.NavPrev, "上一首", "↑", prevTitle, prevArtist);

        if (np.QueueCount > 0 && !string.IsNullOrWhiteSpace(np.NextTitle))
        {
            var suffix = np.QueueCount > 1 ? "（队列 " + np.QueueCount + "）" : "";
            DrawNavRow(g, s, l.NavNext, "下一首", "↓",
                np.NextTitle + suffix,
                string.IsNullOrWhiteSpace(np.NextArtist) ? null : np.NextArtist);
        }

        if (np.HasTimeline && np.Duration > TimeSpan.Zero)
        {
            var trackAlpha = green ? 40 : Math.Max(6, (int)(22 * opacity));
            using (var track = new SolidBrush(Color.FromArgb(trackAlpha, 255, 255, 255)))
                g.FillRectangle(track, l.Progress);
            var p = MF.Clamp((float)(np.Position.TotalSeconds / np.Duration.TotalSeconds), 0f, 1f);
            using (var path = RoundRect(l.Card, Radius * s))
            {
                using (var old = g.Clip)
                {
                    g.SetClip(path);
                    var from = np.Playing ? C_Accent : Color.FromArgb(255, 108, 118, 132);
                    var to = np.Playing ? Color.FromArgb(255, 255, 122, 69) : Color.FromArgb(255, 92, 101, 114);
                    using (var fill = new LinearGradientBrush(
                        new PointF(l.Progress.X, 0), new PointF(l.Card.Right, 0), from, to))
                    {
                        g.FillRectangle(fill, l.Progress.X, l.Progress.Y, l.Progress.Width * p, l.Progress.Height);
                    }
                    g.Clip = old;
                }
            }
        }
    }

    /// <summary>
    /// 画一层灰卡。动画期间：新卡从上方滑入（贴左侧时从内侧向左滑入），
    /// 旧卡顺移到下一槽位并缩小变淡，被挤出的一张（ghost）继续下移并淡出。
    /// </summary>
    private static void DrawPrevCard(Graphics g, float s, NowPlaying np, HudLayout layout, int index,
        bool ghost, Color border, bool green, float anim)
    {
        var card = layout.PrevCards[index];

        // 起点：上一层的位置（第 0 层从上方 16px 处进入）
        RectangleF fromRect;
        float fromScale, fromAlpha;
        if (index == 0)
        {
            fromRect = new RectangleF(card.Card.X, card.Card.Y - 16f * s, card.Card.Width, card.Card.Height);

            // 贴左侧时从右侧向内展开/左移：右缘保持不动，左缘向左展开，不会超出窗口
            if (layout.LeftAligned)
            {
                var dx = 24f * s;
                fromRect.X = card.Card.X + dx;
                fromRect.Width = Math.Max(1f, card.Card.Width - dx);
            }

            fromScale = card.Scale;
            fromAlpha = 0f;
        }
        else
        {
            var upper = layout.PrevCards[index - 1];
            fromRect = upper.Card;
            fromScale = upper.Scale;
            fromAlpha = upper.Alpha;
        }

        var t = MF.Clamp(anim, 0f, 1f);
        var toAlpha = ghost ? 0f : card.Alpha;
        var toScale = card.Scale;

        var toX = card.Card.X;
        var toY = card.Card.Y;
        var toW = card.Card.Width;
        var toH = card.Card.Height;

        if (ghost)
        {
            // 残影层在画布之外，滑出去会被硬裁；改成在原位稍微下移并淡出
            var upper = layout.PrevCards[Math.Max(0, index - 1)];
            toX = upper.Card.X;
            toY = upper.Card.Y + 14f * s;
            toW = upper.Card.Width;
            toH = upper.Card.Height;
            if (toY + toH > layout.Height - 2f * s)
            {
                toY = Math.Max(0f, layout.Height - toH - 2f * s);
            }
        }

        var rect = new RectangleF(
            MF.Lerp(fromRect.X, toX, t),
            MF.Lerp(fromRect.Y, toY, t),
            MF.Lerp(fromRect.Width, toW, t),
            MF.Lerp(fromRect.Height, toH, t));
        var scale = MF.Lerp(fromScale, toScale, t);
        var alpha = (int)MF.Clamp(MF.Lerp(fromAlpha, toAlpha, t), 0f, 255f);

        var fill = green ? C_CardOpaque : HudTheme.WithAlpha(Theme.Card, (int)(alpha * MF.Clamp(Theme.CardOpacity, 0.05f, 1f)));
        var borderColor = Color.FromArgb((int)(border.A * alpha / 255f), border.R, border.G, border.B);
        DrawCard(g, s, rect, fill, borderColor, false, false);

        var title = np.PrevTitles != null && index < np.PrevTitles.Length ? np.PrevTitles[index] : "";
        var artist = np.PrevArtists != null && index < np.PrevArtists.Length ? np.PrevArtists[index] : "";

        var innerX = rect.X + (PadX * s + AccentW * s) * scale;
        var innerW = rect.Width - (PadX * 2 + AccentW) * s * scale;
        var py = rect.Y + PadY * s * scale;

        var status = new RectangleF(innerX, py, innerW, 13f * s * scale);
        using (var b = new SolidBrush(Color.FromArgb((int)(alpha * 0.88f), C_Muted.R, C_Muted.G, C_Muted.B)))
        using (var sf = EllipsisFormat())
            g.DrawString(index == 0 ? "播放完毕" : "更早播放", StreakFont(s), b, status, sf);

        if (index == 0 && np.PlayedCount > 1)
        {
            using (var b = new SolidBrush(Color.FromArgb(alpha, C_Streak.R, C_Streak.G, C_Streak.B)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                g.DrawString("已播 " + np.PlayedCount + " 首", StreakFont(s), b, status, sf);
        }

        py += 13f * s * scale + 6f * s * scale;
        var titleRect = new RectangleF(innerX, py, innerW, rect.Height);
        var titleAlpha = ghost ? (int)(alpha * 0.82f) : Math.Max((int)(alpha * 0.86f), 168);
        using (var b = new SolidBrush(Color.FromArgb(titleAlpha, C_DimTitle.R, C_DimTitle.G, C_DimTitle.B)))
        using (var sf = WrapFormat())
            g.DrawString(title, PrevTitleFont(s, scale), b, titleRect, sf);

        if (!string.IsNullOrWhiteSpace(artist))
        {
            var titleH = MF.Max(PrevTitleFont(s, scale).Height, MeasureWrapped(g, title, PrevTitleFont(s, scale), innerW));
            var artistRect = new RectangleF(innerX, py + titleH + 3f * s * scale, innerW, rect.Height);
            var artistAlpha = ghost ? (int)(alpha * 0.75f) : Math.Max((int)(alpha * 0.80f), 150);
            using (var b = new SolidBrush(Color.FromArgb(artistAlpha, C_DimArtist.R, C_DimArtist.G, C_DimArtist.B)))
            using (var sf = WrapFormat())
                g.DrawString(artist, PrevArtistFont(s, scale), b, artistRect, sf);
        }
    }

    private static void DrawNavRow(Graphics g, float s, RectangleF rect, string key, string arrow, string prevTitle, string prevArtist)
    {
        using (var keyBrush = new SolidBrush(C_Muted))
        using (var arrowBrush = new SolidBrush(Color.FromArgb(255, 143, 164, 189)))
        using (var valBrush = new SolidBrush(C_NavInk))
        using (var keyFmt = new StringFormat { LineAlignment = StringAlignment.Center })
        using (var valFmt = EllipsisFormat())
        {
            var keyW = 40f * s;
            g.DrawString(key, NavKeyFont(s), keyBrush, new RectangleF(rect.X, rect.Y, keyW, rect.Height), keyFmt);

            var arrowX = rect.X + keyW;
            g.DrawString(arrow, NavKeyFont(s), arrowBrush, new RectangleF(arrowX, rect.Y, 14f * s, rect.Height), keyFmt);

            var valX = arrowX + 14f * s;
            var text = string.IsNullOrEmpty(prevArtist) ? prevTitle : prevTitle + " — " + prevArtist;
            g.DrawString(text, NavFont(s), valBrush, new RectangleF(valX, rect.Y, rect.Right - valX, rect.Height), valFmt);
        }
    }

    private static void DrawCard(Graphics g, float s, RectangleF r, Color fill, Color border, bool accent, bool accentRight, bool green = false)
    {
        using (var path = RoundRect(r, Radius * s))
        {
            using (var b = new SolidBrush(fill)) g.FillPath(b, path);

            // 顶部细高光只在非绿幕主卡上画（绿幕干净、灰卡不加亮线保持主次层次）；using 立即释放 Region 避免原生内存滞留
            if (!green && accent)
            {
                using (var sheenClip = g.Clip)
                {
                    g.SetClip(path);
                    using (var sheen = new Pen(Color.FromArgb(Math.Max(6, (int)(22 * fill.A / 255f)), 255, 255, 255), MF.Max(1f, s)))
                        g.DrawLine(sheen, r.X + 8f * s, r.Y + 0.5f * s, r.Right - 8f * s, r.Y + 0.5f * s);
                    g.Clip = sheenClip;
                }
            }

            using (var p = new Pen(border, MF.Max(1f, s))) g.DrawPath(p, path);

            if (!accent) return;

            using (var old = g.Clip)
            {
                g.SetClip(path);
                var barRect = accentRight
                    ? new RectangleF(r.Right - AccentW * s, r.Y, AccentW * s, r.Height)
                    : new RectangleF(r.X, r.Y, AccentW * s, r.Height);
                var endColor = Color.FromArgb(C_Accent.A,
                    Math.Min(255, C_Accent.R + 24),
                    Math.Min(255, C_Accent.G + 36),
                    Math.Min(255, C_Accent.B + 18));
                using (var b = new LinearGradientBrush(barRect, C_Accent, endColor, LinearGradientMode.Vertical))
                {
                    g.FillRectangle(b, barRect);
                }
                g.Clip = old;
            }
        }
    }

    private static RectangleF Shift(RectangleF r, float pad)
    {
        return new RectangleF(r.X + pad, r.Y + pad, r.Width, r.Height);
    }

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        var d = radius * 2f;
        if (d > r.Width) d = r.Width;
        if (d > r.Height) d = r.Height;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static GraphicsPath RoundRect(float x, float y, float width, float height, float radius)
    {
        return RoundRect(new RectangleF(x, y, width, height), radius);
    }

    private static string Fmt(TimeSpan t)
    {
        return ((int)t.TotalMinutes).ToString("00") + ":" + t.Seconds.ToString("00");
    }
}
