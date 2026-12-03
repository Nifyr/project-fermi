using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

internal readonly record struct MapInventoryOptions(bool Weapons, bool Equipment, bool Items, bool Drops, bool Holders = false, bool ForceCommanders = false)
{
    public bool Enabled => Weapons || Equipment || Items || Drops;
}

/// <summary>Rolls loadout changes and writes the final inventory and drop flag together.</summary>
internal sealed class MapBattleInventoryRandomizer(MapBattleFormat format, ClassDataFormat classFormat)
{
    private const int InventoryOffset = 6;
    private const int InventorySlots = 6;
    private const int DropOffset = 18;
    private const ushort ItemDropFlag = 2;

    public MapBattleDocument Transform(MapBattleDocument source, ClassDataDocument classes, int seed, MapInventoryOptions allies, MapInventoryOptions enemies)
    {
        if (!allies.Enabled && !enemies.Enabled) return source;
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A validated battle map is required.");
        var classRecords = classFormat.Describe(classes);
        var bytes = (byte[])source.Bytes.Clone();
        var alliedRolls = CreateRolls("map.allied-inventory");
        var enemyRolls = CreateRolls("map.inventory");
        var commanderRolls = CreateRolls("map.commander-inventory");
        foreach (var unit in format.ReadUnits(source))
        {
            var allied = unit.Allegiance == 0;
            var options = allied ? allies : LegacyUnitClassification.IsEnemyOrNpc(unit) ? enemies : default;
            if (!options.Enabled) continue;
            var mapClass = LegacyUnitClassification.GetMapClass(bytes, unit, classRecords);
            if (LegacyUnitClassification.IsMapMonster(unit, mapClass)) continue;
            var (holderRandom, weaponRandom, equipmentRandom, itemRandom, dropRandom, orderRandom) =
                unit.IsEnemyCommander ? commanderRolls : allied ? alliedRolls : enemyRolls;

            var inventory = new List<ushort>(InventorySlots);
            var slots = bytes.AsSpan(unit.Offset + InventoryOffset, InventorySlots * sizeof(ushort));
            var dropField = bytes.AsSpan(unit.Offset + DropOffset, sizeof(ushort));
            if (options.Holders && holderRandom.Next(100) >= 10 && !(options.ForceCommanders && unit.IsEnemyCommander))
            {
                slots.Clear();
                if (options.Drops) dropField.Clear();
                continue;
            }

            for (var slot = 0; slot < InventorySlots; slot++)
            {
                var item = BinaryPrimitives.ReadUInt16LittleEndian(slots[(slot * sizeof(ushort))..]);
                if (item != 0) inventory.Add(item);
            }

            if (inventory.Count == 0 && !options.Holders)
            {
                if (options.Drops) dropField.Clear();
                continue;
            }

            if (options.Weapons && mapClass is not null)
            {
                var types = new[] { mapClass.PrimaryWeaponType, mapClass.SecondaryWeaponType == 0 ? byte.MaxValue : mapClass.SecondaryWeaponType }
                    .Where(type => type < 5).ToArray();
                var rank = LegacyUnitClassification.GetMapTier(unit, mapClass) switch
                {
                    0 => 1, 1 => 2, 2 => 3, 3 => 4, 4 or 6 => 5, _ => 0
                };
                var candidates = types.SelectMany(type => CharacterStartingInventoryRandomizer.WeaponPools[type]
                    .Take(rank + 1).SelectMany(pool => pool)).ToArray();
                inventory.RemoveAll(item => GetCategory(item) == 0);
                for (var weapon = 0; weapon < types.Length; weapon++)
                    inventory.Add((ushort)(MapChestRewardRandomizer.Offsets[0] + candidates[weaponRandom.Next(candidates.Length)] + 1));
            }
            if (options.Equipment)
            {
                inventory.RemoveAll(item => GetCategory(item) == 1);
                if (equipmentRandom.Next(100) < 20) AddItem(1, equipmentRandom);
            }
            if (options.Items)
            {
                inventory.RemoveAll(item => GetCategory(item) == 2);
                if (itemRandom.Next(100) < 20)
                {
                    AddItem(2, itemRandom);
                    if (itemRandom.Next(100) < 50)
                    {
                        AddItem(2, itemRandom);
                        if (itemRandom.Next(100) < 30) AddItem(2, itemRandom);
                    }
                }
            }

            var drop = BinaryPrimitives.ReadUInt16LittleEndian(dropField);
            if (inventory.Count == 0) drop = 0;
            else if (options.Drops) drop = dropRandom.Next(100) < 20 ? ItemDropFlag : (ushort)0;
            BinaryPrimitives.WriteUInt16LittleEndian(dropField, drop);

            var items = inventory.ToArray();
            RandomStreams.Shuffle(orderRandom, items.AsSpan());
            slots.Clear();
            var firstSlot = drop == ItemDropFlag || items.Any(item => GetCategory(item) == 0) ? 0 : 1;
            for (var i = 0; i < items.Length && firstSlot + i < InventorySlots; i++)
                BinaryPrimitives.WriteUInt16LittleEndian(slots[((firstSlot + i) * sizeof(ushort))..], items[i]);

            void AddItem(int category, Random random) => inventory.Add((ushort)(MapChestRewardRandomizer.RandomGeneralItem(category, random) + 1));
        }
        return source with { Bytes = bytes };

        (Random Holders, Random Weapons, Random Equipment, Random Items, Random Drops, Random Order) CreateRolls(string stream) =>
            (RandomStreams.ForMap(seed, stream + "-holders", source),
             RandomStreams.ForMap(seed, stream + "-weapons", source),
             RandomStreams.ForMap(seed, stream + "-equipment", source),
             RandomStreams.ForMap(seed, stream + "-items", source),
             RandomStreams.ForMap(seed, stream + "-drops", source),
             RandomStreams.ForMap(seed, stream + "-order", source));
    }

    private static int GetCategory(ushort storedId) => MapChestRewardRandomizer.FindItemType(storedId - 1);

}
