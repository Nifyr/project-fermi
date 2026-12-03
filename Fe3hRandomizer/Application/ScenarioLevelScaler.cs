using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Applies the legacy scenario-level multiplier to the four characterized difficulty-level fields.</summary>
public sealed class ScenarioLevelScaler(ScenarioDataFormat scenarioFormat)
{
    public const int LegacyDefaultMultiplierPercentage = 150;
    public const int LegacyMaximumMultiplierPercentage = 200;
    private static readonly int[] LevelOffsets = [28, 33, 34, 35];

    public ScenarioDataDocument Transform(ScenarioDataDocument source, decimal multiplierPercentage = LegacyDefaultMultiplierPercentage)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (multiplierPercentage is < 0 or > LegacyMaximumMultiplierPercentage) throw new ArgumentOutOfRangeException(nameof(multiplierPercentage));
        if (!scenarioFormat.Validate(source).IsValid) throw new InvalidOperationException("A valid scenario-data document is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var factor = multiplierPercentage / 100m;
        for (var index = 0; index < ScenarioDataFormat.RecordCount; index++)
        {
            var recordOffset = ScenarioDataFormat.TableOffset + (index * ScenarioDataFormat.RecordLength);
            foreach (var levelOffset in LevelOffsets)
                bytes[recordOffset + levelOffset] = (byte)Math.Clamp(Math.Round(bytes[recordOffset + levelOffset] * factor), 1, 99);
        }
        return source with { Bytes = bytes };
    }

    /// <summary>Normalizes difficulty levels relative to the first battle, using the legacy safety rule.</summary>
    public ScenarioDataDocument NormalizeEarlyBattleLevels(ScenarioDataDocument source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!scenarioFormat.Validate(source).IsValid) throw new InvalidOperationException("A valid scenario-data document is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var firstRecord = ScenarioDataFormat.TableOffset;
        var baselines = new[] { bytes[firstRecord + 33], bytes[firstRecord + 34], bytes[firstRecord + 35] };
        for (var index = 0; index < ScenarioDataFormat.RecordCount; index++)
        {
            var recordOffset = ScenarioDataFormat.TableOffset + (index * ScenarioDataFormat.RecordLength);
            for (var offset = 0; offset < baselines.Length; offset++)
                bytes[recordOffset + 33 + offset] = (byte)Math.Max(1, bytes[recordOffset + 33 + offset] + 1 - baselines[offset]);
        }
        return source with { Bytes = bytes };
    }
}
