using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Assigns the required armored animation selectors after class typing has changed.</summary>
public sealed class ClassArmorAnimationSetter(ClassDataFormat classFormat, ActDataFormat actFormat)
{
    public ActDataDocument Transform(ClassDataDocument classData, ActDataDocument actData, RandomizerProfile profile)
    {
        if (!profile.Settings.SetArmoredClassAnimations) return actData;
        if (!classFormat.Validate(classData).IsValid || !actFormat.Validate(actData).IsValid)
            throw new InvalidOperationException("Valid class and action data are required when armored class animations are set.");
        var bytes = (byte[])actData.Bytes.Clone();
        foreach (var record in classFormat.Describe(classData).Where(record => !record.IsSupportedForRandomization || !record.IsMonster))
        {
            var typing = classData.Bytes[ClassDataLayout.RecordPosition(record.Index, 81)];
            var selector = (typing & ClassDataLayout.ArmoredTypingFlag) != 0 ? (byte)1 : (byte)0;
            var mounted = (typing & (ClassDataLayout.CavalryTypingFlag | ClassDataLayout.FlyingTypingFlag)) != 0;
            if (!mounted) bytes[ActDataFormat.AnimationSetPosition(record.Index, 0)] = selector;
            bytes[ActDataFormat.AnimationSetPosition(record.Index, 1)] = selector;
        }
        return actData with { Bytes = bytes };
    }
}
