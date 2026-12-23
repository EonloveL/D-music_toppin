using System;
using System.IO;
using System.Net;
using System.Threading;

namespace MusicToppin;

internal struct HttpByteRange
{
    public bool Valid;
    public bool Satisfiable;
    public long Start;
    public long End;
}

/// <summary>
/// 独立的本机回环音频流服务（不依赖 OBS 叠加层开关）。
/// 只接受本机 Host、仅按注册的曲目 ID 映射返回文件、完整支持 Range 拖动进度、及时关闭文件句柄。
/// </summary>
internal sealed class LocalAudioServer : IDisposable
{
    private readonly LocalLibrary _library;
    private readonly object _lifecycleLock = new object();
    private HttpListener _listener;
    private Thread _thread;
    private volatile bool _running;
    public int Port { get; private set; }

    public LocalAudioServer(LocalLibrary library)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
    }

    public bool IsRunning => _running && _listener != null && _listener.IsListening;

    public bool EnsureStarted()
    {
        lock (_lifecycleLock)
        {
            if (IsRunning) return true;
            Stop();

            for (var port = 4760; port <= 4820; port++)
            {
                var listener = new HttpListener();
                try
                {
                    listener.Prefixes.Add("http://127.0.0.1:" + port + "/");
                    listener.Start();
                    Port = port;
                    _listener = listener;
                    _running = true;
                    _thread = new Thread(Loop) { IsBackground = true, Name = "LocalAudioServer" };
                    _thread.Start();
                    Logger.Write("local audio server started on 127.0.0.1:" + port);
                    return true;
                }
                catch
                {
                    try { listener.Close(); } catch { }
                }
            }
            return false;
        }
    }

    public string UrlForTrack(string trackId)
    {
        if (string.IsNullOrEmpty(trackId) || !EnsureStarted()) return "";
        return "http://127.0.0.1:" + Port + "/local/" + Uri.EscapeDataString(trackId);
    }

    public static bool IsAllowedHost(string hostHeader)
    {
        var h = (hostHeader ?? "").Trim();
        var colon = h.IndexOf(':');
        if (colon > 0) h = h.Substring(0, colon);
        return string.Equals(h, "127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(h, "localhost", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsValidTrackIdToken(string token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 64) return false;
        if (token.Contains("..") || token.Contains("/") || token.Contains("\\")) return false;
        for (var i = 0; i < token.Length; i++)
        {
            var c = token[i];
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                return false;
        }
        return true;
    }

    public static HttpByteRange ParseRange(string header, long totalLength)
    {
        var r = new HttpByteRange { Valid = false, Satisfiable = true, Start = 0, End = totalLength > 0 ? totalLength - 1 : 0 };
        if (totalLength <= 0 || string.IsNullOrWhiteSpace(header)) return r;
        var h = header.Trim();
        if (!h.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) return r;
        var spec = h.Substring(6).Trim();
        var comma = spec.IndexOf(',');
        if (comma >= 0) spec = spec.Substring(0, comma).Trim();

        var dash = spec.IndexOf('-');
        if (dash < 0) return r;

        var startStr = spec.Substring(0, dash).Trim();
        var endStr = spec.Substring(dash + 1).Trim();

        long start, end;
        if (startStr.Length == 0 && endStr.Length > 0)
        {
            long suffix;
            if (!long.TryParse(endStr, out suffix) || suffix <= 0)
            {
                r.Valid = true; r.Satisfiable = false; return r;
            }
            start = Math.Max(0, totalLength - suffix);
            end = totalLength - 1;
        }
        else if (startStr.Length > 0 && long.TryParse(startStr, out start))
        {
            if (endStr.Length > 0)
            {
                if (!long.TryParse(endStr, out end))
                {
                    r.Valid = true; r.Satisfiable = false; return r;
                }
            }
            else
            {
                end = totalLength - 1;
            }
        }
        else
        {
            r.Valid = true; r.Satisfiable = false; return r;
        }

        if (start < 0 || start >= totalLength || end < start)
        {
            r.Valid = true; r.Satisfiable = false; return r;
        }
        if (end >= totalLength) end = totalLength - 1;

        r.Valid = true;
        r.Satisfiable = true;
        r.Start = start;
        r.End = end;
        return r;
    }

    public static string ContentTypeFor(string path)
    {
        var ext = (Path.GetExtension(path ?? "") ?? "").ToLowerInvariant();
        switch (ext)
        {
            case ".mp3": return "audio/mpeg";
            case ".flac": return "audio/flac";
            case ".wav": return "audio/wav";
            case ".m4a": return "audio/mp4";
            default: return "application/octet-stream";
        }
    }

    private void Loop()
    {
        while (_running)
        {
            HttpListenerContext ctx = null;
            try
            {
                ctx = _listener.GetContext();
            }
            catch
            {
                if (!_running) break;
                continue;
            }

            ThreadPool.QueueUserWorkItem(_ => Handle(ctx));
        }
    }

    private void Handle(HttpListenerContext ctx)
    {
        try
        {
            var req = ctx.Request;
            var res = ctx.Response;

            if (!IsAllowedHost(req.UserHostName))
            {
                res.StatusCode = 403;
                res.Close();
                return;
            }

            var rawPath = req.Url != null ? req.Url.AbsolutePath : "";
            if (!rawPath.StartsWith("/local/", StringComparison.Ordinal))
            {
                res.StatusCode = 404;
                res.Close();
                return;
            }

            var token = Uri.UnescapeDataString(rawPath.Substring(7));
            if (!IsValidTrackIdToken(token))
            {
                res.StatusCode = 403;
                res.Close();
                return;
            }

            var track = _library.GetById(token);
            if (track == null || string.IsNullOrEmpty(track.Path) || !File.Exists(track.Path))
            {
                res.StatusCode = 404;
                res.Close();
                return;
            }

            using var fs = new FileStream(track.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var total = fs.Length;
            res.ContentType = ContentTypeFor(track.Path);
            res.AddHeader("Accept-Ranges", "bytes");
            res.AddHeader("Cache-Control", "no-store");

            var range = ParseRange(req.Headers["Range"], total);
            if (range.Valid && !range.Satisfiable)
            {
                res.StatusCode = 416;
                res.AddHeader("Content-Range", "bytes */" + total);
                res.Close();
                return;
            }

            long start = range.Valid ? range.Start : 0;
            long end = range.Valid ? range.End : Math.Max(0, total - 1);
            long len = total == 0 ? 0 : (end - start + 1);

            if (range.Valid)
            {
                res.StatusCode = 206;
                res.AddHeader("Content-Range", "bytes " + start + "-" + end + "/" + total);
            }
            else
            {
                res.StatusCode = 200;
            }

            res.ContentLength64 = len;
            if (!string.Equals(req.HttpMethod, "HEAD", StringComparison.OrdinalIgnoreCase) && len > 0)
            {
                fs.Position = start;
                var buf = new byte[64 * 1024];
                var remaining = len;
                while (remaining > 0)
                {
                    var toRead = (int)Math.Min(buf.Length, remaining);
                    var n = fs.Read(buf, 0, toRead);
                    if (n <= 0) break;
                    res.OutputStream.Write(buf, 0, n);
                    remaining -= n;
                }
            }
            res.Close();
        }
        catch
        {
            try { ctx.Response.Abort(); } catch { }
        }
    }

    public void Stop()
    {
        lock (_lifecycleLock)
        {
            _running = false;
            try { _listener?.Stop(); } catch { }
            try { _listener?.Close(); } catch { }
            _listener = null;
            _thread = null;
        }
    }

    public void Dispose()
    {
        Stop();
    }
}
