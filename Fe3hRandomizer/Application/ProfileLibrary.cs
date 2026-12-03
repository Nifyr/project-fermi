using System.Globalization;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed record SavedProfile(string Name, DateTime ModifiedAt, bool IsBundled = false)
{
    public string ModifiedAtDisplay => IsBundled
        ? ModifiedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        : ModifiedAt.ToString("g", CultureInfo.CurrentCulture);
}

public sealed class ProfileLibrary(ProfileStore store, string directory)
{
    private static readonly IReadOnlyDictionary<string, SavedProfile> BundledPresets = new[]
    {
        new SavedProfile("Standard Protocol", new(1178, 6, 12), IsBundled: true),
        new SavedProfile("Extreme Perturbation", new(1179, 11, 23), IsBundled: true),
        new SavedProfile("Zero Survivability", new(1180, 4, 19), IsBundled: true)
    }.ToDictionary(profile => profile.Name, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<SavedProfile> List()
    {
        var profiles = new Dictionary<string, SavedProfile>(BundledPresets, StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(directory))
        {
            foreach (var file in new DirectoryInfo(directory).EnumerateFiles("*.json"))
            {
                var name = Path.GetFileNameWithoutExtension(file.Name);
                if ((file.Attributes & FileAttributes.ReparsePoint) != 0 || !IsValidName(name)) continue;
                // Existing copies of the shipped presets can use their bundled dates.
                if (BundledPresets.TryGetValue(name, out var bundled))
                {
                    using var reader = OpenBundledPreset(bundled);
                    if (File.ReadAllText(file.FullName) == reader.ReadToEnd()) continue;
                }
                profiles[name] = new(name, file.LastWriteTime);
            }
        }
        return profiles.Values
            .OrderBy(profile => profile.ModifiedAt)
            .ThenBy(profile => profile.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<string> SaveNewAsync(string name, RandomizerProfile profile, CancellationToken cancellationToken = default)
    {
        name = name.Trim();
        var path = GetPath(name);
        if (BundledPresets.ContainsKey(name) || File.Exists(path))
            throw new IOException("A settings preset with this name already exists. Choose a different name.");
        await AtomicFileWriter.WriteNewAsync(path, (stream, token) => ProfileStore.WriteAsync(profile, stream, token), cancellationToken);
        return name;
    }

    public async Task<RandomizerProfile> LoadAsync(SavedProfile profile, CancellationToken cancellationToken = default)
    {
        if (!profile.IsBundled) return await store.LoadAsync(GetExistingPath(profile), cancellationToken);
        using var reader = OpenBundledPreset(profile);
        return ProfileStore.ReadProfile(await reader.ReadToEndAsync(cancellationToken));
    }

    public void Delete(SavedProfile profile)
    {
        if (profile.IsBundled) throw new InvalidOperationException("Bundled presets cannot be deleted.");
        File.Delete(GetExistingPath(profile));
    }

    private static StreamReader OpenBundledPreset(SavedProfile profile)
    {
        var resource = typeof(ProfileLibrary).Assembly.GetManifestResourceStream($"Fe3hRandomizer.BundledPresets.{profile.Name}.json");
        return new StreamReader(resource ?? throw new InvalidDataException($"The bundled preset “{profile.Name}” is missing."));
    }

    private string GetExistingPath(SavedProfile profile)
    {
        var path = GetPath(profile.Name);
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("This settings preset points to a file outside the preset folder.");
        return path;
    }

    private string GetPath(string name)
    {
        if (!IsValidName(name))
            throw new ArgumentException("Enter a preset name using up to 100 characters and no filename punctuation.");
        return Path.Combine(directory, name + ".json");
    }

    private static bool IsValidName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || name != name.Trim() || name.EndsWith('.') ||
            name.Any(character => char.IsControl(character) || "<>:\"/\\|?*".Contains(character)))
            return false;
        var stem = name.Split('.', 2)[0].TrimEnd().ToUpperInvariant();
        return stem is not ("CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$") &&
               !(stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && "0123456789¹²³".Contains(stem[3]));
    }
}
