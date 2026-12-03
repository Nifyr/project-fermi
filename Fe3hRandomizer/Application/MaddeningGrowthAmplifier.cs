using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Pure paired transformation for the characterized Maddening EXP and scenario-level tables.</summary>
public sealed class MaddeningGrowthAmplifier(GrowthDataFormat growthFormat, ScenarioDataFormat scenarioFormat)
{
    /// <summary>Legacy default used when a profile has not selected another amplification amount.</summary>
    public const int LegacyDefaultAmplificationPercentage = 50;

    public (GrowthDataDocument GrowthData, ScenarioDataDocument ScenarioData) Transform(GrowthDataDocument growthData, ScenarioDataDocument scenarioData, decimal percentage = LegacyDefaultAmplificationPercentage)
    {
        if (percentage is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(percentage));
        if (!growthFormat.Validate(growthData).IsValid || !scenarioFormat.Validate(scenarioData).IsValid) throw new InvalidOperationException("Validated growth and scenario documents are required.");
        var amount = (double)percentage;
        var growth = (byte[])growthData.Bytes.Clone(); var scenario = (byte[])scenarioData.Bytes.Clone();
        Span<byte> maddeningExperience = stackalloc byte[GrowthDataFormat.ExperienceRecordCount];
        for (var index = 0; index < GrowthDataFormat.ExperienceRecordCount; index++)
        {
            var p = GrowthDataFormat.ExperienceTableOffset + index * GrowthDataFormat.ExperienceRecordLength;
            maddeningExperience[index] = growth[p + 2];
            if (growth[p] == 0 || growth[p + 1] == 0 || growth[p + 2] == 0) continue;
            var amplified = Math.Exp((Math.Log(growth[p]) - 3 * Math.Log(growth[p + 1]) + 3 * Math.Log(growth[p + 2])) * amount / 100d + Math.Log(growth[p + 2]) * (100 - amount) / 100d);
            maddeningExperience[index] = (byte)Math.Clamp(Math.Round(amplified), 0, byte.MaxValue);
        }
        maddeningExperience.Sort();
        maddeningExperience.Reverse();
        for (var index = 0; index < maddeningExperience.Length; index++)
            growth[GrowthDataFormat.ExperienceTableOffset + index * GrowthDataFormat.ExperienceRecordLength + 2] = maddeningExperience[index];
        for (var index = 0; index < ScenarioDataFormat.RecordCount; index++)
        {
            var p = ScenarioDataFormat.TableOffset + index * ScenarioDataFormat.RecordLength + 33;
            scenario[p + 2] = (byte)Math.Clamp(Math.Round((scenario[p] - 3 * scenario[p + 1] + 3 * scenario[p + 2]) * percentage / 100m + scenario[p + 2] * (100 - percentage) / 100m), 1, 99);
        }
        return (growthData with { Bytes = growth }, scenarioData with { Bytes = scenario });
    }
}
