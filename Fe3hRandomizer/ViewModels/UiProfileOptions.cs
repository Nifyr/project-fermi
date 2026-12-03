using Fe3hRandomizer.Application;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.ViewModels;

internal static class UiProfileOptions
{
    public static RandomizerSettings ForSnapshot(RandomizerSettings settings) => settings with
    {
        PreserveAlliedGenericAbilitySlots = settings.RandomizeCharacterSkills,
        RandomizeEnemyMapInventoryHolders = settings.RandomizeEnemyMapInventoryHolders &&
            (settings.RandomizeEnemyMapWeapons || settings.RandomizeEnemyMapEquipment || settings.RandomizeEnemyMapItems),
        RandomizeSpecialCharacterSupportBonuses = settings.RandomizeCharacterSupportBonuses,
        RandomizeClassIdentityData = ClassWeaponTypeRandomizer.IsEnabled(settings) || settings.RandomizeClassTyping
            || settings.RandomizeClassMovementTypes || settings.RandomizeClassProficiencies,
        RandomizeCalendarSchedule = settings.RandomizeRareMonsterSightings || settings.RandomizeRestrictedFreeDays
            || settings.RandomizeCafeteriaEvents || settings.RandomizeChoirEvents || settings.RandomizeGardeningEvents
            || settings.RandomizeFishingEvents
    };

