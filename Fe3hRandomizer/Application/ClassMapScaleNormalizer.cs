using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Applies the legacy map-scale correction used to keep large units visually proportional.</summary>
public sealed class ClassMapScaleNormalizer(ClassDataFormat format)
{
    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.SetClassUnitsToScale) return source;
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid class-data document is required.");
        var bytes = (byte[])source.Bytes.Clone();
        for (var index = 0; index < ClassDataLayout.ClassRecordCount; index++)
            bytes[ClassDataLayout.RecordPosition(index, 71)] = 75;
        return source with { Bytes = bytes };
    }
}
