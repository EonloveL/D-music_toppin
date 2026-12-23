using System;

namespace MusicToppin;

internal enum TrayClickAction
{
    None = 0,
    OpenAfterDelay = 1,
    ClosePanel = 2,
    ToggleHud = 3
}

/// <summary>
/// 托盘左键单击/双击纯状态判断（不依赖 Timer/WinForms，便于离线单元测试）：
/// - 第二次按下会停掉第一击延迟定时器，双击只触发 ToggleHud，不闪开面板；
/// - 本次按下时已打开面板（或按下前后极短时间内因点击托盘失焦关闭）属于「关闭」，绝不重开。
/// </summary>
internal sealed class TrayClickState
{
    private bool _panelOpenAtMouseDown;
    private DateTime _lastLeftDownUtc = DateTime.MinValue;
    private DateTime _lastDeactivateCloseUtc = DateTime.MinValue;

    public TrayClickAction OnMouseDown(bool panelOpen, DateTime utcNow)
    {
        _lastLeftDownUtc = utcNow;
        _panelOpenAtMouseDown = panelOpen;
        return panelOpen ? TrayClickAction.ClosePanel : TrayClickAction.None;
    }

    public void OnPanelClosed(bool byDeactivate, DateTime utcNow)
    {
        if (byDeactivate) _lastDeactivateCloseUtc = utcNow;
    }

    public TrayClickAction OnMouseClick(bool panelOpenNow, DateTime utcNow)
    {
        var recentDeactivateAroundDown =
            _lastDeactivateCloseUtc != DateTime.MinValue && _lastLeftDownUtc != DateTime.MinValue &&
            (utcNow - _lastDeactivateCloseUtc).TotalMilliseconds <= 800 &&
            Math.Abs((_lastLeftDownUtc - _lastDeactivateCloseUtc).TotalMilliseconds) <= 120;

        var isCloseClick = _panelOpenAtMouseDown || recentDeactivateAroundDown || panelOpenNow;
        _panelOpenAtMouseDown = false;
        if (isCloseClick) return panelOpenNow ? TrayClickAction.ClosePanel : TrayClickAction.None;
        return TrayClickAction.OpenAfterDelay;
    }

    public TrayClickAction OnDoubleClick()
    {
        _panelOpenAtMouseDown = false;
        return TrayClickAction.ToggleHud;
    }
}
