using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Formatters.Binary;

namespace DwinTftBridge;

internal static class TftSizeSynchronizer
{
    public static void SyncFromHmi(string projectDir, string templateTft, BinaryFormatter bf)
    {
        string hmiPath = Path.Combine(projectDir, "DWprj.hmi");
        if (!File.Exists(hmiPath) || !File.Exists(templateTft)) return;

        int w = 0, h = 0;
        foreach (var line in File.ReadAllLines(hmiPath))
        {
            if (line.StartsWith("SCREENDSIZE=", StringComparison.OrdinalIgnoreCase))
            {
                var parts = line.Substring(12).Trim().Split('X', 'x');
                if (parts.Length == 2) { int.TryParse(parts.ElementAt(0), out w); int.TryParse(parts.ElementAt(1), out h); }
            }
        }
        if (w <= 0 || h <= 0) return;

        object doc;
        using (var fs = File.OpenRead(templateTft)) doc = bf.Deserialize(fs);
        var fW = doc.GetType().GetField("_width", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        var fH = doc.GetType().GetField("_height", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        fW?.SetValue(doc, w);
        fH?.SetValue(doc, h);
        using (var fs = File.Create(templateTft)) bf.Serialize(fs, doc);
    }
}

