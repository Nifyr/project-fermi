using System.Globalization;
using Fe3hRandomizer.Models;
using static Fe3hRandomizer.Application.SpoilerNames;

namespace Fe3hRandomizer.Application;

internal static class SpoilerPresentation
{
    private static readonly string[] ClassTypes = ["Infantry", "Heavy Armor", "Cavalry", "Flying", "Dragon", "Monster"];
    private static readonly string[] GambitMovement = ["None", "Shove", "Draw Back", "Swap", "Reposition"];
    private static readonly string[] GambitAreas =
        ["None", "1-tile radius", "2-tile forward radius", "1 × 2", "", "2-tile radius", "1 × 4", "3 × 1", "5 × 2", "", "", "", "3 × 2", "1 × 3", "Unlimited"];

    public static object CharacterRow(CharacterSpoiler row)
    {
        var original = Character(row.Index);
        return new
        {
            row.Name,
            OriginalName = row.Name == original ? null : original,
            GrowthRates = WithLabels(Stats, row.Growths),
            BaseStats = WithLabels(Stats, row.Bases),
            StatCaps = WithLabels(Stats, row.Caps),
            row.MovementBase,
            row.MovementCap,
            StartingClass = Class(row.StartingClass),
            PrimaryCrest = Optional("crestNames", row.PrimaryCrestId, "Crest"),
            SecondaryCrest = Optional("crestNames", row.SecondaryCrestId, "Crest"),
            Birthday = row.Birthday is { } birthday
                ? FormattableString.Invariant($"{CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(birthday.Month)} {birthday.Day}")
                : null,
            FacultyTrainingSkills = row.FacultyTrainingSkillIds.Select(Skill),
            SeminarSkills = row.SeminarSkillIds.Select(Skill),
            DefaultStudyGoal = row.DefaultStudyGoal is { } goal ? new[] { Skill(goal.FirstSkillId), Skill(goal.SecondSkillId) } : null,
            PreTimeskipClass = Class(row.PreTimeSkipClassId),
            PreCertifiedClasses = row.PreCertifiedClassIds.Select(id => Class(id)),
            PostTimeskipClasses = row.PostTimeSkipClassIds.Select(id => Class(id)),
            PersonalAbility = Ability(row.PersonalAbilityId),
            PostTimeskipPersonalAbility = Ability(row.PostTimeSkipPersonalAbilityId),
            StartingRanks = WithLabels(Skills, row.StartingRanks.Select(value => Rank(value)).ToArray()),
            Proficiencies = WithLabels(Skills, row.Proficiencies.Select(value => value switch
            {
                1 => "Weakness",
                2 => "Neutral",
                3 => "Strength",
                _ => "Unspecified"
            }).ToArray()),
            BuddingTalents = row.BuddingTalents.Select(talent => new
            {
                Skill = Skill(talent.Skill), talent.LessonsRequired, CombatArt = Art(talent.CombatArtId), Ability = Ability(talent.AbilityId)
            }),
            ReasonSpells = row.ReasonSpells.Select(SpellRow),
            FaithSpells = row.FaithSpells.Select(SpellRow),
            LearnedAbilities = row.LearnedAbilities.Select(ability => new
            {
                Ability = Ability(ability.AbilityId), Skill = Skill(ability.Skill), Rank = Rank(ability.Rank)
            }),
            LearnedCombatArts = row.LearnedCombatArts.Select(art => new
            {
                CombatArt = Art(art.CombatArtId), Skill = Skill(art.Skill), Rank = Rank(art.Rank)
            })
        };
    }

