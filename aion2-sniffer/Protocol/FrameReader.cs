namespace Aion2Sniffer.Protocol;

// Frame: <varint V> <2-byte opcode> <payload>. V counts opcode + payload plus a constant 4
// (the heartbeat 0E 00 36 + u64 has V = 14 and a 10-byte body)
public static class FrameReader
{
    private const int LengthBias = 4;
    private const int MaxLengthBytes = 4;
    private const int MaxBodyLength = 1 << 20;

    // On Ok, the frame is data[..frameLength] and its body (opcode first) starts at bodyOffset
    public static ReadStatus TryRead(ReadOnlySpan<byte> data, out int frameLength, out int bodyOffset)
    {
        frameLength = 0;
        bodyOffset = 0;

        var status = Varint.TryRead(data, MaxLengthBytes, out var declared, out var lengthBytes);

        if (status != ReadStatus.Ok)
        {
            return status;
        }

        var bodyLength = (long)declared - LengthBias;

        if (bodyLength is < 2 or > MaxBodyLength)
        {
            return ReadStatus.Invalid;
        }

        bodyOffset = lengthBytes;
        frameLength = lengthBytes + (int)bodyLength;

        return data.Length < frameLength ? ReadStatus.NeedMore : ReadStatus.Ok;
    }
}
