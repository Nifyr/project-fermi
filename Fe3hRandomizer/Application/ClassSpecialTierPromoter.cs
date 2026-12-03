using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Writes the legacy computed tiers and maps Special to Advanced.</summary>
public sealed class ClassSpecialTierPromoter(ClassDataFormat format)
{
    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.TreatSpecialClassesAsAdvanced) return source;
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid class-data document is required.");
        var bytes = (byte[])source.Bytes.Clone();
        foreach (var record in format.Describe(source))
        {
            var tier = record.IsSupportedForRandomization && !record.IsMonster
                ? record.TierCode switch { 5 => (byte)3, <= 6 => record.TierCode, _ => (byte)0 }
                : (byte)0;
            bytes[ClassDataLayout.RecordPosition(record.Index, ClassDataLayout.TierOffset)] = tier;
        }
        return source with { Bytes = bytes };
    }
}
