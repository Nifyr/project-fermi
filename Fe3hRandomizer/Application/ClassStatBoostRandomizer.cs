using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class ClassStatBoostRandomizer(ClassDataFormat classDataFormat)
{
    internal static bool IsEnabled(RandomizerSettings settings) =>
        settings.RandomizeClassStatBoosts && (settings.ClassStatBoostTiers & ClassTiers.NonMonster) != ClassTiers.None;

    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile) =>
        IsEnabled(profile.Settings)
            ? ClassModifierGenerator.Transform(source, classDataFormat, profile.Seed, profile.Settings.ClassStatBoostTiers, LegacyClassDefaults.StatBoosts,
                ClassDataLayout.StatBoostOffsets, statCount: 9, movementOffset: ClassDataLayout.MovementBoostOffset, rounding: 1,
                isPlayerGrowth: false, exclusiveMovementMaximum: false, stream: "class.stat-boosts")
            : source;
}
