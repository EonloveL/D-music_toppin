using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace MusicToppin;

/// <summary>GDI+ 封面裁方缩放与 PNG 编解码（主程序用，不进入无 WinForms 单测）。</summary>
internal static class VinylCoverBitmap
{
    public const int TargetSize = 256;

    /// <summary>将原始图片字节居中裁成 256×256 正方形 PNG 字节，供桌面 GDI+ 与浏览器 /cover 共用。</summary>
    public static byte[] NormalizeToSquarePng(byte[] rawBytes)
    {
        if (rawBytes == null || rawBytes.Length == 0 || rawBytes.Length > VinylCover.MaxDownloadBytes)
            return null;

        try
        {
            using (var ms = new MemoryStream(rawBytes))
            using (var src = Image.FromStream(ms, useEmbeddedColorManagement: false, validateImageData: true))
            {
                int sx, sy, side;
                VinylCover.CenterCropSquare(src.Width, src.Height, out sx, out sy, out side);
                if (side <= 0) return null;

                using (var dst = new Bitmap(TargetSize, TargetSize, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(dst))
                using (var outMs = new MemoryStream())
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    g.DrawImage(src,
                        new Rectangle(0, 0, TargetSize, TargetSize),
                        new Rectangle(sx, sy, side, side),
                        GraphicsUnit.Pixel);
                    dst.Save(outMs, ImageFormat.Png);
                    return outMs.ToArray();
                }
            }
        }
        catch
        {
            return null;
        }
    }

    public static Bitmap DecodeBitmap(byte[] pngBytes)
    {
        if (pngBytes == null || pngBytes.Length == 0) return null;
        try
        {
            using (var ms = new MemoryStream(pngBytes))
            using (var tmp = Image.FromStream(ms, useEmbeddedColorManagement: false, validateImageData: true))
            {
                return new Bitmap(tmp);
            }
        }
        catch
        {
            return null;
        }
    }
}
