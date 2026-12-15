using Aion2Sniffer;
using Aion2Sniffer.Capture;
using Aion2Sniffer.Cli;
using Aion2Sniffer.Configuration;
using Aion2Sniffer.Protocol;
using Aion2Sniffer.Streams;
using Aion2Sniffer.Sync;
using Aion2Sniffer.Tracking;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

var cli = CliOptions.Parse(args, out var hostArgs);

if (cli.ShowHelp)
{
    Console.WriteLine(CliOptions.Usage);

    return;
}

if (cli.ListDevices)
{
    foreach (var device in LiveCaptureSource.DescribeDevices())
    {
        Console.WriteLine(device);
    }

    return;
}

// Content root is the exe folder so appsettings.json is found when started from Task Scheduler
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = hostArgs,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Logging.AddSimpleConsole(o =>
{
    o.SingleLine = true;
    o.TimestampFormat = "HH:mm:ss ";
});

builder.Services.Configure<SnifferSettings>(builder.Configuration.GetSection("Sniffer"));
builder.Services.AddSingleton(cli);

builder.Services.AddSingleton<IResourceSyncQueue, ResourceSyncQueue>();
builder.Services.AddSingleton<IResourceTracker, ResourceTracker>();
builder.Services.AddSingleton<IServerAnnouncements, ServerAnnouncements>();
builder.Services.AddSingleton<IFrameProcessor, FrameProcessor>();
builder.Services.AddSingleton<IGameStreamTracker, GameStreamTracker>();

if (cli.PcapFile is { } pcapFile)
{
    builder.Services.AddSingleton<ICaptureSource>(new PcapFileCaptureSource(pcapFile));
}
else
{
    builder.Services.AddSingleton<ICaptureSource, LiveCaptureSource>();
}

if (cli.DryRun)
{
    builder.Services.AddSingleton<IResourceSyncClient, DryRunSyncClient>();
}
else
{
    builder.Services.AddHttpClient<IResourceSyncClient, ResourceSyncClient>((sp, http) =>
    {
        var sync = sp.GetRequiredService<IOptions<SnifferSettings>>().Value.Sync;

        http.BaseAddress = new Uri(sync.BaseUrl.TrimEnd('/') + "/");
        http.Timeout = TimeSpan.FromSeconds(10);
        http.DefaultRequestHeaders.Add("X-Api-Key", sync.ApiKey);
    });
}

builder.Services.AddHostedService<SnifferService>();
builder.Services.AddHostedService<ResourceSyncWorker>();

await builder.Build().RunAsync();
