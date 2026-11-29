using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SkiaSharp;

namespace Duit;

public static class DwinJpegEncoder
{
    public static byte[] Encode(SKBitmap bmp, int quality = 90)
    {
        if (OperatingSystem.IsWindows())
            return EncodeWindowsGdi(bmp, quality);

        using var pix = bmp.PeekPixels()!;
        using var data = pix.Encode(new SKJpegEncoderOptions(quality, SKJpegEncoderDownsample.Downsample420, SKJpegEncoderAlphaOption.Ignore))!;
        return data.ToArray();
    }

    [SupportedOSPlatform("windows")]
    private static byte[] EncodeWindowsGdi(SKBitmap skBmp, int quality)
    {
        int w = skBmp.Width;
        int h = skBmp.Height;
        using var rgba = skBmp.ColorType == SKColorType.Bgra8888
            ? null
            : skBmp.Copy(SKColorType.Bgra8888);
        var src = rgba ?? skBmp;

        using var gdiBmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        var rect = new Rectangle(0, 0, w, h);
        var bmpData = gdiBmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
        try
        {
            IntPtr srcPtr = src.GetPixels();
            int srcStride = src.RowBytes;
            int dstStride = bmpData.Stride;
            byte[] srcRow = new byte[w * 4];
            byte[] dstRow = new byte[w * 3];

            for (int y = 0; y < h; y++)
            {
                Marshal.Copy(srcPtr + y * srcStride, srcRow, 0, srcRow.Length);
                for (int x = 0; x < w; x++)
                {
                    int s = x * 4;
                    int d = x * 3;
                    dstRow[d] = srcRow[s];
                    dstRow[d + 1] = srcRow[s + 1];
                    dstRow[d + 2] = srcRow[s + 2];
                }
                Marshal.Copy(dstRow, 0, bmpData.Scan0 + y * dstStride, dstRow.Length);
            }
        }
        finally
        {
            gdiBmp.UnlockBits(bmpData);
        }

        using var ms = new MemoryStream();
        var jpgCodec = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
        if (jpgCodec != null)
        {
            using var encParams = new EncoderParameters(1);
            encParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)Math.Clamp(quality, 50, 100));
            gdiBmp.Save(ms, jpgCodec, encParams);
        }
        else
        {
            gdiBmp.Save(ms, ImageFormat.Jpeg);
        }
        return ms.ToArray();
    }
}