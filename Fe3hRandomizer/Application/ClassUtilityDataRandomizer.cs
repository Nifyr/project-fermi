using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;

/// <summary>Shuffles intact class utility-data bundles, preserving valid weapon-type pairs.</summary>
public sealed class ClassUtilityDataRandomizer(ClassDataFormat classDataFormat)
{
    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeClassUtilityData) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when class utility-data randomization is enabled.");
        var indices = classDataFormat.Describe(source).Where(record => record.IsSupportedForRandomization && !record.IsMonster).Select(record => record.Index).ToArray();
        var offsets = ClassWeaponTypeRandomizer.GetBundleOffsets(ClassDataLayout.UtilityOffsets, profile.Settings);
        var bundles = indices.Select(index => offsets.Select(offset => source.Bytes[ClassDataLayout.RecordPosition(index, offset)]).ToArray()).ToArray();
        var random = RandomStreams.Create(profile.Seed.Value, "class.utility");
        for (var index = bundles.Length - 1; index > 0; index--) { var swap = random.Next(index + 1); (bundles[index], bundles[swap]) = (bundles[swap], bundles[index]); }
        var bytes = (byte[])source.Bytes.Clone();
        for (var index = 0; index < indices.Length; index++)
        for (var field = 0; field < offsets.Count; field++)
            bytes[ClassDataLayout.RecordPosition(indices[index], offsets[field])] = bundles[index][field];
        return source with { Bytes = bytes };
    }
}
