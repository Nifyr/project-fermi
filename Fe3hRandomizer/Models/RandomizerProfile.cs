namespace Fe3hRandomizer.Models;

/// <summary>Versioned settings recorded with an export for reproducibility.</summary>
public sealed record RandomizerProfile(int SchemaVersion, int? Seed, RandomizerSettings Settings)
{
    public const int CurrentSchemaVersion = 133;
    public static RandomizerProfile Default { get; } = new(CurrentSchemaVersion, null, RandomizerSettings.UnchangedExport);

    internal RandomizerProfile ResolveCapModes() => this with
    {
        Settings = Settings with
        {
            RandomizeCharacterCaps = Settings.RandomizeCharacterCaps && !Settings.RemoveAlliedCharacterCaps,
            RandomizeEnemyCharacterCaps = Settings.RandomizeEnemyCharacterCaps && !Settings.RemoveEnemyCharacterCaps
        }
    };
}

public sealed record RandomizerSettings(bool RandomizeCharacterGrowths, bool RandomizeCharacterBases, bool RandomizeCharacterCaps, bool RandomizeCharacterCrests, bool RandomizeCharacterStartingRanks, bool RandomizeCharacterProficiencies, bool RandomizeCharacterSpells, bool RandomizeCharacterSkills, bool RandomizeCharacterCombatArts, bool RandomizeCharacterWeaponLoadouts, bool RandomizeClassPlayerGrowths, bool RandomizeClassStatBoosts, bool RandomizeClassBaseStats, bool RandomizeClassUtilityData, bool RandomizeClassEnemyGrowths, bool RandomizeClassMountBoosts, bool RandomizeClassAbilities, bool RandomizeClassDefaultEquippedAbilities, bool RandomizeClassCertificationItems, bool RandomizeClassCertificationRequirements, bool RemoveClassGenderRestrictions, bool AmplifyMaddening, decimal MaddeningAmplificationPercentage, bool ScaleScenarioLevels, decimal ScenarioLevelMultiplierPercentage, bool RandomizeWeaponStats, bool RandomizeSpellStats, bool RandomizeTurrets, bool RandomizeGambits, bool RandomizeCombatArtStats, bool RandomizeBattalions, bool RandomizeMonsterAttacks, bool RandomizeWeaponShopPrices, bool RandomizeSaintStatueCosts, bool RandomizeSaintStatuePerks, bool RandomizeForgeRecipes, bool RandomizeRepairRequirements, bool RandomizeShopStock, bool RandomizeCharacterBiography, bool RandomizeCharacterAnimations, bool RandomizeCharacterModelData, bool RandomizeCharacterPersonalAbilities, bool RandomizeCharacterStartingClasses, bool RandomizeCharacterClassProgression, bool RandomizeCharacterActivities, bool RandomizeRecruitmentRequirements, bool RandomizeCharacterSupportBonuses, bool RandomizeQuestCurrencyRewards, bool RandomizeEnemyPersonalAbilities, bool RandomizeEnemyCharacterGrowths = false, bool RandomizeEnemyCharacterBases = false, bool RandomizeEnemyCharacterCaps = false, bool RandomizeEnemyCharacterCrests = false, bool RandomizeFishingRewards = false, bool RandomizeGardeningRewards = false, bool RandomizeCultivationCosts = false, bool RandomizeProfessorLevels = false, bool UnlockMasterClasses = false, bool RandomizeFreeDayEvents = false, bool RandomizeGroupWork = false, bool RandomizeGiftPreferences = false)
{
    public bool RandomizeCharacterMovementBases { get; init; }
    public bool RandomizeCharacterMovementGrowths { get; init; }
    public bool RandomizeEnemyCharacterMovementBases { get; init; }
    public bool RandomizeEnemyCharacterMovementGrowths { get; init; }
    public bool IncludeCaneNonCombatAnimations { get; init; }
    public bool RandomizeMeals { get; init; }
    public bool RandomizeGiftPrices { get; init; }
    public bool RandomizeBattleMapChestRewards { get; init; }
    public bool RandomizeTerrain { get; init; }
    public bool RandomizeCrestNumbers { get; init; }
    public bool RandomizeAbilityNumbers { get; init; }
    public bool IncludeNeutralTerrain { get; init; }
    public bool RandomizeAlliedMapDeployments { get; init; }
    public bool RandomizeEnemyMapDeployments { get; init; }
    public bool RandomizeNpcMapDeployments { get; init; }
    public bool RandomizeEnemyCommanderMapDeployments { get; init; }
    public bool RemoveAlliedCharacterCaps { get; init; }
    public bool RemoveEnemyCharacterCaps { get; init; }
    public bool RandomizeCharacterAssetPackages { get; init; }
    public bool ShuffleOutfitColors { get; init; }
    public bool MatchAppearanceGender { get; init; }
    public bool MatchAppearanceAgeGroup { get; init; }
    public decimal MapDeploymentSelectionPercentage { get; init; } = 10;
    public bool AddExtraBattleMapEnemies { get; init; }
    public bool MaximizeAlliedMapDeployments { get; init; }
    public int ExtraBattleMapEnemiesMinimumPercentage { get; init; } = 0;
    public int ExtraBattleMapEnemiesMaximumPercentage { get; init; } = 20;
    public bool RandomizeAlliedMapClasses { get; init; }
    public bool RandomizeEnemyMapClasses { get; init; }
    public bool RandomizeAlliedMapWeapons { get; init; }
    public bool RandomizeEnemyMapWeapons { get; init; }
    public bool RandomizeAlliedMapSpells { get; init; }
    public bool RandomizeEnemyMapSpells { get; init; }
    public bool RandomizeAlliedMapSpellHolders { get; init; }
    public bool RandomizeAlliedMapClassesIndividually { get; init; }
    public bool RandomizeEnemyMapClassesIndividually { get; init; }
    public bool IncludeAlliedMonsterMapClasses { get; init; }
    public bool IncludeEnemyMonsterMapClasses { get; init; }
    public bool RandomizeEnemyMapSpellHolders { get; init; }
    public bool RandomizeAlliedMapInventoryHolders { get; init; }
    public bool RandomizeEnemyMapInventoryHolders { get; init; }
    public bool ForceEnemyCommanderMapInventory { get; init; }
    public bool EnsureAlliedSpellsAtD { get; init; }
    public bool EnsureEnemySpellsAtD { get; init; }
    public bool PreserveAlliedGenericAbilitySlots { get; init; }
    public bool PreserveEnemyGenericAbilitySlots { get; init; }
    public bool AllowMultipleAlliedBuddingTalents { get; init; }
    public bool AllowMultipleEnemyBuddingTalents { get; init; }
    public bool ForceEnemyCommanderMapSpells { get; init; }
    public bool ForceEnemyCommanderMapBattalions { get; init; }
    public bool ForceEnemyCommanderMapAbilitiesAndCombatArts { get; init; }
    public bool ForceEnemyCommanderMapAbilities { get; init; }
    public bool ForceEnemyCommanderMapCombatArts { get; init; }
    public bool RandomizeForgeCosts { get; init; }
    public bool RandomizeForgeMaterials { get; init; }
    public bool RandomizeForgeProfessorLevels { get; init; }
    public bool RandomizeAlliedMapBattalions { get; init; }
    public bool RandomizeEnemyMapBattalions { get; init; }
    public bool RandomizeAlliedMapAbilities { get; init; }
    public bool RandomizeEnemyMapAbilities { get; init; }
    public bool RandomizeAlliedMapCombatArts { get; init; }
    public bool RandomizeEnemyMapCombatArts { get; init; }
    public bool RandomizeAlliedMapNonWeaponInventory { get; init; }
    public bool RandomizeEnemyMapNonWeaponInventory { get; init; }
    public bool RandomizeAlliedMapDrops { get; init; }
    public bool RandomizeEnemyMapDrops { get; init; }
    public bool RandomizeProfessorLectureExperience { get; init; }
    public bool RandomizeProfessorExperienceRequirements { get; init; }
    public bool RandomizeProfessorMonthlyFunds { get; init; }
    public bool RandomizeProfessorLecturePoints { get; init; }
    public bool RandomizeProfessorBattlePoints { get; init; }
    public bool RandomizeProfessorAdjutantCounts { get; init; }
    public bool RandomizeProfessorActivityPoints { get; init; }
    public bool RandomizeClassIdentityData { get; init; }
    public bool RandomizeClassAdjutantTypes { get; init; }
    public bool RandomizeChoirProficiencies { get; init; }
    public bool RandomizeCookingProficiencies { get; init; }
    public bool RandomizeMonsterBarrierData { get; init; }
    public bool RandomizeBattleMusic { get; init; }
    public bool RandomizeClassTierRequirements { get; init; }
    public ClassTiers CertificationLevelTiers { get; init; } = ClassTiers.Certification;
    public bool RandomizeClassMasteryAbilities { get; init; }
    public bool RandomizeClassMasteryCombatArts { get; init; }
    public bool RandomizeMessageText { get; init; }
    public bool RewriteTextQualityOfLife { get; init; }
    public bool RewriteBasicMessageText { get; init; }
    public bool RandomizeSpecialCharacterSupportBonuses { get; init; }
    public bool IncludeSupportMightAndCritAvoid { get; init; }
    public bool AllowNonSealCertificationItems { get; init; }
    public bool RandomizeBuddingTalentLessonCounts { get; init; }
    public bool RandomizeBuddingTalents { get; init; }
    public bool RandomizeFacultyTraining { get; init; }
    public bool RandomizeSeminars { get; init; }
    public bool RandomizeGoals { get; init; }
    public bool RandomizeGenericAbilities { get; init; }
    public bool PreserveProwessAbilities { get; init; }
    public bool RandomizeGenericCombatArts { get; init; }
    public bool RemoveClassWeaponRestrictions { get; init; }
    public bool RandomizeGroupWorkGold { get; init; }
    public bool RandomizeGroupWorkSkills { get; init; }
    public bool RandomizeGroupWorkItems { get; init; }
    public bool RandomizeGroupWorkProficiencies { get; init; }
    public bool RandomizeCharacterStartingInventories { get; init; }
    public bool RandomizeClassWeaponTypes { get; init; }
    public bool RandomizeClassTyping { get; init; }
    public bool RandomizeClassMovementTypes { get; init; }
    public bool RandomizeClassMasteryRequirements { get; init; }
    public bool RandomizeClassExperienceYields { get; init; }
    public ClassTiers ClassMasteryRequirementTiers { get; init; } = ClassTiers.All;
    public ClassTiers ClassExperienceYieldTiers { get; init; } = ClassTiers.All;
    public ClassTiers ClassPlayerGrowthTiers { get; init; } = ClassTiers.All;
    public ClassTiers ClassStatBoostTiers { get; init; } = ClassTiers.All;
    public ClassTiers ClassBaseStatTiers { get; init; } = ClassTiers.All;
    public ClassTiers ClassEnemyGrowthTiers { get; init; } = ClassTiers.All;
    public ClassTiers ClassMountBoostTiers { get; init; } = ClassTiers.All;
    public ClassTiers ClassOrdinaryAbilityTiers { get; init; } = ClassTiers.All;
    public ClassTiers ClassDefaultEquippedAbilityTiers { get; init; } = ClassTiers.All;
    public ClassTiers ClassCertificationSkillTiers { get; init; } = ClassTiers.All;
    public bool RandomizeClassProficiencies { get; init; }
    public bool RandomizeMealRewards { get; init; }
    public bool RandomizeMealPreferences { get; init; }
    public bool RandomizeWeaponShopStock { get; init; }
    public bool RandomizeItemShopStock { get; init; }
    public bool RandomizeBattalionShopStock { get; init; }
    public bool RandomizeMerchantShopStock { get; init; }
    public bool RandomizeAnnaShopStock { get; init; }
    public bool RandomizePaganAltarStock { get; init; }
    public bool PreserveShopCertificationSeals { get; init; }
    public bool RandomizeInfluencerCosts { get; init; }
    public bool RandomizeAlliedMapEquipment { get; init; }
    public bool RandomizeEnemyMapEquipment { get; init; }
    public bool RandomizeAlliedMapItems { get; init; }
    public bool RandomizeEnemyMapItems { get; init; }
    public bool RandomizeRareMonsterSightings { get; init; }
    public bool RandomizeRestrictedFreeDays { get; init; }
    public bool RandomizeCafeteriaEvents { get; init; }
    public bool RandomizeChoirEvents { get; init; }
    public bool RandomizeGardeningEvents { get; init; }
    public bool RandomizeFishingEvents { get; init; }
    public bool RandomizeMonsterBarrierBreakItems { get; init; }
    public bool AllowNonMineralBarrierBreakItems { get; init; }
    public bool RandomizeMonsterLatentAbilities { get; init; }
    public bool RandomizeMonsterBarrierAbilities { get; init; }
    public bool RandomizeBattalionEndurance { get; init; }
    public bool RandomizeBattalionBaseBoosts { get; init; }
    public bool RandomizeBattalionGrowthBoosts { get; init; }
    public bool RandomizeBattalionStatBoosts { get; init; }
    public bool RandomizeAlliedMapBattalionHolders { get; init; }
    public bool RandomizeEnemyMapBattalionHolders { get; init; }
    public bool RandomizeBattleMapChestRewardTypes { get; init; }
    public bool TreatSpecialClassesAsAdvanced { get; init; }
    public bool RandomizeBattalionGambits { get; init; }
    public bool RandomizeCharacterAges { get; init; }
    public bool RandomizeCharacterBirthdays { get; init; }
    public bool RandomizeCharacterHeights { get; init; }
    public bool SetClassUnitsToScale { get; init; }
    public bool RandomizeClassMounts { get; init; }
    public bool ProvideClassWeaponAnimations { get; init; }
    public bool SetArmoredClassAnimations { get; init; }
    public bool RandomizeScriptText { get; init; }
    public bool RandomizeGroupWorkScriptText { get; init; }
    public bool RandomizeTutorialScriptText { get; init; }
    public bool RandomizeBattleScriptText { get; init; }
    public bool RandomizeArchiveText { get; init; }
    public bool PoolTextSources { get; init; }
    public bool PreserveStringLengths { get; init; }
    public bool RandomizeEnemyCharacterStartingRanks { get; init; }
    public bool RandomizeEnemyCharacterProficiencies { get; init; }
    public bool RandomizeEnemyCharacterSpells { get; init; }
    public bool RandomizeEnemyCharacterSkills { get; init; }
    public bool RandomizeEnemyCharacterCombatArts { get; init; }
    public bool RandomizeEnemyCharacterWeaponLoadouts { get; init; }
    public bool RandomizeEnemyCharacterStartingClasses { get; init; }
    public bool RandomizeEnemyCharacterClassProgression { get; init; }
    public bool RandomizeEnemyCharacterStartingInventories { get; init; }
    public bool RandomizeCharacterStartingInventoryItems { get; init; }
    public bool RandomizeEnemyCharacterStartingInventoryItems { get; init; }
    public bool RandomizeEnemyFacultyTraining { get; init; }
    public bool RandomizeEnemySeminars { get; init; }
    public bool RandomizeEnemyGoals { get; init; }
    public bool RandomizeEnemyCharacterSupportBonuses { get; init; }
    public bool RandomizeEnemyCharacterPersonalAbilities { get; init; }
    public bool RandomizeEnemyBuddingTalents { get; init; }
    public bool RandomizeEnemyBuddingTalentLessonCounts { get; init; }
    public bool RandomizeCalendarSchedule { get; init; }
    public bool RandomizeItemShopPrices { get; init; }
    public bool RandomizeBattalionShopPrices { get; init; }
    public bool RandomizeAnnaShopPrices { get; init; }
    public bool RandomizePaganAltarPrices { get; init; }
    public bool EnsureEarlyBattleLevels { get; init; }
    public AttackRandomization AttackFields { get; init; } = new();
    public CombatArtRandomization CombatArtFields { get; init; } = new();
    public bool IncludeAllBattalionStatBoosts { get; init; }
    /// <summary>True when any persisted setting differs from the safe unchanged-export defaults.</summary>
    public bool RandomizationEnabled => this != UnchangedExport;
    public static RandomizerSettings UnchangedExport { get; } = new(false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, 50, false, 150, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false);
}
