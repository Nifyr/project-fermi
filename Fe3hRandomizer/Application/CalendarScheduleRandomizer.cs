using Fe3hRandomizer.Formats;
using Fe3hRandomizer.Models;

namespace Fe3hRandomizer.Application;

/// <summary>Rebuilds the schedule with every Sunday between each month start and mission.</summary>
public sealed class CalendarScheduleRandomizer(CalendarDataFormat format)
{
    private static readonly byte[] EmptyDay = [255, 0, 0, 1, 0, 255, 0, 255, 255, 0, 255, 255, 255, 255, 255, 255];

    public CalendarDataDocument Transform(CalendarDataDocument source, int seed)
        => Transform(source, seed, FreeDayEventRandomization.None);

    public CalendarDataDocument Transform(CalendarDataDocument source, int seed, FreeDayEventRandomization options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!format.ValidateFreeDayTables(source).IsValid) throw new InvalidOperationException("Validated calendar free-day tables are required.");
        var bytes = (byte[])source.Bytes.Clone();
        var expandable = new ExpandableDataFormat();
        var random = RandomStreams.Create(seed, "calendar.schedule");
        var dailySpecialRandom = RandomStreams.Create(seed, "calendar.daily-specials");

        foreach (var tableIndex in Enumerable.Range(1, 5))
        {
            var table = expandable.ReadTable(bytes, tableIndex);
            var entryLength = checked((int)table.EntryLength);
            var entriesOffset = checked((int)table.EntriesOffset);
            var entries = Enumerable.Range(0, checked((int)table.EntryCount))
                .Select(index => source.Bytes.AsSpan(entriesOffset + index * entryLength, entryLength).ToArray())
                .ToArray();
            var schedule = new List<byte[]>(entries.Length);
            for (var startIndex = 0; startIndex < entries.Length; startIndex++)
            {
                var start = entries[startIndex];
                if (start[6] != 1) continue;
                var missionIndex = FindMission(entries, startIndex);
                if (missionIndex < 0) throw new InvalidDataException($"Calendar schedule table {tableIndex} has a month start without a matching mission.");
                var mission = entries[missionIndex];
                var between = entries[(startIndex + 1)..missionIndex];
                var tournamentDay = between.FirstOrDefault(entry => entry[12] != byte.MaxValue) ?? EmptyDay;
                var firstSunday = between.FirstOrDefault(entry => entry[3] != 0);
                var dates = GetSundayDates(start, firstSunday, mission);
                schedule.Add(CreateBoundaryDay(start, start[2], 1));
                while (dates.Count > 0)
                {
                    var rareMonster = (byte)(random.Next(100) < 20 ? random.Next(10, 13) : byte.MaxValue);
                    var dateIndex = random.Next(dates.Count);
                    var date = dates[dateIndex];
                    var originalDay = between.FirstOrDefault(entry => entry[6] == 2 && entry[2] == start[2] && entry[3] == date);
                    var dailySpecial = options.Cafeteria || originalDay is null
                        ? (byte)dailySpecialRandom.Next(LobbyActivityFormat.AvailableMealCount)
                        : originalDay[CalendarDataFormat.DailySpecialOffset];
                    var day = FreeDayEventRandomization.GenerateSunday(random, rareMonster, start[2], date, dailySpecial);
                    tournamentDay.AsSpan(12, 4).CopyTo(day.AsSpan(12, 4));
                    schedule.Add(day);
                    dates.RemoveAt(dateIndex);
                }
                schedule.Add(CreateBoundaryDay(mission, start[2], 3));
                startIndex = missionIndex;
            }
            if (schedule.Count == 0) continue;
            if (schedule.Count > entries.Length)
                throw new InvalidDataException($"Rebuilding calendar schedule table {tableIndex} requires {schedule.Count} rows, but the table has room for {entries.Length}.");

            for (var index = 0; index < entries.Length; index++)
            {
                var destination = bytes.AsSpan(entriesOffset + index * entryLength, entryLength);
                if (index < schedule.Count)
                    options.WriteDay(schedule[index], destination);
                else
                    EmptyDay.CopyTo(destination);
            }
        }
        return source with { Bytes = bytes };
    }

    private static byte[] CreateBoundaryDay(byte[] original, byte month, byte dayType) =>
        [255, 0, month, original[3], original[4], 255, dayType, 255, original[CalendarDataFormat.DailySpecialOffset], 0, 255, 255, 255, 255, 255, 255];

    private static int FindMission(IReadOnlyList<byte[]> entries, int startIndex)
    {
        for (var index = startIndex + 1; index < entries.Count; index++)
        {
            var dayType = entries[index][6];
            if (dayType == 3) return index;
            if (dayType == 1) return -1;
        }
        return -1;
    }

    private static List<byte> GetSundayDates(byte[] start, byte[]? firstFreeDay, byte[] mission)
    {
        var startDate = start[3];
        var firstSunday = (firstFreeDay?[3] ?? 0) % 7;
        while (firstSunday <= startDate) firstSunday += 7;
        var dates = new List<byte>();
        for (var date = firstSunday; date < mission[3]; date += 7) dates.Add((byte)date);
        return dates;
    }
}
