using Fe3hRandomizer.Application;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class FolderPreferencesStoreTests
{
    [Fact]
    public void Save_RestoresBothFoldersAndKeepsTheLatestValues()
    {
        var directory = Directory.CreateTempSubdirectory("fe3h-folders-");
        try
        {
            var path = Path.Combine(directory.FullName, "preferences", "folders.json");
            var store = new FolderPreferencesStore(path);
            Assert.Equal(new FolderPreferences(), store.Load());

            var folders = new FolderPreferences(Path.Combine(directory.FullName, "My dump", "romfs"),
                Path.Combine(directory.FullName, "My mods"));
            store.Save(folders);
            Assert.Equal(folders, new FolderPreferencesStore(path).Load());

            var updated = folders with { DumpFolder = string.Empty, ExportFolder = Path.Combine(directory.FullName, "New mods") };
            store.Save(updated);
            Assert.Equal(updated, new FolderPreferencesStore(path).Load());
            Assert.Single(Directory.EnumerateFiles(Path.GetDirectoryName(path)!));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void Load_ReturnsEmptyFoldersWhenSavedPreferencesAreUnreadable()
    {
        var directory = Directory.CreateTempSubdirectory("fe3h-folders-");
        try
        {
            var path = Path.Combine(directory.FullName, "folders.json");
            File.WriteAllText(path, "{broken json");

            Assert.Equal(new FolderPreferences(), new FolderPreferencesStore(path).Load());
        }
        finally { directory.Delete(recursive: true); }
    }
}
