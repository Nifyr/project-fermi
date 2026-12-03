using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Formats;

public sealed class PersonDataFormat
{
    private static readonly ExpandableTableShape[] KnownTables =
    [
        new(0, PersonDataLayout.CharacterCount, PersonDataLayout.CharacterRecordLength),
        new(3, PersonDataLayout.CharacterWeaponRankRecordCount, PersonDataLayout.WeaponRankRecordLength),
        new(4, PersonDataLayout.CharacterLearnedDataRecordCount, PersonDataLayout.SpellRecordLength),
        new(5, PersonDataLayout.CharacterLearnedDataRecordCount, PersonDataLayout.SkillRecordLength),
        new(6, PersonDataLayout.CharacterLearnedDataRecordCount, PersonDataLayout.WeaponLoadoutRecordLength),
        new(7, PersonDataLayout.CharacterLearnedDataRecordCount, PersonDataLayout.CombatArtRecordLength),
        new(12, PersonDataLayout.GenericLearnsetRecordCount, PersonDataLayout.GenericLearnsetRecordLength)
    ];
    public async Task<PersonDataDocument> ReadAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return new PersonDataDocument(path, await File.ReadAllBytesAsync(path, cancellationToken));
    }

    public ValidationResult Validate(PersonDataDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var diagnostics = new List<Diagnostic>();
        if (!string.Equals(Path.GetFileName(document.SourcePath), PersonDataDocument.ExpectedFileName, StringComparison.OrdinalIgnoreCase))
            diagnostics.Add(new(DiagnosticSeverity.Warning, "PERSON001", $"Expected '{PersonDataDocument.ExpectedFileName}', but found '{Path.GetFileName(document.SourcePath)}'."));
        if (document.Bytes.Length != PersonDataDocument.ExpectedLength)
            diagnostics.Add(new(DiagnosticSeverity.Error, "PERSON002", $"Invalid file size: {document.Bytes.Length:N0} bytes. Expected exactly {PersonDataDocument.ExpectedLength:N0} bytes."));
        var finalCharacterDataPosition = new[]
        {
            PersonDataLayout.CharacterTableOffset + PersonDataLayout.CharacterTableLength - 1,
            PersonDataLayout.StartingRankPosition(PersonDataLayout.CharacterWeaponRankRecordCount - 1, PersonDataLayout.StartingRankOffsets.Max()),
            PersonDataLayout.ProficiencyPosition(PersonDataLayout.CharacterWeaponRankRecordCount - 1, PersonDataLayout.ProficiencyOffsets.Max()),
            PersonDataLayout.SpellPosition(PersonDataLayout.CharacterLearnedDataRecordCount - 1, PersonDataLayout.SpellRecordLength - 1),
            PersonDataLayout.SkillPosition(PersonDataLayout.CharacterLearnedDataRecordCount - 1, PersonDataLayout.SkillRecordLength - 1),
            PersonDataLayout.CombatArtPosition(PersonDataLayout.CharacterLearnedDataRecordCount - 1, PersonDataLayout.CombatArtRecordLength - 1),
            PersonDataLayout.WeaponLoadoutPosition(PersonDataLayout.CharacterLearnedDataRecordCount - 1, PersonDataLayout.WeaponLoadoutRecordLength - 1),
            PersonDataLayout.GenericLearnsetPosition(PersonDataLayout.GenericLearnsetRecordCount - 1, PersonDataLayout.GenericLearnsetRecordLength - 1)
        }.Max();
        if (document.Bytes.Length <= finalCharacterDataPosition)
            diagnostics.Add(new(DiagnosticSeverity.Error, "PERSON003", "The file is too small to contain every characterized character table."));
        return new ValidationResult(diagnostics);
    }

    /// <summary>Validates the expandable container declarations for every table this application edits.</summary>
    public ValidationResult ValidateKnownTables(PersonDataDocument document)
    {
        var validation = Validate(document);
        return new ExpandableDataFormat().ValidateTables(document.Bytes, KnownTables, validation);
    }

    public async Task WriteNewAsync(PersonDataDocument document, string destinationPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        await using var destination = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true);
        await destination.WriteAsync(document.Bytes, cancellationToken);
    }

    public IReadOnlyList<GenericLearnset> DescribeGenericLearnsets(PersonDataDocument document)
    {
        if (!Validate(document).IsValid) throw new InvalidOperationException("A valid person-data document is required.");
        return Enumerable.Range(0, PersonDataLayout.GenericLearnsetRecordCount)
            .Select(rank => new GenericLearnset(rank,
                PersonDataLayout.GenericLearnsetCombatArtOffsets.Select(offset => document.Bytes[PersonDataLayout.GenericLearnsetPosition(rank, offset)]).ToArray(),
                PersonDataLayout.GenericLearnsetAbilityOffsets.Select(offset => document.Bytes[PersonDataLayout.GenericLearnsetPosition(rank, offset)]).ToArray()))
            .ToArray();
    }
}
