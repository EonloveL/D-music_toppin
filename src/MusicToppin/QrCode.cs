using System;
using System.Text;

namespace MusicToppin;

/// <summary>
/// 离线二维码编码器（ISO/IEC 18004 Byte 模式，纠错等级 M，支持 Version 1–10）。
/// 零外部依赖，纯 C#，可直接编入 run-tests.ps1 离线单测。
/// </summary>
internal static class QrCode
{
    public const int QuietZoneModules = 4;

    private struct VersionSpec
    {
        public int Version;
        public int DataCodewords;
        public int EcPerBlock;
        public int BlocksGroup1;
        public int DataGroup1;
        public int BlocksGroup2;
        public int DataGroup2;
        public int[] Alignment;
    }

    // ECC Level M 容量与分块表（ISO/IEC 18004 Table 9, Version 1–10）
    private static readonly VersionSpec[] Versions =
    {
        new VersionSpec { Version = 1, DataCodewords = 16, EcPerBlock = 10, BlocksGroup1 = 1, DataGroup1 = 16, Alignment = Array.Empty<int>() },
        new VersionSpec { Version = 2, DataCodewords = 28, EcPerBlock = 16, BlocksGroup1 = 1, DataGroup1 = 28, Alignment = new[] { 6, 18 } },
        new VersionSpec { Version = 3, DataCodewords = 44, EcPerBlock = 26, BlocksGroup1 = 1, DataGroup1 = 44, Alignment = new[] { 6, 22 } },
        new VersionSpec { Version = 4, DataCodewords = 64, EcPerBlock = 18, BlocksGroup1 = 2, DataGroup1 = 32, Alignment = new[] { 6, 26 } },
        new VersionSpec { Version = 5, DataCodewords = 86, EcPerBlock = 24, BlocksGroup1 = 2, DataGroup1 = 43, Alignment = new[] { 6, 30 } },
        new VersionSpec { Version = 6, DataCodewords = 108, EcPerBlock = 16, BlocksGroup1 = 4, DataGroup1 = 27, Alignment = new[] { 6, 34 } },
        new VersionSpec { Version = 7, DataCodewords = 124, EcPerBlock = 18, BlocksGroup1 = 4, DataGroup1 = 31, Alignment = new[] { 6, 22, 38 } },
        new VersionSpec { Version = 8, DataCodewords = 154, EcPerBlock = 22, BlocksGroup1 = 2, DataGroup1 = 38, BlocksGroup2 = 2, DataGroup2 = 39, Alignment = new[] { 6, 24, 42 } },
        new VersionSpec { Version = 9, DataCodewords = 182, EcPerBlock = 22, BlocksGroup1 = 3, DataGroup1 = 36, BlocksGroup2 = 2, DataGroup2 = 37, Alignment = new[] { 6, 26, 46 } },
        new VersionSpec { Version = 10, DataCodewords = 216, EcPerBlock = 26, BlocksGroup1 = 4, DataGroup1 = 43, BlocksGroup2 = 1, DataGroup2 = 44, Alignment = new[] { 6, 28, 50 } }
    };

    // Version 7–10 的 18-bit BCH 版本信息（ISO/IEC 18004 Annex D）
    private static readonly int[] VersionInfoBits = { 0, 0, 0, 0, 0, 0, 0, 0x07C94, 0x085BC, 0x09A99, 0x0A4D3 };

    // ECC Level M (00) + Mask 0..7 对应的 15-bit BCH 格式信息（已 XOR 0x5412）
    private static readonly int[] FormatBitsM = { 0x5412, 0x5125, 0x5E7C, 0x5B4B, 0x45F9, 0x40CE, 0x4F97, 0x4AA0 };

    private static readonly byte[] GfExp = new byte[512];
    private static readonly byte[] GfLog = new byte[256];

    static QrCode()
    {
        var x = 1;
        for (var i = 0; i < 255; i++)
        {
            GfExp[i] = (byte)x;
            GfLog[x] = (byte)i;
            x <<= 1;
            if ((x & 0x100) != 0) x ^= 0x11D;
        }
        for (var i = 255; i < 512; i++) GfExp[i] = GfExp[i - 255];
    }

