using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Pure, seeded transformation for the characterized character-growth bytes.</summary>
public sealed class CharacterGrowthRandomizer
{
    // HP, Str, Mag, Dex, Spd, Lck, Def, Res, Cha. Legacy draws exclude the upper bound before rounding.
    private static readonly (int Min, int Max)[] DefaultRanges =
        [(20, 65), (15, 60), (15, 60), (25, 60), (15, 65), (15, 55), (10, 50), (10, 50), (15, 60)];

    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(profile);
        if (!profile.Settings.RandomizeCharacterGrowths && !profile.Settings.RandomizeEnemyCharacterGrowths) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when character-growth randomization is enabled.");
        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(profile.Seed.Value, "growths");
        foreach (var characterIndex in CharacterPopulation.Select(profile.Settings.RandomizeCharacterGrowths, profile.Settings.RandomizeEnemyCharacterGrowths))
        {
            if (LegacyUnitClassification.IsMonster(characterIndex)) continue;
            var random = rolls.ForSide(CharacterPopulation.IsAlliedCharacter(characterIndex));
            for (var stat = 0; stat < DefaultRanges.Length; stat++)
            {
                var (min, max) = DefaultRanges[stat];
                var growth = (byte)(Math.Round(random.Next(min, max) / 5.0) * 5);
                bytes[PersonDataLayout.CharacterGrowthPosition(characterIndex, PersonDataLayout.CharacterGrowthOffsets[stat])] = growth;
            }
        }
        return source with { Bytes = bytes };
    }
}
