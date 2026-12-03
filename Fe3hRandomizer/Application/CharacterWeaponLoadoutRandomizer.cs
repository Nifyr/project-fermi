using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Seededly shuffles complete existing character weapon/loadout records only between characters
/// with the same physical weapon proficiencies, preserving the legacy matching-default behavior.</summary>
public sealed class CharacterWeaponLoadoutRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeCharacterWeaponLoadouts && !profile.Settings.RandomizeEnemyCharacterWeaponLoadouts) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when character weapon loadouts are randomized.");
        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(profile.Seed.Value, "weapon-loadouts");
        ShufflePopulation(CharacterPopulation.SelectLearnedData(profile.Settings.RandomizeCharacterWeaponLoadouts, false), rolls.Allies);
        ShufflePopulation(CharacterPopulation.SelectLearnedData(false, profile.Settings.RandomizeEnemyCharacterWeaponLoadouts), rolls.Enemies);
        return source with { Bytes = bytes };

        void ShufflePopulation(IEnumerable<int> population, Random random)
        {
            foreach (var group in population.GroupBy(entry => string.Concat(PersonDataLayout.ProficiencyOffsets.Take(5).Select(offset => source.Bytes[PersonDataLayout.ProficiencyPosition(entry, offset)] == 3 ? '1' : '0'))))
            {
                var destinations = group.ToArray();
                var records = destinations.Select(index => Enumerable.Range(0, PersonDataLayout.WeaponLoadoutRecordLength).Select(offset => source.Bytes[PersonDataLayout.WeaponLoadoutPosition(index, offset)]).ToArray()).ToArray();
                var sources = Enumerable.Range(0, records.Length).ToArray();
                for (var index = sources.Length - 1; index > 0; index--)
                {
                    var swapIndex = random.Next(index + 1);
                    (sources[index], sources[swapIndex]) = (sources[swapIndex], sources[index]);
                }
                for (var index = 0; index < destinations.Length; index++)
                for (var offset = 0; offset < records[sources[index]].Length; offset++)
                    bytes[PersonDataLayout.WeaponLoadoutPosition(destinations[index], offset)] = records[sources[index]][offset];
            }
        }
    }
}
