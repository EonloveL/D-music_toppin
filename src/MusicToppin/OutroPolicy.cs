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

    public static bool IsAllowedBgImageExtension(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var ext = Path.GetExtension(path.Trim());
        if (string.IsNullOrEmpty(ext)) return false;
        for (var i = 0; i < AllowedExtensions.Length; i++)
        {
            if (string.Equals(ext, AllowedExtensions[i], StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    public static bool IsAllowedBgVideoExtension(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var ext = Path.GetExtension(path.Trim());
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
        var ext = string.IsNullOrWhiteSpace(path) ? "" : (Path.GetExtension(path.Trim()) ?? "").ToLowerInvariant();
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
        try
        {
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

    public const int OutroStyleCount = 5;

    public static int ClampOutroStyle(int style)
    {
        return style >= 0 && style < OutroStyleCount ? style : 0;
    }

    public static string OutroStyleLabel(int style)
    {
        switch (style)
        {
            case 1: return "复古影院剧场";
            case 2: return "深夜黑胶电台";
            case 3: return "全画幅留白";
            case 4: return "日系明信片 / 拍立得";
            default: return "苹果液态玻璃";
        }
    }
}
