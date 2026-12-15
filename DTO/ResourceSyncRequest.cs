namespace IchigoHoshimiya.DTO;

public record ResourceSyncRequest(
    string CharacterName,
    int? Energy,
    int? ExtraEnergy,
    int? NightmareTickets,
    int? ItemLevel);
