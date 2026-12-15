using System.Net.Sockets;
using System.Threading.Channels;
using Aion2Sniffer.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SharpPcap;
using SharpPcap.LibPcap;

namespace Aion2Sniffer.Capture;

public sealed class LiveCaptureSource(IOptions<SnifferSettings> options, ILogger<LiveCaptureSource> logger)
    : ICaptureSource
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    private readonly CaptureSettings _settings = options.Value.Capture;

    private long _dropped;

    public bool IsReplay => false;

    public async Task RunAsync(ChannelWriter<CapturedPacket> writer, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await CaptureUntilFailureAsync(writer, cancellationToken);
                await Task.Delay(RetryDelay, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutting down
        }
        finally
        {
            writer.TryComplete();
        }
    }

    public static IEnumerable<string> DescribeDevices()
    {
        return LibPcapLiveDeviceList.New()
                                    .Select(d => $"{d.Name}\n    {d.Description}" +
                                                 $"{(d.Loopback ? " [loopback]" : string.Empty)}" +
                                                 $"{(HasIPv4(d) ? " [ipv4]" : string.Empty)}");
    }

    // Runs until a device stops on its own (adapter removed, driver restart) or cancellation
    private async Task CaptureUntilFailureAsync(ChannelWriter<CapturedPacket> writer, CancellationToken token)
    {
        var devices = SelectDevices();

        if (devices.Count == 0)
        {
            logger.LogWarning("No capture devices matched; retrying in {Delay}", RetryDelay);

            return;
        }

        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var opened = new List<LibPcapLiveDevice>();

        try
        {
            foreach (var device in devices)
            {
                if (TryStart(device, writer, stopped))
                {
                    opened.Add(device);
                }
            }

            if (opened.Count == 0)
            {
                logger.LogWarning("Could not open any capture device; retrying in {Delay}", RetryDelay);

                return;
            }

            await using var registration = token.Register(() => stopped.TrySetResult());

            using var dropTimer = new Timer(_ => ReportDrops(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));

            await stopped.Task;
        }
        finally
        {
            foreach (var device in opened)
            {
                Stop(device);
            }
        }
    }

    private List<LibPcapLiveDevice> SelectDevices()
    {
        return LibPcapLiveDeviceList.New()
                                    .Where(IsWanted)
                                    .ToList();
    }

    private bool IsWanted(LibPcapLiveDevice device)
    {
        if (_settings.DeviceFilters.Count > 0)
        {
            return _settings.DeviceFilters.Any(f =>
                device.Name.Contains(f, StringComparison.OrdinalIgnoreCase)
                || (device.Description?.Contains(f, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return device.Loopback ? _settings.IncludeLoopback : HasIPv4(device);
    }

    private static bool HasIPv4(LibPcapLiveDevice device)
    {
        return device.Addresses.Any(a => a.Addr?.ipAddress?.AddressFamily == AddressFamily.InterNetwork);
    }

    private bool TryStart(LibPcapLiveDevice device, ChannelWriter<CapturedPacket> writer, TaskCompletionSource stopped)
    {
        try
        {
            device.Open(new DeviceConfiguration
            {
                ReadTimeout = 500,
                BufferSize = 16 * 1024 * 1024
            });

            device.Filter = _settings.BpfFilter;

            device.OnPacketArrival += (_, e) =>
            {
                var raw = e.GetPacket();

                if (!writer.TryWrite(new CapturedPacket(raw.LinkLayerType, raw.Data, raw.Timeval.Date)))
                {
                    Interlocked.Increment(ref _dropped);
                }
            };

            device.OnCaptureStopped += (_, status) =>
            {
                logger.LogWarning("Capture on {Device} stopped ({Status})", device.Description, status);
                stopped.TrySetResult();
            };

            device.StartCapture();
            logger.LogInformation("Capturing on {Device}", device.Description ?? device.Name);

            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not capture on {Device}", device.Description ?? device.Name);
            Stop(device);

            return false;
        }
    }

    private void Stop(LibPcapLiveDevice device)
    {
        try
        {
            if (device.Started)
            {
                device.StopCapture();
            }

            device.Close();
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Error closing {Device}", device.Name);
        }
    }

    private void ReportDrops()
    {
        var dropped = Interlocked.Exchange(ref _dropped, 0);

        if (dropped > 0)
        {
            logger.LogWarning("Dropped {Count} packets in the last minute: the pipeline fell behind", dropped);
        }
    }
}
