using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes fishing rewards within their legacy function groups, excluding battle items.</summary>
public sealed class FishingRewardRandomizer(LobbyActivityFormat format)
{
    public LobbyActivityDocument Transform(LobbyActivityDocument source, int seed)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!format.ValidateFishingTable(source).IsValid) throw new InvalidOperationException("A validated fishing reward table is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var table = new ExpandableDataFormat().ReadTable(bytes, LobbyActivityFormat.FishingTableIndex);
        var positions = new List<int>();
        for (uint record = 0; record < 30; record++)
        for (var slot = 0; slot < 18; slot++)
        {
            var position = checked((int)table.EntriesOffset + ((int)record * (int)table.EntryLength) + (slot * sizeof(ushort)));
            var itemId = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position, sizeof(ushort)));
            if (itemId == 0) continue;
            positions.Add(position);
        }

        var random = RandomStreams.Create(seed, "monastery.fishing-rewards");
        foreach (var position in positions)
        {
            var original = BinaryPrimitives.ReadUInt16LittleEndian(source.Bytes.AsSpan(position, sizeof(ushort)));
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position, sizeof(ushort)), LegacyItemFunctionPool.Pick(original, random, fishing: true));
        }
        return source with { Bytes = bytes };
    }
}
