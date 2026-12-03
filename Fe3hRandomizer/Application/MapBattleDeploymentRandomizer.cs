using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Relocates selected units near their original positions.</summary>
public sealed class MapBattleDeploymentRandomizer(MapBattleFormat format)
{
    public const int LegacyDefaultSelectionPercentage = 10;

    public MapBattleDocument Transform(MapBattleDocument source, int seed, bool randomizeAllies, bool randomizeEnemies, bool randomizeNpcs = false, decimal selectionPercentage = LegacyDefaultSelectionPercentage, bool randomizeEnemyCommanders = false)
        => Transform(source, seed, randomizeAllies, randomizeEnemies, randomizeNpcs, selectionPercentage, randomizeEnemyCommanders, null);

    internal MapBattleDocument Transform(MapBattleDocument source, int seed, bool randomizeAllies,
        bool randomizeEnemies, bool randomizeNpcs, decimal selectionPercentage, bool randomizeEnemyCommanders,
        MapBattlePlacementRules? rules)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!randomizeAllies && !randomizeEnemies && !randomizeNpcs) return source;
        if (selectionPercentage is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(selectionPercentage));
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid BAI document is required.");

        var bytes = (byte[])source.Bytes.Clone();
        var selectionProbability = (double)selectionPercentage / 100;
        if (selectionProbability == 0) return source;

        var allies = CreateGroup("map.allied-deployments", randomizeAllies, unit => unit.Allegiance == 0);
        var enemies = CreateGroup("map.deployments", randomizeEnemies,
            unit => unit.Allegiance is 1 or 3 && !unit.IsEnemyCommander);
        var npcs = CreateGroup("map.npc-deployments", randomizeNpcs, unit => unit.Allegiance == 2);
        var commanders = CreateGroup("map.commander-deployments", randomizeEnemies && randomizeEnemyCommanders,
            unit => unit.IsEnemyCommander);
        var groups = new[] { allies, enemies, npcs, commanders };
        // Only earlier groups can reserve tiles needed by an enabled group.
        var groupCount = Array.FindLastIndex(groups, group => group.Enabled) + 1;

        var units = format.ReadUnits(source);
        foreach (var route in format.ReadRoutes(source))
        {
            var routeUnits = units.Where(unit => unit.Route == route.Index).ToArray();
            // Reserve original positions for units that may need to stay where they are.
            var occupied = MapBattlePlacement.Occupied(source.Bytes, route, routeUnits);
            foreach (var group in groups.AsSpan(0, groupCount))
            {
                var movers = routeUnits.Where(unit => group.Includes(unit)
                    && group.Selection.NextDouble() < selectionProbability && (rules?.CanRelocate(source.Bytes, unit) ?? true)).ToArray();
                if (movers.Length == 0) continue;

                foreach (var unit in movers)
                {
                    var mask = rules?.GetMovementMask(source.Bytes, unit) ?? ushort.MaxValue;
                    // Keep reservations independent of which earlier groups are enabled.
                    if (!MapBattlePlacement.TryReserveTile(unit, MapBattlePlacement.RelocationRadius, occupied, group.Placement, rules, mask, out var tile)) continue;
                    if (!group.Enabled) continue;
                    MapBattlePlacement.WriteTile(bytes, unit.Offset, tile);
                }
            }
        }
        return source with { Bytes = bytes };

        DeploymentGroup CreateGroup(string stream, bool enabled, Func<MapBattleUnit, bool> includes) =>
            new(enabled, includes, RandomStreams.ForMap(seed, stream, source),
                RandomStreams.ForMap(seed, stream + ".tiles", source));
    }

    private sealed record DeploymentGroup(bool Enabled, Func<MapBattleUnit, bool> Includes,
        Random Selection, Random Placement);
}
