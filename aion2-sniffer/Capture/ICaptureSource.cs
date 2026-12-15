using System.Threading.Channels;

namespace Aion2Sniffer.Capture;

public interface ICaptureSource
{
    // True when packets come from a file, so timestamps rather than the wall clock drive time
    bool IsReplay { get; }

    // Writes packets until cancelled (live) or the source runs out (replay), then completes the writer
    Task RunAsync(ChannelWriter<CapturedPacket> writer, CancellationToken cancellationToken);
}
