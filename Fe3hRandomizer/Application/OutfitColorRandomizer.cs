using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class OutfitColorRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.ShuffleOutfitColors) return source;
        if (profile.Seed is not int seed)
            throw new InvalidOperationException("A seed is required to randomize outfit colors.");

        var palettePositions = CharacterPopulation.SelectLearnedData(includeAllies: true, includeEnemies: false)
            .Select(PersonDataLayout.OutfitPalettePosition)
            .ToArray();
        var paletteIds = palettePositions.Select(position => source.Bytes[position]).Distinct().Order().ToArray();
        var random = RandomStreams.Create(seed, "character.outfit-colors");

        var bytes = (byte[])source.Bytes.Clone();
        foreach (var position in palettePositions)
            bytes[position] = paletteIds[random.Next(paletteIds.Length)];
        return source with { Bytes = bytes };
    }
}
