using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

internal static class ClassModifierGenerator
{
    public static ClassDataDocument Transform(ClassDataDocument source, ClassDataFormat format, int? seed, ClassTiers tiers,
        IReadOnlyList<LegacyClassDefaults.ModifierRules> rulesByTier, IReadOnlyList<int> stats,
        int statCount, int movementOffset, int rounding, bool isPlayerGrowth, bool exclusiveMovementMaximum, string stream)
    {
        if (seed is null) throw new InvalidOperationException("A seed is required to generate class modifiers.");
        var bytes = (byte[])source.Bytes.Clone();
        var tierRolls = RandomStreams.ForClassTiers(seed.Value, stream);
        Span<int> positions = stackalloc int[statCount];
        foreach (var record in LegacyClassDefaults.RecordsForEdits(format.Describe(source).Where(record => !record.IsMonster)))
        {
            var group = LegacyClassDefaults.Group(record);
            if (!LegacyClassDefaults.IncludesTier(tiers, group)) continue;
            var random = tierRolls[group];
            var rules = rulesByTier[group];
            var positive = LegacyClassDefaults.Roll(random, rules.PositiveCount);
            var negative = LegacyClassDefaults.Roll(random, rules.NegativeCount);
            while (positive + negative > statCount)
            {
                if (random.Next(2) == 0) positive--;
                else negative--;
            }

            for (var stat = 0; stat < positions.Length; stat++) positions[stat] = stats[stat];
            RandomStreams.Shuffle(random, positions);
            for (var stat = 0; stat < positions.Length; stat++)
            {
                var value = stat < positive ? LegacyClassDefaults.Roll(random, rules.Positive)
                    : stat < positive + negative ? LegacyClassDefaults.Roll(random, rules.Negative) : 0;
                var rounded = (int)Math.Round(value / (double)rounding) * rounding;
                bytes[ClassDataLayout.RecordPosition(record.Index, positions[stat])] = unchecked((byte)rounded);
            }

            ApplyMovement(bytes, record.Index, group, rules.Movement, movementOffset, random, isPlayerGrowth, exclusiveMovementMaximum);
        }
        return source with { Bytes = bytes };
    }

    internal static void ApplyMovement(byte[] bytes, int classIndex, int group, (int Min, int Max) range,
        int offset, Random random, bool isPlayerGrowth = false, bool exclusiveMaximum = false)
    {
        if (isPlayerGrowth && (group == 0 || random.Next(100) >= 10)) return;
        var movement = exclusiveMaximum ? random.Next(range.Min, range.Max) : LegacyClassDefaults.Roll(random, range);
        bytes[ClassDataLayout.RecordPosition(classIndex, offset)] = unchecked((byte)movement);
    }
}
