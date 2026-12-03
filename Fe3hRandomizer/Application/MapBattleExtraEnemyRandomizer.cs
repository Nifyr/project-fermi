using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Adds copies of generic enemy records to vacant BAI slots using the legacy percentage range.</summary>
public sealed class MapBattleExtraEnemyRandomizer(MapBattleFormat format)
{
    public const int LegacyDefaultMinimumPercentage = 0;
    public const int LegacyDefaultMaximumPercentage = 20;
    public const int LegacyMaximumPercentage = 9_999;

    public MapBattleDocument Transform(MapBattleDocument source, int seed, int minimumPercentage = LegacyDefaultMinimumPercentage, int maximumPercentage = LegacyDefaultMaximumPercentage)
        => Transform(source, seed, minimumPercentage, maximumPercentage, null);

    internal MapBattleDocument Transform(MapBattleDocument source, int seed, int minimumPercentage, int maximumPercentage, MapBattlePlacementRules? rules)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (minimumPercentage is < 0 or > LegacyMaximumPercentage)
            throw new ArgumentOutOfRangeException(nameof(minimumPercentage));
        if (maximumPercentage < minimumPercentage || maximumPercentage > LegacyMaximumPercentage)
            throw new ArgumentOutOfRangeException(nameof(maximumPercentage));
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid BAI document is required.");

        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.ForMap(seed, "map.extra-enemies", source);
        var mapUnits = format.ReadUnits(source);
        foreach (var route in format.ReadRoutes(source))
        {
            var units = mapUnits.Where(unit => unit.Route == route.Index).ToArray();
            var enemies = units.Where(unit => unit.Allegiance is 1 or 3).ToArray();
            var templates = enemies.Where(unit => source.Bytes[unit.Offset + MapBattleFormat.UnitAiTypeOffset] == 3
                && !LegacyUnitClassification.IsNamed(unit.CharacterId - 1) && (rules?.CanRelocate(source.Bytes, unit) ?? true)).ToList();
            if (templates.Count == 0) continue;
            var requested = enemies.Length * random.Next(minimumPercentage, maximumPercentage + 1) / 100;
            if (requested == 0) continue;
            var occupied = MapBattlePlacement.Occupied(source.Bytes, route, units);
            foreach (var targetOffset in MapBattlePlacement.Vacancies(source.Bytes, route))
            {
                if (requested == 0 || templates.Count == 0) break;
                var index = random.Next(templates.Count);
                var template = templates[index];
                var mask = rules?.GetMovementMask(source.Bytes, template) ?? ushort.MaxValue;
                if (!MapBattlePlacement.TryReserveTile(template, MapBattlePlacement.AdditionRadius, occupied, random, rules, mask, out var tile))
                {
                    templates.RemoveAll(unit => (rules?.GetMovementMask(source.Bytes, unit) ?? ushort.MaxValue) == mask);
                    continue;
                }
                Array.Copy(source.Bytes, template.Offset, bytes, targetOffset, MapBattleFormat.UnitRecordLength);
                MapBattlePlacement.WriteTile(bytes, targetOffset, tile);
                bytes[targetOffset + 30] = 0; // Legacy copies clear the one-shot/event flag.
                requested--;
            }
        }
        return source with { Bytes = bytes };
    }
}
