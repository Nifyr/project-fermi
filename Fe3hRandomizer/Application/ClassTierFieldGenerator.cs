using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

internal static class ClassTierFieldGenerator
{
    public static ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile, bool enabled,
        ClassDataFormat format, int fieldOffset, IReadOnlyList<(int Min, int Max)> ranges, bool inclusiveMaximum, ClassTiers tiers, string stream)
    {
        if (!enabled) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when class EXP values are randomized.");
        var bytes = (byte[])source.Bytes.Clone();
        var tierRolls = RandomStreams.ForClassTiers(profile.Seed.Value, stream);
        foreach (var record in LegacyClassDefaults.RecordsForEdits(format.Describe(source).Where(record => !record.IsMonster || tiers.HasFlag(ClassTiers.Monster))))
        {
            var group = LegacyClassDefaults.Group(record);
            if (!LegacyClassDefaults.IncludesTier(tiers, group)) continue;
            var random = tierRolls[group];
            var range = ranges[group];
            bytes[ClassDataLayout.RecordPosition(record.Index, fieldOffset)] =
                (byte)random.Next(range.Min, range.Max + (inclusiveMaximum ? 1 : 0));
        }
        return source with { Bytes = bytes };
    }
}
