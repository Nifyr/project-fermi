using System.Text.Json;

namespace Fe3hRandomizer.Application;

/// <summary>English roster and item names indexed using the legacy changelog's name tables.</summary>
internal static class SpoilerNames
{
    private static readonly IReadOnlyDictionary<string, string?[]> Tables = ReadTables();
    private static readonly string[] ItemTables = ["weaponNames", "equipmentNames", "itemNames", "miscItemNames", "giftNames"];
    public static readonly string[] Stats = ["HP", "Strength", "Magic", "Dexterity", "Speed", "Luck", "Defense", "Resistance", "Charm", "Movement"];
    public static readonly string[] RequirementStats = ["Strength", "Magic", "Dexterity", "Speed", "Luck", "Defense", "Resistance", "Movement", "Charm"];
    public static readonly string[] Skills = ["Sword", "Lance", "Axe", "Bow", "Brawl", "Reason", "Faith", "Authority", "Heavy Armor", "Riding", "Flying"];
    public static readonly string[] Tiers = ["Starting", "Beginner", "Intermediate", "Advanced", "Master", "Special", "Unique"];
    public static readonly string[] MovementTypes = ["Normal", "Heavy Armor", "Cavalry", "Armored Cavalry", "Caster", "Thief", "Flying", "Monster", "Monster", "Monster"];
    public static readonly string[] WeaponTypes = ["Sword", "Lance", "Axe", "Bow", "Gauntlet", "Black Magic", "White Magic", "Dark Magic"];
    public static readonly string[] Artillery = ["Onager", "Ballista", "Fire Orb"];
    public static readonly string[] StatueNames = ["Saint Cethleann", "Saint Cichol", "Saint Macuil", "Saint Indech"];
    public static readonly string[] RankNames = ["E", "E+", "D", "D+", "C", "C+", "B", "B+", "A", "A+", "S", "S+"];

    public static string Character(int index) =>
        CharacterIdentityTextRewriter.KnownNames.GetValueOrDefault(index) ?? Name("characterNames", index, "character");

    public static string Name(string table, int id, string kind) => Find(table, id) ?? $"Unknown {kind} ({id})";

    public static string? Find(string table, int id) =>
        Tables.TryGetValue(table, out var names) && id >= 0 && id < names.Length && !string.IsNullOrWhiteSpace(names[id])
            ? names[id] : null;

    public static string? Optional(string table, int? id, string kind) =>
        id is null or byte.MaxValue ? null : Name(table, id.Value, kind);

    public static string Item(int id)
    {
        var category = MapChestRewardRandomizer.FindItemType(id);
        var name = Find(ItemTables[category], id - MapChestRewardRandomizer.Offsets[category]);
        return name ?? $"Unknown item ({id})";
    }

    public static string Map(MapChestSpoiler chest)
    {
        if (chest.Data0Index is >= 83 and <= 253 && (chest.Data0Index - 83) % 2 == 0 &&
            Find("scenarioNames", (int)(chest.Data0Index - 83) / 2) is { } title)
            return title;
        return $"Battle map {Path.GetFileNameWithoutExtension(chest.RomPath)}";
    }

    public static string Rank(int rank) => Label(RankNames, rank, "rank");
    public static string Skill(int skill) => Label(Skills, skill, "skill");

    public static string Label(IReadOnlyList<string> names, int index, string kind) =>
        index >= 0 && index < names.Count ? names[index] : $"Unknown {kind} ({index})";

    private static Dictionary<string, string?[]> ReadTables()
    {
        using var source = typeof(SpoilerNames).Assembly.GetManifestResourceStream("Fe3hRandomizer.SpoilerNames.json")
            ?? throw new InvalidOperationException("The spoiler name tables are missing.");
        return JsonSerializer.Deserialize<Dictionary<string, string?[]>>(source)
            ?? throw new InvalidDataException("The spoiler name tables are invalid.");
    }
}
