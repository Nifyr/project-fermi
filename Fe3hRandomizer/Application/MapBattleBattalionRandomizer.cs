using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Generates map battalion IDs from the validated global battalion table using fixed legacy holder defaults.</summary>
public sealed class MapBattleBattalionRandomizer(MapBattleFormat format, ItemDataFormat itemFormat, ClassDataFormat classFormat)
{
    private const int HasBattalionOffset = 32;
    private const int BattalionIdOffset = 34;
    private const int BattalionStrengthOffset = 35;
    private const int LegacyHolderPercentage = 10;
    private const byte LegacyStrength = 5;

    public MapBattleDocument Transform(MapBattleDocument source, ClassDataDocument classes, ItemDataDocument items, int seed,
        bool randomizeAllies, bool randomizeEnemies, bool randomizeAlliedHolders = false, bool randomizeEnemyHolders = false,
        bool forceEnemyCommanders = false)
    {
        ArgumentNullException.ThrowIfNull(source); ArgumentNullException.ThrowIfNull(classes); ArgumentNullException.ThrowIfNull(items);
        if (!randomizeAllies && !randomizeEnemies) return source;
        if (!format.Validate(source).IsValid || !classFormat.Validate(classes).IsValid || !itemFormat.ValidateBattalionTable(items).IsValid)
            throw new InvalidOperationException("Validated map, class, and battalion documents are required.");

        var bytes = (byte[])source.Bytes.Clone();
        var classRecords = classFormat.Describe(classes);
        var unitRolls = new MapUnitRolls(seed, source, "map.allied-battalions", "map.battalions", "map.commander-battalions");
        foreach (var unit in format.ReadUnits(source))
        {
            if (!MapUnitRolls.Includes(unit, randomizeAllies, randomizeEnemies)) continue;
            var unitClass = LegacyUnitClassification.GetMapClass(bytes, unit, classRecords);
            if (LegacyUnitClassification.IsMapMonster(unit, unitClass)) continue;

            var allied = unit.Allegiance == 0;
            var random = unitRolls.ForUnit(unit);
            var rerollHolders = allied ? randomizeAlliedHolders : randomizeEnemyHolders;
            var hasBattalion = rerollHolders
                ? MapUnitRolls.Select(random, unit, LegacyHolderPercentage, forceEnemyCommanders)
                : source.Bytes[unit.Offset + HasBattalionOffset] == 1;
            bytes[unit.Offset + HasBattalionOffset] = hasBattalion ? (byte)1 : (byte)0;
            bytes[unit.Offset + BattalionIdOffset] = hasBattalion ? (byte)(LegacyBattalionPool.Pick(random) + 1) : (byte)0;
            if (hasBattalion) bytes[unit.Offset + BattalionStrengthOffset] = LegacyStrength;
        }
        return source with { Bytes = bytes };
    }
}
