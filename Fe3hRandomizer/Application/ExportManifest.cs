using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;

public sealed record ExportManifest(int SchemaVersion, DateTimeOffset ExportedAtUtc, RandomizerProfile Profile, IReadOnlyList<ExportedFile> WrittenFiles, string ManifestFileName)
{
    public int? RngVersion { get; init; }
}
public sealed record ExportedFile(string RelativePath, long Length, string Sha256);
