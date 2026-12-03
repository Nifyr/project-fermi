using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes populated gardening rewards within their legacy item function group.</summary>
public sealed class GardeningRewardRandomizer(LobbyActivityFormat format)
{
    public LobbyActivityDocument Transform(LobbyActivityDocument source, int seed)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!format.ValidateGardeningTable(source).IsValid) throw new InvalidOperationException("A validated gardening reward table is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var table = new ExpandableDataFormat().ReadTable(bytes, LobbyActivityFormat.GardeningTableIndex);
        var positions = new List<int>();
        for (uint record = 0; record < table.EntryCount; record++)
        for (var slot = 0; slot < 31; slot++)
        {
            var position = checked((int)table.EntriesOffset + ((int)record * (int)table.EntryLength) + (slot * sizeof(ushort)));
            var itemId = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position, sizeof(ushort)));
            if (itemId == 0) continue;
            positions.Add(position);
        }
        var random = RandomStreams.Create(seed, "monastery.gardening-rewards");
        foreach (var position in positions)
        {
            var original = BinaryPrimitives.ReadUInt16LittleEndian(source.Bytes.AsSpan(position, sizeof(ushort)));
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position, sizeof(ushort)), LegacyItemFunctionPool.Pick(original, random));
        }
        return source with { Bytes = bytes };
    }
}
