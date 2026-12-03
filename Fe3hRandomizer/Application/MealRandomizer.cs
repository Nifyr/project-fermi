using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes meal rewards and diner preferences using the legacy fixed defaults.</summary>
public sealed class MealRandomizer
{
    // Legacy sameFunctionItems defaults: meal ingredients remain fish, crops, meats,
    // or tea leaves rather than being drawn from the entire misc-item catalog.
    private static readonly int[][] IngredientPools =
    [
        [96, 97, 98, 99, 100, 101, 102, 104, 106, 107, 108, 109, 110, 111, 112],
        [132, 133, 134, 135, 136, 137, 138, 139, 140, 141, 142, 143, 144, 145, 146, 147, 148, 149, 150, 151],
        [160, 164, 167, 168, 169],
        [192, 193, 194, 195, 196, 197, 198, 199, 200, 201, 202, 203, 204, 205, 206, 207, 208, 209, 210, 211, 212]
    ];
    private static readonly int[] DefaultIngredientTypes = [96, 133, 160];
    public LobbyActivityDocument Transform(LobbyActivityDocument source, int seed) => Transform(source, seed, MealRandomization.All);

    public LobbyActivityDocument Transform(LobbyActivityDocument source, int seed, MealRandomization options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.AnyEnabled) return source;
        if (!new LobbyActivityFormat().ValidateMealTables(source).IsValid) throw new InvalidOperationException("Validated meal tables are required.");
        var bytes = (byte[])source.Bytes.Clone();
        var expandable = new ExpandableDataFormat();
        if (options.Rewards)
        {
            var random = RandomStreams.Create(seed, "monastery.meal-rewards");
            var meals = expandable.ReadTable(bytes, LobbyActivityFormat.MealTableIndex);
            for (uint index = 0; index < meals.EntryCount; index++)
            {
                var position = (int)meals.EntriesOffset + ((int)index * 18); if (bytes[position + 8] == byte.MaxValue) continue;
                var count = random.Next(100) < 5 ? 1 : random.Next(2, 4);
                for (var item = 0; item < 3; item++)
                {
                    var itemPosition = position + (item * 2);
                    if (item >= count)
                    {
                        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(itemPosition), 0);
                        continue;
                    }
                    var original = BinaryPrimitives.ReadUInt16LittleEndian(source.Bytes.AsSpan(itemPosition));
                    if (original == 0) original = (ushort)DefaultIngredientTypes[random.Next(DefaultIngredientTypes.Length)];
                    var pool = IngredientPools.FirstOrDefault(candidate => candidate.Contains(original));
                    // Valid dump ingredients always have a known function group. Retain an
                    // unrecognized value rather than manufacturing an incompatible item.
                    var replacement = pool is null ? original : (ushort)pool[random.Next(pool.Length)];
                    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(itemPosition), replacement);
                }
                bytes[position + 10] = (byte)random.Next(6);
                bytes[position + 14] = (byte)(count == 1 ? 3 : 1);
                bytes[position + 15] = (byte)(count >= 2 ? 1 : 0);
                bytes[position + 16] = (byte)(count == 3 ? 1 : 0);
            }
        }
        if (options.Preferences)
        {
            var random = RandomStreams.Create(seed, "monastery.meal-preferences");
            var preferences = expandable.ReadTable(bytes, LobbyActivityFormat.MealPreferenceTableIndex);
            for (uint index = 0; index < preferences.EntryCount; index++)
            {
                var position = (int)preferences.EntriesOffset + ((int)index * 45);
                var dislikes = random.Next(3, 19);
                var likes = random.Next(2, 23);
                var values = bytes.AsSpan(position, (int)preferences.EntryLength);
                values[..dislikes].Fill(byte.MaxValue);
                values.Slice(dislikes, likes).Fill(1);
                values[(dislikes + likes)..].Clear();
                RandomStreams.Shuffle(random, values);
            }
        }
        return source with { Bytes = bytes };
    }
}

public sealed record MealRandomization(bool Rewards, bool Preferences)
{
    public bool AnyEnabled => Rewards || Preferences;
    public static MealRandomization All { get; } = new(true, true);
}
