using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Generates character strengths and weaknesses using the fixed legacy counts.</summary>
public sealed class CharacterProficiencyRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeCharacterProficiencies && !profile.Settings.RandomizeEnemyCharacterProficiencies) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when character proficiencies are randomized.");

        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(profile.Seed.Value, "proficiencies");
        foreach (var character in CharacterPopulation.SelectLearnedData(profile.Settings.RandomizeCharacterProficiencies, profile.Settings.RandomizeEnemyCharacterProficiencies))
        {
            var random = rolls.ForSide(CharacterPopulation.IsAlliedLearnedRow(character));
            var strengths = random.Next(2, 6);
            var weaknesses = random.Next(5);
            if (character < 2) weaknesses = 0;

            var skills = new byte[11];
            Array.Fill(skills, (byte)2);
            var firstStrength = random.Next(7);
            skills[firstStrength] = 3;
            var remaining = Enumerable.Range(0, skills.Length).Where(skill => skill != firstStrength).ToArray();
            RandomStreams.Shuffle(random, remaining.AsSpan());
            for (var i = 0; i < strengths - 1; i++) skills[remaining[i]] = 3;
            for (var i = strengths - 1; i < strengths - 1 + weaknesses; i++) skills[remaining[i]] = 1;
            for (var skill = 0; skill < skills.Length; skill++)
                bytes[PersonDataLayout.ProficiencyPosition(character, PersonDataLayout.ProficiencyOffsets[skill])] = skills[skill];
        }
        return source with { Bytes = bytes };
    }
}
