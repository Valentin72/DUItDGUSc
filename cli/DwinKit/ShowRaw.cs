namespace Duit.DwinKit;

/// <summary>Универсальная 32-байтная show-запись: код + длина + сырой payload.
/// Для opcode, чей layout ещё не снят с эталона DGUS Tool (0x5A01/05/06/11/12/14...).</summary>
public sealed class ShowRaw : IDgusRec
{
    public byte Code;
    public ushort LenWords;
    public byte[] Payload = new byte[26]; // байты 6..31
    public int Size => 32;

    public byte[] ToBytes()
    {
        var b = Be.New32();
        Rec.ShowHead(b, Code, LenWords);
        for (int i = 0; i < 26; i++) Be.Set(b, 6 + i, Be.At(Payload, i));
        return b;
    }

    public static ShowRaw Parse(byte[] b)
    {
        var r = new ShowRaw { Code = Be.At(b, 1), LenWords = Be.U16(b, 4) };
        for (int i = 0; i < 26; i++) Be.Set(r.Payload, i, Be.At(b, 6 + i));
        return r;
    }
}