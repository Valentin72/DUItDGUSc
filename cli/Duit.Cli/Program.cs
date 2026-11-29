using System;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using Duit;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

if (args.Length < 1)
{
    Console.WriteLine("Использование: uiseeker-cli <build|decompile|lint|gen-regs|modbus-sim> <input> [output]");
    return 1;
}

string cmd = args.First().ToLowerInvariant();

if (cmd == "modbus-sim")
{
    string regFile = args.Length > 1 ? args.Skip(1).First() : "registers.yaml";
    int port = args.Length > 2 && int.TryParse(args.Skip(2).First(), out var p) ? p : 1502;
    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
    var sim = new ModbusSlaveSimulator(regFile);
    await sim.RunAsync(port, cts.Token);
    return 0;
}
if (cmd == "dwin-project")
{
    if (args.Length < 2)
    {
        Console.WriteLine("Использование: uiseeker-cli dwin-project <DWIN_SET_dir> [registers.yaml] [output_dir]");
        return 1;
    }

    string dwinSetDir = args.Skip(1).First();
    if (!Directory.Exists(dwinSetDir))
    {
        Console.Error.WriteLine($"Папка DWIN_SET не найдена: {dwinSetDir}");
        return 1;
    }

    string? regsFile = args.Length > 2 ? args.Skip(2).First() : null;
    string? outProjectDir = args.Length > 3 ? args.Skip(3).First() : null;

    DwinProjectExportBridge.BuildFromDwinSet(dwinSetDir, regsFile, null, outProjectDir);
    return 0;
}
if (cmd == "decompile-dwin")
{
    if (args.Length < 2)
    {
        Console.WriteLine("Использование: uiseeker-cli decompile-dwin <DWIN_SET_dir> [registers.yaml] [output.json|.yaml]");
        return 1;
    }

    string dwinSetDir = args.Skip(1).First();
    string? regsFile = args.Length > 2 ? args.Skip(2).First() : null;
    string? outFile = args.Length > 3 ? args.Skip(3).First() : "decompiled_dwin.json";

    return DwinDecompiler.DecompileToFile(dwinSetDir, regsFile, outFile);
}

if (args.Length < 2)
{
    Console.WriteLine("Использование: uiseeker-cli <build|decompile|lint|gen-regs> <input> [output]");
    return 1;
}

string input = args.Skip(1).First();
if (!File.Exists(input)) { Console.Error.WriteLine($"Файл не найден: {input}"); return 1; }

var jsonOpts = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Converters = { new JsonStringEnumConverter() } };
var ySer = new SerializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).ConfigureDefaultValuesHandling(DefaultValuesHandling.OmitNull | DefaultValuesHandling.OmitEmptyCollections).Build();
var yDes = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).IgnoreUnmatchedProperties().Build();

if (cmd == "build")
{
    string outFile = args.Length > 2 ? args.Skip(2).First() : Path.ChangeExtension(input, ".json");
    var cfg = MenuCompiler.ToAppConfig(yDes.Deserialize<YamlMenuDoc>(File.ReadAllText(input)));
    var errs = MenuCompiler.Lint(cfg);
    errs.ForEach(Console.WriteLine);
    if (errs.Any(e => e.StartsWith("[ERR]"))) return 2;
    File.WriteAllText(outFile, JsonSerializer.Serialize(cfg, jsonOpts));
    Console.WriteLine($"[OK] {input} -> {outFile}");
}
else if (cmd == "decompile")
{
    string outFile = args.Length > 2 ? args.Skip(2).First() : Path.ChangeExtension(input, ".yaml");
    var cfg = JsonSerializer.Deserialize<AppUiConfiguration>(File.ReadAllText(input), jsonOpts)!;
    File.WriteAllText(outFile, ySer.Serialize(MenuCompiler.ToYamlDoc(cfg)));
    Console.WriteLine($"[OK] {input} -> {outFile}");
}
else if (cmd == "lint")
{
    var cfg = input.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
        ? JsonSerializer.Deserialize<AppUiConfiguration>(File.ReadAllText(input), jsonOpts)!
        : MenuCompiler.ToAppConfig(yDes.Deserialize<YamlMenuDoc>(File.ReadAllText(input)));
    var errs = MenuCompiler.Lint(cfg);
    errs.ForEach(Console.WriteLine);
    return errs.Any(e => e.StartsWith("[ERR]")) ? 2 : 0;
}
else if (cmd == "gen-regs")
{
    string outFile = args.Length > 2 ? args.Skip(2).First() : "uiseeker_regs.h";
    return RegisterGen.GenerateHeader(input, outFile);
}
/*else if (cmd == "export-dwin")
{
    string? regsFile = args.Length > 2 ? args[2] : null;
    string outDir = args.Length > 3 ? args[3] : "DWIN_SET";
    int w = args.Length > 4 && int.TryParse(args[4], out var pw) ? pw : 480;
    int h = args.Length > 5 && int.TryParse(args[5], out var ph) ? ph : 480;
    return DwinExporter.Export(input, regsFile, outDir, w, h);
}*/
else if (cmd == "export-dwin")
{
    string? regsFile = args.Length > 2 ? args.Skip(2).First() : null;
    string outDir = args.Length > 3 ? args.Skip(3).First() : "DWIN_SET";
    int w = args.Length > 4 && int.TryParse(args.Skip(4).First(), out var pw) ? pw : 480;
    int h = args.Length > 5 && int.TryParse(args.Skip(5).First(), out var ph) ? ph : 480;

    int rc = DwinExporter.Export(input, regsFile, outDir, w, h);
    if (rc == 0)
    {
        var cfg = input.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            ? JsonSerializer.Deserialize<AppUiConfiguration>(File.ReadAllText(input), jsonOpts)
            : MenuCompiler.ToAppConfig(yDes.Deserialize<YamlMenuDoc>(File.ReadAllText(input)));

        DwinProjectExportBridge.BuildFromDwinSet(outDir, regsFile, cfg);
    }
    return rc;
}


return 0;
