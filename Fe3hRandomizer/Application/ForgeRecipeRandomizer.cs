using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes forging recipes while always keeping forged results in the selected weapon's legacy function group.</summary>
public sealed class ForgeRecipeRandomizer(ShopDataFormat format)
{
    internal static readonly int[][] WeaponGroups =
    [
        [1, 6, 7, 8, 9, 10, 11, 34, 45, 46, 47, 51, 53, 55, 56, 57, 58, 59, 60, 61, 62, 80, 81, 83, 84, 88, 94, 95, 96, 97, 98, 118, 119, 120, 121, 122, 123, 146, 157, 158, 159, 163, 165, 167, 168, 175, 181, 182, 183],
        [2, 12, 13, 14, 15, 16, 17, 37, 38, 39, 49, 54, 63, 64, 65, 66, 67, 68, 69, 85, 89, 99, 100, 101, 102, 103, 124, 125, 126, 127, 129, 149, 150, 151, 161, 166, 169, 170, 176, 184, 185, 186],
        [3, 18, 19, 20, 21, 22, 23, 35, 40, 41, 42, 48, 52, 70, 71, 72, 73, 79, 82, 86, 90, 104, 105, 106, 107, 108, 130, 131, 132, 133, 134, 135, 147, 152, 153, 154, 160, 164, 171, 174, 177, 187, 188],
        [4, 24, 25, 26, 27, 28, 29, 36, 43, 44, 50, 74, 75, 76, 77, 87, 91, 109, 110, 111, 112, 113, 136, 137, 138, 139, 140, 141, 148, 155, 156, 162, 172, 178, 189],
        [5, 30, 31, 32, 33, 34, 35, 78, 92, 93, 114, 115, 116, 117, 142, 143, 144, 145, 173, 179, 180, 190]
    ];

    internal static readonly int[][] MaterialGroups =
    [
        [0, 5, 10, 17, 23], [32, 33, 34, 38, 39, 41, 42, 43, 44, 45, 46, 47, 49, 50, 52, 53, 54, 55, 56, 57, 58], [64, 65, 66, 67, 68, 69, 70, 71],
        [96, 97, 98, 99, 100, 101, 102, 104, 106, 107, 108, 109, 110, 111, 112], [132, 133, 134, 135, 136, 137, 138, 139, 140, 141, 142, 143, 144, 145, 146, 147, 148, 149, 150, 151], [160, 164, 167, 168, 169],
        [192, 193, 194, 195, 196, 197, 198, 199, 200, 201, 202, 203, 204, 205, 206, 207, 208, 209, 210, 211, 212]
    ];

    public ShopDataDocument Transform(ShopDataDocument source, int seed)
        => Transform(source, seed, new(false, true, true, true));

    public ShopDataDocument Transform(ShopDataDocument source, int seed, ForgeRandomization options)
    {
        if (!options.Enabled) return source;
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid shop-data document is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var costRandom = RandomStreams.Create(seed, "shop.forge-costs");
        var materialRandom = RandomStreams.Create(seed, "shop.forge-materials");
        var weaponRandom = RandomStreams.Create(seed, "shop.forge-weapons");
        var professorRandom = RandomStreams.Create(seed, "shop.forge-professor-level");
        foreach (var index in Enumerable.Range(0, 121))
        {
            var position = 12428 + index * 12;
            if (options.Costs)
            {
                var cost = bytes.AsSpan(position, 2);
                BinaryPrimitives.WriteUInt16LittleEndian(cost, WeaponShopPriceRandomizer.RollPrice(BinaryPrimitives.ReadUInt16LittleEndian(cost), 100, costRandom));
            }
            if (options.Materials)
            {
                bytes[position + 6] = RandomizeMaterial(bytes[position + 6], materialRandom);
                bytes[position + 11] = (byte)materialRandom.Next(2, 11);
            }
            if (options.Weapons)
            {
                var baseWeapon = weaponRandom.Next(1, 191);
                var group = WeaponGroups.FirstOrDefault(candidate => candidate.Contains(baseWeapon)) ?? [baseWeapon];
                bytes[position + 4] = (byte)baseWeapon;
                bytes[position + 8] = (byte)group[weaponRandom.Next(group.Length)];
            }
            if (options.ProfessorLevel) bytes[position + 10] = (byte)professorRandom.Next(1, 10);
        }
        return source with { Bytes = bytes };
    }

    internal static byte RandomizeMaterial(byte material, Random random)
    {
        var group = MaterialGroups.FirstOrDefault(candidate => candidate.Contains(material));
        return group is null ? material : (byte)group[random.Next(group.Length)];
    }
}

public readonly record struct ForgeRandomization(bool Costs, bool Materials, bool Weapons, bool ProfessorLevel)
{
    public bool Enabled => Costs || Materials || Weapons || ProfessorLevel;
}
