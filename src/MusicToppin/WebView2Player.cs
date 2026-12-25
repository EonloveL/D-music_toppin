using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MusicToppin;

internal sealed class PlaybackState
{
    public bool Playing;
    public bool Ended;
    public TimeSpan Position;
    public TimeSpan Duration;
}

internal sealed class AudioOutputDevice
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>设备真实名称（重名时 Name 会加序号，匹配设备要用这个）。</summary>
    public string MatchName { get; set; } = "";

    public override string ToString()
    {
        return Name ?? "";
    }
}

/// <summary>
/// 用隐藏的 WebView2 当音频宿主：Chromium 能直接播 B 站 DASH(fMP4) 音频，
/// 并且可以通过 WebResourceRequested 注入 Referer，绕过热链保护。
/// 窗口放在屏幕外，不打扰用户，也不出现在任务栏。
/// </summary>
internal sealed class WebView2Player : IDisposable
{
    private const string Html = PlayerAudioPage.Html;

    internal static string HtmlForTests => Html;

    private static readonly Regex StateRegex = new Regex(
        "\"t\":([0-9.]+).*?\"d\":([0-9.]+).*?\"p\":(true|false).*?\"e\":(-?\\d+).*?\"ended\":(true|false)",
        RegexOptions.Compiled);

    private Form _host;
    private WebView2 _web;
    private System.Windows.Forms.Timer _poll;
    private Task _initTask;
    private bool _ready;
    private bool _backupTried;
    private bool _failureReported;
    private volatile bool _userPaused;
    private ResolvedSong _current;
    private DateTime _lastProgressUtc = DateTime.MinValue;
    private TimeSpan _lastPosition;
    private Task _stopTask;
    private int _playToken;
    private int _lastStopToken;
    private int _lastPlayToken;
    private bool _polling;
    private readonly object _gate = new object();
    private readonly object _tokenSync = new object();
    private readonly SemaphoreSlim _playGate = new SemaphoreSlim(1, 1);
    private readonly SemaphoreSlim _sinkGate = new SemaphoreSlim(1, 1);

    public event Action<PlaybackState> StateChanged;
    public event Action<string> Failed;
    /// <summary>输出设备切换失败（设备被拔掉/ID 失效/WebView2 不支持）。</summary>
    public event Action<string> SinkFailed;
    /// <summary>非致命降级提示（如均衡输出设备路由不可用时本首回退原声），不触发设备配置清除。</summary>
    public event Action<string> Notice;

    public ResolvedSong Current
    {
        get { return _current; }
    }

    public bool IsReady
    {
        get { return _ready; }
    }

    public bool IsUserPaused
    {
        get { return _userPaused; }
    }

    /// <summary>音量 0..2（默认 0.6；大于 1.0 时走 Web Audio 软件增益并经软限幅保护）。</summary>
    public float Volume { get; set; } = 0.6f;

    /// <summary>响度均衡开关（默认关闭；开启后通过受限同源代理 + Web Audio 动态压限处理）。</summary>
    public bool LoudnessNormalize { get; set; }

    private string _activeBackupPlayUrl = "";
    private bool _activeUseNorm;
    private bool _activeCompOn;
    private double _currentStartPositionSeconds;
    private bool _currentStartPaused;
    private int _volumeRouteEpoch;

    /// <summary>
    /// Chromium 的输出设备 id（空 = 跟随系统默认）。选虚拟声卡（如 CABLE Input）后，
    /// 点歌声音只进直播/OBS，不影响本机扬声器。设备 id 由 <see cref="ListAudioOutputsAsync"/> 获取。
    /// </summary>
    public string OutputDeviceId { get; set; } = "";

    /// <summary>
    /// 设备名。Chromium 的 deviceId 会随页面 origin（端口）变化，重启后旧 id 可能失效；
    /// 保留名字用于按名字重新匹配当前 id。
    /// </summary>
    public string OutputDeviceName { get; set; } = "";

    private bool _sinkWarned;
    private volatile bool _playTransitioning;
    private volatile bool _normSinkUnsupported;
    private string _lastSinkError = "";
    private PlayerPageServer _pageServer;
    private string _playerOrigin = "";
    private volatile bool _disposed;

