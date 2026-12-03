namespace Fe3hRandomizer.Formats;

/// <summary>
/// Character-table facts observed in the legacy implementation. These are kept
/// together and guarded by tests rather than distributed as anonymous offsets.
/// </summary>
public static class PersonDataLayout
{
    public const int CharacterTableOffset = 212;
    public const int CharacterRecordLength = 80;
    public const int CharacterCount = 1201;
    public const int CharacterTableLength = CharacterRecordLength * CharacterCount;
    public const int WeaponRankTableOffset = 108_212;
    public const int WeaponRankRecordLength = 34;
    public const int WeaponRankRecordCount = 919;
    /// <summary>The legacy randomizer maps the first 45 rank records to playable/story character entries.</summary>
    public const int CharacterWeaponRankRecordCount = 45;
    public const int CharacterLearnedDataRecordCount = 45;
    public const int SpellTableOffset = 109_808;
    public const int SpellRecordLength = 20;
    public const int SkillTableOffset = 110_772;
    public const int SkillRecordLength = 62;
    public const int CombatArtTableOffset = 114_324;
    public const int CombatArtRecordLength = 30;
    public const int WeaponLoadoutTableOffset = 113_628;
    public const int WeaponLoadoutRecordLength = 14;
    // Two little-endian item IDs at offsets 2 and 4 are the initial weapon and non-weapon item.
    public const int StartingWeaponOffset = 2;
    public const int StartingInventoryItemOffset = 4;
    public const int GenericLearnsetTableOffset = 122_496;
    public const int GenericLearnsetRecordLength = 22;
    public const int GenericLearnsetRecordCount = 12;
    public const int BuddingTalentTableOffset = 120_992;
    public const int BuddingTalentRecordLength = 6;
    public const int BuddingTalentRecordCount = 225;
    public const int BuddingTalentSlotsPerCharacter = 5;
    public const int FacultyTrainingTableOffset = 122_824;
    public const int FacultyTrainingRecordLength = 6;
    public const int SeminarTableOffset = 123_196;
    public const int SeminarRecordLength = 6;
    public const int GoalTableOffset = 123_568;
    public const int GoalRecordLength = 24;
    public const int CharacterActivityRecordCount = 45;
    public const int SupportBonusTableOffset = 115_740;
    public const int SupportBonusRecordLength = 25;
    public const int SpecialSupportBonusTableOffset = 116_932;
    public const int SpecialSupportBonusRecordLength = 30;
    public const int SpecialSupportBonusRecordCount = 24;
    public const int EnemySkillTableOffset = 139_056;
    public const int EnemySkillRecordLength = 4;
    public const int EnemySkillRecordCount = 100;
    public const int EnemyPersonalAbilityOffset = 2;
    public static readonly IReadOnlyList<int> GenericLearnsetCombatArtOffsets = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9];
    public static readonly IReadOnlyList<int> GenericLearnsetAbilityOffsets = [11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21];

    public static readonly IReadOnlyList<int> CharacterGrowthOffsets = [41, 60, 61, 62, 63, 64, 65, 66, 68, 67];
    public static readonly IReadOnlyList<int> CharacterBaseOffsets = [43, 51, 52, 53, 54, 55, 56, 57, 59];
    public static readonly IReadOnlyList<int> CharacterCapOffsets = [34, 69, 70, 71, 72, 73, 74, 75, 77];
    public static readonly IReadOnlyList<int> StartingRankOffsets = [9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19];
    // Sword, Lance, Axe, Bow, Brawl, Reason, Faith, Authority, Heavy Armor, Riding, Flying.
    public static readonly IReadOnlyList<int> ProficiencyOffsets = [20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30];
    public const int MovementBaseOffset = 58;
    public const int MovementCapOffset = 76;
    /// <summary>Starting class ID in the character table; it is mirrored by <see cref="PreTimeSkipClassOffset"/> in the rank table.</summary>
    public const int StartingClassOffset = 26;
    public const int OutfitPaletteOffset = 2;
    public const int PreTimeSkipClassOffset = 3;
    public static readonly IReadOnlyList<int> PreCertifiedClassOffsets = [4, 5, 6, 7];
    public static readonly IReadOnlyList<int> PostTimeSkipClassOffsets = [31, 32, 33];
    public const int MovementGrowthOffset = 67;
    public const int PrimaryCrestOffset = 44;
    public const int SecondaryCrestOffset = 45;
    public const byte NoCrest = 86;
    public const int AgeOffset = 27;
    public const int BirthdayMonthOffset = 28;
    public const int BirthdayDayOffset = 30;
    public const int PreTimeSkipHeightOffset = 47;
    public const int PostTimeSkipHeightOffset = 48;
    public const int StartingBattalionOffset = 40;
    public const int NonCombatAnimationSetOffset = 42;
    public const int ModelScalePreTimeSkipOffset = 0;
    public const int ModelChestPreTimeSkipOffset = 4;
    public const int ModelScalePostTimeSkipOffset = 8;
    public const int ModelChestPostTimeSkipOffset = 12;
    public const int RandomizableCrestCount = 44;

    public static int CharacterGrowthPosition(int characterIndex, int growthOffset)
        => CharacterPosition(characterIndex, growthOffset, CharacterGrowthOffsets);

    public static int CharacterBasePosition(int characterIndex, int baseOffset)
        => CharacterPosition(characterIndex, baseOffset, CharacterBaseOffsets);

    public static int CharacterCapPosition(int characterIndex, int capOffset)
        => CharacterPosition(characterIndex, capOffset, CharacterCapOffsets);

    public static int CharacterMovementBasePosition(int characterIndex) => CharacterTableOffset + (characterIndex * CharacterRecordLength) + MovementBaseOffset;
    public static int StartingClassPosition(int characterIndex) => CharacterRecordPosition(characterIndex, StartingClassOffset);
    public static int OutfitPalettePosition(int learnedRow)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(learnedRow);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(learnedRow, CharacterWeaponRankRecordCount);
        return WeaponRankTableOffset + (learnedRow * WeaponRankRecordLength) + OutfitPaletteOffset;
    }
    public static int PreTimeSkipClassPosition(int entryIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entryIndex);
        if (entryIndex >= CharacterWeaponRankRecordCount) throw new ArgumentOutOfRangeException(nameof(entryIndex));
        return WeaponRankTableOffset + (entryIndex * WeaponRankRecordLength) + PreTimeSkipClassOffset;
    }
    public static int CertifiedClassPosition(int entryIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entryIndex);
        if (entryIndex >= CharacterWeaponRankRecordCount || (!PreCertifiedClassOffsets.Contains(fieldOffset) && !PostTimeSkipClassOffsets.Contains(fieldOffset))) throw new ArgumentOutOfRangeException();
        return WeaponRankTableOffset + (entryIndex * WeaponRankRecordLength) + fieldOffset;
    }
    public static int CharacterMovementGrowthPosition(int characterIndex) => CharacterTableOffset + (characterIndex * CharacterRecordLength) + MovementGrowthOffset;
    public static int CharacterPrimaryCrestPosition(int characterIndex) => CharacterTableOffset + (characterIndex * CharacterRecordLength) + PrimaryCrestOffset;
    public static int CharacterSecondaryCrestPosition(int characterIndex) => CharacterTableOffset + (characterIndex * CharacterRecordLength) + SecondaryCrestOffset;
    public static int CharacterRecordPosition(int characterIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(characterIndex);
        if (characterIndex >= CharacterCount || fieldOffset < 0 || fieldOffset >= CharacterRecordLength) throw new ArgumentOutOfRangeException();
        return CharacterTableOffset + (characterIndex * CharacterRecordLength) + fieldOffset;
    }
    public static int StartingRankPosition(int entryIndex, int rankOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entryIndex);
        if (entryIndex >= WeaponRankRecordCount || !StartingRankOffsets.Contains(rankOffset)) throw new ArgumentOutOfRangeException();
        return WeaponRankTableOffset + (entryIndex * WeaponRankRecordLength) + rankOffset;
    }
    public static int ProficiencyPosition(int entryIndex, int proficiencyOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entryIndex);
        if (entryIndex >= CharacterWeaponRankRecordCount || !ProficiencyOffsets.Contains(proficiencyOffset)) throw new ArgumentOutOfRangeException();
        return WeaponRankTableOffset + (entryIndex * WeaponRankRecordLength) + proficiencyOffset;
    }
    public static int SpellPosition(int entryIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entryIndex);
        if (entryIndex >= CharacterLearnedDataRecordCount || fieldOffset < 0 || fieldOffset >= SpellRecordLength) throw new ArgumentOutOfRangeException();
        return SpellTableOffset + (entryIndex * SpellRecordLength) + fieldOffset;
    }
    public static int SkillPosition(int entryIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entryIndex);
        if (entryIndex >= CharacterLearnedDataRecordCount || fieldOffset < 0 || fieldOffset >= SkillRecordLength) throw new ArgumentOutOfRangeException();
        return SkillTableOffset + (entryIndex * SkillRecordLength) + fieldOffset;
    }
    public static int CombatArtPosition(int entryIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entryIndex);
        if (entryIndex >= CharacterLearnedDataRecordCount || fieldOffset < 0 || fieldOffset >= CombatArtRecordLength) throw new ArgumentOutOfRangeException();
        return CombatArtTableOffset + (entryIndex * CombatArtRecordLength) + fieldOffset;
    }
    public static int WeaponLoadoutPosition(int entryIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entryIndex);
        if (entryIndex >= CharacterLearnedDataRecordCount || fieldOffset < 0 || fieldOffset >= WeaponLoadoutRecordLength) throw new ArgumentOutOfRangeException();
        return WeaponLoadoutTableOffset + (entryIndex * WeaponLoadoutRecordLength) + fieldOffset;
    }
    public static int GenericLearnsetPosition(int rankIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rankIndex);
        if (rankIndex >= GenericLearnsetRecordCount || fieldOffset < 0 || fieldOffset >= GenericLearnsetRecordLength) throw new ArgumentOutOfRangeException();
        return GenericLearnsetTableOffset + (rankIndex * GenericLearnsetRecordLength) + fieldOffset;
    }
    public static int BuddingTalentPosition(int characterIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(characterIndex);
        if (characterIndex >= BuddingTalentRecordCount || fieldOffset < 0 || fieldOffset >= BuddingTalentRecordLength) throw new ArgumentOutOfRangeException();
        return BuddingTalentTableOffset + (characterIndex * BuddingTalentRecordLength) + fieldOffset;
    }
    /// <summary>Returns the row for a budding-talent slot and its corresponding learned-data character record.</summary>
    public static int BuddingTalentPositionForCharacterSlot(int characterIndex, int slotIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slotIndex);
        if (slotIndex >= BuddingTalentSlotsPerCharacter) throw new ArgumentOutOfRangeException(nameof(slotIndex));
        return BuddingTalentPosition((slotIndex * CharacterLearnedDataRecordCount) + characterIndex, fieldOffset);
    }
    public static int FacultyTrainingPosition(int characterIndex, int fieldOffset) => ActivityPosition(FacultyTrainingTableOffset, FacultyTrainingRecordLength, characterIndex, fieldOffset);
    public static int SeminarPosition(int characterIndex, int fieldOffset) => ActivityPosition(SeminarTableOffset, SeminarRecordLength, characterIndex, fieldOffset);
    public static int GoalPosition(int characterIndex, int fieldOffset) => ActivityPosition(GoalTableOffset, GoalRecordLength, characterIndex, fieldOffset);

    // The goal IDs enumerate distinct skill pairs in ascending skill order.
    internal static byte EncodeStudyGoal(int firstSkill, int secondSkill)
    {
        var low = Math.Min(firstSkill, secondSkill);
        var high = Math.Max(firstSkill, secondSkill);
        return (byte)(low * (2 * ProficiencyOffsets.Count - 1 - low) / 2 + high - low - 1);
    }

    internal static (int FirstSkill, int SecondSkill)? DecodeStudyGoal(byte id)
    {
        var index = (int)id;
        for (var skill = 0; skill < ProficiencyOffsets.Count - 1; skill++)
        {
            var pairCount = ProficiencyOffsets.Count - skill - 1;
            if (index < pairCount) return (skill, skill + index + 1);
            index -= pairCount;
        }
        return null;
    }
    public static int SupportBonusPosition(int characterIndex, int fieldOffset) => ActivityPosition(SupportBonusTableOffset, SupportBonusRecordLength, characterIndex, fieldOffset);
    public static int SpecialSupportBonusPosition(int characterIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(characterIndex);
        if (characterIndex >= SpecialSupportBonusRecordCount || fieldOffset < 0 || fieldOffset >= SpecialSupportBonusRecordLength) throw new ArgumentOutOfRangeException();
        return SpecialSupportBonusTableOffset + (characterIndex * SpecialSupportBonusRecordLength) + fieldOffset;
    }
    public static int EnemySkillPosition(int index, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= EnemySkillRecordCount || fieldOffset < 0 || fieldOffset >= EnemySkillRecordLength) throw new ArgumentOutOfRangeException();
        return EnemySkillTableOffset + (index * EnemySkillRecordLength) + fieldOffset;
    }

    private static int ActivityPosition(int tableOffset, int recordLength, int characterIndex, int fieldOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(characterIndex);
        if (characterIndex >= CharacterActivityRecordCount || fieldOffset < 0 || fieldOffset >= recordLength) throw new ArgumentOutOfRangeException();
        return tableOffset + (characterIndex * recordLength) + fieldOffset;
    }

    private static int CharacterPosition(int characterIndex, int fieldOffset, IReadOnlyList<int> validOffsets)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(characterIndex);
        if (characterIndex >= CharacterCount) throw new ArgumentOutOfRangeException(nameof(characterIndex));
        if (!validOffsets.Contains(fieldOffset)) throw new ArgumentOutOfRangeException(nameof(fieldOffset));
        return CharacterTableOffset + (characterIndex * CharacterRecordLength) + fieldOffset;
    }
}
