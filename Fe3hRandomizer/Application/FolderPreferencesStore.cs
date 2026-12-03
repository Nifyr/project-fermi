using System.Diagnostics;
using System.Text.Json;

namespace Fe3hRandomizer.Application;

public sealed record FolderPreferences(string DumpFolder = "", string ExportFolder = "");

public sealed class FolderPreferencesStore(string path)
{
    public FolderPreferences Load()
    {
        try
        {
            return JsonSerializer.Deserialize<FolderPreferences>(File.ReadAllText(path)) ?? new();
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning("Could not read saved folder preferences: {0}", exception.Message);
            return new();
        }
    }

    public void Save(FolderPreferences preferences)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var temporaryPath = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(temporaryPath, JsonSerializer.Serialize(preferences));
                File.Move(temporaryPath, path, overwrite: true);
            }
            finally
            {
                File.Delete(temporaryPath);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("Could not save folder preferences: {0}", exception.Message);
        }
    }
}
