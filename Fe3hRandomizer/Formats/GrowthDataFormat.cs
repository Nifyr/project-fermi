using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Formats;
public sealed class GrowthDataFormat
{
    public const int ExperienceTableOffset = 132;
    public const int ExperienceRecordLength = 3;
    public const int ExperienceRecordCount = 41;
    public async Task<GrowthDataDocument> ReadAsync(string path, CancellationToken cancellationToken = default) => new(path, await File.ReadAllBytesAsync(path, cancellationToken));
    public ValidationResult Validate(GrowthDataDocument document) => document.Bytes.Length == GrowthDataDocument.ExpectedLength
        ? ValidationResult.Success
        : new([new Diagnostic(DiagnosticSeverity.Error, "GROWTH001", $"Invalid fixed_growthdata.bin size: {document.Bytes.Length:N0} bytes. Expected exactly {GrowthDataDocument.ExpectedLength:N0} bytes.")]);
    public ValidationResult ValidateExperienceTable(GrowthDataDocument document)
    {
        var documentValidation = Validate(document);
        return documentValidation.IsValid
            ? new ExpandableDataFormat().ValidateTable(document.Bytes, 0, ExperienceRecordCount, ExperienceRecordLength)
            : documentValidation;
    }
    public IReadOnlyList<ExperienceMultiplier> DescribeExperienceMultipliers(GrowthDataDocument document)
    {
        if (!Validate(document).IsValid) throw new InvalidOperationException("A valid growth-data document is required.");
        return Enumerable.Range(0, ExperienceRecordCount).Select(index =>
        {
            var offset = ExperienceTableOffset + (index * ExperienceRecordLength);
            return new ExperienceMultiplier(index, document.Bytes[offset], document.Bytes[offset + 1], document.Bytes[offset + 2]);
        }).ToArray();
    }
    public async Task WriteNewAsync(GrowthDataDocument document, string path, CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, true);
        await stream.WriteAsync(document.Bytes, cancellationToken);
    }
}
