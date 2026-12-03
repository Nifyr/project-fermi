namespace Fe3hRandomizer.Application;

/// <summary>Guards the patch-layer export contract: base archive DATA1.bin is never an output artifact.</summary>
public static class PatchOutputPolicy
{
    public static void EnsureAllowedRelativePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
            throw new InvalidOperationException("Patch payload paths must be non-empty relative paths.");

        var segments = relativePath.Replace('\\', '/').Split('/', StringSplitOptions.None);
        if (segments.Any(segment => string.IsNullOrWhiteSpace(segment) || segment is "." or ".." || segment.IndexOf(':') >= 0))
            throw new InvalidOperationException("Patch payload paths must remain inside the export directory.");

        var fileName = Path.GetFileName(relativePath);
        if (string.Equals(fileName, "DATA0.bin", StringComparison.OrdinalIgnoreCase) || string.Equals(fileName, "DATA1.bin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("DATA0.bin and DATA1.bin are base archives and must never be exported. Emit patch-layer replacements through INFO metadata instead.");
    }
}
