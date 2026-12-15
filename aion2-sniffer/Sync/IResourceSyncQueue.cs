namespace Aion2Sniffer.Sync;

public interface IResourceSyncQueue
{
    void Enqueue(ResourceUpdate update);

    // Puts back an update that failed to send, without overriding anything newer queued since
    void Requeue(ResourceUpdate update);

    Task<IReadOnlyList<ResourceUpdate>> TakeAllAsync(CancellationToken cancellationToken);
}
