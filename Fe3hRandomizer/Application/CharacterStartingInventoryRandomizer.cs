using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Generates starting weapons, items, and battalions using legacy unit tiers.</summary>
public sealed class CharacterStartingInventoryRandomizer(ClassDataFormat classDataFormat)
{
    private const ushort WeaponItemIdOffset = 10;
    private const byte NoStartingBattalion = 200;
    internal static readonly int[][][] WeaponPools =
    [
        [[6, 11, 46, 118, 123, 158], [7, 45, 51, 119, 157, 163], [10, 34, 80, 81, 84, 122, 146, 175], [8, 9, 53, 58, 120, 121, 165, 167], [55, 56, 57, 59, 88, 168], [60, 61, 62, 83, 181, 182, 183]],
        [[12, 17, 124, 129], [13, 37, 47, 125, 149, 159], [16, 38, 49, 69, 85, 128, 150, 161, 170, 176], [14, 15, 39, 54, 126, 127, 151, 166], [63, 67, 68, 89, 169], [64, 65, 66, 184, 185, 186]],
        [[18, 23, 79, 130, 135, 174], [19, 40, 48, 52, 131, 152, 160, 164], [22, 41, 86, 134, 153, 177], [20, 21, 35, 42, 132, 133, 147, 154], [72, 73, 90, 171], [70, 71, 82, 187, 188]],
        [[24, 29, 136, 141], [25, 44, 137, 156], [28, 43, 50, 87, 140, 155, 162, 178], [26, 27, 36, 138, 139, 148], [74, 75, 76, 91, 172], [77, 189]],
        [[30, 33, 142, 145], [31, 143], [], [32, 92, 144, 179], [78, 93, 173, 180], [190]]
    ];

    public PersonDataDocument Transform(PersonDataDocument source, ClassDataDocument classData, RandomizerProfile profile,
        ItemDataDocument? itemData = null)
    {
        if (!profile.Settings.RandomizeCharacterStartingInventories && !profile.Settings.RandomizeEnemyCharacterStartingInventories) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when character starting inventories are randomized.");
        if (!classDataFormat.Validate(classData).IsValid) throw new InvalidOperationException("A valid class-data document is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var weaponRolls = RandomStreams.ForCharacters(profile.Seed.Value, "starting-weapons");
        var itemRolls = RandomStreams.ForCharacters(profile.Seed.Value, "starting-items");
        var battalionRolls = RandomStreams.ForCharacters(profile.Seed.Value, "starting-battalions");
        var settings = profile.Settings;
        var randomizeBattalions = settings.RandomizeBattalions || settings.RandomizeBattalionEndurance
            || settings.RandomizeBattalionBaseBoosts || settings.RandomizeBattalionGrowthBoosts
            || settings.RandomizeBattalionStatBoosts || settings.RandomizeBattalionGambits;
        Dictionary<byte, int[]>? battalionsByRank = null;
        if (randomizeBattalions && itemData is not null)
        {
            if (!new ItemDataFormat().ValidateBattalionTable(itemData).IsValid)
                throw new InvalidOperationException("A valid battalion table is required for rank-matched starting battalions.");
            battalionsByRank = Enumerable.Range(0, ItemDataLayout.BattalionRecordCount)
                .GroupBy(index => itemData.Bytes[ItemDataLayout.BattalionPosition(index, ItemDataLayout.BattalionRankOffset)])
                .ToDictionary(group => group.Key, group => group.ToArray());
        }

        foreach (var character in CharacterPopulation.Select(settings.RandomizeCharacterStartingInventories, settings.RandomizeEnemyCharacterStartingInventories))
        {
            if (LegacyUnitClassification.IsMonster(character)) continue;
            var random = battalionRolls.ForSide(CharacterPopulation.IsAlliedCharacter(character));
            bytes[PersonDataLayout.CharacterRecordPosition(character, PersonDataLayout.StartingBattalionOffset)] = PickBattalion(character, random);
        }

        foreach (var characterIndex in CharacterPopulation.SelectLearnedData(profile.Settings.RandomizeCharacterStartingInventories,
            profile.Settings.RandomizeEnemyCharacterStartingInventories))
        {
            var allied = CharacterPopulation.IsAlliedLearnedRow(characterIndex);
            var weapon = PickWeapon(characterIndex, weaponRolls.ForSide(allied));
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(PersonDataLayout.WeaponLoadoutPosition(characterIndex, PersonDataLayout.StartingWeaponOffset)), weapon);
            var randomizeItem = allied
                ? profile.Settings.RandomizeCharacterStartingInventoryItems
                : profile.Settings.RandomizeEnemyCharacterStartingInventoryItems;
            var item = randomizeItem ? (ushort)MapChestRewardRandomizer.RandomGeneralItem(2, itemRolls.ForSide(allied)) : (ushort)0;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(PersonDataLayout.WeaponLoadoutPosition(characterIndex, PersonDataLayout.StartingInventoryItemOffset)), item);
        }
        return source with { Bytes = bytes };

        byte PickBattalion(int character, Random random)
        {
            if (battalionsByRank is null) return (byte)random.Next(ItemDataLayout.BattalionRecordCount);
            var tier = LegacyUnitClassification.GetTier(character);
            if (tier == 0) return NoStartingBattalion;
            var rank = (byte)(tier == 6 ? 4 : tier - 1);
            return battalionsByRank.TryGetValue(rank, out var candidates)
                ? (byte)candidates[random.Next(candidates.Length)]
                : NoStartingBattalion;
        }

        ushort PickWeapon(int character, Random random)
        {
            if (character == 32) return 70; // Catherine's story weapon.
            var proficientTypes = LegacyAbilityPool.GetStrengths(bytes, character, skillCount: 5);
            if (proficientTypes.Length == 0) return 0;

            var tier = LegacyUnitClassification.GetTier(CharacterPopulation.GetCharacterIndex(character));
            var highestRank = tier == 6 ? 5 : tier;
            var type = proficientTypes[random.Next(proficientTypes.Length)];
            var pool = WeaponPools[type].Take(highestRank + 1).SelectMany(rank => rank).ToArray();
            return (ushort)(WeaponItemIdOffset + pool[random.Next(pool.Length)]);
        }
    }
}
