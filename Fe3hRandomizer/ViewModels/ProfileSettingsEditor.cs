using System.Globalization;
using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using Fe3hRandomizer.Application;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.ViewModels;

/// <summary>Edits a shared settings snapshot through typed sections.</summary>
public sealed class ProfileSettingsEditor
{
    internal RandomizerSettings Value { get; set; }

    public ProfileSettingsEditor(RandomizerSettings settings)
    {
        Value = (RandomizerProfile.Default with { Settings = UiProfileOptions.ForEditor(settings) }).ResolveCapModes().Settings;
        Characters = new(this);
        Monastery = new(this);
        BattleMaps = new(this);
        Classes = new(this);
        Combat = new(this);
        TextAndMusic = new(this);
        Shops = new(this);
        Difficulty = new(this);
    }

    public CharactersSettingsEditor Characters { get; }
    public MonasterySettingsEditor Monastery { get; }
    public BattleMapsSettingsEditor BattleMaps { get; }
    public ClassesSettingsEditor Classes { get; }
    public CombatSettingsEditor Combat { get; }
    public TextAndMusicSettingsEditor TextAndMusic { get; }
    public ShopsSettingsEditor Shops { get; }
    public DifficultySettingsEditor Difficulty { get; }

    internal bool TryBuild(out RandomizerSettings settings, out string error)
    {
        settings = Value;
        error = string.Empty;
        if (!TryParsePercentage(Difficulty.MaddeningAmplificationPercentage, out var maddeningPercentage))
        {
            error = "Maddening amplification must be a number.";
            return false;
        }
        if (!TryParsePercentage(Difficulty.ScenarioLevelMultiplierPercentage, out var levelPercentage))
        {
            error = "Scenario level multiplier must be a number.";
            return false;
        }
        if (!TryParsePercentage(BattleMaps.MapDeploymentSelectionPercentage, out var deploymentPercentage))
        {
            error = "Map deployment selection must be a number.";
            return false;
        }
        if (!int.TryParse(BattleMaps.ExtraBattleMapEnemiesMinimumPercentage, out var extraEnemyMinimum) ||
            !int.TryParse(BattleMaps.ExtraBattleMapEnemiesMaximumPercentage, out var extraEnemyMaximum))
        {
            error = "Extra enemy percentages must be whole numbers.";
            return false;
        }

        var candidate = UiProfileOptions.ForSnapshot(TextAndMusic.ApplyTextMode(Value)) with
        {
            MaddeningAmplificationPercentage = maddeningPercentage,
            ScenarioLevelMultiplierPercentage = levelPercentage,
            MapDeploymentSelectionPercentage = deploymentPercentage,
            ExtraBattleMapEnemiesMinimumPercentage = extraEnemyMinimum,
            ExtraBattleMapEnemiesMaximumPercentage = extraEnemyMaximum,
            CombatArtFields = Value.CombatArtFields with { Range = Value.AttackFields.Range }
        };
        var validation = new RandomizerProfileValidator().Validate(RandomizerProfile.Default with { Settings = candidate });
        if (!validation.IsValid)
        {
            error = validation.Diagnostics.First(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Message;
            return false;
        }
        settings = candidate;
        return true;
    }

    private static bool TryParsePercentage(string text, out decimal value)
    {
        const NumberStyles style = NumberStyles.Number & ~NumberStyles.AllowThousands;
        return decimal.TryParse(text, style, CultureInfo.CurrentCulture, out value)
            || decimal.TryParse(text, style, CultureInfo.InvariantCulture, out value);
    }
}

public abstract class ProfileSettingsSection(ProfileSettingsEditor editor) : ObservableObject
{
    protected RandomizerSettings Value => editor.Value;

    protected bool Update(RandomizerSettings settings, [CallerMemberName] string? propertyName = null)
    {
        if (Value == settings) return false;
        editor.Value = settings;
        OnPropertyChanged(propertyName);
        return true;
    }
}

public sealed class CharactersSettingsEditor(ProfileSettingsEditor editor) : ProfileSettingsSection(editor)
{
    public int AlliedCapMode
    {
        get => Value.RemoveAlliedCharacterCaps ? 2 : Value.RandomizeCharacterCaps ? 1 : 0;
        set
        {
            if (value is >= 0 and <= 2)
                Update(Value with { RandomizeCharacterCaps = value == 1, RemoveAlliedCharacterCaps = value == 2 });
        }
    }

    public int EnemyCapMode
    {
        get => Value.RemoveEnemyCharacterCaps ? 2 : Value.RandomizeEnemyCharacterCaps ? 1 : 0;
        set
        {
            if (value is >= 0 and <= 2)
                Update(Value with { RandomizeEnemyCharacterCaps = value == 1, RemoveEnemyCharacterCaps = value == 2 });
        }
    }

    public bool AllowMultipleAlliedBuddingTalents { get => Value.AllowMultipleAlliedBuddingTalents; set => Update(Value with { AllowMultipleAlliedBuddingTalents = value }); }
    public bool CanRandomizeAlliedTalentLessons => Value.RandomizeCharacterActivities || RandomizeBuddingTalents;

    public bool EnsureAlliedSpellsAtD { get => Value.EnsureAlliedSpellsAtD; set => Update(Value with { EnsureAlliedSpellsAtD = value }); }
    public bool IncludeCaneNonCombatAnimations { get => Value.IncludeCaneNonCombatAnimations; set => Update(Value with { IncludeCaneNonCombatAnimations = value }); }
    public bool IncludeSupportMightAndCritAvoid { get => Value.IncludeSupportMightAndCritAvoid; set => Update(Value with { IncludeSupportMightAndCritAvoid = value }); }
    public bool MatchAppearanceAgeGroup { get => Value.MatchAppearanceAgeGroup; set => Update(Value with { MatchAppearanceAgeGroup = value }); }
    public bool MatchAppearanceGender { get => Value.MatchAppearanceGender; set => Update(Value with { MatchAppearanceGender = value }); }
    public bool PreserveProwessAbilities { get => Value.PreserveProwessAbilities; set => Update(Value with { PreserveProwessAbilities = value }); }
    public bool RandomizeBuddingTalentLessonCounts { get => Value.RandomizeBuddingTalentLessonCounts; set => Update(Value with { RandomizeBuddingTalentLessonCounts = value }); }
    public bool RandomizeBuddingTalents
    {
        get => Value.RandomizeBuddingTalents;
        set
        {
            if (Update(Value with { RandomizeBuddingTalents = value }))
                OnPropertyChanged(nameof(CanRandomizeAlliedTalentLessons));
        }
    }

