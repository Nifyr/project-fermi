using System.Security.Cryptography;
using System.Text.Json;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;

public sealed class ExportVerifier
{
    public Task<ValidationResult> VerifyAsync(string outputDirectory, CancellationToken cancellationToken = default) =>
        VerifyAsync(outputDirectory, cancellationToken, sourceRomfsDirectory: null);

    internal async Task<ValidationResult> VerifyAsync(string outputDirectory, CancellationToken cancellationToken, string? sourceRomfsDirectory)
    {
        var manifestPath = Path.Combine(outputDirectory, "fe3h-randomizer-manifest.json");
        if (!File.Exists(manifestPath)) return new([new(DiagnosticSeverity.Error, "EXPORT001", "The export manifest was not found.")]);
        ExportManifest? manifest;
        try { manifest = JsonSerializer.Deserialize<ExportManifest>(await File.ReadAllTextAsync(manifestPath, cancellationToken), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        { return new([new(DiagnosticSeverity.Error, "EXPORT002", $"The export manifest could not be read: {exception.Message}")]); }
        if (manifest is null) return new([new(DiagnosticSeverity.Error, "EXPORT002", "The export manifest could not be read.")]);
        var diagnostics = new List<Diagnostic>();
        var outputRoot = Path.GetFullPath(outputDirectory);
        if (manifest.SchemaVersion is < 1 or > RandomizerProfile.CurrentSchemaVersion)
            diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT014", $"The manifest schema version {manifest.SchemaVersion} is unsupported."));
        if (!string.Equals(manifest.ManifestFileName, Path.GetFileName(manifestPath), StringComparison.Ordinal))
            diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT015", "The manifest's declared file name is invalid."));
        if (manifest.WrittenFiles is null)
            diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT016", "The manifest does not contain a written-files list."));
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in manifest.WrittenFiles ?? [])
        {
            if (!seenPaths.Add(file.RelativePath ?? string.Empty))
            {
                diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT017", $"Manifest lists the same output more than once: {file.RelativePath}"));
                continue;
            }
            if (!TryResolveOutputPath(outputRoot, file.RelativePath, out var path))
            {
                diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT005", $"Manifest file path escapes the export folder: {file.RelativePath}"));
                continue;
            }
            if (file.Length < 0 || !IsSha256(file.Sha256))
            {
                diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT018", $"Manifest file metadata is invalid: {file.RelativePath}"));
                continue;
            }
            if (!File.Exists(path)) { diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT003", $"Manifest file is missing: {file.RelativePath}")); continue; }
            var info = new FileInfo(path);
            await using var stream = File.OpenRead(path);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken));
            if (info.Length != file.Length || !string.Equals(hash, file.Sha256, StringComparison.OrdinalIgnoreCase)) diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT004", $"Manifest hash mismatch: {file.RelativePath}"));
        }
        var romfsRoot = Path.Combine(outputRoot, "romfs");
        var patchRoot = Directory.Exists(romfsRoot) ? romfsRoot : outputRoot;
        await VerifyPatchLayerAsync(patchRoot, sourceRomfsDirectory, diagnostics, cancellationToken);
        return new(diagnostics);
    }

