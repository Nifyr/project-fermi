namespace Fe3hRandomizer.Application;

/// <summary>Resolves and validates the two output targets before a paired feature writes either file.</summary>
public sealed class PairedExportPreflight
{
    public (string GrowthPath, string ScenarioPath) Prepare(string outputRoot, string growthRelativePath, string scenarioRelativePath)
    {
        var growthPath = Path.Combine(outputRoot, growthRelativePath);
        var scenarioPath = Path.Combine(outputRoot, scenarioRelativePath);
        if (File.Exists(growthPath) || File.Exists(scenarioPath))
            throw new IOException("Refusing to overwrite an existing paired Maddening export file. Choose another output folder.");
        return (growthPath, scenarioPath);
    }
}
