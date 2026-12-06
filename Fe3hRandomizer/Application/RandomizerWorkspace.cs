using System.Text.Json;
using System.Security.Cryptography;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class RandomizerWorkspace(PersonDataFormat personDataFormat, ClassDataFormat classDataFormat, GrowthDataFormat growthDataFormat, ScenarioDataFormat scenarioDataFormat, ItemDataFormat itemDataFormat, PatchMetadataWorkspace patchMetadataWorkspace, GameFileCatalog gameFileCatalog, GameFileLoader gameFileLoader, PatchLayerExporter patchLayerExporter, MaddeningGrowthAmplifier maddeningGrowthAmplifier, ScenarioLevelScaler scenarioLevelScaler, WeaponStatRandomizer weaponStatRandomizer, CharacterGrowthRandomizer characterGrowthRandomizer, CharacterBaseRandomizer characterBaseRandomizer, CharacterCapRandomizer characterCapRandomizer, CharacterMovementRandomizer characterMovementRandomizer, CharacterCrestRandomizer characterCrestRandomizer, CharacterStartingRankRandomizer characterStartingRankRandomizer, CharacterProficiencyRandomizer characterProficiencyRandomizer, CharacterSpellRandomizer characterSpellRandomizer, CharacterSkillRandomizer characterSkillRandomizer, CharacterCombatArtRandomizer characterCombatArtRandomizer, CharacterWeaponLoadoutRandomizer characterWeaponLoadoutRandomizer, ClassPlayerGrowthRandomizer classPlayerGrowthRandomizer, ClassStatBoostRandomizer classStatBoostRandomizer, ClassBaseStatRandomizer classBaseStatRandomizer, ClassUtilityDataRandomizer classUtilityDataRandomizer, ClassEnemyGrowthRandomizer classEnemyGrowthRandomizer, ClassMountBoostRandomizer classMountBoostRandomizer, ClassDefaultSpellRandomizer classDefaultSpellRandomizer, ClassAbilityRandomizer classAbilityRandomizer, ClassDefaultEquippedAbilityRandomizer classDefaultEquippedAbilityRandomizer, ClassCertificationItemRandomizer classCertificationItemRandomizer, ClassCertificationRequirementRandomizer classCertificationRequirementRandomizer, ClassGenderRestrictionRemover classGenderRestrictionRemover, ExportVerifier exportVerifier)
{
    public async Task<WorkspaceStatus> LoadAsync(string folderPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);
        if (!Directory.Exists(folderPath)) return new(folderPath, null, null, null, null, null, null, null, null, new ValidationResult([new(DiagnosticSeverity.Error, "WORKSPACE001", "The selected romfs folder does not exist.")]));
        var patchMetadata = await patchMetadataWorkspace.LoadAsync(Path.Combine(folderPath, "patch4"), cancellationToken);
        var personDescriptor = gameFileCatalog.Get(GameFileId.PersonData);
        var classDescriptor = gameFileCatalog.Get(GameFileId.ClassData);
        var personRelativePath = Path.Combine("patch4", personDescriptor.ExpectedPatchPath.Replace('/', Path.DirectorySeparatorChar));
        var classRelativePath = Path.Combine("patch4", classDescriptor.ExpectedPatchPath.Replace('/', Path.DirectorySeparatorChar));
        if (!patchMetadata.Validation.IsValid) return new(folderPath, personRelativePath, classRelativePath, null, null, null, null, null, patchMetadata, patchMetadata.Validation);
        var data0Path = Path.Combine(folderPath, "DATA0.bin");
        var data1Path = Path.Combine(folderPath, "DATA1.bin");
        try
        {
            var data0 = await File.ReadAllBytesAsync(data0Path, cancellationToken);
            var personFile = await gameFileLoader.LoadAsync(personDescriptor, patchMetadata, folderPath, data0, data1Path, cancellationToken);
            var classFile = await gameFileLoader.LoadAsync(classDescriptor, patchMetadata, folderPath, data0, data1Path, cancellationToken);
            var personData = new PersonDataDocument(personFile.SourceDescription, personFile.Bytes);
            var classData = new ClassDataDocument(classFile.SourceDescription, classFile.Bytes);
            var resolvedPersonRelativePath = personFile.Source == GameFileSource.PatchReplacement ? Path.GetRelativePath(folderPath, personFile.SourceDescription) : personRelativePath;
            var resolvedClassRelativePath = classFile.Source == GameFileSource.PatchReplacement ? Path.GetRelativePath(folderPath, classFile.SourceDescription) : classRelativePath;
            ItemDataDocument? itemData = null;
            if (patchMetadata.Replacements.Any(entry => entry.Data0EntryIndex == gameFileCatalog.Get(GameFileId.ItemData).Data0Index))
            {
                var itemFile = await gameFileLoader.LoadAsync(gameFileCatalog.Get(GameFileId.ItemData), patchMetadata, folderPath, data0, data1Path, cancellationToken);
                itemData = new(itemFile.SourceDescription, itemFile.Bytes);
            }
            GrowthDataDocument? growthData = null; ScenarioDataDocument? scenarioData = null;
            if (patchMetadata.Replacements.Any(entry => entry.Data0EntryIndex == gameFileCatalog.Get(GameFileId.GrowthData).Data0Index) && patchMetadata.Replacements.Any(entry => entry.Data0EntryIndex == gameFileCatalog.Get(GameFileId.ScenarioData).Data0Index))
            {
                var growthFile = await gameFileLoader.LoadAsync(gameFileCatalog.Get(GameFileId.GrowthData), patchMetadata, folderPath, data0, data1Path, cancellationToken);
                var scenarioFile = await gameFileLoader.LoadAsync(gameFileCatalog.Get(GameFileId.ScenarioData), patchMetadata, folderPath, data0, data1Path, cancellationToken);
                growthData = new(growthFile.SourceDescription, growthFile.Bytes); scenarioData = new(scenarioFile.SourceDescription, scenarioFile.Bytes);
            }
            var diagnostics = new List<Diagnostic>([.. personDataFormat.ValidateKnownTables(personData).Diagnostics, .. classDataFormat.ValidateKnownTables(classData).Diagnostics]);
            if (itemData is not null) diagnostics.AddRange(itemDataFormat.ValidateWeaponTable(itemData).Diagnostics);
            if (growthData is not null && scenarioData is not null)
            {
                diagnostics.AddRange(growthDataFormat.ValidateExperienceTable(growthData).Diagnostics);
                diagnostics.AddRange(scenarioDataFormat.ValidateScenarioTable(scenarioData).Diagnostics);
            }
            return new(folderPath, resolvedPersonRelativePath, resolvedClassRelativePath, personData, classData, itemData, growthData, scenarioData, patchMetadata, new(diagnostics));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return new(folderPath, personRelativePath, classRelativePath, null, null, null, null, null, patchMetadata, new([new(DiagnosticSeverity.Error, "WORKSPACE003", $"Known game files could not be loaded: {exception.Message}")]));
        }
    }

    public Task<ExportResult> ExportGeneratedModAsync(WorkspaceStatus workspace, string destination, RandomizerProfile profile,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);
        var timestamp = DateTimeOffset.Now;
        var name = FormattableString.Invariant($"Randomizer Mod {timestamp:yyyy-MM-dd HHmmss}");
        var directory = Path.Combine(destination, name);
        if (Path.Exists(directory))
        {
            var suffix = Guid.NewGuid().ToString("N")[..8];
            directory = Path.Combine(destination, $"{name} {suffix}");
        }
        return ExportModAsync(workspace, directory, profile, timestamp, cancellationToken);
    }

    public Task<ExportResult> ExportModAsync(WorkspaceStatus workspace, string modDirectory, RandomizerProfile profile,
        CancellationToken cancellationToken = default) =>
        ExportModAsync(workspace, modDirectory, profile, DateTimeOffset.Now, cancellationToken);

    private async Task<ExportResult> ExportModAsync(WorkspaceStatus workspace, string modDirectory, RandomizerProfile profile,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentException.ThrowIfNullOrWhiteSpace(modDirectory);
        if (string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(workspace.FolderPath)),
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(modDirectory)), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a mod folder outside the source romfs folder.");
        var snapshotPath = Path.Combine(modDirectory, FormattableString.Invariant($"settings-{timestamp:yyyy-MM-dd_HHmmss}.json"));
        var result = await ExportCoreAsync(workspace, Path.Combine(modDirectory, "romfs"), profile, snapshotPath, cancellationToken);
        return result with { OutputDirectory = modDirectory };
    }

    public Task<ExportResult> ExportAsync(WorkspaceStatus workspace, string outputDirectory, RandomizerProfile profile,
        CancellationToken cancellationToken = default) =>
        ExportCoreAsync(workspace, outputDirectory, profile, null, cancellationToken);

    private async Task<ExportResult> ExportCoreAsync(WorkspaceStatus workspace, string outputDirectory, RandomizerProfile profile,
        string? snapshotPath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(workspace); ArgumentNullException.ThrowIfNull(profile); ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        new RandomizerProfileValidator().EnsureValid(profile);
        profile = profile.ResolveCapModes();
        if (!workspace.CanExport || workspace.PersonData is null || workspace.ClassData is null || workspace.PatchMetadata is null) throw new InvalidOperationException("A valid workspace is required before export.");
        if (string.Equals(Path.GetFullPath(workspace.FolderPath), Path.GetFullPath(outputDirectory), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The output folder must be different from the source romfs folder.");
        var options = new ExportOptions(profile.Settings);
        if (options.RequiresSeed && profile.Seed is null)
            throw new InvalidOperationException("The selected randomization options require a numeric seed.");
        var seed = profile.Seed.GetValueOrDefault();
        var sourceFiles = new ExportFileLoader(gameFileLoader, gameFileCatalog, workspace.FolderPath, workspace.PatchMetadata, cancellationToken);
        var relativeDataPath = workspace.PersonDataRelativePath ?? PersonDataDocument.ExpectedFileName;
        PatchOutputPolicy.EnsureAllowedRelativePath(relativeDataPath);
        var relativeClassPath = workspace.ClassDataRelativePath ?? ClassDataDocument.ExpectedFileName;
        PatchOutputPolicy.EnsureAllowedRelativePath(relativeClassPath);
        var reportDirectory = snapshotPath is null ? outputDirectory : Path.GetDirectoryName(snapshotPath)!;
        var manifestPath = Path.Combine(reportDirectory, "fe3h-randomizer-manifest.json");
        if (File.Exists(manifestPath)) throw new IOException("Refusing to overwrite an existing export manifest. Choose another output folder.");
        var writeMessageText = options.WriteMessageText;
        var textInputs = await TextExportInput.LoadAsync(workspace.FolderPath, workspace.PatchMetadata,
            profile.Settings, options, cancellationToken);
        var outputDocument = characterGrowthRandomizer.Transform(workspace.PersonData, profile);
        outputDocument = new CharacterAssetPackageRandomizer().Transform(outputDocument, profile, out var appearanceDonors);
        outputDocument = new OutfitColorRandomizer().Transform(outputDocument, profile);
        var identityRewriter = new CharacterIdentityTextRewriter();
        var displayedCharacterNames = identityRewriter.BuildDisplayedNames(appearanceDonors);
        var textDisplayNames = CharacterIdentityTextRewriter.KnownNames.ToDictionary(pair => pair.Key, pair => pair.Value);
        foreach (var (character, name) in displayedCharacterNames) textDisplayNames[character] = name;
        var characterNameReplacements = identityRewriter.BuildNameReplacements(displayedCharacterNames);
        outputDocument = new CharacterBiographyRandomizer().Transform(outputDocument, profile);
        outputDocument = new CharacterAnimationRandomizer().Transform(outputDocument, profile);
        outputDocument = new CharacterModelDataRandomizer().Transform(outputDocument, profile);
        outputDocument = characterBaseRandomizer.Transform(outputDocument, profile);
        outputDocument = new CharacterCapRemover().Transform(outputDocument, profile);
        outputDocument = characterCapRandomizer.Transform(outputDocument, profile);
        outputDocument = characterMovementRandomizer.Transform(outputDocument, profile);
        outputDocument = characterCrestRandomizer.Transform(outputDocument, profile);
        outputDocument = characterProficiencyRandomizer.Transform(outputDocument, profile);
        if (options.AlliedTalents || options.EnemyTalents)
        {
            outputDocument = new CharacterActivityRandomizer().RandomizeBuddingTalents(outputDocument, seed, options.AlliedTalents, options.EnemyTalents,
                profile.Settings.AllowMultipleAlliedBuddingTalents, profile.Settings.AllowMultipleEnemyBuddingTalents,
                randomizeAlliedLessonCounts: profile.Settings.RandomizeBuddingTalentLessonCounts,
                randomizeEnemyLessonCounts: profile.Settings.RandomizeEnemyBuddingTalentLessonCounts);
        }
        outputDocument = characterSpellRandomizer.Transform(outputDocument, profile, out var reasonSchools);
        outputDocument = new CharacterPersonalAbilityRandomizer().Transform(outputDocument, profile, reasonSchools);
        outputDocument = characterSkillRandomizer.Transform(outputDocument, profile, reasonSchools);
        outputDocument = new GenericLearnsetRandomizer().Transform(outputDocument, profile);
        outputDocument = characterCombatArtRandomizer.Transform(outputDocument, profile);
        outputDocument = characterWeaponLoadoutRandomizer.Transform(outputDocument, profile);
        outputDocument = new CharacterSupportBonusRandomizer().Transform(outputDocument, profile);
        outputDocument = new EnemyPersonalAbilityRandomizer().Transform(outputDocument, profile);
        var activities = new CharacterActivityRandomizer();
        if (options.AlliedFaculty || options.EnemyFaculty)
            outputDocument = activities.RandomizeFaculty(outputDocument, options.AlliedFaculty, options.EnemyFaculty);
        if (options.AlliedSeminars || options.EnemySeminars)
            outputDocument = activities.RandomizeSeminars(outputDocument, seed, options.AlliedSeminars, options.EnemySeminars);
        if (options.AlliedGoals || options.EnemyGoals)
            outputDocument = activities.RandomizeGoals(outputDocument, seed, options.AlliedGoals, options.EnemyGoals,
                options.AlliedTalents, options.EnemyTalents, profile.Settings.AllowMultipleAlliedBuddingTalents, profile.Settings.AllowMultipleEnemyBuddingTalents);
        var outputClassData = classPlayerGrowthRandomizer.Transform(workspace.ClassData, profile);
        outputClassData = new ClassSpecialTierPromoter(classDataFormat).Transform(outputClassData, profile);
        outputClassData = classStatBoostRandomizer.Transform(outputClassData, profile);
        outputClassData = classBaseStatRandomizer.Transform(outputClassData, profile);
        outputClassData = classUtilityDataRandomizer.Transform(outputClassData, profile);
        outputClassData = new ClassMasteryRequirementRandomizer(classDataFormat).Transform(outputClassData, profile);
        outputClassData = new ClassExperienceYieldRandomizer(classDataFormat).Transform(outputClassData, profile);
        outputClassData = new ClassIdentityRandomizer(classDataFormat).Transform(outputClassData, profile);
        outputClassData = new ClassTypingRandomizer(classDataFormat).Transform(outputClassData, profile);
        outputClassData = new ClassMovementTypeRandomizer(classDataFormat).Transform(outputClassData, profile);
        outputClassData = new ClassWeaponTypeRandomizer(classDataFormat).Transform(outputClassData, profile);
        outputClassData = new ClassProficiencyRandomizer(classDataFormat).Transform(outputClassData, profile);
        outputClassData = new ClassAdjutantTypeRandomizer(classDataFormat).Transform(outputClassData, profile);
        outputClassData = new ClassTierRequirementRandomizer(classDataFormat).Transform(outputClassData, profile);
        outputClassData = new MonsterBarrierRandomizer(classDataFormat).Transform(outputClassData, profile);
        outputClassData = classEnemyGrowthRandomizer.Transform(outputClassData, profile);
        outputClassData = classMountBoostRandomizer.Transform(outputClassData, profile);
        outputClassData = classDefaultSpellRandomizer.Transform(outputClassData, profile);
        outputClassData = classAbilityRandomizer.Transform(outputClassData, profile);
        outputClassData = classDefaultEquippedAbilityRandomizer.Transform(outputClassData, profile);
        outputClassData = classCertificationItemRandomizer.Transform(outputClassData, profile);
        outputClassData = classCertificationRequirementRandomizer.Transform(outputClassData, profile);
        outputClassData = classGenderRestrictionRemover.Transform(outputClassData, profile);
        outputDocument = new CharacterStartingClassRandomizer(classDataFormat).Transform(outputDocument, outputClassData, profile);
        outputDocument = characterStartingRankRandomizer.Transform(outputDocument, profile, outputClassData);
        outputDocument = new CharacterStartingInventoryRandomizer(classDataFormat).Transform(outputDocument, outputClassData, profile, workspace.ItemData);
        var generatedTextReplacements = new Dictionary<int, string>();
        if (writeMessageText && profile.Settings.RandomizeClassTierRequirements)
            foreach (var (line, text) in TextBinQualityOfLifeRewriter.CreateTierRequirementText(outputClassData, profile.Settings.CertificationLevelTiers))
                generatedTextReplacements[line] = text;
        if (profile.Settings.RewriteTextQualityOfLife)
        {
            var classIndices = classDataFormat.Describe(outputClassData)
                .Where(record => record.IsSupportedForRandomization && LegacyClassDefaults.Group(record) > 0)
                .Select(record => record.Index);
            foreach (var (line, text) in TextBinQualityOfLifeRewriter.CreateClassGrowthText(outputClassData, classIndices))
                generatedTextReplacements[line] = text;
            foreach (var (line, text) in TextBinQualityOfLifeRewriter.CreateCharacterGrowthText(outputDocument,
                profile.Settings.RandomizeCharacterMovementGrowths, profile.Settings.RandomizeEnemyCharacterMovementGrowths))
                generatedTextReplacements[line] = text;
            foreach (var (line, text) in TextBinQualityOfLifeRewriter.CreateScentText(textDisplayNames, seed)) generatedTextReplacements[line] = text;
            foreach (var (line, text) in TextBinQualityOfLifeRewriter.CreateTeaTopicText(seed)) generatedTextReplacements[line] = text;
        }
        outputClassData = new ClassWeaponRestrictionRemover().Transform(outputClassData, profile);
        ActDataDocument? outputActData = null;
        if (profile.Settings.RandomizeClassMounts || profile.Settings.ProvideClassWeaponAnimations || profile.Settings.SetArmoredClassAnimations)
        {
            var actFile = await sourceFiles.LoadAsync(GameFileId.ActData);
            var actData = new ActDataDocument(actFile.SourceDescription, actFile.Bytes);
            var actFormat = new ActDataFormat();
            actData = new ClassWeaponAnimationProvider(actFormat).Transform(actData, profile);
            var result = new ClassMountRandomizer(classDataFormat, actFormat).Transform(outputClassData, actData, profile);
            outputClassData = result.ClassData;
            outputActData = new ClassArmorAnimationSetter(classDataFormat, actFormat).Transform(outputClassData, result.ActData, profile);
        }
        outputClassData = new ClassMapScaleNormalizer(classDataFormat).Transform(outputClassData, profile);
        var replacements = new List<PatchFileReplacement> { new(gameFileCatalog.Get(GameFileId.PersonData).Data0Index, outputDocument.Bytes) };
        if (profile.Settings.RandomizeBattleMusic)
        {
            var bank = await sourceFiles.LoadAsync(GameFileId.BgmSoundBank);
            var shuffled = new BgmRandomizer().Transform(bank.Bytes, seed);
            if (shuffled is not null)
            {
                var compressed = BgmSoundBankFormat.IsCompressed(bank.Bytes);
                var bytes = compressed ? BgmSoundBankFormat.EncodeCompressed(shuffled) : shuffled;
                replacements.Add(new(bank.Descriptor.Data0Index, bytes, bank.Descriptor.ExpectedPatchPath)
                {
                    CompressedPayloadDecodedSize = compressed ? shuffled.LongLength : null
                });
            }
        }
        ItemDataDocument? outputItemData = null;
        var worldSpoilers = new WorldSpoilerData();
        if (outputActData is not null) replacements.Add(new(gameFileCatalog.Get(GameFileId.ActData).Data0Index, outputActData.Bytes));
        if (profile.Settings.RandomizeRecruitmentRequirements || options.UpdateRecruitmentClasses || profile.Settings.RewriteTextQualityOfLife)
        {
            var lobbyFile = await sourceFiles.LoadAsync(GameFileId.LobbyCommon);
            var lobbyData = new LobbyCommonDocument(lobbyFile.SourceDescription, lobbyFile.Bytes);
            var lobbyFormat = new LobbyCommonFormat();
            var recruitmentRandomizer = new RecruitmentRequirementRandomizer(lobbyFormat);
            if (profile.Settings.RandomizeRecruitmentRequirements)
                lobbyData = recruitmentRandomizer.Transform(lobbyData, seed);
            if (options.UpdateRecruitmentClasses)
                lobbyData = recruitmentRandomizer.TransformClassRecommendations(lobbyData, outputDocument, outputClassData, profile);
            if (profile.Settings.RewriteTextQualityOfLife) lobbyData = new TeaTimeQualityOfLifeRewriter().Transform(lobbyData);
            if (profile.Settings.RandomizeRecruitmentRequirements)
                worldSpoilers = worldSpoilers with { RecruitmentRequirements = WorldSpoilerReader.ReadRecruitment(lobbyData) };
            replacements.Add(new(gameFileCatalog.Get(GameFileId.LobbyCommon).Data0Index, lobbyData.Bytes));
        }
        if (options.RandomizeActivity || profile.Settings.UnlockMasterClasses)
        {
            var activityFile = await sourceFiles.LoadAsync(GameFileId.LobbyActivity);
            var activityData = new LobbyActivityDocument(activityFile.SourceDescription, activityFile.Bytes);
            var activityFormat = new LobbyActivityFormat();
            if (profile.Settings.RandomizeChoirProficiencies || profile.Settings.RandomizeCookingProficiencies)
            {
                if (!activityFormat.ValidateCharacterActivityTable(activityData).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported character activity table.");
                activityData = new ActivityProficiencyRandomizer(activityFormat).Transform(activityData, seed, profile.Settings.RandomizeChoirProficiencies, profile.Settings.RandomizeCookingProficiencies);
            }
            if (profile.Settings.RandomizeFishingRewards)
            {
                if (!activityFormat.ValidateFishingTable(activityData).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported fishing reward table.");
                activityData = new FishingRewardRandomizer(activityFormat).Transform(activityData, seed);
            }
            if (profile.Settings.RandomizeGardeningRewards)
            {
                if (!activityFormat.ValidateGardeningTable(activityData).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported gardening reward table.");
                activityData = new GardeningRewardRandomizer(activityFormat).Transform(activityData, seed);
            }
            if (profile.Settings.RandomizeCultivationCosts)
            {
                if (!activityFormat.ValidateCultivationTable(activityData).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported cultivation cost table.");
                activityData = new CultivationCostRandomizer(activityFormat).Transform(activityData, seed);
            }
            if (options.ProfessorLevels.AnyEnabled)
            {
                if (!activityFormat.ValidateProfessorLevelTable(activityData).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported professor-level table.");
                activityData = new ProfessorLevelRandomizer(activityFormat).Transform(activityData, seed, options.ProfessorLevels);
            }
            if (profile.Settings.UnlockMasterClasses)
            {
                if (!activityFormat.ValidateProfessorLevelTable(activityData).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported professor-level table.");
                activityData = new ProfessorLevelRandomizer(activityFormat).UnlockMasterClasses(activityData);
            }
            if (options.Meals.AnyEnabled)
            {
                if (!activityFormat.ValidateMealTables(activityData).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported meal tables.");
                activityData = new MealRandomizer().Transform(activityData, seed, options.Meals);
            }
            worldSpoilers = worldSpoilers with
            {
                FishingRewards = profile.Settings.RandomizeFishingRewards
                    ? WorldSpoilerReader.ReadActivityRewards(activityData, LobbyActivityFormat.FishingTableIndex, rowCount: 30, slotCount: 18) : [],
                GardeningRewards = profile.Settings.RandomizeGardeningRewards
                    ? WorldSpoilerReader.ReadActivityRewards(activityData, LobbyActivityFormat.GardeningTableIndex, rowCount: (int)LobbyActivityFormat.GardeningRecordCount, slotCount: 31) : [],
                ProfessorLevels = options.ProfessorLevels.AnyEnabled || profile.Settings.UnlockMasterClasses
                    ? WorldSpoilerReader.ReadProfessorLevels(activityData) : []
            };
            replacements.Add(new(gameFileCatalog.Get(GameFileId.LobbyActivity).Data0Index, activityData.Bytes));
        }
        if (profile.Settings.RandomizeQuestCurrencyRewards)
        {
            var questFile = await sourceFiles.LoadAsync(GameFileId.LobbyQuest);
            var questData = new LobbyQuestDocument(questFile.SourceDescription, questFile.Bytes);
            var questFormat = new LobbyQuestFormat();
            if (!questFormat.ValidateRewardTables(questData).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported quest reward tables.");
            replacements.Add(new(gameFileCatalog.Get(GameFileId.LobbyQuest).Data0Index, new QuestRewardRandomizer(questFormat).Transform(questData, seed).Bytes));
        }
        if (options.GroupWork.AnyEnabled)
        {
            var file = await sourceFiles.LoadAsync(GameFileId.GroupWorkData);
            var groupWork = new GroupWorkDataDocument(file.SourceDescription, file.Bytes);
            var format = new GroupWorkDataFormat();
            if (!format.Validate(groupWork).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported group-work tables.");
            replacements.Add(new(gameFileCatalog.Get(GameFileId.GroupWorkData).Data0Index, new GroupWorkRandomizer(format).Transform(groupWork, seed, options.GroupWork).Bytes));
        }
        if (options.RandomizeGifts)
        {
            var file = await sourceFiles.LoadAsync(GameFileId.PresentData);
            var present = new PresentDataDocument(file.SourceDescription, file.Bytes); var format = new PresentDataFormat();
            if (profile.Settings.RandomizeGiftPreferences && !format.ValidateGiftPreferences(present).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported gift preference table.");
            if (profile.Settings.RandomizeGiftPrices && !format.ValidateGiftPrices(present).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported gift-price table.");
            if (profile.Settings.RandomizeGiftPreferences) present = new GiftPreferenceRandomizer(format).Transform(present, seed);
            if (profile.Settings.RandomizeGiftPrices) present = new GiftPriceRandomizer(format).Transform(present, seed);
            if (profile.Settings.RewriteTextQualityOfLife && profile.Settings.RandomizeGiftPreferences)
                foreach (var (line, text) in new GiftPreferenceTextRewriter().Create(present, textDisplayNames)) generatedTextReplacements[line] = text;
            if (profile.Settings.RandomizeGiftPreferences)
            {
                var preferences = WorldSpoilerReader.ReadGiftPreferences(present);
                worldSpoilers = worldSpoilers with
                {
                    GiftPreferences = preferences,
                    GiftRecipients = WorldSpoilerReader.ReadGiftRecipients(preferences)
                };
            }
            replacements.Add(new(gameFileCatalog.Get(GameFileId.PresentData).Data0Index, present.Bytes));
        }
        if (profile.Settings.RandomizeCalendarSchedule)
        {
            var calendarFile = await sourceFiles.LoadAsync(GameFileId.CalendarData);
            var calendarData = new CalendarDataDocument(calendarFile.SourceDescription, calendarFile.Bytes);
            var calendarFormat = new CalendarDataFormat();
            if (!calendarFormat.ValidateFreeDayTables(calendarData).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported free-day calendar tables.");
            calendarData = new CalendarScheduleRandomizer(calendarFormat).Transform(calendarData, seed, options.FreeDayEvents);
            replacements.Add(new(gameFileCatalog.Get(GameFileId.CalendarData).Data0Index, calendarData.Bytes));
        }
        if (options.RandomizeItems)
        {
            if (workspace.ItemData is null) throw new InvalidOperationException("A fixed_data.bin patch replacement is required for the selected item-data randomization options.");
            var itemData = workspace.ItemData;
            var fields = profile.Settings.AttackFields;
            if (profile.Settings.RandomizeWeaponStats) itemData = weaponStatRandomizer.Transform(itemData, seed, fields);
            if (profile.Settings.RandomizeSpellStats) itemData = weaponStatRandomizer.TransformSpells(itemData, seed, fields);
            if (profile.Settings.RandomizeTurrets) itemData = weaponStatRandomizer.TransformTurrets(itemData, seed, fields);
            if (profile.Settings.RandomizeGambits) itemData = new GambitRandomizer(itemDataFormat).Transform(itemData, seed, fields);
            if (profile.Settings.RandomizeCombatArtStats)
                itemData = new CombatArtRandomizer(itemDataFormat).Transform(itemData, seed,
                    profile.Settings.CombatArtFields with { Range = fields.Range });
            if (options.Battalions.AnyEnabled)
            {
                itemData = new BattalionRandomizer(new(itemDataFormat), new(itemDataFormat), new(itemDataFormat), new(itemDataFormat))
                    .Transform(itemData, seed, options.Battalions);
            }
            if (profile.Settings.RandomizeBattalionGambits) itemData = new BattalionGambitRandomizer(itemDataFormat).Transform(itemData, seed);
            if (profile.Settings.RandomizeMonsterAttacks) itemData = new BlowRandomizer(itemDataFormat).Transform(itemData, seed, fields);
            if (writeMessageText && (profile.Settings.RandomizeWeaponStats || profile.Settings.RandomizeSpellStats || profile.Settings.RandomizeMonsterAttacks))
                foreach (var (line, text) in new ItemPropertyTextRewriter().Create(itemData, itemDataFormat, profile.Settings.RandomizeWeaponStats, profile.Settings.RandomizeSpellStats, profile.Settings.RandomizeMonsterAttacks)) generatedTextReplacements[line] = text;
            var refreshBattalionDescriptions = options.Battalions.AnyEnabled || profile.Settings.RandomizeBattalionGambits;
            if (writeMessageText && (profile.Settings.RandomizeGambits || profile.Settings.RandomizeCombatArtStats || refreshBattalionDescriptions))
                foreach (var (line, text) in new ItemPropertyTextRewriter().CreateAdvanced(itemData, itemDataFormat, profile.Settings.RandomizeGambits, profile.Settings.RandomizeCombatArtStats, refreshBattalionDescriptions)) generatedTextReplacements[line] = text;
            outputItemData = itemData;
        }
        if (profile.Settings.AmplifyMaddening || profile.Settings.ScaleScenarioLevels || profile.Settings.EnsureEarlyBattleLevels)
        {
            if (workspace.GrowthData is null || workspace.ScenarioData is null) throw new InvalidOperationException("fixed_growthdata.bin and fixed_scenario.bin patch replacements are required for the selected difficulty options.");
            var growthData = workspace.GrowthData; var scenarioData = workspace.ScenarioData;
            if (profile.Settings.AmplifyMaddening) (growthData, scenarioData) = maddeningGrowthAmplifier.Transform(growthData, scenarioData, profile.Settings.MaddeningAmplificationPercentage);
            if (profile.Settings.ScaleScenarioLevels) scenarioData = scenarioLevelScaler.Transform(scenarioData, profile.Settings.ScenarioLevelMultiplierPercentage);
            if (profile.Settings.ScaleScenarioLevels || profile.Settings.EnsureEarlyBattleLevels)
                scenarioData = scenarioLevelScaler.NormalizeEarlyBattleLevels(scenarioData);
            replacements.Add(new(gameFileCatalog.Get(GameFileId.GrowthData).Data0Index, growthData.Bytes));
            replacements.Add(new(gameFileCatalog.Get(GameFileId.ScenarioData).Data0Index, scenarioData.Bytes));
        }
        if (options.BattleMaps.Enabled)
        {
            var chests = await new BattleMapExporter(classDataFormat, itemDataFormat).ExportAsync(sourceFiles, outputClassData,
                profile.Settings, options.BattleMaps, seed, replacements);
            worldSpoilers = worldSpoilers with { MapChests = chests };
        }
        if (options.RandomizeShops)
        {
            var shopFile = await sourceFiles.LoadAsync(GameFileId.ShopData);
            var shopFormat = new ShopDataFormat();
            var shopData = new ShopDataDocument(shopFile.SourceDescription, shopFile.Bytes);
            if (!shopFormat.Validate(shopData).IsValid) throw new InvalidOperationException("A valid shop-data document is required.");
            LegacyShopRules.RestoreWeaponBasePrices(shopData.Bytes, replaceExisting: true);
            if (profile.Settings.RandomizeRepairRequirements)
                shopData = new RepairRequirementRandomizer(shopFormat).Transform(shopData, seed);
            if (options.ShopPrices.AnyEnabled)
                shopData = new WeaponShopPriceRandomizer(shopFormat).Transform(shopData, seed, options.ShopPrices);
            if (profile.Settings.RandomizeInfluencerCosts)
                shopData = new InfluencerCostRandomizer(shopFormat).Transform(shopData, seed);
            if (profile.Settings.RandomizeSaintStatueCosts) shopData = new SaintStatueCostRandomizer(shopFormat).Transform(shopData, seed);
            if (profile.Settings.RandomizeSaintStatuePerks) shopData = new SaintStatuePerkRandomizer(shopFormat).Transform(shopData, seed);
            if (writeMessageText && profile.Settings.RandomizeSaintStatuePerks)
                foreach (var (line, text) in new SaintStatueTextRewriter().Create(shopData)) generatedTextReplacements[line] = text;
            if (options.Forge.Enabled) shopData = new ForgeRecipeRandomizer(shopFormat).Transform(shopData, seed, options.Forge);
            if (options.ShopStock.AnyEnabled)
            {
                shopData = new ShopStockRandomizer(shopFormat).Transform(shopData, seed, options.ShopStock);
            }
            if (profile.Settings.RandomizeSaintStatueCosts || profile.Settings.RandomizeSaintStatuePerks)
                worldSpoilers = worldSpoilers with { SaintStatues = WorldSpoilerReader.ReadStatues(shopData) };
            replacements.Add(new(gameFileCatalog.Get(GameFileId.ShopData).Data0Index, shopData.Bytes));
        }
        if (profile.Settings.RandomizeCrestNumbers || profile.Settings.RandomizeAbilityNumbers)
        {
            var skillFile = await sourceFiles.LoadAsync(GameFileId.SkillData);
            var skillBytes = (byte[])skillFile.Bytes.Clone();
            var skillText = profile.Settings.RewriteBasicMessageText ? generatedTextReplacements : null;
            if (profile.Settings.RandomizeCrestNumbers)
                CrestRateRandomizer.Transform(skillBytes, seed, skillText);
            if (profile.Settings.RandomizeAbilityNumbers)
            {
                var itemData = outputItemData ?? workspace.ItemData
                    ?? throw new InvalidOperationException("Ability randomization requires fixed_data.bin.");
                var itemBytes = (byte[])itemData.Bytes.Clone();
                var msgBytes = textInputs.FirstOrDefault(input => input.IsMessage)?.Bytes
                    ?? await File.ReadAllBytesAsync(Path.Combine(workspace.FolderPath, TextBinRandomizer.RelativePath), cancellationToken);
                new AbilityNumberRandomizer(seed).Transform(skillBytes, itemBytes, msgBytes, skillText);
                outputItemData = itemData with { Bytes = itemBytes };
            }
            replacements.Add(new(skillFile.Descriptor.Data0Index, skillBytes));
        }
        if (outputItemData is not null)
            replacements.Add(new(gameFileCatalog.Get(GameFileId.ItemData).Data0Index, outputItemData.Bytes));
        var textRewriter = new TextBinQualityOfLifeRewriter();
        var selectedText = new List<PatchFileReplacement>();
        foreach (var input in textInputs)
        {
            var bytes = input.Bytes;
            if (!input.IsMessage && input.RewriteQualityOfLife) bytes = textRewriter.TransformScript(bytes);
            if (!input.Shuffle && characterNameReplacements.Count > 0)
                bytes = textRewriter.ReplaceEnglishText(bytes, characterNameReplacements);
            if (input.IsMessage)
                bytes = textRewriter.Transform(bytes, generatedTextReplacements, input.RewriteQualityOfLife);
            (input.Shuffle ? selectedText : replacements).Add(new(input.Entry.Data0EntryIndex, bytes));
        }
        var shuffleArchive = profile.Settings.RandomizeArchiveText;
        var rewriteArchiveNames = writeMessageText && characterNameReplacements.Count > 0;
        var archive = shuffleArchive || rewriteArchiveNames
            ? await sourceFiles.LoadArchiveTextAsync()
            : null;
        if (selectedText.Count > 0 || shuffleArchive)
        {
            Func<string, string>? rewriteNames = null;
            if (characterNameReplacements.Count > 0)
            {
                var substitute = CharacterIdentityTextRewriter.CreateNameSubstitution(characterNameReplacements);
                // Generated hints already refer to the assigned appearances.
                var generatedLines = generatedTextReplacements.Values.ToHashSet(StringComparer.Ordinal);
                rewriteNames = text => generatedLines.Contains(text) ? text : substitute(text);
            }
            var shuffled = TextBinRandomizer.ShuffleSources(selectedText.Select(entry => entry.Bytes).ToArray(),
                shuffleArchive ? archive : null, seed, profile.Settings.PoolTextSources, profile.Settings.PreserveStringLengths, rewriteNames,
                selectedText.Select(entry => entry.Data0EntryIndex).ToArray());
            for (var index = 0; index < selectedText.Count; index++)
                replacements.Add(selectedText[index] with { Bytes = shuffled[index] });
        }
        if (archive is not null)
        {
            replacements.AddRange(shuffleArchive ? archive.CreateReplacements()
                : archive.RewriteNames(CharacterIdentityTextRewriter.CreateNameSubstitution(characterNameReplacements)));
        }
        // Legacy runs synchronized the class flags even when the selected changes affected other files.
        if (!ReferenceEquals(outputDocument, workspace.PersonData) || !ReferenceEquals(outputClassData, workspace.ClassData)
            || replacements.Count > 1 || profile.Settings.RandomizeBattleMusic)
            outputClassData = ClassMovementTypeRandomizer.SynchronizeCapabilities(outputClassData);
        replacements.Insert(1, new(gameFileCatalog.Get(GameFileId.ClassData).Data0Index, outputClassData.Bytes));
        if (profile.Settings.RandomizeTerrain)
        {
            var stageData = await sourceFiles.LoadAsync(GameFileId.StageData);
            var terrainBytes = new TerrainStatRandomizer().Transform(stageData.Bytes, seed, profile.Settings.IncludeNeutralTerrain);
            replacements.Add(new(stageData.Descriptor.Data0Index, terrainBytes));
        }
        var changedReplacements = await sourceFiles.KeepChangedAsync(replacements);
        if (changedReplacements.Count == 0)
            throw new InvalidOperationException("There are no changes to export. Enable some randomization settings.");

        return await ExportWriteSet.RunAsync(async writes =>
        {
            await patchLayerExporter.ExportNewAsync(workspace.PatchMetadata, changedReplacements, outputDirectory, writes, cancellationToken, inheritMetadata: true);
            if (profile.Settings.RandomizationEnabled)
            {
                var spoilerPath = await new RandomizationSpoilerReportWriter().WriteNewAsync(reportDirectory, outputDocument,
                    outputClassData, textDisplayNames, outputItemData, worldSpoilers, cancellationToken, appearanceDonors);
                writes.RecordPublished(spoilerPath);
            }
            if (snapshotPath is not null)
                await writes.WriteNewAsync(snapshotPath, (stream, token) => ProfileStore.WriteAsync(profile, stream, token), cancellationToken);
            var files = await Task.WhenAll(writes.Paths.Select(path => DescribeWrittenFileAsync(Path.GetRelativePath(reportDirectory, path), path, cancellationToken)));
            var manifest = new ExportManifest(RandomizerProfile.CurrentSchemaVersion, DateTimeOffset.UtcNow, profile, files, "fe3h-randomizer-manifest.json")
            {
                RngVersion = RandomStreams.Version
            };
            var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
            await writes.WriteNewAsync(manifestPath, async (stream, token) =>
            {
                await using var writer = new StreamWriter(stream, leaveOpen: true);
                await writer.WriteAsync(json.AsMemory(), token);
                await writer.FlushAsync(token);
            }, cancellationToken);
            var verification = await exportVerifier.VerifyAsync(reportDirectory, cancellationToken, workspace.FolderPath);
            if (!verification.IsValid) throw new IOException(string.Join(" ", verification.Diagnostics.Select(diagnostic => diagnostic.Message)));
            return new ExportResult(outputDirectory, writes.Paths.ToArray());
        });
    }

    private static async Task<ExportedFile> DescribeWrittenFileAsync(string relativePath, string fullPath, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(fullPath);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return new ExportedFile(relativePath, new FileInfo(fullPath).Length, Convert.ToHexString(hash));
    }

}

public sealed record WorkspaceStatus(string FolderPath, string? PersonDataRelativePath, string? ClassDataRelativePath, PersonDataDocument? PersonData, ClassDataDocument? ClassData, ItemDataDocument? ItemData, GrowthDataDocument? GrowthData, ScenarioDataDocument? ScenarioData, PatchMetadataStatus? PatchMetadata, ValidationResult PersonDataValidation)
{ public bool CanExport => PersonData is not null && ClassData is not null && PatchMetadata?.Validation.IsValid == true && PersonDataValidation.IsValid; }
public sealed record ExportResult(string OutputDirectory, IReadOnlyList<string> WrittenFiles);
