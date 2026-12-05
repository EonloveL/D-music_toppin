using Microsoft.Win32;

namespace MusicToppin;

/// <summary>一个音乐客户端的安装/运行/登录状态（对应参考工具「播放器检查」那张表）。</summary>
internal sealed class ClientStatus
{
    public string Name = "";
    public string InstallPath = "";
    public string ExePath = "";
    public bool Installed;
    public bool Running;
    public string LoginText = "未知";
}

/// <summary>
/// 检测本机音乐客户端：已安装 / 运行中 / 是否登录（网易云、QQ 音乐；酷狗按需求先移除）。
///
/// 登录态信号（本地记录为主，不猜密码）：
///   网易云  —— 客户端 CEF 的 cookie（MUSIC_U），NeteaseClient 负责解密；检查昵称时会联网
///   QQ 音乐 —— 内嵌 chromium 的 cookie（pt2gguin），兼容 ComData\qmcomdata.ini
/// </summary>
internal static class SourceCheck
{
    public static List<ClientStatus> CheckAll()
    {
        return new List<ClientStatus>
        {
            CheckNetease(),
            CheckQQMusic()
        };
    }

    /// <summary>QQ 音乐客户端是否已登录（读本地 cookie 库，用于自动路由）。</summary>
    public static bool IsQQMusicClientLoggedIn()
    {
        try { return CheckQQMusic().LoginText.StartsWith("已登录", StringComparison.Ordinal); }
        catch { return false; }
    }

    public static string Describe()
    {
        var lines = new List<string>();
        foreach (var status in CheckAll())
        {
            lines.Add(status.Name + "：" + StateText(status) + "（登录：" + status.LoginText + "）");
        }
        return string.Join(Environment.NewLine, lines);
    }

    public static string StateText(ClientStatus status)
    {
        return (status.Installed ? "已安装" : "未安装") + " · " + (status.Running ? "运行中" : "未运行");
    }

    // ---- 网易云 ----

    private static ClientStatus CheckNetease()
    {
        var status = new ClientStatus { Name = "网易云音乐" };

        status.ExePath = FindProcessPath("cloudmusic") ?? FindExe(
            @"C:\Program Files\Netease\CloudMusic\cloudmusic.exe",
            @"C:\Program Files (x86)\Netease\CloudMusic\cloudmusic.exe");

        status.InstallPath = NeteaseClient.ProfileFolder;
        status.Installed = status.ExePath.Length > 0 || status.InstallPath.Length > 0;
        status.Running = NeteaseClient.IsRunning;

        if (!status.Installed)
        {
            status.LoginText = "未安装";
            return status;
        }

        var cookie = NeteaseClient.ImportCookie();
        if (string.IsNullOrEmpty(cookie))
        {
            status.LoginText = "未登录（客户端里登录后自动同步）";
            return status;
        }

        var nickname = Netease.CheckAccount(cookie);
        status.LoginText = string.IsNullOrEmpty(nickname) ? "已登录（会话已读取）" : "已登录（" + nickname + "）";
        return status;
    }

    // ---- QQ 音乐 ----

    private static ClientStatus CheckQQMusic()
    {
        var status = new ClientStatus { Name = "QQ 音乐" };

        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var dataDir = Path.Combine(appData, "Tencent", "QQMusic");

        status.InstallPath = dataDir;
        status.ExePath = FindProcessPath("QQMusic") ?? FindExe(
            Path.Combine(localAppData, @"Tencent\QQMusic\QQMusic.exe"),
            @"C:\Program Files (x86)\Tencent\QQMusic\QQMusic.exe",
            @"C:\Program Files\Tencent\QQMusic\QQMusic.exe");

        status.Installed = Directory.Exists(dataDir) || status.ExePath.Length > 0;
        status.Running = Process.GetProcessesByName("QQMusic").Length > 0;

        if (!status.Installed)
        {
            status.LoginText = "未安装";
            return status;
        }

        // 客户端把当前登录账号明文写在 ComData\qmcomdata.ini 的 [SectQMAPI] uin=
        var comData = Path.Combine(dataDir, "ComData", "qmcomdata.ini");
        var uinText = IniFile.Read(comData, "SectQMAPI", "uin");
        long uin;
        if (long.TryParse(uinText, out uin) && uin > 0)
        {
            status.LoginText = "已登录（账号 " + uin + "）";
            return status;
        }

        // 内嵌 Chromium 的 cookie 库里存着 QQ 登录态（pt2gguin=o<QQ号>）
        var cookieAccount = FindQQMusicAccountFromCookies(dataDir);
        if (cookieAccount.Length > 0)
        {
            status.LoginText = cookieAccount == "-" ? "已登录" : "已登录（账号 " + cookieAccount + "）";
            return status;
        }

        // 老版本没有 cookie 库时，退回按账号目录判断
        var account = FindQQMusicAccount(dataDir);
        status.LoginText = account.Length > 0 ? "已登录（账号 " + account + "）" : "未登录";
        return status;
    }

