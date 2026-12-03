namespace Fe3hRandomizer.Models;
public sealed record CalendarDataDocument(string SourcePath, byte[] Bytes)
{ public const string ExpectedFileName = "fixed_calendardata.bin"; public const int ExpectedLength = 14_696; }
