using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Applies the profile's scenario-level multiplier to occupied BAI unit slots.</summary>
public sealed class MapBattleLevelScaler(MapBattleFormat format)
{
    public MapBattleDocument Transform(MapBattleDocument source, decimal multiplierPercentage)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (multiplierPercentage is < 0 or > ScenarioLevelScaler.LegacyMaximumMultiplierPercentage)
            throw new ArgumentOutOfRangeException(nameof(multiplierPercentage));
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid BAI document is required.");

        var bytes = (byte[])source.Bytes.Clone();
        var factor = multiplierPercentage / 100m;
        foreach (var unit in format.ReadUnits(source))
        {
            var scaledLevel = (int)(unit.Level * factor);
            bytes[unit.Offset + MapBattleFormat.UnitLevelOffset] = unchecked((byte)scaledLevel);
        }
        return source with { Bytes = bytes };
    }
}
