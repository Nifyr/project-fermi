using System.Buffers.Binary;
using System.Text.Encodings.Web;
using System.Text.Json;
using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

public sealed record CharacterSpoiler(int Index, string Name, IReadOnlyList<byte> Growths, IReadOnlyList<byte> Bases, IReadOnlyList<byte> Caps, byte StartingClass)
{
    public byte? PrimaryCrestId { get; init; }
    public byte? SecondaryCrestId { get; init; }
    public byte MovementBase { get; init; }
    public byte MovementCap { get; init; }
    public BirthdaySpoiler? Birthday { get; init; }
    public IReadOnlyList<int> FacultyTrainingSkillIds { get; init; } = [];
    public IReadOnlyList<int> SeminarSkillIds { get; init; } = [];
    public StudyGoalSpoiler? DefaultStudyGoal { get; init; }
    public byte? PreTimeSkipClassId { get; init; }
    public byte? PersonalAbilityId { get; init; }
    public byte? PostTimeSkipPersonalAbilityId { get; init; }
    public IReadOnlyList<byte?> PreCertifiedClassIds { get; init; } = [];
    public IReadOnlyList<byte?> PostTimeSkipClassIds { get; init; } = [];
    // Starting ranks and proficiencies follow PersonDataLayout's skill order.
    public IReadOnlyList<byte> StartingRanks { get; init; } = [];
    public IReadOnlyList<byte> Proficiencies { get; init; } = [];
    public IReadOnlyList<BuddingTalentSpoiler> BuddingTalents { get; init; } = [];
    public IReadOnlyList<SpellSpoiler> ReasonSpells { get; init; } = [];
    public IReadOnlyList<SpellSpoiler> FaithSpells { get; init; } = [];
    public IReadOnlyList<LearnedAbilitySpoiler> LearnedAbilities { get; init; } = [];
    public IReadOnlyList<LearnedCombatArtSpoiler> LearnedCombatArts { get; init; } = [];
}

public sealed record SpellSpoiler(byte SpellId, byte Rank);
public sealed record BirthdaySpoiler(byte Month, byte Day);
public sealed record StudyGoalSpoiler(byte Id, int FirstSkillId, int SecondSkillId);
public sealed record LearnedAbilitySpoiler(byte AbilityId, byte Skill, byte Rank);
public sealed record LearnedCombatArtSpoiler(byte CombatArtId, byte Skill, byte Rank);
public sealed record BuddingTalentSpoiler(byte LessonsRequired, byte Skill, byte? CombatArtId, byte? AbilityId);

public sealed record ClassSpoiler(int Index, byte Tier, IReadOnlyList<sbyte> GrowthModifiers, IReadOnlyList<byte> BaseStats)
{
    public IReadOnlyList<sbyte> EnemyGrowthModifiers { get; init; } = [];
    public IReadOnlyList<sbyte> StatBoosts { get; init; } = [];
    public sbyte MovementBoost { get; init; }
    public IReadOnlyList<sbyte> MountBoosts { get; init; } = [];
    public IReadOnlyList<byte> CertificationSkillRanks { get; init; } = [];
    public IReadOnlyList<byte> Proficiencies { get; init; } = [];
    public byte TypingFlags { get; init; }
    public byte MovementType { get; init; }
    public byte DismountedMovementType { get; init; }
    public byte? CertificationItemId { get; init; }
    public byte PrimaryWeaponType { get; init; }
    public byte? SecondaryWeaponType { get; init; }
    public IReadOnlyList<int?> DefaultSpellIds { get; init; } = [];
    public byte MasteryExperienceRequired { get; init; }
    public byte ExperienceYield { get; init; }
    public byte? MasteryAbilityId { get; init; }
    public byte? MasteryCombatArtId { get; init; }
    public IReadOnlyList<byte?> ClassAbilityIds { get; init; } = [];
    public IReadOnlyList<byte?[]> DefaultEquippedAbilitySets { get; init; } = [];
}

public sealed record ItemSpoilerData(IReadOnlyList<WeaponRecord> Weapons, IReadOnlyList<WeaponRecord> Spells, IReadOnlyList<GambitRecord> Gambits, IReadOnlyList<CombatArtRecord> CombatArts, IReadOnlyList<BattalionRecord> Battalions)
{
    public IReadOnlyList<WeaponRecord> Turrets { get; init; } = [];
    public IReadOnlyList<WeaponRecord> StaggeringBlows { get; init; } = [];
}

