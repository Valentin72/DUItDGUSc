using System;
using System.IO;
using SkiaSharp;

namespace Duit;

/// <summary>
/// Генератор бинарного файла шрифтов 0_DWIN_ASC.HZK для контроллеров DWIN T5L (DGUS II).
/// Формат: 60 размеров (ширина W = 4..63, высота H = 2*W), по 128 ASCII-символов (0x00..0x7F),
/// построчная 1-bit упаковка MSB-first. Итоговый размер: ровно 3 082 752 байта.
/// </summary>
public static class DwinFontHzkWriter
{
    public static void Write(string path, string fontFamily = "Consolas")
    {
        using var typeface = SKTypeface.FromFamilyName(fontFamily, SKFontStyle.Normal)
                             ?? SKTypeface.Default;
        using var font = new SKFont(typeface, 16f)
        {
            Subpixel = false,
            Edging = SKFontEdging.Alias
        };
        using var paint = new SKPaint
        {
            Color = SKColors.White,
            IsAntialias = false
        };

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 65536);

        for (int w = 4; w <= 64; w++)
        {
            int h = w * 2;
            int bytesPerRow = (w + 7) / 8;
            byte[] glyphBuf = new byte[bytesPerRow * h];

            using var bmp = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var canvas = new SKCanvas(bmp);

            font.Size = h * 0.82f;
            var metrics = font.Metrics;
            float baselineY = (h - (metrics.Ascent + metrics.Descent)) / 2f;

            for (int code = 0; code < 128; code++)
            {
                Array.Clear(glyphBuf, 0, glyphBuf.Length);
                canvas.Clear(SKColors.Black);

                if (code >= 32 && code < 127)
                {
                    string ch = ((char)code).ToString();
                    float adv = font.MeasureText(ch, paint);
                    float scaleX = adv > w ? (w / adv) : 1f;
                    float drawX = Math.Max(0f, (w - adv * scaleX) / 2f);

                    canvas.Save();
                    if (scaleX < 1f)
                        canvas.Scale(scaleX, 1f);
                    canvas.DrawText(ch, drawX / scaleX, baselineY, SKTextAlign.Left, font, paint);
                    canvas.Restore();

                    for (int y = 0; y < h; y++)
                    {
                        int rowOffset = y * bytesPerRow;
                        for (int x = 0; x < w; x++)
                        {
                            if (bmp.GetPixel(x, y).Red > 96)
                                glyphBuf[rowOffset + (x >> 3)] |= (byte)(1 << (7 - (x & 7)));
                        }
                    }
                }

                fs.Write(glyphBuf, 0, glyphBuf.Length);
            }
        }
    }
}