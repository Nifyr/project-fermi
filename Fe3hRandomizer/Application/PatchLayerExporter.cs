using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;
/// <summary>Replacement bytes identified by their stable DATA0 entry index. Compressed payloads declare their decoded size.</summary>
public sealed record PatchFileReplacement(ulong Data0EntryIndex, byte[] Bytes, string? GeneratedPatchRelativePath = null)
{
    public long? CompressedPayloadDecodedSize { get; init; }
}
public sealed class PatchLayerExporter(PatchReplacementResolver resolver, PatchReplacementFactory factory, PatchMetadataBuilder builder, PatchMetadataWriter writer)
{
    /// <summary>Writes replacement payloads and merged metadata for a LayeredFS overlay.</summary>
    public Task<IReadOnlyList<string>> ExportNewAsync(PatchMetadataStatus existing, IReadOnlyList<PatchFileReplacement> replacements, string outputRoot, CancellationToken cancellationToken = default) =>
        ExportWriteSet.RunAsync<IReadOnlyList<string>>(async writes =>
        {
            await ExportNewAsync(existing, replacements, outputRoot, writes, cancellationToken);
            return writes.Paths.ToArray();
        });

    internal async Task ExportNewAsync(PatchMetadataStatus existing, IReadOnlyList<PatchFileReplacement> replacements,
        string outputRoot, ExportWriteSet writes, CancellationToken cancellationToken, bool inheritMetadata = false)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        if (!existing.Validation.IsValid) throw new InvalidOperationException("Validated source patch metadata is required.");
        if (replacements.Count == 0) return;
        var outputPatchDirectory = Path.Combine(outputRoot, "patch4");
        var updatedIndexes = replacements.Select(item => item.Data0EntryIndex).ToHashSet();
        var inheritedPaths = existing.Replacements.Where(entry => !updatedIndexes.Contains(entry.Data0EntryIndex)).Select(entry => entry.RomPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var updatedPathCounts = existing.Replacements.Where(entry => updatedIndexes.Contains(entry.Data0EntryIndex))
            .GroupBy(entry => entry.RomPath, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
        var additionsByPath = existing.Additions.ToLookup(entry => entry.RomPath, StringComparer.OrdinalIgnoreCase);
        var sourcePaths = existing.Replacements.Select(entry => entry.RomPath).Concat(additionsByPath.Select(group => group.Key))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var payloads = replacements.Select(item =>
        {
            var matches = existing.Replacements.Where(entry => entry.Data0EntryIndex == item.Data0EntryIndex).ToArray();
            if (matches.Length > 1) throw new InvalidDataException($"INFO0 contains ambiguous replacement metadata for DATA0 index {item.Data0EntryIndex}.");
            var existingReplacement = matches.SingleOrDefault();
            PatchReplacementEntry entry;
            if (existingReplacement is not null)
            {
                var romPath = existingReplacement.RomPath;
                var originalPath = PatchRomPath.Parse(romPath);
                if (inheritedPaths.Contains(romPath) || updatedPathCounts[romPath] > 1 ||
                    additionsByPath[romPath].Any(addition => !MatchesPayload(addition, existingReplacement)))
                    romPath = ReserveOverlayPath(item.Data0EntryIndex, originalPath.RelativePath);
                entry = existingReplacement with { RomPath = romPath };
            }
            else
            {
                var relativePath = item.GeneratedPatchRelativePath?.Replace(Path.DirectorySeparatorChar, '/')
                    ?? throw new InvalidDataException("A generated replacement path is required for a DATA1 overlay.");
                PatchOutputPolicy.EnsureAllowedRelativePath(relativePath);
                var romPath = $"rom:/patch4/{relativePath}";
                if (sourcePaths.Contains(romPath))
                    romPath = ReserveOverlayPath(item.Data0EntryIndex, relativePath);
                entry = new PatchReplacementEntry(item.Data0EntryIndex, 0, 0, romPath);
            }
            var path = PatchRomPath.Parse(entry.RomPath);
            PatchOutputPolicy.EnsureAllowedRelativePath(path.RelativePath);
            return (item, Entry: entry, OutputPath: path.ResolveSource(outputRoot));
        }).ToArray();
        if (payloads.GroupBy(payload => payload.item.Data0EntryIndex).Any(group => group.Count() != 1))
            throw new InvalidDataException("A patch export cannot contain multiple replacements for the same DATA0 index.");
        var paths = payloads.Select(payload => payload.OutputPath).ToArray();
        if (paths.Distinct(StringComparer.OrdinalIgnoreCase).Count() != paths.Length)
            throw new InvalidDataException("A patch export cannot write multiple replacements to the same path.");
        if (paths.Any(File.Exists)) throw new IOException("Refusing to overwrite an existing patch replacement file.");
        var updates = payloads.Select(payload => factory.Create(payload.Entry, payload.item.Bytes, payload.item.CompressedPayloadDecodedSize)).ToArray();
        var updatesByPath = updates.ToDictionary(entry => entry.RomPath, StringComparer.OrdinalIgnoreCase);
        // The game can describe one payload in both INFO0 and INFO1. Keep the sizes in sync.
        var additions = existing.Additions.Select(addition => updatesByPath.TryGetValue(addition.RomPath, out var replacement)
            ? addition with { HeaderValue0 = (ulong)replacement.UncompressedSize, HeaderValue8 = (ulong)replacement.StoredSize, HeaderValue16 = replacement.CompressionFlag }
            : addition).ToArray();
        // LayeredFS resolves untouched entries at their original paths in the game filesystem.
        var merged = new PatchMetadataMerger().MergeReplacements(existing.Replacements, updates);
        var includeInfo0 = !inheritMetadata || !merged.SequenceEqual(existing.Replacements);
        var includeInfo2 = !inheritMetadata || merged.Count != existing.Replacements.Count;
        var includeInfo1 = !inheritMetadata || !additions.SequenceEqual(existing.Additions);
        var metadata = builder.Build(merged, additions);
        writer.PrepareTargets(outputPatchDirectory);
        for (var index = 0; index < payloads.Length; index++)
            await writes.WriteNewAsync(paths[index], payloads[index].item.Bytes, cancellationToken);
        await writer.WriteNewAsync(metadata, outputPatchDirectory, writes, cancellationToken, includeInfo0, includeInfo1, includeInfo2);

        string ReserveOverlayPath(ulong index, string relativePath)
        {
            var romPath = FormattableString.Invariant($"rom:/patch4/.fe3h-randomizer/{index}/{relativePath}");
            if (sourcePaths.Contains(romPath))
                throw new InvalidDataException($"Generated replacement path conflicts with an existing patch payload: '{romPath}'.");
            return romPath;
        }
    }

    private static bool MatchesPayload(PatchAdditionEntry addition, PatchReplacementEntry replacement) =>
        addition.HeaderValue0 == (ulong)replacement.UncompressedSize && addition.HeaderValue8 == (ulong)replacement.StoredSize &&
        addition.HeaderValue16 == replacement.CompressionFlag;
}