public sealed class RandomizationSpoilerReportWriter
{
    public const string FileName = "fe3h-randomizer-spoiler.json";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public Task<string> WriteNewAsync(string outputDirectory, PersonDataDocument characters, ClassDataDocument classes,
        IReadOnlyDictionary<int, string>? displayedNames = null, ItemDataDocument? itemData = null, CancellationToken cancellationToken = default) =>
        WriteNewAsync(outputDirectory, characters, classes, displayedNames, itemData, new(), cancellationToken);

    internal async Task<string> WriteNewAsync(string outputDirectory, PersonDataDocument characters,
        ClassDataDocument classes, IReadOnlyDictionary<int, string>? displayedNames, ItemDataDocument? itemData,
        WorldSpoilerData world, CancellationToken cancellationToken,
        IReadOnlyDictionary<int, int>? appearanceDonors = null)
    {
        var names = displayedNames ?? new Dictionary<int, string>();
        var learnedRows = Enumerable.Range(0, PersonDataLayout.CharacterLearnedDataRecordCount)
            .ToDictionary(CharacterPopulation.GetCharacterIndex);
        var characterRows = Enumerable.Range(0, PersonDataLayout.CharacterLearnedDataRecordCount)
            .Union(learnedRows.Keys)
            .Select(index => ReadCharacter(characters.Bytes, names, index, learnedRows.GetValueOrDefault(index, -1)))
            .ToArray();
        var classFormat = new ClassDataFormat();
        var certifications = classFormat.DescribeCertifications(classes);
        var classAbilities = classFormat.DescribeClassAbilities(classes);
        var classRows = classFormat.Describe(classes)
            .Select(record => ReadClass(classes.Bytes, record, certifications[record.Index], classAbilities[record.Index]))
            .ToArray();
        var tiers = Enumerable.Range(0, ClassDataLayout.TierRequirementRecordCount).Select(index => (int)classes.Bytes[ClassDataLayout.TierRequirementPosition(index)]).ToArray();
        ItemSpoilerData? items = null;
        if (itemData is not null)
        {
            var format = new ItemDataFormat();
            if (!format.Validate(itemData).IsValid) throw new InvalidDataException("The final item data cannot be summarized because its characterized tables are invalid.");
            items = new(format.DescribeWeapons(itemData), format.DescribeSpells(itemData), format.DescribeGambits(itemData),
                format.DescribeCombatArts(itemData), format.DescribeBattalions(itemData))
            {
                Turrets = format.DescribeTurrets(itemData),
                StaggeringBlows = format.DescribeStaggeringBlows(itemData)
            };
        }
        var report = new
        {
            Characters = characterRows.Select(SpoilerPresentation.CharacterRow),
            Classes = classRows.Select(SpoilerPresentation.ClassRow),
            CertificationTierLevels = SpoilerPresentation.WithLabels(SpoilerNames.Tiers, tiers),
            Items = items is null ? null : SpoilerPresentation.Items(items),
            World = SpoilerPresentation.World(world, names),
            GenericLearnsets = new PersonDataFormat().DescribeGenericLearnsets(characters).Select(SpoilerPresentation.GenericRow),
            AppearanceSwaps = appearanceDonors?.OrderBy(pair => pair.Key)
                .Select(pair => new { Character = SpoilerNames.Character(pair.Key), Appearance = SpoilerNames.Character(pair.Value) })
                .ToArray() ?? []
        };
        var path = Path.Combine(outputDirectory, FileName);
        await AtomicFileWriter.WriteNewAsync(path, (stream, token) => JsonSerializer.SerializeAsync(stream, report, JsonOptions, token), cancellationToken);
        return path;
    }

