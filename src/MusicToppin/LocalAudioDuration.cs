using System;
using System.Collections.Generic;
using System.Text;
using System.IO;

namespace MusicToppin;

/// <summary>
/// 本地音频文件头时长读取（WAV / FLAC / M4A / MP3）：只读取必要的头块/帧头，不整文件解码；
/// 按「完整路径 + 文件长度 + 最后修改时间」缓存，文件变化自动失效。解析失败返回 TimeSpan.Zero（按未知时长不拦截）。
/// </summary>
internal static class LocalAudioDuration
{
    private const int MaxCacheEntries = 1024;

    private sealed class CacheEntry
    {
        public long Length;
        public long LastWriteUtcTicks;
        public long DurationTicks;
    }

    private static readonly Dictionary<string, CacheEntry> Cache = new Dictionary<string, CacheEntry>(StringComparer.OrdinalIgnoreCase);
    private static readonly object CacheLock = new object();

    public static TimeSpan GetDuration(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return TimeSpan.Zero;

        string full;
        long length;
        long writeTicks;
        try
        {
            full = Path.GetFullPath(path);
            var fi = new FileInfo(full);
            if (!fi.Exists) return TimeSpan.Zero;
            length = fi.Length;
            writeTicks = fi.LastWriteTimeUtc.Ticks;
        }
        catch { return TimeSpan.Zero; }

        lock (CacheLock)
        {
            CacheEntry hit;
            if (Cache.TryGetValue(full, out hit) && hit != null &&
                hit.Length == length && hit.LastWriteUtcTicks == writeTicks)
            {
                return TimeSpan.FromTicks(hit.DurationTicks);
            }
        }

        var seconds = 0.0;
        try
        {
            using (var fs = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var ext = (Path.GetExtension(full) ?? "").ToLowerInvariant();
                if (ext == ".wav" || ext == ".wave" || ext == ".rf64") seconds = ReadWavSeconds(fs);
                else if (ext == ".flac") seconds = ReadFlacSeconds(fs);
                else if (ext == ".m4a" || ext == ".mp4" || ext == ".m4b" || ext == ".aac") seconds = ReadMp4Seconds(fs);
                else if (ext == ".mp3") seconds = ReadMp3Seconds(fs);
            }
        }
        catch { seconds = 0.0; }

        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0.05 || seconds > 7 * 86400)
            seconds = 0.0;

