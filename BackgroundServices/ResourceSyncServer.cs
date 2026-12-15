using System.Security.Cryptography;
using System.Text;
using IchigoHoshimiya.DTO;
using IchigoHoshimiya.Helpers;
using IchigoHoshimiya.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IchigoHoshimiya.BackgroundServices;

// Hosts the sniffer's sync endpoint on its own Kestrel instance so the bot's host stays a plain generic host
public class ResourceSyncServer(
    IServiceScopeFactory scopeFactory,
    IOptions<ResourceSyncSettings> options,
    ILogger<ResourceSyncServer> logger)
    : BackgroundService
{
    private const string ApiKeyHeader = "X-Api-Key";

    private readonly ResourceSyncSettings _settings = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            logger.LogInformation("Resource sync endpoint disabled: no ResourceSync:ApiKey configured");

            return;
        }

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory
        });

        builder.WebHost.UseUrls(_settings.Urls);
        builder.Logging.ClearProviders();

        await using var app = builder.Build();

        app.MapPost("/api/resources/sync", HandleSyncAsync);

        try
        {
            await app.StartAsync(stoppingToken);
            logger.LogInformation("Resource sync endpoint listening on {Urls}", _settings.Urls);

            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Host is shutting down
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Resource sync endpoint failed to run on {Urls}", _settings.Urls);

            return;
        }

        await app.StopAsync(CancellationToken.None);
    }

    private async Task<IResult> HandleSyncAsync(HttpContext http, ResourceSyncRequest request)
    {
        if (!IsAuthorized(http.Request.Headers[ApiKeyHeader].ToString()))
        {
            logger.LogWarning("Rejected resource sync from {Remote}: bad API key", http.Connection.RemoteIpAddress);

            return Results.Unauthorized();
        }

        using var scope = scopeFactory.CreateScope();
        var syncService = scope.ServiceProvider.GetRequiredService<IResourceSyncService>();

        var result = await syncService.SyncAsync(request);

        logger.LogInformation(
            "Resource sync for {Character}: energy {Energy}, extra {Extra}, nightmare {Tickets}, " +
            "item level {ItemLevel} -> {Result}",
            request.CharacterName,
            request.Energy,
            request.ExtraEnergy,
            request.NightmareTickets,
            request.ItemLevel,
            result);

        return result switch
        {
            ResourceSyncResult.Success => Results.NoContent(),
            ResourceSyncResult.NotFound => Results.NotFound(),
            _ => Results.BadRequest()
        };
    }

    private bool IsAuthorized(string providedKey)
    {
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(providedKey),
            Encoding.UTF8.GetBytes(_settings.ApiKey));
    }
}
