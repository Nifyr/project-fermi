using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Opens every characterized class certification to every gender without changing its requirements.</summary>
public sealed class ClassGenderRestrictionRemover
{
    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RemoveClassGenderRestrictions) return source;

        var bytes = (byte[])source.Bytes.Clone();
        for (var classIndex = 0; classIndex < ClassDataLayout.ClassRecordCount; classIndex++)
            bytes[ClassDataLayout.CertificationPosition(classIndex, 3)] = 2;

        return source with { Bytes = bytes };
    }
}
