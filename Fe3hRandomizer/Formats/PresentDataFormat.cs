using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Formats;

public sealed class PresentDataFormat
{
    public const int GiftPreferenceTableIndex = 1;

    public ValidationResult ValidateGiftPreferences(PresentDataDocument document) => ValidateTable(document, GiftPreferenceTableIndex, 45, 17);

    public ValidationResult ValidateGiftPrices(PresentDataDocument document) => ValidateTable(document, 0, 245, 12);

    private static ValidationResult ValidateTable(PresentDataDocument document, int tableIndex, uint recordCount, uint recordLength)
    {
        if (document.Bytes.Length != PresentDataDocument.ExpectedLength)
            return new([new Diagnostic(DiagnosticSeverity.Error, "PRESENT001", "Unexpected fixed_presentdata.bin length.")]);
        return new ExpandableDataFormat().ValidateTable(document.Bytes, tableIndex, recordCount, recordLength);
    }
}
