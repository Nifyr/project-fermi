using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Formats;

internal sealed class SkillDataFormat
{
    public const int AbilityCount = 255;
    public const int CrestCount = 22;
    public const int PropertyCount = 3;
    public const int ConditionOffset = 6;
    public const int PropertyTypeOffset = 10;
    public const int ThresholdOffset = 13;
    public const int CrestRatesOffset = 6;
    public const int CrestRateCount = 3;

    public ExpandableTable ReadAbilities(byte[] skills) => ReadTable(skills, 0, AbilityCount, 15);
    public ExpandableTable ReadCrests(byte[] skills) => ReadTable(skills, 1, CrestCount, 12);
    public ExpandableTable ReadStatuses(byte[] items) => ReadTable(items, 10, 96, 4);

    private static ExpandableTable ReadTable(byte[] bytes, int index, int count, int entryLength)
    {
        var table = new ExpandableDataFormat().ReadTable(bytes, index);
        if (table.EntryCount != count || table.EntryLength != entryLength)
            throw new InvalidDataException($"Unexpected skill or status table shape at table {index}.");
        return table;
    }

    public static int StartOf(ExpandableTable table, int id) =>
        checked((int)table.EntriesOffset + id * (int)table.EntryLength);
}
