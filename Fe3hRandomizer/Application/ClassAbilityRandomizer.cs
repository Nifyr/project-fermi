using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Generates legacy mastery and ordinary ability rewards.</summary>
public sealed class ClassAbilityRandomizer(ClassDataFormat classDataFormat)
{
    internal static bool IsEnabled(RandomizerSettings settings) =>
        OrdinaryTiers(settings) != ClassTiers.None || settings.RandomizeClassMasteryAbilities || settings.RandomizeClassMasteryCombatArts;

    private static ClassTiers OrdinaryTiers(RandomizerSettings settings) =>
        settings.RandomizeClassAbilities ? settings.ClassOrdinaryAbilityTiers & ClassTiers.All : ClassTiers.None;

    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        var settings = profile.Settings;
        if (!IsEnabled(settings)) return source;
        var ordinaryTiers = OrdinaryTiers(settings);
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when class ability data is randomized.");

        var bytes = (byte[])source.Bytes.Clone();
        var ordinaryRolls = RandomStreams.ForClassTiers(profile.Seed.Value, "class.ordinary-abilities");
        var masteryRandom = RandomStreams.Create(profile.Seed.Value, "class.mastery-abilities");
        var artRandom = RandomStreams.Create(profile.Seed.Value, "class.mastery-combat-arts");
        var weaponSlotRandom = LegacyClassDefaults.CreateRewardWeaponSlotRandom(profile.Seed.Value);
        foreach (var record in LegacyClassDefaults.RecordsForEdits(classDataFormat.Describe(source)))
        {
            var useSecondary = LegacyClassDefaults.UseSecondaryWeaponSlot(record, settings, weaponSlotRandom);
            var pool = LegacyAbilityPool.ForMapClass(record, forMastery: true, includeSecondary: useSecondary);
            if (settings.RandomizeClassMasteryAbilities)
            {
                bytes[ClassDataLayout.ClassAbilityPosition(record.Index, 0)] = pool[masteryRandom.Next(pool.Length)];
            }
            if (settings.RandomizeClassMasteryCombatArts)
            {
                var type = record.PrimaryWeaponType < 5 ? record.PrimaryWeaponType : byte.MaxValue;
                if (useSecondary && (artRandom.Next(2) == 0 || type == byte.MaxValue))
                    type = record.SecondaryWeaponType;
                bytes[ClassDataLayout.ClassAbilityPosition(record.Index, 1)] =
                    type < 5 && artRandom.Next(3) == 0 ? CharacterCombatArtRandomizer.PickArt(type, artRandom) : byte.MaxValue;
            }
            var group = LegacyClassDefaults.Group(record);
            if (LegacyClassDefaults.IncludesTier(ordinaryTiers, group))
                WriteOrdinaryAbilities(bytes, record, ordinaryRolls[group], pool, useSecondary, group);
        }
        return source with { Bytes = bytes };
    }

    private static void WriteOrdinaryAbilities(byte[] bytes, ClassRecord record, Random random, byte[] pool, bool useSecondary, int group)
    {
        var count = LegacyClassDefaults.Roll(random, LegacyClassDefaults.OrdinaryAbilityCounts[group]);
        var slots = bytes.AsSpan(ClassDataLayout.ClassAbilityPosition(record.Index, 2), 3);
        slots.Fill(byte.MaxValue);
        for (var slot = 0; slot < count; slot++)
        {
            if (random.Next(3) == 0)
            {
                var type = useSecondary && random.Next(2) == 0 ? record.SecondaryWeaponType : record.PrimaryWeaponType;
                slots[slot] = LegacyAbilityPool.PickWeaponAbility(type, random, pool);
            }
            else
                slots[slot] = pool[random.Next(pool.Length)];
        }
        if (record.Index == 43) slots[0] = 158;
    }
}
