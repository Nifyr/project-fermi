using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

internal sealed class MapBattlePlacementRules(ushort[] grid, ClassDataDocument classes, bool runtimeClasses)
{
    public bool CanRelocate(byte[] bytes, MapBattleUnit unit)
    {
        var classIndex = bytes[unit.Offset + 4] - 1;
        return BattleTerrainFormat.IsInBounds(unit.PositionX, unit.PositionY) &&
            !LegacyUnitClassification.IsMonster(unit.CharacterId - 1) &&
            (classIndex < 0 || classIndex >= ClassDataLayout.ClassRecordCount ||
             ReadClassField(classIndex, ClassDataLayout.MonsterDataIndexOffset) == ClassDataLayout.NoMonsterData);
    }

    public ushort GetMovementMask(byte[] bytes, MapBattleUnit unit)
    {
        var classIndex = bytes[unit.Offset + 4] - 1;
        // Allies can deploy in a class selected in-game. Auxiliary setups can also override map classes.
        if (unit.Allegiance == 0 || runtimeClasses || classIndex < 0 || classIndex >= ClassDataLayout.ClassRecordCount)
            return ushort.MaxValue;
        var movement = ReadClassField(classIndex, ClassDataLayout.MovementTypeOffset);
        return movement < 16 ? (ushort)(1 << movement) : ushort.MaxValue;
    }

    public bool CanStand(byte x, byte y, ushort movementMask) =>
        BattleTerrainFormat.IsInBounds(x, y) && (grid[y * BattleTerrainFormat.GridSize + x] & movementMask) == movementMask;

    private byte ReadClassField(int index, int offset) => classes.Bytes[ClassDataLayout.RecordPosition(index, offset)];
}
