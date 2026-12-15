using System.Net;

namespace Aion2Sniffer.Capture;

[Flags]
public enum TcpFlags : byte
{
    None = 0,
    Fin = 0x01,
    Syn = 0x02,
    Rst = 0x04
}

public readonly record struct FlowEndpoint(uint Address, ushort Port)
{
    public static FlowEndpoint From(IPAddress address, ushort port)
    {
        var bytes = address.GetAddressBytes();

        return new FlowEndpoint((uint)(bytes[0] << 24 | bytes[1] << 16 | bytes[2] << 8 | bytes[3]), port);
    }

    public override string ToString()
    {
        return $"{Address >> 24}.{(Address >> 16) & 0xFF}.{(Address >> 8) & 0xFF}.{Address & 0xFF}:{Port}";
    }
}

public readonly record struct FlowKey(FlowEndpoint Source, FlowEndpoint Destination);

public readonly record struct TcpSegment(
    FlowKey Flow,
    uint Sequence,
    TcpFlags Flags,
    ReadOnlyMemory<byte> Payload,
    DateTime TimestampUtc);
