using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace MusicToppin;

/// <summary>
/// 独立局域网手机遥控 HTTP 服务（默认关闭，仅绑定选定的 RFC1918 私有 IPv4，端口 4830–4839）。
/// 零第三方依赖、零常驻 Timer；与 OBS 叠加层完全隔离。
/// </summary>
internal sealed class RemoteControlServer : IDisposable
{
    public const int DefaultPortStart = 4830;
    public const int DefaultPortEnd = 4839;
    public const string TokenHeaderName = "X-MT-Token";
    public const string TokenFragmentKey = "t";
    public const int MaxHeaderBytes = 8192;
    public const int MaxBodyBytes = 16384;
    public const int MaxConcurrentConnections = 16;
    public const int ReadTimeoutMs = 3000;
    public const int WriteTimeoutMs = 10000;
    public const int StateTimeoutMs = 1000;
    public const int ActionTimeoutMs = 5000;

    private const string CspHeader =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    private readonly Func<RemoteStateSnapshot> _stateProvider;
    private readonly Func<RemoteRole, RemoteActionInput, RemoteActionResult> _actionHandler;
    private readonly RemoteRateLimiter _rateLimiter = new RemoteRateLimiter();
    private readonly SemaphoreSlim _connGate = new SemaphoreSlim(MaxConcurrentConnections, MaxConcurrentConnections);
    private readonly object _activeSync = new object();
    private readonly HashSet<TcpClient> _activeClients = new HashSet<TcpClient>();
    private readonly object _tokenSync = new object();

    private string _hostToken = "";
    private string _adminToken = "";
    private TcpListener _listener;
    private Thread _acceptThread;
    private volatile bool _running;
    private string _bindIp = "";
    private int _port;
    private string _expectedHost = "";
    private int _generation;

    public bool IsRunning => _running;
    public int Generation => Volatile.Read(ref _generation);
    public string BindIp => _bindIp;
    public int Port => _port;
    public string BaseUrl => _running ? ("http://" + _bindIp + ":" + _port + "/") : "";
    public string HostUrl => _running ? (BaseUrl + "#" + TokenFragmentKey + "=" + GetHostToken()) : "";
    public string AdminUrl => _running ? (BaseUrl + "#" + TokenFragmentKey + "=" + GetAdminToken()) : "";
    public static string PageHtml => MobilePage;

    public RemoteControlServer(
        Func<RemoteStateSnapshot> stateProvider,
        Func<RemoteRole, RemoteActionInput, RemoteActionResult> actionHandler)
    {
        _stateProvider = stateProvider ?? (() => new RemoteStateSnapshot());
        _actionHandler = actionHandler ?? ((_, _) => RemoteActionResult.Fail(503, "服务未就绪"));
    }

    internal RemoteRateLimiter RateLimiter => _rateLimiter;

    public string GetHostToken() { lock (_tokenSync) return _hostToken; }
    public string GetAdminToken() { lock (_tokenSync) return _adminToken; }

    public bool Start(string ip, out string error)
    {
        error = "";
        if (!RemoteNetworkHelper.IsPrivateIpv4(ip))
        {
            error = "未找到可用的局域网私有 IPv4 地址（仅支持 10.x / 172.16–31.x / 192.168.x）。";
            return false;
        }
        return StartCore(ip.Trim(), DefaultPortStart, DefaultPortEnd, allowLoopbackForTest: false, out error);
    }

    /// <summary>仅供离线单元测试使用：允许绑定 127.0.0.1 临时端口做真实 TCP/HTTP 校验。</summary>
    internal bool StartForLoopbackTest(int portStart, int portEnd, out string error)
    {
        return StartCore("127.0.0.1", portStart, portEnd, allowLoopbackForTest: true, out error);
    }

    private bool StartCore(string ip, int portStart, int portEnd, bool allowLoopbackForTest, out string error)
    {
        error = "";

        IPAddress addr;
        if (!IPAddress.TryParse(ip, out addr))
        {
            error = "局域网地址格式无效。";
            return false;
        }
        if (!allowLoopbackForTest && !RemoteNetworkHelper.IsPrivateIpv4(addr))
        {
            error = "安全限制：遥控服务只能绑定私有局域网 IPv4 地址。";
            return false;
        }

        // 先绑定新监听；失败时保持旧服务与旧 token 原样运行（切换网卡失败可安全回退）
        TcpListener listener = null;
        var chosenPort = 0;
        var start = Math.Max(0, portStart);
        var end = Math.Max(start, portEnd);

        for (var p = start; p <= end; p++)
        {
            var candidate = new TcpListener(addr, p);
            try
            {
                candidate.Start(32);
                listener = candidate;
                chosenPort = ((IPEndPoint)candidate.LocalEndpoint).Port;
                break;
            }
            catch
            {
                try { candidate.Stop(); } catch { }
            }
        }

        if (listener == null)
        {
            error = "端口 " + portStart + "–" + portEnd + " 均被占用或无权监听，请检查端口占用或 Windows 防火墙（仅允许专用网络）。";
            return false;
        }

        var wasRunning = _running;
        string savedHost = "", savedAdmin = "";
        if (wasRunning)
        {
            lock (_tokenSync)
            {
                savedHost = _hostToken;
                savedAdmin = _adminToken;
            }
        }

        // 旧监听/连接停止；重新启用或启动时换新 token，仅切换网卡时保留当前 token
        Stop();
        if (wasRunning && savedHost.Length > 0 && savedAdmin.Length > 0)
        {
            lock (_tokenSync)
            {
                _hostToken = savedHost;
                _adminToken = savedAdmin;
            }
        }
        else
        {
            lock (_tokenSync)
            {
                _hostToken = RemoteTokens.Generate();
                var admin = RemoteTokens.Generate();
                while (RemoteTokens.FixedTimeEquals(_hostToken, admin)) admin = RemoteTokens.Generate();
                _adminToken = admin;
            }
        }

        lock (_tokenSync) { Interlocked.Increment(ref _generation); }
        _rateLimiter.Clear();
        _bindIp = addr.ToString();
        _port = chosenPort;
        _expectedHost = _bindIp + ":" + _port;
        _listener = listener;
        _running = true;

        var acceptListener = listener;
        _acceptThread = new Thread(() => AcceptLoop(acceptListener)) { IsBackground = true, Name = "RemoteControlServer" };
        _acceptThread.Start();
        Logger.Write("remote: started on " + _expectedHost);
        return true;
    }

    public void RotateTokens()
    {
        lock (_tokenSync)
        {
            var h = RemoteTokens.Generate();
            var a = RemoteTokens.Generate();
            while (RemoteTokens.FixedTimeEquals(h, a)) a = RemoteTokens.Generate();
            _hostToken = h;
            _adminToken = a;
            Interlocked.Increment(ref _generation);
        }
        _rateLimiter.Clear();
        Logger.Write("remote: tokens rotated");
    }

    public void Stop()
    {
        var wasRunning = _running;
        _running = false;

        var listener = _listener;
        _listener = null;
        if (listener != null)
        {
            try { listener.Stop(); } catch { }
        }

        List<TcpClient> clients;
        lock (_activeSync)
        {
            clients = new List<TcpClient>(_activeClients);
            _activeClients.Clear();
        }
        foreach (var c in clients)
        {
            try { c.Close(); } catch { }
        }

        var t = _acceptThread;
        _acceptThread = null;
        if (t != null && t.IsAlive && !ReferenceEquals(t, Thread.CurrentThread))
        {
            try { t.Join(1200); } catch { }
        }

        lock (_tokenSync)
        {
            _hostToken = "";
            _adminToken = "";
            Interlocked.Increment(ref _generation);
        }
        _rateLimiter.Clear();
        _bindIp = "";
        _port = 0;
        _expectedHost = "";

        if (wasRunning) Logger.Write("remote: stopped");
    }

    public void Dispose()
    {
        Stop();
        try { _connGate.Dispose(); } catch { }
    }

