using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;
/// <summary>Rolls prices for the selected shop categories using the fixed legacy defaults.</summary>
public sealed class WeaponShopPriceRandomizer(ShopDataFormat format)
{
    public ShopDataDocument Transform(ShopDataDocument source, int seed) => Transform(source, seed, ShopPriceRandomization.All);

    public ShopDataDocument Transform(ShopDataDocument source, int seed, ShopPriceRandomization options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.AnyEnabled) return source;
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid shop-data document is required.");
        var bytes = (byte[])source.Bytes.Clone();
        if (options.Weapons)
        {
            var random = ForShop("weapons");
            LegacyShopRules.RestoreWeaponBasePrices(bytes, replaceExisting: true);
            for (var index = 0; index < 200; index++)
            {
                var position = 172 + 20 * index;
                var price = ReadPrice(position);
                if (price > 1) Reprice(position, price, 10, 4, 10, random);
            }
        }
        if (options.Items)
        {
            var random = ForShop("items");
            for (var index = 0; index < 50; index++)
            {
                if (!LegacyShopRules.IsObtainableEquipment(index)) continue;
                var position = 4236 + 16 * index;
                Reprice(position, ReadPrice(position), 500, 4, 10, random);
            }
            for (var index = 0; index < 200; index++)
            {
                var item = 5100 + 16 * index;
                if (LegacyShopRules.IsObtainableItem(bytes, item))
                    Reprice(item, (ushort)LegacyShopRules.ItemBasePrice(bytes[item + 8], ReadPrice(item)), 100, 5, 100, random);
            }
        }
        if (options.Battalions)
        {
            var random = ForShop("battalions");
            for (var index = 0; index < 200; index++)
            {
                if (!LegacyBattalionPool.IsNamed(index)) continue;
                var battalion = 8364 + 20 * index;
                var basePrice = ReadPrice(battalion);
                Reprice(battalion, basePrice == 0 ? (ushort)2_500 : basePrice, 100, 5, 10, random);
            }
        }
        if (options.Anna)
            ApplyOnePriceTable(15952, 50, 8, 6);
        if (options.PaganAltar)
        {
            ApplyAltarPrices(16504, 50, 20, 12, 100, "pagan-altar-weapons");
            ApplyAltarPrices(17568, 30, 16, 10, 500, "pagan-altar-equipment");
            ApplyAltarPrices(18112, 20, 16, 10, 100, "pagan-altar-items");
        }
        return source with { Bytes = bytes };

        Random ForShop(string scope) => RandomStreams.Create(seed, "shop.prices", scope);

        void ApplyAltarPrices(int tableOffset, int count, int length, int availabilityOffset, int increment, string scope)
        {
            var random = ForShop(scope);
            for (var index = 0; index < count; index++)
            {
                var position = tableOffset + index * length;
                if (bytes[position + availabilityOffset] == 0) continue;
                var first = bytes.AsSpan(position, 2);
                var second = bytes.AsSpan(position + 4, 2);
                BinaryPrimitives.WriteUInt16LittleEndian(first, RollPrice(BinaryPrimitives.ReadUInt16LittleEndian(first), increment, random));
                BinaryPrimitives.WriteUInt16LittleEndian(second, RollPrice(BinaryPrimitives.ReadUInt16LittleEndian(second), increment, random));
            }
        }

        ushort ReadPrice(int position) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position, 2));

        void Reprice(int position, ushort basePrice, int priceIncrement, int sellDivisor, int sellIncrement, Random random)
        {
            var price = RollPrice(basePrice, priceIncrement, random);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position, 2), price);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position + 4, 2), (ushort)RoundTo(price / sellDivisor, sellIncrement));
        }
        void ApplyOnePriceTable(int entriesOffset, int count, int length, int availabilityOffset)
        {
            var random = ForShop("anna");
            foreach (var index in Enumerable.Range(0, count))
            {
                var position = entriesOffset + index * length; if (bytes[position + availabilityOffset] == 0) continue;
                var price = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position, 2)); if (price == 0) continue;
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position, 2), (ushort)Math.Clamp(RoundTo((int)Math.Round(price * Math.Pow(2, 2 * random.NextDouble() - 1)), 100), 100, ushort.MaxValue));
            }
        }
    }

    internal static ushort RollPrice(ushort value, int increment, Random random)
    {
        var rolled = RoundTo((int)Math.Round(value * Math.Pow(2, 2 * random.NextDouble() - 1)), increment);
        return (ushort)Math.Min(rolled, ushort.MaxValue / increment * increment);
    }

    private static int RoundTo(int value, int increment) => (int)Math.Round(value / (double)increment) * increment;
}

public sealed record ShopPriceRandomization(bool Weapons, bool Items, bool Battalions, bool Anna, bool PaganAltar)
{
    public bool AnyEnabled => Weapons || Items || Battalions || Anna || PaganAltar;
    public static ShopPriceRandomization All { get; } = new(true, true, true, true, true);
}
