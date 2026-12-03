using Fe3hRandomizer.Application;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class ExportWriteSetTests
{
    [Fact]
    public async Task FailedManifestPublicationOnlyRemovesFilesWrittenByThatAttempt()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-export-test-");
        try
        {
            var payload = Path.Combine(root.FullName, "payload.bin");
            var manifest = Path.Combine(root.FullName, "fe3h-randomizer-manifest.json");
            await Assert.ThrowsAnyAsync<IOException>(() => ExportWriteSet.RunAsync(async writes =>
            {
                await writes.WriteNewAsync(payload, [1, 2, 3], CancellationToken.None);
                await writes.WriteNewAsync(manifest, async (stream, token) =>
                {
                    await stream.WriteAsync(new byte[] { 4 }, token);
                    // Simulate another export winning the race after the temporary write starts.
                    await File.WriteAllTextAsync(manifest, "competing export", token);
                }, CancellationToken.None);
                return writes.Paths;
            }));

            Assert.False(File.Exists(payload));
            Assert.Equal("competing export", await File.ReadAllTextAsync(manifest));
            Assert.Single(root.GetFiles());
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