    private void AcceptLoop(TcpListener listener)
    {
        while (_running && ReferenceEquals(_listener, listener))
        {
            TcpClient client = null;
            try
            {
                if (listener == null) break;
                client = listener.AcceptTcpClient();
            }
            catch
            {
                if (!_running || !ReferenceEquals(_listener, listener)) break;
                continue;
            }

            if (!_connGate.Wait(0))
            {
                TryQuickReject(client, "503 Service Unavailable", "{\"ok\":false,\"error\":\"连接数已达上限，请稍后重试\"}");
                continue;
            }

            lock (_activeSync)
            {
                if (!_running)
                {
                    _connGate.Release();
                    try { client.Close(); } catch { }
                    break;
                }
                _activeClients.Add(client);
            }

            ThreadPool.QueueUserWorkItem(_ => HandleClient(client));
        }
    }

    private static void TryQuickReject(TcpClient client, string status, string json)
    {
        try
        {
            using (client)
            using (var stream = client.GetStream())
            {
                stream.WriteTimeout = 2000;
                WriteResponse(stream, status, "application/json; charset=utf-8", json, isHtml: false, includeBody: true, retryAfter: 0);
            }
        }
        catch { }
    }

    private void HandleClient(TcpClient client)
    {
        try
        {
            using (client)
            using (var stream = client.GetStream())
            {
                stream.ReadTimeout = ReadTimeoutMs;
                stream.WriteTimeout = WriteTimeoutMs;
                client.ReceiveTimeout = ReadTimeoutMs;
                client.SendTimeout = WriteTimeoutMs;

                var remoteIp = "";
                try
                {
                    var ep = client.Client.RemoteEndPoint as IPEndPoint;
                    if (ep != null && ep.Address != null) remoteIp = ep.Address.ToString();
                }
                catch { }

                string method, rawPath, version;
                Dictionary<string, string> headers;
                byte[] initialBody;
                string parseErr;
                int parseStatus;
                if (!ReadRequestHead(stream, out method, out rawPath, out version, out headers, out initialBody, out parseStatus, out parseErr))
                {
                    if (parseStatus > 0)
                    {
                        WriteJsonError(stream, StatusText(parseStatus), parseErr, retryAfter: 0);
                        try { client.Client.Shutdown(SocketShutdown.Send); } catch { }
                    }
                    return;
                }

                // 1) Host 校验（精确 IP:port，HTTP/1.0 缺失 Host 一律 403）
                string hostHeader;
                if (!headers.TryGetValue("host", out hostHeader) ||
                    !IsExactHost(hostHeader, _expectedHost))
                {
                    WriteJsonError(stream, "403 Forbidden", "禁止访问：Host 不匹配", retryAfter: 0);
                    return;
                }

                var path = rawPath;
                var qIdx = path.IndexOf('?');
                if (qIdx >= 0) path = path.Substring(0, qIdx);

                var isHead = string.Equals(method, "HEAD", StringComparison.Ordinal);
                var isGet = string.Equals(method, "GET", StringComparison.Ordinal);
                var isPost = string.Equals(method, "POST", StringComparison.Ordinal);

                // 2) 方法与路由校验
                if (string.Equals(method, "OPTIONS", StringComparison.OrdinalIgnoreCase))
                {
                    WriteJsonError(stream, "405 Method Not Allowed", "不支持 OPTIONS 预检", retryAfter: 0);
                    return;
                }

                if (path == "/" || path == "/index.html")
                {
                    if (!isGet && !isHead)
                    {
                        WriteJsonError(stream, "405 Method Not Allowed", "仅支持 GET/HEAD", retryAfter: 0);
                        return;
                    }
                    if (!_rateLimiter.TryAllowRead(remoteIp, DateTime.UtcNow))
                    {
                        WriteJsonError(stream, "429 Too Many Requests", "请求过于频繁，请稍后重试", retryAfter: 1);
                        return;
                    }
                    WriteResponse(stream, "200 OK", "text/html; charset=utf-8", MobilePage, isHtml: true, includeBody: !isHead, retryAfter: 0);
                    return;
                }

                if (path == "/api/state")
                {
                    if (!isGet && !isHead)
                    {
                        WriteJsonError(stream, "405 Method Not Allowed", "状态接口仅支持 GET/HEAD", retryAfter: 0);
                        return;
                    }

                    // Token 鉴权（仅接受请求头 X-MT-Token，忽略 query/cookie）
                    int lockRetry;
                    var role = Authenticate(headers, remoteIp, out lockRetry, out _);
                    if (lockRetry > 0)
                    {
                        WriteJsonError(stream, "429 Too Many Requests", "鉴权失败次数过多，请稍后重试", retryAfter: lockRetry);
                        return;
                    }
                    if (role == RemoteRole.None)
                    {
                        WriteJsonError(stream, "401 Unauthorized", "链接已失效或未授权，请重新扫码", retryAfter: 0);
                        return;
                    }
                    if (!_rateLimiter.TryAllowRead(remoteIp, DateTime.UtcNow))
                    {
                        WriteJsonError(stream, "429 Too Many Requests", "请求过于频繁，请稍后重试", retryAfter: 1);
                        return;
                    }

                    RemoteStateSnapshot snap;
                    if (!TryCallWithTimeout(() => _stateProvider(), StateTimeoutMs, out snap) || snap == null)
                    {
                        WriteJsonError(stream, "503 Service Unavailable", "读取状态超时，请稍后重试", retryAfter: 0);
                        return;
                    }
                    WriteResponse(stream, "200 OK", "application/json; charset=utf-8", snap.ToJson(role), isHtml: false, includeBody: !isHead, retryAfter: 0);
                    return;
                }

                if (RemoteValidation.IsActionRoute(path))
                {
                    if (!isPost)
                    {
                        WriteJsonError(stream, "405 Method Not Allowed", "控制操作仅支持 POST", retryAfter: 0);
                        return;
                    }

                    int lockRetry;
                    var role = Authenticate(headers, remoteIp, out lockRetry, out var authGeneration);
                    if (lockRetry > 0)
                    {
                        WriteJsonError(stream, "429 Too Many Requests", "鉴权失败次数过多，请稍后重试", retryAfter: lockRetry);
                        return;
                    }
                    if (role == RemoteRole.None)
                    {
                        WriteJsonError(stream, "401 Unauthorized", "链接已失效或未授权，请重新扫码", retryAfter: 0);
                        return;
                    }
                    // 角色校验（房管调主机专属操作 → 403）
                    if (role != RemoteRole.Host && RemoteValidation.IsHostOnlyRoute(path))
                    {
                        Logger.Write("remote: denied host-only " + path + " role=admin ip=" + remoteIp);
                        WriteJsonError(stream, "403 Forbidden", "房管链接无此权限", retryAfter: 0);
                        return;
                    }

                    // Origin 校验（必须严格等于 http://<Host>）
                    string originHeader;
                    var expectedOrigin = "http://" + hostHeader.Trim();
                    if (!headers.TryGetValue("origin", out originHeader) ||
                        !string.Equals(originHeader.Trim(), expectedOrigin, StringComparison.OrdinalIgnoreCase))
                    {
                        WriteJsonError(stream, "403 Forbidden", "拒绝跨源写请求", retryAfter: 0);
                        return;
                    }

                    // Content-Type 校验
                    string contentType;
                    if (!headers.TryGetValue("content-type", out contentType) ||
                        !IsJsonContentType(contentType))
                    {
                        WriteJsonError(stream, "415 Unsupported Media Type", "请求类型必须是 application/json", retryAfter: 0);
                        return;
                    }

                    // Body 读取与上限 16 KB
                    string bodyText;
                    int bodyStatus;
                    string bodyErr;
                    if (!ReadBody(stream, headers, initialBody, out bodyText, out bodyStatus, out bodyErr))
                    {
                        WriteJsonError(stream, StatusText(bodyStatus), bodyErr, retryAfter: 0);
                        try { client.Client.Shutdown(SocketShutdown.Send); } catch { }
                        return;
                    }

                    // JSON 与参数严格校验
                    RemoteActionInput actionInput;
                    string valErr;
                    if (!RemoteValidation.ParseActionBody(path, bodyText, out actionInput, out valErr))
                    {
                        WriteJsonError(stream, "400 Bad Request", valErr, retryAfter: 0);
                        return;
                    }

                    // 写限流（每 token 角色 + 来源 IP 10 次 / 5 秒）
                    var roleKey = role == RemoteRole.Host ? "host" : "admin";
                    if (!_rateLimiter.TryAllowWrite(roleKey, remoteIp, DateTime.UtcNow))
                    {
                        WriteJsonError(stream, "429 Too Many Requests", "操作过于频繁，请稍后重试", retryAfter: 2);
                        return;
                    }

                    if (!_running || Volatile.Read(ref _generation) != authGeneration)
                    {
                        WriteJsonError(stream, "401 Unauthorized", "链接已失效或服务已关闭，请重新扫码", retryAfter: 0);
                        return;
                    }

                    actionInput.ServerGeneration = authGeneration;
                    actionInput.DeadlineUtc = DateTime.UtcNow.AddMilliseconds(ActionTimeoutMs);
                    RemoteActionResult actionResult;
                    if (!TryCallWithTimeout(() => _actionHandler(role, actionInput), ActionTimeoutMs, out actionResult) || actionResult == null)
                    {
                        WriteJsonError(stream, "504 Gateway Timeout", "操作超时，请刷新状态确认", retryAfter: 0);
                        return;
                    }
                    Logger.Write("remote: action " + path + " role=" + roleKey + " status=" + actionResult.StatusCode + " ok=" + actionResult.Ok);
                    WriteResponse(stream, StatusText(actionResult.StatusCode), "application/json; charset=utf-8",
                        actionResult.ToJson(), isHtml: false, includeBody: true, retryAfter: 0);
                    return;
                }

                WriteJsonError(stream, "404 Not Found", "未找到请求路径", retryAfter: 0);
            }
        }
        catch
        {
            // 客户端提前断开/超时等网络异常静默吞掉，绝不影响后续连接
        }
        finally
        {
            lock (_activeSync) _activeClients.Remove(client);
            try { _connGate.Release(); } catch { }
        }
    }

