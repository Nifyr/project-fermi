using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Generates legacy-shaped gift preferences from the curated gift pool.</summary>
public sealed class GiftPreferenceRandomizer(PresentDataFormat format)
{
    private static readonly int[] GiftPool = MapChestRewardRandomizer.Pools[4];
    internal const byte OwlFeather = 20;

    internal static bool CanRandomizeRow(int row) => row is not (0 or 1 or 35 or 37 or 42);

    public PresentDataDocument Transform(PresentDataDocument source, int seed)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!format.ValidateGiftPreferences(source).IsValid) throw new InvalidOperationException("Validated gift preferences are required.");

        var bytes = (byte[])source.Bytes.Clone();
        var table = new ExpandableDataFormat().ReadTable(bytes, PresentDataFormat.GiftPreferenceTableIndex);
        var random = RandomStreams.Create(seed, "monastery.gift-preferences");
        foreach (var character in Enumerable.Range(0, 45).Where(CanRandomizeRow))
        {
            var position = checked((int)table.EntriesOffset + character * 17);
            var selected = new HashSet<int> { OwlFeather };
            var dislikes = SelectUnique(random.Next(2, 4));
            var likes = SelectUnique(random.Next(3, 7));

            bytes[position] = likes[0];
            for (var slot = 0; slot < 3; slot++) bytes[position + 4 + slot] = slot < dislikes.Length ? dislikes[slot] : byte.MaxValue;
            for (var slot = 1; slot < 6; slot++) bytes[position + 6 + slot] = slot < likes.Length ? likes[slot] : byte.MaxValue;

            byte[] SelectUnique(int count)
            {
                var result = new byte[count];
                for (var index = 0; index < count; index++)
                {
                    int gift;
                    do { gift = GiftPool[random.Next(GiftPool.Length)]; } while (!selected.Add(gift));
                    result[index] = (byte)gift;
                }
                return result;
            }
        }
        return source with { Bytes = bytes };
    }
}