    public bool RandomizeCharacterAnimations { get => Value.RandomizeCharacterAnimations; set => Update(Value with { RandomizeCharacterAnimations = value }); }
    public bool RandomizeCharacterAssetPackages { get => Value.RandomizeCharacterAssetPackages; set => Update(Value with { RandomizeCharacterAssetPackages = value }); }
    public bool RandomizeCharacterBases { get => Value.RandomizeCharacterBases; set => Update(Value with { RandomizeCharacterBases = value }); }
    public bool RandomizeCharacterBirthdays { get => Value.RandomizeCharacterBirthdays; set => Update(Value with { RandomizeCharacterBirthdays = value }); }
    public bool ShuffleOutfitColors { get => Value.ShuffleOutfitColors; set => Update(Value with { ShuffleOutfitColors = value }); }
    public bool RandomizeCharacterCaps
    {
        get => Value.RandomizeCharacterCaps;
        set
        {
            var other = Value.RemoveAlliedCharacterCaps;
            if (Update(Value with { RandomizeCharacterCaps = value, RemoveAlliedCharacterCaps = !value && other }) && value && other)
                OnPropertyChanged(nameof(RemoveAlliedCharacterCaps));
        }
    }

    public bool RandomizeCharacterCombatArts { get => Value.RandomizeCharacterCombatArts; set => Update(Value with { RandomizeCharacterCombatArts = value }); }
    public bool RandomizeCharacterCrests { get => Value.RandomizeCharacterCrests; set => Update(Value with { RandomizeCharacterCrests = value }); }
    public bool RandomizeCharacterGrowths { get => Value.RandomizeCharacterGrowths; set => Update(Value with { RandomizeCharacterGrowths = value }); }
    public bool RandomizeCharacterModelData { get => Value.RandomizeCharacterModelData; set => Update(Value with { RandomizeCharacterModelData = value }); }
    public bool RandomizeCharacterMovementBases { get => Value.RandomizeCharacterMovementBases; set => Update(Value with { RandomizeCharacterMovementBases = value }); }
    public bool RandomizeCharacterMovementGrowths { get => Value.RandomizeCharacterMovementGrowths; set => Update(Value with { RandomizeCharacterMovementGrowths = value }); }
    public bool RandomizeCharacterPersonalAbilities { get => Value.RandomizeCharacterPersonalAbilities; set => Update(Value with { RandomizeCharacterPersonalAbilities = value }); }
    public bool RandomizeCharacterProficiencies { get => Value.RandomizeCharacterProficiencies; set => Update(Value with { RandomizeCharacterProficiencies = value }); }
    public bool RandomizeCharacterSkills { get => Value.RandomizeCharacterSkills; set => Update(Value with { RandomizeCharacterSkills = value }); }
    public bool RandomizeCharacterSpells { get => Value.RandomizeCharacterSpells; set => Update(Value with { RandomizeCharacterSpells = value }); }
    public bool RandomizeCharacterStartingClasses { get => Value.RandomizeCharacterStartingClasses; set => Update(Value with { RandomizeCharacterStartingClasses = value, RandomizeCharacterClassProgression = value }); }
    public bool RandomizeCharacterStartingInventories { get => Value.RandomizeCharacterStartingInventories; set => Update(Value with { RandomizeCharacterStartingInventories = value }); }
    public bool RandomizeCharacterStartingInventoryItems { get => Value.RandomizeCharacterStartingInventoryItems; set => Update(Value with { RandomizeCharacterStartingInventoryItems = value }); }
    public bool RandomizeCharacterStartingRanks { get => Value.RandomizeCharacterStartingRanks; set => Update(Value with { RandomizeCharacterStartingRanks = value }); }
    public bool RandomizeCharacterSupportBonuses { get => Value.RandomizeCharacterSupportBonuses; set => Update(Value with { RandomizeCharacterSupportBonuses = value }); }
    public bool RandomizeEnemyCharacterBases { get => Value.RandomizeEnemyCharacterBases; set => Update(Value with { RandomizeEnemyCharacterBases = value }); }
    public bool RandomizeEnemyCharacterCaps
    {
        get => Value.RandomizeEnemyCharacterCaps;
        set
        {
            var other = Value.RemoveEnemyCharacterCaps;
            if (Update(Value with { RandomizeEnemyCharacterCaps = value, RemoveEnemyCharacterCaps = !value && other }) && value && other)
                OnPropertyChanged(nameof(RemoveEnemyCharacterCaps));
        }
    }

