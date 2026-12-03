using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Resolves a known logical file by DATA0 index, preferring an INFO0 patch replacement over DATA1.</summary>
public sealed class GameFileLoader(Data0Format data0Format, PatchReplacementResolver replacementResolver)
{
    /// <summary>Loads an INFO0 replacement payload by its stable DATA0 identity.</summary>
    public async Task<byte[]> LoadPatchReplacementAsync(PatchReplacementEntry replacement, PatchMetadataStatus patchMetadata, string romfsDirectory, ReadOnlyMemory<byte> data0, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        ArgumentNullException.ThrowIfNull(patchMetadata);
        if (!patchMetadata.Validation.IsValid) throw new InvalidOperationException("Validated patch metadata is required.");
        var matchingEntries = patchMetadata.Replacements.Where(entry => entry.Data0EntryIndex == replacement.Data0EntryIndex).ToArray();
        if (matchingEntries.Length != 1 || !string.Equals(matchingEntries[0].RomPath, replacement.RomPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"INFO0 replacement identity {replacement.Data0EntryIndex} is ambiguous or unavailable.");
        replacementResolver.Resolve(replacement, data0.Span);
        var path = PatchRomPath.Parse(replacement.RomPath).ResolveSource(romfsDirectory);
        if (!File.Exists(path)) throw new FileNotFoundException($"INFO0 replacement payload was not found for DATA0 index {replacement.Data0EntryIndex}.", path);
        return await File.ReadAllBytesAsync(path, cancellationToken);
    }

    public async Task<ResolvedGameFile> LoadAsync(GameFileDescriptor descriptor, PatchMetadataStatus patchMetadata, string romfsDirectory, ReadOnlyMemory<byte> data0, string data1Path, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(patchMetadata);
        ArgumentException.ThrowIfNullOrWhiteSpace(romfsDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(data1Path);
        if (!patchMetadata.Validation.IsValid) throw new InvalidOperationException("Validated patch metadata is required.");
        if (!data0Format.ValidateLength(data0.Length).IsValid) throw new InvalidDataException("DATA0.bin has an invalid entry length.");

        var replacements = patchMetadata.Replacements.Where(entry => entry.Data0EntryIndex == descriptor.Data0Index).ToArray();
        if (replacements.Length > 1) throw new InvalidDataException($"INFO0 contains multiple replacements for DATA0 index {descriptor.Data0Index}.");
        if (replacements.Length == 1)
        {
            var replacement = replacements[0];
            replacementResolver.Resolve(replacement, data0.Span);
            var path = PatchRomPath.Parse(replacement.RomPath).ResolveSource(romfsDirectory);
            if (!File.Exists(path)) throw new FileNotFoundException($"INFO0 replacement payload was not found for DATA0 index {descriptor.Data0Index}.", path);
            return new(descriptor, GameFileSource.PatchReplacement, await File.ReadAllBytesAsync(path, cancellationToken), path);
        }

        var entryCount = (ulong)(data0.Length / Data0Format.EntryLength);
        if (descriptor.Data0Index >= entryCount) throw new InvalidDataException($"DATA0 index {descriptor.Data0Index} is outside DATA0.bin.");
        var offset = checked((int)(descriptor.Data0Index * Data0Format.EntryLength));
        var entry = data0Format.ReadEntry(data0.Span.Slice(offset, Data0Format.EntryLength));
        await using var stream = new FileStream(data1Path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
        var bytes = await Data1ArchiveReader.ReadAsync(stream, entry, descriptor.Data0Index, cancellationToken);
        return new(descriptor, GameFileSource.BaseArchive, bytes, $"DATA1.bin @ 0x{entry.Data1Offset:X}");
    }
}
