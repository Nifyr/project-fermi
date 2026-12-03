using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Regenerates only objectively characterized item-property descriptions after stat randomization.</summary>
public sealed class ItemPropertyTextRewriter
{
    private static readonly string?[] StatusEffects =
    [
        "Ward", "Silence", "Mire Β", "Swarm Ζ", "Banshee Θ", "Torch", "Poison", "Rattled", "Confusion", "Impregnable Wall", "Sacred Shield", "Cause and Effect", "Retribution", "Stride", "Blessing", "Frozen", "Silenced", "Seal Strength", "Seal Defense", "Seal Resistance", "Survival Instinct", "Strength Rally", "Magic Rally", "Speed Rally", "Defense Rally", "Resistance Rally", "Movement Rally", "Calm", "Optimist", "Special Dance", "Seal Strength", "Seal Magic", "Seal Speed", "Seal Defense", "Seal Resistance", "Seal Movement", "Ambush Tool Fortified", "Seal Strength", "Seal Magic", "Seal Speed", "Seal Defense", "Seal Resistance",
        "Strength Reinforced", "Strength Reinforced", "Strength Reinforced", "Strength Reinforced", "Strength Reinforced", "Magic Reinforced", "Magic Reinforced", "Magic Reinforced", "Magic Reinforced", "Magic Reinforced", "Dexterity Reinforced", "Dexterity Reinforced", "Dexterity Reinforced", "Dexterity Reinforced", "Dexterity Reinforced", "Speed Reinforced", "Speed Reinforced", "Speed Reinforced", "Speed Reinforced", "Speed Reinforced", "Defense Reinforced", "Defense Reinforced", "Defense Reinforced", "Defense Reinforced", "Defense Reinforced", "Resistance Reinforced", "Resistance Reinforced", "Resistance Reinforced", "Resistance Reinforced", "Resistance Reinforced", "Dexterity Rally", "Luck Rally", "Charm Rally", "Fallen Star", "Alert Stance", "Alert Stance+", "Paralysis", "Hex", "Lucky Seven", "Lucky Seven", "Lucky Seven", "Lucky Seven", "Lucky Seven", "Lucky Seven", "Lucky Seven", "Transmute", "Chalice's Protection", "Chalice's Preservation", "Absolute Defense", "Battleground Café", "Blood Sacrifice", "Stirrings of Reason"
    ];
    private static readonly IReadOnlyDictionary<byte, string> CombatArtEffects = new Dictionary<byte, string>
    {
        [18] = "Leaves Target With 1 HP", [19] = "Increase Damage Based on Missing HP", [20] = "Hits Twice", [21] = "Hits 3 Times", [22] = "Astra Effect", [23] = "Depletes All Durability for Amount*30% Might", [24] = "Prevent Target from Moving for 1 Turn", [25] = "Prevent Target from Using Magic for 1 Turn", [26] = "Minus 5 Str for 1 Turn on Target", [27] = "Minus 5 Def for 1 Turn on Target", [28] = "Minus 5 Res for 1 Turn on Target", [29] = "Restores 50% of User's HP", [30] = "Restores HP Equal to 50% of Damage", [31] = "Moves 1 Space in Front of Target", [32] = "After Combat, User Moves 1 Space Back", [33] = "Triggers Follow-Up Attack", [34] = "Swap Places with Target", [35] = "Pushes Target Forward 1 Space", [36] = "Move to Other Side of Target", [37] = "Move User and Target Back 1 Space", [38] = "Pushes Target Forward 2 Spaces", [39] = "Triangle Attack Effect", [40] = "Can Kill Instantly", [43] = "Effective Against All Units", [45] = "Might Increases Based on Mag", [46] = "Might Increases Based on Dex", [47] = "Might Increases Based on Spd", [48] = "Might Increases Based on Res", [49] = "Might Increases Based on Def", [50] = "Avoid All Attacks Next Combat", [51] = "Can Move Again After Successful Hit", [52] = "Might Increases Based on Cha", [53] = "Calculates Damage Based on the Lower of Def and Res", [54] = "Swap Position with Target"
    };
    private static readonly string[] GambitExtraEffects = ["None", "Shove", "Draw Back", "Swap", "Reposition"];
    public IReadOnlyDictionary<int, string> Create(ItemDataDocument itemData, ItemDataFormat format, bool weapons, bool spells, bool monsterAttacks)
    {
        ArgumentNullException.ThrowIfNull(itemData); ArgumentNullException.ThrowIfNull(format);
        var output = new Dictionary<int, string>();
        // These are the populated weapon and gambit description IDs in the legacy roster.
        if (weapons)
            foreach (var record in format.DescribeWeapons(itemData).Where(record => record.Index is < 191 or >= 200 and <= 230 or 300))
                output[11162 + record.Index] = CreateDescription(record);
        if (spells)
            foreach (var record in format.DescribeSpells(itemData))
                output[15042 + record.Index] = CreateDescription(record, isSpell: true);
        if (monsterAttacks)
        {
            if (!format.ValidateBlowTable(itemData).IsValid) throw new InvalidDataException("The selected item data does not contain the supported monster-attack table.");
            foreach (var record in format.DescribeStaggeringBlows(itemData))
                output[15642 + record.Index] = CreateDescription(record);
        }
        return output;
    }

