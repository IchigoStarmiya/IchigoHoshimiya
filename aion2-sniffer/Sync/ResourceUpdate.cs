namespace Aion2Sniffer.Sync;

// Null fields are left untouched on the bot's side
public sealed record ResourceUpdate(
    string CharacterName,
    int? Energy,
    int? ExtraEnergy,
    int? NightmareTickets,
    int? ItemLevel)
{
    public ResourceUpdate MergeWith(ResourceUpdate newer)
    {
        return new ResourceUpdate(
            CharacterName,
            newer.Energy ?? Energy,
            newer.ExtraEnergy ?? ExtraEnergy,
            newer.NightmareTickets ?? NightmareTickets,
            newer.ItemLevel ?? ItemLevel);
    }
}
