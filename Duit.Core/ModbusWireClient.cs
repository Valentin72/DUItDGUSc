using System;
using System.IO;
using System.IO.Ports;
using System.Net.Sockets;

namespace Duit
{
    public enum ModbusLinkMode { Rtu, Tcp }

    public sealed class ModbusWireClient : IDisposable
    {
        private SerialPort? _serial;
        private TcpClient? _tcp;
        private NetworkStream? _netStream;
        private ushort _txId = 1;
        private readonly object _ioLock = new();

        public ModbusLinkMode Mode { get; private set; }
        public bool IsOpen => Mode == ModbusLinkMode.Rtu ? (_serial?.IsOpen == true) : (_tcp?.Connected == true);

        public void OpenRtu(string portName, int baudRate = 115200, Parity parity = Parity.Even)
        {
            Close();
            Mode = ModbusLinkMode.Rtu;
            _serial = new SerialPort(portName, baudRate, parity, 8, StopBits.One)
            {
                ReadTimeout = 300,
                WriteTimeout = 300
            };
            _serial.Open();
        }

        public void OpenTcp(string host, int port = 502)
        {
            Close();
            Mode = ModbusLinkMode.Tcp;
            _tcp = new TcpClient { ReceiveTimeout = 400, SendTimeout = 400 };
            var ar = _tcp.BeginConnect(host, port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(TimeSpan.FromMilliseconds(800)))
            {
                _tcp.Close();
                throw new TimeoutException($"Таймаут подключения TCP {host}:{port}");
            }
            _tcp.EndConnect(ar);
            _netStream = _tcp.GetStream();
        }

        public byte[] ExecutePdu(byte slaveId, byte[] pdu)
        {
            lock (_ioLock)
            {
                if (!IsOpen) throw new InvalidOperationException("Modbus порт закрыт");

                if (Mode == ModbusLinkMode.Tcp)
                {
                    ushort id = _txId++;
                    int len = 1 + pdu.Length;
                    byte[] adu = new byte[7 + pdu.Length];
                    adu[0] = (byte)(id >> 8); adu[1] = (byte)(id & 0xFF);
                    adu[2] = 0; adu[3] = 0;
                    adu[4] = (byte)(len >> 8); adu[5] = (byte)(len & 0xFF);
                    adu[6] = slaveId;
                    Array.Copy(pdu, 0, adu, 7, pdu.Length);

                    _netStream!.Write(adu, 0, adu.Length);
                    byte[] mbap = ReadExactTcp(7);
                    int respLen = (mbap[4] << 8) | mbap[5];
                    byte[] body = ReadExactTcp(respLen - 1);
                    if ((body[0] & 0x80) != 0) throw new IOException($"Modbus Exception 0x{body[1]:X2}");
                    return body;
                }
                else
                {
                    byte[] adu = new byte[1 + pdu.Length + 2];
                    adu[0] = slaveId;
                    Array.Copy(pdu, 0, adu, 1, pdu.Length);
                    ushort crc = CalcCrc16(adu, 1 + pdu.Length);
                    adu[^2] = (byte)(crc & 0xFF);
                    adu[^1] = (byte)(crc >> 8);

                    _serial!.DiscardInBuffer();
                    _serial.Write(adu, 0, adu.Length);

                    byte addr = ReadByteRtu();
                    byte fn = ReadByteRtu();
                    if ((fn & 0x80) != 0)
                    {
                        byte exCode = ReadByteRtu();
                        ReadByteRtu(); ReadByteRtu();
                        throw new IOException($"Modbus RTU Exception 0x{exCode:X2}");
                    }

                    byte[] rest = fn is 0x01 or 0x02 or 0x03 or 0x04
                        ? ReadVariableRtu()
                        : ReadExactRtu(4); // ответ на 0x05, 0x06, 0x10 всегда 4 байта данных

                    byte[] crcBytes = ReadExactRtu(2);
                    byte[] full = new byte[2 + rest.Length];
                    full[0] = addr; full[1] = fn;
                    Array.Copy(rest, 0, full, 2, rest.Length);
                    ushort calc = CalcCrc16(full, full.Length);
                    ushort actual = (ushort)(crcBytes[0] | (crcBytes[1] << 8));
                    if (calc != actual) throw new IOException("Ошибка CRC16 Modbus RTU");

                    byte[] respPdu = new byte[1 + rest.Length];
                    respPdu[0] = fn;
                    Array.Copy(rest, 0, respPdu, 1, rest.Length);
                    return respPdu;
                }
            }
        }

        private byte[] ReadExactTcp(int count)
        {
            byte[] buf = new byte[count];
            int off = 0;
            while (off < count)
            {
                int n = _netStream!.Read(buf, off, count - off);
                if (n <= 0) throw new IOException("Соединение TCP разорвано");
                off += n;
            }
            return buf;
        }

        private byte ReadByteRtu()
        {
            int b = _serial!.ReadByte();
            if (b < 0) throw new TimeoutException("Таймаут чтения RTU");
            return (byte)b;
        }

        private byte[] ReadExactRtu(int count)
        {
            byte[] buf = new byte[count];
            for (int i = 0; i < count; i++) buf[i] = ReadByteRtu();
            return buf;
        }

        private byte[] ReadVariableRtu()
        {
            byte byteCount = ReadByteRtu();
            byte[] data = ReadExactRtu(byteCount);
            byte[] res = new byte[1 + byteCount];
            res[0] = byteCount;
            Array.Copy(data, 0, res, 1, byteCount);
            return res;
        }

        private static ushort CalcCrc16(byte[] buf, int len)
        {
            ushort crc = 0xFFFF;
            for (int i = 0; i < len; i++)
            {
                crc ^= buf[i];
                for (int j = 0; j < 8; j++)
                    crc = (ushort)((crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1);
            }
            return crc;
        }

        public void Close()
        {
            try { _netStream?.Dispose(); _tcp?.Close(); } catch { }
            try { _serial?.Close(); _serial?.Dispose(); } catch { }
            _netStream = null; _tcp = null; _serial = null;
        }

        public void Dispose() => Close();
    }
}