    internal static bool IsExactHost(string hostHeader, string expectedHost)
    {
        if (string.IsNullOrWhiteSpace(hostHeader) || string.IsNullOrWhiteSpace(expectedHost)) return false;
        return string.Equals(hostHeader.Trim(), expectedHost.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsJsonContentType(string header)
    {
        if (string.IsNullOrWhiteSpace(header)) return false;
        var parts = header.Split(';');
        if (parts.Length == 0) return false;
        if (!string.Equals(parts[0].Trim(), "application/json", StringComparison.OrdinalIgnoreCase)) return false;
        if (parts.Length == 1) return true;
        if (parts.Length > 2) return false;
        var param = parts[1].Trim();
        if (!param.StartsWith("charset=", StringComparison.OrdinalIgnoreCase)) return false;
        var cs = param.Substring("charset=".Length).Trim().Trim('"');
        return string.Equals(cs, "utf-8", StringComparison.OrdinalIgnoreCase);
    }

    private RemoteRole Authenticate(Dictionary<string, string> headers, string remoteIp, out int lockoutRetrySeconds, out int authGeneration)
    {
        authGeneration = 0;
        var now = DateTime.UtcNow;
        if (_rateLimiter.IsLockedOut(remoteIp, now, out lockoutRetrySeconds))
            return RemoteRole.None;

        string presented;
        if (!headers.TryGetValue(TokenHeaderName.ToLowerInvariant(), out presented) ||
            !RemoteTokens.IsValidFormat(presented.Trim()))
        {
            var locked = _rateLimiter.RecordAuthFailure(remoteIp, now);
            if (locked)
            {
                lockoutRetrySeconds = (int)RemoteRateLimiter.AuthLockoutDuration.TotalSeconds;
                Logger.Write("remote: auth lockout ip=" + remoteIp);
            }
            return RemoteRole.None;
        }

        var token = presented.Trim();
        string hostTok, adminTok;
        lock (_tokenSync)
        {
            hostTok = _hostToken;
            adminTok = _adminToken;
            authGeneration = _generation;
        }

        var isHost = RemoteTokens.FixedTimeEquals(token, hostTok);
        var isAdmin = RemoteTokens.FixedTimeEquals(token, adminTok);
        if (isHost) return RemoteRole.Host;
        if (isAdmin) return RemoteRole.Admin;

        var nowLocked = _rateLimiter.RecordAuthFailure(remoteIp, now);
        if (nowLocked)
        {
            lockoutRetrySeconds = (int)RemoteRateLimiter.AuthLockoutDuration.TotalSeconds;
            Logger.Write("remote: auth lockout ip=" + remoteIp);
        }
        return RemoteRole.None;
    }

    private static bool ReadRequestHead(
        NetworkStream stream,
        out string method,
        out string path,
        out string version,
        out Dictionary<string, string> headers,
        out byte[] initialBody,
        out int errorStatus,
        out string errorMessage)
    {
        method = "";
        path = "";
        version = "";
        headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        initialBody = Array.Empty<byte>();
        errorStatus = 0;
        errorMessage = "";

        var buf = new byte[MaxHeaderBytes];
        var total = 0;
        var headerEnd = -1;
        var started = Environment.TickCount;

        while (total < buf.Length)
        {
            var remaining = ReadTimeoutMs - unchecked(Environment.TickCount - started);
            if (remaining <= 0) return false; // 整个请求头阶段的绝对截止时间（防 slowloris）
            try { stream.ReadTimeout = Math.Max(1, remaining); } catch { }
            var n = stream.Read(buf, total, buf.Length - total);
            if (n <= 0) break;
            total += n;

            headerEnd = FindHeaderEnd(buf, total);
            if (headerEnd >= 0)
            {
                if (headerEnd + 4 > MaxHeaderBytes)
                {
                    errorStatus = 431;
                    errorMessage = "请求头过大（上限 8 KB）";
                    return false;
                }
                break;
            }
            if (total >= MaxHeaderBytes)
            {
                errorStatus = 431;
                errorMessage = "请求头过大（上限 8 KB）";
                return false;
            }
        }

        if (headerEnd < 0)
        {
            if (total >= MaxHeaderBytes)
            {
                errorStatus = 431;
                errorMessage = "请求头过大（上限 8 KB）";
            }
            return false;
        }

        var headText = Encoding.ASCII.GetString(buf, 0, headerEnd);
        var bodyStart = headerEnd + 4;
        if (bodyStart < total)
        {
            initialBody = new byte[total - bodyStart];
            Buffer.BlockCopy(buf, bodyStart, initialBody, 0, initialBody.Length);
        }

        var lines = headText.Split(new[] { "\r\n" }, StringSplitOptions.None);
        if (lines.Length == 0 || string.IsNullOrWhiteSpace(lines[0]))
        {
            errorStatus = 400;
            errorMessage = "请求行为空";
            return false;
        }

        var parts = lines[0].Split(' ');
        if (parts.Length != 3 || parts[0].Length == 0 || parts[1].Length == 0 || parts[2].Length == 0)
        {
            errorStatus = 400;
            errorMessage = "请求行格式错误";
            return false;
        }
        method = parts[0].Trim();
        path = parts[1].Trim();
        version = parts[2].Trim();

        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.Length == 0) continue;
            var colon = line.IndexOf(':');
            if (colon <= 0) continue;
            var name = line.Substring(0, colon).Trim().ToLowerInvariant();
            var value = line.Substring(colon + 1).Trim();
            if (headers.ContainsKey(name) &&
                (name == "host" || name == "content-length" || name == "origin" ||
                 name == "content-type" || name == "transfer-encoding" || name == "x-mt-token"))
            {
                errorStatus = 400;
                errorMessage = "存在重复的关键请求头";
                return false;
            }
            headers[name] = value;
        }

        // 不接受分块传输绕过长度检查
        string te;
        if (headers.TryGetValue("transfer-encoding", out te) && !string.IsNullOrWhiteSpace(te))
        {
            errorStatus = 400;
            errorMessage = "不支持 Transfer-Encoding";
            return false;
        }

        return true;
    }

    private static int FindHeaderEnd(byte[] buf, int length)
    {
        for (var i = 0; i <= length - 4; i++)
        {
            if (buf[i] == '\r' && buf[i + 1] == '\n' && buf[i + 2] == '\r' && buf[i + 3] == '\n')
                return i;
        }
        return -1;
    }

