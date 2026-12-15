using Microsoft.Extensions.Logging;

namespace Aion2Sniffer.Sync;

public sealed class DryRunSyncClient(ILogger<DryRunSyncClient> logger) : IResourceSyncClient
{
    public Task<SyncOutcome> SendAsync(ResourceUpdate update, CancellationToken cancellationToken)
    {
        logger.LogInformation("[dry run] would sync {Update}", update);

        return Task.FromResult(SyncOutcome.Success);
    }
}
