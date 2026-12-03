using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class ClassEnemyGrowthRandomizer(ClassDataFormat classDataFormat)
{
    internal static bool IsEnabled(RandomizerSettings settings) =>
        settings.RandomizeClassEnemyGrowths && (settings.ClassEnemyGrowthTiers & ClassTiers.NonMonster) != ClassTiers.None;

    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        var tiers = profile.Settings.ClassEnemyGrowthTiers & ClassTiers.NonMonster;
        if (!IsEnabled(profile.Settings)) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when class enemy-growth randomization is enabled.");
        var bytes = (byte[])source.Bytes.Clone();
        var tierRolls = RandomStreams.ForClassTiers(profile.Seed.Value, "class.enemy-growths");
        Span<int> stats = stackalloc int[9];
        foreach (var record in LegacyClassDefaults.RecordsForEdits(classDataFormat.Describe(source).Where(record => !record.IsMonster)))
        {
            var group = LegacyClassDefaults.Group(record);
            if (!LegacyClassDefaults.IncludesTier(tiers, group)) continue;
            var random = tierRolls[group];
            var rules = LegacyClassDefaults.EnemyGrowths[group];
            var positive = LegacyClassDefaults.Roll(random, rules.PositiveCount);
            var negative = LegacyClassDefaults.Roll(random, rules.NegativeCount);
            while (positive + negative > stats.Length)
            {
                if (random.Next(2) == 0) positive--;
                else negative--;
            }

            for (var stat = 0; stat < stats.Length; stat++) stats[stat] = ClassDataLayout.EnemyGrowthOffsets[stat];
            RandomStreams.Shuffle(random, stats);
            for (var stat = 0; stat < stats.Length; stat++)
            {
                var value = stat < positive ? LegacyClassDefaults.Roll(random, rules.Positive)
                    : stat < positive + negative ? LegacyClassDefaults.Roll(random, rules.Negative) : 0;
                var rounded = (int)Math.Round(value / 5.0) * 5;
                bytes[ClassDataLayout.RecordPosition(record.Index, stats[stat])] = unchecked((byte)rounded);
            }

            if (group != 0 && random.Next(100) < 10)
                bytes[ClassDataLayout.RecordPosition(record.Index, ClassDataLayout.EnemyGrowthOffsets[9])] = (byte)random.Next(1, 6);
        }
        return source with { Bytes = bytes };
    }
}
