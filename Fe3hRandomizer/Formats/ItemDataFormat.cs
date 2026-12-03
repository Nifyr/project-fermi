using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Formats;
/// <summary>Validates and reads the characterized expandable tables in fixed_data.bin.</summary>
public sealed class ItemDataFormat
{
    private static readonly ExpandableTableShape Weapon = new(ItemDataLayout.WeaponTableIndex, ItemDataLayout.WeaponRecordCount, ItemDataLayout.WeaponRecordLength);
    private static readonly ExpandableTableShape Spell = new(ItemDataLayout.SpellTableIndex, ItemDataLayout.SpellRecordCount, ItemDataLayout.SpellRecordLength);
    private static readonly ExpandableTableShape Turret = new(ItemDataLayout.TurretTableIndex, ItemDataLayout.TurretRecordCount, ItemDataLayout.TurretRecordLength);
    private static readonly ExpandableTableShape Gambit = new(ItemDataLayout.GambitTableIndex, ItemDataLayout.GambitRecordCount, ItemDataLayout.GambitRecordLength);
    private static readonly ExpandableTableShape Blow = new(ItemDataLayout.BlowTableIndex, ItemDataLayout.BlowRecordCount, ItemDataLayout.BlowRecordLength);
    private static readonly ExpandableTableShape CombatArt = new(ItemDataLayout.CombatArtTableIndex, ItemDataLayout.CombatArtRecordCount, ItemDataLayout.CombatArtRecordLength);
    private static readonly ExpandableTableShape GambitExtra = new(ItemDataLayout.GambitExtraTableIndex, ItemDataLayout.GambitExtraRecordCount, ItemDataLayout.GambitExtraRecordLength);
    private static readonly ExpandableTableShape Battalion = new(ItemDataLayout.BattalionTableIndex, ItemDataLayout.BattalionRecordCount, ItemDataLayout.BattalionRecordLength);
    private static readonly ExpandableTableShape[] KnownTables = [Weapon, Spell, Turret, Gambit, Blow, CombatArt, GambitExtra, Battalion];

    public ValidationResult Validate(ItemDataDocument document) => ValidateTables(document, KnownTables);

    public ValidationResult ValidateWeaponTable(ItemDataDocument document) => ValidateTables(document, Weapon);
    public ValidationResult ValidateSpellTable(ItemDataDocument document) => ValidateTables(document, Spell);
    public ValidationResult ValidateTurretTable(ItemDataDocument document) => ValidateTables(document, Turret);
    public ValidationResult ValidateGambitTables(ItemDataDocument document) => ValidateTables(document, Gambit, GambitExtra);

    private static ValidationResult ValidateTables(ItemDataDocument document, params ExpandableTableShape[] tables)
    {
        if (document.Bytes.Length != ItemDataDocument.ExpectedLength)
            return new([new(DiagnosticSeverity.Error, "ITEM001", $"Invalid fixed_data.bin size: {document.Bytes.Length:N0} bytes. Expected {ItemDataDocument.ExpectedLength:N0} bytes.")]);

        return new ExpandableDataFormat().ValidateTables(document.Bytes, tables);
    }

