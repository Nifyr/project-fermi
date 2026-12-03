using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Formats;
public sealed class CalendarDataFormat
{
    internal const int DailySpecialOffset = 8;

    public ValidationResult ValidateFreeDayTables(CalendarDataDocument document)
    {
        if (document.Bytes.Length != CalendarDataDocument.ExpectedLength) return new([new(DiagnosticSeverity.Error, "CALENDAR001", "Unexpected fixed_calendardata.bin length.")]);
        var expandable = new ExpandableDataFormat(); var diagnostics = new List<Diagnostic>();
        foreach (var table in Enumerable.Range(1, 5)) diagnostics.AddRange(expandable.ValidateTable(document.Bytes, table, 100, 16).Diagnostics);
        return new(diagnostics);
    }
}
