using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

internal static class LegacyAbilityPool
{
    private static readonly byte[][] BySkill =
    [
        [0, 1, 2, 3, 4, 35, 36, 37, 38, 39, 40, 48, 56, 64, 65, 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 78, 79, 80, 81, 82, 83, 84, 85, 86, 87, 89, 90, 91, 92, 93, 94, 95, 96, 97, 98, 99, 100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118, 119, 120, 123, 127, 128, 129, 133, 134, 135, 136, 137, 138, 140, 141, 142, 143, 144, 145, 146, 147, 149, 150, 151, 152, 153, 155, 156, 157, 159, 160, 161, 162, 163, 177, 178, 179, 181, 182, 183, 185, 192, 194, 195, 196, 200, 202, 203, 204, 205, 207, 208, 209, 210, 211, 212, 213, 214, 215, 216, 217, 218, 219, 220, 221, 227, 228, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 241, 242, 243, 244, 245, 248, 250, 251],
        [5, 6, 7, 8, 9, 35, 36, 37, 38, 39, 41, 49, 57, 64, 65, 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 78, 79, 80, 81, 82, 83, 84, 85, 86, 87, 89, 90, 91, 92, 93, 94, 95, 96, 97, 98, 99, 100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118, 119, 120, 121, 127, 128, 129, 133, 134, 135, 136, 137, 138, 140, 141, 142, 143, 144, 145, 146, 147, 149, 150, 151, 152, 153, 155, 156, 157, 159, 160, 161, 162, 163, 164, 177, 178, 181, 182, 183, 185, 192, 194, 195, 196, 200, 202, 203, 204, 205, 207, 208, 209, 210, 211, 212, 213, 214, 215, 216, 217, 218, 219, 220, 221, 227, 228, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 241, 242, 243, 244, 245, 248, 250, 251],
        [10, 11, 12, 13, 14, 35, 36, 37, 38, 39, 42, 50, 58, 64, 65, 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 78, 79, 80, 81, 82, 83, 84, 85, 86, 87, 89, 90, 91, 92, 93, 94, 95, 96, 97, 98, 99, 100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118, 119, 120, 122, 127, 128, 129, 133, 134, 135, 136, 137, 138, 140, 141, 142, 143, 144, 145, 146, 147, 149, 150, 151, 152, 153, 155, 156, 157, 159, 160, 161, 162, 163, 165, 177, 178, 181, 182, 183, 185, 192, 194, 195, 196, 200, 202, 203, 204, 205, 207, 208, 209, 210, 211, 212, 213, 214, 215, 216, 217, 218, 219, 220, 221, 227, 228, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 241, 242, 243, 244, 245, 248, 250, 251],
        [15, 16, 17, 18, 19, 35, 36, 37, 38, 39, 43, 51, 59, 64, 65, 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 78, 79, 80, 81, 82, 83, 84, 85, 86, 87, 89, 90, 91, 92, 93, 94, 95, 96, 97, 98, 99, 100, 101, 102, 103, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118, 119, 120, 125, 127, 128, 129, 133, 134, 135, 136, 137, 138, 140, 141, 142, 143, 144, 145, 146, 147, 149, 150, 151, 152, 153, 155, 156, 157, 159, 160, 161, 162, 163, 166, 167, 177, 178, 181, 182, 183, 185, 192, 194, 195, 196, 200, 202, 203, 204, 205, 207, 208, 209, 210, 211, 212, 213, 214, 215, 216, 217, 218, 219, 220, 221, 227, 228, 229, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 242, 243, 244, 245, 248, 250, 251],
        [20, 21, 22, 23, 24, 35, 36, 37, 38, 39, 44, 52, 60, 64, 65, 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 78, 79, 80, 81, 82, 83, 84, 85, 86, 87, 89, 90, 91, 92, 93, 94, 95, 96, 97, 98, 99, 100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118, 119, 120, 126, 127, 128, 129, 133, 134, 135, 136, 137, 138, 140, 141, 142, 143, 144, 145, 146, 147, 149, 150, 151, 152, 153, 155, 156, 157, 159, 160, 161, 162, 163, 171, 177, 178, 181, 182, 183, 185, 192, 194, 195, 196, 200, 202, 203, 204, 205, 207, 208, 209, 210, 211, 212, 213, 214, 215, 216, 217, 218, 219, 220, 221, 227, 228, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 241, 242, 243, 244, 245, 248, 250, 251],
        [25, 26, 27, 28, 29, 35, 36, 37, 38, 39, 45, 53, 61, 64, 66, 67, 68, 69, 70, 71, 72, 73, 74, 75, 77, 78, 79, 80, 81, 82, 83, 84, 85, 86, 88, 89, 90, 91, 92, 93, 94, 95, 96, 97, 98, 99, 100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118, 119, 120, 124, 127, 128, 129, 130, 133, 134, 135, 136, 137, 138, 140, 141, 142, 143, 144, 145, 146, 147, 149, 150, 151, 152, 153, 155, 156, 157, 159, 160, 161, 162, 163, 168, 172, 177, 178, 180, 181, 182, 183, 184, 185, 192, 194, 195, 196, 200, 202, 203, 204, 205, 207, 208, 209, 210, 211, 212, 213, 214, 215, 216, 217, 218, 219, 220, 221, 222, 227, 228, 243, 244, 245, 248, 250, 251],
        [30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 46, 54, 62, 64, 66, 67, 68, 69, 70, 71, 72, 73, 74, 75, 77, 78, 79, 80, 81, 82, 83, 84, 85, 86, 88, 89, 90, 91, 92, 93, 94, 95, 96, 97, 98, 99, 100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118, 119, 120, 124, 127, 128, 129, 132, 133, 134, 135, 136, 137, 138, 139, 140, 141, 142, 143, 144, 145, 146, 147, 149, 150, 151, 152, 153, 155, 156, 157, 159, 160, 161, 162, 163, 170, 174, 175, 176, 177, 178, 180, 181, 182, 183, 184, 185, 192, 194, 195, 196, 200, 202, 203, 204, 205, 207, 208, 209, 210, 211, 212, 213, 214, 215, 216, 217, 218, 219, 220, 221, 224, 227, 228, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 243, 244, 245, 248, 250, 251],
        [25, 26, 27, 28, 29, 35, 36, 37, 38, 39, 47, 55, 63, 64, 66, 67, 68, 69, 70, 71, 72, 73, 74, 75, 77, 78, 79, 80, 81, 82, 83, 84, 85, 86, 88, 89, 90, 91, 92, 93, 94, 95, 96, 97, 98, 99, 100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118, 119, 120, 124, 127, 128, 129, 131, 133, 134, 135, 136, 137, 138, 140, 141, 142, 143, 144, 145, 146, 147, 149, 150, 151, 152, 153, 155, 156, 157, 159, 160, 161, 162, 163, 169, 173, 177, 178, 180, 181, 182, 183, 184, 185, 192, 194, 195, 196, 200, 202, 203, 204, 205, 207, 208, 209, 210, 211, 212, 213, 214, 215, 216, 217, 218, 219, 220, 221, 223, 227, 228, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 243, 244, 245, 248, 250, 251],
        [35, 36, 37, 38, 39, 64, 67, 68, 69, 70, 71, 72, 73, 74, 75, 78, 79, 80, 81, 82, 83, 84, 85, 86, 89, 90, 91, 92, 93, 94, 95, 96, 97, 98, 99, 100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118, 119, 120, 127, 128, 129, 133, 134, 135, 136, 137, 138, 140, 141, 142, 143, 144, 145, 146, 147, 149, 150, 151, 152, 153, 155, 156, 157, 159, 160, 161, 162, 163, 177, 178, 181, 182, 183, 185, 192, 194, 195, 196, 200, 202, 203, 204, 205, 207, 208, 209, 210, 211, 212, 213, 214, 215, 216, 217, 218, 219, 220, 221, 227, 228, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 243, 244, 245, 248, 250, 251]
    ];

