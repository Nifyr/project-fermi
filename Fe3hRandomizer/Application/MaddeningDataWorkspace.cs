using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Loads the optional paired data needed for Maddening scaling without affecting ordinary exports.</summary>
public sealed class MaddeningDataWorkspace(RomfsFileRegistry registry, GrowthDataFormat growthFormat, ScenarioDataFormat scenarioFormat)
{
    public async Task<MaddeningDataStatus> LoadAsync(string romfsRoot, CancellationToken cancellationToken = default)
    {
        var growthDiscovery = registry.FindOptionalFile(romfsRoot, GrowthDataDocument.ExpectedFileName, out var growthFile);
        var scenarioDiscovery = registry.FindOptionalFile(romfsRoot, ScenarioDataDocument.ExpectedFileName, out var scenarioFile);
        var diagnostics = new List<Diagnostic>([ .. growthDiscovery.Diagnostics, .. scenarioDiscovery.Diagnostics ]);
        if (growthFile is null || scenarioFile is null)
        {
            diagnostics.Add(new(DiagnosticSeverity.Warning, "MADDENING001", "Maddening scaling is unavailable because fixed_growthdata.bin and fixed_scenario.bin must both be present."));
            return new(null, null, null, null, new(diagnostics));
        }
        var growth = await growthFormat.ReadAsync(growthFile.FullPath, cancellationToken);
        var scenario = await scenarioFormat.ReadAsync(scenarioFile.FullPath, cancellationToken);
        diagnostics.AddRange(growthFormat.Validate(growth).Diagnostics);
        diagnostics.AddRange(scenarioFormat.Validate(scenario).Diagnostics);
        return new(growthFile.RelativePath, scenarioFile.RelativePath, growth, scenario, new(diagnostics));
    }
}

public sealed record MaddeningDataStatus(string? GrowthRelativePath, string? ScenarioRelativePath, GrowthDataDocument? GrowthData, ScenarioDataDocument? ScenarioData, ValidationResult Validation)
{
    public bool CanTransform => GrowthData is not null && ScenarioData is not null && Validation.IsValid;
}
