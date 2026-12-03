using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Read-only bridge between an INFO0 replacement entry and its DATA0 base-archive metadata.</summary>
public sealed class PatchReplacementResolver(Data0Format data0Format)
{
    public PatchReplacementEntry FindByRomPath(IEnumerable<PatchReplacementEntry> entries, string romPath)
    {
        var matches = entries.Where(entry => string.Equals(entry.RomPath, romPath, StringComparison.OrdinalIgnoreCase)).ToArray();
        return matches.Length == 1 ? matches[0] : throw new InvalidDataException(matches.Length == 0 ? $"INFO0 does not contain replacement metadata for '{romPath}'." : $"INFO0 contains multiple replacement entries for '{romPath}'.");
    }

    public PatchReplacementEntry FindByData0Index(IEnumerable<PatchReplacementEntry> entries, ulong data0EntryIndex)
    {
        var matches = entries.Where(entry => entry.Data0EntryIndex == data0EntryIndex).ToArray();
        return matches.Length == 1 ? matches[0] : throw new InvalidDataException(matches.Length == 0 ? $"INFO0 does not contain replacement metadata for DATA0 index {data0EntryIndex}." : $"INFO0 contains multiple replacement entries for DATA0 index {data0EntryIndex}.");
    }

    public Data0Entry Resolve(PatchReplacementEntry replacement, ReadOnlySpan<byte> data0)
    {
        if (data0.Length % Data0Format.EntryLength != 0) throw new InvalidDataException("DATA0.bin has an invalid entry length.");
        var entryCount = (ulong)(data0.Length / Data0Format.EntryLength);
        if (replacement.Data0EntryIndex >= entryCount) throw new InvalidDataException("INFO0 references a DATA0 entry outside the base archive metadata.");
        var offset = checked((int)(replacement.Data0EntryIndex * Data0Format.EntryLength));
        // INFO0 describes the logical replacement payload while DATA0 describes packed DATA1 storage.
        // Their sizes legitimately differ in the supported dump, so DATA0 is used only to validate the index.
        return data0Format.ReadEntry(data0.Slice(offset, Data0Format.EntryLength));
    }
}