    private static bool ReadBody(
        NetworkStream stream,
        Dictionary<string, string> headers,
        byte[] initialBody,
        out string bodyText,
        out int errorStatus,
        out string errorMessage)
    {
        bodyText = "";
        errorStatus = 0;
        errorMessage = "";

        var contentLength = 0;
        string clRaw;
        if (headers.TryGetValue("content-length", out clRaw))
        {
            if (!int.TryParse(clRaw, out contentLength) || contentLength < 0)
            {
                errorStatus = 400;
                errorMessage = "Content-Length 无效";
                return false;
            }
            if (contentLength > MaxBodyBytes)
            {
                errorStatus = 413;
                errorMessage = "请求体过大（上限 16 KB）";
                return false;
            }
        }
        else if (initialBody.Length > 0)
        {
            errorStatus = 411;
            errorMessage = "缺少 Content-Length";
            return false;
        }

        if (contentLength == 0)
        {
            bodyText = "";
            return true;
        }

        var data = new byte[contentLength];
        var copied = Math.Min(initialBody.Length, contentLength);
        if (copied > 0) Buffer.BlockCopy(initialBody, 0, data, 0, copied);

        var offset = copied;
        var started = Environment.TickCount;
        while (offset < contentLength)
        {
            var remaining = ReadTimeoutMs - unchecked(Environment.TickCount - started);
            if (remaining <= 0)
            {
                errorStatus = 400;
                errorMessage = "请求体读取超时";
                return false;
            }
            try { stream.ReadTimeout = Math.Max(1, remaining); } catch { }
            var n = stream.Read(data, offset, contentLength - offset);
            if (n <= 0)
            {
                errorStatus = 400;
                errorMessage = "请求体不完整";
                return false;
            }
            offset += n;
        }

        bodyText = Encoding.UTF8.GetString(data);
        return true;
    }

    private static bool TryCallWithTimeout<T>(Func<T> func, int timeoutMs, out T result)
    {
        // TaskCompletionSource 可安全接受迟到结果，超时后无需释放任何等待句柄
        var tcs = new System.Threading.Tasks.TaskCompletionSource<T>();
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { tcs.TrySetResult(func()); }
            catch (Exception ex) { tcs.TrySetException(ex); }
        });

        if (!tcs.Task.Wait(timeoutMs))
        {
            result = default(T);
            return false;
        }
        if (tcs.Task.IsFaulted)
        {
            var ex = tcs.Task.Exception;
            if (ex != null) throw ex.GetBaseException();
            result = default(T);
            return false;
        }
        result = tcs.Task.Result;
        return true;
    }

    private static string StatusText(int code)
    {
        switch (code)
        {
            case 200: return "200 OK";
            case 400: return "400 Bad Request";
            case 401: return "401 Unauthorized";
            case 403: return "403 Forbidden";
            case 404: return "404 Not Found";
            case 405: return "405 Method Not Allowed";
            case 409: return "409 Conflict";
            case 411: return "411 Length Required";
            case 413: return "413 Payload Too Large";
            case 415: return "415 Unsupported Media Type";
            case 429: return "429 Too Many Requests";
            case 431: return "431 Request Header Fields Too Large";
            case 503: return "503 Service Unavailable";
            case 504: return "504 Gateway Timeout";
            default: return code + " Error";
        }
    }

    private static void WriteJsonError(Stream stream, string status, string message, int retryAfter)
    {
        var json = "{\"ok\":false,\"error\":" + Json.Escape(message ?? "请求失败") + "}";
        WriteResponse(stream, status, "application/json; charset=utf-8", json, isHtml: false, includeBody: true, retryAfter: retryAfter);
    }

    private static void WriteResponse(Stream stream, string status, string contentType, string body, bool isHtml, bool includeBody, int retryAfter)
    {
        var bytes = Encoding.UTF8.GetBytes(body ?? "");
        var sb = new StringBuilder(256);
        sb.Append("HTTP/1.1 ").Append(status).Append("\r\n");
        sb.Append("Content-Type: ").Append(contentType).Append("\r\n");
        sb.Append("Content-Length: ").Append(bytes.Length).Append("\r\n");
        sb.Append("Cache-Control: no-store\r\n");
        sb.Append("X-Content-Type-Options: nosniff\r\n");
        sb.Append("Referrer-Policy: no-referrer\r\n");
        sb.Append("X-Frame-Options: DENY\r\n");
        if (isHtml) sb.Append("Content-Security-Policy: ").Append(CspHeader).Append("\r\n");
        if (retryAfter > 0) sb.Append("Retry-After: ").Append(retryAfter).Append("\r\n");
        sb.Append("Connection: close\r\n\r\n");
        var headBytes = Encoding.ASCII.GetBytes(sb.ToString());
        stream.Write(headBytes, 0, headBytes.Length);
        if (includeBody && bytes.Length > 0) stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }

    private const string MobilePage = @"<!DOCTYPE html>
