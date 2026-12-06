using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

internal sealed class ExportOptions(RandomizerSettings settings)
{
    public BattleMapExportOptions BattleMaps { get; } = new(settings);
    public IReadOnlySet<string> SelectedScripts { get; } = TextBinRandomizer.SelectScripts(settings).ToHashSet();
    public ProfessorLevelRandomization ProfessorLevels { get; } = settings.RandomizeProfessorLevels
        ? ProfessorLevelRandomization.All
        : new(settings.RandomizeProfessorLectureExperience, settings.RandomizeProfessorExperienceRequirements,
            settings.RandomizeProfessorMonthlyFunds, settings.RandomizeProfessorLecturePoints, settings.RandomizeProfessorBattlePoints,
            settings.RandomizeProfessorAdjutantCounts, settings.RandomizeProfessorActivityPoints);
    public MealRandomization Meals { get; } = settings.RandomizeMeals
        ? MealRandomization.All : new(settings.RandomizeMealRewards, settings.RandomizeMealPreferences);
    public GroupWorkRandomization GroupWork { get; } = settings.RandomizeGroupWork
        ? GroupWorkRandomization.All
        : new(settings.RandomizeGroupWorkGold, settings.RandomizeGroupWorkSkills, settings.RandomizeGroupWorkItems,
            settings.RandomizeGroupWorkProficiencies);
    public BattalionRandomization Battalions { get; } = (settings.RandomizeBattalions
        ? BattalionRandomization.All
        : new BattalionRandomization(settings.RandomizeBattalionEndurance, settings.RandomizeBattalionBaseBoosts,
            settings.RandomizeBattalionGrowthBoosts, settings.RandomizeBattalionStatBoosts))
        with { IncludeAllStatBoosts = settings.IncludeAllBattalionStatBoosts };
    public FreeDayEventRandomization FreeDayEvents { get; } = settings.RandomizeFreeDayEvents
        ? FreeDayEventRandomization.All
        : new(settings.RandomizeRareMonsterSightings, settings.RandomizeRestrictedFreeDays, settings.RandomizeCafeteriaEvents,
            settings.RandomizeChoirEvents, settings.RandomizeGardeningEvents, settings.RandomizeFishingEvents);
    public ForgeRandomization Forge { get; } = new(settings.RandomizeForgeCosts, settings.RandomizeForgeMaterials,
        settings.RandomizeForgeRecipes, settings.RandomizeForgeProfessorLevels);
    public ShopPriceRandomization ShopPrices { get; } = new(settings.RandomizeWeaponShopPrices, settings.RandomizeItemShopPrices,
        settings.RandomizeBattalionShopPrices, settings.RandomizeAnnaShopPrices, settings.RandomizePaganAltarPrices);
    public ShopStockRandomization ShopStock { get; } = (settings.RandomizeShopStock
        ? ShopStockRandomization.All
        : new ShopStockRandomization(settings.RandomizeWeaponShopStock, settings.RandomizeItemShopStock, settings.RandomizeBattalionShopStock,
            settings.RandomizeMerchantShopStock, settings.RandomizeAnnaShopStock, settings.RandomizePaganAltarStock))
        with { PreserveCertificationSeals = settings.PreserveShopCertificationSeals };

    public bool AlliedTalents => settings.RandomizeCharacterActivities || settings.RandomizeBuddingTalents;
    public bool EnemyTalents => settings.RandomizeEnemyBuddingTalents;
    public bool AlliedFaculty => settings.RandomizeCharacterActivities || settings.RandomizeFacultyTraining;
    public bool EnemyFaculty => settings.RandomizeEnemyFacultyTraining;
    public bool AlliedSeminars => settings.RandomizeCharacterActivities || settings.RandomizeSeminars;
    public bool EnemySeminars => settings.RandomizeEnemySeminars;
    public bool AlliedGoals => settings.RandomizeCharacterActivities || settings.RandomizeGoals;
    public bool EnemyGoals => settings.RandomizeEnemyGoals;

    public bool UpdateRecruitmentClasses => settings.RandomizeCharacterStartingClasses || settings.RandomizeEnemyCharacterStartingClasses
        || settings.RandomizeCharacterClassProgression || settings.RandomizeEnemyCharacterClassProgression;
    public bool RandomizeActivity => ProfessorLevels.AnyEnabled || Meals.AnyEnabled || settings.RandomizeFishingRewards
        || settings.RandomizeGardeningRewards || settings.RandomizeCultivationCosts || settings.RandomizeChoirProficiencies
        || settings.RandomizeCookingProficiencies;
    public bool RandomizeItems => Battalions.AnyEnabled || settings.RandomizeWeaponStats || settings.RandomizeSpellStats
        || settings.RandomizeTurrets || settings.RandomizeGambits || settings.RandomizeCombatArtStats
        || settings.RandomizeBattalionGambits || settings.RandomizeMonsterAttacks;
    public bool RandomizeShops => ShopPrices.AnyEnabled || ShopStock.AnyEnabled || Forge.Enabled
        || settings.RandomizeInfluencerCosts || settings.RandomizeSaintStatueCosts || settings.RandomizeSaintStatuePerks
        || settings.RandomizeRepairRequirements;
    public bool RandomizeGifts => settings.RandomizeGiftPreferences || settings.RandomizeGiftPrices;
    public bool WriteMessageText => settings.RewriteBasicMessageText || settings.RewriteTextQualityOfLife || settings.RandomizeMessageText;