    public async Task EnsureReadyAsync()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(WebView2Player));
        if (_ready) return;

        // 同时来两次播放请求时共用同一个初始化任务，避免重复创建窗口
        if (_initTask == null) _initTask = InitializeAsync();
        try
        {
            await _initTask;
            if (_disposed) throw new ObjectDisposedException(nameof(WebView2Player));
        }
        catch
        {
            _initTask = null;   // 失败可重试（比如用户刚装好 WebView2 运行时）
            throw;
        }
    }

    private async Task InitializeAsync()
    {
        try
        {
            _host = new Form
            {
                FormBorderStyle = FormBorderStyle.None,
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-32000, -32000),
                Size = new Size(2, 2),
                Text = "Music Toppin Player"
            };

            _web = new WebView2 { Dock = DockStyle.Fill };
            _host.Controls.Add(_web);
            _host.Show();

            var dataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MusicToppin", "WebView2");
            var options = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            var environment = await CoreWebView2Environment.CreateAsync(null, dataDir, options);
            await _web.EnsureCoreWebView2Async(environment);

            var core = _web.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDevToolsEnabled = false;

            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += OnWebResourceRequested;

            // 设备枚举（navigator.mediaDevices）只在安全上下文可用。
            // 用 127.0.0.1 的本地 HTTP 页：localhost 属于安全上下文，同时不会像 https 页面
            // 那样把网易云等 http:// 音频当混合内容拦截。
            if (_disposed) throw new ObjectDisposedException(nameof(WebView2Player));

            _pageServer = new PlayerPageServer(Html);
            if (_disposed)
            {
                _pageServer.Dispose();
                _pageServer = null;
                throw new ObjectDisposedException(nameof(WebView2Player));
            }
            _playerOrigin = _pageServer.Origin;

            var navigated = new TaskCompletionSource<bool>();
            EventHandler<CoreWebView2NavigationCompletedEventArgs> onNav =
                (_, e) => navigated.TrySetResult(e.IsSuccess);
            core.NavigationCompleted += onNav;
            core.Navigate(_pageServer.Url);
            var done = await Task.WhenAny(navigated.Task, Task.Delay(5000));
            core.NavigationCompleted -= onNav;
            if (done != navigated.Task || !navigated.Task.Result)
            {
                throw new InvalidOperationException("播放页加载失败");
            }
            if (_disposed)
            {
                try { _pageServer?.Dispose(); } catch { }
                _pageServer = null;
                return;
            }

            _poll = new System.Windows.Forms.Timer { Interval = 500 };
            _poll.Tick += (_, _) => PollState();

            _ready = true;
        }
        catch (Exception ex)
        {
            Logger.Write("webview2 init: " + ex.Message);

            // 初始化失败要把已创建的隐藏窗口/控件/本地服务清掉，否则每次重试都会多一个
            try { _pageServer?.Dispose(); } catch { }
            _pageServer = null;
            try { _web?.Dispose(); } catch { }
            try { if (_host != null) { _host.Close(); _host.Dispose(); } } catch { }
            _web = null;
            _host = null;
            _ready = false;

            throw new InvalidOperationException(
                "需要 WebView2 运行时（Windows 11 自带；Windows 10 请安装 Edge WebView2 Runtime）。\n" + ex.Message, ex);
        }
    }

    private void OnWebResourceRequested(object sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        try
        {
            var uri = e.Request.Uri ?? "";
            if (uri.IndexOf("bilivideo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                uri.IndexOf("bilibili.com", StringComparison.OrdinalIgnoreCase) >= 0 ||
                uri.IndexOf("mountaintoys", StringComparison.OrdinalIgnoreCase) >= 0 ||
                uri.IndexOf("hdslb", StringComparison.OrdinalIgnoreCase) >= 0 ||
                uri.IndexOf("akamaized", StringComparison.OrdinalIgnoreCase) >= 0 ||
                uri.IndexOf("szbdyd.com", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                e.Request.Headers.SetHeader("Referer", "https://www.bilibili.com");
                e.Request.Headers.SetHeader("Origin", "https://www.bilibili.com");
            }
            else if (uri.IndexOf("music.126.net", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // 网易云 CDN：实测不校验 Referer，但带上更稳
                e.Request.Headers.SetHeader("Referer", "https://music.163.com/");
            }
        }
        catch { }
    }

    public async Task PlayAsync(ResolvedSong song)
    {
        await PlayInternalAsync(song, null, null, 0, 0, false);
    }

    /// <summary>
    /// 内部起播：支持只覆盖流 URL（保持原 song 对象引用不变）、期望 token 原子守卫（防延迟刷新重播盖过停止/新曲），
    /// 以及跨路由调音量时的进度/暂停态保留（startPositionSeconds / startPaused）。
    /// </summary>
    private async Task PlayInternalAsync(ResolvedSong song, string overridePlayUrl, string overrideBackupUrl, int expectedToken,
        double startPositionSeconds = 0, bool startPaused = false)
    {
        var primary = string.IsNullOrWhiteSpace(overridePlayUrl) ? (song != null ? song.AudioUrl : null) : overridePlayUrl;
        if (song == null || string.IsNullOrWhiteSpace(primary)) return;

        // 串行化起播：避免两次 PlayAsync 的 playAudio 交错执行，后发的旧歌盖住新歌。
        await _playGate.WaitAsync();
        try
        {
            await PlayCoreAsync(song, overridePlayUrl, overrideBackupUrl, expectedToken, startPositionSeconds, startPaused);
        }
        finally
        {
            _playGate.Release();
        }
    }

    private async Task PlayCoreAsync(ResolvedSong song, string overridePlayUrl = null, string overrideBackupUrl = null, int expectedToken = 0,
        double startPositionSeconds = 0, bool startPaused = false)
    {
        int token;
        lock (_tokenSync)
        {
            // 延迟刷新重播携带 expectedToken：与 StopAsync 的 token 递增在同一把锁内原子比较+递增，无时间窗
            if (expectedToken != 0 && !PlayerAudioRouting.CanResumeRefreshRewind(expectedToken, Volatile.Read(ref _playToken)))
                return;
            token = Interlocked.Increment(ref _playToken);
            Volatile.Write(ref _lastPlayToken, token);
            _playTransitioning = true;
        }
        try
        {
            // 等上一次 StopAsync 真正执行完 stopAudio，避免旧脚本把新歌停掉
            var stopTask = _stopTask;
            if (stopTask != null)
            {
                try { await stopTask; } catch { }
            }

            if (token != Volatile.Read(ref _playToken)) return;

            await EnsureReadyAsync();
            if (token != Volatile.Read(ref _playToken)) return;

            _poll.Stop();
            // 准备新歌期间与基线一致令 Current=null：不在过渡期伪装旧歌为当前可暂停/可重播项；控制方法另有 _playTransitioning 双保险
            _current = null;
            _backupTried = false;
            _failureReported = false;
            _currentStartPositionSeconds = Math.Max(0, startPositionSeconds);
            _currentStartPaused = startPaused;
            // 注意：此处不提前改 _userPaused，留到 playAudio 完成且 token 校验通过后再置最终暂停态

            var playUrl = string.IsNullOrWhiteSpace(overridePlayUrl) ? song.AudioUrl : overridePlayUrl;
            var backupUrl = overrideBackupUrl ?? (song.BackupUrl ?? "");
            var useNorm = false;
            var wantComp = LoudnessNormalize;
            var wantWebAudio = PlayerAudioRouting.NeedsWebAudioPath(LoudnessNormalize, Volume);
            if (wantWebAudio && _pageServer != null && !_normSinkUnsupported)
            {
                var graphOk = await EnsureLoudnessGraphAsync();
                if (token != Volatile.Read(ref _playToken)) return;
                if (graphOk)
                {
                    _pageServer.ClearAudioUrls();
                    string proxied = null;
                    if (!string.IsNullOrEmpty(song.LocalPath))
                        proxied = _pageServer.RegisterLocalFile(song.LocalPath);
                    if (string.IsNullOrEmpty(proxied))
                        proxied = _pageServer.RegisterAudioUrl(playUrl);
                    if (!string.IsNullOrEmpty(proxied))
                    {
                        playUrl = proxied;
                        useNorm = true;
                        if (!string.IsNullOrEmpty(backupUrl))
                        {
                            var proxiedBackup = _pageServer.RegisterAudioUrl(backupUrl);
                            backupUrl = string.IsNullOrEmpty(proxiedBackup) ? "" : proxiedBackup;
                        }
                    }
                }
                if (!useNorm) _pageServer.ClearAudioUrls();
            }
            else if (_pageServer != null)
            {
                _pageServer.ClearAudioUrls();
            }
            _activeBackupPlayUrl = backupUrl;
            _activeUseNorm = useNorm;

            await ApplyVolumeAsync();

            // 均衡路径抑制标志通过参数在 _sinkGate 临界区内传递，绝不跨 await 读写共享字段（防并发 SetOutputDeviceAsync 交错卡死）
            var sinkOk = await ApplySinkAsync(useNorm, suppressFailure: useNorm);
            if (token != Volatile.Read(ref _playToken)) return;

            if (PlayerAudioRouting.ShouldFallbackDirectOnNormSinkFailure(useNorm, sinkOk))
            {
                Logger.Write("loudness sink failed on AudioContext path; fallback to direct element keeping selected device");
                playUrl = string.IsNullOrWhiteSpace(overridePlayUrl) ? song.AudioUrl : overridePlayUrl;
                backupUrl = overrideBackupUrl ?? (song.BackupUrl ?? "");
                useNorm = false;
                _pageServer.ClearAudioUrls();
                _activeBackupPlayUrl = backupUrl;
                _activeUseNorm = false;
                // 用原生 a.setSinkId 播到原选设备；若物理设备本身也失效，原生失败会正常触发 SinkFailed 回退默认
                var directSinkOk = await ApplySinkAsync(false);
                if (token != Volatile.Read(ref _playToken)) return;
                // 仅在原生 sink 确实成功（按原选设备播放）时才发该提示；原生也失败时由 SinkFailed 统一提示回退默认，避免矛盾文案
                if (directSinkOk)
                {
                    var notice = Notice;
                    if (notice != null)
                    {
                        try { notice("响度均衡输出设备路由不可用，本首已回退原声并按原选设备播放"); } catch { }
                    }
                }
            }

            var playRes = await _web.CoreWebView2.ExecuteScriptAsync(
                "playAudio(" + ToJsString(playUrl) + "," + (useNorm ? "true" : "false") + "," + (wantComp ? "true" : "false") + "," +
                _currentStartPositionSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "," +
                (startPaused ? "true" : "false") + ")");
            if (token != Volatile.Read(ref _playToken))
            {
                // 起播期间被停止/切歌：如果最后发生的是「停止」，补一次 stopAudio，
                // 避免已经发出的 playAudio 在停止之后才真正开始出声。
                if (Volatile.Read(ref _lastStopToken) > Volatile.Read(ref _lastPlayToken))
                {
                    try { await _web.CoreWebView2.ExecuteScriptAsync("stopAudio()"); } catch { }
                }
                return;
            }

            // token 校验通过后再提交实际路由与播放状态：与刚执行的 playAudio 保持一致（含换路时的进度/暂停态）
            _activeUseNorm = PlayerAudioRouting.ParsePlayAudioIsNorm(playRes);
            _activeCompOn = _activeUseNorm && wantComp;
            _userPaused = startPaused;
            _current = song;
            _lastProgressUtc = DateTime.UtcNow;
            _lastPosition = TimeSpan.FromSeconds(_currentStartPositionSeconds);
            _poll.Start();
        }
        finally
        {
            _playTransitioning = false;
        }
    }

    public Task StopAsync()
    {
        lock (_tokenSync)
        {
            var token = Interlocked.Increment(ref _playToken);
            Volatile.Write(ref _lastStopToken, token);

            // 先清当前项，避免「停止」的异步收尾把下一首的 Current 抹掉
            _current = null;
            _failureReported = false;
            _userPaused = false;
            _activeUseNorm = false;
            _activeCompOn = false;
            _activeBackupPlayUrl = "";
            _currentStartPositionSeconds = 0;
            _currentStartPaused = false;
        }

        var task = StopCoreAsync();
        _stopTask = task;
        return task;
    }

    public async Task<bool> PauseAsync()
    {
        if (!PlayerAudioRouting.CanControlPlayback(_ready, _playTransitioning, _current != null)) return false;
        if (_userPaused) return true;
        var pauseToken = Volatile.Read(ref _playToken);
        var started = DateTime.UtcNow;
        _lastProgressUtc = started;
        try
        {
            await _web.CoreWebView2.ExecuteScriptAsync("pauseAudio()");
            if (pauseToken != Volatile.Read(ref _playToken) || _playTransitioning) return false;
            _userPaused = true;
            _lastProgressUtc = DateTime.UtcNow;
            return true;
        }
        catch (Exception ex)
        {
            Logger.Write("player pause: " + ex.Message);
            return false;
        }
    }

    public async Task<bool> ResumeAsync()
    {
        if (!PlayerAudioRouting.CanControlPlayback(_ready, _playTransitioning, _current != null)) return false;
        if (!_userPaused) return true;
        var resumeToken = Volatile.Read(ref _playToken);
        try
        {
            await _web.CoreWebView2.ExecuteScriptAsync("resumeAudio()");
            if (resumeToken != Volatile.Read(ref _playToken) || _playTransitioning) return false;
            _userPaused = false;
            _lastProgressUtc = DateTime.UtcNow;
            return true;
        }
        catch (Exception ex)
        {
            Logger.Write("player resume: " + ex.Message);
            return false;
        }
    }

    /// <summary>重播/无历史上一首回到 0 秒；如处于用户暂停态则自动恢复播放（PRD 5.4）。</summary>
    public async Task RewindAsync(Func<Task<ResolvedSong>> refreshForReload = null)
    {
        if (!PlayerAudioRouting.CanControlPlayback(_ready, _playTransitioning, _current != null)) return;
        try
        {
            var song = _current;
            var wantWebAudio = PlayerAudioRouting.NeedsWebAudioPath(LoudnessNormalize, Volume);
            if (PlayerAudioRouting.ShouldReloadForRewind(_activeUseNorm, _activeCompOn, wantWebAudio, LoudnessNormalize))
            {
                // 换模式重播：后台刷新最新直链字符串（不换 ResolvedSong 对象引用！_current 始终等于 TrayApp._activeSong，
                // 保住 OnOwnPlaybackState 中 song == _activeSong 的引用判断与自然播完自动连播）；同时用 expectedToken 防迟到重播盖过停止/新曲。
                var expectedToken = Volatile.Read(ref _playToken);
                string freshUrl = null, freshBackupUrl = null;
                if (refreshForReload != null)
                {
                    try
                    {
                        var fresh = await refreshForReload();
                        if (fresh != null && !string.IsNullOrWhiteSpace(fresh.AudioUrl))
                        {
                            freshUrl = fresh.AudioUrl;
                            freshBackupUrl = fresh.BackupUrl ?? "";
                        }
                    }
                    catch (Exception ex) { Logger.Write("player rewind fresh resolve: " + ex.Message); }
                }
                await PlayInternalAsync(song, freshUrl, freshBackupUrl, expectedToken);
            }
            else
            {
                // 响度模式未变：直接回 0 秒复用已缓冲媒体，不重新解析也不重拉流
                await SeekAsync(TimeSpan.Zero);
                if (_userPaused) await ResumeAsync();
                _lastPosition = TimeSpan.Zero;
                _lastProgressUtc = DateTime.UtcNow;
            }
        }
        catch (Exception ex)
        {
            Logger.Write("player rewind: " + ex.Message);
        }
    }

    private async Task StopCoreAsync()
    {
        try
        {
            _poll.Stop();
            if (_ready) await _web.CoreWebView2.ExecuteScriptAsync("stopAudio()");
        }
        catch { }
    }

    public async Task SetVolumeAsync(float volume)
    {
        var next = Math.Max(0f, Math.Min(2f, volume));
        Volume = next;
        if (!_ready) return;

        // 播放中跨 100% 阈值（直连 <-> 纯增益 Web Audio）时保留进度与暂停态换路；
        // 否则只即时改音量。连续拖滑块用短防抖（Task.Delay，不新增 Timer）合并为一次换路。
        if (PlayerAudioRouting.ShouldSwitchRouteForVolume(_activeUseNorm, LoudnessNormalize, next) &&
            _current != null && !_playTransitioning)
        {
            var epoch = Interlocked.Increment(ref _volumeRouteEpoch);
            await ApplyVolumeAsync();
            try { await Task.Delay(180); } catch { }
            if (epoch != Volatile.Read(ref _volumeRouteEpoch)) return;
            if (_disposed || !_ready || _current == null || _playTransitioning) return;
            if (!PlayerAudioRouting.ShouldSwitchRouteForVolume(_activeUseNorm, LoudnessNormalize, Volume)) return;
            await SwitchRouteForCurrentVolumeAsync();
            return;
        }

        Interlocked.Increment(ref _volumeRouteEpoch);
        await ApplyVolumeAsync();
    }

    private async Task<double> TryReadPositionSecondsAsync()
    {
        try
        {
            if (!_ready || _web == null) return _lastPosition.TotalSeconds;
            var json = await _web.CoreWebView2.ExecuteScriptAsync("getState()");
            if (string.IsNullOrEmpty(json)) return _lastPosition.TotalSeconds;
            json = json.Trim();
            if (json.Length >= 2 && json[0] == '"') json = Regex.Unescape(json.Substring(1, json.Length - 2));
            var match = StateRegex.Match(json);
            double seconds;
            if (match.Success &&
                double.TryParse(match.Groups[1].Value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out seconds) &&
                !double.IsNaN(seconds) && !double.IsInfinity(seconds) && seconds >= 0)
            {
                return seconds;
            }
        }
        catch { }
        return Math.Max(0, _lastPosition.TotalSeconds);
    }

    private async Task SwitchRouteForCurrentVolumeAsync()
    {
        var song = _current;
        if (song == null) return;
        int expectedToken;
        lock (_tokenSync)
        {
            expectedToken = Volatile.Read(ref _playToken);
        }
        if (expectedToken == 0) return;

        var position = await TryReadPositionSecondsAsync();
        if (expectedToken != Volatile.Read(ref _playToken) || !ReferenceEquals(song, _current) || _disposed) return;
        var wasPaused = _userPaused;
        Logger.Write("player volume route switch: " + (int)Math.Round(Volume * 100f) + "% @" + position.ToString("0.0") + "s");
        await PlayInternalAsync(song, null, null, expectedToken, position, wasPaused);
    }

    public Task SetLoudnessNormalizeAsync(bool enabled)
    {
        // 下首起生效：当前曲保持起播时的路径，避免主/备切换或 CORS 中途切图
        LoudnessNormalize = enabled;
        return Task.CompletedTask;
    }

    private async Task<bool> EnsureLoudnessGraphAsync()
    {
        try
        {
            var r = await _web.CoreWebView2.ExecuteScriptAsync("ensureLoudnessGraph()");
            return string.Equals((r ?? "").Trim().Trim('"'), "true", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            Logger.Write("player loudness graph: " + ex.Message);
            return false;
        }
    }

    private async Task ApplyVolumeAsync()
    {
        if (!_ready) return;

        try
        {
            var value = Math.Max(0f, Math.Min(2f, Volume));
            await _web.CoreWebView2.ExecuteScriptAsync("setVolume(" + value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ")");
            Logger.Write("player volume: " + (int)Math.Round(value * 100) + "%");
        }
        catch (Exception ex)
        {
            Logger.Write("player volume: " + ex.Message);
        }
    }

    /// <summary>
    /// 列出可选输出设备。首次需要 requestPermission=true：会触发一次麦克风权限来解锁设备名称，
    /// 拿到轨道后立刻停止，不录音。
    /// </summary>
    public async Task<List<AudioOutputDevice>> ListAudioOutputsAsync(bool requestPermission)
    {
        var result = new List<AudioOutputDevice>();
        await EnsureReadyAsync();

        if (requestPermission)
        {
            // 枚举输出设备名需要媒体权限；只把我们自己的本地播放页授权为 Allow，
            // 不调用 getUserMedia、不打开麦克风，也不会弹系统录音提示。
            try
            {
                await _web.CoreWebView2.Profile.SetPermissionStateAsync(
                    CoreWebView2PermissionKind.Microphone,
                    _playerOrigin,
                    CoreWebView2PermissionState.Allow);
            }
            catch (Exception ex)
            {
                Logger.Write("player sinks permission: " + ex.Message);
            }
        }

        var json = await RunAndWaitAsync("listSinks()", "window.__sinkList", 5000);

        // 刚授予权限时 Chromium 的设备列表可能还没刷新，空数组再等一拍重试一次
        if (json == "[]")
        {
            await Task.Delay(250);
            json = await RunAndWaitAsync("listSinks()", "window.__sinkList", 3000);
        }

        if (string.IsNullOrEmpty(json) || json == "unsupported")
        {
            if (json == "unsupported") Logger.Write("player sinks: 当前 WebView2 不支持输出设备选择");
            return result;
        }
        if (json.StartsWith("ERR:", StringComparison.Ordinal))
        {
            Logger.Write("player sinks: " + json);
            return result;
        }

        try
        {
            var root = Json.Parse(json);
            if (root == null || root.Kind != JsonKind.Array) return result;

            foreach (var item in root.Items)
            {
                if (item == null) continue;
                var id = item["id"] != null ? (item["id"].AsString ?? "") : "";
                var name = item["name"] != null ? (item["name"].AsString ?? "") : "";
                if (id.Length == 0) continue;
                result.Add(new AudioOutputDevice { Id = id, Name = string.IsNullOrEmpty(name) ? "未命名设备" : name });
            }
        }
        catch (Exception ex)
        {
            Logger.Write("player sinks parse: " + ex.Message);
        }

        return result;
    }

    public async Task<bool> SetOutputDeviceAsync(string deviceId, string deviceName = null, bool notifyFailure = true)
    {
        OutputDeviceId = deviceId ?? "";
        if (deviceName != null) OutputDeviceName = deviceName;
        if (string.IsNullOrEmpty(OutputDeviceId)) OutputDeviceName = "";
        _sinkWarned = false;

        return await ApplySinkAsync(null, suppressFailure: !notifyFailure);
    }

    private async Task<bool> ApplySinkAsync(bool? preferNorm = null, bool suppressFailure = false)
    {
        await _sinkGate.WaitAsync();
        try
        {
            return await ApplySinkCoreAsync(preferNorm, suppressFailure);
        }
        finally
        {
            try { _sinkGate.Release(); } catch { }
        }
    }

    private async Task<bool> ApplySinkCoreAsync(bool? preferNorm = null, bool suppressFailure = false)
    {
        if (!_ready) return true;
        var useNormSink = preferNorm ?? _activeUseNorm;

        // 空 id = 跟随系统默认；也要显式 setSink('default')，否则会停在上一台虚拟声卡上
        if (string.IsNullOrEmpty(OutputDeviceId))
        {
            await TryApplySinkAsync("", useNormSink);
            return true;
        }

        var ok = await TryApplySinkAsync(OutputDeviceId, useNormSink);

        // 重启/端口变化后 Chromium 的 deviceId 可能变了：按保存的设备名重新匹配一次
        if (!ok && !string.IsNullOrEmpty(OutputDeviceName) && !(useNormSink && _normSinkUnsupported))
        {
            try
            {
                var resolved = await ResolveDeviceIdByNameAsync();
                if (!string.IsNullOrEmpty(resolved))
                {
                    OutputDeviceId = resolved;
                    ok = await TryApplySinkAsync(resolved, useNormSink);
                }
            }
            catch (Exception ex)
            {
                Logger.Write("player sink resolve: " + ex.Message);
            }
        }

        if (!ok)
        {
            if (!suppressFailure && !_sinkWarned)
            {
                _sinkWarned = true;
                var message = string.IsNullOrEmpty(_lastSinkError) ? OutputDeviceName : _lastSinkError;
                Logger.Write("player sink failed: " + message);
                var handler = SinkFailed;
                if (handler != null) try { handler(message); } catch { }
            }
            return false;
        }

        Logger.Write("player sink: " + OutputDeviceName);
        return true;
    }

    private async Task<bool> TryApplySinkAsync(string deviceId, bool preferNorm)
    {
        _lastSinkError = "";
        try
        {
            var rawTok = await _web.CoreWebView2.ExecuteScriptAsync("setSink(" + ToJsString(deviceId) + "," + (preferNorm ? "true" : "false") + ")");
            var tokText = "0";
            int parsedTok;
            if (int.TryParse(Unquote(rawTok).Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out parsedTok) && parsedTok > 0)
                tokText = parsedTok.ToString(System.Globalization.CultureInfo.InvariantCulture);

            // 单次脚本原子核对「本次 token 且 __sinkDone」，并一次带回本次错误文本，防止并发或错拍读到后一次操作的结果
            var pollScript = "(function(){if(window.__sinkToken!==" + tokText + ")return 'WAIT';if(!window.__sinkDone)return 'WAIT';return 'DONE:'+(window.__sinkErr||'');})()";
            string err = null;
            var gotResult = false;
            for (var i = 0; i < 20; i++)
            {
                var text = Unquote(await _web.CoreWebView2.ExecuteScriptAsync(pollScript)) ?? "";
                if (PlayerAudioRouting.TryParseSinkPoll(text, out var parsedErr))
                {
                    err = parsedErr ?? "";
                    gotResult = true;
                    break;
                }
                await Task.Delay(100);
            }
            if (!gotResult)
            {
                _lastSinkError = "切换输出设备超时";
                return false;
            }
            if (err.Length > 0)
            {
                _lastSinkError = err;
                if (preferNorm && string.Equals(err, "AudioContext.setSinkId unsupported", StringComparison.Ordinal))
                    _normSinkUnsupported = true; // 运行时永久不支持 AudioContext.setSinkId：后续歌曲直接走原生直连，不再每首探测/枚举设备
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            _lastSinkError = ex.Message;
            return false;
        }
    }

    private async Task<string> ResolveDeviceIdByNameAsync()
    {
        if (string.IsNullOrEmpty(OutputDeviceName)) return "";

        var devices = await ListAudioOutputsAsync(true);
        foreach (var device in devices)
        {
            if (string.Equals(device.Name, OutputDeviceName, StringComparison.OrdinalIgnoreCase))
            {
                return device.Id;
            }
        }
        return "";
    }

    private async Task<string> RunAndWaitAsync(string script, string resultExpression, int timeoutMs)
    {
        if (!_ready) return "";

        await _web.CoreWebView2.ExecuteScriptAsync(script);
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            await Task.Delay(120);
            var raw = await _web.CoreWebView2.ExecuteScriptAsync(resultExpression);
            var text = Unquote(raw);
            if (!string.IsNullOrEmpty(text)) return text;
        }
        return "";
    }

    private static string Unquote(string json)
    {
        if (string.IsNullOrEmpty(json)) return "";
        try
        {
            var value = Json.Parse(json);
            if (value != null && value.Kind == JsonKind.String) return value.AsString ?? "";
            return json;
        }
        catch
        {
            return json;
        }
    }

    public async Task SeekAsync(TimeSpan position)
    {
        if (!PlayerAudioRouting.CanControlPlayback(_ready, _playTransitioning, true)) return;
        // 任意向前/向后 seek 都同步看门狗基线，避免旧 position 较大时误判卡住
        _lastPosition = position;
        _lastProgressUtc = DateTime.UtcNow;
        try
        {
            await _web.CoreWebView2.ExecuteScriptAsync("seekTo(" + position.TotalSeconds.ToString("0.###") + ")");
        }
        catch { }
        _lastPosition = position;
        _lastProgressUtc = DateTime.UtcNow;
    }

    private async void PollState()
    {
        if (!_ready || _web == null || _polling) return;
        _polling = true;
        try
        {
            var token = Volatile.Read(ref _playToken);
            var song = _current;
            var json = await _web.CoreWebView2.ExecuteScriptAsync("getState()");
            if (string.IsNullOrEmpty(json)) return;
            if (token != Volatile.Read(ref _playToken) || !ReferenceEquals(song, _current)) return;

            // ExecuteScriptAsync 返回的是 JSON 字符串字面量，先解一层
            json = json.Trim();
            if (json.Length >= 2 && json[0] == '"')
            {
                json = Regex.Unescape(json.Substring(1, json.Length - 2));
            }

            var match = StateRegex.Match(json);
            if (!match.Success) return;

            var position = double.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            var duration = double.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
            var paused = match.Groups[3].Value == "true";
            var error = int.Parse(match.Groups[4].Value);
            var ended = match.Groups[5].Value == "true";

            if (error != 0 && _current != null && !_backupTried && !string.IsNullOrEmpty(_activeBackupPlayUrl))
            {
                _backupTried = true;
                _lastProgressUtc = DateTime.UtcNow;
                _lastPosition = TimeSpan.FromSeconds(_currentStartPositionSeconds);
                var bRes = await _web.CoreWebView2.ExecuteScriptAsync(
                    "playAudio(" + ToJsString(_activeBackupPlayUrl) + "," + (_activeUseNorm ? "true" : "false") + "," + (_activeCompOn ? "true" : "false") + "," +
                    _currentStartPositionSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "," + (_currentStartPaused ? "true" : "false") + ")");
                _activeUseNorm = PlayerAudioRouting.ParsePlayAudioIsNorm(bRes);
                if (!_activeUseNorm) _activeCompOn = false;
                return;
            }

            // 主地址和备用地址都失败：报一次，让上层跳到下一首，而不是卡住
            if (error != 0 && _current != null && !_failureReported)
            {
                _failureReported = true;
                var failed = Failed;
                if (failed != null)
                {
                    var isLocalAudio = !string.IsNullOrEmpty(_current.LocalPath);
                    try { failed(isLocalAudio ? "本地音频播放失败（文件可能已被移动、删除或格式不受支持）" : "音频加载失败（直链可能已过期，或这一条需要登录 B 站）"); }
                    catch (Exception ex) { Logger.Write("player failed handler: " + ex.Message); }
                }

                // 上层收到 Failed 后会停止/切歌；本拍状态已过期，不再推送
                if (token != Volatile.Read(ref _playToken)) return;
            }

            var now = DateTime.UtcNow;
            if (_userPaused)
            {
                // 用户主动暂停：不断刷新进度时间戳，避免看门狗误判卡住自动切歌
                _lastProgressUtc = now;
            }
            else if (position > _lastPosition.TotalSeconds + 0.2)
            {
                _lastPosition = TimeSpan.FromSeconds(position);
                _lastProgressUtc = now;
            }

            // 自动播放被拦、WebView2 渲染进程卡住、或网络一直起不来：按不同情况设看门狗
            var stuckSeconds = paused && position < 0.2 ? 8 : 20;
            if (!_userPaused && _current != null && error == 0 && !ended &&
                (now - _lastProgressUtc).TotalSeconds > stuckSeconds)
            {
                if (!_backupTried && !string.IsNullOrEmpty(_activeBackupPlayUrl))
                {
                    // 起播/流中长时间无进展（如上游慢首字节后卡住）先尝试备用直链，不直接按自动播放拦截切歌
                    _backupTried = true;
                    _lastProgressUtc = now;
                    _lastPosition = TimeSpan.FromSeconds(_currentStartPositionSeconds);
                    var bRes = await _web.CoreWebView2.ExecuteScriptAsync(
                        "playAudio(" + ToJsString(_activeBackupPlayUrl) + "," + (_activeUseNorm ? "true" : "false") + "," + (_activeCompOn ? "true" : "false") + "," +
                        _currentStartPositionSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "," + (_currentStartPaused ? "true" : "false") + ")");
                    _activeUseNorm = PlayerAudioRouting.ParsePlayAudioIsNorm(bRes);
                    if (!_activeUseNorm) _activeCompOn = false;
                    return;
                }

                _failureReported = true;
                var failed = Failed;
                if (failed != null)
                {
                    try { failed(paused && position < 0.2
                        ? "音频没有开始播放（可能被自动播放策略拦截）"
                        : "音频播放卡住（网络或 WebView2 无响应）"); }
                    catch (Exception ex) { Logger.Write("player failed handler: " + ex.Message); }
                }

                if (token != Volatile.Read(ref _playToken)) return;
            }

            var state = new PlaybackState
            {
                Playing = !paused && !ended && error == 0,
                Ended = ended,
                Position = TimeSpan.FromSeconds(position),
                Duration = TimeSpan.FromSeconds(duration > 0 ? duration : _current != null ? _current.Duration.TotalSeconds : 0)
            };

            var handler = StateChanged;
            if (handler != null) handler(state);
        }
        catch { }
        finally
        {
            _polling = false;
        }
    }

    private static string ToJsString(string value)
    {
        // Json.Escape 已经带引号，直接当 JS 字符串字面量用
        return Json.Escape(value ?? "");
    }

    public void Dispose()
    {
        _disposed = true;
        _ready = false;
        try { _poll?.Stop(); _poll?.Dispose(); } catch { }
        try { _pageServer?.Dispose(); } catch { }
        try { _web?.Dispose(); } catch { }
        try { _host?.Close(); _host?.Dispose(); } catch { }
    }
}
