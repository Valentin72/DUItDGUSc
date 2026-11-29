using System.Diagnostics;
using SkiaSharp;

namespace Duit.DwinKit;

/// <summary>Генератор видео-контейнера DWIN DGUS II (&lt;VideoId&gt;.icl, формат Movie Tool DGUS_3).</summary>
public static class VideoIclWriter
{
    public static void BuildFromSource(string outIclPath, string? sourcePath, int targetW, int targetH, int fps = 23)
    {
        if (!string.IsNullOrWhiteSpace(sourcePath) && File.Exists(sourcePath) &&
            sourcePath.EndsWith(".icl", StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(sourcePath, outIclPath, overwrite: true);
            return;
        }

        var frames = new List<(byte[] Jpg, int W, int H)>();
        int w = Math.Max(16, (targetW + 3) & ~3);
        int h = Math.Max(16, (targetH + 3) & ~3);

        if (!string.IsNullOrWhiteSpace(sourcePath) && Directory.Exists(sourcePath))
        {
            foreach (var f in Directory.GetFiles(sourcePath)
                .Where(f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f).Take(250))
            {
                using var bmp = SKBitmap.Decode(f);
                if (bmp != null) frames.Add(ResizeAndEncode(bmp, w, h));
            }
        }
        else if (!string.IsNullOrWhiteSpace(sourcePath) && File.Exists(sourcePath))
        {
                    if (sourcePath.EndsWith(".avi", StringComparison.OrdinalIgnoreCase))
            {
                byte[] avi = File.ReadAllBytes(sourcePath);
                for (int i = 0; i < avi.Length - 4 && frames.Count < 250; i++)
                {
                    if (avi[i] == 0xFF && avi[i + 1] == 0xD8 && avi[i + 2] == 0xFF)
                    {
                        int end = i + 3;
                        while (end < avi.Length - 1 && !(avi[end] == 0xFF && avi[end + 1] == 0xD9)) end++;
                        if (end < avi.Length - 1)
                        {
                            using var ms = new MemoryStream(avi, i, end + 2 - i);
                            using var bmp = SKBitmap.Decode(ms);
                            if (bmp != null) frames.Add(ResizeAndEncode(bmp, w, h));
                            i = end + 1;
                        }
                    }
                }
            }
            else if (sourcePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                sourcePath.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                sourcePath.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase))
            {
                using var bmp = SKBitmap.Decode(sourcePath);
                if (bmp != null) frames.Add(ResizeAndEncode(bmp, w, h));
            }
            else
            {
                TryExtractWithFfmpeg(sourcePath, w, h, fps, frames);
            }
        }

        if (frames.Count == 0)
        {
            // Генерируем 24-кадровую демо-анимацию, если ffmpeg не установлен
            for (int i = 0; i < 24; i++)
            {
                using var bmp = new SKBitmap(w, h);
                using var cv = new SKCanvas(bmp);
                cv.Clear(SKColor.Parse("#090D16"));
                using var p = new SKPaint { Color = SKColor.Parse("#38BDF8"), IsAntialias = true };
                float cx = w * (0.15f + 0.7f * (i / 23f));
                cv.DrawCircle(cx, h / 2f, Math.Min(w, h) * 0.14f, p);
                DwinConv.DrawText(cv, $"DWIN VIDEO FRAME {i + 1}/24", 0, 0, w, h, "#E2E8F0", 16f, true);
                frames.Add((SpriteLib40.Jpeg(bmp), w, h));
            }
        }

        WriteVideoIcl(outIclPath, frames);
    }

    private static (byte[] Jpg, int W, int H) ResizeAndEncode(SKBitmap src, int w, int h)
    {
        using var dst = new SKBitmap(w, h);
        using var cv = new SKCanvas(dst);
        cv.Clear(SKColors.Black);
        cv.DrawBitmap(src, new SKRect(0, 0, w, h));
        return (SpriteLib40.Jpeg(dst), w, h);
    }

    private static void TryExtractWithFfmpeg(string videoFile, int w, int h, int fps, List<(byte[] Jpg, int W, int H)> frames)
    {
        string tmpDir = Path.Combine(Path.GetTempPath(), "duit_vid_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = File.Exists(@"C:\Projects\DUIt\dist\ffmpeg.exe") ? @"C:\Projects\DUIt\dist\ffmpeg.exe" : "ffmpeg",
                Arguments = $"-y -i \"{videoFile}\" -vf \"fps={Math.Clamp(fps, 5, 30)},scale={w}:{h}\" -q:v 6 \"{Path.Combine(tmpDir, "f_%04d.jpg")}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using var pr = Process.Start(psi);
            pr?.WaitForExit(15000);
            foreach (var f in Directory.GetFiles(tmpDir, "f_*.jpg").OrderBy(f => f).Take(250))
                frames.Add((File.ReadAllBytes(f), w, h));
        }
        catch { }
        finally { try { Directory.Delete(tmpDir, true); } catch { } }
    }

    public static void WriteVideoIcl(string path, List<(byte[] Jpg, int W, int H)> frames)
    {
        int count = Math.Max(1, frames.Count);
        int headerSize = 16 + count * 4;
        int dataLen = frames.Sum(it => Be.Align4(10 + it.Jpg.Length));
        var buf = new byte[headerSize + dataLen];
        System.Text.Encoding.ASCII.GetBytes("DGUS_3").CopyTo(buf, 0);
        buf[6] = 0xFF; buf[7] = 0xFF;
        Be.W32(buf, 8, 0x78000000u | (uint)(buf.Length - 8));
        buf[12] = 0x04; buf[13] = 0x04;
        ushort lastIdx = (ushort)(count - 1);
        buf[14] = (byte)(lastIdx & 0xFF);
        buf[15] = (byte)(lastIdx >> 8);
        int cur = headerSize;
        for (int i = 0; i < count; i++)
        {
            Be.W32(buf, 16 + i * 4, 0x78000000u | (uint)cur);
            var (jpg, w, h) = frames[i];
            Be.W16(buf, cur, Be.ClampU(w));
            Be.W16(buf, cur + 2, Be.ClampU(h));
            buf[cur + 4] = 0x02; buf[cur + 5] = 0x72;
            Be.W32(buf, cur + 6, (uint)jpg.Length);
            jpg.CopyTo(buf, cur + 10);
            cur += Be.Align4(10 + jpg.Length);
        }
        File.WriteAllBytes(path, buf);
    }
}
