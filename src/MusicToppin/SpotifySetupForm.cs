using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MusicToppin;

/// <summary>Spotify 设置：填 Client ID、走浏览器 PKCE 授权、查看账号类型。</summary>
internal sealed class SpotifySetupForm : Form
{
    private readonly SpotifyClient _client;
    private readonly Action<string, string> _persist;
    private readonly TextBox _clientId;
    private readonly Label _status;

    public SpotifySetupForm(SpotifyClient client, string clientId, Action<string, string> persist)
    {
        _client = client;
        _persist = persist;

        Text = "Spotify 点歌设置 · Music Toppin";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(576, 354);
        TopMost = true;
        UiTheme.ApplyForm(this);

        var header = UiTheme.MakeHeader("Spotify 点歌设置", "通过 Spotify Developer App PKCE 授权（控制播放需要 Premium）", 66);

        var helpCard = new UiCard
        {
            Location = new Point(20, 80),
            Size = new Size(536, 76)
        };
        var help = new Label
        {
            Text = "1. 在 https://developer.spotify.com/dashboard 创建 App\n" +
                   "2. 把 Redirect URI 填成：" + SpotifyClient.RedirectUri + "\n" +
                   "3. 把该 App 的 Client ID 填到下面，点「保存并登录」",
            AutoSize = false,
            Location = new Point(14, 11),
            Size = new Size(508, 56),
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent
        };
        helpCard.Controls.Add(help);

        var label = new Label
        {
            Text = "Client ID",
            AutoSize = true,
            Location = new Point(22, 176),
            ForeColor = UiTheme.TextSecondary
        };

        _clientId = new TextBox
        {
            Text = clientId ?? "",
            Font = new Font("Consolas", 9.5f)
        };
        var inputHost = UiTheme.WrapInput(_clientId, new Point(96, 168), 460, 34);

        var login = UiTheme.MakeButton("保存并登录", UiButtonKind.Primary, new Size(118, 34), new Point(96, 214));
        var check = UiTheme.MakeButton("检查状态", UiButtonKind.Secondary, new Size(100, 34), new Point(224, 214));
        var logout = UiTheme.MakeButton("退出登录", UiButtonKind.Danger, new Size(100, 34), new Point(334, 214));
        var close = UiTheme.MakeButton("关闭", UiButtonKind.Secondary, new Size(112, 34), new Point(444, 214));
        close.DialogResult = DialogResult.OK;

        AcceptButton = login;
        CancelButton = close;

        var statusCard = new UiCard
        {
            Location = new Point(20, 264),
            Size = new Size(536, 72)
        };
        _status = new Label
        {
            Text = "未登录",
            Location = new Point(14, 10),
            Size = new Size(508, 52),
            ForeColor = UiTheme.TextSecondary,
            BackColor = Color.Transparent
        };
        statusCard.Controls.Add(_status);

        Controls.AddRange(new Control[] { helpCard, label, inputHost, login, check, logout, close, statusCard, header });

        login.Click += async (_, _) => await LoginAsync();
        check.Click += async (_, _) => await CheckAsync();
        logout.Click += (_, _) =>
        {
            _client.Logout();
            _persist(_clientId.Text.Trim(), "");
            _status.Text = "已退出登录。";
            _status.ForeColor = UiTheme.TextSecondary;
        };
    }

    private async Task LoginAsync()
    {
        _client.ClientId = _clientId.Text.Trim();
        _persist(_client.ClientId, _client.RefreshToken);
        if (_client.ClientId.Length == 0)
        {
            _status.Text = "请先填写 Client ID。";
            _status.ForeColor = UiTheme.Warning;
            return;
        }

        _status.Text = "已打开浏览器，请在 Spotify 页面完成授权…";
        _status.ForeColor = UiTheme.TextSecondary;
        var error = await _client.LoginAsync(_client.ClientId);
        if (error.Length > 0)
        {
            _status.Text = error;
            _status.ForeColor = UiTheme.Danger;
            return;
        }

        _persist(_client.ClientId, _client.RefreshToken);
        var status = await _client.GetStatusAsync();
        if (status.Error.Length > 0)
        {
            _status.Text = "授权成功，但读取账号状态失败：" + status.Error;
            _status.ForeColor = UiTheme.Warning;
            return;
        }

        _status.Text = status.IsPremium
            ? "已登录：Spotify Premium，可以点歌 / 控制播放。"
            : "已登录：Spotify 非 Premium（" + status.Product + "）。点歌命令会自动降级为外部播放器歌词显示。";
        _status.ForeColor = status.IsPremium ? UiTheme.Success : UiTheme.Warning;
    }

    private async Task CheckAsync()
    {
        _client.ClientId = _clientId.Text.Trim();
        if (!_client.HasLogin)
        {
            _status.Text = "还没有登录 Spotify。";
            _status.ForeColor = UiTheme.TextMuted;
            return;
        }

        var status = await _client.GetStatusAsync();
        if (status.Error.Length > 0)
        {
            _status.Text = status.Error;
            _status.ForeColor = UiTheme.Danger;
            return;
        }

        _status.Text = status.IsPremium
            ? "Spotify 状态：Premium，可以点歌。"
            : "Spotify 状态：" + status.Product + "（非 Premium：只能显示外部歌词，不能控制播放）。";
        _status.ForeColor = status.IsPremium ? UiTheme.Success : UiTheme.Warning;
    }
}