<html lang=""zh-CN"">
<head>
<meta charset=""utf-8"">
<meta name=""viewport"" content=""width=device-width,initial-scale=1,viewport-fit=cover"">
<meta name=""referrer"" content=""no-referrer"">
<title>Music Toppin · 手机遥控</title>
<style>
  :root{--bg:#0f1117;--card:#171a23;--alt:#1e2330;--line:#2d3445;--txt:#f2f5fa;--sub:#9aa7ba;--acc:#ff3b30;--ok:#34d399;--warn:#fbbf24;--bad:#f87171;}
  *{box-sizing:border-box;-webkit-tap-highlight-color:transparent;}
  html,body{margin:0;padding:0;background:var(--bg);color:var(--txt);font-family:-apple-system,BlinkMacSystemFont,'Segoe UI','Microsoft YaHei UI',sans-serif;overflow-x:hidden;}
  body{padding:calc(12px + env(safe-area-inset-top)) calc(12px + env(safe-area-inset-right)) calc(24px + env(safe-area-inset-bottom)) calc(12px + env(safe-area-inset-left));max-width:560px;margin:0 auto;}
  .top{display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:10px;}
  .brand{font-size:17px;font-weight:700;}
  .badge{display:inline-block;padding:3px 9px;border-radius:999px;font-size:12px;font-weight:700;background:var(--alt);color:var(--txt);border:1px solid var(--line);}
  .badge.host{background:rgba(255,59,48,.18);border-color:rgba(255,59,48,.5);color:#ff948d;}
  .badge.admin{background:rgba(56,189,248,.16);border-color:rgba(56,189,248,.45);color:#93dcff;}
  .banner{display:none;padding:10px 12px;border-radius:10px;margin-bottom:10px;font-size:13px;background:rgba(248,113,113,.15);border:1px solid rgba(248,113,113,.45);color:#fecaca;}
  .banner.on{display:block;}
  .card{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:12px;margin-bottom:10px;}
  .ctitle{font-size:12px;font-weight:700;color:var(--sub);margin:0 0 8px;display:flex;justify-content:space-between;align-items:center;}
  .song{font-size:18px;font-weight:700;line-height:1.3;word-break:break-word;}
  .meta{font-size:13px;color:var(--sub);margin-top:4px;word-break:break-word;}
  .pbar{height:5px;border-radius:999px;background:var(--alt);overflow:hidden;margin-top:10px;}
  .pbar i{display:block;height:100%;width:0;background:var(--acc);}
  .ptimes{display:flex;justify-content:space-between;font-size:12px;color:var(--sub);margin-top:4px;}
  .row{display:flex;gap:8px;align-items:center;}
  .row.wrap{flex-wrap:wrap;}
  input[type=text]{flex:1;min-width:0;height:44px;border-radius:10px;border:1px solid var(--line);background:var(--alt);color:var(--txt);padding:0 12px;font-size:16px;outline:none;}
  input[type=text]:focus{border-color:var(--acc);}
  button{min-height:44px;padding:0 12px;border-radius:10px;border:1px solid var(--line);background:var(--alt);color:var(--txt);font-size:14px;font-weight:600;cursor:pointer;}
  button:disabled{opacity:.42;cursor:not-allowed;}
  button.pri{background:var(--acc);border-color:var(--acc);color:#fff;}
  button.dan{background:rgba(248,113,113,.14);border-color:rgba(248,113,113,.4);color:#fca5a5;}
  button.act{background:rgba(255,59,48,.22);border-color:var(--acc);color:#fff;}
  button.sm{min-height:44px;padding:0 10px;font-size:12px;}
  .grid4{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px;}
  .styles{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px;}
  #outroStyleBtns button{min-height:44px;height:auto;padding:8px 10px;font-size:12px;line-height:1.25;white-space:normal;word-break:break-word;overflow-wrap:break-word;}
  .vol{display:flex;align-items:center;gap:10px;margin-top:10px;}
  .vol input[type=range]{flex:1;min-width:0;height:36px;accent-color:var(--acc);}
  .qitem{padding:9px 0;border-top:1px solid var(--line);}
  .qitem:first-child{border-top:none;padding-top:2px;}
  .qname{font-size:14px;font-weight:600;word-break:break-word;}
  .qsub{font-size:12px;color:var(--sub);margin:2px 0 6px;word-break:break-word;}
  .qops{display:flex;gap:6px;flex-wrap:wrap;}
  .dm{font-size:13px;line-height:1.45;color:var(--txt);padding:3px 0;word-break:break-word;}
  .muted{font-size:13px;color:var(--sub);}
  .toast{position:fixed;left:12px;right:12px;bottom:calc(14px + env(safe-area-inset-bottom));max-width:536px;margin:0 auto;padding:10px 14px;border-radius:10px;font-size:14px;background:#202636;border:1px solid var(--line);color:var(--txt);display:none;z-index:20;word-break:break-word;}
  .toast.on{display:block;}
  .toast.ok{border-color:rgba(52,211,153,.6);color:#a7f3d0;}
  .toast.bad{border-color:rgba(248,113,113,.65);color:#fecaca;}
  .modal{position:fixed;inset:0;background:rgba(0,0,0,.62);display:flex;align-items:center;justify-content:center;padding:20px;z-index:30;}
  .modalbox{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:16px;max-width:340px;width:100%;}
  .modalmsg{font-size:14px;line-height:1.5;margin-bottom:14px;word-break:break-word;}
  .modalbtns{display:flex;gap:8px;}
  .modalbtns button{flex:1;}
  .plmodes{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:8px;}
  .guard-details summary{cursor:pointer;list-style:none;font-size:13px;font-weight:700;color:var(--warn);padding:4px 0;user-select:none;}
  .guard-details summary::-webkit-details-marker{display:none;}
  .guard-body{margin-top:10px;padding-top:10px;border-top:1px dashed var(--line);display:flex;flex-direction:column;gap:10px;}
  .guard-chk{display:flex;align-items:center;gap:8px;font-size:13px;color:var(--txt);cursor:pointer;min-height:36px;}
  .guard-chk input{width:20px;height:20px;accent-color:var(--warn);}
  .holdbtn{position:relative;overflow:hidden;width:100%;user-select:none;-webkit-user-select:none;touch-action:none;}
  .holdbtn i{position:absolute;left:0;top:0;bottom:0;width:0;background:rgba(251,191,36,.32);pointer-events:none;}
  .holdbtn span{position:relative;z-index:1;}
  .banner.warn{background:rgba(251,191,36,.16);border-color:rgba(251,191,36,.5);color:#fde68a;}
  .hidden{display:none !important;}
</style>
</head>
<body>
  <div class=""top"">
    <div class=""brand"">Music Toppin 遥控台</div>
    <div style=""display:flex;gap:6px;align-items:center;""><span id=""svcState"" class=""badge"">连接中</span><span id=""roleBadge"" class=""badge"">未连接</span></div>
  </div>
  <div id=""banner"" class=""banner""></div>
  <div id=""outroBanner"" class=""banner warn hidden"">当前处于下播感谢模式 · 已停止接收新点歌（下次启动自动恢复直播）</div>
  <div id=""app"" class=""hidden"">
    <div class=""card"">
      <div class=""ctitle""><span>直播状态</span><span id=""connLabel""></span></div>
      <div id=""liveInfo"" class=""muted""></div>
      <div id=""lastResult"" class=""meta""></div>
    </div>

    <div class=""card"">
      <div class=""ctitle""><span>当前播放</span><span id=""playState""></span></div>
      <div id=""nowTitle"" class=""song"">当前没有播放</div>
      <div id=""nowSub"" class=""meta""></div>
      <div id=""progWrap"" class=""hidden"">
        <div class=""pbar""><i id=""progFill""></i></div>
        <div class=""ptimes""><span id=""posTxt"">0:00</span><span id=""durTxt"">0:00</span></div>
      </div>
    </div>

    <div class=""card"">
      <div class=""ctitle""><span>本地搜歌代点</span><span id=""reqRoleTip""></span></div>
      <div class=""row"">
        <input id=""reqInput"" type=""text"" maxlength=""100"" placeholder=""歌名 / wy / qq / local / id: / BV"">
        <button id=""reqBtn"" class=""pri"" type=""button"">代点</button>
      </div>
    </div>

    <div id=""hostCard"" class=""card hidden"">
      <div class=""ctitle""><span>播放与外观（仅主机）</span></div>
      <div class=""grid4"">
        <button id=""btnPrev"" type=""button"">上一首</button>
        <button id=""btnNext"" type=""button"">下一首</button>
        <button id=""btnReplay"" type=""button"">重播当前</button>
        <button id=""btnPause"" type=""button"">暂停</button>
      </div>
      <div id=""pauseTip"" class=""muted"" style=""margin-top:6px;""></div>
      <div class=""vol"">
        <span class=""muted"">音量</span>
        <input id=""volSlider"" type=""range"" min=""0"" max=""100"" step=""1"" value=""60"">
        <span id=""volVal"" style=""width:38px;text-align:right;font-weight:700;"">60%</span>
      </div>
      <div class=""ctitle"" style=""margin-top:12px;""><span>默认歌单轮播</span><span id=""plModeState""></span></div>
      <div class=""plmodes"" id=""plModeBtns""></div>
      <div class=""ctitle"" style=""margin-top:12px;""><span>HUD 样式</span><span id=""hudState""></span></div>
      <div class=""styles"" id=""styleBtns""></div>
      <div class=""row"" style=""margin-top:8px;"">
        <button id=""btnHudToggle"" type=""button"" style=""flex:1;"">显示 / 隐藏桌面浮窗</button>
      </div>
      <div id=""hudTip"" class=""muted"" style=""margin-top:4px;""></div>
    </div>

    <div id=""outroCard"" class=""card hidden"">
      <div class=""ctitle""><span>下播画面风格</span><span id=""outroStyleState"" style=""text-align:right;margin-left:8px;""></span></div>
      <div class=""styles"" id=""outroStyleBtns"" style=""margin-bottom:8px;""></div>
      <div id=""outroCurtainRow"" class=""row hidden"" style=""margin-bottom:10px;align-items:center;"">
        <span class=""muted"" style=""flex:1;"">影院幕布：<strong id=""outroCurtainState"">已拉开</strong></span>
        <button id=""btnOutroCurtain"" type=""button"" class=""sm"">合上幕布</button>
      </div>
      <div class=""muted"" style=""margin-bottom:10px;"">风格点击立即生效并同步桌面下拉；下播背景图/视频请在电脑「下播设置」中选择。</div>
      <details id=""outroGuard"" class=""guard-details"">
        <summary>下播感谢与收尾控制（防误触保护，点击展开）</summary>
        <div class=""guard-body"">
          <div class=""muted"">开启后将停止接收新点歌，并把 OBS 叠层切换为下播感谢画面；下次启动自动恢复直播模式。</div>
          <label class=""guard-chk""><input id=""outroUnlock"" type=""checkbox""><span>我确认要操作下播感谢模式</span></label>
          <button id=""btnOutroHold"" class=""holdbtn dan"" type=""button"" disabled><i id=""outroHoldFill""></i><span id=""outroHoldLabel"">长按 1.5 秒开启下播感谢模式</span></button>
        </div>
      </details>
    </div>

    <div class=""card"">
      <div class=""ctitle"">
        <span id=""queueTitle"">待播队列</span>
        <button id=""btnClearQueue"" class=""dan sm hidden"" type=""button"">清空队列</button>
      </div>
      <div id=""queueList"" class=""muted"">队列为空</div>
    </div>

    <div class=""card"">
      <div class=""ctitle""><span>最近弹幕（只读）</span></div>
      <div id=""dmList"" class=""muted"">暂无弹幕</div>
    </div>

  </div>
  <div id=""confirmModal"" class=""modal hidden"" role=""dialog"" aria-modal=""true"" aria-labelledby=""confirmMsg"">
    <div class=""modalbox"">
      <div id=""confirmMsg"" class=""modalmsg""></div>
      <div class=""modalbtns"">
        <button id=""confirmCancel"" type=""button"">取消</button>
        <button id=""confirmOk"" class=""dan"" type=""button"">确定清空</button>
      </div>
    </div>
  </div>
  <div id=""toast"" class=""toast""></div>
<script>

(function(){
  'use strict';
  var TOKEN_KEY = 'mt_remote_token';
  var STYLE_NAMES = ['击杀播报','极简','环状毛玻璃','守望先锋模式','黑胶卡片','液态玻璃封面卡','灵动岛音浪胶囊','极简电影字幕','日系杂志侧标','逐字流光歌词','无框 LED 点阵灯牌','经典 GameBoy LCD','Hi-Fi 荧光管功放屏'];
  var PL_MODES = ['顺序播放','随机洗牌','时间权重随机'];
  var OUTRO_STYLES = ['苹果液态玻璃','复古影院剧场','深夜黑胶电台','全画幅留白','日系明信片 / 拍立得','中古奇幻 · 冬日壁炉','白大理石 · 鎏金浮雕','赛博朋克 · 雨夜霓虹','夏日清凉午后','治愈猫咖 · 喵呜茶话会'];
  var outroHoldTimer = null;
  var outroHoldRaf = null;
  var outroHoldStart = 0;
  var OUTRO_HOLD_MS = 1500;
  var token = '';
  var pollTimer = null;
  var inflight = false;
  var pollPending = false;
  var stateEpoch = 0;
  var stopped = false;
  var failCount = 0;
  var curState = null;
  var volTimer = null;
  var volPending = null;
  var toastTimer = null;
  var busy = {};
  var confirmCallback = null;

  function el(id){ return document.getElementById(id); }
  function setSvc(text){ el('svcState').textContent = text; }
  function showBanner(msg){ var b = el('banner'); b.textContent = msg; b.className = msg ? 'banner on' : 'banner'; }
  function showToast(msg, ok){
    var t = el('toast');
    t.textContent = msg;
    t.className = 'toast on ' + (ok ? 'ok' : 'bad');
    if (toastTimer) clearTimeout(toastTimer);
    toastTimer = setTimeout(function(){ t.className = 'toast'; }, 2800);
  }
  function formatVol(v){
    v = Math.max(0, Math.min(100, Math.floor(Number(v) || 0)));
    return v === 0 ? '静音' : v + '%';
  }
  function fmtTime(sec){
    sec = Math.max(0, Math.floor(Number(sec) || 0));
    var m = Math.floor(sec / 60), s = sec % 60;
    return m + ':' + (s < 10 ? '0' : '') + s;
  }

  function readToken(){
    var h = location.hash || '';
    if (h.indexOf('#t=') === 0) {
      var fromHash = '';
      try { fromHash = decodeURIComponent(h.substring(3)).trim(); } catch(e) { try { sessionStorage.removeItem(TOKEN_KEY); } catch(e2) {} return ''; }
      if (/^[A-Za-z0-9\-_]{22,128}$/.test(fromHash)) {
        try { sessionStorage.setItem(TOKEN_KEY, fromHash); } catch(e) {}
        return fromHash;
      }
      try { sessionStorage.removeItem(TOKEN_KEY); } catch(e) {}
      return '';
    }
    try {
      var saved = sessionStorage.getItem(TOKEN_KEY) || '';
      if (/^[A-Za-z0-9\-_]{22,128}$/.test(saved)) return saved;
    } catch(e) {}
    return '';
  }

  function authLost(){
    stopped = true;
    try { sessionStorage.removeItem(TOKEN_KEY); } catch(e) {}
    el('app').className = 'hidden';
    setSvc('链接已失效');
    showBanner('链接已失效，请重新扫描电脑端二维码');
  }

  function fetchWithTimeout(url, opts, ms){
    var ctrl = typeof AbortController !== 'undefined' ? new AbortController() : null;
    if (ctrl) opts.signal = ctrl.signal;
    var timer = setTimeout(function(){ if (ctrl) ctrl.abort(); }, ms);
    return fetch(url, opts).finally(function(){ clearTimeout(timer); });
  }

  function schedulePoll(ms){
    if (pollTimer) clearTimeout(pollTimer);
    if (stopped || document.hidden) return;
    pollTimer = setTimeout(poll, ms);
  }

  function poll(){
    if (stopped || document.hidden) return;
    if (inflight) { pollPending = true; return; }
    inflight = true;
    var epoch = stateEpoch;
    fetchWithTimeout('/api/state', { method:'GET', headers:{ 'X-MT-Token': token } }, 5000)
      .then(function(res){
        if (res.status === 401){ authLost(); return null; }
        if (res.status === 429){ throw new Error('请求过于频繁，正在重试'); }
        if (!res.ok){ throw new Error('连接异常（' + res.status + '）'); }
        return res.json();
      })
      .then(function(data){
        if (!data || epoch !== stateEpoch) return;
        failCount = 0;
        showBanner('');
        setSvc('已连接');
        render(data);
        schedulePoll(2000);
      })
      .catch(function(){
        if (stopped || epoch !== stateEpoch) return;
        failCount++;
        var wait = Math.min(8000, 2000 * Math.pow(2, Math.min(failCount - 1, 2)));
        setSvc(failCount > 1 ? '重试中' : '已断开');
        showBanner('连接断开，正在重试…');
        schedulePoll(wait);
      })
      .finally(function(){
        inflight = false;
        if (pollPending && !stopped && !document.hidden){ pollPending = false; poll(); }
      });
  }

  function postAction(route, body, key){
    if (stopped) return;
    key = key || route;
    if (busy[key]) return;
    busy[key] = true;
    if (curState) render(curState);
    fetchWithTimeout(route, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-MT-Token': token },
      body: JSON.stringify(body || {})
    }, 6000)
    .then(function(res){
      return res.json().catch(function(){ return { ok:false, error:'HTTP ' + res.status }; }).then(function(d){
        return { status: res.status, data: d };
      });
    })
    .then(function(r){
      if (r.status === 401){ authLost(); return; }
      if (r.data && r.data.ok){
        showToast(r.data.message || '操作成功', true);
        stateEpoch++;
        pollPending = true;
        if (!inflight) { pollPending = false; poll(); }
      } else {
        showToast((r.data && r.data.error) ? r.data.error : '操作失败', false);
      }
    })
    .catch(function(){ showToast('网络请求失败，请重试', false); })
    .finally(function(){
      delete busy[key];
      if (!stopped && curState) render(curState);
      if (key === 'volume' && volPending !== null && !stopped) setTimeout(sendVolume, 0);
      if (pollPending && !inflight && !stopped && !document.hidden){ pollPending = false; poll(); }
    });
  }

  function askConfirm(msg, onOk, okLabel){
    el('confirmMsg').textContent = msg;
    el('confirmOk').textContent = okLabel || '确定清空';
    confirmCallback = onOk;
    el('confirmModal').className = 'modal';
    try { el('confirmCancel').focus(); } catch(e) {}
  }
  function closeConfirm(ok){
    el('confirmModal').className = 'modal hidden';
    var cb = confirmCallback;
    confirmCallback = null;
    if (ok && cb) cb();
  }

  function buildStyleButtons(){
    var wrap = el('styleBtns');
    wrap.textContent = '';
    for (var si = 0; si < STYLE_NAMES.length; si++){
      (function(idx){
        var b = document.createElement('button');
        b.type = 'button';
        b.textContent = idx + ' ' + STYLE_NAMES[idx];
        b.onclick = function(){ postAction('/api/action/style', { value: idx }, 'style'); };
        wrap.appendChild(b);
      })(si);
    }
    var pmWrap = el('plModeBtns');
    if (pmWrap){
      pmWrap.textContent = '';
      for (var pi = 0; pi < PL_MODES.length; pi++){
        (function(idx){
          var pb = document.createElement('button');
          pb.type = 'button';
          pb.textContent = PL_MODES[idx];
          pb.onclick = function(){ postAction('/api/action/playlist/mode', { value: idx }, 'playlistMode'); };
          pmWrap.appendChild(pb);
        })(pi);
      }
    }
    var osWrap = el('outroStyleBtns');
    if (osWrap){
      osWrap.textContent = '';
      for (var oi = 0; oi < OUTRO_STYLES.length; oi++){
        (function(idx){
          var ob = document.createElement('button');
          ob.type = 'button';
          ob.textContent = idx + ' ' + OUTRO_STYLES[idx];
          ob.title = OUTRO_STYLES[idx];
          ob.onclick = function(){ postAction('/api/action/outro/style', { value: idx }, 'outroStyle'); };
          osWrap.appendChild(ob);
        })(oi);
      }
    }
    var btnCurt = el('btnOutroCurtain');
    if (btnCurt){
      btnCurt.onclick = function(){
        var curClosed = !!(curState && curState.controls && curState.controls.outroCurtainClosed);
        postAction('/api/action/outro/curtain', { closed: !curClosed }, 'outroCurtain');
      };
    }
  }
  function resetOutroHold(){
    if (outroHoldTimer){ clearTimeout(outroHoldTimer); outroHoldTimer = null; }
    if (outroHoldRaf){ cancelAnimationFrame(outroHoldRaf); outroHoldRaf = null; }
    outroHoldStart = 0;
    var f = el('outroHoldFill');
    if (f) f.style.width = '0%';
  }
  function updateOutroUi(isHost, outroOn){
    var card = el('outroCard');
    var banner = el('outroBanner');
    if (banner) banner.className = outroOn ? 'banner warn' : 'banner warn hidden';
    if (!card) return;
    card.className = isHost ? 'card' : 'card hidden';
    var unlock = el('outroUnlock');
    var btn = el('btnOutroHold');
    var lbl = el('outroHoldLabel');
    if (lbl) lbl.textContent = outroOn ? '长按 1.5 秒退出下播感谢模式' : '长按 1.5 秒开启下播感谢模式';
    if (btn) btn.disabled = !(unlock && unlock.checked) || !!busy['outro'];
  }

  function render(st){
    if (stopped) return;
    curState = st;
    el('app').className = '';
    var isHost = st.role === 'host';
    var badge = el('roleBadge');
    badge.textContent = st.roleLabel || (isHost ? '主机' : '房管');
    badge.className = 'badge ' + (isHost ? 'host' : 'admin');
    el('reqRoleTip').textContent = isHost ? '记作：手机遥控' : '记作：房管遥控';
    el('reqBtn').disabled = !!busy['request'];

    var live = st.live || {};
    el('connLabel').textContent = live.connected ? '已连接' : '未连接';
    var liveStatusText = live.status === 1 ? '直播中' : (live.status === 2 ? '轮播' : (live.status === 0 ? '未开播' : '未知'));
    var liveTxt = live.connected
      ? ('房间 ' + live.roomId + ' · ' + liveStatusText + ' · 弹幕 ' + (live.danmakuCount || 0) + ' 条')
      : '未连接直播间';
    el('liveInfo').textContent = liveTxt;
    el('lastResult').textContent = live.lastResult ? ('最近：' + live.lastResult) : '';

    var now = st.now || {};
    el('playState').textContent = now.hasTrack ? (now.paused ? '已暂停' : (now.playing ? '播放中' : '停止/缓冲')) : '空闲';
    el('nowTitle').textContent = now.hasTrack ? (now.title || '未知曲目') : '当前没有播放';
    var sub = [];
    if (now.artist) sub.push(now.artist);
    if (now.platform) sub.push(now.platform);
    if (now.requester) sub.push('点歌人：' + now.requester);
    el('nowSub').textContent = sub.join(' · ');
    if (now.hasTrack && now.hasTimeline && now.duration > 0){
      el('progWrap').className = '';
      el('posTxt').textContent = fmtTime(now.position);
      el('durTxt').textContent = fmtTime(now.duration);
      var pct = Math.max(0, Math.min(100, (now.position / now.duration) * 100));
      el('progFill').style.width = pct.toFixed(1) + '%';
    } else {
      el('progWrap').className = 'hidden';
    }

    var hostCard = el('hostCard');
    var clrBtn = el('btnClearQueue');
    if (isHost){
      hostCard.className = 'card';
      clrBtn.className = 'dan sm';
      el('btnPrev').disabled = !!busy['prev'];
      el('btnNext').disabled = !!busy['next'];
      el('btnReplay').disabled = !now.canReplay || !!busy['replay'];
      var pauseBtn = el('btnPause');
      pauseBtn.disabled = !now.canPause || !!busy['pause'];
      pauseBtn.textContent = now.paused ? '继续播放' : '暂停';
      el('pauseTip').textContent = now.canPause ? '' : '仅应用内音频支持暂停（外部播放器 / B站视频不支持）';

      var ctl = st.controls || {};
      var slider = el('volSlider');
      var shownVol = volPending !== null ? volPending : (ctl.volume != null ? ctl.volume : 60);
      if (volPending === null && document.activeElement !== slider) {
        slider.value = String(ctl.volume != null ? ctl.volume : 60);
      }
      el('volVal').textContent = formatVol(shownVol);
      el('hudState').textContent = ctl.hudVisible ? '浮窗已显示' : '浮窗已隐藏';
      el('btnHudToggle').disabled = !ctl.canToggleHud || !!busy['hud'];
      el('btnHudToggle').textContent = ctl.hudVisible ? '隐藏桌面浮窗' : '显示桌面浮窗';
      el('hudTip').textContent = ctl.style === 3 ? '守望先锋模式只在 OBS 浏览器源显示' : '';

      var btns = el('styleBtns').children;
      for (var bi = 0; bi < btns.length; bi++){
        btns[bi].className = ctl.style === bi ? 'act' : '';
        btns[bi].disabled = !!busy['style'];
      }
      var pmBtns = el('plModeBtns') ? el('plModeBtns').children : [];
      var curPm = (ctl.playlistMode != null) ? ctl.playlistMode : 0;
      el('plModeState').textContent = ctl.playlistModeName || PL_MODES[curPm] || '';
      for (var pmi = 0; pmi < pmBtns.length; pmi++){
        pmBtns[pmi].className = curPm === pmi ? 'act' : '';
        pmBtns[pmi].disabled = !!busy['playlistMode'];
      }
      var osBtns = el('outroStyleBtns') ? el('outroStyleBtns').children : [];
      var curOs = (ctl.outroStyle != null) ? ctl.outroStyle : 0;
      var osState = el('outroStyleState');
      if (osState) osState.textContent = ctl.outroStyleName || OUTRO_STYLES[curOs] || '';
      for (var osi = 0; osi < osBtns.length; osi++){
        osBtns[osi].className = curOs === osi ? 'act' : '';
        osBtns[osi].disabled = !!busy['outroStyle'];
      }
      var curtRow = el('outroCurtainRow');
      var curtClosed = !!ctl.outroCurtainClosed;
      if (curtRow) curtRow.className = curOs === 1 ? 'row' : 'row hidden';
      var curtState = el('outroCurtainState');
      if (curtState) curtState.textContent = curtClosed ? '已合上' : '已拉开';
      var curtBtn = el('btnOutroCurtain');
      if (curtBtn){
        curtBtn.textContent = curtClosed ? '拉开幕布' : '合上幕布';
        curtBtn.disabled = !!busy['outroCurtain'];
      }
      updateOutroUi(true, !!ctl.outroMode);
    } else {
      hostCard.className = 'card hidden';
      clrBtn.className = 'dan sm hidden';
      updateOutroUi(false, !!(st.controls && st.controls.outroMode));
    }
    clrBtn.disabled = !!busy['queueClear'];

    var q = st.queue || [];
    el('queueTitle').textContent = '待播队列（' + q.length + '）';
    var qBox = el('queueList');
    qBox.textContent = '';
    if (q.length === 0){
      qBox.className = 'muted';
      qBox.textContent = '队列为空';
    } else {
      qBox.className = '';
      for (var i = 0; i < q.length; i++){
        (function(item, idx){
          var row = document.createElement('div');
          row.className = 'qitem';
          var nm = document.createElement('div');
          nm.className = 'qname';
          nm.textContent = item.index + '. ' + (item.pinned ? '📌 ' : (item.priorityTier > 0 ? '⚡ ' : '')) + (item.name || '');
          var sb = document.createElement('div');
          sb.className = 'qsub';
          var parts = [];
          if (item.requester) parts.push('点歌：' + item.requester);
          if (item.platform) parts.push(item.platform);
          if (item.resolving) parts.push('解析中');
          sb.textContent = parts.join(' · ');
          var ops = document.createElement('div');
          ops.className = 'qops';

          var kUp = 'qmove:' + item.id + ':-1';
          var kDn = 'qmove:' + item.id + ':1';
          var kPin = 'qpromote:' + item.id;
          var kRm = 'qremove:' + item.id;
          var up = document.createElement('button'); up.className='sm'; up.type='button'; up.textContent='上移'; up.disabled = idx === 0 || !!busy[kUp];
          up.onclick = function(){ postAction('/api/action/queue/move', { id: item.id, dir: -1 }, kUp); };
          var dn = document.createElement('button'); dn.className='sm'; dn.type='button'; dn.textContent='下移'; dn.disabled = idx === q.length - 1 || !!busy[kDn];
          dn.onclick = function(){ postAction('/api/action/queue/move', { id: item.id, dir: 1 }, kDn); };
          var pin = document.createElement('button'); pin.className='sm'; pin.type='button'; pin.textContent='置顶'; pin.disabled = idx === 0 || !!busy[kPin];
          pin.onclick = function(){ postAction('/api/action/queue/promote', { id: item.id }, kPin); };
          var rm = document.createElement('button'); rm.className='sm dan'; rm.type='button'; rm.textContent='移除'; rm.disabled = !!busy[kRm];
          rm.onclick = function(){ postAction('/api/action/queue/remove', { id: item.id }, kRm); };

          ops.appendChild(up); ops.appendChild(dn); ops.appendChild(pin); ops.appendChild(rm);
          row.appendChild(nm); row.appendChild(sb); row.appendChild(ops);
          qBox.appendChild(row);
        })(q[i], i);
      }
    }

    var dms = st.danmaku || [];
    var dmBox = el('dmList');
    dmBox.textContent = '';
    if (dms.length === 0){
      dmBox.className = 'muted';
      dmBox.textContent = '暂无弹幕';
    } else {
      dmBox.className = '';
      for (var d = 0; d < dms.length; d++){
        var ln = document.createElement('div');
        ln.className = 'dm';
        ln.textContent = dms[d];
        dmBox.appendChild(ln);
      }
    }
  }

  function sendVolume(){
    if (stopped || volPending === null) return;
    if (busy['volume']) { volTimer = setTimeout(sendVolume, 220); return; }
    var v = volPending;
    volPending = null;
    postAction('/api/action/volume', { value: v }, 'volume');
  }

  el('reqBtn').onclick = function(){
    var inp = el('reqInput');
    var v = (inp.value || '').trim();
    if (!v){ showToast('请输入歌名或指令', false); return; }
    postAction('/api/action/request', { query: v }, 'request');
    inp.value = '';
  };
  el('reqInput').addEventListener('keydown', function(e){
    if (e.key === 'Enter'){ e.preventDefault(); el('reqBtn').click(); }
  });
  el('btnPrev').onclick = function(){ postAction('/api/action/playback/prev', {}, 'prev'); };
  el('btnNext').onclick = function(){ postAction('/api/action/playback/next', {}, 'next'); };
  el('btnReplay').onclick = function(){ postAction('/api/action/playback/replay', {}, 'replay'); };
  el('btnPause').onclick = function(){
    var paused = curState && curState.now && curState.now.paused;
    postAction(paused ? '/api/action/playback/resume' : '/api/action/playback/pause', {}, 'pause');
  };
  el('btnHudToggle').onclick = function(){
    var vis = curState && curState.controls ? !!curState.controls.hudVisible : true;
    postAction('/api/action/hud', { visible: !vis }, 'hud');
  };
  el('btnClearQueue').onclick = function(){
    askConfirm('确定清空全部待播队列吗？（不影响当前播放）', function(){
      postAction('/api/action/queue/clear', {}, 'queueClear');
    }, '确定清空');
  };
  var outroGuardEl = el('outroGuard');
  var outroUnlockEl = el('outroUnlock');
  var outroHoldBtn = el('btnOutroHold');
  if (outroGuardEl){
    outroGuardEl.addEventListener('toggle', function(){
      if (!outroGuardEl.open){
        if (outroUnlockEl) outroUnlockEl.checked = false;
        resetOutroHold();
        updateOutroUi(!!(curState && curState.role === 'host'), !!(curState && curState.controls && curState.controls.outroMode));
      }
    });
  }
  if (outroUnlockEl){
    outroUnlockEl.addEventListener('change', function(){
      resetOutroHold();
      updateOutroUi(!!(curState && curState.role === 'host'), !!(curState && curState.controls && curState.controls.outroMode));
    });
  }
  function startOutroHold(e){
    if (outroHoldBtn.disabled) return;
    if (e && e.cancelable) e.preventDefault();
    resetOutroHold();
    outroHoldStart = Date.now();
    var step = function(){
      if (!outroHoldStart) return;
      var pct = Math.min(100, ((Date.now() - outroHoldStart) / OUTRO_HOLD_MS) * 100);
      var f = el('outroHoldFill');
      if (f) f.style.width = pct.toFixed(1) + '%';
      if (pct < 100) outroHoldRaf = requestAnimationFrame(step);
    };
    outroHoldRaf = requestAnimationFrame(step);
    outroHoldTimer = setTimeout(function(){
      resetOutroHold();
      var currentlyOn = !!(curState && curState.controls && curState.controls.outroMode);
      var targetOn = !currentlyOn;
      var msg = targetOn
        ? '确定开启「下播感谢模式」吗？开启后停止接收新点歌，OBS 叠层切为「' + ((curState && curState.controls && curState.controls.outroStyleName) || '当前所选下播画面') + '」感谢画面，下次启动自动恢复直播模式。'
        : '确定退出「下播感谢模式」并恢复正常直播点歌吗？';
      askConfirm(msg, function(){
        if (outroUnlockEl) outroUnlockEl.checked = false;
        if (outroGuardEl) outroGuardEl.open = false;
        updateOutroUi(!!(curState && curState.role === 'host'), currentlyOn);
        postAction('/api/action/outro', { enabled: targetOn, confirm: true }, 'outro');
      }, targetOn ? '确认开启' : '确认退出');
    }, OUTRO_HOLD_MS);
  }
  if (outroHoldBtn){
    outroHoldBtn.addEventListener('touchstart', startOutroHold);
    outroHoldBtn.addEventListener('touchend', resetOutroHold);
    outroHoldBtn.addEventListener('touchcancel', resetOutroHold);
    outroHoldBtn.addEventListener('mousedown', startOutroHold);
    outroHoldBtn.addEventListener('mouseup', resetOutroHold);
    outroHoldBtn.addEventListener('mouseleave', resetOutroHold);
  }
  el('confirmCancel').onclick = function(){ closeConfirm(false); };
  el('confirmOk').onclick = function(){ closeConfirm(true); };
  el('confirmModal').addEventListener('click', function(e){ if (e.target === el('confirmModal')) closeConfirm(false); });
  document.addEventListener('keydown', function(e){
    if (el('confirmModal').className.indexOf('hidden') < 0 && (e.key === 'Escape' || e.key === 'Esc')){ e.preventDefault(); closeConfirm(false); }
  });
  el('volSlider').addEventListener('input', function(){
    var v = parseInt(this.value, 10);
    volPending = v;
    el('volVal').textContent = formatVol(v);
    if (volTimer) clearTimeout(volTimer);
    volTimer = setTimeout(function(){ volTimer = null; sendVolume(); }, 380);
  });
  el('volSlider').addEventListener('change', function(){
    var v = parseInt(this.value, 10);
    volPending = v;
    if (volTimer){ clearTimeout(volTimer); volTimer = null; }
    sendVolume();
  });
  document.addEventListener('visibilitychange', function(){
    if (document.hidden){ if (pollTimer) clearTimeout(pollTimer); }
    else if (!stopped && token){ poll(); }
  });

  buildStyleButtons();
  token = readToken();
  if (!token){
    setSvc('未连接');
    showBanner('链接不完整，请重新扫描电脑端二维码');
    return;
  }
  poll();
})();

</script>
</body>
</html>";
}
