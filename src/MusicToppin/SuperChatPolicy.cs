using System.Text.RegularExpressions;

namespace MusicToppin;

/// <summary>
/// 付费留言（SC）的展示/点歌规则。放在纯函数里，方便离线测试。
/// </summary>
internal static class SuperChatPolicy
{
    /// <summary>
    /// 解析 SC 点歌：只认「点歌」开头（允许后面带 qq/wy/BV 等平台前缀）。
    /// 「置顶/置頂」可在任意位置，解析前去掉，并清理常见尾部标点。
    /// </summary>
    public static bool TryParseRequest(string text, string requester, long uid, out SongRequest request, out bool pin)
    {
        request = null;
        pin = false;

        if (string.IsNullOrWhiteSpace(text)) return false;

        var value = text.Replace("\r", " ").Replace("\n", " ").Trim();
        var dian = value.IndexOf("点歌", StringComparison.Ordinal);
        if (dian < 0) dian = value.IndexOf("點歌", StringComparison.Ordinal);

        var pinIndex = value.IndexOf("置顶", StringComparison.Ordinal);
        if (pinIndex < 0) pinIndex = value.IndexOf("置頂", StringComparison.Ordinal);
        pin = pinIndex >= 0;

        if (pin)
        {
            // 「置顶」在点歌后面时通常表示“到这儿结束”，丢掉后面的谢谢/标点；
            // 在前面时当作前缀去掉。
            value = dian >= 0 && pinIndex > dian
                ? value.Substring(0, pinIndex)
                : value.Substring(pinIndex + 2);

            value = Regex.Replace(value, @"[（(【\[]\s*[）)】\]]", " ");
            value = Regex.Replace(value, @"\s+", " ");
            value = value.Trim(' ', '：', ':', '，', ',', '。', '.', '！', '!', '？', '?', '～', '~', '、', '（', '(', '【', '[');
        }

        // 付费留言不能像普通弹幕那样用裸「qq 歌名」/裸 BV 触发，必须明确写「点歌」
        if (!value.StartsWith("点歌", StringComparison.Ordinal) &&
            !value.StartsWith("點歌", StringComparison.Ordinal))
        {
            return false;
        }

        return SongRequestParser.TryParse(value, requester, uid, out request);
    }

    /// <summary>B 站没给 time 时，按金额兜底展示时长（秒）。</summary>
    public static int DurationSeconds(int price)
    {
        if (price >= 2000) return 7200;
        if (price >= 1000) return 3600;
        if (price >= 500) return 1800;
        if (price >= 100) return 300;
        if (price >= 50) return 120;
        return 60;
    }

    /// <summary>只接受 #RRGGBB，避免把奇怪颜色写进 style。</summary>
    public static string NormalizeColor(string color)
    {
        return !string.IsNullOrEmpty(color) && Regex.IsMatch(color, "^#[0-9a-fA-F]{6}$")
            ? color
            : "#FFD166";
    }
}
