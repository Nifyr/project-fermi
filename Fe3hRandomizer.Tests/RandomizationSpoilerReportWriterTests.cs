using System.Buffers.Binary;
using System.Text.Json;
using Fe3hRandomizer.Application;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;
using Xunit;

namespace Fe3hRandomizer.Tests;

public sealed class RandomizationSpoilerReportWriterTests
{
    [Fact]
    public async Task WritesFinalCharacterAndClassValuesWithoutOverwriting()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-report-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        try
        {
            var people = new byte[PersonDataDocument.ExpectedLength]; var classes = new byte[ClassDataDocument.ExpectedLength];
            people[PersonDataLayout.CharacterGrowthPosition(2, 41)] = 55;
            classes[ClassDataLayout.PlayerGrowthPosition(0, 20)] = unchecked((byte)-4);
            var path = await new RandomizationSpoilerReportWriter().WriteNewAsync(root, new(PersonDataDocument.ExpectedFileName, people),
                new(ClassDataDocument.ExpectedFileName, classes), new Dictionary<int, string> { [2] = "Édelgard" });

            var json = await File.ReadAllTextAsync(path);
            Assert.Contains("\"Édelgard\"", json);
            Assert.Contains("\"D+\"", json);
            using var report = JsonDocument.Parse(json);
            var edelgard = Assert.Single(report.RootElement.GetProperty("Characters").EnumerateArray(),
                row => row.GetProperty("Name").GetString() == "Édelgard");
            Assert.Equal(55, edelgard.GetProperty("GrowthRates").GetProperty("HP").GetInt32());
            Assert.Equal(-4, report.RootElement.GetProperty("Classes")[0].GetProperty("GrowthModifiers").GetProperty("HP").GetInt32());
            await Assert.ThrowsAsync<IOException>(() => new RandomizationSpoilerReportWriter().WriteNewAsync(root, new(PersonDataDocument.ExpectedFileName, people), new(ClassDataDocument.ExpectedFileName, classes)));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task ReportsCrestsLearnsetsAndClassWeaponTypesFromFinalBytes()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-report-");
        try
        {
            var people = new byte[PersonDataDocument.ExpectedLength];
            var classes = new byte[ClassDataDocument.ExpectedLength];
            const int dlcCharacter = 1040;
            const int dlcRow = 38;
            people[PersonDataLayout.CharacterPrimaryCrestPosition(dlcCharacter)] = 0;
            people[PersonDataLayout.CharacterSecondaryCrestPosition(dlcCharacter)] = PersonDataLayout.NoCrest;
            for (var slot = 0; slot < 20; slot++)
            {
                people[PersonDataLayout.SkillPosition(dlcRow, slot)] = byte.MaxValue;
                people[PersonDataLayout.SkillPosition(dlcRow, 22 + slot)] = byte.MaxValue;
            }
            for (var slot = 0; slot < 10; slot++)
            {
                people[PersonDataLayout.SpellPosition(dlcRow, 5 + slot)] = byte.MaxValue;
                people[PersonDataLayout.CombatArtPosition(dlcRow, 10 + slot)] = byte.MaxValue;
            }

            people[PersonDataLayout.SpellPosition(dlcRow, 5)] = 12;
            people[PersonDataLayout.SpellPosition(dlcRow, 15)] = 3;
            people[PersonDataLayout.SpellPosition(dlcRow, 10)] = 29;
            people[PersonDataLayout.SpellPosition(dlcRow, 0)] = 7;
            people[PersonDataLayout.SkillPosition(dlcRow, 1)] = 7;
            people[PersonDataLayout.SkillPosition(dlcRow, 23)] = 219;
            people[PersonDataLayout.SkillPosition(dlcRow, 43)] = 4;
            people[PersonDataLayout.CombatArtPosition(dlcRow, 12)] = 0;
            people[PersonDataLayout.CombatArtPosition(dlcRow, 22)] = 5;
            people[PersonDataLayout.CharacterMovementBasePosition(dlcCharacter)] = 6;
            people[PersonDataLayout.StartingRankPosition(dlcRow, PersonDataLayout.StartingRankOffsets[0])] = 5;
            people[PersonDataLayout.SkillPosition(dlcRow, 20)] = 0;
            people[PersonDataLayout.SkillPosition(dlcRow, 21)] = byte.MaxValue;
            var talent = PersonDataLayout.BuddingTalentPositionForCharacterSlot(dlcRow, 0, 0);
            people[talent + 2] = 12;
            people[talent + 3] = 3;
            people[talent + 4] = byte.MaxValue;
            people[talent + 5] = 19;
            classes[ClassDataLayout.RecordPosition(0, ClassDataLayout.SecondaryWeaponTypeOffset)] = 3;
            classes[ClassDataLayout.RecordPosition(0, ClassDataLayout.DefaultSpellOffsets[0])] = 0;
            classes[ClassDataLayout.RecordPosition(0, ClassDataLayout.DefaultSpellOffsets[1])] = 38;
            classes[ClassDataLayout.RecordPosition(0, 74)] = 120;
            classes[ClassDataLayout.ClassAbilityPosition(0, 0)] = 0;
            classes[ClassDataLayout.ClassAbilityPosition(0, 1)] = 12;
            classes[ClassDataLayout.ClassAbilityPosition(0, 2)] = 20;
            classes[ClassDataLayout.ClassAbilityPosition(0, 3)] = byte.MaxValue;
            classes[ClassDataLayout.RecordPosition(0, ClassDataLayout.DefaultEquippedAbilityOffsets[1])] = 9;
            classes[ClassDataLayout.RecordPosition(0, ClassDataLayout.EnemyGrowthOffsets[0])] = unchecked((byte)-15);
            classes[ClassDataLayout.RecordPosition(0, ClassDataLayout.StatBoostOffsets[1])] = unchecked((byte)-2);
            classes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MovementBoostOffset)] = 3;
            classes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MountBoostOffsets[7])] = unchecked((byte)-3);
            classes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MountBoostOffsets[8])] = 2;
            classes[ClassDataLayout.CertificationPosition(0, ClassDataLayout.CertificationSkillRankOffset + 10)] = 7;
            classes[ClassDataLayout.RecordPosition(0, ClassDataLayout.ProficiencyOffset + 10)] = 3;
            classes[ClassDataLayout.RecordPosition(0, ClassDataLayout.TypingOffset)] = ClassDataLayout.FlyingTypingFlag;
            classes[ClassDataLayout.RecordPosition(0, ClassDataLayout.MovementTypeOffset)] = 6;
            classes[ClassDataLayout.RecordPosition(0, ClassDataLayout.DismountedMovementTypeOffset)] = 1;
            classes[ClassDataLayout.CertificationPosition(0, ClassDataLayout.CertificationItemOffset)] = 159;
            classes[ClassDataLayout.CertificationPosition(1, ClassDataLayout.CertificationItemOffset)] = byte.MaxValue;
            people[PersonDataLayout.GenericLearnsetPosition(6, 8)] = 40;
            people[PersonDataLayout.GenericLearnsetPosition(6, 21)] = 144;

            var path = await new RandomizationSpoilerReportWriter().WriteNewAsync(root.FullName,
                new(PersonDataDocument.ExpectedFileName, people), new(ClassDataDocument.ExpectedFileName, classes));
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(path));
            var characterRows = json.RootElement.GetProperty("Characters");
            var character = Assert.Single(characterRows.EnumerateArray(), row => row.GetProperty("Name").GetString() == "Yuri");
            var characterWithoutLearnset = Assert.Single(characterRows.EnumerateArray(),
                row => row.GetProperty("Name").GetString() == SpoilerNames.Character(dlcRow));
            var classRows = json.RootElement.GetProperty("Classes");

            Assert.Equal("Crest of Ernest", character.GetProperty("PrimaryCrest").GetString());
            Assert.Equal(JsonValueKind.Null, character.GetProperty("SecondaryCrest").ValueKind);
            Assert.Equal(6, character.GetProperty("MovementBase").GetInt32());
            Assert.Equal("C+", character.GetProperty("StartingRanks").GetProperty("Sword").GetString());
            Assert.Equal("Sword Prowess Lv1", character.GetProperty("PersonalAbility").GetString());
            Assert.Equal(JsonValueKind.Null, character.GetProperty("PostTimeskipPersonalAbility").ValueKind);
            var loggedTalent = character.GetProperty("BuddingTalents")[0];
            Assert.Equal(12, loggedTalent.GetProperty("LessonsRequired").GetInt32());
            Assert.Equal("Bow", loggedTalent.GetProperty("Skill").GetString());
            Assert.Equal("Bow Prowess Lv5", loggedTalent.GetProperty("Ability").GetString());
            var reasonSpell = Assert.Single(character.GetProperty("ReasonSpells").EnumerateArray());
            Assert.Equal("Meteor", reasonSpell.GetProperty("Spell").GetString());
            Assert.Equal("D+", reasonSpell.GetProperty("Rank").GetString());
            var faithSpell = Assert.Single(character.GetProperty("FaithSpells").EnumerateArray());
            Assert.Equal("Seraphim", faithSpell.GetProperty("Spell").GetString());
            Assert.Equal("B+", faithSpell.GetProperty("Rank").GetString());
            var ability = Assert.Single(character.GetProperty("LearnedAbilities").EnumerateArray());
            Assert.Equal("Battalion Vantage", ability.GetProperty("Ability").GetString());
            Assert.Equal("Authority", ability.GetProperty("Skill").GetString());
            var art = Assert.Single(character.GetProperty("LearnedCombatArts").EnumerateArray());
            Assert.Equal("Sunder", art.GetProperty("CombatArt").GetString());
            Assert.Equal("Sword", art.GetProperty("Skill").GetString());
            foreach (var field in new[] { "ReasonSpells", "FaithSpells", "LearnedAbilities", "LearnedCombatArts" })
                Assert.Empty(characterWithoutLearnset.GetProperty(field).EnumerateArray());
            var noble = classRows[0];
            Assert.Equal("Noble", noble.GetProperty("Name").GetString());
            Assert.Equal("Sword", noble.GetProperty("PrimaryWeaponType").GetString());
            Assert.Equal("Bow", noble.GetProperty("SecondaryWeaponType").GetString());
            Assert.Equal(JsonValueKind.Null, classRows[1].GetProperty("SecondaryWeaponType").ValueKind);
            Assert.Equal(new string?[] { "Fire", null }, noble.GetProperty("DefaultSpells").Deserialize<string?[]>());
            Assert.Equal(120, noble.GetProperty("MasteryExperienceRequired").GetInt32());
            Assert.Equal("Sword Prowess Lv1", noble.GetProperty("MasteryAbility").GetString());
            Assert.Equal("Knightkneeler", noble.GetProperty("MasteryCombatArt").GetString());
            Assert.Equal(new string?[] { "Brawling Prowess Lv1", null, "Sword Prowess Lv1" },
                noble.GetProperty("ClassAbilities").Deserialize<string?[]>());
            Assert.Equal("Lance Prowess Lv5", noble.GetProperty("EquippedAbilitySets")[1][0].GetString());
            Assert.Equal(-15, noble.GetProperty("EnemyGrowthModifiers").GetProperty("HP").GetInt32());
            Assert.Equal(-2, noble.GetProperty("StatBoosts").GetProperty("Strength").GetInt32());
            Assert.Equal(3, noble.GetProperty("MovementBoost").GetInt32());
            Assert.Equal(-3, noble.GetProperty("MountBoosts").GetProperty("Charm").GetInt32());
            Assert.Equal(2, noble.GetProperty("MountBoosts").GetProperty("Movement").GetInt32());
            Assert.Equal("B+", noble.GetProperty("CertificationSkillRanks").GetProperty("Flying").GetString());
            Assert.Equal(3, noble.GetProperty("ProficiencyBonuses").GetProperty("Flying").GetInt32());
            Assert.Equal("Flying", noble.GetProperty("ClassTypes")[0].GetString());
            Assert.Equal("Flying", noble.GetProperty("MovementType").GetString());
            Assert.Equal("Heavy Armor", noble.GetProperty("DismountedMovementType").GetString());
            Assert.Equal("Abyssian Exam Pass", noble.GetProperty("CertificationItem").GetString());
            Assert.Equal(JsonValueKind.Null, classRows[1].GetProperty("CertificationItem").ValueKind);
            var generic = json.RootElement.GetProperty("GenericLearnsets");
            Assert.Equal(PersonDataLayout.GenericLearnsetRecordCount, generic.GetArrayLength());
            Assert.Equal("B", generic[6].GetProperty("Rank").GetString());
            Assert.Equal("Healing Focus", generic[6].GetProperty("CombatArts").GetProperty("Heavy Armor").GetString());
            Assert.Equal("Pavise", generic[6].GetProperty("Abilities").GetProperty("Flying").GetString());
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public async Task ReportsAppearanceDonorsAndCharacterActivities()
    {
        var root = Directory.CreateTempSubdirectory("fe3h-report-");
        try
        {
            var people = new byte[PersonDataDocument.ExpectedLength];
            const int yuri = 1040;
            people[PersonDataLayout.CharacterRecordPosition(yuri, PersonDataLayout.BirthdayMonthOffset)] = 8;
            people[PersonDataLayout.CharacterRecordPosition(yuri, PersonDataLayout.BirthdayDayOffset)] = 12;
            BinaryPrimitives.WriteUInt16LittleEndian(people.AsSpan(PersonDataLayout.FacultyTrainingPosition(35, 0)),
                (1 << 0) | (1 << 9));
            BinaryPrimitives.WriteUInt16LittleEndian(people.AsSpan(PersonDataLayout.SeminarPosition(35, 0)),
                (1 << 5) | (1 << 6));
            people[PersonDataLayout.GoalPosition(33, 0)] = 54;
            people[PersonDataLayout.GoalPosition(34, 0)] = byte.MaxValue;
            var path = await new RandomizationSpoilerReportWriter().WriteNewAsync(root.FullName,
                new(PersonDataDocument.ExpectedFileName, people),
                new(ClassDataDocument.ExpectedFileName, new byte[ClassDataDocument.ExpectedLength]),
                new Dictionary<int, string> { [yuri] = "Petra" }, null, new(), CancellationToken.None,
                new Dictionary<int, int> { [yuri] = 11 });
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(path));

            var swap = Assert.Single(json.RootElement.GetProperty("AppearanceSwaps").EnumerateArray());
            Assert.Equal("Yuri", swap.GetProperty("Character").GetString());
            Assert.Equal("Petra", swap.GetProperty("Appearance").GetString());
            var characters = json.RootElement.GetProperty("Characters").EnumerateArray();
            var character = Assert.Single(characters, row => row.GetProperty("OriginalName").GetString() == "Yuri");
            Assert.Equal("Petra", character.GetProperty("Name").GetString());
            Assert.Equal("August 12", character.GetProperty("Birthday").GetString());
            Assert.Equal(new[] { "Sword", "Riding" }, character.GetProperty("FacultyTrainingSkills").Deserialize<string[]>());
            Assert.Equal(new[] { "Reason", "Faith" }, character.GetProperty("SeminarSkills").Deserialize<string[]>());
            Assert.Equal(new[] { "Riding", "Flying" }, character.GetProperty("DefaultStudyGoal").Deserialize<string[]>());
            var balthus = Assert.Single(characters, row => row.GetProperty("Name").GetString() == "Balthus");
            Assert.Equal(JsonValueKind.Null, balthus.GetProperty("DefaultStudyGoal").ValueKind);
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public async Task IncludesFinalItemTablesWhenTheyWereRandomized()
    {
        var root = Path.Combine(Path.GetTempPath(), $"fe3h-report-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        try
        {
            var people = new byte[PersonDataDocument.ExpectedLength];
            var classes = new byte[ClassDataDocument.ExpectedLength];
            var items = BuildValidItems();
            items.Bytes[ItemDataLayout.WeaponPosition(0, ItemDataLayout.MightOffset)] = 23;
            items.Bytes[ItemDataLayout.GambitPosition(0, ItemDataLayout.MightOffset)] = 17;
            items.Bytes[ItemDataLayout.TurretPosition(1, ItemDataLayout.MightOffset)] = 29;
            items.Bytes[ItemDataLayout.BlowPosition(2, ItemDataLayout.MightOffset)] = 31;
            items.Bytes[ItemDataLayout.BattalionPosition(3, 39)] = 21;
            items.Bytes[ItemDataLayout.BattalionPosition(3, 8)] = unchecked((byte)-2);
            items.Bytes[ItemDataLayout.BattalionPosition(3, 19)] = 15;
            items.Bytes[ItemDataLayout.BattalionPosition(3, 22)] = unchecked((byte)-5);
            items.Bytes[ItemDataLayout.BattalionPosition(3, 28)] = 4;
            items.Bytes[ItemDataLayout.BattalionPosition(3, 35)] = 2;
            items.Bytes[ItemDataLayout.BattalionPosition(3, 36)] = 9;

            var path = await new RandomizationSpoilerReportWriter().WriteNewAsync(root, new(PersonDataDocument.ExpectedFileName, people), new(ClassDataDocument.ExpectedFileName, classes), itemData: items);
            var json = await File.ReadAllTextAsync(path);

            Assert.Contains("\"Items\": {", json);
            Assert.Contains("\"Weapons\": [", json);
            Assert.Contains("\"Gambits\": [", json);
            Assert.Contains("\"Might\": 23", json);
            using var report = JsonDocument.Parse(json);
            foreach (var field in new[] { "Profile", "Seed", "EnabledOptions", "PayloadFiles", "RngVersion", "ExportedAtUtc", "SchemaVersion" })
                Assert.False(report.RootElement.TryGetProperty(field, out _));
            var itemRows = report.RootElement.GetProperty("Items");
            Assert.Equal("Unarmed", itemRows.GetProperty("Weapons")[0].GetProperty("Name").GetString());
            Assert.Equal("Ballista", itemRows.GetProperty("Turrets")[1].GetProperty("Name").GetString());
            Assert.Equal("Poison Breath", itemRows.GetProperty("StaggeringBlows")[2].GetProperty("Name").GetString());
            Assert.Equal(29, itemRows.GetProperty("Turrets")[1].GetProperty("Might").GetInt32());
            Assert.Equal(31, itemRows.GetProperty("StaggeringBlows")[2].GetProperty("Might").GetInt32());
            var battalion = itemRows.GetProperty("Battalions")[3];
            Assert.Equal("Impregnable Wall", battalion.GetProperty("Gambit").GetString());
            Assert.Equal(-2, battalion.GetProperty("BaseMagic").GetInt32());
            Assert.Equal(new BattalionBonusGrowths(0, 15, 0, 0, -5, 0, 0),
                battalion.GetProperty("BonusGrowths").Deserialize<BattalionBonusGrowths>());
            Assert.Equal(new BattalionStatBoosts(4, 0, 0, 0, 0, 0, 0, 2, 9),
                battalion.GetProperty("StatBoosts").Deserialize<BattalionStatBoosts>());
        }
        finally { Directory.Delete(root, true); }
    }

    private static ItemDataDocument BuildValidItems()
    {
        var bytes = new byte[ItemDataDocument.ExpectedLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 16);
        WriteTable(0, ItemDataLayout.WeaponTableOffset, ItemDataLayout.WeaponRecordCount, ItemDataLayout.WeaponRecordLength);
        WriteTable(1, ItemDataLayout.SpellTableOffset, ItemDataLayout.SpellRecordCount, ItemDataLayout.SpellRecordLength);
        WriteTable(2, ItemDataLayout.TurretTableOffset, ItemDataLayout.TurretRecordCount, ItemDataLayout.TurretRecordLength);
        WriteTable(3, ItemDataLayout.GambitTableOffset, ItemDataLayout.GambitRecordCount, ItemDataLayout.GambitRecordLength);
        WriteTable(4, ItemDataLayout.BlowTableOffset, ItemDataLayout.BlowRecordCount, ItemDataLayout.BlowRecordLength);
        WriteTable(7, ItemDataLayout.CombatArtTableOffset, ItemDataLayout.CombatArtRecordCount, ItemDataLayout.CombatArtRecordLength);
        WriteTable(8, ItemDataLayout.GambitExtraTableOffset, ItemDataLayout.GambitExtraRecordCount, ItemDataLayout.GambitExtraRecordLength);
        WriteTable(11, ItemDataLayout.BattalionTableOffset, ItemDataLayout.BattalionRecordCount, ItemDataLayout.BattalionRecordLength);
        return new(ItemDataDocument.ExpectedFileName, bytes);

        void WriteTable(int index, int entriesOffset, int count, int entryLength)
        {
            var headerOffset = entriesOffset - 64;
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4 + (index * 8)), (uint)headerOffset);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8 + (index * 8)), (uint)(64 + (count * entryLength)));
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(headerOffset + 4), (uint)count);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(headerOffset + 8), (uint)entryLength);
        }
    }
}
