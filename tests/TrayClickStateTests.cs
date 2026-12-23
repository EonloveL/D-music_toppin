using System;

namespace MusicToppin.Tests
{
    /// <summary>托盘单击/双击纯状态机测试（离线、无 UI 副作用）。</summary>
    internal static class TrayClickStateTests
    {
        public static void Run()
        {
            TestRun.Section("托盘单击/双击状态机");

            var t0 = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);

            // 1. 单击托盘且面板未开：MouseClick 请求延迟打开
            var s = new TrayClickState();
            TestRun.Check(s.OnMouseDown(false, t0) == TrayClickAction.None, "面板未开按下无立即动作");
            TestRun.Check(s.OnMouseClick(false, t0.AddMilliseconds(80)) == TrayClickAction.OpenAfterDelay, "面板未开单击请求延迟打开");

            // 2. 双击完整事件序列（含 300ms 慢双击，Timer 间隔 = DoubleClickTime+40 尚未到点）：双击后第二次 MouseDown 不再触发任何打开/关闭动作
            s = new TrayClickState();
            s.OnMouseDown(false, t0);
            var cFirst = s.OnMouseClick(false, t0.AddMilliseconds(50));
            var d = s.OnDoubleClick(); // 300ms 时触发 DoubleClick，外层先 StopTrayClickTimer
            var downAfterDbl = s.OnMouseDown(false, t0.AddMilliseconds(290)); // WinForms NotifyIcon 实测 DoubleClick 后接第二次 MouseDown
            TestRun.Check(cFirst == TrayClickAction.OpenAfterDelay && d == TrayClickAction.ToggleHud && downAfterDbl == TrayClickAction.None,
                "快/慢双击只返回一次切换浮窗，延迟取消后不重开面板");

            // 3. 双击后面板初始是开着的：第二次点击先关面板再切一次浮窗
            s = new TrayClickState();
            s.OnMouseDown(true, t0);
            var closeFirst = s.OnMouseClick(false, t0.AddMilliseconds(70));
            var dblWithOpen = s.OnDoubleClick();
            TestRun.Check(closeFirst != TrayClickAction.OpenAfterDelay && dblWithOpen == TrayClickAction.ToggleHud,
                "面板开着双击先关面板且不重新打开");

            // 4. 单击关闭面板（MouseDown 时已开着）：关闭后抬起 MouseClick 不重开
            s = new TrayClickState();
            var downClose = s.OnMouseDown(true, t0);
            s.OnPanelClosed(false, t0.AddMilliseconds(5));
            var clickAfterClose = s.OnMouseClick(false, t0.AddMilliseconds(110));
            TestRun.Check(downClose == TrayClickAction.ClosePanel && clickAfterClose != TrayClickAction.OpenAfterDelay,
                "面板开着单击托盘后关闭且不重开（MouseDown 分支）");

            // 5. 单击关闭面板（OnDeactivate 先于 NotifyIcon.MouseDown 关闭面板）
            s = new TrayClickState();
            s.OnPanelClosed(true, t0.AddMilliseconds(1));
            s.OnMouseDown(false, t0.AddMilliseconds(5));
            var clickAfterDeactivate = s.OnMouseClick(false, t0.AddMilliseconds(95));
            TestRun.Check(clickAfterDeactivate != TrayClickAction.OpenAfterDelay, "失焦先关闭再 MouseClick 也不重开");

            // 6. 用户先在别处点导致面板失焦关闭，隔一会再点托盘打开：不应被吞
            s = new TrayClickState();
            s.OnPanelClosed(true, t0);
            s.OnMouseDown(false, t0.AddMilliseconds(350));
            var openAgain = s.OnMouseClick(false, t0.AddMilliseconds(430));
            TestRun.Check(openAgain == TrayClickAction.OpenAfterDelay, "点别处关面板 350ms 后再点托盘可正常打开");

            // 7. 无 MouseDown 的合成点击（面板开着）也应关闭而非重开
            s = new TrayClickState();
            TestRun.Check(s.OnMouseClick(true, t0) == TrayClickAction.ClosePanel, "合成点击在面板开着时执行关闭");
        }
    }
}
