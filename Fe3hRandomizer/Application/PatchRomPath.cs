using System.Diagnostics.CodeAnalysis;

namespace Fe3hRandomizer.Application;

internal sealed class PatchRomPath
{
    private PatchRomPath(string patchDirectory, string relativePath)
    {
        PatchDirectory = patchDirectory;
        RelativePath = relativePath;
    }

    public string PatchDirectory { get; }
    public string RelativePath { get; }
    public bool IsPatch4 => PatchDirectory.Equals("patch4", StringComparison.OrdinalIgnoreCase);

    public string ResolveSource(string romfsDirectory) =>
        Path.Combine(romfsDirectory, PatchDirectory, RelativePath.Replace('/', Path.DirectorySeparatorChar));

    public static PatchRomPath Parse(string romPath)
    {
        if (TryParse(romPath, out var path)) return path;
        throw new InvalidDataException($"Invalid patch payload path: '{romPath}'. Expected rom:/patch1 through rom:/patch4 followed by a relative file path.");
    }

    public static bool TryParse(string? romPath, [NotNullWhen(true)] out PatchRomPath? path)
    {
        path = null;
        const string prefix = "rom:/";
        if (romPath is null || !romPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        var components = romPath[prefix.Length..].Split('/', StringSplitOptions.None);
        var patchDirectory = components[0];
        if (components.Length < 2 || patchDirectory.Length != 6 ||
            !patchDirectory.StartsWith("patch", StringComparison.OrdinalIgnoreCase) || patchDirectory[5] is < '1' or > '4')
            return false;
        if (components.Skip(1).Any(segment => string.IsNullOrWhiteSpace(segment) || segment is "." or ".." || segment.IndexOfAny(['\\', ':']) >= 0))
            return false;

        path = new(patchDirectory, string.Join('/', components, 1, components.Length - 1));
        return true;
    }
}
