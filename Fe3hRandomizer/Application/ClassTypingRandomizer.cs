using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Generates legacy typing flags and synchronizes the mount and flying capabilities.</summary>
public sealed class ClassTypingRandomizer(ClassDataFormat format)
{
    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeClassTyping) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when class typing is randomized.");
        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(profile.Seed.Value, "class.typing");
        foreach (var record in LegacyClassDefaults.RecordsForEdits(format.Describe(source)))
        {
            var group = LegacyClassDefaults.Group(record);
            if (group < 0) continue;
            var count = group switch
            {
                0 => random.Next(4) switch { < 2 => 2, 2 => 3, _ => 1 },
                5 when random.Next(5) == 0 => 2,
                _ => 1
            };
            var flags = group == 0 && random.Next(2) == 0 ? 1 << 5 : 0;
            if (group != 0 && random.Next(2) != 0)
            {
                flags = 1;
            }
            else
            {
                var candidates = Enumerable.Range(0, 6).Where(bit => (flags & (1 << bit)) == 0).ToArray();
                RandomStreams.Shuffle(random, candidates.AsSpan());
                var remaining = flags == 0 ? count : count - 1;
                for (var i = 0; i < remaining; i++) flags |= 1 << candidates[i];
            }

            var typing = (byte)flags;
            bytes[ClassDataLayout.RecordPosition(record.Index, ClassDataLayout.TypingOffset)] = typing;
            ClassMovementTypeRandomizer.ApplyCapabilities(bytes, record.Index, typing);
        }
        return source with { Bytes = bytes };
    }
}
