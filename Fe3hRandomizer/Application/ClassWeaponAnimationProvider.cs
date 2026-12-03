using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Supplies the fixed legacy weapon-animation records needed by special class animation sets.</summary>
public sealed class ClassWeaponAnimationProvider(ActDataFormat format)
{
    private static readonly IReadOnlyDictionary<int, AnimationRecord> SpecialRecords = new Dictionary<int, AnimationRecord>
    {
        [23] = new(81, 1, 5, ushort.MaxValue),
        [24] = new(80, 2, 4, 543),
        [25] = new(142, 2, 5, 7_225),
        [26] = new(80, 4, 4, 2_342),
        [27] = new(306, 4, 5, 65_386),
        [28] = new(80, 5, 4, 3_884),
        [29] = new(306, 5, 5, 4_655)
    };

    public ActDataDocument Transform(ActDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.ProvideClassWeaponAnimations) return source;
        if (!format.Validate(source).IsValid) throw new InvalidOperationException("Valid action data is required when class weapon animations are provided.");
        var bytes = (byte[])source.Bytes.Clone();
        for (var index = 0; index < ActDataFormat.ClassBaseAnimationRecordCount; index++)
        {
            bytes[ActDataFormat.ClassBaseAnimationPosition(index, 4)] = 0;
            if (!SpecialRecords.TryGetValue(index, out var record)) continue;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(ActDataFormat.ClassBaseAnimationPosition(index, 0), sizeof(ushort)), record.Animation);
            bytes[ActDataFormat.ClassBaseAnimationPosition(index, 5)] = record.AnimationSet;
            bytes[ActDataFormat.ClassBaseAnimationPosition(index, 6)] = 1;
            bytes[ActDataFormat.ClassBaseAnimationPosition(index, 7)] = record.WeaponType;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(ActDataFormat.ClassBaseAnimationPosition(index, 8), sizeof(ushort)), record.MountAnimation);
        }
        return source with { Bytes = bytes };
    }

    private sealed record AnimationRecord(ushort Animation, byte AnimationSet, byte WeaponType, ushort MountAnimation);
}
