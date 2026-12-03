using Fe3hRandomizer.Application;
using Fe3hRandomizer.Models;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class ProfileLibraryTests
{
    [Fact]
    public async Task NamedProfilesCanBeSavedLoadedAndDeletedWithoutOverwriting()
    {
        using var directory = new TemporaryDirectory();
        var library = new ProfileLibrary(new ProfileStore(), directory.Path);
        var profile = RandomizerProfile.Default with { Seed = 234 };
        var bundled = library.List();
        Assert.Equal("Run A", await library.SaveNewAsync(" Run A ", profile));
        var presets = library.List();
        Assert.Equal(new[] { "Standard Protocol", "Extreme Perturbation", "Zero Survivability", "Run A" },
            presets.Select(preset => preset.Name));
        var saved = Assert.Single(presets, preset => !preset.IsBundled);
        Assert.Equal("Run A", saved.Name);
        await Assert.ThrowsAnyAsync<IOException>(() => library.SaveNewAsync(saved.Name, profile with { Seed = 999 }));
        Assert.Equal(profile, await library.LoadAsync(saved));
        await Assert.ThrowsAsync<ArgumentException>(() => library.SaveNewAsync("../escape", profile));
        await Assert.ThrowsAsync<ArgumentException>(() => library.SaveNewAsync("NUL.txt", profile));
        library.Delete(saved);
        Assert.Equal(bundled.ToArray(), library.List().ToArray());
    }

    [Theory]
    [InlineData("Standard Protocol", "1178-06-12")]
    [InlineData("Extreme Perturbation", "1179-11-23")]
    [InlineData("Zero Survivability", "1180-04-19")]
    public async Task BundledPresetsLoadOnFreshInstall(string name, string date)
    {
        using var directory = new TemporaryDirectory();
        var library = new ProfileLibrary(new ProfileStore(), Path.Combine(directory.Path, "profiles"));

        var preset = Assert.Single(library.List(), candidate => candidate.Name == name);
        Assert.True(preset.IsBundled);
        Assert.Equal(date, preset.ModifiedAtDisplay);
        Assert.True((await library.LoadAsync(preset)).Settings.RandomizationEnabled);
        Assert.Throws<InvalidOperationException>(() => library.Delete(preset));
        await Assert.ThrowsAsync<IOException>(() => library.SaveNewAsync(name.ToUpperInvariant(), RandomizerProfile.Default));
        Assert.Empty(Directory.EnumerateFileSystemEntries(directory.Path));
    }

    [Fact]
    public async Task BundledPresetsPreserveExistingLocalVersions()
    {
        using var directory = new TemporaryDirectory();
        var store = new ProfileStore();
        var library = new ProfileLibrary(store, directory.Path);
        const string name = "Standard Protocol";
        var path = Path.Combine(directory.Path, name + ".json");
        await using (var embedded = typeof(ProfileLibrary).Assembly.GetManifestResourceStream($"Fe3hRandomizer.BundledPresets.{name}.json")!)
        await using (var local = File.Create(path))
            await embedded.CopyToAsync(local);

        Assert.True(Assert.Single(library.List(), preset => preset.Name == name).IsBundled);
        var customized = RandomizerProfile.Default with { Seed = 123 };
        await store.SaveAsync(customized, path);

        var saved = Assert.Single(library.List(), preset => preset.Name == name);
        Assert.False(saved.IsBundled);
        Assert.Equal(customized, await library.LoadAsync(saved));
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("fe3h-profile-library-");
        public string Path => _directory.FullName;
        public void Dispose() => _directory.Delete(recursive: true);
    }
}
