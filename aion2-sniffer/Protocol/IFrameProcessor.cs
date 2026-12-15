namespace Aion2Sniffer.Protocol;

public interface IFrameProcessor
{
    // body is the frame after its length varint: opcode first
    void Process(ReadOnlySpan<byte> body);
}
