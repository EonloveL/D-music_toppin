using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace MusicToppin;

/// <summary>
/// 扩展桌面浮窗 GDI+ 渲染器（样式 5–12，与 OBS 浏览器源保持视觉同构）。
/// </summary>
internal static class HudStylesRenderer
{
    private static readonly Dictionary<(string, float, FontStyle), Font> FontCache = new Dictionary<(string, float, FontStyle), Font>();
    private static readonly object FontLock = new object();
    private static readonly object GlassCacheLock = new object();
    private static WeakReference<Bitmap> _glassCacheSrc;
    private static Bitmap _glassCacheBlur;

    private static Font F(string family, float px, FontStyle style)
    {
        var key = (family, (float)Math.Round(px * 2f) / 2f, style);
        lock (FontLock)
        {
            Font f;
            if (!FontCache.TryGetValue(key, out f))
            {
                f = new Font(family, key.Item2, style, GraphicsUnit.Pixel);
                FontCache[key] = f;
            }
            return f;
        }
    }

    /// <summary>释放静态缓存的 GDI+ 字体句柄（退出或 HUD 销毁时调用，幂等）。必须与 DrawExtended 在同一线程（UI 线程）调用，禁止后台线程并发释放字体。</summary>
    public static void ReleaseResources()
    {
        lock (FontLock)
        {
            foreach (var kv in FontCache)
            {
                try { kv.Value?.Dispose(); } catch { }
            }
            FontCache.Clear();
        }
        lock (GlassCacheLock)
        {
            try { _glassCacheBlur?.Dispose(); } catch { }
            _glassCacheBlur = null;
            _glassCacheSrc = null;
        }
    }

    private static bool IsUsableCoverBitmap(Bitmap cover)
    {
        if (cover == null) return false;
        try { return cover.Width > 0 && cover.Height > 0; }
        catch { return false; }
    }

    // 缓存假定 cover 实例像素不可变（生产 SetVinylCover 每次换封面赋新 Bitmap 实例并 Dispose 旧实例）；原地改像素须传入新实例或调用 ReleaseResources。
    private static bool DrawBlurredGlassCover(Graphics g, Bitmap cover, RectangleF r, float s)
    {
        if (!IsUsableCoverBitmap(cover)) return false;

        var inflateX = r.Width * 0.16f;
        var inflateY = r.Height * 0.20f;
        var baseW = Math.Max(8f, r.Width + inflateX * 2f);
        var baseH = Math.Max(8f, r.Height + inflateY * 2f);
        var baseRect = new RectangleF(r.X - inflateX, r.Y - inflateY, baseW, baseH);

        // 缓存位图宽高比与目标 baseRect 一致，避免把正方形封面横向拉伸成椭圆；宽高比对应缓存约 48x22，纹素近正方形
        const int bw = 48;
        var bh = Math.Max(8, (int)Math.Round(bw * (double)baseH / baseW, MidpointRounding.AwayFromZero));

        lock (GlassCacheLock)
        {
            Bitmap prevSrc = null;
            bool cacheOk = _glassCacheSrc != null && _glassCacheSrc.TryGetTarget(out prevSrc)
                && ReferenceEquals(prevSrc, cover) && _glassCacheBlur != null
                && _glassCacheBlur.Width == bw && _glassCacheBlur.Height == bh;

            if (!cacheOk)
            {
                Bitmap blur = null;
                try
                {
                    blur = new Bitmap(bw, bh, PixelFormat.Format32bppArgb);
                    using (var bg = Graphics.FromImage(blur))
                    {
                        bg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        bg.SmoothingMode = SmoothingMode.AntiAlias;
                        bg.PixelOffsetMode = PixelOffsetMode.HighQuality;

                        // object-fit: cover 等比居中裁切源矩形，绝不拉伸形变
                        double srcAspect = cover.Width / (double)cover.Height;
                        double dstAspect = bw / (double)bh;
                        float sx, sy, sw, sh;
                        if (srcAspect > dstAspect)
                        {
                            sh = cover.Height;
                            sw = (float)(cover.Height * dstAspect);
                            sx = (float)((cover.Width - sw) / 2.0);
                            sy = 0f;
                        }
                        else
                        {
                            sw = cover.Width;
                            sh = (float)(cover.Width / dstAspect);
                            sx = 0f;
                            sy = (float)((cover.Height - sh) / 2.0);
                        }
                        bg.DrawImage(cover, new Rectangle(0, 0, bw, bh), sx, sy, sw, sh, GraphicsUnit.Pixel);

                        // 二次偏移焦散层预合成进缓存（仅建缓存时执行一次），每帧只需一次 DrawImage
                        using (var srcCopy = (Bitmap)blur.Clone())
                        {
                            var cm = new ColorMatrix { Matrix33 = 0.30f };
                            using (var ia = new ImageAttributes())
                            {
                                ia.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                                bg.DrawImage(srcCopy,
                                    new[]
                                    {
                                        new PointF(bw * 0.06f, -bh * 0.05f),
                                        new PointF(bw + bw * 0.06f, -bh * 0.05f),
                                        new PointF(bw * 0.06f, bh - bh * 0.05f)
                                    },
                                    new RectangleF(0, 0, bw, bh),
                                    GraphicsUnit.Pixel,
                                    ia);
                            }
                        }
                    }

                    try { _glassCacheBlur?.Dispose(); } catch { }
                    _glassCacheBlur = blur;
                    blur = null;
                    _glassCacheSrc = new WeakReference<Bitmap>(cover);
                }
                catch
                {
                    try { blur?.Dispose(); } catch { }
                    return false;
                }
            }

            if (_glassCacheBlur == null) return false;

            var prevInterp = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            try
            {
                g.DrawImage(_glassCacheBlur, baseRect);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                g.InterpolationMode = prevInterp;
            }
        }
    }
    public static Size MeasureExtended(int style, float s, bool green)
    {
        var pad = green ? 10f * s : 6f * s;
        float w, h;
        switch (style)
        {
            case 5: w = 396f; h = 176f; break; // 液态玻璃封面卡
            case 6: w = 344f; h = 68f; break;  // 灵动岛音浪胶囊
            case 7: w = 404f; h = 126f; break; // 极简电影字幕
            case 8: w = 400f; h = 136f; break; // 日系杂志侧标
            case 9: w = 400f; h = 132f; break; // 逐字流光歌词
            case 10: w = 352f; h = 138f; break; // 无框 LED 点阵灯牌
            case 11: w = 336f; h = 164f; break; // 经典 GameBoy LCD
            case 12: w = 356f; h = 148f; break; // Hi-Fi 荧光管功放屏
            default: w = 380f; h = 120f; break;
        }
        return new Size(Math.Max(1, (int)Math.Ceiling(w * s + pad * 2f)), Math.Max(1, (int)Math.Ceiling(h * s + pad * 2f)));
    }

