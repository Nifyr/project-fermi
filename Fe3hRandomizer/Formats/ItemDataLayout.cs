namespace Fe3hRandomizer.Formats;
public static class ItemDataLayout
{
    public const int WeaponTableIndex = 0, WeaponTableOffset = 196, WeaponRecordLength = 24, WeaponRecordCount = 500;
    public const int SpellTableIndex = 1, SpellTableOffset = 12260, SpellRecordLength = 24, SpellRecordCount = 38;
    public const int TurretTableIndex = 2, TurretTableOffset = 13236, TurretRecordLength = 24, TurretRecordCount = 3;
    public const int GambitTableIndex = 3, GambitTableOffset = 13372, GambitRecordLength = 24, GambitRecordCount = 80;
    public const int GambitExtraTableIndex = 8, GambitExtraTableOffset = 24492, GambitExtraRecordLength = 13, GambitExtraRecordCount = 80;
    public const int CombatArtTableIndex = 7, CombatArtTableOffset = 22988, CombatArtRecordLength = 18, CombatArtRecordCount = 80;
    public const int BattalionTableIndex = 11, BattalionTableOffset = 26288, BattalionRecordLength = 44, BattalionRecordCount = 200;
    public const int BattalionRankOffset = 38;
    public const int BlowTableIndex = 4, BlowTableOffset = 15356, BlowRecordLength = 24, BlowRecordCount = 60;
    public const int WeaponTypeOffset = 5, MaximumRangeOffset = 7, MinimumRangeOffset = 10, UsesOffset = 11, StatusEffectOffset = 12, EffectivenessOffset = 14, MightOffset = 16, HitOffset = 17, CritOffset = 18, WeightOffset = 19, PropertiesOffset = 22;
    public static int WeaponPosition(int index, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= WeaponRecordCount || fieldOffset < 0 || fieldOffset >= WeaponRecordLength) throw new ArgumentOutOfRangeException();
        return WeaponTableOffset + (index * WeaponRecordLength) + fieldOffset;
    }
    public static int SpellPosition(int index, int fieldOffset) => Position(SpellTableOffset, SpellRecordCount, SpellRecordLength, index, fieldOffset);
    public static int TurretPosition(int index, int fieldOffset) => Position(TurretTableOffset, TurretRecordCount, TurretRecordLength, index, fieldOffset);
    public static int GambitPosition(int index, int fieldOffset) => Position(GambitTableOffset, GambitRecordCount, GambitRecordLength, index, fieldOffset);
    public static int GambitExtraPosition(int index, int fieldOffset) => Position(GambitExtraTableOffset, GambitExtraRecordCount, GambitExtraRecordLength, index, fieldOffset);
    public static int CombatArtPosition(int index, int fieldOffset) => Position(CombatArtTableOffset, CombatArtRecordCount, CombatArtRecordLength, index, fieldOffset);
    internal static bool IsRandomizableCombatArt(ReadOnlySpan<byte> bytes, int index) => bytes[CombatArtPosition(index, 13)] != 63;
    public static int BattalionPosition(int index, int fieldOffset) => Position(BattalionTableOffset, BattalionRecordCount, BattalionRecordLength, index, fieldOffset);
    public static int BlowPosition(int index, int fieldOffset) => Position(BlowTableOffset, BlowRecordCount, BlowRecordLength, index, fieldOffset);
    private static int Position(int tableOffset, int recordCount, int recordLength, int index, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= recordCount || fieldOffset < 0 || fieldOffset >= recordLength) throw new ArgumentOutOfRangeException();
        return tableOffset + (index * recordLength) + fieldOffset;
    }
}
