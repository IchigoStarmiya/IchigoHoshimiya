namespace Aion2Sniffer.Protocol;

// Record layout: <u8 mask> <u32 id> then, per set bit: 0 = u64 ms value, 1 = u64 ms refill period,
// 2 = varint remaining count, 3 = varint charged count
public sealed record TicketRecord(
    uint Id,
    byte Mask,
    ulong? TimeMs,
    ulong? PeriodMs,
    ulong? Left,
    ulong? Charged)
{
    public override string ToString()
    {
        return $"id={Id} mask=0x{Mask:X2} left={Left?.ToString() ?? "-"} charged={Charged?.ToString() ?? "-"} " +
               $"timeMs={TimeMs?.ToString() ?? "-"} periodMs={PeriodMs?.ToString() ?? "-"}";
    }
}
