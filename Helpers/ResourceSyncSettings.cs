namespace IchigoHoshimiya.Helpers;

public class ResourceSyncSettings
{
    // The endpoint stays off while this is empty
    public string ApiKey { get; set; } = string.Empty;

    public string Urls { get; set; } = "http://192.168.0.155:5080";

    // Discord user whose tracked characters the sniffer may update
    public ulong UserId { get; set; }
}
