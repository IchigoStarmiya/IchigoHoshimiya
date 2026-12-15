namespace Aion2Sniffer.Protocol;

public enum ReadStatus
{
    Ok,
    NeedMore,
    Invalid
}

// Unsigned LEB128
public static class Varint
{
    public static ReadStatus TryRead(ReadOnlySpan<byte> data, int maxBytes, out ulong value, out int length)
    {
        value = 0;
        length = 0;

        for (var i = 0; i < maxBytes; i++)
        {
            if (i >= data.Length)
            {
                return ReadStatus.NeedMore;
            }

            var b = data[i];
            value |= (ulong)(b & 0x7F) << (7 * i);

            if ((b & 0x80) == 0)
            {
                length = i + 1;

                return ReadStatus.Ok;
            }
        }

        return ReadStatus.Invalid;
    }
}
