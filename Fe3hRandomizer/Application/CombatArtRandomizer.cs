using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Rolls selected combat-art fields using the fixed legacy defaults.</summary>
public sealed class CombatArtRandomizer(ItemDataFormat format)
{
    public ItemDataDocument Transform(ItemDataDocument source, int seed, CombatArtRandomization? options = null)
    {
        if (!format.ValidateCombatArtTable(source).IsValid) throw new InvalidOperationException("A valid combat-art table is required.");
        options ??= new();
        var bytes = (byte[])source.Bytes.Clone();
        Random ForField(string field) => RandomStreams.Create(seed, "item.combat-art." + field);
        var avoidRandom = ForField("avoid");
        var mightRandom = ForField("might");
        var critRandom = ForField("crit");
        var hitRandom = ForField("hit");
        var effectsRandom = ForField("effects");
        var durabilityRandom = ForField("durability");
        var rangeRandom = ForField("range");
        var effectivenessRandom = ForField("effectiveness");
        for (var index = 0; index < ItemDataLayout.CombatArtRecordCount; index++)
        {
            int Position(int field) => ItemDataLayout.CombatArtPosition(index, field);
            bytes[Position(0)] = 255;
            bytes[Position(1)] = 255;
            bytes[Position(8)] = 255;
            if (!ItemDataLayout.IsRandomizableCombatArt(bytes, index)) continue;

            if (options.Avoid)
            {
                var avoid = avoidRandom.NextDouble() < .20 ? (byte)CombatStatRolls.RoundTo(avoidRandom.Next(5, 31), 5) : (byte)0;
                bytes[Position(2)] = avoid;
                bytes[Position(6)] = avoid;
            }
            if (options.Might) CombatStatRolls.Change(bytes, Position(3), 1, 0, 255, mightRandom);
            if (options.Crit) bytes[Position(4)] = CombatStatRolls.RollCrit(40, 35, critRandom);
            if (options.Hit && hitRandom.NextDouble() < .10)
                bytes[Position(5)] = unchecked((byte)CombatStatRolls.RoundTo(hitRandom.Next(-30, 31), 5));
            if (options.Effects) bytes[Position(7)] = effectsRandom.NextDouble() < .60 ? (byte)effectsRandom.Next(18, 55) : (byte)0;
            if (options.DurabilityCost) CombatStatRolls.Change(bytes, Position(10), 1, 0, 255, durabilityRandom);
            if (options.Range && rangeRandom.NextDouble() < .10 && bytes[Position(7)] < 100 && bytes[Position(11)] < 100)
                CombatStatRolls.RollRange(bytes, Position(11), Position(12), rangeRandom);
            if (options.Effectiveness)
            {
                bytes[Position(14)] = 0;
                bytes[Position(15)] = CombatStatRolls.RollEffectiveness(.40, effectivenessRandom);
            }
        }
        return source with { Bytes = bytes };
    }
}
