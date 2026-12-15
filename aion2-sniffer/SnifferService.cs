using System.Threading.Channels;
using Aion2Sniffer.Capture;
using Aion2Sniffer.Streams;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Aion2Sniffer;

// Single-threaded pipeline: capture devices push into a channel, and everything downstream
// (stream detection, reassembly, decoding, tracking) runs on this one reader
public sealed class SnifferService(
    ICaptureSource captureSource,
    IGameStreamTracker streams,
    IHostApplicationLifetime lifetime,
    ILogger<SnifferService> logger)
    : BackgroundService
{
    private const int ChannelCapacity = 100_000;

    private static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var channel = Channel.CreateBounded<CapturedPacket>(new BoundedChannelOptions(ChannelCapacity)
        {
            FullMode = BoundedChannelFullMode.DropWrite,
            SingleReader = true
        });

        var capture = Task.Run(() => captureSource.RunAsync(channel.Writer, stoppingToken), stoppingToken);

        try
        {
            await ProcessAsync(channel.Reader, stoppingToken);
            await capture;
        }
        catch (OperationCanceledException)
        {
            // Shutting down
        }

        if (captureSource.IsReplay)
        {
            logger.LogInformation("Replay finished");

            // Give the sync worker a moment to log what it would have sent
            await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None);
            lifetime.StopApplication();
        }
    }

    private async Task ProcessAsync(ChannelReader<CapturedPacket> reader, CancellationToken token)
    {
        var lastSweep = DateTime.MinValue;
        var clock = DateTime.UtcNow;
        var wasActive = false;

        while (true)
        {
            var waitForData = reader.WaitToReadAsync(token).AsTask();
            var completed = await Task.WhenAny(waitForData, Task.Delay(SweepInterval, token));

            if (completed == waitForData && !await waitForData)
            {
                return;
            }

            while (reader.TryRead(out var packet))
            {
                clock = captureSource.IsReplay ? packet.TimestampUtc : DateTime.UtcNow;

                if (TcpSegmentParser.TryParse(packet, out var segment))
                {
                    streams.OnSegment(segment);
                }
            }

            if (!captureSource.IsReplay)
            {
                clock = DateTime.UtcNow;
            }

            if (clock - lastSweep >= SweepInterval)
            {
                streams.Sweep(clock);
                lastSweep = clock;
            }

            var isActive = streams.ActiveStreamCount > 0;

            if (wasActive && !isActive)
            {
                logger.LogInformation("No game traffic; idling until AION 2 is running again");
            }

            wasActive = isActive;
        }
    }
}
