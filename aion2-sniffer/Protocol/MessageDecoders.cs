using System.Net;
using System.Net.Sockets;
using System.Text;
using Aion2Sniffer.Capture;

namespace Aion2Sniffer.Protocol;

public static class MessageDecoders
{
    private const int MaxTicketRecords = 4096;
    private const int IdentityUnknownBytes = 5;
    private const int IdentityClassAndFlagBytes = 5;
    private const uint MaxItemLevel = 100_000;

    // 0B 61: <varint n> <n records>
    public static bool TryDecodeTicketSnapshot(ReadOnlySpan<byte> payload, out List<TicketRecord> records)
    {
        records = [];
        var reader = new PacketReader(payload);

        if (!reader.TryReadVarint(out var count) || count > MaxTicketRecords)
        {
            return false;
        }

        for (ulong i = 0; i < count; i++)
        {
            if (!TryReadTicketRecord(ref reader, out var record))
            {
                return false;
            }

            records.Add(record);
        }

        return true;
    }

    // 0C 61: <u8 flags> <record> <u8 reason>
    public static bool TryDecodeTicketUpdate(ReadOnlySpan<byte> payload, out TicketRecord? record)
    {
        record = null;
        var reader = new PacketReader(payload);

        if (!reader.TrySkip(1) || !TryReadTicketRecord(ref reader, out var decoded))
        {
            return false;
        }

        record = decoded;

        return true;
    }

    // 33 36: <varint entity> <5 unknown bytes> <str8 name> <u16 server id> <u32 class> <u8 1> <u32 level>
    // <u32 item level> <u32 item level again>
    public static bool TryDecodeIdentity(ReadOnlySpan<byte> payload, out CharacterIdentity? identity)
    {
        identity = null;
        var reader = new PacketReader(payload);

        if (!reader.TryReadVarint(out _)
            || !reader.TrySkip(IdentityUnknownBytes)
            || !reader.TryReadString8(out var name)
            || !reader.TryReadUInt16(out var serverId))
        {
            return false;
        }

        if (name.Length is 0 or > 32 || name.Any(char.IsControl))
        {
            return false;
        }

        identity = new CharacterIdentity(name, serverId, TryReadItemLevel(ref reader));

        return true;
    }

    // Both copies must agree before the value is trusted, so a layout change can't push garbage to the bot
    private static int? TryReadItemLevel(ref PacketReader reader)
    {
        if (!reader.TrySkip(IdentityClassAndFlagBytes)
            || !reader.TryReadUInt32(out _)
            || !reader.TryReadUInt32(out var itemLevel)
            || !reader.TryReadUInt32(out var itemLevelAgain))
        {
            return null;
        }

        return itemLevel == itemLevelAgain && itemLevel is > 0 and <= MaxItemLevel ? (int)itemLevel : null;
    }

    // 16 36: carries the next server as <str8 ip> <u16 port>; its offset in the payload isn't mapped,
    // so scan for the first plausible pair
    public static bool TryDecodeServerSwitch(ReadOnlySpan<byte> payload, out FlowEndpoint endpoint)
    {
        endpoint = default;

        for (var i = 0; i < payload.Length; i++)
        {
            int length = payload[i];

            if (length is < 7 or > 15 || i + 1 + length + 2 > payload.Length)
            {
                continue;
            }

            var text = payload.Slice(i + 1, length);

            if (text.ContainsAnyExcept("0123456789."u8))
            {
                continue;
            }

            if (!IPAddress.TryParse(Encoding.ASCII.GetString(text), out var address)
                || address.AddressFamily != AddressFamily.InterNetwork)
            {
                continue;
            }

            var port = (ushort)(payload[i + 1 + length] | payload[i + 2 + length] << 8);

            if (port == 0)
            {
                continue;
            }

            endpoint = FlowEndpoint.From(address, port);

            return true;
        }

        return false;
    }

    private static bool TryReadTicketRecord(ref PacketReader reader, out TicketRecord record)
    {
        record = null!;

        // Unknown mask bits mean unknown field sizes, so the rest can't be parsed safely
        if (!reader.TryReadByte(out var mask) || (mask & 0xF0) != 0 || !reader.TryReadUInt32(out var id))
        {
            return false;
        }

        ulong? timeMs = null, periodMs = null, left = null, charged = null;

        if ((mask & 0x01) != 0)
        {
            if (!reader.TryReadUInt64(out var value))
            {
                return false;
            }

            timeMs = value;
        }

        if ((mask & 0x02) != 0)
        {
            if (!reader.TryReadUInt64(out var value))
            {
                return false;
            }

            periodMs = value;
        }

        if ((mask & 0x04) != 0)
        {
            if (!reader.TryReadVarint(out var value))
            {
                return false;
            }

            left = value;
        }

        if ((mask & 0x08) != 0)
        {
            if (!reader.TryReadVarint(out var value))
            {
                return false;
            }

            charged = value;
        }

        record = new TicketRecord(id, mask, timeMs, periodMs, left, charged);

        return true;
    }
}