    public bool RandomizeEnemyCharacterCrests { get => Value.RandomizeEnemyCharacterCrests; set => Update(Value with { RandomizeEnemyCharacterCrests = value }); }
    public bool RandomizeEnemyCharacterGrowths { get => Value.RandomizeEnemyCharacterGrowths; set => Update(Value with { RandomizeEnemyCharacterGrowths = value }); }
    public bool RandomizeEnemyCharacterMovementBases { get => Value.RandomizeEnemyCharacterMovementBases; set => Update(Value with { RandomizeEnemyCharacterMovementBases = value }); }
    public bool RandomizeEnemyCharacterMovementGrowths { get => Value.RandomizeEnemyCharacterMovementGrowths; set => Update(Value with { RandomizeEnemyCharacterMovementGrowths = value }); }
    public bool RandomizeEnemyCharacterStartingClasses { get => Value.RandomizeEnemyCharacterStartingClasses; set => Update(Value with { RandomizeEnemyCharacterStartingClasses = value, RandomizeEnemyCharacterClassProgression = value }); }
    public bool RandomizeEnemyCharacterStartingInventories { get => Value.RandomizeEnemyCharacterStartingInventories; set => Update(Value with { RandomizeEnemyCharacterStartingInventories = value }); }
    public bool RandomizeEnemyCharacterStartingInventoryItems { get => Value.RandomizeEnemyCharacterStartingInventoryItems; set => Update(Value with { RandomizeEnemyCharacterStartingInventoryItems = value }); }
    public bool RandomizeEnemyPersonalAbilities { get => Value.RandomizeEnemyPersonalAbilities; set => Update(Value with { RandomizeEnemyPersonalAbilities = value }); }
    public bool RandomizeFacultyTraining { get => Value.RandomizeFacultyTraining; set => Update(Value with { RandomizeFacultyTraining = value }); }
    public bool RandomizeGenericAbilities { get => Value.RandomizeGenericAbilities; set => Update(Value with { RandomizeGenericAbilities = value }); }
    public bool RandomizeGenericCombatArts { get => Value.RandomizeGenericCombatArts; set => Update(Value with { RandomizeGenericCombatArts = value }); }
    public bool RandomizeGoals { get => Value.RandomizeGoals; set => Update(Value with { RandomizeGoals = value }); }
    public bool RandomizeRecruitmentRequirements { get => Value.RandomizeRecruitmentRequirements; set => Update(Value with { RandomizeRecruitmentRequirements = value }); }
    public bool RandomizeSeminars { get => Value.RandomizeSeminars; set => Update(Value with { RandomizeSeminars = value }); }
    public bool RemoveAlliedCharacterCaps
    {
        get => Value.RemoveAlliedCharacterCaps;
        set
        {
            var other = Value.RandomizeCharacterCaps;
            if (Update(Value with { RemoveAlliedCharacterCaps = value, RandomizeCharacterCaps = !value && other }) && value && other)
                OnPropertyChanged(nameof(RandomizeCharacterCaps));
        }
    }