    public static object ClassRow(ClassSpoiler row) => new
    {
        Name = Class(row.Index),
        Tier = Label(Tiers, row.Tier, "class tier"),
        GrowthModifiers = WithLabels(Stats, row.GrowthModifiers),
        BaseStats = WithLabels(Stats, row.BaseStats),
        EnemyGrowthModifiers = WithLabels(Stats, row.EnemyGrowthModifiers),
        StatBoosts = WithLabels(Stats, row.StatBoosts),
        row.MovementBoost,
        MountBoosts = WithLabels(Stats.Skip(1).ToArray(), row.MountBoosts),
        CertificationSkillRanks = WithLabels(Skills, row.CertificationSkillRanks
            .Select(value => value == 0 ? null : Rank(value)).ToArray()).Where(rank => rank.Value is not null)
            .ToDictionary(rank => rank.Key, rank => rank.Value),
        ProficiencyBonuses = WithLabels(Skills, row.Proficiencies),
        ClassTypes = Flags(ClassTypes, row.TypingFlags),
        MovementType = Label(MovementTypes, row.MovementType, "movement type"),
        DismountedMovementType = Label(MovementTypes, row.DismountedMovementType, "movement type"),
        CertificationItem = Optional("itemNames", row.CertificationItemId, "item"),
        PrimaryWeaponType = Label(WeaponTypes, row.PrimaryWeaponType, "weapon type"),
        SecondaryWeaponType = row.SecondaryWeaponType is byte weapon ? Label(WeaponTypes, weapon, "weapon type") : null,
        DefaultSpells = row.DefaultSpellIds.Select(Spell),
        row.MasteryExperienceRequired,
        row.ExperienceYield,
        MasteryAbility = Ability(row.MasteryAbilityId),
        MasteryCombatArt = Art(row.MasteryCombatArtId),
        ClassAbilities = row.ClassAbilityIds.Select(id => Ability(id)),
        EquippedAbilitySets = row.DefaultEquippedAbilitySets.Select(set => set.Select(id => Ability(id)))
    };

    public static object GenericRow(GenericLearnset row) => new
    {
        Rank = Rank(row.RankIndex),
        CombatArts = WithLabels(Skills, row.CombatArtIds.Select(id => Art(id)).ToArray()),
        Abilities = WithLabels(Skills, row.AbilityIds.Select(id => Ability(id)).ToArray())
    };

    public static object Items(ItemSpoilerData items) => new
    {
        Weapons = items.Weapons.Select(row => AttackRow(row, Name("weaponNames", row.Index, "weapon"))),
        Spells = items.Spells.Select(row => AttackRow(row, Spell(row.Index)!)),
        Turrets = items.Turrets.Select(row => AttackRow(row, Label(Artillery, row.Index, "artillery"))),
        StaggeringBlows = items.StaggeringBlows.Select(row => AttackRow(row, Name("blowNames", row.Index, "staggering blow"))),
        Gambits = items.Gambits.Select(row => new
        {
            Name = Name("gambitNames", row.Index, "gambit"),
            row.Might, row.Hit, row.Uses, row.MinimumRange, row.MaximumRange,
            StatusEffect = Status(row.StatusEffect),
            EffectiveAgainst = Flags(ClassTypes, row.Effectiveness),
            MovementEffect = Label(GambitMovement, row.MovementEffect, "movement effect"),
            AreaOfEffect = Label(GambitAreas, row.AreaOfEffect, "area")
        }),
        CombatArts = items.CombatArts.Select(row => new
        {
            Name = Art(row.Index),
            row.Might, row.Hit, row.Crit, row.Avoid, row.DurabilityCost, row.MinimumRange, row.MaximumRange,
            SpecialEffect = row.Effect == 0 ? null : Name("caEffectNames", row.Effect, "effect"),
            EffectiveAgainst = Flags(ClassTypes, row.Effectiveness)
        }),
        Battalions = items.Battalions.Select(row => new
        {
            Name = Name("battalionNames", row.Index, "battalion"),
            Gambit = Optional("gambitNames", row.GambitId, "gambit"),
            row.Endurance, row.BaseMagic, row.BasePhysical, row.BaseHit, row.BaseCrit, row.BaseAvoid,
            row.BaseProtection, row.BaseResilience, row.BonusGrowths, row.StatBoosts
        })
    };

