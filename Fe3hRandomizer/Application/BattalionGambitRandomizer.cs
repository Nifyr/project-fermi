using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Assigns each battalion a gambit from the legacy pool.</summary>
public sealed class BattalionGambitRandomizer(ItemDataFormat format)
{
    private static readonly byte[] Candidates = Enumerable.Range(0, 40)
        .Where(id => id is not (18 or 20 or 23)).Select(id => (byte)id).ToArray();

    public ItemDataDocument Transform(ItemDataDocument source, int seed)
    {
        if (!format.ValidateBattalionTable(source).IsValid) throw new InvalidOperationException("A valid battalion table is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(seed, "battalion.gambits");
        for (var index = 0; index < ItemDataLayout.BattalionRecordCount; index++)
            bytes[ItemDataLayout.BattalionPosition(index, 39)] = Candidates[random.Next(Candidates.Length)];
        return source with { Bytes = bytes };
    }
}