    public bool RemoveEnemyCharacterCaps
    {
        get => Value.RemoveEnemyCharacterCaps;
        set
        {
            var other = Value.RandomizeEnemyCharacterCaps;
            if (Update(Value with { RemoveEnemyCharacterCaps = value, RandomizeEnemyCharacterCaps = !value && other }) && value && other)
                OnPropertyChanged(nameof(RandomizeEnemyCharacterCaps));
        }
    }

}

public sealed class MonasterySettingsEditor(ProfileSettingsEditor editor) : ProfileSettingsSection(editor)
{
    public bool RandomizeCafeteriaEvents { get => Value.RandomizeCafeteriaEvents; set => Update(Value with { RandomizeCafeteriaEvents = value }); }
    public bool RandomizeChoirEvents { get => Value.RandomizeChoirEvents; set => Update(Value with { RandomizeChoirEvents = value }); }
    public bool RandomizeChoirProficiencies { get => Value.RandomizeChoirProficiencies; set => Update(Value with { RandomizeChoirProficiencies = value }); }
    public bool RandomizeCookingProficiencies { get => Value.RandomizeCookingProficiencies; set => Update(Value with { RandomizeCookingProficiencies = value }); }
    public bool RandomizeCultivationCosts { get => Value.RandomizeCultivationCosts; set => Update(Value with { RandomizeCultivationCosts = value }); }
    public bool RandomizeFishingEvents { get => Value.RandomizeFishingEvents; set => Update(Value with { RandomizeFishingEvents = value }); }
    public bool RandomizeFishingRewards { get => Value.RandomizeFishingRewards; set => Update(Value with { RandomizeFishingRewards = value }); }
    public bool RandomizeGardeningEvents { get => Value.RandomizeGardeningEvents; set => Update(Value with { RandomizeGardeningEvents = value }); }
    public bool RandomizeGardeningRewards { get => Value.RandomizeGardeningRewards; set => Update(Value with { RandomizeGardeningRewards = value }); }
    public bool RandomizeGiftPreferences { get => Value.RandomizeGiftPreferences; set => Update(Value with { RandomizeGiftPreferences = value }); }
    public bool RandomizeGiftPrices { get => Value.RandomizeGiftPrices; set => Update(Value with { RandomizeGiftPrices = value }); }
    public bool RandomizeGroupWorkGold { get => Value.RandomizeGroupWorkGold; set => Update(Value with { RandomizeGroupWorkGold = value }); }
    public bool RandomizeGroupWorkItems { get => Value.RandomizeGroupWorkItems; set => Update(Value with { RandomizeGroupWorkItems = value }); }
    public bool RandomizeGroupWorkProficiencies { get => Value.RandomizeGroupWorkProficiencies; set => Update(Value with { RandomizeGroupWorkProficiencies = value }); }
    public bool RandomizeGroupWorkSkills { get => Value.RandomizeGroupWorkSkills; set => Update(Value with { RandomizeGroupWorkSkills = value }); }
    public bool RandomizeMealPreferences { get => Value.RandomizeMealPreferences; set => Update(Value with { RandomizeMealPreferences = value }); }
    public bool RandomizeMealRewards { get => Value.RandomizeMealRewards; set => Update(Value with { RandomizeMealRewards = value }); }
    public bool RandomizeProfessorActivityPoints { get => Value.RandomizeProfessorActivityPoints; set => Update(Value with { RandomizeProfessorActivityPoints = value }); }
    public bool RandomizeProfessorAdjutantCounts { get => Value.RandomizeProfessorAdjutantCounts; set => Update(Value with { RandomizeProfessorAdjutantCounts = value }); }
    public bool RandomizeProfessorBattlePoints { get => Value.RandomizeProfessorBattlePoints; set => Update(Value with { RandomizeProfessorBattlePoints = value }); }
    public bool RandomizeProfessorExperienceRequirements { get => Value.RandomizeProfessorExperienceRequirements; set => Update(Value with { RandomizeProfessorExperienceRequirements = value }); }
    public bool RandomizeProfessorLectureExperience { get => Value.RandomizeProfessorLectureExperience; set => Update(Value with { RandomizeProfessorLectureExperience = value }); }
    public bool RandomizeProfessorLecturePoints { get => Value.RandomizeProfessorLecturePoints; set => Update(Value with { RandomizeProfessorLecturePoints = value }); }
    public bool RandomizeProfessorMonthlyFunds { get => Value.RandomizeProfessorMonthlyFunds; set => Update(Value with { RandomizeProfessorMonthlyFunds = value }); }
    public bool RandomizeQuestCurrencyRewards { get => Value.RandomizeQuestCurrencyRewards; set => Update(Value with { RandomizeQuestCurrencyRewards = value }); }
    public bool RandomizeRareMonsterSightings { get => Value.RandomizeRareMonsterSightings; set => Update(Value with { RandomizeRareMonsterSightings = value }); }
    public bool RandomizeRestrictedFreeDays { get => Value.RandomizeRestrictedFreeDays; set => Update(Value with { RandomizeRestrictedFreeDays = value }); }
    public bool UnlockMasterClasses { get => Value.UnlockMasterClasses; set => Update(Value with { UnlockMasterClasses = value }); }
}

public sealed partial class BattleMapsSettingsEditor(ProfileSettingsEditor editor) : ProfileSettingsSection(editor)
{
    public bool AddExtraBattleMapEnemies { get => Value.AddExtraBattleMapEnemies; set => Update(Value with { AddExtraBattleMapEnemies = value }); }
    [ObservableProperty] private string _extraBattleMapEnemiesMaximumPercentage = editor.Value.ExtraBattleMapEnemiesMaximumPercentage.ToString();
    [ObservableProperty] private string _extraBattleMapEnemiesMinimumPercentage = editor.Value.ExtraBattleMapEnemiesMinimumPercentage.ToString();
    public bool ForceEnemyCommanderMapAbilities { get => Value.ForceEnemyCommanderMapAbilities; set => Update(Value with { ForceEnemyCommanderMapAbilities = value }); }
    public bool ForceEnemyCommanderMapCombatArts { get => Value.ForceEnemyCommanderMapCombatArts; set => Update(Value with { ForceEnemyCommanderMapCombatArts = value }); }
    public bool ForceEnemyCommanderMapBattalions { get => Value.ForceEnemyCommanderMapBattalions; set => Update(Value with { ForceEnemyCommanderMapBattalions = value }); }
    public bool ForceEnemyCommanderMapInventory { get => Value.ForceEnemyCommanderMapInventory; set => Update(Value with { ForceEnemyCommanderMapInventory = value }); }
    public bool ForceEnemyCommanderMapSpells { get => Value.ForceEnemyCommanderMapSpells; set => Update(Value with { ForceEnemyCommanderMapSpells = value }); }
    [ObservableProperty] private string _mapDeploymentSelectionPercentage = editor.Value.MapDeploymentSelectionPercentage.ToString();
    public bool MaximizeAlliedMapDeployments { get => Value.MaximizeAlliedMapDeployments; set => Update(Value with { MaximizeAlliedMapDeployments = value }); }
    public bool RandomizeAlliedMapDeployments { get => Value.RandomizeAlliedMapDeployments; set => Update(Value with { RandomizeAlliedMapDeployments = value }); }
    public bool RandomizeBattleMapChestRewardTypes { get => Value.RandomizeBattleMapChestRewardTypes; set => Update(Value with { RandomizeBattleMapChestRewardTypes = value }); }
    public bool RandomizeBattleMapChestRewards { get => Value.RandomizeBattleMapChestRewards; set => Update(Value with { RandomizeBattleMapChestRewards = value }); }
    public bool RandomizeEnemyCommanderMapDeployments { get => Value.RandomizeEnemyCommanderMapDeployments; set => Update(Value with { RandomizeEnemyCommanderMapDeployments = value }); }
    public bool RandomizeEnemyMapAbilities { get => Value.RandomizeEnemyMapAbilities; set => Update(Value with { RandomizeEnemyMapAbilities = value }); }
    public bool RandomizeEnemyMapBattalionHolders { get => Value.RandomizeEnemyMapBattalionHolders; set => Update(Value with { RandomizeEnemyMapBattalionHolders = value }); }
    public bool RandomizeEnemyMapBattalions { get => Value.RandomizeEnemyMapBattalions; set => Update(Value with { RandomizeEnemyMapBattalions = value }); }
    public bool RandomizeEnemyMapClasses { get => Value.RandomizeEnemyMapClasses; set => Update(Value with { RandomizeEnemyMapClasses = value }); }
    public bool RandomizeEnemyMapClassesIndividually { get => Value.RandomizeEnemyMapClassesIndividually; set => Update(Value with { RandomizeEnemyMapClassesIndividually = value }); }
    public bool RandomizeEnemyMapCombatArts { get => Value.RandomizeEnemyMapCombatArts; set => Update(Value with { RandomizeEnemyMapCombatArts = value }); }
    public bool RandomizeEnemyMapDeployments { get => Value.RandomizeEnemyMapDeployments; set => Update(Value with { RandomizeEnemyMapDeployments = value }); }
    public bool RandomizeEnemyMapDrops { get => Value.RandomizeEnemyMapDrops; set => Update(Value with { RandomizeEnemyMapDrops = value }); }
    public bool RandomizeEnemyMapEquipment { get => Value.RandomizeEnemyMapEquipment; set => Update(Value with { RandomizeEnemyMapEquipment = value }); }
    public bool RandomizeEnemyMapInventoryHolders { get => Value.RandomizeEnemyMapInventoryHolders; set => Update(Value with { RandomizeEnemyMapInventoryHolders = value }); }
    public bool RandomizeEnemyMapItems { get => Value.RandomizeEnemyMapItems; set => Update(Value with { RandomizeEnemyMapItems = value }); }
    public bool RandomizeEnemyMapSpellHolders { get => Value.RandomizeEnemyMapSpellHolders; set => Update(Value with { RandomizeEnemyMapSpellHolders = value }); }
    public bool RandomizeEnemyMapSpells { get => Value.RandomizeEnemyMapSpells; set => Update(Value with { RandomizeEnemyMapSpells = value }); }
    public bool RandomizeEnemyMapWeapons { get => Value.RandomizeEnemyMapWeapons; set => Update(Value with { RandomizeEnemyMapWeapons = value }); }
    public bool RandomizeNpcMapDeployments { get => Value.RandomizeNpcMapDeployments; set => Update(Value with { RandomizeNpcMapDeployments = value }); }
    public bool RandomizeTerrain { get => Value.RandomizeTerrain; set => Update(Value with { RandomizeTerrain = value }); }
    public bool IncludeNeutralTerrain { get => Value.IncludeNeutralTerrain; set => Update(Value with { IncludeNeutralTerrain = value }); }
}

public sealed class ClassesSettingsEditor : ProfileSettingsSection
{
    internal ClassesSettingsEditor(ProfileSettingsEditor editor) : base(editor)
    {
        MasteryTierSelection = EditTiers(Value.ClassMasteryRequirementTiers, selection => Value with { ClassMasteryRequirementTiers = selection });
        ExperienceYieldTierSelection = EditTiers(Value.ClassExperienceYieldTiers, selection => Value with { ClassExperienceYieldTiers = selection });
        CertificationLevelTierSelection = EditTiers(Value.CertificationLevelTiers, selection => Value with { CertificationLevelTiers = selection });
        PlayerGrowthTierSelection = EditTiers(Value.ClassPlayerGrowthTiers, selection => Value with { ClassPlayerGrowthTiers = selection });
        StatBoostTierSelection = EditTiers(Value.ClassStatBoostTiers, selection => Value with { ClassStatBoostTiers = selection });
        BaseStatTierSelection = EditTiers(Value.ClassBaseStatTiers, selection => Value with { ClassBaseStatTiers = selection });
        EnemyGrowthTierSelection = EditTiers(Value.ClassEnemyGrowthTiers, selection => Value with { ClassEnemyGrowthTiers = selection });
        MountBoostTierSelection = EditTiers(Value.ClassMountBoostTiers, selection => Value with { ClassMountBoostTiers = selection });
        OrdinaryAbilityTierSelection = EditTiers(Value.ClassOrdinaryAbilityTiers, selection => Value with { ClassOrdinaryAbilityTiers = selection });
        EquippedAbilityTierSelection = EditTiers(Value.ClassDefaultEquippedAbilityTiers, selection => Value with { ClassDefaultEquippedAbilityTiers = selection });
        CertificationSkillTierSelection = EditTiers(Value.ClassCertificationSkillTiers, selection => Value with { ClassCertificationSkillTiers = selection });
    }

