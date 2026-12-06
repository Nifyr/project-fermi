using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes availability and stock using the characterized legacy rules, including safe merchant and Anna item pools.</summary>
public sealed class ShopStockRandomizer(ShopDataFormat format)
{
    public ShopDataDocument Transform(ShopDataDocument source, int seed)
        => Transform(source, seed, ShopStockRandomization.All);

    public ShopDataDocument Transform(ShopDataDocument source, int seed, ShopStockRandomization options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.AnyEnabled) return source;
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid shop-data document is required.");
        var bytes = (byte[])source.Bytes.Clone();
        if (options.Weapons)
        {
            LegacyShopRules.RestoreWeaponBasePrices(bytes);
            ApplyTable(172, 200, 20, 12, 16, 15, "weapons", (_, position) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position)) != 0);
        }
        if (options.Items)
        {
            ApplyTable(4236, 50, 16, 12, 13, 5, "equipment", (row, _) => LegacyShopRules.IsObtainableEquipment(row));
            ApplyTable(5100, 200, 16, 12, 13, 15, "items", (_, position) => LegacyShopRules.IsObtainableItem(bytes, position)
                && (!options.PreserveCertificationSeals || !LegacyShopRules.IsCertificationSeal(BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position + 8)))),
                specialItemIndex: 13);
        }
        if (options.Battalions) ApplyBattalions();
        if (options.Merchants) ApplyMerchantStock();
        if (options.Anna) ApplyAnnaStock();
        if (options.PaganAltar) { ApplyPaganAltar(16504, 50, 20, 12, 15, 40, 1, 4, 0); ApplyPaganAltar(17568, 30, 16, 10, 12, 95, 1, 4, 1); ApplyPaganAltar(18112, 20, 16, 10, 12, 10, 3, 6, 2); }
        return source with { Bytes = bytes };

        Random ForShop(string scope) => RandomStreams.Create(seed, "shop.stock", scope);

        void ApplyTable(int offset, int count, int length, int availabilityOffset, int stockOffset, int limitedChance, string scope,
            Func<int, int, bool> isEligible, int? specialItemIndex = null)
        {
            var random = ForShop(scope);
            foreach (var index in Enumerable.Range(0, count))
            {
                var position = offset + index * length;
                if (!isEligible(index, position)) continue;
                bytes[position + 10] = 0;
                var selector = random.Next(100); var availability = selector < limitedChance || index == specialItemIndex ? 1 : selector < limitedChance + 5 ? 2 : 0;
                bytes[position + availabilityOffset] = (byte)availability;
                if (availability != 1) continue;
                var stock = index == specialItemIndex ? new byte[] { byte.MaxValue, byte.MaxValue, byte.MaxValue } : CreateStock(random);
                bytes[position + stockOffset] = stock[0]; bytes[position + stockOffset + 1] = stock[1]; bytes[position + stockOffset + 2] = stock[2];
            }
        }

        byte[] CreateStock(Random random)
        {
            var stock = new byte[] { 0, 0, byte.MaxValue };
            if (random.Next(100) < 10) stock[2] = (byte)random.Next(3, 11);
            stock[1] = stock[2] == byte.MaxValue
                ? (random.Next(100) < 30 ? (byte)random.Next(3, 11) : byte.MaxValue)
                : (random.Next(100) < 10 ? (byte)random.Next(3, stock[2] + 1) : (byte)0);
            stock[0] = stock[1] switch { 0 => 0, byte.MaxValue => random.Next(100) < 30 ? (byte)random.Next(3, 11) : byte.MaxValue, _ => random.Next(100) < 10 ? (byte)random.Next(3, stock[1] + 1) : (byte)0 };
            return stock;
        }

        void ApplyBattalions()
        {
            var random = ForShop("battalions");
            foreach (var index in Enumerable.Range(0, 200))
            {
                var position = 8364 + index * 20;
                if (!LegacyBattalionPool.IsNamed(index)) continue;
                bytes[position + 15] = (byte)random.Next(1, 16);
                var stock = new byte[3];
                if (random.Next(100) < 50)
                {
                    stock[2] = 1;
                    if (random.Next(100) < 50) { stock[1] = 1; if (random.Next(100) < 50) stock[0] = 1; }
                }
                bytes[position + 16] = stock[0]; bytes[position + 17] = stock[1]; bytes[position + 18] = stock[2];
            }
        }

        void ApplyMerchantStock()
        {
            var random = ForShop("merchants");
            foreach (var index in Enumerable.Range(0, 100))
            {
                var position = 15288 + index * 6;
                if (bytes[position] == 0 && bytes[position + 1] == 0) continue;
                var existingItem = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position, sizeof(ushort)));
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position), LegacyItemFunctionPool.Pick(existingItem, random));
                var stock = byte.MaxValue;
                if (random.Next(100) < 50) { stock = 1; if (random.Next(100) < 10) stock = random.Next(100) < 40 ? (byte)10 : (byte)5; }
                var availability = random.Next(100) < 5 ? 2 : 1;
                if (availability == 2) stock = 1;
                bytes[position + 4] = (byte)availability; bytes[position + 5] = stock;
            }
        }

        void ApplyAnnaStock()
        {
            var random = ForShop("anna");
            foreach (var index in Enumerable.Range(0, 50))
            {
                var position = 15952 + index * 8;
                if (bytes[position + 6] == 0) continue;
                var existingItem = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position + 4, sizeof(ushort)));
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position + 4), LegacyItemFunctionPool.Pick(existingItem, random));
                var availability = random.Next(100) < 90 ? 2 : 1;
                bytes[position + 6] = (byte)availability; bytes[position + 7] = availability == 2 || random.Next(100) < 10 ? (byte)1 : byte.MaxValue;
            }
        }

        void ApplyPaganAltar(int offset, int count, int length, int availabilityOffset, int stockOffset, int limitedChance, int minimumStock, int exclusiveMaximum, int itemCategory)
        {
            var random = ForShop(FormattableString.Invariant($"pagan-altar:{itemCategory}"));
            Func<int, bool>? exclude = itemCategory == 2 && options.PreserveCertificationSeals ? LegacyShopRules.IsCertificationSeal : null;
            foreach (var index in Enumerable.Range(0, count))
            {
                var position = offset + index * length;
                if (bytes[position + availabilityOffset] == 0) continue;
                var existingItem = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position + 8, sizeof(ushort)));
                if (exclude?.Invoke(existingItem) == true) continue;
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position + 8), LegacyItemFunctionPool.PickLocal(existingItem, itemCategory, random, exclude));
                var availability = random.Next(100) < limitedChance ? 2 : 1;
                bytes[position + availabilityOffset] = (byte)availability;
                var stock = CreateAltarStock(random, availability, minimumStock, exclusiveMaximum, singleCopyWhenLimited: itemCategory == 1);
                bytes[position + stockOffset] = stock[0]; bytes[position + stockOffset + 1] = stock[1]; bytes[position + stockOffset + 2] = stock[2];
            }
        }

        byte[] CreateAltarStock(Random random, int availability, int minimum, int exclusiveMaximum, bool singleCopyWhenLimited)
        {
            var stock = new byte[3];
            if (availability == 2)
            {
                stock[2] = singleCopyWhenLimited ? (byte)1 : (byte)random.Next(minimum, exclusiveMaximum);
                if (random.Next(100) < 40)
                {
                    stock[1] = singleCopyWhenLimited ? (byte)1 : (byte)random.Next(minimum, stock[2] + 1);
                    if (random.Next(100) < 40)
                        stock[0] = singleCopyWhenLimited ? (byte)1 : (byte)random.Next(minimum, stock[1] + 1);
                }
                return stock;
            }
            stock[2] = byte.MaxValue; if (random.Next(100) < 10) stock[2] = (byte)random.Next(minimum, exclusiveMaximum);
            stock[1] = stock[2] == byte.MaxValue ? (random.Next(100) < 40 ? (byte)random.Next(minimum, exclusiveMaximum) : byte.MaxValue) : (random.Next(100) < 10 ? (byte)random.Next(minimum, stock[2] + 1) : (byte)0);
            stock[0] = stock[1] switch { 0 => 0, byte.MaxValue => random.Next(100) < 80 ? (random.Next(100) < 40 ? (byte)random.Next(minimum, exclusiveMaximum) : byte.MaxValue) : (byte)0, _ => random.Next(100) < 10 ? (byte)random.Next(minimum, stock[1] + 1) : (byte)0 };
            return stock;
        }
    }
}

public sealed record ShopStockRandomization(bool Weapons, bool Items, bool Battalions, bool Merchants, bool Anna, bool PaganAltar)
{
    public bool PreserveCertificationSeals { get; init; }
    public bool AnyEnabled => Weapons || Items || Battalions || Merchants || Anna || PaganAltar;
    public static ShopStockRandomization All { get; } = new(true, true, true, true, true, true);
}
