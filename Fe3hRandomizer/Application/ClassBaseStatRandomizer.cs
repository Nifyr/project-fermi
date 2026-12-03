using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class ClassBaseStatRandomizer(ClassDataFormat classDataFormat)
{
    internal static bool IsEnabled(RandomizerSettings settings) =>
        settings.RandomizeClassBaseStats && (settings.ClassBaseStatTiers & ClassTiers.NonMonster) != ClassTiers.None;

    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        var tiers = profile.Settings.ClassBaseStatTiers & ClassTiers.NonMonster;
        if (!IsEnabled(profile.Settings)) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when class base-stat randomization is enabled.");
        var bytes = (byte[])source.Bytes.Clone();
        var tierRolls = RandomStreams.ForClassTiers(profile.Seed.Value, "class.bases");
        foreach (var record in LegacyClassDefaults.RecordsForEdits(classDataFormat.Describe(source).Where(record => !record.IsMonster)))
        {
            var group = LegacyClassDefaults.Group(record);
            if (!LegacyClassDefaults.IncludesTier(tiers, group)) continue;
            var random = tierRolls[group];
            var ranges = LegacyClassDefaults.Bases[group];
            for (var stat = 0; stat < ranges.Length; stat++)
                bytes[ClassDataLayout.RecordPosition(record.Index, ClassDataLayout.BaseStatOffsets[stat])] =
                    (byte)LegacyClassDefaults.Roll(random, ranges[stat]);
        }
        return source with { Bytes = bytes };
    }
}
