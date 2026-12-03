using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Builds saint-statue tier text from the final perk progression bytes.</summary>
public sealed class SaintStatueTextRewriter
{
    private const int Start = 13_944, RecordLength = 32;

    public IReadOnlyDictionary<int, string> Create(ShopDataDocument shop)
    {
        ArgumentNullException.ThrowIfNull(shop);
        if (shop.Bytes.Length != ShopDataDocument.ExpectedLength || Start + 40 * RecordLength > shop.Bytes.Length) throw new InvalidDataException("The selected shop data does not contain the supported saint-statue records.");
        var output = new Dictionary<int, string>();
        var stats = new[] { "HP", "Str", "Mag", "Dex", "Spd", "Lck", "Def", "Res", "Cha" };
        var skills = new[] { "Sword", "Lance", "Axe", "Bow", "Brawl", "Reason", "Faith", "Authority", "Heavy Armor", "Riding", "Flying" };
        for (var statue = 0; statue < 4; statue++)
            for (var level = 1; level < 10; level++)
            {
                var current = Start + (statue * 10 + level) * RecordLength;
                var previous = current - RecordLength;
                var title = new List<string>(); var description = new List<string>();
                Add(2, "+1 Divine Pulse Charge", "Increases available charges for Divine Pulse by 1.");
                Add(5, "+1 Class Mastery Exp Gain", "Increases Exp earned in units' assigned classes by 1.");
                Add(7, "+5% Exp Gain", "Increases experience earned by 5%.");
                for (var index = 0; index < stats.Length; index++) Add(12 + index, $"+5 {stats[index]} Cap", $"Increases maximum {stats[index]} by 5.");
                for (var index = 0; index < skills.Length; index++) Add(21 + index, $"+1 {skills[index]} Gain", $"Increases Exp earned in the {skills[index]} skill by 1.");
                output[16678 + 10 * statue + level] = title.Count == 0 ? "Nothing" : string.Join(", ", title);
                output[16718 + 10 * statue + level] = description.Count == 0 ? "You get nothing." : string.Join("\n", description);
                void Add(int offset, string titleText, string descriptionText)
                {
                    if (shop.Bytes[current + offset] == shop.Bytes[previous + offset]) return;
                    title.Add(titleText); description.Add(descriptionText);
                }
            }
        return output;
    }
}
