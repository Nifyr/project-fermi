using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;

public sealed class CharacterStartingRankRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile, ClassDataDocument? classData = null)
    {
        if (!profile.Settings.RandomizeCharacterStartingRanks && !profile.Settings.RandomizeEnemyCharacterStartingRanks) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when starting-rank randomization is enabled.");
        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(profile.Seed.Value, "starting-ranks");
        var certifications = classData is null ? null : new ClassDataFormat().DescribeCertifications(classData);
        foreach (var entry in CharacterPopulation.SelectLearnedData(profile.Settings.RandomizeCharacterStartingRanks, profile.Settings.RandomizeEnemyCharacterStartingRanks))
        {
            var random = rolls.ForSide(CharacterPopulation.IsAlliedLearnedRow(entry));
            var characterIndex = CharacterPopulation.GetCharacterIndex(entry);
            var tier = LegacyUnitClassification.GetTier(characterIndex);
            var startingClass = bytes[PersonDataLayout.StartingClassPosition(characterIndex)];
            var intermediateClass = bytes[PersonDataLayout.CertifiedClassPosition(entry, PersonDataLayout.PreCertifiedClassOffsets[2])];
            for (var skill = 0; skill < PersonDataLayout.StartingRankOffsets.Count; skill++)
            {
                var strength = bytes[PersonDataLayout.ProficiencyPosition(entry, PersonDataLayout.ProficiencyOffsets[skill])] == 3;
                var magic = skill is 5 or 6;
                var rank = (tier, strength) switch
                {
                    (0 or 1, true) => random.Next(magic ? 2 : 0, 4),
                    (2, true) => random.Next(magic ? 2 : 1, 5),
                    (3, true) => random.Next(2, 7),
                    (6, true) => random.Next(3, 9),
                    (2, false) when random.Next(10) == 0 => 2,
                    (3, false) when random.Next(10) == 0 => random.Next(2, 5),
                    (6, false) when random.Next(10) == 0 => 4,
                    _ => 0
                };
                if (tier is 2 or 3) rank = Math.Max(rank, RequiredRank(startingClass, skill));
                if (tier is 3 or 6) rank = Math.Max(rank, RequiredRank(intermediateClass, skill));
                bytes[PersonDataLayout.StartingRankPosition(entry, PersonDataLayout.StartingRankOffsets[skill])] = (byte)rank;
            }
        }
        return source with { Bytes = bytes };

        byte RequiredRank(int index, int skill) =>
            certifications is not null && index < certifications.Count ? certifications[index].RequiredRanks[skill] : (byte)0;
    }
}