    public static string CreateDescription(WeaponRecord record) => CreateDescription(record, isSpell: false);

    private static string CreateDescription(WeaponRecord record, bool isSpell, byte movementEffect = 0)
    {
        var lines = new List<string>();
        if (record.StatusEffect != 96) lines.Add($"Inflicts {StatusEffects.ElementAtOrDefault(record.StatusEffect) ?? "a status effect"}.");
        if (movementEffect != 0) lines.Add($"Uses {GambitExtraEffects.ElementAtOrDefault(movementEffect) ?? "an additional target effect"} on target.");
        var magicDamage = (record.Properties & 1) != 0;
        if (isSpell && !magicDamage) lines.Add("Deals physical damage.");
        if (!isSpell && magicDamage) lines.Add("Deals magic damage.");
        if ((record.Properties & (1 << 1)) != 0) lines.Add("Ignores Def/Res.");
        if ((record.Properties & (1 << 2)) != 0) lines.Add("Leaves target at 1 HP.");
        if ((record.Properties & (1 << 5)) != 0) lines.Add("Attacks twice when initiating combat.");
        return lines.Count == 0 ? "No special attributes." : string.Join("\n", lines);
    }

    public IReadOnlyDictionary<int, string> CreateAdvanced(ItemDataDocument itemData, ItemDataFormat format, bool gambits, bool combatArts, bool battalions)
    {
        ArgumentNullException.ThrowIfNull(itemData); ArgumentNullException.ThrowIfNull(format);
        var output = new Dictionary<int, string>();
        if (gambits)
            foreach (var gambit in format.DescribeGambits(itemData).Take(40))
            {
                var description = CreateDescription(new WeaponRecord(gambit.Index, 0, gambit.MaximumRange, gambit.MinimumRange, gambit.StatusEffect, gambit.Effectiveness, gambit.Uses, gambit.Might, gambit.Hit, 0, 0, gambit.Properties),
                    isSpell: false, movementEffect: gambit.MovementEffect);
                if (gambit.MaximumRange > 1) description += $" Range: {gambit.MinimumRange}-{gambit.MaximumRange}.";
                output[13820 + gambit.Index] = description;
            }
        if (combatArts)
            foreach (var art in format.DescribeCombatArts(itemData).Where(art => ItemDataLayout.IsRandomizableCombatArt(itemData.Bytes, art.Index)))
                output[13220 + art.Index] = art.Effect == 0 ? "No special attributes." : (CombatArtEffects.TryGetValue(art.Effect, out var effect) ? effect + "." : "Has a special combat-art effect.");
        if (battalions)
        {
            if (!format.ValidateBattalionTable(itemData).IsValid) throw new InvalidDataException("The selected item data does not contain the supported battalion table.");
            var names = new[] { "Str", "Mag", "Dex", "Spd", "Lck", "Def", "Res", "Mv" };
            foreach (var battalion in Enumerable.Range(0, ItemDataLayout.BattalionRecordCount).Where(LegacyBattalionPool.IsNamed))
            {
                var boosts = Enumerable.Range(0, names.Length).Select(index => (Value: itemData.Bytes[ItemDataLayout.BattalionPosition(battalion, 28 + index)], Name: names[index])).Where(boost => boost.Value != 0).Select(boost => $"{boost.Name} +{boost.Value}");
                var description = string.Join(", ", boosts);
                output[16203 + battalion] = string.IsNullOrEmpty(description) ? "No other extra stats." : description + ".";
            }
        }
        return output;
    }
}
