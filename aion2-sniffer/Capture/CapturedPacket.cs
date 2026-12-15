using PacketDotNet;

namespace Aion2Sniffer.Capture;

public sealed record CapturedPacket(LinkLayers LinkType, byte[] Data, DateTime TimestampUtc);
