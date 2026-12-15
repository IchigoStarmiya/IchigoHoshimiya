using System.Threading.Channels;
using SharpPcap;
using SharpPcap.LibPcap;

namespace Aion2Sniffer.Capture;

public sealed class PcapFileCaptureSource(string path) : ICaptureSource
{
    public bool IsReplay => true;

    public async Task RunAsync(ChannelWriter<CapturedPacket> writer, CancellationToken cancellationToken)
    {
        try
        {
            using var device = new CaptureFileReaderDevice(path);
            device.Open();

            while (!cancellationToken.IsCancellationRequested
                   && device.GetNextPacket(out var capture) == GetPacketStatus.PacketRead)
            {
                var raw = capture.GetPacket();

                await writer.WriteAsync(
                    new CapturedPacket(raw.LinkLayerType, raw.Data, raw.Timeval.Date),
                    cancellationToken);
            }
        }
        finally
        {
            writer.TryComplete();
        }
    }
}
