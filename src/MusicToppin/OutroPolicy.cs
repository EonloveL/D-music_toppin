namespace MusicToppin;

/// <summary>下播感谢模式策略与文案/背景图校验（纯逻辑，无 WinForms/WebView2 依赖）。</summary>
internal static class OutroPolicy
{
    public const string DefaultTitle = "感谢今天的陪伴，晚安好梦";
    public const string DefaultMessage = "下次直播见，记得早点休息哦 ✨";
    public const int MaxTitleLength = 80;
    public const int MaxMessageLength = 320;
    public const long MaxBgImageBytes = 20L * 1024L * 1024L;
    public const long MaxBgVideoBytes = 300L * 1024L * 1024L;

    private static readonly string[] AllowedExtensions = { ".png", ".jpg", ".jpeg", ".webp", ".bmp" };
    private static readonly string[] AllowedVideoExtensions = { ".mp4", ".webm", ".mov", ".m4v" };

    public static string SanitizeTitle(string raw)
    {
        var s = NormalizeText(raw, allowNewlines: false);
        if (s.Length == 0) return DefaultTitle;
        return TruncateSafely(s, MaxTitleLength);
    }

    public static string SanitizeMessage(string raw)
    {
        var s = NormalizeText(raw, allowNewlines: true);
        if (s.Length == 0) return DefaultMessage;
        return TruncateSafely(s, MaxMessageLength);
    }

    private static string TruncateSafely(string s, int max)
    {
        if (s.Length <= max) return s;
        var len = max;
        // 截断点落在 UTF-16 代理对中间时回退一位，避免把 emoji 等高/低代理拆成乱码
        if (len > 0 && char.IsHighSurrogate(s[len - 1])) len--;
        return len > 0 ? s.Substring(0, len) : "";
    }