    /// <summary>QQ 音乐的 qmbrowser（CEF）把登录 cookie 存在 WebkitCache\*\Cookies。
    /// 有 pt2gguin（值形如 o123456）或 uin / qm_keyst 就算登录。</summary>
    private static string FindQQMusicAccountFromCookies(string dataDir)
    {
        var session = ReadQQMusicClientSession(dataDir);
        if (session == null) return "";
        if (!string.IsNullOrEmpty(session.Uin)) return session.Uin;
        return session.HasKey ? "-" : "";
    }

    /// <summary>从 QQ 音乐客户端 cookie 库导入登录态（应用内未登录时自动使用）。</summary>
    public static QQMusicClientSession ImportQQMusicClientSession()
    {
        try
        {
            var dataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Tencent", "QQMusic");
            var session = ReadQQMusicClientSession(dataDir);
            if (session == null)
            {
                Logger.Write("qq import: no client session (not installed/logged in or cache unreadable)");
            }
            else if (!session.HasKey)
            {
                Logger.Write("qq import: client uin found but no playable key");
            }
            else if (string.IsNullOrEmpty(session.Uin))
            {
                Logger.Write("qq import: client key found but no uin");
            }
            return session;
        }
        catch (Exception ex)
        {
            Logger.Write("sourcecheck qq import: " + ex.Message);
            return null;
        }
    }

    private static QQMusicClientSession ReadQQMusicClientSession(string dataDir)
    {
        try
        {
            var preferredUin = QQMusic.NormalizeUin(IniFile.Read(
                Path.Combine(dataDir, "ComData", "qmcomdata.ini"), "SectQMAPI", "uin"));
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            // 新版 QQ 音乐会把缓存路径写在 WebkitCachePath.ini 里（可配置到其它盘）
            var roots = new List<string>();
            var cachePathIni = Path.Combine(dataDir, "WebkitCachePath.ini");
            if (File.Exists(cachePathIni))
            {
                try
                {
                    var configured = IniFile.Read(cachePathIni, "WebkitCache", "Path");
                    if (!string.IsNullOrWhiteSpace(configured))
                    {
                        if (!Path.IsPathRooted(configured)) configured = Path.Combine(dataDir, configured);
                        if (Directory.Exists(configured)) roots.Add(configured);
                    }
                }
                catch { }
            }

            // 默认布局兜底
            roots.Add(Path.Combine(dataDir, "QQMusicCache", "WebkitCache"));
            roots.Add(Path.Combine(dataDir, "WebkitCache"));

            QQMusicClientSession best = null;
            foreach (var cacheRoot in roots)
            {
                if (!Directory.Exists(cacheRoot)) continue;

                foreach (var profile in Directory.GetDirectories(cacheRoot))
                {
                    var cookiesPath = Path.Combine(profile, "Cookies");
                    var networkCookiesPath = Path.Combine(profile, "Network", "Cookies");
                    if (!File.Exists(cookiesPath)) cookiesPath = networkCookiesPath;
                    if (!File.Exists(cookiesPath)) continue;

                    var key = ReadChromiumKey(profile, dataDir);
                    var rows = ReadQQCookieRows(cookiesPath, key);
                    if (rows.Count == 0) continue;

                    var session = QQMusic.BuildClientSession(rows, now, preferredUin);
                    if (session == null || (!session.HasKey && string.IsNullOrEmpty(session.Uin))) continue;

                    if (session.HasKey && !string.IsNullOrEmpty(session.Uin) &&
                        !string.IsNullOrEmpty(preferredUin) &&
                        string.Equals(session.Uin, preferredUin, StringComparison.Ordinal))
                    {
                        return session;
                    }

                    var playable = session.HasKey && !string.IsNullOrEmpty(session.Uin);
                    var bestPlayable = best != null && best.HasKey && !string.IsNullOrEmpty(best.Uin);
                    if (best == null || (playable && !bestPlayable)) best = session;
                }
            }

            return best;
        }
        catch (Exception ex)
        {
            Logger.Write("sourcecheck qq cookies: " + ex.Message);
        }
        return null;
    }

