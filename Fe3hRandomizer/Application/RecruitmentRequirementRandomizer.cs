using System.Buffers.Binary;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed class RecruitmentRequirementRandomizer(LobbyCommonFormat format)
{
    public LobbyCommonDocument TransformClassRecommendations(LobbyCommonDocument source, PersonDataDocument people,
        ClassDataDocument classes, RandomizerProfile profile)
    {
        EnsureValid(source);
        if (profile.Seed is not int seed) throw new InvalidOperationException("A seed is required for recruitment class recommendations.");
        var selection = new LegacyClassSelection(new ClassDataFormat(), classes);
        var bytes = (byte[])source.Bytes.Clone();
        var table = new ExpandableDataFormat().ReadTable(bytes, LobbyCommonFormat.RecruitmentTableIndex);
        var startingClassRandom = RandomStreams.Create(seed, "recruitment.class-recommendations");
        var progressionRandom = RandomStreams.Create(seed, "recruitment.progression-recommendations");
        for (var row = 0; row < table.EntryCount; row++)
        {
            var entry = checked((int)(table.EntriesOffset + row * table.EntryLength));
            var character = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(entry));
            if (character is not (< 35 or >= 1040 and <= 1043 or 1045 or 1046)) continue;

            var allied = CharacterPopulation.IsAlliedCharacter(character);
            var learnedRow = CharacterPopulation.GetLearnedRow(character);
            var start = allied ? profile.Settings.RandomizeCharacterStartingClasses : profile.Settings.RandomizeEnemyCharacterStartingClasses;
            var progression = allied ? profile.Settings.RandomizeCharacterClassProgression : profile.Settings.RandomizeEnemyCharacterClassProgression;
            var tier = LegacyUnitClassification.GetTier(character);
            var first = tier switch
            {
                0 when progression => 1,
                >= 1 and <= 4 when start => tier,
                _ => -1
            };
            var second = tier switch
            {
                0 or 1 when progression => 2,
                >= 2 and <= 4 when start => tier,
                _ => -1
            };
            if (first < 0 && second < 0) continue;

            var proficiencies = PersonDataLayout.ProficiencyOffsets
                .Select(offset => people.Bytes[PersonDataLayout.ProficiencyPosition(learnedRow, offset)]).ToArray();
            WriteRecommendation(first, 6, tier == 0 ? progressionRandom : startingClassRandom);
            WriteRecommendation(second, 8, tier <= 1 ? progressionRandom : startingClassRandom);

            void WriteRecommendation(int targetTier, int offset, Random random)
            {
                var selected = selection.PickBestClass(targetTier, proficiencies, random);
                if (selected != byte.MaxValue) bytes[entry + offset] = selected;
            }
        }
        return source with { Bytes = bytes };
    }

    public LobbyCommonDocument Transform(LobbyCommonDocument source, int seed)
    {
        EnsureValid(source);
        var bytes = (byte[])source.Bytes.Clone();
        var table = new ExpandableDataFormat().ReadTable(bytes, LobbyCommonFormat.RecruitmentTableIndex);
        var random = RandomStreams.Create(seed, "recruitment.requirements");
        for (var row = 0; row < table.EntryCount; row++)
        {
            var entry = checked((int)(table.EntriesOffset + row * table.EntryLength));
            if (BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(entry)) > 25) continue;
            if (bytes[entry + 9] < 9)
            {
                var stat = random.Next(8);
                bytes[entry + 9] = (byte)(stat == 7 ? 8 : stat);
                bytes[entry + 13] = (byte)random.Next(10, 21);
            }
            if (bytes[entry + 10] < 11)
            {
                bytes[entry + 10] = (byte)random.Next(11);
                bytes[entry + 11] = (byte)random.Next(4, 7);
            }
        }
        return source with { Bytes = bytes };
    }

    private void EnsureValid(LobbyCommonDocument source)
    {
        if (!format.Validate(source).IsValid || !format.ValidateRecruitmentTable(source).IsValid)
            throw new InvalidOperationException("A validated lobby-common recruitment table is required.");
    }
}
