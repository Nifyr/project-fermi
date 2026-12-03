using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Assigns each class record one of the three legacy adjutant roles.</summary>
public sealed class ClassAdjutantTypeRandomizer(ClassDataFormat format)
{
    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeClassAdjutantTypes) return source;
        if (profile.Seed is null) throw new InvalidOperationException("Class adjutant-type randomization requires a numeric seed.");
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid class-data document is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(profile.Seed.Value, "class.adjutant-types");
        for (var index = 0; index < ClassDataLayout.ClassRecordCount; index++)
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.AdjutantTypeOffset)] = (byte)random.Next(1, 4);
        return source with { Bytes = bytes };
    }
}
