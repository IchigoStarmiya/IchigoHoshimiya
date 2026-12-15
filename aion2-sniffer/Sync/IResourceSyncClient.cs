namespace Aion2Sniffer.Sync;

public enum SyncOutcome
{
    Success,
    NotFound,
    Rejected,
    Failed
}

public interface IResourceSyncClient
{
    Task<SyncOutcome> SendAsync(ResourceUpdate update, CancellationToken cancellationToken);
}
