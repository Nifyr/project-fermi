using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Formats;
/// <summary>Characterized expandable schema for fixed_shopdata.bin from the supported patch4 dump.</summary>
public sealed class ShopDataFormat
{
    public const int SaintStatueTableIndex = 5;
    public const int SaintStatueLevelsPerStatue = 10;
    private static readonly (int Index, uint Count, uint Length)[] Tables = [(0, 200, 20), (1, 50, 16), (2, 200, 16), (3, 200, 20), (4, 121, 12), (SaintStatueTableIndex, 40, 32), (6, 100, 6), (7, 50, 8), (8, 6, 4), (9, 50, 20), (10, 30, 16), (11, 20, 16), (12, 30, 6)];
    public ValidationResult Validate(ShopDataDocument document)
    {
        if (document.Bytes.Length != ShopDataDocument.ExpectedLength) return new([new(DiagnosticSeverity.Error, "SHOP001", $"Invalid fixed_shopdata.bin size: {document.Bytes.Length:N0} bytes. Expected {ShopDataDocument.ExpectedLength:N0} bytes.")]);
        var format = new ExpandableDataFormat(); return new([.. Tables.SelectMany(table => format.ValidateTable(document.Bytes, table.Index, table.Count, table.Length).Diagnostics)]);
    }
}
