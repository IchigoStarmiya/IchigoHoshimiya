using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;

namespace Aion2Sniffer.Sync;

public sealed class ResourceSyncClient(HttpClient http, ILogger<ResourceSyncClient> logger) : IResourceSyncClient
{
    private const string SyncPath = "api/resources/sync";

    public async Task<SyncOutcome> SendAsync(ResourceUpdate update, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PostAsJsonAsync(SyncPath, update, cancellationToken);

            return response.StatusCode switch
            {
                _ when response.IsSuccessStatusCode => SyncOutcome.Success,
                HttpStatusCode.NotFound => SyncOutcome.NotFound,
                HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest => SyncOutcome.Rejected,
                _ => SyncOutcome.Failed
            };
        }
        catch (HttpRequestException ex)
        {
            logger.LogDebug(ex, "Sync request failed");

            return SyncOutcome.Failed;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient timeout
            return SyncOutcome.Failed;
        }
    }
}
