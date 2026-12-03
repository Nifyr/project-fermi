using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class CharacterPersonalAbilityRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile, ReadOnlySpan<ReasonSpellSchools> reasonSchools = default)
    {
        var allies = profile.Settings.RandomizeCharacterPersonalAbilities;
        var enemies = profile.Settings.RandomizeEnemyCharacterPersonalAbilities;
        if (!allies && !enemies) return source;
        if (profile.Seed is null) throw new InvalidOperationException("Character personal-ability randomization requires a numeric seed.");

        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(profile.Seed.Value, "personal-abilities");
        foreach (var character in CharacterPopulation.SelectLearnedData(allies, enemies))
        {
            var random = rolls.ForSide(CharacterPopulation.IsAlliedLearnedRow(character));
            var schools = reasonSchools.IsEmpty ? ReasonSpellSchools.None : reasonSchools[character];
            var pool = LegacyAbilityPool.ForPersonalAbility(bytes, character, profile.Settings, random, schools);
            var hasPostTimeskipAbility = random.Next(100) < 10;
            bytes[PersonDataLayout.SkillPosition(character, 20)] = pool[random.Next(pool.Length)];
            bytes[PersonDataLayout.SkillPosition(character, 21)] = hasPostTimeskipAbility ? pool[random.Next(pool.Length)] : byte.MaxValue;
        }
        return source with { Bytes = bytes };
    }
}
