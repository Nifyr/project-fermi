using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Generates legacy-style primary/secondary class weapon types and enables their required capabilities.</summary>
public sealed class ClassWeaponTypeRandomizer(ClassDataFormat format)
{
    internal static bool IsEnabled(RandomizerSettings settings) =>
        settings.RandomizeClassWeaponTypes && settings.RemoveClassWeaponRestrictions;

    internal static IReadOnlyList<int> GetBundleOffsets(IReadOnlyList<int> offsets, RandomizerSettings settings) =>
        IsEnabled(settings) ? offsets : offsets.Where(offset =>
            offset is not (ClassDataLayout.PrimaryWeaponTypeOffset or ClassDataLayout.SecondaryWeaponTypeOffset)).ToArray();

    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        if (!IsEnabled(profile.Settings)) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when class weapon types are randomized.");
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("A valid class-data document is required.");

        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(profile.Seed.Value, "class.weapon-types");
        foreach (var record in LegacyClassDefaults.RecordsForEdits(format.Describe(source)))
        {
            var tier = LegacyClassDefaults.Group(record);
            if (tier < 0) continue;
            byte primary;
            byte secondary = 0;
            if (LegacyClassDefaults.RollSecondaryWeaponSlot(record, random))
            {
                do
                {
                    primary = NextWeaponType(random);
                    secondary = NextWeaponType(random);
                } while (secondary == primary);
                if (primary > secondary) (primary, secondary) = (secondary, primary);
            }
            else
            {
                primary = NextWeaponType(random);
            }
            bytes[ClassDataLayout.RecordPosition(record.Index, ClassDataLayout.PrimaryWeaponTypeOffset)] = primary;
            bytes[ClassDataLayout.RecordPosition(record.Index, ClassDataLayout.SecondaryWeaponTypeOffset)] = secondary;

            var propertiesPosition = ClassDataLayout.RecordPosition(record.Index, ClassDataLayout.ClassPropertiesOffset);
            if (primary == 4 || secondary == 4) bytes[propertiesPosition] |= ClassDataLayout.BrawlingClassPropertyFlag;
            if (primary is 5 or 6 or 7 || secondary is 5 or 6 or 7) bytes[propertiesPosition] |= ClassDataLayout.MagicClassPropertyFlag;
        }
        return source with { Bytes = bytes };
    }

    private static byte NextWeaponType(Random random)
    {
        var type = random.Next(0, 7);
        return (byte)(type == 5 && random.Next(2) == 0 ? 7 : type);
    }
}
