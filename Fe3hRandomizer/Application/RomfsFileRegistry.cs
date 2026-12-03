using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;

public sealed record RomfsLocatedFile(string RelativePath, string FullPath);

/// <summary>Single source of truth for files the application knows how to validate and export.</summary>
public sealed class RomfsFileRegistry
{
    public ValidationResult FindRequiredFiles(string romfsRoot, out RomfsLocatedFile? personData, out RomfsLocatedFile? classData)
    {
        personData = FindOne(romfsRoot, PersonDataDocument.ExpectedFileName, out var personDiagnostic);
        classData = FindOne(romfsRoot, ClassDataDocument.ExpectedFileName, out var classDiagnostic);
        return new([.. new[] { personDiagnostic, classDiagnostic }.OfType<Diagnostic>()]);
    }

    /// <summary>Finds a known optional format, reporting duplicates as a diagnostic rather than selecting arbitrarily.</summary>
    public ValidationResult FindOptionalFile(string romfsRoot, string fileName, out RomfsLocatedFile? locatedFile)
    {
        locatedFile = FindOne(romfsRoot, fileName, out var diagnostic, required: false);
        return new(diagnostic is null ? [] : [diagnostic]);
    }

    private static RomfsLocatedFile? FindOne(string root, string fileName, out Diagnostic? diagnostic, bool required = true)
    {
        var matches = Directory.EnumerateFiles(root, fileName, SearchOption.AllDirectories).ToArray();
        if (matches.Length != 1)
        {
            diagnostic = matches.Length == 0 && !required ? null : new(DiagnosticSeverity.Error, "ROMFS001", matches.Length == 0 ? $"Required '{fileName}' was not found below the romfs root." : $"Found {matches.Length} copies of required '{fileName}'. Select a single-version romfs root.");
            return null;
        }
        diagnostic = null;
        return new(Path.GetRelativePath(root, matches[0]), matches[0]);
    }
}
