using Aion2Sniffer.Configuration;
using Aion2Sniffer.Protocol;
using Aion2Sniffer.Sync;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Aion2Sniffer.Tracking;

// Attributes ticket values to the character currently logged in and queues a sync whenever one changes.
// Tickets seen before the identity packet are held and credited to the next character identified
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
    private ResourceValues _unattributed;

    public void OnCharacterIdentified(CharacterIdentity identity)
    {
        if (!string.Equals(identity.Name, _activeCharacter, StringComparison.OrdinalIgnoreCase))
        {
            _activeCharacter = identity.Name;
            _ascensionTrial = null;

            logger.LogInformation(
                "Playing {Character} (server {ServerId}, item level {ItemLevel})",
                identity.Name,
                identity.ServerId,
                identity.ItemLevel?.ToString() ?? "unknown");

            if (!_unattributed.IsEmpty)
            {
                Apply(_unattributed, force: true);
                _unattributed = default;
            }
        }

        // The identity packet repeats on zoning, so gear changes are picked up then
        Apply(new ResourceValues(null, null, null, identity.ItemLevel), force: false);
    }

    public void OnTicketSnapshot(IReadOnlyList<TicketRecord> records)
    {
        // A full sync (login, zoning) always goes out, so the bot is corrected even if nothing changed here
        Apply(Extract(records, isSnapshot: true), force: true);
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
