using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;
/// <summary>Generates the legacy Charm-only or all-stat battalion bonuses.</summary>
public sealed class BattalionStatBudgetRandomizer(ItemDataFormat format)
{
    public ItemDataDocument Transform(ItemDataDocument source, int seed, bool includeAllStats = false)
    {
        if (!format.ValidateBattalionTable(source).IsValid) throw new InvalidOperationException("A valid battalion table is required.");
        var bytes = (byte[])source.Bytes.Clone(); var random = RandomStreams.Create(seed, "battalion.stat-boosts");
        foreach (var index in Enumerable.Range(0, ItemDataLayout.BattalionRecordCount))
        {
            var charm = source.Bytes[ItemDataLayout.BattalionPosition(index, 36)];
            for (var field = 28; field <= 36; field++)
            {
                var selected = includeAllStats ? random.Next(9) == 0 : field == 36;
                var value = selected ? (int)Math.Round(charm * Math.Pow(2, 2 * random.NextDouble() - 1)) : 0;
                if (field == 35) value = (int)Math.Round(value / 10.0);
                bytes[ItemDataLayout.BattalionPosition(index, field)] = unchecked((byte)value);
            }
        }
        return source with { Bytes = bytes };
    }
}
