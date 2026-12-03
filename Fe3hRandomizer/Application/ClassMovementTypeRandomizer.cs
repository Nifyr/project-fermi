using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class ClassMovementTypeRandomizer(ClassDataFormat format)
{
    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeClassMovementTypes) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when class movement types are randomized.");
        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(profile.Seed.Value, "class.movement-types");
        foreach (var record in LegacyClassDefaults.RecordsForEdits(format.Describe(source)))
        {
            var group = LegacyClassDefaults.Group(record);
            if (group < 0) continue;
            var typing = bytes[ClassDataLayout.RecordPosition(record.Index, ClassDataLayout.TypingOffset)];
            ApplyMovement(bytes, record.Index, group, typing, random);
        }
        return source with { Bytes = bytes };
    }

    private static void ApplyMovement(byte[] bytes, int index, int group, byte typing, Random random)
    {
        var mounted = RollTerrain();
        var dismounted = RollTerrain();
        var armored = (typing & ClassDataLayout.ArmoredTypingFlag) != 0;
        var cavalry = (typing & ClassDataLayout.CavalryTypingFlag) != 0;
        var flying = (typing & ClassDataLayout.FlyingTypingFlag) != 0;
        if (flying) mounted = 6;
        else if (cavalry) mounted = armored ? 3 : 2;
        else if (armored) mounted = 1;
        if (armored) dismounted = 1;

        bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MovementTypeOffset)] = (byte)mounted;
        bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.DismountedMovementTypeOffset)] = (byte)dismounted;
        ApplyCapabilities(bytes, index, typing);

        int RollTerrain() => group switch
        {
            0 => random.Next(20) switch { < 17 => 7, 17 => 8, _ => 9 },
            1 => 0,
            _ => random.Next(4) switch { 0 => 4, 1 => 5, _ => 0 }
        };
    }

    internal static ClassDataDocument SynchronizeCapabilities(ClassDataDocument source)
    {
        var bytes = (byte[])source.Bytes.Clone();
        for (var index = 0; index < ClassDataLayout.ClassRecordCount; index++)
        {
            var typing = bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TypingOffset)];
            ApplyCapabilities(bytes, index, typing);
        }
        return source with { Bytes = bytes };
    }

    internal static void ApplyCapabilities(byte[] bytes, int index, byte typing)
    {
        var flying = (typing & ClassDataLayout.FlyingTypingFlag) != 0;
        var mounted = (typing & (ClassDataLayout.CavalryTypingFlag | ClassDataLayout.FlyingTypingFlag)) != 0;
        var properties = ClassDataLayout.RecordPosition(index, ClassDataLayout.ClassPropertiesOffset);
        bytes[properties] = (byte)((bytes[properties] & ~(1 | 4)) | (mounted ? 1 : 0) | (flying ? 4 : 0));
    }
}