    public static void DrawExtended(Graphics g, int style, float s, NowPlaying np, Bitmap cover, int width, int height, bool green)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        if (green) g.Clear(Color.FromArgb(0, 255, 0));

        var pad = green ? 10f * s : 6f * s;
        var rect = new RectangleF(pad, pad, Math.Max(1, width - pad * 2f), Math.Max(1, height - pad * 2f));

        switch (style)
        {
            case 5: DrawLiquidGlass(g, s, np, cover, rect, green); break;
            case 6: DrawDynamicIsland(g, s, np, cover, rect, green); break;
            case 7: DrawCinematicLyric(g, s, np, rect, green); break;
            case 8: DrawEditorialIndex(g, s, np, rect); break;
            case 9: DrawKaraokeGlow(g, s, np, cover, rect); break;
            case 10: DrawLedDotMatrix(g, s, np, rect, green); break;
            case 11: DrawGameBoyLcd(g, s, np, rect); break;
            case 12: DrawHifiVfd(g, s, np, rect); break;
        }
    }

    // ---- 5: 液态玻璃封面卡 ----
    private static void DrawLiquidGlass(Graphics g, float s, NowPlaying np, Bitmap cover, RectangleF r, bool green)
    {
        cover = IsUsableCoverBitmap(cover) ? cover : null;
        var rad = 24f * s;
        using (var path = RoundRect(r, rad))
        {
            using (var bg = new LinearGradientBrush(r, BgColor(Color.FromArgb(228, 18, 26, 46), green), BgColor(Color.FromArgb(216, 22, 24, 44), green), 145f))
                g.FillPath(bg, path);

            using (var oldClip = g.Clip)
            {
                try
                {
                    g.SetClip(path, CombineMode.Intersect);

                    var hasCovBg = !green && DrawBlurredGlassCover(g, cover, r, s);
                    if (hasCovBg)
                    {
                        // 先画柔和弧面反光，再盖较深的压暗 scrim，保证亮色封面下文字区背景亮度稳定偏低
                        DrawLiquidGlassArcSheen(g, r, 46);
                        using (var scrim = new LinearGradientBrush(r, Color.FromArgb(176, 10, 15, 28), Color.FromArgb(204, 8, 12, 24), 90f))
                            g.FillRectangle(scrim, r);
                    }
                    else
                    {
                        FillGlow(g, r.X + r.Width * 0.22f, r.Y + r.Height * 0.25f, r.Width * 0.55f, Color.FromArgb(115, 96, 165, 250));
                        FillGlow(g, r.X + r.Width * 0.80f, r.Y + r.Height * 0.72f, r.Width * 0.52f, Color.FromArgb(95, 244, 114, 182));
                        FillGlow(g, r.X + r.Width * 0.52f, r.Y + r.Height * 0.96f, r.Width * 0.44f, Color.FromArgb(72, 56, 189, 248));
                        DrawLiquidGlassArcSheen(g, r, 64);
                    }

                    // 顶部内缘镜面高光细线（贴近上边缘 1px，不压文字带）
                    using (var specPen = new Pen(Color.FromArgb(168, 255, 255, 255), Math.Max(1f, 1.1f * s)))
                        g.DrawLine(specPen, r.X + rad * 0.75f, r.Y + 1.2f * s, r.Right - rad * 0.75f, r.Y + 1.2f * s);
                }
                finally
                {
                    g.Clip = oldClip;
                }
            }

            // 色散棱镜渐变外框
            using (var rimBrush = new LinearGradientBrush(r, Color.White, Color.FromArgb(140, 244, 114, 182), 140f))
            {
                rimBrush.InterpolationColors = new ColorBlend
                {
                    Positions = new[] { 0f, 0.34f, 0.68f, 1f },
                    Colors = new[]
                    {
                        Color.FromArgb(205, 255, 255, 255),
                        Color.FromArgb(46, 255, 255, 255),
                        Color.FromArgb(128, 125, 211, 252),
                        Color.FromArgb(142, 244, 114, 182)
                    }
                };
                using (var border = new Pen(rimBrush, Math.Max(1.2f, 1.4f * s)))
                    g.DrawPath(border, path);
            }
        }

        var covSize = 62f * s;
        var covRect = new RectangleF(r.X + 16f * s, r.Y + 16f * s, covSize, covSize);
        DrawCoverRounded(g, cover, covRect, 14f * s, Color.FromArgb(255, 56, 189, 248), Color.FromArgb(255, 236, 72, 153));
        using (var covRing = RoundRect(covRect, 14f * s))
        using (var ringPen = new Pen(Color.FromArgb(120, 255, 255, 255), Math.Max(1f, 1f * s)))
            g.DrawPath(ringPen, covRing);

        var tx = covRect.Right + 13f * s;
        var tw = r.Right - 16f * s - tx;
        var meta = string.IsNullOrWhiteSpace(np.Requester) ? (np.Playing ? "正在播放" : "已暂停") : ("点歌 · " + np.Requester);
        DrawEllipsisText(g, meta, F("Microsoft YaHei UI", 11f * s, FontStyle.Regular), Color.FromArgb(240, 224, 242, 254),
            new RectangleF(tx, r.Y + 18f * s, tw, 16f * s), shadow: true);
        DrawEllipsisText(g, SafeTitle(np), F("Microsoft YaHei UI", 17.5f * s, FontStyle.Bold), Color.White,
            new RectangleF(tx, r.Y + 36f * s, tw, 24f * s), shadow: true);
        DrawEllipsisText(g, SafeArtist(np), F("Microsoft YaHei UI", 12.5f * s, FontStyle.Regular), Color.FromArgb(238, 241, 245, 249),
            new RectangleF(tx, r.Y + 60f * s, tw, 19f * s), shadow: true);

        var curLyr = string.IsNullOrWhiteSpace(np.LyricLine) ? (np.Playing ? "♪ 正在播放…" : "已暂停") : np.LyricLine;
        var nxtLyr = np.NextLyricLine ?? "";
        DrawEllipsisText(g, curLyr, F("Microsoft YaHei UI", 13.5f * s, FontStyle.Bold), Color.White,
            new RectangleF(r.X + 16f * s, r.Y + 90f * s, r.Width - 32f * s, 21f * s), shadow: true);
        if (nxtLyr.Length > 0)
            DrawEllipsisText(g, nxtLyr, F("Microsoft YaHei UI", 11.5f * s, FontStyle.Regular), Color.FromArgb(226, 255, 255, 255),
                new RectangleF(r.X + 16f * s, r.Y + 112f * s, r.Width - 32f * s, 18f * s), shadow: true);

        var barRect = new RectangleF(r.X + 16f * s, r.Bottom - 36f * s, r.Width - 32f * s, 5f * s);
        DrawProgressBar(g, barRect, Progress01(np), Color.FromArgb(62, 255, 255, 255),
            Color.FromArgb(245, 224, 242, 254), Color.FromArgb(255, 255, 255, 255));
        DrawTimePair(g, s, np, r.X + 16f * s, r.Bottom - 26f * s, r.Width - 32f * s, Color.FromArgb(234, 241, 245, 249), shadow: true);
    }

    private static void DrawLiquidGlassArcSheen(Graphics g, RectangleF r, int alpha)
    {
        using (var arcPath = new GraphicsPath())
        {
            arcPath.AddEllipse(r.X - r.Width * 0.14f, r.Y - r.Height * 0.52f, r.Width * 1.28f, r.Height * 0.96f);
            using (var sheen = new LinearGradientBrush(new RectangleF(r.X, r.Y, r.Width, r.Height * 0.46f),
                Color.FromArgb(alpha, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 95f))
            {
                g.FillPath(sheen, arcPath);
            }
        }
    }
    // ---- 6: 灵动岛音浪胶囊 ----
    private static void DrawDynamicIsland(Graphics g, float s, NowPlaying np, Bitmap cover, RectangleF r, bool green)
    {
        var rad = r.Height / 2f;
        using (var path = RoundRect(r, rad))
        {
            using (var bg = new SolidBrush(BgColor(Color.FromArgb(242, 11, 13, 19), green)))
                g.FillPath(bg, path);
            using (var b = new Pen(Color.FromArgb(52, 255, 255, 255), Math.Max(1f, 1.1f * s)))
                g.DrawPath(b, path);
        }

        var covSize = 42f * s;
        var covRect = new RectangleF(r.X + 12f * s, r.Y + (r.Height - covSize) / 2f, covSize, covSize);
        DrawCoverCircle(g, cover, covRect, Color.FromArgb(255, 249, 115, 22), Color.FromArgb(255, 236, 72, 153));

        var eqW = 30f * s;
        var eqX = r.Right - 18f * s - eqW;
        var eqColors = new[]
        {
            Color.FromArgb(255, 56, 189, 248),
            Color.FromArgb(255, 129, 140, 248),
            Color.FromArgb(255, 167, 139, 250),
            Color.FromArgb(255, 244, 114, 182),
            Color.FromArgb(255, 251, 113, 133)
        };
        var phase = np.Position.TotalSeconds * 4.2;
        for (var i = 0; i < 5; i++)
        {
            var amp = np.Playing ? (0.30 + 0.65 * Math.Abs(Math.Sin(phase + i * 0.9))) : 0.22;
            var bh = Math.Max(4f * s, (float)(20.0 * amp * s));
            var bx = eqX + i * 6f * s;
            var by = r.Y + (r.Height + 20f * s) / 2f - bh;
            using (var br = new SolidBrush(eqColors[i]))
            using (var bp = RoundRect(new RectangleF(bx, by, 3.4f * s, bh), 1.7f * s))
                g.FillPath(br, bp);
        }

        var tx = covRect.Right + 11f * s;
        var tw = eqX - 10f * s - tx;
        var sub = !string.IsNullOrWhiteSpace(np.LyricLine)
            ? np.LyricLine
            : (string.IsNullOrWhiteSpace(np.Requester) ? SafeArtist(np) : ("点歌：" + np.Requester));
        DrawEllipsisText(g, SafeTitle(np), F("Microsoft YaHei UI", 14.5f * s, FontStyle.Bold), Color.FromArgb(255, 248, 250, 252),
            new RectangleF(tx, r.Y + 12f * s, tw, 21f * s));
        DrawEllipsisText(g, sub, F("Microsoft YaHei UI", 11.5f * s, FontStyle.Regular), Color.FromArgb(230, 125, 211, 252),
            new RectangleF(tx, r.Y + 33f * s, tw, 18f * s));

        var barRect = new RectangleF(r.X + 26f * s, r.Bottom - 3.2f * s, r.Width - 52f * s, 2.2f * s);
        DrawProgressBar(g, barRect, Progress01(np), Color.FromArgb(40, 255, 255, 255),
            Color.FromArgb(255, 96, 165, 250), Color.FromArgb(255, 244, 114, 182));
    }

    // ---- 7: 极简电影字幕 ----
    private static void DrawCinematicLyric(Graphics g, float s, NowPlaying np, RectangleF r, bool green)
    {
        var meta = SafeTitle(np) + (string.IsNullOrWhiteSpace(np.Artist) ? "" : " · " + np.Artist) +
                   (string.IsNullOrWhiteSpace(np.Requester) ? "" : " · 点歌：" + np.Requester);
        var metaFont = F("Microsoft YaHei UI", 11f * s, FontStyle.Regular);
        var metaSize = g.MeasureString(meta, metaFont, (int)(r.Width - 20f * s), StringFormat.GenericTypographic);
        var pillW = Math.Min(r.Width - 16f * s, metaSize.Width + 28f * s);
        var pillRect = new RectangleF(r.X + (r.Width - pillW) / 2f, r.Y + 6f * s, pillW, 24f * s);
        using (var pp = RoundRect(pillRect, 12f * s))
        using (var pb = new SolidBrush(BgColor(Color.FromArgb(148, 15, 23, 42), green)))
        using (var ppen = new Pen(Color.FromArgb(72, 255, 255, 255), 1f))
        {
            g.FillPath(pb, pp);
            g.DrawPath(ppen, pp);
        }
        DrawCenteredText(g, meta, metaFont, Color.FromArgb(238, 248, 250, 252), pillRect, shadow: false);

        var curLyr = string.IsNullOrWhiteSpace(np.LyricLine) ? SafeTitle(np) : np.LyricLine;
        var nxtLyr = string.IsNullOrWhiteSpace(np.NextLyricLine) ? SafeArtist(np) : np.NextLyricLine;
        DrawCenteredText(g, curLyr, F("Microsoft YaHei UI", 21f * s, FontStyle.Bold), Color.White,
            new RectangleF(r.X + 8f * s, r.Y + 38f * s, r.Width - 16f * s, 32f * s), shadow: true);
        DrawCenteredText(g, nxtLyr, F("Microsoft YaHei UI", 13.5f * s, FontStyle.Regular), Color.FromArgb(205, 241, 245, 249),
            new RectangleF(r.X + 12f * s, r.Y + 72f * s, r.Width - 24f * s, 22f * s), shadow: true);

        var barW = Math.Min(180f * s, r.Width * 0.48f);
        var barX = r.X + (r.Width - barW) / 2f;
        var barY = r.Y + 104f * s;
        DrawProgressBar(g, new RectangleF(barX, barY, barW, 2.5f * s), Progress01(np),
            Color.FromArgb(85, 255, 255, 255), Color.FromArgb(255, 125, 211, 252), Color.White);
        DrawRightText(g, Fmt(np.Position), F("Consolas", 10.5f * s, FontStyle.Regular), Color.FromArgb(215, 241, 245, 249),
            new RectangleF(barX - 54f * s, barY - 6f * s, 46f * s, 15f * s), shadow: true);
        DrawEllipsisText(g, np.HasTimeline ? Fmt(np.Duration) : "", F("Consolas", 10.5f * s, FontStyle.Regular), Color.FromArgb(215, 241, 245, 249),
            new RectangleF(barX + barW + 8f * s, barY - 6f * s, 46f * s, 15f * s), shadow: true);
    }

    // ---- 8: 日系杂志侧标 ----
    private static void DrawEditorialIndex(Graphics g, float s, NowPlaying np, RectangleF r)
    {
        var railX = r.X + 14f * s;
        using (var dot = new SolidBrush(Color.FromArgb(255, 251, 113, 133)))
            g.FillEllipse(dot, railX - 4f * s, r.Y + 10f * s, 8f * s, 8f * s);
        using (var line = new LinearGradientBrush(
            new RectangleF(railX - 1f * s, r.Y + 22f * s, 2f * s, r.Height - 52f * s),
            Color.FromArgb(220, 251, 113, 133), Color.FromArgb(25, 255, 255, 255), 90f))
            g.FillRectangle(line, railX - 1f * s, r.Y + 22f * s, 2f * s, r.Height - 52f * s);

        var idxText = "NO." + Math.Max(1, np.PlayedCount).ToString("D2");
        DrawCenteredText(g, idxText, F("Consolas", 10f * s, FontStyle.Bold), Color.FromArgb(220, 248, 250, 252),
            new RectangleF(r.X, r.Bottom - 26f * s, 44f * s, 16f * s), shadow: true);

        var tx = r.X + 48f * s;
        var tw = r.Right - 10f * s - tx;
        var eyebrow = (np.Playing ? "PLAYING" : "PAUSED") + (string.IsNullOrWhiteSpace(np.Requester) ? "" : " · 点歌 / " + np.Requester);
        DrawEllipsisText(g, eyebrow, F("Microsoft YaHei UI", 10.5f * s, FontStyle.Bold), Color.FromArgb(215, 253, 164, 175),
            new RectangleF(tx, r.Y + 8f * s, tw, 16f * s), shadow: true);

        var curLyr = string.IsNullOrWhiteSpace(np.LyricLine) ? SafeTitle(np) : np.LyricLine;
        DrawEllipsisText(g, curLyr, F("Microsoft YaHei UI", 21f * s, FontStyle.Bold), Color.White,
            new RectangleF(tx, r.Y + 28f * s, tw, 32f * s), shadow: true);

        var nxtLyr = string.IsNullOrWhiteSpace(np.NextLyricLine) ? SafeArtist(np) : np.NextLyricLine;
        if (!string.IsNullOrWhiteSpace(nxtLyr))
        {
            using (var subBar = new SolidBrush(Color.FromArgb(145, 255, 255, 255)))
                g.FillRectangle(subBar, tx, r.Y + 66f * s, 2f * s, 16f * s);
            DrawEllipsisText(g, nxtLyr, F("Microsoft YaHei UI", 13f * s, FontStyle.Regular), Color.FromArgb(205, 241, 245, 249),
                new RectangleF(tx + 10f * s, r.Y + 64f * s, tw - 10f * s, 21f * s), shadow: true);
        }

        DrawProgressBar(g, new RectangleF(tx, r.Bottom - 36f * s, tw, 2.5f * s), Progress01(np),
            Color.FromArgb(75, 255, 255, 255), Color.FromArgb(255, 251, 113, 133), Color.FromArgb(255, 253, 164, 175));
        DrawEllipsisText(g, SafeTitle(np) + (string.IsNullOrWhiteSpace(np.Artist) ? "" : " — " + np.Artist),
            F("Microsoft YaHei UI", 11.5f * s, FontStyle.Regular), Color.FromArgb(225, 248, 250, 252),
            new RectangleF(tx, r.Bottom - 26f * s, tw - 92f * s, 18f * s), shadow: true);
        DrawRightText(g, np.HasTimeline ? (Fmt(np.Position) + " / " + Fmt(np.Duration)) : "",
            F("Consolas", 10.5f * s, FontStyle.Regular), Color.FromArgb(205, 241, 245, 249),
            new RectangleF(r.Right - 96f * s, r.Bottom - 25f * s, 86f * s, 16f * s), shadow: true);
    }

    // ---- 9: 逐字流光歌词 ----
    private static void DrawKaraokeGlow(Graphics g, float s, NowPlaying np, Bitmap cover, RectangleF r)
    {
        var covSize = 28f * s;
        var covRect = new RectangleF(r.X + 8f * s, r.Y + 8f * s, covSize, covSize);
        DrawCoverRounded(g, cover, covRect, 7f * s, Color.FromArgb(255, 56, 189, 248), Color.FromArgb(255, 129, 140, 248));

        var tx = covRect.Right + 10f * s;
        var tw = r.Right - 8f * s - tx;
        DrawEllipsisText(g, SafeTitle(np) + (string.IsNullOrWhiteSpace(np.Artist) ? "" : " · " + np.Artist),
            F("Microsoft YaHei UI", 12f * s, FontStyle.Bold), Color.White,
            new RectangleF(tx, r.Y + 7f * s, tw, 16f * s), shadow: true);
        var meta = (string.IsNullOrWhiteSpace(np.Requester) ? "" : ("点歌：" + np.Requester + " · ")) +
                   (np.HasTimeline ? (Fmt(np.Position) + " / " + Fmt(np.Duration)) : (np.Playing ? "播放中" : "已暂停"));
        DrawEllipsisText(g, meta, F("Microsoft YaHei UI", 10.5f * s, FontStyle.Regular), Color.FromArgb(205, 226, 232, 240),
            new RectangleF(tx, r.Y + 23f * s, tw, 15f * s), shadow: true);

        var curLyr = string.IsNullOrWhiteSpace(np.LyricLine) ? SafeTitle(np) : np.LyricLine;
        var lyrRect = new RectangleF(r.X + 8f * s, r.Y + 48f * s, r.Width - 16f * s, 36f * s);
        var lyrFont = F("Microsoft YaHei UI", 23f * s, FontStyle.Bold);

        // 先画阴影与未唱部分
        DrawEllipsisText(g, curLyr, lyrFont, Color.FromArgb(145, 255, 255, 255), lyrRect, shadow: true);
        // 再按句内进度裁剪绘制亮青白高亮
        var p = Math.Max(0f, Math.Min(1f, np.LyricProgress));
        if (p > 0.005f)
        {
            using var measureFmt = new StringFormat(StringFormat.GenericTypographic)
            {
                FormatFlags = StringFormatFlags.NoWrap,
                Trimming = StringTrimming.None,
                LineAlignment = StringAlignment.Center
            };
            var measured = g.MeasureString(curLyr, lyrFont, new SizeF(lyrRect.Width, lyrRect.Height), measureFmt);
            var litW = Math.Min(lyrRect.Width, Math.Max(4f, measured.Width * p));
            using var oldClip = g.Clip;
            g.SetClip(new RectangleF(lyrRect.X, lyrRect.Y, litW, lyrRect.Height), CombineMode.Intersect);
            DrawEllipsisText(g, curLyr, lyrFont, Color.FromArgb(255, 125, 211, 252), lyrRect, shadow: false);
            g.Clip = oldClip;
        }

        if (!string.IsNullOrWhiteSpace(np.NextLyricLine))
            DrawEllipsisText(g, np.NextLyricLine, F("Microsoft YaHei UI", 13f * s, FontStyle.Regular), Color.FromArgb(190, 241, 245, 249),
                new RectangleF(r.X + 8f * s, r.Y + 85f * s, r.Width - 16f * s, 21f * s), shadow: true);

        DrawProgressBar(g, new RectangleF(r.X + 8f * s, r.Bottom - 16f * s, r.Width - 16f * s, 2.5f * s), Progress01(np),
            Color.FromArgb(72, 255, 255, 255), Color.FromArgb(255, 56, 189, 248), Color.FromArgb(255, 186, 230, 253));
    }

    // ---- 10: 无框 LED 点阵灯牌 ----
    private static void DrawLedDotMatrix(Graphics g, float s, NowPlaying np, RectangleF r, bool green)
    {
        var amber = Color.FromArgb(255, 255, 176, 0);
        var amberDim = Color.FromArgb(72, 255, 176, 0);
        using (var path = RoundRect(r, 12f * s))
        {
            using (var bg = new SolidBrush(BgColor(Color.FromArgb(204, 6, 8, 12), green)))
                g.FillPath(bg, path);
            using (var border = new Pen(Color.FromArgb(62, 255, 176, 0), 1f))
                g.DrawPath(border, path);
        }

        using (var dot = new SolidBrush(np.Playing ? amber : amberDim))
            g.FillEllipse(dot, r.X + 16f * s, r.Y + 17f * s, 7f * s, 7f * s);
        DrawEllipsisText(g, np.Playing ? "ON AIR · 16-BIT" : "PAUSED · 16-BIT", F("Consolas", 10.5f * s, FontStyle.Bold),
            Color.FromArgb(215, 255, 176, 0), new RectangleF(r.X + 28f * s, r.Y + 13f * s, 160f * s, 16f * s));
        DrawRightText(g, np.HasTimeline ? (Fmt(np.Position) + " / " + Fmt(np.Duration)) : "--:--",
            F("Consolas", 10.5f * s, FontStyle.Regular), amber,
            new RectangleF(r.Right - 130f * s, r.Y + 13f * s, 114f * s, 16f * s));

        var eqX = r.X + 16f * s;
        var eqBottom = r.Y + 72f * s;
        var phase = np.Position.TotalSeconds * 5.0;
        for (var i = 0; i < 4; i++)
        {
            var level = np.Playing ? (int)(1 + Math.Round(3 * Math.Abs(Math.Sin(phase + i * 1.1)))) : 1;
            for (var row = 0; row < 4; row++)
            {
                using (var b = new SolidBrush(row < level ? amber : amberDim))
                    g.FillRectangle(b, eqX + i * 7.5f * s, eqBottom - (row + 1) * 7f * s, 5.5f * s, 5f * s);
            }
        }

        var tx = eqX + 38f * s;
        var tw = r.Right - 16f * s - tx;
        DrawEllipsisText(g, SafeTitle(np), F("Microsoft YaHei UI", 17f * s, FontStyle.Bold), amber,
            new RectangleF(tx, r.Y + 38f * s, tw, 23f * s));
        DrawEllipsisText(g, SafeArtist(np) + (string.IsNullOrWhiteSpace(np.Requester) ? "" : " · REQ:" + np.Requester),
            F("Microsoft YaHei UI", 11f * s, FontStyle.Regular), Color.FromArgb(205, 255, 196, 60),
            new RectangleF(tx, r.Y + 62f * s, tw, 16f * s));

        var lyr = "> " + (string.IsNullOrWhiteSpace(np.LyricLine) ? (np.Playing ? "NOW PLAYING" : "PAUSED") : np.LyricLine);
        DrawEllipsisText(g, lyr, F("Microsoft YaHei UI", 12f * s, FontStyle.Regular), Color.FromArgb(230, 255, 190, 40),
            new RectangleF(r.X + 16f * s, r.Y + 86f * s, r.Width - 32f * s, 18f * s));

        // 16 颗圆形 LED 进度灯
        var dots = 16;
        var filled = (int)Math.Round(Progress01(np) * dots);
        var gap = (r.Width - 32f * s - dots * 6f * s) / (dots - 1);
        for (var i = 0; i < dots; i++)
        {
            using (var b = new SolidBrush(i < filled ? amber : amberDim))
                g.FillEllipse(b, r.X + 16f * s + i * (6f * s + gap), r.Bottom - 22f * s, 6f * s, 6f * s);
        }
    }

    // ---- 11: 经典 GameBoy LCD ----
    private static void DrawGameBoyLcd(Graphics g, float s, NowPlaying np, RectangleF r)
    {
        using (var bezel = RoundRect(r, 12f * s))
        {
            using (var bg = new LinearGradientBrush(r, Color.FromArgb(255, 100, 107, 119), Color.FromArgb(255, 75, 81, 92), 140f))
                g.FillPath(bg, bezel);
            using (var bp = new Pen(Color.FromArgb(72, 255, 255, 255), Math.Max(1f, 1.3f * s)))
                g.DrawPath(bp, bezel);
        }

        using (var led = new SolidBrush(np.Playing ? Color.FromArgb(255, 239, 68, 68) : Color.FromArgb(255, 127, 29, 29)))
            g.FillEllipse(led, r.X + 16f * s, r.Y + 13f * s, 7f * s, 7f * s);
        DrawEllipsisText(g, "BATTERY", F("Consolas", 9.5f * s, FontStyle.Bold), Color.FromArgb(225, 226, 232, 240),
            new RectangleF(r.X + 27f * s, r.Y + 11f * s, 90f * s, 14f * s));
        DrawRightText(g, "DOT MATRIX", F("Consolas", 9.5f * s, FontStyle.Regular), Color.FromArgb(185, 203, 213, 225),
            new RectangleF(r.Right - 106f * s, r.Y + 11f * s, 90f * s, 14f * s));

        var lcd = new RectangleF(r.X + 16f * s, r.Y + 29f * s, r.Width - 32f * s, r.Height - 44f * s);
        var fg = Color.FromArgb(255, 15, 56, 15);
        var fgSoft = Color.FromArgb(78, 15, 56, 15);
        using (var lb = new SolidBrush(Color.FromArgb(255, 155, 188, 15)))
        using (var lp = new Pen(Color.FromArgb(255, 48, 98, 48), Math.Max(1.5f, 2f * s)))
        {
            g.FillRectangle(lb, lcd);
            g.DrawRectangle(lp, lcd.X, lcd.Y, lcd.Width, lcd.Height);
        }

        DrawEllipsisText(g, "♪ STAGE " + Math.Max(1, np.PlayedCount).ToString("D2"), F("Consolas", 10.5f * s, FontStyle.Bold), fg,
            new RectangleF(lcd.X + 10f * s, lcd.Y + 7f * s, 140f * s, 16f * s));
        DrawRightText(g, np.HasTimeline ? Fmt(np.Position) : "--:--", F("Consolas", 10.5f * s, FontStyle.Bold), fg,
            new RectangleF(lcd.Right - 80f * s, lcd.Y + 7f * s, 70f * s, 16f * s));
        using (var sep = new Pen(Color.FromArgb(110, 15, 56, 15), 1.5f))
            g.DrawLine(sep, lcd.X + 10f * s, lcd.Y + 24f * s, lcd.Right - 10f * s, lcd.Y + 24f * s);

        // 像素音符
        using (var nb = new SolidBrush(fg))
        {
            var nx = lcd.X + 12f * s;
            var ny = lcd.Y + 34f * s;
            g.FillRectangle(nb, nx + 6f * s, ny, 10f * s, 3.5f * s);
            g.FillRectangle(nb, nx + 6f * s, ny + 3f * s, 3f * s, 11f * s);
            g.FillRectangle(nb, nx + 13f * s, ny + 3f * s, 3f * s, 10f * s);
            g.FillRectangle(nb, nx + 2f * s, ny + 11f * s, 7f * s, 5f * s);
            g.FillRectangle(nb, nx + 9f * s, ny + 10f * s, 7f * s, 5f * s);
        }

        DrawEllipsisText(g, SafeTitle(np), F("Microsoft YaHei UI", 14.5f * s, FontStyle.Bold), fg,
            new RectangleF(lcd.X + 36f * s, lcd.Y + 30f * s, lcd.Width - 46f * s, 20f * s));
        DrawEllipsisText(g, SafeArtist(np), F("Microsoft YaHei UI", 11f * s, FontStyle.Regular), fg,
            new RectangleF(lcd.X + 36f * s, lcd.Y + 50f * s, lcd.Width - 46f * s, 16f * s));
        DrawEllipsisText(g, "» " + (string.IsNullOrWhiteSpace(np.LyricLine) ? (np.Playing ? "PLAYING" : "PAUSED") : np.LyricLine),
            F("Microsoft YaHei UI", 11f * s, FontStyle.Regular), fg,
            new RectangleF(lcd.X + 10f * s, lcd.Y + 70f * s, lcd.Width - 20f * s, 17f * s));

        // 14 格方块进度条
        var barBox = new RectangleF(lcd.X + 10f * s, lcd.Bottom - 31f * s, lcd.Width - 20f * s, 12f * s);
        using (var bb = new SolidBrush(Color.FromArgb(255, 139, 172, 15)))
        using (var bp = new Pen(fg, 1.5f))
        {
            g.FillRectangle(bb, barBox);
            g.DrawRectangle(bp, barBox.X, barBox.Y, barBox.Width, barBox.Height);
        }
        var segs = 14;
        var onCount = (int)Math.Round(Progress01(np) * segs);
        var segW = (barBox.Width - 4f * s - (segs - 1) * 2f * s) / segs;
        for (var i = 0; i < segs; i++)
        {
            using (var sb = new SolidBrush(i < onCount ? fg : fgSoft))
                g.FillRectangle(sb, barBox.X + 2f * s + i * (segW + 2f * s), barBox.Y + 2f * s, segW, barBox.Height - 4f * s);
        }

        DrawEllipsisText(g, string.IsNullOrWhiteSpace(np.Requester) ? "REQ:--" : ("REQ:" + np.Requester),
            F("Microsoft YaHei UI", 9.5f * s, FontStyle.Bold), fg, new RectangleF(lcd.X + 10f * s, lcd.Bottom - 16f * s, 160f * s, 14f * s));
        DrawRightText(g, "Q:" + np.QueueCount.ToString("D2"), F("Consolas", 9.5f * s, FontStyle.Bold), fg,
            new RectangleF(lcd.Right - 66f * s, lcd.Bottom - 16f * s, 56f * s, 14f * s));
    }

    // ---- 12: Hi-Fi 荧光管功放屏 ----
    private static void DrawHifiVfd(Graphics g, float s, NowPlaying np, RectangleF r)
    {
        var vfd = Color.FromArgb(255, 56, 249, 215);
        using (var chassis = RoundRect(r, 10f * s))
        {
            using (var bg = new LinearGradientBrush(r, Color.FromArgb(255, 29, 33, 41), Color.FromArgb(255, 13, 16, 20), 90f))
                g.FillPath(bg, chassis);
            using (var cp = new Pen(Color.FromArgb(72, 148, 163, 184), 1f))
                g.DrawPath(cp, chassis);
        }

        var scr = new RectangleF(r.X + 8f * s, r.Y + 8f * s, r.Width - 16f * s, r.Height - 16f * s);
        using (var sp = RoundRect(scr, 6f * s))
        {
            using (var sb = new LinearGradientBrush(scr, Color.FromArgb(255, 3, 10, 12), Color.FromArgb(255, 7, 19, 22), 90f))
                g.FillPath(sb, sp);
            using (var bp = new Pen(Color.FromArgb(62, 56, 249, 215), 1f))
                g.DrawPath(bp, sp);
        }

        // HI-FI 徽标
        var badge = new RectangleF(scr.X + 12f * s, scr.Y + 10f * s, 40f * s, 15f * s);
        using (var bb = new SolidBrush(vfd)) g.FillRectangle(bb, badge);
        DrawCenteredText(g, "HI-FI", F("Consolas", 9.5f * s, FontStyle.Bold), Color.FromArgb(255, 4, 18, 20), badge, shadow: false);
        DrawEllipsisText(g, "STEREO", F("Consolas", 10f * s, FontStyle.Regular), Color.FromArgb(205, 56, 249, 215),
            new RectangleF(badge.Right + 6f * s, scr.Y + 11f * s, 70f * s, 15f * s));
        DrawRightText(g, np.HasTimeline ? (Fmt(np.Position) + " / " + Fmt(np.Duration)) : "--:--",
            F("Consolas", 10.5f * s, FontStyle.Bold), vfd, new RectangleF(scr.Right - 130f * s, scr.Y + 11f * s, 118f * s, 15f * s));

        using (var sep = new Pen(Color.FromArgb(64, 56, 249, 215), 1f))
            g.DrawLine(sep, scr.X + 12f * s, scr.Y + 29f * s, scr.Right - 12f * s, scr.Y + 29f * s);

        // 右侧 6 列三色阶梯电平表
        var meterW = 66f * s;
        var meterX = scr.Right - 12f * s - meterW;
        var meterBottom = scr.Y + 86f * s;
        var phase = np.Position.TotalSeconds * 5.2;
        for (var col = 0; col < 6; col++)
        {
            var lvl = np.Playing ? (int)(2 + Math.Round(6 * Math.Abs(Math.Sin(phase + col * 0.78)))) : 1;
            for (var seg = 0; seg < 8; seg++)
            {
                var colr = seg >= 7 ? Color.FromArgb(255, 239, 68, 68)
                    : (seg >= 5 ? Color.FromArgb(255, 251, 191, 36) : vfd);
                var on = seg < lvl;
                using (var br = new SolidBrush(on ? colr : Color.FromArgb(30, 56, 249, 215)))
                    g.FillRectangle(br, meterX + col * 11f * s, meterBottom - (seg + 1) * 6f * s, 8.5f * s, 4f * s);
            }
        }

        var tw = meterX - 10f * s - (scr.X + 12f * s);
        DrawEllipsisText(g, SafeTitle(np), F("Microsoft YaHei UI", 16f * s, FontStyle.Bold), vfd,
            new RectangleF(scr.X + 12f * s, scr.Y + 35f * s, tw, 22f * s));
        DrawEllipsisText(g, SafeArtist(np), F("Microsoft YaHei UI", 11.5f * s, FontStyle.Regular), Color.FromArgb(205, 56, 249, 215),
            new RectangleF(scr.X + 12f * s, scr.Y + 57f * s, tw, 17f * s));
        DrawEllipsisText(g, "> " + (string.IsNullOrWhiteSpace(np.LyricLine) ? (np.Playing ? "PLAYING" : "PAUSED") : np.LyricLine),
            F("Microsoft YaHei UI", 11.5f * s, FontStyle.Regular), Color.FromArgb(228, 56, 249, 215),
            new RectangleF(scr.X + 12f * s, scr.Y + 75f * s, tw, 18f * s));

        DrawProgressBar(g, new RectangleF(scr.X + 12f * s, scr.Bottom - 31f * s, scr.Width - 24f * s, 5f * s), Progress01(np),
            Color.FromArgb(40, 56, 249, 215), Color.FromArgb(255, 16, 185, 129), Color.FromArgb(255, 165, 243, 252));
        DrawEllipsisText(g, "CH: MUSIC", F("Consolas", 9.5f * s, FontStyle.Regular), Color.FromArgb(190, 56, 249, 215),
            new RectangleF(scr.X + 12f * s, scr.Bottom - 20f * s, 100f * s, 14f * s));
        DrawRightText(g, (string.IsNullOrWhiteSpace(np.Requester) ? "" : ("REQ:" + np.Requester + " · ")) + "Q:" + np.QueueCount.ToString("D2"),
            F("Consolas", 9.5f * s, FontStyle.Regular), Color.FromArgb(190, 56, 249, 215),
            new RectangleF(scr.Right - 172f * s, scr.Bottom - 20f * s, 160f * s, 14f * s));
    }

    // ---- Shared Helpers ----
    private static Color BgColor(Color c, bool green)
    {
        return green ? Color.FromArgb(255, c.R, c.G, c.B) : c;
    }
    private static string SafeTitle(NowPlaying np)
    {
        return string.IsNullOrWhiteSpace(np.Title) ? "当前没有播放" : np.Title;
    }

    private static string SafeArtist(NowPlaying np)
    {
        return string.IsNullOrWhiteSpace(np.Artist) ? "" : np.Artist;
    }

    private static float Progress01(NowPlaying np)
    {
        if (!np.HasTimeline || np.Duration <= TimeSpan.Zero) return 0f;
        var p = np.Position.TotalSeconds / np.Duration.TotalSeconds;
        if (p < 0) p = 0;
        if (p > 1) p = 1;
        return (float)p;
    }

    private static string Fmt(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return ((int)t.TotalMinutes) + ":" + t.Seconds.ToString("D2");
    }

    private static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        var d = Math.Max(1f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void FillGlow(Graphics g, float cx, float cy, float radius, Color c)
    {
        var r = new RectangleF(cx - radius, cy - radius, radius * 2f, radius * 2f);
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(r);
            using (var pgb = new PathGradientBrush(path))
            {
                pgb.CenterColor = c;
                pgb.SurroundColors = new[] { Color.FromArgb(0, c.R, c.G, c.B) };
                g.FillEllipse(pgb, r);
            }
        }
    }

    private static void DrawCoverRounded(Graphics g, Bitmap cover, RectangleF r, float radius, Color c1, Color c2)
    {
        using (var path = RoundRect(r, radius))
        using (var old = g.Clip)
        {
            try
            {
                g.SetClip(path, CombineMode.Intersect);
                if (IsUsableCoverBitmap(cover)) g.DrawImage(cover, r);
                else
                {
                    using (var gb = new LinearGradientBrush(r, c1, c2, 135f))
                        g.FillRectangle(gb, r);
                    using (var b = new SolidBrush(Color.FromArgb(145, 255, 255, 255)))
                        g.FillEllipse(b, r.X + r.Width * 0.28f, r.Y + r.Height * 0.28f, r.Width * 0.44f, r.Height * 0.44f);
                }
            }
            finally
            {
                g.Clip = old;
            }
        }
    }

    private static void DrawCoverCircle(Graphics g, Bitmap cover, RectangleF r, Color c1, Color c2)
    {
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(r);
            using var old = g.Clip;
            g.SetClip(path, CombineMode.Intersect);
            if (cover != null) g.DrawImage(cover, r);
            else
            {
                using (var gb = new LinearGradientBrush(r, c1, c2, 135f))
                    g.FillRectangle(gb, r);
                using (var b = new SolidBrush(Color.FromArgb(120, 15, 23, 42)))
                    g.FillEllipse(b, r.X + r.Width * 0.34f, r.Y + r.Height * 0.34f, r.Width * 0.32f, r.Height * 0.32f);
            }
            g.Clip = old;
        }
    }

    private static void DrawProgressBar(Graphics g, RectangleF r, float p, Color track, Color fillA, Color fillB)
    {
        var rad = r.Height / 2f;
        using (var tp = RoundRect(r, rad))
        using (var tb = new SolidBrush(track))
            g.FillPath(tb, tp);
        if (p <= 0.004f) return;
        var fw = Math.Max(r.Height, r.Width * Math.Min(1f, p));
        var fr = new RectangleF(r.X, r.Y, fw, r.Height);
        using (var fp = RoundRect(fr, rad))
        using (var fb = new LinearGradientBrush(fr, fillA, fillB, 0f))
            g.FillPath(fb, fp);
    }

    private static void DrawTimePair(Graphics g, float s, NowPlaying np, float x, float y, float w, Color color, bool shadow = false)
    {
        if (!np.HasTimeline) return;
        var font = F("Consolas", 10.5f * s, FontStyle.Regular);
        DrawEllipsisText(g, Fmt(np.Position), font, color, new RectangleF(x, y, w / 2f, 15f * s), shadow);
        DrawRightText(g, Fmt(np.Duration), font, color, new RectangleF(x + w / 2f, y, w / 2f, 15f * s), shadow);
    }

    private static void DrawEllipsisText(Graphics g, string text, Font font, Color color, RectangleF r, bool shadow = false)
    {
        if (string.IsNullOrEmpty(text) || r.Width <= 1 || r.Height <= 1) return;
        using (var fmt = new StringFormat(StringFormat.GenericTypographic))
        {
            fmt.Trimming = StringTrimming.EllipsisCharacter;
            fmt.FormatFlags = StringFormatFlags.NoWrap;
            fmt.LineAlignment = StringAlignment.Center;
            if (shadow)
            {
                DrawTextHaloShadow(g, text, font, fmt, r);
            }
            using (var b = new SolidBrush(color))
                g.DrawString(text, font, b, r, fmt);
        }
    }

    private static void DrawCenteredText(Graphics g, string text, Font font, Color color, RectangleF r, bool shadow)
    {
        if (string.IsNullOrEmpty(text) || r.Width <= 1 || r.Height <= 1) return;
        using (var fmt = new StringFormat(StringFormat.GenericTypographic))
        {
            fmt.Alignment = StringAlignment.Center;
            fmt.LineAlignment = StringAlignment.Center;
            fmt.Trimming = StringTrimming.EllipsisCharacter;
            fmt.FormatFlags = StringFormatFlags.NoWrap;
            if (shadow)
            {
                using (var sb = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
                    g.DrawString(text, font, sb, new RectangleF(r.X + 1f, r.Y + 1.5f, r.Width, r.Height), fmt);
            }
            using (var b = new SolidBrush(color))
                g.DrawString(text, font, b, r, fmt);
        }
    }

    private static void DrawTextHaloShadow(Graphics g, string text, Font font, StringFormat fmt, RectangleF r)
    {
        var sr = Math.Max(1f, font.Size * 0.07f);
        using (var glowB = new SolidBrush(Color.FromArgb(135, 0, 0, 0)))
        {
            g.DrawString(text, font, glowB, new RectangleF(r.X - sr, r.Y, r.Width, r.Height), fmt);
            g.DrawString(text, font, glowB, new RectangleF(r.X + sr, r.Y, r.Width, r.Height), fmt);
            g.DrawString(text, font, glowB, new RectangleF(r.X, r.Y - sr, r.Width, r.Height), fmt);
            g.DrawString(text, font, glowB, new RectangleF(r.X, r.Y + sr, r.Width, r.Height), fmt);
        }
        using (var sb = new SolidBrush(Color.FromArgb(205, 0, 0, 0)))
            g.DrawString(text, font, sb, new RectangleF(r.X + sr, r.Y + sr, r.Width, r.Height), fmt);
    }

    private static void DrawRightText(Graphics g, string text, Font font, Color color, RectangleF r, bool shadow = false)
    {
        if (string.IsNullOrEmpty(text) || r.Width <= 1 || r.Height <= 1) return;
        using (var fmt = new StringFormat(StringFormat.GenericTypographic))
        {
            fmt.Alignment = StringAlignment.Far;
            fmt.LineAlignment = StringAlignment.Center;
            fmt.Trimming = StringTrimming.EllipsisCharacter;
            fmt.FormatFlags = StringFormatFlags.NoWrap;
            if (shadow)
            {
                DrawTextHaloShadow(g, text, font, fmt, r);
            }
            using (var b = new SolidBrush(color))
                g.DrawString(text, font, b, r, fmt);
        }
    }
}
