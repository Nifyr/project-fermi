using Fe3hRandomizer.Application;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
using System.Buffers.Binary;
using System.Text.Json;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class PersonDataFormatTests
{
    [Fact]
    public void TextBinRandomizer_ShufflesOnlyEligibleEnglishText()
    {
        var bytes = CreateTextBinBytes();
        var randomizer = new TextBinRandomizer();
        randomizer.Validate(bytes);
        var transformed = randomizer.Transform(bytes, 17);

        randomizer.Validate(transformed);
        var lines = Enumerable.Range(0, 4).Select(index =>
        {
            var start = 61 + (int)BinaryPrimitives.ReadUInt32LittleEndian(transformed.AsSpan(61 + index * 4));
            return System.Text.Encoding.UTF8.GetString(transformed, start, Array.IndexOf(transformed, (byte)0, start) - start);
        }).ToArray();
        Assert.Equal(new[] { "one", "three", "two" }, lines.Take(3).Order());
        Assert.Equal("dummy", lines[3]);
    }

    [Fact]
    public void ItemDescriptions_SkipLegacyUnusedSlotsAndIdentifyPhysicalSpells()
    {
        var bytes = CreateItemDataBytes();
        bytes[ItemDataLayout.SpellPosition(0, ItemDataLayout.PropertiesOffset)] = 0;
        bytes[ItemDataLayout.SpellPosition(1, ItemDataLayout.PropertiesOffset)] = 1;
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes);
        var rewriter = new ItemPropertyTextRewriter();
        var format = new ItemDataFormat();

        var descriptions = rewriter.Create(source, format, true, true, false);
        Assert.Contains("Deals physical damage.", descriptions[15042]);
        Assert.DoesNotContain("Deals magic damage.", descriptions[15043]);
        Assert.Contains(11162 + 200, descriptions.Keys);
        Assert.DoesNotContain(11162 + 191, descriptions.Keys);
        Assert.DoesNotContain(11162 + 231, descriptions.Keys);

        var gambits = rewriter.CreateAdvanced(source, format, true, false, false);
        Assert.Equal(40, gambits.Count);
        Assert.DoesNotContain(13820 + 40, gambits.Keys);
    }

    [Fact]
    public void ItemDescriptions_PreserveSpecialArtsAndDescribeMovementOnlyGambits()
    {
        var bytes = CreateItemDataBytes();
        bytes[ItemDataLayout.CombatArtPosition(40, 13)] = 63;
        bytes[ItemDataLayout.GambitPosition(0, ItemDataLayout.StatusEffectOffset)] = 96;
        bytes[ItemDataLayout.GambitExtraPosition(0, 8)] = 4;

        var descriptions = new ItemPropertyTextRewriter().CreateAdvanced(
            new(ItemDataDocument.ExpectedFileName, bytes), new ItemDataFormat(), true, true, true);

        Assert.DoesNotContain(13220 + 40, descriptions.Keys);
        Assert.Equal("No special attributes.", descriptions[13220]);
        Assert.Equal("Uses Reposition on target.", descriptions[13820]);
        Assert.DoesNotContain(16203 + 99, descriptions.Keys);
    }

    [Fact]
    public void AttackFieldSelection_OnlyChangesMightAcrossTheFiveAttackTables()
    {
        var bytes = CreateItemDataBytes();
        var format = new ItemDataFormat();
        var weapons = new WeaponStatRandomizer(format);
        var options = new AttackRandomization(Range: false, StatusEffects: false, Effectiveness: false,
            Uses: false, Might: true, Hit: false, Crit: false, Weight: false, DamageType: false,
            IgnoreDefense: false, LeaveAtOneHp: false, DoubleAttack: false);
        foreach (var (transform, count, position) in new (Func<ItemDataDocument, int, ItemDataDocument>, int, Func<int, int, int>)[]
        {
            ((source, seed) => weapons.Transform(source, seed, options), ItemDataLayout.WeaponRecordCount, ItemDataLayout.WeaponPosition),
            ((source, seed) => weapons.TransformSpells(source, seed, options), ItemDataLayout.SpellRecordCount, ItemDataLayout.SpellPosition),
            ((source, seed) => weapons.TransformTurrets(source, seed, options), ItemDataLayout.TurretRecordCount, ItemDataLayout.TurretPosition),
            ((source, seed) => new GambitRandomizer(format).Transform(source, seed, options), ItemDataLayout.GambitRecordCount, ItemDataLayout.GambitPosition),
            ((source, seed) => new BlowRandomizer(format).Transform(source, seed, options), ItemDataLayout.BlowRecordCount, ItemDataLayout.BlowPosition)
        })
        {
            var mightPositions = Enumerable.Range(0, count).Select(index => position(index, ItemDataLayout.MightOffset)).ToHashSet();
            foreach (var offset in mightPositions) bytes[offset] = 50;
            var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes);
            var output = Enumerable.Range(0, 64).Select(seed => transform(source, seed).Bytes)
                .First(result => mightPositions.Any(offset => result[offset] != bytes[offset]));
            foreach (var offset in Enumerable.Range(0, bytes.Length).Where(offset => !mightPositions.Contains(offset)))
                Assert.Equal(bytes[offset], output[offset]);
        }
    }

    [Fact]
    public void AttackFieldSelection_PreservesBowEffectivenessAndGauntletDoubleAttacksWhenRequested()
    {
        var bytes = CreateItemDataBytes();
        for (var index = 0; index < 200; index++)
            bytes[ItemDataLayout.WeaponPosition(index, ItemDataLayout.WeaponTypeOffset)] = (byte)(index < 100 ? 3 : 4);
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes);
        var randomizer = new WeaponStatRandomizer(new ItemDataFormat());
        var output = randomizer.Transform(source, 42, new(PreserveBows: true, PreserveGauntlets: true));

        Assert.All(Enumerable.Range(0, 100), index => Assert.NotEqual(0, output.Bytes[ItemDataLayout.WeaponPosition(index, ItemDataLayout.EffectivenessOffset)] & 8));
        Assert.All(Enumerable.Range(100, 100), index => Assert.NotEqual(0, output.Bytes[ItemDataLayout.WeaponPosition(index, ItemDataLayout.PropertiesOffset)] & 32));
    }

    [Fact]
    public void TextBinRandomizer_DeclaresSupportedScriptFiles()
    {
        Assert.Equal(new[]
        {
            "patch4/common/common/scrdata.bin",
            "patch1/common/common/gwscrdata.bin",
            "patch4/common/common/tuscrdata.bin",
            "patch4/common/common/btlscrdata.bin"
        }, TextBinRandomizer.ScriptRelativePaths);
    }

    [Fact]
    public void ExpandableDataFormat_ReadsDirectoryAndTableHeaders()
    {
        var bytes = new byte[84];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 1);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 12);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), 72);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(20), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(76), 123);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(80), 456);

        var format = new ExpandableDataFormat();
        var table = Assert.Single(format.ReadTables(bytes));

        Assert.Equal((uint)12, table.Offset); Assert.Equal((uint)72, table.Length);
        Assert.Equal((uint)2, table.EntryCount); Assert.Equal((uint)4, table.EntryLength);
        Assert.Equal((uint)456, BinaryPrimitives.ReadUInt32LittleEndian(format.GetEntry(bytes, table, 1)));
    }

    [Fact]
    public void ExpandableDataFormat_RejectsEntryDataOutsideDeclaredTable()
    {
        var bytes = new byte[76];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 1);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 12);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), 64);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(20), 4);

        var validation = new ExpandableDataFormat().Validate(bytes);
        Assert.False(validation.IsValid);
        Assert.Contains(validation.Diagnostics, diagnostic => diagnostic.Code == "EXPAND001");
    }

    [Fact]
    public void ExpandableDataFormat_ValidatesACharacterizedTableWithoutRequiringOtherTables()
    {
        var bytes = new byte[GrowthDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 8);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 68);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), 187);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(72), 41);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(76), 3);

        var validation = new GrowthDataFormat().ValidateExperienceTable(new(GrowthDataDocument.ExpectedFileName, bytes));

        Assert.True(validation.IsValid);
    }

    [Fact]
    public void ItemDataFormat_RequiresTheCharacterizedFileLengthAndCatalogIndex()
    {
        var validation = new ItemDataFormat().Validate(new(ItemDataDocument.ExpectedFileName, new byte[ItemDataDocument.ExpectedLength - 1]));
        var descriptor = new GameFileCatalog().Get(GameFileId.ItemData);
        Assert.False(validation.IsValid); Assert.Contains(validation.Diagnostics, diagnostic => diagnostic.Code == "ITEM001");
        Assert.Equal((ulong)6, descriptor.Data0Index); Assert.Equal("nx/data/fixed_data.bin", descriptor.ExpectedPatchPath);
    }

    [Fact]
    public void ItemDataFormat_DescribesCharacterizedWeaponFields()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16); WriteTableHeader(bytes, 0, 132, 12064, 500, 24);
        bytes[ItemDataLayout.WeaponPosition(0, ItemDataLayout.WeaponTypeOffset)] = 3;
        bytes[ItemDataLayout.WeaponPosition(0, ItemDataLayout.MaximumRangeOffset)] = 2;
        bytes[ItemDataLayout.WeaponPosition(0, ItemDataLayout.MinimumRangeOffset)] = 1;
        bytes[ItemDataLayout.WeaponPosition(0, ItemDataLayout.MightOffset)] = 12;
        var format = new ItemDataFormat();
        var document = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes);
        Assert.True(format.ValidateWeaponTable(document).IsValid);
        Assert.False(format.Validate(document).IsValid);
        var weapon = format.DescribeWeapons(document)[0];
        Assert.Equal((byte)3, weapon.WeaponType); Assert.Equal((byte)2, weapon.MaximumRange); Assert.Equal((byte)1, weapon.MinimumRange); Assert.Equal((byte)12, weapon.Might);
        Assert.True(weapon.HasOrdinaryRange);
    }

    [Fact]
    public void WeaponStatRandomizer_IsSeededAndTouchesOnlyLegacyStatFields()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16); WriteTableHeader(bytes, 0, 132, 12064, 500, 24);
        foreach (var index in Enumerable.Range(0, 500)) foreach (var field in new[] { 7, 10, 11, 12, 14, 16, 17, 18, 19, 22 }) bytes[ItemDataLayout.WeaponPosition(index, field)] = 50;
        var randomizer = new WeaponStatRandomizer(new ItemDataFormat()); var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes);
        var first = randomizer.Transform(source, 42); var second = randomizer.Transform(source, 42);
        Assert.Equal(first.Bytes, second.Bytes);
        for (var position = 0; position < bytes.Length; position++)
            if (position < ItemDataLayout.WeaponTableOffset || !new[] { 7, 10, 11, 12, 14, 16, 17, 18, 19, 22 }.Contains((position - ItemDataLayout.WeaponTableOffset) % 24)) Assert.Equal(bytes[position], first.Bytes[position]);
        var outputWeapons = new ItemDataFormat().DescribeWeapons(first); var sourceWeapons = new ItemDataFormat().DescribeWeapons(source);
        foreach (var weapon in outputWeapons) Assert.True(weapon.MinimumRange <= weapon.MaximumRange || weapon.MaximumRange >= 100);
        foreach (var pair in sourceWeapons.Zip(outputWeapons))
        {
            Assert.Equal(pair.First.Properties & 0b1101_1000, pair.Second.Properties & 0b1101_1000);
            Assert.InRange(pair.Second.StatusEffect, (byte)0, (byte)96);
            Assert.Equal(0, pair.Second.Effectiveness & 0b1100_0000);
        }
    }

    [Fact]
    public void SpellStatRandomizer_IsSeededAndTouchesOnlyCharacterizedSpellFields()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16);
        WriteTableHeader(bytes, 1, 12196, 976, 38, 24);
        foreach (var index in Enumerable.Range(0, ItemDataLayout.SpellRecordCount)) foreach (var field in new[] { 7, 10, 11, 12, 14, 16, 17, 18, 19, 22 }) bytes[ItemDataLayout.SpellPosition(index, field)] = 50;
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes); var randomizer = new WeaponStatRandomizer(new ItemDataFormat());
        var first = randomizer.TransformSpells(source, 42); var second = randomizer.TransformSpells(source, 42);
        Assert.Equal(first.Bytes, second.Bytes);
        for (var position = 0; position < bytes.Length; position++)
            if (position < ItemDataLayout.SpellTableOffset || !new[] { 7, 10, 11, 12, 14, 16, 17, 18, 19, 22 }.Contains((position - ItemDataLayout.SpellTableOffset) % 24)) Assert.Equal(bytes[position], first.Bytes[position]);
        Assert.Contains(Enumerable.Range(0, ItemDataLayout.SpellRecordCount),
            index => first.Bytes[ItemDataLayout.SpellPosition(index, ItemDataLayout.UsesOffset)] % 5 != 0);
    }

    [Fact]
    public void TurretStatRandomizer_IsSeededAndPreservesTheTurretUsesField()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16);
        WriteTableHeader(bytes, 2, 13172, 136, 3, 24);
        foreach (var index in Enumerable.Range(0, ItemDataLayout.TurretRecordCount)) foreach (var field in new[] { 7, 10, 11, 12, 14, 16, 17, 18, 19, 22 }) bytes[ItemDataLayout.TurretPosition(index, field)] = 50;
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes); var randomizer = new WeaponStatRandomizer(new ItemDataFormat());
        var output = randomizer.TransformTurrets(source, 42);
        Assert.Equal(output.Bytes, randomizer.TransformTurrets(source, 42).Bytes);
        foreach (var index in Enumerable.Range(0, ItemDataLayout.TurretRecordCount)) Assert.Equal(bytes[ItemDataLayout.TurretPosition(index, ItemDataLayout.UsesOffset)], output.Bytes[ItemDataLayout.TurretPosition(index, ItemDataLayout.UsesOffset)]);
    }

    [Fact]
    public void AttackTables_RollDefenseBypassSeparatelyForEachTable()
    {
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, CreateItemDataBytes());
        var format = new ItemDataFormat();
        var weapons = new WeaponStatRandomizer(format);
        var options = new AttackRandomization(Range: false, StatusEffects: false, Effectiveness: false,
            Uses: false, Might: false, Hit: false, Crit: false, Weight: false, DamageType: false,
            IgnoreDefense: true, LeaveAtOneHp: false, DoubleAttack: false);
        var rolls = new[]
        {
            ReadRolls(seed => weapons.Transform(source, seed, options), ItemDataLayout.WeaponPosition),
            ReadRolls(seed => weapons.TransformSpells(source, seed, options), ItemDataLayout.SpellPosition),
            ReadRolls(seed => weapons.TransformTurrets(source, seed, options), ItemDataLayout.TurretPosition),
            ReadRolls(seed => new GambitRandomizer(format).Transform(source, seed, options), ItemDataLayout.GambitPosition),
            ReadRolls(seed => new BlowRandomizer(format).Transform(source, seed, options), ItemDataLayout.BlowPosition)
        };
        Assert.Equal(rolls.Length, rolls.Distinct().Count());

        static string ReadRolls(Func<int, ItemDataDocument> transform, Func<int, int, int> position)
        {
            // Sample the shared row indexes across seeds to observe the rare bypass flag.
            var flags = Enumerable.Range(0, 512).SelectMany(seed =>
            {
                var output = transform(seed);
                return Enumerable.Range(0, ItemDataLayout.TurretRecordCount)
                    .Select(index => (byte)(output.Bytes[position(index, ItemDataLayout.PropertiesOffset)] & 2));
            }).ToArray();
            return Convert.ToHexString(flags);
        }
    }

    [Fact]
    public void ItemDataFormat_DescribesPairedGambitTables()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16);
        WriteTableHeader(bytes, 3, 13308, 1984, 80, 24); WriteTableHeader(bytes, 8, 24428, 1104, 80, 13);
        bytes[ItemDataLayout.GambitPosition(0, ItemDataLayout.MaximumRangeOffset)] = 3;
        bytes[ItemDataLayout.GambitExtraPosition(0, 7)] = 5; bytes[ItemDataLayout.GambitExtraPosition(0, 8)] = 2; bytes[ItemDataLayout.GambitExtraPosition(0, 10)] = 7;
        var gambit = new ItemDataFormat().DescribeGambits(new(ItemDataDocument.ExpectedFileName, bytes))[0];
        Assert.Equal((byte)3, gambit.MaximumRange); Assert.Equal((byte)5, gambit.Uses); Assert.Equal((byte)2, gambit.MovementEffect); Assert.Equal((byte)7, gambit.AreaOfEffect);
    }

    [Fact]
    public void ItemDataFormat_DescribesCharacterizedBattalionFields()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16); WriteTableHeader(bytes, 11, 26224, 11466, 200, 44);
        bytes[ItemDataLayout.BattalionPosition(0, 6)] = 30; bytes[ItemDataLayout.BattalionPosition(0, 8)] = 4; bytes[ItemDataLayout.BattalionPosition(0, 36)] = 7;
        var battalion = new ItemDataFormat().DescribeBattalions(new(ItemDataDocument.ExpectedFileName, bytes))[0];
        Assert.Equal((byte)30, battalion.Endurance); Assert.Equal((sbyte)4, battalion.BaseMagic); Assert.Equal((byte)7, battalion.StatBoostAmount);
    }

    [Fact]
    public void BattalionEnduranceRandomizer_IsSeededAndChangesOnlyEndurance()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16); WriteTableHeader(bytes, 11, 26224, 11466, 200, 44);
        foreach (var index in Enumerable.Range(0, 200)) bytes[ItemDataLayout.BattalionPosition(index, 6)] = 50;
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes); var randomizer = new BattalionEnduranceRandomizer(new ItemDataFormat()); var output = randomizer.Transform(source, 42);
        Assert.Equal(output.Bytes, randomizer.Transform(source, 42).Bytes);
        for (var position = 0; position < bytes.Length; position++) if (position < ItemDataLayout.BattalionTableOffset || (position - ItemDataLayout.BattalionTableOffset) % 44 != 6) Assert.Equal(bytes[position], output.Bytes[position]);
    }

    [Fact]
    public void BattalionBaseBoostRandomizer_IsSeededAndChangesOnlyCharacterizedBoosts()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16); WriteTableHeader(bytes, 11, 26224, 11466, 200, 44);
        foreach (var index in Enumerable.Range(0, 200)) foreach (var field in new[] { 8, 10, 11, 12, 13, 14, 15, 16 }) bytes[ItemDataLayout.BattalionPosition(index, field)] = 20;
        bytes[ItemDataLayout.BattalionPosition(1, 11)] = unchecked((byte)-20);
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes); var randomizer = new BattalionBaseBoostRandomizer(new ItemDataFormat()); var output = randomizer.Transform(source, 42);
        Assert.Equal(output.Bytes, randomizer.Transform(source, 42).Bytes);
        for (var position = 0; position < bytes.Length; position++) if (position < ItemDataLayout.BattalionTableOffset || !new[] { 8, 10, 11, 12, 13, 14, 15, 16 }.Contains((position - ItemDataLayout.BattalionTableOffset) % 44)) Assert.Equal(bytes[position], output.Bytes[position]);
        Assert.All(Enumerable.Range(0, 200), index =>
            Assert.Equal(0, unchecked((sbyte)output.Bytes[ItemDataLayout.BattalionPosition(index, 11)]) % 5));
        Assert.InRange(unchecked((sbyte)output.Bytes[ItemDataLayout.BattalionPosition(1, 11)]), (sbyte)-40, (sbyte)-10);
    }

    [Fact]
    public void BattalionGrowthBoostRandomizer_IsSeededAndPreservesUnrelatedBytes()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16); WriteTableHeader(bytes, 11, 26224, 11466, 200, 44);
        foreach (var index in Enumerable.Range(0, 200)) foreach (var field in new[] { 9, 19, 20, 21, 22, 23, 24, 25 }) bytes[ItemDataLayout.BattalionPosition(index, field)] = 20;
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes); var randomizer = new BattalionGrowthBoostRandomizer(new ItemDataFormat()); var output = randomizer.Transform(source, 42);
        Assert.Equal(output.Bytes, randomizer.Transform(source, 42).Bytes);
        for (var position = 0; position < bytes.Length; position++) if (position < ItemDataLayout.BattalionTableOffset || !new[] { 9, 19, 20, 21, 22, 23, 24, 25 }.Contains((position - ItemDataLayout.BattalionTableOffset) % 44)) Assert.Equal(bytes[position], output.Bytes[position]);
    }

    [Fact]
    public void BattalionRandomizer_RollsBaseAndGrowthBoostMultipliersSeparately()
    {
        var bytes = CreateItemDataBytes();
        const int basePhysicalBoost = 10;
        const int physicalGrowth = 19;
        foreach (var index in Enumerable.Range(0, ItemDataLayout.BattalionRecordCount))
        {
            bytes[ItemDataLayout.BattalionPosition(index, basePhysicalBoost)] = 50;
            bytes[ItemDataLayout.BattalionPosition(index, physicalGrowth)] = 50;
        }
        var format = new ItemDataFormat();
        var randomizer = new BattalionRandomizer(new(format), new(format), new(format), new(format));
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes);
        var result = randomizer.Transform(source, 42, new(Endurance: false, BaseBoosts: true, GrowthBoosts: true, StatBoosts: false));

        Assert.Contains(Enumerable.Range(0, ItemDataLayout.BattalionRecordCount), index =>
            result.Bytes[ItemDataLayout.BattalionPosition(index, basePhysicalBoost)] !=
            result.Bytes[ItemDataLayout.BattalionPosition(index, physicalGrowth)]);
    }

    [Fact]
    public void BattalionStatBudgetRandomizer_UsesTheLegacyCharmOnlyDefault()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16); WriteTableHeader(bytes, 11, 26224, 11466, 200, 44);
        foreach (var index in Enumerable.Range(0, 200)) foreach (var field in Enumerable.Range(28, 9)) bytes[ItemDataLayout.BattalionPosition(index, field)] = 20;
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes); var randomizer = new BattalionStatBudgetRandomizer(new ItemDataFormat()); var output = randomizer.Transform(source, 42);
        Assert.Equal(output.Bytes, randomizer.Transform(source, 42).Bytes);
        for (var index = 0; index < ItemDataLayout.BattalionRecordCount; index++) Assert.All(Enumerable.Range(28, 8), field => Assert.Equal((byte)0, output.Bytes[ItemDataLayout.BattalionPosition(index, field)]));
        for (var position = 0; position < bytes.Length; position++) if (position < ItemDataLayout.BattalionTableOffset || !Enumerable.Range(28, 9).Contains((position - ItemDataLayout.BattalionTableOffset) % 44)) Assert.Equal(bytes[position], output.Bytes[position]);
    }

    [Fact]
    public void BattalionRandomizer_ComposesTheCharacterizedTransformsDeterministically()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16); WriteTableHeader(bytes, 11, 26224, 11466, 200, 44);
        var format = new ItemDataFormat(); var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes);
        var randomizer = new BattalionRandomizer(new(format), new(format), new(format), new(format));
        Assert.Equal(randomizer.Transform(source, 42).Bytes, randomizer.Transform(source, 42).Bytes);
    }

    [Fact]
    public void BattalionRandomizer_AssignsEligibleGambitsAcrossAllRecords()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16); WriteTableHeader(bytes, 11, 26224, 11466, 200, 44);
        bytes[ItemDataLayout.BattalionPosition(0, 39)] = 7; bytes[ItemDataLayout.BattalionPosition(1, 39)] = 12; bytes[ItemDataLayout.BattalionPosition(2, 39)] = 0;
        var format = new ItemDataFormat(); var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes);
        var output = new BattalionRandomizer(new(format), new(format), new(format), new(format)).Transform(source, 42);
        var gambits = Enumerable.Range(0, ItemDataLayout.BattalionRecordCount)
            .Select(index => output.Bytes[ItemDataLayout.BattalionPosition(index, 39)]).ToArray();
        Assert.All(gambits, gambit => Assert.True(gambit < 40 && gambit is not (18 or 20 or 23)));
        Assert.Contains((byte)0, gambits);
        Assert.Contains(gambits, gambit => gambit is not (0 or 7 or 12));
    }

    [Fact]
    public void BattalionRandomizer_CanTargetOnlyEndurance()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16); WriteTableHeader(bytes, 11, 26224, 11466, 200, 44);
        foreach (var index in Enumerable.Range(0, 200)) { bytes[ItemDataLayout.BattalionPosition(index, 6)] = 50; bytes[ItemDataLayout.BattalionPosition(index, 8)] = 25; bytes[ItemDataLayout.BattalionPosition(index, 36)] = 15; }
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes);
        var output = new BattalionRandomizer(new(new ItemDataFormat()), new(new ItemDataFormat()), new(new ItemDataFormat()), new(new ItemDataFormat())).Transform(source, 42, new(true, false, false, false));
        Assert.Equal(bytes[ItemDataLayout.BattalionPosition(0, 8)], output.Bytes[ItemDataLayout.BattalionPosition(0, 8)]);
        Assert.Equal(bytes[ItemDataLayout.BattalionPosition(0, 36)], output.Bytes[ItemDataLayout.BattalionPosition(0, 36)]);
        Assert.Contains(Enumerable.Range(0, 200), index =>
            bytes[ItemDataLayout.BattalionPosition(index, 6)] != output.Bytes[ItemDataLayout.BattalionPosition(index, 6)]);
    }

    [Fact]
    public void BlowRandomizer_IsSeededAndTouchesOnlyCharacterizedFields()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16); WriteTableHeader(bytes, 4, 15292, 1504, 60, 24);
        foreach (var index in Enumerable.Range(0, 60)) foreach (var field in new[] { 7, 10, 12, 14, 16, 17, 22 }) bytes[ItemDataLayout.BlowPosition(index, field)] = 50;
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes); var randomizer = new BlowRandomizer(new ItemDataFormat()); var output = randomizer.Transform(source, 42);
        Assert.Equal(output.Bytes, randomizer.Transform(source, 42).Bytes);
        for (var position = 0; position < bytes.Length; position++) if (position < ItemDataLayout.BlowTableOffset || !new[] { 7, 10, 12, 14, 16, 17, 22 }.Contains((position - ItemDataLayout.BlowTableOffset) % 24)) Assert.Equal(bytes[position], output.Bytes[position]);
    }

    [Fact]
    public void WeaponShopPriceRandomizer_UsesLegacyRoundingAndKeepsAltarPriceAndStockSeparate()
    {
        var bytes = CreateShopDataBytes();
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(172), 1000);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(192), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(196), 77);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(16504), 1000);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(16508), 500);
        bytes[16516] = 1;
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, bytes);
        var randomizer = new WeaponShopPriceRandomizer(new ShopDataFormat());
        var result = randomizer.Transform(source, 42);
        Assert.Equal(result.Bytes, randomizer.Transform(source, 42).Bytes);
        var weaponPrice = BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(172));
        Assert.InRange(weaponPrice, (ushort)500, (ushort)2_000);
        Assert.Equal(0, weaponPrice % 10);
        Assert.Equal((ushort)(Math.Round((weaponPrice / 4) / 10d) * 10), BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(176)));
        Assert.Equal((ushort)1, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(192)));
        Assert.Equal((ushort)77, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(196)));
        Assert.NotEqual((ushort)1000, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(16504)));
        Assert.Equal((byte)1, result.Bytes[16516]);
        var armoriesOnly = randomizer.Transform(source, 42, new(true, false, false, false, false));
        Assert.Equal(weaponPrice, BinaryPrimitives.ReadUInt16LittleEndian(armoriesOnly.Bytes.AsSpan(172)));
        Assert.Equal(bytes.AsSpan(4236).ToArray(), armoriesOnly.Bytes.AsSpan(4236).ToArray());
        var altarOnly = randomizer.Transform(source, 42, new(false, false, false, false, true));
        Assert.Equal(bytes.AsSpan(0, 16504).ToArray(), altarOnly.Bytes.AsSpan(0, 16504).ToArray());
        Assert.NotEqual((ushort)1000, BinaryPrimitives.ReadUInt16LittleEndian(altarOnly.Bytes.AsSpan(16504)));
        var stockOnly = new ShopStockRandomizer(new ShopDataFormat()).Transform(source, 42, new(false, false, false, false, false, true));
        Assert.Equal(bytes.AsSpan(16504, 8).ToArray(), stockOnly.Bytes.AsSpan(16504, 8).ToArray());
    }

    [Fact]
    public void ShopRandomizers_UseLegacyEligibilityAndPriceOverrides()
    {
        var bytes = CreateShopDataBytes();
        const int weapon = 172 + 182 * 20;
        const int excludedEquipment = 4236 + 28 * 16;
        const int consumable = 5100;
        const int excludedItem = 5100 + 16;
        const int namedBattalion = 8364 + 70 * 20;
        const int unnamedBattalion = 8364 + 99 * 20;
        foreach (var offset in new[] { excludedEquipment, excludedItem, unnamedBattalion })
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), 777);
        bytes[consumable + 8] = 51;
        bytes[excludedItem + 8] = byte.MaxValue;
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, bytes);
        var format = new ShopDataFormat();
        var prices = new WeaponShopPriceRandomizer(format).Transform(source, 42).Bytes;
        var stock = new ShopStockRandomizer(format).Transform(source, 42, new(true, true, true, false, false, false)).Bytes;

        Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(prices.AsSpan(weapon)), (ushort)3_750, (ushort)15_000);
        Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(prices.AsSpan(consumable)), (ushort)10_000, (ushort)40_000);
        Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(prices.AsSpan(namedBattalion)), (ushort)1_200, (ushort)5_000);
        Assert.Equal((ushort)7_500, BinaryPrimitives.ReadUInt16LittleEndian(stock.AsSpan(weapon)));
        Assert.InRange(stock[namedBattalion + 15], (byte)1, (byte)15);
        foreach (var (offset, length) in new[] { (excludedEquipment, 16), (excludedItem, 16), (unnamedBattalion, 20) })
        {
            Assert.Equal(bytes.AsSpan(offset, length).ToArray(), prices.AsSpan(offset, length).ToArray());
            Assert.Equal(bytes.AsSpan(offset, length).ToArray(), stock.AsSpan(offset, length).ToArray());
        }
    }

    [Fact]
    public void InfluencerCostRandomizer_IsSeededAndCreatesAMonotonicCostProgression()
    {
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, CreateShopDataBytes()); var output = new InfluencerCostRandomizer(new ShopDataFormat()).Transform(source, 42);
        var costs = Enumerable.Range(0, 6).Select(index => BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(16416 + index * 4, 2))).ToArray();
        Assert.Equal(output.Bytes, new InfluencerCostRandomizer(new ShopDataFormat()).Transform(source, 42).Bytes); Assert.Equal((ushort)0, costs[0]); Assert.True(costs.Zip(costs.Skip(1)).All(pair => pair.First <= pair.Second));
    }

    [Fact]
    public void SaintStatueCostRandomizer_IsSeededAndCreatesFourMonotonicProgressions()
    {
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, CreateShopDataBytes()); var randomizer = new SaintStatueCostRandomizer(new ShopDataFormat()); var output = randomizer.Transform(source, 42);
        Assert.Equal(output.Bytes, randomizer.Transform(source, 42).Bytes);
        foreach (var statue in Enumerable.Range(0, 4))
        {
            var costs = Enumerable.Range(1, 9).Select(level => BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(13944 + (10 * statue + level) * 32, 2))).ToArray();
            Assert.True(costs.Zip(costs.Skip(1)).All(pair => pair.First <= pair.Second));
        }
    }

    [Fact]
    public void SaintStatuePerkRandomizer_IsSeededAndPreservesMonotonicProgressions()
    {
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, CreateShopDataBytes()); var output = new SaintStatuePerkRandomizer(new ShopDataFormat()).Transform(source, 42);
        Assert.Equal(output.Bytes, new SaintStatuePerkRandomizer(new ShopDataFormat()).Transform(source, 42).Bytes);
        foreach (var statue in Enumerable.Range(0, 4))
        {
            foreach (var offset in new[] { 2, 5, 7, 8, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31 })
            {
                var values = Enumerable.Range(1, 9).Select(level => output.Bytes[13944 + (10 * statue + level) * 32 + offset]).ToArray();
                Assert.True(values.Zip(values.Skip(1)).All(pair => pair.First <= pair.Second));
            }
        }
    }

    [Fact]
    public void SaintStatuePerksDoNotDetermineOtherStatueCosts()
    {
        const int seed = 13;
        const int cethleannFirstTier = 13_944 + 32;
        const int cicholFirstTier = 13_944 + 11 * 32;
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, CreateShopDataBytes());
        var format = new ShopDataFormat();
        var costs = new SaintStatueCostRandomizer(format).Transform(source, seed);
        var combined = new SaintStatuePerkRandomizer(format).Transform(costs, seed);

        Assert.Equal(1, combined.Bytes[cethleannFirstTier + 2]);
        Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(combined.Bytes.AsSpan(cicholFirstTier)), (ushort)200, (ushort)500);
    }

    [Fact]
    public void ForgeRecipeRandomizer_IsSeededAndTouchesOnlyCharacterizedRecipeFields()
    {
        var bytes = CreateShopDataBytes();
        foreach (var index in Enumerable.Range(0, 121)) bytes[12428 + index * 12 + 6] = 64;
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, bytes); var output = new ForgeRecipeRandomizer(new ShopDataFormat()).Transform(source, 42);
        Assert.Equal(output.Bytes, new ForgeRecipeRandomizer(new ShopDataFormat()).Transform(source, 42).Bytes);
        for (var position = 0; position < bytes.Length; position++)
        {
            var recipeOffset = position - 12428; var field = recipeOffset >= 0 && recipeOffset < 121 * 12 ? recipeOffset % 12 : -1;
            if (field is not 4 and not 6 and not 8 and not 10 and not 11) Assert.Equal(bytes[position], output.Bytes[position]);
        }
        foreach (var index in Enumerable.Range(0, 121))
        {
            var position = 12428 + index * 12;
            Assert.InRange(output.Bytes[position + 10], (byte)1, (byte)9); Assert.InRange(output.Bytes[position + 11], (byte)2, (byte)10);
        }
    }

    [Fact]
    public void ForgeRecipeRandomizer_CanTargetEachFieldGroupIndependently()
    {
        var bytes = CreateShopDataBytes();
        const int start = 12428;
        const int length = 121 * 12;
        for (var row = 0; row < 121; row++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(start + row * 12), 2_500);
            bytes[start + row * 12 + 6] = 64;
        }
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, bytes);
        var format = new ShopDataFormat();
        var randomizer = new ForgeRecipeRandomizer(format);
        var groups = new (ForgeRandomization Options, int[] Fields)[]
        {
            (new(true, false, false, false), [0, 1]),
            (new(false, true, false, false), [6, 11]),
            (new(false, false, true, false), [4, 8]),
            (new(false, false, false, true), [10])
        };
        var allFields = randomizer.Transform(source, 42, new(true, true, true, true)).Bytes;
        foreach (var (options, fields) in groups)
        {
            var result = randomizer.Transform(source, 42, options).Bytes;
            var changed = Enumerable.Range(0, bytes.Length).Where(index => result[index] != bytes[index]).ToArray();
            Assert.NotEmpty(changed);
            Assert.All(changed, position =>
            {
                Assert.InRange(position, start, start + length - 1);
                Assert.Contains((position - start) % 12, fields);
            });
            for (var position = start; position < start + length; position += 12)
                foreach (var field in fields)
                    Assert.Equal(result[position + field], allFields[position + field]);
        }
        var prices = new WeaponShopPriceRandomizer(format).Transform(source, 42).Bytes;
        Assert.Equal(bytes.AsSpan(start, length).ToArray(), prices.AsSpan(start, length).ToArray());
    }

    [Fact]
    public void CharacterBiographyRandomizer_IsSeededAndTouchesOnlyBiographyFields()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes); var profile = RandomizerProfile.Default with { Seed = 42, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterBiography = true } };
        var output = new CharacterBiographyRandomizer().Transform(source, profile);
        Assert.Equal(output.Bytes, new CharacterBiographyRandomizer().Transform(source, profile).Bytes);
        foreach (var index in Enumerable.Range(0, PersonDataLayout.CharacterCount))
        {
            var position = PersonDataLayout.CharacterTableOffset + index * PersonDataLayout.CharacterRecordLength;
            Assert.InRange(output.Bytes[position + PersonDataLayout.AgeOffset], (byte)9, (byte)73); Assert.InRange(output.Bytes[position + PersonDataLayout.BirthdayMonthOffset], (byte)1, (byte)12); Assert.InRange(output.Bytes[position + PersonDataLayout.PreTimeSkipHeightOffset], (byte)135, (byte)204); Assert.True(output.Bytes[position + PersonDataLayout.PostTimeSkipHeightOffset] >= output.Bytes[position + PersonDataLayout.PreTimeSkipHeightOffset]);
            for (var offset = 0; offset < PersonDataLayout.CharacterRecordLength; offset++) if (offset is not PersonDataLayout.AgeOffset and not PersonDataLayout.BirthdayMonthOffset and not PersonDataLayout.BirthdayDayOffset and not PersonDataLayout.PreTimeSkipHeightOffset and not PersonDataLayout.PostTimeSkipHeightOffset) Assert.Equal(bytes[position + offset], output.Bytes[position + offset]);
        }
    }

    [Fact]
    public void CharacterBiographyRandomizer_CanRandomizeOnlyAges()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        foreach (var index in Enumerable.Range(0, PersonDataLayout.CharacterCount))
        {
            bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.AgeOffset)] = 40;
            bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.BirthdayMonthOffset)] = 6;
            bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.BirthdayDayOffset)] = 15;
            bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.PreTimeSkipHeightOffset)] = 160;
            bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.PostTimeSkipHeightOffset)] = 170;
        }
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with { Seed = 42, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterAges = true } };

        var output = new CharacterBiographyRandomizer().Transform(source, profile);

        foreach (var index in Enumerable.Range(0, PersonDataLayout.CharacterCount))
        {
            Assert.InRange(output.Bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.AgeOffset)], (byte)9, (byte)73);
            Assert.Equal((byte)6, output.Bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.BirthdayMonthOffset)]);
            Assert.Equal((byte)15, output.Bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.BirthdayDayOffset)]);
            Assert.Equal((byte)160, output.Bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.PreTimeSkipHeightOffset)]);
            Assert.Equal((byte)170, output.Bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.PostTimeSkipHeightOffset)]);
        }
    }

    [Fact]
    public void CharacterAnimationRandomizer_IsSeededAndPreservesTheCaneAnimationSet()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength]; var preserved = PersonDataLayout.CharacterRecordPosition(3, PersonDataLayout.NonCombatAnimationSetOffset); bytes[preserved] = 6;
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes); var profile = RandomizerProfile.Default with { Seed = 42, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterAnimations = true } };
        var output = new CharacterAnimationRandomizer().Transform(source, profile);
        Assert.Equal(output.Bytes, new CharacterAnimationRandomizer().Transform(source, profile).Bytes); Assert.Equal((byte)6, output.Bytes[preserved]);
        foreach (var index in Enumerable.Range(0, PersonDataLayout.CharacterCount))
        {
            var position = PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.NonCombatAnimationSetOffset); if (position != preserved) Assert.InRange(output.Bytes[position], (byte)0, (byte)5);
        }
        for (var position = 0; position < bytes.Length; position++) if ((position - PersonDataLayout.CharacterTableOffset) % PersonDataLayout.CharacterRecordLength != PersonDataLayout.NonCombatAnimationSetOffset || position < PersonDataLayout.CharacterTableOffset || position >= PersonDataLayout.CharacterTableOffset + PersonDataLayout.CharacterTableLength) Assert.Equal(bytes[position], output.Bytes[position]);
    }

    [Fact]
    public void CharacterModelDataRandomizer_IsSeededAndTouchesOnlyFourScaleFields()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength]; var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes); var profile = RandomizerProfile.Default with { Seed = 42, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterModelData = true } };
        var output = new CharacterModelDataRandomizer().Transform(source, profile);
        Assert.Equal(output.Bytes, new CharacterModelDataRandomizer().Transform(source, profile).Bytes);
        foreach (var index in Enumerable.Range(0, PersonDataLayout.CharacterCount))
        {
            float Read(int offset) => BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(output.Bytes.AsSpan(PersonDataLayout.CharacterRecordPosition(index, offset), 4)));
            Assert.InRange(Read(PersonDataLayout.ModelScalePreTimeSkipOffset), 0.9f, 1.1f); Assert.InRange(Read(PersonDataLayout.ModelScalePostTimeSkipOffset), 0.95f, 1.05f); Assert.InRange(Read(PersonDataLayout.ModelChestPreTimeSkipOffset), 0.1f, 2.4f); Assert.True(Read(PersonDataLayout.ModelChestPostTimeSkipOffset) >= Read(PersonDataLayout.ModelChestPreTimeSkipOffset));
        }
        for (var position = 0; position < bytes.Length; position++)
        {
            var relative = position - PersonDataLayout.CharacterTableOffset; var field = relative >= 0 && relative < PersonDataLayout.CharacterTableLength ? relative % PersonDataLayout.CharacterRecordLength : -1;
            if (field is < 0 or > 15) Assert.Equal(bytes[position], output.Bytes[position]);
        }
    }

    [Fact]
    public void CharacterAppearanceAndCrests_RollIndependently()
    {
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[PersonDataDocument.ExpectedLength]);
        var settings = RandomizerProfile.Default.Settings with
        {
            RandomizeCharacterAges = true,
            RandomizeCharacterCrests = true,
            RandomizeCharacterAnimations = true,
            RandomizeCharacterModelData = true
        };
        var biography = new CharacterBiographyRandomizer();
        var crests = new CharacterCrestRandomizer();
        var animations = new CharacterAnimationRandomizer();
        var models = new CharacterModelDataRandomizer();
        var rolls = Enumerable.Range(0, 64).Select(seed =>
        {
            var profile = RandomizerProfile.Default with { Seed = seed, Settings = settings };
            var result = biography.Transform(source, profile);
            result = crests.Transform(result, profile);
            result = animations.Transform(result, profile);
            result = models.Transform(result, profile);
            var scale = BinaryPrimitives.ReadSingleLittleEndian(result.Bytes.AsSpan(
                PersonDataLayout.CharacterRecordPosition(0, PersonDataLayout.ModelScalePreTimeSkipOffset)));
            return new float[]
            {
                result.Bytes[PersonDataLayout.CharacterRecordPosition(0, PersonDataLayout.AgeOffset)],
                result.Bytes[PersonDataLayout.CharacterPrimaryCrestPosition(0)] == PersonDataLayout.NoCrest ? 1 : 0,
                result.Bytes[PersonDataLayout.CharacterRecordPosition(0, PersonDataLayout.NonCombatAnimationSetOffset)],
                scale
            };
        }).ToArray();

        // With a shared first draw, all four values rise or stay equal together across seeds.
        for (var first = 0; first < 4; first++)
        for (var second = first + 1; second < 4; second++)
            Assert.Contains(rolls, left => rolls.Any(right => left[first] < right[first] && left[second] > right[second]));
    }

    [Fact]
    public void CharacterPersonalAbilityRandomizer_IsSeededAndWritesOnlyPersonalAbilityFields()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        foreach (var index in Enumerable.Range(0, PersonDataLayout.CharacterLearnedDataRecordCount)) { bytes[PersonDataLayout.SkillPosition(index, 20)] = (byte)index; bytes[PersonDataLayout.SkillPosition(index, 21)] = (byte)(index + 100); }
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes); var profile = RandomizerProfile.Default with { Seed = 42, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterPersonalAbilities = true } };
        var output = new CharacterPersonalAbilityRandomizer().Transform(source, profile);
        Assert.Equal(output.Bytes, new CharacterPersonalAbilityRandomizer().Transform(source, profile).Bytes);
        Assert.All(CharacterPopulation.SelectLearnedData(true, false), index => Assert.InRange(output.Bytes[PersonDataLayout.SkillPosition(index, 20)], (byte)0, (byte)251));
        for (var position = 0; position < bytes.Length; position++) if ((position - PersonDataLayout.SkillTableOffset) % PersonDataLayout.SkillRecordLength is not 20 and not 21 || position < PersonDataLayout.SkillTableOffset || position >= PersonDataLayout.SkillTableOffset + PersonDataLayout.CharacterLearnedDataRecordCount * PersonDataLayout.SkillRecordLength) Assert.Equal(bytes[position], output.Bytes[position]);
    }

    [Fact]
    public void CharacterPersonalAbilityRandomizer_AddsMatchingAbilitiesToTheGenericPool()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        var profile = RandomizerProfile.Default with { Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterPersonalAbilities = true } };
        var randomizer = new CharacterPersonalAbilityRandomizer();
        var position = PersonDataLayout.SkillPosition(0, 20);
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        byte[] swordOnly = [0, 1, 2, 3, 4, 40, 48, 56, 123, 179];
        Assert.DoesNotContain(Enumerable.Range(0, 64), seed => swordOnly.Contains(randomizer.Transform(source, profile with { Seed = seed }).Bytes[position]));
        bytes[PersonDataLayout.ProficiencyPosition(0, 20)] = 3;
        Assert.Contains(Enumerable.Range(0, 64), seed => swordOnly.Contains(randomizer.Transform(source, profile with { Seed = seed }).Bytes[position]));
    }

    [Fact]
    public void CharacterPersonalAbilityRandomizer_CanGenerateOnlyEnemyAbilities()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        for (var index = 0; index < PersonDataLayout.CharacterLearnedDataRecordCount; index++)
        {
            bytes[PersonDataLayout.SkillPosition(index, 20)] = (byte)index;
            bytes[PersonDataLayout.SkillPosition(index, 21)] = (byte)(100 + index);
        }
        var profile = RandomizerProfile.Default with { Seed = 42, Settings = RandomizerProfile.Default.Settings with { RandomizeEnemyCharacterPersonalAbilities = true } };

        var output = new CharacterPersonalAbilityRandomizer().Transform(new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes), profile);

        foreach (var index in CharacterPopulation.SelectLearnedData(true, false))
        {
            Assert.Equal(bytes[PersonDataLayout.SkillPosition(index, 20)], output.Bytes[PersonDataLayout.SkillPosition(index, 20)]);
            Assert.Equal(bytes[PersonDataLayout.SkillPosition(index, 21)], output.Bytes[PersonDataLayout.SkillPosition(index, 21)]);
        }
        Assert.All(CharacterPopulation.SelectLearnedData(false, true), index => Assert.InRange(output.Bytes[PersonDataLayout.SkillPosition(index, 20)], (byte)0, (byte)251));
    }

    [Fact]
    public void RepairRequirementRandomizer_SkipsZeroPriceRowsAndUsesLegacyMaterials()
    {
        var bytes = CreateShopDataBytes();
        const int paid = 172 + 6 * 20;
        const int free = 172 + 7 * 20;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(paid), 100);
        bytes[paid + 13] = 64;
        bytes[free + 13] = 255;
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, bytes); var output = new RepairRequirementRandomizer(new ShopDataFormat()).Transform(source, 42);
        Assert.Equal(output.Bytes, new RepairRequirementRandomizer(new ShopDataFormat()).Transform(source, 42).Bytes);
        for (var position = 0; position < bytes.Length; position++)
        {
            var recordOffset = position - 172; var field = recordOffset >= 6 * 20 && recordOffset < 200 * 20 ? recordOffset % 20 : -1;
            var receivesBasePrice = field is 0 or 1 or 4 or 5 && recordOffset / 20 is >= 182 and <= 189;
            if (!receivesBasePrice && field is not 13 and not 14) Assert.Equal(bytes[position], output.Bytes[position]);
        }
        Assert.InRange(output.Bytes[paid + 13], (byte)64, (byte)71);
        Assert.InRange(output.Bytes[paid + 14], (byte)1, (byte)5);
        Assert.Equal(bytes.AsSpan(free, 20).ToArray(), output.Bytes.AsSpan(free, 20).ToArray());
        Assert.Equal((ushort)7_500, BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(172 + 182 * 20)));
    }

    [Fact]
    public void RepairAndForgeMaterialRollsAreIndependent()
    {
        var bytes = CreateShopDataBytes();
        const int ironSword = 172 + 6 * 20;
        const int firstForgeRecipe = 12_428;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(ironSword), 520);
        bytes[ironSword + 13] = 64;
        bytes[firstForgeRecipe + 6] = 64;
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, bytes);
        var format = new ShopDataFormat();
        var repaired = new RepairRequirementRandomizer(format).Transform(source, 42);
        var forge = new ForgeRecipeRandomizer(format);
        var materialsOnly = new ForgeRandomization(Costs: false, Materials: true, Weapons: false, ProfessorLevel: false);

        var combined = forge.Transform(repaired, 42, materialsOnly);
        var forged = forge.Transform(source, 42, materialsOnly);

        var repairOre = combined.Bytes[ironSword + 13];
        var forgeOre = combined.Bytes[firstForgeRecipe + 6];
        Assert.InRange(repairOre, (byte)64, (byte)71);
        Assert.InRange(forgeOre, (byte)64, (byte)71);
        Assert.NotEqual(repairOre, forgeOre);
        Assert.Equal(forged.Bytes[firstForgeRecipe + 6], forgeOre);
    }

    [Fact]
    public void ShopStockRandomizer_IsSeededAndKeepsOffersInTheirLegacyFunctionGroups()
    {
        var bytes = CreateShopDataBytes(); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(172), 100); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4236), 100); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(5100), 100); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8364), 100); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(15288), 1_000); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(15956), 600); bytes[15958] = 1; BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(16512), 10); bytes[16516] = 1; BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(17576), 12); bytes[17578] = 1; BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(18120), 3); bytes[18122] = 1;
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, bytes); var output = new ShopStockRandomizer(new ShopDataFormat()).Transform(source, 42);
        Assert.Equal(output.Bytes, new ShopStockRandomizer(new ShopDataFormat()).Transform(source, 42).Bytes);
        foreach (var position in Enumerable.Range(0, bytes.Length))
        {
            var weaponOffset = position - 172;
            var weapon = position is 182 or 184 or 188 or 189 or 190
                || weaponOffset / 20 is >= 182 and <= 189 && weaponOffset % 20 is 0 or 1 or 4 or 5 or 10 or 12 or 16 or 17 or 18;
            var equipment = position is >= 4236 and < 5036 && (position - 4236) % 16 is 10 or 12 or 13 or 14 or 15;
            var item = position is >= 5100 and < 8300 && (position - 5100) % 16 is 10 or 12 or 13 or 14 or 15;
            var battalion = position is >= 8364 and < 12364 && (position - 8364) % 20 is >= 15 and <= 18;
            var merchant = position is 15288 or 15289 or 15292 or 15293; var anna = position is 15956 or 15957 or 15958 or 15959; var altarWeapon = position is 16504 or 16505 or 16508 or 16509 or 16512 or 16513 or 16516 or 16519 or 16520 or 16521; var altarEquipment = position is 17568 or 17569 or 17572 or 17573 or 17576 or 17577 or 17578 or 17580 or 17581 or 17582; var altarItem = position is 18112 or 18113 or 18116 or 18117 or 18120 or 18121 or 18122 or 18124 or 18125 or 18126;
            if (!weapon && !equipment && !item && !battalion && !merchant && !anna && !altarWeapon && !altarEquipment && !altarItem) Assert.Equal(bytes[position], output.Bytes[position]);
        }
        Assert.InRange(output.Bytes[184], (byte)0, (byte)2); Assert.InRange(output.Bytes[4248], (byte)0, (byte)2); Assert.InRange(output.Bytes[5112], (byte)0, (byte)2); Assert.InRange(output.Bytes[8379], (byte)1, (byte)15);
        Assert.Contains(BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(15288)), new ushort[] { 1000, 1001, 1002, 1007, 1011, 1012 });
        Assert.Contains(BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(15956)), new ushort[] { 600, 601, 602, 603, 604, 605, 606, 607, 608, 609, 610, 611, 632 });
        Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(16512)), (ushort)1, (ushort)183);
        Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(17576)), (ushort)12, (ushort)42);
        Assert.Contains(BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(18120)), new ushort[] { 3, 4, 6, 157, 158, 159 });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShopStockRandomizer_CanPreserveCertificationSealsInBothShops(bool preserveSeals)
    {
        var bytes = CreateShopDataBytes();
        ushort[] seals = [158, 3, 4, 6, 157, 5, 159];
        const int itemShop = 5100;
        const int altarItems = 18112;
        const int rowSize = 16;
        for (var row = 0; row < seals.Length; row++)
        {
            WriteOffer(itemShop + row * rowSize, seals[row], 12);
            WriteOffer(altarItems + row * rowSize, seals[row], 10);
        }
        var itemShopNonSeal = itemShop + seals.Length * rowSize;
        var altarNonSeal = altarItems + seals.Length * rowSize;
        WriteOffer(itemShopNonSeal, 13, 12);
        WriteOffer(altarNonSeal, 13, 10);

        var options = new ExportOptions(RandomizerSettings.UnchangedExport with
        {
            RandomizeItemShopStock = true,
            RandomizePaganAltarStock = true,
            PreserveShopCertificationSeals = preserveSeals
        });
        var output = new ShopStockRandomizer(new ShopDataFormat())
            .Transform(new(ShopDataDocument.ExpectedFileName, bytes), 42, options.ShopStock).Bytes;

        foreach (var shop in new[] { itemShop, altarItems })
        {
            var originalOffers = bytes.AsSpan(shop, seals.Length * rowSize).ToArray();
            var exportedOffers = output.AsSpan(shop, seals.Length * rowSize).ToArray();
            Assert.Equal(preserveSeals, originalOffers.SequenceEqual(exportedOffers));
        }
        Assert.Equal((ushort)13, BinaryPrimitives.ReadUInt16LittleEndian(output.AsSpan(itemShopNonSeal + 8)));
        Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(output.AsSpan(altarNonSeal + 8)), (ushort)13, (ushort)15);
        Assert.False(bytes.AsSpan(itemShopNonSeal, rowSize).SequenceEqual(output.AsSpan(itemShopNonSeal, rowSize)));
        Assert.False(bytes.AsSpan(altarNonSeal, rowSize).SequenceEqual(output.AsSpan(altarNonSeal, rowSize)));

        void WriteOffer(int position, ushort item, int availabilityOffset)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position + 8), item);
            bytes[position + availabilityOffset] = 1;
            bytes[position + 14] = 2;
        }
    }

    [Fact]
    public void ShopStockRandomizer_UsesSingleCopiesForLimitedAltarEquipment()
    {
        var bytes = CreateShopDataBytes();
        const int equipmentStart = 17568;
        for (var index = 0; index < 30; index++)
            bytes[equipmentStart + index * 16 + 10] = 1;
        var output = new ShopStockRandomizer(new ShopDataFormat()).Transform(
            new(ShopDataDocument.ExpectedFileName, bytes), 42, new(false, false, false, false, false, true));
        var limited = Enumerable.Range(0, 30).Select(row => equipmentStart + row * 16)
            .Where(position => output.Bytes[position + 10] == 2).ToArray();

        Assert.NotEmpty(limited);
        Assert.All(limited, position =>
        {
            Assert.InRange(output.Bytes[position + 12], (byte)0, (byte)1);
            Assert.InRange(output.Bytes[position + 13], (byte)0, (byte)1);
            Assert.Equal((byte)1, output.Bytes[position + 14]);
        });
    }

    [Fact]
    public void ShopStockRandomizer_CanTargetOnlyWeaponShopStock()
    {
        var bytes = CreateShopDataBytes();
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(172), 100);
        bytes[184] = byte.MaxValue;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4_236), 100);
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, bytes);
        var result = new ShopStockRandomizer(new ShopDataFormat()).Transform(source, 42, new ShopStockRandomization(true, false, false, false, false, false));

        Assert.NotEqual(bytes[184], result.Bytes[184]);
        Assert.Equal(bytes.AsSpan(4_236, 16).ToArray(), result.Bytes.AsSpan(4_236, 16).ToArray());
    }

    [Fact]
    public void ShopStockRandomizer_PreservesStockAtOtherAvailabilityLevelsAndCanLimitTheMiddleSlot()
    {
        var bytes = CreateShopDataBytes();
        for (var row = 0; row < 200; row++)
        {
            var offset = 172 + row * 20;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), 100);
            bytes.AsSpan(offset + 16, 3).Fill(77);
        }
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, bytes);
        var result = new ShopStockRandomizer(new ShopDataFormat()).Transform(source, 42, new(true, false, false, false, false, false));
        var offsets = Enumerable.Range(0, 200).Select(row => 172 + row * 20).ToArray();
        Assert.Contains(offsets, offset => result.Bytes[offset + 12] == 2);
        foreach (var offset in offsets.Where(offset => result.Bytes[offset + 12] != 1))
            Assert.Equal(new byte[] { 77, 77, 77 }, result.Bytes.AsSpan(offset + 16, 3).ToArray());
        Assert.Contains(offsets, offset => result.Bytes[offset + 12] == 1
            && result.Bytes[offset + 18] == byte.MaxValue && result.Bytes[offset + 17] is >= 3 and <= 10);
    }

    [Fact]
    public void WeaponShopStockDoesNotDetermineAnotherWeaponsPrice()
    {
        const int seed = 0;
        const int brokenSword = 172 + 20;
        const int ironSword = 172 + 6 * 20;
        var bytes = CreateShopDataBytes();
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(brokenSword), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(ironSword), 520);
        var source = new ShopDataDocument(ShopDataDocument.ExpectedFileName, bytes);
        var format = new ShopDataFormat();
        var prices = new WeaponShopPriceRandomizer(format).Transform(source, seed, new(true, false, false, false, false));
        var combined = new ShopStockRandomizer(format).Transform(prices, seed, new(true, false, false, false, false, false));

        Assert.Equal(1, combined.Bytes[brokenSword + 12]);
        Assert.Equal(800, BinaryPrimitives.ReadUInt16LittleEndian(combined.Bytes.AsSpan(ironSword)));
    }

    [Fact]
    public void BattalionStatBudgetRandomizer_CanIncludeAllStatsWithScaledMovement()
    {
        var bytes = CreateItemDataBytes();
        for (var row = 0; row < ItemDataLayout.BattalionRecordCount; row++)
            bytes[ItemDataLayout.BattalionPosition(row, 36)] = 20;
        var format = new ItemDataFormat();
        var output = new BattalionRandomizer(new(format), new(format), new(format), new(format)).Transform(
            new(ItemDataDocument.ExpectedFileName, bytes), 42, new(false, false, false, true, IncludeAllStatBoosts: true));

        var allStats = Enumerable.Range(0, 200).SelectMany(row => Enumerable.Range(28, 9)
            .Select(field => (Field: field, Value: output.Bytes[ItemDataLayout.BattalionPosition(row, field)]))).ToArray();
        Assert.Contains(allStats, stat => stat.Field < 35 && stat.Value > 0);
        Assert.Contains(allStats, stat => stat.Field == 35 && stat.Value > 0);
        Assert.All(allStats.Where(stat => stat.Field == 35 && stat.Value > 0), stat => Assert.InRange(stat.Value, (byte)1, (byte)4));
    }

    [Fact]
    public void CombatArtStatRandomizer_CanSelectEffectsWithoutRerollingOtherStats()
    {
        var bytes = CreateItemDataBytes();
        bytes[ItemDataLayout.CombatArtPosition(40, 13)] = 63;
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes);
        var output = new CombatArtRandomizer(new ItemDataFormat()).Transform(source, 42,
            new(Avoid: false, Might: false, Crit: false, Hit: false, Effects: true, DurabilityCost: false, Range: false, Effectiveness: false));

        Assert.Contains(Enumerable.Range(0, 80), row => output.Bytes[ItemDataLayout.CombatArtPosition(row, 7)] >= 18);
        Assert.Equal(bytes[ItemDataLayout.CombatArtPosition(40, 7)], output.Bytes[ItemDataLayout.CombatArtPosition(40, 7)]);
        for (var row = 0; row < 80; row++)
        foreach (var field in Enumerable.Range(0, 18).Except([0, 1, 7, 8]))
        {
            var position = ItemDataLayout.CombatArtPosition(row, field);
            Assert.Equal(bytes[position], output.Bytes[position]);
        }
    }

    [Fact]
    public async Task ProfileStore_CombatFieldSelectionsRoundTripAndOlderProfilesKeepAllFields()
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new ProfileStore();
            await File.WriteAllTextAsync(path, """{"SchemaVersion":128,"Seed":42,"Settings":{"RandomizeWeaponStats":true}}""");
            var legacy = await store.LoadAsync(path);
            Assert.Equal(new AttackRandomization(), legacy.Settings.AttackFields);
            Assert.Equal(new CombatArtRandomization(), legacy.Settings.CombatArtFields);
            var selected = legacy with
            {
                Settings = legacy.Settings with
                {
                    AttackFields = legacy.Settings.AttackFields with { Might = false, PreserveGauntlets = true },
                    CombatArtFields = legacy.Settings.CombatArtFields with { Range = false },
                    IncludeAllBattalionStatBoosts = true,
                    AllowNonSealCertificationItems = true,
                    IncludeSupportMightAndCritAvoid = true,
                    PreserveProwessAbilities = true,
                    AllowNonMineralBarrierBreakItems = true
                }
            };
            await store.SaveAsync(selected, path);

            Assert.Equal(selected, await store.LoadAsync(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ProfileStore_IgnoresRetiredStandaloneClassOptions()
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new ProfileStore();
            await store.SaveAsync(RandomizerProfile.Default, path);
            var existingProfile = await File.ReadAllTextAsync(path);
            await File.WriteAllTextAsync(path, existingProfile.Replace("\"Settings\": {",
                "\"Settings\": {\"RandomizeClassMovement\": true, \"RandomizeClassDefaultSpells\": true,"));

            Assert.Equal(RandomizerProfile.Default, await store.LoadAsync(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void CombatArtStatRandomizer_RoundsHitAndAvoidToTheNearestFive()
    {
        var bytes = CreateItemDataBytes();
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes);
        var randomizer = new CombatArtRandomizer(new ItemDataFormat());
        for (var seed = 0; seed < 32; seed++)
        {
            var avoidRandom = RandomStreams.Create(seed, "item.combat-art.avoid");
            var hitRandom = RandomStreams.Create(seed, "item.combat-art.hit");
            var avoid = avoidRandom.NextDouble() < .20 ? RoundFive(avoidRandom.Next(5, 31)) : 0;
            var hit = hitRandom.NextDouble() < .10 ? RoundFive(hitRandom.Next(-30, 31)) : 0;
            var result = randomizer.Transform(source, seed).Bytes;
            Assert.Equal((byte)avoid, result[ItemDataLayout.CombatArtPosition(0, 2)]);
            Assert.Equal((sbyte)hit, unchecked((sbyte)result[ItemDataLayout.CombatArtPosition(0, 5)]));
        }

        static int RoundFive(int value) => (int)Math.Round(value / 5d) * 5;
    }

    [Fact]
    public void GambitRandomizer_IsSeededAndTouchesOnlyCharacterizedPairedFields()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16);
        WriteTableHeader(bytes, 3, 13308, 1984, 80, 24); WriteTableHeader(bytes, 8, 24428, 1104, 80, 13);
        foreach (var index in Enumerable.Range(0, 80)) foreach (var field in new[] { 7, 10, 12, 14, 16, 17, 22 }) bytes[ItemDataLayout.GambitPosition(index, field)] = 50;
        foreach (var index in Enumerable.Range(0, 80)) foreach (var field in new[] { 7, 8, 10 }) bytes[ItemDataLayout.GambitExtraPosition(index, field)] = 50;
        var source = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes); var randomizer = new GambitRandomizer(new ItemDataFormat());
        var output = randomizer.Transform(source, 42); Assert.Equal(output.Bytes, randomizer.Transform(source, 42).Bytes);
        for (var position = 0; position < bytes.Length; position++)
        {
            var mainField = position >= ItemDataLayout.GambitTableOffset && position < ItemDataLayout.GambitTableOffset + (80 * 24) && new[] { 7, 10, 12, 14, 16, 17, 22 }.Contains((position - ItemDataLayout.GambitTableOffset) % 24);
            var extraField = position >= ItemDataLayout.GambitExtraTableOffset && position < ItemDataLayout.GambitExtraTableOffset + (80 * 13) && new[] { 7, 8, 10 }.Contains((position - ItemDataLayout.GambitExtraTableOffset) % 13);
            if (!mainField && !extraField) Assert.Equal(bytes[position], output.Bytes[position]);
        }
    }

    [Fact]
    public async Task GameFileLoader_PrefersInfo0ReplacementByData0Index()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        var patchDirectory = Path.Combine(root, "patch4");
        try
        {
            Directory.CreateDirectory(Path.Combine(patchDirectory, "nx", "data"));
            var replacementBytes = new byte[] { 7, 8, 9 };
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "nx", "data", "fixed_persondata.bin"), replacementBytes);
            var data0 = new byte[Data0Format.EntryLength * 13];
            BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan((12 * Data0Format.EntryLength) + 16), 3);
            var entry = new PatchReplacementEntry(12, 3, 3, "rom:/patch4/nx/data/fixed_persondata.bin");
            var data0Format = new Data0Format();
            var loader = new GameFileLoader(data0Format, new PatchReplacementResolver(data0Format));

            var result = await loader.LoadAsync(new GameFileCatalog().Get(GameFileId.PersonData), new([entry], [], ValidationResult.Success), root, data0, Path.Combine(root, "DATA1.bin"));

            Assert.Equal(GameFileSource.PatchReplacement, result.Source);
            Assert.Equal(replacementBytes, result.Bytes);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task GameFileLoader_ResolvesReplacementFromEarlierPatchDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        try
        {
            var payloadDirectory = Path.Combine(root, "patch3", "nx", "data");
            Directory.CreateDirectory(payloadDirectory);
            var replacementBytes = new byte[] { 3, 2, 1 };
            await File.WriteAllBytesAsync(Path.Combine(payloadDirectory, "example.bin"), replacementBytes);
            var data0 = new byte[Data0Format.EntryLength];
            BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(16), (ulong)replacementBytes.Length);
            var loader = new GameFileLoader(new Data0Format(), new PatchReplacementResolver(new Data0Format()));

            var result = await loader.LoadAsync(new(GameFileId.PersonData, 0, "nx/data/example.bin"), new([new(0, 3, 3, "rom:/patch3/nx/data/example.bin")], [], ValidationResult.Success), root, data0, Path.Combine(root, "DATA1.bin"));

            Assert.Equal(GameFileSource.PatchReplacement, result.Source);
            Assert.Equal(replacementBytes, result.Bytes);
            Assert.Equal(Path.Combine(payloadDirectory, "example.bin"), result.SourceDescription);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task GameFileLoader_FallsBackToData1WhenNoInfo0ReplacementExists()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        try
        {
            var expected = new byte[] { 1, 2, 3, 4 };
            var data1Path = Path.Combine(root, "DATA1.bin");
            await File.WriteAllBytesAsync(data1Path, expected);
            var data0 = new byte[Data0Format.EntryLength];
            BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(8), (ulong)expected.Length);
            BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(16), (ulong)expected.Length);
            var data0Format = new Data0Format();
            var loader = new GameFileLoader(data0Format, new PatchReplacementResolver(data0Format));

            var result = await loader.LoadAsync(new(GameFileId.PersonData, 0, "nx/data/example.bin"), new([], [], ValidationResult.Success), root, data0, data1Path);

            Assert.Equal(GameFileSource.BaseArchive, result.Source);
            Assert.Equal(expected, result.Bytes);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void PatchInfoFormat_ReadsAndValidatesTheObservedHeader()
    {
        var bytes = new byte[16]; BitConverter.GetBytes(1210L).CopyTo(bytes, 0); BitConverter.GetBytes(4062L).CopyTo(bytes, 8);
        var format = new PatchInfoFormat(); var header = format.ReadHeader(bytes);
        Assert.True(format.Validate(header, 348480, 1137360).IsValid);
    }

    [Fact]
    public void PatchInfoFormat_ReadsReplacementAndAdditionPaths()
    {
        var replacement = new byte[PatchInfoFormat.Info0EntryLength]; BitConverter.GetBytes(7UL).CopyTo(replacement, 0); BitConverter.GetBytes(12L).CopyTo(replacement, 8); BitConverter.GetBytes(34L).CopyTo(replacement, 16); System.Text.Encoding.UTF8.GetBytes("rom:/patch4/nx/data/fixed_persondata.bin").CopyTo(replacement, 32);
        var addition = new byte[PatchInfoFormat.Info1EntryLength]; System.Text.Encoding.UTF8.GetBytes("rom:/patch4/new_file").CopyTo(addition, 24);
        var format = new PatchInfoFormat(); Assert.Equal((ulong)7, format.ReadReplacementEntry(replacement).Data0EntryIndex); Assert.Equal(34, format.ReadReplacementEntry(replacement).StoredSize); Assert.Equal("rom:/patch4/new_file", format.ReadAdditionEntry(addition).RomPath);
    }

    [Fact]
    public void Data0Format_ReadsOffsetAndLengthFields()
    {
        var bytes = new byte[32]; BitConverter.GetBytes(32UL).CopyTo(bytes, 0); BitConverter.GetBytes(48UL).CopyTo(bytes, 8); BitConverter.GetBytes(64UL).CopyTo(bytes, 16);
        var entry = new Data0Format().ReadEntry(bytes);
        Assert.Equal(32UL, entry.Data1Offset); Assert.Equal(64UL, entry.StoredLength); Assert.Equal(48UL, entry.UncompressedLength);
    }

    [Fact]
    public void PatchReplacementResolver_ValidatesTheReferencedData0Entry()
    {
        var data0 = new byte[64]; BitConverter.GetBytes(34UL).CopyTo(data0, 48);
        var entry = new PatchReplacementEntry(1, 34, 99, "rom:/patch4/nx/data/fixed_persondata.bin");
        var resolved = new PatchReplacementResolver(new Data0Format()).Resolve(entry, data0);
        Assert.Equal(34UL, resolved.StoredLength);
    }

    [Fact]
    public void PatchInfoFormat_EnumeratesAlignedReplacementEntries()
    {
        var info0 = new byte[PatchInfoFormat.Info0EntryLength * 2];
        System.Text.Encoding.UTF8.GetBytes("rom:/patch4/a").CopyTo(info0, 32);
        System.Text.Encoding.UTF8.GetBytes("rom:/patch4/b").CopyTo(info0, PatchInfoFormat.Info0EntryLength + 32);
        var entries = new PatchInfoFormat().ReadReplacementEntries(info0);
        Assert.Equal("rom:/patch4/b", entries[1].RomPath);
    }

    [Fact]
    public void PatchReplacementResolver_FindsExactlyOneRomPath()
    {
        var resolver = new PatchReplacementResolver(new Data0Format());
        var entry = new PatchReplacementEntry(1, 2, 3, "rom:/patch4/nx/data/fixed_persondata.bin");
        Assert.Equal(entry, resolver.FindByRomPath([entry], "ROM:/PATCH4/NX/DATA/FIXED_PERSONDATA.BIN"));
        Assert.Throws<InvalidDataException>(() => resolver.FindByRomPath([], entry.RomPath));
    }

    [Fact]
    public void PatchInfoFormat_WritesRoundTrippableReplacementEntries()
    {
        var source = new PatchReplacementEntry(17, 139456, 139456, "rom:/patch4/nx/data/fixed_persondata.bin");
        var format = new PatchInfoFormat();
        Assert.Equal(source, format.ReadReplacementEntry(format.CreateReplacementEntry(source)));
    }

    [Fact]
    public void PatchInfoFormat_WritesRoundTrippableHeaderAndAdditionEntries()
    {
        var format = new PatchInfoFormat();
        Assert.Equal(new PatchInfoHeader(3, 4), format.ReadHeader(format.CreateHeader(new PatchInfoHeader(3, 4))));
        var addition = new PatchAdditionEntry("rom:/patch4/new_file") { HeaderValue0 = 12, HeaderValue8 = 64, HeaderValue16 = 1 };
        Assert.Equal(addition, format.ReadAdditionEntry(format.CreateAdditionEntry(addition)));
        var replacement = new PatchReplacementEntry(71, 16777272, 2134400, "rom:/patch4/nx/ui/font/font00_JPN.g1t.gz") { CompressionFlag = 1 };
        Assert.Equal(replacement, format.ReadReplacementEntry(format.CreateReplacementEntry(replacement)));
    }

    [Fact]
    public void PatchMetadataBuilder_ProducesAlignedMetadataAndCounts()
    {
        var metadata = new PatchMetadataBuilder(new PatchInfoFormat()).Build([new(2, 3, 4, "rom:/patch4/a")], [new("rom:/patch4/b")]);
        Assert.Equal(PatchInfoFormat.Info0EntryLength, metadata.Info0.Length);
        Assert.Equal(PatchInfoFormat.Info1EntryLength, metadata.Info1.Length);
        Assert.Equal(new PatchInfoHeader(1, 1), new PatchInfoFormat().ReadHeader(metadata.Info2));
    }

    [Fact]
    public void PatchMetadataMerger_PreservesDistinctIndexesWithTheSamePathAndReplacesByIndex()
    {
        var merger = new PatchMetadataMerger();
        var existing = new[] { new PatchReplacementEntry(1, 2, 3, "rom:/patch4/a"), new PatchReplacementEntry(4, 5, 6, "rom:/patch4/a") };
        var result = merger.MergeReplacements(existing, [new(1, 8, 9, "rom:/patch4/updated-a"), new(2, 7, 7, "rom:/patch4/b")]);
        Assert.Equal(new ulong[] { 1, 2, 4 }, result.Select(entry => entry.Data0EntryIndex));
        Assert.Equal("rom:/patch4/updated-a", Assert.Single(result, entry => entry.Data0EntryIndex == 1).RomPath);
        Assert.Equal("rom:/patch4/a", Assert.Single(result, entry => entry.Data0EntryIndex == 4).RomPath);
    }

    [Fact]
    public async Task ExportVerifier_RejectsUnsortedInfo0AndIncorrectInfo1PayloadSizes()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-patch-verifier-");
        try
        {
            var patch = Path.Combine(root.FullName, "patch4");
            var format = new PatchInfoFormat();
            const string additionPath = "rom:/patch4/example.bin";
            var replacements = new PatchReplacementEntry[] { new(31106, 3, 3, "rom:/patch4/last.bin"), new(83, 3, 3, "rom:/patch4/first.bin") };
            var additions = new PatchAdditionEntry[] { new(additionPath) { HeaderValue0 = 9, HeaderValue8 = 3 }, new("rom:/patch4/placeholder.bin") };
            var metadata = new PatchMetadataBuilder(format).Build(replacements, additions);
            await new PatchMetadataWriter().WriteNewAsync(metadata, patch);
            await File.WriteAllBytesAsync(Path.Combine(patch, "example.bin"), [1, 2, 3]);
            var manifest = new ExportManifest(RandomizerProfile.CurrentSchemaVersion, DateTimeOffset.UtcNow, RandomizerProfile.Default, [], "fe3h-randomizer-manifest.json");
            await File.WriteAllTextAsync(Path.Combine(root.FullName, manifest.ManifestFileName), JsonSerializer.Serialize(manifest));

            var verifier = new ExportVerifier();
            var result = await verifier.VerifyAsync(root.FullName);
            Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "EXPORT019");
            Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "EXPORT013" && diagnostic.Message.Contains(additionPath, StringComparison.Ordinal));

            var repaired = new PatchMetadataBuilder(format).Build(new PatchMetadataMerger().MergeReplacements(replacements, []),
                [additions[0] with { HeaderValue0 = 3 }, additions[1]]);
            await File.WriteAllBytesAsync(Path.Combine(patch, "INFO0.bin"), repaired.Info0);
            await File.WriteAllBytesAsync(Path.Combine(patch, "INFO1.bin"), repaired.Info1);
            Assert.True((await verifier.VerifyAsync(root.FullName)).IsValid);
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public async Task PatchMetadataWorkspace_LoadsAValidatedMetadataSet()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        var patchDirectory = Path.Combine(root, "patch4"); Directory.CreateDirectory(patchDirectory);
        try
        {
            var format = new PatchInfoFormat();
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "INFO0.bin"), format.CreateReplacementEntry(new(1, 2, 3, "rom:/patch4/a")));
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "INFO1.bin"), format.CreateAdditionEntry(new("rom:/patch4/b")));
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "INFO2.bin"), format.CreateHeader(new(1, 1)));
            var data0 = new byte[64]; BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(48), 2);
            await File.WriteAllBytesAsync(Path.Combine(root, "DATA0.bin"), data0);
            var data0Format = new Data0Format();
            var status = await new PatchMetadataWorkspace(format, data0Format, new PatchReplacementResolver(data0Format)).LoadAsync(patchDirectory);
            Assert.True(status.Validation.IsValid); Assert.Single(status.Replacements); Assert.Single(status.Additions);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task PatchMetadataWorkspace_AllowsLogicalReplacementSizeDifferentFromPackedData0Length()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        var patchDirectory = Path.Combine(root, "patch4"); Directory.CreateDirectory(patchDirectory);
        try
        {
            var format = new PatchInfoFormat();
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "INFO0.bin"), format.CreateReplacementEntry(new(0, 3, 3, "rom:/patch4/a")));
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "INFO1.bin"), []);
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "INFO2.bin"), format.CreateHeader(new(1, 0)));
            var data0 = new byte[Data0Format.EntryLength]; BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(16), 2);
            await File.WriteAllBytesAsync(Path.Combine(root, "DATA0.bin"), data0);
            var data0Format = new Data0Format();
            var status = await new PatchMetadataWorkspace(format, data0Format, new PatchReplacementResolver(data0Format)).LoadAsync(patchDirectory);
            Assert.True(status.Validation.IsValid);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task PatchMetadataWorkspace_ReportsMalformedInfo2AsDiagnostic()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        var patchDirectory = Path.Combine(root, "patch4"); Directory.CreateDirectory(patchDirectory);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "INFO0.bin"), []);
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "INFO1.bin"), []);
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "INFO2.bin"), [1]);
            var data0Format = new Data0Format();
            var status = await new PatchMetadataWorkspace(new PatchInfoFormat(), data0Format, new PatchReplacementResolver(data0Format)).LoadAsync(patchDirectory);
            Assert.False(status.Validation.IsValid);
            Assert.Contains(status.Validation.Diagnostics, diagnostic => diagnostic.Code == "PATCHMETA004");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task PatchMetadataWorkspace_RejectsDuplicateData0ReplacementIndices()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        var patchDirectory = Path.Combine(root, "patch4"); Directory.CreateDirectory(patchDirectory);
        try
        {
            var format = new PatchInfoFormat();
            var first = format.CreateReplacementEntry(new(0, 2, 2, "rom:/patch4/a"));
            var second = format.CreateReplacementEntry(new(0, 2, 2, "rom:/patch4/b"));
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "INFO0.bin"), [.. first, .. second]);
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "INFO1.bin"), []);
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "INFO2.bin"), format.CreateHeader(new(2, 0)));
            var data0 = new byte[Data0Format.EntryLength]; BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(16), 2);
            await File.WriteAllBytesAsync(Path.Combine(root, "DATA0.bin"), data0);
            var data0Format = new Data0Format();

            var status = await new PatchMetadataWorkspace(format, data0Format, new PatchReplacementResolver(data0Format)).LoadAsync(patchDirectory);

            Assert.False(status.Validation.IsValid);
            Assert.Contains(status.Validation.Diagnostics, diagnostic => diagnostic.Code == "PATCHMETA005");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task PatchMetadataWriter_WritesNewFilesAndRefusesOverwrite()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        try
        {
            var metadata = new PatchMetadataBuilder(new PatchInfoFormat()).Build([], []); var writer = new PatchMetadataWriter();
            Assert.Equal(3, (await writer.WriteNewAsync(metadata, root)).Count);
            await Assert.ThrowsAsync<IOException>(() => writer.WriteNewAsync(metadata, root));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void PatchReplacementFactory_UpdatesBothSizeFieldsForUncompressedPayloads()
    {
        var existing = new PatchReplacementEntry(9, 139456, 139456, "rom:/patch4/nx/data/fixed_persondata.bin");
        var replacement = new PatchReplacementFactory().Create(existing, new byte[123]);
        Assert.Equal(existing with { UncompressedSize = 123, StoredSize = 123 }, replacement);
        Assert.Throws<InvalidDataException>(() => new PatchReplacementFactory().Create(existing with { CompressionFlag = 1 }, new byte[123]));
    }

    [Fact]
    public async Task PatchLayerExporter_WritesReplacementAndMergedMetadata()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        try
        {
            var entry = new PatchReplacementEntry(1, 3, 3, "rom:/patch4/nx/data/fixed_persondata.bin");
            var status = new PatchMetadataStatus([entry], [], ValidationResult.Success);
            var exporter = new PatchLayerExporter(new PatchReplacementResolver(new Data0Format()), new PatchReplacementFactory(), new PatchMetadataBuilder(new PatchInfoFormat()), new PatchMetadataWriter());
            var written = await exporter.ExportNewAsync(status, [new(1, new byte[] { 1, 2, 3 })], root);
            Assert.Contains(written, path => Path.GetFileName(path) == "fixed_persondata.bin");
            Assert.True(File.Exists(Path.Combine(root, "patch4", "nx", "data", "fixed_persondata.bin")));
            var header = new PatchInfoFormat().ReadHeader(await File.ReadAllBytesAsync(Path.Combine(root, "patch4", "INFO2.bin")));
            Assert.Equal(1, header.ReplacementEntryCount);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task PatchLayerExporter_PreservesInheritedMetadataWhileWritingOnlyPayloadsItOwns()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        try
        {
            var output = Path.Combine(root, "output");
            var updated = new PatchReplacementEntry(1, 5, 5, "rom:/patch4/nx/data/fixed_persondata.bin"); var unrelated = new PatchReplacementEntry(2, 64, 32, "rom:/patch3/nx/data/unrelated.gz") { CompressionFlag = 1 };
            var exporter = new PatchLayerExporter(new PatchReplacementResolver(new Data0Format()), new PatchReplacementFactory(), new PatchMetadataBuilder(new PatchInfoFormat()), new PatchMetadataWriter());
            await exporter.ExportNewAsync(new([updated, unrelated], [new("rom:/patch4/nx/ui/added.bin")], ValidationResult.Success), [new(1, [1, 2, 3])], output);
            var format = new PatchInfoFormat(); var replacements = format.ReadReplacementEntries(await File.ReadAllBytesAsync(Path.Combine(output, "patch4", "INFO0.bin"))); var header = format.ReadHeader(await File.ReadAllBytesAsync(Path.Combine(output, "patch4", "INFO2.bin")));
            Assert.Equal(2, replacements.Count);
            Assert.Equal(updated with { UncompressedSize = 3, StoredSize = 3 }, Assert.Single(replacements, entry => entry.Data0EntryIndex == 1));
            Assert.Equal(unrelated, Assert.Single(replacements, entry => entry.Data0EntryIndex == 2));
            Assert.Equal(1, header.AdditionEntryCount);
            Assert.False(File.Exists(Path.Combine(output, "patch4", "nx", "data", "unrelated.gz")));
            Assert.False(Directory.Exists(Path.Combine(output, "patch4", "nx", "ui")));
            Assert.Equal("rom:/patch4/nx/ui/added.bin", Assert.Single(format.ReadAdditionEntries(await File.ReadAllBytesAsync(Path.Combine(output, "patch4", "INFO1.bin")))).RomPath);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task PatchLayerExporter_UsesIndexedOverlayWhenAnUntouchedReplacementSharesThePath()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        try
        {
            var output = Path.Combine(root, "output");
            var updated = new PatchReplacementEntry(1, 2, 2, "rom:/patch4/nx/data/shared.bin");
            var inherited = new PatchReplacementEntry(2, 2, 2, "rom:/patch4/nx/data/shared.bin");
            var exporter = new PatchLayerExporter(new PatchReplacementResolver(new Data0Format()), new PatchReplacementFactory(), new PatchMetadataBuilder(new PatchInfoFormat()), new PatchMetadataWriter());

            await exporter.ExportNewAsync(new([updated, inherited], [], ValidationResult.Success), [new(1, [1, 2])], output);

            var replacements = new PatchInfoFormat().ReadReplacementEntries(await File.ReadAllBytesAsync(Path.Combine(output, "patch4", "INFO0.bin")));
            Assert.Equal(inherited, Assert.Single(replacements, entry => entry.Data0EntryIndex == 2));
            Assert.Equal("rom:/patch4/.fe3h-randomizer/1/nx/data/shared.bin", Assert.Single(replacements, entry => entry.Data0EntryIndex == 1).RomPath);
            Assert.False(File.Exists(Path.Combine(output, "patch4", "nx", "data", "shared.bin")));
            Assert.Equal([1, 2], await File.ReadAllBytesAsync(Path.Combine(output, "patch4", ".fe3h-randomizer", "1", "nx", "data", "shared.bin")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task PatchLayerExporter_UpdatesBothMetadataEntriesWhenTheyDescribeTheSameScript()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-shared-script-");
        try
        {
            const string relative = "patch4/nx/event/talk_scinario/text/ENG_U/SC05_00_V.bin";
            const string romPath = "rom:/" + relative;
            var existing = new PatchReplacementEntry(10733, 2228, 2228, romPath);
            var addition = new PatchAdditionEntry(romPath) { HeaderValue0 = 2228, HeaderValue8 = 2228 };
            var unrelated = new PatchAdditionEntry("rom:/patch4/nx/ui/example.bin") { HeaderValue0 = 9, HeaderValue8 = 9 };
            var format = new PatchInfoFormat();
            var exporter = new PatchLayerExporter(new PatchReplacementResolver(new Data0Format()), new PatchReplacementFactory(), new PatchMetadataBuilder(format), new PatchMetadataWriter());

            await ExportWriteSet.RunAsync(async writes =>
            {
                await exporter.ExportNewAsync(new([existing], [addition, unrelated], ValidationResult.Success),
                    [new(10733, [1, 2, 3], ".fe3h-randomizer/archive-text/10733.bin")], root.FullName, writes, default, inheritMetadata: true);
                return writes.Paths;
            });

            Assert.Equal([1, 2, 3], await File.ReadAllBytesAsync(Path.Combine(root.FullName, relative)));
            var patch = Path.Combine(root.FullName, "patch4");
            var replacement = Assert.Single(format.ReadReplacementEntries(await File.ReadAllBytesAsync(Path.Combine(patch, "INFO0.bin"))));
            Assert.Equal(existing with { UncompressedSize = 3, StoredSize = 3 }, replacement);
            Assert.Equal(new[] { addition with { HeaderValue0 = 3, HeaderValue8 = 3 }, unrelated },
                format.ReadAdditionEntries(await File.ReadAllBytesAsync(Path.Combine(patch, "INFO1.bin"))));
            Assert.False(File.Exists(Path.Combine(patch, "INFO2.bin")));
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public async Task ExportVerifier_AllowsInheritedPayloadsAndRequiresManifestFiles()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        try
        {
            var patchDirectory = Path.Combine(root, "patch4");
            var format = new PatchInfoFormat();
            var metadata = new PatchMetadataBuilder(format).Build([new(7, 3, 3, "rom:/patch4/nx/data/example.bin")],
                [new("rom:/patch3/nx/ui/added.bin") { HeaderValue0 = 1, HeaderValue8 = 1 }]);
            await new PatchMetadataWriter().WriteNewAsync(metadata, patchDirectory);
            Directory.CreateDirectory(Path.Combine(patchDirectory, "nx", "data"));
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "nx", "data", "example.bin"), [1, 2, 3]);
            var payload = new ExportedFile(Path.Combine("patch4", "nx", "data", "example.bin"), 3,
                Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(new byte[] { 1, 2, 3 })));
            var manifest = new ExportManifest(RandomizerProfile.CurrentSchemaVersion, DateTimeOffset.UtcNow, RandomizerProfile.Default, [payload], "fe3h-randomizer-manifest.json");
            await File.WriteAllTextAsync(Path.Combine(root, manifest.ManifestFileName), System.Text.Json.JsonSerializer.Serialize(manifest));

            Assert.True((await new ExportVerifier().VerifyAsync(root)).IsValid);

            var malformedEntry = new PatchReplacementEntry(7, 9, 3, "rom:/patch4/nx/data/example.bin");
            await File.WriteAllBytesAsync(Path.Combine(patchDirectory, "INFO0.bin"), format.CreateReplacementEntry(malformedEntry));
            var inconsistentSizes = await new ExportVerifier().VerifyAsync(root);
            Assert.Contains(inconsistentSizes.Diagnostics, diagnostic => diagnostic.Code == "EXPORT013");

            File.Delete(Path.Combine(root, payload.RelativePath));
            var verification = await new ExportVerifier().VerifyAsync(root);
            Assert.Contains(verification.Diagnostics, diagnostic => diagnostic.Code == "EXPORT003");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task ExportVerifier_RejectsUnsafeOrDuplicateManifestEntries()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        try
        {
            var patchDirectory = Path.Combine(root, "patch4");
            var metadata = new PatchMetadataBuilder(new PatchInfoFormat()).Build([], []);
            await new PatchMetadataWriter().WriteNewAsync(metadata, patchDirectory);
            var manifestPath = Path.Combine(root, "fe3h-randomizer-manifest.json");
            var unsafeManifest = new ExportManifest(RandomizerProfile.CurrentSchemaVersion, DateTimeOffset.UtcNow, RandomizerProfile.Default, [new("../outside.bin", 0, new string('A', 64))], "fe3h-randomizer-manifest.json");
            await File.WriteAllTextAsync(manifestPath, System.Text.Json.JsonSerializer.Serialize(unsafeManifest));

            var unsafeResult = await new ExportVerifier().VerifyAsync(root);
            Assert.Contains(unsafeResult.Diagnostics, diagnostic => diagnostic.Code == "EXPORT005");

            var duplicateManifest = unsafeManifest with { WrittenFiles = [new("patch4/INFO0.bin", 0, new string('A', 64)), new("patch4/INFO0.bin", 0, new string('A', 64))] };
            await File.WriteAllTextAsync(manifestPath, System.Text.Json.JsonSerializer.Serialize(duplicateManifest));
            var duplicateResult = await new ExportVerifier().VerifyAsync(root);
            Assert.Contains(duplicateResult.Diagnostics, diagnostic => diagnostic.Code == "EXPORT017");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task PatchLayerExporter_KeepsAnEarlierPatchReplacementAtItsOriginalPath()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        try
        {
            var entry = new PatchReplacementEntry(1, 3, 3, "rom:/patch3/nx/data/example.bin");
            var exporter = new PatchLayerExporter(new PatchReplacementResolver(new Data0Format()), new PatchReplacementFactory(), new PatchMetadataBuilder(new PatchInfoFormat()), new PatchMetadataWriter());
            await exporter.ExportNewAsync(new([entry], [], ValidationResult.Success), [new(1, [1, 2], "unused.bin")], root);

            Assert.Equal([1, 2], await File.ReadAllBytesAsync(Path.Combine(root, "patch3", "nx", "data", "example.bin")));
            Assert.False(File.Exists(Path.Combine(root, "patch4", "nx", "data", "example.bin")));
            Assert.False(File.Exists(Path.Combine(root, "patch4", "unused.bin")));
            var replacements = new PatchInfoFormat().ReadReplacementEntries(await File.ReadAllBytesAsync(Path.Combine(root, "patch4", "INFO0.bin")));
            Assert.Equal(entry with { UncompressedSize = 2, StoredSize = 2 }, Assert.Single(replacements));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task PatchLayerExporter_PreflightsMetadataBeforeWritingPayloads()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "patch4"));
            await File.WriteAllBytesAsync(Path.Combine(root, "patch4", "INFO0.bin"), []);
            var entry = new PatchReplacementEntry(1, 3, 3, "rom:/patch4/nx/data/fixed_persondata.bin");
            var exporter = new PatchLayerExporter(new PatchReplacementResolver(new Data0Format()), new PatchReplacementFactory(), new PatchMetadataBuilder(new PatchInfoFormat()), new PatchMetadataWriter());
            await Assert.ThrowsAsync<IOException>(() => exporter.ExportNewAsync(new([entry], [], ValidationResult.Success), [new(1, new byte[] { 1, 2, 3 })], root));
            Assert.False(File.Exists(Path.Combine(root, "patch4", "nx", "data", "fixed_persondata.bin")));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task PatchLayerExporter_RejectsDuplicateReplacementPaths()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        try
        {
            var entry = new PatchReplacementEntry(1, 3, 3, "rom:/patch4/nx/data/fixed_persondata.bin");
            var exporter = new PatchLayerExporter(new PatchReplacementResolver(new Data0Format()), new PatchReplacementFactory(), new PatchMetadataBuilder(new PatchInfoFormat()), new PatchMetadataWriter());
            await Assert.ThrowsAsync<InvalidDataException>(() => exporter.ExportNewAsync(new([entry], [], ValidationResult.Success), [new(1, [1]), new(1, [2])], root));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task PatchLayerExporter_RejectsPathsOutsidePatch4()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        try
        {
            var entry = new PatchReplacementEntry(1, 3, 3, "rom:/patch4/../fixed_persondata.bin");
            var exporter = new PatchLayerExporter(new PatchReplacementResolver(new Data0Format()), new PatchReplacementFactory(), new PatchMetadataBuilder(new PatchInfoFormat()), new PatchMetadataWriter());
            await Assert.ThrowsAsync<InvalidDataException>(() => exporter.ExportNewAsync(new([entry], [], ValidationResult.Success), [new(1, [1, 2, 3])], root));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task PatchLayerExporter_WritesGeneratedArchiveOverlayWithoutAnExistingInfo0Entry()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        try
        {
            var exporter = new PatchLayerExporter(new PatchReplacementResolver(new Data0Format()), new PatchReplacementFactory(), new PatchMetadataBuilder(new PatchInfoFormat()), new PatchMetadataWriter());
            await exporter.ExportNewAsync(new([], [], ValidationResult.Success), [new(9467, [1, 2, 3], ".fe3h-randomizer/archive-text/9467.bin")], root);

            var payload = Path.Combine(root, "patch4", ".fe3h-randomizer", "archive-text", "9467.bin");
            Assert.Equal([1, 2, 3], await File.ReadAllBytesAsync(payload));
            var info0 = await File.ReadAllBytesAsync(Path.Combine(root, "patch4", "INFO0.bin"));
            Assert.Equal(3UL, BinaryPrimitives.ReadUInt64LittleEndian(info0.AsSpan(8)));
            Assert.Equal(3UL, BinaryPrimitives.ReadUInt64LittleEndian(info0.AsSpan(16)));
            var replacement = Assert.Single(new PatchInfoFormat().ReadReplacementEntries(info0));
            Assert.Equal((ulong)9467, replacement.Data0EntryIndex);
            Assert.Equal(3, replacement.UncompressedSize);
            Assert.Equal(3, replacement.StoredSize);
            Assert.Equal(0UL, replacement.CompressionFlag);
            Assert.Equal("rom:/patch4/.fe3h-randomizer/archive-text/9467.bin", replacement.RomPath);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task PatchLayerExporter_RejectsGeneratedPathTraversal()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        try
        {
            var exporter = new PatchLayerExporter(new PatchReplacementResolver(new Data0Format()), new PatchReplacementFactory(), new PatchMetadataBuilder(new PatchInfoFormat()), new PatchMetadataWriter());
            await Assert.ThrowsAsync<InvalidOperationException>(() => exporter.ExportNewAsync(new([], [], ValidationResult.Success), [new(9467, [1], "../escape.bin")], root));
            Assert.False(File.Exists(Path.Combine(root, "escape.bin")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void GrowthDataFormat_DescribesTheCharacterizedExperienceTable()
    {
        var bytes = new byte[GrowthDataDocument.ExpectedLength];
        bytes[132] = 4; bytes[133] = 5; bytes[134] = 6;
        var record = new GrowthDataFormat().DescribeExperienceMultipliers(new GrowthDataDocument(GrowthDataDocument.ExpectedFileName, bytes))[0];
        Assert.Equal((byte)4, record.Normal); Assert.Equal((byte)5, record.Hard); Assert.Equal((byte)6, record.Maddening);
    }

    [Fact]
    public void ScenarioDataFormat_DescribesTheCharacterizedDifficultyLevels()
    {
        var bytes = new byte[ScenarioDataDocument.ExpectedLength];
        bytes[117] = 12; bytes[118] = 20; bytes[119] = 35;
        var level = new ScenarioDataFormat().DescribeLevels(new ScenarioDataDocument(ScenarioDataDocument.ExpectedFileName, bytes))[0];
        Assert.Equal((byte)12, level.Normal); Assert.Equal((byte)20, level.Hard); Assert.Equal((byte)35, level.Maddening);
    }

    [Fact]
    public void MaddeningAmplifier_ChangesOnlyMaddeningColumns()
    {
        var growth = new byte[GrowthDataDocument.ExpectedLength]; growth[132] = 10; growth[133] = 20; growth[134] = 30;
        growth.AsSpan(135, 3).Fill(50);
        var scenario = new byte[ScenarioDataDocument.ExpectedLength]; scenario[117] = 10; scenario[118] = 20; scenario[119] = 30;
        var result = new MaddeningGrowthAmplifier(new GrowthDataFormat(), new ScenarioDataFormat()).Transform(new GrowthDataDocument(GrowthDataDocument.ExpectedFileName, growth), new ScenarioDataDocument(ScenarioDataDocument.ExpectedFileName, scenario), 100);
        Assert.Equal(new byte[] { 10, 20, 50, 50, 50, 34 }, result.GrowthData.Bytes.AsSpan(132, 6).ToArray());
        Assert.Equal((byte)10, result.ScenarioData.Bytes[117]); Assert.Equal((byte)20, result.ScenarioData.Bytes[118]); Assert.NotEqual((byte)30, result.ScenarioData.Bytes[119]);
    }

    [Fact]
    public void MaddeningAmplifier_AllowsPositiveInputsToRoundToZero()
    {
        var growth = new byte[GrowthDataDocument.ExpectedLength];
        for (var index = 0; index < GrowthDataFormat.ExperienceRecordCount; index++)
            growth.AsSpan(GrowthDataFormat.ExperienceTableOffset + index * 3, 3).Fill(50);
        new byte[] { 95, 50, 1 }.CopyTo(growth, GrowthDataFormat.ExperienceTableOffset);
        var scenario = new byte[ScenarioDataDocument.ExpectedLength];
        new byte[] { 10, 20, 30 }.CopyTo(scenario, 117);
        var result = new MaddeningGrowthAmplifier(new GrowthDataFormat(), new ScenarioDataFormat()).Transform(
            new(GrowthDataDocument.ExpectedFileName, growth), new(ScenarioDataDocument.ExpectedFileName, scenario), 50.125m);

        Assert.Equal((byte)0, result.GrowthData.Bytes[GrowthDataFormat.ExperienceTableOffset + 40 * 3 + 2]);
        Assert.Equal((byte)50, result.GrowthData.Bytes[GrowthDataFormat.ExperienceTableOffset + 39 * 3 + 2]);
    }

    [Fact]
    public void ScenarioLevelScaler_ScalesTheFourLegacyLevelFieldsAndClamps()
    {
        var bytes = new byte[ScenarioDataDocument.ExpectedLength];
        var record = ScenarioDataFormat.TableOffset;
        bytes[record + 28] = 10; bytes[record + 33] = 20; bytes[record + 34] = 40; bytes[record + 35] = 80;
        var result = new ScenarioLevelScaler(new ScenarioDataFormat()).Transform(new(ScenarioDataDocument.ExpectedFileName, bytes), 150);

        Assert.Equal((byte)15, result.Bytes[record + 28]); Assert.Equal((byte)30, result.Bytes[record + 33]);
        Assert.Equal((byte)60, result.Bytes[record + 34]); Assert.Equal((byte)99, result.Bytes[record + 35]);
        Assert.Equal((byte)0, result.Bytes[record + 27]);
        bytes[record + 28] = 4;
        var fractional = new ScenarioLevelScaler(new ScenarioDataFormat()).Transform(new(ScenarioDataDocument.ExpectedFileName, bytes), 62.501m);
        Assert.Equal((byte)3, fractional.Bytes[record + 28]);

        var scaler = new ScenarioLevelScaler(new ScenarioDataFormat());
        var source = new ScenarioDataDocument(ScenarioDataDocument.ExpectedFileName, bytes);
        Assert.Equal((byte)8, scaler.Transform(source, 200m).Bytes[record + 28]);
        Assert.Throws<ArgumentOutOfRangeException>(() => scaler.Transform(source, 200.001m));
    }

    [Fact]
    public void ScenarioLevelScaler_NormalizesDifficultyLevelsRelativeToFirstBattle()
    {
        var bytes = new byte[ScenarioDataDocument.ExpectedLength];
        var first = ScenarioDataFormat.TableOffset;
        var later = first + ScenarioDataFormat.RecordLength;
        bytes[first + 33] = 10; bytes[first + 34] = 20; bytes[first + 35] = 30;
        bytes[later + 28] = 77; bytes[later + 33] = 15; bytes[later + 34] = 5; bytes[later + 35] = 99;

        var result = new ScenarioLevelScaler(new ScenarioDataFormat()).NormalizeEarlyBattleLevels(
            new(ScenarioDataDocument.ExpectedFileName, bytes));

        Assert.Equal((byte)1, result.Bytes[first + 33]);
        Assert.Equal((byte)1, result.Bytes[first + 34]);
        Assert.Equal((byte)1, result.Bytes[first + 35]);
        Assert.Equal((byte)77, result.Bytes[later + 28]);
        Assert.Equal((byte)6, result.Bytes[later + 33]);
        Assert.Equal((byte)1, result.Bytes[later + 34]);
        Assert.Equal((byte)70, result.Bytes[later + 35]);
    }

    [Fact]
    public async Task GrowthAndScenarioFormats_WriteCreateNewDocuments()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        try
        {
            var growthPath = Path.Combine(root, GrowthDataDocument.ExpectedFileName); var scenarioPath = Path.Combine(root, ScenarioDataDocument.ExpectedFileName);
            await new GrowthDataFormat().WriteNewAsync(new GrowthDataDocument(growthPath, new byte[GrowthDataDocument.ExpectedLength]), growthPath);
            await new ScenarioDataFormat().WriteNewAsync(new ScenarioDataDocument(scenarioPath, new byte[ScenarioDataDocument.ExpectedLength]), scenarioPath);
            await Assert.ThrowsAsync<IOException>(() => new GrowthDataFormat().WriteNewAsync(new GrowthDataDocument(growthPath, new byte[GrowthDataDocument.ExpectedLength]), growthPath));
        }
        finally { Directory.Delete(root, recursive: true); }
    }
    [Fact]
    public void CharacterGrowthTransform_IsSeededAndTouchesOnlyCharacterGrowthBytes()
    {
        var bytes = Enumerable.Range(0, PersonDataDocument.ExpectedLength).Select(index => (byte)(index % 251)).ToArray();
        var document = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with
        {
            Seed = 9876,
            Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterGrowths = true, RandomizeEnemyCharacterGrowths = true }
        };
        var randomizer = new CharacterGrowthRandomizer();

        var first = randomizer.Transform(document, profile);
        var second = randomizer.Transform(document, profile);

        Assert.Equal(first.Bytes, second.Bytes);
        for (var index = 0; index < bytes.Length; index++)
        {
            var isGrowthByte = index >= PersonDataLayout.CharacterTableOffset
                && index < PersonDataLayout.CharacterTableOffset + PersonDataLayout.CharacterTableLength
                && PersonDataLayout.CharacterGrowthOffsets.Take(9).Contains((index - PersonDataLayout.CharacterTableOffset) % PersonDataLayout.CharacterRecordLength);
            if (!isGrowthByte) Assert.Equal(bytes[index], first.Bytes[index]);
        }
        foreach (var character in new[] { 0, 38, 1040 })
        {
            var hp = first.Bytes[PersonDataLayout.CharacterGrowthPosition(character, 41)];
            var defense = first.Bytes[PersonDataLayout.CharacterGrowthPosition(character, 65)];
            Assert.InRange(hp, (byte)20, (byte)65);
            Assert.InRange(defense, (byte)10, (byte)50);
            Assert.Equal(0, hp % 5);
            Assert.Equal(0, defense % 5);
        }
        foreach (var offset in PersonDataLayout.CharacterGrowthOffsets)
            Assert.Equal(bytes[PersonDataLayout.CharacterGrowthPosition(160, offset)], first.Bytes[PersonDataLayout.CharacterGrowthPosition(160, offset)]);
    }

    [Fact]
    public void CharacterBaseTransform_UsesLegacyRangesAndTouchesOnlyBaseBytes()
    {
        var bytes = Enumerable.Range(0, PersonDataDocument.ExpectedLength).Select(index => (byte)(index % 251)).ToArray();
        var document = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with
        {
            Seed = 2468,
            Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterBases = true, RandomizeEnemyCharacterBases = true }
        };

        var transformed = new CharacterBaseRandomizer().Transform(document, profile);
        var expectedRanges = new[] { (22, 30), (4, 13), (2, 12), (4, 9), (5, 10), (3, 8), (3, 8), (1, 10), (3, 10) };
        for (var index = 0; index < bytes.Length; index++)
        {
            var isBaseByte = index >= PersonDataLayout.CharacterTableOffset
                && index < PersonDataLayout.CharacterTableOffset + PersonDataLayout.CharacterTableLength
                && PersonDataLayout.CharacterBaseOffsets.Contains((index - PersonDataLayout.CharacterTableOffset) % PersonDataLayout.CharacterRecordLength);
            if (!isBaseByte) Assert.Equal(bytes[index], transformed.Bytes[index]);
        }
        for (var character = 0; character < PersonDataLayout.CharacterCount; character++)
        for (var stat = 0; stat < PersonDataLayout.CharacterBaseOffsets.Count; stat++)
        {
            var position = PersonDataLayout.CharacterBasePosition(character, PersonDataLayout.CharacterBaseOffsets[stat]);
            var value = transformed.Bytes[position];
            if (character is >= 160 and <= 163 or 191 or >= 200 and <= 232)
                Assert.Equal(bytes[position], value);
            else
                Assert.InRange(value, (byte)expectedRanges[stat].Item1, (byte)expectedRanges[stat].Item2);
        }
    }

    [Fact]
    public void CharacterStatRandomizers_DoNotRankHpTogetherAcrossBasesGrowthsAndCaps()
    {
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[PersonDataDocument.ExpectedLength]);
        var profile = RandomizerProfile.Default with
        {
            Seed = 42,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeCharacterBases = true, RandomizeCharacterGrowths = true, RandomizeCharacterCaps = true
            }
        };
        var bases = new CharacterBaseRandomizer().Transform(source, profile);
        var growths = new CharacterGrowthRandomizer().Transform(bases, profile);
        var output = new CharacterCapRandomizer().Transform(growths, profile);
        var characters = CharacterPopulation.Select(true, false).ToArray();
        AssertIndependent(character => output.Bytes[PersonDataLayout.CharacterBasePosition(character, PersonDataLayout.CharacterBaseOffsets[0])],
            character => output.Bytes[PersonDataLayout.CharacterGrowthPosition(character, PersonDataLayout.CharacterGrowthOffsets[0])]);
        AssertIndependent(character => output.Bytes[PersonDataLayout.CharacterBasePosition(character, PersonDataLayout.CharacterBaseOffsets[0])],
            character => output.Bytes[PersonDataLayout.CharacterCapPosition(character, PersonDataLayout.CharacterCapOffsets[0])]);
        AssertIndependent(character => output.Bytes[PersonDataLayout.CharacterGrowthPosition(character, PersonDataLayout.CharacterGrowthOffsets[0])],
            character => output.Bytes[PersonDataLayout.CharacterCapPosition(character, PersonDataLayout.CharacterCapOffsets[0])]);

        void AssertIndependent(Func<int, byte> first, Func<int, byte> second) =>
            Assert.Contains(characters, left => characters.Any(right => first(left) < first(right) && second(left) > second(right)));
    }

    [Fact]
    public void CharacterCapTransform_TouchesOnlyCapFields()
    {
        var bytes = Enumerable.Range(0, PersonDataDocument.ExpectedLength).Select(index => (byte)(index % 251)).ToArray();
        var document = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with { Seed = 1357, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterCaps = true, RandomizeEnemyCharacterCaps = true } };

        var transformed = new CharacterCapRandomizer().Transform(document, profile);
        for (var index = 0; index < bytes.Length; index++)
        {
            var inCharacterTable = index >= PersonDataLayout.CharacterTableOffset && index < PersonDataLayout.CharacterTableOffset + PersonDataLayout.CharacterTableLength;
            var offset = inCharacterTable ? (index - PersonDataLayout.CharacterTableOffset) % PersonDataLayout.CharacterRecordLength : -1;
            var isTarget = PersonDataLayout.CharacterCapOffsets.Contains(offset) || offset == PersonDataLayout.MovementCapOffset;
            if (!isTarget) Assert.Equal(bytes[index], transformed.Bytes[index]);
        }
    }

    [Fact]
    public void NonCombatAnimationRandomizer_IncludesCaneUsersAndTheCaneSetWhenEnabled()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes[PersonDataLayout.CharacterRecordPosition(0, PersonDataLayout.NonCombatAnimationSetOffset)] = 6;
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with
        {
            Seed = 42,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeCharacterAnimations = true, IncludeCaneNonCombatAnimations = true
            }
        };
        var randomizer = new CharacterAnimationRandomizer();
        var output = randomizer.Transform(source, profile);
        var actual = Enumerable.Range(0, PersonDataLayout.CharacterCount)
            .Select(index => output.Bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.NonCombatAnimationSetOffset)]).ToArray();
        Assert.Equal(output.Bytes, randomizer.Transform(source, profile).Bytes);
        Assert.All(actual, animation => Assert.InRange(animation, (byte)0, (byte)6));
        Assert.NotEqual((byte)6, actual[0]);
        Assert.Contains((byte)6, actual.Skip(1));
    }

    [Fact]
    public void CharacterMovementTransform_UsesSeparateStatOptionsAndTenPercentRolls()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var settings = RandomizerProfile.Default.Settings with
        {
            RandomizeCharacterMovementBases = true, RandomizeEnemyCharacterMovementGrowths = true
        };
        var profile = RandomizerProfile.Default with { Seed = 1357, Settings = settings };
        var randomizer = new CharacterMovementRandomizer();
        Assert.Same(source, randomizer.Transform(source, profile));

        var result = randomizer.Transform(source, profile with
        {
            Settings = settings with
            {
                RandomizeCharacterBases = true, RandomizeCharacterGrowths = true,
                RandomizeEnemyCharacterBases = true, RandomizeEnemyCharacterGrowths = true
            }
        });
        var expected = (byte[])bytes.Clone();
        var baseRandom = RandomStreams.Create(1357, "character.movement-base");
        var growthRandom = RandomStreams.Create(1357, "character.enemy-movement-growth");
        var allies = CharacterPopulation.Select(true, false).ToHashSet();
        foreach (var character in allies.Order().Where(character => !LegacyUnitClassification.IsMonster(character)))
            if (baseRandom.Next(100) < 10) expected[PersonDataLayout.CharacterMovementBasePosition(character)] = (byte)baseRandom.Next(3, 6);
        foreach (var character in Enumerable.Range(0, PersonDataLayout.CharacterCount)
            .Where(character => !allies.Contains(character) && !LegacyUnitClassification.IsMonster(character)))
            if (growthRandom.Next(100) < 10) expected[PersonDataLayout.CharacterMovementGrowthPosition(character)] = (byte)growthRandom.Next(1, 11);
        Assert.Equal(expected, result.Bytes);
    }

    [Fact]
    public void CharacterMovementGrowthCanRollWithHighHpGrowth()
    {
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[PersonDataDocument.ExpectedLength]);
        var profile = RandomizerProfile.Default with
        {
            Seed = 23,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeCharacterGrowths = true,
                RandomizeCharacterMovementGrowths = true
            }
        };
        var stats = new CharacterGrowthRandomizer().Transform(source, profile);
        var combined = new CharacterMovementRandomizer().Transform(stats, profile);

        Assert.Equal(45, combined.Bytes[PersonDataLayout.CharacterGrowthPosition(0, PersonDataLayout.CharacterGrowthOffsets[0])]);
        Assert.InRange(combined.Bytes[PersonDataLayout.CharacterMovementGrowthPosition(0)], (byte)1, (byte)10);
    }

    [Fact]
    public void CharacterCapOptions_AreExclusiveWithinEachSide()
    {
        var viewModel = new Fe3hRandomizer.ViewModels.ProfileSettingsEditor(RandomizerSettings.UnchangedExport).Characters;
        viewModel.RandomizeCharacterCaps = true;
        viewModel.RemoveAlliedCharacterCaps = true;
        viewModel.RemoveEnemyCharacterCaps = true;
        viewModel.RandomizeEnemyCharacterCaps = true;
        Assert.False(viewModel.RandomizeCharacterCaps);
        Assert.True(viewModel.RemoveAlliedCharacterCaps);
        Assert.False(viewModel.RemoveEnemyCharacterCaps);
        Assert.True(viewModel.RandomizeEnemyCharacterCaps);

        viewModel.RandomizeCharacterCaps = true;
        viewModel.RemoveEnemyCharacterCaps = true;
        Assert.False(viewModel.RemoveAlliedCharacterCaps);
        Assert.False(viewModel.RandomizeEnemyCharacterCaps);
    }

    [Fact]
    public void CharacterCapRemover_ChangesOnlyTheSelectedSideAndIncludesMovementCap()
    {
        var bytes = Enumerable.Range(0, PersonDataDocument.ExpectedLength).Select(index => (byte)(index % 251)).ToArray();
        var profile = RandomizerProfile.Default with
        {
            Settings = RandomizerProfile.Default.Settings with { RemoveAlliedCharacterCaps = true, RandomizeCharacterCaps = true }
        };
        var uncapped = new CharacterCapRemover().Transform(new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes), profile);
        var output = new CharacterCapRandomizer().Transform(uncapped, profile);
        var allied = CharacterPopulation.Select(true, false).ToHashSet();
        for (var character = 0; character < PersonDataLayout.CharacterCount; character++)
        foreach (var offset in PersonDataLayout.CharacterCapOffsets.Append(PersonDataLayout.MovementCapOffset))
        {
            var position = PersonDataLayout.CharacterRecordPosition(character, offset);
            Assert.Equal(allied.Contains(character) ? CharacterCapRemover.RemovedCapValue : bytes[position], output.Bytes[position]);
        }
    }

    [Fact]
    public void CharacterAssetPackageRandomizer_MovesCompletePackagesAndKeepsLinkedVariantsTogether()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        var packages = new[] { new[] { 2 }, new[] { 3, 4 } };
        foreach (var character in new[] { 2, 3 })
        {
            for (var offset = 0; offset < 16; offset++) bytes[PersonDataLayout.CharacterRecordPosition(character, offset)] = (byte)(character * 40 + offset + 1);
            foreach (var offset in new[] { 18, 19, 22, 23, 24, 25, 27, 28, 30, 38, 39, 42 }) bytes[PersonDataLayout.CharacterRecordPosition(character, offset)] = (byte)(character * 40 + offset);
            bytes[PersonDataLayout.CharacterRecordPosition(character, 28)] = (byte)character;
            bytes[PersonDataLayout.CharacterRecordPosition(character, 30)] = (byte)(character + 5);
        }
        var profile = RandomizerProfile.Default with { Seed = 3, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterAssetPackages = true } };
        var output = new CharacterAssetPackageRandomizer(packages).Transform(new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes), profile);
        var fields = Enumerable.Range(0, 16).Concat(new[] { 18, 19, 22, 23, 24, 25, 27, 28, 30, 38, 39, 42 }).ToArray();
        var sourcePackages = new[] { 2, 3 }.Select(character => fields.Select(offset => bytes[PersonDataLayout.CharacterRecordPosition(character, offset)]).ToArray()).ToArray();
        foreach (var target in new[] { 2, 3, 4 })
        {
            var actual = fields.Select(offset => output.Bytes[PersonDataLayout.CharacterRecordPosition(target, offset)]).ToArray();
            Assert.Contains(sourcePackages, candidate => candidate.SequenceEqual(actual));
        }
        Assert.Equal(fields.Select(offset => output.Bytes[PersonDataLayout.CharacterRecordPosition(3, offset)]), fields.Select(offset => output.Bytes[PersonDataLayout.CharacterRecordPosition(4, offset)]));
    }

    [Fact]
    public void CharacterAssetPackageRandomizer_DefaultPackagesKeepLegacyAgeAndGenderGroupsSeparate()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        foreach (var index in Enumerable.Range(0, PersonDataLayout.CharacterCount))
            bytes[PersonDataLayout.CharacterRecordPosition(index, 0)] = (byte)(index % 251);
        bytes[PersonDataLayout.CharacterRecordPosition(1, 38)] = 1;
        var profile = RandomizerProfile.Default with
        {
            Seed = 23,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeCharacterAssetPackages = true, MatchAppearanceGender = true, MatchAppearanceAgeGroup = true
            }
        };

        var output = new CharacterAssetPackageRandomizer().Transform(new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes), profile);

        Assert.Contains(output.Bytes[PersonDataLayout.CharacterRecordPosition(0, 0)], new byte[] { 0, 3, 4, 5, 6, 7, 8, 12, 13, 14, 15, 19, 20, 21, 34, 70, 36 });
        Assert.Contains(output.Bytes[PersonDataLayout.CharacterRecordPosition(1, 0)], new byte[] { 1, 2, 9, 10, 11, 16, 17, 18, 22, 23, 24, 25, 27, 37, 38, 47, 53, 71, 74, 144, 38, 39 });
        Assert.Contains(output.Bytes[PersonDataLayout.CharacterRecordPosition(28, 0)], new byte[] { 28, 30, 39, 44, 55, 56, 72, 73, 82 });
    }

    [Fact]
    public void CharacterAssetPackageRandomizer_NormalizesLegacyGenderBeforeDonorSelection()
    {
        const int genderOffset = 38;
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes[PersonDataLayout.CharacterRecordPosition(1, genderOffset)] = 1;
        bytes[PersonDataLayout.CharacterRecordPosition(220, genderOffset)] = 2;
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with
        {
            Seed = 42,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeCharacterAssetPackages = true, MatchAppearanceGender = true, MatchAppearanceAgeGroup = true
            }
        };
        var randomizer = new CharacterAssetPackageRandomizer();
        var output = randomizer.Transform(source, profile);

        foreach (var row in new[] { 1, 48, 58, 71, 74, 81, 220, 1038, 1046 })
            Assert.Equal((byte)1, output.Bytes[PersonDataLayout.CharacterRecordPosition(row, genderOffset)]);
        Assert.Equal((byte)0, output.Bytes[PersonDataLayout.CharacterRecordPosition(0, genderOffset)]);
        Assert.Equal((byte)0, source.Bytes[PersonDataLayout.CharacterRecordPosition(71, genderOffset)]);
        Assert.Equal((byte)2, source.Bytes[PersonDataLayout.CharacterRecordPosition(220, genderOffset)]);
        Assert.Contains(Enumerable.Range(0, 64), seed =>
        {
            randomizer.Transform(source, profile with { Seed = seed }, out var donors);
            return donors[1] is 71 or 74;
        });
    }

    [Fact]
    public void AppearanceShuffleAllowsEachLegacyCombinationOfDonorRestrictions()
    {
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[PersonDataDocument.ExpectedLength]);
        var randomizer = new CharacterAssetPackageRandomizer();
        var settings = RandomizerProfile.Default.Settings with { RandomizeCharacterAssetPackages = true };
        var unrestricted = Donors(matchGender: false, matchAge: false);
        var genderOnly = Donors(matchGender: true, matchAge: false);
        var ageOnly = Donors(matchGender: false, matchAge: true);
        var both = Donors(matchGender: true, matchAge: true);

        int[] youngMen = [0, 3, 4, 5, 6, 7, 8, 12, 13, 14, 15, 19, 20, 21, 34, 70, 1040];
        int[] adultWomen = [29, 32, 33, 36, 41, 51, 58, 81, 220, 681, 1046];
        Assert.Contains(unrestricted, youngMen.Contains);
        Assert.Contains(unrestricted, adultWomen.Contains);
        Assert.Contains(genderOnly, adultWomen.Contains);
        Assert.DoesNotContain(genderOnly, youngMen.Contains);
        Assert.Contains(ageOnly, youngMen.Contains);
        Assert.DoesNotContain(ageOnly, adultWomen.Contains);
        Assert.DoesNotContain(both, youngMen.Contains);
        Assert.DoesNotContain(both, adultWomen.Contains);

        int[] Donors(bool matchGender, bool matchAge) => Enumerable.Range(0, 96).Select(seed =>
        {
            var profile = RandomizerProfile.Default with
            {
                Seed = seed,
                Settings = settings with { MatchAppearanceGender = matchGender, MatchAppearanceAgeGroup = matchAge }
            };
            var shuffled = randomizer.Transform(source, profile, out var donors);
            Assert.Equal(donors.Count, donors.Values.Distinct().Count());
            Assert.Equal((byte)0, shuffled.Bytes[PersonDataLayout.CharacterRecordPosition(0, 38)]);
            Assert.Equal((byte)1, shuffled.Bytes[PersonDataLayout.CharacterRecordPosition(1, 38)]);
            return donors[2]; // Young female.
        }).ToArray();
    }

    [Fact]
    public void CharacterAssetPackageRandomizer_UsesTheActualGenderAndPreservesNameReferencesWhenRewritingText()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes[PersonDataLayout.CharacterRecordPosition(1043, 38)] = 1;
        bytes[PersonDataLayout.CharacterRecordPosition(1043, PersonDataLayout.BirthdayDayOffset)] = 99;
        bytes[PersonDataLayout.CharacterRecordPosition(1043, 18)] = 77;
        bytes[PersonDataLayout.CharacterRecordPosition(1, 18)] = 1;
        bytes[PersonDataLayout.CharacterRecordPosition(2, 18)] = 2;
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var settings = RandomizerProfile.Default.Settings with { RandomizeCharacterAssetPackages = true };
        var profile = RandomizerProfile.Default with { Seed = 3, Settings = settings };
        var randomizer = new CharacterAssetPackageRandomizer([[1, 2], [74], [1043]]);
        var appearanceOnly = randomizer.Transform(source, profile);
        var output = randomizer.Transform(source,
            profile with { Settings = settings with { RandomizeMessageText = true } }, out var donors);

        Assert.Equal(1043, donors[1]);
        var month = output.Bytes[PersonDataLayout.CharacterRecordPosition(1, PersonDataLayout.BirthdayMonthOffset)];
        var day = output.Bytes[PersonDataLayout.CharacterRecordPosition(1, PersonDataLayout.BirthdayDayOffset)];
        Assert.InRange(month, (byte)1, (byte)12);
        Assert.InRange(day, (byte)1, (byte)29);
        Assert.Equal(month, output.Bytes[PersonDataLayout.CharacterRecordPosition(2, PersonDataLayout.BirthdayMonthOffset)]);
        Assert.Equal(day, output.Bytes[PersonDataLayout.CharacterRecordPosition(2, PersonDataLayout.BirthdayDayOffset)]);
        Assert.Equal((byte)1, output.Bytes[PersonDataLayout.CharacterRecordPosition(1, 38)]);
        Assert.Equal((byte)77, appearanceOnly.Bytes[PersonDataLayout.CharacterRecordPosition(1, 18)]);
        Assert.Equal((byte)1, output.Bytes[PersonDataLayout.CharacterRecordPosition(1, 18)]);
        Assert.Equal((byte)2, output.Bytes[PersonDataLayout.CharacterRecordPosition(2, 18)]);
    }

    [Fact]
    public void CharacterCrestTransform_UsesKnownIdsOrTheNoCrestSentinel()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        var profile = RandomizerProfile.Default with { Seed = 42, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterCrests = true, RandomizeEnemyCharacterCrests = true } };
        var transformed = new CharacterCrestRandomizer().Transform(new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes), profile);
        for (var character = 0; character < PersonDataLayout.CharacterCount; character++)
        {
            foreach (var position in new[] { PersonDataLayout.CharacterPrimaryCrestPosition(character), PersonDataLayout.CharacterSecondaryCrestPosition(character) })
                Assert.True(transformed.Bytes[position] < PersonDataLayout.RandomizableCrestCount || transformed.Bytes[position] == PersonDataLayout.NoCrest);
        }
    }

    [Fact]
    public void CharacterGrowthTransform_SeparatesAlliedAndEnemyCharacterRecords()
    {
        var bytes = Enumerable.Repeat((byte)255, PersonDataDocument.ExpectedLength).ToArray();
        var document = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var alliesOnly = RandomizerProfile.Default with
        {
            Seed = 77,
            Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterGrowths = true }
        };
        var enemiesOnly = alliesOnly with
        {
            Settings = alliesOnly.Settings with { RandomizeCharacterGrowths = false, RandomizeEnemyCharacterGrowths = true }
        };

        var randomizer = new CharacterGrowthRandomizer();
        var alliedResult = randomizer.Transform(document, alliesOnly);
        var enemyResult = randomizer.Transform(document, enemiesOnly);
        var combined = randomizer.Transform(alliedResult, enemiesOnly);
        var both = alliesOnly with { Settings = alliesOnly.Settings with { RandomizeEnemyCharacterGrowths = true } };
        Assert.Equal(combined.Bytes, randomizer.Transform(document, both).Bytes);

        var movement = new CharacterMovementRandomizer();
        alliesOnly = alliesOnly with { Settings = alliesOnly.Settings with { RandomizeCharacterMovementGrowths = true } };
        enemiesOnly = enemiesOnly with { Settings = enemiesOnly.Settings with { RandomizeEnemyCharacterMovementGrowths = true } };
        both = both with { Settings = both.Settings with
        {
            RandomizeCharacterMovementGrowths = true, RandomizeEnemyCharacterMovementGrowths = true
        } };
        Assert.Equal(movement.Transform(movement.Transform(document, alliesOnly), enemiesOnly).Bytes,
            movement.Transform(document, both).Bytes);
        var alliedIndex = CharacterPopulation.Select(includeAllies: true, includeEnemies: false).First();
        var enemyIndex = CharacterPopulation.Select(includeAllies: false, includeEnemies: true).First();
        var growthOffset = PersonDataLayout.CharacterGrowthOffsets.First();

        Assert.NotEqual(bytes[PersonDataLayout.CharacterGrowthPosition(alliedIndex, growthOffset)], alliedResult.Bytes[PersonDataLayout.CharacterGrowthPosition(alliedIndex, growthOffset)]);
        Assert.Equal(bytes[PersonDataLayout.CharacterGrowthPosition(enemyIndex, growthOffset)], alliedResult.Bytes[PersonDataLayout.CharacterGrowthPosition(enemyIndex, growthOffset)]);
        Assert.Equal(bytes[PersonDataLayout.CharacterGrowthPosition(alliedIndex, growthOffset)], enemyResult.Bytes[PersonDataLayout.CharacterGrowthPosition(alliedIndex, growthOffset)]);
        Assert.NotEqual(bytes[PersonDataLayout.CharacterGrowthPosition(enemyIndex, growthOffset)], enemyResult.Bytes[PersonDataLayout.CharacterGrowthPosition(enemyIndex, growthOffset)]);
    }

    [Fact]
    public void CharacterRandomizersProduceTheSameRollsForEachSideWhenCombined()
    {
        var people = new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[PersonDataDocument.ExpectedLength]);
        foreach (var row in CharacterPopulation.SelectLearnedData(true, true))
        foreach (var skill in new[] { 0, 2, 5 })
            people.Bytes[PersonDataLayout.ProficiencyPosition(row, PersonDataLayout.ProficiencyOffsets[skill])] = 3;

        var classes = new ClassDataDocument(ClassDataDocument.ExpectedFileName, new byte[ClassDataDocument.ExpectedLength]);
        for (var index = 0; index < 14; index++)
        {
            classes.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = byte.MaxValue;
            classes.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = (byte)(index / 2);
            classes.Bytes[ClassDataLayout.CertificationPosition(index, 2)] = 1;
        }
        var format = new ClassDataFormat();
        var activity = new CharacterActivityRandomizer();
        var transforms = new (string Name, Func<PersonDataDocument, RandomizerProfile, PersonDataDocument> Transform)[]
        {
            ("bases", new CharacterBaseRandomizer().Transform),
            ("caps", new CharacterCapRandomizer().Transform),
            ("crests", new CharacterCrestRandomizer().Transform),
            ("movement", new CharacterMovementRandomizer().Transform),
            ("proficiencies", new CharacterProficiencyRandomizer().Transform),
            ("ranks", (source, profile) => new CharacterStartingRankRandomizer().Transform(source, profile, classes)),
            ("classes", (source, profile) => new CharacterStartingClassRandomizer(format).Transform(source, classes, profile)),
            ("inventory", (source, profile) => new CharacterStartingInventoryRandomizer(format).Transform(source, classes, profile)),
            ("weapons", new CharacterWeaponLoadoutRandomizer().Transform),
            ("spells", new CharacterSpellRandomizer().Transform),
            ("skills", (source, profile) => new CharacterSkillRandomizer().Transform(source, profile)),
            ("personal abilities", (source, profile) => new CharacterPersonalAbilityRandomizer().Transform(source, profile)),
            ("combat arts", new CharacterCombatArtRandomizer().Transform),
            ("support bonuses", new CharacterSupportBonusRandomizer().Transform),
            ("seminars", (source, profile) => activity.RandomizeSeminars(source, 42, profile.Settings.RandomizeSeminars, profile.Settings.RandomizeEnemySeminars)),
            ("goals", (source, profile) => activity.RandomizeGoals(source, 42, profile.Settings.RandomizeGoals, profile.Settings.RandomizeEnemyGoals)),
            ("budding talents", (source, profile) => activity.RandomizeBuddingTalents(source, 42,
                profile.Settings.RandomizeBuddingTalents, profile.Settings.RandomizeEnemyBuddingTalents,
                multipleAlliedTalents: true, multipleEnemyTalents: true, randomizeAlliedLessonCounts: true, randomizeEnemyLessonCounts: true))
        };
        var allied = Profile(allies: true, enemies: false);
        var enemy = Profile(allies: false, enemies: true);
        var both = Profile(allies: true, enemies: true);
        foreach (var (name, transform) in transforms)
        {
            var combined = transform(people, both).Bytes;
            Assert.True(combined.AsSpan().SequenceEqual(transform(transform(people, allied), enemy).Bytes), name);
            Assert.True(combined.AsSpan().SequenceEqual(transform(transform(people, enemy), allied).Bytes), name);
        }

        static RandomizerProfile Profile(bool allies, bool enemies) => RandomizerProfile.Default with
        {
            Seed = 42,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeCharacterBases = allies, RandomizeEnemyCharacterBases = enemies,
                RandomizeCharacterCaps = allies, RandomizeEnemyCharacterCaps = enemies,
                RandomizeCharacterCrests = allies, RandomizeEnemyCharacterCrests = enemies,
                RandomizeCharacterMovementBases = allies, RandomizeEnemyCharacterMovementBases = enemies,
                RandomizeCharacterProficiencies = allies, RandomizeEnemyCharacterProficiencies = enemies,
                RandomizeCharacterStartingRanks = allies, RandomizeEnemyCharacterStartingRanks = enemies,
                RandomizeCharacterStartingClasses = allies, RandomizeEnemyCharacterStartingClasses = enemies,
                RandomizeCharacterClassProgression = allies, RandomizeEnemyCharacterClassProgression = enemies,
                RandomizeCharacterStartingInventories = allies, RandomizeEnemyCharacterStartingInventories = enemies,
                RandomizeCharacterStartingInventoryItems = allies, RandomizeEnemyCharacterStartingInventoryItems = enemies,
                RandomizeCharacterWeaponLoadouts = allies, RandomizeEnemyCharacterWeaponLoadouts = enemies,
                RandomizeCharacterSpells = allies, RandomizeEnemyCharacterSpells = enemies,
                RandomizeCharacterSkills = allies, RandomizeEnemyCharacterSkills = enemies,
                RandomizeCharacterPersonalAbilities = allies, RandomizeEnemyCharacterPersonalAbilities = enemies,
                RandomizeCharacterCombatArts = allies, RandomizeEnemyCharacterCombatArts = enemies,
                RandomizeCharacterSupportBonuses = allies, RandomizeEnemyCharacterSupportBonuses = enemies,
                IncludeSupportMightAndCritAvoid = true,
                RandomizeSeminars = allies, RandomizeEnemySeminars = enemies,
                RandomizeGoals = allies, RandomizeEnemyGoals = enemies,
                RandomizeBuddingTalents = allies, RandomizeEnemyBuddingTalents = enemies
            }
        };
    }

    [Fact]
    public async Task LoadAsync_FindsPersonDataBelowRomfsRootAndPreservesRelativePath()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        var dataDirectory = Path.Combine(root, "patch4", "nx", "data");
        Directory.CreateDirectory(dataDirectory);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(dataDirectory, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(dataDirectory, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(root, "nx/data");
            var workspace = await CreateWorkspace().LoadAsync(root);
            Assert.True(workspace.CanExport, string.Join(" | ", workspace.PersonDataValidation.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")));
            Assert.Equal(Path.Combine("patch4", "nx", "data", PersonDataDocument.ExpectedFileName), workspace.PersonDataRelativePath);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void OptionalRomfsFileDiscovery_IsNonFatalWhenAbsentAndRejectsDuplicates()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var registry = new RomfsFileRegistry();
            Assert.True(registry.FindOptionalFile(root, GrowthDataDocument.ExpectedFileName, out var absent).IsValid);
            Assert.Null(absent);
            Directory.CreateDirectory(Path.Combine(root, "a")); Directory.CreateDirectory(Path.Combine(root, "b"));
            File.WriteAllBytes(Path.Combine(root, "a", GrowthDataDocument.ExpectedFileName), []);
            File.WriteAllBytes(Path.Combine(root, "b", GrowthDataDocument.ExpectedFileName), []);
            Assert.False(registry.FindOptionalFile(root, GrowthDataDocument.ExpectedFileName, out _).IsValid);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task MaddeningDataWorkspace_LoadsTheValidatedOptionalPair()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(root, GrowthDataDocument.ExpectedFileName), new byte[GrowthDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(root, ScenarioDataDocument.ExpectedFileName), new byte[ScenarioDataDocument.ExpectedLength]);
            var status = await new MaddeningDataWorkspace(new RomfsFileRegistry(), new GrowthDataFormat(), new ScenarioDataFormat()).LoadAsync(root);
            Assert.True(status.CanTransform);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void PairedExportPreflight_RejectsEitherExistingTarget()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        try
        {
            var preflight = new PairedExportPreflight();
            var paths = preflight.Prepare(root, "patch4/nx/data/fixed_growthdata.bin", "patch4/nx/data/fixed_scenario.bin");
            Directory.CreateDirectory(Path.GetDirectoryName(paths.ScenarioPath)!); File.WriteAllBytes(paths.ScenarioPath, []);
            Assert.Throws<IOException>(() => preflight.Prepare(root, "patch4/nx/data/fixed_growthdata.bin", "patch4/nx/data/fixed_scenario.bin"));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void PatchOutputPolicy_RejectsBaseDataArchive()
    {
        Assert.Throws<InvalidOperationException>(() => PatchOutputPolicy.EnsureAllowedRelativePath("DATA0.bin"));
        Assert.Throws<InvalidOperationException>(() => PatchOutputPolicy.EnsureAllowedRelativePath("DATA1.bin"));
        PatchOutputPolicy.EnsureAllowedRelativePath("patch4/nx/data/fixed_persondata.bin");
    }

    [Fact]
    public void StartingRankTransform_UsesBoundedRankTable()
    {
        var profile = RandomizerProfile.Default with { Seed = 99, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterStartingRanks = true } };
        var people = new byte[PersonDataDocument.ExpectedLength];
        var classes = new byte[ClassDataDocument.ExpectedLength];
        people[PersonDataLayout.ProficiencyPosition(0, 25)] = 3;
        people[PersonDataLayout.StartingClassPosition(27)] = 7;
        classes[ClassDataLayout.CertificationPosition(7, 4)] = 6;
        var transformed = new CharacterStartingRankRandomizer().Transform(new(PersonDataDocument.ExpectedFileName, people),
            profile, new(ClassDataDocument.ExpectedFileName, classes));
        Assert.InRange(transformed.Bytes[PersonDataLayout.StartingRankPosition(0, 14)], (byte)2, (byte)3);
        Assert.Equal((byte)0, transformed.Bytes[PersonDataLayout.StartingRankPosition(0, 9)]);
        Assert.Equal((byte)6, transformed.Bytes[PersonDataLayout.StartingRankPosition(27, 9)]);
        foreach (var entry in Enumerable.Range(0, PersonDataLayout.CharacterWeaponRankRecordCount))
        foreach (var offset in PersonDataLayout.StartingRankOffsets)
            Assert.InRange(transformed.Bytes[PersonDataLayout.StartingRankPosition(entry, offset)], (byte)0, (byte)8);
        Assert.Equal((byte)0, transformed.Bytes[PersonDataLayout.StartingRankPosition(PersonDataLayout.CharacterWeaponRankRecordCount, PersonDataLayout.StartingRankOffsets[0])]);
    }

    [Fact]
    public void StartingRankRollDoesNotReuseTheProficiencyStrengthCountRoll()
    {
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[PersonDataDocument.ExpectedLength]);
        var profile = RandomizerProfile.Default with
        {
            Seed = 1,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeCharacterProficiencies = true,
                RandomizeCharacterStartingRanks = true
            }
        };
        var proficiencies = new CharacterProficiencyRandomizer().Transform(source, profile);
        var combined = new CharacterStartingRankRandomizer().Transform(proficiencies, profile);
        var strengths = Enumerable.Range(0, PersonDataLayout.ProficiencyOffsets.Count)
            .Where(skill => combined.Bytes[PersonDataLayout.ProficiencyPosition(0, PersonDataLayout.ProficiencyOffsets[skill])] == 3)
            .ToArray();
        var firstPhysicalStrength = strengths.First(skill => skill < 5);

        Assert.Equal(2, strengths.Length);
        Assert.Equal(3, combined.Bytes[PersonDataLayout.StartingRankPosition(0, PersonDataLayout.StartingRankOffsets[firstPhysicalStrength])]);
    }

    [Fact]
    public void StartingClassTransform_UsesSameTierCertificationCompatibleClassAndKeepsMirrorInSync()
    {
        var personBytes = new byte[PersonDataDocument.ExpectedLength];
        personBytes[PersonDataLayout.StartingClassPosition(27)] = 1;
        personBytes[PersonDataLayout.PreTimeSkipClassPosition(27)] = 1;
        personBytes[PersonDataLayout.ProficiencyPosition(27, PersonDataLayout.ProficiencyOffsets[1])] = 3;
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        classBytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.TierOffset)] = 2;
        classBytes[ClassDataLayout.RecordPosition(2, ClassDataLayout.TierOffset)] = 2;
        classBytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        classBytes[ClassDataLayout.RecordPosition(2, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        classBytes[ClassDataLayout.CertificationPosition(1, 3)] = 1;
        classBytes[ClassDataLayout.CertificationPosition(2, 2)] = 1;
        classBytes[ClassDataLayout.CertificationPosition(2, 3)] = 2;
        classBytes[ClassDataLayout.CertificationPosition(1, 5)] = 5;
        classBytes[ClassDataLayout.CertificationPosition(2, 4)] = 5;
        var profile = RandomizerProfile.Default with { Seed = 123, Settings = RandomizerProfile.Default.Settings with
        {
            RandomizeCharacterStartingClasses = true, RemoveClassGenderRestrictions = true
        } };

        var transform = new CharacterStartingClassRandomizer(new ClassDataFormat());
        var people = new PersonDataDocument(PersonDataDocument.ExpectedFileName, personBytes);
        var classes = new ClassDataDocument(ClassDataDocument.ExpectedFileName, classBytes);
        foreach (var removeRestrictions in new[] { false, true })
        {
            var result = transform.Transform(people, classes, profile with
            {
                Settings = profile.Settings with { RemoveClassGenderRestrictions = removeRestrictions }
            });
            Assert.Equal((byte)2, result.Bytes[PersonDataLayout.StartingClassPosition(27)]);
            Assert.Equal((byte)2, result.Bytes[PersonDataLayout.PreTimeSkipClassPosition(27)]);
            Assert.Equal(personBytes[PersonDataLayout.StartingClassPosition(1)], result.Bytes[PersonDataLayout.StartingClassPosition(1)]);
        }
    }

    [Fact]
    public void StartingClassTransform_PreservesTiesAfterLegacyFinalScoreTruncation()
    {
        var people = new byte[PersonDataDocument.ExpectedLength];
        people[PersonDataLayout.StartingClassPosition(27)] = 1;
        people[PersonDataLayout.ProficiencyPosition(27, PersonDataLayout.ProficiencyOffsets[0])] = 2;
        people[PersonDataLayout.ProficiencyPosition(27, PersonDataLayout.ProficiencyOffsets[1])] = 3;
        var classes = new byte[ClassDataDocument.ExpectedLength];
        foreach (var index in new[] { 1, 2 })
        {
            classes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = 2;
            classes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            classes[ClassDataLayout.CertificationPosition(index, 2)] = 1;
            classes[ClassDataLayout.CertificationPosition(index, 4)] = 10;
            classes[ClassDataLayout.CertificationPosition(index, 5)] = (byte)index;
        }
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, people);
        var classData = new ClassDataDocument(ClassDataDocument.ExpectedFileName, classes);
        var profile = RandomizerProfile.Default with { Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterStartingClasses = true } };
        var randomizer = new CharacterStartingClassRandomizer(new ClassDataFormat());
        var candidates = Enumerable.Range(0, 32)
            .Select(seed => randomizer.Transform(source, classData, profile with { Seed = seed }).Bytes[PersonDataLayout.StartingClassPosition(27)])
            .Distinct().Order().ToArray();
        Assert.Equal(new byte[] { 1, 2 }, candidates);
    }

    [Fact]
    public void StartingClassTransform_VisitsOrdinaryEnemiesAndKeepsStoryMirrorsOnTheirExistingSide()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        foreach (var character in new[] { 0, 100, 160, 1045 })
            bytes[PersonDataLayout.StartingClassPosition(character)] = 90;
        bytes[PersonDataLayout.PreTimeSkipClassPosition(43)] = 90;
        var classes = new byte[ClassDataDocument.ExpectedLength];
        foreach (var (index, tier) in new (int, byte)[] { (1, 0), (2, 1), (3, 6) })
        {
            classes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = tier;
            classes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        }
        var profile = RandomizerProfile.Default with { Seed = 9, Settings = RandomizerProfile.Default.Settings with { RandomizeEnemyCharacterStartingClasses = true } };
        var result = new CharacterStartingClassRandomizer(new ClassDataFormat()).Transform(
            new(PersonDataDocument.ExpectedFileName, bytes), new(ClassDataDocument.ExpectedFileName, classes), profile);
        Assert.Equal((byte)90, result.Bytes[PersonDataLayout.StartingClassPosition(0)]);
        Assert.Equal((byte)2, result.Bytes[PersonDataLayout.StartingClassPosition(100)]);
        Assert.Equal((byte)90, result.Bytes[PersonDataLayout.StartingClassPosition(160)]);
        Assert.Equal((byte)90, result.Bytes[PersonDataLayout.StartingClassPosition(1045)]);
        Assert.Equal((byte)90, result.Bytes[PersonDataLayout.PreTimeSkipClassPosition(43)]);
    }

    [Fact]
    public void MultipleBuddingTalentsUseDistinctSkillsAndRespectTheSelectedSide()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var output = new CharacterActivityRandomizer().RandomizeBuddingTalents(source, 19, true, false, multipleAlliedTalents: true);
        var counts = new List<int>();
        foreach (var character in CharacterPopulation.SelectLearnedData(true, false))
        {
            var records = Enumerable.Range(0, 5).Select(slot => PersonDataLayout.BuddingTalentPositionForCharacterSlot(character, slot, 0));
            var active = records.Where(record => output.Bytes[record + 2] != 0).ToArray();
            Assert.Equal(active.Length, active.Select(record => output.Bytes[record + 3]).Distinct().Count());
            Assert.All(active, record => Assert.Equal((ushort)CharacterPopulation.GetCharacterIndex(character),
                BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(record))));
            counts.Add(active.Length);
        }
        Assert.Contains(counts, count => count > 1);
        Assert.All(Enumerable.Range(0, 5), slot => Assert.Equal((byte)0,
            output.Bytes[PersonDataLayout.BuddingTalentPositionForCharacterSlot(42, slot, 2)]));
    }

    [Fact]
    public void ClassProgressionTransform_WritesOnlyCharacterProgressionSlots()
    {
        var personBytes = new byte[PersonDataDocument.ExpectedLength]; personBytes[PersonDataLayout.StartingClassPosition(0)] = 2;
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        foreach (var index in Enumerable.Range(0, 4)) { classBytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = (byte)index; classBytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData; classBytes[ClassDataLayout.CertificationPosition(index, 2)] = 1; }
        var profile = RandomizerProfile.Default with { Seed = 9, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterClassProgression = true } };
        var result = new CharacterStartingClassRandomizer(new ClassDataFormat()).Transform(new PersonDataDocument(PersonDataDocument.ExpectedFileName, personBytes), new ClassDataDocument(ClassDataDocument.ExpectedFileName, classBytes), profile);
        Assert.All(PersonDataLayout.PreCertifiedClassOffsets, offset =>
            Assert.Equal(byte.MaxValue, result.Bytes[PersonDataLayout.CertifiedClassPosition(0, offset)]));
        Assert.Equal(new byte[] { 1, 2, 3 }, PersonDataLayout.PostTimeSkipClassOffsets
            .Select(offset => result.Bytes[PersonDataLayout.CertifiedClassPosition(0, offset)]).ToArray());
        Assert.Equal(new byte[] { 0, 1, 255, 255 }, PersonDataLayout.PreCertifiedClassOffsets
            .Select(offset => result.Bytes[PersonDataLayout.CertifiedClassPosition(27, offset)]).ToArray());
        Assert.Equal(new byte[] { 2, 255, 255 }, PersonDataLayout.PostTimeSkipClassOffsets
            .Select(offset => result.Bytes[PersonDataLayout.CertifiedClassPosition(27, offset)]).ToArray());
        Assert.Equal(personBytes[PersonDataLayout.StartingClassPosition(0)], result.Bytes[PersonDataLayout.StartingClassPosition(0)]);
    }

    [Fact]
    public void StartingClassAndProgressionRollsAreIndependent()
    {
        var people = new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[PersonDataDocument.ExpectedLength]);
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 0; index < 14; index++)
        {
            classBytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = (byte)(index / 2);
            classBytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            classBytes[ClassDataLayout.CertificationPosition(index, 2)] = 1;
        }
        var classes = new ClassDataDocument(ClassDataDocument.ExpectedFileName, classBytes);
        var profile = RandomizerProfile.Default with { Seed = 42 };
        var starting = profile with { Settings = profile.Settings with { RandomizeCharacterStartingClasses = true, RandomizeEnemyCharacterStartingClasses = true } };
        var progression = profile with { Settings = profile.Settings with { RandomizeCharacterClassProgression = true, RandomizeEnemyCharacterClassProgression = true } };
        var combined = starting with
        {
            Settings = starting.Settings with { RandomizeCharacterClassProgression = true, RandomizeEnemyCharacterClassProgression = true }
        };
        var randomizer = new CharacterStartingClassRandomizer(new ClassDataFormat());
        var together = randomizer.Transform(people, classes, combined);
        var startingOnly = randomizer.Transform(people, classes, starting);
        var progressionOnly = randomizer.Transform(people, classes, progression);

        Assert.NotEqual(startingOnly.Bytes, together.Bytes);
        Assert.NotEqual(progressionOnly.Bytes, together.Bytes);
        Assert.Equal(together.Bytes, randomizer.Transform(startingOnly, classes, progression).Bytes);
        Assert.Equal(together.Bytes, randomizer.Transform(progressionOnly, classes, starting).Bytes);
    }

    [Fact]
    public void CharacterActivityTransform_GeneratesGoalsFromRecipientStrengths()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes[PersonDataLayout.ProficiencyPosition(2, 20)] = 3;
        bytes[PersonDataLayout.ProficiencyPosition(2, 23)] = 3;
        bytes[PersonDataLayout.GoalPosition(0, 1)] = 77;
        var result = new CharacterActivityRandomizer().RandomizeGoals(new(PersonDataDocument.ExpectedFileName, bytes), 17, true, false);
        Assert.Equal((byte)2, result.Bytes[PersonDataLayout.GoalPosition(0, 0)]);
        Assert.Equal((byte)77, result.Bytes[PersonDataLayout.GoalPosition(0, 1)]);
    }

    [Fact]
    public void CharacterActivityTransform_UsesPackedEnemyGoalRows()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes[PersonDataLayout.ProficiencyPosition(42, 21)] = 3;
        bytes[PersonDataLayout.ProficiencyPosition(42, 22)] = 3;
        var result = new CharacterActivityRandomizer().RandomizeGoals(new(PersonDataDocument.ExpectedFileName, bytes), 17, false, true);
        Assert.Equal((byte)10, result.Bytes[PersonDataLayout.GoalPosition(37, 0)]);
        Assert.Equal((byte)0, result.Bytes[PersonDataLayout.GoalPosition(32, 0)]);
    }

    [Fact]
    public void SupportBonusTransform_ChangesOnlyCharacterizedBonusRanges()
    {
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[PersonDataDocument.ExpectedLength]);
        var profile = RandomizerProfile.Default with { Seed = 31, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterSupportBonuses = true, RandomizeSpecialCharacterSupportBonuses = true } };
        var result = new CharacterSupportBonusRandomizer().Transform(source, profile);
        Assert.Equal(result.Bytes, new CharacterSupportBonusRandomizer().Transform(source, profile).Bytes);
        for (var character = 0; character < PersonDataLayout.CharacterActivityRecordCount; character++)
        {
            Assert.True(Enumerable.Range(0, 5).Select(rank => result.Bytes[PersonDataLayout.SupportBonusPosition(character, 10 + rank)]).SequenceEqual(Enumerable.Range(0, 5).Select(rank => result.Bytes[PersonDataLayout.SupportBonusPosition(character, 10 + rank)]).Order()));
            Assert.True(Enumerable.Range(0, 5).Select(rank => result.Bytes[PersonDataLayout.SupportBonusPosition(character, 15 + rank)]).SequenceEqual(Enumerable.Range(0, 5).Select(rank => result.Bytes[PersonDataLayout.SupportBonusPosition(character, 15 + rank)]).Order()));
        }
        var hitIncrements = CharacterPopulation.SelectLearnedData(true, false).SelectMany(character =>
            Enumerable.Range(0, 5).Select(rank => result.Bytes[PersonDataLayout.SupportBonusPosition(character, 10 + rank)]
                - (rank == 0 ? 0 : result.Bytes[PersonDataLayout.SupportBonusPosition(character, 9 + rank)]))).ToArray();
        Assert.All(hitIncrements, increment => Assert.InRange(increment, 2, 5));
        Assert.Contains(5, hitIncrements);
        Assert.Equal((byte)0, result.Bytes[PersonDataLayout.SupportBonusTableOffset - 1]);
    }

    [Fact]
    public void SupportBonusTransform_CanRandomizeSpecialRecordsIndependently()
    {
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[PersonDataDocument.ExpectedLength]);
        var profile = RandomizerProfile.Default with { Seed = 37, Settings = RandomizerProfile.Default.Settings with { RandomizeSpecialCharacterSupportBonuses = true } };
        var result = new CharacterSupportBonusRandomizer().Transform(source, profile);

        Assert.Equal((byte)0, result.Bytes[PersonDataLayout.SupportBonusPosition(0, 10)]);
        Assert.True(result.Bytes[PersonDataLayout.SpecialSupportBonusPosition(0, 14)] >= 3);
        Assert.True(result.Bytes[PersonDataLayout.SpecialSupportBonusPosition(0, 19)] >= 3);
        var mightIncrements = Enumerable.Range(0, PersonDataLayout.SpecialSupportBonusRecordCount).SelectMany(character =>
            Enumerable.Range(0, 5).Select(rank => result.Bytes[PersonDataLayout.SpecialSupportBonusPosition(character, 24 + rank)]
                - (rank == 0 ? 0 : result.Bytes[PersonDataLayout.SpecialSupportBonusPosition(character, 23 + rank)]))).ToArray();
        Assert.All(mightIncrements, increment => Assert.InRange(increment, 1, 2));
        Assert.Contains(2, mightIncrements);
        Assert.Contains(Enumerable.Range(0, PersonDataLayout.SpecialSupportBonusRecordCount),
            character => result.Bytes[PersonDataLayout.SpecialSupportBonusPosition(character, 14)] == 5);
    }

    [Fact]
    public void SupportBonusTransform_CanRandomizeOnlyEnemyRecords()
    {
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[PersonDataDocument.ExpectedLength]);
        var profile = RandomizerProfile.Default with { Seed = 43, Settings = RandomizerProfile.Default.Settings with { RandomizeEnemyCharacterSupportBonuses = true } };
        var result = new CharacterSupportBonusRandomizer().Transform(source, profile);

        Assert.Equal((byte)0, result.Bytes[PersonDataLayout.SupportBonusPosition(0, 10)]);
        Assert.True(result.Bytes[PersonDataLayout.SupportBonusPosition(CharacterPopulation.GetLearnedRow(1044), 10)] >= 2);
    }

    [Fact]
    public void SupportBonusTransform_IncludesOptionalMightAndCritAvoidForSelectedRecords()
    {
        var bytes = Enumerable.Repeat((byte)99, PersonDataDocument.ExpectedLength).ToArray();
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var settings = RandomizerProfile.Default.Settings with
        {
            RandomizeCharacterSupportBonuses = true,
            RandomizeSpecialCharacterSupportBonuses = true
        };
        var profile = RandomizerProfile.Default with { Seed = 37, Settings = settings };
        var randomizer = new CharacterSupportBonusRandomizer();
        var standard = randomizer.Transform(source, profile);
        var expanded = randomizer.Transform(source, profile with { Settings = settings with { IncludeSupportMightAndCritAvoid = true } });
        var enemy = CharacterPopulation.GetLearnedRow(1044);
        CheckIncrements(rank => PersonDataLayout.SupportBonusPosition(0, rank), 2, 5);
        CheckIncrements(rank => PersonDataLayout.SupportBonusPosition(0, 20 + rank), 0, 2);
        CheckIncrements(rank => PersonDataLayout.SpecialSupportBonusPosition(0, 4 + rank), 3, 5);
        Assert.Equal((byte)99, expanded.Bytes[PersonDataLayout.SupportBonusPosition(enemy, 0)]);
        Assert.Equal((byte)99, expanded.Bytes[PersonDataLayout.SupportBonusPosition(0, 5)]);
        Assert.Equal((byte)99, expanded.Bytes[PersonDataLayout.SpecialSupportBonusPosition(0, 9)]);

        void CheckIncrements(Func<int, int> position, int minimum, int maximum)
        {
            for (var rank = 0; rank < 5; rank++)
            {
                Assert.Equal((byte)99, standard.Bytes[position(rank)]);
                var previous = rank == 0 ? 0 : expanded.Bytes[position(rank - 1)];
                Assert.InRange(expanded.Bytes[position(rank)] - previous, minimum, maximum);
            }
        }
    }

    [Fact]
    public void BuddingTalentLessonCounts_AffectOnlyNewTalentsOnTheSelectedSide()
    {
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[PersonDataDocument.ExpectedLength]);
        var randomizer = new CharacterActivityRandomizer();
        const int seed = 53;
        var standard = randomizer.RandomizeBuddingTalents(source, seed, true, true, multipleAlliedTalents: true);
        var varied = randomizer.RandomizeBuddingTalents(source, seed, true, true, multipleAlliedTalents: true,
            randomizeAlliedLessonCounts: true);
        var changed = new List<int>();
        for (var slot = 0; slot < PersonDataLayout.BuddingTalentSlotsPerCharacter; slot++)
        for (var row = 0; row < PersonDataLayout.CharacterLearnedDataRecordCount; row++)
        {
            var offset = PersonDataLayout.BuddingTalentPositionForCharacterSlot(row, slot, 2);
            var originalCount = standard.Bytes[offset];
            var variedCount = varied.Bytes[offset];
            if (!CharacterPopulation.IsAlliedLearnedRow(row) || originalCount == 0)
            {
                Assert.Equal(originalCount, variedCount);
                continue;
            }
            Assert.InRange((int)variedCount, row <= 1 ? 3 : 6, row <= 1 ? 9 : 18);
            if (variedCount != originalCount) changed.Add(slot);
            varied.Bytes[offset] = originalCount;
        }
        Assert.Contains(changed, slot => slot > 0);
        Assert.Equal(standard.Bytes, varied.Bytes);
    }

    [Fact]
    public void BuddingTalentTransform_GeneratesOnlySelectedEnemyCharactersFirstSlot()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        var result = new CharacterActivityRandomizer().RandomizeBuddingTalents(new(PersonDataDocument.ExpectedFileName, bytes), 19, false, true);
        foreach (var character in CharacterPopulation.SelectLearnedData(false, true))
        {
            var position = PersonDataLayout.BuddingTalentPositionForCharacterSlot(character, 0, 0);
            var owner = BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(position));
            Assert.Contains(owner, new ushort[] { 2999, (ushort)CharacterPopulation.GetCharacterIndex(character) });
        }
        Assert.Equal((byte)0, result.Bytes[PersonDataLayout.BuddingTalentPositionForCharacterSlot(0, 0, 0)]);
        Assert.Equal((byte)0, result.Bytes[PersonDataLayout.BuddingTalentPositionForCharacterSlot(38, 1, 0)]);
    }

    [Fact]
    public async Task ExportAsync_LessonCountsAloneLeaveVanillaTalentsUntouched()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-lesson-counts-");
        try
        {
            var bytes = new byte[PersonDataDocument.ExpectedLength];
            var talent = PersonDataLayout.BuddingTalentPositionForCharacterSlot(0, 0, 0);
            bytes[talent + 2] = 6;
            bytes[talent + 3] = 6;
            await File.WriteAllBytesAsync(Path.Combine(root.FullName, PersonDataDocument.ExpectedFileName), bytes);
            await File.WriteAllBytesAsync(Path.Combine(root.FullName, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(root.FullName);
            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(root.FullName);
            var profile = RandomizerProfile.Default with
            {
                Settings = RandomizerProfile.Default.Settings with
                {
                    RandomizeBuddingTalentLessonCounts = true,
                    RandomizeEnemyBuddingTalentLessonCounts = true
                }
            };
            var output = Path.Combine(root.FullName, "output");
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExportAsync(workspace, output, profile));
            Assert.Contains("no changes to export", error.Message);
            Assert.False(Directory.Exists(output));
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void CharacterLearnsetCounts_RollAbilitiesAndCombatArtsSeparately()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes[PersonDataLayout.ProficiencyPosition(0, PersonDataLayout.ProficiencyOffsets[0])] = 3;
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var settings = RandomizerProfile.Default.Settings with { RandomizeCharacterSkills = true, RandomizeCharacterCombatArts = true };
        var skills = new CharacterSkillRandomizer();
        var arts = new CharacterCombatArtRandomizer();

        Assert.Contains(Enumerable.Range(0, 128), seed =>
        {
            var profile = RandomizerProfile.Default with { Seed = seed, Settings = settings };
            var learned = skills.Transform(source, profile);
            var combined = arts.Transform(learned, profile);
            return combined.Bytes[PersonDataLayout.SkillPosition(0, 42)] != 0 &&
                combined.Bytes[PersonDataLayout.CombatArtPosition(0, 20)] == 0;
        });
    }

    [Fact]
    public void CharacterTalentsAndPostTimeskipPersonalAbilities_RollSeparately()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes[PersonDataLayout.ProficiencyPosition(0, PersonDataLayout.ProficiencyOffsets[0])] = 3;
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var settings = RandomizerProfile.Default.Settings with { RandomizeBuddingTalents = true, RandomizeCharacterPersonalAbilities = true };
        var talents = new CharacterActivityRandomizer();
        var abilities = new CharacterPersonalAbilityRandomizer();

        Assert.Contains(Enumerable.Range(0, 256), seed =>
        {
            var profile = RandomizerProfile.Default with { Seed = seed, Settings = settings };
            var withTalents = talents.RandomizeBuddingTalents(source, seed, true, false);
            var combined = abilities.Transform(withTalents, profile);
            return combined.Bytes[PersonDataLayout.BuddingTalentPositionForCharacterSlot(0, 0, 2)] == 0 &&
                combined.Bytes[PersonDataLayout.SkillPosition(0, 21)] != byte.MaxValue;
        });
    }

    [Fact]
    public void EnemyPersonalAbilityTransform_FillsAllRowsFromTheGenericPool()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        for (var index = 0; index < PersonDataLayout.EnemySkillRecordCount; index++)
        {
            bytes[PersonDataLayout.EnemySkillPosition(index, 0)] = 99;
            bytes[PersonDataLayout.EnemySkillPosition(index, PersonDataLayout.EnemyPersonalAbilityOffset)] = byte.MaxValue;
        }
        var profile = RandomizerProfile.Default with { Seed = 73, Settings = RandomizerProfile.Default.Settings with { RandomizeEnemyPersonalAbilities = true } };
        var result = new EnemyPersonalAbilityRandomizer().Transform(new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes), profile);
        var abilities = Enumerable.Range(0, PersonDataLayout.EnemySkillRecordCount)
            .Select(index => result.Bytes[PersonDataLayout.EnemySkillPosition(index, PersonDataLayout.EnemyPersonalAbilityOffset)]).ToArray();
        var stream = RandomStreams.Create(73, "character.generic-enemy-personal-abilities");
        Assert.Equal(Enumerable.Range(0, abilities.Length).Select(_ => LegacyAbilityPool.PickGeneric(stream)), abilities);
        Assert.DoesNotContain(byte.MaxValue, abilities);
        Assert.True(abilities.Distinct().Count() > 18);
        Assert.All(Enumerable.Range(0, PersonDataLayout.EnemySkillRecordCount), index => Assert.Equal((byte)99, result.Bytes[PersonDataLayout.EnemySkillPosition(index, 0)]));
    }

    [Fact]
    public void CharacterProficiencyTransform_GeneratesLegacyStrengthAndWeaknessCounts()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        var profile = RandomizerProfile.Default with { Seed = 41, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterProficiencies = true } };
        var output = new CharacterProficiencyRandomizer().Transform(new(PersonDataDocument.ExpectedFileName, bytes), profile);
        foreach (var character in CharacterPopulation.SelectLearnedData(true, false))
        {
            var values = PersonDataLayout.ProficiencyOffsets.Select(offset => output.Bytes[PersonDataLayout.ProficiencyPosition(character, offset)]).ToArray();
            Assert.InRange(values.Count(value => value == 3), 2, 5);
            Assert.InRange(values.Count(value => value == 1), 0, character < 2 ? 0 : 4);
            Assert.Contains((byte)3, values.Take(7));
        }
        Assert.Equal((byte)0, output.Bytes[PersonDataLayout.ProficiencyPosition(42, 20)]);
    }

    [Fact]
    public void CharacterProficiencyRandomizer_KeepsAlliedAndEnemyLearnedDataSeparate()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        for (var entry = 0; entry < PersonDataLayout.CharacterWeaponRankRecordCount; entry++)
        for (var field = 0; field < PersonDataLayout.ProficiencyOffsets.Count; field++)
            bytes[PersonDataLayout.ProficiencyPosition(entry, PersonDataLayout.ProficiencyOffsets[field])] = (byte)(entry + 1);
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);

        var allied = new CharacterProficiencyRandomizer().Transform(source, RandomizerProfile.Default with { Seed = 41, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterProficiencies = true } });
        var enemies = new CharacterProficiencyRandomizer().Transform(source, RandomizerProfile.Default with { Seed = 41, Settings = RandomizerProfile.Default.Settings with { RandomizeEnemyCharacterProficiencies = true } });

        foreach (var entry in CharacterPopulation.SelectLearnedData(false, true))
            Assert.Equal((byte)(entry + 1), allied.Bytes[PersonDataLayout.ProficiencyPosition(entry, PersonDataLayout.ProficiencyOffsets[0])]);
        foreach (var entry in CharacterPopulation.SelectLearnedData(true, false))
            Assert.Equal((byte)(entry + 1), enemies.Bytes[PersonDataLayout.ProficiencyPosition(entry, PersonDataLayout.ProficiencyOffsets[0])]);
        Assert.All(CharacterPopulation.SelectLearnedData(true, false), entry => Assert.InRange(allied.Bytes[PersonDataLayout.ProficiencyPosition(entry, PersonDataLayout.ProficiencyOffsets[0])], (byte)1, (byte)3));
        Assert.All(CharacterPopulation.SelectLearnedData(false, true), entry => Assert.InRange(enemies.Bytes[PersonDataLayout.ProficiencyPosition(entry, PersonDataLayout.ProficiencyOffsets[0])], (byte)1, (byte)3));
    }

    [Fact]
    public void CharacterSpellTransform_GeneratesProficiencyAwareTypedLists()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes[PersonDataLayout.ProficiencyPosition(0, PersonDataLayout.ProficiencyOffsets[5])] = 3;
        bytes[PersonDataLayout.ProficiencyPosition(0, PersonDataLayout.ProficiencyOffsets[6])] = 3;
        var profile = RandomizerProfile.Default with { Seed = 53, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterSpells = true } };
        var transformed = new CharacterSpellRandomizer().Transform(new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes), profile);

        var validReason = Enumerable.Range(0, 24).Select(value => (byte)value).ToHashSet();
        var validFaith = Enumerable.Range(24, 14).Select(value => (byte)value).ToHashSet();
        Assert.InRange(Enumerable.Range(0, 5).Count(slot => transformed.Bytes[PersonDataLayout.SpellPosition(0, 5 + slot)] != byte.MaxValue), 4, 5);
        Assert.Equal(5, Enumerable.Range(0, 5).Count(slot => transformed.Bytes[PersonDataLayout.SpellPosition(0, 10 + slot)] != byte.MaxValue));
        Assert.All(Enumerable.Range(0, 5).Where(slot => transformed.Bytes[PersonDataLayout.SpellPosition(0, 5 + slot)] != byte.MaxValue), slot => Assert.Contains(transformed.Bytes[PersonDataLayout.SpellPosition(0, 5 + slot)], validReason));
        Assert.All(Enumerable.Range(0, 5), slot => Assert.Contains(transformed.Bytes[PersonDataLayout.SpellPosition(0, 10 + slot)], validFaith));
        Assert.All(Enumerable.Range(0, 5).Where(slot => transformed.Bytes[PersonDataLayout.SpellPosition(0, 5 + slot)] != byte.MaxValue), slot => Assert.InRange(transformed.Bytes[PersonDataLayout.SpellPosition(0, 15 + slot)], (byte)2, (byte)9));
        Assert.Equal((byte)0, transformed.Bytes[PersonDataLayout.SpellTableOffset - 1]);
    }

    [Fact]
    public void CharacterSpellTransform_UsesNewBuddingTalentStrengthOnTheSelectedSide()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes[PersonDataLayout.BuddingTalentPositionForCharacterSlot(0, 0, 2)] = 6;
        bytes[PersonDataLayout.BuddingTalentPositionForCharacterSlot(0, 0, 3)] = 6;
        bytes[PersonDataLayout.BuddingTalentPositionForCharacterSlot(1, 1, 2)] = 6;
        bytes[PersonDataLayout.BuddingTalentPositionForCharacterSlot(1, 1, 3)] = 5;
        bytes[PersonDataLayout.BuddingTalentPositionForCharacterSlot(1, 1, 5)] = byte.MaxValue;
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var options = RandomizerProfile.Default.Settings with
        {
            RandomizeCharacterSpells = true, RandomizeBuddingTalents = true,
            AllowMultipleAlliedBuddingTalents = true, EnsureAlliedSpellsAtD = true
        };
        var randomizer = new CharacterSpellRandomizer();
        foreach (var seed in Enumerable.Range(0, 16))
        {
            var result = randomizer.Transform(source, RandomizerProfile.Default with { Seed = seed, Settings = options });
            Assert.Equal(5, Enumerable.Range(10, 5).Count(slot => result.Bytes[PersonDataLayout.SpellPosition(0, slot)] != byte.MaxValue));
            Assert.InRange(Enumerable.Range(5, 5).Count(slot => result.Bytes[PersonDataLayout.SpellPosition(1, slot)] != byte.MaxValue), 4, 5);
            Assert.NotEqual(byte.MaxValue, result.Bytes[PersonDataLayout.BuddingTalentPositionForCharacterSlot(1, 1, 5)]);
            foreach (var row in new[] { 0, 38, 43, 44 })
            {
                Assert.Equal((byte)2, result.Bytes[PersonDataLayout.SpellPosition(row, 0)]);
                Assert.Equal((byte)2, result.Bytes[PersonDataLayout.SpellPosition(row, 15)]);
            }
            Assert.Equal((byte)0, result.Bytes[PersonDataLayout.SpellPosition(42, 15)]);
        }
    }

    [Fact]
    public void CharacterSpellTransform_TalentRewardDoesNotAdvanceTheSpellStream()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes[PersonDataLayout.ProficiencyPosition(0, PersonDataLayout.ProficiencyOffsets[5])] = 3;
        var talent = PersonDataLayout.BuddingTalentPositionForCharacterSlot(0, 0, 0);
        bytes[talent + 2] = 6;
        bytes[talent + 3] = 5;
        bytes[talent + 5] = byte.MaxValue;
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with
        {
            Seed = 42,
            Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterSpells = true }
        };
        var randomizer = new CharacterSpellRandomizer();

        var spellsOnly = randomizer.Transform(source, profile, out var spellSchools);
        var withTalent = randomizer.Transform(source,
            profile with { Settings = profile.Settings with { RandomizeBuddingTalents = true } }, out var talentSchools);

        Assert.Equal(spellSchools, talentSchools);
        Assert.Equal(byte.MaxValue, spellsOnly.Bytes[talent + 5]);
        Assert.NotEqual(byte.MaxValue, withTalent.Bytes[talent + 5]);
        withTalent.Bytes[talent + 5] = byte.MaxValue;
        Assert.Equal(spellsOnly.Bytes, withTalent.Bytes);
    }

    [Fact]
    public void CharacterSkillTransform_GeneratesProficiencyMatchedLearnsets()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        for (var character = 0; character < 45; character++)
            bytes[PersonDataLayout.ProficiencyPosition(character, 20)] = 3;
        var profile = RandomizerProfile.Default with { Seed = 59, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterSkills = true } };
        var result = new CharacterSkillRandomizer().Transform(new(PersonDataDocument.ExpectedFileName, bytes), profile);
        Assert.Contains(CharacterPopulation.SelectLearnedData(true, false), character => result.Bytes[PersonDataLayout.SkillPosition(character, 42)] != 0);
        foreach (var character in CharacterPopulation.SelectLearnedData(true, false))
        {
            var active = Enumerable.Range(0, 20).Where(slot => result.Bytes[PersonDataLayout.SkillPosition(character, 42 + slot)] != 0).ToArray();
            Assert.InRange(active.Length, 0, 4);
            Assert.All(active, slot => Assert.Equal((byte)0, result.Bytes[PersonDataLayout.SkillPosition(character, 0 + slot)]));
        }
        Assert.Equal((byte)0, result.Bytes[PersonDataLayout.SkillPosition(42, 42)]);
    }

    [Fact]
    public void CharacterSkillTransform_PreservesStandardSlotsOnTheSelectedSide()
    {
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[PersonDataDocument.ExpectedLength]);
        var profile = RandomizerProfile.Default with
        {
            Seed = 59,
            Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterSkills = true, PreserveAlliedGenericAbilitySlots = true }
        };
        var output = new CharacterSkillRandomizer().Transform(source, profile);

        foreach (var row in new[] { 0, 38, 43, 44 })
        {
            Assert.Equal(new byte[] { 7, 5, 5 }, Enumerable.Range(0, 3).Select(slot => output.Bytes[PersonDataLayout.SkillPosition(row, slot)]));
            Assert.Equal(new byte[] { 4, 10, 11 }, Enumerable.Range(0, 3).Select(slot => output.Bytes[PersonDataLayout.SkillPosition(row, 42 + slot)]));
            Assert.All(Enumerable.Range(0, 3), slot => Assert.NotEqual(byte.MaxValue, output.Bytes[PersonDataLayout.SkillPosition(row, 22 + slot)]));
        }
        Assert.Equal((byte)0, output.Bytes[PersonDataLayout.SkillPosition(42, 42)]);
    }

    [Fact]
    public void CharacterReasonRewards_UseLegacyFallbackPoolsWhenSpellsAreUnchanged()
    {
        var blackSpellBytes = new byte[PersonDataDocument.ExpectedLength];
        var darkSpellBytes = new byte[PersonDataDocument.ExpectedLength];
        var rows = CharacterPopulation.SelectLearnedData(true, false).ToArray();
        foreach (var row in rows)
        {
            foreach (var skill in Enumerable.Range(0, PersonDataLayout.ProficiencyOffsets.Count).Where(skill => skill != 5))
            {
                var position = PersonDataLayout.ProficiencyPosition(row, PersonDataLayout.ProficiencyOffsets[skill]);
                blackSpellBytes[position] = darkSpellBytes[position] = 3;
            }
            for (var slot = 5; slot < 10; slot++)
                darkSpellBytes[PersonDataLayout.SpellPosition(row, slot)] = 14;
        }
        var blackSource = new PersonDataDocument(PersonDataDocument.ExpectedFileName, blackSpellBytes);
        var darkSource = new PersonDataDocument(PersonDataDocument.ExpectedFileName, darkSpellBytes);
        var profile = RandomizerProfile.Default with
        {
            Seed = 59,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeCharacterSkills = true, PreserveAlliedGenericAbilitySlots = true
            }
        };
        var activity = new CharacterActivityRandomizer();
        var blackTalents = activity.RandomizeBuddingTalents(blackSource, 59, true, false);
        var darkTalents = activity.RandomizeBuddingTalents(darkSource, 59, true, false);
        var talentRewards = rows
            .Select(row => PersonDataLayout.BuddingTalentPositionForCharacterSlot(row, 0, 5))
            .ToArray();
        Assert.Equal(talentRewards.Select(pos => blackTalents.Bytes[pos]), talentRewards.Select(pos => darkTalents.Bytes[pos]));
        Assert.Contains(talentRewards, pos => blackTalents.Bytes[pos] != byte.MaxValue);
        Assert.All(talentRewards, pos => Assert.DoesNotContain(blackTalents.Bytes[pos], new byte[] { 25, 26, 27, 28, 29, 45, 47, 53, 55, 61, 63, 130, 131, 168, 169, 172, 173, 222, 223 }));

        var learned = new CharacterSkillRandomizer();
        var blackSkills = learned.Transform(blackSource, profile);
        var darkSkills = learned.Transform(darkSource, profile);
        var reasonRewards = rows.SelectMany(row => new[] { 23, 24 }.Select(slot => PersonDataLayout.SkillPosition(row, slot))).ToArray();
        Assert.Equal(reasonRewards.Select(pos => blackSkills.Bytes[pos]), reasonRewards.Select(pos => darkSkills.Bytes[pos]));
        Assert.Contains(reasonRewards, pos => blackSkills.Bytes[pos] is 47 or 55 or 63 or 131 or 169 or 173 or 223);
    }

    [Fact]
    public void CharacterReasonRewards_RetainBothRolledSchoolsWhenOnlyBlackSpellsWereDrawn()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        var rows = CharacterPopulation.SelectLearnedData(true, false).ToArray();
        foreach (var row in rows)
        foreach (var offset in PersonDataLayout.ProficiencyOffsets.Take(6))
            bytes[PersonDataLayout.ProficiencyPosition(row, offset)] = 3;

        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var settings = RandomizerProfile.Default.Settings with
        {
            RandomizeCharacterSpells = true, RandomizeCharacterSkills = true,
            PreserveAlliedGenericAbilitySlots = true, RandomizeCharacterPersonalAbilities = true
        };
        var randomizer = new CharacterSpellRandomizer();
        var example = Enumerable.Range(1, 64).Select(seed =>
        {
            var rolled = randomizer.Transform(source, RandomizerProfile.Default with { Seed = seed, Settings = settings }, out var schools);
            var row = rows.FirstOrDefault(row => schools[row] == (ReasonSpellSchools.Black | ReasonSpellSchools.Dark)
                && Enumerable.Range(5, 5).All(slot => rolled.Bytes[PersonDataLayout.SpellPosition(row, slot)] is < 14 or byte.MaxValue), -1);
            return (Rolled: rolled, Schools: schools, Row: row);
        }).First(result => result.Row >= 0);
        Assert.Equal(ReasonSpellSchools.None, example.Schools[CharacterPopulation.GetLearnedRow(1044)]);

        var learned = new CharacterSkillRandomizer();
        var personal = new CharacterPersonalAbilityRandomizer();
        var learnedDark = false;
        var personalDark = false;
        for (var seed = 1; seed <= 512 && (!learnedDark || !personalDark); seed++)
        {
            var profile = RandomizerProfile.Default with { Seed = seed, Settings = settings };
            var learnedResult = learned.Transform(example.Rolled, profile, example.Schools);
            var personalResult = personal.Transform(example.Rolled, profile, example.Schools);
            learnedDark |= IsDarkOnly(learnedResult.Bytes[PersonDataLayout.SkillPosition(example.Row, 23)])
                || IsDarkOnly(learnedResult.Bytes[PersonDataLayout.SkillPosition(example.Row, 24)]);
            personalDark |= IsDarkOnly(personalResult.Bytes[PersonDataLayout.SkillPosition(example.Row, 20)]);
        }
        Assert.True(learnedDark);
        Assert.True(personalDark);

        static bool IsDarkOnly(byte ability) => ability is 47 or 55 or 63 or 131 or 169 or 173 or 223;
    }

    [Fact]
    public void CharacterSkillTransform_IncludesGeneratedTalentOnlyForItsSelectedSide()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        for (var character = 0; character < PersonDataLayout.CharacterLearnedDataRecordCount; character++)
        {
            var offset = PersonDataLayout.BuddingTalentPositionForCharacterSlot(character, 0, 0);
            bytes[offset + 2] = 12;
            bytes[offset + 3] = 2;
        }
        var settings = RandomizerProfile.Default.Settings with
        {
            RandomizeCharacterSkills = true, RandomizeEnemyCharacterSkills = true, RandomizeEnemyBuddingTalents = true
        };
        var result = new CharacterSkillRandomizer().Transform(new(PersonDataDocument.ExpectedFileName, bytes),
            RandomizerProfile.Default with { Seed = 59, Settings = settings });
        var learned = Enumerable.Range(0, PersonDataLayout.CharacterLearnedDataRecordCount)
            .Select(character => Enumerable.Range(0, 20).Select(slot => result.Bytes[PersonDataLayout.SkillPosition(character, slot)]).ToArray()).ToArray();
        Assert.All(CharacterPopulation.SelectLearnedData(true, false).Select(row => learned[row]),
            skills => Assert.All(skills, skill => Assert.Equal(byte.MaxValue, skill)));
        Assert.Contains(CharacterPopulation.SelectLearnedData(false, true).Select(row => learned[row]), skills => skills.Contains((byte)2));
        Assert.All(CharacterPopulation.SelectLearnedData(false, true).Select(row => learned[row]),
            skills => Assert.All(skills, skill => Assert.Contains(skill, new byte[] { 2, byte.MaxValue })));
    }

    [Fact]
    public void CharacterCombatArtTransform_GeneratesProficiencyMatchedLearnsets()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        for (var character = 0; character < 45; character++)
            bytes[PersonDataLayout.ProficiencyPosition(character, 20)] = 3;
        var profile = RandomizerProfile.Default with { Seed = 59, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterCombatArts = true } };
        var result = new CharacterCombatArtRandomizer().Transform(new(PersonDataDocument.ExpectedFileName, bytes), profile);
        Assert.Contains(CharacterPopulation.SelectLearnedData(true, false), character => result.Bytes[PersonDataLayout.CombatArtPosition(character, 20)] != 0);
        foreach (var character in CharacterPopulation.SelectLearnedData(true, false))
        {
            var active = Enumerable.Range(0, 10).Where(slot => result.Bytes[PersonDataLayout.CombatArtPosition(character, 20 + slot)] != 0).ToArray();
            Assert.InRange(active.Length, 0, 5);
            Assert.All(active, slot => Assert.Equal((byte)0, result.Bytes[PersonDataLayout.CombatArtPosition(character, 10 + slot)]));
        }
        Assert.Equal((byte)0, result.Bytes[PersonDataLayout.CombatArtPosition(42, 20)]);
    }

    [Fact]
    public void CharacterWeaponLoadoutTransform_PreservesCompleteRecordsAndOnlyTouchesTheLoadoutTable()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        for (var entry = 0; entry < PersonDataLayout.CharacterLearnedDataRecordCount; entry++)
        {
            bytes[PersonDataLayout.WeaponLoadoutPosition(entry, 0)] = (byte)(100 + entry);
            bytes[PersonDataLayout.WeaponLoadoutPosition(entry, 1)] = (byte)(150 + entry);
        }
        var profile = RandomizerProfile.Default with { Seed = 67, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterWeaponLoadouts = true } };
        var transformed = new CharacterWeaponLoadoutRandomizer().Transform(new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes), profile);

        Assert.All(Enumerable.Range(0, PersonDataLayout.CharacterLearnedDataRecordCount), entry => Assert.Equal(transformed.Bytes[PersonDataLayout.WeaponLoadoutPosition(entry, 0)] + 50, transformed.Bytes[PersonDataLayout.WeaponLoadoutPosition(entry, 1)]));
        Assert.Equal((byte)0, transformed.Bytes[PersonDataLayout.WeaponLoadoutTableOffset - 1]);
    }

    [Fact]
    public void CharacterWeaponLoadoutTransform_NeverCrossesPhysicalWeaponProficiencyGroups()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        for (var entry = 0; entry < PersonDataLayout.CharacterLearnedDataRecordCount; entry++)
        {
            bytes[PersonDataLayout.WeaponLoadoutPosition(entry, 0)] = (byte)entry;
            // Entries 0-21 are sword-proficient; the rest are lance-proficient.
            var proficiencyOffset = entry < 22 ? PersonDataLayout.ProficiencyOffsets[0] : PersonDataLayout.ProficiencyOffsets[1];
            bytes[PersonDataLayout.ProficiencyPosition(entry, proficiencyOffset)] = 3;
        }
        var profile = RandomizerProfile.Default with { Seed = 13, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterWeaponLoadouts = true } };
        var transformed = new CharacterWeaponLoadoutRandomizer().Transform(new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes), profile);

        for (var entry = 0; entry < PersonDataLayout.CharacterLearnedDataRecordCount; entry++)
        {
            var sourceEntry = transformed.Bytes[PersonDataLayout.WeaponLoadoutPosition(entry, 0)];
            Assert.Equal(entry < 22, sourceEntry < 22);
        }
    }

    [Fact]
    public void CharacterStartingInventoryTransform_UsesUnitTierAndClearsUnselectedSlots()
    {
        var personBytes = new byte[PersonDataDocument.ExpectedLength];
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        personBytes[PersonDataLayout.ProficiencyPosition(0, PersonDataLayout.ProficiencyOffsets[0])] = 3;
        personBytes[PersonDataLayout.StartingClassPosition(0)] = 0;
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.TierOffset)] = 6;
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        personBytes[PersonDataLayout.WeaponLoadoutPosition(0, PersonDataLayout.StartingInventoryItemOffset)] = 91;
        personBytes[PersonDataLayout.WeaponLoadoutPosition(1, PersonDataLayout.StartingWeaponOffset)] = 92;
        var profile = RandomizerProfile.Default with { Seed = 12, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterStartingInventories = true } };

        var transformed = new CharacterStartingInventoryRandomizer(new ClassDataFormat()).Transform(
            new(PersonDataDocument.ExpectedFileName, personBytes), new(ClassDataDocument.ExpectedFileName, classBytes), profile);

        var weaponId = BinaryPrimitives.ReadUInt16LittleEndian(transformed.Bytes.AsSpan(PersonDataLayout.WeaponLoadoutPosition(0, PersonDataLayout.StartingWeaponOffset), sizeof(ushort)));
        Assert.Contains(weaponId, new ushort[] { 16, 21, 56, 128, 133, 168 });
        Assert.Equal((byte)0, transformed.Bytes[PersonDataLayout.WeaponLoadoutPosition(0, PersonDataLayout.StartingInventoryItemOffset)]);
        Assert.Equal((byte)0, transformed.Bytes[PersonDataLayout.WeaponLoadoutPosition(1, PersonDataLayout.StartingWeaponOffset)]);
        var battalionPositions = CharacterPopulation.Select(true, false)
            .Select(character => PersonDataLayout.CharacterRecordPosition(character, PersonDataLayout.StartingBattalionOffset)).ToHashSet();
        for (var index = 0; index < personBytes.Length; index++)
        {
            var offset = index - PersonDataLayout.WeaponLoadoutTableOffset;
            var canChange = offset >= 0 && offset / PersonDataLayout.WeaponLoadoutRecordLength < PersonDataLayout.CharacterLearnedDataRecordCount
                && CharacterPopulation.IsAlliedLearnedRow(offset / PersonDataLayout.WeaponLoadoutRecordLength)
                && offset % PersonDataLayout.WeaponLoadoutRecordLength is >= 2 and <= 5;
            if (!canChange && !battalionPositions.Contains(index)) Assert.Equal(personBytes[index], transformed.Bytes[index]);
        }
    }

    [Fact]
    public void CharacterStartingInventoryTransform_RollsBattalionsForTheSelectedRosterAndMatchesRankWhenEnabled()
    {
        var people = Enumerable.Repeat(byte.MaxValue, PersonDataDocument.ExpectedLength).ToArray();
        var itemBytes = CreateItemDataBytes();
        for (var index = 0; index < ItemDataLayout.BattalionRecordCount; index++)
            itemBytes[ItemDataLayout.BattalionPosition(index, ItemDataLayout.BattalionRankOffset)] = (byte)(index % 5);
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, people);
        var items = new ItemDataDocument(ItemDataDocument.ExpectedFileName, itemBytes);
        var classes = new ClassDataDocument(ClassDataDocument.ExpectedFileName, new byte[ClassDataDocument.ExpectedLength]);
        var settings = RandomizerProfile.Default.Settings with { RandomizeEnemyCharacterStartingInventories = true };
        var profile = RandomizerProfile.Default with { Seed = 12, Settings = settings };
        var randomizer = new CharacterStartingInventoryRandomizer(new ClassDataFormat());

        var unrestricted = randomizer.Transform(source, classes, profile, items);
        var ranked = randomizer.Transform(source, classes, profile with { Settings = settings with { RandomizeBattalions = true } }, items);

        Assert.InRange(Battalion(unrestricted, 39), (byte)0, (byte)199);
        Assert.Equal((byte)200, Battalion(ranked, 53)); // Starter-tier enemy
        foreach (var (character, rank) in new[] { (100, 0), (101, 1), (39, 2), (41, 3), (40, 4) })
        {
            var selected = Battalion(ranked, character);
            Assert.InRange(selected, (byte)0, (byte)199);
            Assert.Equal(rank, itemBytes[ItemDataLayout.BattalionPosition(selected, ItemDataLayout.BattalionRankOffset)]);
        }
        Assert.Equal(byte.MaxValue, Battalion(ranked, 0));
        Assert.Equal(byte.MaxValue, Battalion(ranked, 160));

        static byte Battalion(PersonDataDocument document, int character) =>
            document.Bytes[PersonDataLayout.CharacterRecordPosition(character, PersonDataLayout.StartingBattalionOffset)];
    }

    [Fact]
    public void CharacterStartingInventoryTransform_PreservesTheLegacyStoryWeaponOverride()
    {
        var personBytes = new byte[PersonDataDocument.ExpectedLength];
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        var profile = RandomizerProfile.Default with { Seed = 12, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterStartingInventories = true } };

        var transformed = new CharacterStartingInventoryRandomizer(new ClassDataFormat()).Transform(
            new(PersonDataDocument.ExpectedFileName, personBytes), new(ClassDataDocument.ExpectedFileName, classBytes), profile);

        Assert.Equal((ushort)70, BinaryPrimitives.ReadUInt16LittleEndian(transformed.Bytes.AsSpan(
            PersonDataLayout.WeaponLoadoutPosition(32, PersonDataLayout.StartingWeaponOffset), sizeof(ushort))));
    }

    [Fact]
    public void CharacterStartingInventoryTransform_GeneratesOnlyTheSelectedSideConsumableItems()
    {
        var personBytes = new byte[PersonDataDocument.ExpectedLength];
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        var profile = RandomizerProfile.Default with { Seed = 12, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterStartingInventories = true, RandomizeCharacterStartingInventoryItems = true } };

        var randomizer = new CharacterStartingInventoryRandomizer(new ClassDataFormat());
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, personBytes);
        var classes = new ClassDataDocument(ClassDataDocument.ExpectedFileName, classBytes);
        Assert.Same(source, randomizer.Transform(source, classes, profile with
        {
            Settings = profile.Settings with { RandomizeCharacterStartingInventories = false }
        }));
        var transformed = randomizer.Transform(source, classes, profile);

        foreach (var index in CharacterPopulation.SelectLearnedData(true, false))
        {
            var item = BinaryPrimitives.ReadUInt16LittleEndian(transformed.Bytes.AsSpan(PersonDataLayout.WeaponLoadoutPosition(index, PersonDataLayout.StartingInventoryItemOffset), sizeof(ushort)));
            Assert.InRange(item, (ushort)1_000, (ushort)1_161);
        }
        foreach (var index in CharacterPopulation.SelectLearnedData(false, true))
            Assert.Equal((ushort)0, BinaryPrimitives.ReadUInt16LittleEndian(transformed.Bytes.AsSpan(PersonDataLayout.WeaponLoadoutPosition(index, PersonDataLayout.StartingInventoryItemOffset), sizeof(ushort))));
    }

    [Fact]
    public void CharacterStartingInventoryTransform_CanGenerateOnlyEnemyConsumableItems()
    {
        var personBytes = new byte[PersonDataDocument.ExpectedLength];
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        var profile = RandomizerProfile.Default with { Seed = 12, Settings = RandomizerProfile.Default.Settings with { RandomizeEnemyCharacterStartingInventories = true, RandomizeEnemyCharacterStartingInventoryItems = true } };

        var transformed = new CharacterStartingInventoryRandomizer(new ClassDataFormat()).Transform(
            new(PersonDataDocument.ExpectedFileName, personBytes), new(ClassDataDocument.ExpectedFileName, classBytes), profile);

        foreach (var index in CharacterPopulation.SelectLearnedData(true, false))
            Assert.Equal((ushort)0, BinaryPrimitives.ReadUInt16LittleEndian(transformed.Bytes.AsSpan(PersonDataLayout.WeaponLoadoutPosition(index, PersonDataLayout.StartingInventoryItemOffset), sizeof(ushort))));
        foreach (var index in CharacterPopulation.SelectLearnedData(false, true))
        {
            var item = BinaryPrimitives.ReadUInt16LittleEndian(transformed.Bytes.AsSpan(PersonDataLayout.WeaponLoadoutPosition(index, PersonDataLayout.StartingInventoryItemOffset), sizeof(ushort)));
            Assert.InRange(item, (ushort)1_000, (ushort)1_161);
        }
    }

    [Fact]
    public void CharacterStartingInventoryTransform_CanTargetOnlyEnemySetupRecords()
    {
        var personBytes = new byte[PersonDataDocument.ExpectedLength];
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        personBytes[PersonDataLayout.ProficiencyPosition(42, PersonDataLayout.ProficiencyOffsets[0])] = 3;
        personBytes[PersonDataLayout.StartingClassPosition(1044)] = 0;
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.TierOffset)] = 0;
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        var profile = RandomizerProfile.Default with { Seed = 12, Settings = RandomizerProfile.Default.Settings with { RandomizeEnemyCharacterStartingInventories = true } };

        var transformed = new CharacterStartingInventoryRandomizer(new ClassDataFormat()).Transform(
            new(PersonDataDocument.ExpectedFileName, personBytes), new(ClassDataDocument.ExpectedFileName, classBytes), profile);

        var enemyWeapon = BinaryPrimitives.ReadUInt16LittleEndian(transformed.Bytes.AsSpan(PersonDataLayout.WeaponLoadoutPosition(42, PersonDataLayout.StartingWeaponOffset), sizeof(ushort)));
        Assert.Contains(enemyWeapon, new ushort[] { 16, 21, 56, 128, 133, 168 });
        Assert.Equal((ushort)0, BinaryPrimitives.ReadUInt16LittleEndian(transformed.Bytes.AsSpan(PersonDataLayout.WeaponLoadoutPosition(0, PersonDataLayout.StartingWeaponOffset), sizeof(ushort))));
    }

    [Fact]
    public void Validate_RejectsAnUnexpectedLength()
    {
        var result = new PersonDataFormat().Validate(new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[12]));
        Assert.False(result.IsValid);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "PERSON002");
    }

    [Fact]
    public void LobbyCommonFormat_AcceptsOnlyTheCharacterizedDumpRevision()
    {
        var format = new LobbyCommonFormat();
        Assert.True(format.Validate(new LobbyCommonDocument(LobbyCommonDocument.ExpectedFileName, new byte[LobbyCommonDocument.ExpectedLength])).IsValid);
        Assert.False(format.Validate(new LobbyCommonDocument(LobbyCommonDocument.ExpectedFileName, new byte[LobbyCommonDocument.ExpectedLength - 1])).IsValid);
    }

    [Fact]
    public void RecruitmentRequirementTransform_PreservesMissingRequirementsAndIneligibleRows()
    {
        var bytes = new byte[LobbyCommonDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 5);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4 + (4 * 8)), 64);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8 + (4 * 8)), 1_478);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(68), 101);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(72), 14);
        for (var entry = 0; entry < 101; entry++) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(128 + (entry * 14)), ushort.MaxValue);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(128), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(142), 25);
        bytes[142 + 9] = 255;
        bytes[142 + 10] = 255;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(156), 26);
        var source = new LobbyCommonDocument(LobbyCommonDocument.ExpectedFileName, bytes);
        var result = new RecruitmentRequirementRandomizer(new LobbyCommonFormat()).Transform(source, 7);
        for (var index = 0; index < bytes.Length; index++) if (!new[] { 137, 138, 139, 141 }.Contains(index)) Assert.Equal(bytes[index], result.Bytes[index]);
        Assert.Contains(result.Bytes[137], new byte[] { 0, 1, 2, 3, 4, 5, 6, 8 }); Assert.InRange(result.Bytes[138], (byte)0, (byte)10); Assert.InRange(result.Bytes[139], (byte)4, (byte)6); Assert.InRange(result.Bytes[141], (byte)10, (byte)20);
    }

    [Fact]
    public void RecruitmentRecommendationTransform_UsesTierAndSideSpecificSlots()
    {
        var lobby = new byte[LobbyCommonDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(lobby, 5);
        BinaryPrimitives.WriteUInt32LittleEndian(lobby.AsSpan(36), 64);
        BinaryPrimitives.WriteUInt32LittleEndian(lobby.AsSpan(40), 1478);
        BinaryPrimitives.WriteUInt32LittleEndian(lobby.AsSpan(68), 101);
        BinaryPrimitives.WriteUInt32LittleEndian(lobby.AsSpan(72), 14);
        for (var row = 0; row < 101; row++)
        {
            var offset = 128 + row * 14;
            BinaryPrimitives.WriteUInt16LittleEndian(lobby.AsSpan(offset), ushort.MaxValue);
            lobby[offset + 6] = lobby[offset + 8] = 99;
        }
        BinaryPrimitives.WriteUInt16LittleEndian(lobby.AsSpan(128), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(lobby.AsSpan(142), 27);
        BinaryPrimitives.WriteUInt16LittleEndian(lobby.AsSpan(156), 1040);
        var people = new byte[PersonDataDocument.ExpectedLength];
        var classes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 1; index <= 2; index++)
        {
            classes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = (byte)index;
            classes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            classes[ClassDataLayout.CertificationPosition(index, 2)] = 1;
        }
        var profile = RandomizerProfile.Default with { Seed = 1, Settings = RandomizerProfile.Default.Settings with
        {
            RandomizeCharacterStartingClasses = true,
            RandomizeEnemyCharacterClassProgression = true
        } };
        var result = new RecruitmentRequirementRandomizer(new LobbyCommonFormat()).TransformClassRecommendations(
            new(LobbyCommonDocument.ExpectedFileName, lobby), new(PersonDataDocument.ExpectedFileName, people),
            new(ClassDataDocument.ExpectedFileName, classes), profile);
        Assert.Equal(new byte[] { 99, 99 }, new[] { result.Bytes[134], result.Bytes[136] });
        Assert.Equal(new byte[] { 2, 2 }, new[] { result.Bytes[148], result.Bytes[150] });
        Assert.Equal(new byte[] { 99, 99 }, new[] { result.Bytes[162], result.Bytes[164] });
        var alliedProgression = new RecruitmentRequirementRandomizer(new LobbyCommonFormat()).TransformClassRecommendations(
            new(LobbyCommonDocument.ExpectedFileName, lobby), new(PersonDataDocument.ExpectedFileName, people),
            new(ClassDataDocument.ExpectedFileName, classes), profile with { Settings = profile.Settings with { RandomizeCharacterClassProgression = true } });
        Assert.Equal(new byte[] { 1, 2 }, new[] { alliedProgression.Bytes[162], alliedProgression.Bytes[164] });
    }

    [Fact]
    public void ShopForgeAndQuestMultipliersUseSeparateSeededRolls()
    {
        const int sampleCount = 12;
        const ushort baseAmount = 10_000;
        const int seed = 41;
        var shopBytes = CreateShopDataBytes();
        var weaponOffsets = Enumerable.Range(0, sampleCount).Select(index => 172 + 20 * index).ToArray();
        var forgeOffsets = Enumerable.Range(0, sampleCount).Select(index => 12_428 + 12 * index).ToArray();
        foreach (var offset in weaponOffsets.Concat(forgeOffsets))
            BinaryPrimitives.WriteUInt16LittleEndian(shopBytes.AsSpan(offset), baseAmount);

        var questBytes = new byte[LobbyQuestDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(questBytes, 3);
        WriteTableHeader(questBytes, 0, 28, 7_916, 151, 52);
        WriteTableHeader(questBytes, 1, 7_944, 464, 1, 400);
        WriteTableHeader(questBytes, 2, 8_408, 264, 20, 10);
        var questOffsets = Enumerable.Range(0, sampleCount / 2)
            .SelectMany(index => new[] { 92 + 52 * index, 94 + 52 * index }).ToArray();
        foreach (var offset in questOffsets)
            BinaryPrimitives.WriteUInt16LittleEndian(questBytes.AsSpan(offset), baseAmount);

        var shopFormat = new ShopDataFormat();
        var shop = new ShopDataDocument(ShopDataDocument.ExpectedFileName, shopBytes);
        var repriced = new WeaponShopPriceRandomizer(shopFormat).Transform(shop, seed, new(true, false, false, false, false));
        var forgeRandomizer = new ForgeRecipeRandomizer(shopFormat);
        var forgeCosts = forgeRandomizer.Transform(repriced, seed, new(true, false, false, false));
        var fullForge = forgeRandomizer.Transform(repriced, seed, new(true, true, true, true));
        var quests = new QuestRewardRandomizer(new LobbyQuestFormat()).Transform(new(LobbyQuestDocument.ExpectedFileName, questBytes), seed);

        var weaponValues = ReadValues(repriced.Bytes, weaponOffsets);
        var forgeValues = ReadValues(forgeCosts.Bytes, forgeOffsets);
        var questValues = ReadValues(quests.Bytes, questOffsets);
        Assert.Equal(forgeValues, ReadValues(fullForge.Bytes, forgeOffsets));
        // With a shared multiplier, rounding to tens versus hundreds differs by at most 50 gold.
        Assert.Contains(weaponValues.Zip(forgeValues), pair => Math.Abs(pair.First - pair.Second) > 50);
        Assert.Contains(weaponValues.Zip(questValues), pair => Math.Abs(pair.First - pair.Second) > 50);
        Assert.Contains(forgeValues.Zip(questValues), pair => pair.First != pair.Second);

        static ushort[] ReadValues(byte[] bytes, int[] offsets) =>
            offsets.Select(offset => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset))).ToArray();
    }

    [Fact]
    public void QuestRewardTransform_UsesNamedBattalionsAndSameFunctionItems()
    {
        var bytes = new byte[LobbyQuestDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 3); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 28); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), 7_916); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12), 7_944); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 464); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(20), 8_408); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(24), 264);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(32), 151); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(36), 52); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8_412), 20); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8_416), 10);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(92), 1_000); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(94), 2_000); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8_472), 3_000); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(118), 11); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(120), 12); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(124), 1003); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(126), ushort.MaxValue); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8_476), 600);
        var source = new LobbyQuestDocument(LobbyQuestDocument.ExpectedFileName, bytes); var result = new QuestRewardRandomizer(new LobbyQuestFormat()).Transform(source, 41);
        Assert.Equal(result.Bytes, new QuestRewardRandomizer(new LobbyQuestFormat()).Transform(source, 41).Bytes);
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(92)) % 100); Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(94)) % 100); Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(8_472)) % 100);
        var battalions = Enumerable.Range(0, 52).SelectMany(record => new[] { 26, 28, 30 }.Select(field => BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(92 + (record * 52) + field))));
        Assert.All(battalions, id =>
        {
            Assert.InRange(id, (ushort)0, (ushort)199);
            Assert.True(id is not 99 and not 104 && id is not (>= 121 and <= 129));
        });
        Assert.Contains(battalions, id => id is not (0 or 11 or 12));
        Assert.Contains(BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(124)), new ushort[] { 1003, 1004, 1006, 1157, 1158, 1159 });
        Assert.Equal(ushort.MaxValue, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(126)));
        Assert.Contains(BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(8476)), new ushort[] { 600, 601, 602, 603, 604, 605, 606, 607, 608, 609, 610, 611, 632 });
        Assert.Equal(bytes[96], result.Bytes[96]); Assert.Equal(bytes[7_947], result.Bytes[7_947]);
    }

    [Fact]
    public void FishingRewardTransform_UsesOnlyNonBattleCandidatesAndPreservesOtherBytes()
    {
        var bytes = new byte[LobbyActivityDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 17);
        WriteTableHeader(bytes, LobbyActivityFormat.FishingTableIndex, 10_632, 1_984, 32, 60);
        var entries = 10_632 + ExpandableTable.HeaderLength;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(entries), 1_000); // Legacy battle-item ID: must not survive as a reward candidate.
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(entries + 2), 1_496);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(entries + 30 * 60), 1_496);
        bytes[500] = 99;

        var result = new FishingRewardRandomizer(new LobbyActivityFormat()).Transform(new(LobbyActivityDocument.ExpectedFileName, bytes), 19);

        var fishingRewards = new[] { BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(entries)), BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(entries + 2)) };
        Assert.DoesNotContain(fishingRewards, reward => new ushort[] { 1_000, 1_001, 1_002, 1_007, 1_011, 1_012 }.Contains(reward));
        Assert.True(BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(entries + 2)) is >= 1_496 and <= 1_512 && BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(entries + 2)) is not 1_503 and not 1_505);
        Assert.Equal((ushort)0, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(entries + 4)));
        Assert.Equal((ushort)1_496, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(entries + 30 * 60)));
        Assert.Equal((byte)99, result.Bytes[500]);
        Assert.Equal(result.Bytes, new FishingRewardRandomizer(new LobbyActivityFormat()).Transform(new(LobbyActivityDocument.ExpectedFileName, bytes), 19).Bytes);
    }

    [Fact]
    public void ActivityProficiencyRandomizer_ChangesOnlyTheSelectedAffinityFields()
    {
        var bytes = new byte[LobbyActivityDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 1);
        WriteTableHeader(bytes, LobbyActivityFormat.CharacterActivityTableIndex, 100, 364, 50, 6);
        for (var index = 0; index < 50; index++)
        {
            var position = 164 + index * 6;
            bytes[position] = 7; bytes[position + 1] = 8; bytes[position + 2] = 9; bytes[position + 3] = 10; bytes[position + 4] = 11; bytes[position + 5] = 12;
        }
        var result = new ActivityProficiencyRandomizer(new LobbyActivityFormat()).Transform(new(LobbyActivityDocument.ExpectedFileName, bytes), 42, choir: true, cooking: false);
        for (var index = 0; index < 50; index++)
        {
            var position = 164 + index * 6;
            Assert.Contains(result.Bytes[position + 2], new byte[] { 0, 1, byte.MaxValue });
            Assert.Equal((byte)10, result.Bytes[position + 3]);
            Assert.Equal((byte)7, result.Bytes[position]); Assert.Equal((byte)8, result.Bytes[position + 1]); Assert.Equal((byte)11, result.Bytes[position + 4]); Assert.Equal((byte)12, result.Bytes[position + 5]);
        }
    }

    [Fact]
    public void FishingCanRollAirmidGobyWithoutAChoirDislike()
    {
        const int seed = 1;
        const int activityEntries = 164;
        const int fishingEntries = 4_064;
        var bytes = new byte[LobbyActivityDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 8);
        WriteTableHeader(bytes, LobbyActivityFormat.CharacterActivityTableIndex, activityEntries - 64, 64 + 50 * 6, 50, 6);
        WriteTableHeader(bytes, LobbyActivityFormat.FishingTableIndex, fishingEntries - 64, 64 + 32 * 60, 32, 60);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(fishingEntries), 1_499);
        var source = new LobbyActivityDocument(LobbyActivityDocument.ExpectedFileName, bytes);
        var format = new LobbyActivityFormat();
        var affinities = new ActivityProficiencyRandomizer(format).Transform(source, seed, choir: true, cooking: false);
        var combined = new FishingRewardRandomizer(format).Transform(affinities, seed);

        Assert.InRange(combined.Bytes[activityEntries + 2], (byte)0, (byte)1);
        Assert.Equal(1_496, BinaryPrimitives.ReadUInt16LittleEndian(combined.Bytes.AsSpan(fishingEntries)));
    }

    [Fact]
    public void CalendarScheduleRandomizer_PreservesDisabledEventFieldsByRow()
    {
        var bytes = new byte[CalendarDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 6);
        for (var tableIndex = 1; tableIndex <= 5; tableIndex++)
        {
            var tableOffset = 100 + (tableIndex * 2_000);
            WriteTableHeader(bytes, tableIndex, tableOffset, 1_664, 100, 16);
            var entries = tableOffset + ExpandableTable.HeaderLength;
            bytes[entries + 2] = (byte)tableIndex;
            bytes[entries + 3] = 1;
            bytes[entries + 4] = 0;
            bytes[entries + 6] = 1;
            bytes[entries + 8] = 255;
            if (tableIndex != 5)
            {
                var position = entries + 16;
                bytes[position] = 77;
                bytes[position + 2] = (byte)tableIndex;
                bytes[position + 3] = 7;
                bytes[position + 4] = 6;
                bytes[position + 5] = 88;
                bytes[position + 6] = 2;
                bytes[position + 8] = tableIndex == 4 ? (byte)99 : (byte)(10 + tableIndex);
                bytes[position + 12] = 99;
            }
            var mission = entries + (tableIndex == 5 ? 16 : 32);
            bytes[mission + 2] = (byte)tableIndex;
            bytes[mission + 3] = 28;
            bytes[mission + 4] = 6;
            bytes[mission + 6] = 3;
            bytes[mission + 5] = 55;
            bytes[mission + 8] = 255;
        }
        var source = new CalendarDataDocument(CalendarDataDocument.ExpectedFileName, bytes);

        var result = new CalendarScheduleRandomizer(new CalendarDataFormat()).Transform(source, 71);
        var cafeteria = new CalendarScheduleRandomizer(new CalendarDataFormat())
            .Transform(source, 71, new(false, false, true, false, false, false));

        Assert.Equal(result.Bytes, new CalendarScheduleRandomizer(new CalendarDataFormat()).Transform(source, 71).Bytes);
        var addedSpecials = RandomStreams.Create(71, "calendar.daily-specials");
        var randomizedSpecials = RandomStreams.Create(71, "calendar.daily-specials");
        for (var tableIndex = 1; tableIndex <= 5; tableIndex++)
        {
            var entries = 100 + (tableIndex * 2_000) + ExpandableTable.HeaderLength;
            Assert.Equal(new byte[] { 7, 14, 21 }.Order(), Enumerable.Range(1, 3).Select(index => result.Bytes[entries + (index * 16) + 3]).Order());
            foreach (var index in Enumerable.Range(1, 3))
            {
                var position = entries + (index * 16);
                Assert.Equal(bytes[position], result.Bytes[position]);
                Assert.Equal(bytes[position + 5], result.Bytes[position + 5]);
                Assert.Equal(result.Bytes[position + 3], cafeteria.Bytes[position + 3]);
                Assert.Equal(result.Bytes[position], cafeteria.Bytes[position]);
                Assert.True(cafeteria.Bytes[position + 5] is >= 4 and <= 14 or byte.MaxValue);
                var expectedSpecial = tableIndex != 5 && result.Bytes[position + 3] == 7
                    ? bytes[entries + 16 + 8]
                    : (byte)addedSpecials.Next(32);
                Assert.Equal(expectedSpecial, result.Bytes[position + 8]);
                Assert.Equal((byte)randomizedSpecials.Next(32), cafeteria.Bytes[position + 8]);
                Assert.Equal(tableIndex == 5 ? byte.MaxValue : (byte)99, result.Bytes[position + 12]);
                Assert.Equal((byte)6, result.Bytes[position + 4]);
                Assert.Equal((byte)2, result.Bytes[position + 6]);
            }
            Assert.Equal((byte)28, result.Bytes[entries + (4 * 16) + 3]);
            Assert.Equal((byte)3, result.Bytes[entries + (4 * 16) + 6]);
            Assert.Equal(byte.MaxValue, cafeteria.Bytes[entries + (4 * 16) + 5]);
            Assert.Equal(byte.MaxValue, cafeteria.Bytes[entries + (4 * 16) + 8]);
            Assert.Equal((byte)0, result.Bytes[entries + (5 * 16) + 6]);
        }
    }

    [Fact]
    public void GardeningRewardTransform_UsesTheLegacyCategoryPoolAndPreservesEmptySlots()
    {
        var bytes = new byte[LobbyActivityDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 17);
        WriteTableHeader(bytes, LobbyActivityFormat.GardeningTableIndex, 12_616, 2_048, 32, 62);
        var entries = 12_616 + ExpandableTable.HeaderLength;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(entries), 1_432);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(entries + 2), 1_433);
        bytes[400] = 88;

        var result = new GardeningRewardRandomizer(new LobbyActivityFormat()).Transform(new(LobbyActivityDocument.ExpectedFileName, bytes), 20);

        var first = BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(entries));
        var second = BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(entries + 2));
        Assert.Contains(first, new ushort[] { 1_432, 1_433, 1_434, 1_438, 1_439, 1_441, 1_442, 1_443, 1_444, 1_445, 1_446, 1_447, 1_449, 1_450, 1_452, 1_453, 1_454, 1_455, 1_456, 1_457, 1_458 });
        Assert.Contains(second, new ushort[] { 1_432, 1_433, 1_434, 1_438, 1_439, 1_441, 1_442, 1_443, 1_444, 1_445, 1_446, 1_447, 1_449, 1_450, 1_452, 1_453, 1_454, 1_455, 1_456, 1_457, 1_458 });
        Assert.Equal((ushort)0, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(entries + 4)));
        Assert.Equal((byte)88, result.Bytes[400]);
    }

    [Fact]
    public void GardeningCanRollBeyondTheFirstTwoBoostersWhenFishingRollsAirmidGoby()
    {
        const int seed = 1;
        const int fishingEntries = 4_064;
        const int gardeningEntries = 6_064;
        var bytes = new byte[LobbyActivityDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 17);
        WriteTableHeader(bytes, LobbyActivityFormat.FishingTableIndex, fishingEntries - 64, 64 + 32 * 60, 32, 60);
        WriteTableHeader(bytes, LobbyActivityFormat.GardeningTableIndex, gardeningEntries - 64, 64 + 32 * 62, 32, 62);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(fishingEntries), 1_499);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(gardeningEntries), 1_148);
        var source = new LobbyActivityDocument(LobbyActivityDocument.ExpectedFileName, bytes);
        var format = new LobbyActivityFormat();
        var fishing = new FishingRewardRandomizer(format).Transform(source, seed);
        var combined = new GardeningRewardRandomizer(format).Transform(fishing, seed);

        Assert.Equal(1_496, BinaryPrimitives.ReadUInt16LittleEndian(combined.Bytes.AsSpan(fishingEntries)));
        Assert.Equal(1_021, BinaryPrimitives.ReadUInt16LittleEndian(combined.Bytes.AsSpan(gardeningEntries)));
    }

    [Fact]
    public void MealTransform_CanRandomizeOnlyDinerPreferences()
    {
        var bytes = new byte[LobbyActivityDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 3);
        WriteTableHeader(bytes, LobbyActivityFormat.MealTableIndex, 32, 1_864, 100, 18);
        WriteTableHeader(bytes, LobbyActivityFormat.MealPreferenceTableIndex, 1_896, 4_564, 100, 45);
        var mealEntries = 96; var preferenceEntries = 1_960;
        Array.Fill(bytes, (byte)77, mealEntries, 1_800);
        Array.Fill(bytes, (byte)2, preferenceEntries, 4_500);

        var result = new MealRandomizer().Transform(new(LobbyActivityDocument.ExpectedFileName, bytes), 61, new MealRandomization(false, true));

        Assert.Equal(bytes.AsSpan(mealEntries, 1_800).ToArray(), result.Bytes.AsSpan(mealEntries, 1_800).ToArray());
        var random = RandomStreams.Create(61, "monastery.meal-preferences");
        var shuffleBuffer = new byte[45];
        for (var row = 0; row < 100; row++)
        {
            var preferences = result.Bytes.AsSpan(preferenceEntries + row * 45, 45);
            Assert.Equal(random.Next(3, 19), preferences.Count(byte.MaxValue));
            Assert.Equal(random.Next(2, 23), preferences.Count((byte)1));
            Assert.DoesNotContain((byte)2, preferences.ToArray());
            RandomStreams.Shuffle(random, shuffleBuffer.AsSpan());
        }
    }

    [Fact]
    public void MealTransform_PreservesIngredientFunctionGroups()
    {
        var bytes = new byte[LobbyActivityDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 3);
        WriteTableHeader(bytes, LobbyActivityFormat.MealTableIndex, 32, 1_864, 100, 18);
        WriteTableHeader(bytes, LobbyActivityFormat.MealPreferenceTableIndex, 1_896, 4_564, 100, 45);
        var entries = 96;
        foreach (var meal in Enumerable.Range(0, 100))
        {
            var position = entries + meal * 18;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position), 96);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position + 2), 96);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(position + 4), 96);
            bytes[position + 8] = 1;
        }

        var result = new MealRandomizer().Transform(new(LobbyActivityDocument.ExpectedFileName, bytes), 61, new MealRandomization(true, false));

        var ingredients = Enumerable.Range(0, 100).SelectMany(meal => Enumerable.Range(0, 3).Select(slot => BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(entries + meal * 18 + slot * 2)))).Where(id => id != 0);
        Assert.All(ingredients, id => Assert.True(id is >= 96 and <= 112 && id is not 103 and not 105));
        var twoIngredientMeals = Enumerable.Range(0, 100).Select(meal => entries + meal * 18)
            .Where(position => BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(position + 2)) != 0
                && BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(position + 4)) == 0).ToArray();
        Assert.NotEmpty(twoIngredientMeals);
        Assert.All(twoIngredientMeals, position => Assert.Equal(new byte[] { 1, 1, 0 }, result.Bytes.AsSpan(position + 14, 3).ToArray()));
        Assert.Equal(bytes[entries + 9], result.Bytes[entries + 9]);
    }

    [Fact]
    public void GiftPreferenceRandomizer_UsesLegacyGiftCountsAndExclusions()
    {
        var bytes = new byte[PresentDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 2);
        WriteTableHeader(bytes, 1, 100, 829, 45, 17);
        var entries = 164;
        bytes[entries] = 88; // Excluded character 0 must remain unchanged.

        var result = new GiftPreferenceRandomizer(new PresentDataFormat()).Transform(new(PresentDataDocument.ExpectedFileName, bytes), 61);

        Assert.Equal((byte)88, result.Bytes[entries]);
        foreach (var character in Enumerable.Range(0, 45).Except(new[] { 0, 1, 35, 37, 42 }))
        {
            var position = entries + character * 17;
            var likes = new[] { result.Bytes[position], result.Bytes[position + 7], result.Bytes[position + 8], result.Bytes[position + 9], result.Bytes[position + 10], result.Bytes[position + 11] }.Where(value => value != byte.MaxValue).ToArray();
            var dislikes = new[] { result.Bytes[position + 4], result.Bytes[position + 5], result.Bytes[position + 6] }.Where(value => value != byte.MaxValue).ToArray();
            Assert.InRange(likes.Length, 3, 6); Assert.InRange(dislikes.Length, 2, 3);
            var all = likes.Concat(dislikes).ToArray();
            Assert.Equal(all.Length, all.Distinct().Count());
            Assert.DoesNotContain((byte)20, all);
            Assert.All(all, value => Assert.True(value <= 28 || value is >= 197 and <= 208));
        }
    }

    [Fact]
    public void GroupWorkTransform_AssignsDistinctSkillsToActiveTasks()
    {
        var bytes = new byte[GroupWorkDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 3);
        WriteTableHeader(bytes, 0, 32, 144, 8, 10);
        WriteTableHeader(bytes, 2, 176, 424, 45, 8);
        var entries = 96;
        for (var index = 0; index < 8; index++)
        {
            var position = entries + (index * 10);
            bytes[position + 4] = index is 0 or 3 or 4 or 6 ? (byte)8 : byte.MaxValue;
            bytes[position + 5] = 7;
            bytes[position + 6] = 8;
        }

        var result = new GroupWorkRandomizer(new GroupWorkDataFormat()).Transform(
            new(GroupWorkDataDocument.ExpectedFileName, bytes), 91,
            new GroupWorkRandomization(false, true, false, false));

        var assignedSkills = new HashSet<byte>();
        for (var index = 0; index < 8; index++)
        {
            var position = entries + (index * 10);
            if (bytes[position + 4] == byte.MaxValue)
                Assert.Equal(byte.MaxValue, result.Bytes[position + 4]);
            else
            {
                var skill = result.Bytes[position + 4];
                Assert.InRange(skill, (byte)0, (byte)10);
                Assert.True(assignedSkills.Add(skill));
            }
            for (var offset = 0; offset < 10; offset++)
                if (offset != 4) Assert.Equal(bytes[position + offset], result.Bytes[position + offset]);
        }
        Assert.Equal(bytes[1_064], result.Bytes[1_064]);
    }

    [Fact]
    public void GroupWorkTransform_PreservesLegacyMiscItemFunctionGroupsForRewards()
    {
        var bytes = new byte[GroupWorkDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 3);
        WriteTableHeader(bytes, 0, 32, 144, 8, 10);
        WriteTableHeader(bytes, 2, 176, 424, 45, 8);
        var entries = 96;
        for (var index = 0; index < 8; index++)
        {
            var position = entries + (index * 10);
            bytes[position + 4] = 1;
            bytes[position + 5] = 96;
            bytes[position + 6] = 132;
        }

        var result = new GroupWorkRandomizer(new GroupWorkDataFormat()).Transform(
            new(GroupWorkDataDocument.ExpectedFileName, bytes), 91,
            new GroupWorkRandomization(false, false, true, false));
        foreach (var index in Enumerable.Range(0, 8))
        {
            var position = entries + (index * 10);
            Assert.True(result.Bytes[position + 5] is >= 96 and <= 112 && result.Bytes[position + 5] is not 103 and not 105);
            Assert.InRange(result.Bytes[position + 6], (byte)132, (byte)151);
            Assert.InRange(result.Bytes[position + 7], (byte)1, (byte)5);
            Assert.InRange(result.Bytes[position + 8], result.Bytes[position + 7], (byte)(result.Bytes[position + 7] + 4));
        }
    }

    [Fact]
    public void CultivationCostTransform_UsesHundredStepNonDecreasingCosts()
    {
        var bytes = new byte[LobbyActivityDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 17);
        WriteTableHeader(bytes, LobbyActivityFormat.CultivationTableIndex, 14_880, 88, 6, 4);
        bytes[400] = 77;

        var result = new CultivationCostRandomizer(new LobbyActivityFormat()).Transform(new(LobbyActivityDocument.ExpectedFileName, bytes), 29);

        var values = Enumerable.Range(0, 6).Select(index => BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(14_944 + (index * 4), 2))).ToArray();
        Assert.All(values, value => Assert.Equal(0, value % 100));
        Assert.True(values.Zip(values.Skip(1)).All(pair => pair.First <= pair.Second));
        Assert.Equal((byte)77, result.Bytes[400]);
        Assert.Equal(result.Bytes, new CultivationCostRandomizer(new LobbyActivityFormat()).Transform(new(LobbyActivityDocument.ExpectedFileName, bytes), 29).Bytes);
    }

    [Fact]
    public void ProfessorLevelTransform_WritesOnlyCharacterizedProgressionFields()
    {
        var bytes = new byte[LobbyActivityDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 17);
        WriteTableHeader(bytes, LobbyActivityFormat.ProfessorLevelTableIndex, 14_968, 264, 10, 20);
        var entries = 15_032;
        for (var rank = 0; rank < 10; rank++) bytes[entries + (rank * 20) + 8] = 99;

        var result = new ProfessorLevelRandomizer(new LobbyActivityFormat()).Transform(new(LobbyActivityDocument.ExpectedFileName, bytes), 37);

        var lectureExperience = Enumerable.Range(0, 10).Select(rank => BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(entries + (rank * 20), 2))).ToArray();
        var requiredExperience = Enumerable.Range(0, 10).Select(rank => BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(entries + (rank * 20) + 2, 2))).ToArray();
        Assert.Equal((ushort)100, lectureExperience[0]); Assert.True(lectureExperience.Zip(lectureExperience.Skip(1)).All(pair => pair.First <= pair.Second));
        Assert.Equal(new ushort[] { 0, 500, 2300, 3900, 6700, 14400, 22600, 31800, 45400, 53300 }, requiredExperience);
        Assert.All(Enumerable.Range(0, 10), rank => Assert.Equal((byte)99, result.Bytes[entries + (rank * 20) + 8]));
        Assert.Equal(result.Bytes, new ProfessorLevelRandomizer(new LobbyActivityFormat()).Transform(new(LobbyActivityDocument.ExpectedFileName, bytes), 37).Bytes);
    }

    [Fact]
    public void ProfessorLevelTransform_CanLimitChangesToSelectedFields()
    {
        var bytes = new byte[LobbyActivityDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 17);
        WriteTableHeader(bytes, LobbyActivityFormat.ProfessorLevelTableIndex, 14_968, 264, 10, 20);
        var entries = 15_032;
        for (var rank = 0; rank < 10; rank++) Array.Fill(bytes, (byte)77, entries + rank * 20, 20);

        var result = new ProfessorLevelRandomizer(new LobbyActivityFormat()).Transform(new(LobbyActivityDocument.ExpectedFileName, bytes), 37,
            new ProfessorLevelRandomization(false, false, false, true, false, false, false));

        for (var rank = 0; rank < 10; rank++)
        {
            var record = entries + rank * 20;
            Assert.NotEqual((byte)77, result.Bytes[record + 6]);
            for (var offset = 0; offset < 20; offset++) if (offset != 6) Assert.Equal((byte)77, result.Bytes[record + offset]);
        }
    }

    [Fact]
    public void MasterClassUnlock_WritesOnlyTheProfessorLevelUnlockFlag()
    {
        var bytes = new byte[LobbyActivityDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 17);
        WriteTableHeader(bytes, LobbyActivityFormat.ProfessorLevelTableIndex, 14_968, 264, 10, 20);
        var entries = 15_032;
        bytes[entries + 8] = 55;

        var result = new ProfessorLevelRandomizer(new LobbyActivityFormat()).UnlockMasterClasses(new(LobbyActivityDocument.ExpectedFileName, bytes));

        Assert.All(Enumerable.Range(0, 10), rank => Assert.Equal((byte)1, result.Bytes[entries + (rank * 20) + 11]));
        Assert.Equal((byte)55, result.Bytes[entries + 8]);
    }

    [Fact]
    public void CharacterTableLayouts_FitTheSupportedPersonDataRevision()
    {
        var document = new PersonDataDocument(PersonDataDocument.ExpectedFileName, new byte[PersonDataDocument.ExpectedLength]);
        Assert.True(new PersonDataFormat().Validate(document).IsValid);
        Assert.InRange(PersonDataLayout.WeaponLoadoutPosition(PersonDataLayout.CharacterLearnedDataRecordCount - 1, PersonDataLayout.WeaponLoadoutRecordLength - 1), 0, PersonDataDocument.ExpectedLength - 1);
    }

    [Fact]
    public void GenericLearnsets_AreTypedWithoutMixingArtAndAbilitySlots()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes[PersonDataLayout.GenericLearnsetPosition(2, 0)] = 17;
        bytes[PersonDataLayout.GenericLearnsetPosition(2, 11)] = 23;
        var learnset = new PersonDataFormat().DescribeGenericLearnsets(new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes))[2];
        Assert.Equal((byte)17, learnset.CombatArtIds[0]);
        Assert.Equal((byte)23, learnset.AbilityIds[0]);
    }

    [Fact]
    public void GenericLearnsetTransform_GeneratesRewardsOnlyAtLegacyRanks()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        for (var rank = 0; rank < PersonDataLayout.GenericLearnsetRecordCount; rank++)
        {
            bytes[PersonDataLayout.GenericLearnsetPosition(rank, 0)] = (byte)(20 + rank);
            bytes[PersonDataLayout.GenericLearnsetPosition(rank, 11)] = (byte)(60 + rank);
            bytes[PersonDataLayout.GenericLearnsetPosition(rank, 10)] = 99;
        }
        var profile = RandomizerProfile.Default with { Seed = 71, Settings = RandomizerProfile.Default.Settings with { RandomizeGenericAbilities = true, RandomizeGenericCombatArts = true } };
        var result = new GenericLearnsetRandomizer().Transform(new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes), profile);
        Assert.All(new[] { 2, 4 }, rank => Assert.Contains(result.Bytes[PersonDataLayout.GenericLearnsetPosition(rank, 0)],
            new byte[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 40, 50, 51, 52, 53, 54, 55, 56, 57, 65, 66, 68, 70, 75, 76, 77 }));
        Assert.All(Enumerable.Range(0, 12).Except([2, 4]), rank =>
            Assert.Equal(bytes[PersonDataLayout.GenericLearnsetPosition(rank, 0)], result.Bytes[PersonDataLayout.GenericLearnsetPosition(rank, 0)]));
        Assert.All(new[] { 0, 2, 4, 8 }, rank =>
            Assert.Equal(bytes[PersonDataLayout.GenericLearnsetPosition(rank, 11)], result.Bytes[PersonDataLayout.GenericLearnsetPosition(rank, 11)]));
        Assert.All(Enumerable.Range(0, 12), rank => Assert.Equal((byte)99, result.Bytes[PersonDataLayout.GenericLearnsetPosition(rank, 10)]));
    }

    [Fact]
    public void GenericLearnsetTransform_PreservesLegacyProwessSlotsWithoutSkippingOtherRewards()
    {
        var bytes = Enumerable.Repeat(byte.MaxValue, PersonDataDocument.ExpectedLength).ToArray();
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var settings = RandomizerProfile.Default.Settings with
        {
            RandomizeGenericAbilities = true,
            PreserveProwessAbilities = true,
            RandomizeGenericCombatArts = true
        };
        var profile = RandomizerProfile.Default with { Seed = 17, Settings = settings };
        var randomizer = new GenericLearnsetRandomizer();
        var preserved = randomizer.Transform(source, profile);
        var rerolled = randomizer.Transform(source, profile with { Settings = settings with { PreserveProwessAbilities = false } });
        var expectedPreserved = (byte[])rerolled.Bytes.Clone();

        foreach (var rank in new[] { 1, 3, 5, 7, 9 })
        foreach (var field in Enumerable.Range(11, 8))
        {
            var position = PersonDataLayout.GenericLearnsetPosition(rank, field);
            Assert.Equal(byte.MaxValue, preserved.Bytes[position]);
            Assert.NotEqual(byte.MaxValue, rerolled.Bytes[position]);
            expectedPreserved[position] = bytes[position];
        }
        Assert.Equal(expectedPreserved, preserved.Bytes);
        foreach (var field in Enumerable.Range(19, 3))
            Assert.NotEqual(byte.MaxValue, preserved.Bytes[PersonDataLayout.GenericLearnsetPosition(9, field)]);
        Assert.NotEqual(byte.MaxValue, preserved.Bytes[PersonDataLayout.GenericLearnsetPosition(11, 11)]);
        Assert.NotEqual(byte.MaxValue, preserved.Bytes[PersonDataLayout.GenericLearnsetPosition(2, 0)]);
    }

    [Fact]
    public void GenericLearnsetTransform_CanGenerateAbilitiesWithoutCombatArts()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        for (var rank = 0; rank < PersonDataLayout.GenericLearnsetRecordCount; rank++)
        {
            bytes[PersonDataLayout.GenericLearnsetPosition(rank, 0)] = (byte)(20 + rank);
            bytes[PersonDataLayout.GenericLearnsetPosition(rank, 11)] = (byte)(60 + rank);
        }
        var profile = RandomizerProfile.Default with { Seed = 73, Settings = RandomizerProfile.Default.Settings with { RandomizeGenericAbilities = true } };
        var result = new GenericLearnsetRandomizer().Transform(new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes), profile);

        Assert.Contains(Enumerable.Range(0, 12), rank => result.Bytes[PersonDataLayout.GenericLearnsetPosition(rank, 11)] != bytes[PersonDataLayout.GenericLearnsetPosition(rank, 11)]);
        Assert.Equal(Enumerable.Range(20, 12).Select(value => (byte)value), Enumerable.Range(0, 12).Select(rank => result.Bytes[PersonDataLayout.GenericLearnsetPosition(rank, 0)]));
    }

    [Fact]
    public void GenericLearnsetTransform_CombatArtsAloneAlsoRollTheThreeLegacyCRankAbilities()
    {
        var bytes = new byte[PersonDataDocument.ExpectedLength];
        bytes.AsSpan(PersonDataLayout.GenericLearnsetTableOffset,
            PersonDataLayout.GenericLearnsetRecordCount * PersonDataLayout.GenericLearnsetRecordLength).Fill(byte.MaxValue);
        var source = new PersonDataDocument(PersonDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with
        {
            Seed = 71,
            Settings = RandomizerProfile.Default.Settings with { RandomizeGenericCombatArts = true, PreserveProwessAbilities = true }
        };

        var result = new GenericLearnsetRandomizer().Transform(source, profile);

        Assert.NotEqual(byte.MaxValue, result.Bytes[PersonDataLayout.GenericLearnsetPosition(2, 0)]);
        for (var rank = 0; rank < PersonDataLayout.GenericLearnsetRecordCount; rank++)
        for (var field = 11; field < PersonDataLayout.GenericLearnsetRecordLength; field++)
        {
            var ability = result.Bytes[PersonDataLayout.GenericLearnsetPosition(rank, field)];
            if (rank == 4 && field is 14 or 19 or 20)
                Assert.InRange(ability, (byte)0, (byte)251);
            else
                Assert.Equal(byte.MaxValue, ability);
        }
    }

    [Fact]
    public void ClassFormat_AcceptsTheCharacterizedPatch4LengthAndTable()
    {
        var result = new ClassDataFormat().Validate(new ClassDataDocument(ClassDataDocument.ExpectedFileName, new byte[ClassDataDocument.ExpectedLength]));
        Assert.True(result.IsValid);
        Assert.InRange(ClassDataLayout.PlayerGrowthPosition(99, 29), 0, ClassDataDocument.ExpectedLength - 1);
    }

    [Fact]
    public void ClassFormat_DescribesTierMonsterAndSupportedClassification()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.RecordPosition(4, ClassDataLayout.TierOffset)] = 3;
        bytes[ClassDataLayout.RecordPosition(4, 79)] = 2;
        bytes[ClassDataLayout.RecordPosition(4, 80)] = 3;
        bytes[ClassDataLayout.RecordPosition(4, ClassDataLayout.MonsterDataIndexOffset)] = 8;
        bytes[ClassDataLayout.RecordPosition(90, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        var records = new ClassDataFormat().Describe(new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes));
        Assert.Equal((byte)3, records[4].TierCode);
        Assert.Equal((byte)2, records[4].PrimaryWeaponType);
        Assert.Equal((byte)3, records[4].SecondaryWeaponType);
        Assert.True(records[4].IsMonster);
        Assert.False(records[90].IsSupportedForRandomization);
    }

    [Fact]
    public void ClassFormat_DescribesCertificationAndClassAbilityCatalogs()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.CertificationPosition(3, 1)] = 12;
        bytes[ClassDataLayout.CertificationPosition(3, 3)] = 2;
        bytes[ClassDataLayout.CertificationPosition(3, 4)] = 7;
        bytes[ClassDataLayout.ClassAbilityPosition(3, 0)] = 9;
        bytes[ClassDataLayout.ClassAbilityPosition(3, 1)] = 10;
        bytes[ClassDataLayout.ClassAbilityPosition(3, 2)] = 11;

        var format = new ClassDataFormat();
        var document = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var certification = format.DescribeCertifications(document)[3];
        var abilities = format.DescribeClassAbilities(document)[3];

        Assert.Equal((byte)12, certification.ExamItemId);
        Assert.Equal((byte)2, certification.GenderAvailability);
        Assert.Equal((byte)7, certification.RequiredRanks[0]);
        Assert.Equal((byte)9, abilities.MasteryAbilityId);
        Assert.Equal((byte)10, abilities.MasteryCombatArtId);
        Assert.Equal((byte)11, abilities.AbilityIds[0]);
    }

    [Fact]
    public void ClassWeaponTypeTransform_UsesTierRulesAndPreservesProficiencies()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        byte[] tiers = [0, 3, 4];
        for (var classIndex = 0; classIndex < tiers.Length; classIndex++)
        {
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.TierOffset)] = tiers[classIndex];
            bytes[ClassDataLayout.RecordPosition(classIndex, 57)] = 3;
            bytes[ClassDataLayout.RecordPosition(classIndex, 60)] = 2;
        }
        bytes[ClassDataLayout.RecordPosition(0, 80)] = 1;
        var profile = RandomizerProfile.Default with { Settings = RandomizerProfile.Default.Settings with { RandomizeClassWeaponTypes = true } };
        var randomizer = new ClassWeaponTypeRandomizer(new ClassDataFormat());
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        Assert.Same(source, randomizer.Transform(source, profile));
        profile = profile with { Settings = profile.Settings with { RemoveClassWeaponRestrictions = true } };
        var pairCounts = new int[tiers.Length];
        for (var seed = 0; seed < 64; seed++)
        {
            var transformed = randomizer.Transform(source, profile with { Seed = seed }).Bytes;
            for (var classIndex = 0; classIndex < tiers.Length; classIndex++)
            {
                var primary = transformed[ClassDataLayout.RecordPosition(classIndex, 79)];
                var secondary = transformed[ClassDataLayout.RecordPosition(classIndex, 80)];
                Assert.InRange(primary, (byte)0, (byte)7);
                if (secondary != 0)
                {
                    Assert.InRange(secondary, (byte)(primary + 1), (byte)7);
                    pairCounts[classIndex]++;
                }
                var proficiencies = ClassDataLayout.RecordPosition(classIndex, 57);
                Assert.Equal(bytes.AsSpan(proficiencies, 11).ToArray(), transformed.AsSpan(proficiencies, 11).ToArray());
                var properties = transformed[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.ClassPropertiesOffset)];
                if (primary == 4 || secondary == 4) Assert.NotEqual(0, properties & ClassDataLayout.BrawlingClassPropertyFlag);
                if (primary is 5 or 6 or 7 || secondary is 5 or 6 or 7) Assert.NotEqual(0, properties & ClassDataLayout.MagicClassPropertyFlag);
            }
        }
        Assert.Equal(0, pairCounts[0]);
        Assert.InRange(pairCounts[1], 1, 63);
        Assert.InRange(pairCounts[2], pairCounts[1] + 1, 63);
    }

    [Fact]
    public void ClassTypingAndMovementTypeTransforms_GenerateConsistentMovement()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 0; index < 4; index++)
        {
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = 2;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TypingOffset)] = (byte)(index < 2 ? 6 : 10);
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.ClassPropertiesOffset)] = 0x80;
            bytes[ClassDataLayout.RecordPosition(index, 77)] = 99;
            bytes[ClassDataLayout.RecordPosition(index, 78)] = 99;
        }
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with { Seed = 43, Settings = RandomizerProfile.Default.Settings with { RandomizeClassTyping = true } };
        var typing = new ClassTypingRandomizer(new ClassDataFormat()).Transform(source, profile);
        for (var index = 0; index < 4; index++)
        {
            var flags = typing.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TypingOffset)];
            Assert.Equal((byte)99, typing.Bytes[ClassDataLayout.RecordPosition(index, 77)]);
            Assert.Equal((byte)99, typing.Bytes[ClassDataLayout.RecordPosition(index, 78)]);
            var properties = typing.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.ClassPropertiesOffset)];
            Assert.Equal(0x80 | (flags is 4 or 8 ? 1 : 0) | (flags == 8 ? 4 : 0), properties);
        }

        var movementProfile = profile with { Settings = RandomizerProfile.Default.Settings with { RandomizeClassMovementTypes = true } };
        var result = new ClassMovementTypeRandomizer(new ClassDataFormat()).Transform(source, movementProfile);
        for (var index = 0; index < 4; index++)
        {
            Assert.Equal(index < 2 ? 3 : 6, result.Bytes[ClassDataLayout.RecordPosition(index, 77)]);
            Assert.Equal((byte)1, result.Bytes[ClassDataLayout.RecordPosition(index, 78)]);
        }
    }

    [Fact]
    public async Task ClassTypingAndMovementTypeExport_UsesBothEnabledOptions()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-class-options-");
        try
        {
            var bytes = new byte[ClassDataDocument.ExpectedLength];
            bytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.TierOffset)] = 2;
            bytes[ClassDataLayout.RecordPosition(0, 77)] = 99;
            bytes[ClassDataLayout.RecordPosition(0, 78)] = 99;
            await File.WriteAllBytesAsync(Path.Combine(root.FullName, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(root.FullName, ClassDataDocument.ExpectedFileName), bytes);
            await WriteSourcePatchMetadataAsync(root.FullName);
            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(root.FullName);
            var profile = RandomizerProfile.Default with
            {
                Seed = 43,
                Settings = RandomizerProfile.Default.Settings with { RandomizeClassTyping = true, RandomizeClassMovementTypes = true }
            };
            var output = Path.Combine(root.FullName, "output");

            await service.ExportAsync(workspace, output, profile);

            var format = new ClassDataFormat();
            var typed = new ClassTypingRandomizer(format).Transform(workspace.ClassData!, profile);
            var expected = new ClassMovementTypeRandomizer(format).Transform(typed, profile);
            var exported = await File.ReadAllBytesAsync(Path.Combine(output, "patch4", ClassDataDocument.ExpectedFileName));
            Assert.Equal(expected.Bytes, exported);
            Assert.NotEqual((byte)99, exported[ClassDataLayout.RecordPosition(0, 77)]);
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void ClassMountRandomizer_WritesCoherentMountAndAnimationPackages()
    {
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 0; index < 3; index++)
            classBytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        classBytes[ClassDataLayout.RecordPosition(0, 81)] = 1 << 2;
        classBytes[ClassDataLayout.RecordPosition(1, 81)] = 1 << 3;
        classBytes[ClassDataLayout.RecordPosition(2, 17)] = 8;
        classBytes[ClassDataLayout.RecordPosition(2, 70)] = 100;
        classBytes[ClassDataLayout.RecordPosition(2, 71)] = 50;
        classBytes[ClassDataLayout.RecordPosition(3, 17)] = 55;
        var classData = new ClassDataDocument(ClassDataDocument.ExpectedFileName, classBytes);
        var actData = new ActDataDocument(ActDataDocument.ExpectedFileName, new byte[ActDataDocument.ExpectedLength]);
        actData.Bytes[ActDataFormat.AnimationSetPosition(2, 0)] = 4;
        var profile = RandomizerProfile.Default with { Seed = 29, Settings = RandomizerProfile.Default.Settings with { RandomizeClassMounts = true } };

        var result = new ClassMountRandomizer(new ClassDataFormat(), new ActDataFormat()).Transform(classData, actData, profile);

        Assert.Contains(result.ClassData.Bytes[ClassDataLayout.RecordPosition(0, 17)], new byte[] { 0, 1, 2, 3, 4, 5, 12 });
        Assert.Equal((byte)100, result.ClassData.Bytes[ClassDataLayout.RecordPosition(0, 70)]);
        Assert.Equal((byte)75, result.ClassData.Bytes[ClassDataLayout.RecordPosition(0, 71)]);
        Assert.Equal((byte)2, result.ActData.Bytes[ActDataFormat.AnimationSetPosition(0, 0)]);
        Assert.Equal((short)200, BinaryPrimitives.ReadInt16LittleEndian(result.ClassData.Bytes.AsSpan(ClassDataLayout.RecordPosition(0, 0), 2)));

        var flyingModel = result.ClassData.Bytes[ClassDataLayout.RecordPosition(1, 17)];
        var flyingAnimation = result.ActData.Bytes[ActDataFormat.AnimationSetPosition(1, 0)];
        Assert.True((flyingAnimation == 5 && new byte[] { 6, 7, 10 }.Contains(flyingModel)) || (flyingAnimation == 4 && new byte[] { 8, 9, 11 }.Contains(flyingModel)));
        Assert.Equal((byte)100, result.ClassData.Bytes[ClassDataLayout.RecordPosition(1, 70)]);
        Assert.Equal((byte)50, result.ClassData.Bytes[ClassDataLayout.RecordPosition(1, 71)]);
        Assert.Equal(byte.MaxValue, result.ClassData.Bytes[ClassDataLayout.RecordPosition(2, 17)]);
        Assert.Equal((byte)0, result.ClassData.Bytes[ClassDataLayout.RecordPosition(2, 70)]);
        Assert.Equal((byte)100, result.ClassData.Bytes[ClassDataLayout.RecordPosition(2, 71)]);
        Assert.Equal((short)190, BinaryPrimitives.ReadInt16LittleEndian(result.ClassData.Bytes.AsSpan(ClassDataLayout.RecordPosition(2, 0), 2)));
        Assert.Equal((byte)4, result.ActData.Bytes[ActDataFormat.AnimationSetPosition(2, 0)]);
        Assert.Equal((byte)55, result.ClassData.Bytes[ClassDataLayout.RecordPosition(3, 17)]);
        Assert.Equal(result.ClassData.Bytes, new ClassMountRandomizer(new ClassDataFormat(), new ActDataFormat()).Transform(classData, actData, profile).ClassData.Bytes);
    }

    [Fact]
    public void ClassMapScaleNormalizer_UsesLegacyFixedScaleWithoutASeed()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(0, 71)] = 100;
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with { Settings = RandomizerProfile.Default.Settings with { SetClassUnitsToScale = true } };

        var output = new ClassMapScaleNormalizer(new ClassDataFormat()).Transform(source, profile);

        Assert.All(Enumerable.Range(0, ClassDataLayout.ClassRecordCount), index =>
            Assert.Equal((byte)75, output.Bytes[ClassDataLayout.RecordPosition(index, 71)]));
        Assert.Equal((byte)100, source.Bytes[ClassDataLayout.RecordPosition(0, 71)]);
    }

    [Fact]
    public void ActDataFormat_RequiresTheCharacterizedFileSize()
    {
        var format = new ActDataFormat();
        Assert.True(format.Validate(new(ActDataDocument.ExpectedFileName, new byte[ActDataDocument.ExpectedLength])).IsValid);
        Assert.False(format.Validate(new(ActDataDocument.ExpectedFileName, new byte[ActDataDocument.ExpectedLength - 1])).IsValid);
    }

    [Fact]
    public void ClassWeaponAnimationProvider_UsesFixedLegacyCompatibilityRecords()
    {
        var bytes = Enumerable.Repeat((byte)255, ActDataDocument.ExpectedLength).ToArray();
        var source = new ActDataDocument(ActDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with { Settings = RandomizerProfile.Default.Settings with { ProvideClassWeaponAnimations = true } };

        var output = new ClassWeaponAnimationProvider(new ActDataFormat()).Transform(source, profile);

        Assert.Equal((byte)0, output.Bytes[ActDataFormat.ClassBaseAnimationPosition(0, 4)]);
        Assert.Equal((ushort)81, BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(ActDataFormat.ClassBaseAnimationPosition(23, 0), 2)));
        Assert.Equal((byte)1, output.Bytes[ActDataFormat.ClassBaseAnimationPosition(23, 5)]);
        Assert.Equal((byte)5, output.Bytes[ActDataFormat.ClassBaseAnimationPosition(23, 7)]);
        Assert.Equal(ushort.MaxValue, BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(ActDataFormat.ClassBaseAnimationPosition(23, 8), 2)));
        Assert.Equal((ushort)3_884, BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(ActDataFormat.ClassBaseAnimationPosition(28, 8), 2)));
        Assert.Equal((byte)255, output.Bytes[ActDataFormat.ClassBaseAnimationPosition(35 - 1, 3)]);
    }

    [Fact]
    public void ClassArmorAnimationSetter_ResetsStaleSelectorsAndPreservesMountedSelectors()
    {
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 0; index < 4; index++) classBytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        classBytes[ClassDataLayout.RecordPosition(0, 81)] = 1 << 1;
        classBytes[ClassDataLayout.RecordPosition(1, 81)] = (1 << 1) | (1 << 2);
        classBytes[ClassDataLayout.RecordPosition(3, 81)] = 1 << 3;
        var classData = new ClassDataDocument(ClassDataDocument.ExpectedFileName, classBytes);
        var actBytes = new byte[ActDataDocument.ExpectedLength];
        actBytes[ActDataFormat.AnimationSetPosition(1, 0)] = 3;
        actBytes[ActDataFormat.AnimationSetPosition(2, 0)] = 1;
        actBytes[ActDataFormat.AnimationSetPosition(2, 1)] = 1;
        actBytes[ActDataFormat.AnimationSetPosition(3, 0)] = 5;
        actBytes[ActDataFormat.AnimationSetPosition(3, 1)] = 1;
        actBytes[ActDataFormat.AnimationSetPosition(4, 1)] = 6; // Monster
        var actData = new ActDataDocument(ActDataDocument.ExpectedFileName, actBytes);
        var profile = RandomizerProfile.Default with { Settings = RandomizerProfile.Default.Settings with { SetArmoredClassAnimations = true } };

        var output = new ClassArmorAnimationSetter(new ClassDataFormat(), new ActDataFormat()).Transform(classData, actData, profile);

        Assert.Equal((byte)1, output.Bytes[ActDataFormat.AnimationSetPosition(0, 0)]);
        Assert.Equal((byte)1, output.Bytes[ActDataFormat.AnimationSetPosition(0, 1)]);
        Assert.Equal((byte)3, output.Bytes[ActDataFormat.AnimationSetPosition(1, 0)]);
        Assert.Equal((byte)1, output.Bytes[ActDataFormat.AnimationSetPosition(1, 1)]);
        Assert.Equal((byte)0, output.Bytes[ActDataFormat.AnimationSetPosition(2, 0)]);
        Assert.Equal((byte)0, output.Bytes[ActDataFormat.AnimationSetPosition(2, 1)]);
        Assert.Equal((byte)5, output.Bytes[ActDataFormat.AnimationSetPosition(3, 0)]);
        Assert.Equal((byte)0, output.Bytes[ActDataFormat.AnimationSetPosition(3, 1)]);
        Assert.Equal((byte)6, output.Bytes[ActDataFormat.AnimationSetPosition(4, 1)]);
    }

    [Fact]
    public void ClassUtilityFieldTransforms_GenerateWithinLegacyTierRangesAndTouchOnlyTheirSelectedField()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var classIndex = 0; classIndex < 4; classIndex++)
        {
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.TierOffset)] = (byte)(classIndex < 2 ? 1 : 2);
            bytes[ClassDataLayout.RecordPosition(classIndex, 74)] = (byte)(10 + classIndex);
            bytes[ClassDataLayout.RecordPosition(classIndex, 76)] = (byte)(20 + classIndex);
        }
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var masteryProfile = RandomizerProfile.Default with { Seed = 17, Settings = RandomizerProfile.Default.Settings with { RandomizeClassMasteryRequirements = true } };
        var mastery = new ClassMasteryRequirementRandomizer(new ClassDataFormat()).Transform(source, masteryProfile);
        Assert.Equal(bytes[ClassDataLayout.RecordPosition(4, 74)], mastery.Bytes[ClassDataLayout.RecordPosition(4, 74)]);
        for (var classIndex = 0; classIndex < 4; classIndex++)
        {
            Assert.Equal(bytes[ClassDataLayout.RecordPosition(classIndex, 76)], mastery.Bytes[ClassDataLayout.RecordPosition(classIndex, 76)]);
            Assert.InRange(mastery.Bytes[ClassDataLayout.RecordPosition(classIndex, 74)], classIndex < 2 ? 30 : 50, classIndex < 2 ? 90 : 150);
        }
        var expProfile = RandomizerProfile.Default with { Seed = 17, Settings = RandomizerProfile.Default.Settings with { RandomizeClassExperienceYields = true } };
        var exp = new ClassExperienceYieldRandomizer(new ClassDataFormat()).Transform(source, expProfile);
        for (var classIndex = 0; classIndex < 4; classIndex++)
        {
            Assert.Equal(bytes[ClassDataLayout.RecordPosition(classIndex, 74)], exp.Bytes[ClassDataLayout.RecordPosition(classIndex, 74)]);
            Assert.InRange(exp.Bytes[ClassDataLayout.RecordPosition(classIndex, 76)], classIndex < 2 ? 15 : 18, classIndex < 2 ? 44 : 53);
        }
        var selectiveMastery = new ClassMasteryRequirementRandomizer(new ClassDataFormat()).Transform(source,
            masteryProfile with { Settings = masteryProfile.Settings with { ClassMasteryRequirementTiers = ClassTiers.Intermediate } });
        var selectiveExp = new ClassExperienceYieldRandomizer(new ClassDataFormat()).Transform(source,
            expProfile with { Settings = expProfile.Settings with { ClassExperienceYieldTiers = ClassTiers.Beginner } });
        Assert.Equal(bytes[ClassDataLayout.RecordPosition(0, 74)], selectiveMastery.Bytes[ClassDataLayout.RecordPosition(0, 74)]);
        Assert.InRange(selectiveMastery.Bytes[ClassDataLayout.RecordPosition(2, 74)], 50, 150);
        Assert.InRange(selectiveExp.Bytes[ClassDataLayout.RecordPosition(0, 76)], 15, 44);
        Assert.Equal(bytes[ClassDataLayout.RecordPosition(2, 76)], selectiveExp.Bytes[ClassDataLayout.RecordPosition(2, 76)]);
    }

    [Fact]
    public void ClassUtilityFieldTransforms_RollMasteryCostsAndExperienceYieldsSeparately()
    {
        const int classCount = 20;
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 0; index < classCount; index++)
        {
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = 3;
        }
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with
        {
            Seed = 17,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeClassMasteryRequirements = true,
                RandomizeClassExperienceYields = true,
                ClassMasteryRequirementTiers = ClassTiers.Advanced,
                ClassExperienceYieldTiers = ClassTiers.Advanced
            }
        };
        var format = new ClassDataFormat();
        var mastery = new ClassMasteryRequirementRandomizer(format).Transform(source, profile);
        var yieldRandomizer = new ClassExperienceYieldRandomizer(format);
        var combined = yieldRandomizer.Transform(mastery, profile);
        Assert.Equal(combined.Bytes, yieldRandomizer.Transform(mastery, profile).Bytes);

        var byMasteryCost = Enumerable.Range(0, classCount).Select(index => (
            Cost: combined.Bytes[ClassDataLayout.RecordPosition(index, 74)],
            Yield: combined.Bytes[ClassDataLayout.RecordPosition(index, 76)])).ToArray();
        Assert.Contains(byMasteryCost, left => byMasteryCost.Any(right => left.Cost < right.Cost && left.Yield > right.Yield));
    }

    [Fact]
    public void ClassExperienceFieldsUseStarterRulesOutsideTheClassPools()
    {
        const int lateClass = 89;
        const int supportedAdvancedClass = 91;
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        foreach (var index in new[] { lateClass, supportedAdvancedClass })
        {
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = 3;
            bytes[ClassDataLayout.RecordPosition(index, 74)] = 150;
            bytes[ClassDataLayout.RecordPosition(index, 76)] = 60;
        }
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with
        {
            Seed = 17,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeClassMasteryRequirements = true,
                RandomizeClassExperienceYields = true,
                ClassMasteryRequirementTiers = ClassTiers.Starter,
                ClassExperienceYieldTiers = ClassTiers.Starter
            }
        };
        var format = new ClassDataFormat();
        var mastery = new ClassMasteryRequirementRandomizer(format).Transform(source, profile);
        var result = new ClassExperienceYieldRandomizer(format).Transform(mastery, profile);

        Assert.InRange(result.Bytes[ClassDataLayout.RecordPosition(lateClass, 74)], 10, 30);
        Assert.InRange(result.Bytes[ClassDataLayout.RecordPosition(lateClass, 76)], 15, 44);
        Assert.Equal(150, result.Bytes[ClassDataLayout.RecordPosition(supportedAdvancedClass, 74)]);
        Assert.Equal(60, result.Bytes[ClassDataLayout.RecordPosition(supportedAdvancedClass, 76)]);
        Assert.Equal(3, result.Bytes[ClassDataLayout.RecordPosition(lateClass, ClassDataLayout.TierOffset)]);
    }

    [Fact]
    public void LateClassRecordsUseStarterRulesForBasesMovementAbilitiesAndDefaultSpells()
    {
        const int index = 89;
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = 3;
        bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.BaseStatOffsets[0])] = 30;
        bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TypingOffset)] = 1;
        bytes[ClassDataLayout.RecordPosition(index, 77)] = 4;
        bytes[ClassDataLayout.RecordPosition(index, 78)] = 4;
        bytes[ClassDataLayout.ClassAbilityPosition(index, 2)] = 45;
        bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.PrimaryWeaponTypeOffset)] = 5;
        bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.DefaultSpellOffsets[1])] = 2;
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with
        {
            Seed = 17,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeClassBaseStats = true,
                ClassBaseStatTiers = ClassTiers.Starter,
                RandomizeClassMovementTypes = true,
                RandomizeClassAbilities = true,
                ClassOrdinaryAbilityTiers = ClassTiers.Starter,
                RandomizeClassWeaponTypes = true,
                RemoveClassWeaponRestrictions = true
            }
        };
        var format = new ClassDataFormat();
        var bases = new ClassBaseStatRandomizer(format).Transform(source, profile);
        var movement = new ClassMovementTypeRandomizer(format).Transform(bases, profile);
        var abilities = new ClassAbilityRandomizer(format).Transform(movement, profile);
        var result = new ClassDefaultSpellRandomizer(format).Transform(abilities, profile);

        Assert.Equal(0, result.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.BaseStatOffsets[0])]);
        Assert.Equal(0, result.Bytes[ClassDataLayout.RecordPosition(index, 77)]);
        Assert.Equal(0, result.Bytes[ClassDataLayout.RecordPosition(index, 78)]);
        for (var slot = 2; slot < ClassDataLayout.ClassAbilityRecordLength; slot++)
            Assert.Equal(byte.MaxValue, result.Bytes[ClassDataLayout.ClassAbilityPosition(index, slot)]);
        Assert.Contains(result.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.DefaultSpellOffsets[0])], new byte[] { 0, 3, 6, 9 });
        Assert.Equal(38, result.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.DefaultSpellOffsets[1])]);
        Assert.Equal(3, result.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)]);
        Assert.False(format.Describe(result)[index].IsSupportedForRandomization);
    }

    [Fact]
    public void ClassTransformTierSelections_FilterAllEightFeaturesAndAllowEmptySelections()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        const int selectedClass = 0;
        const int excludedClass = 1;
        foreach (var index in new[] { selectedClass, excludedClass })
        {
            bytes.AsSpan(ClassDataLayout.RecordPosition(index, 0), ClassDataLayout.ClassRecordLength).Fill(200);
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = (byte)(index == selectedClass ? 3 : 4);
            bytes[ClassDataLayout.RecordPosition(index, 79)] = 1;
            bytes[ClassDataLayout.RecordPosition(index, 80)] = 0;
            bytes.AsSpan(ClassDataLayout.CertificationPosition(index, 4), 11).Fill(200);
            bytes.AsSpan(ClassDataLayout.ClassAbilityPosition(index, 2), 3).Fill(200);
        }
        var format = new ClassDataFormat();
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with { Seed = 19 };
        var cases = new (Func<ClassDataDocument, RandomizerProfile, ClassDataDocument> Transform,
            Func<RandomizerSettings, ClassTiers, RandomizerSettings> Select, int TargetByte)[]
        {
            (new ClassPlayerGrowthRandomizer(format).Transform,
                (settings, tiers) => settings with { RandomizeClassPlayerGrowths = true, ClassPlayerGrowthTiers = tiers },
                ClassDataLayout.PlayerGrowthPosition(selectedClass, 20)),
            (new ClassStatBoostRandomizer(format).Transform,
                (settings, tiers) => settings with { RandomizeClassStatBoosts = true, ClassStatBoostTiers = tiers },
                ClassDataLayout.RecordPosition(selectedClass, 16)),
            (new ClassBaseStatRandomizer(format).Transform,
                (settings, tiers) => settings with { RandomizeClassBaseStats = true, ClassBaseStatTiers = tiers },
                ClassDataLayout.RecordPosition(selectedClass, 75)),
            (new ClassEnemyGrowthRandomizer(format).Transform,
                (settings, tiers) => settings with { RandomizeClassEnemyGrowths = true, ClassEnemyGrowthTiers = tiers },
                ClassDataLayout.RecordPosition(selectedClass, 19)),
            (new ClassMountBoostRandomizer(format).Transform,
                (settings, tiers) => settings with { RandomizeClassMountBoosts = true, ClassMountBoostTiers = tiers },
                ClassDataLayout.RecordPosition(selectedClass, 48)),
            (new ClassAbilityRandomizer(format).Transform,
                (settings, tiers) => settings with { RandomizeClassAbilities = true, ClassOrdinaryAbilityTiers = tiers },
                ClassDataLayout.ClassAbilityPosition(selectedClass, 4)),
            (new ClassDefaultEquippedAbilityRandomizer(format).Transform,
                (settings, tiers) => settings with { RandomizeClassDefaultEquippedAbilities = true, ClassDefaultEquippedAbilityTiers = tiers },
                ClassDataLayout.RecordPosition(selectedClass, 102)),
            (new ClassCertificationRequirementRandomizer(format).Transform,
                (settings, tiers) => settings with { RandomizeClassCertificationRequirements = true, ClassCertificationSkillTiers = tiers },
                ClassDataLayout.CertificationPosition(selectedClass, 5))
        };
        foreach (var (transform, select, targetByte) in cases)
        {
            var result = transform(source, profile with { Settings = select(profile.Settings, ClassTiers.Advanced) });
            Assert.NotEqual(bytes[targetByte], result.Bytes[targetByte]);
            bytes.AsSpan(ClassDataLayout.RecordPosition(selectedClass, 0), ClassDataLayout.ClassRecordLength)
                .CopyTo(result.Bytes.AsSpan(ClassDataLayout.RecordPosition(selectedClass, 0)));
            bytes.AsSpan(ClassDataLayout.CertificationPosition(selectedClass, 0), ClassDataLayout.CertificationRecordLength)
                .CopyTo(result.Bytes.AsSpan(ClassDataLayout.CertificationPosition(selectedClass, 0)));
            bytes.AsSpan(ClassDataLayout.ClassAbilityPosition(selectedClass, 0), ClassDataLayout.ClassAbilityRecordLength)
                .CopyTo(result.Bytes.AsSpan(ClassDataLayout.ClassAbilityPosition(selectedClass, 0)));
            Assert.Equal(bytes, result.Bytes);
            Assert.Same(source, transform(source, profile with { Seed = null, Settings = select(profile.Settings, ClassTiers.None) }));
        }
    }

    [Fact]
    public void ClassProficiencyTransform_GeneratesWeaponMovementAndTierMatchedRanks()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var classIndex = 0; classIndex < 4; classIndex++)
        {
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.TierOffset)] = 2;
            bytes[ClassDataLayout.RecordPosition(classIndex, 79)] = (byte)(classIndex < 2 ? 1 : 2);
            bytes[ClassDataLayout.RecordPosition(classIndex, 80)] = 7;
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.TypingOffset)] = (byte)(classIndex < 2 ? 4 : 8);
            bytes[ClassDataLayout.RecordPosition(classIndex, 57)] = (byte)(10 + classIndex);
            bytes[ClassDataLayout.RecordPosition(classIndex, 58)] = (byte)(30 + classIndex);
        }
        var profile = RandomizerProfile.Default with { Seed = 71, Settings = RandomizerProfile.Default.Settings with { RandomizeClassProficiencies = true } };
        var result = new ClassProficiencyRandomizer(new ClassDataFormat()).Transform(new(ClassDataDocument.ExpectedFileName, bytes), profile);
        for (var classIndex = 0; classIndex < 4; classIndex++)
        {
            var ranks = result.Bytes.AsSpan(ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.ProficiencyOffset), 11).ToArray();
            Assert.Equal((byte)2, ranks[classIndex < 2 ? 1 : 2]);
            Assert.Equal((byte)2, ranks[5]); // Dark magic uses Reason.
            Assert.Equal((byte)2, ranks[classIndex < 2 ? 9 : 10]);
            Assert.Equal((byte)0, ranks[classIndex < 2 ? 10 : 9]);
            Assert.Equal(4, ranks.Count(rank => rank != 0));
        }
    }

    [Fact]
    public void ClassPlayerGrowthTransform_UsesLegacyCountsAndMovementChance()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.TierOffset)] = 1;
        bytes[ClassDataLayout.PlayerGrowthPosition(1, 28)] = 99;
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with { Settings = RandomizerProfile.Default.Settings with { RandomizeClassPlayerGrowths = true } };
        var randomizer = new ClassPlayerGrowthRandomizer(new ClassDataFormat());
        var transformed = randomizer.Transform(source, profile with { Seed = 4 });
        var values = ClassDataLayout.PlayerGrowthOffsets.Take(9)
            .Select(offset => unchecked((sbyte)transformed.Bytes[ClassDataLayout.PlayerGrowthPosition(1, offset)])).ToArray();
        Assert.Equal(3, values.Count(value => value > 0));
        Assert.InRange(values.Count(value => value < 0), 0, 1);
        Assert.All(values, value => Assert.True(value is -5 or 0 or 5 or 10));
        var movement = Enumerable.Range(0, 32)
            .Select(seed => randomizer.Transform(source, profile with { Seed = seed }).Bytes[ClassDataLayout.PlayerGrowthPosition(1, 28)]).ToArray();
        Assert.Contains(movement, value => value is >= 1 and <= 5);
        Assert.Contains((byte)99, movement);
    }

    [Fact]
    public void ClassStatBoostTransform_GeneratesLegacyStatAndMovementBoosts()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.TierOffset)] = 3;
        bytes[ClassDataLayout.RecordPosition(1, 46)] = 99;
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with { Seed = 5, Settings = RandomizerProfile.Default.Settings with { RandomizeClassStatBoosts = true } };
        var transformed = new ClassStatBoostRandomizer(new ClassDataFormat()).Transform(source, profile);
        var values = ClassDataLayout.StatBoostOffsets.Select(offset => unchecked((sbyte)transformed.Bytes[ClassDataLayout.RecordPosition(1, offset)])).ToArray();
        Assert.InRange(values.Count(value => value > 0), 2, 5);
        Assert.InRange(values.Count(value => value < 0), 0, 1);
        Assert.All(values, value => Assert.InRange(value, -6, 10));
        Assert.InRange(transformed.Bytes[ClassDataLayout.RecordPosition(1, 46)], (byte)0, (byte)2);
    }

    [Fact]
    public void ClassMovementModifiers_AreWrittenOnlyByTheirParentOptions()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 0; index < 7; index++)
        {
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = (byte)index;
            bytes[ClassDataLayout.RecordPosition(index, 46)] = 99;
            bytes[ClassDataLayout.RecordPosition(index, 28)] = 99;
        }
        bytes[ClassDataLayout.RecordPosition(4, ClassDataLayout.MonsterDataIndexOffset)] = 1;
        bytes[ClassDataLayout.RecordPosition(4, 46)] = 99;
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with { Seed = 7 };
        var format = new ClassDataFormat();
        var statBoosts = new ClassStatBoostRandomizer(format);
        var playerGrowths = new ClassPlayerGrowthRandomizer(format);
        Assert.Same(source, statBoosts.Transform(source, profile));
        Assert.Same(source, playerGrowths.Transform(source, profile));

        var boosted = statBoosts.Transform(source, profile with { Settings = profile.Settings with { RandomizeClassStatBoosts = true } });
        var grown = playerGrowths.Transform(source, profile with { Settings = profile.Settings with { RandomizeClassPlayerGrowths = true } });
        var ranges = new (byte Min, byte Max)[] { (0, 0), (0, 0), (0, 1), (0, 2), (99, 99), (0, 2), (1, 2) };
        for (var index = 0; index < ranges.Length; index++)
        {
            Assert.InRange(boosted.Bytes[ClassDataLayout.RecordPosition(index, 46)], ranges[index].Min, ranges[index].Max);
            Assert.Equal((byte)99, boosted.Bytes[ClassDataLayout.RecordPosition(index, 28)]);
            Assert.Equal((byte)99, grown.Bytes[ClassDataLayout.RecordPosition(index, 46)]);
            Assert.Contains(grown.Bytes[ClassDataLayout.RecordPosition(index, 28)], new byte[] { 1, 2, 3, 4, 5, 99 });
        }
        Assert.Equal((byte)99, grown.Bytes[ClassDataLayout.RecordPosition(4, 28)]);
    }

    [Fact]
    public void ClassBaseStatTransform_UsesTierRangesAndNormalizesReversedUniqueLuck()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(2, ClassDataLayout.MonsterDataIndexOffset)] = 1;
        bytes[ClassDataLayout.RecordPosition(2, 75)] = 77;
        bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.TierOffset)] = 6;
        var profile = RandomizerProfile.Default with { Seed = 8, Settings = RandomizerProfile.Default.Settings with { RandomizeClassBaseStats = true } };
        var transformed = new ClassBaseStatRandomizer(new ClassDataFormat()).Transform(new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes), profile);
        Assert.Equal((byte)77, transformed.Bytes[ClassDataLayout.RecordPosition(2, 75)]);
        Assert.InRange(transformed.Bytes[ClassDataLayout.RecordPosition(1, 75)], (byte)28, (byte)38);
        Assert.InRange(transformed.Bytes[ClassDataLayout.RecordPosition(1, 89)], (byte)12, (byte)19);
    }

    [Fact]
    public void ClassEnemyGrowthTransform_GeneratesSignedTierModifiers()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.TierOffset)] = 1;
        var profile = RandomizerProfile.Default with { Seed = 30, Settings = RandomizerProfile.Default.Settings with { RandomizeClassEnemyGrowths = true } };
        var transformed = new ClassEnemyGrowthRandomizer(new ClassDataFormat()).Transform(new(ClassDataDocument.ExpectedFileName, bytes), profile);
        var modifiers = ClassDataLayout.EnemyGrowthOffsets.Take(9)
            .Select(offset => unchecked((sbyte)transformed.Bytes[ClassDataLayout.RecordPosition(1, offset)])).ToArray();
        Assert.Equal(3, modifiers.Count(value => value > 0));
        Assert.InRange(modifiers.Count(value => value < 0), 0, 1);
        Assert.All(modifiers, value => Assert.True(value is >= -10 and <= 20 && value % 5 == 0));
    }

    [Fact]
    public void StarterClassGrowthModifiersCanDifferForPlayersAndEnemies()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with
        {
            Seed = 0,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeClassPlayerGrowths = true,
                RandomizeClassEnemyGrowths = true,
                ClassPlayerGrowthTiers = ClassTiers.Starter,
                ClassEnemyGrowthTiers = ClassTiers.Starter
            }
        };
        var format = new ClassDataFormat();
        var player = new ClassPlayerGrowthRandomizer(format).Transform(source, profile);
        var combined = new ClassEnemyGrowthRandomizer(format).Transform(player, profile);

        Assert.Single(ClassDataLayout.PlayerGrowthOffsets.Take(9), offset => combined.Bytes[ClassDataLayout.RecordPosition(0, offset)] == 5);
        Assert.All(ClassDataLayout.EnemyGrowthOffsets.Take(9), offset => Assert.Equal(0, combined.Bytes[ClassDataLayout.RecordPosition(0, offset)]));
    }

    [Fact]
    public void ClassIdentityRandomizer_MovesOnlyCompleteIdentityPackagesWithinATier()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 0; index < 3; index++)
        {
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = 2;
            for (var field = 0; field < ClassDataLayout.IdentityOffsets.Count; field++)
                bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.IdentityOffsets[field])] = (byte)(index * 20 + field + 1);
        }
        var profile = RandomizerProfile.Default with
        {
            Seed = 42,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeClassIdentityData = true, RandomizeClassWeaponTypes = true, RemoveClassWeaponRestrictions = true
            }
        };
        var output = new ClassIdentityRandomizer(new ClassDataFormat()).Transform(new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes), profile);
        var expectedPackages = Enumerable.Range(0, 3).Select(index => ClassDataLayout.IdentityOffsets.Select(offset => bytes[ClassDataLayout.RecordPosition(index, offset)]).ToArray()).ToArray();

        for (var index = 0; index < 3; index++)
        {
            var actual = ClassDataLayout.IdentityOffsets.Select(offset => output.Bytes[ClassDataLayout.RecordPosition(index, offset)]).ToArray();
            Assert.Contains(expectedPackages, package => package.SequenceEqual(actual));
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ClassBundleShuffles_PreserveWeaponTypesUnlessBothWeaponOptionsAreEnabled(bool randomizeTypes, bool removeRestrictions)
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        var indices = Enumerable.Range(0, 8).ToArray();
        foreach (var index in indices)
        {
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = 3;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.PrimaryWeaponTypeOffset)] = (byte)index;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.SecondaryWeaponTypeOffset)] = (byte)(7 - index);
            bytes[ClassDataLayout.RecordPosition(index, 57)] = (byte)(index + 1);
            bytes[ClassDataLayout.RecordPosition(index, 74)] = (byte)(index + 1);
        }
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var settings = RandomizerProfile.Default.Settings with
        {
            RandomizeClassUtilityData = true, RandomizeClassIdentityData = true,
            RandomizeClassWeaponTypes = randomizeTypes, RemoveClassWeaponRestrictions = removeRestrictions
        };
        var profile = RandomizerProfile.Default with { Seed = 42, Settings = settings };
        var format = new ClassDataFormat();
        var utility = new ClassUtilityDataRandomizer(format).Transform(source, profile);
        var identity = new ClassIdentityRandomizer(format).Transform(source, profile);

        foreach (var output in new[] { utility, identity })
        foreach (var index in indices)
        {
            Assert.Equal((byte)index, output.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.PrimaryWeaponTypeOffset)]);
            Assert.Equal((byte)(7 - index), output.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.SecondaryWeaponTypeOffset)]);
        }
        Assert.Contains(indices, index => utility.Bytes[ClassDataLayout.RecordPosition(index, 74)] != index + 1);
        Assert.Contains(indices, index => identity.Bytes[ClassDataLayout.RecordPosition(index, 57)] != index + 1);
    }

    [Fact]
    public void ClassIdentityRandomizer_CanIncludeSpecialClassesInAdvancedPools()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        foreach (var index in new[] { 0, 1 }) bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.TierOffset)] = 3;
        bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.TierOffset)] = 5;
        foreach (var offset in ClassDataLayout.IdentityOffsets) { bytes[ClassDataLayout.RecordPosition(0, offset)] = 10; bytes[ClassDataLayout.RecordPosition(1, offset)] = 20; }
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var withoutPolicy = RandomizerProfile.Default with { Seed = 1, Settings = RandomizerProfile.Default.Settings with { RandomizeClassIdentityData = true } };
        Assert.Equal((byte)20, new ClassIdentityRandomizer(new ClassDataFormat()).Transform(source, withoutPolicy).Bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.IdentityOffsets[0])]);
        var swapped = Enumerable.Range(1, 100).Any(seed => new ClassIdentityRandomizer(new ClassDataFormat()).Transform(source, withoutPolicy with { Seed = seed, Settings = withoutPolicy.Settings with { TreatSpecialClassesAsAdvanced = true } }).Bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.IdentityOffsets[0])] == 10);
        Assert.True(swapped);
    }

    [Fact]
    public void ClassSpecialTierPromoter_WritesComputedTiersForAllRows()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.TierOffset)] = 5;
        bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.MonsterDataIndexOffset)] = 1;
        bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.TierOffset)] = 5;
        bytes[ClassDataLayout.RecordPosition(90, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(90, ClassDataLayout.TierOffset)] = 3;
        bytes[ClassDataLayout.RecordPosition(91, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(91, ClassDataLayout.TierOffset)] = 6;
        var profile = RandomizerProfile.Default with { Settings = RandomizerProfile.Default.Settings with { TreatSpecialClassesAsAdvanced = true } };
        var output = new ClassSpecialTierPromoter(new ClassDataFormat()).Transform(new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes), profile);
        Assert.Equal((byte)3, output.Bytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.TierOffset)]);
        Assert.Equal((byte)0, output.Bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.TierOffset)]);
        Assert.Equal((byte)0, output.Bytes[ClassDataLayout.RecordPosition(90, ClassDataLayout.TierOffset)]);
        Assert.Equal((byte)6, output.Bytes[ClassDataLayout.RecordPosition(91, ClassDataLayout.TierOffset)]);
    }

    [Fact]
    public void ClassAdjutantTypeRandomizer_AssignsValidRolesToAllClassRecords()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 0; index < 4; index++)
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(4, ClassDataLayout.MonsterDataIndexOffset)] = 1;
        bytes[ClassDataLayout.RecordPosition(4, ClassDataLayout.AdjutantTypeOffset)] = 99;
        var profile = RandomizerProfile.Default with { Seed = 8, Settings = RandomizerProfile.Default.Settings with { RandomizeClassAdjutantTypes = true } };
        var output = new ClassAdjutantTypeRandomizer(new ClassDataFormat()).Transform(new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes), profile);

        Assert.All(Enumerable.Range(0, ClassDataLayout.ClassRecordCount), index =>
            Assert.InRange(output.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.AdjutantTypeOffset)], (byte)1, (byte)3));
    }

    [Fact]
    public void MonsterBarrierRandomizer_UsesLegacyPoolsAndPreservesOpaqueFields()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 5);
        WriteTableHeader(bytes, 0, 84, 11_864, 100, 118);
        WriteTableHeader(bytes, 1, 11_948, 1_564, 100, 15);
        WriteTableHeader(bytes, 3, 13_584, 564, 100, 5);
        WriteTableHeader(bytes, 4, 14_148, 2_464, 30, 80);
        bytes[ClassDataLayout.MonsterPosition(0, 0)] = 123;
        bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterLatentAbilityCountOffset)] = 3;
        var profile = RandomizerProfile.Default with { Seed = 7, Settings = RandomizerProfile.Default.Settings with { RandomizeMonsterBarrierData = true } };
        var output = new MonsterBarrierRandomizer(new ClassDataFormat()).Transform(new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes), profile);
        var firstAbilities = new[] { 64, 65, 68, 69 }.Select(offset => output.Bytes[ClassDataLayout.MonsterPosition(0, offset)]).ToArray();

        Assert.Equal((byte)123, output.Bytes[ClassDataLayout.MonsterPosition(0, 0)]);
        Assert.InRange(output.Bytes[ClassDataLayout.MonsterPosition(0, 6)], (byte)64, (byte)71);
        Assert.InRange(output.Bytes[ClassDataLayout.MonsterPosition(0, 8)], (byte)64, (byte)71);
        var latent = RandomStreams.Create(7, "class.monster-latent-abilities");
        var barrier = RandomStreams.Create(7, "class.monster-barrier-abilities");
        Assert.Equal(new[] { LegacyAbilityPool.PickGeneric(latent), LegacyAbilityPool.PickGeneric(latent),
            LegacyAbilityPool.PickGeneric(barrier), LegacyAbilityPool.PickGeneric(barrier) }, firstAbilities);
        Assert.Equal(byte.MaxValue, output.Bytes[ClassDataLayout.MonsterPosition(0, 66)]);
        Assert.Equal(byte.MaxValue, output.Bytes[ClassDataLayout.MonsterPosition(0, 67)]);
        Assert.Equal((byte)0, bytes[ClassDataLayout.MonsterPosition(0, 64)]);
    }

    [Fact]
    public void MonsterBarrierRandomizer_AllowsObtainableNonMineralBreakItems()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 5);
        WriteTableHeader(bytes, 4, 14_148, 2_464, 30, 80);
        bytes[ClassDataLayout.MonsterPosition(0, 7)] = 123;
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var settings = RandomizerProfile.Default.Settings with
        {
            RandomizeMonsterBarrierBreakItems = true, AllowNonMineralBarrierBreakItems = true
        };
        var profile = RandomizerProfile.Default with { Seed = 7, Settings = settings };
        var randomizer = new MonsterBarrierRandomizer(new ClassDataFormat());
        var result = randomizer.Transform(source, profile);
        var items = Enumerable.Range(0, ClassDataLayout.MonsterRecordCount)
            .SelectMany(index => new[] { result.Bytes[ClassDataLayout.MonsterPosition(index, 6)], result.Bytes[ClassDataLayout.MonsterPosition(index, 8)] })
            .ToArray();

        Assert.Contains(items, item => item is < 64 or > 71);
        Assert.All(items, item => Assert.InRange(item, (byte)0, (byte)212));
        Assert.DoesNotContain((byte)192, items);
        Assert.Equal((byte)123, result.Bytes[ClassDataLayout.MonsterPosition(0, 7)]);
        Assert.Same(source, randomizer.Transform(source, profile with { Settings = settings with { RandomizeMonsterBarrierBreakItems = false } }));
    }

    [Fact]
    public void MonsterBarrierRandomizer_CanTargetOnlyBarrierAbilities()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 5);
        WriteTableHeader(bytes, 0, 84, 11_864, 100, 118);
        WriteTableHeader(bytes, 1, 11_948, 1_564, 100, 15);
        WriteTableHeader(bytes, 3, 13_584, 564, 100, 5);
        WriteTableHeader(bytes, 4, 14_148, 2_464, 30, 80);
        bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterBarrierBreakItemFirstOffset)] = 17;
        bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterBarrierBreakItemSecondOffset)] = 18;
        bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterLatentAbilityCountOffset)] = 3;
        bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterLatentAbilityOffset)] = 19;
        bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterLatentAbilityOffset + 1)] = 20;
        bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterBarrierAbilityOffset)] = 21;
        bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterBarrierAbilityOffset + 1)] = 22;
        var profile = RandomizerProfile.Default with { Seed = 7, Settings = RandomizerProfile.Default.Settings with { RandomizeMonsterBarrierAbilities = true } };

        var output = new MonsterBarrierRandomizer(new ClassDataFormat()).Transform(new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes), profile);

        Assert.Equal((byte)17, output.Bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterBarrierBreakItemFirstOffset)]);
        Assert.Equal((byte)18, output.Bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterBarrierBreakItemSecondOffset)]);
        Assert.Equal((byte)19, output.Bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterLatentAbilityOffset)]);
        Assert.Equal((byte)20, output.Bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterLatentAbilityOffset + 1)]);
        Assert.NotEqual((byte)21, output.Bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterBarrierAbilityOffset)]);
        Assert.NotEqual((byte)22, output.Bytes[ClassDataLayout.MonsterPosition(0, ClassDataLayout.MonsterBarrierAbilityOffset + 1)]);
    }

    [Fact]
    public void ClassRandomizersProduceTheSameRollsForEachTierWhenCombined()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        // Interleave several Beginner and Master rows so shared streams and shared
        // shuffle buffers both affect the second tier if they are reused.
        for (var index = 0; index < 12; index++)
        {
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = (byte)(index % 2 == 0 ? 1 : 4);
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.PrimaryWeaponTypeOffset)] = 1;
        }
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var format = new ClassDataFormat();
        (Func<ClassDataDocument, RandomizerProfile, ClassDataDocument> Transform,
            Func<RandomizerSettings, ClassTiers, RandomizerSettings> Configure)[] cases =
        [
            (new ClassExperienceYieldRandomizer(format).Transform, (s, tiers) => s with { RandomizeClassExperienceYields = true, ClassExperienceYieldTiers = tiers }),
            (new ClassMasteryRequirementRandomizer(format).Transform, (s, tiers) => s with { RandomizeClassMasteryRequirements = true, ClassMasteryRequirementTiers = tiers }),
            (new ClassBaseStatRandomizer(format).Transform, (s, tiers) => s with { RandomizeClassBaseStats = true, ClassBaseStatTiers = tiers }),
            (new ClassEnemyGrowthRandomizer(format).Transform, (s, tiers) => s with { RandomizeClassEnemyGrowths = true, ClassEnemyGrowthTiers = tiers }),
            (new ClassPlayerGrowthRandomizer(format).Transform, (s, tiers) => s with { RandomizeClassPlayerGrowths = true, ClassPlayerGrowthTiers = tiers }),
            (new ClassStatBoostRandomizer(format).Transform, (s, tiers) => s with { RandomizeClassStatBoosts = true, ClassStatBoostTiers = tiers }),
            (new ClassMountBoostRandomizer(format).Transform, (s, tiers) => s with { RandomizeClassMountBoosts = true, ClassMountBoostTiers = tiers }),
            (new ClassAbilityRandomizer(format).Transform, (s, tiers) => s with { RandomizeClassAbilities = true, ClassOrdinaryAbilityTiers = tiers }),
            (new ClassDefaultEquippedAbilityRandomizer(format).Transform, (s, tiers) => s with { RandomizeClassDefaultEquippedAbilities = true, ClassDefaultEquippedAbilityTiers = tiers }),
            (new ClassCertificationRequirementRandomizer(format).Transform, (s, tiers) => s with { RandomizeClassCertificationRequirements = true, ClassCertificationSkillTiers = tiers })
        ];
        foreach (var (transform, configure) in cases)
        {
            RandomizerProfile Profile(ClassTiers tiers) => RandomizerProfile.Default with
            {
                Seed = 42,
                Settings = configure(RandomizerProfile.Default.Settings, tiers)
            };

            var beginner = Profile(ClassTiers.Beginner);
            var master = Profile(ClassTiers.Master);
            var combined = transform(source, Profile(ClassTiers.Beginner | ClassTiers.Master));
            Assert.Equal(combined.Bytes, transform(transform(source, beginner), master).Bytes);
            Assert.Equal(combined.Bytes, transform(transform(source, master), beginner).Bytes);
        }
    }

    [Fact]
    public void ClassTierRequirementRandomizer_UsesFixedLegacyRanges()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 3);
        WriteTableHeader(bytes, ClassDataLayout.TierRequirementTableIndex, 13_512, 71, 7, 1);
        bytes[ClassDataLayout.TierRequirementPosition(0)] = 77;
        bytes[ClassDataLayout.TierRequirementPosition(5)] = 88;
        var profile = RandomizerProfile.Default with { Seed = 19, Settings = RandomizerProfile.Default.Settings with { RandomizeClassTierRequirements = true } };
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var randomizer = new ClassTierRequirementRandomizer(new ClassDataFormat());
        var output = randomizer.Transform(source, profile);

        Assert.Equal((byte)77, output.Bytes[ClassDataLayout.TierRequirementPosition(0)]);
        Assert.InRange(output.Bytes[ClassDataLayout.TierRequirementPosition(1)], (byte)4, (byte)6);
        Assert.InRange(output.Bytes[ClassDataLayout.TierRequirementPosition(2)], (byte)8, (byte)12);
        Assert.InRange(output.Bytes[ClassDataLayout.TierRequirementPosition(3)], (byte)16, (byte)24);
        Assert.InRange(output.Bytes[ClassDataLayout.TierRequirementPosition(4)], (byte)24, (byte)36);
        Assert.Equal((byte)88, output.Bytes[ClassDataLayout.TierRequirementPosition(5)]);
        var tiers = new[] { ClassTiers.Beginner, ClassTiers.Intermediate, ClassTiers.Advanced, ClassTiers.Master };
        for (var index = 0; index < tiers.Length; index++)
        {
            var single = profile with { Settings = profile.Settings with { CertificationLevelTiers = tiers[index] } };
            var position = ClassDataLayout.TierRequirementPosition(index + 1);
            var expected = (byte[])bytes.Clone();
            expected[position] = output.Bytes[position];
            Assert.Equal(expected, randomizer.Transform(source, single).Bytes);
        }
    }

    [Fact]
    public void ClassTierRequirementRollIsIndependentOfNobleMasteryCost()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 3);
        WriteTableHeader(bytes, ClassDataLayout.TierRequirementTableIndex, 13_512, 71, 7, 1);
        bytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with
        {
            Seed = 0,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeClassMasteryRequirements = true,
                RandomizeClassTierRequirements = true
            }
        };
        var format = new ClassDataFormat();
        var mastery = new ClassMasteryRequirementRandomizer(format).Transform(source, profile);
        var randomizer = new ClassTierRequirementRandomizer(format);
        var result = randomizer.Transform(mastery, profile);

        Assert.InRange(result.Bytes[ClassDataLayout.RecordPosition(0, 74)], 24, 30);
        var requirementsOnly = randomizer.Transform(source, profile);
        for (var index = 1; index <= 4; index++)
        {
            var position = ClassDataLayout.TierRequirementPosition(index);
            Assert.Equal(requirementsOnly.Bytes[position], result.Bytes[position]);
        }
    }

    [Fact]
    public void MapDeploymentRandomizer_LeavesCommandersFixedUnlessTheirDedicatedOptionIsEnabled()
    {
        var bytes = new byte[13_224];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), 0);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 4_400);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20), 8_800);
        var routeStart = MapBattleFormat.HeaderLength;
        void SetUnit(int slot, ushort character, byte aiType, byte x, byte y)
        {
            var offset = routeStart + slot * MapBattleFormat.UnitRecordLength;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), character);
            bytes[offset + MapBattleFormat.UnitAllegianceOffset] = 1;
            bytes[offset + MapBattleFormat.UnitAiTypeOffset] = aiType;
            bytes[offset + MapBattleFormat.UnitPositionXOffset] = x;
            bytes[offset + MapBattleFormat.UnitPositionYOffset] = y;
        }
        SetUnit(0, 1, 0, 10, 10);
        SetUnit(1, 2, 1, 20, 20);
        SetUnit(2, 3, 1, 30, 30);
        var document = new MapBattleDocument("rom:/patch4/common/scenario/bmap/test.bai", bytes);
        var randomizer = new MapBattleDeploymentRandomizer(new MapBattleFormat());

        var withoutCommanders = randomizer.Transform(document, 1, false, true, false, 100);
        Assert.Equal((byte)10, withoutCommanders.Bytes[routeStart + MapBattleFormat.UnitPositionXOffset]);
        Assert.Equal((byte)10, withoutCommanders.Bytes[routeStart + MapBattleFormat.UnitPositionYOffset]);
        Assert.Same(document, randomizer.Transform(document, 1, false, false, false, 100, true));
        var commanderMoved = Enumerable.Range(1, 100).Any(seed =>
        {
            var output = randomizer.Transform(document, seed, false, true, false, 100, true);
            return output.Bytes[routeStart + MapBattleFormat.UnitPositionXOffset] != 10 || output.Bytes[routeStart + MapBattleFormat.UnitPositionYOffset] != 10;
        });
        Assert.True(commanderMoved);
    }

    [Fact]
    public void MapMaxAlliesRandomizer_FillsVacanciesUpToTheLegacyDeploymentLimit()
    {
        var bytes = new byte[13_224];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), 0);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 4_400);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20), 8_800);
        var route = MapBattleFormat.HeaderLength;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(route), 1);
        bytes[route + MapBattleFormat.UnitAllegianceOffset] = 0;
        bytes[route + MapBattleFormat.UnitPositionXOffset] = 0;
        bytes[route + MapBattleFormat.UnitPositionYOffset] = 0;
        var npc = route + MapBattleFormat.UnitRecordLength;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(npc), 2);
        bytes[npc + MapBattleFormat.UnitAllegianceOffset] = 2;
        bytes[npc + MapBattleFormat.UnitPositionXOffset] = 1;
        bytes[npc + MapBattleFormat.UnitPositionYOffset] = 0;

        var result = new MapBattleMaxAlliesRandomizer(new MapBattleFormat()).Transform(new("rom:/patch4/common/scenario/bmap/test.bai", bytes), 42);
        var units = new MapBattleFormat().ReadUnits(result).Where(unit => unit.Route == 0).ToArray();

        Assert.Equal(MapBattleMaxAlliesRandomizer.LegacyMaximumAllies, units.Count(unit => unit.Allegiance == 0));
        Assert.Equal(MapBattleMaxAlliesRandomizer.LegacyMaximumAllies + 1, units.Length);
        Assert.All(units.Where(unit => unit.Allegiance == 0 && unit.CharacterId != 1), unit => Assert.Equal((ushort)300, unit.CharacterId));
        Assert.Equal(units.Length, units.Select(unit => (unit.PositionX, unit.PositionY)).Distinct().Count());
        var firstAdded = units.First(unit => unit.CharacterId == 300);
        Assert.InRange(firstAdded.PositionX + firstAdded.PositionY, 1, 4);
        Assert.All(new MapBattleFormat().ReadUnits(result), unit => Assert.Equal(0, unit.Route));
    }

    [Fact]
    public void MapDeploymentRandomizer_SingleSelectedAllyAvoidsOccupiedTilesWithinItsRadius()
    {
        var bytes = new byte[13_236];
        bytes[4] = 1;
        bytes[7] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 4_412);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20), 8_812);
        var ally = MapBattleFormat.HeaderLength;
        var npc = ally + MapBattleFormat.UnitRecordLength;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(ally), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(npc), 2);
        bytes[npc + MapBattleFormat.UnitAllegianceOffset] = 2;
        bytes[npc + MapBattleFormat.UnitPositionXOffset] = 4;
        var specials = ally + MapBattleFormat.UnitTableLength;
        bytes[specials] = 1;
        bytes[specials + 4 + 2] = 2;
        var source = new MapBattleDocument("rom:/patch4/common/scenario/bmap/test.bai", bytes);
        var randomizer = new MapBattleDeploymentRandomizer(new MapBattleFormat());

        var positions = Enumerable.Range(0, 12).Select(seed =>
        {
            var result = randomizer.Transform(source, seed, true, false, selectionPercentage: 100);
            Assert.Equal((byte)4, result.Bytes[npc + MapBattleFormat.UnitPositionXOffset]);
            return (X: result.Bytes[ally + MapBattleFormat.UnitPositionXOffset], Y: result.Bytes[ally + MapBattleFormat.UnitPositionYOffset]);
        }).ToArray();
        Assert.All(positions, position => Assert.InRange(position.X + position.Y, 1, 8));
        Assert.DoesNotContain(positions, position => position.Y == 0 && position.X is 1 or 2 or 4);
    }

    [Fact]
    public void MapExtraEnemyRandomizer_ClonesOnlyUnnamedTemplatesAndExpandsAFullArea()
    {
        var bytes = new byte[13_224];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 4_400);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20), 8_800);
        ushort[] characterIds = [71, 300];
        for (var slot = 0; slot < characterIds.Length; slot++)
        {
            var offset = MapBattleFormat.HeaderLength + slot * MapBattleFormat.UnitRecordLength;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), characterIds[slot]);
            bytes[offset + MapBattleFormat.UnitAllegianceOffset] = 1;
            bytes[offset + MapBattleFormat.UnitAiTypeOffset] = 3;
            bytes[offset + MapBattleFormat.UnitPositionXOffset] = 10;
            bytes[offset + MapBattleFormat.UnitPositionYOffset] = 10;
            bytes[offset + 30] = 1;
        }
        var format = new MapBattleFormat();
        var source = new MapBattleDocument("rom:/patch4/common/scenario/bmap/test.bai", bytes);
        var result = new MapBattleExtraEnemyRandomizer(format).Transform(source, 42, 100, 100);
        var added = format.ReadUnits(result).Skip(2).ToArray();
        Assert.Equal(2, added.Length);
        Assert.All(added, unit =>
        {
            Assert.Equal((ushort)300, unit.CharacterId);
            Assert.NotEqual(((byte)10, (byte)10), (unit.PositionX, unit.PositionY));
            Assert.Equal((byte)0, result.Bytes[unit.Offset + 30]);
        });
        Assert.NotEqual((added[0].PositionX, added[0].PositionY), (added[1].PositionX, added[1].PositionY));
        Assert.Equal(MapBattleFormat.HeaderLength + 2 * MapBattleFormat.UnitRecordLength, added[0].Offset);
    }

    [Fact]
    public void MapClassRandomizer_GroupsRepeatedSourceClassesIntoOneReplacement()
    {
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 0; index < ClassDataLayout.ClassRecordCount; index++)
        {
            classBytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = 1;
            classBytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        }
        var mapBytes = new byte[13_224];
        BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(12), 0);
        BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(16), 4_400);
        BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(20), 8_800);
        foreach (var slot in new[] { 0, 1 })
        {
            var offset = MapBattleFormat.HeaderLength + slot * MapBattleFormat.UnitRecordLength;
            BinaryPrimitives.WriteUInt16LittleEndian(mapBytes.AsSpan(offset), (ushort)(slot + 1));
            mapBytes[offset + MapBattleFormat.UnitAllegianceOffset] = 0;
            mapBytes[offset + 4] = 1;
        }

        var result = new MapBattleClassRandomizer(new MapBattleFormat(), new ClassDataFormat()).Transform(new MapBattleDocument("rom:/patch4/common/scenario/bmap/grouped.bai", mapBytes), new ClassDataDocument(ClassDataDocument.ExpectedFileName, classBytes), 27, true, false);

        Assert.Equal(result.Bytes[MapBattleFormat.HeaderLength + 4], result.Bytes[MapBattleFormat.HeaderLength + MapBattleFormat.UnitRecordLength + 4]);
        Assert.InRange(result.Bytes[MapBattleFormat.HeaderLength + 4], (byte)1, (byte)100);
    }

    [Fact]
    public void MapAbilityRandomizer_UsesFixedSelectionRateAndCanSelectNone()
    {
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.TierOffset)] = 1;
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        var mapBytes = new byte[13_224];
        BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(12), 0); BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(16), 4_400); BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(20), 8_800);
        for (var slot = 0; slot < 3; slot++)
        {
            var offset = MapBattleFormat.HeaderLength + slot * MapBattleFormat.UnitRecordLength;
            BinaryPrimitives.WriteUInt16LittleEndian(mapBytes.AsSpan(offset), (ushort)(slot + 1));
            mapBytes[offset + MapBattleFormat.UnitAllegianceOffset] = 0; mapBytes[offset + 4] = 1;
            mapBytes[offset + 20] = (byte)(10 + slot);
        }
        var source = new MapBattleDocument("rom:/patch4/common/scenario/bmap/test.bai", mapBytes);
        var result = new MapBattleAbilityRandomizer(new MapBattleFormat(), new ClassDataFormat()).Transform(source, new(ClassDataDocument.ExpectedFileName, classBytes), 42, true, false, 0);

        for (var slot = 0; slot < 3; slot++)
            Assert.Equal((byte)0, result.Bytes[MapBattleFormat.HeaderLength + slot * MapBattleFormat.UnitRecordLength + 20]);
        Assert.Equal(10, MapBattleAbilityRandomizer.LegacyDefaultSelectionPercentage);
    }

    [Fact]
    public void MapAbilityRandomizer_GeneratesTierAppropriateBundlesForSelectedUnits()
    {
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.TierOffset)] = 3;
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        classBytes[ClassDataLayout.RecordPosition(0, 79)] = byte.MaxValue;
        classBytes[ClassDataLayout.RecordPosition(0, 80)] = byte.MaxValue;
        var mapBytes = new byte[13_224];
        BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(12), 0); BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(16), 4_400); BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(20), 8_800);
        var unit = MapBattleFormat.HeaderLength;
        BinaryPrimitives.WriteUInt16LittleEndian(mapBytes.AsSpan(unit), 1);
        mapBytes[unit + MapBattleFormat.UnitAllegianceOffset] = 0; mapBytes[unit + 4] = 1;
        Array.Fill(mapBytes, (byte)255, unit + 20, 5);

        var result = new MapBattleAbilityRandomizer(new MapBattleFormat(), new ClassDataFormat()).Transform(
            new("rom:/patch4/common/scenario/bmap/test.bai", mapBytes), new(ClassDataDocument.ExpectedFileName, classBytes), 42, true, false, 100);
        var abilities = result.Bytes.AsSpan(unit + 20, 5).ToArray();

        Assert.InRange(abilities.Count(value => value != 0), 3, 5);
        Assert.All(abilities.Where(value => value != 0), value => Assert.InRange(value, (byte)36, byte.MaxValue));
    }

    [Fact]
    public void MapAbilityRandomizer_IncludesTheClassWeaponTypeAbilityPool()
    {
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.TierOffset)] = 4;
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        classBytes[ClassDataLayout.RecordPosition(0, 79)] = 0;
        var mapBytes = new byte[13_224];
        BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(12), 0); BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(16), 4_400); BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(20), 8_800);
        var unit = MapBattleFormat.HeaderLength;
        BinaryPrimitives.WriteUInt16LittleEndian(mapBytes.AsSpan(unit), 1);
        mapBytes[unit + 4] = 1;
        var source = new MapBattleDocument("rom:/patch4/common/scenario/bmap/test.bai", mapBytes);
        var classes = new ClassDataDocument(ClassDataDocument.ExpectedFileName, classBytes);
        var swordOnly = new byte[] { 1, 2, 3, 4, 5, 41, 49, 57, 124, 180 };

        var producedSwordAbility = Enumerable.Range(1, 100).Any(seed => new MapBattleAbilityRandomizer(new MapBattleFormat(), new ClassDataFormat())
            .Transform(source, classes, seed, true, false, 100).Bytes.AsSpan(unit + 20, 5).ToArray().Any(swordOnly.Contains));

        Assert.True(producedSwordAbility);
    }

    [Fact]
    public void MapSpellRandomizer_GeneratesClassCompatibleLegacySpellSets()
    {
        var itemBytes = new byte[ItemDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(itemBytes, 16);
        WriteTableHeader(itemBytes, ItemDataLayout.SpellTableIndex, 13_512, ItemDataLayout.SpellTableOffset, ItemDataLayout.SpellRecordCount, ItemDataLayout.SpellRecordLength);
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.TierOffset)] = 3;
        classBytes[ClassDataLayout.RecordPosition(0, 79)] = 5;
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        var mapBytes = new byte[13_224];
        BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(12), 0); BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(16), 4_400); BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(20), 8_800);
        var ally = MapBattleFormat.HeaderLength;
        BinaryPrimitives.WriteUInt16LittleEndian(mapBytes.AsSpan(ally), 1);
        mapBytes[ally + 4] = 1; mapBytes[ally + 36] = 38;
        var enemy = MapBattleFormat.HeaderLength + MapBattleFormat.UnitTableLength;
        BinaryPrimitives.WriteUInt16LittleEndian(mapBytes.AsSpan(enemy), 2);
        mapBytes[enemy + 4] = 1; mapBytes[enemy + MapBattleFormat.UnitAllegianceOffset] = 1; mapBytes[enemy + 36] = 38;

        var result = new MapBattleSpellRandomizer(new MapBattleFormat(), new ClassDataFormat(), new ItemDataFormat()).Transform(
            new("rom:/patch4/common/scenario/bmap/test.bai", mapBytes), new(ClassDataDocument.ExpectedFileName, classBytes), new(ItemDataDocument.ExpectedFileName, itemBytes), 42, true, false);

        Assert.Contains(result.Bytes[ally + 36], new byte[] { 1, 2, 4, 5, 7, 8, 10, 12 });
        Assert.Contains(result.Bytes[ally + 37], new byte[] { 0, 1, 2, 4, 5, 7, 8, 10, 12 });
        Assert.Equal((byte)38, result.Bytes[enemy + 36]);
    }

    [Fact]
    public void MapHolderRandomizers_CanPopulateEmptyUnitsAndKeepSidesSeparate()
    {
        var bytes = new byte[13_224];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 4_400);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20), 8_800);
        for (var slot = 0; slot < 81; slot++)
        {
            var offset = MapBattleFormat.HeaderLength + slot * MapBattleFormat.UnitRecordLength;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), (ushort)(slot + 1));
            bytes[offset + 4] = 1;
            bytes[offset + MapBattleFormat.UnitAllegianceOffset] = slot == 80 ? (byte)0 : (byte)1;
            if (slot is >= 40 and < 80) continue;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset + 6), 17);
            bytes[offset + 36] = 38;
        }
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        classBytes[ClassDataLayout.RecordPosition(0, 80)] = 5;
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        var classes = new ClassDataDocument(ClassDataDocument.ExpectedFileName, classBytes);
        var items = new ItemDataDocument(ItemDataDocument.ExpectedFileName, CreateItemDataBytes());
        var source = new MapBattleDocument("rom:/patch4/common/scenario/bmap/test.bai", bytes);
        var format = new MapBattleFormat();
        var classFormat = new ClassDataFormat();
        var itemFormat = new ItemDataFormat();
        var weapons = new MapBattleInventoryRandomizer(format, classFormat)
            .Transform(source, classes, 42, default, new(Weapons: true, Equipment: false, Items: false, Drops: false, Holders: true));
        var spellRandomizer = new MapBattleSpellRandomizer(format, classFormat, itemFormat);
        Assert.Same(source, spellRandomizer.Transform(source, classes, items, 42, false, false, randomizeEnemyHolders: true));
        var spells = spellRandomizer.Transform(source, classes, items, 42, false, true, randomizeEnemyHolders: true);

        var units = format.ReadUnits(source);
        Assert.Contains(units.Skip(40).Take(40), unit => BinaryPrimitives.ReadUInt16LittleEndian(weapons.Bytes.AsSpan(unit.Offset + 6)) > 0);
        Assert.Contains(units.Take(40), unit => BinaryPrimitives.ReadUInt16LittleEndian(weapons.Bytes.AsSpan(unit.Offset + 6)) == 0);
        Assert.Contains(units.Skip(40).Take(40), unit => spells.Bytes[unit.Offset + 36] > 0);
        Assert.Contains(units.Take(40), unit => spells.Bytes[unit.Offset + 36] == 0);
        var ally = units[^1].Offset;
        Assert.Equal(bytes.AsSpan(ally, MapBattleFormat.UnitRecordLength).ToArray(), weapons.Bytes.AsSpan(ally, MapBattleFormat.UnitRecordLength).ToArray());
        Assert.Equal(bytes.AsSpan(ally, MapBattleFormat.UnitRecordLength).ToArray(), spells.Bytes.AsSpan(ally, MapBattleFormat.UnitRecordLength).ToArray());
    }

    [Fact]
    public void MapNonWeaponInventoryTransform_CanTargetOnlyAlliedEquipment()
    {
        var bytes = new byte[13_224];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), 0); BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 4_400); BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20), 8_800);
        void SetUnit(int route, int slot, ushort character, byte allegiance, ushort equipment, ushort item)
        {
            var offset = MapBattleFormat.HeaderLength + (route * MapBattleFormat.UnitTableLength) + (slot * MapBattleFormat.UnitRecordLength);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), character); bytes[offset + MapBattleFormat.UnitAllegianceOffset] = allegiance;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset + 6), equipment); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset + 8), item);
        }
        SetUnit(0, 0, 1, 0, 601, 1001); SetUnit(0, 1, 2, 0, 602, 1002); SetUnit(1, 0, 3, 1, 603, 1003);
        var document = new MapBattleDocument("rom:/patch4/common/scenario/bmap/test.bai", bytes);
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        foreach (var route in new[] { 0, 1 })
            for (var slot = 0; slot < 2; slot++) bytes[MapBattleFormat.HeaderLength + route * MapBattleFormat.UnitTableLength + slot * MapBattleFormat.UnitRecordLength + 4] = 1;
        var result = new MapBattleInventoryRandomizer(new MapBattleFormat(), new ClassDataFormat()).Transform(
            document, new(ClassDataDocument.ExpectedFileName, classBytes), 9,
            new(Weapons: false, Equipment: true, Items: false, Drops: false), default);
        var routeStart = MapBattleFormat.HeaderLength;
        Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(routeStart + 6)), (ushort)0, (ushort)643);
        Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(routeStart + MapBattleFormat.UnitRecordLength + 6)), (ushort)0, (ushort)643);
        Assert.Contains((ushort)1001, Enumerable.Range(1, 5).Select(slot => BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(routeStart + 6 + 2 * slot))));
        Assert.Contains((ushort)1002, Enumerable.Range(1, 5).Select(slot => BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(routeStart + MapBattleFormat.UnitRecordLength + 6 + 2 * slot))));
        var enemyStart = MapBattleFormat.HeaderLength + MapBattleFormat.UnitTableLength;
        Assert.Equal((ushort)603, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(enemyStart + 6)));
        Assert.Equal((ushort)1003, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(enemyStart + 8)));
    }

    [Fact]
    public void MapWeaponRandomizer_PermutesOnlyTheSelectedSideAndWeaponType()
    {
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        classBytes[ClassDataLayout.RecordPosition(0, 79)] = 3;
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        var mapBytes = new byte[13_224];
        BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(12), 0); BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(16), 4_400); BinaryPrimitives.WriteInt32LittleEndian(mapBytes.AsSpan(20), 8_800);
        void SetUnit(int route, int slot, ushort character, byte allegiance, ushort weapon)
        {
            var offset = MapBattleFormat.HeaderLength + route * MapBattleFormat.UnitTableLength + slot * MapBattleFormat.UnitRecordLength;
            BinaryPrimitives.WriteUInt16LittleEndian(mapBytes.AsSpan(offset), character); mapBytes[offset + 4] = 1; mapBytes[offset + MapBattleFormat.UnitAllegianceOffset] = allegiance;
            BinaryPrimitives.WriteUInt16LittleEndian(mapBytes.AsSpan(offset + 6), weapon);
        }
        SetUnit(0, 0, 1, 0, 11); SetUnit(0, 1, 2, 0, 12); SetUnit(1, 0, 3, 1, 13);

        var result = new MapBattleInventoryRandomizer(new MapBattleFormat(), new ClassDataFormat()).Transform(
            new("rom:/patch4/common/scenario/bmap/test.bai", mapBytes), new(ClassDataDocument.ExpectedFileName, classBytes), 42,
            new(Weapons: true, Equipment: false, Items: false, Drops: false), default);

        var first = MapBattleFormat.HeaderLength;
        Assert.All(new[]
        {
            BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(first + 6)),
            BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(first + MapBattleFormat.UnitRecordLength + 6))
        }, id => Assert.Contains(id, new ushort[] { 35, 40, 147, 152, 36, 55, 148, 167 }));
        var enemy = MapBattleFormat.HeaderLength + MapBattleFormat.UnitTableLength;
        Assert.Equal((ushort)13, BinaryPrimitives.ReadUInt16LittleEndian(result.Bytes.AsSpan(enemy + 6)));
    }

    [Fact]
    public void MapBattalionRandomizer_UsesValidatedGlobalBattalionIdsAndKeepsSidesSeparate()
    {
        var bytes = new byte[13_224];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), 0); BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 4_400); BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20), 8_800);
        void SetUnit(int route, int slot, ushort character, byte allegiance, byte hasBattalion, byte battalionId, byte strength)
        {
            var offset = MapBattleFormat.HeaderLength + route * MapBattleFormat.UnitTableLength + slot * MapBattleFormat.UnitRecordLength;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), character); bytes[offset + MapBattleFormat.UnitAllegianceOffset] = allegiance;
            bytes[offset + 32] = hasBattalion; bytes[offset + 34] = battalionId; bytes[offset + 35] = strength;
        }
        SetUnit(0, 0, 1, 0, 1, 42, 5); SetUnit(0, 1, 2, 0, 0, 0, 0); SetUnit(1, 0, 3, 1, 1, 77, 4);
        var document = new MapBattleDocument("rom:/patch4/common/scenario/bmap/test.bai", bytes);
        var itemBytes = new byte[ItemDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(itemBytes, 16);
        WriteTableHeader(itemBytes, ItemDataLayout.BattalionTableIndex, ItemDataLayout.BattalionTableOffset - 64, 64 + ItemDataLayout.BattalionRecordCount * ItemDataLayout.BattalionRecordLength, ItemDataLayout.BattalionRecordCount, ItemDataLayout.BattalionRecordLength);
        foreach (var index in new[] { 4, 41, 76 }) itemBytes[ItemDataLayout.BattalionPosition(index, 6)] = 10;
        var items = new ItemDataDocument(ItemDataDocument.ExpectedFileName, itemBytes);
        var classBytes = new byte[ClassDataDocument.ExpectedLength];
        classBytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        foreach (var route in new[] { 0, 1 })
            for (var slot = 0; slot < 2; slot++) bytes[MapBattleFormat.HeaderLength + route * MapBattleFormat.UnitTableLength + slot * MapBattleFormat.UnitRecordLength + 4] = 1;
        var output = new MapBattleBattalionRandomizer(new MapBattleFormat(), new ItemDataFormat(), new ClassDataFormat()).Transform(document, new(ClassDataDocument.ExpectedFileName, classBytes), items, 18, true, false);
        var first = MapBattleFormat.HeaderLength; var second = first + MapBattleFormat.UnitRecordLength; var enemy = MapBattleFormat.HeaderLength + MapBattleFormat.UnitTableLength;
        Assert.Equal((byte)1, output.Bytes[first + 32]);
        Assert.InRange(output.Bytes[first + 34], (byte)1, (byte)200);
        Assert.Equal((byte)5, output.Bytes[first + 35]);
        Assert.Equal((byte)0, output.Bytes[second + 32]);
        Assert.Equal((byte)1, output.Bytes[enemy + 32]); Assert.Equal((byte)77, output.Bytes[enemy + 34]); Assert.Equal((byte)4, output.Bytes[enemy + 35]);
    }

    [Fact]
    public void MapChestRewardRandomizer_UsesLegacyPoolsWithinTheOriginalItemCategory()
    {
        var bytes = new byte[13_248];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), 0); BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 4_408); BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20), 8_816);
        bytes[7] = 1; bytes[8] = 1; bytes[9] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4_424), 11);      // weapon: general ID 10
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8_832), 601);     // equipment: general ID 600
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(13_240), 1_001);  // item: general ID 1000
        var output = new MapChestRewardRandomizer(new MapBattleFormat()).Transform(new MapBattleDocument("rom:/patch4/common/scenario/bmap/test.bai", bytes), 5);
        Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(4_424)), (ushort)12, (ushort)201);
        Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(8_832)), (ushort)601, (ushort)643);
        Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(output.Bytes.AsSpan(13_240)), (ushort)1001, (ushort)1162);
    }

    [Fact]
    public void MapChestRewardRandomizer_CanUseTheFixedLegacyCrossCategoryRate()
    {
        var bytes = new byte[13_248];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), 0); BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 4_408); BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20), 8_816);
        bytes[7] = 1; BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4_424), 11);
        var source = new MapBattleDocument("rom:/patch4/common/scenario/bmap/test.bai", bytes);
        var randomizer = new MapChestRewardRandomizer(new MapBattleFormat());
        var changedCategory = Enumerable.Range(1, 100).Any(seed => BinaryPrimitives.ReadUInt16LittleEndian(randomizer.Transform(source, seed, true).Bytes.AsSpan(4_424)) >= 601);
        Assert.True(changedCategory);
    }

    [Fact]
    public void RandomizationEnabled_RecognizesEveryPersistedSetting()
    {
        Assert.False(RandomizerProfile.Default.Settings.RandomizationEnabled);
        Assert.True(RandomizerProfile.Default.Settings with { RandomizeAlliedMapEquipment = true } is { RandomizationEnabled: true });
        Assert.True(RandomizerProfile.Default.Settings with { RandomizeFishingEvents = true } is { RandomizationEnabled: true });
        Assert.True(RandomizerProfile.Default.Settings with { RandomizeQuestCurrencyRewards = true } is { RandomizationEnabled: true });
    }

    [Fact]
    public async Task BgmRandomizer_ExportsAnIndexedSoundBankAndPreservesNonLoopingAndSilentTracks()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-bgm-");
        try
        {
            var romfs = root.FullName;
            await File.WriteAllBytesAsync(Path.Combine(romfs, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(romfs, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(romfs);

            const int trackTable = 0x50;
            const int trackSize = 0x60;
            const int trackCount = 7;
            const int nonLoopingTrack = 1;
            const int firstSilentTrack = 5;
            var bank = new byte[trackTable + trackSize * trackCount];
            "KTSR"u8.CopyTo(bank);
            WriteWord(bank, 4, 0x1A487B77);
            WriteWord(bank, 0x18, (uint)bank.Length);
            WriteWord(bank, 0x1C, (uint)bank.Length);
            WriteWord(bank, 0x40, 0xA8DB7261);
            WriteWord(bank, 0x44, 0x10);
            for (var track = 0; track < trackCount; track++)
            {
                var record = trackTable + track * trackSize;
                WriteWord(bank, record, 0x70CBCCC5);
                WriteWord(bank, record + 4, trackSize);
                WriteWord(bank, record + 8, track switch { 5 => 0xA8EC87B5, 6 => 0x0EF2BAC0, _ => (uint)(101 + track) });
                WriteWord(bank, record + 0x30, (uint)(300 + track));
                WriteWord(bank, record + 0x2C, 2);
                WriteWord(bank, record + 0x38, 48000);
                WriteWord(bank, record + 0x3C, (uint)(10000 + 1000 * track));
                WriteWord(bank, record + 0x44, track == nonLoopingTrack ? uint.MaxValue : (uint)(80 * track));
                WriteWord(bank, record + 0x54, (uint)(128 + 20000 * track));
                WriteWord(bank, record + 0x58, (uint)(2000 + 100 * track));
            }

            using var chunk = new MemoryStream();
            using (var compressor = new System.IO.Compression.ZLibStream(chunk, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
                compressor.Write(bank);
            var zlib = chunk.ToArray();
            var packed = new byte[(0x84 + zlib.Length + 127) & ~127];
            WriteWord(packed, 0, 0x10000);
            WriteWord(packed, 4, 1);
            WriteWord(packed, 8, (uint)bank.Length);
            WriteWord(packed, 12, (uint)(zlib.Length + 4));
            WriteWord(packed, 0x80, (uint)zlib.Length);
            zlib.CopyTo(packed, 0x84);
            await File.WriteAllBytesAsync(Path.Combine(romfs, "DATA1.bin"), packed);
            var descriptor = new GameFileCatalog().Get(GameFileId.BgmSoundBank);
            var data0Path = Path.Combine(romfs, "DATA0.bin");
            var data0 = await File.ReadAllBytesAsync(data0Path);
            var entry = (int)descriptor.Data0Index * Data0Format.EntryLength;
            Array.Resize(ref data0, entry + Data0Format.EntryLength);
            BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(entry + 8), (ulong)bank.Length);
            BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(entry + 16), (ulong)packed.Length);
            BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(entry + 24), 1);
            await File.WriteAllBytesAsync(data0Path, data0);

            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(romfs);
            var profile = RandomizerProfile.Default with { Seed = 29, Settings = RandomizerProfile.Default.Settings with { RandomizeBattleMusic = true } };
            var result = await service.ExportGeneratedModAsync(workspace, Path.Combine(romfs, "out"), profile);
            var modRomfs = Path.Combine(result.OutputDirectory, "romfs");
            var patch = Path.Combine(modRomfs, "patch4");
            var info0 = new PatchInfoFormat().ReadReplacementEntries(await File.ReadAllBytesAsync(Path.Combine(patch, "INFO0.bin")));
            var replacement = Assert.Single(info0, row => row.Data0EntryIndex == descriptor.Data0Index);
            var outputBytes = await File.ReadAllBytesAsync(Path.Combine(patch, descriptor.ExpectedPatchPath));
            Assert.Equal(bank.Length, replacement.UncompressedSize);
            Assert.Equal(outputBytes.Length, replacement.StoredSize);
            Assert.Equal(1UL, replacement.CompressionFlag);
            Assert.Equal(0, outputBytes.Length % 128);
            Assert.DoesNotContain(result.WrittenFiles, path => path.EndsWith(".ktsl2stbin", StringComparison.OrdinalIgnoreCase));

            var output = BgmSoundBankFormat.Decode(outputBytes);
            Assert.False(bank.SequenceEqual(output));
            Assert.Equal(output, new BgmRandomizer().Transform(bank, 29));
            Assert.Equal(bank[..trackTable], output[..trackTable]);
            var donors = new List<int>();
            for (var track = 0; track < trackCount; track++)
            {
                var record = trackTable + track * trackSize;
                if (track == nonLoopingTrack || track >= firstSilentTrack)
                {
                    Assert.Equal(bank[record..(record + trackSize)], output[record..(record + trackSize)]);
                    continue;
                }

                var donor = (int)(ReadWord(output, record + 0x54) - 128) / 20000;
                donors.Add(donor);
                var donorRecord = trackTable + donor * trackSize;
                Assert.Equal(ReadWord(bank, record + 8), ReadWord(output, record + 8));
                Assert.Equal(ReadWord(bank, record + 0x30), ReadWord(output, record + 0x30));
                Assert.Equal(ReadWord(bank, donorRecord + 0x3C), ReadWord(output, record + 0x3C));
                Assert.Equal(ReadWord(bank, donorRecord + 0x44), ReadWord(output, record + 0x44));
                Assert.Equal(ReadWord(bank, donorRecord + 0x58), ReadWord(output, record + 0x58));
            }
            Assert.Equal(new[] { 0, 2, 3, 4 }, donors.Order());
        }
        finally { root.Delete(recursive: true); }

        static void WriteWord(byte[] bytes, int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), value);
        static uint ReadWord(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
    }

    [Fact]
    public void RemoveClassGenderRestrictions_ChangesOnlyCertificationGenderFields()
    {
        var bytes = Enumerable.Range(0, ClassDataDocument.ExpectedLength).Select(index => (byte)(index % 251)).ToArray();
        var profile = RandomizerProfile.Default with
        {
            Settings = RandomizerProfile.Default.Settings with { RemoveClassGenderRestrictions = true }
        };
        var transformed = new ClassGenderRestrictionRemover().Transform(new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes), profile);

        for (var index = 0; index < bytes.Length; index++)
        {
            var isGenderField = Enumerable.Range(0, ClassDataLayout.ClassRecordCount)
                .Select(classIndex => ClassDataLayout.CertificationPosition(classIndex, 3))
                .Contains(index);
            Assert.Equal(isGenderField ? (byte)2 : bytes[index], transformed.Bytes[index]);
        }
    }

    [Fact]
    public void RemoveClassWeaponRestrictions_EnablesBrawlingAndMagicAndSynchronizesMovementFlags()
    {
        var bytes = Enumerable.Range(0, ClassDataDocument.ExpectedLength).Select(index => (byte)(index % 251)).ToArray();
        var profile = RandomizerProfile.Default with
        {
            Settings = RandomizerProfile.Default.Settings with { RemoveClassWeaponRestrictions = true }
        };

        var transformed = new ClassWeaponRestrictionRemover().Transform(new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes), profile);
        var requiredFlags = (byte)(ClassDataLayout.BrawlingClassPropertyFlag | ClassDataLayout.MagicClassPropertyFlag);

        var expected = (byte[])bytes.Clone();
        for (var classIndex = 0; classIndex < ClassDataLayout.ClassRecordCount; classIndex++)
        {
            var position = ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.ClassPropertiesOffset);
            var typing = bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.TypingOffset)];
            var movementFlags = (typing & ClassDataLayout.FlyingTypingFlag) != 0 ? 5
                : (typing & ClassDataLayout.CavalryTypingFlag) != 0 ? 1 : 0;
            expected[position] = (byte)((expected[position] & ~5) | movementFlags | requiredFlags);
        }
        Assert.Equal(expected, transformed.Bytes);
    }

    [Fact]
    public void ClassCertificationRequirementTransform_MatchesWeaponAndMovementSkills()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(1, ClassDataLayout.TierOffset)] = 2;
        bytes[ClassDataLayout.RecordPosition(1, 79)] = 7; // Dark magic uses Reason.
        bytes[ClassDataLayout.RecordPosition(1, 80)] = 2;
        bytes[ClassDataLayout.RecordPosition(1, 81)] = 1 << 3;
        bytes[ClassDataLayout.CertificationPosition(1, 1)] = 77;
        bytes[ClassDataLayout.CertificationPosition(1, 4)] = 99;
        foreach (var tier in new byte[] { 0, 5, 6 })
        {
            var index = tier + 2;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = tier;
            bytes[ClassDataLayout.CertificationPosition(index, 4)] = 99;
        }
        var profile = RandomizerProfile.Default with { Seed = 19, Settings = RandomizerProfile.Default.Settings with { RandomizeClassCertificationRequirements = true } };
        var result = new ClassCertificationRequirementRandomizer(new ClassDataFormat()).Transform(new(ClassDataDocument.ExpectedFileName, bytes), profile);
        Assert.Equal(new byte[] { 0, 0, 4, 0, 0, 4, 0, 0, 0, 0, 2 },
            result.Bytes.AsSpan(ClassDataLayout.CertificationPosition(1, 4), 11).ToArray());
        Assert.Equal((byte)77, result.Bytes[ClassDataLayout.CertificationPosition(1, 1)]);
        Assert.All(new[] { 2, 7, 8 }, index => Assert.Equal((byte)99, result.Bytes[ClassDataLayout.CertificationPosition(index, 4)]));
    }

    [Fact]
    public void ClassCertificationRollsUseTheSamePlannedProficienciesWithOrWithoutWritingThem()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 0; index < 24; index++)
        {
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = (byte)(index % 2 == 0 ? 1 : 4);
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.PrimaryWeaponTypeOffset)] = 1;
        }
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var format = new ClassDataFormat();
        var certification = new ClassCertificationRequirementRandomizer(format);
        var profile = RandomizerProfile.Default with
        {
            Seed = 42,
            Settings = RandomizerProfile.Default.Settings with { RandomizeClassCertificationRequirements = true }
        };
        var bothProfile = profile with { Settings = profile.Settings with { RandomizeClassProficiencies = true } };
        var proficiencies = new ClassProficiencyRandomizer(format);
        var certificationOnly = certification.Transform(source, profile);
        var combined = certification.Transform(proficiencies.Transform(source, bothProfile), bothProfile);
        Assert.Equal(proficiencies.Transform(certificationOnly, bothProfile).Bytes, combined.Bytes);
        var extraRequirementCount = 0;
        foreach (var record in format.DescribeCertifications(combined).Take(24))
        {
            var firstProficiency = ClassDataLayout.RecordPosition(record.ClassIndex, ClassDataLayout.ProficiencyOffset);
            for (var skill = 0; skill < ClassDataLayout.ProficiencyCount; skill++)
            {
                if (record.RequiredRanks[skill] == 0) continue;
                Assert.NotEqual((byte)0, combined.Bytes[firstProficiency + skill]);
                if (skill != 1) extraRequirementCount++;
            }
        }
        Assert.True(extraRequirementCount > 0);
    }

    [Fact]
    public void ClassCertificationItemTransform_RollsTheLegacySealAlternatives()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var classIndex = 0; classIndex < 4; classIndex++)
        {
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.TierOffset)] = (byte)(classIndex + 1);
            bytes[ClassDataLayout.CertificationPosition(classIndex, 1)] = (byte)(classIndex + 10);
        }
        var profile = RandomizerProfile.Default with { Seed = 29, Settings = RandomizerProfile.Default.Settings with { RandomizeClassCertificationItems = true } };
        var transformed = new ClassCertificationItemRandomizer(new ClassDataFormat()).Transform(new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes), profile);

        Assert.Equal((byte)10, transformed.Bytes[ClassDataLayout.CertificationPosition(0, 1)]);
        Assert.Contains(transformed.Bytes[ClassDataLayout.CertificationPosition(1, 1)], new byte[] { 3, 157 });
        Assert.Contains(transformed.Bytes[ClassDataLayout.CertificationPosition(2, 1)], new byte[] { 4, 157, 159 });
        Assert.Equal((byte)13, transformed.Bytes[ClassDataLayout.CertificationPosition(3, 1)]);
        for (var index = 0; index < bytes.Length; index++)
        {
            var isItem = Enumerable.Range(0, 4).Select(classIndex => ClassDataLayout.CertificationPosition(classIndex, 1)).Contains(index);
            if (!isItem) Assert.Equal(bytes[index], transformed.Bytes[index]);
        }
    }

    [Fact]
    public void ClassCertificationItemTransform_UsesObtainableItemIndicesWhenNonSealsAreAllowed()
    {
        var bytes = Enumerable.Repeat(byte.MaxValue, ClassDataDocument.ExpectedLength).ToArray();
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var profile = RandomizerProfile.Default with
        {
            Seed = 29,
            Settings = RandomizerProfile.Default.Settings with { RandomizeClassCertificationItems = true, AllowNonSealCertificationItems = true }
        };
        var randomizer = new ClassCertificationItemRandomizer(new ClassDataFormat());
        var result = randomizer.Transform(source, profile);
        var costs = Enumerable.Range(0, ClassDataLayout.ClassRecordCount)
            .Select(index => result.Bytes[ClassDataLayout.CertificationPosition(index, 1)]).ToArray();
        Assert.All(costs, cost => Assert.InRange(cost, (byte)0, (byte)161));
        Assert.Contains(costs, cost => cost is 0 or 1 or 2 or 6 or 7 or 8 or 9);
        Assert.Equal((byte)255, result.Bytes[ClassDataLayout.CertificationPosition(0, 2)]);
        Assert.Same(source, randomizer.Transform(source, profile with { Settings = profile.Settings with { RandomizeClassCertificationItems = false } }));
    }

    [Fact]
    public void ClassAbilityTransform_GeneratesOnlyOrdinaryAbilities()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var classIndex = 0; classIndex < 4; classIndex++)
        {
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.TierOffset)] = 3;
            bytes[ClassDataLayout.ClassAbilityPosition(classIndex, 0)] = (byte)(10 + classIndex);
            bytes[ClassDataLayout.ClassAbilityPosition(classIndex, 1)] = (byte)(20 + classIndex);
            bytes[ClassDataLayout.ClassAbilityPosition(classIndex, 2)] = (byte)(30 + classIndex);
            bytes[ClassDataLayout.ClassAbilityPosition(classIndex, 3)] = (byte)(40 + classIndex);
            bytes[ClassDataLayout.ClassAbilityPosition(classIndex, 4)] = (byte)(50 + classIndex);
        }
        var profile = RandomizerProfile.Default with { Seed = 31, Settings = RandomizerProfile.Default.Settings with { RandomizeClassAbilities = true } };
        var transformed = new ClassAbilityRandomizer(new ClassDataFormat()).Transform(new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes), profile);

        Assert.Equal(new byte[] { 10, 11, 12, 13 }, Enumerable.Range(0, 4).Select(index => transformed.Bytes[ClassDataLayout.ClassAbilityPosition(index, 0)]).ToArray());
        Assert.Equal(new byte[] { 20, 21, 22, 23 }, Enumerable.Range(0, 4).Select(index => transformed.Bytes[ClassDataLayout.ClassAbilityPosition(index, 1)]).ToArray());
        Assert.All(Enumerable.Range(0, 4), index =>
        {
            var abilities = transformed.Bytes.AsSpan(ClassDataLayout.ClassAbilityPosition(index, 2), 3).ToArray();
            Assert.InRange(abilities.Count(value => value != byte.MaxValue), 2, 3);
        });
    }

    [Fact]
    public void ClassAbilityTransform_GeneratesMasteryFieldsIndependently()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var classIndex = 0; classIndex < 4; classIndex++)
        {
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.TierOffset)] = 1;
            for (var offset = 0; offset < ClassDataLayout.ClassAbilityRecordLength; offset++) bytes[ClassDataLayout.ClassAbilityPosition(classIndex, offset)] = (byte)(10 + (offset * 10) + classIndex);
        }

        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var abilityOnly = RandomizerProfile.Default with { Seed = 43, Settings = RandomizerProfile.Default.Settings with { RandomizeClassMasteryAbilities = true } };
        var combatArtOnly = RandomizerProfile.Default with { Seed = 47, Settings = RandomizerProfile.Default.Settings with { RandomizeClassMasteryCombatArts = true } };
        var randomizer = new ClassAbilityRandomizer(new ClassDataFormat());
        var masteryAbilities = randomizer.Transform(source, abilityOnly);
        var masteryCombatArts = randomizer.Transform(source, combatArtOnly);

        Assert.All(Enumerable.Range(0, 4), index =>
        {
            Assert.InRange(masteryAbilities.Bytes[ClassDataLayout.ClassAbilityPosition(index, 0)], (byte)35, (byte)251);
            Assert.Contains(masteryCombatArts.Bytes[ClassDataLayout.ClassAbilityPosition(index, 1)],
                new byte[] { 255, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 40, 50, 51, 52, 53, 54, 55, 56, 57, 65, 66, 68, 70, 75, 76, 77 });
        });
        for (var classIndex = 0; classIndex < 4; classIndex++)
        for (var offset = 0; offset < ClassDataLayout.ClassAbilityRecordLength; offset++)
        {
            if (offset != 0) Assert.Equal(bytes[ClassDataLayout.ClassAbilityPosition(classIndex, offset)], masteryAbilities.Bytes[ClassDataLayout.ClassAbilityPosition(classIndex, offset)]);
            if (offset != 1) Assert.Equal(bytes[ClassDataLayout.ClassAbilityPosition(classIndex, offset)], masteryCombatArts.Bytes[ClassDataLayout.ClassAbilityPosition(classIndex, offset)]);
        }
    }

    [Fact]
    public void ClassAbilityTransform_RollsSecondarySlotByTierForOriginalWeaponTypes()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 0; index < 4; index++)
        {
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = new byte[] { 2, 3, 4, 3 }[index];
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.PrimaryWeaponTypeOffset)] = 7;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.SecondaryWeaponTypeOffset)] = index == 3 ? (byte)0 : (byte)1;
        }
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var randomizer = new ClassAbilityRandomizer(new ClassDataFormat());
        var settings = RandomizerProfile.Default.Settings with { RandomizeClassMasteryCombatArts = true };
        var artCounts = new int[4];
        for (var seed = 0; seed < 600; seed++)
        {
            var result = randomizer.Transform(source, RandomizerProfile.Default with { Seed = seed, Settings = settings });
            for (var index = 0; index < artCounts.Length; index++)
                if (result.Bytes[ClassDataLayout.ClassAbilityPosition(index, 1)] != byte.MaxValue)
                    artCounts[index]++;
        }
        Assert.Equal(0, artCounts[0]);
        Assert.InRange(artCounts[1], 20, 65);
        Assert.InRange(artCounts[2], 75, 130);
        Assert.InRange(artCounts[3], 20, 65);
    }

    [Fact]
    public void DefaultEquippedAbilityTransform_GeneratesAndMirrorsTheLegacySet()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var classIndex = 0; classIndex < 4; classIndex++)
        {
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.TierOffset)] = 3;
            bytes[ClassDataLayout.RecordPosition(classIndex, 98)] = (byte)(40 + classIndex);
        }
        var profile = RandomizerProfile.Default with { Seed = 37, Settings = RandomizerProfile.Default.Settings with { RandomizeClassDefaultEquippedAbilities = true } };
        var transformed = new ClassDefaultEquippedAbilityRandomizer(new ClassDataFormat()).Transform(new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes), profile);

        Assert.All(Enumerable.Range(0, 4), index =>
        {
            var abilities = transformed.Bytes.AsSpan(ClassDataLayout.RecordPosition(index, 98), 5).ToArray();
            Assert.InRange(abilities.Count(value => value != byte.MaxValue), 2, 4);
            foreach (var offset in new[] { 103, 108, 113 })
                Assert.Equal(abilities, transformed.Bytes.AsSpan(ClassDataLayout.RecordPosition(index, offset), 5).ToArray());
        });
        Assert.Equal((byte)255, transformed.Bytes[ClassDataLayout.RecordPosition(4, 98)]);
    }

    [Fact]
    public void OrdinaryAndDefaultEquippedAbilityCountsCanRollIndependently()
    {
        const int hero = 18;
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.RecordPosition(hero, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(hero, ClassDataLayout.TierOffset)] = 3;
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var format = new ClassDataFormat();
        var profile = RandomizerProfile.Default with
        {
            Seed = 4,
            Settings = RandomizerProfile.Default.Settings with
            {
                RandomizeClassAbilities = true,
                RandomizeClassDefaultEquippedAbilities = true,
                ClassOrdinaryAbilityTiers = ClassTiers.Advanced,
                ClassDefaultEquippedAbilityTiers = ClassTiers.Advanced
            }
        };
        var ordinary = new ClassAbilityRandomizer(format).Transform(source, profile);
        var combined = new ClassDefaultEquippedAbilityRandomizer(format).Transform(ordinary, profile);

        Assert.Equal(3, combined.Bytes.AsSpan(ClassDataLayout.ClassAbilityPosition(hero, 2), 3)
            .ToArray().Count(ability => ability != byte.MaxValue));
        Assert.Equal(4, combined.Bytes.AsSpan(ClassDataLayout.RecordPosition(hero, ClassDataLayout.DefaultEquippedAbilityOffsets[0]),
            ClassDataLayout.DefaultEquippedAbilityCount).ToArray().Count(ability => ability != byte.MaxValue));
    }

    [Fact]
    public void ClassMountBoostTransform_RollsLegacyMountedStatsAndMovement()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var classIndex = 0; classIndex < 4; classIndex++)
        {
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.TierOffset)] = 2;
            bytes[ClassDataLayout.RecordPosition(classIndex, 48)] = (byte)(50 + classIndex);
        }
        bytes[ClassDataLayout.RecordPosition(4, ClassDataLayout.MonsterDataIndexOffset)] = 1;
        bytes[ClassDataLayout.RecordPosition(4, 48)] = 99;
        var profile = RandomizerProfile.Default with { Seed = 41, Settings = RandomizerProfile.Default.Settings with { RandomizeClassMountBoosts = true } };
        var transformed = new ClassMountBoostRandomizer(new ClassDataFormat()).Transform(new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes), profile);

        Assert.All(Enumerable.Range(0, 4), index =>
        {
            var stats = ClassDataLayout.MountBoostOffsets.Take(8).Select(offset =>
                unchecked((sbyte)transformed.Bytes[ClassDataLayout.RecordPosition(index, offset)])).ToArray();
            Assert.InRange(stats.Count(value => value > 0), 0, 1);
            Assert.InRange(stats.Count(value => value < 0), 0, 1);
            Assert.All(stats, value => Assert.True(value is -2 or 0 or 2 or 3));
            Assert.Equal((byte)2, transformed.Bytes[ClassDataLayout.RecordPosition(index, 55)]);
        });
        Assert.Equal((byte)99, transformed.Bytes[ClassDataLayout.RecordPosition(4, 48)]);
    }

    [Fact]
    public void ClassDefaultSpellTransform_GeneratesOffensivePairsFromFinalWeaponTypes()
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        bytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
        bytes[ClassDataLayout.RecordPosition(0, ClassDataLayout.TierOffset)] = 2;
        bytes[ClassDataLayout.RecordPosition(0, 79)] = 6;
        bytes[ClassDataLayout.RecordPosition(0, 80)] = 7;
        var profile = RandomizerProfile.Default with { Seed = 43, Settings = RandomizerProfile.Default.Settings with { RandomizeClassWeaponTypes = true, RemoveClassWeaponRestrictions = true } };
        var result = new ClassDefaultSpellRandomizer(new ClassDataFormat()).Transform(new(ClassDataDocument.ExpectedFileName, bytes), profile);
        Assert.Contains(result.Bytes[ClassDataLayout.RecordPosition(0, 83)], new byte[] { 14, 15, 16, 17, 18, 19 });
        Assert.Contains(result.Bytes[ClassDataLayout.RecordPosition(0, 84)], new byte[] { 28, 29 });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ClassDefaultSpellTransform_RequiresBothWeaponOptions(bool randomizeTypes, bool removeRestrictions)
    {
        var bytes = new byte[ClassDataDocument.ExpectedLength];
        for (var index = 0; index < 2; index++)
        {
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)] = 1;
            bytes[ClassDataLayout.RecordPosition(index, 79)] = (byte)index;
            bytes[ClassDataLayout.RecordPosition(index, 83)] = (byte)(10 + index);
        }
        var profile = RandomizerProfile.Default with { Seed = 83, Settings = RandomizerProfile.Default.Settings with { RandomizeClassWeaponTypes = randomizeTypes, RemoveClassWeaponRestrictions = removeRestrictions } };
        var source = new ClassDataDocument(ClassDataDocument.ExpectedFileName, bytes);
        var result = new ClassDefaultSpellRandomizer(new ClassDataFormat()).Transform(source, profile);
        if (!randomizeTypes || !removeRestrictions)
        {
            Assert.Same(source, result);
            return;
        }
        Assert.Equal((byte)38, result.Bytes[ClassDataLayout.RecordPosition(0, 83)]);
        Assert.Equal((byte)38, result.Bytes[ClassDataLayout.RecordPosition(1, 83)]);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(31)]
    public async Task ExportAsync_DrawsAlliedOutfitPalettesFromDistinctIdsWithReplacement(int blueCount)
    {
        var root = Directory.CreateTempSubdirectory("fe3h-outfit-colors-");
        try
        {
            var input = root.FullName;
            var sourcePath = Path.Combine(input, PersonDataDocument.ExpectedFileName);
            var bytes = new byte[PersonDataDocument.ExpectedLength];
            var palettePositions = Enumerable.Range(0, 45).Where(row => row != 42)
                .Select(row => 0x1A6B6 + row * 0x22).ToArray();
            for (var index = 0; index < palettePositions.Length; index++)
                bytes[palettePositions[index]] = index < blueCount ? (byte)2 : (byte)9;
            bytes[palettePositions[^1]] = 24;
            bytes[0x1A6B6 + 42 * 0x22] = 25;
            await File.WriteAllBytesAsync(sourcePath, bytes);
            await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(input);
            var patchSourcePath = Path.Combine(input, "patch4", PersonDataDocument.ExpectedFileName);
            var original = await File.ReadAllBytesAsync(patchSourcePath);

            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(input);
            var profile = RandomizerProfile.Default with { Settings = RandomizerProfile.Default.Settings with { ShuffleOutfitColors = true } };
            var output = Path.Combine(input, "output");
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExportAsync(workspace, output, profile));
            profile = profile with { Seed = 1924588842 };
            var result = await service.ExportGeneratedModAsync(workspace, output, profile);

            var exported = await File.ReadAllBytesAsync(Path.Combine(result.OutputDirectory, "romfs", "patch4", PersonDataDocument.ExpectedFileName));
            var exportedPalettes = palettePositions.Select(position => exported[position]).ToArray();
            byte[] paletteIds = [2, 9, 24];
            var random = RandomStreams.Create(profile.Seed.Value, "character.outfit-colors");
            Assert.Equal(palettePositions.Select(_ => paletteIds[random.Next(paletteIds.Length)]).ToArray(), exportedPalettes);
            Assert.True(exportedPalettes.Count(id => id == 24) > 1);
            Assert.Equal(exported, new OutfitColorRandomizer().Transform(workspace.PersonData!, profile).Bytes);
            Assert.Equal(original, await File.ReadAllBytesAsync(patchSourcePath));
            foreach (var position in palettePositions) exported[position] = original[position];
            Assert.Equal(original, exported);

            var settingsPath = Assert.Single(Directory.GetFiles(result.OutputDirectory, "settings-*.json"));
            Assert.Equal(profile, await new ProfileStore().LoadAsync(settingsPath));
            Assert.Equal(output, Path.GetDirectoryName(result.OutputDirectory));
            Assert.Matches(@"^Randomizer Mod \d{4}-\d{2}-\d{2} \d{6}$", Path.GetFileName(result.OutputDirectory));
            Assert.Matches(@"^settings-\d{4}-\d{2}-\d{2}_\d{6}\.json$", Path.GetFileName(settingsPath));
            Assert.Contains(settingsPath, result.WrittenFiles);
            Assert.False(File.Exists(Path.Combine(result.OutputDirectory, "romfs", "fe3h-randomizer-manifest.json")));
            var manifest = await File.ReadAllTextAsync(Path.Combine(result.OutputDirectory, "fe3h-randomizer-manifest.json"));
            using var manifestJson = JsonDocument.Parse(manifest);
            Assert.Equal(RandomStreams.Version, manifestJson.RootElement.GetProperty("RngVersion").GetInt32());
            var files = manifestJson.RootElement.GetProperty("WrittenFiles").Deserialize<ExportedFile[]>()!;
            Assert.Contains(files, file => file.RelativePath == Path.GetFileName(settingsPath));
            Assert.True((await new ExportVerifier().VerifyAsync(result.OutputDirectory)).IsValid);
            Assert.Contains("1924588842", manifest);
            Assert.Contains("exportedAtUtc", manifest, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("sha256", manifest, StringComparison.OrdinalIgnoreCase);
        }
        finally { root.Delete(recursive: true); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExportUnchangedAsync_ReportsNoChangesWithoutCreatingAMod(bool randomizeOutfitColors)
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        var input = Path.Combine(root, "input");
        var output = Path.Combine(root, "output");
        Directory.CreateDirectory(input);
        try
        {
            var bytes = new byte[PersonDataDocument.ExpectedLength];
            await File.WriteAllBytesAsync(Path.Combine(input, PersonDataDocument.ExpectedFileName), bytes);
            await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(input);
            var workspaceService = CreateWorkspace();
            var workspace = await workspaceService.LoadAsync(input);

            var profile = RandomizerProfile.Default with
            {
                Seed = 12345,
                Settings = RandomizerSettings.UnchangedExport with { ShuffleOutfitColors = randomizeOutfitColors }
            };
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => workspaceService.ExportGeneratedModAsync(workspace, output, profile));
            Assert.Contains("no changes to export", error.Message);
            Assert.False(Directory.Exists(output));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExportAsync_RefreshesMountedAndFlyingFlagsWithEitherClassOrCharacterRandomization(bool randomizeClasses)
    {
        var root = Directory.CreateTempSubdirectory("fe3h-class-capabilities-");
        try
        {
            var input = root.FullName;
            var output = Path.Combine(input, "output");
            var classBytes = new byte[ClassDataDocument.ExpectedLength];
            var cavalry = ClassDataLayout.RecordPosition(10, ClassDataLayout.ClassPropertiesOffset);
            var flyer = ClassDataLayout.RecordPosition(86, ClassDataLayout.ClassPropertiesOffset);
            classBytes[ClassDataLayout.RecordPosition(10, ClassDataLayout.TypingOffset)] = ClassDataLayout.CavalryTypingFlag;
            classBytes[ClassDataLayout.RecordPosition(86, ClassDataLayout.TypingOffset)] = ClassDataLayout.FlyingTypingFlag;
            classBytes[cavalry] = 0x85;
            classBytes[flyer] = 0x88;
            await File.WriteAllBytesAsync(Path.Combine(input, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), classBytes);
            await WriteSourcePatchMetadataAsync(input);
            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(input);
            var profile = RandomizerProfile.Default with
            {
                Seed = 17,
                Settings = RandomizerProfile.Default.Settings with
                {
                    RandomizeClassBaseStats = randomizeClasses, RandomizeCharacterBases = !randomizeClasses
                }
            };

            await service.ExportAsync(workspace, output, profile);

            var result = await File.ReadAllBytesAsync(Path.Combine(output, "patch4", ClassDataDocument.ExpectedFileName));
            Assert.Equal(0x81, result[cavalry]);
            Assert.Equal(0x8D, result[flyer]);
            Assert.Equal(0x85, workspace.ClassData!.Bytes[cavalry]);
            Assert.Equal(0x88, workspace.ClassData.Bytes[flyer]);
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public async Task ExportAsync_RefusesToOverwriteExistingData()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        var input = Path.Combine(root, "input");
        var output = Path.Combine(root, "output");
        Directory.CreateDirectory(input); Directory.CreateDirectory(output);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(input, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(input);
            var existing = new byte[] { 9, 8, 7 };
            Directory.CreateDirectory(Path.Combine(output, "patch4"));
            await File.WriteAllBytesAsync(Path.Combine(output, "patch4", PersonDataDocument.ExpectedFileName), existing);
            var workspaceService = CreateWorkspace();
            var workspace = await workspaceService.LoadAsync(input);

            var profile = RandomizerProfile.Default with { Seed = 42, Settings = RandomizerProfile.Default.Settings with { RandomizeCharacterBases = true } };
            await Assert.ThrowsAsync<IOException>(() => workspaceService.ExportAsync(workspace, output, profile));
            Assert.Equal(existing, await File.ReadAllBytesAsync(Path.Combine(output, "patch4", PersonDataDocument.ExpectedFileName)));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task ExportAsync_WithMaddeningAmplification_SkipsUnchangedGrowthFile()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        var input = Path.Combine(root, "input"); var output = Path.Combine(root, "output"); Directory.CreateDirectory(input);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(input, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(input, includeDifficultyFiles: true);
            var workspace = await CreateWorkspace().LoadAsync(input);
            var profile = RandomizerProfile.Default with { Settings = RandomizerProfile.Default.Settings with { AmplifyMaddening = true, MaddeningAmplificationPercentage = 100 } };

            await CreateWorkspace().ExportAsync(workspace, output, profile);

            Assert.False(File.Exists(Path.Combine(output, "patch4", GrowthDataDocument.ExpectedFileName)));
            Assert.True(File.Exists(Path.Combine(output, "patch4", ScenarioDataDocument.ExpectedFileName)));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task ExportAsync_WithWeaponStats_WritesIndexedItemPatchReplacement()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        var input = Path.Combine(root, "input"); var output = Path.Combine(root, "output"); Directory.CreateDirectory(input);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(input, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(input, includeItemData: true);
            var workspace = await CreateWorkspace().LoadAsync(input);
            Assert.True(workspace.CanExport, string.Join(" | ", workspace.PersonDataValidation.Diagnostics.Select(diagnostic => diagnostic.Message)));
            var profile = RandomizerProfile.Default with { Seed = 42, Settings = RandomizerProfile.Default.Settings with { RandomizeWeaponStats = true } };
            await CreateWorkspace().ExportAsync(workspace, output, profile);
            Assert.True(File.Exists(Path.Combine(output, "patch4", ItemDataDocument.ExpectedFileName)));
            Assert.False(File.Exists(Path.Combine(output, "DATA0.bin"))); Assert.False(File.Exists(Path.Combine(output, "DATA1.bin")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task ExportAsync_WithBattalionsAndGambits_WritesBothChangesInOneReplacement()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}"); var input = Path.Combine(root, "input"); var output = Path.Combine(root, "output"); Directory.CreateDirectory(input);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(input, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]); await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(input, includeItemData: true); var workspace = await CreateWorkspace().LoadAsync(input);
            await CreateWorkspace().ExportAsync(workspace, output, RandomizerProfile.Default with { Seed = 42, Settings = RandomizerProfile.Default.Settings with { RandomizeBattalions = true, RandomizeBattalionGambits = true } });
            var patched = await File.ReadAllBytesAsync(Path.Combine(output, "patch4", ItemDataDocument.ExpectedFileName));
            var gambits = Enumerable.Range(0, ItemDataLayout.BattalionRecordCount)
                .Select(index => patched[ItemDataLayout.BattalionPosition(index, 39)]).ToArray();
            Assert.Contains(gambits, gambit => gambit != 0);
            Assert.All(gambits, gambit => Assert.True(gambit < 40 && gambit is not (18 or 20 or 23)));
            Assert.Equal((byte)1, patched[ItemDataLayout.BattalionPosition(0, 6)]);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task ExportAsync_RefreshesBattalionDescriptionsForEveryBattalionSuboption()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-battalion-descriptions-");
        try
        {
            var input = root.FullName;
            await File.WriteAllBytesAsync(Path.Combine(input, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(input, includeItemData: true);
            var itemPath = Path.Combine(input, "patch4", ItemDataDocument.ExpectedFileName);
            var items = await File.ReadAllBytesAsync(itemPath);
            items[ItemDataLayout.BattalionPosition(0, 28)] = 5;
            await File.WriteAllBytesAsync(itemPath, items);
            await AddSourcePatchPayloadsAsync(input,
                (40, TextBinRandomizer.RelativePath, TextBinQualityOfLifeRewriterTests.CreateTextBin(10_000, 2)));
            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(input);
            var settings = RandomizerProfile.Default.Settings with { RewriteBasicMessageText = true };
            var options = new[]
            {
                settings with { RandomizeBattalionGambits = true },
                settings with { RandomizeBattalionEndurance = true },
                settings with { RandomizeBattalionBaseBoosts = true },
                settings with { RandomizeBattalionGrowthBoosts = true }
            };

            for (var index = 0; index < options.Length; index++)
            {
                var output = Path.Combine(input, $"output-{index}");
                await service.ExportAsync(workspace, output, RandomizerProfile.Default with { Seed = 42, Settings = options[index] });
                var message = await File.ReadAllBytesAsync(Path.Combine(output, TextBinRandomizer.RelativePath));
                Assert.Equal("Str +5.", TextBinQualityOfLifeRewriterTests.ReadEnglishLine(message, 6203, tableIndex: 1));
            }
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public async Task ExportAsync_WithMonsterAttacks_WritesOnlySelectedAttackFields()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}"); var input = Path.Combine(root, "input"); var output = Path.Combine(root, "output"); Directory.CreateDirectory(input);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(input, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]); await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(input, includeItemData: true);
            var path = Path.Combine(input, "patch4", ItemDataDocument.ExpectedFileName);
            var original = await File.ReadAllBytesAsync(path);
            var mightPositions = Enumerable.Range(0, ItemDataLayout.BlowRecordCount)
                .Select(index => ItemDataLayout.BlowPosition(index, ItemDataLayout.MightOffset)).ToHashSet();
            foreach (var position in mightPositions) original[position] = 50;
            await File.WriteAllBytesAsync(path, original);
            var settings = RandomizerProfile.Default.Settings with
            {
                RandomizeMonsterAttacks = true,
                AttackFields = new(Range: false, StatusEffects: false, Effectiveness: false, Uses: false,
                    Might: true, Hit: false, Crit: false, Weight: false, DamageType: false,
                    IgnoreDefense: false, LeaveAtOneHp: false, DoubleAttack: false)
            };
            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(input);
            await service.ExportAsync(workspace, output, RandomizerProfile.Default with { Seed = 42, Settings = settings });
            var result = await File.ReadAllBytesAsync(Path.Combine(output, "patch4", ItemDataDocument.ExpectedFileName));
            Assert.Contains(mightPositions, position => result[position] != original[position]);
            Assert.All(Enumerable.Range(0, original.Length).Where(position => !mightPositions.Contains(position)),
                position => Assert.Equal(original[position], result[position]));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task ExportAsync_WithMapOptions_AddsBaseMapInfo0AndPrefersExistingPatchPayload()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}");
        var input = Path.Combine(root, "input");
        var output = Path.Combine(root, "output");
        Directory.CreateDirectory(input);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(input, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(input);
            var baseMap = new byte[13_232];
            baseMap[7] = 1;
            BinaryPrimitives.WriteInt32LittleEndian(baseMap.AsSpan(16), 4_408);
            BinaryPrimitives.WriteInt32LittleEndian(baseMap.AsSpan(20), 8_808);
            const int chest = 4_424;
            BinaryPrimitives.WriteUInt16LittleEndian(baseMap.AsSpan(chest), 411);
            await File.WriteAllBytesAsync(Path.Combine(input, "DATA1.bin"), [.. baseMap, .. baseMap]);
            var data0Path = Path.Combine(input, "DATA0.bin");
            var data0 = await File.ReadAllBytesAsync(data0Path);
            Array.Resize(ref data0, 86 * Data0Format.EntryLength);
            // Give the map weapon stage a loadable base-archive entry with an invalid weapon table.
            var itemIndex = (int)new GameFileCatalog().Get(GameFileId.ItemData).Data0Index;
            BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(itemIndex * Data0Format.EntryLength + 8), 1);
            BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(itemIndex * Data0Format.EntryLength + 16), 1);
            for (var index = 83; index <= 85; index += 2)
            {
                var offset = index * Data0Format.EntryLength;
                BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(offset), index == 83 ? 0ul : (ulong)baseMap.Length);
                BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(offset + 8), (ulong)baseMap.Length);
                BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(offset + 16), (ulong)baseMap.Length);
            }
            await File.WriteAllBytesAsync(data0Path, data0);
            var patch = Path.Combine(input, "patch4");
            const string patchedPath = "common/scenario/bmap/patched.bai";
            Directory.CreateDirectory(Path.Combine(patch, "common", "scenario", "bmap"));
            var patchedMap = (byte[])baseMap.Clone();
            patchedMap[chest + 2] = 73;
            await File.WriteAllBytesAsync(Path.Combine(patch, patchedPath), patchedMap);
            var absentAddition = new PatchAdditionEntry("rom:/patch4/common/not_exists_file");
            var presentAddition = new PatchAdditionEntry("rom:/patch4/common/extra.bin") { HeaderValue0 = 3, HeaderValue8 = 3 };
            await File.WriteAllBytesAsync(Path.Combine(patch, "common", "extra.bin"), [1, 2, 3]);
            var infoFormat = new PatchInfoFormat();
            var sourceInfo0 = infoFormat.ReadReplacementEntries(await File.ReadAllBytesAsync(Path.Combine(patch, "INFO0.bin")));
            var metadata = new PatchMetadataBuilder(infoFormat).Build(
                [.. sourceInfo0, new(85, patchedMap.Length, patchedMap.Length, $"rom:/patch4/{patchedPath}")], [absentAddition, presentAddition]);
            await File.WriteAllBytesAsync(Path.Combine(patch, "INFO0.bin"), metadata.Info0);
            await File.WriteAllBytesAsync(Path.Combine(patch, "INFO1.bin"), metadata.Info1);
            await File.WriteAllBytesAsync(Path.Combine(patch, "INFO2.bin"), metadata.Info2);

            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(input);
            var invalidWeapons = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ExportAsync(workspace, Path.Combine(root, "invalid-weapons"), RandomizerProfile.Default with
                {
                    Seed = 42, Settings = RandomizerSettings.UnchangedExport with { RandomizeEnemyMapWeapons = true }
                }));
            Assert.Contains("supported weapon table for battle-map weapon randomization", invalidWeapons.Message);
            var categoryOnly = Path.Combine(root, "category-only");
            var noChanges = await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExportAsync(workspace, categoryOnly, RandomizerProfile.Default with
            {
                Settings = RandomizerProfile.Default.Settings with { RandomizeBattleMapChestRewardTypes = true }
            }));
            Assert.Contains("no changes to export", noChanges.Message);
            Assert.False(Directory.Exists(categoryOnly));

            var result = await service.ExportGeneratedModAsync(workspace, output, RandomizerProfile.Default with
            {
                Seed = 42, Settings = RandomizerProfile.Default.Settings with { RandomizeBattleMapChestRewards = true }
            });
            output = Path.Combine(result.OutputDirectory, "romfs");
            var outputInfo0 = infoFormat.ReadReplacementEntries(await File.ReadAllBytesAsync(Path.Combine(output, "patch4", "INFO0.bin")));
            var generated = Assert.Single(outputInfo0, entry => entry.Data0EntryIndex == 83);
            Assert.Equal("rom:/patch4/.fe3h-randomizer/battle-maps/83.bai", generated.RomPath);
            Assert.Equal(baseMap.Length, generated.StoredSize);
            Assert.Equal($"rom:/patch4/{patchedPath}", Assert.Single(outputInfo0, entry => entry.Data0EntryIndex == 85).RomPath);
            Assert.False(File.Exists(Path.Combine(output, RandomizationSpoilerReportWriter.FileName)));
            using var report = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(result.OutputDirectory, RandomizationSpoilerReportWriter.FileName)));
            var chests = report.RootElement.GetProperty("World").GetProperty("MapChests").EnumerateArray().ToArray();
            Assert.Equal(2, chests.Length);
            foreach (var (entry, marker) in new[] { (generated, (byte)0), (outputInfo0.Single(entry => entry.Data0EntryIndex == 85), (byte)73) })
            {
                var bytes = await File.ReadAllBytesAsync(Path.Combine(output, entry.RomPath["rom:/".Length..]));
                var storedItem = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(chest));
                Assert.InRange(storedItem, (ushort)12, (ushort)201);
                var expectedMap = entry.Data0EntryIndex == 83 ? "A Skirmish at Dawn" : "Rivalry of the Houses";
                var logged = Assert.Single(chests, item => item.GetProperty("Map").GetString() == expectedMap);
                Assert.Equal(SpoilerNames.Item(storedItem - 1), logged.GetProperty("Reward").GetString());
                Assert.Equal(1, logged.GetProperty("Route").GetInt32());
                Assert.Equal(1, logged.GetProperty("Chest").GetInt32());
                Assert.Equal(marker, bytes[chest + 2]);
            }
            Assert.False(File.Exists(Path.Combine(output, "DATA0.bin")));
            Assert.False(File.Exists(Path.Combine(output, "DATA1.bin")));
            var outputPatch = Path.Combine(output, "patch4");
            Assert.False(File.Exists(Path.Combine(outputPatch, "INFO1.bin")));
            Assert.False(File.Exists(Path.Combine(outputPatch, "common", "extra.bin")));
            Assert.Equal(outputInfo0.Count, infoFormat.ReadHeader(await File.ReadAllBytesAsync(Path.Combine(outputPatch, "INFO2.bin"))).ReplacementEntryCount);
            Assert.False(File.Exists(Path.Combine(outputPatch, "common", "not_exists_file")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task ExportAsync_WithShopOptions_WritesOneInfoTrackedShopReplacementWithoutDataArchives()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-tests-{Guid.NewGuid():N}"); var input = Path.Combine(root, "input"); var output = Path.Combine(root, "output"); Directory.CreateDirectory(input);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(input, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]); await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(input, includeShopData: true); var workspace = await CreateWorkspace().LoadAsync(input);
            var settings = RandomizerProfile.Default.Settings with { RandomizePaganAltarPrices = true };
            await CreateWorkspace().ExportAsync(workspace, output, RandomizerProfile.Default with { Seed = 42, Settings = settings });
            Assert.True(File.Exists(Path.Combine(output, "patch4", ShopDataDocument.ExpectedFileName))); Assert.False(File.Exists(Path.Combine(output, "DATA0.bin"))); Assert.False(File.Exists(Path.Combine(output, "DATA1.bin")));
            Assert.False(File.Exists(Path.Combine(output, "patch4", "INFO0.bin")));
            Assert.False(File.Exists(Path.Combine(output, "patch4", "INFO1.bin")));
            Assert.False(File.Exists(Path.Combine(output, "patch4", "INFO2.bin")));
            var bytes = await File.ReadAllBytesAsync(Path.Combine(output, "patch4", ShopDataDocument.ExpectedFileName));
            foreach (var row in Enumerable.Range(182, 8))
            {
                var position = 172 + row * 20;
                Assert.Equal((ushort)7_500, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position)));
                Assert.Equal((ushort)1_870, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position + 4)));
            }
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task ExportAsync_WorldSpoilerMatchesFinalMonasteryTables()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-world-spoiler-");
        try
        {
            var input = root.FullName;
            var output = Path.Combine(input, "output");
            await File.WriteAllBytesAsync(Path.Combine(input, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(input, includeShopData: true);

            var lobby = new byte[LobbyCommonDocument.ExpectedLength];
            BinaryPrimitives.WriteUInt32LittleEndian(lobby, 5);
            const int recruitment = 128;
            WriteTableHeader(lobby, LobbyCommonFormat.RecruitmentTableIndex, recruitment - 64, 64 + 101 * 14, 101, 14);
            Array.Fill(lobby, byte.MaxValue, recruitment, 101 * 14);
            BinaryPrimitives.WriteUInt16LittleEndian(lobby.AsSpan(recruitment), 2);
            lobby[recruitment + 9] = 0;
            lobby[recruitment + 10] = 5;

            var activity = new byte[LobbyActivityDocument.ExpectedLength];
            BinaryPrimitives.WriteUInt32LittleEndian(activity, 17);
            const int fishing = 4_064, gardening = 6_064, cultivation = 14_944, professor = 15_032;
            WriteTableHeader(activity, LobbyActivityFormat.FishingTableIndex, fishing - 64, 64 + 32 * 60, 32, 60);
            WriteTableHeader(activity, LobbyActivityFormat.GardeningTableIndex, gardening - 64, 64 + 32 * 62, 32, 62);
            WriteTableHeader(activity, LobbyActivityFormat.CultivationTableIndex, cultivation - 64, 64 + 6 * 4, 6, 4);
            WriteTableHeader(activity, LobbyActivityFormat.ProfessorLevelTableIndex, professor - 64, 64 + 10 * 20, 10, 20);
            BinaryPrimitives.WriteUInt16LittleEndian(activity.AsSpan(fishing + 2 * 3), 1496);
            BinaryPrimitives.WriteUInt16LittleEndian(activity.AsSpan(fishing + 30 * 60), 1496);
            BinaryPrimitives.WriteUInt16LittleEndian(activity.AsSpan(gardening + 2 * 30), 1532);

            var presents = new byte[PresentDataDocument.ExpectedLength];
            BinaryPrimitives.WriteUInt32LittleEndian(presents, 2);
            const int gifts = 128;
            WriteTableHeader(presents, PresentDataFormat.GiftPreferenceTableIndex, gifts - 64, 64 + 45 * 17, 45, 17);
            await AddSourcePatchPayloadsAsync(input,
                (24, $"patch4/{LobbyCommonDocument.ExpectedFileName}", lobby),
                (26, $"patch4/{LobbyActivityDocument.ExpectedFileName}", activity),
                (28, $"patch4/{PresentDataDocument.ExpectedFileName}", presents));

            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(input);
            var settings = RandomizerProfile.Default.Settings with
            {
                RandomizeRecruitmentRequirements = true,
                RandomizeFishingRewards = true,
                RandomizeGardeningRewards = true,
                RandomizeCultivationCosts = true,
                RandomizeProfessorLevels = true,
                UnlockMasterClasses = true,
                RandomizeGiftPreferences = true,
                RandomizeSaintStatueCosts = true,
                RandomizeSaintStatuePerks = true
            };
            await service.ExportAsync(workspace, output, RandomizerProfile.Default with { Seed = 4, Settings = settings });

            using var report = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output, RandomizationSpoilerReportWriter.FileName)));
            var world = report.RootElement.GetProperty("World");
            var finalLobby = await ReadExported(LobbyCommonDocument.ExpectedFileName);
            var requirement = Assert.Single(world.GetProperty("RecruitmentRequirements").EnumerateArray());
            Assert.Equal("Edelgard", requirement.GetProperty("Character").GetString());
            Assert.Equal(SpoilerNames.RequirementStats[finalLobby[recruitment + 9]], requirement.GetProperty("Stat").GetString());
            Assert.Equal(finalLobby[recruitment + 13], requirement.GetProperty("StatAmount").GetInt32());
            Assert.Equal(SpoilerNames.Skill(finalLobby[recruitment + 10]), requirement.GetProperty("Skill").GetString());
            Assert.Equal(SpoilerNames.Rank(finalLobby[recruitment + 11]), requirement.GetProperty("SkillRank").GetString());

            var finalActivity = await ReadExported(LobbyActivityDocument.ExpectedFileName);
            var fish = Assert.Single(world.GetProperty("FishingRewards").EnumerateArray());
            var garden = Assert.Single(world.GetProperty("GardeningRewards").EnumerateArray());
            Assert.Equal(SpoilerNames.Item(ReadUInt16(finalActivity, fishing + 6)), fish.GetProperty("Rewards")[0].GetString());
            Assert.Equal(SpoilerNames.Item(ReadUInt16(finalActivity, gardening + 60)), garden.GetProperty("Rewards")[0].GetString());
            var levels = world.GetProperty("ProfessorLevels");
            Assert.Equal(10, levels.GetArrayLength());
            var rank = levels[1];
            Assert.Equal("E+", rank.GetProperty("Rank").GetString());
            Assert.Equal(ReadUInt16(finalActivity, professor + 20), rank.GetProperty("LectureExperience").GetInt32());
            Assert.Equal(ReadUInt16(finalActivity, professor + 22), rank.GetProperty("ExperienceRequired").GetInt32());
            Assert.True(rank.GetProperty("MasterClassesUnlocked").GetBoolean());
            Assert.Equal(0, ReadUInt16(finalActivity, cultivation));
            Assert.True(rank.GetProperty("LectureExperience").GetInt32() > levels[0].GetProperty("LectureExperience").GetInt32());

            var finalGifts = await ReadExported(PresentDataDocument.ExpectedFileName);
            var yuri = Assert.Single(world.GetProperty("GiftPreferences").EnumerateArray(), preference => preference.GetProperty("Character").GetString() == "Yuri");
            var yuriGiftOffset = gifts + 38 * 17;
            Assert.Equal(SpoilerNames.Find("giftNames", finalGifts[yuriGiftOffset]), yuri.GetProperty("FavoriteGift").GetString());
            var liked = SpoilerNames.Name("giftNames", finalGifts[yuriGiftOffset + 7], "gift");
            Assert.Equal(liked, yuri.GetProperty("LikedGifts")[0].GetString());
            Assert.Equal(SpoilerNames.Name("giftNames", finalGifts[yuriGiftOffset + 4], "gift"), yuri.GetProperty("DislikedGifts")[0].GetString());
            Assert.Contains(world.GetProperty("GiftRecipients").EnumerateArray(),
                gift => gift.GetProperty("Gift").GetString() == liked &&
                    gift.GetProperty("LikedBy").EnumerateArray().Any(character => character.GetString() == "Yuri"));

            var finalShop = await ReadExported(ShopDataDocument.ExpectedFileName);
            var statues = world.GetProperty("SaintStatues");
            Assert.Equal(36, statues.GetArrayLength());
            var statue = statues[35];
            const int lastStatueLevel = 13_944 + 39 * 32;
            Assert.Equal("Saint Indech", statue.GetProperty("Statue").GetString());
            Assert.Equal(ReadUInt16(finalShop, lastStatueLevel), statue.GetProperty("RenownCost").GetInt32());
            Assert.Equal(finalShop[lastStatueLevel + 5], statue.GetProperty("MasteryExperienceBonus").GetInt32());
            Assert.Equal(finalShop[lastStatueLevel + 31], statue.GetProperty("SkillExperienceBonuses").GetProperty("Flying").GetInt32());
            Assert.Empty(world.GetProperty("MapChests").EnumerateArray());

            Task<byte[]> ReadExported(string filename) => File.ReadAllBytesAsync(Path.Combine(output, "patch4", filename));
        }
        finally { root.Delete(recursive: true); }

        static int ReadUInt16(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExportAsync_RandomizesTerrainStatsByInfantryPassableGroup(bool includeNeutral)
    {
        var root = Directory.CreateTempSubdirectory("fe3h-terrain-stats-");
        try
        {
            const string relativePath = "patch4/nx/data/fixed_stagedata.bin";
            const int terrainHeader = 20;
            const int terrainLength = 64 + 128 * 14;
            const int costsHeader = terrainHeader + terrainLength;
            const int costsLength = 64 + 16 * 16;
            var original = new byte[costsHeader + costsLength];
            BinaryPrimitives.WriteUInt32LittleEndian(original, 2);
            WriteTableHeader(original, 0, terrainHeader, terrainLength, 128, 14);
            WriteTableHeader(original, 1, costsHeader, costsLength, 16, 16);
            original[costsHeader + 64 + 3] = 2;
            original[costsHeader + 64 + 4] = 2;
            original[costsHeader + 64 + 1] = byte.MaxValue;
            original[costsHeader + 64 + 6 * 16 + 1] = 1;
            original[costsHeader + 64 + 7] = byte.MaxValue;

            for (var tile = 1; tile <= 9; tile++)
            {
                var position = StatPosition(tile);
                original[position] = 1;
                original[position + 2] = 30;
                original[position + 6] = 3;
            }
            original[StatPosition(2) + 7] = 128; // Unrelated flags can differ within a group.
            original[StatPosition(3) + 6] = 4;
            original[StatPosition(4) + 4] = 20;
            original[StatPosition(5) + 6] = 1;
            original[StatPosition(6) + 6] = 0;
            original[StatPosition(7) + 6] = 7;
            original[StatPosition(8)] = unchecked((byte)-2);
            original[StatPosition(8) + 2] = unchecked((byte)-20);
            original[StatPosition(8) + 3] = unchecked((byte)-10);
            original[StatPosition(8) + 6] = 4;
            original[StatPosition(9) + 2] = 10;
            original[StatPosition(10) + 6] = 3;
            original[StatPosition(11) + 6] = 3;

            var input = root.FullName;
            await File.WriteAllBytesAsync(Path.Combine(input, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(input);
            await AddSourcePatchPayloadsAsync(input, (10, relativePath, original));
            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(input);
            var profile = RandomizerProfile.Default with
            {
                Settings = RandomizerSettings.UnchangedExport with { RandomizeTerrain = true, IncludeNeutralTerrain = includeNeutral }
            };
            var output = Path.Combine(input, "output");
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExportAsync(workspace, output, profile));
            profile = profile with { Seed = 805 };
            var mod = await service.ExportGeneratedModAsync(workspace, output, profile);
            var exported = await File.ReadAllBytesAsync(Path.Combine(mod.OutputDirectory, "romfs", relativePath));

            var expected = (byte[])original.Clone();
            expected[StatPosition(1)] = 0;
            expected[StatPosition(2)] = 0;
            expected[StatPosition(1) + 2] = unchecked((byte)-5);
            expected[StatPosition(2) + 2] = unchecked((byte)-5);
            expected[StatPosition(3) + 2] = 55;
            expected[StatPosition(4) + 1] = 2;
            expected[StatPosition(8) + 3] = unchecked((byte)-60);
            expected[StatPosition(9) + 2] = 15;
            if (includeNeutral)
            {
                expected[StatPosition(10) + 2] = unchecked((byte)-5);
                expected[StatPosition(11) + 2] = unchecked((byte)-5);
            }
            Assert.Equal(expected, exported);
            Assert.Equal(original, await File.ReadAllBytesAsync(Path.Combine(input, relativePath)));
            var snapshot = Assert.Single(Directory.GetFiles(mod.OutputDirectory, "settings-*.json"));
            Assert.Equal(profile, await new ProfileStore().LoadAsync(snapshot));
        }
        finally { root.Delete(recursive: true); }

        static int StatPosition(int tile) => 20 + 64 + 14 * tile + 4;
    }

    [Theory]
    [InlineData("patch4/common/common/tuscrdata.bin", false)]
    [InlineData("patch1/common/common/gwscrdata.bin", true)]
    public async Task ExportAsync_WithOneScriptOption_ShufflesOnlyThatSourceAtItsOriginalPath(string relative, bool groupWork)
    {
        var root = Directory.CreateTempSubdirectory("fe3h-tutorial-script-");
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(root.FullName, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(root.FullName, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(root.FullName);
            var original = CreateTextBinBytes();
            await AddSourcePatchPayloadsAsync(root.FullName, (10, relative, original));

            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(root.FullName);
            var profile = RandomizerProfile.Default with
            {
                Seed = 17,
                Settings = RandomizerProfile.Default.Settings with { RandomizeTutorialScriptText = !groupWork, RandomizeGroupWorkScriptText = groupWork }
            };
            var output = Path.Combine(root.FullName, "output");
            var mod = await service.ExportGeneratedModAsync(workspace, output, profile);
            output = Path.Combine(mod.OutputDirectory, "romfs");

            var result = await File.ReadAllBytesAsync(Path.Combine(output, relative));
            Assert.False(original.SequenceEqual(result));
            Assert.Equal(TextBinRandomizer.ShuffleSources([original], null, 17, combineSources: false, sourceIndices: [10])[0], result);
            Assert.False(File.Exists(Path.Combine(output, TextBinRandomizer.PrimaryScriptRelativePath)));
            Assert.False(File.Exists(Path.Combine(output, "patch4", "common", "common", "gwscrdata.bin")));
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void ItemPropertyText_RefreshesViskamFromItsFinalProperties()
    {
        const int viskam = 300;
        var bytes = CreateItemDataBytes();
        bytes[ItemDataLayout.WeaponPosition(viskam, ItemDataLayout.StatusEffectOffset)] = 96;
        bytes[ItemDataLayout.WeaponPosition(viskam, ItemDataLayout.PropertiesOffset)] = 1;
        var item = new ItemDataDocument(ItemDataDocument.ExpectedFileName, bytes);

        var replacements = new ItemPropertyTextRewriter().Create(item, new ItemDataFormat(),
            weapons: true, spells: false, monsterAttacks: false);

        Assert.Equal("Deals magic damage.", replacements[11162 + viskam]);
        Assert.DoesNotContain(11162 + viskam + 1, replacements.Keys);
    }

    [Fact]
    public async Task ExportAsync_BasicMessagesAndCombatArtRangeFollowTheSelectedSettings()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-basic-messages-");
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(root.FullName, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(root.FullName, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(root.FullName, includeItemData: true);
            var classPath = Path.Combine(root.FullName, "patch4", ClassDataDocument.ExpectedFileName);
            var classes = await File.ReadAllBytesAsync(classPath);
            WriteTableHeader(classes, ClassDataLayout.TierRequirementTableIndex, 13_512, 71, 7, 1);
            classes[ClassDataLayout.TierRequirementPosition(1)] = 5;
            await File.WriteAllBytesAsync(classPath, classes);
            var itemPath = Path.Combine(root.FullName, "patch4", ItemDataDocument.ExpectedFileName);
            var items = await File.ReadAllBytesAsync(itemPath);
            for (var index = 0; index < ItemDataLayout.CombatArtRecordCount; index++)
                items[ItemDataLayout.CombatArtPosition(index, 11)] = 5;
            await File.WriteAllBytesAsync(itemPath, items);
            await AddSourcePatchPayloadsAsync(root.FullName, (40, TextBinRandomizer.RelativePath,
                TextBinQualityOfLifeRewriterTests.CreateTextBin(10_000, 2)));
            var settings = RandomizerProfile.Default.Settings with
            {
                RewriteBasicMessageText = true,
                RandomizeClassTierRequirements = true,
                CertificationLevelTiers = ClassTiers.Master,
                RandomizeCombatArtStats = true,
                AttackFields = new(Range: false),
                CombatArtFields = new(Avoid: false, Might: false, Crit: false, Hit: false, Effects: false,
                    DurabilityCost: false, Range: true, Effectiveness: false)
            };
            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(root.FullName);
            var output = Path.Combine(root.FullName, "output");
            await service.ExportAsync(workspace, output, RandomizerProfile.Default with { Seed = 42, Settings = settings });

            var classOutput = await File.ReadAllBytesAsync(Path.Combine(output, "patch4", ClassDataDocument.ExpectedFileName));
            var master = classOutput[ClassDataLayout.TierRequirementPosition(4)];
            Assert.InRange(master, (byte)24, (byte)36);
            Assert.Equal((byte)5, classOutput[ClassDataLayout.TierRequirementPosition(1)]);
            var messages = await File.ReadAllBytesAsync(Path.Combine(output, TextBinRandomizer.RelativePath));
            Assert.Contains($"Level {master}", TextBinQualityOfLifeRewriterTests.ReadEnglishLine(messages, 2770));
            Assert.Equal("a", TextBinQualityOfLifeRewriterTests.ReadEnglishLine(messages, 2767));
            Assert.Equal("a", TextBinQualityOfLifeRewriterTests.ReadEnglishLine(messages, 1029));
            Assert.Equal("No special attributes.", TextBinQualityOfLifeRewriterTests.ReadEnglishLine(messages, 3220, tableIndex: 1));
            var itemOutput = await File.ReadAllBytesAsync(Path.Combine(output, "patch4", ItemDataDocument.ExpectedFileName));
            Assert.All(Enumerable.Range(0, ItemDataLayout.CombatArtRecordCount),
                index => Assert.Equal((byte)5, itemOutput[ItemDataLayout.CombatArtPosition(index, 11)]));
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public async Task ExportAsync_UpdatesArchiveNamesWithoutShufflingTheDialogue()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-archive-names-");
        try
        {
            var input = root.FullName;
            await File.WriteAllBytesAsync(Path.Combine(input, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(input, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(input);
            await AddSourcePatchPayloadsAsync(input, (40, TextBinRandomizer.RelativePath, CreateTextBinBytes()));

            var data0Path = Path.Combine(input, "DATA0.bin");
            var data0 = await File.ReadAllBytesAsync(data0Path);
            Array.Resize(ref data0, (11270 + 1803) * Data0Format.EntryLength);
            using var data1 = new MemoryStream();
            AddArchiveLine(9467, "Hegemon Edelgard, over here.");
            AddArchiveLine(9468, "Earlier dialogue goes here.");
            AddArchiveLine(11270, "Hegemon Edelgard, over there.");
            await File.WriteAllBytesAsync(data0Path, data0);
            await File.WriteAllBytesAsync(Path.Combine(input, "DATA1.bin"), data1.ToArray());

            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(input);
            var profile = RandomizerProfile.Default with
            {
                Seed = 42,
                Settings = RandomizerProfile.Default.Settings with
                {
                    RandomizeCharacterAssetPackages = true, RewriteBasicMessageText = true
                }
            };
            new CharacterAssetPackageRandomizer().Transform(workspace.PersonData!, profile, out var donors);
            var name = CharacterIdentityTextRewriter.KnownNames[donors[220]];
            Assert.NotEqual("Hegemon Edelgard", name);

            var output = Path.Combine(input, "output");
            await service.ExportAsync(workspace, output, profile);
            var archiveOutput = Path.Combine(output, "patch4", ".fe3h-randomizer", "archive-text");
            Assert.Equal($"{name}, over here.", ReadArchiveLine(9467));
            Assert.Equal($"{name}, over there.", ReadArchiveLine(11270));
            Assert.False(File.Exists(Path.Combine(archiveOutput, "9468.bin")));

            string ReadArchiveLine(int index) =>
                Assert.Single(ArchiveTextFile.Read(File.ReadAllBytes(Path.Combine(archiveOutput, $"{index}.bin"))).Slots).Text;

            void AddArchiveLine(int index, string line)
            {
                var bytes = ArchiveTextOverlayRandomizerTests.CreateRawText(line);
                var entry = data0.AsSpan(index * Data0Format.EntryLength, Data0Format.EntryLength);
                BinaryPrimitives.WriteUInt64LittleEndian(entry, (ulong)data1.Length);
                BinaryPrimitives.WriteUInt64LittleEndian(entry[8..], (ulong)bytes.Length);
                BinaryPrimitives.WriteUInt64LittleEndian(entry[16..], (ulong)bytes.Length);
                data1.Write(bytes);
            }
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public async Task ExportAsync_WithOnlyTextQualityOfLife_WritesVanillaGrowthAndScentHints()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-text-hints-");
        try
        {
            var personBytes = new byte[PersonDataDocument.ExpectedLength];
            personBytes[PersonDataLayout.CharacterGrowthPosition(0, 41)] = 45;
            personBytes[PersonDataLayout.CharacterMovementGrowthPosition(0)] = 5;
            await File.WriteAllBytesAsync(Path.Combine(root.FullName, PersonDataDocument.ExpectedFileName), personBytes);
            var classBytes = new byte[ClassDataDocument.ExpectedLength];
            const int classIndex = 2;
            classBytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.TierOffset)] = 1;
            classBytes[ClassDataLayout.RecordPosition(classIndex, ClassDataLayout.MonsterDataIndexOffset)] = ClassDataLayout.NoMonsterData;
            classBytes[ClassDataLayout.PlayerGrowthPosition(classIndex, 20)] = 10;
            classBytes[ClassDataLayout.PlayerGrowthPosition(classIndex, 21)] = unchecked((byte)-5);
            await File.WriteAllBytesAsync(Path.Combine(root.FullName, ClassDataDocument.ExpectedFileName), classBytes);
            await WriteSourcePatchMetadataAsync(root.FullName);
            await AddSourcePatchPayloadsAsync(root.FullName,
                (24, "patch4/nx/data/fixed_lobby_common.bin", new byte[LobbyCommonDocument.ExpectedLength]),
                (40, TextBinRandomizer.RelativePath, TextBinQualityOfLifeRewriterTests.CreateTextBin(10_000, 3)),
                (41, TextBinRandomizer.PrimaryScriptRelativePath, CreateTextBinBytes()));
            var profile = RandomizerProfile.Default with
            {
                Seed = 17,
                Settings = RandomizerProfile.Default.Settings with { RewriteTextQualityOfLife = true }
            };
            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(root.FullName);
            var output = Path.Combine(root.FullName, "output");
            await service.ExportAsync(workspace, output, profile);
            var message = await File.ReadAllBytesAsync(Path.Combine(output, TextBinRandomizer.RelativePath));
            var growth = TextBinQualityOfLifeRewriterTests.ReadEnglishLine(message, 9_875, tableIndex: 1);
            var classGrowth = TextBinQualityOfLifeRewriterTests.ReadEnglishLine(message, 10_460 + classIndex - 10_000, tableIndex: 1);
            var scent = TextBinQualityOfLifeRewriterTests.ReadEnglishLine(message, 7_341, tableIndex: 1);

            Assert.Contains("45 HP", growth);
            Assert.DoesNotContain("Mv", growth);
            Assert.EndsWith("Total: 50", growth);
            Assert.Equal("Growth rate bonuses:\n+10% HP, -5% Str.", classGrowth);
            Assert.Contains("Edelgard", scent);
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public async Task ExportAsync_FreeDayOptionsRequireCalendarRebuild()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-calendar-gate-");
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(root.FullName, PersonDataDocument.ExpectedFileName), new byte[PersonDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(root.FullName, ClassDataDocument.ExpectedFileName), new byte[ClassDataDocument.ExpectedLength]);
            await WriteSourcePatchMetadataAsync(root.FullName);
            var service = CreateWorkspace();
            var workspace = await service.LoadAsync(root.FullName);
            var profile = RandomizerProfile.Default with { Settings = RandomizerProfile.Default.Settings with { RandomizeFreeDayEvents = true } };
            var output = Path.Combine(root.FullName, "output");

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExportAsync(workspace, output, profile));
            Assert.Contains("no changes to export", error.Message);
            Assert.False(Directory.Exists(output));
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public async Task ProfileStore_MigratesBundledShopPrices()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, """{"SchemaVersion":125,"Seed":42,"Settings":{"RandomizeWeaponShopPrices":true}}""");

            var profile = await new ProfileStore().LoadAsync(path);

            Assert.True(profile.Settings.RandomizeWeaponShopPrices);
            Assert.True(profile.Settings.RandomizeItemShopPrices);
            Assert.True(profile.Settings.RandomizeBattalionShopPrices);
            Assert.True(profile.Settings.RandomizeAnnaShopPrices);
            Assert.True(profile.Settings.RandomizePaganAltarPrices);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ProfileStore_MigratesPreDifficultyProfileNumericDefaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-profile-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, "{\"schemaVersion\":25,\"seed\":null,\"settings\":{}}");
            var profile = await new ProfileStore().LoadAsync(path);
            Assert.Equal(RandomizerProfile.CurrentSchemaVersion, profile.SchemaVersion);
            Assert.Equal(50, profile.Settings.MaddeningAmplificationPercentage);
            Assert.Equal(150, profile.Settings.ScenarioLevelMultiplierPercentage);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task ProfileStore_MigratesRecentProfileWithoutOverwritingNumericSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-profile-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, "{\"schemaVersion\":39,\"seed\":17,\"settings\":{\"maddeningAmplificationPercentage\":75,\"scenarioLevelMultiplierPercentage\":187.5,\"randomizeShopStock\":true}}");
            var profile = await new ProfileStore().LoadAsync(path);
            Assert.Equal(RandomizerProfile.CurrentSchemaVersion, profile.SchemaVersion); Assert.Equal(75, profile.Settings.MaddeningAmplificationPercentage); Assert.Equal(187.5m, profile.Settings.ScenarioLevelMultiplierPercentage); Assert.True(profile.Settings.RandomizeShopStock);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task ProfileStore_MaterializesLegacyCombinedGenericLearnsetSetting()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-profile-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, "{\"schemaVersion\":88,\"seed\":17,\"settings\":{\"randomizeCharacterSkills\":true}}");
            var profile = await new ProfileStore().LoadAsync(path);
            Assert.True(profile.Settings.RandomizeGenericAbilities);
            Assert.True(profile.Settings.RandomizeGenericCombatArts);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task ProfileStore_MigratesBundledForgeOptions()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe3h-profile-{Guid.NewGuid():N}.json");
        try
        {
            var store = new ProfileStore();
            await File.WriteAllTextAsync(path, """{"schemaVersion":122,"seed":42,"settings":{"randomizeWeaponShopPrices":true,"randomizeForgeRecipes":true}}""");
            var migrated = await store.LoadAsync(path);
            Assert.True(migrated.Settings.RandomizeForgeCosts);
            Assert.True(migrated.Settings.RandomizeForgeMaterials);
            Assert.True(migrated.Settings.RandomizeForgeRecipes);
            Assert.True(migrated.Settings.RandomizeForgeProfessorLevels);

            var forgeOnly = RandomizerProfile.Default with { Seed = 42, Settings = RandomizerProfile.Default.Settings with { RandomizeForgeCosts = true } };
            await store.SaveAsync(forgeOnly, path);
            Assert.Equal(forgeOnly, await store.LoadAsync(path));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(124, true)]
    [InlineData(130, false)]
    public async Task ProfileStore_MigratesBundledScriptAndArchiveTextSelection(int schemaVersion, bool includesArchive)
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, $$$"""{"SchemaVersion":{{{schemaVersion}}},"Seed":42,"Settings":{"RandomizeScriptText":true}}""");

            var profile = await new ProfileStore().LoadAsync(path);

            Assert.True(profile.Settings.RandomizeScriptText);
            Assert.True(profile.Settings.RandomizeGroupWorkScriptText);
            Assert.True(profile.Settings.RandomizeTutorialScriptText);
            Assert.True(profile.Settings.RandomizeBattleScriptText);
            Assert.Equal(includesArchive, profile.Settings.RandomizeArchiveText);
            Assert.False(profile.Settings.PoolTextSources);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ProfileStore_MigratesCombinedCharacterMovementAndKeepsNewFieldsIndependent()
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new ProfileStore();
            await File.WriteAllTextAsync(path, """{"schemaVersion":131,"seed":42,"settings":{"randomizeCharacterMovement":true,"randomizeEnemyCharacterMovement":true}}""");
            var migrated = await store.LoadAsync(path);
            Assert.True(migrated.Settings.RandomizeCharacterMovementBases);
            Assert.True(migrated.Settings.RandomizeCharacterMovementGrowths);
            Assert.True(migrated.Settings.RandomizeEnemyCharacterMovementBases);
            Assert.True(migrated.Settings.RandomizeEnemyCharacterMovementGrowths);
            var independent = migrated with
            {
                Settings = migrated.Settings with
                {
                    RandomizeCharacterMovementBases = false,
                    RandomizeEnemyCharacterMovementGrowths = false,
                    IncludeCaneNonCombatAnimations = true
                }
            };
            await store.SaveAsync(independent, path);
            Assert.Equal(independent, await store.LoadAsync(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ProfileStore_RejectsProfilesFromAnUnknownFutureSchema()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe3h-randomizer-profile-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, $"{{\"schemaVersion\":{RandomizerProfile.CurrentSchemaVersion + 1},\"seed\":null,\"settings\":{{}}}}");
            await Assert.ThrowsAsync<InvalidDataException>(() => new ProfileStore().LoadAsync(path));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
    private static RandomizerWorkspace CreateWorkspace()
    {
        var classFormat = new ClassDataFormat();
        var patchFormat = new PatchInfoFormat();
        var data0Format = new Data0Format();
        var patchResolver = new PatchReplacementResolver(data0Format);
        var patchExporter = new PatchLayerExporter(patchResolver, new PatchReplacementFactory(), new PatchMetadataBuilder(patchFormat), new PatchMetadataWriter());
        var itemFormat = new ItemDataFormat();
        return new(new PersonDataFormat(), classFormat, new GrowthDataFormat(), new ScenarioDataFormat(), itemFormat, new PatchMetadataWorkspace(patchFormat, data0Format, patchResolver), new GameFileCatalog(), new GameFileLoader(data0Format, patchResolver), patchExporter, new MaddeningGrowthAmplifier(new GrowthDataFormat(), new ScenarioDataFormat()), new ScenarioLevelScaler(new ScenarioDataFormat()), new WeaponStatRandomizer(itemFormat), new CharacterGrowthRandomizer(), new CharacterBaseRandomizer(), new CharacterCapRandomizer(), new CharacterMovementRandomizer(), new CharacterCrestRandomizer(), new CharacterStartingRankRandomizer(), new CharacterProficiencyRandomizer(), new CharacterSpellRandomizer(), new CharacterSkillRandomizer(), new CharacterCombatArtRandomizer(), new CharacterWeaponLoadoutRandomizer(), new ClassPlayerGrowthRandomizer(classFormat), new ClassStatBoostRandomizer(classFormat), new ClassBaseStatRandomizer(classFormat), new ClassUtilityDataRandomizer(classFormat), new ClassEnemyGrowthRandomizer(classFormat), new ClassMountBoostRandomizer(classFormat), new ClassDefaultSpellRandomizer(classFormat), new ClassAbilityRandomizer(classFormat), new ClassDefaultEquippedAbilityRandomizer(classFormat), new ClassCertificationItemRandomizer(classFormat), new ClassCertificationRequirementRandomizer(classFormat), new ClassGenderRestrictionRemover(), new ExportVerifier());
    }

    private static async Task WriteSourcePatchMetadataAsync(string input, string relativeDirectory = "", bool includeDifficultyFiles = false, bool includeItemData = false, bool includeShopData = false)
    {
        var format = new PatchInfoFormat();
        var pathPrefix = string.IsNullOrWhiteSpace(relativeDirectory) ? "rom:/patch4" : $"rom:/patch4/{relativeDirectory.Trim('/')}";
        var patchPayloadDirectory = Path.Combine(input, "patch4", relativeDirectory.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(patchPayloadDirectory);
        if (includeDifficultyFiles)
        {
            await File.WriteAllBytesAsync(Path.Combine(input, GrowthDataDocument.ExpectedFileName), new byte[GrowthDataDocument.ExpectedLength]);
            await File.WriteAllBytesAsync(Path.Combine(input, ScenarioDataDocument.ExpectedFileName), new byte[ScenarioDataDocument.ExpectedLength]);
        }
        if (includeItemData) await File.WriteAllBytesAsync(Path.Combine(input, ItemDataDocument.ExpectedFileName), CreateItemDataBytes());
        if (includeShopData) await File.WriteAllBytesAsync(Path.Combine(input, ShopDataDocument.ExpectedFileName), CreateShopDataBytes());
        var fileNames = new List<string> { PersonDataDocument.ExpectedFileName, ClassDataDocument.ExpectedFileName };
        if (includeDifficultyFiles) fileNames.AddRange([GrowthDataDocument.ExpectedFileName, ScenarioDataDocument.ExpectedFileName]);
        if (includeItemData) fileNames.Add(ItemDataDocument.ExpectedFileName);
        if (includeShopData) fileNames.Add(ShopDataDocument.ExpectedFileName);
        foreach (var fileName in fileNames)
        {
            var sourcePath = string.IsNullOrWhiteSpace(relativeDirectory)
                ? Path.Combine(input, fileName)
                : Path.Combine(patchPayloadDirectory, fileName);
            var destinationPath = Path.Combine(patchPayloadDirectory, fileName);
            if (!string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
                await File.WriteAllBytesAsync(destinationPath, await File.ReadAllBytesAsync(sourcePath));
            if (fileName == PersonDataDocument.ExpectedFileName) NormalizePersonContainer(destinationPath);
            else if (fileName == ClassDataDocument.ExpectedFileName) NormalizeClassContainer(destinationPath);
            else if (fileName == GrowthDataDocument.ExpectedFileName) NormalizeGrowthContainer(destinationPath);
            else if (fileName == ScenarioDataDocument.ExpectedFileName) NormalizeScenarioContainer(destinationPath);
        }
        var replacements = new List<PatchReplacementEntry> { new(12, PersonDataDocument.ExpectedLength, PersonDataDocument.ExpectedLength, $"{pathPrefix}/fixed_persondata.bin"), new(11, ClassDataDocument.ExpectedLength, ClassDataDocument.ExpectedLength, $"{pathPrefix}/fixed_classdata.bin") };
        if (includeDifficultyFiles) replacements.AddRange([new(9, GrowthDataDocument.ExpectedLength, GrowthDataDocument.ExpectedLength, $"{pathPrefix}/fixed_growthdata.bin"), new(22, ScenarioDataDocument.ExpectedLength, ScenarioDataDocument.ExpectedLength, $"{pathPrefix}/fixed_scenario.bin")]);
        if (includeItemData) replacements.Add(new(6, ItemDataDocument.ExpectedLength, ItemDataDocument.ExpectedLength, $"{pathPrefix}/fixed_data.bin"));
        if (includeShopData) replacements.Add(new(30, ShopDataDocument.ExpectedLength, ShopDataDocument.ExpectedLength, $"{pathPrefix}/fixed_shopdata.bin"));
        var metadata = new PatchMetadataBuilder(format).Build(replacements.OrderBy(entry => entry.Data0EntryIndex).ToArray(), []);
        await new PatchMetadataWriter().WriteNewAsync(metadata, Path.Combine(input, "patch4"));
        var data0 = new byte[Data0Format.EntryLength * (includeShopData ? 31 : includeDifficultyFiles ? 23 : 13)];
        BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan((Data0Format.EntryLength * 12) + 16), PersonDataDocument.ExpectedLength);
        BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan((Data0Format.EntryLength * 11) + 16), ClassDataDocument.ExpectedLength);
        if (includeDifficultyFiles) { BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan((Data0Format.EntryLength * 9) + 16), GrowthDataDocument.ExpectedLength); BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan((Data0Format.EntryLength * 22) + 16), ScenarioDataDocument.ExpectedLength); }
        if (includeItemData) BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan((Data0Format.EntryLength * 6) + 16), ItemDataDocument.ExpectedLength);
        if (includeShopData) BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan((Data0Format.EntryLength * 30) + 16), ShopDataDocument.ExpectedLength);
        await File.WriteAllBytesAsync(Path.Combine(input, "DATA0.bin"), data0);
    }

    private static async Task AddSourcePatchPayloadsAsync(string input, params (int Index, string RelativePath, byte[] Bytes)[] payloads)
    {
        var patch = Path.Combine(input, "patch4");
        var info0Path = Path.Combine(patch, "INFO0.bin");
        var format = new PatchInfoFormat();
        var replacements = format.ReadReplacementEntries(await File.ReadAllBytesAsync(info0Path)).ToList();
        var data0Path = Path.Combine(input, "DATA0.bin");
        var data0 = await File.ReadAllBytesAsync(data0Path);
        Array.Resize(ref data0, Math.Max(data0.Length, (payloads.Max(payload => payload.Index) + 1) * Data0Format.EntryLength));
        foreach (var (index, relativePath, bytes) in payloads)
        {
            var sourcePath = Path.Combine(input, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(sourcePath)!);
            await File.WriteAllBytesAsync(sourcePath, bytes);
            BinaryPrimitives.WriteUInt64LittleEndian(data0.AsSpan(index * Data0Format.EntryLength + 16), (ulong)bytes.Length);
            replacements.Add(new((ulong)index, bytes.Length, bytes.Length, $"rom:/{relativePath}"));
        }
        var metadata = new PatchMetadataBuilder(format).Build(replacements.OrderBy(entry => entry.Data0EntryIndex).ToArray(), []);
        await File.WriteAllBytesAsync(data0Path, data0);
        await File.WriteAllBytesAsync(info0Path, metadata.Info0);
        await File.WriteAllBytesAsync(Path.Combine(patch, "INFO2.bin"), metadata.Info2);
    }

    private static void NormalizePersonContainer(string path)
    {
        var bytes = File.ReadAllBytes(path);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 18);
        foreach (var table in new[] { (0, 148, 96144, 1201, 80), (3, 108148, 1594, 45, 34), (4, 109744, 964, 45, 20), (5, 110708, 2854, 45, 62), (6, 113564, 694, 45, 14), (7, 114260, 1414, 45, 30), (12, 122432, 328, 12, 22) })
            WriteTableHeader(bytes, table.Item1, table.Item2, table.Item3, table.Item4, table.Item5);
        File.WriteAllBytes(path, bytes);
    }

    private static void NormalizeClassContainer(string path)
    {
        var bytes = File.ReadAllBytes(path);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 10);
        foreach (var table in new[] { (0, 84, 11864, 100, 118), (1, 11948, 1564, 100, 15), (3, 13584, 564, 100, 5) })
            WriteTableHeader(bytes, table.Item1, table.Item2, table.Item3, table.Item4, table.Item5);
        File.WriteAllBytes(path, bytes);
    }

    private static void NormalizeGrowthContainer(string path)
    {
        var bytes = File.ReadAllBytes(path); BinaryPrimitives.WriteUInt32LittleEndian(bytes, 8); WriteTableHeader(bytes, 0, 68, 187, 41, 3); File.WriteAllBytes(path, bytes);
    }

    private static void NormalizeScenarioContainer(string path)
    {
        var bytes = File.ReadAllBytes(path); BinaryPrimitives.WriteUInt32LittleEndian(bytes, 2); WriteTableHeader(bytes, 0, 20, 4664, 100, 46); File.WriteAllBytes(path, bytes);
    }

    private static byte[] CreateItemDataBytes()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16);
        WriteTableHeader(bytes, 0, 132, 12064, 500, 24);
        WriteTableHeader(bytes, 1, 12196, 976, 38, 24);
        WriteTableHeader(bytes, 2, 13172, 136, 3, 24);
        WriteTableHeader(bytes, 3, 13308, 1984, 80, 24);
        WriteTableHeader(bytes, 4, 15292, 1504, 60, 24);
        WriteTableHeader(bytes, 7, 22924, 1504, 80, 18);
        WriteTableHeader(bytes, 8, 24428, 1104, 80, 13);
        WriteTableHeader(bytes, 11, 26224, 11466, 200, 44);
        foreach (var index in Enumerable.Range(0, 500)) foreach (var field in new[] { ItemDataLayout.UsesOffset, ItemDataLayout.MightOffset, ItemDataLayout.HitOffset, ItemDataLayout.WeightOffset }) bytes[ItemDataLayout.WeaponPosition(index, field)] = 50;
        return bytes;
    }

    private static byte[] CreateTextBinBytes()
    {
        var bytes = new byte[220];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 3);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 28); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12), 32); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 172);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(20), 204); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(24), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(32), 1); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(36), 12); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(40), 160);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(50), 1); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(52), 4); BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(54), 4); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(56), 17);
        bytes[60] = 0;
        foreach (var pair in new[] { (16u, "one"), (20u, "two"), (24u, "three"), (30u, "dummy") }) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(61 + (Array.IndexOf(new uint[] { 16, 20, 24, 30 }, pair.Item1) * 4)), pair.Item1);
        System.Text.Encoding.UTF8.GetBytes("one\0two\0three\0dummy\0").CopyTo(bytes, 77);
        return bytes;
    }

    private static byte[] CreateShopDataBytes()
    {
        var bytes = new byte[ShopDataDocument.ExpectedLength]; BinaryPrimitives.WriteUInt32LittleEndian(bytes, 13);
        foreach (var table in new[] { (0, 108, 4064, 200, 20), (1, 4172, 864, 50, 16), (2, 5036, 3264, 200, 16), (3, 8300, 4064, 200, 20), (4, 12364, 1516, 121, 12), (5, 13880, 1344, 40, 32), (6, 15224, 664, 100, 6), (7, 15888, 464, 50, 8), (8, 16352, 88, 6, 4), (9, 16440, 1064, 50, 20), (10, 17504, 544, 30, 16), (11, 18048, 384, 20, 16), (12, 18432, 244, 30, 6) }) WriteTableHeader(bytes, table.Item1, table.Item2, table.Item3, table.Item4, table.Item5);
        return bytes;
    }

    private static void WriteTableHeader(byte[] bytes, int index, int offset, int length, int entryCount, int entryLength)
    {
        var directoryOffset = 4 + (index * 8);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(directoryOffset), (uint)offset);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(directoryOffset + 4), (uint)length);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset + 4), (uint)entryCount);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset + 8), (uint)entryLength);
    }
}
