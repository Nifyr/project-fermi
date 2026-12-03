namespace Fe3hRandomizer.Formats;

/// <summary>Verified fixed_classdata.bin table boundaries from the patch4 romfs layout.</summary>
public static class ClassDataLayout
{
    public const int ClassBlockOffset = 148;
    public const int ClassRecordLength = 118;
    public const int ClassRecordCount = 100;
    public const int TierOffset = 69;
    public const int AdjutantTypeOffset = 18;
    public const int MovementBoostOffset = 46;
    public const int MonsterDataIndexOffset = 73;
    public const int PrimaryWeaponTypeOffset = 79;
    public const int SecondaryWeaponTypeOffset = 80;
    public const int TypingOffset = 81;
    public const int ProficiencyOffset = 57;
    public const int ProficiencyCount = 11;
    public const int MovementTypeOffset = 77;
    public const int DismountedMovementTypeOffset = 78;
    public const byte ArmoredTypingFlag = 1 << 1;
    public const byte CavalryTypingFlag = 1 << 2;
    public const byte FlyingTypingFlag = 1 << 3;
    // Bit flags: mounted (0), brawling (1), flying (2), magic (3), and related capabilities.
    public const int ClassPropertiesOffset = 82;
    public const byte BrawlingClassPropertyFlag = 1 << 1;
    public const byte MagicClassPropertyFlag = 1 << 3;
    public const byte NoMonsterData = byte.MaxValue;
    public const int CertificationTableOffset = 12_012;
    public const int CertificationRecordLength = 15;
    public const int CertificationItemOffset = 1;
    public const int CertificationSkillRankOffset = 4;
    public const int CertificationSkillCount = 11;
    public const int TierRequirementTableIndex = 2, TierRequirementTableOffset = 13_576, TierRequirementRecordLength = 1, TierRequirementRecordCount = 7;
    public const int ClassAbilityTableOffset = 13_648;
    public const int ClassAbilityRecordLength = 5;
    // Offset points at the first record, following the expandable table's 64-byte header.
    public const int MonsterTableIndex = 4, MonsterTableOffset = 14_212, MonsterRecordLength = 80, MonsterRecordCount = 30;
    public const int MonsterBarrierBreakItemFirstOffset = 6, MonsterBarrierBreakItemSecondOffset = 8;
    public const int MonsterLatentAbilityCountOffset = 52, MonsterLatentAbilityOffset = 64, MonsterBarrierAbilityOffset = 68;

    // Player class-growth modifiers: HP, Str, Mag, Dex, Spd, Lck, Def, Res, Cha, then Movement.
    public static readonly IReadOnlyList<int> PlayerGrowthOffsets = [20, 21, 22, 23, 24, 25, 26, 27, 29, 28];
    // HP, Str, Mag, Dex, Spd, Lck, Def, Res, Cha. Movement boost (46) is intentionally separate.
    public static readonly IReadOnlyList<int> StatBoostOffsets = [16, 39, 40, 41, 42, 43, 44, 45, 47];
    public static readonly IReadOnlyList<int> BaseStatOffsets = [75, 85, 86, 87, 88, 89, 90, 91, 93];
    // Mastery requirement, EXP yield, and the paired primary/secondary weapon types.
    public static readonly IReadOnlyList<int> UtilityOffsets = [74, 76, PrimaryWeaponTypeOffset, SecondaryWeaponTypeOffset];
    // A coherent class identity: proficiencies, weapon types, typing, and class properties.
    // These fields are moved together so weapon, movement, and proficiency compatibility remains intact.
    public static readonly IReadOnlyList<int> IdentityOffsets = [57, 58, 59, 60, 61, 62, 63, 64, 65, 66, 67, PrimaryWeaponTypeOffset, SecondaryWeaponTypeOffset, 81, 82];
    // Same stat order as the player growth modifiers.
    public static readonly IReadOnlyList<int> EnemyGrowthOffsets = [19, 30, 31, 32, 33, 34, 35, 36, 38, 37];
    // Str, Mag, Dex, Spd, Lck, Def, Res, Cha, Movement for mounted classes.
    public static readonly IReadOnlyList<int> MountBoostOffsets = [48, 49, 50, 51, 52, 53, 54, 56, 55];
    public static readonly IReadOnlyList<int> DefaultSpellOffsets = [83, 84];
    public const int DefaultEquippedAbilityCount = 5;
    public static readonly IReadOnlyList<int> DefaultEquippedAbilityOffsets = [98, 103, 108, 113];

    public static int PlayerGrowthPosition(int classIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(classIndex);
        if (classIndex >= ClassRecordCount || !PlayerGrowthOffsets.Contains(fieldOffset)) throw new ArgumentOutOfRangeException();
        return ClassBlockOffset + (classIndex * ClassRecordLength) + fieldOffset;
    }

    public static int RecordPosition(int classIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(classIndex);
        if (classIndex >= ClassRecordCount || fieldOffset < 0 || fieldOffset >= ClassRecordLength) throw new ArgumentOutOfRangeException();
        return ClassBlockOffset + (classIndex * ClassRecordLength) + fieldOffset;
    }

    public static int CertificationPosition(int classIndex, int fieldOffset) => CertificationTableOffset + (ValidateClassIndex(classIndex) * CertificationRecordLength) + ValidateField(fieldOffset, CertificationRecordLength);
    public static int TierRequirementPosition(int index) => Position(TierRequirementTableOffset, TierRequirementRecordCount, TierRequirementRecordLength, index, 0);
    public static int ClassAbilityPosition(int classIndex, int fieldOffset) => ClassAbilityTableOffset + (ValidateClassIndex(classIndex) * ClassAbilityRecordLength) + ValidateField(fieldOffset, ClassAbilityRecordLength);
    public static int MonsterPosition(int index, int fieldOffset) => Position(MonsterTableOffset, MonsterRecordCount, MonsterRecordLength, index, fieldOffset);
    private static int Position(int offset, int count, int length, int index, int fieldOffset) => offset + (ValidateIndex(index, count) * length) + ValidateField(fieldOffset, length);
    private static int ValidateIndex(int index, int count) { ArgumentOutOfRangeException.ThrowIfNegative(index); return index < count ? index : throw new ArgumentOutOfRangeException(nameof(index)); }
    private static int ValidateClassIndex(int index) { ArgumentOutOfRangeException.ThrowIfNegative(index); return index < ClassRecordCount ? index : throw new ArgumentOutOfRangeException(nameof(index)); }
    private static int ValidateField(int offset, int length) { ArgumentOutOfRangeException.ThrowIfNegative(offset); return offset < length ? offset : throw new ArgumentOutOfRangeException(nameof(offset)); }
}
