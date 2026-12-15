using Aion2Sniffer.Capture;

namespace Aion2Sniffer.Streams;

public sealed class ServerAnnouncements : IServerAnnouncements
{
    private readonly HashSet<FlowEndpoint> _endpoints = [];

    public void Announce(FlowEndpoint endpoint)
    {
        _endpoints.Add(endpoint);
    }

    public bool TryClaim(FlowEndpoint endpoint)
    {
        return _endpoints.Remove(endpoint);
    }
}
