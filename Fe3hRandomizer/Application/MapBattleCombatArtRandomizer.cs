using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Assigns combat arts from the legacy verified weapon-type pools, preserving class compatibility.</summary>
public sealed class MapBattleCombatArtRandomizer(MapBattleFormat mapFormat, ClassDataFormat classFormat)
{
    public const int LegacyDefaultSelectionPercentage = 10;
    private const int CombatArtOffset = 38;
    internal static readonly int[][] AvailableArts =
    [
        [0,1,2,3,4,5,6,7,8,9,40,50,51,52,53,54,55,56,57,65,66,68,70,75,76,77],
        [10,11,12,13,14,15,16,17,18,19,40,50,51,52,53,54,58,59,60,66,71,77],
        [20,21,22,23,24,25,26,27,28,29,40,50,51,52,53,54,61,62,64,66,73,74,77],
        [30,31,32,33,34,35,36,37,38,39,40,50,51,52,53,54,63,66,67,72,77],
        [40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,66,69,77,78,79],
        [40,50,51,52,53,54,66,77]
    ];

    public MapBattleDocument Transform(MapBattleDocument source, ClassDataDocument classes, int seed, bool randomizeAllies, bool randomizeEnemies,
        int selectionPercentage = LegacyDefaultSelectionPercentage, bool forceEnemyCommanders = false)
    {
        ArgumentNullException.ThrowIfNull(source); ArgumentNullException.ThrowIfNull(classes);
        if (!randomizeAllies && !randomizeEnemies) return source;
        if (selectionPercentage is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(selectionPercentage));
        if (!mapFormat.Validate(source).IsValid || !classFormat.Validate(classes).IsValid) throw new InvalidOperationException("Validated map and class documents are required.");
        var classRecords = classFormat.Describe(classes);
        var bytes = (byte[])source.Bytes.Clone();
        var unitRolls = new MapUnitRolls(seed, source, "map.allied-combat-arts", "map.combat-arts", "map.commander-combat-arts");
        foreach (var unit in mapFormat.ReadUnits(source))
        {
            if (!MapUnitRolls.Includes(unit, randomizeAllies, randomizeEnemies)) continue;
            var unitClass = LegacyUnitClassification.GetMapClass(bytes, unit, classRecords);
            if (LegacyUnitClassification.IsMapMonster(unit, unitClass)) continue;
            var random = unitRolls.ForUnit(unit);
            var selected = MapUnitRolls.Select(random, unit, selectionPercentage, forceEnemyCommanders);
            if (!selected || unitClass is null)
            {
                bytes[unit.Offset + CombatArtOffset] = 0;
                continue;
            }
            var candidates = new[] { unitClass.PrimaryWeaponType, unitClass.SecondaryWeaponType == 0 ? byte.MaxValue : unitClass.SecondaryWeaponType }
                .Where(type => type < 5).SelectMany(type => AvailableArts[type]).ToArray();
            if (candidates.Length > 0) bytes[unit.Offset + CombatArtOffset] = (byte)(candidates[random.Next(candidates.Length)] + 1);
        }
        return source with { Bytes = bytes };
    }

}
