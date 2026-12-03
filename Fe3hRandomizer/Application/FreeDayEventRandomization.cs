namespace Fe3hRandomizer.Application;

public sealed record FreeDayEventRandomization(bool RareMonsterSightings, bool RestrictFreeDays, bool Cafeteria, bool Choir, bool Gardening, bool Fishing)
{
    public static FreeDayEventRandomization None { get; } = new(false, false, false, false, false, false);
    public static FreeDayEventRandomization All { get; } = new(true, true, true, true, true, true);

    internal static byte[] GenerateSunday(Random random, byte rareMonster, byte month, byte date, byte dailySpecial)
    {
        var restrictions = RollRestrictions(random, month, date);
        var cafeteria = (byte)(random.Next(100) < 50 ? random.Next(4, 15) : byte.MaxValue);
        var choir = (byte)(random.Next(100) < 10 ? 1 : byte.MaxValue);
        var gardening = (byte)(random.Next(100) < 10 ? 0 : byte.MaxValue);
        var fishing = (byte)(random.Next(100) < 30 ? random.Next(1, 6) : byte.MaxValue);
        return [rareMonster, restrictions, month, date, 6, cafeteria, 2, choir, dailySpecial, 15, gardening, fishing, 255, 255, 255, 255];
    }

    internal void WriteDay(ReadOnlySpan<byte> day, Span<byte> destination)
    {
        // Disabled event fields stay on their original table rows as the calendar dates move.
        if (RareMonsterSightings) destination[0] = day[0];
        if (RestrictFreeDays) destination[1] = day[1];
        day[2..5].CopyTo(destination[2..5]);
        if (Cafeteria) destination[5] = day[5];
        destination[6] = day[6];
        if (Choir) destination[7] = day[7];
        day[8..10].CopyTo(destination[8..10]);
        if (Gardening) destination[10] = day[10];
        if (Fishing) destination[11] = day[11];
        day[12..].CopyTo(destination[12..]);
    }

    private static byte RollRestrictions(Random random, byte month, byte date)
    {
        int restrictions;
        do
        {
            restrictions = 0;
            for (var bit = 0; bit < 4; bit++)
                if (random.Next(100) < 10) restrictions |= 1 << bit;
        } while (restrictions == 15 || (restrictions == 13 && month == 4 && date == 27));
        return (byte)restrictions;
    }
}
