using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class ClassPlayerGrowthRandomizer(ClassDataFormat classDataFormat)
{
    internal static bool IsEnabled(RandomizerSettings settings) =>
        settings.RandomizeClassPlayerGrowths && (settings.ClassPlayerGrowthTiers & ClassTiers.NonMonster) != ClassTiers.None;

    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile) =>
        IsEnabled(profile.Settings)
            ? ClassModifierGenerator.Transform(source, classDataFormat, profile.Seed, profile.Settings.ClassPlayerGrowthTiers, LegacyClassDefaults.PlayerGrowths,
                ClassDataLayout.PlayerGrowthOffsets, statCount: 9, movementOffset: 28, rounding: 5,
                isPlayerGrowth: true, exclusiveMovementMaximum: false, stream: "class.player-growths")
            : source;
}