    public static byte PickGeneric(Random random) => BySkill[8][random.Next(BySkill[8].Length)];

    public static byte[] ForPersonalAbility(byte[] bytes, int character, RandomizerSettings settings, Random random, ReasonSpellSchools schools)
    {
        var strengths = GetStrengthsWithGeneratedTalent(bytes, character, settings);
        var pool = new List<byte>(BySkill[8]);
        // The legacy matcher only visits skill indexes below the number of strengths.
        for (var skill = 0; skill < Math.Min(strengths.Length, 7); skill++)
        {
            if (!strengths.Contains(skill)) continue;
            var type = skill == 5 ? ResolveReasonType(schools, random, useGenericWithoutReason: false) : skill;
            pool.AddRange(BySkill[type]);
        }
        return pool.Distinct().ToArray();
    }

    private static readonly byte[][] SkillOnly =
    [
        [0, 1, 2, 3, 4, 40, 48, 56, 123, 179],
        [5, 6, 7, 8, 9, 41, 49, 57, 121, 164],
        [10, 11, 12, 13, 14, 42, 50, 58, 122, 165],
        [15, 16, 17, 18, 19, 43, 51, 59, 125, 166, 167, 229],
        [20, 21, 22, 23, 24, 44, 52, 60, 126, 171],
        [25, 26, 27, 28, 29, 45, 53, 61, 130, 168, 172, 222],
        [30, 31, 32, 33, 34, 46, 54, 62, 132, 139, 170, 174, 175, 176, 224],
        [25, 26, 27, 28, 29, 47, 55, 63, 131, 169, 173, 223]
    ];

