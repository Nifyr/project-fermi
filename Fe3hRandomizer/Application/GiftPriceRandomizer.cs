using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Applies the legacy 100–2,000 gold gift-price range.</summary>
public sealed class GiftPriceRandomizer(PresentDataFormat format)
{
    public PresentDataDocument Transform(PresentDataDocument source, int seed)
    {
        if (!format.ValidateGiftPrices(source).IsValid) throw new InvalidOperationException("Validated gift-price data is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var table = new ExpandableDataFormat().ReadTable(bytes, 0);
        if (table.EntryCount != 245 || table.EntryLength != 12) throw new InvalidOperationException("The gift-price table is not supported.");
        var random = RandomStreams.Create(seed, "shop.gift-prices");
        for (uint index = 0; index < table.EntryCount; index++)
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(checked((int)table.EntriesOffset + ((int)index * 12)), 2), (ushort)(random.Next(1, 21) * 100));
        return source with { Bytes = bytes };
    }
}