    public ClassTierSelectionViewModel MasteryTierSelection { get; }
    public ClassTierSelectionViewModel ExperienceYieldTierSelection { get; }
    public ClassTierSelectionViewModel CertificationLevelTierSelection { get; }
    public ClassTierSelectionViewModel PlayerGrowthTierSelection { get; }
    public ClassTierSelectionViewModel StatBoostTierSelection { get; }
    public ClassTierSelectionViewModel BaseStatTierSelection { get; }
    public ClassTierSelectionViewModel EnemyGrowthTierSelection { get; }
    public ClassTierSelectionViewModel MountBoostTierSelection { get; }
    public ClassTierSelectionViewModel OrdinaryAbilityTierSelection { get; }
    public ClassTierSelectionViewModel EquippedAbilityTierSelection { get; }
    public ClassTierSelectionViewModel CertificationSkillTierSelection { get; }

    private ClassTierSelectionViewModel EditTiers(ClassTiers initial, Func<ClassTiers, RandomizerSettings> apply)
    {
        var selection = new ClassTierSelectionViewModel(initial);
        selection.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(selection.Selection)) Update(apply(selection.Selection));
        };
        return selection;
    }

    public bool AllowNonSealCertificationItems { get => Value.AllowNonSealCertificationItems; set => Update(Value with { AllowNonSealCertificationItems = value }); }
    public bool ProvideClassWeaponAnimations { get => Value.ProvideClassWeaponAnimations; set => Update(Value with { ProvideClassWeaponAnimations = value }); }
    public bool RandomizeClassAbilities { get => Value.RandomizeClassAbilities; set => Update(Value with { RandomizeClassAbilities = value }); }
    public bool RandomizeClassAdjutantTypes { get => Value.RandomizeClassAdjutantTypes; set => Update(Value with { RandomizeClassAdjutantTypes = value }); }
    public bool RandomizeClassBaseStats { get => Value.RandomizeClassBaseStats; set => Update(Value with { RandomizeClassBaseStats = value }); }
    public bool RandomizeClassCertificationItems { get => Value.RandomizeClassCertificationItems; set => Update(Value with { RandomizeClassCertificationItems = value }); }
    public bool RandomizeClassCertificationRequirements { get => Value.RandomizeClassCertificationRequirements; set => Update(Value with { RandomizeClassCertificationRequirements = value }); }
    public bool RandomizeClassDefaultEquippedAbilities { get => Value.RandomizeClassDefaultEquippedAbilities; set => Update(Value with { RandomizeClassDefaultEquippedAbilities = value }); }
    public bool RandomizeClassEnemyGrowths { get => Value.RandomizeClassEnemyGrowths; set => Update(Value with { RandomizeClassEnemyGrowths = value }); }
    public bool RandomizeClassExperienceYields { get => Value.RandomizeClassExperienceYields; set => Update(Value with { RandomizeClassExperienceYields = value }); }
    public bool RandomizeClassMasteryAbilities { get => Value.RandomizeClassMasteryAbilities; set => Update(Value with { RandomizeClassMasteryAbilities = value }); }
    public bool RandomizeClassMasteryCombatArts { get => Value.RandomizeClassMasteryCombatArts; set => Update(Value with { RandomizeClassMasteryCombatArts = value }); }
    public bool RandomizeClassMasteryRequirements { get => Value.RandomizeClassMasteryRequirements; set => Update(Value with { RandomizeClassMasteryRequirements = value }); }
    public bool RandomizeClassMountBoosts { get => Value.RandomizeClassMountBoosts; set => Update(Value with { RandomizeClassMountBoosts = value }); }
    public bool RandomizeClassMounts { get => Value.RandomizeClassMounts; set => Update(Value with { RandomizeClassMounts = value }); }
    public bool RandomizeClassMovementTypes { get => Value.RandomizeClassMovementTypes; set => Update(Value with { RandomizeClassMovementTypes = value }); }
    public bool RandomizeClassPlayerGrowths { get => Value.RandomizeClassPlayerGrowths; set => Update(Value with { RandomizeClassPlayerGrowths = value }); }
    public bool RandomizeClassProficiencies { get => Value.RandomizeClassProficiencies; set => Update(Value with { RandomizeClassProficiencies = value }); }
    public bool RandomizeClassStatBoosts { get => Value.RandomizeClassStatBoosts; set => Update(Value with { RandomizeClassStatBoosts = value }); }
    public bool RandomizeClassTierRequirements { get => Value.RandomizeClassTierRequirements; set => Update(Value with { RandomizeClassTierRequirements = value }); }
    public bool RandomizeClassTyping { get => Value.RandomizeClassTyping; set => Update(Value with { RandomizeClassTyping = value }); }
    public bool RandomizeClassWeaponTypes { get => Value.RandomizeClassWeaponTypes; set => Update(Value with { RandomizeClassWeaponTypes = value }); }
    public bool RemoveClassGenderRestrictions { get => Value.RemoveClassGenderRestrictions; set => Update(Value with { RemoveClassGenderRestrictions = value }); }
    public bool RemoveClassWeaponRestrictions { get => Value.RemoveClassWeaponRestrictions; set => Update(Value with { RemoveClassWeaponRestrictions = value }); }
    public bool SetArmoredClassAnimations { get => Value.SetArmoredClassAnimations; set => Update(Value with { SetArmoredClassAnimations = value }); }
    public bool SetClassUnitsToScale { get => Value.SetClassUnitsToScale; set => Update(Value with { SetClassUnitsToScale = value }); }
    public bool TreatSpecialClassesAsAdvanced { get => Value.TreatSpecialClassesAsAdvanced; set => Update(Value with { TreatSpecialClassesAsAdvanced = value }); }
}

