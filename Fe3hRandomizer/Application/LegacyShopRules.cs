using System.Buffers.Binary;

namespace Fe3hRandomizer.Application;

internal static class LegacyShopRules
{
    // Includes the unused Combined Seal and the Abyssian Exam Pass.
    public static bool IsCertificationSeal(int itemId) => itemId is >= 3 and <= 6 or >= 157 and <= 159;

    public static bool IsObtainableEquipment(int row) => MapChestRewardRandomizer.Pools[1].Contains(row);

    public static bool IsObtainableItem(byte[] bytes, int position) => MapChestRewardRandomizer.Pools[2].Contains(bytes[position + 8]);

    public static void RestoreWeaponBasePrices(byte[] bytes, bool replaceExisting = false)
    {
        for (var row = 182; row <= 189; row++)
        {
            var position = 172 + row * 20;
            if (!replaceExisting && BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position)) != 0) continue;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position), 7_500);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position + 4), 1_870);
        }
    }

    public static int ItemBasePrice(int itemId, int currentPrice) => itemId switch
    {
        5 or 159 => 1_000,
        >= 148 and <= 157 => 2_500,
        >= 16 and <= 24 => 5_000,
        25 or 52 or 53 or 54 => 10_000,
        51 => 20_000,
        _ => currentPrice
    };
}
