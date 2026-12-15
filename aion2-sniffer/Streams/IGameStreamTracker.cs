using Aion2Sniffer.Capture;

namespace Aion2Sniffer.Streams;

public interface IGameStreamTracker
{
    int ActiveStreamCount { get; }

    void OnSegment(in TcpSegment segment);

    // Drops streams and candidates that have gone quiet
    void Sweep(DateTime nowUtc);
}
