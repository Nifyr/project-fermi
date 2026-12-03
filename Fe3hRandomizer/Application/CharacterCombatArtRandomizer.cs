using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class CharacterCombatArtRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        var allies = profile.Settings.RandomizeCharacterCombatArts;
        var enemies = profile.Settings.RandomizeEnemyCharacterCombatArts;
        if (!allies && !enemies) return source;
        if (profile.Seed is null) throw new InvalidOperationException("Character combatarts randomization requires a numeric seed.");

        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(profile.Seed.Value, "combat-arts");
        foreach (var character in CharacterPopulation.SelectLearnedData(allies, enemies))
        {
            var random = rolls.ForSide(CharacterPopulation.IsAlliedLearnedRow(character));
            var strengths = LegacyAbilityPool.GetStrengths(bytes, character, skillCount: 5);
            if (strengths.Length == 0) continue;
            var count = random.Next(6);
            for (var slot = 0; slot < 10; slot++)
            {
                var skill = slot < count ? (byte)strengths[random.Next(strengths.Length)] : byte.MaxValue;
                bytes[PersonDataLayout.CombatArtPosition(character, slot)] = slot < count ? PickArt(skill, random) : (byte)0;
                bytes[PersonDataLayout.CombatArtPosition(character, 10 + slot)] = skill;
                bytes[PersonDataLayout.CombatArtPosition(character, 20 + slot)] = slot < count ? (byte)random.Next(1, 12) : (byte)0;
            }
        }
        return source with { Bytes = bytes };
    }

    internal static byte PickArt(int skill, Random random)
    {
        var pool = MapBattleCombatArtRandomizer.AvailableArts[skill];
        return (byte)pool[random.Next(pool.Length)];
    }
}
