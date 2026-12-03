using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Applies the legacy monotonic cultivation-cost generation with fixed defaults.</summary>
public sealed class CultivationCostRandomizer(LobbyActivityFormat format)
{
    public LobbyActivityDocument Transform(LobbyActivityDocument source, int seed)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!format.ValidateCultivationTable(source).IsValid) throw new InvalidOperationException("A validated cultivation cost table is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var table = new ExpandableDataFormat().ReadTable(bytes, LobbyActivityFormat.CultivationTableIndex);
        var random = RandomStreams.Create(seed, "monastery.cultivation-costs");
        var cost = random.Next(0, 8);
        for (uint index = 0; index < table.EntryCount; index++)
        {
            if (index > 0) cost += random.Next(0, 8);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(checked((int)table.EntriesOffset + ((int)index * (int)table.EntryLength)), sizeof(ushort)), checked((ushort)(cost * 100)));
        }
        return source with { Bytes = bytes };
    }
}