    public bool RequiresSeed => RandomizeCharacters || RandomizeClasses || RandomizeActivity || RandomizeItems || RandomizeShops
        || RandomizeGifts || GroupWork.AnyEnabled || BattleMaps.RequiresSeed || settings.RandomizeRecruitmentRequirements
        || settings.RandomizeQuestCurrencyRewards || settings.RandomizeCalendarSchedule || settings.RandomizeBattleMusic
        || settings.RandomizeTerrain || settings.RandomizeCrestNumbers || settings.RandomizeAbilityNumbers
        || settings.RandomizeMessageText || settings.RandomizeArchiveText || settings.RewriteTextQualityOfLife || SelectedScripts.Count > 0;

    private bool RandomizeCharacters => AlliedTalents || EnemyTalents || AlliedSeminars || EnemySeminars || AlliedGoals || EnemyGoals
        || UpdateRecruitmentClasses || settings.RandomizeCharacterBiography || settings.RandomizeCharacterAges
        || settings.RandomizeCharacterBirthdays || settings.RandomizeCharacterHeights || settings.RandomizeCharacterAnimations
        || settings.RandomizeCharacterModelData || settings.RandomizeCharacterAssetPackages || settings.RandomizeEnemyPersonalAbilities
        || settings.ShuffleOutfitColors
        || settings.RandomizeCharacterPersonalAbilities || settings.RandomizeEnemyCharacterPersonalAbilities
        || settings.RandomizeCharacterSupportBonuses || settings.RandomizeEnemyCharacterSupportBonuses || settings.RandomizeSpecialCharacterSupportBonuses
        || settings.RandomizeCharacterGrowths || settings.RandomizeEnemyCharacterGrowths || settings.RandomizeCharacterBases || settings.RandomizeEnemyCharacterBases
        || settings.RandomizeCharacterCaps || settings.RandomizeEnemyCharacterCaps || settings.RandomizeCharacterCrests || settings.RandomizeEnemyCharacterCrests
        || settings.RandomizeCharacterStartingRanks || settings.RandomizeEnemyCharacterStartingRanks
        || settings.RandomizeCharacterProficiencies || settings.RandomizeEnemyCharacterProficiencies
        || settings.RandomizeCharacterSpells || settings.RandomizeEnemyCharacterSpells || settings.RandomizeCharacterSkills || settings.RandomizeEnemyCharacterSkills
        || settings.RandomizeCharacterCombatArts || settings.RandomizeEnemyCharacterCombatArts || settings.RandomizeGenericAbilities || settings.RandomizeGenericCombatArts
        || settings.RandomizeCharacterWeaponLoadouts || settings.RandomizeEnemyCharacterWeaponLoadouts
        || settings.RandomizeCharacterStartingInventories || settings.RandomizeEnemyCharacterStartingInventories;

    private bool RandomizeClasses => settings.RandomizeClassUtilityData || settings.RandomizeClassIdentityData || settings.RandomizeClassTyping
        || settings.RandomizeClassMovementTypes || settings.RandomizeClassProficiencies || settings.RandomizeClassAdjutantTypes
        || settings.RandomizeClassMounts || settings.RandomizeClassCertificationItems || ClassWeaponTypeRandomizer.IsEnabled(settings)
        || MonsterBarrierRandomizer.IsEnabled(settings)
        || ClassPlayerGrowthRandomizer.IsEnabled(settings)
        || ClassStatBoostRandomizer.IsEnabled(settings)
        || ClassBaseStatRandomizer.IsEnabled(settings)
        || ClassEnemyGrowthRandomizer.IsEnabled(settings)
        || ClassMountBoostRandomizer.IsEnabled(settings)
        || ClassAbilityRandomizer.IsEnabled(settings)
        || ClassDefaultEquippedAbilityRandomizer.IsEnabled(settings)
        || ClassCertificationRequirementRandomizer.IsEnabled(settings)
        || ClassTierRequirementRandomizer.IsEnabled(settings)
        || ClassMasteryRequirementRandomizer.IsEnabled(settings)
        || ClassExperienceYieldRandomizer.IsEnabled(settings);
}
