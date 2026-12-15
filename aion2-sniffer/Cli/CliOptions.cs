namespace Aion2Sniffer.Cli;

public sealed record CliOptions(bool DebugTickets, bool DryRun, bool ListDevices, bool ShowHelp, string? PcapFile)
{
    public const string Usage = """
                                Usage: Aion2Sniffer [options]

                                  --debug-tickets   Log every raw 0B 61 / 0C 61 ticket record
                                  --dry-run         Log the updates that would be synced instead of sending them
                                  --pcap <file>     Replay a capture file instead of sniffing live (implies --dry-run)
                                  --list-devices    List capture devices and exit
                                  --help            Show this help
                                """;

    public static CliOptions Parse(string[] args, out string[] remaining)
    {
        var debugTickets = false;
        var dryRun = false;
        var listDevices = false;
        var showHelp = false;
        string? pcapFile = null;
        var rest = new List<string>();

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--debug-tickets":
                    debugTickets = true;

                    break;
                case "--dry-run":
                    dryRun = true;

                    break;
                case "--list-devices":
                    listDevices = true;

                    break;
                case "--help" or "-h":
                    showHelp = true;

                    break;
                case "--pcap" when i + 1 < args.Length:
                    pcapFile = args[++i];

                    break;
                default:
                    rest.Add(args[i]);

                    break;
            }
        }

        remaining = rest.ToArray();

        return new CliOptions(debugTickets, dryRun || pcapFile is not null, listDevices, showHelp, pcapFile);
    }
}
