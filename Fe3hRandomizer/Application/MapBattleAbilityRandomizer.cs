using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Generates selected BAI ability bundles from the legacy generic and class weapon-type pools, respecting class tiers.</summary>
public sealed class MapBattleAbilityRandomizer(MapBattleFormat mapFormat, ClassDataFormat classFormat)
{
    public const int LegacyDefaultSelectionPercentage = 10;
    private const int AbilityOffset = 20;
    private const int AbilityCount = 5;

    public MapBattleDocument Transform(MapBattleDocument source, ClassDataDocument classes, int seed, bool randomizeAllies, bool randomizeEnemies,
        int selectionPercentage = LegacyDefaultSelectionPercentage, bool forceEnemyCommanders = false)
    {
        ArgumentNullException.ThrowIfNull(source); ArgumentNullException.ThrowIfNull(classes);
        if (!randomizeAllies && !randomizeEnemies) return source;
        if (selectionPercentage is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(selectionPercentage));
        if (!mapFormat.Validate(source).IsValid || !classFormat.Validate(classes).IsValid) throw new InvalidOperationException("Validated map and class documents are required.");
        var classRecords = classFormat.Describe(classes);
        var bytes = (byte[])source.Bytes.Clone();
        var unitRolls = new MapUnitRolls(seed, source, "map.allied-abilities", "map.abilities", "map.commander-abilities");
        GenerateForSide(randomizeAllies, allied: true);
        GenerateForSide(randomizeEnemies, allied: false);
        return source with { Bytes = bytes };

        void GenerateForSide(bool enabled, bool allied)
        {
            if (!enabled) return;
            foreach (var unit in mapFormat.ReadUnits(source))
            {
                if (!MapUnitRolls.Includes(unit, allies: allied, enemies: !allied)) continue;
                var destination = bytes.AsSpan(unit.Offset + AbilityOffset, AbilityCount);
                destination.Clear();
                var rolls = unitRolls.ForUnit(unit);
                if (!MapUnitRolls.Select(rolls, unit, selectionPercentage, forceEnemyCommanders)) continue;

                var unitClass = LegacyUnitClassification.GetMapClass(bytes, unit, classRecords);
                var abilityPool = LegacyAbilityPool.ForMapClass(unitClass);
                var count = LegacyUnitClassification.GetMapTier(unit, unitClass) switch
                {
                    0 => rolls.Next(0, 3),
                    1 => rolls.Next(1, 4),
                    2 => rolls.Next(2, 5),
                    3 => rolls.Next(3, 6),
                    4 or 6 => AbilityCount,
                    _ => 0
                };
                for (var slot = 0; slot < count; slot++) destination[slot] = checked((byte)(abilityPool[rolls.Next(abilityPool.Length)] + 1));
            }
        }

    }

}
