using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes choir and cooking affinity flags using the fixed legacy distribution.</summary>
public sealed class ActivityProficiencyRandomizer(LobbyActivityFormat format)
{
    public LobbyActivityDocument Transform(LobbyActivityDocument source, int seed, bool choir, bool cooking)
    {
        if (!choir && !cooking) return source;
        if (!format.ValidateCharacterActivityTable(source).IsValid) throw new InvalidOperationException("A valid character activity table is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var table = new ExpandableDataFormat().ReadTable(bytes, LobbyActivityFormat.CharacterActivityTableIndex);
        var choirRandom = RandomStreams.Create(seed, "monastery.choir-affinity");
        var cookingRandom = RandomStreams.Create(seed, "monastery.cooking-affinity");
        for (uint index = 0; index < table.EntryCount; index++)
        {
            var position = checked((int)(table.EntriesOffset + index * table.EntryLength));
            if (choir) bytes[position + 2] = NextAffinity(choirRandom);
            if (cooking) bytes[position + 3] = NextAffinity(cookingRandom);
        }
        return source with { Bytes = bytes };
    }

    private static byte NextAffinity(Random random) => random.Next(100) switch { < 15 => byte.MaxValue, < 35 => 1, _ => 0 };
}
