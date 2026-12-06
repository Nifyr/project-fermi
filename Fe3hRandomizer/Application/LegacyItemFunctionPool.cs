namespace Fe3hRandomizer.Application;

/// <summary>The legacy default item picker, using zero-based general item IDs.</summary>
internal static class LegacyItemFunctionPool
{
    private static readonly int[][][] Groups =
    [
        ForgeRecipeRandomizer.WeaponGroups,
        [
            [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 32],
            [12, 13, 14, 15, 16, 17, 18, 37, 38, 39, 40, 42],
            [19, 20, 21, 22, 26, 27, 31, 33],
            [23, 24, 25, 34, 41]
        ],
        [
            [0, 1, 2, 7, 11, 12],
            [3, 4, 6, 157, 158, 159],
            [8, 9, 10, 161],
            [13, 14, 15],
            [16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 51, 52, 53, 54, 148, 149, 150, 151, 152, 153, 154, 155, 156],
            [126, 127, 128, 129, 130, 131, 132, 133, 134, 135, 136, 137, 138, 139, 140, 141, 142, 143, 144, 145, 145, 146]
        ],
        ForgeRecipeRandomizer.MaterialGroups,
        [MapChestRewardRandomizer.Pools[4]]
    ];

    public static ushort Pick(ushort original, Random random, bool fishing = false)
    {
        var category = MapChestRewardRandomizer.FindItemType(original);
        var offset = MapChestRewardRandomizer.Offsets[category];
        var group = Groups[category].FirstOrDefault(group => group.Contains(original - offset));
        if (fishing && (category < 2 || (category == 2 && group == Groups[2][0])))
        {
            // The original battle-only group cannot supply a fishing reward.
            var consumables = Groups[2].Skip(1).SelectMany(pool => pool).ToArray();
            return (ushort)(MapChestRewardRandomizer.Offsets[2] + consumables[random.Next(consumables.Length)]);
        }

        return (ushort)(offset + PickFromGroup(original - offset, group, random));
    }

    public static ushort PickLocal(ushort original, int category, Random random, Func<int, bool>? exclude = null)
    {
        var group = Groups[category].FirstOrDefault(group => group.Contains(original));
        if (group is not null && exclude is not null)
            group = group.Where(item => !exclude(item)).ToArray();
        return (ushort)PickFromGroup(original, group, random);
    }

    // Unclassified IDs have no verified same-function replacement.
    private static int PickFromGroup(int original, int[]? group, Random random) =>
        group is null or { Length: 0 } ? original : group[random.Next(group.Length)];
}
