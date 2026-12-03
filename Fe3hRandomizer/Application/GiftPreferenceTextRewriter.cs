using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Generates the legacy gift-preference helper strings from the final present-data table.</summary>
public sealed class GiftPreferenceTextRewriter
{
    private static readonly IReadOnlyDictionary<byte, string> GiftNames = new Dictionary<byte, string>
    {
        [0] = "Floral Adornment", [1] = "Fishing Float", [2] = "Tasty Baked Treat", [3] = "Gemstone Beads", [4] = "Smoked Meat", [5] = "Armored Bear Stuffy", [6] = "Training Weight", [7] = "Book of Sheet Music", [8] = "Hunting Dagger", [9] = "Arithmetic Textbook", [10] = "The History of Fódlan", [11] = "Watering Can", [12] = "Riding Boots", [13] = "Whetstone", [14] = "Tea Leaves", [15] = "Book of Crest Designs", [16] = "Stylish Hair Clip", [17] = "Legends of Chivalry", [18] = "Monarch Studies Book", [19] = "Dapper Handkerchief", [20] = "Owl Feather", [21] = "Blue Cheese", [22] = "Landscape Painting", [23] = "Exotic Spices", [24] = "Goddess Statuette", [25] = "Ceremonial Sword", [26] = "Ancient Coin", [27] = "Board Game", [28] = "Coffee Beans",
        [197] = "Pitcher Plant", [198] = "Sunflower", [199] = "Violet", [200] = "Lavender", [201] = "Daffodil", [202] = "Rose", [203] = "Forget-me-nots", [204] = "Lily", [205] = "Lily of the Valley", [206] = "Baby's Breath", [207] = "Anemone", [208] = "Carnation"
    };
    private static readonly string[] DlcNames = ["Yuri", "Balthus", "Constance", "Hapi", "Aelfric", "Jeritza", "Anna"];

    public IReadOnlyDictionary<int, string> Create(PresentDataDocument present, IReadOnlyDictionary<int, string> displayedNames)
    {
        ArgumentNullException.ThrowIfNull(present); ArgumentNullException.ThrowIfNull(displayedNames);
        var table = new ExpandableDataFormat().ReadTable(present.Bytes, 1);
        if (table.EntryCount != 45 || table.EntryLength != 17) throw new InvalidDataException("The selected present data does not contain the supported gift preference table.");
        var output = new Dictionary<int, string>(); var likedByGift = GiftNames.Keys.ToDictionary(gift => gift, _ => new List<string>()); var dislikedByGift = GiftNames.Keys.ToDictionary(gift => gift, _ => new List<string>());
        for (var character = 0; character < 45; character++)
        {
            if (!GiftPreferenceRandomizer.CanRandomizeRow(character)) continue;
            var row = checked((int)table.EntriesOffset + character * 17);
            var likes = Enumerable.Range(1, 5).Select(slot => present.Bytes[row + 6 + slot]).TakeWhile(gift => gift != byte.MaxValue).ToArray();
            var dislikes = Enumerable.Range(0, 3).Select(slot => present.Bytes[row + 4 + slot]).TakeWhile(gift => gift != byte.MaxValue).ToArray();
            var messageIndex = character switch { >= 43 => character + 1, >= 38 => character + 2, _ => character };
            output[20473 + messageIndex] = FormatList(likes);
            output[20519 + messageIndex] = FormatList(dislikes);
            var characterIndex = CharacterPopulation.GetCharacterIndex(character);
            var fallback = characterIndex >= 1040 ? DlcNames[characterIndex - 1040]
                : CharacterIdentityTextRewriter.KnownNames.GetValueOrDefault(characterIndex, $"Character {characterIndex}");
            var name = displayedNames.GetValueOrDefault(characterIndex, fallback);
            foreach (var gift in likes) if (likedByGift.TryGetValue(gift, out var names)) names.Add(name);
            foreach (var gift in dislikes) if (dislikedByGift.TryGetValue(gift, out var names)) names.Add(name);
        }
        foreach (var gift in GiftNames.Keys.Where(gift => gift != GiftPreferenceRandomizer.OwlFeather))
            output[17303 + gift] = $"Loved by:{FormatNames(likedByGift[gift])}.\nNot so loved by:{FormatNames(dislikedByGift[gift])}.";
        return output;
    }

    private static string FormatList(IEnumerable<byte> gifts) =>
        string.Join(",\n", gifts.Chunk(3).Select(line => string.Join(", ", line.Select(gift => GiftNames.GetValueOrDefault(gift, $"Gift {gift}")))));
    private static string FormatNames(IReadOnlyList<string> names) => names.Count == 0 ? " None" : " " + string.Join(", ", names);
}
