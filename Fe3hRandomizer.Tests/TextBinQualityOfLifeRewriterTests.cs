using System.Buffers.Binary;
using System.Text;
using Fe3hRandomizer.Application;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class TextBinQualityOfLifeRewriterTests
{
    [Fact]
    public void RebuildsEnglishTextBinAndAllowsGeneratedTextToGrow()
    {
        var source = CreateTextBin(1_030);
        var output = new TextBinQualityOfLifeRewriter().Transform(source);

        new TextBinRandomizer().Validate(output);
        Assert.True(output.Length > source.Length);
        Assert.Equal("Growth Rates", ReadEnglishLine(output, 1_029));
        Assert.Equal(ReadLanguage(source, 0), ReadLanguage(output, 0));
        Assert.Equal(ReadLanguage(output, 1), ReadLanguage(output, 2));
    }

    [Fact]
    public void CrestOfGautierTooltipUsesTheLegacyMajorCrestPercentage()
    {
        var output = new TextBinQualityOfLifeRewriter().Transform(CreateTextBin(16_622));

        Assert.Equal("70% chance to raise Mt by 5 with combat arts.", ReadEnglishLine(output, 16_596));
        Assert.Equal("40% chance to raise Mt by 5 with combat arts.", ReadEnglishLine(output, 16_618));
    }

    [Fact]
    public void CountsEmptyAndControlCodedSlotsWhenApplyingIndexedRewrites()
    {
        var source = CreateTextBin(1_030);
        var table = (int)BinaryPrimitives.ReadUInt32LittleEndian(source.AsSpan(12)) + 12;
        var pointerBase = table + 17;
        var textBase = pointerBase + 1_030 * 4;
        source[textBase] = 0;
        source[textBase + 2] = 0x1b;

        var output = new TextBinQualityOfLifeRewriter().Transform(source);

        Assert.Equal("", ReadEnglishLine(output, 0));
        Assert.Equal("\x1b", ReadEnglishLine(output, 1));
        Assert.Equal("Growth Rates", ReadEnglishLine(output, 1_029));
    }

    [Fact]
    public void ShufflesEligibleStringsAcrossTableBoundariesWithinOneFile()
    {
        var source = CreateTextBin(1, tableCount: 2);

        var output = new TextBinRandomizer().Transform(source, 42);

        Assert.Equal("b", ReadEnglishLine(output, 0, tableIndex: 0));
        Assert.Equal("a", ReadEnglishLine(output, 0, tableIndex: 1));
        Assert.Equal(ReadLanguage(output, 1), ReadLanguage(output, 2));
    }

    [Fact]
    public void ShuffleCanKeepSingleLineLengthsAndMultilineCountsInTheirLegacyBands()
    {
        var lines = new[] { "ab", "cd", "abcde", "fghij", "a\nb", "one\ntwo\nthree", "a\nb\nc\nd" };
        var source = new TextBinQualityOfLifeRewriter().Transform(CreateTextBin(lines.Length),
            lines.Select((line, index) => (line, index)).ToDictionary(item => item.index, item => item.line));
        var randomizer = new TextBinRandomizer();
        var output = randomizer.Transform(source, 42, preserveStringLengths: true);
        var actual = Enumerable.Range(0, lines.Length).Select(index => ReadEnglishLine(output, index)).ToArray();

        Assert.Equal(lines[..2].Order(), actual[..2].Order());
        Assert.Equal(lines[2..4].Order(), actual[2..4].Order());
        Assert.Equal(lines[4..6].Order(), actual[4..6].Order());
        Assert.Equal(lines[6], actual[6]);
        Assert.Equal(ReadLanguage(output, 1), ReadLanguage(output, 2));
    }

    [Fact]
    public void NameSubstitutionDoesNotRenameALabelTwice()
    {
        var rewriter = new TextBinQualityOfLifeRewriter();
        var source = rewriter.Transform(CreateTextBin(1), new Dictionary<int, string> { [0] = "Yuri met Claude." });
        var output = rewriter.ReplaceEnglishText(source, new Dictionary<string, string> { ["Yuri"] = "Claude", ["Claude"] = "Yuri" });

        Assert.Equal("Claude met Yuri.", ReadEnglishLine(output, 0));
    }

    [Fact]
    public void GeneratesCertificationDescriptionsFromTheOutputTierBytes()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.TierRequirementPosition(1)] = 6;
        bytes[ClassDataLayout.TierRequirementPosition(2)] = 12;
        bytes[ClassDataLayout.TierRequirementPosition(3)] = 24;
        bytes[ClassDataLayout.TierRequirementPosition(4)] = 36;

        var text = TextBinQualityOfLifeRewriter.CreateTierRequirementText(new(ClassDataDocument.ExpectedFileName, bytes));

        Assert.Contains("Level 6", text[2767]);
        Assert.Contains("Level 12", text[3487]);
        Assert.Contains("Level 24", text[22419]);
        Assert.Contains("Lv. 36", text[3490]);
    }

    [Fact]
    public void GeneratesSeededScentTextFromDisplayedCharacterNames()
    {
        var names = new Dictionary<int, string> { [2] = "Dimitri", [36] = "Edelgard", [49] = "Jeritza", [1040] = "Yuri", [1041] = "Balthus", [1042] = "Constance", [1043] = "Hapi", [1046] = "Anna" };
        var first = TextBinQualityOfLifeRewriter.CreateScentText(names, 8128);
        var second = TextBinQualityOfLifeRewriter.CreateScentText(names, 8128);

        Assert.Equal(first, second);
        Assert.Contains("Dimitri", first[17341]);
        Assert.Contains("Edelgard", first[17375]);
        Assert.Contains("Yuri", first[17539]);
    }

    [Fact]
    public void GeneratesClassGrowthDescriptionsFromSignedOutputBonuses()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.PlayerGrowthPosition(0, 20)] = 10;
        bytes[ClassDataLayout.PlayerGrowthPosition(0, 21)] = unchecked((byte)-5);
        bytes[ClassDataLayout.PlayerGrowthPosition(0, 28)] = 3;
        bytes[ClassDataLayout.PlayerGrowthPosition(1, 20)] = 15;

        var text = TextBinQualityOfLifeRewriter.CreateClassGrowthText(new(ClassDataDocument.ExpectedFileName, bytes), [0]);

        Assert.Equal("Growth rate bonuses:\n+10% HP, -5% Str, +3% Mv.", text[10460]);
        Assert.Single(text);
    }

    [Fact]
    public void GeneratesCharacterGrowthBandsFromLegacyDefaultRanges()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes[PersonDataLayout.CharacterGrowthPosition(0, 41)] = 65;
        bytes[PersonDataLayout.CharacterGrowthPosition(0, 60)] = 15;
        var text = TextBinQualityOfLifeRewriter.CreateCharacterGrowthText(new(PersonDataDocument.ExpectedFileName, bytes));

        Assert.Equal("Great\nAverage\nBad\n", text[19829]);
        Assert.Contains("65 HP", text[19875]);
        Assert.Contains("15 Str", text[19875]);
        Assert.Contains("Total: 80", text[19875]);
    }

    [Fact]
    public void TeaTopicHintsSkipReservedSlotsAndUseTheFullLegacyPools()
    {
        const int firstMessage = 21687;
        var generated = TextBinQualityOfLifeRewriter.CreateTeaTopicText(42);
        var expectedTopics = Enumerable.Range(0, 66)
            .Concat(Enumerable.Range(100, 43).Except([133, 135, 140]));
        Assert.Equal(expectedTopics.Select(topic => firstMessage + topic), generated.Keys.Order());
        Assert.All(generated.Where(entry => entry.Key >= firstMessage + 100),
            entry => Assert.Equal("Your specific smell...", entry.Value));

        var randomized = Enumerable.Range(0, 128)
            .SelectMany(seed => TextBinQualityOfLifeRewriter.CreateTeaTopicText(seed)).ToArray();
        Assert.Equal(54, randomized.Where(entry => entry.Key < firstMessage + 25).Select(entry => entry.Value).Distinct().Count());
        Assert.Equal(87, randomized.Where(entry => entry.Key >= firstMessage + 25 && entry.Key < firstMessage + 66)
            .Select(entry => entry.Value).Distinct().Count());
    }

    [Fact]
    public void MovementGrowthContributesToTheTotalEvenWhenItsRatingIsHidden()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes[PersonDataLayout.CharacterGrowthPosition(0, 41)] = 65;
        bytes[PersonDataLayout.CharacterGrowthPosition(38, 41)] = 65;
        bytes[PersonDataLayout.CharacterMovementGrowthPosition(0)] = 3;
        bytes[PersonDataLayout.CharacterMovementGrowthPosition(38)] = 1;
        var people = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var vanilla = TextBinQualityOfLifeRewriter.CreateCharacterGrowthText(people);
        var allies = TextBinQualityOfLifeRewriter.CreateCharacterGrowthText(people, includeAlliedMovementGrowth: true);
        var enemies = TextBinQualityOfLifeRewriter.CreateCharacterGrowthText(people, includeEnemyMovementGrowth: true);

        Assert.DoesNotContain("Mv", vanilla[19875]);
        Assert.EndsWith("Total: 68", vanilla[19875]);
        Assert.Contains("3 Mv", allies[19875].Split('\n')[0]);
        Assert.EndsWith("Total: 68", allies[19875]);
        Assert.Equal(vanilla[19875 + 38], allies[19875 + 38]);
        Assert.Equal(vanilla[19875], enemies[19875]);
        Assert.Contains("1 Mv", enemies[19875 + 38].Split('\n')[0]);
        Assert.EndsWith("Total: 66", enemies[19875 + 38]);
    }

    internal static byte[] CreateTextBin(int messageCount, int tableCount = 1)
    {
        var tables = Enumerable.Range(0, tableCount).Select(index => CreateTable(messageCount, (byte)('a' + index))).ToArray();
        var tableOffset = 4 + tables.Length * 8;
        var language = new byte[tableOffset + tables.Sum(table => table.Length)];
        BinaryPrimitives.WriteInt32LittleEndian(language, tables.Length);
        for (var index = 0; index < tables.Length; index++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(language.AsSpan(4 + index * 8), tableOffset);
            BinaryPrimitives.WriteInt32LittleEndian(language.AsSpan(8 + index * 8), tables[index].Length);
            tables[index].CopyTo(language, tableOffset);
            tableOffset += tables[index].Length;
        }
        var result = new byte[4 + 3 * 8 + language.Length * 3];
        BinaryPrimitives.WriteUInt32LittleEndian(result, 3);
        var offset = 28;
        for (var index = 0; index < 3; index++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4 + index * 8), (uint)offset);
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(8 + index * 8), (uint)language.Length);
            language.CopyTo(result, offset); offset += language.Length;
        }
        return result;
    }

    private static byte[] CreateTable(int messages, byte letter)
    {
        var headerSize = 17; var pointerBytes = messages * 4; var table = new byte[headerSize + pointerBytes + messages * 2];
        BinaryPrimitives.WriteUInt16LittleEndian(table.AsSpan(4), (ushort)table.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(table.AsSpan(6), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(table.AsSpan(8), (ushort)messages);
        BinaryPrimitives.WriteUInt16LittleEndian(table.AsSpan(10), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(table.AsSpan(12), (uint)headerSize);
        for (var index = 0; index < messages; index++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(table.AsSpan(headerSize + index * 4), (uint)(pointerBytes + index * 2));
            table[headerSize + pointerBytes + index * 2] = letter;
        }
        return table;
    }

    internal static string ReadEnglishLine(byte[] bytes, int message, int tableIndex = 0)
    {
        var languageStart = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(12));
        var tableStart = languageStart + (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(languageStart + 4 + tableIndex * 8));
        var headerSize = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(tableStart + 12));
        var relative = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(tableStart + headerSize + message * 4));
        var start = tableStart + headerSize + relative; var end = Array.IndexOf(bytes, (byte)0, start);
        return Encoding.UTF8.GetString(bytes, start, end - start);
    }

    private static byte[] ReadLanguage(byte[] bytes, int index)
    {
        var start = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4 + index * 8));
        var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8 + index * 8));
        return bytes.AsSpan(start, length).ToArray();
    }
}
