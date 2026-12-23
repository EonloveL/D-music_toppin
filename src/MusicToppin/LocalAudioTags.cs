using System;
using System.IO;
using System.Text;

namespace MusicToppin;

/// <summary>纯 C# 轻量音频标签头读取（MP3 ID3v2/ID3v1 + FLAC Vorbis Comment）与文件名兜底。</summary>
internal static class LocalAudioTags
{
    public static void ReadMetadata(string path, out string title, out string artist)
    {
        title = "";
        artist = "";
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            var ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
            if (File.Exists(path))
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (ext == ".mp3")
                {
                    ReadId3v2(fs, out title, out artist);
                    if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist))
                    {
                        string t1, a1;
                        ReadId3v1(fs, out t1, out a1);
                        if (string.IsNullOrWhiteSpace(title)) title = t1;
                        if (string.IsNullOrWhiteSpace(artist)) artist = a1;
                    }
                }
                else if (ext == ".flac")
                {
                    ReadFlacVorbis(fs, out title, out artist);
                }
            }
        }
        catch
        {
            // 损坏或无权限文件不影响整库扫描，直接回退文件名
        }

        string fnTitle, fnArtist;
        ParseFileName(Path.GetFileNameWithoutExtension(path), out fnTitle, out fnArtist);
        if (string.IsNullOrWhiteSpace(title)) title = fnTitle;
        if (string.IsNullOrWhiteSpace(artist)) artist = fnArtist;

        title = (title ?? "").Trim();
        artist = (artist ?? "").Trim();
    }

    public static void ParseFileName(string nameWithoutExt, out string title, out string artist)
    {
        title = "";
        artist = "";
        var s = (nameWithoutExt ?? "").Trim();
        if (s.Length == 0) return;

        // 常见格式：歌手 - 歌名 / 歌手 － 歌名
        var seps = new[] { " - ", " － ", " — ", " – " };
        foreach (var sep in seps)
        {
            var idx = s.IndexOf(sep, StringComparison.Ordinal);
            if (idx > 0 && idx + sep.Length < s.Length)
            {
                artist = s.Substring(0, idx).Trim();
                title = s.Substring(idx + sep.Length).Trim();
                if (title.Length > 0) return;
            }
        }

        title = s;
        artist = "";
    }

    private static void ReadId3v2(Stream s, out string title, out string artist)
    {
        title = "";
        artist = "";
        if (s.Length < 10) return;
        s.Position = 0;

        var header = new byte[10];
        if (s.Read(header, 0, 10) != 10) return;
        if (header[0] != 'I' || header[1] != 'D' || header[2] != '3') return;

        var ver = header[3];
        var tagSize = SynchSafe(header[6], header[7], header[8], header[9]);
        if (tagSize <= 0 || tagSize > 2 * 1024 * 1024) tagSize = (int)Math.Min(s.Length - 10, 512 * 1024);

        var buf = new byte[Math.Min(tagSize, (int)Math.Max(0, s.Length - 10))];
        var read = s.Read(buf, 0, buf.Length);
        var pos = 0;

        if (ver == 3 || ver == 4)
        {
            while (pos + 10 <= read)
            {
                var id = Encoding.ASCII.GetString(buf, pos, 4);
                if (id[0] == 0) break;
                var frameSize = ver == 4
                    ? SynchSafe(buf[pos + 4], buf[pos + 5], buf[pos + 6], buf[pos + 7])
                    : BigEndianInt(buf, pos + 4);
                pos += 10;
                if (frameSize <= 0 || pos + frameSize > read) break;

                if (id == "TIT2" && title.Length == 0) title = DecodeId3Text(buf, pos, frameSize);
                else if (id == "TPE1" && artist.Length == 0) artist = DecodeId3Text(buf, pos, frameSize);
                if (title.Length > 0 && artist.Length > 0) return;
                pos += frameSize;
            }
        }
        else if (ver == 2)
        {
            while (pos + 6 <= read)
            {
                var id = Encoding.ASCII.GetString(buf, pos, 3);
                if (id[0] == 0) break;
                var frameSize = (buf[pos + 3] << 16) | (buf[pos + 4] << 8) | buf[pos + 5];
                pos += 6;
                if (frameSize <= 0 || pos + frameSize > read) break;
                if (id == "TT2" && title.Length == 0) title = DecodeId3Text(buf, pos, frameSize);
                else if (id == "TP1" && artist.Length == 0) artist = DecodeId3Text(buf, pos, frameSize);
                if (title.Length > 0 && artist.Length > 0) return;
                pos += frameSize;
            }
        }
    }

    private static string DecodeId3Text(byte[] buf, int offset, int length)
    {
        if (length <= 1) return "";
        var enc = buf[offset];
        var start = offset + 1;
        var len = length - 1;
        string text;
        switch (enc)
        {
            case 1:
                text = DecodeUtf16WithBom(buf, start, len);
                break;
            case 2:
                text = Encoding.BigEndianUnicode.GetString(buf, start, len);
                break;
            case 3:
                text = Encoding.UTF8.GetString(buf, start, len);
                break;
            default:
                try { text = Encoding.GetEncoding(936).GetString(buf, start, len); }
                catch { text = Encoding.GetEncoding("ISO-8859-1").GetString(buf, start, len); }
                break;
        }
        return text.Trim('\0', ' ', '\t', '\r', '\n');
    }

    private static string DecodeUtf16WithBom(byte[] buf, int start, int len)
    {
        if (len >= 2 && buf[start] == 0xFE && buf[start + 1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(buf, start + 2, len - 2);
        if (len >= 2 && buf[start] == 0xFF && buf[start + 1] == 0xFE)
            return Encoding.Unicode.GetString(buf, start + 2, len - 2);
        return Encoding.Unicode.GetString(buf, start, len);
    }

    private static void ReadId3v1(Stream s, out string title, out string artist)
    {
        title = "";
        artist = "";
        if (s.Length < 128) return;
        s.Position = s.Length - 128;
        var buf = new byte[128];
        if (s.Read(buf, 0, 128) != 128) return;
        if (buf[0] != 'T' || buf[1] != 'A' || buf[2] != 'G') return;

        var enc = Encoding.GetEncoding(936);
        title = enc.GetString(buf, 3, 30).Trim('\0', ' ');
        artist = enc.GetString(buf, 33, 30).Trim('\0', ' ');
    }

    private static void ReadFlacVorbis(Stream s, out string title, out string artist)
    {
        title = "";
        artist = "";
        if (s.Length < 8) return;
        s.Position = 0;

        var magic = new byte[4];
        if (s.Read(magic, 0, 4) != 4) return;
        if (magic[0] != 'f' || magic[1] != 'L' || magic[2] != 'a' || magic[3] != 'C') return;

        var header = new byte[4];
        for (var guard = 0; guard < 64; guard++)
        {
            if (s.Read(header, 0, 4) != 4) break;
            var isLast = (header[0] & 0x80) != 0;
            var blockType = header[0] & 0x7F;
            var blockLen = (header[1] << 16) | (header[2] << 8) | header[3];
            if (blockLen < 0 || s.Position + blockLen > s.Length) break;

            if (blockType == 4 && blockLen <= 512 * 1024) // VORBIS_COMMENT
            {
                var buf = new byte[blockLen];
                if (s.Read(buf, 0, blockLen) != blockLen) break;
                ParseVorbisComment(buf, out title, out artist);
                return;
            }

            s.Position += blockLen;
            if (isLast) break;
        }
    }

    private static void ParseVorbisComment(byte[] buf, out string title, out string artist)
    {
        title = "";
        artist = "";
        var pos = 0;
        if (pos + 4 > buf.Length) return;
        var vendorLen = LittleEndianInt(buf, pos);
        pos += 4;
        if (vendorLen < 0 || pos + vendorLen + 4 > buf.Length) return;
        pos += vendorLen;

        var count = LittleEndianInt(buf, pos);
        pos += 4;
        for (var i = 0; i < count && i < 256; i++)
        {
            if (pos + 4 > buf.Length) break;
            var len = LittleEndianInt(buf, pos);
            pos += 4;
            if (len < 0 || pos + len > buf.Length) break;
            var line = Encoding.UTF8.GetString(buf, pos, len);
            pos += len;

            var eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var key = line.Substring(0, eq).ToUpperInvariant();
            var val = line.Substring(eq + 1).Trim();
            if (key == "TITLE" && title.Length == 0) title = val;
            else if (key == "ARTIST" && artist.Length == 0) artist = val;
        }
    }

    private static int SynchSafe(byte b0, byte b1, byte b2, byte b3) =>
        ((b0 & 0x7F) << 21) | ((b1 & 0x7F) << 14) | ((b2 & 0x7F) << 7) | (b3 & 0x7F);

    private static int BigEndianInt(byte[] b, int o) =>
        (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];

    private static int LittleEndianInt(byte[] b, int o) =>
        b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24);
}