public sealed class CombatSettingsEditor(ProfileSettingsEditor editor) : ProfileSettingsSection(editor)
{
    public bool AllowNonMineralBarrierBreakItems { get => Value.AllowNonMineralBarrierBreakItems; set => Update(Value with { AllowNonMineralBarrierBreakItems = value }); }
    public bool ArtAvoid { get => Value.CombatArtFields.Avoid; set => Update(Value with { CombatArtFields = Value.CombatArtFields with { Avoid = value } }); }
    public bool ArtCrit { get => Value.CombatArtFields.Crit; set => Update(Value with { CombatArtFields = Value.CombatArtFields with { Crit = value } }); }
    public bool ArtDurabilityCost { get => Value.CombatArtFields.DurabilityCost; set => Update(Value with { CombatArtFields = Value.CombatArtFields with { DurabilityCost = value } }); }
    public bool ArtEffectiveness { get => Value.CombatArtFields.Effectiveness; set => Update(Value with { CombatArtFields = Value.CombatArtFields with { Effectiveness = value } }); }
    public bool ArtEffects { get => Value.CombatArtFields.Effects; set => Update(Value with { CombatArtFields = Value.CombatArtFields with { Effects = value } }); }
    public bool ArtHit { get => Value.CombatArtFields.Hit; set => Update(Value with { CombatArtFields = Value.CombatArtFields with { Hit = value } }); }
    public bool ArtMight { get => Value.CombatArtFields.Might; set => Update(Value with { CombatArtFields = Value.CombatArtFields with { Might = value } }); }
    public bool AttackCrit { get => Value.AttackFields.Crit; set => Update(Value with { AttackFields = Value.AttackFields with { Crit = value } }); }
    public bool AttackDamageType { get => Value.AttackFields.DamageType; set => Update(Value with { AttackFields = Value.AttackFields with { DamageType = value } }); }
    public bool AttackDoubleAttack { get => Value.AttackFields.DoubleAttack; set => Update(Value with { AttackFields = Value.AttackFields with { DoubleAttack = value } }); }
    public bool AttackEffectiveness { get => Value.AttackFields.Effectiveness; set => Update(Value with { AttackFields = Value.AttackFields with { Effectiveness = value } }); }
    public bool AttackHit { get => Value.AttackFields.Hit; set => Update(Value with { AttackFields = Value.AttackFields with { Hit = value } }); }
    public bool AttackIgnoreDefense { get => Value.AttackFields.IgnoreDefense; set => Update(Value with { AttackFields = Value.AttackFields with { IgnoreDefense = value } }); }
    public bool AttackLeaveAtOneHp { get => Value.AttackFields.LeaveAtOneHp; set => Update(Value with { AttackFields = Value.AttackFields with { LeaveAtOneHp = value } }); }
    public bool AttackMight { get => Value.AttackFields.Might; set => Update(Value with { AttackFields = Value.AttackFields with { Might = value } }); }
    public bool AttackPreserveBows { get => Value.AttackFields.PreserveBows; set => Update(Value with { AttackFields = Value.AttackFields with { PreserveBows = value } }); }
    public bool AttackPreserveGauntlets { get => Value.AttackFields.PreserveGauntlets; set => Update(Value with { AttackFields = Value.AttackFields with { PreserveGauntlets = value } }); }
    public bool AttackRange { get => Value.AttackFields.Range; set => Update(Value with { AttackFields = Value.AttackFields with { Range = value } }); }
    public bool AttackStatusEffects { get => Value.AttackFields.StatusEffects; set => Update(Value with { AttackFields = Value.AttackFields with { StatusEffects = value } }); }
    public bool AttackUses { get => Value.AttackFields.Uses; set => Update(Value with { AttackFields = Value.AttackFields with { Uses = value } }); }
    public bool AttackWeight { get => Value.AttackFields.Weight; set => Update(Value with { AttackFields = Value.AttackFields with { Weight = value } }); }
    public bool IncludeAllBattalionStatBoosts { get => Value.IncludeAllBattalionStatBoosts; set => Update(Value with { IncludeAllBattalionStatBoosts = value }); }
    public bool RandomizeBattalionBaseBoosts { get => Value.RandomizeBattalionBaseBoosts; set => Update(Value with { RandomizeBattalionBaseBoosts = value }); }
    public bool RandomizeBattalionEndurance { get => Value.RandomizeBattalionEndurance; set => Update(Value with { RandomizeBattalionEndurance = value }); }
    public bool RandomizeBattalionGambits { get => Value.RandomizeBattalionGambits; set => Update(Value with { RandomizeBattalionGambits = value }); }
    public bool RandomizeBattalionGrowthBoosts { get => Value.RandomizeBattalionGrowthBoosts; set => Update(Value with { RandomizeBattalionGrowthBoosts = value }); }
    public bool RandomizeBattalionStatBoosts { get => Value.RandomizeBattalionStatBoosts; set => Update(Value with { RandomizeBattalionStatBoosts = value }); }
    public bool RandomizeCombatArtStats { get => Value.RandomizeCombatArtStats; set => Update(Value with { RandomizeCombatArtStats = value }); }
    public bool RandomizeGambits { get => Value.RandomizeGambits; set => Update(Value with { RandomizeGambits = value }); }
    public bool RandomizeMonsterAttacks { get => Value.RandomizeMonsterAttacks; set => Update(Value with { RandomizeMonsterAttacks = value }); }
    public bool RandomizeMonsterBarrierAbilities { get => Value.RandomizeMonsterBarrierAbilities; set => Update(Value with { RandomizeMonsterBarrierAbilities = value }); }
    public bool RandomizeMonsterBarrierBreakItems { get => Value.RandomizeMonsterBarrierBreakItems; set => Update(Value with { RandomizeMonsterBarrierBreakItems = value }); }
    public bool RandomizeMonsterLatentAbilities { get => Value.RandomizeMonsterLatentAbilities; set => Update(Value with { RandomizeMonsterLatentAbilities = value }); }
    public bool RandomizeSpellStats { get => Value.RandomizeSpellStats; set => Update(Value with { RandomizeSpellStats = value }); }
    public bool RandomizeTurrets { get => Value.RandomizeTurrets; set => Update(Value with { RandomizeTurrets = value }); }
    public bool RandomizeWeaponStats { get => Value.RandomizeWeaponStats; set => Update(Value with { RandomizeWeaponStats = value }); }
    public bool RandomizeCrestNumbers { get => Value.RandomizeCrestNumbers; set => Update(Value with { RandomizeCrestNumbers = value }); }
    public bool RandomizeAbilityNumbers { get => Value.RandomizeAbilityNumbers; set => Update(Value with { RandomizeAbilityNumbers = value }); }
}

