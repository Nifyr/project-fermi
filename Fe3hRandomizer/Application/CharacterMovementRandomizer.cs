using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Application;

public sealed class CharacterMovementRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        var settings = profile.Settings;
        var alliedBases = settings.RandomizeCharacterMovementBases && settings.RandomizeCharacterBases;
        var alliedGrowths = settings.RandomizeCharacterMovementGrowths && settings.RandomizeCharacterGrowths;
        var enemyBases = settings.RandomizeEnemyCharacterMovementBases && settings.RandomizeEnemyCharacterBases;
        var enemyGrowths = settings.RandomizeEnemyCharacterMovementGrowths && settings.RandomizeEnemyCharacterGrowths;
        if (!alliedBases && !alliedGrowths && !enemyBases && !enemyGrowths) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when movement randomization is enabled.");
        var bytes = (byte[])source.Bytes.Clone();
        var baseRolls = RandomStreams.ForCharacters(profile.Seed.Value, "movement-base");
        var growthRolls = RandomStreams.ForCharacters(profile.Seed.Value, "movement-growth");
        foreach (var character in CharacterPopulation.Select(alliedBases, enemyBases).Where(character => !LegacyUnitClassification.IsMonster(character)))
        {
            var baseRandom = baseRolls.ForSide(CharacterPopulation.IsAlliedCharacter(character));
            if (baseRandom.Next(100) < 10)
                bytes[PersonDataLayout.CharacterMovementBasePosition(character)] = (byte)baseRandom.Next(3, 6);
        }
        foreach (var character in CharacterPopulation.Select(alliedGrowths, enemyGrowths).Where(character => !LegacyUnitClassification.IsMonster(character)))
        {
            var growthRandom = growthRolls.ForSide(CharacterPopulation.IsAlliedCharacter(character));
            if (growthRandom.Next(100) < 10)
                bytes[PersonDataLayout.CharacterMovementGrowthPosition(character)] = (byte)growthRandom.Next(1, 11);
        }
        return source with { Bytes = bytes };
    }
}
