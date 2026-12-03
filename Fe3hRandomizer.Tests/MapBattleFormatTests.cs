using System.Buffers.Binary;
using Fe3hRandomizer.Application;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class MapBattleFormatTests
{
    [Fact]
    public void ValidatedRoutesExposeOnlyOccupiedUnitSlots()
    {
        var document = CreateDocument();
        WriteUnit(document.Bytes, route: 0, slot: 0, characterId: 17, level: 10, allegiance: 1);
        WriteUnit(document.Bytes, route: 2, slot: 99, characterId: 42, level: 20, allegiance: 0);
        var format = new MapBattleFormat();

        var units = format.ReadUnits(document);

        Assert.Equal(2, units.Count);
        Assert.Equal((ushort)17, units[0].CharacterId);
        Assert.Equal((byte)1, units[0].Allegiance);
        Assert.Equal((ushort)42, units[1].CharacterId);
        Assert.Equal((byte)20, units[1].Level);
    }

    [Fact]
    public void InvalidRouteIsRejectedBeforeAnyTransformation()
    {
        var document = CreateDocument();
        BinaryPrimitives.WriteInt32LittleEndian(document.Bytes.AsSpan(12), int.MaxValue);

        var validation = new MapBattleFormat().Validate(document);

        Assert.False(validation.IsValid);
        Assert.Contains(validation.Diagnostics, diagnostic => diagnostic.Code == "BAI002");
    }

    [Fact]
    public void OverlappingRoutesAreRejectedBeforeAnyTransformation()
    {
        var document = CreateDocument();
        BinaryPrimitives.WriteInt32LittleEndian(document.Bytes.AsSpan(16), 0);

        var validation = new MapBattleFormat().Validate(document);

        Assert.False(validation.IsValid);
        Assert.Contains(validation.Diagnostics, diagnostic => diagnostic.Code == "BAI003");
    }

    [Fact]
    public void LevelScalingPreservesZeroLevelsAndAllOtherBytes()
    {
        var document = CreateDocument();
        WriteUnit(document.Bytes, route: 0, slot: 0, characterId: 1, level: 10, allegiance: 1);
        WriteUnit(document.Bytes, route: 1, slot: 2, characterId: 2, level: 0, allegiance: 0);
        document.Bytes[24 + MapBattleFormat.UnitRecordLength + 3] = 91;

        var result = new MapBattleLevelScaler(new MapBattleFormat()).Transform(document, 150);

        Assert.Equal((byte)15, result.Bytes[24 + MapBattleFormat.UnitLevelOffset]);
        Assert.Equal((byte)0, result.Bytes[24 + MapBattleFormat.UnitTableLength + 2 * MapBattleFormat.UnitRecordLength + MapBattleFormat.UnitLevelOffset]);
        Assert.Equal((byte)91, result.Bytes[24 + MapBattleFormat.UnitRecordLength + 3]);
        Assert.Equal((byte)10, document.Bytes[24 + MapBattleFormat.UnitLevelOffset]);
    }

    [Fact]
    public void LevelScalingTruncatesFractionalResultsAndAllowsZero()
    {
        var document = CreateDocument();
        WriteUnit(document.Bytes, route: 0, slot: 0, characterId: 1, level: 3, allegiance: 1);
        var scaler = new MapBattleLevelScaler(new MapBattleFormat());
        var position = MapBattleFormat.HeaderLength + MapBattleFormat.UnitLevelOffset;

        Assert.Equal((byte)0, scaler.Transform(document, 25m).Bytes[position]);
        Assert.Equal((byte)0, scaler.Transform(document, 33.333m).Bytes[position]);
        Assert.Equal((byte)1, scaler.Transform(document, 33.334m).Bytes[position]);
        Assert.Equal((byte)0, scaler.Transform(document, 0m).Bytes[position]);
    }

    [Fact]
    public void LevelScalingAcceptsTheLegacyMaximumAndRejectsLargerValues()
    {
        var document = CreateDocument();
        WriteUnit(document.Bytes, route: 0, slot: 0, characterId: 1, level: 60, allegiance: 1);
        var scaler = new MapBattleLevelScaler(new MapBattleFormat());
        var position = MapBattleFormat.HeaderLength + MapBattleFormat.UnitLevelOffset;

        Assert.Equal((byte)120, scaler.Transform(document, 200m).Bytes[position]);
        Assert.Throws<ArgumentOutOfRangeException>(() => scaler.Transform(document, 200.001m));

        document.Bytes[position] = 130;
        Assert.Equal((byte)4, scaler.Transform(document, 200m).Bytes[position]);
    }

    [Fact]
    public void ChestRewardsAreSeededAndStayWithinTheirLegacyItemCategory()
    {
        var document = CreateDocumentWithItems();
        var format = new MapBattleFormat();
        var first = new MapChestRewardRandomizer(format).Transform(document, 12345);
        var second = new MapChestRewardRandomizer(format).Transform(document, 12345);

        Assert.Equal(first.Bytes, second.Bytes);
        Assert.All(format.ReadItems(first), item => Assert.InRange(item.ItemId, (ushort)12, (ushort)201));
        Assert.Equal((byte)77, first.Bytes[MapBattleFormat.HeaderLength + MapBattleFormat.UnitTableLength]);
    }

    [Fact]
    public void DeploymentSelectionDoesNotShareChestCategoryOrEnemyCountRolls()
    {
        var document = CreateDocumentWithItems();
        var format = new MapBattleFormat();
        var firstChest = format.ReadItems(document)[0];
        WriteUnit(document.Bytes, 0, 0, 1, 10, 0, 1, 1);
        WriteUnit(document.Bytes, 0, 1, 2, 10, 2, 5, 5);
        // Reserve the ally's original tile so a selected unit always moves.
        document.Bytes[firstChest.Offset + 2] = 1;
        document.Bytes[firstChest.Offset + 3] = 1;
        const int enemyCount = 10;
        for (var index = 0; index < enemyCount; index++)
        {
            var slot = index + 2;
            WriteUnit(document.Bytes, 0, slot, (ushort)(401 + index), 10, 1, (byte)index, 10);
            document.Bytes[MapBattleFormat.HeaderLength + slot * MapBattleFormat.UnitRecordLength + MapBattleFormat.UnitAiTypeOffset] = 3;
        }

        var deployment = new MapBattleDeploymentRandomizer(format);
        var chests = new MapChestRewardRandomizer(format);
        var enemies = new MapBattleExtraEnemyRandomizer(format);
        var results = Enumerable.Range(0, 128).Select(seed =>
        {
            var relocated = format.ReadUnits(deployment.Transform(document, seed, randomizeAllies: true, randomizeEnemies: false))[0];
            var chest = format.ReadItems(chests.Transform(document, seed, randomizeItemTypes: true))[0];
            var withExtras = enemies.Transform(document, seed, minimumPercentage: 0, maximumPercentage: 99);
            return (Moved: (relocated.PositionX, relocated.PositionY) != (1, 1),
                ChestCategoryChanged: chest.ItemId >= 601,
                AddedEnemies: format.ReadUnits(withExtras).Count(unit => unit.Allegiance == 1) > enemyCount);
        }).ToArray();

        Assert.Contains(results, result => !result.Moved && result.ChestCategoryChanged);
        // At ten enemies, the old shared first roll selected relocation exactly when it added no enemies.
        Assert.Contains(results, result => !result.Moved && !result.AddedEnemies);
    }

    [Fact]
    public void DeploymentSelectionUsesFractionalPercentages()
    {
        var document = CreateDocumentWithItems();
        var format = new MapBattleFormat();
        WriteUnit(document.Bytes, 0, 0, 1, 10, 1, 4, 4);
        document.Bytes[MapBattleFormat.HeaderLength + MapBattleFormat.UnitAiTypeOffset] = 1;
        var chest = format.ReadItems(document)[0];
        document.Bytes[chest.Offset + 2] = 4;
        document.Bytes[chest.Offset + 3] = 4;
        var randomizer = new MapBattleDeploymentRandomizer(format);

        // The first roll for this map and seed is about 2.05488%.
        var unchanged = randomizer.Transform(document, 1, false, true, selectionPercentage: 2.054m, randomizeEnemyCommanders: true);
        var moved = randomizer.Transform(document, 1, false, true, selectionPercentage: 2.055m, randomizeEnemyCommanders: true);

        Assert.Equal(document.Bytes, unchanged.Bytes);
        var unit = Assert.Single(format.ReadUnits(moved));
        Assert.NotEqual(((byte)4, (byte)4), (unit.PositionX, unit.PositionY));
    }

    [Fact]
    public void DeploymentShuffleStaysNearEachOriginalTileAndLeavesCommandersFixed()
    {
        var document = CreateDocument();
        for (var index = 0; index < 40; index++)
        {
            WriteUnit(document.Bytes, 0, index, (ushort)(index + 1), 10, 0, (byte)index, 1);
            WriteUnit(document.Bytes, 0, index + 40, (ushort)(index + 101), 10, 1, (byte)index, 2);
        }
        var commanderOffset = MapBattleFormat.HeaderLength + 40 * MapBattleFormat.UnitRecordLength;
        document.Bytes[commanderOffset + MapBattleFormat.UnitAiTypeOffset] = 0;
        var format = new MapBattleFormat();

        var result = new MapBattleDeploymentRandomizer(format).Transform(document, 44, randomizeAllies: true, randomizeEnemies: true);
        var originalUnits = format.ReadUnits(document);
        var resultUnits = format.ReadUnits(result);

        Assert.NotEqual(originalUnits, resultUnits);
        Assert.Equal(resultUnits.Count, resultUnits.Select(unit => (unit.PositionX, unit.PositionY)).Distinct().Count());
        Assert.All(originalUnits.Zip(resultUnits), pair => Assert.InRange(
            Math.Abs(pair.First.PositionX - pair.Second.PositionX) + Math.Abs(pair.First.PositionY - pair.Second.PositionY), 0, 8));
        Assert.Equal((byte)0, result.Bytes[commanderOffset + MapBattleFormat.UnitPositionXOffset]);
        Assert.Equal((byte)2, result.Bytes[commanderOffset + MapBattleFormat.UnitPositionYOffset]);
        for (var index = 0; index < document.Bytes.Length; index++)
        {
            var withinUnit = index >= MapBattleFormat.HeaderLength && index < MapBattleFormat.HeaderLength + MapBattleFormat.UnitTableLength;
            var unitOffset = withinUnit ? (index - MapBattleFormat.HeaderLength) % MapBattleFormat.UnitRecordLength : -1;
            if (unitOffset is MapBattleFormat.UnitPositionXOffset or MapBattleFormat.UnitPositionYOffset) continue;
            Assert.Equal(document.Bytes[index], result.Bytes[index]);
        }
    }

    [Fact]
    public void DeploymentRollsAreIndependentAcrossSidesWithSeparateTiles()
    {
        var document = CreateDocument() with { Data0Index = 111 };
        for (var route = 0; route < 2; route++)
        for (var index = 0; index < 12; index++)
        {
            WriteUnit(document.Bytes, route, index, (ushort)(1 + index), 10, 0, (byte)index, 10);
            WriteUnit(document.Bytes, route, index + 12, (ushort)(101 + index), 10, 1, (byte)index, 40);
        }
        var format = new MapBattleFormat();
        var randomizer = new MapBattleDeploymentRandomizer(format);
        var original = format.ReadUnits(document);
        var observedMovement = false;

        foreach (var seed in Enumerable.Range(0, 8))
        {
            var both = format.ReadUnits(randomizer.Transform(document, seed, true, true, selectionPercentage: 40, randomizeEnemyCommanders: true));
            var allies = format.ReadUnits(randomizer.Transform(document, seed, true, false, selectionPercentage: 40, randomizeEnemyCommanders: true));
            var enemies = format.ReadUnits(randomizer.Transform(document, seed, false, true, selectionPercentage: 40, randomizeEnemyCommanders: true));
            Assert.Equal(allies.Where(unit => unit.Allegiance == 0), both.Where(unit => unit.Allegiance == 0));
            Assert.Equal(enemies.Where(unit => unit.Allegiance == 1), both.Where(unit => unit.Allegiance == 1));
            observedMovement |= !original.SequenceEqual(both);
        }
        Assert.True(observedMovement);
    }

    [Fact]
    public void DeploymentGroupsKeepTheirPlacementsWhenTheirAreasOverlap()
    {
        var map = CreateDocument() with { Data0Index = 111 };
        WriteUnit(map.Bytes, 0, 0, 1, 10, 0, 0, 0);
        WriteUnit(map.Bytes, 0, 1, 2, 10, 0, 2, 2);
        WriteUnit(map.Bytes, 0, 2, 3, 10, 2, 1, 2);
        WriteUnit(map.Bytes, 0, 3, 4, 10, 1, 2, 0);
        WriteUnit(map.Bytes, 0, 4, 5, 10, 1, 0, 2);
        WriteUnit(map.Bytes, 0, 5, 6, 10, 3, 1, 1);
        foreach (var slot in new[] { 3, 4 })
            map.Bytes[MapBattleFormat.HeaderLength + slot * MapBattleFormat.UnitRecordLength + MapBattleFormat.UnitAiTypeOffset] = 1;
        var format = new MapBattleFormat();
        var randomizer = new MapBattleDeploymentRandomizer(format);
        for (var seed = 0; seed < 8; seed++)
        {
            var all = format.ReadUnits(randomizer.Transform(map, seed, true, true, true, 100, true));
            var allies = format.ReadUnits(randomizer.Transform(map, seed, true, false, false, 100));
            var enemies = format.ReadUnits(randomizer.Transform(map, seed, false, true, false, 100));
            var npcs = format.ReadUnits(randomizer.Transform(map, seed, false, false, true, 100));
            var enemiesAndCommanders = format.ReadUnits(randomizer.Transform(map, seed, false, true, false, 100, true));
            Assert.Equal(allies.Take(2), all.Take(2));
            Assert.Equal(npcs[2], all[2]);
            Assert.Equal(enemies.Skip(3).Take(2), all.Skip(3).Take(2));
            Assert.Equal(enemiesAndCommanders[5], all[5]);
            Assert.Equal(all.Count, all.Select(unit => (unit.PositionX, unit.PositionY)).Distinct().Count());
        }
    }

    [Fact]
    public void DeploymentShuffleCanTargetNpcsWithoutChangingAlliesOrEnemies()
    {
        var document = CreateDocument();
        for (var index = 0; index < 8; index++)
            WriteUnit(document.Bytes, 0, index, (ushort)(200 + index), 10, 2, (byte)index, 3);
        WriteUnit(document.Bytes, 0, 20, 999, 10, 0, 77, 4);
        var format = new MapBattleFormat();

        var result = new MapBattleDeploymentRandomizer(format).Transform(document, 91, randomizeAllies: false, randomizeEnemies: false, randomizeNpcs: true, selectionPercentage: 100);

        var npcTiles = format.ReadUnits(result).Where(unit => unit.Allegiance == 2)
            .Select(unit => (unit.PositionX, unit.PositionY)).ToArray();
        Assert.Equal(8, npcTiles.Distinct().Count());
        Assert.All(npcTiles.Select((tile, index) => Math.Abs(tile.PositionX - index) + Math.Abs(tile.PositionY - 3)),
            distance => Assert.InRange(distance, 1, 8));
        Assert.DoesNotContain(((byte)77, (byte)4), npcTiles);
        Assert.Contains(npcTiles, tile => tile.PositionX > 7 || tile.PositionY != 3);
        var ally = format.ReadUnits(result).Single(unit => unit.Allegiance == 0);
        Assert.Equal((byte)77, ally.PositionX); Assert.Equal((byte)4, ally.PositionY);
    }

    [Fact]
    public void ExtraEnemiesUseVacantSlotsAndUnoccupiedTilesNearTheirOwnTemplate()
    {
        var document = CreateDocument();
        for (var index = 0; index < 2; index++)
        {
            WriteUnit(document.Bytes, 0, index, (ushort)(401 + index), 10, 1, (byte)(index == 0 ? 2 : 22), 2);
            var offset = MapBattleFormat.HeaderLength + index * MapBattleFormat.UnitRecordLength;
            document.Bytes[offset + MapBattleFormat.UnitAiTypeOffset] = 3;
            document.Bytes[offset + 30] = 7;
        }
        var format = new MapBattleFormat();

        var result = new MapBattleExtraEnemyRandomizer(format).Transform(document, 7, minimumPercentage: 50, maximumPercentage: 50);
        var units = format.ReadUnits(result).Where(unit => unit.Route == 0).ToArray();

        Assert.Equal(3, units.Length);
        var added = units[2];
        var template = Assert.Single(units.Take(2), unit => unit.CharacterId == added.CharacterId);
        var distance = Math.Abs(added.PositionX - template.PositionX) + Math.Abs(added.PositionY - template.PositionY);
        Assert.InRange(distance, 1, 4);
        Assert.Equal((byte)0, result.Bytes[added.Offset + 30]);
        Assert.Equal((ushort)0, BinaryPrimitives.ReadUInt16LittleEndian(document.Bytes.AsSpan(added.Offset)));
    }

    [Fact]
    public void ExtraEnemyPercentagesAboveOneHundredCanFillAvailableSlots()
    {
        var document = CreateDocument();
        for (var index = 0; index < 10; index++)
        {
            WriteUnit(document.Bytes, 0, index, (ushort)(401 + index), 10, 1, (byte)index, 2);
            var offset = MapBattleFormat.HeaderLength + index * MapBattleFormat.UnitRecordLength;
            document.Bytes[offset + MapBattleFormat.UnitAiTypeOffset] = 3;
        }
        var format = new MapBattleFormat();
        var randomizer = new MapBattleExtraEnemyRandomizer(format);

        Assert.Equal(35, format.ReadUnits(randomizer.Transform(document, 7, 250, 250)).Count);
        Assert.Equal(MapBattleFormat.UnitRecordsPerRoute, format.ReadUnits(randomizer.Transform(document, 7, 9_999, 9_999)).Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => randomizer.Transform(document, 7, 9_999, 10_000));
    }

    [Fact]
    public void MapClassRandomizationUsesOnlyCompatibleClassesAndRespectsSides()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 1, 10, 0); // ally
        WriteUnit(map.Bytes, 0, 1, 2, 10, 1); // enemy
        map.Bytes[24 + 4] = 1;
        map.Bytes[24 + MapBattleFormat.UnitRecordLength + 4] = 1;
        var classes = CreateCompatibleClassDocument();

        var result = new MapBattleClassRandomizer(new MapBattleFormat(), new ClassDataFormat()).Transform(map, classes, 88, randomizeAllies: false, randomizeEnemies: true);

        Assert.Equal((byte)1, result.Bytes[24 + 4]);
        Assert.Contains(result.Bytes[24 + MapBattleFormat.UnitRecordLength + 4], new byte[] { 1, 2 });
        Assert.Equal((byte)1, map.Bytes[24 + MapBattleFormat.UnitRecordLength + 4]);
    }

    [Fact]
    public void IndividualMapClassRollsAreIndependentAcrossSides()
    {
        var map = CreateDocument() with { Data0Index = 111 };
        for (var slot = 0; slot < 16; slot++)
        {
            WriteUnit(map.Bytes, 0, slot, (ushort)(slot + 1), 10, (byte)(slot % 2));
            map.Bytes[MapBattleFormat.HeaderLength + slot * MapBattleFormat.UnitRecordLength + 4] = 1;
        }
        var format = new MapBattleFormat();
        var classes = CreateCompatibleClassDocument();
        var randomizer = new MapBattleClassRandomizer(format, new ClassDataFormat());
        var individual = new MapClassRandomization(true, Individual: true);

        var allies = randomizer.Transform(map, classes, 42, individual, default);
        var enemies = randomizer.Transform(map, classes, 42, default, individual);
        var combined = randomizer.Transform(map, classes, 42, individual, individual);

        Assert.Equal(combined.Bytes, randomizer.Transform(allies, classes, 42, default, individual).Bytes);
        Assert.Equal(combined.Bytes, randomizer.Transform(enemies, classes, 42, individual, default).Bytes);
    }

    [Fact]
    public void MapClassRandomizationCanRollIndividualUnitsAndSkipsMonsterClasses()
    {
        var map = CreateDocument();
        var classes = CreateCompatibleClassDocument();
        classes.Bytes[ClassDataLayout.RecordPosition(2, ClassDataLayout.MonsterDataIndexOffset)] = 0;
        classes.Bytes[ClassDataLayout.RecordPosition(3, ClassDataLayout.MonsterDataIndexOffset)] = 1;
        var classOffsets = Enumerable.Range(0, 16).Select(slot => MapBattleFormat.HeaderLength + slot * MapBattleFormat.UnitRecordLength + 4).ToArray();
        for (var slot = 0; slot < classOffsets.Length; slot++)
        {
            WriteUnit(map.Bytes, 0, slot, (ushort)(slot + 1), 10, slot < 2 ? (byte)0 : (byte)1);
            map.Bytes[classOffsets[slot]] = slot < 2 ? (byte)3 : (byte)1;
        }
        var randomizer = new MapBattleClassRandomizer(new MapBattleFormat(), new ClassDataFormat());
        var result = randomizer.Transform(map, classes, 88, allies: new(true), enemies: new(true, Individual: true));
        Assert.All(classOffsets.Take(2), offset => Assert.Equal((byte)3, result.Bytes[offset]));
        Assert.Equal(new byte[] { 1, 2 }, classOffsets.Skip(2).Select(offset => result.Bytes[offset]).Distinct().Order().ToArray());

        foreach (var seed in Enumerable.Range(0, 12))
        {
            var grouped = randomizer.Transform(map, classes, seed, allies: new(true), enemies: default);
            Assert.All(classOffsets.Take(2), offset => Assert.Equal((byte)3, grouped.Bytes[offset]));
            Assert.All(classOffsets.Skip(2), offset => Assert.Equal((byte)1, grouped.Bytes[offset]));
        }
    }

    [Fact]
    public void MapWeaponRandomizationGeneratesCompatibleWeaponsAndRespectsSides()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 1, 10, 0);
        WriteUnit(map.Bytes, 0, 1, 2, 10, 1);
        map.Bytes[24 + 4] = 1;
        map.Bytes[24 + MapBattleFormat.UnitRecordLength + 4] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(24 + 6), 11);
        BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(24 + MapBattleFormat.UnitRecordLength + 6), 12);
        var classes = CreateCompatibleClassDocument();
        classes.Bytes[ClassDataLayout.RecordPosition(0, 79)] = 2;
        classes.Bytes[ClassDataLayout.RecordPosition(1, 79)] = 2;

        var result = new MapBattleInventoryRandomizer(new MapBattleFormat(), new ClassDataFormat()).Transform(map, classes, 12, default, new(Weapons: true, Equipment: false, Items: false, Drops: false));

        Assert.Equal((ushort)11, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(24 + 6)));
        Assert.Contains(BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(24 + MapBattleFormat.UnitRecordLength + 6)),
            new ushort[] { 29, 34, 90, 141, 146, 185, 30, 51, 59, 63, 142, 163, 171, 175, 33, 52, 97, 145, 164, 188 });
    }

    [Fact]
    public void MapSpellRandomizationGeneratesCompatibleSpellsAndRespectsSides()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 1, 10, 0);
        WriteUnit(map.Bytes, 0, 1, 2, 10, 1);
        map.Bytes[24 + 4] = 1;
        map.Bytes[24 + MapBattleFormat.UnitRecordLength + 4] = 1;
        map.Bytes[24 + 36] = 1;
        map.Bytes[24 + MapBattleFormat.UnitRecordLength + 36] = 2;
        var classes = CreateCompatibleClassDocument();
        classes.Bytes[ClassDataLayout.RecordPosition(0, 79)] = 5;
        classes.Bytes[ClassDataLayout.RecordPosition(1, 79)] = 5;
        var items = CreateSpellDocument();

        var result = new MapBattleSpellRandomizer(new MapBattleFormat(), new ClassDataFormat(), new ItemDataFormat()).Transform(map, classes, items, 12, randomizeAllies: false, randomizeEnemies: true);

        Assert.Equal((byte)1, result.Bytes[24 + 36]);
        Assert.Contains(result.Bytes[24 + MapBattleFormat.UnitRecordLength + 36], new byte[] { 1, 4, 7, 10 });
        Assert.Contains(result.Bytes[24 + MapBattleFormat.UnitRecordLength + 37], new byte[] { 0, 1, 4, 7, 10 });
    }

    [Fact]
    public void MapBattalionRandomizationUsesGlobalValidAssignmentsWithinTheirSide()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 1, 10, 0);
        WriteUnit(map.Bytes, 0, 1, 2, 10, 1);
        WriteUnit(map.Bytes, 0, 2, 3, 10, 1);
        foreach (var slot in new[] { 0, 1, 2 }) map.Bytes[24 + slot * MapBattleFormat.UnitRecordLength + 32] = 1;
        map.Bytes[24 + 34] = 4; map.Bytes[24 + 35] = 5;
        map.Bytes[24 + MapBattleFormat.UnitRecordLength + 34] = 10; map.Bytes[24 + MapBattleFormat.UnitRecordLength + 35] = 11;
        map.Bytes[24 + 2 * MapBattleFormat.UnitRecordLength + 34] = 20; map.Bytes[24 + 2 * MapBattleFormat.UnitRecordLength + 35] = 21;

        var classes = CreateCompatibleClassDocument();
        foreach (var slot in new[] { 0, 1, 2 }) map.Bytes[24 + slot * MapBattleFormat.UnitRecordLength + 4] = 1;
        var result = new MapBattleBattalionRandomizer(new MapBattleFormat(), new ItemDataFormat(), new ClassDataFormat()).Transform(map, classes, CreateBattalionDocument(), 9, randomizeAllies: false, randomizeEnemies: true);
        var enemyAssignments = new[]
        {
            (result.Bytes[24 + MapBattleFormat.UnitRecordLength + 34], result.Bytes[24 + MapBattleFormat.UnitRecordLength + 35]),
            (result.Bytes[24 + 2 * MapBattleFormat.UnitRecordLength + 34], result.Bytes[24 + 2 * MapBattleFormat.UnitRecordLength + 35])
        };

        Assert.Equal((byte)4, result.Bytes[24 + 34]);
        Assert.Equal((byte)5, result.Bytes[24 + 35]);
        Assert.All(enemyAssignments, assignment =>
        {
            Assert.InRange(assignment.Item1, (byte)1, (byte)200);
            Assert.DoesNotContain(assignment.Item1, new byte[] { 100, 105, 122, 123, 124, 125, 126, 127, 128, 129, 130 });
        });
        Assert.All(enemyAssignments, assignment => Assert.Equal((byte)5, assignment.Item2));
        Assert.All(new[] { 0, 1, 2 }, slot => Assert.Equal((byte)1, result.Bytes[24 + slot * MapBattleFormat.UnitRecordLength + 32]));
    }

    [Fact]
    public void MapAbilityRandomizationGeneratesTierAppropriateBundlesWithinSelectedSides()
    {
        var map = CreateDocument();
        for (var slot = 0; slot < 3; slot++)
        {
            WriteUnit(map.Bytes, 0, slot, (ushort)(slot + 1), 10, slot == 0 ? (byte)0 : (byte)1);
            map.Bytes[24 + slot * MapBattleFormat.UnitRecordLength + 4] = 1;
        }
        for (var ability = 0; ability < 5; ability++)
        {
            map.Bytes[24 + 20 + ability] = (byte)(ability + 1);
            map.Bytes[24 + MapBattleFormat.UnitRecordLength + 20 + ability] = (byte)(10 + ability);
            map.Bytes[24 + 2 * MapBattleFormat.UnitRecordLength + 20 + ability] = (byte)(20 + ability);
        }

        var result = new MapBattleAbilityRandomizer(new MapBattleFormat(), new ClassDataFormat()).Transform(map, CreateCompatibleClassDocument(), 31, randomizeAllies: false, randomizeEnemies: true, selectionPercentage: 100);
        var enemyBundles = new[]
        {
            result.Bytes.AsSpan(24 + MapBattleFormat.UnitRecordLength + 20, 5).ToArray(),
            result.Bytes.AsSpan(24 + 2 * MapBattleFormat.UnitRecordLength + 20, 5).ToArray()
        };

        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, result.Bytes.AsSpan(24 + 20, 5).ToArray());
        Assert.All(enemyBundles, bundle => Assert.InRange(bundle.Count(ability => ability != 0), 1, 3));
        Assert.All(enemyBundles.SelectMany(bundle => bundle.Where(ability => ability != 0)), ability => Assert.InRange(ability, (byte)1, byte.MaxValue));
    }

    [Fact]
    public void MapCombatArtsUseTheLegacyPoolForTheClassWeaponType()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 1, 10, 0);
        WriteUnit(map.Bytes, 0, 1, 2, 10, 1);
        map.Bytes[24 + 4] = 1;
        map.Bytes[24 + MapBattleFormat.UnitRecordLength + 4] = 1;
        map.Bytes[24 + 38] = 255;
        map.Bytes[24 + MapBattleFormat.UnitRecordLength + 38] = 255;

        var result = new MapBattleCombatArtRandomizer(new MapBattleFormat(), new ClassDataFormat()).Transform(map, CreateCompatibleClassDocument(), 91, randomizeAllies: false, randomizeEnemies: true, selectionPercentage: 100);

        Assert.Equal((byte)255, result.Bytes[24 + 38]);
        Assert.InRange(result.Bytes[24 + MapBattleFormat.UnitRecordLength + 38], (byte)1, (byte)78);
    }

    [Fact]
    public void NonWeaponMapInventoryUsesSafeGeneratedCategoriesAndRespectsSides()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 1, 10, 0);
        WriteUnit(map.Bytes, 0, 1, 2, 10, 1);
        WriteUnit(map.Bytes, 0, 2, 3, 10, 1);
        WriteInventory(0, 601, 1001, 11);
        WriteInventory(1, 602, 1002, 11);
        WriteInventory(2, 603, 1003, 11);

        var classes = CreateCompatibleClassDocument();
        foreach (var slot in new[] { 0, 1, 2 }) map.Bytes[24 + slot * MapBattleFormat.UnitRecordLength + 4] = 1;
        var result = new MapBattleInventoryRandomizer(new MapBattleFormat(), new ClassDataFormat()).Transform(map, classes, 55, default, new(Weapons: false, Equipment: true, Items: true, Drops: false));

        Assert.Equal((ushort)601, ReadInventory(result, 0, 0));
        Assert.Equal((ushort)1001, ReadInventory(result, 0, 1));
        Assert.Equal((ushort)11, ReadInventory(result, 0, 2));
        Assert.All(new[] { 1, 2 }, unit => Assert.All(Enumerable.Range(0, 3).Select(slot => ReadInventory(result, unit, slot)), item =>
            Assert.True(item == 0 || item == 11 || item is >= 601 and <= 643 || item is >= 1001 and <= 1162)));
        Assert.All(new[] { 1, 2 }, slot => Assert.Contains((ushort)11, Enumerable.Range(0, 3).Select(inventorySlot => ReadInventory(result, slot, inventorySlot))));

        void WriteInventory(int unit, ushort equipment, ushort item, ushort weapon)
        {
            var offset = MapBattleFormat.HeaderLength + unit * MapBattleFormat.UnitRecordLength + 6;
            BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(offset), equipment);
            BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(offset + 2), item);
            BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(offset + 4), weapon);
        }
    }

    [Fact]
    public void MapDropsUseLegacyFlagsAndRespectSides()
    {
        var map = CreateDocument();
        for (var slot = 0; slot < 4; slot++) WriteUnit(map.Bytes, 0, slot, (ushort)(slot + 1), 10, slot == 0 ? (byte)0 : (byte)1);
        WriteInventory(0, 11); WriteInventory(1, 12); WriteInventory(2, 13);
        WriteDrop(0, 4); WriteDrop(1, 10); WriteDrop(2, 20); WriteDrop(3, 99);

        var classes = CreateCompatibleClassDocument();
        foreach (var slot in new[] { 0, 1, 2, 3 }) map.Bytes[24 + slot * MapBattleFormat.UnitRecordLength + 4] = 1;
        var result = new MapBattleInventoryRandomizer(new MapBattleFormat(), new ClassDataFormat()).Transform(map, classes, 72, default, new(Weapons: false, Equipment: false, Items: false, Drops: true));

        Assert.Equal((ushort)4, ReadDrop(result, 0));
        Assert.Contains(ReadDrop(result, 1), new ushort[] { 0, 2 });
        Assert.Contains(ReadDrop(result, 2), new ushort[] { 0, 2 });
        Assert.Equal((ushort)0, ReadDrop(result, 3));

        void WriteInventory(int unit, ushort item) => BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(MapBattleFormat.HeaderLength + unit * MapBattleFormat.UnitRecordLength + 6), item);
        void WriteDrop(int unit, ushort drop) => BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(MapBattleFormat.HeaderLength + unit * MapBattleFormat.UnitRecordLength + 18), drop);
    }

    [Fact]
    public void EmptyStartingInventoryRetainsTheDropFieldDuringInventoryOnlyRandomization()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 402, 10, 1);
        map.Bytes[24 + 4] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(24 + 18), 1015);
        var classes = CreateCompatibleClassDocument();
        var format = new MapBattleFormat();
        var classFormat = new ClassDataFormat();

        var inventory = new MapBattleInventoryRandomizer(format, classFormat).Transform(map, classes, 42, default, new(Weapons: false, Equipment: true, Items: true, Drops: false));
        var drops = new MapBattleInventoryRandomizer(format, classFormat).Transform(map, classes, 42, default, new(Weapons: false, Equipment: false, Items: false, Drops: true));

        Assert.Equal((ushort)1015, ReadDrop(inventory, 0));
        Assert.Equal((ushort)0, ReadDrop(drops, 0));
    }

    [Fact]
    public void BattalionsClearStaleIdsAndPreserveStrengthWithoutAnAssignment()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 1, 10, 1);
        map.Bytes[24 + 4] = 1;
        map.Bytes[24 + 34] = 77;
        map.Bytes[24 + 35] = 19;
        var classes = CreateCompatibleClassDocument();
        var randomizer = new MapBattleBattalionRandomizer(new MapBattleFormat(), new ItemDataFormat(), new ClassDataFormat());
        var battalions = CreateBattalionDocument();

        Assert.Same(map, randomizer.Transform(map, classes, battalions, 42, false, false, randomizeEnemyHolders: true));
        var idsOnly = randomizer.Transform(map, classes, battalions, 42, false, true);
        Assert.Equal((byte)0, idsOnly.Bytes[24 + 34]);
        Assert.Equal((byte)19, idsOnly.Bytes[24 + 35]);

        map.Bytes[24 + 32] = 1;
        var removed = Enumerable.Range(0, 16)
            .Select(seed => randomizer.Transform(map, classes, battalions, seed, false, true, randomizeEnemyHolders: true))
            .First(result => result.Bytes[24 + 32] == 0);
        Assert.Equal((byte)0, removed.Bytes[24 + 34]);
        Assert.Equal((byte)19, removed.Bytes[24 + 35]);
    }

    [Fact]
    public void CommanderOverridesSelectEligibleUnitsInEveryLoadoutOption()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 1, 10, 1);
        map.Bytes[24 + MapBattleFormat.UnitAiTypeOffset] = 0;
        map.Bytes[24 + 4] = 1;
        for (var slot = 1; slot <= 20; slot++)
        {
            WriteUnit(map.Bytes, 0, slot, (ushort)(slot + 1), 10, 1);
            var offset = MapBattleFormat.HeaderLength + slot * MapBattleFormat.UnitRecordLength;
            map.Bytes[offset + 4] = 1;
            map.Bytes[offset + MapBattleFormat.UnitAiTypeOffset] = 1;
        }
        var classes = CreateCompatibleClassDocument();
        classes.Bytes[ClassDataLayout.RecordPosition(0, 80)] = 5;
        var format = new MapBattleFormat();
        var classFormat = new ClassDataFormat();
        var itemFormat = new ItemDataFormat();
        var weapons = new MapBattleInventoryRandomizer(format, classFormat);
        var spells = new MapBattleSpellRandomizer(format, classFormat, itemFormat);
        var battalions = new MapBattleBattalionRandomizer(format, itemFormat, classFormat);
        var abilities = new MapBattleAbilityRandomizer(format, classFormat);
        var arts = new MapBattleCombatArtRandomizer(format, classFormat);
        var spellData = CreateSpellDocument();
        var battalionData = CreateBattalionDocument();
        for (var seed = 0; seed < 16; seed++)
        {
            Assert.NotEqual((ushort)0, ReadInventory(weapons.Transform(map, classes, seed, default,
                new(Weapons: true, Equipment: false, Items: false, Drops: false, Holders: true, ForceCommanders: true)), 0, 0));
            Assert.NotEqual((byte)0, spells.Transform(map, classes, spellData, seed, false, true,
                randomizeEnemyHolders: true, forceEnemyCommanders: true).Bytes[24 + 36]);
            Assert.Equal((byte)1, battalions.Transform(map, classes, battalionData, seed, false, true,
                randomizeEnemyHolders: true, forceEnemyCommanders: true).Bytes[24 + 32]);
            Assert.NotEqual((byte)0, abilities.Transform(map, classes, seed, false, true, 0, forceEnemyCommanders: true).Bytes[24 + 20]);
            Assert.NotEqual((byte)0, arts.Transform(map, classes, seed, false, true, 0, forceEnemyCommanders: true).Bytes[24 + 38]);

            CheckNonCommanders(force => weapons.Transform(map, classes, seed, default,
                new(Weapons: true, Equipment: false, Items: false, Drops: false, Holders: true, ForceCommanders: force)));
            CheckNonCommanders(force => spells.Transform(map, classes, spellData, seed, false, true,
                randomizeEnemyHolders: true, forceEnemyCommanders: force));
            CheckNonCommanders(force => battalions.Transform(map, classes, battalionData, seed, false, true,
                randomizeEnemyHolders: true, forceEnemyCommanders: force));
            CheckNonCommanders(force => abilities.Transform(map, classes, seed, false, true, forceEnemyCommanders: force));
            CheckNonCommanders(force => arts.Transform(map, classes, seed, false, true, forceEnemyCommanders: force));
        }

        void CheckNonCommanders(Func<bool, MapBattleDocument> transform)
        {
            const int firstNonCommander = MapBattleFormat.HeaderLength + MapBattleFormat.UnitRecordLength;
            Assert.Equal(transform(false).Bytes[firstNonCommander..], transform(true).Bytes[firstNonCommander..]);
        }
    }

    [Fact]
    public void MapAbilitiesSpellsBattalionsAndArtsUseIndependentStreamsForEachSide()
    {
        var map = CreateDocument() with { Data0Index = 111 };
        for (var slot = 0; slot < 6; slot++)
        {
            WriteUnit(map.Bytes, 0, slot, (ushort)(slot + 1), 10, (byte)(slot / 2));
            var offset = MapBattleFormat.HeaderLength + slot * MapBattleFormat.UnitRecordLength;
            map.Bytes[offset + 4] = 1;
            map.Bytes[offset + 32] = 1;
            map.Bytes[offset + 36] = 14;
        }
        var classes = CreateCompatibleClassDocument();
        classes.Bytes[ClassDataLayout.RecordPosition(0, 80)] = 5;
        var items = CreateSpellDocument();
        var mapFormat = new MapBattleFormat();
        var classFormat = new ClassDataFormat();
        var itemFormat = new ItemDataFormat();
        var abilityRandomizer = new MapBattleAbilityRandomizer(mapFormat, classFormat);
        var spellRandomizer = new MapBattleSpellRandomizer(mapFormat, classFormat, itemFormat);
        var battalionRandomizer = new MapBattleBattalionRandomizer(mapFormat, itemFormat, classFormat);
        var combatArtRandomizer = new MapBattleCombatArtRandomizer(mapFormat, classFormat);
        var battalions = CreateBattalionDocument();

        foreach (var seed in Enumerable.Range(0, 8))
        {
            CheckSides((source, allies, enemies) => abilityRandomizer.Transform(source, classes, seed, allies, enemies, 100));
            CheckSides((source, allies, enemies) => spellRandomizer.Transform(source, classes, items, seed, allies, enemies));
            CheckSides((source, allies, enemies) => battalionRandomizer.Transform(source, classes, battalions, seed, allies, enemies));
            CheckSides((source, allies, enemies) => combatArtRandomizer.Transform(source, classes, seed, allies, enemies, 100));
        }

        void CheckSides(Func<MapBattleDocument, bool, bool, MapBattleDocument> transform)
        {
            var allies = transform(map, true, false);
            var enemies = transform(map, false, true);
            var both = transform(map, true, true);
            Assert.Equal(both.Bytes, transform(allies, false, true).Bytes);
            Assert.Equal(both.Bytes, transform(enemies, true, false).Bytes);
        }
    }

    [Fact]
    public void MapInventoryRollsStayOnTheSelectedSide()
    {
        var map = CreateDocument() with { Data0Index = 111 };
        for (var slot = 0; slot < 40; slot++)
        {
            WriteUnit(map.Bytes, 0, slot, (ushort)(slot + 1), 10, (byte)(slot % 2));
            var offset = MapBattleFormat.HeaderLength + slot * MapBattleFormat.UnitRecordLength;
            map.Bytes[offset + 4] = 1;
            BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(offset + 6), 17);
        }
        var classes = CreateCompatibleClassDocument();
        var randomizer = new MapBattleInventoryRandomizer(new MapBattleFormat(), new ClassDataFormat());
        var options = new MapInventoryOptions(Weapons: true, Equipment: true, Items: true, Drops: true, Holders: true);
        const int seed = 42;

        var allies = randomizer.Transform(map, classes, seed, options, default);
        var enemies = randomizer.Transform(map, classes, seed, default, options);
        var both = randomizer.Transform(map, classes, seed, options, options);

        Assert.Equal(both.Bytes, randomizer.Transform(allies, classes, seed, default, options).Bytes);
        Assert.Equal(both.Bytes, randomizer.Transform(enemies, classes, seed, options, default).Bytes);
    }

    [Fact]
    public void AbilityAndCombatArtSelectionUseSeparateRolls()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 1, 10, 1);
        map.Bytes[24 + 4] = 1;
        var classes = CreateCompatibleClassDocument();
        var format = new MapBattleFormat();
        var classFormat = new ClassDataFormat();
        var abilities = new MapBattleAbilityRandomizer(format, classFormat);
        var arts = new MapBattleCombatArtRandomizer(format, classFormat);

        var outcomes = Enumerable.Range(0, 64).Select(seed => (
            Ability: abilities.Transform(map, classes, seed, false, true).Bytes[24 + 20] != 0,
            Art: arts.Transform(map, classes, seed, false, true).Bytes[24 + 38] != 0)).ToArray();

        Assert.Contains((true, false), outcomes);
        Assert.Contains((false, true), outcomes);
    }

    [Fact]
    public void ClasslessNpcInventoryUsesLegacySlotsAndClearsEmptyDrops()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 101, 10, 2);
        WriteUnit(map.Bytes, 0, 1, 102, 10, 2);
        WriteUnit(map.Bytes, 0, 2, 161, 10, 2);
        BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(24 + 6), 1001);
        BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(24 + 18), 4);
        var empty = 24 + MapBattleFormat.UnitRecordLength;
        BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(empty + 6), 601);
        BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(empty + 18), 2);
        var monster = empty + MapBattleFormat.UnitRecordLength;
        BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(monster + 6), 601);
        BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(monster + 18), 2);

        var randomizer = new MapBattleInventoryRandomizer(new MapBattleFormat(), new ClassDataFormat());
        var classes = CreateCompatibleClassDocument();
        var outputs = Enumerable.Range(0, 32).Select(seed => randomizer.Transform(map, classes, seed, default,
            new(Weapons: false, Equipment: true, Items: false, Drops: false))).ToArray();
        Assert.All(outputs, output =>
        {
            Assert.Equal((ushort)0, ReadInventory(output, 0, 0));
            Assert.Contains((ushort)1001, Enumerable.Range(1, 5).Select(slot => ReadInventory(output, 0, slot)));
            Assert.Equal((ushort)601, ReadInventory(output, 2, 0));
        });
        Assert.Contains(outputs, output => ReadInventory(output, 1, 0) == 0 && ReadDrop(output, 1) == 0);
    }

    [Fact]
    public void ClasslessNpcAbilitiesUseTheLegacyCharacterTier()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 101, 10, 2); // Character index 100 has legacy tier 1.
        var result = new MapBattleAbilityRandomizer(new MapBattleFormat(), new ClassDataFormat())
            .Transform(map, CreateCompatibleClassDocument(), 13, false, true, 100);

        Assert.InRange(result.Bytes.Skip(24 + 20).Take(5).Count(ability => ability != 0), 1, 3);
    }

    [Fact]
    public void MapHumanUnitSystemsSkipMonsterClasses()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 1, 10, 1);
        map.Bytes[24 + 4] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(24 + 6), 601);
        BinaryPrimitives.WriteUInt16LittleEndian(map.Bytes.AsSpan(24 + 18), 99);
        map.Bytes[24 + 32] = 1; map.Bytes[24 + 34] = 8; map.Bytes[24 + 35] = 4;
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = 0;
        var classes = new ClassDataDocument("classes.bin", classBytes);

        var inventory = new MapBattleInventoryRandomizer(new MapBattleFormat(), new ClassDataFormat()).Transform(map, classes, 5, default, new(Weapons: false, Equipment: true, Items: true, Drops: false));
        var drops = new MapBattleInventoryRandomizer(new MapBattleFormat(), new ClassDataFormat()).Transform(map, classes, 5, default, new(Weapons: false, Equipment: false, Items: false, Drops: true));
        var battalions = new MapBattleBattalionRandomizer(new MapBattleFormat(), new ItemDataFormat(), new ClassDataFormat()).Transform(map, classes, CreateBattalionDocument(), 5, false, true);

        Assert.Equal((ushort)601, ReadInventory(inventory, 0, 0));
        Assert.Equal((ushort)99, ReadDrop(drops, 0));
        Assert.Equal((byte)1, battalions.Bytes[24 + 32]);
        Assert.Equal((byte)8, battalions.Bytes[24 + 34]);
        Assert.Equal((byte)4, battalions.Bytes[24 + 35]);
    }

    [Fact]
    public void TerrainAwarePlacementUsesMovementCostsAndLeavesUnitsInPlaceWhenThereIsNoSafeTile()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 401, 10, 1, 30, 30);
        WriteUnit(map.Bytes, 0, 1, 402, 10, 1, 30, 31);
        var first = MapBattleFormat.HeaderLength;
        var second = first + MapBattleFormat.UnitRecordLength;
        map.Bytes[first + 4] = 1;
        map.Bytes[second + 4] = 2;
        map.Bytes[first + MapBattleFormat.UnitAiTypeOffset] = 3;
        map.Bytes[second + MapBattleFormat.UnitAiTypeOffset] = 3;
        var classes = CreateCompatibleClassDocument();
        classes.Bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.MovementTypeOffset)] = 6;

        var grid = new ushort[1024];
        grid[30 * 32 + 31] = 1; // Infantry only.
        grid[31 * 32 + 31] = 1 << 6; // Fliers only.
        var rules = new MapBattlePlacementRules(grid, classes, runtimeClasses: false);
        var format = new MapBattleFormat();
        var result = new MapBattleDeploymentRandomizer(format).Transform(map, 1, false, true, false, 100, false, rules);
        var moved = format.ReadUnits(result);
        Assert.Equal(((byte)31, (byte)30), (moved[0].PositionX, moved[0].PositionY));
        Assert.Equal(((byte)31, (byte)31), (moved[1].PositionX, moved[1].PositionY));

        var added = new MapBattleExtraEnemyRandomizer(format).Transform(map, 1, 500, 500, rules);
        var extras = format.ReadUnits(added).Skip(2).ToArray();
        Assert.Equal(2, extras.Length);
        Assert.All(extras, unit => Assert.True(rules.CanStand(unit.PositionX, unit.PositionY, rules.GetMovementMask(added.Bytes, unit))));

        var runtimeRules = new MapBattlePlacementRules(grid, classes, runtimeClasses: true);
        var unchanged = new MapBattleDeploymentRandomizer(format).Transform(map, 1, false, true, false, 100, false, runtimeRules);
        Assert.Equal(map.Bytes, unchanged.Bytes);
    }

    [Fact]
    public void DeploymentTileSearchExpandsOnlyAfterExhaustingTheStartingManhattanRadius()
    {
        var map = CreateDocument();
        WriteUnit(map.Bytes, 0, 0, 401, 10, 1, 10, 10);
        var anchor = Assert.Single(new MapBattleFormat().ReadUnits(map));
        var grid = new ushort[1024];
        grid[10 * 32 + 14] = 1;
        grid[12 * 32 + 13] = 1;
        grid[14 * 32 + 14] = 1;
        grid[14 * 32 + 15] = 1;
        var rules = new MapBattlePlacementRules(grid, CreateCompatibleClassDocument(), runtimeClasses: false);
        var occupied = new HashSet<(byte X, byte Y)> { (10, 10) };
        var random = new Random(44);

        Check(MapBattlePlacement.AdditionRadius, (14, 10));
        Check(MapBattlePlacement.AdditionRadius, (13, 12));
        Check(MapBattlePlacement.RelocationRadius, (14, 14));
        Check(MapBattlePlacement.RelocationRadius, (15, 14));
        Assert.False(MapBattlePlacement.TryReserveTile(anchor, 8, occupied, random, rules, 1, out _));

        void Check(int radius, (byte X, byte Y) expected)
        {
            Assert.True(MapBattlePlacement.TryReserveTile(anchor, radius, occupied, random, rules, 1, out var tile));
            Assert.Equal(expected, tile);
        }
    }

    private static MapBattleDocument CreateDocument()
    {
        var bytes = new byte[MapBattleFormat.HeaderLength + (MapBattleFormat.RouteCount * MapBattleFormat.UnitTableLength)];
        for (var route = 0; route < MapBattleFormat.RouteCount; route++)
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12 + route * sizeof(int)), route * MapBattleFormat.UnitTableLength);
        return new("test.bai", bytes);
    }

    private static MapBattleDocument CreateDocumentWithItems()
    {
        const int extras = 20;
        var bytes = new byte[MapBattleFormat.HeaderLength + (MapBattleFormat.RouteCount * MapBattleFormat.UnitTableLength) + extras];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), 0);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), MapBattleFormat.UnitTableLength + extras);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20), 2 * MapBattleFormat.UnitTableLength + extras);
        bytes[4] = 1;
        bytes[7] = 2;
        bytes[MapBattleFormat.HeaderLength + MapBattleFormat.UnitTableLength] = 77;
        var itemOffset = MapBattleFormat.HeaderLength + MapBattleFormat.UnitTableLength + 4;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(itemOffset), 101);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(itemOffset + 8), 202);
        return new("test.bai", bytes);
    }

    private static ClassDataDocument CreateCompatibleClassDocument()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 0; index < ClassDataLayout.ClassRecordCount; index++)
        {
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = index is 0 or 1 ? (byte)1 : (byte)2;
        }
        return new("classes.bin", bytes);
    }

    private static ItemDataDocument CreateBattalionDocument()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 12);
        var header = 4 + ItemDataLayout.BattalionTableIndex * 8;
        var tableHeaderOffset = ItemDataLayout.BattalionTableOffset - 64;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(header), (uint)tableHeaderOffset);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(header + 4), (uint)(64 + ItemDataLayout.BattalionRecordCount * ItemDataLayout.BattalionRecordLength));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(tableHeaderOffset + 4), ItemDataLayout.BattalionRecordCount);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(tableHeaderOffset + 8), ItemDataLayout.BattalionRecordLength);
        foreach (var index in new[] { 4, 41, 76 }) bytes[ItemDataLayout.BattalionPosition(index, 6)] = 10;
        return new("battalions.bin", bytes);
    }

    private static ushort ReadInventory(MapBattleDocument document, int unit, int slot)
    {
        var offset = MapBattleFormat.HeaderLength + unit * MapBattleFormat.UnitRecordLength + 6 + slot * 2;
        return BinaryPrimitives.ReadUInt16LittleEndian(document.Bytes.AsSpan(offset));
    }

    private static ushort ReadDrop(MapBattleDocument document, int unit) => BinaryPrimitives.ReadUInt16LittleEndian(document.Bytes.AsSpan(MapBattleFormat.HeaderLength + unit * MapBattleFormat.UnitRecordLength + 18));

    private static ItemDataDocument CreateSpellDocument()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 2);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12), 12_196);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 976);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12_196 + 4), 38);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12_196 + 8), 24);
        bytes[ItemDataLayout.SpellPosition(0, ItemDataLayout.WeaponTypeOffset)] = 5;
        bytes[ItemDataLayout.SpellPosition(1, ItemDataLayout.WeaponTypeOffset)] = 5;
        return new("spells.bin", bytes);
    }

    private static void WriteUnit(byte[] bytes, int route, int slot, ushort characterId, byte level, byte allegiance, byte positionX = 0, byte positionY = 0)
    {
        var offset = MapBattleFormat.HeaderLength + route * MapBattleFormat.UnitTableLength + slot * MapBattleFormat.UnitRecordLength;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), characterId);
        bytes[offset + MapBattleFormat.UnitLevelOffset] = level;
        bytes[offset + MapBattleFormat.UnitAllegianceOffset] = allegiance;
        bytes[offset + MapBattleFormat.UnitPositionXOffset] = positionX;
        bytes[offset + MapBattleFormat.UnitPositionYOffset] = positionY;
    }
}
