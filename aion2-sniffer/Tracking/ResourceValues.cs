namespace Aion2Sniffer.Tracking;

public readonly record struct ResourceValues(int? Energy, int? ExtraEnergy, int? NightmareTickets, int? ItemLevel)
{
    public bool IsEmpty => Energy is null && ExtraEnergy is null && NightmareTickets is null && ItemLevel is null;

    public ResourceValues MergeWith(ResourceValues newer)
    {
        return new ResourceValues(
            newer.Energy ?? Energy,
            newer.ExtraEnergy ?? ExtraEnergy,
            newer.NightmareTickets ?? NightmareTickets,
            newer.ItemLevel ?? ItemLevel);
    }

    // Only the fields of newer that differ from this
    public ResourceValues ChangesIn(ResourceValues newer)
    {
        return new ResourceValues(
            newer.Energy != Energy ? newer.Energy : null,
            newer.ExtraEnergy != ExtraEnergy ? newer.ExtraEnergy : null,
            newer.NightmareTickets != NightmareTickets ? newer.NightmareTickets : null,
            newer.ItemLevel != ItemLevel ? newer.ItemLevel : null);
    }
}
