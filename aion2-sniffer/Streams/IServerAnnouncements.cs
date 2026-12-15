using Aion2Sniffer.Capture;

namespace Aion2Sniffer.Streams;

// Endpoints announced by 16 36, so the next game stream is followed before its heartbeats are counted
public interface IServerAnnouncements
{
    void Announce(FlowEndpoint endpoint);

    bool TryClaim(FlowEndpoint endpoint);
}
