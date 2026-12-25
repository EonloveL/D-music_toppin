namespace MusicToppin;

/// <summary>下播感谢模式策略与文案/背景图校验（纯逻辑，无 WinForms/WebView2 依赖）。</summary>
internal static class OutroPolicy
{
    public const string DefaultTitle = "感谢今天的陪伴，晚安好梦";
    public const string DefaultMessage = "下次直播见，记得早点休息哦 ✨";
    public const int MaxTitleLength = 80;
    public const int MaxMessageLength = 320;
    public const long MaxBgImageBytes = 20L * 1024L * 1024L;

    private static readonly string[] AllowedExtensions = { ".png", ".jpg", ".jpeg", ".webp", ".bmp" };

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
        if (!IsAllowedBgImageExtension(trimmed))
        {
            error = "背景图片仅支持 PNG / JPG / WebP / BMP 格式。";
            return false;
        }
        if (!File.Exists(trimmed))
        {
            error = "找不到指定的背景图片文件。";
            return false;
        }
        try
        {
            var fi = new FileInfo(trimmed);
            if (fi.Length <= 0)
            {
                error = "背景图片文件为空。";
                return false;
            }
            if (fi.Length > MaxBgImageBytes)
            {
                error = "背景图片过大（请控制在 20 MB 以内）。";
                return false;
            }
        }
        catch (Exception ex)
        {
            error = "读取背景图片失败：" + ex.Message;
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
}
