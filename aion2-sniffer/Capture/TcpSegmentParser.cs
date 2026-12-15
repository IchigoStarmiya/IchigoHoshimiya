using System.Buffers.Binary;
using PacketDotNet;

namespace Aion2Sniffer.Capture;

// Hand-rolled IPv4/TCP parsing: cheap enough for every packet, and the payload is cut at the IP total length
// so Ethernet padding never leaks into the stream
public static class TcpSegmentParser
{
    private const ushort EtherTypeIPv4 = 0x0800;
    private const ushort EtherTypeVlan = 0x8100;
    private const byte ProtocolTcp = 6;

    public static bool TryParse(CapturedPacket packet, out TcpSegment segment)
    {
        segment = default;
        var data = packet.Data;

        if (!TryGetIPv4Offset(packet.LinkType, data, out var ip) || data.Length < ip + 20)
        {
            return false;
        }

        if (data[ip] >> 4 != 4 || data[ip + 9] != ProtocolTcp)
        {
            return false;
        }

        // Fragments are skipped; the game's segments stay well under the MTU
        if ((BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(ip + 6)) & 0x3FFF) != 0)
        {
            return false;
        }

        var ipHeaderLength = (data[ip] & 0x0F) * 4;
        var totalLength = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(ip + 2));
        var ipEnd = Math.Min(data.Length, ip + totalLength);
        var tcp = ip + ipHeaderLength;

        if (ipEnd < tcp + 20)
        {
            return false;
        }

        var tcpHeaderLength = (data[tcp + 12] >> 4) * 4;
        var payloadStart = tcp + tcpHeaderLength;

        if (payloadStart > ipEnd)
        {
            return false;
        }

        var source = new FlowEndpoint(
            BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(ip + 12)),
            BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(tcp)));

        var destination = new FlowEndpoint(
            BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(ip + 16)),
            BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(tcp + 2)));

        segment = new TcpSegment(
            new FlowKey(source, destination),
            BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(tcp + 4)),
            (TcpFlags)(data[tcp + 13] & 0x07),
            data.AsMemory(payloadStart, ipEnd - payloadStart),
            packet.TimestampUtc);

        return true;
    }

    private static bool TryGetIPv4Offset(LinkLayers linkType, byte[] data, out int offset)
    {
        offset = 0;

        switch (linkType)
        {
            case LinkLayers.Ethernet:
                if (data.Length < 14)
                {
                    return false;
                }

                var etherType = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(12));
                offset = 14;

                if (etherType == EtherTypeVlan && data.Length >= 18)
                {
                    etherType = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(16));
                    offset = 18;
                }

                return etherType == EtherTypeIPv4;

            // Npcap's loopback adapter: 4-byte address family header
            case LinkLayers.Null or LinkLayers.Loop:
                offset = 4;

                return data.Length > 4;

            case LinkLayers.LinuxSll:
                offset = 16;

                return data.Length > 16 && BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(14)) == EtherTypeIPv4;

            case LinkLayers.Raw or LinkLayers.RawLegacy or LinkLayers.IPv4:
                return data.Length > 0;

            default:
                return false;
        }
    }
}