        var duration = seconds > 0 ? TimeSpan.FromSeconds(seconds) : TimeSpan.Zero;
        lock (CacheLock)
        {
            if (Cache.Count >= MaxCacheEntries) Cache.Clear();
            Cache[full] = new CacheEntry
            {
                Length = length,
                LastWriteUtcTicks = writeTicks,
                DurationTicks = duration.Ticks
            };
        }
        return duration;
    }

    private static long SkipId3v2(Stream fs)
    {
        fs.Position = 0;
        var h = ReadExact(fs, 10);
        if (h == null || h[0] != 'I' || h[1] != 'D' || h[2] != '3') return 0;
        var size = ((h[6] & 0x7F) << 21) | ((h[7] & 0x7F) << 14) | ((h[8] & 0x7F) << 7) | (h[9] & 0x7F);
        long skip = 10L + size;
        if ((h[5] & 0x10) != 0) skip += 10; // footer
        if (skip > fs.Length) return fs.Length;
        return skip;
    }

    private static double ReadWavSeconds(Stream fs)
    {
        var start = SkipId3v2(fs);
        fs.Position = start;
        var head = ReadExact(fs, 12);
        if (head == null || head.Length < 12) return 0;
        var isRiff = head[0] == 'R' && head[1] == 'I' && head[2] == 'F' && head[3] == 'F';
        var isRf64 = head[0] == 'R' && head[1] == 'F' && head[2] == '6' && head[3] == '4';
        if ((!isRiff && !isRf64) || !Ascii4(head, 8, "WAVE")) return 0;

        long byteRate = 0, sampleRate = 0, factSamples = 0;
        ulong dataSize64 = 0;
        var pos = start + 12;
        for (var i = 0; i < 2048 && pos + 8 <= fs.Length; i++)
        {
            fs.Position = pos;
            var ch = ReadExact(fs, 8);
            if (ch == null || ch.Length < 8) break;
            uint size = ReadU32Le(ch, 4);
            if (Ascii4(ch, 0, "fmt "))
            {
                var fmt = ReadExact(fs, (int)Math.Min((ulong)size, 16UL));
                if (fmt != null && fmt.Length >= 12)
                {
                    sampleRate = ReadU32Le(fmt, 4);
                    byteRate = ReadU32Le(fmt, 8);
                }
            }
            else if (Ascii4(ch, 0, "fact"))
            {
                var fact = ReadExact(fs, (int)Math.Min((ulong)size, 8UL));
                if (fact != null && fact.Length >= 4) factSamples = ReadU32Le(fact, 0);
            }
            else if (Ascii4(ch, 0, "ds64") && size >= 28)
            {
                var ds = ReadExact(fs, 28);
                if (ds != null && ds.Length >= 28) dataSize64 = ReadU64Le(ds, 8); // ds64 中偏移 8 为 dataSize(64bit)
            }
            else if (Ascii4(ch, 0, "data"))
            {
                if (byteRate <= 0) return 0;
                long dataBytes = size;
                if (dataBytes == uint.MaxValue || dataBytes <= 0)
                {
                    if (factSamples > 0 && sampleRate > 0) return (double)factSamples / sampleRate;
                    if (dataSize64 > 0 && dataSize64 <= (ulong)long.MaxValue)
                        dataBytes = (long)dataSize64; // RF64 优先用 ds64 精确声明的 dataSize，不把尾部 LIST/bext 计入音频
                    else
                        dataBytes = Math.Max(0, fs.Length - (pos + 8));
                }
                var sec = (double)dataBytes / byteRate;
                return sec > 0 ? sec : 0;
            }

            if (size > long.MaxValue - pos - 9) break;
            pos += 8L + size + (size & 1U);
        }
        return factSamples > 0 && sampleRate > 0 ? (double)factSamples / sampleRate : 0;
    }

    private static double ReadFlacSeconds(Stream fs)
    {
        var start = SkipId3v2(fs);
        fs.Position = start;
        var magic = ReadExact(fs, 4);
        if (magic == null || magic.Length < 4 || !Ascii4(magic, 0, "fLaC")) return 0;

        var pos = start + 4;
        for (var i = 0; i < 64 && pos + 4 <= fs.Length; i++)
        {
            fs.Position = pos;
            var bh = ReadExact(fs, 4);
            if (bh == null || bh.Length < 4) break;
            var last = (bh[0] & 0x80) != 0;
            var type = bh[0] & 0x7F;
            var len = (bh[1] << 16) | (bh[2] << 8) | bh[3];
            if (type == 0)
            {
                if (len < 34) return 0;
                var si = ReadExact(fs, 34);
                if (si == null || si.Length < 34) return 0;
                ulong x = ReadU64Be(si, 10);
                var sampleRate = (long)((x >> 44) & 0xFFFFFUL);
                var totalSamples = (long)(x & 0xFFFFFFFFFUL);
                if (sampleRate > 0 && totalSamples > 0) return (double)totalSamples / sampleRate;
                return 0;
            }
            pos += 4L + len;
            if (last) break;
        }
        return 0;
    }

    private static double ReadMp4Seconds(Stream fs)
    {
        var fileLen = fs.Length;
        var pos = 0L;
        for (var top = 0; top < 256 && pos + 8 <= fileLen; top++)
        {
            ulong size;
            ulong headerSize;
            string type;
            if (!TryReadBoxHeader(fs, pos, fileLen, out size, out headerSize, out type)) break;
            if (type == "moov")
            {
                var innerStart = pos + (long)headerSize;
                var innerEnd = (long)Math.Min((ulong)fileLen, (ulong)pos + size);
                var childPos = innerStart;
                for (var c = 0; c < 512 && childPos + 8 <= innerEnd; c++)
                {
                    ulong cs, chs;
                    string ct;
                    if (!TryReadBoxHeader(fs, childPos, innerEnd, out cs, out chs, out ct)) break;
                    if (ct == "mvhd")
                    {
                        return ReadMvhdSeconds(fs, childPos + (long)chs, (long)cs - (long)chs);
                    }
                    if (cs == 0) break;
                    childPos += (long)cs;
                }
            }
            if (size == 0) break;
            if (size > (ulong)(long.MaxValue - pos)) break;
            pos += (long)size;
        }
        return 0;
    }

    private static bool TryReadBoxHeader(Stream fs, long pos, long limitEnd, out ulong size, out ulong headerSize, out string type)
    {
        size = 0; headerSize = 8; type = "";
        if (pos + 8 > limitEnd) return false;
        fs.Position = pos;
        var h = ReadExact(fs, 8);
        if (h == null || h.Length < 8) return false;
        var s32 = ReadU32Be(h, 0);
        type = char.ToString((char)h[4]) + (char)h[5] + (char)h[6] + (char)h[7];
        if (s32 == 1)
        {
            if (pos + 16 > limitEnd) return false;
            var ext = ReadExact(fs, 8);
            if (ext == null || ext.Length < 8) return false;
            var s64 = ReadU64Be(ext, 0);
            if (s64 < 16) return false;
            size = s64; headerSize = 16;
        }
        else
        {
            size = s32;
            if (s32 != 0 && s32 < 8) return false;
        }
        if (size != 0 && size > (ulong)(limitEnd - pos)) return false;
        return true;
    }

    private static double ReadMvhdSeconds(Stream fs, long contentPos, long contentLen)
    {
        if (contentLen < 20) return 0;
        fs.Position = contentPos;
        var b = ReadExact(fs, (int)Math.Min(contentLen, 32L));
        if (b == null || b.Length < 20) return 0;
        if (b[0] == 1)
        {
            if (b.Length < 32) return 0;
            ulong timescale = ReadU32Be(b, 20);
            ulong duration = ReadU64Be(b, 24);
            if (timescale > 0 && duration > 0 && duration != ulong.MaxValue)
                return (double)duration / timescale;
            return 0;
        }
        var ts = (ulong)ReadU32Be(b, 12);
        var dur = (ulong)ReadU32Be(b, 16);
        if (ts > 0 && dur > 0 && dur != uint.MaxValue) return (double)dur / ts;
        return 0;
    }

    private static int Mp3BitrateKbps(int versionId, int layer, int index)
    {
        if (index <= 0 || index >= 15) return 0;
        int[] table;
        if (versionId == 3) // MPEG-1
        {
            if (layer == 3) table = new[] { 0, 32, 64, 96, 128, 160, 192, 224, 256, 288, 320, 352, 384, 416, 448 };
            else if (layer == 2) table = new[] { 0, 32, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 384 };
            else table = new[] { 0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320 };
        }
        else
        {
            if (layer == 3) table = new[] { 0, 32, 48, 56, 64, 80, 96, 112, 128, 144, 160, 176, 192, 224, 256 };
            else table = new[] { 0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160 };
        }
        return table[index];
    }

    private static bool TryParseMp3Frame(byte[] buf, int pos, out int frameLen, out int bitrateKbps, out int sampleRate, out int samplesPerFrame, out bool mono)
    {
        frameLen = 0; bitrateKbps = 0; sampleRate = 0; samplesPerFrame = 0; mono = false;
        if (pos < 0 || pos + 4 > buf.Length) return false;
        var b0 = buf[pos]; var b1 = buf[pos + 1]; var b2 = buf[pos + 2]; var b3 = buf[pos + 3];
        if (b0 != 0xFF || (b1 & 0xE0) != 0xE0) return false;
        var versionId = (b1 >> 3) & 3; // 3=MPEG1, 2=MPEG2, 0=MPEG2.5
        var layerId = (b1 >> 1) & 3;  // 3=L1, 2=L2, 1=L3
        if (versionId == 1 || layerId == 0) return false;
        var brIdx = (b2 >> 4) & 15;
        var srIdx = (b2 >> 2) & 3;
        if (brIdx == 0 || brIdx >= 15 || srIdx >= 3) return false;
        bitrateKbps = Mp3BitrateKbps(versionId, layerId, brIdx);
        if (bitrateKbps <= 0) return false;

        var baseSr = new[] { 44100, 48000, 32000 }[srIdx];
        sampleRate = versionId == 3 ? baseSr : (versionId == 2 ? baseSr / 2 : baseSr / 4);
        var pad = (b2 >> 1) & 1;
        mono = ((b3 >> 6) & 3) == 3;

        long bps = bitrateKbps * 1000L;
        if (layerId == 3) // Layer I
        {
            frameLen = (int)((12 * bps / sampleRate + pad) * 4);
            samplesPerFrame = 384;
        }
        else if (layerId == 1) // Layer III
        {
            frameLen = (int)((versionId == 3 ? 144L : 72L) * bps / sampleRate + pad);
            samplesPerFrame = versionId == 3 ? 1152 : 576;
        }
        else // Layer II
        {
            frameLen = (int)(144L * bps / sampleRate + pad);
            samplesPerFrame = 1152;
        }
        return frameLen > 4;
    }

    private static double ReadMp3Seconds(Stream fs)
    {
        var id3End = SkipId3v2(fs);
        var fileLen = fs.Length;
        var scanLen = (int)Math.Min(256L * 1024L, Math.Max(0, fileLen - id3End));
        if (scanLen < 4) return 0;
        fs.Position = id3End;
        var buf = ReadExact(fs, scanLen);
        if (buf == null || buf.Length < 4) return 0;

        for (var pos = 0; pos + 4 <= buf.Length; pos++)
        {
            int frameLen, bitrate, sr, spf;
            bool mono;
            if (!TryParseMp3Frame(buf, pos, out frameLen, out bitrate, out sr, out spf, out mono)) continue;
            // 确认下一帧也是同步头（避免把标签/填充里的 0xFF 误判成帧）
            var nextOk = pos + frameLen + 2 <= buf.Length &&
                         buf[pos + frameLen] == 0xFF && (buf[pos + frameLen + 1] & 0xE0) == 0xE0;

            var xingOff = pos + versionXingOffset(pos, buf);
            if (xingOff + 16 <= buf.Length)
            {
                var tag = Encoding.ASCII.GetString(buf, xingOff, 4);
                if (tag == "Xing" || tag == "Info")
                {
                    var flags = (buf[xingOff + 4] << 24) | (buf[xingOff + 5] << 16) | (buf[xingOff + 6] << 8) | buf[xingOff + 7];
                    if ((flags & 1) != 0)
                    {
                        long frames = ((long)buf[xingOff + 8] << 24) | ((long)buf[xingOff + 9] << 16) | ((long)buf[xingOff + 10] << 8) | buf[xingOff + 11];
                        if (frames > 0 && sr > 0) return (double)frames * spf / sr;
                    }
                    break;
                }
            }

            // Fraunhofer VBRI 头位于帧同步字后第 36 字节
            var vbriOff = pos + 36;
            if (vbriOff + 18 <= buf.Length)
            {
                var tag = Encoding.ASCII.GetString(buf, vbriOff, 4);
                if (tag == "VBRI")
                {
                    long frames = ((long)buf[vbriOff + 14] << 24) | ((long)buf[vbriOff + 15] << 16) | ((long)buf[vbriOff + 16] << 8) | buf[vbriOff + 17];
                    if (frames > 0 && sr > 0) return (double)frames * spf / sr;
                }
            }

            if (!nextOk && pos + frameLen < buf.Length) continue;
            var audioStart = id3End + pos;
            long audioEnd = fileLen;
            if (audioEnd >= 128)
            {
                fs.Position = audioEnd - 128;
                var tail = ReadExact(fs, 3);
                if (tail != null && tail.Length == 3 && Ascii4(tail, 0, "TAG")) audioEnd -= 128;
            }
            var audioBytes = audioEnd - audioStart;
            if (audioBytes <= 0 || bitrate <= 0) return 0;
            return (double)audioBytes * 8.0 / (bitrate * 1000.0);
        }
        return 0;
    }

    private static int versionXingOffset(int pos, byte[] buf)
    {
        var b1 = buf[pos + 1];
        var b3 = buf[pos + 3];
        var ver = (b1 >> 3) & 3;
        var mono = ((b3 >> 6) & 3) == 3;
        // 相对帧同步字的偏移 = 4 字节帧头 + SideInfo（M1 单声道 17/立体声 32，M2/2.5 单声道 9/立体声 17）
        return ver == 3 ? (mono ? 21 : 36) : (mono ? 13 : 21);
    }

    private static byte[] ReadExact(Stream fs, int count)
    {
        if (count <= 0) return Array.Empty<byte>();
        var buf = new byte[count];
        var total = 0;
        while (total < count)
        {
            var n = fs.Read(buf, total, count - total);
            if (n <= 0) break;
            total += n;
        }
        if (total == count) return buf;
        var part = new byte[total];
        Buffer.BlockCopy(buf, 0, part, 0, total);
        return part;
    }

    private static bool Ascii4(byte[] b, int off, string s)
    {
        return b != null && off + 4 <= b.Length &&
               b[off] == s[0] && b[off + 1] == s[1] && b[off + 2] == s[2] && b[off + 3] == s[3];
    }

    private static uint ReadU32Le(byte[] b, int off) =>
        (uint)(b[off] | ((uint)b[off + 1] << 8) | ((uint)b[off + 2] << 16) | ((uint)b[off + 3] << 24));

    private static uint ReadU32Be(byte[] b, int off) =>
        (uint)((b[off] << 24) | (b[off + 1] << 16) | (b[off + 2] << 8) | b[off + 3]);

    private static ulong ReadU64Le(byte[] b, int off) =>
        ((ulong)ReadU32Le(b, off + 4) << 32) | ReadU32Le(b, off);

    private static ulong ReadU64Be(byte[] b, int off) =>
        ((ulong)ReadU32Be(b, off) << 32) | ReadU32Be(b, off + 4);
}
