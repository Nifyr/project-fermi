using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

internal static class LegacyTextPool
{
    private static readonly string[] PlaceholderPrefixes =
    [
        "Spare", "Character exclusive spare", "Placeholder", "Dish ", "seeds", "Ore ",
        "Crops", "Tea Leaves ", "Dining Together Menu Item", "Reserved", "conversation event placeholder",
        "Accepted Quest Character Message", "Mission text message", "Quest Reported Character Message", "Sothis Message"
    ];

    private static bool IsEnglishText(string text) => text.Length != 0 && text.All(character => character < 0x3040);

    public static bool IsPlainTextEligible(string text) =>
        IsEnglishText(text)
        && text is not ("iron_untranslated" or "Unused" or "-" or " " or "0" or "TBD" or "On Hold"
            or "Undecided" or "Map Battle Boss Reserved" or "tTemporarymessage")
        && !text.Equals("dummy", StringComparison.OrdinalIgnoreCase)
        && !text.Contains('\x1b')
        && !PlaceholderPrefixes.Any(prefix => text.StartsWith(prefix, StringComparison.Ordinal))
        && !(text.Length == 7 && (text.StartsWith("Item ", StringComparison.Ordinal)
            || text.StartsWith("Bait ", StringComparison.Ordinal) || text.StartsWith("Fish ", StringComparison.Ordinal)
            || text.StartsWith("Meat ", StringComparison.Ordinal)));

    public static bool IsConversationTextEligible(string text) => IsEnglishText(text) && text != "NULL#00";

    public static void Shuffle(IReadOnlyList<TextSlot> slots, Random random, bool preserveStringLengths = false)
    {
        if (!preserveStringLengths)
        {
            ShuffleSlots(slots, random);
            return;
        }
        foreach (var group in slots.GroupBy(slot => LengthBand(slot.Text)).OrderBy(group => group.Key))
            ShuffleSlots(group.ToArray(), random);
    }

    private static int LengthBand(string text)
    {
        var newLines = text.Count(character => character == '\n');
        var length = newLines == 0 ? text.Length : newLines;
        var band = length switch { < 3 => 0, < 8 => 1, < 21 => 2, < 55 => 3, _ => 4 };
        return newLines == 0 ? band : 5 + band;
    }

    private static void ShuffleSlots(IReadOnlyList<TextSlot> slots, Random random)
    {
        var values = slots.Select(slot => slot.Text).ToArray();
        RandomStreams.Shuffle(random, values.AsSpan());
        for (var index = 0; index < values.Length; index++)
            slots[index].Text = values[index];
    }

    public static void Mirror(IReadOnlyList<TextSlot> american, IReadOnlyList<TextSlot> european)
    {
        if (european.Count > american.Count)
            throw new InvalidDataException("The European text pool contains more eligible slots than the American pool.");
        for (var index = 0; index < european.Count; index++)
            european[index].Text = american[index].Text;
    }
}
