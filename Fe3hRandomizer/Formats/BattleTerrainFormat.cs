using System.Buffers.Binary;

namespace Fe3hRandomizer.Formats;

internal sealed class BattleTerrainFormat
{
    public const int GridSize = 32;
    private const int GridHeaderLength = 8;
    private const int TileLength = 2;
    internal const int StatCount = 4;
    private const int FirstStatOffset = 4;
    private const int WallHpOffset = 8;
    private const int MovementCostCategoryOffset = 10;
    private const ushort InfantryMovementMask = 1;

    public static bool IsInBounds(byte x, byte y) => x < GridSize && y < GridSize;

    // The four combat stats are consecutive. Wall HP and movement category also define group identity.
    internal static IEnumerable<int[]> ReadInfantryPassableStatGroups(byte[] stageData, bool includeNeutral)
    {
        var masks = ReadMovementMasks(stageData);
        var terrain = new ExpandableDataFormat().ReadTable(stageData, 0);
        return Enumerable.Range(0, masks.Length)
            .Where(tile => (masks[tile] & InfantryMovementMask) != 0)
            .Select(tile => (int)terrain.EntriesOffset + tile * (int)terrain.EntryLength)
            .GroupBy(position => (
                Stats: BinaryPrimitives.ReadUInt32LittleEndian(stageData.AsSpan(position + FirstStatOffset, StatCount)),
                WallHp: stageData[position + WallHpOffset],
                MovementCategory: stageData[position + MovementCostCategoryOffset]))
            .Where(group => includeNeutral || group.Key.Stats != 0)
            .Select(group => group.Select(position => position + FirstStatOffset).ToArray());
    }

    public static ushort[] ReadMovementMasks(byte[] stageData)
    {
        var format = new ExpandableDataFormat();
        if (!format.ValidateTable(stageData, 0, 128, 14).IsValid || !format.ValidateTable(stageData, 1, 16, 16).IsValid)
            throw new InvalidDataException("The stage terrain movement tables have an unsupported format.");

        var terrain = format.ReadTable(stageData, 0);
        var costs = format.ReadTable(stageData, 1);
        var masks = new ushort[terrain.EntryCount];
        // Tile zero is the grid's unused area.
        for (var tile = 1; tile < masks.Length; tile++)
        {
            var category = stageData[(int)terrain.EntriesOffset + tile * (int)terrain.EntryLength + MovementCostCategoryOffset];
            if (category >= costs.EntryLength) continue;
            for (var movement = 0; movement < costs.EntryCount; movement++)
            {
                var cost = stageData[(int)costs.EntriesOffset + movement * (int)costs.EntryLength + category];
                if (cost is > 0 and < byte.MaxValue) masks[tile] |= (ushort)(1 << movement);
            }
        }
        return masks;
    }

    public static ushort[] ReadGrid(byte[] bytes, ushort[] terrainMasks)
    {
        if (bytes.Length != GridHeaderLength + GridSize * GridSize * TileLength)
            throw new InvalidDataException("The battle terrain grid has an unsupported length.");

        var grid = new ushort[GridSize * GridSize];
        for (var tile = 0; tile < grid.Length; tile++)
        {
            var offset = GridHeaderLength + tile * TileLength;
            var first = bytes[offset];
            var second = bytes[offset + 1];
            // Both terrain values must be safe when the map has alternate terrain.
            if (first < terrainMasks.Length && second < terrainMasks.Length)
                grid[tile] = (ushort)(terrainMasks[first] & terrainMasks[second]);
        }
        return grid;
    }
}
