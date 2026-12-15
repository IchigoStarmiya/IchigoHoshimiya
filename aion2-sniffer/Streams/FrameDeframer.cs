using Aion2Sniffer.Protocol;

namespace Aion2Sniffer.Streams;

// Cuts one reassembled S2C byte stream into frames. Capture can start mid-frame, so it first locks on to a
// heartbeat, and it locks on again whenever the stream stops parsing (a skipped gap or an unknown record)
public sealed class FrameDeframer(IFrameProcessor processor)
{
    private const int TlsRecordHeaderLength = 5;
    private const int MaxBufferedBytes = 4 * 1024 * 1024;

    private byte[] _buffer = new byte[64 * 1024];
    private int _count;
    private bool _synced;

    public void Push(ReadOnlySpan<byte> data)
    {
        if (_count + data.Length > MaxBufferedBytes)
        {
            Resync();
        }

        EnsureCapacity(_count + data.Length);
        data.CopyTo(_buffer.AsSpan(_count));
        _count += data.Length;

        var consumed = Drain(_buffer.AsSpan(0, _count));

        _buffer.AsSpan(consumed, _count - consumed).CopyTo(_buffer);
        _count -= consumed;
    }

    public void Resync()
    {
        _count = 0;
        _synced = false;
    }

    private int Drain(ReadOnlySpan<byte> data)
    {
        var position = 0;

        while (position < data.Length)
        {
            if (!_synced)
            {
                var anchor = data[position..].IndexOf(Heartbeat.Prefix);

                if (anchor < 0)
                {
                    // Keep a possible partial prefix for the next push
                    return Math.Max(position, data.Length - (Heartbeat.Prefix.Length - 1));
                }

                position += anchor;
                _synced = true;
            }

            var rest = data[position..];

            // Zero padding between frames
            if (rest[0] == 0x00)
            {
                position++;

                continue;
            }

            // Stray TLS application-data record: 17 03 03 <u16 BE length> <data>
            if (rest.Length >= 3 && rest[0] == 0x17 && rest[1] == 0x03 && rest[2] == 0x03)
            {
                if (rest.Length < TlsRecordHeaderLength)
                {
                    return position;
                }

                var recordLength = TlsRecordHeaderLength + (rest[3] << 8 | rest[4]);

                if (rest.Length < recordLength)
                {
                    return position;
                }

                position += recordLength;

                continue;
            }

            switch (FrameReader.TryRead(rest, out var frameLength, out var bodyOffset))
            {
                case ReadStatus.NeedMore:
                    return position;

                case ReadStatus.Invalid:
                    _synced = false;
                    position++;

                    continue;

                default:
                    processor.Process(rest.Slice(bodyOffset, frameLength - bodyOffset));
                    position += frameLength;

                    break;
            }
        }

        return position;
    }

    private void EnsureCapacity(int required)
    {
        if (required <= _buffer.Length)
        {
            return;
        }

        Array.Resize(ref _buffer, Math.Max(required, _buffer.Length * 2));
    }
}