    public static RandomizerSettings ForEditor(RandomizerSettings settings)
    {
        var enemyMapInventory = settings.RandomizeEnemyMapNonWeaponInventory
            && !settings.RandomizeEnemyMapEquipment && !settings.RandomizeEnemyMapItems;
        return settings with
        {
            RandomizeCharacterStartingClasses = settings.RandomizeCharacterStartingClasses || settings.RandomizeCharacterClassProgression,
            RandomizeCharacterClassProgression = settings.RandomizeCharacterStartingClasses || settings.RandomizeCharacterClassProgression,
            RandomizeEnemyCharacterStartingClasses = settings.RandomizeEnemyCharacterStartingClasses || settings.RandomizeEnemyCharacterClassProgression,
            RandomizeEnemyCharacterClassProgression = settings.RandomizeEnemyCharacterStartingClasses || settings.RandomizeEnemyCharacterClassProgression,
            RandomizeEnemyMapNonWeaponInventory = false,
            RandomizeEnemyMapEquipment = settings.RandomizeEnemyMapEquipment || enemyMapInventory,
            RandomizeEnemyMapItems = settings.RandomizeEnemyMapItems || enemyMapInventory,

            // Expand former master switches into the individual choices shown in the UI.
            RandomizeCharacterActivities = false,
            RandomizeBuddingTalents = settings.RandomizeBuddingTalents || settings.RandomizeCharacterActivities,
            RandomizeFacultyTraining = settings.RandomizeFacultyTraining || settings.RandomizeCharacterActivities,
            RandomizeSeminars = settings.RandomizeSeminars || settings.RandomizeCharacterActivities,
            RandomizeGoals = settings.RandomizeGoals || settings.RandomizeCharacterActivities,

            RandomizeCharacterBiography = false,
            RandomizeCharacterAges = false,
            RandomizeCharacterBirthdays = settings.RandomizeCharacterBirthdays || settings.RandomizeCharacterBiography,
            RandomizeCharacterHeights = false,

            RandomizeProfessorLevels = false,
            RandomizeProfessorLectureExperience = settings.RandomizeProfessorLectureExperience || settings.RandomizeProfessorLevels,
            RandomizeProfessorExperienceRequirements = settings.RandomizeProfessorExperienceRequirements || settings.RandomizeProfessorLevels,
            RandomizeProfessorMonthlyFunds = settings.RandomizeProfessorMonthlyFunds || settings.RandomizeProfessorLevels,
            RandomizeProfessorLecturePoints = settings.RandomizeProfessorLecturePoints || settings.RandomizeProfessorLevels,
            RandomizeProfessorBattlePoints = settings.RandomizeProfessorBattlePoints || settings.RandomizeProfessorLevels,
            RandomizeProfessorAdjutantCounts = settings.RandomizeProfessorAdjutantCounts || settings.RandomizeProfessorLevels,
            RandomizeProfessorActivityPoints = settings.RandomizeProfessorActivityPoints || settings.RandomizeProfessorLevels,

            RandomizeFreeDayEvents = false,
            RandomizeRareMonsterSightings = settings.RandomizeRareMonsterSightings || settings.RandomizeFreeDayEvents,
            RandomizeRestrictedFreeDays = settings.RandomizeRestrictedFreeDays || settings.RandomizeFreeDayEvents,
            RandomizeCafeteriaEvents = settings.RandomizeCafeteriaEvents || settings.RandomizeFreeDayEvents,
            RandomizeChoirEvents = settings.RandomizeChoirEvents || settings.RandomizeFreeDayEvents,
            RandomizeGardeningEvents = settings.RandomizeGardeningEvents || settings.RandomizeFreeDayEvents,
            RandomizeFishingEvents = settings.RandomizeFishingEvents || settings.RandomizeFreeDayEvents,

            RandomizeGroupWork = false,
            RandomizeGroupWorkGold = settings.RandomizeGroupWorkGold || settings.RandomizeGroupWork,
            RandomizeGroupWorkSkills = settings.RandomizeGroupWorkSkills || settings.RandomizeGroupWork,
            RandomizeGroupWorkItems = settings.RandomizeGroupWorkItems || settings.RandomizeGroupWork,
            RandomizeGroupWorkProficiencies = settings.RandomizeGroupWorkProficiencies || settings.RandomizeGroupWork,

            RandomizeMeals = false,
            RandomizeMealRewards = settings.RandomizeMealRewards || settings.RandomizeMeals,
            RandomizeMealPreferences = settings.RandomizeMealPreferences || settings.RandomizeMeals,

            RandomizeBattalions = false,
            RandomizeBattalionEndurance = settings.RandomizeBattalionEndurance || settings.RandomizeBattalions,
            RandomizeBattalionBaseBoosts = settings.RandomizeBattalionBaseBoosts || settings.RandomizeBattalions,
            RandomizeBattalionGrowthBoosts = settings.RandomizeBattalionGrowthBoosts || settings.RandomizeBattalions,
            RandomizeBattalionStatBoosts = settings.RandomizeBattalionStatBoosts || settings.RandomizeBattalions,

            RandomizeMonsterBarrierData = false,
            RandomizeMonsterBarrierBreakItems = settings.RandomizeMonsterBarrierBreakItems || settings.RandomizeMonsterBarrierData,
            RandomizeMonsterLatentAbilities = settings.RandomizeMonsterLatentAbilities || settings.RandomizeMonsterBarrierData,
            RandomizeMonsterBarrierAbilities = settings.RandomizeMonsterBarrierAbilities || settings.RandomizeMonsterBarrierData,

            RandomizeShopStock = false,
            RandomizeWeaponShopStock = settings.RandomizeWeaponShopStock || settings.RandomizeShopStock,
            RandomizeItemShopStock = settings.RandomizeItemShopStock || settings.RandomizeShopStock,
            RandomizeBattalionShopStock = settings.RandomizeBattalionShopStock || settings.RandomizeShopStock,
            RandomizeMerchantShopStock = settings.RandomizeMerchantShopStock || settings.RandomizeShopStock,
            RandomizeAnnaShopStock = settings.RandomizeAnnaShopStock || settings.RandomizeShopStock,
            RandomizePaganAltarStock = settings.RandomizePaganAltarStock || settings.RandomizeShopStock,

            RandomizeClassUtilityData = false,
            RandomizeClassMasteryRequirements = settings.RandomizeClassMasteryRequirements || settings.RandomizeClassUtilityData,
            RandomizeClassExperienceYields = settings.RandomizeClassExperienceYields || settings.RandomizeClassUtilityData,

            ForceEnemyCommanderMapAbilitiesAndCombatArts = false,
            ForceEnemyCommanderMapAbilities = settings.ForceEnemyCommanderMapAbilities || settings.ForceEnemyCommanderMapAbilitiesAndCombatArts,
            ForceEnemyCommanderMapCombatArts = settings.ForceEnemyCommanderMapCombatArts || settings.ForceEnemyCommanderMapAbilitiesAndCombatArts,

            RandomizeEnemyCharacterPersonalAbilities = false,
            RandomizeEnemyPersonalAbilities = settings.RandomizeEnemyPersonalAbilities || settings.RandomizeEnemyCharacterPersonalAbilities,

            // Retired choices can remain in older JSON profiles without running hidden edits.
            RandomizeEnemyCharacterSupportBonuses = false,
            RandomizeCharacterWeaponLoadouts = false,
            RandomizeEnemyCharacterWeaponLoadouts = false,
            RandomizeEnemyCharacterProficiencies = false,
            RandomizeEnemyCharacterStartingRanks = false,
            RandomizeEnemyCharacterSpells = false,
            EnsureEnemySpellsAtD = false,
            RandomizeEnemyCharacterSkills = false,
            PreserveEnemyGenericAbilitySlots = false,
            RandomizeEnemyCharacterCombatArts = false,
            RandomizeEnemyBuddingTalents = false,
            AllowMultipleEnemyBuddingTalents = false,
            RandomizeEnemyBuddingTalentLessonCounts = false,
            RandomizeEnemyFacultyTraining = false,
            RandomizeEnemySeminars = false,
            RandomizeEnemyGoals = false,
            EnsureEarlyBattleLevels = false,
            RandomizeAlliedMapClasses = false,
            RandomizeAlliedMapClassesIndividually = false,
            RandomizeAlliedMapWeapons = false,
            RandomizeAlliedMapSpells = false,
            RandomizeAlliedMapSpellHolders = false,
            RandomizeAlliedMapBattalions = false,
            RandomizeAlliedMapBattalionHolders = false,
            RandomizeAlliedMapAbilities = false,
            RandomizeAlliedMapCombatArts = false,
            RandomizeAlliedMapNonWeaponInventory = false,
            RandomizeAlliedMapEquipment = false,
            RandomizeAlliedMapItems = false,
            RandomizeAlliedMapDrops = false,
            RandomizeAlliedMapInventoryHolders = false,
            IncludeEnemyMonsterMapClasses = false,
            IncludeAlliedMonsterMapClasses = false,
        };
    }
}
