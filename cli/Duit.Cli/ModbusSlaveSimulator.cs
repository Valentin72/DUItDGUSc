using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Duit;

public sealed partial class ModbusSlaveSimulator
{
    private readonly List<ModbusTagEntry> _entries;
    private readonly ConcurrentDictionary<int, ushort> _holding = new();
    private readonly ConcurrentDictionary<int, ushort> _input = new();
    private readonly ConcurrentDictionary<int, bool> _coils = new();
    private readonly ConcurrentDictionary<int, bool> _discrete = new();
    private double _phase;

    private volatile float _loadOhm = 5.5f;
    private volatile float _tripThresholdA = 1.5f;
    private volatile float _simTripTimeMs = 18.4f;
    private volatile bool _forcedTrip;
    private int _rampStage;
    private double _rampAccumMs;
    private bool _tripLatched;

    public ModbusSlaveSimulator(string yamlPath)
    {
        _entries = ModbusRegisterLoader.Load(yamlPath);
        SetFloat(_holding, GetAddr("PsuVoltageSet", 0x2000), 24.0f);
        SetFloat(_holding, GetAddr("PsuCurrentLimit", 0x2002), 5.0f);
        SetFloat(_holding, GetAddr("RampEnd", 0x2004), 40.0f);
        SetFloat(_holding, GetAddr("RampStep", 0x2006), 0.5f);
        SetFloat(_input, GetAddr("Frequency", 0x1006), 50.0f);
    }

    private int GetAddr(string tag, int fallback) =>
        _entries.FirstOrDefault(e => e.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase))?.Addr ?? fallback;

    private static void SetFloat(ConcurrentDictionary<int, ushort> map, int addr, float val)
    {
        Span<byte> b = new byte[] { 0, 0, 0, 0 };
        BinaryPrimitives.WriteSingleBigEndian(b, val);
        map[addr] = BinaryPrimitives.ReadUInt16BigEndian(b.Slice(0, 2));
        map[addr + 1] = BinaryPrimitives.ReadUInt16BigEndian(b.Slice(2, 2));
    }

    private static float GetFloat(ConcurrentDictionary<int, ushort> map, int addr)
    {
        Span<byte> b = new byte[] { 0, 0, 0, 0 };
        BinaryPrimitives.WriteUInt16BigEndian(b.Slice(0, 2), map.GetValueOrDefault(addr));
        BinaryPrimitives.WriteUInt16BigEndian(b.Slice(2, 2), map.GetValueOrDefault(addr + 1));
        return BinaryPrimitives.ReadSingleBigEndian(b);
    }

    public async Task RunAsync(int port, CancellationToken ct)
    {
        _ = Task.Run(() => PhysicsLoop(ct), ct);
        _ = Task.Run(() => InteractiveConsoleLoop(ct), ct);

        var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        Console.WriteLine($"[MODBUS-SIM] Виртуальный контроллер RTOS запущен на 127.0.0.1:{port} (тегов: {_entries.Count})");
        Console.WriteLine("Команды: status | load <Ом> | thresh <А> | ramp | trip [мс] | release");

        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(ct); }
            catch (OperationCanceledException) { break; }
            _ = Task.Run(() => HandleClientAsync(client, ct), ct);
        }
    }

    private async Task InteractiveConsoleLoop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            string? line = await Task.Run(Console.ReadLine, ct);
            if (string.IsNullOrWhiteSpace(line)) continue;

            var parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string cmd = parts.First().ToLowerInvariant();
            string arg1 = parts.Skip(1).FirstOrDefault() ?? "";

            switch (cmd)
            {
                case "status": case "s":
                    Console.WriteLine($"[STATUS] Выход={(_coils.GetValueOrDefault(GetAddr("PsuEnabled", 0x0001)) ? "ВКЛ" : "ВЫКЛ")} | Рампа={_rampStage} | U={GetFloat(_input, GetAddr("Voltage", 0x1000)):F2}В | I={GetFloat(_input, GetAddr("Current", 0x1002)):F3}А | Iсраб={GetFloat(_input, GetAddr("TripValue", 0x100A)):F3}А | Iвозвр={GetFloat(_input, GetAddr("ResetValue", 0x100C)):F3}А");
                    break;
                case "load":
                    if (float.TryParse(arg1, NumberStyles.Any, CultureInfo.InvariantCulture, out var r) && r > 0.01f) { _loadOhm = r; Console.WriteLine($"[OK] Rнагр = {_loadOhm:F2} Ом"); }
                    break;
                case "thresh":
                    if (float.TryParse(arg1, NumberStyles.Any, CultureInfo.InvariantCulture, out var th) && th >= 0) { _tripThresholdA = th; Console.WriteLine($"[OK] Порог Iсраб = {_tripThresholdA:F2} А"); }
                    break;
                case "ramp":
                    int addrRamp = GetAddr("RampEnable", 0x0005);
                    bool nextR = !_coils.GetValueOrDefault(addrRamp);
                    _coils[addrRamp] = nextR;
                    Console.WriteLine($"[OK] Авторампа {(nextR ? "ЗАПУЩЕНА" : "ОСТАНОВЛЕНА")}");
                    break;
                case "trip":
                    if (float.TryParse(arg1, NumberStyles.Any, CultureInfo.InvariantCulture, out var ms) && ms > 0) _simTripTimeMs = ms;
                    _forcedTrip = true; Console.WriteLine("[OK] DI1 ЗАМКНУТ");
                    break;
                case "release":
                    _forcedTrip = false; Console.WriteLine("[OK] DI1 РАЗМКНУТ");
                    break;
            }
        }
    }
}
