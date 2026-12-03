using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

internal sealed class BattleMapExporter(ClassDataFormat classDataFormat, ItemDataFormat itemDataFormat)
{
    public async Task<IReadOnlyList<MapChestSpoiler>> ExportAsync(ExportFileLoader files, ClassDataDocument classes,
        RandomizerSettings settings, BattleMapExportOptions options, int seed, List<PatchFileReplacement> replacements)
    {
        var data0 = await files.ReadData0Async();
        var mapFormat = new MapBattleFormat();
        var mapScaler = new MapBattleLevelScaler(mapFormat);
        var chestRandomizer = new MapChestRewardRandomizer(mapFormat);
        var deploymentRandomizer = new MapBattleDeploymentRandomizer(mapFormat);
        var extraEnemyRandomizer = new MapBattleExtraEnemyRandomizer(mapFormat);
        var maxAlliesRandomizer = new MapBattleMaxAlliesRandomizer(mapFormat);
        ItemDataDocument? mapItemData = null;
        if (options.Weapons || options.Spells || options.Battalions)
        {
            var itemFile = await files.LoadAsync(GameFileId.ItemData);
            mapItemData = new ItemDataDocument(itemFile.SourceDescription, itemFile.Bytes);
            if (options.Weapons && !itemDataFormat.ValidateWeaponTable(mapItemData).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported weapon table for battle-map weapon randomization.");
            if (options.Spells && !itemDataFormat.ValidateSpellTable(mapItemData).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported spell table for battle-map spell randomization.");
            if (options.Battalions && !itemDataFormat.ValidateBattalionTable(mapItemData).IsValid) throw new InvalidOperationException("The selected dump does not contain the supported battalion table for battle-map battalion randomization.");
        }
        var spellRandomizer = new MapBattleSpellRandomizer(mapFormat, classDataFormat, itemDataFormat);
        var battalionRandomizer = new MapBattleBattalionRandomizer(mapFormat, itemDataFormat, classDataFormat);
        var abilityRandomizer = new MapBattleAbilityRandomizer(mapFormat, classDataFormat);
        var combatArtRandomizer = new MapBattleCombatArtRandomizer(mapFormat, classDataFormat);
        var inventoryRandomizer = new MapBattleInventoryRandomizer(mapFormat, classDataFormat);
        var classRandomizer = new MapBattleClassRandomizer(mapFormat, classDataFormat);
        var mapReplacements = files.Metadata.Replacements.ToDictionary(entry => entry.Data0EntryIndex);
        var terrainLoader = options.Deployments || settings.AddExtraBattleMapEnemies || settings.MaximizeAlliedMapDeployments
            ? new BattleTerrainLoader(files) : null;
        var chestSpoilers = new List<MapChestSpoiler>();
        foreach (var descriptor in GameFileCatalog.BattleMaps(data0.Length / Data0Format.EntryLength, files.Metadata))
        {
            var file = await files.LoadAsync(descriptor);
            var mapPath = mapReplacements.TryGetValue(descriptor.Data0Index, out var replacement)
                ? replacement.RomPath : $"rom:/patch4/{descriptor.ExpectedPatchPath}";
            var map = new MapBattleDocument(mapPath, file.Bytes) { Data0Index = descriptor.Data0Index };
            if (!mapFormat.Validate(map).IsValid)
                throw new InvalidDataException($"DATA0 index {descriptor.Data0Index} contains an unsupported battle-map file: '{file.SourceDescription}'.");
            if (options.AlliedClasses.Enabled || options.EnemyClasses.Enabled)
                map = classRandomizer.Transform(map, classes, seed, options.AlliedClasses, options.EnemyClasses);
            var placement = terrainLoader is null ? null : await terrainLoader.LoadAsync(descriptor.Data0Index, classes);
            if (placement is not null && options.Deployments) map = deploymentRandomizer.Transform(map, seed, settings.RandomizeAlliedMapDeployments, settings.RandomizeEnemyMapDeployments, settings.RandomizeNpcMapDeployments, settings.MapDeploymentSelectionPercentage, settings.RandomizeEnemyCommanderMapDeployments, placement);
            if (placement is not null && settings.MaximizeAlliedMapDeployments) map = maxAlliesRandomizer.Transform(map, seed, placement);
            if (placement is not null && settings.AddExtraBattleMapEnemies) map = extraEnemyRandomizer.Transform(map, seed, settings.ExtraBattleMapEnemiesMinimumPercentage, settings.ExtraBattleMapEnemiesMaximumPercentage, placement);
            if (settings.ScaleScenarioLevels) map = mapScaler.Transform(map, settings.ScenarioLevelMultiplierPercentage);
            if (settings.RandomizeBattleMapChestRewards) map = chestRandomizer.Transform(map, seed, settings.RandomizeBattleMapChestRewardTypes);
            if (options.AlliedInventory.Enabled || options.EnemyInventory.Enabled) map = inventoryRandomizer.Transform(map, classes, seed, options.AlliedInventory, options.EnemyInventory);
            if (options.Spells)
                map = spellRandomizer.Transform(map, classes, mapItemData!, seed,
                    settings.RandomizeAlliedMapSpells, settings.RandomizeEnemyMapSpells,
                    settings.RandomizeAlliedMapSpellHolders, settings.RandomizeEnemyMapSpellHolders,
                    settings.ForceEnemyCommanderMapSpells);
            if (options.Battalions)
                map = battalionRandomizer.Transform(map, classes, mapItemData!, seed,
                    settings.RandomizeAlliedMapBattalions, settings.RandomizeEnemyMapBattalions,
                    settings.RandomizeAlliedMapBattalionHolders, settings.RandomizeEnemyMapBattalionHolders,
                    settings.ForceEnemyCommanderMapBattalions);
            if (options.Abilities)
                map = abilityRandomizer.Transform(map, classes, seed,
                    settings.RandomizeAlliedMapAbilities, settings.RandomizeEnemyMapAbilities,
                    forceEnemyCommanders: settings.ForceEnemyCommanderMapAbilities || settings.ForceEnemyCommanderMapAbilitiesAndCombatArts);
            if (options.CombatArts)
                map = combatArtRandomizer.Transform(map, classes, seed,
                    settings.RandomizeAlliedMapCombatArts, settings.RandomizeEnemyMapCombatArts,
                    forceEnemyCommanders: settings.ForceEnemyCommanderMapCombatArts || settings.ForceEnemyCommanderMapAbilitiesAndCombatArts);
            if (settings.RandomizeBattleMapChestRewards)
                chestSpoilers.AddRange(WorldSpoilerReader.ReadChests(map, descriptor.Data0Index, mapFormat));
            var generatedPath = file.Source == GameFileSource.BaseArchive ? descriptor.ExpectedPatchPath : null;
            replacements.Add(new(descriptor.Data0Index, map.Bytes, generatedPath));
        }
        return chestSpoilers;
    }
}

internal sealed class BattleMapExportOptions(RandomizerSettings settings)
{
    public MapInventoryOptions AlliedInventory { get; } = Inventory(settings.RandomizeAlliedMapWeapons,
        settings.RandomizeAlliedMapNonWeaponInventory, settings.RandomizeAlliedMapEquipment, settings.RandomizeAlliedMapItems,
        settings.RandomizeAlliedMapDrops, settings.RandomizeAlliedMapInventoryHolders);

    public MapInventoryOptions EnemyInventory { get; } = Inventory(settings.RandomizeEnemyMapWeapons,
        settings.RandomizeEnemyMapNonWeaponInventory, settings.RandomizeEnemyMapEquipment, settings.RandomizeEnemyMapItems,
        settings.RandomizeEnemyMapDrops, settings.RandomizeEnemyMapInventoryHolders, settings.ForceEnemyCommanderMapInventory);

    public MapClassRandomization AlliedClasses { get; } = new(settings.RandomizeAlliedMapClasses,
        settings.RandomizeAlliedMapClassesIndividually);
    public MapClassRandomization EnemyClasses { get; } = new(settings.RandomizeEnemyMapClasses,
        settings.RandomizeEnemyMapClassesIndividually);

    public bool Deployments => settings.RandomizeAlliedMapDeployments || settings.RandomizeEnemyMapDeployments || settings.RandomizeNpcMapDeployments;
    public bool Weapons => AlliedInventory.Weapons || EnemyInventory.Weapons;
    public bool Spells => settings.RandomizeAlliedMapSpells || settings.RandomizeEnemyMapSpells;
    public bool Battalions => settings.RandomizeAlliedMapBattalions || settings.RandomizeEnemyMapBattalions;
    public bool Abilities => settings.RandomizeAlliedMapAbilities || settings.RandomizeEnemyMapAbilities;
    public bool CombatArts => settings.RandomizeAlliedMapCombatArts || settings.RandomizeEnemyMapCombatArts;
    public bool RequiresSeed => settings.RandomizeBattleMapChestRewards || Deployments || settings.AddExtraBattleMapEnemies
        || settings.MaximizeAlliedMapDeployments || AlliedClasses.Enabled || EnemyClasses.Enabled
        || AlliedInventory.Enabled || EnemyInventory.Enabled || Spells || Battalions || Abilities || CombatArts;
    public bool Enabled => RequiresSeed || settings.ScaleScenarioLevels;

    private static MapInventoryOptions Inventory(bool weapons, bool legacyNonWeapon, bool equipment, bool items,
        bool drops, bool holders, bool forceCommanders = false)
    {
        var useLegacyCategories = legacyNonWeapon && !equipment && !items;
        return new(weapons, equipment || useLegacyCategories, items || useLegacyCategories, drops, holders, forceCommanders);
    }
}
