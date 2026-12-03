using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>
/// Shuffles complete weapon, typing, movement-property, and proficiency packages within
/// class tiers. Moving the package intact preserves the legacy "matching" guarantees.
/// </summary>
public sealed class ClassIdentityRandomizer(ClassDataFormat format)
{
    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeClassIdentityData) return source;
        if (profile.Seed is null) throw new InvalidOperationException("Class identity randomization requires a numeric seed.");
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid class-data document is required.");

        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(profile.Seed.Value, "class.identity-packages");
        var offsets = ClassWeaponTypeRandomizer.GetBundleOffsets(ClassDataLayout.IdentityOffsets, profile.Settings);
        foreach (var group in format.Describe(source)
            .Where(record => record.IsSupportedForRandomization && !record.IsMonster)
            .GroupBy(record => ClassTierGrouping.Get(record.TierCode, profile)))
        {
            var indices = group.Select(record => record.Index).ToArray();
            var packages = indices.Select(index => offsets
                .Select(offset => source.Bytes[ClassDataLayout.RecordPosition(index, offset)]).ToArray()).ToArray();
            for (var index = packages.Length - 1; index > 0; index--)
            {
                var swap = random.Next(index + 1);
                (packages[index], packages[swap]) = (packages[swap], packages[index]);
            }
            for (var index = 0; index < indices.Length; index++)
            for (var field = 0; field < offsets.Count; field++)
                bytes[ClassDataLayout.RecordPosition(indices[index], offsets[field])] = packages[index][field];
        }
        return source with { Bytes = bytes };
    }
}
