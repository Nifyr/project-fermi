using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;
public sealed class PatchMetadataMerger
{
    /// <summary>
    /// Merges INFO0 entries by their stable DATA0 index and preserves the game's ascending index order.
    /// Distinct indices can resolve to the same path.
    /// </summary>
    public IReadOnlyList<PatchReplacementEntry> MergeReplacements(IEnumerable<PatchReplacementEntry> existing, IEnumerable<PatchReplacementEntry> updates) =>
        existing.Concat(updates)
            .GroupBy(entry => entry.Data0EntryIndex)
            .OrderBy(group => group.Key)
            .Select(group => group.Last())
            .ToArray();
    public IReadOnlyList<PatchAdditionEntry> MergeAdditions(IEnumerable<PatchAdditionEntry> existing, IEnumerable<PatchAdditionEntry> additions) => existing.Concat(additions).GroupBy(entry => entry.RomPath, StringComparer.OrdinalIgnoreCase).Select(group => group.First()).ToArray();
}
