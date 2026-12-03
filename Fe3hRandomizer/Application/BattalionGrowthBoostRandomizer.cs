using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;
/// <summary>Seeded battalion growth-boost transform using fixed legacy multiplicative defaults.</summary>
public sealed class BattalionGrowthBoostRandomizer(ItemDataFormat format)
{
    public ItemDataDocument Transform(ItemDataDocument source, int seed)
    {
        if (!format.ValidateBattalionTable(source).IsValid) throw new InvalidOperationException("A valid battalion table is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(seed, "battalion.growth-boosts");
        foreach (var index in Enumerable.Range(0, ItemDataLayout.BattalionRecordCount))
        {
            int Position(int field) => ItemDataLayout.BattalionPosition(index, field);
            foreach (var field in new[] { 9, 19, 20, 21, 22, 24, 25 }) bytes[Position(field)] = unchecked((byte)Math.Round(Math.Pow(2, 2 * random.NextDouble() - 1) * (sbyte)bytes[Position(field)]));
            bytes[Position(23)] = bytes[Position(22)];
        }
        return source with { Bytes = bytes };
    }
}
