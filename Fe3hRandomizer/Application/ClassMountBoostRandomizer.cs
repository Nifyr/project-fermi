using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class ClassMountBoostRandomizer(ClassDataFormat classDataFormat)
{
    internal static bool IsEnabled(RandomizerSettings settings) =>
        settings.RandomizeClassMountBoosts && (settings.ClassMountBoostTiers & ClassTiers.NonMonster) != ClassTiers.None;

    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile) =>
        IsEnabled(profile.Settings)
            ? ClassModifierGenerator.Transform(source, classDataFormat, profile.Seed, profile.Settings.ClassMountBoostTiers, LegacyClassDefaults.MountBoosts,
                ClassDataLayout.MountBoostOffsets, statCount: 8, movementOffset: 55, rounding: 1,
                isPlayerGrowth: false, exclusiveMovementMaximum: true, stream: "class.mount-boosts")
            : source;
}