    public static bool[,] Encode(string text)
    {
        var payload = Encoding.UTF8.GetBytes(text ?? "");
        var spec = SelectVersion(payload.Length);
        var dataCodewords = BuildDataCodewords(payload, spec);
        var interleaved = BuildInterleavedCodewords(dataCodewords, spec);

        var size = 17 + spec.Version * 4;
        var baseModules = new bool[size, size];
        var isFunction = new bool[size, size];

        DrawFinderAndSeparators(baseModules, isFunction, size);
        DrawAlignmentPatterns(baseModules, isFunction, spec.Alignment);
        DrawTimingPatterns(baseModules, isFunction, size);
        SetFunctionModule(baseModules, isFunction, 8, size - 8, true); // dark module
        ReserveFormatAreas(isFunction, size);
        if (spec.Version >= 7) DrawVersionInfo(baseModules, isFunction, spec.Version, size);

        PlaceDataBits(baseModules, isFunction, interleaved, size);

        var bestMask = 0;
        var bestPenalty = int.MaxValue;
        bool[,] bestMatrix = null;

        for (var mask = 0; mask < 8; mask++)
        {
            var candidate = (bool[,])baseModules.Clone();
            ApplyMask(candidate, isFunction, mask, size);
            DrawFormatInfo(candidate, FormatBitsM[mask], size);
            var penalty = ComputePenalty(candidate, size);
            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
                bestMask = mask;
                bestMatrix = candidate;
            }
        }

