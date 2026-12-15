using System.Buffers.Binary;
using System.Text;

namespace Aion2Sniffer.Protocol;

// Little-endian cursor over a frame payload; every read fails instead of throwing on short data
public ref struct PacketReader(ReadOnlySpan<byte> data)
{
    private readonly ReadOnlySpan<byte> _data = data;

    public int Position { get; private set; }

    public readonly int Remaining => _data.Length - Position;

    public bool TryReadByte(out byte value)
    {
        value = 0;

        if (Remaining < 1)
        {
            return false;
        }

        value = _data[Position++];

        return true;
    }

    public bool TryReadUInt16(out ushort value)
    {
        value = 0;

        if (Remaining < 2)
        {
            return false;
        }

        value = BinaryPrimitives.ReadUInt16LittleEndian(_data[Position..]);
        Position += 2;

        return true;
    }

    public bool TryReadUInt32(out uint value)
    {
        value = 0;

        if (Remaining < 4)
        {
            return false;
        }

        value = BinaryPrimitives.ReadUInt32LittleEndian(_data[Position..]);
        Position += 4;

        return true;
    }

    public bool TryReadUInt64(out ulong value)
    {
        value = 0;

        if (Remaining < 8)
        {
            return false;
        }

        value = BinaryPrimitives.ReadUInt64LittleEndian(_data[Position..]);
        Position += 8;

        return true;
    }

    public bool TryReadVarint(out ulong value)
    {
        if (Varint.TryRead(_data[Position..], 10, out value, out var length) != ReadStatus.Ok)
        {
            return false;
        }

        Position += length;

        return true;
    }

    public bool TrySkip(int count)
    {
        if (Remaining < count)
        {
            return false;
        }

        Position += count;

        return true;
    }

    // u8 length + UTF-8 bytes
    public bool TryReadString8(out string value)
    {
        value = string.Empty;

        if (!TryReadByte(out var length) || Remaining < length)
        {
            return false;
        }

        value = Encoding.UTF8.GetString(_data.Slice(Position, length));
        Position += length;

        return true;
    }
}
