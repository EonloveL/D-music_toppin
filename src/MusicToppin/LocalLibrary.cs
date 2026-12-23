using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MusicToppin;

internal sealed class LocalTrack
{
    public string Id = "";
    public string Path = "";
    public string Title = "";
    public string Artist = "";
    public string Folder = "";

    public string DisplayName => string.IsNullOrWhiteSpace(Artist) ? Title : (Title + " - " + Artist);
}

/// <summary>
/// 本地音乐曲库索引与高置信匹配器（零 WebView2 依赖、仅白名单格式、扫描可取消）。
/// </summary>
internal sealed class LocalLibrary
{
    private static readonly HashSet<string> SupportedExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".wav", ".m4a"
    };

    private static readonly Regex MultiSpace = new Regex(@"\s+", RegexOptions.Compiled);
    private static readonly Regex SuffixRegex = new Regex(@"\s*[\(\[（【]([^()\[\]（）【】]{1,24})[\)\]）】]\s*$", RegexOptions.Compiled);

    private readonly object _lock = new object();
    private List<LocalTrack> _tracks = new List<LocalTrack>();
    private readonly Dictionary<string, LocalTrack> _byId = new Dictionary<string, LocalTrack>(StringComparer.Ordinal);

    public int Count
    {
        get { lock (_lock) return _tracks.Count; }
    }

    public List<LocalTrack> Snapshot()
    {
        lock (_lock) return new List<LocalTrack>(_tracks);
    }

    public LocalTrack GetById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        lock (_lock)
        {
            LocalTrack t;
            return _byId.TryGetValue(id, out t) ? t : null;
        }
    }

    public static bool IsSupportedExtension(string path)
    {
        var ext = System.IO.Path.GetExtension(path ?? "");
        return !string.IsNullOrEmpty(ext) && SupportedExts.Contains(ext);
    }

    public static string DefaultIndexPath
    {
        get
        {
            return System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MusicToppin", "local-library.tsv");
        }
    }

    public static string StableTrackId(string path)
    {
        var norm = (path ?? "").Trim().ToLowerInvariant();
        var bytes = Encoding.UTF8.GetBytes(norm);
        using var sha = System.Security.Cryptography.SHA256.Create();
        var hash = sha.ComputeHash(bytes);
        var sb = new StringBuilder(16);
        for (var i = 0; i < 8; i++) sb.Append(hash[i].ToString("x2"));
        return sb.ToString();
    }

    public void ReplaceAll(List<LocalTrack> tracks)
    {
        lock (_lock)
        {
            _tracks = tracks ?? new List<LocalTrack>();
            _byId.Clear();
            foreach (var t in _tracks)
            {
                if (t == null || string.IsNullOrEmpty(t.Id)) continue;
                _byId[t.Id] = t;
            }
        }
    }

    public int RemoveFolder(string folder)
    {
        var target = (folder ?? "").Trim();
        if (target.Length == 0) return 0;
        var normTarget = target.TrimEnd('\\', '/');
        var removed = 0;
        lock (_lock)
        {
            for (var i = _tracks.Count - 1; i >= 0; i--)
            {
                var t = _tracks[i];
                var trackFolder = (t.Folder ?? "").Trim().TrimEnd('\\', '/');
                var underFolder = string.Equals(trackFolder, normTarget, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(t.Path) && t.Path.StartsWith(normTarget + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
                if (underFolder)
                {
                    if (!string.IsNullOrEmpty(t.Id)) _byId.Remove(t.Id);
                    _tracks.RemoveAt(i);
                    removed++;
                }
            }
        }
        return removed;
    }

    public int ScanNow(IEnumerable<string> folders, bool includeSubdirs, CancellationToken ct)
    {
        var results = new List<LocalTrack>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (folders != null)
        {
            foreach (var rawDir in folders)
            {
                if (ct.IsCancellationRequested) break;
                var dir = (rawDir ?? "").Trim();
                if (dir.Length == 0 || !Directory.Exists(dir)) continue;

                foreach (var file in EnumerateAudioFilesSafe(dir, includeSubdirs, ct))
                {
                    if (ct.IsCancellationRequested) break;
                    string full;
                    try { full = System.IO.Path.GetFullPath(file); }
                    catch { continue; }
                    if (!seenPaths.Add(full)) continue;

                    string title, artist;
                    LocalAudioTags.ReadMetadata(full, out title, out artist);
                    if (string.IsNullOrWhiteSpace(title)) continue;

                    results.Add(new LocalTrack
                    {
                        Id = StableTrackId(full),
                        Path = full,
                        Title = title,
                        Artist = artist ?? "",
                        Folder = dir
                    });
                }
            }
        }

        ct.ThrowIfCancellationRequested();
        results.Sort((a, b) =>
        {
            var c = string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
            if (c != 0) return c;
            c = string.Compare(a.Artist, b.Artist, StringComparison.OrdinalIgnoreCase);
            if (c != 0) return c;
            return string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
        });

        ReplaceAll(results);
        return results.Count;
    }

    public Task<int> ScanAsync(IEnumerable<string> folders, bool includeSubdirs, CancellationToken ct)
    {
        var folderCopy = new List<string>();
        if (folders != null) folderCopy.AddRange(folders);
        return Task.Run(() => ScanNow(folderCopy, includeSubdirs, ct), ct);
    }

    private static IEnumerable<string> EnumerateAudioFilesSafe(string root, bool includeSubdirs, CancellationToken ct)
    {
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            if (ct.IsCancellationRequested) yield break;
            var cur = stack.Pop();
            string[] files = null;
            try { files = Directory.GetFiles(cur); }
            catch { continue; }

            for (var i = 0; i < files.Length; i++)
            {
                if (ct.IsCancellationRequested) yield break;
                if (IsSupportedExtension(files[i])) yield return files[i];
            }

            if (!includeSubdirs) continue;
            string[] subDirs = null;
            try { subDirs = Directory.GetDirectories(cur); }
            catch { continue; }

            for (var i = 0; i < subDirs.Length; i++) stack.Push(subDirs[i]);
        }
    }

    /// <summary>
    /// 确定性高置信匹配：宁缺毋滥，防止《晴天》误配《晴天娃娃》。
    /// 优先完全同名原曲 → 带括号版本后缀 → 歌手辅助消歧。
    /// </summary>
    public LocalTrack FindBestMatch(string query)
    {
        var q = Normalize(query);
        if (q.Length == 0) return null;

        LocalTrack[] snapshot;
        lock (_lock) snapshot = _tracks.ToArray();
        if (snapshot.Length == 0) return null;

        var tokens = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        LocalTrack best = null;
        var bestScore = 0;

        for (var i = 0; i < snapshot.Length; i++)
        {
            var t = snapshot[i];
            var score = ScoreTrack(q, tokens, t);
            if (score <= 0) continue;

            if (best == null || score > bestScore ||
                (score == bestScore && string.Compare(t.Path, best.Path, StringComparison.OrdinalIgnoreCase) < 0))
            {
                best = t;
                bestScore = score;
            }
        }

        // 严格阈值：必须达到明确歌名匹配（>= 600）才返回，杜绝误播错歌
        return bestScore >= 600 ? best : null;
    }

    private static int ScoreTrack(string normQuery, string[] queryTokens, LocalTrack track)
    {
        var normTitle = Normalize(track.Title);
        if (normTitle.Length == 0) return 0;

        var normArtist = Normalize(track.Artist);
        var baseTitle = StripSuffix(normTitle);
        var hasSuffix = baseTitle.Length > 0 && baseTitle != normTitle;

        // 1) 完全精确歌名匹配（原曲 1000）
        if (normTitle == normQuery) return 1000;

        // 2) 去括号后缀完全匹配（如查询 "晴天" 命中 "晴天 (Live)" → 860）
        if (hasSuffix && baseTitle == normQuery) return 860;

        // 3) 查询包含歌名 + 歌手（如 "晴天 周杰伦" 或 "周杰伦 晴天"）
        if (normArtist.Length > 0)
        {
            var combo1 = normTitle + " " + normArtist;
            var combo2 = normArtist + " " + normTitle;
            if (normQuery == combo1 || normQuery == combo2) return 990;

            var baseCombo1 = baseTitle + " " + normArtist;
            var baseCombo2 = normArtist + " " + baseTitle;
            if (hasSuffix && (normQuery == baseCombo1 || normQuery == baseCombo2)) return 850;

            if (queryTokens.Length >= 2)
            {
                var containsTitle = normQuery.Contains(normTitle) && (normTitle.Length >= 2 || normQuery == normTitle);
                var containsBase = hasSuffix && normQuery.Contains(baseTitle) && baseTitle.Length >= 2;
                if (containsTitle || containsBase)
                {
                    var remaining = normQuery.Replace(containsTitle ? normTitle : baseTitle, " ").Trim();
                    remaining = MultiSpace.Replace(remaining, " ");
                    if (remaining.Length > 0 && ArtistMatches(normArtist, remaining))
                    {
                        return containsTitle ? 920 : 810;
                    }
                }
            }
        }

        // 绝不使用普通子串 contains("晴天") 放行 "晴天娃娃"
        return 0;
    }

    private static bool ArtistMatches(string normArtist, string remainingQuery)
    {
        if (normArtist == remainingQuery) return true;
        var remTokens = remainingQuery.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var tok in remTokens)
        {
            if (tok.Length == 0) continue;
            if (!normArtist.Contains(tok)) return false;
        }
        return remTokens.Length > 0;
    }

    private static string StripSuffix(string normTitle)
    {
        var cur = normTitle;
        for (var i = 0; i < 3; i++)
        {
            var m = SuffixRegex.Match(cur);
            if (!m.Success) break;
            cur = cur.Substring(0, m.Index).Trim();
        }
        return cur;
    }

    public static string Normalize(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        return MultiSpace.Replace(text.Trim(), " ").ToLowerInvariant();
    }

    public void SaveIndex(string path = null)
    {
        var file = string.IsNullOrWhiteSpace(path) ? DefaultIndexPath : path;
        try
        {
            var dir = System.IO.Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var sb = new StringBuilder();
            sb.AppendLine("# MusicToppin local library v1");
            lock (_lock)
            {
                foreach (var t in _tracks)
                {
                    sb.Append(B64(t.Id)).Append('\t')
                      .Append(B64(t.Path)).Append('\t')
                      .Append(B64(t.Title)).Append('\t')
                      .Append(B64(t.Artist)).Append('\t')
                      .Append(B64(t.Folder)).Append('\n');
                }
            }
            var tmp = file + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(file)) File.Delete(file);
            File.Move(tmp, file);
        }
        catch (Exception ex)
        {
            Logger.Write("local library save: " + ex.Message);
        }
    }

    public int LoadIndex(string path = null)
    {
        var file = string.IsNullOrWhiteSpace(path) ? DefaultIndexPath : path;
        if (!File.Exists(file)) return 0;
        try
        {
            var list = new List<LocalTrack>();
            var lines = File.ReadAllLines(file, Encoding.UTF8);
            foreach (var raw in lines)
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                var parts = line.Split('\t');
                if (parts.Length < 5) continue;
                var trackPath = UnB64(parts[1]);
                if (string.IsNullOrWhiteSpace(trackPath) || !IsSupportedExtension(trackPath)) continue;
                list.Add(new LocalTrack
                {
                    Id = UnB64(parts[0]),
                    Path = trackPath,
                    Title = UnB64(parts[2]),
                    Artist = UnB64(parts[3]),
                    Folder = UnB64(parts[4])
                });
            }
            ReplaceAll(list);
            return list.Count;
        }
        catch (Exception ex)
        {
            Logger.Write("local library load: " + ex.Message);
            return 0;
        }
    }

    private static string B64(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? ""));
    private static string UnB64(string s)
    {
        try { return Encoding.UTF8.GetString(Convert.FromBase64String(s ?? "")); }
        catch { return ""; }
    }
}
