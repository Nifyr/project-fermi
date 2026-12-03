using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;

public sealed class CharacterCapRandomizer
{
    private static readonly (int Minimum, int Maximum)[] DefaultRanges = [(48, 114), (30, 87), (30, 86), (39, 89), (33, 92), (35, 77), (36, 70), (35, 72), (35, 99)];
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        profile = profile.ResolveCapModes();
        if (!profile.Settings.RandomizeCharacterCaps && !profile.Settings.RandomizeEnemyCharacterCaps) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when character-cap randomization is enabled.");
        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(profile.Seed.Value, "caps");
        foreach (var character in CharacterPopulation.Select(profile.Settings.RandomizeCharacterCaps, profile.Settings.RandomizeEnemyCharacterCaps).Where(character => !LegacyUnitClassification.IsMonster(character)))
        {
            var random = rolls.ForSide(CharacterPopulation.IsAlliedCharacter(character));
            for (var stat = 0; stat < PersonDataLayout.CharacterCapOffsets.Count; stat++)
            {
                var range = DefaultRanges[stat];
                bytes[PersonDataLayout.CharacterCapPosition(character, PersonDataLayout.CharacterCapOffsets[stat])] = (byte)random.Next(range.Minimum, range.Maximum + 1);
            }
            bytes[PersonDataLayout.CharacterRecordPosition(character, PersonDataLayout.MovementCapOffset)] = CharacterCapRemover.RemovedCapValue;
        }
        return source with { Bytes = bytes };
    }
}
