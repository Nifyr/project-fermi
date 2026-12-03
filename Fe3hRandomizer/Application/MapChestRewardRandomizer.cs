using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Generates chest rewards from the legacy obtainable-item pool, preserving each reward's item category.</summary>
public sealed class MapChestRewardRandomizer(MapBattleFormat format)
{
    // The verified legacy obtainable-item pools. General-item IDs are zero-based here;
    // BAI chest records are the one-based form used by the game.
    internal static readonly int[] Offsets = [10, 600, 1000, 1400, 2000];
    internal static readonly int[][] Pools =
    [
        Enumerable.Range(1, 190).ToArray(),
        [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 31, 32, 33, 34, 37, 38, 39, 40, 41, 42],
        [0, 1, 2, 3, 4, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 51, 52, 53, 54, 126, 127, 128, 129, 130, 131, 132, 133, 134, 135, 136, 137, 138, 139, 140, 141, 142, 143, 144, 145, 146, 148, 149, 150, 151, 152, 153, 154, 155, 156, 157, 158, 159, 161],
        [0, 5, 10, 17, 23, 32, 33, 34, 38, 39, 41, 42, 43, 44, 45, 46, 47, 49, 50, 52, 53, 54, 55, 56, 57, 58, 64, 65, 66, 67, 68, 69, 70, 71, 96, 97, 98, 99, 100, 101, 102, 104, 106, 107, 108, 109, 110, 111, 112, 132, 133, 134, 135, 136, 137, 138, 139, 140, 141, 142, 143, 144, 145, 146, 147, 148, 149, 150, 151, 160, 164, 167, 168, 169, 193, 194, 195, 196, 197, 198, 199, 200, 201, 202, 203, 204, 205, 206, 207, 208, 209, 210, 211, 212],
        [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 197, 198, 199, 200, 201, 202, 203, 204, 205, 206, 207, 208]
    ];

    public MapBattleDocument Transform(MapBattleDocument source, int seed, bool randomizeItemTypes = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid BAI document is required.");
        var items = format.ReadItems(source);
        var random = RandomStreams.ForMap(seed, "map.chest-rewards", source);
        var bytes = (byte[])source.Bytes.Clone();
        foreach (var item in items)
        {
            var generalItemId = item.ItemId - 1;
            var type = FindItemType(generalItemId);
            // Legacy randChestItemType used a fixed 10% chance; no probability control is exposed.
            if (randomizeItemTypes && random.Next(100) < 10) type = random.Next(Pools.Length);
            var reward = RandomGeneralItem(type, random) + 1;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(item.Offset), checked((ushort)reward));
        }
        return source with { Bytes = bytes };
    }

    internal static int RandomGeneralItem(int category, Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        if (category < 0 || category >= Pools.Length) throw new ArgumentOutOfRangeException(nameof(category));
        return Pools[category][random.Next(Pools[category].Length)] + Offsets[category];
    }

    internal static int FindItemType(int generalItemId)
    {
        var type = 0;
        while (type + 1 < Offsets.Length && generalItemId >= Offsets[type + 1]) type++;
        return type;
    }

}
