using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes certification tier levels with the fixed legacy ranges.</summary>
public sealed class ClassTierRequirementRandomizer(ClassDataFormat format)
{
    internal static bool IsEnabled(RandomizerSettings settings) =>
        settings.RandomizeClassTierRequirements && (settings.CertificationLevelTiers & ClassTiers.Certification) != ClassTiers.None;

    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        var tiers = profile.Settings.CertificationLevelTiers & ClassTiers.Certification;
        if (!IsEnabled(profile.Settings)) return source;
        if (profile.Seed is null) throw new InvalidOperationException("Class tier requirement randomization requires a numeric seed.");
        if (!format.ValidateTierRequirementTable(source).IsValid) throw new InvalidOperationException("A valid class tier requirement table is required.");
        var bytes = (byte[])source.Bytes.Clone();
        Roll(ClassTiers.Beginner, "beginner", 1, 4, 7);
        Roll(ClassTiers.Intermediate, "intermediate", 2, 8, 13);
        Roll(ClassTiers.Advanced, "advanced", 3, 16, 25);
        Roll(ClassTiers.Master, "master", 4, 24, 37);
        return source with { Bytes = bytes };

        void Roll(ClassTiers tier, string scope, int row, int minimum, int maximumExclusive)
        {
            if ((tiers & tier) == 0) return;
            var random = RandomStreams.Create(profile.Seed.Value, "class.certification-levels", scope);
            bytes[ClassDataLayout.TierRequirementPosition(row)] = (byte)random.Next(minimum, maximumExclusive);
        }
    }
}
