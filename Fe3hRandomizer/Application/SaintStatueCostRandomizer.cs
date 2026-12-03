using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;
/// <summary>Seeded saint-statue renown-cost progressions using fixed legacy increments.</summary>
public sealed class SaintStatueCostRandomizer(ShopDataFormat format)
{
    public ShopDataDocument Transform(ShopDataDocument source, int seed)
    {
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid shop-data document is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(seed, "monastery.statue-costs");
        foreach (var statue in Enumerable.Range(0, 4))
        {
            ushort cost = 0;
            foreach (var level in Enumerable.Range(1, 9))
            {
                cost = (ushort)(cost + random.Next(level, 3 * level + 3) * 100);
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(13944 + (10 * statue + level) * 32, 2), cost);
            }
        }
        return source with { Bytes = bytes };
    }
}
