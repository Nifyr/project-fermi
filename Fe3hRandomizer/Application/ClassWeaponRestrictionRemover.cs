using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Enables brawling and magic and synchronizes movement capabilities with class typing.</summary>
public sealed class ClassWeaponRestrictionRemover
{
    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RemoveClassWeaponRestrictions) return source;

        var bytes = (byte[])source.Bytes.Clone();
        var allowedFlags = (byte)(ClassDataLayout.BrawlingClassPropertyFlag | ClassDataLayout.MagicClassPropertyFlag);
        for (var classIndex = 0; classIndex < ClassDataLayout.ClassRecordCount; classIndex++)
        {
            var position = ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.ClassPropertiesOffset);
            bytes[position] |= allowedFlags;
            var typing = bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.TypingOffset)];
            ClassMovementTypeRandomizer.ApplyCapabilities(bytes, classIndex, typing);
        }

        return source with { Bytes = bytes };
    }
}
