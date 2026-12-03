using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Sets all character stat and movement caps to the legacy cap-removal value.</summary>
public sealed class CharacterCapRemover
{
    public const byte RemovedCapValue = 199;

    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RemoveAlliedCharacterCaps && !profile.Settings.RemoveEnemyCharacterCaps) return source;
        var bytes = (byte[])source.Bytes.Clone();
        foreach (var character in CharacterPopulation.Select(profile.Settings.RemoveAlliedCharacterCaps, profile.Settings.RemoveEnemyCharacterCaps).Where(character => !LegacyUnitClassification.IsMonster(character)))
        foreach (var offset in PersonDataLayout.CharacterCapOffsets.Append(PersonDataLayout.MovementCapOffset))
            bytes[PersonDataLayout.CharacterRecordPosition(character, offset)] = RemovedCapValue;
        return source with { Bytes = bytes };
    }
}
