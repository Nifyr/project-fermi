using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed record ClassMountRandomizationResult(ClassDataDocument ClassData, ActDataDocument ActData);

/// <summary>Creates coherent class mount models, camera values, map scales, and linked animation-set selectors.</summary>
public sealed class ClassMountRandomizer(ClassDataFormat classFormat, ActDataFormat actFormat)
{
    private static readonly byte[] HorseModels = [0, 1, 2, 3, 4, 5, 12];
    private static readonly byte[] WyvernModels = [6, 7, 10];
    private static readonly byte[] PegasusModels = [8, 9, 11];
    private static readonly MountPresentation Unmounted = new(190, 15, 15, 30, 120, 75, byte.MaxValue, 0, 100);

    public ClassMountRandomizationResult Transform(ClassDataDocument classData, ActDataDocument actData, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeClassMounts) return new(classData, actData);
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when class mounts are randomized.");
        if (!classFormat.Validate(classData).IsValid || !actFormat.Validate(actData).IsValid)
            throw new InvalidOperationException("Valid class and action data are required when class mounts are randomized.");

        var classBytes = (byte[])classData.Bytes.Clone();
        var actBytes = (byte[])actData.Bytes.Clone();
        var random = RandomStreams.Create(profile.Seed.Value, "class.mounts");
        // The legacy class loop only excludes records classified as monsters in the supported class set.
        foreach (var record in classFormat.Describe(classData).Where(record => !record.IsSupportedForRandomization || !record.IsMonster))
        {
            var typing = classBytes[ClassDataLayout.RecordPosition(record.Index, 81)];
            var cavalry = (typing & (1 << 2)) != 0;
            var flying = (typing & (1 << 3)) != 0;
            var mounted = cavalry || flying;

            MountPresentation presentation;
            if (flying)
                presentation = random.Next(2) == 0
                    ? new(345, -90, -100, -50, 200, 120, Pick(WyvernModels, random), 5, 50)
                    : new(245, -100, -110, -70, 170, 90, Pick(PegasusModels, random), 4, 50);
            else if (cavalry)
                presentation = new(200, -100, -110, -70, 160, 90, Pick(HorseModels, random), 2, 75);
            else
                presentation = Unmounted;

            WriteInt16(classBytes, record.Index, 0, presentation.Camera0);
            WriteInt16(classBytes, record.Index, 2, presentation.Camera2);
            WriteInt16(classBytes, record.Index, 4, presentation.Camera4);
            WriteInt16(classBytes, record.Index, 6, presentation.Camera6);
            WriteInt16(classBytes, record.Index, 12, presentation.Camera12);
            WriteInt16(classBytes, record.Index, 14, presentation.Camera14);
            classBytes[ClassDataLayout.RecordPosition(record.Index, 17)] = presentation.Model;
            classBytes[ClassDataLayout.RecordPosition(record.Index, 70)] = mounted ? (byte)100 : (byte)0;
            classBytes[ClassDataLayout.RecordPosition(record.Index, 71)] = presentation.DismountedScale;
            if (mounted) actBytes[ActDataFormat.AnimationSetPosition(record.Index, 0)] = presentation.AnimationSet;
        }
        return new(classData with { Bytes = classBytes }, actData with { Bytes = actBytes });
    }

    private static byte Pick(byte[] values, Random random) => values[random.Next(values.Length)];
    private static void WriteInt16(byte[] bytes, int classIndex, int offset, short value) =>
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(ClassDataLayout.RecordPosition(classIndex, offset), sizeof(short)), value);
    private sealed record MountPresentation(short Camera0, short Camera2, short Camera4, short Camera6, short Camera12, short Camera14, byte Model, byte AnimationSet, byte DismountedScale);
}