    public static object World(WorldSpoilerData world, IReadOnlyDictionary<int, string> names) => new
    {
        RecruitmentRequirements = world.RecruitmentRequirements.Select(row => new
        {
            Character = DisplayName(names, row.CharacterIndex),
            Stat = row.Stat is int stat ? Label(RequirementStats, stat, "stat") : null,
            row.StatAmount,
            Skill = row.Skill is int skill ? Skill(skill) : null,
            SkillRank = row.SkillRank is int rank ? Rank(rank) : null
        }),
        FishingRewards = world.FishingRewards.Select(row => new
        {
            Bait = Name("miscItemNames", row.Row, "bait"),
            Rewards = row.Rewards.Select(reward => Item(reward.ItemId))
        }),
        GardeningRewards = world.GardeningRewards.Select(row => new
        {
            Seeds = Name("miscItemNames", row.Row + 32, "seeds"),
            Rewards = row.Rewards.Select(reward => Item(reward.ItemId))
        }),
        ProfessorLevels = world.ProfessorLevels.Select(row => new
        {
            Rank = Rank(row.Level), row.LectureExperience, row.ExperienceRequired, row.MonthlyFunds,
            row.LecturePoints, row.BattlePoints, row.Adjutants, row.ActivityPoints, row.MasterClassesUnlocked
        }),
        GiftPreferences = world.GiftPreferences.Select(row => new
        {
            Character = DisplayName(names, row.CharacterIndex),
            FavoriteGift = Optional("giftNames", row.FavoriteGiftId, "gift"),
            LikedGifts = row.LikedGiftIds.Select(id => Name("giftNames", id, "gift")),
            DislikedGifts = row.DislikedGiftIds.Select(id => Name("giftNames", id, "gift"))
        }),
        GiftRecipients = world.GiftRecipients.Select(row => new
        {
            Gift = Name("giftNames", row.GiftId, "gift"),
            LikedBy = row.LikedBy.Select(index => DisplayName(names, index)),
            DislikedBy = row.DislikedBy.Select(index => DisplayName(names, index))
        }),
        SaintStatues = world.SaintStatues.Select(row => new
        {
            Statue = Label(StatueNames, row.Statue, "statue"), row.Level, row.RenownCost, row.ExtraDivinePulses,
            row.MasteryExperienceBonus, row.ExperienceBonusPercentage,
            StatCapIncreases = WithLabels(RequirementStats, row.StatCapIncreases),
            SkillExperienceBonuses = WithLabels(Skills, row.SkillExperienceBonuses)
        }),
        MapChests = world.MapChests.Select(row => new
        {
            Map = Map(row), Route = row.Route + 1, Chest = row.Slot + 1, Reward = Item(row.ItemId)
        })
    };

    public static string DisplayName(IReadOnlyDictionary<int, string> names, int index) =>
        names.TryGetValue(index, out var name) ? name : Character(index);

    public static Dictionary<string, T> WithLabels<T>(IReadOnlyList<string> labels, IReadOnlyList<T> values) =>
        labels.Zip(values).ToDictionary(pair => pair.First, pair => pair.Second);

    private static object AttackRow(WeaponRecord row, string name) => new
    {
        Name = name, WeaponType = Label(WeaponTypes, row.WeaponType, "weapon type"),
        row.Might, row.Hit, row.Crit, row.Weight, row.Uses, row.MinimumRange, row.MaximumRange,
        StatusEffect = Status(row.StatusEffect),
        EffectiveAgainst = Flags(ClassTypes, row.Effectiveness),
        SpecialAttributes = ItemPropertyTextRewriter.CreateDescription(row)
    };

    private static object SpellRow(SpellSpoiler spell) => new { Spell = Spell(spell.SpellId), Rank = Rank(spell.Rank) };
    private static string? Class(int? id) => Optional("classNames", id, "class");
    private static string? Ability(int? id) => Optional("abilityNames", id, "ability");
    private static string? Art(int? id) => Optional("combatArtNames", id, "combat art");
    private static string? Spell(int? id) => Optional("spellNames", id, "spell");
    private static string? Status(byte id) => id == 96 ? null : Optional("effectNames", id, "status");

    private static IEnumerable<string> Flags(IReadOnlyList<string> names, byte flags) =>
        names.Where((_, index) => (flags & (1 << index)) != 0);
}