        _ = bestMask;
        return bestMatrix;
    }

    private static VersionSpec SelectVersion(int byteLength)
    {
        for (var i = 0; i < Versions.Length; i++)
        {
            var countBits = Versions[i].Version <= 9 ? 8 : 16;
            var totalBits = 4 + countBits + byteLength * 8;
            if (totalBits <= Versions[i].DataCodewords * 8) return Versions[i];
        }
        throw new ArgumentException("二维码内容过长（超过 Version 10 ECC-M 容量）");
    }

    private static byte[] BuildDataCodewords(byte[] payload, VersionSpec spec)
    {
        var totalBits = spec.DataCodewords * 8;
        var bits = new bool[totalBits];
        var pos = 0;

        AppendBits(bits, ref pos, 0x4, 4); // Byte mode
        var countBits = spec.Version <= 9 ? 8 : 16;
        AppendBits(bits, ref pos, payload.Length, countBits);
        for (var i = 0; i < payload.Length; i++) AppendBits(bits, ref pos, payload[i], 8);

        var terminator = Math.Min(4, totalBits - pos);
        for (var i = 0; i < terminator; i++) bits[pos++] = false;
        while ((pos & 7) != 0 && pos < totalBits) bits[pos++] = false;

        var codewords = new byte[spec.DataCodewords];
        var byteCount = pos / 8;
        for (var i = 0; i < byteCount; i++)
        {
            var b = 0;
            for (var j = 0; j < 8; j++) b = (b << 1) | (bits[i * 8 + j] ? 1 : 0);
            codewords[i] = (byte)b;
        }

        var padA = true;
        for (var i = byteCount; i < codewords.Length; i++)
        {
            codewords[i] = padA ? (byte)0xEC : (byte)0x11;
            padA = !padA;
        }
        return codewords;
    }

    private static void AppendBits(bool[] bits, ref int pos, int value, int bitCount)
    {
        for (var i = bitCount - 1; i >= 0; i--)
        {
            bits[pos++] = ((value >> i) & 1) != 0;
        }
    }

    private static byte[] BuildInterleavedCodewords(byte[] data, VersionSpec spec)
    {
        var totalBlocks = spec.BlocksGroup1 + spec.BlocksGroup2;
        var dataBlocks = new byte[totalBlocks][];
        var ecBlocks = new byte[totalBlocks][];
        var generator = BuildRsGenerator(spec.EcPerBlock);

        var offset = 0;
        var maxDataLen = 0;
        for (var i = 0; i < totalBlocks; i++)
        {
            var len = i < spec.BlocksGroup1 ? spec.DataGroup1 : spec.DataGroup2;
            var block = new byte[len];
            Buffer.BlockCopy(data, offset, block, 0, len);
            offset += len;
            dataBlocks[i] = block;
            ecBlocks[i] = ComputeRsRemainder(block, generator, spec.EcPerBlock);
            if (len > maxDataLen) maxDataLen = len;
        }

        var result = new byte[spec.DataCodewords + totalBlocks * spec.EcPerBlock];
        var idx = 0;
        for (var c = 0; c < maxDataLen; c++)
        {
            for (var b = 0; b < totalBlocks; b++)
            {
                if (c < dataBlocks[b].Length) result[idx++] = dataBlocks[b][c];
            }
        }
        for (var c = 0; c < spec.EcPerBlock; c++)
        {
            for (var b = 0; b < totalBlocks; b++)
            {
                result[idx++] = ecBlocks[b][c];
            }
        }
        return result;
    }

    private static byte GfMul(byte a, byte b)
    {
        if (a == 0 || b == 0) return 0;
        return GfExp[GfLog[a] + GfLog[b]];
    }

    private static byte[] BuildRsGenerator(int degree)
    {
        var poly = new byte[degree + 1];
        poly[degree] = 1;
        for (var i = 0; i < degree; i++)
        {
            var root = GfExp[i];
            for (var j = 0; j < degree; j++)
            {
                poly[j] = (byte)(GfMul(poly[j], root) ^ poly[j + 1]);
            }
            poly[degree] = GfMul(poly[degree], root);
        }
        return poly;
    }

    private static byte[] ComputeRsRemainder(byte[] data, byte[] generator, int degree)
    {
        var rem = new byte[degree];
        for (var i = 0; i < data.Length; i++)
        {
            var factor = (byte)(data[i] ^ rem[0]);
            for (var j = 0; j < degree - 1; j++) rem[j] = rem[j + 1];
            rem[degree - 1] = 0;
            for (var j = 0; j < degree; j++)
            {
                rem[j] ^= GfMul(generator[j + 1], factor);
            }
        }
        return rem;
    }

    private static void SetFunctionModule(bool[,] m, bool[,] fn, int x, int y, bool dark)
    {
        m[y, x] = dark;
        fn[y, x] = true;
    }

    private static void DrawFinderAndSeparators(bool[,] m, bool[,] fn, int size)
    {
        DrawFinder(m, fn, 0, 0, size);
        DrawFinder(m, fn, size - 7, 0, size);
        DrawFinder(m, fn, 0, size - 7, size);
    }

    private static void DrawFinder(bool[,] m, bool[,] fn, int ox, int oy, int size)
    {
        for (var dy = -1; dy <= 7; dy++)
        {
            var y = oy + dy;
            if (y < 0 || y >= size) continue;
            for (var dx = -1; dx <= 7; dx++)
            {
                var x = ox + dx;
                if (x < 0 || x >= size) continue;
                var inPattern = dx >= 0 && dx <= 6 && dy >= 0 && dy <= 6;
                var dark = false;
                if (inPattern)
                {
                    var border = dx == 0 || dx == 6 || dy == 0 || dy == 6;
                    var core = dx >= 2 && dx <= 4 && dy >= 2 && dy <= 4;
                    dark = border || core;
                }
                SetFunctionModule(m, fn, x, y, dark);
            }
        }
    }

    private static void DrawAlignmentPatterns(bool[,] m, bool[,] fn, int[] centers)
    {
        if (centers == null || centers.Length == 0) return;
        for (var i = 0; i < centers.Length; i++)
        {
            for (var j = 0; j < centers.Length; j++)
            {
                var cx = centers[i];
                var cy = centers[j];
                if (fn[cy, cx]) continue; // 跳过与定位图案重叠的三个角
                for (var dy = -2; dy <= 2; dy++)
                {
                    for (var dx = -2; dx <= 2; dx++)
                    {
                        var dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        SetFunctionModule(m, fn, cx + dx, cy + dy, dist != 1);
                    }
                }
            }
        }
    }

    private static void DrawTimingPatterns(bool[,] m, bool[,] fn, int size)
    {
        for (var i = 8; i < size - 8; i++)
        {
            var dark = (i & 1) == 0;
            if (!fn[6, i]) SetFunctionModule(m, fn, i, 6, dark);
            if (!fn[i, 6]) SetFunctionModule(m, fn, 6, i, dark);
        }
    }

    private static void ReserveFormatAreas(bool[,] fn, int size)
    {
        for (var i = 0; i <= 8; i++)
        {
            if (i != 6) { fn[8, i] = true; fn[i, 8] = true; }
        }
        for (var i = size - 8; i < size; i++) fn[8, i] = true;
        for (var i = size - 7; i < size; i++) fn[i, 8] = true;
    }

    private static void DrawVersionInfo(bool[,] m, bool[,] fn, int version, int size)
    {
        var bits = VersionInfoBits[version];
        for (var i = 0; i < 18; i++)
        {
            var dark = ((bits >> i) & 1) != 0;
            var a = size - 11 + (i % 3);
            var b = i / 3;
            SetFunctionModule(m, fn, a, b, dark);
            SetFunctionModule(m, fn, b, a, dark);
        }
    }

    private static void PlaceDataBits(bool[,] m, bool[,] fn, byte[] data, int size)
    {
        var bitIndex = 0;
        var totalBits = data.Length * 8;
        var upward = true;

        for (var right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (var vert = 0; vert < size; vert++)
            {
                var y = upward ? (size - 1 - vert) : vert;
                for (var j = 0; j < 2; j++)
                {
                    var x = right - j;
                    if (fn[y, x]) continue;
                    var dark = false;
                    if (bitIndex < totalBits)
                    {
                        dark = ((data[bitIndex >> 3] >> (7 - (bitIndex & 7))) & 1) != 0;
                        bitIndex++;
                    }
                    m[y, x] = dark;
                }
            }
            upward = !upward;
        }
    }

    private static void ApplyMask(bool[,] m, bool[,] fn, int mask, int size)
    {
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (fn[y, x]) continue;
                bool invert;
                switch (mask)
                {
                    case 0: invert = ((x + y) & 1) == 0; break;
                    case 1: invert = (y & 1) == 0; break;
                    case 2: invert = (x % 3) == 0; break;
                    case 3: invert = ((x + y) % 3) == 0; break;
                    case 4: invert = (((y / 2) + (x / 3)) & 1) == 0; break;
                    case 5: invert = (((x * y) % 2) + ((x * y) % 3)) == 0; break;
                    case 6: invert = ((((x * y) % 2) + ((x * y) % 3)) & 1) == 0; break;
                    default: invert = ((((x + y) % 2) + ((x * y) % 3)) & 1) == 0; break;
                }
                if (invert) m[y, x] = !m[y, x];
            }
        }
    }

    private static void DrawFormatInfo(bool[,] m, int bits, int size)
    {
        // m[row, col]：标准 ISO/IEC 18004 坐标（两副本分别位于左上与右上/左下）
        for (var i = 0; i <= 5; i++) m[i, 8] = ((bits >> i) & 1) != 0;
        m[7, 8] = ((bits >> 6) & 1) != 0;
        m[8, 8] = ((bits >> 7) & 1) != 0;
        m[8, 7] = ((bits >> 8) & 1) != 0;
        for (var i = 9; i < 15; i++) m[8, 14 - i] = ((bits >> i) & 1) != 0;

        for (var i = 0; i < 8; i++) m[8, size - 1 - i] = ((bits >> i) & 1) != 0;
        for (var i = 8; i < 15; i++) m[size - 15 + i, 8] = ((bits >> i) & 1) != 0;
    }

    private static int ComputePenalty(bool[,] m, int size)
    {
        var penalty = 0;

        // Rule 1: 行/列连续同色 >= 5
        for (var y = 0; y < size; y++)
        {
            var run = 1;
            for (var x = 1; x < size; x++)
            {
                if (m[y, x] == m[y, x - 1]) run++;
                else { if (run >= 5) penalty += 3 + (run - 5); run = 1; }
            }
            if (run >= 5) penalty += 3 + (run - 5);
        }
        for (var x = 0; x < size; x++)
        {
            var run = 1;
            for (var y = 1; y < size; y++)
            {
                if (m[y, x] == m[y - 1, x]) run++;
                else { if (run >= 5) penalty += 3 + (run - 5); run = 1; }
            }
            if (run >= 5) penalty += 3 + (run - 5);
        }

        // Rule 2: 2x2 同色块
        for (var y = 0; y < size - 1; y++)
        {
            for (var x = 0; x < size - 1; x++)
            {
                var c = m[y, x];
                if (m[y, x + 1] == c && m[y + 1, x] == c && m[y + 1, x + 1] == c) penalty += 3;
            }
        }

        // Rule 4: 黑块比例偏离 50%
        var darkCount = 0;
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                if (m[y, x]) darkCount++;
        var total = size * size;
        var percentDeviation = Math.Abs((darkCount * 100 / total) - 50);
        penalty += (percentDeviation / 5) * 10;

        return penalty;
    }
}
