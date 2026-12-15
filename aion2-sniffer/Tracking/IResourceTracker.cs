using Aion2Sniffer.Protocol;

namespace Aion2Sniffer.Tracking;

public interface IResourceTracker
{
    void OnCharacterIdentified(CharacterIdentity identity);

    void OnTicketSnapshot(IReadOnlyList<TicketRecord> records);

    void OnTicketUpdate(TicketRecord record);
}
