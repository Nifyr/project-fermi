using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class ClassCertificationRequirementRandomizer(ClassDataFormat classDataFormat)
{
    internal static bool IsEnabled(RandomizerSettings settings) =>
        settings.RandomizeClassCertificationRequirements && (settings.ClassCertificationSkillTiers & ClassTiers.Certification) != ClassTiers.None;

    public ClassDataDocument Transform(ClassDataDocument source, RandomizerProfile profile)
    {
        var tiers = profile.Settings.ClassCertificationSkillTiers & ClassTiers.Certification;
        if (!IsEnabled(profile.Settings)) return source;
        if (profile.Seed is null) throw new InvalidOperationException("A seed is required when class certification requirements are randomized.");
        var bytes = (byte[])source.Bytes.Clone();
        // Use the same proficiency rolls even when their table edits are disabled.
        var proficiencies = new ClassProficiencyRandomizer(classDataFormat).Generate(source, profile.Seed.Value).Bytes;
        var tierRolls = RandomStreams.ForClassTiers(profile.Seed.Value, "class.certification-skills");
        foreach (var record in LegacyClassDefaults.RecordsForEdits(classDataFormat.Describe(source).Where(record => !record.IsMonster)))
        {
            if (record.TierCode is < 1 or > 4) continue;
            var group = LegacyClassDefaults.Group(record);
            if (!LegacyClassDefaults.IncludesTier(tiers, group)) continue;
            var random = tierRolls[group];
            var rules = LegacyClassDefaults.Certification[group];
            var requirements = bytes.AsSpan(ClassDataLayout.CertificationPosition(record.Index, ClassDataLayout.CertificationSkillRankOffset),
                ClassDataLayout.CertificationSkillCount);
            requirements.Clear();
            var skills = ClassProficiencyRandomizer.GetWeaponSkills(record);
            var count = 0;
            foreach (var skill in skills)
            {
                requirements[skill] = (byte)LegacyClassDefaults.Roll(random, rules.MainWeapon);
                count++;
            }

            var typing = bytes[ClassDataLayout.RecordPosition(record.Index, ClassDataLayout.TypingOffset)];
            for (var flag = 1; flag <= 3 && count < 3 && rules.Movement.Max > 0; flag++)
            {
                if ((typing & (1 << flag)) == 0) continue;
                requirements[flag + 7] = (byte)LegacyClassDefaults.Roll(random, rules.Movement);
                count++;
            }

            if (count == 3 || rules.Secondary.Max == 0) continue;
            if (group != 2 && group != 5 && random.Next(3) != 0) continue;
            var proficiencyOffset = ClassDataLayout.RecordPosition(record.Index, ClassDataLayout.ProficiencyOffset);
            var extras = Enumerable.Range(0, 8).Except(skills)
                .Where(skill => proficiencies[proficiencyOffset + skill] != 0).ToArray();
            RandomStreams.Shuffle(random, extras.AsSpan());
            var limit = group == 2 ? 3 - count : 1;
            foreach (var skill in extras.Take(limit))
                requirements[skill] = (byte)LegacyClassDefaults.Roll(random, rules.Secondary);
        }
        return source with { Bytes = bytes };
    }

}
