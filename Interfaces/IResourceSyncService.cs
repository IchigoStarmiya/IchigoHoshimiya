using IchigoHoshimiya.DTO;

namespace IchigoHoshimiya.Interfaces;

public enum ResourceSyncResult
{
    Success,
    Invalid,
    NotFound
}

public interface IResourceSyncService
{
    Task<ResourceSyncResult> SyncAsync(ResourceSyncRequest request);
}
