using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes non-monster map classes within their legacy tiers.</summary>
public sealed class MapBattleClassRandomizer(MapBattleFormat mapFormat, ClassDataFormat classFormat)
{
    public MapBattleDocument Transform(MapBattleDocument source, ClassDataDocument classes, int seed, bool randomizeAllies, bool randomizeEnemies)
        => Transform(source, classes, seed, new MapClassRandomization(randomizeAllies), new MapClassRandomization(randomizeEnemies));

    public MapBattleDocument Transform(MapBattleDocument source, ClassDataDocument classes, int seed, MapClassRandomization allies, MapClassRandomization enemies)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(classes);
        if (!allies.Enabled && !enemies.Enabled) return source;
        if (!mapFormat.Validate(source).IsValid || !classFormat.Validate(classes).IsValid) throw new InvalidOperationException("Validated map and class documents are required.");

        var classRecords = classFormat.Describe(classes);
        var pools = classRecords.Where(record => record.IsSupportedForRandomization && !record.IsMonster && record.TierCode is >= 1 and <= 6)
            .GroupBy(Group)
            .ToDictionary(group => group.Key, group => group.Select(record => record.Index).ToArray());
        var classMap = BuildClassMap(pools, seed);
        var alliedRandom = RandomStreams.ForMap(seed, "map.allied-individual-classes", source);
        var enemyRandom = RandomStreams.ForMap(seed, "map.individual-classes", source);
        var bytes = (byte[])source.Bytes.Clone();
        foreach (var unit in mapFormat.ReadUnits(source))
        {
            var allied = unit.Allegiance == 0;
            var options = allied ? allies : LegacyUnitClassification.IsEnemyOrNpc(unit) ? enemies : default;
            if (!options.Enabled) continue;
            var encodedClass = source.Bytes[unit.Offset + 4];
            if (encodedClass == 0) continue;
            var classIndex = encodedClass - 1;
            if (classIndex >= ClassDataLayout.ClassRecordCount) continue;
            var record = classRecords[classIndex];
            if (!record.IsSupportedForRandomization || LegacyUnitClassification.IsMapMonster(unit, record)) continue;
            if (!pools.TryGetValue(Group(record), out var pool)) continue;
            var random = allied ? alliedRandom : enemyRandom;
            var replacement = options.Individual ? pool[random.Next(pool.Length)] : classMap[classIndex];
            bytes[unit.Offset + 4] = (byte)(replacement + 1);
        }
        return source with { Bytes = bytes };
    }

    private static byte Group(ClassRecord record) => record.TierCode == 5 ? (byte)3 : record.TierCode;

    private static IReadOnlyDictionary<int, int> BuildClassMap(IReadOnlyDictionary<byte, int[]> groups, int seed)
    {
        var random = RandomStreams.Create(seed, "map.grouped-classes");
        var map = new Dictionary<int, int>();
        foreach (var group in groups.OrderBy(pair => pair.Key))
        {
            var replacements = (int[])group.Value.Clone();
            for (var index = replacements.Length - 1; index > 0; index--)
            {
                var swap = random.Next(index + 1);
                (replacements[index], replacements[swap]) = (replacements[swap], replacements[index]);
            }
            for (var index = 0; index < group.Value.Length; index++) map[group.Value[index]] = replacements[index];
        }
        return map;
    }
}

public readonly record struct MapClassRandomization(bool Enabled, bool Individual = false);
