using Fe3hRandomizer.Application;
using Fe3hRandomizer.Models;
using Fe3hRandomizer.ViewModels;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class RandomizerProfileValidatorTests
{
    [Fact]
    public void SettingsEditor_DerivesRetiredParentOptionsFromVisibleChoices()
    {
        var editor = new ProfileSettingsEditor(RandomizerSettings.UnchangedExport with
        {
            RandomizeSpecialCharacterSupportBonuses = true,
            PreserveAlliedGenericAbilitySlots = true,
            RandomizeCalendarSchedule = true,
            RandomizeClassIdentityData = true
        });
        Assert.True(editor.TryBuild(out var disabled, out _));
        Assert.Equal(RandomizerSettings.UnchangedExport, disabled);

        editor.Characters.RandomizeCharacterSupportBonuses = true;
        editor.Characters.RandomizeCharacterSkills = true;
        editor.Monastery.RandomizeFishingEvents = true;
        editor.Classes.RandomizeClassMovementTypes = true;
        Assert.True(editor.TryBuild(out var enabled, out _));
        Assert.True(enabled.RandomizeSpecialCharacterSupportBonuses);
        Assert.True(enabled.RandomizeCalendarSchedule);
        Assert.True(enabled.RandomizeClassIdentityData);
        Assert.True(enabled.PreserveAlliedGenericAbilitySlots);
    }

    [Fact]
    public void SettingsEditor_AdaptsLegacyOptionsToTheVisibleControls()
    {
        var editor = new ProfileSettingsEditor(RandomizerSettings.UnchangedExport with
        {
            RandomizeCharacterClassProgression = true,
            RandomizeCharacterBiography = true,
            RandomizeProfessorLevels = true,
            RandomizeEnemyCharacterSupportBonuses = true,
            RandomizeEnemyCharacterSpells = true,
            RandomizeEnemyCharacterPersonalAbilities = true,
            RandomizeAlliedMapSpells = true,
            RandomizeEnemyMapNonWeaponInventory = true,
            ForceEnemyCommanderMapAbilitiesAndCombatArts = true,
            RandomizeClassUtilityData = true
        });
        Assert.True(editor.TryBuild(out var settings, out _));
        Assert.True(settings.RandomizeCharacterStartingClasses);
        Assert.True(settings.RandomizeCharacterClassProgression);
        Assert.True(settings.RandomizeCharacterBirthdays);
        Assert.False(settings.RandomizeCharacterAges || settings.RandomizeCharacterHeights);
        Assert.True(settings.RandomizeProfessorMonthlyFunds && settings.RandomizeProfessorExperienceRequirements);
        Assert.False(settings.RandomizeEnemyCharacterSupportBonuses);
        Assert.False(settings.RandomizeEnemyCharacterSpells);
        Assert.True(settings.RandomizeEnemyPersonalAbilities);
        Assert.False(settings.RandomizeAlliedMapSpells);
        Assert.True(settings.RandomizeEnemyMapEquipment && settings.RandomizeEnemyMapItems);
        Assert.True(settings.ForceEnemyCommanderMapAbilities && settings.ForceEnemyCommanderMapCombatArts);
        Assert.True(settings.RandomizeClassMasteryRequirements && settings.RandomizeClassExperienceYields);
        Assert.False(settings.RandomizeClassUtilityData);

        editor.Characters.RandomizeCharacterStartingClasses = false;
        Assert.True(editor.TryBuild(out settings, out _));
        Assert.False(settings.RandomizeCharacterClassProgression);
    }

    [Fact]
    public void SettingsEditor_UpdateDescriptionsEnablesBasicEditsByItself()
    {
        var editor = new ProfileSettingsEditor(RandomizerSettings.UnchangedExport);
        editor.TextAndMusic.TextModeIndex = 1;

        Assert.True(editor.TryBuild(out var settings, out _));
        Assert.True(settings.RewriteBasicMessageText);
        Assert.False(settings.RewriteTextQualityOfLife);
    }

    [Fact]
    public void SettingsEditor_ExportsOnlyTheSelectedTextModeAndKeepsMusicIndependent()
    {
        var editor = new ProfileSettingsEditor(RandomizerSettings.UnchangedExport with
        {
            RandomizeScriptText = true,
            RandomizeArchiveText = true,
            PoolTextSources = true,
            RewriteBasicMessageText = true,
            RewriteTextQualityOfLife = true,
            RandomizeBattleMusic = true
        });

        Assert.True(editor.TextAndMusic.LoadedMixedTextOptions);
        Assert.True(editor.TextAndMusic.IsShufflingText);
        Assert.True(editor.TryBuild(out var shuffled, out _));
        Assert.True(shuffled.RandomizeScriptText);
        Assert.True(shuffled.RandomizeArchiveText);
        Assert.True(shuffled.PoolTextSources);
        Assert.False(shuffled.RewriteBasicMessageText);
        Assert.False(shuffled.RewriteTextQualityOfLife);

        editor.TextAndMusic.TextModeIndex = 1;
        Assert.True(editor.TryBuild(out var edited, out _));
        Assert.True(edited.RewriteBasicMessageText);
        Assert.True(edited.RewriteTextQualityOfLife);
        Assert.False(edited.RandomizeScriptText);
        Assert.False(edited.RandomizeArchiveText);
        Assert.False(edited.PoolTextSources);

        editor.TextAndMusic.TextModeIndex = 0;
        Assert.True(editor.TryBuild(out var unchanged, out _));
        Assert.Equal(RandomizerSettings.UnchangedExport with { RandomizeBattleMusic = true }, unchanged);
    }

    [Fact]
    public void SettingsEditor_StatCapModesAreIndependentAndMutuallyExclusive()
    {
        var editor = new ProfileSettingsEditor(RandomizerSettings.UnchangedExport);
        editor.Characters.AlliedCapMode = 1;
        editor.Characters.EnemyCapMode = 2;
        Assert.True(editor.TryBuild(out var settings, out _));
        Assert.True(settings.RandomizeCharacterCaps);
        Assert.False(settings.RemoveAlliedCharacterCaps);
        Assert.False(settings.RandomizeEnemyCharacterCaps);
        Assert.True(settings.RemoveEnemyCharacterCaps);

        editor.Characters.AlliedCapMode = 2;
        editor.Characters.EnemyCapMode = 0;
        Assert.True(editor.TryBuild(out settings, out _));
        Assert.False(settings.RandomizeCharacterCaps);
        Assert.True(settings.RemoveAlliedCharacterCaps);
        Assert.False(settings.RandomizeEnemyCharacterCaps);
        Assert.False(settings.RemoveEnemyCharacterCaps);
    }

    [Fact]
    public void SettingsEditor_RoundTripsProfileAndAppliesTypedEdits()
    {
        var defaults = RandomizerSettings.UnchangedExport;
        Assert.True(new ProfileSettingsEditor(defaults).TryBuild(out var unchanged, out _));
        Assert.Equal(defaults, unchanged);

        var loaded = defaults with
        {
            RandomizeCharacterCaps = true,
            RandomizeEnemyMapEquipment = true,
            RandomizeBattleScriptText = true,
            RandomizeCombatArtStats = true,
            ClassBaseStatTiers = ClassTiers.Advanced,
            MapDeploymentSelectionPercentage = 2.055m,
            AttackFields = defaults.AttackFields with { Range = false },
            CombatArtFields = defaults.CombatArtFields with { Range = false }
        };
        var editor = new ProfileSettingsEditor(loaded);
        Assert.True(editor.TryBuild(out var copy, out _));
        Assert.Equal(loaded, copy);
        Assert.True(editor.TextAndMusic.RandomizeBattleScriptText);
        Assert.True(editor.Combat.RandomizeCombatArtStats);
        Assert.True(editor.Classes.BaseStatTierSelection.Advanced);

        editor.Characters.RemoveAlliedCharacterCaps = true;
        editor.Classes.BaseStatTierSelection.Master = true;
        editor.Combat.AttackRange = true;
        editor.BattleMaps.MapDeploymentSelectionPercentage = "20";
        Assert.True(editor.TryBuild(out var edited, out _));
        Assert.Equal(loaded with
        {
            RemoveAlliedCharacterCaps = true,
            RandomizeCharacterCaps = false,
            ClassBaseStatTiers = ClassTiers.Advanced | ClassTiers.Master,
            MapDeploymentSelectionPercentage = 20,
            AttackFields = loaded.AttackFields with { Range = true },
            CombatArtFields = loaded.CombatArtFields with { Range = true }
        }, edited);

        editor.BattleMaps.MapDeploymentSelectionPercentage = "101";
        Assert.False(editor.TryBuild(out _, out var error));
        var invalidProfile = RandomizerProfile.Default with { Settings = edited with { MapDeploymentSelectionPercentage = 101 } };
        var diagnostic = Assert.Single(new RandomizerProfileValidator().Validate(invalidProfile).Diagnostics);
        Assert.Equal("PROFILE005", diagnostic.Code);
        Assert.Equal(diagnostic.Message, error);
    }

    [Fact]
    public void ExportOptions_RequiresSeedOnlyForActiveRandomizations()
    {
        var settings = RandomizerSettings.UnchangedExport with
        {
            ScaleScenarioLevels = true,
            RewriteBasicMessageText = true,
            RandomizeFacultyTraining = true,
            RandomizeClassBaseStats = true,
            ClassBaseStatTiers = ClassTiers.None,
            RandomizeEnemyCommanderMapDeployments = true
        };
        var options = new ExportOptions(settings);
        Assert.True(options.BattleMaps.Enabled);
        Assert.False(options.RequiresSeed);

        Assert.True(new ExportOptions(settings with { RandomizeEnemyMapDeployments = true }).RequiresSeed);
        Assert.True(new ExportOptions(settings with { RewriteTextQualityOfLife = true }).RequiresSeed);
        Assert.True(new ExportOptions(settings with { RandomizeBattleScriptText = true }).RequiresSeed);
        Assert.True(new ExportOptions(settings with { RandomizeProfessorMonthlyFunds = true }).RequiresSeed);
    }

    [Fact]
    public void ExportOptions_AppliesLegacyInventoryFallbackPerSide()
    {
        var options = new ExportOptions(RandomizerSettings.UnchangedExport with
        {
            RandomizeAlliedMapNonWeaponInventory = true,
            RandomizeEnemyMapNonWeaponInventory = true,
            RandomizeEnemyMapEquipment = true
        }).BattleMaps;

        Assert.True(options.AlliedInventory.Equipment);
        Assert.True(options.AlliedInventory.Items);
        Assert.True(options.EnemyInventory.Equipment);
        Assert.False(options.EnemyInventory.Items);
        Assert.True(options.RequiresSeed);
    }

    [Theory]
    [InlineData(-1, 150, 10, 0, 20)]
    [InlineData(50, -1, 10, 0, 20)]
    [InlineData(50, 150, 101, 0, 20)]
    [InlineData(50, 150, 10, 30, 20)]
    [InlineData(50, 150, 10, 0, 10000)]
    public void RejectsOutOfRangeNumericSettings(int maddening, int levelMultiplier, int deploymentSelection, int extraEnemyMinimum, int extraEnemyMaximum)
    {
        var profile = RandomizerProfile.Default with
        {
            Settings = RandomizerProfile.Default.Settings with
            {
                MaddeningAmplificationPercentage = maddening,
                ScenarioLevelMultiplierPercentage = levelMultiplier,
                MapDeploymentSelectionPercentage = deploymentSelection,
                ExtraBattleMapEnemiesMinimumPercentage = extraEnemyMinimum,
                ExtraBattleMapEnemiesMaximumPercentage = extraEnemyMaximum
            }
        };

        var result = new RandomizerProfileValidator().Validate(profile);

        Assert.False(result.IsValid);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code.StartsWith("PROFILE", StringComparison.Ordinal));
    }

    [Fact]
    public void LevelMultiplierAcceptsTwoHundredAndRejectsTheNextFraction()
    {
        var profile = RandomizerProfile.Default;
        var validator = new RandomizerProfileValidator();
        Assert.True(validator.Validate(profile with
        {
            Settings = profile.Settings with { ScenarioLevelMultiplierPercentage = 200m }
        }).IsValid);
        Assert.Contains(validator.Validate(profile with
        {
            Settings = profile.Settings with { ScenarioLevelMultiplierPercentage = 200.001m }
        }).Diagnostics, diagnostic => diagnostic.Code == "PROFILE004");
    }

    [Fact]
    public async Task ProfileStoreRoundTripsLegacyBattleMapControlValues()
    {
        var path = Path.GetTempFileName();
        try
        {
            var profile = RandomizerProfile.Default with
            {
                Settings = RandomizerProfile.Default.Settings with
                {
                    MapDeploymentSelectionPercentage = 2.375m,
                    ExtraBattleMapEnemiesMinimumPercentage = 250,
                    ExtraBattleMapEnemiesMaximumPercentage = 9_999
                }
            };
            var store = new ProfileStore();
            await store.SaveAsync(profile, path);
            Assert.Equal(profile, await store.LoadAsync(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task AppearanceRestrictionsRoundTripAndExistingShuffleProfilesKeepBothRestrictions()
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new ProfileStore();
            await File.WriteAllTextAsync(path, """
                {"SchemaVersion":132,"Seed":42,"Settings":{"RandomizeCharacterAssetPackages":true}}
                """);
            var migrated = await store.LoadAsync(path);
            Assert.True(migrated.Settings.MatchAppearanceGender);
            Assert.True(migrated.Settings.MatchAppearanceAgeGroup);
            var edited = migrated with { Settings = migrated.Settings with { MatchAppearanceAgeGroup = false } };
            await store.SaveAsync(edited, path);
            Assert.Equal(edited, await store.LoadAsync(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ProfileStoreRejectsInvalidCurrentProfileBeforeSaving()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe3h-profile-{Guid.NewGuid():N}.json");
        try
        {
            var invalid = RandomizerProfile.Default with { Settings = RandomizerProfile.Default.Settings with { ScenarioLevelMultiplierPercentage = -1 } };
            await Assert.ThrowsAsync<InvalidDataException>(() => new ProfileStore().SaveAsync(invalid, path));
            Assert.False(File.Exists(path));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task ProfileStoreRoundTripsFractionalDifficultyPercentages()
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new ProfileStore();
            var profile = RandomizerProfile.Default with
            {
                Settings = RandomizerProfile.Default.Settings with
                {
                    MaddeningAmplificationPercentage = 50.125m,
                    ScenarioLevelMultiplierPercentage = 25.375m
                }
            };
            await store.SaveAsync(profile, path);
            Assert.Equal(profile, await store.LoadAsync(path));
            Assert.True(new RandomizerProfileValidator().Validate(profile with
            {
                Settings = profile.Settings with { ScenarioLevelMultiplierPercentage = 0 }
            }).IsValid);
        }
        finally { File.Delete(path); }
    }
}