    public IReadOnlyList<GambitRecord> DescribeGambits(ItemDataDocument document)
    {
        if (!ValidateGambitTables(document).IsValid) throw new InvalidOperationException("Valid paired gambit tables are required.");
        return Enumerable.Range(0, ItemDataLayout.GambitRecordCount).Select(index => new GambitRecord(index,
            document.Bytes[ItemDataLayout.GambitPosition(index, ItemDataLayout.MaximumRangeOffset)],
            document.Bytes[ItemDataLayout.GambitPosition(index, ItemDataLayout.MinimumRangeOffset)],
            document.Bytes[ItemDataLayout.GambitPosition(index, ItemDataLayout.StatusEffectOffset)],
            document.Bytes[ItemDataLayout.GambitPosition(index, ItemDataLayout.EffectivenessOffset)],
            document.Bytes[ItemDataLayout.GambitPosition(index, ItemDataLayout.MightOffset)],
            document.Bytes[ItemDataLayout.GambitPosition(index, ItemDataLayout.HitOffset)],
            document.Bytes[ItemDataLayout.GambitPosition(index, ItemDataLayout.PropertiesOffset)],
            document.Bytes[ItemDataLayout.GambitExtraPosition(index, 7)],
            document.Bytes[ItemDataLayout.GambitExtraPosition(index, 8)],
            document.Bytes[ItemDataLayout.GambitExtraPosition(index, 10)])).ToArray();
    }
    public ValidationResult ValidateCombatArtTable(ItemDataDocument document) => ValidateTables(document, CombatArt);
    public IReadOnlyList<CombatArtRecord> DescribeCombatArts(ItemDataDocument document)
    {
        if (!ValidateCombatArtTable(document).IsValid) throw new InvalidOperationException("A valid combat-art table is required.");
        return Enumerable.Range(0, ItemDataLayout.CombatArtRecordCount).Select(index => new CombatArtRecord(index, document.Bytes[ItemDataLayout.CombatArtPosition(index, 2)], document.Bytes[ItemDataLayout.CombatArtPosition(index, 3)], document.Bytes[ItemDataLayout.CombatArtPosition(index, 4)], document.Bytes[ItemDataLayout.CombatArtPosition(index, 5)], document.Bytes[ItemDataLayout.CombatArtPosition(index, 7)], document.Bytes[ItemDataLayout.CombatArtPosition(index, 10)], document.Bytes[ItemDataLayout.CombatArtPosition(index, 11)], document.Bytes[ItemDataLayout.CombatArtPosition(index, 12)], document.Bytes[ItemDataLayout.CombatArtPosition(index, 15)])).ToArray();
    }
    public ValidationResult ValidateBattalionTable(ItemDataDocument document) => ValidateTables(document, Battalion);
    public ValidationResult ValidateBlowTable(ItemDataDocument document) => ValidateTables(document, Blow);
    public IReadOnlyList<BattalionRecord> DescribeBattalions(ItemDataDocument document)
    {
        if (!ValidateBattalionTable(document).IsValid) throw new InvalidOperationException("A valid battalion table is required.");
        return Enumerable.Range(0, ItemDataLayout.BattalionRecordCount).Select(ReadBattalion).ToArray();

        BattalionRecord ReadBattalion(int index)
        {
            byte Read(int offset) => document.Bytes[ItemDataLayout.BattalionPosition(index, offset)];
            sbyte ReadSigned(int offset) => unchecked((sbyte)Read(offset));

            return new(index, Read(6), ReadSigned(8), ReadSigned(10), ReadSigned(11), ReadSigned(12),
                ReadSigned(13), ReadSigned(15), ReadSigned(16), Read(36))
            {
                BonusGrowths = new(Read(9), Read(19), Read(20), Read(21), ReadSigned(22), Read(24), Read(25)),
                StatBoosts = new(Read(28), Read(29), Read(30), Read(31), Read(32), Read(33), Read(34), Read(35), Read(36)),
                GambitId = Read(39)
            };
        }
    }
    public IReadOnlyList<WeaponRecord> DescribeWeapons(ItemDataDocument document)
    {
        if (!ValidateWeaponTable(document).IsValid) throw new InvalidOperationException("A valid fixed_data.bin weapon table is required.");
        return DescribeAttacks(document, ItemDataLayout.WeaponRecordCount, ItemDataLayout.WeaponPosition);
    }
    public IReadOnlyList<WeaponRecord> DescribeSpells(ItemDataDocument document)
    {
        if (!ValidateSpellTable(document).IsValid) throw new InvalidOperationException("A valid fixed_data.bin spell table is required.");
        return DescribeAttacks(document, ItemDataLayout.SpellRecordCount, ItemDataLayout.SpellPosition);
    }
    public IReadOnlyList<WeaponRecord> DescribeTurrets(ItemDataDocument document)
    {
        if (!ValidateTurretTable(document).IsValid) throw new InvalidOperationException("A valid fixed_data.bin turret table is required.");
        return DescribeAttacks(document, ItemDataLayout.TurretRecordCount, ItemDataLayout.TurretPosition);
    }

    public IReadOnlyList<WeaponRecord> DescribeStaggeringBlows(ItemDataDocument document)
    {
        if (!ValidateBlowTable(document).IsValid) throw new InvalidOperationException("A valid fixed_data.bin staggering-blow table is required.");
        return DescribeAttacks(document, ItemDataLayout.BlowRecordCount, ItemDataLayout.BlowPosition);
    }

    private static WeaponRecord[] DescribeAttacks(ItemDataDocument document, int count, Func<int, int, int> position) =>
        Enumerable.Range(0, count).Select(index =>
        {
            byte At(int field) => document.Bytes[position(index, field)];
            return new WeaponRecord(index, At(ItemDataLayout.WeaponTypeOffset), At(ItemDataLayout.MaximumRangeOffset),
                At(ItemDataLayout.MinimumRangeOffset), At(ItemDataLayout.StatusEffectOffset), At(ItemDataLayout.EffectivenessOffset),
                At(ItemDataLayout.UsesOffset), At(ItemDataLayout.MightOffset), At(ItemDataLayout.HitOffset),
                At(ItemDataLayout.CritOffset), At(ItemDataLayout.WeightOffset), At(ItemDataLayout.PropertiesOffset));
        }).ToArray();

    public async Task<ItemDataDocument> ReadAsync(string path, CancellationToken cancellationToken = default) => new(path, await File.ReadAllBytesAsync(path, cancellationToken));
}
