using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes weapon repair materials while preserving their legacy functional category.</summary>
public sealed class RepairRequirementRandomizer(ShopDataFormat format)
{
    public ShopDataDocument Transform(ShopDataDocument source, int seed)
    {
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid shop-data document is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(seed, "shop.repair-requirements");
        LegacyShopRules.RestoreWeaponBasePrices(bytes);
        foreach (var index in Enumerable.Range(6, 194))
        {
            var position = 172 + index * 20;
            if (BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position)) == 0) continue;
            var material = bytes[position + 13];
            bytes[position + 13] = ForgeRecipeRandomizer.RandomizeMaterial(material == byte.MaxValue ? (byte)64 : material, random);
            bytes[position + 14] = (byte)random.Next(1, 6);
        }
        return source with { Bytes = bytes };
    }
}
