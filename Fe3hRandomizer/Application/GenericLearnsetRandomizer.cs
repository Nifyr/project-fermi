using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;
public sealed class GenericLearnsetRandomizer
{
    private const int CRank = 4;
    private static readonly int[] CRankAbilitySkills = [3, 8, 9];

    // Each entry identifies the fields populated at a given rank in the legacy matching mode.
    private static readonly (int Rank, int[] Skills)[] AbilitySlots =
    [
        (1, [0, 1, 2, 3, 4, 5, 6, 7]),
        (3, [0, 1, 2, 3, 4, 5, 6, 7]),
        (CRank, CRankAbilitySkills),
        (5, [0, 1, 2, 3, 4, 5, 6, 7]),
        (6, [0, 1, 2, 7, 10]),
        (7, [0, 1, 2, 3, 4, 5, 6, 7]),
        (9, [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10]),
        (10, [0, 1, 2, 3, 4, 6]),
        (11, [0, 1, 2, 3, 4, 6, 7, 8, 9, 10])
    ];

    private static readonly (int Rank, int Field, int WeaponType)[] ArtSlots =
    [
        (2, 0, 0), (2, 1, 1), (2, 2, 2), (2, 3, 3), (2, 4, 4),
        (4, 0, 0), (4, 1, 1), (4, 2, 2), (4, 4, 4),
        (6, 4, 4), (6, 8, 5)
    ];

    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        var randomizeAbilities = profile.Settings.RandomizeGenericAbilities;
        var randomizeCombatArts = profile.Settings.RandomizeGenericCombatArts;
        if (!randomizeAbilities && !randomizeCombatArts) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when generic learnsets are randomized.");
        var bytes = (byte[])source.Bytes.Clone();
        var abilityRandom = RandomStreams.Create(profile.Seed.Value, "character.generic-abilities");
        var cRankRandom = RandomStreams.Create(profile.Seed.Value, "character.generic-c-rank-abilities");
        if (randomizeAbilities)
        {
            foreach (var (rank, skills) in AbilitySlots)
                RollAbilities(rank, skills);
        }
        if (randomizeCombatArts)
        {
            var random = RandomStreams.Create(profile.Seed.Value, "character.generic-combat-arts");
            foreach (var (rank, field, type) in ArtSlots)
                bytes[PersonDataLayout.GenericLearnsetPosition(rank, field)] = CharacterCombatArtRandomizer.PickArt(type, random);

            // The legacy matching rules also roll these abilities for combat arts alone.
            if (!randomizeAbilities) RollAbilities(CRank, CRankAbilitySkills);
        }
        return source with { Bytes = bytes };

        void RollAbilities(int rank, int[] skills)
        {
            var random = rank == CRank ? cRankRandom : abilityRandom;
            foreach (var skill in skills)
            {
                var prowessSlot = rank is 1 or 3 or 5 or 7 || (rank == 9 && skill < 8);
                // Preservation changes which values are written while keeping subsequent rolls stable.
                var ability = LegacyAbilityPool.PickGenericLearnsetAbility(skill, random);
                if (profile.Settings.PreserveProwessAbilities && prowessSlot) continue;
                bytes[PersonDataLayout.GenericLearnsetPosition(rank, 11 + skill)] = ability;
            }
        }
    }
}
