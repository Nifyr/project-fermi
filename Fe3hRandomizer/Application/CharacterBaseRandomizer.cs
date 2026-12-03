using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Pure, seeded transformation for the nine non-movement character base-stat bytes.</summary>
public sealed class CharacterBaseRandomizer
{
    // Legacy defaults, ordered HP, Str, Mag, Dex, Spd, Lck, Def, Res, Cha.
    private static readonly (int Minimum, int Maximum)[] DefaultRanges = [(22, 30), (4, 13), (2, 12), (4, 9), (5, 10), (3, 8), (3, 8), (1, 10), (3, 10)];

    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(profile);
        if (!profile.Settings.RandomizeCharacterBases && !profile.Settings.RandomizeEnemyCharacterBases) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when character-base randomization is enabled.");

        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(profile.Seed.Value, "bases");
        foreach (var characterIndex in CharacterPopulation.Select(profile.Settings.RandomizeCharacterBases, profile.Settings.RandomizeEnemyCharacterBases))
        {
            if (LegacyUnitClassification.IsMonster(characterIndex)) continue;
            var random = rolls.ForSide(CharacterPopulation.IsAlliedCharacter(characterIndex));
            for (var statIndex = 0; statIndex < PersonDataLayout.CharacterBaseOffsets.Count; statIndex++)
            {
                var range = DefaultRanges[statIndex];
                bytes[PersonDataLayout.CharacterBasePosition(characterIndex, PersonDataLayout.CharacterBaseOffsets[statIndex])] = (byte)random.Next(range.Minimum, range.Maximum + 1);
            }
        }
        return source with { Bytes = bytes };
    }
}
