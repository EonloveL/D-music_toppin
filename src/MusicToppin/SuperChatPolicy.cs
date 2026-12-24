using System.Text.RegularExpressions;

namespace MusicToppin;

/// <summary>
/// 付费留言（SC）的展示/点歌规则。放在纯函数里，方便离线测试。
/// </summary>
internal static class SuperChatPolicy
{
    /// <summary>
    /// 解析 SC 点歌：默认只认「点歌/點歌」开头（允许后面带 qq/wy/BV 等平台前缀），自定义口令后与弹幕一致认当前生效口令。
    /// 「置顶/置頂」可在任意位置，解析前去掉，并清理常见尾部标点。
    /// </summary>
    public static bool TryParseRequest(string text, string requester, long uid, out SongRequest request, out bool pin)
    {
        return TryParseRequest(text, requester, uid, out request, out pin, SongRequestParser.ActiveCommands ?? RequestCommandConfig.Default);
    }

    public static bool TryParseRequest(string text, string requester, long uid, out SongRequest request, out bool pin, RequestCommandConfig cmdConfig)
    {
        var active = cmdConfig ?? RequestCommandConfig.Default;
        request = null;
        pin = false;

        if (string.IsNullOrWhiteSpace(text)) return false;

        var value = text.Replace("\r", " ").Replace("\n", " ").Trim();
        pin = value.Contains("置顶") || value.Contains("置頂");

        if (pin)
        {
            // 连同包夹的括号一起移除，兼容「【置顶】点歌 …」「点歌 (置顶) …」「点歌 置顶 …」
            value = Regex.Replace(value, @"[（(【\[]?\s*置[顶頂]\s*[）)】\]]?", " ");
        }

        value = Regex.Replace(value, @"\s+", " ");
        value = value.Trim(' ', '：', ':', '，', ',', '。', '.', '！', '!', '？', '?', '～', '~', '、', '…', '”', '“', '（', '(', '【', '[', '）', ')', '】', ']');

        // 尾部常见客套话：只在有分隔符时去掉；如果删完只剩「点歌」，说明歌名本身就叫谢谢/感谢，保留原查询
        var cleaned = Regex.Replace(value,
            @"[\s，,。.！!？?～~、]+(?:谢谢|感谢|多谢)(?:[\s，,。.！!？?～~、]*(?:主播|老板|大家|各位|支持))?[\s，,。.！!？?～~、！!]*$",
            "", RegexOptions.None).Trim();
        if (!active.IsExactTrigger(cleaned))
        {
            value = cleaned;
        }

        // 付费留言不能像普通弹幕那样用裸「qq 歌名」/裸 BV 触发，必须明确写当前生效的点歌口令
        if (!active.HasCommandPrefix(value))
        {
            return false;
        }

        return SongRequestParser.TryParse(value, requester, uid, active, out request);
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
