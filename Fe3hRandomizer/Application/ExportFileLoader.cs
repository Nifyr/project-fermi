using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Loads export inputs against one lazily read DATA0 directory.</summary>
internal sealed class ExportFileLoader(GameFileLoader loader, GameFileCatalog catalog, string romfsDirectory,
    PatchMetadataStatus metadata, CancellationToken cancellationToken)
{
    private Task<byte[]>? _data0;

    public PatchMetadataStatus Metadata => metadata;
    public string Data1Path { get; } = Path.Combine(romfsDirectory, "DATA1.bin");

    public Task<byte[]> ReadData0Async() =>
        _data0 ??= File.ReadAllBytesAsync(Path.Combine(romfsDirectory, "DATA0.bin"), cancellationToken);

    public Task<ResolvedGameFile> LoadAsync(GameFileId id) => LoadAsync(catalog.Get(id));

    public async Task<ResolvedGameFile> LoadAsync(GameFileDescriptor descriptor) =>
        await loader.LoadAsync(descriptor, metadata, romfsDirectory, await ReadData0Async(), Data1Path, cancellationToken);

    public async Task<IReadOnlyList<PatchFileReplacement>> KeepChangedAsync(IReadOnlyList<PatchFileReplacement> candidates)
    {
        var changed = new List<PatchFileReplacement>();
        foreach (var candidate in candidates)
        {
            var descriptor = new GameFileDescriptor(default, candidate.Data0EntryIndex, string.Empty);
            var original = await LoadAsync(descriptor);
            if (!candidate.Bytes.AsSpan().SequenceEqual(original.Bytes)) changed.Add(candidate);
        }
        return changed;
    }

    public async Task<ArchiveTextOverlayRandomizer.Archive> LoadArchiveTextAsync() =>
        await ArchiveTextOverlayRandomizer.LoadAsync(await ReadData0Async(), Data1Path, cancellationToken, metadata, romfsDirectory);
}
