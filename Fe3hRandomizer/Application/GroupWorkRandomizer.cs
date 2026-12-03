using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Characterized group-task randomizations using the legacy fixed defaults.</summary>
public sealed class GroupWorkRandomizer(GroupWorkDataFormat format)
{
    public GroupWorkDataDocument Transform(GroupWorkDataDocument source, int seed)
        => Transform(source, seed, GroupWorkRandomization.All);

    public GroupWorkDataDocument Transform(GroupWorkDataDocument source, int seed, GroupWorkRandomization options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.AnyEnabled) return source;
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("Validated group-work data is required.");

        var bytes = (byte[])source.Bytes.Clone();
        var expandable = new ExpandableDataFormat();
        var goldRandom = RandomStreams.Create(seed, "monastery.group-work-gold");
        var itemRandom = RandomStreams.Create(seed, "monastery.group-work-items");
        var proficiencyRandom = RandomStreams.Create(seed, "monastery.group-work-proficiencies");
        var rewards = expandable.ReadTable(bytes, 0);
        Span<byte> skills = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
        if (options.Skills) RandomStreams.Shuffle(RandomStreams.Create(seed, "monastery.group-work-skills"), skills);
        var nextSkill = 0;

        foreach (var index in Enumerable.Range(0, (int)rewards.EntryCount))
        {
            var position = (int)rewards.EntriesOffset + (index * 10);
            if (bytes[position + 4] == byte.MaxValue) continue;
            if (options.Gold)
            {
                var good = (ushort)(goldRandom.Next(5, 16) * 50);
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position), good);
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position + 2), (ushort)(good + (goldRandom.Next(5, 16) * 50)));
            }
            if (options.Skills) bytes[position + 4] = skills[nextSkill++];
            if (options.Items)
            {
                // randLocalItem(..., 3) used the legacy same-function default. The
                // shared forge material helper carries the characterized misc groups.
                bytes[position + 5] = ForgeRecipeRandomizer.RandomizeMaterial(source.Bytes[position + 5], itemRandom);
                bytes[position + 6] = ForgeRecipeRandomizer.RandomizeMaterial(source.Bytes[position + 6], itemRandom);
                bytes[position + 7] = (byte)itemRandom.Next(1, 6);
                bytes[position + 8] = (byte)(bytes[position + 7] + itemRandom.Next(5));
            }
        }

        if (options.Proficiencies)
        {
            var proficiencies = expandable.ReadTable(bytes, 2);
            foreach (var index in Enumerable.Range(0, 45))
            {
                var position = (int)proficiencies.EntriesOffset + (index * 8);
                foreach (var offset in new[] { 0, 3, 4, 6 })
                {
                    var value = proficiencyRandom.Next(100);
                    bytes[position + offset] = value < 10 ? byte.MaxValue : value < 25 ? (byte)1 : (byte)0;
                }
            }
        }
        return source with { Bytes = bytes };
    }
}

public sealed record GroupWorkRandomization(bool Gold, bool Skills, bool Items, bool Proficiencies)
{
    public bool AnyEnabled => Gold || Skills || Items || Proficiencies;
    public static GroupWorkRandomization All { get; } = new(true, true, true, true);
}
