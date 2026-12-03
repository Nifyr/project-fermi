using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>
/// Rebuilds BAI spell sets from the legacy class-compatible pools, with optional holder selection.
/// </summary>
public sealed class MapBattleSpellRandomizer(MapBattleFormat mapFormat, ClassDataFormat classFormat, ItemDataFormat itemFormat)
{
    private const int FirstSpellOffset = 36;
    private const int SecondSpellOffset = 37;
    private const int LegacySecondSpellPercentage = 30;

    // Indexed by legacy weapon type (Reason, Faith, Dark), then rank bucket E/A.
    // BAI stores spell-table indexes plus one.
    private static readonly int[][][] SpellsByTypeAndRank =
    [
        [], [], [], [], [],
        [[0, 3, 6, 9], [], [1, 4, 7, 11], [2, 5, 8, 10, 12], [13], []],
        // BAI only receives offensive Faith magic in the legacy randomizer.
        [[28], [], [29], [30], [31], []],
        [[14, 15, 16], [], [17, 18, 19], [20], [21, 22, 23], []]
    ];

    public MapBattleDocument Transform(MapBattleDocument source, ClassDataDocument classes, ItemDataDocument items, int seed,
        bool randomizeAllies, bool randomizeEnemies, bool randomizeAlliedHolders = false, bool randomizeEnemyHolders = false,
        bool forceEnemyCommanders = false)
    {
        ArgumentNullException.ThrowIfNull(source); ArgumentNullException.ThrowIfNull(classes); ArgumentNullException.ThrowIfNull(items);
        if (!randomizeAllies && !randomizeEnemies) return source;
        if (!mapFormat.Validate(source).IsValid || !classFormat.Validate(classes).IsValid || !itemFormat.ValidateSpellTable(items).IsValid)
            throw new InvalidOperationException("Validated map, class, and spell documents are required.");

        var classRecords = classFormat.Describe(classes);
        var bytes = (byte[])source.Bytes.Clone();
        var unitRolls = new MapUnitRolls(seed, source, "map.allied-spells", "map.spells", "map.commander-spells");
        GenerateForSide(randomizeAllies, allied: true, randomizeAlliedHolders);
        GenerateForSide(randomizeEnemies, allied: false, randomizeEnemyHolders);
        return source with { Bytes = bytes };

        void GenerateForSide(bool enabled, bool allied, bool rerollHolders)
        {
            if (!enabled) return;
            foreach (var unit in mapFormat.ReadUnits(source))
            {
                if (!MapUnitRolls.Includes(unit, allies: allied, enemies: !allied)) continue;
                var unitClass = LegacyUnitClassification.GetMapClass(bytes, unit, classRecords);
                if (LegacyUnitClassification.IsMapMonster(unit, unitClass)) continue;
                var rolls = unitRolls.ForUnit(unit);
                var hasSpells = rerollHolders
                    ? MapUnitRolls.Select(rolls, unit, 10, forceEnemyCommanders)
                    : source.Bytes[unit.Offset + FirstSpellOffset] != 0 || source.Bytes[unit.Offset + SecondSpellOffset] != 0;
                bytes[unit.Offset + FirstSpellOffset] = 0;
                bytes[unit.Offset + SecondSpellOffset] = 0;
                if (!hasSpells || unitClass is null) continue;
                var pools = GetTypePools(unitClass, LegacyUnitClassification.GetMapTier(unit, unitClass)).ToArray();
                if (pools.Length == 0) continue;

                bytes[unit.Offset + FirstSpellOffset] = PickSpell(pools, rolls);
                if (rolls.Next(100) < LegacySecondSpellPercentage)
                    bytes[unit.Offset + SecondSpellOffset] = PickSpell(pools, rolls);
            }
        }

        static byte PickSpell(int[][] pools, Random random)
        {
            var pool = pools[random.Next(pools.Length)];
            return checked((byte)(pool[random.Next(pool.Length)] + 1));
        }
    }

    private static IEnumerable<int[]> GetTypePools(ClassRecord unitClass, byte tier)
    {
        var rank = tier switch { 0 => 1, 1 => 2, 2 => 3, 3 => 4, 4 or 6 => 5, _ => 0 };
        foreach (var weaponType in new[] { unitClass.PrimaryWeaponType, unitClass.SecondaryWeaponType })
        {
            if (weaponType is < 5 or > 7) continue;
            yield return GetOffensiveSpellPool(weaponType, rank);
        }
    }

    internal static int[] GetOffensiveSpellPool(int weaponType, int maximumRank) =>
        SpellsByTypeAndRank[weaponType].Take(maximumRank / 2 + 1).SelectMany(bucket => bucket).ToArray();

}
