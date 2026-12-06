using System.Buffers.Binary;
using Fe3hRandomizer.Application;
using Fe3hRandomizer.Formats;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class SkillNumberRandomizerTests
{
    [Fact]
    public void OddsAndMultiplierConversionsHandleBothSidesOfOne()
    {
        Assert.Equal(0.5, SkillNumberRolls.ScaleOdds(0.2, 4), precision: 10);
        Assert.Equal(0, SkillNumberRolls.ScaleOdds(0, 4));
        Assert.Equal(1, SkillNumberRolls.ScaleOdds(1, 4));
        Assert.Equal(1.4, SkillNumberRolls.ScaleMultiplier(1.2, 2), precision: 10);
        Assert.Equal(1 / 3d, SkillNumberRolls.ScaleMultiplier(0.5, 2), precision: 10);
    }

    [Fact]
    public void CrestRatesAreDeterministicAndDescriptionsUseEachVariantsRate()
    {
        var original = CreateData((255, 15), (22, 12));
        var table = new SkillDataFormat().ReadCrests(original);
        for (var id = 0; id < 22; id++)
        {
            var offset = SkillDataFormat.StartOf(table, id);
            original[offset + 4] = 24;
            original[offset + 6] = 70;
            original[offset + 7] = 40;
            original[offset + 8] = 20;
        }
        var skills = (byte[])original.Clone();
        var withoutText = (byte[])original.Clone();
        var descriptions = new Dictionary<int, string>();
        CrestRateRandomizer.Transform(skills, 123, descriptions);
        CrestRateRandomizer.Transform(withoutText, 123, null);

        Assert.Equal(skills, withoutText);
        Assert.False(original.SequenceEqual(skills));
        var seiros = SkillDataFormat.StartOf(table, 2);
        Assert.Equal(24, skills[seiros + 4]);
        Assert.StartsWith($"{skills[seiros + 6]}%", descriptions[16585]);
        Assert.StartsWith($"{skills[seiros + 7]}%", descriptions[16607]);
        Assert.Contains($"{skills[seiros + 8]}% chance", descriptions[11890]);
    }

    [Fact]
    public void AbilityRollsUpdateSharedAmountsAndVisibleTextOnly()
    {
        var original = CreateData((255, 15), (22, 12));
        var items = CreateData([.. Enumerable.Repeat((0, 1), 10), (96, 4)]);
        var format = new SkillDataFormat();
        var table = format.ReadAbilities(original);
        var statuses = format.ReadStatuses(items);
        var descriptions = new Dictionary<int, string>
        {
            [14142] = "Sword Prowess Lv 1",
            [14392] = "Duelist's Blow",
            [14215] = "Hit +20",
            [14515] = "Increases Hit by 20.",
            [14518] = "Grants Str +8 when HP is ≤ 25%.",
            [14547] = "Use Rally to grant Str +4 to an ally.",
            [14584] = "Chance to instantly kill a foe. Trigger % = 0.25×Dex.",
            [14657] = "Use Rally to grant Str +4 to an ally.",
            [14692] = "If unit initiates combat, grants Avo.",
        };
        var messages = new TextBinQualityOfLifeRewriter().Transform(
            TextBinQualityOfLifeRewriterTests.CreateTextBin(14700), descriptions, includeQualityOfLife: false);

        SetAbility(73, 14, 20);
        SetAbility(76, 4, 8);
        var defiant = SkillDataFormat.StartOf(table, 76);
        original[defiant + 6] = 2;
        original[defiant + 13] = 25;
        original[defiant + 14] = 3;
        SetAbility(105, 42, 21);
        SetAbility(142, 51, 25);
        SetAbility(215, 42, 21);
        SetAbility(250, 16, 20);
        var rallyStrength = SkillDataFormat.StartOf(statuses, 21);
        items[rallyStrength] = 4;
        var skills = (byte[])original.Clone();
        var text = new Dictionary<int, string>();

        new AbilityNumberRandomizer(123).Transform(skills, items, messages, text);

        Assert.Equal(20, skills[SkillDataFormat.StartOf(table, 250)]);
        Assert.False(text.ContainsKey(14692));
        var hit = skills[SkillDataFormat.StartOf(table, 73)];
        Assert.Equal(0, hit % 5);
        Assert.Equal($"Increases Hit by {hit}.", text[14515]);
        if (hit != 20) Assert.Equal($"Hit +{hit}", text[14215]);
        Assert.Contains($"{skills[defiant + 13]}%", text[14518]);
        Assert.Equal(3, skills[defiant + 14]);
        Assert.Equal(0, skills[SkillDataFormat.StartOf(table, 142)] % 5);
        Assert.Contains(" × Dex.", text[14584]);
        Assert.Equal($"Use Rally to grant Str +{items[rallyStrength]} to an ally.", text[14547]);
        Assert.Equal(text[14547], text[14657]);
        Assert.Equal(21, skills[SkillDataFormat.StartOf(table, 105)]);

        void SetAbility(int id, byte property, byte value)
        {
            var offset = SkillDataFormat.StartOf(table, id);
            original[offset] = value;
            original[offset + 10] = property;
        }
    }

    private static byte[] CreateData(params (int Count, int Width)[] tables)
    {
        var start = 4 + tables.Length * 8;
        var bytes = new byte[start + tables.Sum(shape => 64 + shape.Count * shape.Width)];
        Write(0, tables.Length);
        for (var i = 0; i < tables.Length; i++)
        {
            var (count, width) = tables[i];
            var length = 64 + count * width;
            Write(4 + i * 8, start);
            Write(8 + i * 8, length);
            Write(start + 4, count);
            Write(start + 8, width);
            start += length;
        }
        return bytes;

        void Write(int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset), value);
    }
}
