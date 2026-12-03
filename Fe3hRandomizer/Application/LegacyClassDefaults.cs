using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Fixed class-randomization defaults from the legacy settings.</summary>
internal static class LegacyClassDefaults
{
    // The legacy class loop used starter rules for records outside its selection pools.
    // Roll those rows last to preserve the seeded sequence for rows already randomized.
    internal static IEnumerable<ClassRecord> RecordsForEdits(IEnumerable<ClassRecord> records) =>
        records.OrderByDescending(record => record.IsSupportedForRandomization)
            .Select(record => record.IsSupportedForRandomization ? record : record with { TierCode = 0, IsMonster = false });

    public static int Group(ClassRecord record) =>
        record.IsMonster ? 0 : record.TierCode switch { 0 => 1, 1 => 2, 2 => 3, 3 or 5 => 4, 4 => 5, 6 => 6, _ => -1 };

    internal static bool IncludesTier(ClassTiers tiers, int group) =>
        group >= 0 && (tiers & (ClassTiers)(1 << group)) != 0;

    internal static bool RollSecondaryWeaponSlot(ClassRecord record, Random random) =>
        random.Next(100) < (Group(record) switch { 4 => 20, 5 => 50, _ => 0 });

    internal static Random CreateRewardWeaponSlotRandom(int seed) => RandomStreams.Create(seed, "class.reward-weapon-slots");

    // A generated pair encodes the slot count. With original types, the legacy
    // reward roller can select slot two even when its original value is zero (sword).
    internal static bool UseSecondaryWeaponSlot(ClassRecord record, RandomizerSettings settings, Random random) =>
        ClassWeaponTypeRandomizer.IsEnabled(settings) && Group(record) >= 0
            ? record.SecondaryWeaponType != 0
            : RollSecondaryWeaponSlot(record, random);

    // Monster, starter, beginner, intermediate, advanced, master, unique.
    // Unique Luck was specified with reversed bounds (19, 12) in the legacy settings.
    public static readonly (int Min, int Max)[][] Bases =
    [
        [(0, 0), (0, 0), (0, 0), (0, 0), (0, 0), (0, 0), (0, 0), (0, 0), (0, 0)],
        [(0, 0), (0, 0), (0, 0), (0, 0), (0, 0), (0, 0), (0, 0), (0, 0), (0, 0)],
        [(20, 20), (4, 8), (3, 8), (6, 6), (6, 6), (4, 4), (3, 5), (2, 4), (4, 5)],
        [(25, 30), (4, 10), (6, 10), (7, 11), (4, 11), (8, 8), (3, 12), (1, 5), (5, 9)],
        [(20, 35), (5, 20), (6, 17), (7, 12), (8, 14), (8, 12), (5, 17), (4, 15), (6, 14)],
        [(32, 34), (8, 20), (10, 17), (14, 14), (10, 20), (12, 12), (13, 17), (10, 16), (12, 16)],
        [(28, 38), (8, 18), (8, 17), (11, 14), (6, 20), (12, 19), (13, 17), (8, 16), (9, 16)]
    ];

    public static readonly ((int Min, int Max) PositiveCount, (int Min, int Max) NegativeCount, (int Min, int Max) Positive, (int Min, int Max) Negative)[] EnemyGrowths =
    [
        ((0, 0), (0, 0), (0, 0), (0, 0)),
        ((0, 1), (0, 0), (5, 5), (0, 0)),
        ((3, 3), (0, 1), (5, 20), (-10, -5)),
        ((3, 6), (0, 2), (5, 40), (-30, -5)),
        ((3, 7), (0, 2), (5, 60), (-30, -5)),
        ((4, 7), (0, 2), (5, 60), (-20, -5)),
        ((2, 7), (0, 3), (5, 60), (-5, -5))
    ];

    public static readonly ((int Min, int Max) MainWeapon, (int Min, int Max) Movement, (int Min, int Max) Secondary)[] Certification =
    [
        ((0, 0), (0, 0), (0, 0)),
        ((0, 0), (0, 0), (0, 0)),
        ((2, 2), (0, 0), (2, 2)),
        ((4, 4), (2, 2), (0, 0)),
        ((6, 8), (4, 6), (4, 4)),
        ((7, 8), (7, 8), (4, 4)),
        ((0, 0), (0, 0), (0, 0))
    ];

    public static readonly (int Min, int Max)[] OrdinaryAbilityCounts =
        [(3, 3), (0, 0), (0, 0), (0, 2), (2, 3), (3, 3), (2, 3)];

    public static readonly (int Min, int Max)[] EquippedAbilityCounts =
        [(0, 0), (0, 0), (0, 2), (1, 3), (2, 4), (3, 5), (5, 5)];

    public static int Roll(Random random, (int Min, int Max) range) => random.Next(range.Min, range.Max + 1);

    internal sealed record ModifierRules((int Min, int Max) PositiveCount, (int Min, int Max) NegativeCount,
        (int Min, int Max) Positive, (int Min, int Max) Negative, (int Min, int Max) Movement);

    public static readonly ModifierRules[] PlayerGrowths =
    [
        new((0, 0), (0, 0), (0, 0), (0, 0), (0, 0)),
        new((0, 1), (0, 0), (5, 5), (0, 0), (1, 5)),
        new((3, 3), (0, 1), (5, 10), (-5, -5), (1, 5)),
        new((3, 5), (0, 2), (5, 30), (-10, -5), (1, 5)),
        new((3, 7), (0, 2), (5, 40), (-10, -5), (1, 5)),
        new((2, 6), (0, 2), (5, 40), (-5, -5), (1, 5)),
        new((2, 6), (0, 3), (5, 40), (-5, -5), (1, 5))
    ];

    public static readonly ModifierRules[] StatBoosts =
    [
        new((0, 0), (0, 0), (0, 0), (0, 0), (0, 2)),
        new((0, 0), (0, 0), (0, 0), (0, 0), (0, 0)),
        new((1, 1), (0, 0), (1, 1), (0, 0), (0, 0)),
        new((2, 4), (0, 2), (1, 4), (-2, -1), (0, 1)),
        new((2, 5), (0, 1), (1, 10), (-6, -1), (0, 2)),
        new((3, 7), (0, 1), (1, 6), (-2, -1), (1, 2)),
        new((3, 9), (0, 1), (1, 8), (-4, -1), (1, 2))
    ];

    public static readonly ModifierRules[] MountBoosts =
    [
        new((0, 0), (0, 0), (0, 0), (0, 0), (0, 0)),
        new((0, 0), (0, 0), (0, 0), (0, 0), (0, 0)),
        new((0, 0), (0, 0), (0, 0), (0, 0), (0, 0)),
        new((0, 1), (0, 1), (2, 3), (-2, -2), (2, 3)),
        new((0, 2), (0, 1), (1, 2), (-2, -2), (2, 2)),
        new((0, 2), (0, 1), (1, 3), (-2, -2), (1, 3)),
        new((1, 2), (0, 1), (1, 3), (-2, -2), (2, 3))
    ];

    public static readonly (int Min, int Max)[] MasteryCosts =
        [(0, 0), (10, 30), (30, 90), (50, 150), (100, 200), (150, 250), (100, 200)];

    // The legacy EXP-yield roll treats its upper bound as exclusive.
    public static readonly (int Min, int Max)[] ExperienceYields =
        [(25, 75), (15, 45), (15, 45), (18, 54), (20, 60), (20, 60), (25, 75)];
}