    private static async Task VerifyPatchLayerAsync(string outputRoot, string? sourceRomfsDirectory, ICollection<Diagnostic> diagnostics, CancellationToken cancellationToken)
    {
        var patchDirectory = Path.Combine(outputRoot, "patch4");
        try
        {
            var format = new PatchInfoFormat();
            var info0 = await ReadMetadataAsync("INFO0.bin");
            var info1 = await ReadMetadataAsync("INFO1.bin");
            var info2 = await ReadMetadataAsync("INFO2.bin");
            if (info2 is not null)
            {
                var header = format.ReadHeader(info2);
                if (header.ReplacementEntryCount < 0 || header.AdditionEntryCount < 0 ||
                    (info0 is not null && info0.Length / PatchInfoFormat.Info0EntryLength != header.ReplacementEntryCount) ||
                    (info1 is not null && info1.Length / PatchInfoFormat.Info1EntryLength != header.AdditionEntryCount))
                {
                    diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT007", "Patch metadata entry counts do not match INFO0.bin and INFO1.bin lengths."));
                    return;
                }
            }
            var replacements = info0 is null ? [] : format.ReadReplacementEntries(info0);
            var duplicateIndexes = replacements.GroupBy(entry => entry.Data0EntryIndex).Where(group => group.Count() > 1).ToArray();
            foreach (var duplicate in duplicateIndexes)
                diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT008", $"Exported INFO0 contains multiple replacements for DATA0 index {duplicate.Key}."));
            for (var index = 1; index < replacements.Count; index++)
            {
                var previous = replacements[index - 1].Data0EntryIndex;
                var current = replacements[index].Data0EntryIndex;
                if (current >= previous) continue;
                diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT019", $"INFO0 DATA0 indices must be in ascending order. Index {current} follows {previous}."));
                break;
            }
            foreach (var entry in replacements)
                VerifyPayload(outputRoot, entry.RomPath, diagnostics, (ulong)entry.StoredSize,
                    entry.CompressionFlag == 0 ? (ulong)entry.UncompressedSize : null);
            foreach (var entry in info1 is null ? [] : format.ReadAdditionEntries(info1))
                VerifyPayload(outputRoot, entry.RomPath, diagnostics,
                    entry.HasEmptyHeader ? null : entry.HeaderValue8,
                    entry.HeaderValue16 == 0 ? entry.HeaderValue0 : null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentOutOfRangeException)
        {
            diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT009", $"Patch metadata could not be verified: {exception.Message}"));
        }

        async Task<byte[]?> ReadMetadataAsync(string fileName)
        {
            var path = Path.Combine(patchDirectory, fileName);
            if (File.Exists(path)) return await File.ReadAllBytesAsync(path, cancellationToken);
            return sourceRomfsDirectory is null ? null
                : await File.ReadAllBytesAsync(Path.Combine(sourceRomfsDirectory, "patch4", fileName), cancellationToken);
        }
    }

    private static void VerifyPayload(string outputRoot, string romPath, ICollection<Diagnostic> diagnostics,
        ulong? storedSize, ulong? uncompressedSize)
    {
        if (!PatchRomPath.TryParse(romPath, out var patchPath))
        {
            diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT010", $"Patch metadata path is not a safe ROM payload path: {romPath}"));
            return;
        }
        var relativePath = patchPath.RelativePath.Replace('/', Path.DirectorySeparatorChar);
        try { PatchOutputPolicy.EnsureAllowedRelativePath(relativePath); }
        catch (InvalidOperationException exception)
        {
            diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT011", exception.Message));
            return;
        }
        // The manifest checks files supplied by the mod. Inherited payloads resolve through LayeredFS.
        var payloadPath = patchPath.ResolveSource(outputRoot);
        if (storedSize is null || !File.Exists(payloadPath)) return;
        if ((ulong)new FileInfo(payloadPath).Length != storedSize || (uncompressedSize is not null && uncompressedSize != storedSize))
            diagnostics.Add(new(DiagnosticSeverity.Error, "EXPORT013", $"Patch metadata length does not match its payload: {romPath}"));
    }

    private static bool TryResolveOutputPath(string outputRoot, string? relativePath, out string path)
    {
        path = string.Empty;
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath)) return false;
        var components = relativePath.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.None);
        if (components.Any(component => string.IsNullOrWhiteSpace(component) || component is "." or ".." || component.Contains(':'))) return false;
        var candidate = Path.GetFullPath(Path.Combine(outputRoot, relativePath));
        if (!candidate.StartsWith(outputRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return false;
        path = candidate;
        return true;
    }

    private static bool IsSha256(string? hash) => hash is { Length: 64 } && hash.All(character => character is >= '0' and <= '9' or >= 'A' and <= 'F' or >= 'a' and <= 'f');
}
