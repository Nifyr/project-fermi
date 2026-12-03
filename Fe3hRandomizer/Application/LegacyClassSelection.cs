using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

internal sealed class LegacyClassSelection
{
    private readonly IReadOnlyList<ClassCertification> certifications;
    private readonly Dictionary<int, int[]> classesByTier;
    private readonly Dictionary<int, int[]> matchingClassesByTier;

    public LegacyClassSelection(ClassDataFormat format, ClassDataDocument document)
    {
        certifications = format.DescribeCertifications(document);
        classesByTier = format.Describe(document)
            .Where(record => record.IsSupportedForRandomization && !record.IsMonster && record.TierCode <= 6)
            .GroupBy(record => record.TierCode == 5 ? 3 : (int)record.TierCode)
            .ToDictionary(group => group.Key, group => group.Select(record => record.Index).ToArray());
        matchingClassesByTier = classesByTier.ToDictionary(
            pair => pair.Key, pair => pair.Value.Where(index => certifications[index].MatchingEligibility == 1).ToArray());
    }

    public byte PickTierClass(int tier, Random random) =>
        classesByTier.TryGetValue(tier, out var pool) ? (byte)pool[random.Next(pool.Length)] : byte.MaxValue;

    public byte PickBestClass(int tier, IReadOnlyList<byte> proficiencies, Random random)
    {
        if (tier == 0) return PickTierClass(tier, random);
        if (!matchingClassesByTier.TryGetValue(tier, out var pool) || pool.Length == 0) return byte.MaxValue;

        var scores = pool.Select(index => CompatibilityScore(proficiencies, certifications[index].RequiredRanks)).ToArray();
        var maximum = scores.Max();
        var best = pool.Where((_, index) => scores[index] == maximum).ToArray();
        return (byte)best[random.Next(best.Length)];
    }

    private static int CompatibilityScore(IReadOnlyList<byte> proficiencies, IReadOnlyList<byte> requiredRanks)
    {
        var averageRequirement = requiredRanks.Average(value => (int)value);
        if (averageRequirement == 0) return 0;
        var score = 0d;
        for (var index = 0; index < requiredRanks.Count; index++)
            score += proficiencies[index] * requiredRanks[index] / averageRequirement;
        return (int)score;
    }
}
