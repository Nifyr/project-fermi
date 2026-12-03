using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Validates persisted profile values before they can reach a randomizer or export.</summary>
public sealed class RandomizerProfileValidator
{
    public ValidationResult Validate(RandomizerProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var settings = profile.Settings ?? throw new InvalidDataException("The settings preset has no settings object.");
        var diagnostics = new List<Diagnostic>();

        if (profile.SchemaVersion < 1)
            diagnostics.Add(new(DiagnosticSeverity.Error, "PROFILE001", "The settings preset schema version must be a positive integer."));
        if (profile.SchemaVersion > RandomizerProfile.CurrentSchemaVersion)
            diagnostics.Add(new(DiagnosticSeverity.Error, "PROFILE002", $"Settings preset schema {profile.SchemaVersion} is newer than this application supports."));
        if (settings.MaddeningAmplificationPercentage is < 0 or > 100)
            diagnostics.Add(new(DiagnosticSeverity.Error, "PROFILE003", "Maddening amplification must be a percentage from 0    to 100."));
        if (settings.ScenarioLevelMultiplierPercentage is < 0 or > ScenarioLevelScaler.LegacyMaximumMultiplierPercentage)
            diagnostics.Add(new(DiagnosticSeverity.Error, "PROFILE004", $"Scenario level multiplier must be a percentage from 0 to {ScenarioLevelScaler.LegacyMaximumMultiplierPercentage}."));
        if (settings.MapDeploymentSelectionPercentage is < 0 or > 100)
            diagnostics.Add(new(DiagnosticSeverity.Error, "PROFILE005", "Map deployment selection must be a percentage from 0 to 100."));
        if (settings.ExtraBattleMapEnemiesMinimumPercentage is < 0 or > MapBattleExtraEnemyRandomizer.LegacyMaximumPercentage ||
            settings.ExtraBattleMapEnemiesMaximumPercentage < settings.ExtraBattleMapEnemiesMinimumPercentage ||
            settings.ExtraBattleMapEnemiesMaximumPercentage > MapBattleExtraEnemyRandomizer.LegacyMaximumPercentage)
            diagnostics.Add(new(DiagnosticSeverity.Error, "PROFILE006", $"Extra enemy percentages must be from 0 to {MapBattleExtraEnemyRandomizer.LegacyMaximumPercentage}, with a minimum no greater than the maximum."));
        if (settings.AttackFields is null || settings.CombatArtFields is null)
            diagnostics.Add(new(DiagnosticSeverity.Error, "PROFILE007", "Combat field selections must be settings objects."));

        return new(diagnostics);
    }

    public void EnsureValid(RandomizerProfile profile)
    {
        var result = Validate(profile);
        if (!result.IsValid) throw new InvalidDataException(string.Join(" ", result.Diagnostics.Select(diagnostic => diagnostic.Message)));
    }
}
