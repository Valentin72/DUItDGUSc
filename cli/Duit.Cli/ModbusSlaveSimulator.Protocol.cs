using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

public sealed partial class ModbusSlaveSimulator
{
    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        Console.WriteLine($"[MODBUS-SIM] Клиент подключен: {client.Client.RemoteEndPoint}");
        using (client)
        await using (var stream = client.GetStream())
        {
            byte[] mbap = new byte[] { 0, 0, 0, 0, 0, 0, 0 };
            while (!ct.IsCancellationRequested && client.Connected)
            {
                int read = 0;
                while (read < 7)
                {
                    int n = await stream.ReadAsync(mbap.AsMemory(read, 7 - read), ct);
                    if (n == 0) return;
                    read += n;
                }

                int pduLen = BinaryPrimitives.ReadUInt16BigEndian(mbap.AsSpan(4, 2)) - 1;
                if (pduLen <= 0 || pduLen > 260) return;
                byte[] pdu = new byte[pduLen];
                read = 0;
                while (read < pduLen)
                {
                    int n = await stream.ReadAsync(pdu.AsMemory(read, pduLen - read), ct);
                    if (n == 0) return;
                    read += n;
                }

                byte[] respPdu = ProcessPdu(pdu);
                byte[] adu = new byte[7 + respPdu.Length];
                mbap.AsSpan(0, 2).CopyTo(adu.AsSpan(0, 2));
                BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(4, 2), (ushort)(1 + respPdu.Length));
                mbap.AsSpan(6, 1).CopyTo(adu.AsSpan(6, 1));
                respPdu.CopyTo(adu.AsSpan(7));

                await stream.WriteAsync(adu, ct);
            }
        }
        Console.WriteLine("[MODBUS-SIM] Клиент отключился.");
    }

    private byte[] ProcessPdu(byte[] pdu)
    {
        byte fn = pdu.First();
        ushort addr = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(1, 2));
        ushort arg = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(3, 2));

        if (fn is 0x01 or 0x02)
        {
            var src = fn == 0x01 ? _coils : _discrete;
            int byteCount = (arg + 7) / 8;
            byte[] resp = new byte[2 + byteCount];
            resp.AsSpan(0, 1).Fill(fn);
            resp.AsSpan(1, 1).Fill((byte)byteCount);
            for (int i = 0; i < arg; i++)
                if (src.GetValueOrDefault(addr + i))
                {
                    int idx = 2 + i / 8;
                    resp.AsSpan(idx, 1).Fill((byte)(resp.ElementAt(idx) | (1 << (i % 8))));
                }
            return resp;
        }

        if (fn is 0x03 or 0x04)
        {
            var src = fn == 0x03 ? _holding : _input;
            byte[] resp = new byte[2 + arg * 2];
            resp.AsSpan(0, 1).Fill(fn);
            resp.AsSpan(1, 1).Fill((byte)(arg * 2));
            for (int i = 0; i < arg; i++)
                BinaryPrimitives.WriteUInt16BigEndian(resp.AsSpan(2 + i * 2, 2), src.GetValueOrDefault(addr + i));
            return resp;
        }

        if (fn == 0x05)
        {
            bool state = arg == 0xFF00;
            _coils[addr] = state;
            Console.WriteLine($"[WRITE COIL] 0x{addr:X4} = {(state ? 1 : 0)}");
            return pdu;
        }

        if (fn == 0x06)
        {
            _holding[addr] = arg;
            Console.WriteLine($"[WRITE REG]  0x{addr:X4} = {arg}");
            return pdu;
        }

        if (fn == 0x10 && pdu.Length >= 6)
        {
            for (int i = 0; i < arg; i++)
                _holding[addr + i] = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(6 + i * 2, 2));
            Console.WriteLine($"[WRITE MULT] 0x{addr:X4}..0x{addr + arg - 1:X4} (float={GetFloat(_holding, addr):F2})");
            return pdu.AsSpan(0, 5).ToArray();
        }

        return new byte[] { (byte)(fn | 0x80), 0x01 };
    }
}
