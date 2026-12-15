using System.Buffers.Binary;

namespace Aion2Sniffer.Streams;

// The server heartbeat: 0E 00 36 + u64 server time in epoch ms, about 19 per second.
// Requiring a believable timestamp keeps random 0E 00 36 bytes in other traffic from matching
public static class Heartbeat
{
    public static ReadOnlySpan<byte> Prefix => [0x0E, 0x00, 0x36];

    private const int FrameLength = 11;

    private static readonly TimeSpan ClockTolerance = TimeSpan.FromDays(1);

    public static int Count(ReadOnlySpan<byte> data, DateTime nowUtc)
    {
        var count = 0;
        var position = 0;

        while (true)
        {
            var index = data[position..].IndexOf(Prefix);

            if (index < 0)
            {
                return count;
            }

            position += index;

            if (IsAt(data[position..], nowUtc))
            {
                count++;
            }

            position++;
        }
    }

    public static bool IsAt(ReadOnlySpan<byte> data, DateTime nowUtc)
    {
        if (data.Length < FrameLength || !data.StartsWith(Prefix))
        {
            return false;
        }

        var serverMs = BinaryPrimitives.ReadUInt64LittleEndian(data[3..]);
        var nowMs = (ulong)new DateTimeOffset(nowUtc).ToUnixTimeMilliseconds();
        var tolerance = (ulong)ClockTolerance.TotalMilliseconds;

        return serverMs > nowMs - tolerance && serverMs < nowMs + tolerance;
    }
}
