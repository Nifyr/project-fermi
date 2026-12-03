using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Rolls enemy EXP yields from the legacy class-tier ranges.</summary>
public sealed class ClassExperienceYieldRandomizer(ClassDataFormat format)
{
    internal static bool IsEnabled(RandomizerSettings settings) =>
        settings.RandomizeClassExperienceYields && settings.ClassExperienceYieldTiers != ClassTiers.None;

    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
        => ClassTierFieldGenerator.Transform(source, profile, IsEnabled(profile.Settings), format, 76,
            LegacyClassDefaults.ExperienceYields, inclusiveMaximum: false, profile.Settings.ClassExperienceYieldTiers, "class.exp-yields");
}
