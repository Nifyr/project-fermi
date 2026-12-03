using System.Text.Json;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;

public sealed class ProfileStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    private static readonly RandomizerProfileValidator Validator = new();

    public Task SaveAsync(RandomizerProfile profile, string path, CancellationToken cancellationToken = default)
    {
        Validator.EnsureValid(profile);
        return File.WriteAllTextAsync(path, JsonSerializer.Serialize(profile.ResolveCapModes(), Options), cancellationToken);
    }

    internal static Task WriteAsync(RandomizerProfile profile, Stream destination, CancellationToken cancellationToken)
    {
        Validator.EnsureValid(profile);
        return JsonSerializer.SerializeAsync(destination, profile.ResolveCapModes(), Options, cancellationToken);
    }
    public async Task<RandomizerProfile> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        return ReadProfile(await File.ReadAllTextAsync(path, cancellationToken));
    }

    internal static RandomizerProfile ReadProfile(string json)
    {
        using var document = JsonDocument.Parse(json);
        var profile = document.RootElement.Deserialize<RandomizerProfile>(Options) ?? throw new InvalidDataException("The settings preset file is empty or invalid.");
        if (profile.SchemaVersion < 1) throw new InvalidDataException("The settings preset schema version must be a positive integer.");
        if (profile.SchemaVersion > RandomizerProfile.CurrentSchemaVersion) throw new InvalidDataException($"Settings preset schema {profile.SchemaVersion} is newer than this application supports.");
        if (profile.SchemaVersion == RandomizerProfile.CurrentSchemaVersion)
        {
            Validator.EnsureValid(profile);
            return profile.ResolveCapModes();
        }
        var settings = profile.Settings ?? throw new InvalidDataException("The settings preset has no settings object.");
        var settingsJson = document.RootElement.EnumerateObject()
            .Last(property => property.Name.Equals(nameof(RandomizerProfile.Settings), StringComparison.OrdinalIgnoreCase)).Value;
        var fields = settingsJson.EnumerateObject().Select(property => property.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // Schema 26 introduced these values. Older and sparse profiles need defaults for omitted values.
        if (profile.SchemaVersion < 26 || !fields.Contains(nameof(RandomizerSettings.MaddeningAmplificationPercentage)))
            settings = settings with { MaddeningAmplificationPercentage = MaddeningGrowthAmplifier.LegacyDefaultAmplificationPercentage };
        if (profile.SchemaVersion < 26 || !fields.Contains(nameof(RandomizerSettings.ScenarioLevelMultiplierPercentage)))
            settings = settings with { ScenarioLevelMultiplierPercentage = ScenarioLevelScaler.LegacyDefaultMultiplierPercentage };
        // Before schema 89 the learned-skill option also drove both generic learnset tables.
        // Materialize that implicit behavior into the new independent settings during migration.
        if (profile.SchemaVersion < 89 && settings.RandomizeCharacterSkills)
            settings = settings with
            {
                RandomizeGenericAbilities = true,
                RandomizeGenericCombatArts = true
            };
        if (profile.SchemaVersion < 123)
            settings = settings with
            {
                RandomizeForgeCosts = settings.RandomizeForgeCosts || settings.RandomizeWeaponShopPrices,
                RandomizeForgeMaterials = settings.RandomizeForgeMaterials || settings.RandomizeForgeRecipes,
                RandomizeForgeProfessorLevels = settings.RandomizeForgeProfessorLevels || settings.RandomizeForgeRecipes
            };
        if (profile.SchemaVersion < 125 && settings.RandomizeScriptText)
            settings = settings with { RandomizeArchiveText = true };
        if (profile.SchemaVersion < 131 && settings.RandomizeScriptText)
            settings = settings with
            {
                RandomizeGroupWorkScriptText = true,
                RandomizeTutorialScriptText = true,
                RandomizeBattleScriptText = true
            };
        if (profile.SchemaVersion < 132)
        {
            var allied = HadEnabledSetting("RandomizeCharacterMovement");
            var enemy = HadEnabledSetting("RandomizeEnemyCharacterMovement");
            settings = settings with
            {
                RandomizeCharacterMovementBases = settings.RandomizeCharacterMovementBases || allied,
                RandomizeCharacterMovementGrowths = settings.RandomizeCharacterMovementGrowths || allied,
                RandomizeEnemyCharacterMovementBases = settings.RandomizeEnemyCharacterMovementBases || enemy,
                RandomizeEnemyCharacterMovementGrowths = settings.RandomizeEnemyCharacterMovementGrowths || enemy
            };
        }
        if (profile.SchemaVersion < 126 && settings.RandomizeWeaponShopPrices)
            settings = settings with
            {
                RandomizeItemShopPrices = true,
                RandomizeBattalionShopPrices = true,
                RandomizeAnnaShopPrices = true,
                RandomizePaganAltarPrices = true
            };
        if (profile.SchemaVersion < 133 && settings.RandomizeCharacterAssetPackages)
            settings = settings with { MatchAppearanceGender = true, MatchAppearanceAgeGroup = true };
        var migrated = profile with { SchemaVersion = RandomizerProfile.CurrentSchemaVersion, Settings = settings };
        Validator.EnsureValid(migrated);
        return migrated.ResolveCapModes();

        bool HadEnabledSetting(string name) => settingsJson.EnumerateObject()
            .LastOrDefault(property => property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value.ValueKind == JsonValueKind.True;
    }
}
