using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes non-combat animation sets, optionally including the legacy cane set.</summary>
public sealed class CharacterAnimationRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeCharacterAnimations) return source;
        if (profile.Seed is null) throw new InvalidOperationException("Character animation randomization requires a numeric seed.");
        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(profile.Seed.Value, "character.noncombat-animations");
        var includeCane = profile.Settings.IncludeCaneNonCombatAnimations;
        foreach (var index in Enumerable.Range(0, PersonDataLayout.CharacterCount))
        {
            var position = PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.NonCombatAnimationSetOffset);
            if (includeCane || bytes[position] != 6) bytes[position] = (byte)random.Next(includeCane ? 7 : 6);
        }
        return source with { Bytes = bytes };
    }
}
