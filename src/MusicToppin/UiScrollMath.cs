using System;

namespace MusicToppin;

/// <summary>自绘纵向滚动条滑块几何结果。</summary>
internal struct ScrollThumbMetrics
{
    public bool Needed;
    public int ThumbTop;
    public int ThumbHeight;
    public int MaxTopIndex;
}

/// <summary>
/// 自绘纵向滚动条纯数学计算（无 WinForms 依赖，便于独立单元测试）。
/// </summary>
internal static class UiScrollMath
{
    public static ScrollThumbMetrics ComputeThumb(
        int totalItems,
        int visibleItems,
        int topIndex,
        int trackHeight,
        int minThumbHeight)
    {
        var result = new ScrollThumbMetrics();
        if (totalItems <= 0 || visibleItems <= 0 || trackHeight <= 0) return result;
        if (totalItems <= visibleItems) return result;

        var maxTop = totalItems - visibleItems;
        var clampedTop = topIndex;
        if (clampedTop < 0) clampedTop = 0;
        if (clampedTop > maxTop) clampedTop = maxTop;

        var minH = Math.Max(8, Math.Min(minThumbHeight, trackHeight));
        var rawH = (int)Math.Round(trackHeight * ((double)visibleItems / totalItems));
        var thumbH = Math.Max(minH, Math.Min(trackHeight, rawH));
        var travel = Math.Max(0, trackHeight - thumbH);
        var thumbTop = travel == 0 ? 0 : (int)Math.Round(travel * ((double)clampedTop / maxTop));
        if (thumbTop < 0) thumbTop = 0;
        if (thumbTop > travel) thumbTop = travel;

        result.Needed = true;
        result.ThumbTop = thumbTop;
        result.ThumbHeight = thumbH;
        result.MaxTopIndex = maxTop;
        return result;
    }

    public static int TopIndexFromThumbTop(
        int thumbTop,
        int trackHeight,
        int thumbHeight,
        int totalItems,
        int visibleItems)
    {
        if (totalItems <= visibleItems || visibleItems <= 0) return 0;
        var maxTop = totalItems - visibleItems;
        var travel = Math.Max(0, trackHeight - thumbHeight);
        if (travel <= 0) return 0;

        var clamped = thumbTop;
        if (clamped < 0) clamped = 0;
        if (clamped > travel) clamped = travel;

        var index = (int)Math.Round(((double)clamped / travel) * maxTop);
        if (index < 0) return 0;
        if (index > maxTop) return maxTop;
        return index;
    }

    public static int PageDelta(int currentTop, int visibleItems, int totalItems, int direction)
    {
        if (totalItems <= visibleItems || visibleItems <= 0) return 0;
        var step = Math.Max(1, visibleItems - 1);
        var target = currentTop + (direction < 0 ? -step : step);
        var maxTop = totalItems - visibleItems;
        if (target < 0) target = 0;
        if (target > maxTop) target = maxTop;
        return target;
    }
}
