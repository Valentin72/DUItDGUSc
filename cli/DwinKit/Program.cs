using Duit.DwinKit;

if (args.Length == 0)
{
    Console.WriteLine("DwinKit gen <menu.json|yaml> [registers.yaml] [outDir] [w] [h] [--native]");
    Console.WriteLine("DwinKit selftest");
    Console.WriteLine("DwinKit verify <DWIN_SET_dir>");
    return 1;
}
string cmd = args[0].ToLowerInvariant();
if (cmd == "selftest") return SelfTest.Run();
if (cmd == "verify")
{
    if (args.Length < 2 || !Directory.Exists(args[1])) { Console.WriteLine("нет папки"); return 1; }
    return VerifyDir.Run(args[1]);
}
if (cmd == "gen")
{
    if (args.Length < 2 || !File.Exists(args[1])) { Console.WriteLine("нет меню"); return 1; }
    string regs = args.Length > 2 ? args[2] : "registers.yaml";
    string outDir = args.Length > 3 ? args[3] : "DWIN_SET_kit";
    int w = args.Length > 4 && int.TryParse(args[4], out var pw) ? pw : 480;
    int h = args.Length > 5 && int.TryParse(args[5], out var ph) ? ph : 480;
    bool native = args.Contains("--native");
    int tIdx = Array.FindIndex(args, a => a.Equals("--theme", StringComparison.OrdinalIgnoreCase));
    string? themeArg = (tIdx >= 0 && tIdx + 1 < args.Length) ? args.ElementAt(tIdx + 1) : null;
    DwinConv.Theme = DwinThemePalette.Resolve(themeArg);
    var conv = new DwinConv { Width = w, Height = h };
    conv.Load(args[1], regs);
    conv.Run(outDir, native);
    return VerifyDir.Run(outDir);
}
Console.WriteLine("неизвестная команда");
return 1;