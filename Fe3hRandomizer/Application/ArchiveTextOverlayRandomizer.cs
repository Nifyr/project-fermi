using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Shuffles structured archive dialogue and exports changed files as DATA0-indexed patch replacements.</summary>
public sealed class ArchiveTextOverlayRandomizer
{
    private const int AmericanStart = 9467;
    private const int EuropeanStart = 11270;
    private const int FilesPerLanguage = 1803;

    public async Task<IReadOnlyList<PatchFileReplacement>> TransformAsync(
        string data0Path, string data1Path, int seed, CancellationToken cancellationToken,
        PatchMetadataStatus? metadata = null, string? romfsDirectory = null)
    {
        var archive = await LoadAsync(data0Path, data1Path, cancellationToken, metadata, romfsDirectory);
        LegacyTextPool.Shuffle(archive.AmericanSlots, RandomStreams.Create(seed, "text.archive"));
        return archive.CreateReplacements();
    }

    internal static async Task<Archive> LoadAsync(
        string data0Path, string data1Path, CancellationToken cancellationToken,
        PatchMetadataStatus? metadata = null, string? romfsDirectory = null) =>
        await LoadAsync(await File.ReadAllBytesAsync(data0Path, cancellationToken), data1Path, cancellationToken, metadata, romfsDirectory);

    internal static async Task<Archive> LoadAsync(
        byte[] data0, string data1Path, CancellationToken cancellationToken,
        PatchMetadataStatus? metadata, string? romfsDirectory)
    {
        var format = new Data0Format();
        if (!format.ValidateLength(data0.Length).IsValid || data0.Length / Data0Format.EntryLength < EuropeanStart + FilesPerLanguage)
            throw new InvalidDataException("DATA0.bin has an invalid directory for the archive text files.");

        var loader = new GameFileLoader(format, new PatchReplacementResolver(format));
        var patched = metadata?.Replacements.ToDictionary(entry => entry.Data0EntryIndex);
        await using var stream = File.OpenRead(data1Path);
        var american = await LoadRegionAsync(AmericanStart);
        var european = await LoadRegionAsync(EuropeanStart);
        return new Archive(american, european);

        async Task<FileEntry[]> LoadRegionAsync(int start)
        {
            var files = new List<FileEntry>();
            for (var index = (ulong)start; index < (ulong)(start + FilesPerLanguage); index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var entry = format.ReadEntry(data0.AsSpan((int)index * Data0Format.EntryLength, Data0Format.EntryLength));
                byte[] bytes;
                if (patched is not null && romfsDirectory is not null && patched.TryGetValue(index, out var replacement))
                    bytes = await loader.LoadPatchReplacementAsync(replacement, metadata!, romfsDirectory, data0, cancellationToken);
                else
                {
                    if (entry.StoredLength == 0) continue;
                    bytes = await Data1ArchiveReader.ReadAsync(stream, entry, index, cancellationToken);
                }

                try { files.Add(new(index, ArchiveTextFile.Read(bytes))); }
                catch (InvalidDataException exception) { throw new InvalidDataException($"Archive text entry {index} is invalid. {exception.Message}", exception); }
            }
            return files.ToArray();
        }
    }

    internal sealed record FileEntry(ulong Index, ArchiveTextFile File);

    internal sealed class Archive(FileEntry[] american, FileEntry[] european)
    {
        public TextSlot[] AmericanSlots { get; } = EligibleSlots(american);

        public IReadOnlyList<PatchFileReplacement> CreateReplacements()
        {
            LegacyTextPool.Mirror(AmericanSlots, EligibleSlots(european));
            return BuildReplacements();
        }

        public IReadOnlyList<PatchFileReplacement> RewriteNames(Func<string, string> substitute)
        {
            // Each locale retains its own line order, wording, and eligibility.
            foreach (var slot in AmericanSlots.Concat(EligibleSlots(european)))
                slot.Text = substitute(slot.Text);
            return BuildReplacements();
        }

        private IReadOnlyList<PatchFileReplacement> BuildReplacements()
        {
            var replacements = new List<PatchFileReplacement>();
            foreach (var entry in american.Concat(european))
            {
                var bytes = entry.File.WriteChanged();
                if (bytes is null) continue;
                replacements.Add(new(entry.Index, bytes, $".fe3h-randomizer/archive-text/{entry.Index}.bin"));
            }
            return replacements;
        }

        private static TextSlot[] EligibleSlots(IEnumerable<FileEntry> files) => files.SelectMany(entry =>
            entry.File.Slots.Where(slot => entry.File.IsConversation
                ? LegacyTextPool.IsConversationTextEligible(slot.Text)
                : LegacyTextPool.IsPlainTextEligible(slot.Text))).ToArray();
    }
}
