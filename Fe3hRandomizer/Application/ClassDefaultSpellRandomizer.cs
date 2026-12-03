using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Rolls offensive default spells from each class's final weapon types and tier.</summary>
public sealed class ClassDefaultSpellRandomizer(ClassDataFormat classDataFormat)
{
    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        if (!ClassWeaponTypeRandomizer.IsEnabled(profile.Settings)) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when default class spells are randomized.");

        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(profile.Seed.Value, "class.default-spells");
        foreach (var record in LegacyClassDefaults.RecordsForEdits(classDataFormat.Describe(source)).Where(record => !record.IsMonster))
        {
            var group = LegacyClassDefaults.Group(record);
            if (group < 0) continue;
            var maximumRank = group switch { 3 => 4, 4 => 6, 5 or 6 => 8, _ => 0 };
            var types = new[] { record.PrimaryWeaponType, record.SecondaryWeaponType }
                .Where(type => type is >= 5 and <= 7).Distinct().ToArray();
            var count = types.Length switch
            {
                0 => 0,
                2 => 2,
                _ => group == 6 ? 2 : group is 4 or 5 ? random.Next(1, 3) : 1
            };
            if (types.Length == 2)
                Array.Sort(types, (left, right) => SpellOrder(left).CompareTo(SpellOrder(right)));

            for (var slot = 0; slot < ClassDataLayout.DefaultSpellOffsets.Count; slot++)
            {
                var spell = 38;
                if (slot < count)
                {
                    var pool = MapBattleSpellRandomizer.GetOffensiveSpellPool(types[slot % types.Length], maximumRank);
                    spell = pool[random.Next(pool.Length)];
                }
                bytes[ClassDataLayout.RecordPosition(record.Index, ClassDataLayout.DefaultSpellOffsets[slot])] = (byte)spell;
            }
        }
        return source with { Bytes = bytes };

        static int SpellOrder(byte type) => type == 6 ? 8 : type;
    }
}
