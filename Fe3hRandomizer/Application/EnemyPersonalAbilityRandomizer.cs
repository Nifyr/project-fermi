using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Assigns all enemy ability records an ability from the legacy generic pool.</summary>
public sealed class EnemyPersonalAbilityRandomizer
{
    public PersonDataDocument Transform(PersonDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeEnemyPersonalAbilities) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when enemy personal abilities are randomized.");
        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(profile.Seed.Value, "character.generic-enemy-personal-abilities");
        for (var index = 0; index < PersonDataLayout.EnemySkillRecordCount; index++)
            bytes[PersonDataLayout.EnemySkillPosition(index, PersonDataLayout.EnemyPersonalAbilityOffset)] = LegacyAbilityPool.PickGeneric(random);
        return source with { Bytes = bytes };
    }
}