    private static byte[] ReadChromiumKey(string profile, string dataDir)
    {
        try
        {
            var parent = Directory.GetParent(profile);
            var candidates = new[]
            {
                Path.Combine(profile, "Local State"),
                Path.Combine(profile, "LocalPrefs.json"),
                parent != null ? Path.Combine(parent.FullName, "Local State") : "",
                parent != null ? Path.Combine(parent.FullName, "LocalPrefs.json") : "",
                Path.Combine(dataDir, "Local State"),
                Path.Combine(dataDir, "LocalPrefs.json"),
                Path.Combine(dataDir, "QQMusicCache", "Local State"),
                Path.Combine(dataDir, "QQMusicCache", "LocalPrefs.json")
            };

            foreach (var path in candidates)
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;

                // 单个候选文件损坏时只跳过它，继续试后面的 LocalPrefs/父目录
                try
                {
                    var key = NeteaseClient.ReadAesKey(File.ReadAllText(path));
                    if (key != null) return key;
                }
                catch (Exception ex)
                {
                    Logger.Write("sourcecheck qq key candidate: " + ex.Message);
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Write("sourcecheck qq key: " + ex.Message);
        }
        return null;
    }

    /// <summary>复制 cookie 库并读出 name/value/host/expires（encrypted_value 用同一套 Chromium 解密）。</summary>
    private static List<SqliteRow> ReadQQCookieRows(string cookiesPath, byte[] key)
    {
        var result = new List<SqliteRow>();
        var temp = Path.Combine(Path.GetTempPath(), "musictoppin-qqmusic-" + Guid.NewGuid().ToString("N") + ".db");

        try
        {
            File.Copy(cookiesPath, temp, true);

            var rows = Sqlite.Query(temp,
                "SELECT name, value, encrypted_value, host_key, expires_utc FROM cookies", blobColumn: 2);
            var hasMeta = rows.Count > 0;

            if (rows.Count == 0)
            {
                // 老版本没有 host_key/expires_utc 列
                rows = Sqlite.Query(temp, "SELECT name, value, encrypted_value FROM cookies", blobColumn: 2);
                hasMeta = false;
            }
            if (rows.Count == 0)
            {
                rows = Sqlite.Query(temp, "SELECT name, value FROM cookies");
                hasMeta = false;
            }

            foreach (var row in rows)
            {
                var mapped = MapQQCookieRow(row, hasMeta, key);
                if (mapped != null) result.Add(mapped);
            }
        }
        catch (Exception ex)
        {
            Logger.Write("sourcecheck qq cookies: " + ex.Message);
        }
        finally
        {
            try { File.Delete(temp); } catch { }
        }

        return result;
    }

    /// <summary>
    /// 把一条 cookie 行映射成 {name, value, host, expires}。
    /// 五列查询顺序是 name, value, encrypted_value, host_key, expires_utc；
    /// encrypted_value 同时在 Text[2] 和 Blob 里，但只能用 Blob 解密。
    /// </summary>
    internal static SqliteRow MapQQCookieRow(SqliteRow row, bool hasMeta, byte[] key)
    {
        if (row == null || row.Text == null || row.Text.Length == 0) return null;

        var name = row.Text[0] ?? "";
        var value = row.Text.Length > 1 ? (row.Text[1] ?? "") : "";

        // 先按域过滤再解密，避免把非 QQ 域的 cookie 也解进内存
        var host = hasMeta && row.Text.Length > 3 ? (row.Text[3] ?? "") : "";
        if (host.Length > 0 && !QQMusic.IsQqHost(host)) return null;

        if (string.IsNullOrEmpty(value) && row.Blob != null && row.Blob.Length > 0 && key != null)
        {
            value = NeteaseClient.AesGcmDecrypt(key, row.Blob);
        }
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(value)) return null;

        return new SqliteRow
        {
            Text = new[]
            {
                name,
                value,
                host,
                hasMeta && row.Text.Length > 4 ? (row.Text[4] ?? "") : ""
            }
        };
    }

    /// <summary>QQ 音乐按 QQ 号建用户目录：UserData\&lt;QQ号&gt;\…，有就是登录过。</summary>
    private static string FindQQMusicAccount(string dataDir)
    {
        try
        {
            var userData = Path.Combine(dataDir, "UserData");
            if (!Directory.Exists(userData)) return "";

            foreach (var dir in Directory.GetDirectories(userData))
            {
                var name = Path.GetFileName(dir);
                if (name.Length < 5) continue;

                var digits = true;
                foreach (var c in name)
                {
                    if (c < '0' || c > '9') { digits = false; break; }
                }
                if (digits) return name;
            }
        }
        catch (Exception ex)
        {
            Logger.Write("sourcecheck qq: " + ex.Message);
        }
        return "";
    }

    // ---- 小工具 ----

    private static string FindProcessPath(string processName)
    {
        try
        {
            var processes = Process.GetProcessesByName(processName);
            foreach (var process in processes)
            {
                try
                {
                    var path = process.MainModule != null ? process.MainModule.FileName : null;
                    if (!string.IsNullOrEmpty(path) && File.Exists(path)) return path;
                }
                catch { }
            }
        }
        catch { }
        return "";
    }

    private static string FindExe(params string[] candidates)
    {
        foreach (var path in candidates)
        {
            try
            {
                if (File.Exists(path)) return path;
            }
            catch { }
        }
        return "";
    }

    private static string FirstExisting(params string[] candidates)
    {
        foreach (var path in candidates)
        {
            try
            {
                if (Directory.Exists(path)) return path;
            }
            catch { }
        }
        return "";
    }
}