public sealed partial class TextAndMusicSettingsEditor(ProfileSettingsEditor editor) : ProfileSettingsSection(editor)
{
    private const int UpdateText = 1;
    private const int ShuffleText = 2;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUpdatingText), nameof(IsShufflingText))]
    private int _textModeIndex = HasShuffleOptions(editor.Value) ? ShuffleText : HasUpdateOptions(editor.Value) ? UpdateText : 0;

    public bool LoadedMixedTextOptions { get; } = HasShuffleOptions(editor.Value) && HasUpdateOptions(editor.Value);
    public bool IsUpdatingText => TextModeIndex == UpdateText;
    public bool IsShufflingText => TextModeIndex == ShuffleText;

    internal RandomizerSettings ApplyTextMode(RandomizerSettings settings) => settings with
    {
        RewriteBasicMessageText = IsUpdatingText,
        RewriteTextQualityOfLife = IsUpdatingText && settings.RewriteTextQualityOfLife,
        RandomizeMessageText = IsShufflingText && settings.RandomizeMessageText,
        RandomizeScriptText = IsShufflingText && settings.RandomizeScriptText,
        RandomizeGroupWorkScriptText = IsShufflingText && settings.RandomizeGroupWorkScriptText,
        RandomizeTutorialScriptText = IsShufflingText && settings.RandomizeTutorialScriptText,
        RandomizeBattleScriptText = IsShufflingText && settings.RandomizeBattleScriptText,
        RandomizeArchiveText = IsShufflingText && settings.RandomizeArchiveText,
        PoolTextSources = IsShufflingText && settings.PoolTextSources,
        PreserveStringLengths = IsShufflingText && settings.PreserveStringLengths
    };

    private static bool HasUpdateOptions(RandomizerSettings settings) => settings.RewriteBasicMessageText || settings.RewriteTextQualityOfLife;

    private static bool HasShuffleOptions(RandomizerSettings settings) => settings.RandomizeMessageText || settings.RandomizeScriptText
        || settings.RandomizeGroupWorkScriptText || settings.RandomizeTutorialScriptText || settings.RandomizeBattleScriptText || settings.RandomizeArchiveText;

    public bool PoolTextSources { get => Value.PoolTextSources; set => Update(Value with { PoolTextSources = value }); }
    public bool PreserveStringLengths { get => Value.PreserveStringLengths; set => Update(Value with { PreserveStringLengths = value }); }
    public bool RandomizeArchiveText { get => Value.RandomizeArchiveText; set => Update(Value with { RandomizeArchiveText = value }); }
    public bool RandomizeBattleMusic { get => Value.RandomizeBattleMusic; set => Update(Value with { RandomizeBattleMusic = value }); }
    public bool RandomizeBattleScriptText { get => Value.RandomizeBattleScriptText; set => Update(Value with { RandomizeBattleScriptText = value }); }
    public bool RandomizeGroupWorkScriptText { get => Value.RandomizeGroupWorkScriptText; set => Update(Value with { RandomizeGroupWorkScriptText = value }); }
    public bool RandomizeMessageText { get => Value.RandomizeMessageText; set => Update(Value with { RandomizeMessageText = value }); }
    public bool RandomizeScriptText { get => Value.RandomizeScriptText; set => Update(Value with { RandomizeScriptText = value }); }
    public bool RandomizeTutorialScriptText { get => Value.RandomizeTutorialScriptText; set => Update(Value with { RandomizeTutorialScriptText = value }); }
    public bool RewriteTextQualityOfLife { get => Value.RewriteTextQualityOfLife; set => Update(Value with { RewriteTextQualityOfLife = value }); }
}

