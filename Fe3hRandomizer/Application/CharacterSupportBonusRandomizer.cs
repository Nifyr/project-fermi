using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes linked-attack support bonuses using the legacy default ranges.</summary>
public sealed class CharacterSupportBonusRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        var settings = profile.Settings;
        if (!settings.RandomizeCharacterSupportBonuses && !settings.RandomizeEnemyCharacterSupportBonuses && !settings.RandomizeSpecialCharacterSupportBonuses) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when support bonuses are randomized.");
        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(profile.Seed.Value, "support-bonuses");
        var extraRolls = RandomStreams.ForCharacters(profile.Seed.Value, "support-extra-bonuses");
        foreach (var character in CharacterPopulation.SelectLearnedData(settings.RandomizeCharacterSupportBonuses, settings.RandomizeEnemyCharacterSupportBonuses))
        {
            var allied = CharacterPopulation.IsAlliedLearnedRow(character);
            var random = rolls.ForSide(allied);
            WriteIncreasing(bytes, random, 2, 6, offset => PersonDataLayout.SupportBonusPosition(character, 10 + offset));
            WriteIncreasing(bytes, random, 2, 6, offset => PersonDataLayout.SupportBonusPosition(character, 15 + offset));
            if (settings.IncludeSupportMightAndCritAvoid)
            {
                var extraRandom = extraRolls.ForSide(allied);
                WriteIncreasing(bytes, extraRandom, 2, 6, offset => PersonDataLayout.SupportBonusPosition(character, offset));
                WriteIncreasing(bytes, extraRandom, 0, 3, offset => PersonDataLayout.SupportBonusPosition(character, 20 + offset));
            }
        }
        if (settings.RandomizeSpecialCharacterSupportBonuses)
        {
            var specialRandom = RandomStreams.Create(profile.Seed.Value, "character.support-special-bonuses");
            var specialExtraRandom = RandomStreams.Create(profile.Seed.Value, "character.support-special-extra-bonuses");
            for (var character = 0; character < PersonDataLayout.SpecialSupportBonusRecordCount; character++)
            {
                WriteIncreasing(bytes, specialRandom, 3, 6, offset => PersonDataLayout.SpecialSupportBonusPosition(character, 14 + offset));
                WriteIncreasing(bytes, specialRandom, 3, 6, offset => PersonDataLayout.SpecialSupportBonusPosition(character, 19 + offset));
                WriteIncreasing(bytes, specialRandom, 1, 3, offset => PersonDataLayout.SpecialSupportBonusPosition(character, 24 + offset));
                if (settings.IncludeSupportMightAndCritAvoid)
                    WriteIncreasing(bytes, specialExtraRandom, 3, 6, offset => PersonDataLayout.SpecialSupportBonusPosition(character, 4 + offset));
            }
        }
        return source with { Bytes = bytes };
    }

    private static void WriteIncreasing(byte[] bytes, Random random, int minimum, int maximumExclusive, Func<int, int> position)
    {
        var value = random.Next(minimum, maximumExclusive);
        for (var rank = 0; rank < 5; rank++) { if (rank > 0) value += random.Next(minimum, maximumExclusive); bytes[position(rank)] = (byte)value; }
    }
}
