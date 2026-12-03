using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;
/// <summary>Seeded battalion base-boost transform using the legacy multiplicative defaults.</summary>
public sealed class BattalionBaseBoostRandomizer(ItemDataFormat format)
{
    public ItemDataDocument Transform(ItemDataDocument source, int seed)
    {
        if (!format.ValidateBattalionTable(source).IsValid) throw new InvalidOperationException("A valid battalion table is required.");
        var bytes = (byte[])source.Bytes.Clone(); var random = RandomStreams.Create(seed, "battalion.base-boosts");
        foreach (var index in Enumerable.Range(0, ItemDataLayout.BattalionRecordCount))
        {
            int Position(int field) => ItemDataLayout.BattalionPosition(index, field);
            foreach (var field in new[] { 8, 10, 11, 12, 13, 15, 16 })
            {
                var position = Position(field);
                var rolled = Math.Pow(2, 2 * random.NextDouble() - 1) * (sbyte)bytes[position];
                var increment = field == 11 ? 5 : 1;
                bytes[position] = unchecked((byte)(int)(Math.Round(rolled / increment) * increment));
            }
            bytes[Position(14)] = bytes[Position(13)];
        }
        return source with { Bytes = bytes };
    }
}