    public static byte PickWeaponAbility(byte type, Random random, byte[] fallback)
    {
        var pool = type < SkillOnly.Length ? SkillOnly[type] : fallback;
        return pool[random.Next(pool.Length)];
    }

    public static byte PickGenericLearnsetAbility(int skill, Random random)
    {
        var pool = skill is <= 4 or 6
            ? (random.Next(2) == 0 ? BySkill[skill] : SkillOnly[skill])
            : BySkill[8];
        return pool[random.Next(pool.Length)];
    }

    public static byte[] ForMapClass(ClassRecord? unitClass, bool forMastery = false, bool includeSecondary = true)
    {
        IEnumerable<byte> abilities = BySkill[8];
        if (unitClass is not null && (!forMastery || !unitClass.IsMonster))
        {
            if (unitClass.PrimaryWeaponType < 8 && (!forMastery || unitClass.PrimaryWeaponType != 0))
                abilities = abilities.Concat(ForWeaponType(unitClass.PrimaryWeaponType));
            if (includeSecondary && unitClass.SecondaryWeaponType < 8 && (forMastery || unitClass.SecondaryWeaponType != 0))
                abilities = abilities.Concat(ForWeaponType(unitClass.SecondaryWeaponType));
        }
        return abilities.Distinct().ToArray();

        static byte[] ForWeaponType(int type) => BySkill[type];
    }

    public static byte PickForSkill(int skill, Random random, ReasonSpellSchools schools = ReasonSpellSchools.None, bool useGenericWithoutReason = false)
    {
        var type = skill == 5 ? ResolveReasonType(schools, random, useGenericWithoutReason) : skill <= 6 ? skill : 8;
        var pool = BySkill[type];
        return pool[random.Next(pool.Length)];
    }

    private static int ResolveReasonType(ReasonSpellSchools schools, Random random, bool useGenericWithoutReason) =>
        schools switch
        {
            ReasonSpellSchools.Black | ReasonSpellSchools.Dark => random.Next(2) == 0 ? 5 : 7,
            ReasonSpellSchools.Black => 5,
            ReasonSpellSchools.Dark => 7,
            _ => useGenericWithoutReason ? 8 : 7
        };

    public static int[] GetStrengthsWithGeneratedTalent(byte[] bytes, int character, RandomizerSettings settings)
    {
        return GetStrengths(bytes, character)
            .Union(GetGeneratedTalentRecords(bytes, character, settings).Select(record => (int)bytes[record + 3])).ToArray();
    }

    public static IEnumerable<int> GetGeneratedTalentRecords(byte[] bytes, int character, RandomizerSettings settings)
    {
        var allied = CharacterPopulation.IsAlliedLearnedRow(character);
        var talentGenerated = allied
            ? settings.RandomizeCharacterActivities || settings.RandomizeBuddingTalents
            : settings.RandomizeEnemyBuddingTalents;
        var multiple = allied ? settings.AllowMultipleAlliedBuddingTalents : settings.AllowMultipleEnemyBuddingTalents;
        return talentGenerated ? GetActiveTalentRecords(bytes, character, multiple) : [];
    }

    public static IEnumerable<int> GetActiveTalentRecords(byte[] bytes, int character, bool multiple)
    {
        var slots = multiple ? PersonDataLayout.BuddingTalentSlotsPerCharacter : 1;
        for (var slot = 0; slot < slots; slot++)
        {
            var record = PersonDataLayout.BuddingTalentPositionForCharacterSlot(character, slot, 0);
            if (bytes[record + 2] > 0 && bytes[record + 3] < PersonDataLayout.ProficiencyOffsets.Count)
                yield return record;
        }
    }

    public static int[] GetStrengths(byte[] bytes, int character, int skillCount = 11) =>
        Enumerable.Range(0, skillCount)
            .Where(skill => bytes[PersonDataLayout.ProficiencyPosition(character, PersonDataLayout.ProficiencyOffsets[skill])] == 3)
            .ToArray();
}
