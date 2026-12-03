using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Generates weapon- and movement-matched class proficiencies with legacy tier ranks.</summary>
public sealed class ClassProficiencyRandomizer(ClassDataFormat format)
{
    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        if (!profile.Settings.RandomizeClassProficiencies) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when class proficiencies are randomized.");
        return Generate(source, profile.Seed.Value);
    }

    internal ClassDataDocument Generate(ClassDataDocument source, int seed)
    {
        var bytes = (byte[])source.Bytes.Clone();
        var random = RandomStreams.Create(seed, "class.proficiencies");
        foreach (var record in LegacyClassDefaults.RecordsForEdits(format.Describe(source)))
        {
            var group = LegacyClassDefaults.Group(record);
            if (group < 0) continue;
            var position = ClassDataLayout.RecordPosition(record.Index, ClassDataLayout.ProficiencyOffset);
            var proficiencies = bytes.AsSpan(position, ClassDataLayout.ProficiencyCount);
            proficiencies.Clear();
            var rank = group switch { 2 => 1, 3 => 2, >= 4 => 3, _ => 0 };
            if (rank == 0) continue;

            var weaponSkills = GetWeaponSkills(record);
            foreach (var skill in weaponSkills) proficiencies[skill] = (byte)rank;
            var typing = bytes[ClassDataLayout.RecordPosition(record.Index, ClassDataLayout.TypingOffset)];
            for (var flag = 1; flag <= 3; flag++)
                if ((typing & (1 << flag)) != 0) proficiencies[flag + 7] = (byte)rank;

            var extras = RollExtraSkills(weaponSkills, group, random);
            var minimumRank = group switch { 5 => 3, 6 => 2, _ => 1 };
            foreach (var skill in extras) proficiencies[skill] = (byte)random.Next(minimumRank, rank + 1);
        }
        return source with { Bytes = bytes };
    }

    internal static int[] GetWeaponSkills(ClassRecord record) =>
        new[] { record.PrimaryWeaponType, record.SecondaryWeaponType == 0 ? byte.MaxValue : record.SecondaryWeaponType }
            .Where(type => type < 8).Select(type => type == 7 ? 5 : (int)type).ToArray();

    private static int[] RollExtraSkills(IReadOnlyList<int> weaponSkills, int group, Random random)
    {
        var count = group switch
        {
            2 => random.Next(3),
            3 => 1,
            4 or 5 => random.Next(2),
            6 => random.Next(4),
            _ => 0
        };
        if (count == 0) return [];
        var candidates = Enumerable.Range(0, 8).Except(weaponSkills).ToArray();
        RandomStreams.Shuffle(random, candidates.AsSpan());
        return candidates[..count];
    }
}
