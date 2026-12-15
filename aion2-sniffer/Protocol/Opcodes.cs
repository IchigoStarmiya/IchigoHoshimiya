namespace Aion2Sniffer.Protocol;

// Opcodes are written in wire byte order: 0x0B61 is the bytes 0B 61
public static class Opcodes
{
    public const ushort Heartbeat = 0x0036;
    public const ushort CharacterList = 0x1536;
    public const ushort ServerSwitch = 0x1636;
    public const ushort Identity = 0x3336;
    public const ushort TicketSnapshot = 0x0B61;
    public const ushort TicketUpdate = 0x0C61;
    public const ushort Bundle = 0xFFFF;

    public static ushort Read(ReadOnlySpan<byte> frameBody)
    {
        return (ushort)(frameBody[0] << 8 | frameBody[1]);
    }
}
