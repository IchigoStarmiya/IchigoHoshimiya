using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Aion2Sniffer.Sync;

public sealed class ResourceSyncWorker(
    IResourceSyncQueue queue,
    IResourceSyncClient client,
    ILogger<ResourceSyncWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan InitialBackoff = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromSeconds(60);

    private TimeSpan _backoff = InitialBackoff;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var updates = await queue.TakeAllAsync(stoppingToken);

                if (await SendAllAsync(updates, stoppingToken))
                {
                    _backoff = InitialBackoff;

                    continue;
                }

                logger.LogWarning("Bot unreachable, retrying in {Delay}", _backoff);
                await Task.Delay(_backoff, stoppingToken);
                _backoff = TimeSpan.FromTicks(Math.Min(_backoff.Ticks * 2, MaxBackoff.Ticks));
            }
        }
        catch (OperationCanceledException)
        {
            // Shutting down
        }
    }

    // False when the bot couldn't be reached; the unsent updates are queued again
    private async Task<bool> SendAllAsync(IReadOnlyList<ResourceUpdate> updates, CancellationToken token)
    {
        for (var i = 0; i < updates.Count; i++)
        {
            var update = updates[i];

            switch (await client.SendAsync(update, token))
            {
                case SyncOutcome.Success:
                    logger.LogInformation("Synced {Update}", update);

                    break;

                case SyncOutcome.NotFound:
                    logger.LogWarning(
                        "Bot has no tracked character named {Name}; add it with /energy add or map it in " +
                        "Sniffer:CharacterNames",
                        update.CharacterName);

                    break;

                case SyncOutcome.Rejected:
                    logger.LogError("Bot rejected the update for {Name}: check Sniffer:Sync:ApiKey", update.CharacterName);

                    break;

                default:
                    foreach (var unsent in updates.Skip(i))
                    {
                        queue.Requeue(unsent);
                    }

                    return false;
            }
        }

        return true;
    }
}
