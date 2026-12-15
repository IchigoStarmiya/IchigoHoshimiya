namespace Aion2Sniffer.Sync;

// Keeps only the latest pending update per character, so an offline Pi never builds up a backlog
public sealed class ResourceSyncQueue : IResourceSyncQueue
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, ResourceUpdate> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _signal = new(0);

    public void Enqueue(ResourceUpdate update)
    {
        lock (_lock)
        {
            _pending[update.CharacterName] = _pending.TryGetValue(update.CharacterName, out var existing)
                ? existing.MergeWith(update)
                : update;
        }

        _signal.Release();
    }

    public void Requeue(ResourceUpdate update)
    {
        lock (_lock)
        {
            _pending[update.CharacterName] = _pending.TryGetValue(update.CharacterName, out var newer)
                ? update.MergeWith(newer)
                : update;
        }

        _signal.Release();
    }

    public async Task<IReadOnlyList<ResourceUpdate>> TakeAllAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            await _signal.WaitAsync(cancellationToken);

            lock (_lock)
            {
                if (_pending.Count == 0)
                {
                    continue;
                }

                var updates = _pending.Values.ToList();
                _pending.Clear();

                return updates;
            }
        }
    }
}
