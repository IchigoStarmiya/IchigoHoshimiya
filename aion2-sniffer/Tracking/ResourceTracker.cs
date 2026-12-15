using Aion2Sniffer.Configuration;
using Aion2Sniffer.Protocol;
using Aion2Sniffer.Sync;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Aion2Sniffer.Tracking;

// Attributes ticket values to the character currently logged in and queues a sync whenever one changes.
// The game sends a character's full ticket sync a few seconds before its identity packet, so a full sync
// detaches the current character: it, and any updates after it, are held until the next identity says whose
// they are
public sealed class ResourceTracker(
    IResourceSyncQueue queue,
    IOptions<SnifferSettings> options,
    ILogger<ResourceTracker> logger)
    : IResourceTracker
{
    private readonly Dictionary<string, ResourceValues> _lastSeen = new(StringComparer.OrdinalIgnoreCase);
    private readonly SnifferSettings _settings = options.Value;

    private string? _activeCharacter;
    private ulong? _ascensionTrial;
    private string? _lastIdentifiedName;
    private ResourceValues _unattributed;

    public void OnCharacterIdentified(CharacterIdentity identity)
    {
        if (!string.Equals(identity.Name, _lastIdentifiedName, StringComparison.OrdinalIgnoreCase))
        {
            _lastIdentifiedName = identity.Name;

            logger.LogInformation(
                "Playing {Character} (server {ServerId}, item level {ItemLevel})",
                identity.Name,
                identity.ServerId,
                identity.ItemLevel?.ToString() ?? "unknown");
        }

        _activeCharacter = identity.Name;

        // A pending full sync always goes out, so the bot is corrected even if nothing changed here
        var hasFullSync = !_unattributed.IsEmpty;
        var pending = _unattributed.MergeWith(new ResourceValues(null, null, null, identity.ItemLevel));
        _unattributed = default;

        Apply(pending, force: hasFullSync);
    }

    public void OnTicketSnapshot(IReadOnlyList<TicketRecord> records)
    {
        _activeCharacter = null;
        _ascensionTrial = null;
        _unattributed = Extract(records, isSnapshot: true);
    }

    public void OnTicketUpdate(TicketRecord record)
    {
        Apply(Extract([record], isSnapshot: false), force: false);
    }

    // In a full sync an absent field is taken as zero; in a single update it means unchanged
    private ResourceValues Extract(IReadOnlyList<TicketRecord> records, bool isSnapshot)
    {
        var ids = _settings.TicketIds;
        var energy = records.FirstOrDefault(r => r.Id == ids.OdyleEnergy);
        var nightmare = records.FirstOrDefault(r => r.Id == ids.NightmareTickets);
        var ascension = records.FirstOrDefault(r => r.Id == ids.AscensionTrial);

        if (ascension?.Left is { } trials && trials != _ascensionTrial)
        {
            _ascensionTrial = trials;
            logger.LogInformation("Ascension Trial: {Count} (logged only)", trials);
        }

        return new ResourceValues(
            ToInt(energy?.Left, energy is not null && isSnapshot),
            ToInt(energy?.Charged, energy is not null && isSnapshot),
            ToInt(nightmare?.Left, nightmare is not null && isSnapshot),
            null);
    }

    private void Apply(ResourceValues values, bool force)
    {
        if (values.IsEmpty)
        {
            return;
        }

        if (_activeCharacter is null)
        {
            _unattributed = _unattributed.MergeWith(values);

            return;
        }

        var previous = _lastSeen.GetValueOrDefault(_activeCharacter);
        var current = previous.MergeWith(values);
        var toSend = force ? current : previous.ChangesIn(current);

        _lastSeen[_activeCharacter] = current;

        if (toSend.IsEmpty)
        {
            return;
        }

        queue.Enqueue(new ResourceUpdate(
            TrackerName(_activeCharacter),
            toSend.Energy,
            toSend.ExtraEnergy,
            toSend.NightmareTickets,
            toSend.ItemLevel));
    }

    private string TrackerName(string inGameName)
    {
        return _settings.CharacterNames.GetValueOrDefault(inGameName, inGameName);
    }

    private static int? ToInt(ulong? value, bool zeroWhenMissing)
    {
        return value is { } v ? (int)Math.Min(v, int.MaxValue) : zeroWhenMissing ? 0 : null;
    }
}
