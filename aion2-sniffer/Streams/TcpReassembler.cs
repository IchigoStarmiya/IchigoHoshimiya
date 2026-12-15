namespace Aion2Sniffer.Streams;

// Orders one direction of a TCP connection by sequence number: duplicates and overlaps are trimmed,
// early segments wait, and a gap that never fills (a packet the capture missed) is skipped
public sealed class TcpReassembler(TcpReassembler.DataHandler onData, Action onGap)
{
    public delegate void DataHandler(ReadOnlySpan<byte> data);

    private const int MaxPendingSegments = 64;

    private readonly List<(uint Sequence, byte[] Data)> _pending = [];

    private bool _initialized;
    private uint _nextSequence;

    public void Add(uint sequence, bool syn, ReadOnlySpan<byte> payload)
    {
        if (syn)
        {
            _nextSequence = sequence + 1;
            _initialized = true;
            _pending.Clear();
            sequence++;
        }

        if (payload.IsEmpty)
        {
            return;
        }

        if (!_initialized)
        {
            _nextSequence = sequence;
            _initialized = true;
        }

        if (!TryDeliver(sequence, payload))
        {
            _pending.Add((sequence, payload.ToArray()));

            if (_pending.Count > MaxPendingSegments)
            {
                SkipGap();
            }
        }

        DrainPending();
    }

    private bool TryDeliver(uint sequence, ReadOnlySpan<byte> payload)
    {
        // Signed distance handles sequence wraparound
        var offset = (int)(sequence - _nextSequence);

        if (offset > 0)
        {
            return false;
        }

        var alreadySeen = -(long)offset;

        if (alreadySeen >= payload.Length)
        {
            return true;
        }

        var fresh = payload[(int)alreadySeen..];
        _nextSequence += (uint)fresh.Length;
        onData(fresh);

        return true;
    }

    private void DrainPending()
    {
        var progressed = true;

        while (progressed && _pending.Count > 0)
        {
            progressed = false;

            for (var i = 0; i < _pending.Count; i++)
            {
                var (sequence, data) = _pending[i];

                if (!TryDeliver(sequence, data))
                {
                    continue;
                }

                _pending.RemoveAt(i);
                progressed = true;

                break;
            }
        }
    }

    private void SkipGap()
    {
        var earliest = _pending.MinBy(p => (int)(p.Sequence - _nextSequence)).Sequence;

        _nextSequence = earliest;
        onGap();
    }
}
