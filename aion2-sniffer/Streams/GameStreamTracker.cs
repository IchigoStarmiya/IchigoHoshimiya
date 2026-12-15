using Aion2Sniffer.Capture;
using Aion2Sniffer.Configuration;
using Aion2Sniffer.Protocol;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Aion2Sniffer.Streams;

// Finds the game's S2C streams by their heartbeat rather than by address, and feeds each one through its own
// reassembler and deframer. C2S is encrypted and never carries the heartbeat, so it is never picked up
public sealed class GameStreamTracker(
    IFrameProcessor processor,
    IServerAnnouncements announcements,
    IOptions<SnifferSettings> options,
    ILogger<GameStreamTracker> logger)
    : IGameStreamTracker
{
    private const int HeartbeatsToPromote = 5;

    private static readonly TimeSpan DetectionWindow = TimeSpan.FromSeconds(3);

    private readonly Dictionary<FlowKey, List<DateTime>> _candidates = [];
    private readonly TimeSpan _idleTimeout = TimeSpan.FromSeconds(options.Value.Capture.StreamIdleTimeoutSeconds);
    private readonly Dictionary<FlowKey, GameStream> _streams = [];

    public int ActiveStreamCount => _streams.Count;

    public void OnSegment(in TcpSegment segment)
    {
        if (_streams.TryGetValue(segment.Flow, out var stream))
        {
            Feed(stream, segment);

            return;
        }

        var announced = ((segment.Flags & TcpFlags.Syn) != 0 || !segment.Payload.IsEmpty)
                        && announcements.TryClaim(segment.Flow.Source);

        if (announced || HasEnoughHeartbeats(segment))
        {
            Promote(segment);
        }
    }

    public void Sweep(DateTime nowUtc)
    {
        foreach (var (flow, stream) in _streams.Where(s => nowUtc - s.Value.LastSeenUtc > _idleTimeout).ToList())
        {
            _streams.Remove(flow);
            logger.LogInformation("Game stream from {Server} went quiet", flow.Source);
        }

        foreach (var flow in _candidates.Where(c => c.Value.All(t => nowUtc - t > DetectionWindow))
                                        .Select(c => c.Key)
                                        .ToList())
        {
            _candidates.Remove(flow);
        }
    }

    private bool HasEnoughHeartbeats(in TcpSegment segment)
    {
        var heartbeats = Heartbeat.Count(segment.Payload.Span, segment.TimestampUtc);

        if (heartbeats == 0)
        {
            return false;
        }

        if (!_candidates.TryGetValue(segment.Flow, out var hits))
        {
            hits = [];
            _candidates[segment.Flow] = hits;
        }

        var cutoff = segment.TimestampUtc - DetectionWindow;
        hits.RemoveAll(t => t < cutoff);

        for (var i = 0; i < heartbeats; i++)
        {
            hits.Add(segment.TimestampUtc);
        }

        return hits.Count >= HeartbeatsToPromote;
    }

    private void Promote(in TcpSegment segment)
    {
        _candidates.Remove(segment.Flow);

        var deframer = new FrameDeframer(processor);
        var reassembler = new TcpReassembler(deframer.Push, deframer.Resync);
        var stream = new GameStream(reassembler, segment.TimestampUtc);

        _streams[segment.Flow] = stream;
        logger.LogInformation("Following game stream from {Server}", segment.Flow.Source);

        Feed(stream, segment);
    }

    private void Feed(GameStream stream, in TcpSegment segment)
    {
        stream.LastSeenUtc = segment.TimestampUtc;
        stream.Reassembler.Add(segment.Sequence, (segment.Flags & TcpFlags.Syn) != 0, segment.Payload.Span);

        if ((segment.Flags & (TcpFlags.Fin | TcpFlags.Rst)) != 0)
        {
            _streams.Remove(segment.Flow);
            logger.LogInformation("Game stream from {Server} closed", segment.Flow.Source);
        }
    }

    private sealed class GameStream(TcpReassembler reassembler, DateTime lastSeenUtc)
    {
        public TcpReassembler Reassembler { get; } = reassembler;

        public DateTime LastSeenUtc { get; set; } = lastSeenUtc;
    }
}
