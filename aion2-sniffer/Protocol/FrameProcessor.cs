using System.Buffers;
using System.Buffers.Binary;
using Aion2Sniffer.Cli;
using Aion2Sniffer.Streams;
using Aion2Sniffer.Tracking;
using K4os.Compression.LZ4;
using Microsoft.Extensions.Logging;

namespace Aion2Sniffer.Protocol;

public sealed class FrameProcessor(
    IResourceTracker tracker,
    IServerAnnouncements announcements,
    CliOptions cli,
    ILogger<FrameProcessor> logger)
    : IFrameProcessor
{
    private const int MaxBundleDepth = 4;
    private const int MaxInflatedSize = 16 * 1024 * 1024;

    public void Process(ReadOnlySpan<byte> body)
    {
        Process(body, 0);
    }

    private void Process(ReadOnlySpan<byte> body, int depth)
    {
        var opcode = Opcodes.Read(body);
        var payload = body[2..];

        if (opcode == Opcodes.Bundle)
        {
            ExpandBundle(payload, depth);

            return;
        }

        try
        {
            Dispatch(opcode, payload);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to handle opcode {Opcode:X4}", opcode);
        }
    }

    // Bundle: FF FF <u32 inflated size> <raw LZ4 block>, inflating to more frames
    private void ExpandBundle(ReadOnlySpan<byte> payload, int depth)
    {
        if (depth >= MaxBundleDepth || payload.Length < 4)
        {
            return;
        }

        var size = BinaryPrimitives.ReadUInt32LittleEndian(payload);

        if (size is 0 or > MaxInflatedSize)
        {
            logger.LogDebug("Skipping bundle with implausible size {Size}", size);

            return;
        }

        var buffer = ArrayPool<byte>.Shared.Rent((int)size);

        try
        {
            var inflated = buffer.AsSpan(0, (int)size);

            if (LZ4Codec.Decode(payload[4..], inflated) != size)
            {
                logger.LogDebug("LZ4 bundle did not inflate to its declared {Size} bytes", size);

                return;
            }

            ProcessFrames(inflated, depth + 1);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private void ProcessFrames(ReadOnlySpan<byte> data, int depth)
    {
        var position = 0;

        while (position < data.Length)
        {
            if (data[position] == 0x00)
            {
                position++;

                continue;
            }

            if (FrameReader.TryRead(data[position..], out var frameLength, out var bodyOffset) != ReadStatus.Ok)
            {
                logger.LogDebug("Bundle frames ended early at {Position}/{Length}", position, data.Length);

                return;
            }

            Process(data.Slice(position + bodyOffset, frameLength - bodyOffset), depth);
            position += frameLength;
        }
    }

    private void Dispatch(ushort opcode, ReadOnlySpan<byte> payload)
    {
        switch (opcode)
        {
            case Opcodes.TicketSnapshot:
                if (MessageDecoders.TryDecodeTicketSnapshot(payload, out var records))
                {
                    LogTickets("0B 61", records);
                    tracker.OnTicketSnapshot(records);
                }
                else
                {
                    logger.LogDebug("Could not decode 0B 61 ({Length} bytes)", payload.Length);
                }

                break;

            case Opcodes.TicketUpdate:
                if (MessageDecoders.TryDecodeTicketUpdate(payload, out var record))
                {
                    LogTickets("0C 61", [record!]);
                    tracker.OnTicketUpdate(record!);
                }
                else
                {
                    logger.LogDebug("Could not decode 0C 61 ({Length} bytes)", payload.Length);
                }

                break;

            case Opcodes.Identity:
                if (MessageDecoders.TryDecodeIdentity(payload, out var identity))
                {
                    if (identity!.ItemLevel is null && cli.DebugTickets)
                    {
                        logger.LogInformation("[33 36] no item level in {Payload}", Convert.ToHexString(payload));
                    }

                    tracker.OnCharacterIdentified(identity);
                }

                break;

            case Opcodes.ServerSwitch:
                if (MessageDecoders.TryDecodeServerSwitch(payload, out var endpoint))
                {
                    logger.LogInformation("Server switch announced: {Endpoint}", endpoint);
                    announcements.Announce(endpoint);
                }

                break;
        }
    }

    private void LogTickets(string opcode, IReadOnlyList<TicketRecord> records)
    {
        if (!cli.DebugTickets)
        {
            return;
        }

        foreach (var record in records)
        {
            logger.LogInformation("[{Opcode}] {Record}", opcode, record);
        }
    }
}