    private static string NormalizeText(string raw, bool allowNewlines)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        var normalized = raw.Replace("\r\n", "\n").Replace('\r', '\n');
        var chars = new char[normalized.Length];
        var len = 0;
        for (var i = 0; i < normalized.Length; i++)
        {
            var c = normalized[i];
            if (c == '\n')
            {
                if (allowNewlines) chars[len++] = '\n';
                else chars[len++] = ' ';
            }
            else if (!char.IsControl(c))
            {
                chars[len++] = c;
            }
        }
        return new string(chars, 0, len).Trim();
    }

    internal static string SafeExtensionOrEmpty(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            var trimmed = path.Trim();
            if (trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return "";
            return Path.GetExtension(trimmed) ?? "";
        }
        catch (Exception)
        {
            return "";
        }
    }

    public static bool IsAllowedBgImageExtension(string path)
    {
        var ext = SafeExtensionOrEmpty(path);
        if (string.IsNullOrEmpty(ext)) return false;
        for (var i = 0; i < AllowedExtensions.Length; i++)
        {
            if (string.Equals(ext, AllowedExtensions[i], StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    public static bool IsAllowedBgVideoExtension(string path)
    {
        var ext = SafeExtensionOrEmpty(path);
        if (string.IsNullOrEmpty(ext)) return false;
        for (var i = 0; i < AllowedVideoExtensions.Length; i++)
        {
            if (string.Equals(ext, AllowedVideoExtensions[i], StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    public static bool IsAllowedBgMediaExtension(string path)
    {
        return IsAllowedBgImageExtension(path) || IsAllowedBgVideoExtension(path);
    }

    public static bool IsVideoBg(string path)
    {
        return IsAllowedBgVideoExtension(path);
    }

    public static string ContentTypeForExtension(string path)
    {
        var ext = SafeExtensionOrEmpty(path).ToLowerInvariant();
        switch (ext)
        {
            case ".png": return "image/png";
            case ".jpg":
            case ".jpeg": return "image/jpeg";
            case ".webp": return "image/webp";
            case ".bmp": return "image/bmp";
            case ".mp4":
            case ".m4v": return "video/mp4";
            case ".webm": return "video/webm";
            case ".mov": return "video/quicktime";
            default: return "application/octet-stream";
        }
    }

    public static bool ValidateBgFile(string path, out string error)
    {
        error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return true;
            }
            var trimmed = path.Trim();
            var isImg = IsAllowedBgImageExtension(trimmed);
            var isVid = IsAllowedBgVideoExtension(trimmed);
            if (!isImg && !isVid)
            {
                error = "背景仅支持图片（PNG / JPG / WebP / BMP）或视频（MP4 / WebM / MOV / M4V）。";
                return false;
            }
            if (!File.Exists(trimmed))
            {
                error = "找不到指定的背景文件。";
                return false;
            }
            var fi = new FileInfo(trimmed);
            if (fi.Length <= 0)
            {
                error = "背景文件为空。";
                return false;
            }
            if (isImg && fi.Length > MaxBgImageBytes)
            {
                error = "背景图片过大（请控制在 20 MB 以内）。";
                return false;
            }
            if (isVid && fi.Length > MaxBgVideoBytes)
            {
                error = "背景视频过大（请控制在 300 MB 以内）。";
                return false;
            }
        }
        catch (Exception ex)
        {
            error = "读取背景文件失败：" + ex.Message;
            return false;
        }
        return true;
    }

    public static string PlaylistModeLabel(int mode)
    {
        switch (mode)
        {
            case 1: return "随机洗牌";
            case 2: return "时间权重随机";
            default: return "顺序播放";
        }
    }

    public const int OutroStyleCount = 10;

    public static int ClampOutroStyle(int style)
    {
        return style >= 0 && style < OutroStyleCount ? style : 0;
    }

    /// <summary>切离影院风格（非风格 1）时，仅当反馈文案为幕布专属提示才清空，避免覆盖正常保存反馈。</summary>
    public static bool ShouldClearCurtainFeedback(bool isTheater, string feedbackText)
    {
        return !isTheater && !string.IsNullOrEmpty(feedbackText) &&
               feedbackText.IndexOf("幕布", System.StringComparison.Ordinal) >= 0;
    }

    public static string OutroStyleLabel(int style)
    {
        switch (style)
        {
            case 1: return "复古影院剧场";
            case 2: return "深夜黑胶电台";
            case 3: return "全画幅留白";
            case 4: return "日系明信片 / 拍立得";
            case 5: return "中古奇幻 · 冬日壁炉";
            case 6: return "白大理石 · 鎏金浮雕";
            case 7: return "赛博朋克 · 雨夜霓虹";
            case 8: return "夏日清凉午后";
            case 9: return "治愈猫咖 · 喵呜茶话会";
            default: return "苹果液态玻璃";
        }
    }

    /// <summary>
    /// 纯布局计算（只依赖卡片当前 ClientSize 与 DPI、输入按钮尺寸，不读取已被缩放的子控件位置，完全幂等）。
    /// 保证最小卡片尺寸下输入框不越界、不互相重叠、不压底部反馈文字或提示文字。
    /// </summary>
    public static OutroCardLayout ComputeCardLayout(int cardWidth, int cardHeight, int dpi, int clearBtnWidth, int pickBtnWidth)
    {
        var safeDpi = dpi <= 0 ? 96 : dpi;
        var s = safeDpi / 96.0;
        Func<double, int> r = v => (int)Math.Round(v * s);
        var cw = Math.Max(1, cardWidth);
        var ch = Math.Max(1, cardHeight);
        var pad = r(14);
        var gap = r(8);
        var minX = r(220);

        var l = new OutroCardLayout();
        l.Status = new OutroRect(pad, r(30), Math.Max(40, cw - pad * 2), r(20));

        var lblW = r(94);
        l.StyleLbl = new OutroRect(pad, r(56), lblW, r(20));
        var curtReserve = r(104) + gap;
        var comboW = Math.Min(r(230), Math.Max(r(100), cw - pad - r(112) - curtReserve));
        l.StyleCombo = new OutroRect(r(112), r(54), comboW, r(28));
        var curtX = l.StyleCombo.Right + gap;
        var curtW = Math.Min(r(124), Math.Max(r(86), cw - pad - curtX));
        l.CurtainBtn = new OutroRect(curtX, l.StyleCombo.Y, curtW, l.StyleCombo.H);

        l.BgLbl = new OutroRect(pad, r(88), Math.Max(40, cw - pad * 2), r(20));

        l.BtnY = r(114);
        l.ClearBtn = new OutroRect(Math.Max(pad, cw - pad - clearBtnWidth), l.BtnY, clearBtnWidth, r(28));
        l.PickBtn = new OutroRect(Math.Max(pad, l.ClearBtn.X - gap - pickBtnWidth), l.BtnY, pickBtnWidth, r(28));
        l.BgHost = new OutroRect(pad, l.BtnY, Math.Max(40, l.PickBtn.X - gap - pad), r(28));

        l.Preview = new OutroRect(pad, r(150), r(192), r(108));
        var fbH = r(22);
        var fbTop = ch - pad - fbH;
        l.Feedback = new OutroRect(pad, fbTop, Math.Max(40, cw - pad * 2), fbH);

        var tipY = r(268);
        var tipH = Math.Min(r(52), (l.Feedback.Y - gap) - tipY);
        l.Tip = new OutroRect(pad, tipY, r(192), Math.Max(1, tipH));

        var right = Math.Max(minX + 40, cw - pad);
        l.TitleLbl = new OutroRect(minX, r(150), Math.Max(40, right - minX), r(20));
        l.TitleHost = new OutroRect(minX, r(172), Math.Max(40, right - minX), r(28));
        l.MsgLbl = new OutroRect(minX, r(208), Math.Max(40, right - minX), r(20));

        var msgY = r(232);
        var maxMsgBottom = l.Feedback.Y - gap;
        var msgH = Math.Max(1, Math.Min(r(118), maxMsgBottom - msgY));
        l.MsgHost = new OutroRect(minX, msgY, Math.Max(40, right - minX), msgH);
        return l;
    }
}

internal struct OutroRect
{
    public int X;
    public int Y;
    public int W;
    public int H;

    public OutroRect(int x, int y, int w, int h)
    {
        X = x;
        Y = y;
        W = w;
        H = h;
    }

    public int Right => X + W;
    public int Bottom => Y + H;

    public bool Intersects(OutroRect other)
    {
        return X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
    }
}

internal sealed class OutroCardLayout
{
    public OutroRect Status;
    public OutroRect StyleLbl;
    public OutroRect StyleCombo;
    public OutroRect CurtainBtn;
    public OutroRect BgLbl;
    public OutroRect BgHost;
    public OutroRect PickBtn;
    public OutroRect ClearBtn;
    public int BtnY;
    public OutroRect Preview;
    public OutroRect Tip;
    public OutroRect TitleLbl;
    public OutroRect TitleHost;
    public OutroRect MsgLbl;
    public OutroRect MsgHost;
    public OutroRect Feedback;
}

