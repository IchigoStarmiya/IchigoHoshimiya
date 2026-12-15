namespace Aion2Sniffer.Configuration;

public sealed class SnifferSettings
{
    public SyncSettings Sync { get; set; } = new();

    public CaptureSettings Capture { get; set; } = new();

    public TicketIdSettings TicketIds { get; set; } = new();

    // In-game name -> name used in the bot's energy tracker; unmapped names are sent as-is
    public Dictionary<string, string> CharacterNames { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class SyncSettings
{
    public string BaseUrl { get; set; } = "http://192.168.0.155:5080/";

    public string ApiKey { get; set; } = string.Empty;
}

public sealed class CaptureSettings
{
    // Capture on loopback too, for VPNs and ping reducers that proxy the game locally
    public bool IncludeLoopback { get; set; } = true;

    // Substrings of device names/descriptions to capture on; empty means every adapter with an IPv4 address
    public List<string> DeviceFilters { get; set; } = [];

    public string BpfFilter { get; set; } = "tcp";

    public int StreamIdleTimeoutSeconds { get; set; } = 20;
}

public sealed class TicketIdSettings
{
    public uint OdyleEnergy { get; set; } = 60000001;

    public uint NightmareTickets { get; set; } = 4;

    public uint AscensionTrial { get; set; } = 80000001;
}
