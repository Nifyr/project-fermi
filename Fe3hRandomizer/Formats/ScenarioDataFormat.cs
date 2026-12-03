using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Formats;
public sealed class ScenarioDataFormat
{
    public const int TableOffset = 84, RecordLength = 46, RecordCount = 100;
    public async Task<ScenarioDataDocument> ReadAsync(string path, CancellationToken cancellationToken = default) => new(path, await File.ReadAllBytesAsync(path, cancellationToken));
    public ValidationResult Validate(ScenarioDataDocument document) => document.Bytes.Length == ScenarioDataDocument.ExpectedLength
        ? ValidationResult.Success : new([new Diagnostic(DiagnosticSeverity.Error, "SCENARIO001", $"Invalid fixed_scenario.bin size: {document.Bytes.Length:N0} bytes. Expected exactly {ScenarioDataDocument.ExpectedLength:N0} bytes.")]);
    public ValidationResult ValidateScenarioTable(ScenarioDataDocument document)
    {
        var documentValidation = Validate(document);
        return documentValidation.IsValid
            ? new ExpandableDataFormat().ValidateTable(document.Bytes, 0, RecordCount, RecordLength)
            : documentValidation;
    }
    public IReadOnlyList<ScenarioLevel> DescribeLevels(ScenarioDataDocument document)
    {
        if (!Validate(document).IsValid) throw new InvalidOperationException("A valid scenario-data document is required.");
        return Enumerable.Range(0, RecordCount).Select(index => { var p = TableOffset + index * RecordLength + 33; return new ScenarioLevel(index, document.Bytes[p], document.Bytes[p + 1], document.Bytes[p + 2]); }).ToArray();
    }
    public async Task WriteNewAsync(ScenarioDataDocument document, string path, CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, true);
        await stream.WriteAsync(document.Bytes, cancellationToken);
    }
}
