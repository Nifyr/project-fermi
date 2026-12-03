using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class CharacterSkillRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile, ReadOnlySpan<ReasonSpellSchools> reasonSchools = default)
    {
        var allies = profile.Settings.RandomizeCharacterSkills;
        var enemies = profile.Settings.RandomizeEnemyCharacterSkills;
        if (!allies && !enemies) return source;
        if (profile.Seed is null) throw new InvalidOperationException("Character skills randomization requires a numeric seed.");

        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(profile.Seed.Value, "skill-abilities");
        foreach (var character in CharacterPopulation.SelectLearnedData(allies, enemies))
        {
            var strengths = LegacyAbilityPool.GetStrengthsWithGeneratedTalent(bytes, character, profile.Settings);
            var allied = CharacterPopulation.IsAlliedLearnedRow(character);
            var random = rolls.ForSide(allied);
            var schools = reasonSchools.IsEmpty ? ReasonSpellSchools.None : reasonSchools[character];
            var preserveGeneric = allied
                ? profile.Settings.PreserveAlliedGenericAbilitySlots : profile.Settings.PreserveEnemyGenericAbilitySlots;
            var genericSlots = preserveGeneric ? 3 : 0;
            var count = genericSlots + (strengths.Length == 0 ? 0 : random.Next(5));
            for (var slot = 0; slot < 20; slot++)
            {
                var skill = slot < genericSlots ? (byte)(slot == 0 ? 7 : 5)
                    : slot < count ? (byte)strengths[random.Next(strengths.Length)] : byte.MaxValue;
                bytes[PersonDataLayout.SkillPosition(character, slot)] = skill;
                bytes[PersonDataLayout.SkillPosition(character, 22 + slot)] = slot < count
                    ? LegacyAbilityPool.PickForSkill(skill, random, schools) : byte.MaxValue;
                bytes[PersonDataLayout.SkillPosition(character, 42 + slot)] = slot < genericSlots ? (byte)(slot == 0 ? 4 : slot + 9)
                    : slot < count ? (byte)random.Next(1, 12) : (byte)0;
            }
        }
        return source with { Bytes = bytes };
    }
}
