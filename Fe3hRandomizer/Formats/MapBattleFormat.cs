using System.Buffers.Binary;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Formats;

/// <summary>
/// Characterizes the bounded BAI layout used by the battle-map files in the supported dump.
/// The header holds three route-relative offsets; every route reserves exactly 100 unit slots.
/// </summary>
public sealed class MapBattleFormat
{
    public const int HeaderLength = 24;
    public const int RouteCount = 3;
    public const int UnitRecordLength = 44;
    public const int UnitRecordsPerRoute = 100;
    public const int UnitTableLength = UnitRecordLength * UnitRecordsPerRoute;
    public const int UnitCharacterOffset = 0;
    public const int UnitLevelOffset = 28;
    public const int UnitAllegianceOffset = 29;
    public const int UnitPositionXOffset = 25;
    public const int UnitPositionYOffset = 26;
    public const int UnitAiTypeOffset = 33;
    private const int SpecialRecordLength = 4;
    internal const int ItemRecordLength = 8;

    public ValidationResult Validate(MapBattleDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var diagnostics = new List<Diagnostic>();
        if (document.Bytes.Length < HeaderLength + UnitTableLength)
        {
            diagnostics.Add(new(DiagnosticSeverity.Error, "BAI001", "The BAI file is too short for its header and first unit route."));
            return new(diagnostics);
        }

        var ranges = new List<(long Start, long End, int Route)>();
        for (var route = 0; route < RouteCount; route++)
        {
            var unitStart = GetRouteStart(document.Bytes, route);
            var specialCount = document.Bytes[4 + route];
            var itemCount = document.Bytes[7 + route];
            var requiredEnd = unitStart + UnitTableLength + (specialCount * SpecialRecordLength) + (itemCount * ItemRecordLength);
            if (unitStart < HeaderLength || requiredEnd > document.Bytes.Length)
                diagnostics.Add(new(DiagnosticSeverity.Error, "BAI002", $"Route {route} points outside the BAI file."));
            else
                ranges.Add((unitStart, requiredEnd, route));
        }
        foreach (var left in ranges)
        foreach (var right in ranges.Where(candidate => candidate.Route > left.Route))
            if (left.Start < right.End && right.Start < left.End)
                diagnostics.Add(new(DiagnosticSeverity.Error, "BAI003", $"Routes {left.Route} and {right.Route} overlap in the BAI file."));
        return new(diagnostics);
    }

    public IReadOnlyList<MapBattleUnit> ReadUnits(MapBattleDocument document)
    {
        if (!Validate(document).IsValid) throw new InvalidOperationException("A validated BAI document is required.");
        var units = new List<MapBattleUnit>(RouteCount * UnitRecordsPerRoute);
        for (var route = 0; route < RouteCount; route++)
        {
            var routeStart = checked((int)GetRouteStart(document.Bytes, route));
            for (var slot = 0; slot < UnitRecordsPerRoute; slot++)
            {
                var offset = routeStart + (slot * UnitRecordLength);
                var characterId = BinaryPrimitives.ReadUInt16LittleEndian(document.Bytes.AsSpan(offset + UnitCharacterOffset));
                if (characterId != 0)
                    units.Add(new(route, offset, document.Bytes[offset + UnitAllegianceOffset], characterId, document.Bytes[offset + UnitLevelOffset], document.Bytes[offset + UnitPositionXOffset], document.Bytes[offset + UnitPositionYOffset], document.Bytes[offset + UnitAiTypeOffset] == 0 && document.Bytes[offset + UnitAllegianceOffset] is 1 or 3));
            }
        }
        return units;
    }

    public IReadOnlyList<MapBattleItem> ReadItems(MapBattleDocument document)
    {
        if (!Validate(document).IsValid) throw new InvalidOperationException("A validated BAI document is required.");
        var items = new List<MapBattleItem>();
        for (var route = 0; route < RouteCount; route++)
        {
            var routeStart = checked((int)GetRouteStart(document.Bytes, route));
            var itemStart = routeStart + UnitTableLength + (document.Bytes[4 + route] * SpecialRecordLength);
            for (var entry = 0; entry < document.Bytes[7 + route]; entry++)
            {
                var offset = itemStart + entry * ItemRecordLength;
                var itemId = BinaryPrimitives.ReadUInt16LittleEndian(document.Bytes.AsSpan(offset));
                if (itemId != 0) items.Add(new(offset, itemId));
            }
        }
        return items;
    }

    public IReadOnlyList<MapBattleRoute> ReadRoutes(MapBattleDocument document)
    {
        if (!Validate(document).IsValid) throw new InvalidOperationException("A validated BAI document is required.");
        var routes = new MapBattleRoute[RouteCount];
        for (var route = 0; route < RouteCount; route++)
        {
            var unitStart = checked((int)GetRouteStart(document.Bytes, route));
            var specialCount = document.Bytes[4 + route];
            var itemCount = document.Bytes[7 + route];
            var specialStart = unitStart + UnitTableLength;
            routes[route] = new(route, unitStart, specialStart, specialStart + specialCount * SpecialRecordLength, specialCount, itemCount);
        }
        return routes;
    }

    private static long GetRouteStart(byte[] bytes, int route)
    {
        var relativeOffset = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12 + (route * sizeof(int))));
        return (long)HeaderLength + relativeOffset;
    }
}
