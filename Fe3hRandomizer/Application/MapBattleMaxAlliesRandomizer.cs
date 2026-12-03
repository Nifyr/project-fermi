using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Fills vacant BAI slots with the legacy generic allied deployment record, up to the game's 36-unit deployment limit.</summary>
public sealed class MapBattleMaxAlliesRandomizer(MapBattleFormat format)
{
    public const int LegacyMaximumAllies = 36;
    private const ushort LegacyGenericAllyCharacterId = 300;

    public MapBattleDocument Transform(MapBattleDocument source, int seed)
        => Transform(source, seed, null);

    internal MapBattleDocument Transform(MapBattleDocument source, int seed, MapBattlePlacementRules? rules)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid BAI document is required.");

        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.ForMap(seed, "map.extra-allies", source);
        var mapUnits = format.ReadUnits(source);
        foreach (var route in format.ReadRoutes(source))
        {
            var units = mapUnits.Where(unit => unit.Route == route.Index).ToArray();
            var allies = units.Where(unit => unit.Allegiance == 0).ToArray();
            if (allies.Length >= LegacyMaximumAllies) continue;
            var anchors = allies.Where(unit => rules?.CanRelocate(source.Bytes, unit) ?? true).ToArray();
            if (anchors.Length == 0) continue;
            var occupied = MapBattlePlacement.Occupied(source.Bytes, route, units);
            foreach (var targetOffset in MapBattlePlacement.Vacancies(source.Bytes, route).Take(LegacyMaximumAllies - allies.Length))
            {
                var anchor = anchors[random.Next(anchors.Length)];
                if (!MapBattlePlacement.TryReserveTile(anchor, MapBattlePlacement.AdditionRadius, occupied, random, rules, ushort.MaxValue, out var tile)) break;
                Array.Clear(bytes, targetOffset, MapBattleFormat.UnitRecordLength);
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(targetOffset), LegacyGenericAllyCharacterId);
                MapBattlePlacement.WriteTile(bytes, targetOffset, tile);
                bytes[targetOffset + MapBattleFormat.UnitAllegianceOffset] = 0;
                bytes[targetOffset + MapBattleFormat.UnitAiTypeOffset] = 1;
                bytes[targetOffset + 35] = 1; // legacy generic-ally template's initial flag
            }
        }
        return source with { Bytes = bytes };
    }
}
