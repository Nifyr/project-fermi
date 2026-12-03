using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;
public sealed class PatchMetadataWorkspace(PatchInfoFormat format, Data0Format data0Format, PatchReplacementResolver resolver)
{
    public async Task<PatchMetadataStatus> LoadAsync(string patchDirectory, CancellationToken cancellationToken = default)
    {
        var info0Path = Path.Combine(patchDirectory, "INFO0.bin"); var info1Path = Path.Combine(patchDirectory, "INFO1.bin"); var info2Path = Path.Combine(patchDirectory, "INFO2.bin");
        if (!File.Exists(info0Path) || !File.Exists(info1Path) || !File.Exists(info2Path)) return new([], [], new([new(DiagnosticSeverity.Error, "PATCHMETA001", "patch4 INFO0.bin, INFO1.bin, and INFO2.bin are all required for patch metadata export.")]));
        try
        {
            var info0 = await File.ReadAllBytesAsync(info0Path, cancellationToken); var info1 = await File.ReadAllBytesAsync(info1Path, cancellationToken); var header = format.ReadHeader(await File.ReadAllBytesAsync(info2Path, cancellationToken));
            var validation = format.Validate(header, info0.Length, info1.Length);
            if (!validation.IsValid) return new([], [], validation);
            var replacements = format.ReadReplacementEntries(info0);
            var additions = format.ReadAdditionEntries(info1);
            var data0Path = Path.Combine(Directory.GetParent(patchDirectory)?.FullName ?? patchDirectory, "DATA0.bin");
            if (!File.Exists(data0Path)) return new([], [], new([new(DiagnosticSeverity.Error, "PATCHMETA002", "DATA0.bin is required to validate INFO0 replacement references.")]));
            var data0 = await File.ReadAllBytesAsync(data0Path, cancellationToken);
            var data0Validation = data0Format.ValidateLength(data0.Length);
            if (!data0Validation.IsValid) return new([], [], data0Validation);
            var diagnostics = new List<Diagnostic>();
            foreach (var group in replacements.GroupBy(replacement => replacement.Data0EntryIndex).Where(group => group.Count() > 1))
                diagnostics.Add(new(DiagnosticSeverity.Error, "PATCHMETA005", $"INFO0 contains {group.Count()} replacements for DATA0 index {group.Key}."));
            foreach (var group in replacements.GroupBy(replacement => replacement.RomPath, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
                diagnostics.Add(new(DiagnosticSeverity.Warning, "PATCHMETA006", $"INFO0 contains {group.Count()} replacements for '{group.Key}'. The shared path is allowed because entries have distinct DATA0 indices."));
            foreach (var replacement in replacements)
            {
                try { resolver.Resolve(replacement, data0); }
                catch (InvalidDataException exception) { diagnostics.Add(new(DiagnosticSeverity.Error, "PATCHMETA003", $"INFO0 entry '{replacement.RomPath}' is incompatible with DATA0.bin: {exception.Message}")); }
            }
            return new(replacements, additions, new(diagnostics));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return new([], [], new([new(DiagnosticSeverity.Error, "PATCHMETA004", $"Patch metadata could not be read: {exception.Message}")]));
        }
    }
}
public sealed record PatchMetadataStatus(IReadOnlyList<PatchReplacementEntry> Replacements, IReadOnlyList<PatchAdditionEntry> Additions, ValidationResult Validation);
