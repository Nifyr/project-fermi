using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

[Flags]
public enum ReasonSpellSchools : byte
{
    None = 0,
    Black = 1,
    Dark = 2
}

/// <summary>Generates proficiency-aware Reason and Faith learnsets using the fixed legacy defaults.</summary>
public sealed class CharacterSpellRandomizer
{
    private static readonly byte[][] BlackSpells = [[0, 3, 6, 9], [], [1, 4, 7, 11], [2, 5, 8, 10, 12], [13], []];
    private static readonly byte[][] FaithSpells = [[24, 28], [], [25, 26, 29, 33, 34], [30, 35, 36, 37], [27, 31], []];
    private static readonly byte[][] DarkSpells = [[14, 15, 16], [], [17, 18, 19], [20], [21, 22, 23], []];

    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile) =>
        Transform(source, profile, out _);

    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile, out ReasonSpellSchools[] reasonSchools)
    {
        reasonSchools = new ReasonSpellSchools[PersonDataLayout.CharacterLearnedDataRecordCount];
        if (!profile.Settings.RandomizeCharacterSpells && !profile.Settings.RandomizeEnemyCharacterSpells) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when character spells are randomized.");

        var bytes = (byte[])source.Bytes.Clone();
        var spellRolls = RandomStreams.ForCharacters(profile.Seed.Value, "spells");
        var talentRewardRolls = RandomStreams.ForCharacters(profile.Seed.Value, "reason-talent-rewards");
        foreach (var character in CharacterPopulation.SelectLearnedData(profile.Settings.RandomizeCharacterSpells, profile.Settings.RandomizeEnemyCharacterSpells))
        {
            var allied = CharacterPopulation.IsAlliedLearnedRow(character);
            var random = spellRolls.ForSide(allied);
            var strengths = LegacyAbilityPool.GetStrengthsWithGeneratedTalent(bytes, character, profile.Settings);
            var reasonProficient = strengths.Contains(5);
            var faithProficient = strengths.Contains(6);
            var reasonCount = reasonProficient ? random.Next(4, 6) : random.Next(2, 5);
            var faithCount = faithProficient ? 5 : random.Next(3, 6);

            var hasBlack = true;
            var hasDark = false;
            if (reasonProficient && random.Next(4) == 0)
            {
                hasBlack = random.Next(4) == 0;
                hasDark = true;
            }
            else if (!reasonProficient && random.Next(20) == 0) hasDark = true;

            var schools = (hasBlack ? ReasonSpellSchools.Black : ReasonSpellSchools.None)
                | (hasDark ? ReasonSpellSchools.Dark : ReasonSpellSchools.None);
            reasonSchools[character] = schools;
            foreach (var talent in LegacyAbilityPool.GetGeneratedTalentRecords(bytes, character, profile.Settings))
                if (bytes[talent + 3] == 5)
                    bytes[talent + 5] = LegacyAbilityPool.PickForSkill(5, talentRewardRolls.ForSide(allied), schools, useGenericWithoutReason: true);

            var firstAtD = allied ? profile.Settings.EnsureAlliedSpellsAtD : profile.Settings.EnsureEnemySpellsAtD;
            var reason = GenerateUniqueList(reasonCount, random, firstAtD, rank => SelectReasonSpell(rank, hasBlack, hasDark, random));
            var faith = GenerateUniqueList(faithCount, random, firstAtD, rank => SelectSpell(FaithSpells, rank, random));
            for (var slot = 0; slot < 5; slot++)
            {
                bytes[PersonDataLayout.SpellPosition(character, slot)] = slot < faith.Count ? faith[slot].Rank : (byte)0;
                bytes[PersonDataLayout.SpellPosition(character, 5 + slot)] = slot < reason.Count ? reason[slot].Spell : byte.MaxValue;
                bytes[PersonDataLayout.SpellPosition(character, 10 + slot)] = slot < faith.Count ? faith[slot].Spell : byte.MaxValue;
                bytes[PersonDataLayout.SpellPosition(character, 15 + slot)] = slot < reason.Count ? reason[slot].Rank : (byte)0;
            }
        }
        return source with { Bytes = bytes };
    }

    private static List<(byte Spell, byte Rank)> GenerateUniqueList(int count, Random random, bool firstAtD, Func<byte, byte> selector)
    {
        var result = new List<(byte Spell, byte Rank)>(count);
        while (result.Count < count)
        {
            var rank = (byte)(firstAtD && result.Count == 0 ? 2 : random.Next(2, 10));
            var spell = selector(rank);
            if (result.All(item => item.Spell != spell)) result.Add((spell, rank));
        }
        return result;
    }

    private static byte SelectReasonSpell(byte rank, bool hasBlack, bool hasDark, Random random)
    {
        var pool = !hasBlack ? DarkSpells : !hasDark ? BlackSpells : random.Next(2) == 0 ? BlackSpells : DarkSpells;
        return SelectSpell(pool, rank, random);
    }

    private static byte SelectSpell(IReadOnlyList<byte[]> spells, byte rank, Random random)
    {
        var tier = rank / 2;
        while (tier > 0 && spells[tier].Length == 0) tier--;
        var pool = spells[tier];
        return pool[random.Next(pool.Length)];
    }
}
