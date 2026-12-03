using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Assigns same-tier starting classes and matches learned-data classes to proficiencies.</summary>
public sealed class CharacterStartingClassRandomizer(ClassDataFormat classDataFormat)
{
    public PersonDataDocument Transform(PersonDataDocument source, ClassDataDocument classData, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeCharacterStartingClasses && !profile.Settings.RandomizeEnemyCharacterStartingClasses && !profile.Settings.RandomizeCharacterClassProgression && !profile.Settings.RandomizeEnemyCharacterClassProgression) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when character starting classes are randomized.");

        var selection = new LegacyClassSelection(classDataFormat, classData);
        var bytes = (byte[])source.Bytes.Clone();
        var startingClassRolls = RandomStreams.ForCharacters(profile.Seed.Value, "starting-classes");
        var progressionRolls = RandomStreams.ForCharacters(profile.Seed.Value, "class-progression");

        foreach (var personIndex in CharacterPopulation.Select(profile.Settings.RandomizeCharacterStartingClasses,
            profile.Settings.RandomizeEnemyCharacterStartingClasses))
        {
            if (LegacyUnitClassification.IsMonster(personIndex)) continue;
            var random = startingClassRolls.ForSide(CharacterPopulation.IsAlliedCharacter(personIndex));
            var selected = selection.PickTierClass(LegacyUnitClassification.GetTier(personIndex), random);
            if (selected != byte.MaxValue) bytes[PersonDataLayout.StartingClassPosition(personIndex)] = selected;
        }

        foreach (var characterIndex in CharacterPopulation.SelectLearnedData(
            profile.Settings.RandomizeCharacterStartingClasses || profile.Settings.RandomizeCharacterClassProgression,
            profile.Settings.RandomizeEnemyCharacterStartingClasses || profile.Settings.RandomizeEnemyCharacterClassProgression))
        {
            var allied = CharacterPopulation.IsAlliedLearnedRow(characterIndex);
            var randomizeStartingClass = allied ? profile.Settings.RandomizeCharacterStartingClasses : profile.Settings.RandomizeEnemyCharacterStartingClasses;
            var randomizeProgression = allied ? profile.Settings.RandomizeCharacterClassProgression : profile.Settings.RandomizeEnemyCharacterClassProgression;
            var personIndex = CharacterPopulation.GetCharacterIndex(characterIndex);
            var currentClass = bytes[PersonDataLayout.StartingClassPosition(personIndex)];
            var tier = LegacyUnitClassification.GetTier(personIndex);

            var proficiencies = PersonDataLayout.ProficiencyOffsets
                .Select(offset => bytes[PersonDataLayout.ProficiencyPosition(characterIndex, offset)])
                .ToArray();
            if (randomizeStartingClass)
            {
                var random = startingClassRolls.ForSide(allied);
                var selected = tier is >= 1 and <= 3 ? selection.PickBestClass(tier, proficiencies, random) : currentClass;
                if (selected == byte.MaxValue) selected = currentClass;
                if (selected < ClassDataLayout.ClassRecordCount)
                {
                    bytes[PersonDataLayout.StartingClassPosition(personIndex)] = selected;
                    bytes[PersonDataLayout.PreTimeSkipClassPosition(characterIndex)] = selected;
                }
            }
            if (randomizeProgression)
            {
                var preCount = tier switch { 1 or 2 or 3 => tier, 6 => 3, _ => 0 };
                var postCount = tier switch { 0 => 3, 1 or 2 or 3 => 1, _ => 0 };
                WriteProgression(PersonDataLayout.PreCertifiedClassOffsets, preCount, firstTier: 0);
                WriteProgression(PersonDataLayout.PostTimeSkipClassOffsets, postCount, firstTier: tier == 0 ? 1 : tier);
            }

            void WriteProgression(IReadOnlyList<int> offsets, int count, int firstTier)
            {
                var random = progressionRolls.ForSide(allied);
                for (var slot = 0; slot < offsets.Count; slot++)
                    bytes[PersonDataLayout.CertifiedClassPosition(characterIndex, offsets[slot])] =
                        slot < count ? selection.PickBestClass(firstTier + slot, proficiencies, random) : byte.MaxValue;
            }
        }

        return source with { Bytes = bytes };
    }
}
