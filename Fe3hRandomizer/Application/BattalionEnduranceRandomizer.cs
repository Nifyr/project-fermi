using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;
/// <summary>Seeded battalion-endurance transform using the legacy binomial/default five-point rounding.</summary>
public sealed class BattalionEnduranceRandomizer(ItemDataFormat format)
{
    public ItemDataDocument Transform(ItemDataDocument source, int seed)
    {
        if (!format.ValidateBattalionTable(source).IsValid) throw new InvalidOperationException("A valid battalion table is required.");
        var bytes = (byte[])source.Bytes.Clone(); var random = RandomStreams.Create(seed, "battalion.endurance");
        foreach (var index in Enumerable.Range(0, ItemDataLayout.BattalionRecordCount))
        {
            var position = ItemDataLayout.BattalionPosition(index, 6);
            bytes[position] = (byte)Math.Clamp(CombatStatRolls.RoundTo(CombatStatRolls.Binomial(bytes[position], random), 5), 1, 255);
        }
        return source with { Bytes = bytes };
    }
}
