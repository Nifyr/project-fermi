namespace Fe3hRandomizer.Application;

/// <summary>Tracks published files owned by one export attempt.</summary>
internal sealed class ExportWriteSet
{
    private readonly List<string> _paths = [];
    public IReadOnlyList<string> Paths => _paths;

    public async Task WriteNewAsync(string path, Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken)
    {
        await AtomicFileWriter.WriteNewAsync(path, write, cancellationToken);
        RecordPublished(path);
    }

    public Task WriteNewAsync(string path, byte[] bytes, CancellationToken cancellationToken) =>
        WriteNewAsync(path, async (stream, token) => await stream.WriteAsync(bytes, token), cancellationToken);

    public void RecordPublished(string path) => _paths.Add(path);

    public static async Task<T> RunAsync<T>(Func<ExportWriteSet, Task<T>> export)
    {
        var writes = new ExportWriteSet();
        try
        {
            return await export(writes);
        }
        catch (Exception failure)
        {
            List<Exception> cleanupFailures = [];
            for (var index = writes._paths.Count - 1; index >= 0; index--)
            {
                try { File.Delete(writes._paths[index]); }
                catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
                {
                    cleanupFailures.Add(cleanup);
                }
            }
            if (cleanupFailures.Count > 0) failure.Data["ExportCleanupFailures"] = cleanupFailures.ToArray();
            throw;
        }
    }
}