    private static CharacterSpoiler ReadCharacter(byte[] bytes, IReadOnlyDictionary<int, string> names, int index, int learnedRow)
    {
        var primaryCrest = bytes[PersonDataLayout.CharacterPrimaryCrestPosition(index)];
        var secondaryCrest = bytes[PersonDataLayout.CharacterSecondaryCrestPosition(index)];
        var month = bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.BirthdayMonthOffset)];
        var day = bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.BirthdayDayOffset)];
        var character = new CharacterSpoiler(
            index,
            SpoilerPresentation.DisplayName(names, index),
            PersonDataLayout.CharacterGrowthOffsets.Select(offset => bytes[PersonDataLayout.CharacterGrowthPosition(index, offset)]).ToArray(),
            PersonDataLayout.CharacterBaseOffsets.Select(offset => bytes[PersonDataLayout.CharacterBasePosition(index, offset)]).ToArray(),
            PersonDataLayout.CharacterCapOffsets.Select(offset => bytes[PersonDataLayout.CharacterCapPosition(index, offset)]).ToArray(),
            bytes[PersonDataLayout.StartingClassPosition(index)])
        {
            PrimaryCrestId = primaryCrest == PersonDataLayout.NoCrest ? null : primaryCrest,
            SecondaryCrestId = secondaryCrest == PersonDataLayout.NoCrest ? null : secondaryCrest,
            MovementBase = bytes[PersonDataLayout.CharacterMovementBasePosition(index)],
            MovementCap = bytes[PersonDataLayout.CharacterRecordPosition(index, PersonDataLayout.MovementCapOffset)],
            Birthday = month is >= 1 and <= 12 && day is >= 1 and <= 31 ? new(month, day) : null
        };

        if (learnedRow < 0)
            return character;

        return character with
        {
            FacultyTrainingSkillIds = ReadSkillMask(bytes, CharacterPopulation.GetFacultyTrainingRow(learnedRow), PersonDataLayout.FacultyTrainingPosition),
            SeminarSkillIds = ReadSkillMask(bytes, CharacterPopulation.GetSeminarRow(learnedRow), PersonDataLayout.SeminarPosition),
            DefaultStudyGoal = ReadStudyGoal(bytes, learnedRow),
            PreTimeSkipClassId = ReadOptionalId(bytes[PersonDataLayout.PreTimeSkipClassPosition(learnedRow)]),
            PreCertifiedClassIds = ReadCertifiedClasses(PersonDataLayout.PreCertifiedClassOffsets),
            PostTimeSkipClassIds = ReadCertifiedClasses(PersonDataLayout.PostTimeSkipClassOffsets),
            StartingRanks = PersonDataLayout.StartingRankOffsets
                .Select(offset => bytes[PersonDataLayout.StartingRankPosition(learnedRow, offset)]).ToArray(),
            Proficiencies = PersonDataLayout.ProficiencyOffsets
                .Select(offset => bytes[PersonDataLayout.ProficiencyPosition(learnedRow, offset)]).ToArray(),
            PersonalAbilityId = ReadOptionalId(bytes[PersonDataLayout.SkillPosition(learnedRow, 20)]),
            PostTimeSkipPersonalAbilityId = ReadOptionalId(bytes[PersonDataLayout.SkillPosition(learnedRow, 21)]),
            BuddingTalents = LegacyAbilityPool.GetActiveTalentRecords(bytes, learnedRow, multiple: true)
                .Select(record => new BuddingTalentSpoiler(bytes[record + 2], bytes[record + 3],
                    ReadOptionalId(bytes[record + 4]), ReadOptionalId(bytes[record + 5]))).ToArray(),
            ReasonSpells = ReadSpells(bytes, learnedRow, spellOffset: 5, rankOffset: 15),
            FaithSpells = ReadSpells(bytes, learnedRow, spellOffset: 10, rankOffset: 0),
            LearnedAbilities = Enumerable.Range(0, 20)
                .Select(slot => new LearnedAbilitySpoiler(
                    bytes[PersonDataLayout.SkillPosition(learnedRow, 22 + slot)],
                    bytes[PersonDataLayout.SkillPosition(learnedRow, slot)],
                    bytes[PersonDataLayout.SkillPosition(learnedRow, 42 + slot)]))
                .Where(ability => ability.AbilityId != byte.MaxValue && ability.Skill != byte.MaxValue)
                .ToArray(),
            LearnedCombatArts = Enumerable.Range(0, 10)
                .Select(slot => new LearnedCombatArtSpoiler(
                    bytes[PersonDataLayout.CombatArtPosition(learnedRow, slot)],
                    bytes[PersonDataLayout.CombatArtPosition(learnedRow, 10 + slot)],
                    bytes[PersonDataLayout.CombatArtPosition(learnedRow, 20 + slot)]))
                .Where(art => art.Skill != byte.MaxValue)
                .ToArray()
        };

        byte?[] ReadCertifiedClasses(IReadOnlyList<int> offsets) =>
            offsets.Select(offset => ReadOptionalId(bytes[PersonDataLayout.CertifiedClassPosition(learnedRow, offset)])).ToArray();
    }

    private static int[] ReadSkillMask(byte[] bytes, int? row, Func<int, int, int> position)
    {
        if (row is not int index) return [];
        var mask = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(position(index, 0)));
        return Enumerable.Range(0, PersonDataLayout.ProficiencyOffsets.Count)
            .Where(skill => (mask & (1 << skill)) != 0)
            .ToArray();
    }

    private static StudyGoalSpoiler? ReadStudyGoal(byte[] bytes, int learnedRow)
    {
        if (CharacterPopulation.GetStudyGoalRow(learnedRow) is not int row) return null;
        var id = bytes[PersonDataLayout.GoalPosition(row, 0)];
        return PersonDataLayout.DecodeStudyGoal(id) is { } goal ? new(id, goal.FirstSkill, goal.SecondSkill) : null;
    }

    private static SpellSpoiler[] ReadSpells(byte[] bytes, int row, int spellOffset, int rankOffset) =>
        Enumerable.Range(0, 5)
            .Select(slot => new SpellSpoiler(
                bytes[PersonDataLayout.SpellPosition(row, spellOffset + slot)],
                bytes[PersonDataLayout.SpellPosition(row, rankOffset + slot)]))
            .Where(spell => spell.SpellId < ItemDataLayout.SpellRecordCount)
            .ToArray();

    private static ClassSpoiler ReadClass(byte[] bytes, ClassRecord record, ClassCertification certification, ClassAbilitySet abilities)
    {
        var index = record.Index;
        return new ClassSpoiler(
            index,
            record.TierCode,
            ReadSignedStats(ClassDataLayout.PlayerGrowthOffsets),
            ClassDataLayout.BaseStatOffsets.Select(offset => bytes[ClassDataLayout.RecordPosition(index, offset)]).ToArray())
        {
            EnemyGrowthModifiers = ReadSignedStats(ClassDataLayout.EnemyGrowthOffsets),
            StatBoosts = ReadSignedStats(ClassDataLayout.StatBoostOffsets),
            MovementBoost = unchecked((sbyte)bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MovementBoostOffset)]),
            MountBoosts = ReadSignedStats(ClassDataLayout.MountBoostOffsets),
            CertificationSkillRanks = certification.RequiredRanks,
            Proficiencies = Enumerable.Range(ClassDataLayout.ProficiencyOffset, ClassDataLayout.ProficiencyCount)
                .Select(offset => bytes[ClassDataLayout.RecordPosition(index, offset)]).ToArray(),
            TypingFlags = bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TypingOffset)],
            MovementType = bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MovementTypeOffset)],
            DismountedMovementType = bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.DismountedMovementTypeOffset)],
            CertificationItemId = ReadOptionalId(certification.ExamItemId),
            PrimaryWeaponType = record.PrimaryWeaponType,
            SecondaryWeaponType = record.SecondaryWeaponType == 0 ? null : record.SecondaryWeaponType,
            DefaultSpellIds = ClassDataLayout.DefaultSpellOffsets
                .Select(offset => bytes[ClassDataLayout.RecordPosition(index, offset)])
                .Select(id => id < ItemDataLayout.SpellRecordCount ? (int?)id : null)
                .ToArray(),
            MasteryExperienceRequired = bytes[ClassDataLayout.RecordPosition(index, 74)],
            ExperienceYield = bytes[ClassDataLayout.RecordPosition(index, 76)],
            MasteryAbilityId = ReadOptionalId(abilities.MasteryAbilityId),
            MasteryCombatArtId = ReadOptionalId(abilities.MasteryCombatArtId),
            ClassAbilityIds = abilities.AbilityIds.Select(ReadOptionalId).ToArray(),
            DefaultEquippedAbilitySets = ClassDataLayout.DefaultEquippedAbilityOffsets
                .Select(offset => Enumerable.Range(offset, ClassDataLayout.DefaultEquippedAbilityCount)
                    .Select(slot => ReadOptionalId(bytes[ClassDataLayout.RecordPosition(index, slot)])).ToArray()).ToArray()
        };

        sbyte[] ReadSignedStats(IReadOnlyList<int> offsets) =>
            offsets.Select(offset => unchecked((sbyte)bytes[ClassDataLayout.RecordPosition(index, offset)])).ToArray();
    }

    private static byte? ReadOptionalId(byte value) => value == byte.MaxValue ? null : value;
}
