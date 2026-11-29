namespace Duit.DwinKit;

public static class NativeProjectTarget
{
    // Каталог нативного проекта, не занятый DGUS Tool.
    public static string Resolve(string dwinSetDir, out bool fallback)
    {
        fallback = false;
        string parent = Directory.GetParent(Path.GetFullPath(dwinSetDir))!.FullName;
        string preferred = Path.Combine(parent, "DGUS_Project");
        if (!IsLocked(preferred)) return preferred;
        fallback = true;
        string alt = Path.Combine(parent, "DGUS_Project_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Console.WriteLine($"[WARN] DGUS_Project занят (открыт DGUS Tool?). Пишу в {alt}");
        return alt;
    }

    private static bool IsLocked(string projectDir)
    {
        if (!Directory.Exists(projectDir)) return false;
        var probes = Directory.EnumerateFiles(projectDir, "*.jpg", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(projectDir, "*.tft", SearchOption.AllDirectories));
        foreach (var f in probes)
        {
            try { using var fs = new FileStream(f, FileMode.Open, FileAccess.Write, FileShare.None); }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
        }
        return false;
    }
}