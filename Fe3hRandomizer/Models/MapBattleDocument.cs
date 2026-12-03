namespace Fe3hRandomizer.Models;

/// <summary>Opaque bytes for one battle-map AI (BAI) file.</summary>
public sealed record MapBattleDocument(string SourcePath, byte[] Bytes)
{
    public ulong? Data0Index { get; init; }
}

/// <summary>A validated unit slot in a BAI route. Allegiance is the byte stored by the game.</summary>
public readonly record struct MapBattleUnit(int Route, int Offset, byte Allegiance, ushort CharacterId, byte Level, byte PositionX, byte PositionY, bool IsEnemyCommander);

/// <summary>A chest or other map-item record. Item IDs are one-based in BAI payloads.</summary>
public readonly record struct MapBattleItem(int Offset, ushort ItemId);

public readonly record struct MapBattleRoute(int Index, int UnitTableOffset, int SpecialTableOffset, int ItemTableOffset, int SpecialCount, int ItemCount);
