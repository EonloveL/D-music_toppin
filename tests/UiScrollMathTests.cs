namespace MusicToppin.Tests
{
    internal static class UiScrollMathTests
    {
        public static void Run()
        {
            TestRun.Section("自绘滚动条数学");

            var none = UiScrollMath.ComputeThumb(5, 10, 0, 200, 24);
            TestRun.Check(!none.Needed, "内容不足一页时不显示滚动条");

            var empty = UiScrollMath.ComputeThumb(0, 10, 0, 200, 24);
            TestRun.Check(!empty.Needed, "空列表不显示滚动条");

            var exact = UiScrollMath.ComputeThumb(10, 10, 0, 200, 24);
            TestRun.Check(!exact.Needed, "刚好一页时不显示滚动条");

            var top = UiScrollMath.ComputeThumb(40, 10, 0, 200, 24);
            TestRun.Check(top.Needed, "超出可视范围显示滚动条");
            TestRun.Check(top.ThumbTop == 0, "顶部时滑块贴顶");
            TestRun.Check(top.ThumbHeight == 50, "滑块高度按比例 10/40*200=50");
            TestRun.Check(top.MaxTopIndex == 30, "最大 TopIndex=40-10=30");

            var bottom = UiScrollMath.ComputeThumb(40, 10, 30, 200, 24);
            TestRun.Check(bottom.ThumbTop == 150, "到底部时滑块贴底 200-50=150");

            var mid = UiScrollMath.ComputeThumb(40, 10, 15, 200, 24);
            TestRun.Check(mid.ThumbTop == 75, "中间位置滑块居中");

            var over = UiScrollMath.ComputeThumb(40, 10, 999, 200, 24);
            TestRun.Check(over.ThumbTop == 150, "超界 topIndex 自动夹到底部");

            var neg = UiScrollMath.ComputeThumb(40, 10, -5, 200, 24);
            TestRun.Check(neg.ThumbTop == 0, "负 topIndex 自动夹到顶部");

            var tiny = UiScrollMath.ComputeThumb(1000, 10, 500, 200, 24);
            TestRun.Check(tiny.ThumbHeight == 24, "超长列表滑块不低于最小高度");

            TestRun.Check(UiScrollMath.TopIndexFromThumbTop(-10, 200, 50, 40, 10) == 0, "拖出顶部夹到 0");
            TestRun.Check(UiScrollMath.TopIndexFromThumbTop(999, 200, 50, 40, 10) == 30, "拖出底部夹到 30");
            TestRun.Check(UiScrollMath.TopIndexFromThumbTop(75, 200, 50, 40, 10) == 15, "拖到中点对应 15");

            TestRun.Check(UiScrollMath.PageDelta(0, 10, 40, 1) == 9, "向下翻页按可视行减一推进");
            TestRun.Check(UiScrollMath.PageDelta(3, 10, 40, -1) == 0, "向上翻页夹到 0");
            TestRun.Check(UiScrollMath.PageDelta(28, 10, 40, 1) == 30, "向下翻页夹到末尾");
        }
    }
}
