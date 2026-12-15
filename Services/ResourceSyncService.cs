using IchigoHoshimiya.DTO;
using IchigoHoshimiya.Helpers;
using IchigoHoshimiya.Interfaces;
using Microsoft.Extensions.Options;

namespace IchigoHoshimiya.Services;

public class ResourceSyncService(IEnergyTrackerService energyTracker, IOptions<ResourceSyncSettings> options)
    : IResourceSyncService
{
    public async Task<ResourceSyncResult> SyncAsync(ResourceSyncRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CharacterName)
            || request.Energy < 0
            || request.ExtraEnergy < 0
            || request.NightmareTickets < 0
            || request.ItemLevel < 0
            || request is { Energy: null, ExtraEnergy: null, NightmareTickets: null, ItemLevel: null })
        {
            return ResourceSyncResult.Invalid;
        }

        // Goes through the tracker so recharges are banked and alerts acknowledged like a manual /energy set
        var result = await energyTracker.UpdateCharacterAsync(
            options.Value.UserId,
            request.CharacterName,
            new EnergyCharacterUpdate(
                Energy: request.Energy,
                ExtraEnergy: request.ExtraEnergy,
                NightmareTickets: request.NightmareTickets,
                ItemLevel: request.ItemLevel));

        return result == EnergyCharacterResult.Success
            ? ResourceSyncResult.Success
            : ResourceSyncResult.NotFound;
    }
}
