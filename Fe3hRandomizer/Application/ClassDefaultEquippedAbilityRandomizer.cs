using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class ClassDefaultEquippedAbilityRandomizer(ClassDataFormat classDataFormat)
{
    internal static bool IsEnabled(RandomizerSettings settings) =>
        settings.RandomizeClassDefaultEquippedAbilities && (settings.ClassDefaultEquippedAbilityTiers & ClassTiers.All) != ClassTiers.None;

    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        var tiers = profile.Settings.ClassDefaultEquippedAbilityTiers & ClassTiers.All;
        if (!IsEnabled(profile.Settings)) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when default class abilities are randomized.");
        var bytes = (byte[])source.Bytes.Clone();
        var tierRolls = RandomStreams.ForClassTiers(profile.Seed.Value, "class.equipped-abilities");
        var weaponSlotRandom = LegacyClassDefaults.CreateRewardWeaponSlotRandom(profile.Seed.Value);
        Span<byte> equipped = stackalloc byte[ClassDataLayout.DefaultEquippedAbilityCount];
        foreach (var record in LegacyClassDefaults.RecordsForEdits(classDataFormat.Describe(source)))
        {
            var useSecondary = LegacyClassDefaults.UseSecondaryWeaponSlot(record, profile.Settings, weaponSlotRandom);
            var group = LegacyClassDefaults.Group(record);
            if (!LegacyClassDefaults.IncludesTier(tiers, group)) continue;
            var random = tierRolls[group];
            var count = LegacyClassDefaults.Roll(random, LegacyClassDefaults.EquippedAbilityCounts[group]);
            var pool = LegacyAbilityPool.ForMapClass(record, forMastery: true, includeSecondary: useSecondary);
            equipped.Fill(byte.MaxValue);
            for (var slot = 0; slot < count; slot++) equipped[slot] = pool[random.Next(pool.Length)];
            foreach (var offset in ClassDataLayout.DefaultEquippedAbilityOffsets)
                equipped.CopyTo(bytes.AsSpan(ClassDataLayout.RecordPosition(record.Index, offset), equipped.Length));
        }
        return source with { Bytes = bytes };
    }
}
