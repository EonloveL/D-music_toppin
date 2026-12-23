using System.Collections.Generic;
using System.Drawing.Drawing2D;

namespace MusicToppin;

/// <summary>
/// HUD 解锁编辑态时的迷你悬浮工具条。
/// 仅在解锁且桌面浮窗可见时创建，回锁后立即销毁释放；不抢占焦点。
/// </summary>
internal sealed class HudEditToolbar : Form
{
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    private readonly Func<int> _getOpacity;
    private readonly Action<int> _setOpacity;
    private readonly Action _cycleStyle;
    private readonly Action _centerHud;
    private readonly Action _lockHud;
    private readonly Action _onInteract;
    private readonly Label _opacityLabel;
    private readonly List<Font> _ownedFonts = new List<Font>();
    private readonly ToolTip _tip;

    public HudEditToolbar(
        Func<int> getOpacity,
        Action<int> setOpacity,
        Action cycleStyle,
        Action centerHud,
        Action lockHud,
        Action onInteract)
    {
        _getOpacity = getOpacity;
        _setOpacity = setOpacity;
        _cycleStyle = cycleStyle;
        _centerHud = centerHud;
        _lockHud = lockHud;
        _onInteract = onInteract;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        DoubleBuffered = true;
        BackColor = UiTheme.Surface;
        ForeColor = UiTheme.TextPrimary;
        ClientSize = new Size(304, 38);
        _tip = UiTheme.CreateToolTip();

        var lockBtn = UiTheme.MakeButton("🔒 回锁", UiButtonKind.Primary, new Size(68, 26), new Point(9, 6));
        SetButtonFont(lockBtn, 8.2f);
        lockBtn.Click += (_, _) => { Touch(); _lockHud?.Invoke(); };
        _tip.SetToolTip(lockBtn, "锁定浮窗并恢复鼠标穿透");

        var styleBtn = UiTheme.MakeButton("样式", UiButtonKind.Secondary, new Size(52, 26), new Point(83, 6));
        SetButtonFont(styleBtn, 8.2f);
        styleBtn.Click += (_, _) => { Touch(); _cycleStyle?.Invoke(); };
        _tip.SetToolTip(styleBtn, "切换下一种浮窗样式");

        var minusBtn = UiTheme.MakeButton("−", UiButtonKind.Secondary, new Size(28, 26), new Point(141, 6));
        SetButtonFont(minusBtn, 9.5f, FontStyle.Bold);
        minusBtn.Click += (_, _) => AdjustOpacity(-10);
        _tip.SetToolTip(minusBtn, "背景透明度 −10%");

        _opacityLabel = new Label
        {
            Text = "95%",
            Font = OwnedFont("Consolas", 8.5f, FontStyle.Bold),
            ForeColor = UiTheme.TextPrimary,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(171, 6),
            Size = new Size(38, 26)
        };

        var plusBtn = UiTheme.MakeButton("+", UiButtonKind.Secondary, new Size(28, 26), new Point(211, 6));
        SetButtonFont(plusBtn, 9.5f, FontStyle.Bold);
        plusBtn.Click += (_, _) => AdjustOpacity(10);
        _tip.SetToolTip(plusBtn, "背景透明度 +10%");

        var centerBtn = UiTheme.MakeButton("居中", UiButtonKind.Secondary, new Size(50, 26), new Point(245, 6));
        SetButtonFont(centerBtn, 8.2f);
        centerBtn.Click += (_, _) => { Touch(); _centerHud?.Invoke(); };
        _tip.SetToolTip(centerBtn, "将浮窗移至屏幕居中");

        Controls.AddRange(new Control[] { lockBtn, styleBtn, minusBtn, _opacityLabel, plusBtn, centerBtn });
        foreach (Control c in Controls)
        {
            c.MouseEnter += (_, _) => Touch();
        }

        UiTheme.ApplyWindowChrome(this);
        RefreshOpacity();
    }

    private Font OwnedFont(string family, float size, FontStyle style = FontStyle.Regular)
    {
        var f = new Font(family, size, style);
        _ownedFonts.Add(f);
        return f;
    }

    private void SetButtonFont(UiButton button, float size, FontStyle style = FontStyle.Regular)
    {
        if (button == null) return;
        var old = button.Font;
        var f = OwnedFont("Microsoft YaHei UI", size, style);
        button.Font = f;
        if (old != null && !ReferenceEquals(old, f) && !ReferenceEquals(old, Font) && !ReferenceEquals(old, Control.DefaultFont))
        {
            try { old.Dispose(); } catch { }
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            try { _tip?.Dispose(); } catch { }
            foreach (var f in _ownedFonts)
            {
                try { f.Dispose(); } catch { }
            }
            _ownedFonts.Clear();
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        Touch();
        base.OnMouseEnter(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(UiTheme.Surface);

        var stripeW = Math.Max(3f, 3f * DeviceDpi / 96f);
        using var accent = new SolidBrush(UiTheme.Accent);
        g.FillRectangle(accent, 0, 0, stripeW, Height);

        using var border = new Pen(UiTheme.Border, 1f);
        g.DrawRectangle(border, 0.5f, 0.5f, Width - 1f, Height - 1f);
    }

    private void Touch()
    {
        _onInteract?.Invoke();
    }

    private void AdjustOpacity(int delta)
    {
        Touch();
        var current = _getOpacity != null ? _getOpacity() : 96;
        var next = Math.Max(10, Math.Min(100, current + delta));
        _setOpacity?.Invoke(next);
        _opacityLabel.Text = next + "%";
    }

    public void RefreshOpacity()
    {
        if (IsDisposed) return;
        var current = _getOpacity != null ? _getOpacity() : 96;
        _opacityLabel.Text = current + "%";
    }

    public void PositionNear(Rectangle hudBounds)
    {
        if (IsDisposed) return;
        var wa = Screen.FromRectangle(hudBounds).WorkingArea;
        var gap = (int)Math.Round(8 * DeviceDpi / 96.0);
        var x = hudBounds.Left + (hudBounds.Width - Width) / 2;
        var y = hudBounds.Top - Height - gap;
        if (y < wa.Top) y = hudBounds.Bottom + gap;
        if (y + Height > wa.Bottom) y = Math.Max(wa.Top, wa.Bottom - Height);
        if (x < wa.Left) x = wa.Left;
        if (x + Width > wa.Right) x = Math.Max(wa.Left, wa.Right - Width);
        Location = new Point(x, y);
    }
}
