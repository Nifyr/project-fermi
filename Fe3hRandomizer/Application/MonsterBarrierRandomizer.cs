using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Randomizes monster barrier rewards and abilities using the legacy default pools.</summary>
public sealed class MonsterBarrierRandomizer(ClassDataFormat format)
{
    internal static bool IsEnabled(RandomizerSettings settings) => ResolveOptions(settings).AnyEnabled;

    private static MonsterBarrierRandomization ResolveOptions(RandomizerSettings settings) => settings.RandomizeMonsterBarrierData
        ? MonsterBarrierRandomization.All
        : new(settings.RandomizeMonsterBarrierBreakItems, settings.RandomizeMonsterLatentAbilities, settings.RandomizeMonsterBarrierAbilities);

    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        var options = ResolveOptions(profile.Settings);
        if (!options.AnyEnabled) return source;
        if (profile.Seed is null) throw new InvalidOperationException("Monster barrier randomization requires a numeric seed.");
        if (!format.Validate(source).IsValid || !new ExpandableDataFormat().ValidateTable(source.Bytes, ClassDataLayout.MonsterTableIndex, ClassDataLayout.MonsterRecordCount, ClassDataLayout.MonsterRecordLength).IsValid)
            throw new InvalidOperationException("A valid monster class table is required.");
        var bytes = (byte[])source.Bytes.Clone();
        var itemRandom = RandomStreams.Create(profile.Seed.Value, "class.monster-barrier-items");
        var latentRandom = RandomStreams.Create(profile.Seed.Value, "class.monster-latent-abilities");
        var barrierRandom = RandomStreams.Create(profile.Seed.Value, "class.monster-barrier-abilities");
        for (var index = 0; index < ClassDataLayout.MonsterRecordCount; index++)
        {
            if (options.BreakItems)
            {
                bytes[ClassDataLayout.MonsterPosition(index, ClassDataLayout.MonsterBarrierBreakItemFirstOffset)] = PickBreakItem();
                bytes[ClassDataLayout.MonsterPosition(index, ClassDataLayout.MonsterBarrierBreakItemSecondOffset)] = PickBreakItem();
            }
            if (options.LatentAbilities)
            {
                var latentCount = Math.Clamp(source.Bytes[ClassDataLayout.MonsterPosition(index, ClassDataLayout.MonsterLatentAbilityCountOffset)] - 1, 0, 4);
                for (var slot = 0; slot < 4; slot++)
                    bytes[ClassDataLayout.MonsterPosition(index, ClassDataLayout.MonsterLatentAbilityOffset + slot)] = slot < latentCount ? LegacyAbilityPool.PickGeneric(latentRandom) : byte.MaxValue;
            }
            if (options.BarrierAbilities)
            {
                bytes[ClassDataLayout.MonsterPosition(index, ClassDataLayout.MonsterBarrierAbilityOffset)] = LegacyAbilityPool.PickGeneric(barrierRandom);
                bytes[ClassDataLayout.MonsterPosition(index, ClassDataLayout.MonsterBarrierAbilityOffset + 1)] = LegacyAbilityPool.PickGeneric(barrierRandom);
            }
        }
        return source with { Bytes = bytes };

        byte PickBreakItem()
        {
            if (!profile.Settings.AllowNonMineralBarrierBreakItems) return (byte)itemRandom.Next(64, 72);
            var pool = MapChestRewardRandomizer.Pools[3];
            return (byte)pool[itemRandom.Next(pool.Length)];
        }
    }
}

public sealed record MonsterBarrierRandomization(bool BreakItems, bool LatentAbilities, bool BarrierAbilities)
{
    public bool AnyEnabled => BreakItems || LatentAbilities || BarrierAbilities;
    public static MonsterBarrierRandomization All { get; } = new(true, true, true);
}
