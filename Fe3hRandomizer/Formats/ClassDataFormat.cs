using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Formats;

public sealed class ClassDataFormat
{
    private static readonly ExpandableTableShape[] KnownTables =
    [
        new(0, ClassDataLayout.ClassRecordCount, ClassDataLayout.ClassRecordLength),
        new(1, ClassDataLayout.ClassRecordCount, ClassDataLayout.CertificationRecordLength),
        new(3, ClassDataLayout.ClassRecordCount, ClassDataLayout.ClassAbilityRecordLength)
    ];
    public async Task<ClassDataDocument> ReadAsync(string path, CancellationToken cancellationToken = default) => new(path, await File.ReadAllBytesAsync(path, cancellationToken));
    public ValidationResult Validate(ClassDataDocument document)
    {
        if (document.Bytes.Length != ClassDataDocument.ExpectedLength)
            return new([new Diagnostic(DiagnosticSeverity.Error, "CLASS001", $"Invalid fixed_classdata.bin size: {document.Bytes.Length:N0} bytes. Expected exactly {ClassDataDocument.ExpectedLength:N0} bytes.")]);
        var finalPosition = new[]
        {
            ClassDataLayout.PlayerGrowthPosition(ClassDataLayout.ClassRecordCount - 1, ClassDataLayout.PlayerGrowthOffsets.Max()),
            ClassDataLayout.CertificationPosition(ClassDataLayout.ClassRecordCount - 1, ClassDataLayout.CertificationRecordLength - 1),
            ClassDataLayout.ClassAbilityPosition(ClassDataLayout.ClassRecordCount - 1, ClassDataLayout.ClassAbilityRecordLength - 1)
        }.Max();
        return finalPosition < document.Bytes.Length
            ? ValidationResult.Success
            : new([new Diagnostic(DiagnosticSeverity.Error, "CLASS002", "The characterized class table does not fit inside this file version.")]);
    }
    /// <summary>Validates the expandable container declarations for every class table this application edits.</summary>
    public ValidationResult ValidateKnownTables(ClassDataDocument document) =>
        new ExpandableDataFormat().ValidateTables(document.Bytes, KnownTables, Validate(document));
    public ValidationResult ValidateTierRequirementTable(ClassDataDocument document) => document.Bytes.Length == ClassDataDocument.ExpectedLength
        ? new ExpandableDataFormat().ValidateTable(document.Bytes, ClassDataLayout.TierRequirementTableIndex, ClassDataLayout.TierRequirementRecordCount, ClassDataLayout.TierRequirementRecordLength)
        : Validate(document);
    public async Task WriteNewAsync(ClassDataDocument document, string path, CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, true);
        await stream.WriteAsync(document.Bytes, cancellationToken);
    }

    public IReadOnlyList<ClassRecord> Describe(ClassDataDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!Validate(document).IsValid) throw new InvalidOperationException("A valid class-data document is required.");
        return Enumerable.Range(0, ClassDataLayout.ClassRecordCount)
            .Select(index => new ClassRecord(
                index,
                document.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.TierOffset)],
                document.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.MonsterDataIndexOffset)] != ClassDataLayout.NoMonsterData,
                index < 88 || index == 91,
                document.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.PrimaryWeaponTypeOffset)],
                document.Bytes[ClassDataLayout.RecordPosition(index, ClassDataLayout.SecondaryWeaponTypeOffset)]))
            .ToArray();
    }

    public IReadOnlyList<ClassCertification> DescribeCertifications(ClassDataDocument document)
    {
        EnsureValid(document);
        return Enumerable.Range(0, ClassDataLayout.ClassRecordCount)
            .Select(index => new ClassCertification(
                index,
                document.Bytes[ClassDataLayout.CertificationPosition(index, ClassDataLayout.CertificationItemOffset)],
                document.Bytes[ClassDataLayout.CertificationPosition(index, 3)],
                Enumerable.Range(ClassDataLayout.CertificationSkillRankOffset, ClassDataLayout.CertificationSkillCount)
                    .Select(offset => document.Bytes[ClassDataLayout.CertificationPosition(index, offset)])
                    .ToArray())
                {
                    MatchingEligibility = document.Bytes[ClassDataLayout.CertificationPosition(index, 2)]
                })
            .ToArray();
    }

    public IReadOnlyList<ClassAbilitySet> DescribeClassAbilities(ClassDataDocument document)
    {
        EnsureValid(document);
        return Enumerable.Range(0, ClassDataLayout.ClassRecordCount)
            .Select(index => new ClassAbilitySet(
                index,
                document.Bytes[ClassDataLayout.ClassAbilityPosition(index, 0)],
                document.Bytes[ClassDataLayout.ClassAbilityPosition(index, 1)],
                Enumerable.Range(2, 3)
                    .Select(offset => document.Bytes[ClassDataLayout.ClassAbilityPosition(index, offset)])
                    .ToArray()))
            .ToArray();
    }

    private void EnsureValid(ClassDataDocument document)
    {
        if (!Validate(document).IsValid) throw new InvalidOperationException("A valid class-data document is required.");
    }
}
