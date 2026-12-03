using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Reserves legal tiles near a unit or deployment slot.</summary>
internal static class MapBattlePlacement
{
    public const int AdditionRadius = 4;
    public const int RelocationRadius = 8;

    public static void WriteTile(byte[] bytes, int offset, (byte X, byte Y) position)
    {
        bytes[offset + MapBattleFormat.UnitPositionXOffset] = position.X;
        bytes[offset + MapBattleFormat.UnitPositionYOffset] = position.Y;
    }

    public static bool TryReserveTile(MapBattleUnit anchor, int initialRadius, HashSet<(byte X, byte Y)> occupied,
        Random random, MapBattlePlacementRules? rules, ushort movementMask, out (byte X, byte Y) position)
    {
        position = default;
        var limit = rules is null ? byte.MaxValue : BattleTerrainFormat.GridSize - 1;
        int originX = anchor.PositionX, originY = anchor.PositionY;
        if (originX > limit || originY > limit) return false;
        var maxRadius = Math.Max(originX, limit - originX) + Math.Max(originY, limit - originY);
        var available = new List<(byte X, byte Y)>();
        for (var radius = initialRadius; radius <= maxRadius; radius++)
        {
            for (var x = Math.Max(0, originX - radius); x <= Math.Min(limit, originX + radius); x++)
            {
                var verticalDistance = radius - Math.Abs(x - originX);
                if (radius == initialRadius)
                {
                    for (var y = Math.Max(0, originY - verticalDistance); y <= Math.Min(limit, originY + verticalDistance); y++)
                        AddCandidate(x, y);
                }
                else
                {
                    AddCandidate(x, originY - verticalDistance);
                    if (verticalDistance > 0) AddCandidate(x, originY + verticalDistance);
                }
            }
            if (available.Count == 0) continue;
            position = available[random.Next(available.Count)];
            occupied.Add(position);
            return true;
        }
        return false;

        void AddCandidate(int x, int y)
        {
            if (y < 0 || y > limit) return;
            var tile = (X: (byte)x, Y: (byte)y);
            if (!occupied.Contains(tile) && (rules is null || rules.CanStand(tile.X, tile.Y, movementMask)))
                available.Add(tile);
        }
    }

    public static HashSet<(byte X, byte Y)> Occupied(byte[] bytes, MapBattleRoute route, IEnumerable<MapBattleUnit> stationaryUnits)
    {
        var positions = stationaryUnits.Select(unit => (unit.PositionX, unit.PositionY)).ToHashSet();
        for (var index = 0; index < route.SpecialCount; index++)
        {
            var offset = route.SpecialTableOffset + index * 4;
            positions.Add((bytes[offset], bytes[offset + 1]));
        }
        for (var index = 0; index < route.ItemCount; index++)
        {
            var offset = route.ItemTableOffset + index * 8;
            positions.Add((bytes[offset + 2], bytes[offset + 3]));
        }
        return positions;
    }

    public static IEnumerable<int> Vacancies(byte[] bytes, MapBattleRoute route) =>
        Enumerable.Range(0, MapBattleFormat.UnitRecordsPerRoute)
            .Select(slot => route.UnitTableOffset + slot * MapBattleFormat.UnitRecordLength)
            .Where(offset => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset)) == 0);

}
