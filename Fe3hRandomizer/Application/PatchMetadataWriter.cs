namespace Fe3hRandomizer.Application;
public sealed class PatchMetadataWriter
{
    public Task<IReadOnlyList<string>> WriteNewAsync(PatchMetadata metadata, string patchDirectory, CancellationToken cancellationToken = default) =>
        ExportWriteSet.RunAsync<IReadOnlyList<string>>(async writes =>
        {
            await WriteNewAsync(metadata, patchDirectory, writes, cancellationToken);
            return writes.Paths.ToArray();
        });

    internal async Task WriteNewAsync(PatchMetadata metadata, string patchDirectory, ExportWriteSet writes, CancellationToken cancellationToken,
        bool includeInfo0 = true, bool includeInfo1 = true, bool includeInfo2 = true)
    {
        var targets = PrepareTargets(patchDirectory);
        if (includeInfo0) await writes.WriteNewAsync(targets[0], metadata.Info0, cancellationToken);
        if (includeInfo1) await writes.WriteNewAsync(targets[1], metadata.Info1, cancellationToken);
        if (includeInfo2) await writes.WriteNewAsync(targets[2], metadata.Info2, cancellationToken);
    }
    public string[] PrepareTargets(string patchDirectory)
    {
        var targets = new[] { Path.Combine(patchDirectory, "INFO0.bin"), Path.Combine(patchDirectory, "INFO1.bin"), Path.Combine(patchDirectory, "INFO2.bin") };
        if (targets.Any(File.Exists)) throw new IOException("Refusing to overwrite existing patch metadata. Choose another output folder.");
        return targets;
    }
}
