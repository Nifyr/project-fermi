using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;

/// <summary>Conservative port of legacy crest generation: 60% primary and 10% secondary crest chance.</summary>
public sealed class CharacterCrestRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeCharacterCrests && !profile.Settings.RandomizeEnemyCharacterCrests) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when crest randomization is enabled.");
        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(profile.Seed.Value, "crests");
        foreach (var character in CharacterPopulation.Select(profile.Settings.RandomizeCharacterCrests, profile.Settings.RandomizeEnemyCharacterCrests))
        {
            var random = rolls.ForSide(CharacterPopulation.IsAlliedCharacter(character));
            var primary = random.Next(100) < 60 ? (byte)random.Next(PersonDataLayout.RandomizableCrestCount) : PersonDataLayout.NoCrest;
            var secondary = primary != PersonDataLayout.NoCrest && random.Next(100) < 10 ? (byte)random.Next(PersonDataLayout.RandomizableCrestCount) : PersonDataLayout.NoCrest;
            bytes[PersonDataLayout.CharacterPrimaryCrestPosition(character)] = primary;
            bytes[PersonDataLayout.CharacterSecondaryCrestPosition(character)] = secondary;
        }
        return source with { Bytes = bytes };
    }
}
