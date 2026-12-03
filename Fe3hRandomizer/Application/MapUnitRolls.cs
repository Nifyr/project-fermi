using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

internal sealed class MapUnitRolls(int seed, MapBattleDocument map, string allyStream, string enemyStream, string commanderStream)
{
    private readonly Random _allies = RandomStreams.ForMap(seed, allyStream, map);
    private readonly Random _enemies = RandomStreams.ForMap(seed, enemyStream, map);
    private readonly Random _commanders = RandomStreams.ForMap(seed, commanderStream, map);

    public Random ForUnit(MapBattleUnit unit) =>
        unit.IsEnemyCommander ? _commanders : unit.Allegiance == 0 ? _allies : _enemies;

    public static bool Includes(MapBattleUnit unit, bool allies, bool enemies) =>
        (allies && unit.Allegiance == 0) || (enemies && LegacyUnitClassification.IsEnemyOrNpc(unit));

    public static bool Select(Random random, MapBattleUnit unit, int percentage, bool forceEnemyCommanders) =>
        random.Next(100) < percentage || (forceEnemyCommanders && unit.IsEnemyCommander);
}