public sealed class ShopsSettingsEditor(ProfileSettingsEditor editor) : ProfileSettingsSection(editor)
{
    public bool RandomizeAnnaShopPrices { get => Value.RandomizeAnnaShopPrices; set => Update(Value with { RandomizeAnnaShopPrices = value }); }
    public bool RandomizeAnnaShopStock { get => Value.RandomizeAnnaShopStock; set => Update(Value with { RandomizeAnnaShopStock = value }); }
    public bool RandomizeBattalionShopPrices { get => Value.RandomizeBattalionShopPrices; set => Update(Value with { RandomizeBattalionShopPrices = value }); }
    public bool RandomizeBattalionShopStock { get => Value.RandomizeBattalionShopStock; set => Update(Value with { RandomizeBattalionShopStock = value }); }
    public bool RandomizeForgeCosts { get => Value.RandomizeForgeCosts; set => Update(Value with { RandomizeForgeCosts = value }); }
    public bool RandomizeForgeMaterials { get => Value.RandomizeForgeMaterials; set => Update(Value with { RandomizeForgeMaterials = value }); }
    public bool RandomizeForgeProfessorLevels { get => Value.RandomizeForgeProfessorLevels; set => Update(Value with { RandomizeForgeProfessorLevels = value }); }
    public bool RandomizeForgeRecipes { get => Value.RandomizeForgeRecipes; set => Update(Value with { RandomizeForgeRecipes = value }); }
    public bool RandomizeInfluencerCosts { get => Value.RandomizeInfluencerCosts; set => Update(Value with { RandomizeInfluencerCosts = value }); }
    public bool RandomizeItemShopPrices { get => Value.RandomizeItemShopPrices; set => Update(Value with { RandomizeItemShopPrices = value }); }
    public bool RandomizeItemShopStock { get => Value.RandomizeItemShopStock; set => Update(Value with { RandomizeItemShopStock = value }); }
    public bool RandomizeMerchantShopStock { get => Value.RandomizeMerchantShopStock; set => Update(Value with { RandomizeMerchantShopStock = value }); }
    public bool RandomizePaganAltarPrices { get => Value.RandomizePaganAltarPrices; set => Update(Value with { RandomizePaganAltarPrices = value }); }
    public bool RandomizePaganAltarStock { get => Value.RandomizePaganAltarStock; set => Update(Value with { RandomizePaganAltarStock = value }); }
    public bool PreserveShopCertificationSeals { get => Value.PreserveShopCertificationSeals; set => Update(Value with { PreserveShopCertificationSeals = value }); }
    public bool RandomizeRepairRequirements { get => Value.RandomizeRepairRequirements; set => Update(Value with { RandomizeRepairRequirements = value }); }
    public bool RandomizeSaintStatueCosts { get => Value.RandomizeSaintStatueCosts; set => Update(Value with { RandomizeSaintStatueCosts = value }); }
    public bool RandomizeSaintStatuePerks { get => Value.RandomizeSaintStatuePerks; set => Update(Value with { RandomizeSaintStatuePerks = value }); }
    public bool RandomizeWeaponShopPrices { get => Value.RandomizeWeaponShopPrices; set => Update(Value with { RandomizeWeaponShopPrices = value }); }
    public bool RandomizeWeaponShopStock { get => Value.RandomizeWeaponShopStock; set => Update(Value with { RandomizeWeaponShopStock = value }); }
}

public sealed partial class DifficultySettingsEditor(ProfileSettingsEditor editor) : ProfileSettingsSection(editor)
{
    public bool AmplifyMaddening { get => Value.AmplifyMaddening; set => Update(Value with { AmplifyMaddening = value }); }
    [ObservableProperty] private string _maddeningAmplificationPercentage = editor.Value.MaddeningAmplificationPercentage.ToString();
    public bool ScaleScenarioLevels { get => Value.ScaleScenarioLevels; set => Update(Value with { ScaleScenarioLevels = value }); }
    [ObservableProperty] private string _scenarioLevelMultiplierPercentage = editor.Value.ScenarioLevelMultiplierPercentage.ToString();
}
