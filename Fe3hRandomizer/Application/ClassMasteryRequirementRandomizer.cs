using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Rolls mastery experience requirements from the legacy class-tier ranges.</summary>
public sealed class ClassMasteryRequirementRandomizer(ClassDataFormat format)
{
    internal static bool IsEnabled(RandomizerSettings settings) =>
        settings.RandomizeClassMasteryRequirements && (settings.ClassMasteryRequirementTiers & ClassTiers.NonMonster) != ClassTiers.None;

    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
        => ClassTierFieldGenerator.Transform(source, profile, IsEnabled(profile.Settings), format, 74,
            LegacyClassDefaults.MasteryCosts, inclusiveMaximum: true,
            profile.Settings.ClassMasteryRequirementTiers & ClassTiers.NonMonster, "class.mastery-costs");
}
