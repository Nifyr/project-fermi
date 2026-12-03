using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;
/// <summary>Seeded influencer-cost progression using fixed legacy ranges and 500-point rounding.</summary>
public sealed class InfluencerCostRandomizer(ShopDataFormat format)
{
    public ShopDataDocument Transform(ShopDataDocument source, int seed)
    {
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid shop-data document is required.");
        var bytes = (byte[])source.Bytes.Clone(); var random = RandomStreams.Create(seed, "shop.influencer-costs"); ushort cost = 0;
        for (var index = 0; index < 6; index++)
        {
            if (index > 0) cost = (ushort)((int)Math.Round((cost + random.Next(index * 200, index * 600 + 1)) / 500d) * 500);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(16416 + index * 4, 2), cost);
        }
        return source with { Bytes = bytes };
    }
}
