using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class CharacterActivityRandomizer
{
    public PersonDataDocument RandomizeFaculty(PersonDataDocument source, bool includeAllies, bool includeEnemies)
    {
        var bytes = (byte[])source.Bytes.Clone();
        foreach (var character in CharacterPopulation.SelectLearnedData(includeAllies, includeEnemies))
        {
            if (CharacterPopulation.GetFacultyTrainingRow(character) is not int row) continue;
            var mask = LegacyAbilityPool.GetStrengths(bytes, character).Aggregate(0, (mask, skill) => mask | (1 << skill));
            WriteMask(PersonDataLayout.FacultyTrainingPosition(row, 0), mask);
            if (character == 43) WriteMask(PersonDataLayout.FacultyTrainingPosition(row + 2, 0), mask);
        }
        return source with { Bytes = bytes };

        void WriteMask(int offset, int mask) => BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), (ushort)mask);
    }

    public PersonDataDocument RandomizeSeminars(PersonDataDocument source, int seed, bool includeAllies, bool includeEnemies)
    {
        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(seed, "seminars");
        foreach (var character in CharacterPopulation.SelectLearnedData(includeAllies, includeEnemies))
        {
            if (CharacterPopulation.GetSeminarRow(character) is not int row) continue;
            var random = rolls.ForSide(CharacterPopulation.IsAlliedLearnedRow(character));
            var skills = LegacyAbilityPool.GetStrengths(bytes, character);
            if (!TryPickTwo(skills, random, out var first, out var second)) continue;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(PersonDataLayout.SeminarPosition(row, 0)), (ushort)((1 << first) | (1 << second)));
        }
        return source with { Bytes = bytes };
    }

    public PersonDataDocument RandomizeGoals(PersonDataDocument source, int seed, bool includeAllies, bool includeEnemies,
        bool useAlliedBuddingTalent = false, bool useEnemyBuddingTalent = false, bool multipleAlliedTalents = false, bool multipleEnemyTalents = false)
    {
        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(seed, "goals");
        foreach (var character in CharacterPopulation.SelectLearnedData(includeAllies, includeEnemies))
        {
            if (CharacterPopulation.GetStudyGoalRow(character) is not int row) continue;
            var skills = LegacyAbilityPool.GetStrengths(bytes, character);
            var allied = CharacterPopulation.IsAlliedLearnedRow(character);
            var random = rolls.ForSide(allied);
            if (allied ? useAlliedBuddingTalent : useEnemyBuddingTalent)
            {
                var talents = LegacyAbilityPool.GetActiveTalentRecords(bytes, character, allied ? multipleAlliedTalents : multipleEnemyTalents)
                    .Select(record => (int)bytes[record + 3]);
                skills = skills.Union(talents).ToArray();
            }
            if (!TryPickTwo(skills, random, out var first, out var second)) continue;
            bytes[PersonDataLayout.GoalPosition(row, 0)] = PersonDataLayout.EncodeStudyGoal(first, second);
        }
        return source with { Bytes = bytes };
    }

    public PersonDataDocument RandomizeBuddingTalents(PersonDataDocument source, int seed, bool includeAllies, bool includeEnemies,
        bool multipleAlliedTalents = false, bool multipleEnemyTalents = false,
        bool randomizeAlliedLessonCounts = false, bool randomizeEnemyLessonCounts = false)
    {
        if (!includeAllies && !includeEnemies) return source;
        var bytes = (byte[])source.Bytes.Clone();
        var rolls = RandomStreams.ForCharacters(seed, "budding-talents");
        var lessonRolls = RandomStreams.ForCharacters(seed, "budding-talent-lessons");
        foreach (var character in CharacterPopulation.SelectLearnedData(includeAllies, includeEnemies))
        {
            var strengths = LegacyAbilityPool.GetStrengths(bytes, character);
            var candidates = Enumerable.Range(0, PersonDataLayout.ProficiencyOffsets.Count).Except(strengths).ToList();
            var allied = CharacterPopulation.IsAlliedLearnedRow(character);
            var random = rolls.ForSide(allied);
            var lessonRandom = lessonRolls.ForSide(allied);
            var multiple = allied ? multipleAlliedTalents : multipleEnemyTalents;
            var randomizeLessons = allied ? randomizeAlliedLessonCounts : randomizeEnemyLessonCounts;
            var slotCount = multiple ? PersonDataLayout.BuddingTalentSlotsPerCharacter : 1;
            var probability = multiple ? 12 : 60;
            for (var slot = 0; slot < slotCount; slot++)
            {
                var offset = PersonDataLayout.BuddingTalentPositionForCharacterSlot(character, slot, 0);
                var record = bytes.AsSpan(offset, PersonDataLayout.BuddingTalentRecordLength);
                if (candidates.Count == 0 || random.Next(100) >= probability)
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(record, 2999);
                    record[2] = 0;
                    record[3..].Fill(byte.MaxValue);
                    continue;
                }

                var candidate = random.Next(candidates.Count);
                var skill = candidates[candidate];
                candidates.RemoveAt(candidate);
                var art = skill < 5 && random.Next(3) < 2 ? CharacterCombatArtRandomizer.PickArt(skill, random) : byte.MaxValue;
                var ability = art == byte.MaxValue || random.Next(2) == 0
                    ? LegacyAbilityPool.PickForSkill(skill, random, useGenericWithoutReason: true)
                    : byte.MaxValue;
                BinaryPrimitives.WriteUInt16LittleEndian(record, (ushort)CharacterPopulation.GetCharacterIndex(character));
                var lessons = randomizeLessons ? lessonRandom.Next(6, 19) : 12;
                record[2] = (byte)(character <= 1 ? lessons / 2 : lessons);
                record[3] = (byte)skill;
                record[4] = art;
                record[5] = ability;
            }
        }
        return source with { Bytes = bytes };
    }

    private static bool TryPickTwo(int[] skills, Random random, out int first, out int second)
    {
        first = second = 0;
        if (skills.Length < 2) return false;
        var index = random.Next(skills.Length);
        var other = random.Next(skills.Length - 1);
        first = skills[index];
        second = skills[other >= index ? other + 1 : other];
        return true;
    }
}
