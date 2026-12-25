namespace MusicToppin;

/// <summary>单曲时长上限纯逻辑校验（默认 0 = 不限制，自定义范围 1–120 分钟）。</summary>
internal static class SongDurationLimit
{
    public const int MaxCustomMinutes = 120;

    public static int ClampMinutes(int minutes)
    {
        if (minutes <= 0) return 0;
        return minutes > MaxCustomMinutes ? MaxCustomMinutes : minutes;
    }

    public static bool TryParseMinutes(string text, out int minutes, out string error)
    {
        minutes = 0;
        error = "";
        var trimmed = (text ?? "").Trim();
        if (trimmed.Length == 0 || trimmed == "0")
        {
            minutes = 0;
            return true;
        }

        int value;
        if (!int.TryParse(trimmed, out value))
        {
            error = "请输入 0（不限制）或 1–" + MaxCustomMinutes + " 之间的整数分钟数。";
            return false;
        }
        if (value < 0 || value > MaxCustomMinutes)
        {
            error = "时长上限需在 0（不限制）到 " + MaxCustomMinutes + " 分钟之间。";
            return false;
        }

        minutes = value;
        return true;
    }

    /// <summary>判断某条点歌是否受单曲时长上限约束。默认歌单永远豁免。</summary>
    public static bool ShouldEnforce(
        int limitMinutes,
        bool isDefaultPlaylist,
        bool isSuperChat,
        bool isLocalTest,
        bool applyToSuperChat,
        bool applyToLocalTest)
    {
        if (limitMinutes <= 0) return false;
        if (isDefaultPlaylist) return false;
        if (isSuperChat) return applyToSuperChat;
        if (isLocalTest) return applyToLocalTest;
        return true;
    }

    /// <summary>
    /// 预览阶段是否属于“时长精确、可安全提前出队”的请求：网易云精确 ID / BV / 显式本地 / 纯本地模式或本地优先 Auto。
    /// 在线优先（LocalMode=0）的 Auto/平台关键词预览可能回退本地兜底、正式解析却优先在线，严禁按预览不可逆删除。
    /// </summary>
    public static bool ShouldPreviewRemoveForDuration(
        bool isIdRequest,
        bool isVideoRequest,
        bool isExplicitLocalSource,
        bool isAutoSource,
        int localMode,
        bool hasPreviewLocalPath)
    {
        if (isIdRequest || isVideoRequest) return true;
        if (!hasPreviewLocalPath) return false;
        return isExplicitLocalSource || localMode == 2 || (localMode == 1 && isAutoSource);
    }

    /// <summary>
    /// 只读查看历史/前进栈中第一条允许播放的项，绝不修改列表：popCount 返回若日后确认提交时应从栈顶弹出的数量
    /// （找到目标时为上方被跳过的不可用项数 + 1；全部不可用返回 default(T) 且 popCount = stack.Count）。
    /// 用于「先只读预选 + 后台重解析/终检 + 全部通过后在同一同步块 CommitRemoveTop 提交」的两阶段状态机，早退/取消栈零变化。
    /// </summary>
    public static T PeekFirstAllowedFromTop<T>(IList<T> stack, Func<T, bool> isBlocked, out int popCount)
    {
        popCount = 0;
        if (stack == null || isBlocked == null) return default(T);
        for (var i = stack.Count - 1; i >= 0; i--)
        {
            popCount++;
            var item = stack[i];
            bool blocked;
            try { blocked = isBlocked(item); }
            catch { blocked = true; }
            if (!blocked) return item;
        }
        return default(T);
    }

    /// <summary>两阶段提交的栈变更步骤：仅在上层确认本次起播通过后调用，从列表尾部（栈顶）移除 popCount 项。</summary>
    public static void CommitRemoveTop<T>(List<T> stack, int popCount)
    {
        if (stack == null || popCount <= 0) return;
        for (var i = 0; i < popCount && stack.Count > 0; i++)
            stack.RemoveAt(stack.Count - 1);
    }

    /// <summary>
    /// 带目标引用校验的栈提交：只有栈顶第 popCount 个元素仍引用相等（预选与提交间栈未被改动）才按 popCount 弹出尾部；
    /// 否则只按引用移除 target 本身（找不到则一个也不删），保证任何外部清栈/改栈下都不会误弹其它历史项。
    /// </summary>
    public static void CommitRemoveTarget<T>(List<T> stack, T target, int popCount) where T : class
    {
        if (stack == null || target == null) return;
        if (popCount > 0 && stack.Count >= popCount && ReferenceEquals(stack[stack.Count - popCount], target))
        {
            CommitRemoveTop(stack, popCount);
            return;
        }
        var idx = stack.LastIndexOf(target);
        if (idx >= 0) stack.RemoveAt(idx);
    }

    /// <summary>队列项是否应被时长上限整首拒播（热更新续播保护 SkipDurationCheck 优先豁免）。</summary>
    public static bool ShouldBlockQueueItem(
        int limitMinutes,
        bool skipDurationCheck,
        bool isDefaultPlaylist,
        bool isSuperChat,
        bool isLocalTest,
        bool applyToSuperChat,
        bool applyToLocalTest,
        TimeSpan duration)
    {
        if (skipDurationCheck) return false;
        return ShouldEnforce(limitMinutes, isDefaultPlaylist, isSuperChat, isLocalTest, applyToSuperChat, applyToLocalTest) &&
               IsExceeded(duration, limitMinutes);
    }

    /// <summary>未知时长（&lt;= 0）不拦截，避免误杀未返回时长的曲目。</summary>
    public static bool IsExceeded(TimeSpan songDuration, int limitMinutes)
    {
        var limit = ClampMinutes(limitMinutes);
        if (limit <= 0) return false;
        if (songDuration <= TimeSpan.Zero) return false;
        return songDuration > TimeSpan.FromMinutes(limit);
    }

    public static string FormatDuration(TimeSpan d)
    {
        if (d < TimeSpan.Zero) d = TimeSpan.Zero;
        // 向上取整：8:00.5 超过 8 分钟上限时显示 8:01，绝不出现“8:00 超过 8 分钟”的歧义
        var totalSeconds = (int)Math.Ceiling(d.TotalSeconds);
        var h = totalSeconds / 3600;
        var m = (totalSeconds % 3600) / 60;
        var s = totalSeconds % 60;
        return h > 0
            ? string.Format("{0}:{1:D2}:{2:D2}", h, m, s)
            : string.Format("{0}:{1:D2}", m, s);
    }

    public static string FormatRejectMessage(string title, TimeSpan songDuration, int limitMinutes)
    {
        var clean = (title ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        while (clean.Contains("  ")) clean = clean.Replace("  ", " ");
        if (clean.Length == 0) clean = "该曲目";
        if (clean.Length > 36) clean = clean.Substring(0, 36) + "…";
        var limit = ClampMinutes(limitMinutes);
        return "超过单曲时长上限 " + limit + " 分钟（本曲 " + FormatDuration(songDuration) + "，整首不播，自动下一首）：「" + clean + "」";
    }
}
